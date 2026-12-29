"""Read-only Piermont garden checks. Uses the project's normalized data only."""
import json
import struct
import unittest
from collections import Counter
from pathlib import Path
from unittest.mock import patch

import numpy as np
import shapely as sh

import gardens
import yards


DISTRICT = Path(__file__).resolve().parents[1] / "District"
PACKED = DISTRICT.parents[2] / "Albuquerque/Assets/World/Piermont/Resources/Piermont.bytes"


def read(path):
    return json.loads(path.read_bytes())


class GardenCoverage(unittest.TestCase):
    def assert_partition(self, whole, pieces):
        pieces = list(pieces)
        self.assertTrue(all(g.is_valid for g in pieces))
        combined = sh.union_all(pieces)
        self.assertLess(combined.symmetric_difference(whole).area, 1e-7,
                        "A gap or a protrusion in the terrain")
        self.assertLess(abs(combined.area-sum(g.area for g in pieces)), 1e-7,
                        "Two coplanar surfaces cover the same land")

    def test_bed_over_lawn_clipped_at_drive_and_walk(self):
        # A bed and two lawn patches straddle the gravel seam and driveway.
        walk = sh.box(0, 0, 18, 2)
        drive = sh.box(7, 0, 10, 9)
        soil = sh.box(0, 0, 18, 12).difference(walk.union(drive))
        left = soil.intersection(sh.box(0, 0, 9, 12))
        parts = [("yardLight", left, -.028), ("gravel", soil.difference(left), -.028)]
        plan = gardens.GardenPlan()
        plan.beds.append((sh.box(3, 1, 13, 5), "mulch"))
        plan.lawns.extend([("yardSage", [sh.box(1, 1, 13, 7)]),
                           ("yardSage", [sh.box(12, 3, 16, 8)])])
        plan.trenches.append(sh.LineString([(5, 6), (12, 6)]))
        result = plan.cut(parts, soil)
        self.assertTrue(all(bias == -.028 for _, _, bias in result))
        self.assert_partition(soil, (g for _, g, _ in result))
        by_name = {name: g for name, g, _ in result}
        self.assertTrue(sh.contains_xy(by_name["mulch"], 4, 3))
        self.assertTrue(sh.contains_xy(by_name["yardEarth"], 11, 6))
        self.assertTrue(sh.contains_xy(by_name["yardSage"], 15, 5))
        self.assertTrue(sh.contains_xy(by_name["yardFringe"], 16.15, 5))
        self.assertTrue(sh.contains_xy(by_name["gravel"], 16.6, 5))

    def test_long_planting_screen_reaches_both_ends(self):
        import foliage
        bed = sh.box(0, 0, 24, 2.2)
        reserve = sh.STRtree([sh.Point(12, 1.1).buffer(1.05)])
        anchors = []
        ctx = dict(height=lambda x,z: 0., cylinder=lambda *_: None, quad=lambda *_: None,
                   cell=lambda x,z: anchors.append(sh.Point(x,z)))
        with patch.object(foliage, "spray"):
            n = gardens._plant(ctx, bed, "yardEarth", np.array([1.,0.]), "bank",
                               reserve, Counter())
        self.assertEqual(n, len(anchors))
        self.assertGreater(n, 6)
        self.assertLess(min(p.x for p in anchors), 4.)
        self.assertGreater(max(p.x for p in anchors), 20.)
        for p in anchors:
            self.assertTrue(bed.contains(p))
            self.assertGreater(p.distance(reserve.geometries[0]), .19)

    def test_deep_plot_reaches_its_own_wall_only(self):
        home = sh.box(0, 0, 12, 8)
        fence = sh.box(-2, -15.25, 14, -15)
        yard = gardens.GardenPlan()
        ctx = dict(_enclosures=True, _yard_clearance=sh.STRtree([home, fence]),
                   _fence_area=fence, reflectance=lambda _: 128.)
        house = dict(at=[6, 4], id="test", garden={}, finish="cream")
        gardens._plot(ctx, yard, house, home, np.array([0.,1.]), True,
                      sh.STRtree([home.buffer(.3), fence.buffer(.28)]), sh.Polygon(), [])
        screens = [b for b, *_, k in yard.beds if k == "bank"]
        self.assertEqual(len(screens), 1)
        self.assertLess(screens[0].distance(fence), 1.)
        self.assertTrue(all(b.bounds[1] > -15 for b,*_ in yard.beds))

    def test_curved_corners_stay_out_of_recess(self):
        area = sh.box(0, 0, 12, 4)
        path = sh.box(2, 1, 4, 5)
        notch = area.difference(path)
        bed = gardens._rounded(notch, .7)
        self.assertTrue(bed.is_valid)
        self.assertGreater(bed.area, notch.area*.9)
        self.assertLess(bed.intersection(path).area, 1e-8)
        self.assertGreater(len(bed.exterior.coords), len(notch.exterior.coords))
        self.assertFalse(sh.covers(bed, sh.Point(0, 0)))

    def test_open_patio_and_front_path_keep_clearances(self):
        # A simplified plot with the same driveway, gate and front/rear conflicts
        # as the survey. A patio must occupy the back of the house only.
        footprint = sh.box(64, 30, 80, 41)
        drive = sh.box(64, 41, 69, 53)
        walk = sh.box(42, 52, 94, 64)
        door = sh.box(71.45, 41, 72.55, 52)
        gate = sh.box(74.5, 41, 76.5, 47)
        fence = sh.box(62, 22, 86, 22.45)
        protected = sh.box(42, 15, 63, 50)
        house = dict(id=gardens.PATH, at=[72, 35.5], entry=[72, 41], facing=[0, 1],
                     finish="cream", profile="Ranch")
        ctx = dict(index=[house], buildings=[dict(outline=footprint.exterior.coords[:],
                   area=footprint.area, use="house")], drives=[drive, door], walk=walk,
                   home=protected, footprints=footprint, _fence_area=gate.union(fence), canopy=[],
                   reflectance=lambda _: 150, height=lambda *_: 0., out=DISTRICT,
                   read=lambda _: {"surfaces": {"yardSage": []}})
        yards.gardens(ctx)
        plan = ctx["_gardens"]
        self.assertGreater(house["garden"]["front"], 0)
        self.assertGreater(house["garden"]["rear"], 0)
        self.assertEqual(house["garden"]["walk"], "concrete")
        self.assertEqual(house["garden"]["patio"], "saltillo")
        paved = sh.union_all(ctx["drives"])
        hardscape = []
        remainder = yards.split_paving(ctx, paved, hardscape)
        self.assert_partition(paved, [remainder, *(g for _, g, _ in hardscape)])
        self.assertTrue(remainder.covers(door) and remainder.covers(drive))
        for _, slab, bias in hardscape:
            self.assertEqual(bias, 0.)
            self.assertLess(slab.bounds[3], footprint.bounds[1])
        blocked = sh.union_all([footprint, walk, protected, gate, fence, paved])
        for bed, *_ in plan.beds:
            self.assertTrue(bed.disjoint(blocked))
        screens = [b for b, *_, kind in plan.beds if kind == "bank"]
        self.assertEqual(len(screens), 1)
        self.assertLess(screens[0].distance(fence), 1.)
        self.assertGreater(screens[0].area, 12.)
        for pos, *_ in plan.boxes:
            self.assertGreater(blocked.distance(sh.Point(pos)), .39)


