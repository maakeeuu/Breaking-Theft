"""Read-only Piermont enclosure checks, using the checked-in JSON files.

The fixture exercises the horizontal layout using recorded driveways and
covered patios. The full bake also clips against individual door paths
and grade-tested paving. Check the exported gate index independently.
"""
import io
import json
import unittest
from collections import Counter
from contextlib import redirect_stdout
from pathlib import Path

import numpy as np
import shapely as sh

import enclosures


GIS = Path(__file__).resolve().parent
DISTRICT = GIS.parent / "District"


def read(path):
    return json.loads(path.read_bytes())


def layout(rows):
    cfg = read(GIS / "Piermont.json")
    houses = read(DISTRICT / "BuildingRegistry.json")
    footprints = sh.union_all([sh.Polygon(h["outline"]) for h in houses])
    home = sh.box(*cfg["protectedLot"])
    roads = [r["line"] for r in read(DISTRICT / "Roads.json")] + cfg["adapters"]
    centre = sh.union_all([sh.LineString(r) for r in roads])
    radius = cfg["streetWidth"] * .5
    corners = centre.buffer(radius+4.2, quad_segs=8, cap_style="flat").buffer(-4.2, quad_segs=8)
    road = corners.union(centre.buffer(radius, cap_style="flat")).difference(home.buffer(.05))
    walk = road.buffer(cfg["walkWidth"], quad_segs=5).difference(home)
    drives = [sh.box(*cfg["entrance"])]
    patios = read(DISTRICT / "CoveredPatios.json")
    for row in rows:
        if "driveway" in row:
            drives.append(sh.Polygon(row["driveway"]))
        if "patio" in row:
            a, b, depth, *_ = patios[row["id"]]
            v = np.subtract(b, a)
            side = np.array([v[1], -v[0]]) * depth / np.linalg.norm(v)
            drives.append(sh.Polygon([a, b, b+side, a+side]).difference(footprints))
    return dict(cfg=cfg, read=read, out=DISTRICT, buildings=houses, index=rows,
                footprints=footprints, walk=walk, drives=drives, home=home,
                canopy=read(DISTRICT / "Canopy.json"))