class DistrictAccess(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.houses = read(DISTRICT / "WorldCells.json")["buildings"]

    def test_surveyed_features_and_protected_lot(self):
        plots = {h["id"]: h["garden"] for h in self.houses if "garden" in h}
        self.assertFalse(any("garden" in h for h in self.houses if h["profile"].startswith("Walter")))
        self.assertEqual(plots[gardens.TURF]["rearSurface"], "yardSage")
        self.assertGreater(plots[gardens.ARROYO]["wash"], 0)
        self.assertIn("patio", plots[gardens.PATIO])
        self.assertEqual(plots[gardens.PATH]["walk"], "concrete")
        for feature in plots.values():
            self.assertEqual(feature["status"], "Inferred")
            if "front" in feature or "rear" in feature:
                self.assertGreater(feature["plants"], 0)

    def test_all_driveways_stay_paved_in_the_player_grid(self):
        # Independently check every half-metre sample inside a driveway. Skip
        # its outer 35 cm to avoid edge ties in the rounded registry vertices.
        with PACKED.open("rb") as src:
            magic, extent, _ = struct.unpack("<4sii", src.read(12))
            self.assertEqual((magic, extent), (b"ABQ1", 300))
            width = 4*extent+1
            src.seek(4*width**2, 1)
            mask = np.frombuffer(src.read(width**2), "u1").reshape(width, width)
        self.assertEqual(set(np.unique(mask)), {0, 1, 2})
        drives = [h for h in self.houses if "driveway" in h]
        self.assertTrue(drives)
        for h in drives:
            with self.subTest(building=h["id"]):
                inside = sh.Polygon(h["driveway"]).buffer(-.35)
                self.assertFalse(inside.is_empty)
                x0, z0, x1, z1 = inside.bounds
                x, z = np.mgrid[int(2*x0)-1:int(2*x1)+2, int(2*z0)-1:int(2*z1)+2]
                selects = sh.contains_xy(inside, x/2, z/2)
                self.assertTrue(selects.any())
                cover = mask[2*extent+z[selects], 2*extent+x[selects]]
                self.assertTrue(np.all(cover > 0), "Garden soil on a driveway")