class Enclosures(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        rows = read(DISTRICT / "WorldCells.json")["buildings"]
        cls.saved = {h["id"]: h.pop("sideGate") for h in rows if "sideGate" in h}
        ctx = layout(rows)
        enclosures.wall_clearance(ctx)
        cls.runs, cls.gates, _, houses, profiles = ctx["_enclosures"]
        cls.homes = [(g, p["id"]) for g, p in zip(houses.geometries, profiles)
                     if p["profile"] != "Walter"]
        cls.dividers = sh.union_all(cls.runs)
        cls.paved = sh.union_all(ctx["drives"])
        cls.walk = ctx["walk"]
        cls.home = ctx["home"]
        cls.footprints = ctx["footprints"]
        # Probe the generated solids, including piers and the actual swung
        # leaves. Testing just the wall centrelines misses blocked openings.
        solids = []
        def capture(band, material, *quad):
            if band == "solid":
                solids.append(quad)
        ctx.update(quad=capture, cell=lambda x, z: (x//60, z//60), height=lambda x, z: 0.)
        # Do not print the fixture's counts as though they were bake results.
        with redirect_stdout(io.StringIO()):
            enclosures.build(ctx)
        v = np.asarray(solids)[:, :, [0, 2]]
        edges = np.stack((v, np.roll(v, 1, axis=1)), axis=2).reshape(-1, 2, 2)
        cls.edges = sh.STRtree(sh.linestrings(edges[np.any(edges[:, 0] != edges[:, 1], axis=1)]))

    def distance(self, shape):
        return shape.distance(self.edges.geometries[self.edges.nearest(shape)])

    def test_staggered_houses_and_rear_junction(self):
        # Both ends of the bay used to be lost in a footprint after fitting.
        passage = sh.LineString([(128.8, -9), (128.8, 3.9)])
        self.assertTrue(self.dividers.buffer(.16).covers(passage))
        corner = sh.Point(-41.4, 211.0)
        self.assertEqual(sum(g.distance(corner) < .1 for g in self.runs), 3)

    def test_detour_rejoins_both_original_ends(self):
        divider = sh.LineString([(0, 0), (12, 0)])
        tree = sh.Point(4, .11).buffer(.52)
        house = sh.box(2, -.95, 8, -.3)
        blocked = tree.union(house)
        path = enclosures._bypass(divider, [tree], blocked)
        self.assertTrue(path.disjoint(blocked))
        self.assertTrue(path.boundary.equals(divider.boundary))
        self.assertLess(path.length, divider.length + 1.)

        # A tree right at a T junction needs the three spans to move together.
        joint = sh.MultiLineString([[(0, 0), (12, 0)], [(12, 0), (21, 0)], [(12, 0), (12, 9)]])
        trunk = sh.Point(12.2, -.15).buffer(.53)
        rerouted = enclosures._bypass(joint, [trunk], trunk)
        self.assertTrue(rerouted.disjoint(trunk))
        self.assertEqual(len(sh.get_parts(rerouted)), 3)
        ends = Counter(p for g in sh.get_parts(rerouted) for p in (g.coords[0],g.coords[-1]))
        self.assertEqual(sorted(ends.values()), [1, 1, 1, 3])

    def test_rear_returns_connect_without_blocking_a_drive(self):
        sides = [sh.LineString([(x, 0), (x, 22)]) for x in (0, 18)]
        walk = sh.box(-30, -5, 40, -1)
        links = enclosures._rear_returns(sides, walk, walk)
        self.assertEqual(len(links), 1)
        self.assertTrue(links[0].equals(sh.LineString([(0, 22), (18, 22)])))
        drive = sh.box(8, 3, 10, 28)
        self.assertFalse(enclosures._rear_returns(sides, walk.union(drive), walk))

        rear = sh.LineString([(-7, 26), (24, 26)])
        spans = [sides[0], rear]
        enclosures._resume(spans, walk, walk)
        self.assertTrue(spans[0].touches(spans[1]))
        self.assertIn(spans[0].coords[-1], spans[1].coords)
        slabs = sh.box(-2, 23, 3, 25)
        spans = [sides[0], rear]
        enclosures._resume(spans, walk.union(slabs), walk)
        self.assertTrue(spans[0].equals(sides[0]))

    def test_short_sections_must_connect_to_a_neighbour(self):
        degree = Counter(p for g in self.runs for p in (g.coords[0], g.coords[-1]))
        for g in self.runs:
            self.assertTrue(g.is_simple and g.length > 0, g.wkt)
            if g.length < 8.5:
                self.assertGreater(max(degree[g.coords[0]], degree[g.coords[-1]]), 1, g.wkt)

    def test_side_and_rear_coverage(self):
        self.assertGreater(len(self.homes), 200)
        for shape, key in self.homes:
            self.assertLess(shape.distance(self.dividers), 8., key)

    def test_solids_clear_paving_and_protected_lot(self):
        for surface in (self.paved, self.walk, self.home, self.footprints):
            self.assertGreater(self.distance(surface), .1)

    def test_open_leaves_leave_a_metre_for_walking(self):
        self.assertGreater(len(self.gates), 100)
        self.assertEqual(len(self.gates), len({p["id"] for _, _, p in self.gates}))
        for link, leaf, p in self.gates:
            self.assertLess(sh.Point(link.coords[-1]).distance(self.dividers), 1e-5, p["id"])
            start = link.interpolate(.85).coords[0]
            step = np.subtract(leaf.coords[-1], leaf.coords[0]) / leaf.length
            corridor = sh.LineString([start-.4*step, start+1.6*step])
            self.assertGreaterEqual(self.distance(corridor), .5, p["id"])

    def test_exported_gate_hinges_are_clear(self):
        self.assertGreater(len(self.saved), 100)
        self.assertEqual({g["kind"] for g in self.saved.values()}, {"wood", "iron"})
        for key, gate in self.saved.items():
            hinge = sh.Point(gate["hinge"])
            for geometry in (self.paved, self.home, self.walk, self.footprints):
                self.assertGreater(hinge.distance(geometry), .15, key)
