"""Validate the shipped quarter-panes independently of the generation code."""
from collections import Counter, defaultdict
import gzip
import math
import struct
import unittest
from house_openings import ART, groups

OUT = ART.parent / 'Interface/Resources/NM/HousePanes.abq'
SOURCES = {'BronzeGlass': 4, 'Shell__BronzeGlass': 6,
           'Outside__BronzeGlass': 1, 'Ensuite__Sheer': 1}
EPS = 1e-5


def read():
    with gzip.open(OUT, 'rb') as f:
        def uint():
            return struct.unpack('<I', f.read(4))[0]
        for _ in range(uint()):
            name = f.read(uint()).decode()
            nv, ni = uint(), uint()
            yield name, list(struct.iter_unpack('<8f', f.read(32 * nv))), list(struct.iter_unpack('<3I', f.read(4 * ni)))
        if f.read(1):
            raise ValueError('Trailing bytes in window archive')


def bounds(points):
    return tuple(min(p[i] for p in points) for i in range(3)), tuple(max(p[i] for p in points) for i in range(3))


def original_boxes(vertices, triangles):
    # Recover original disconnected cuboids from triangle connectivity, welding
    # only identical positions (the archived artist's hard edges split vertices).
    positions = [v[:3] for v in vertices]
    parent = {p: p for p in positions}

    def find(p):
        while parent[p] != p:
            parent[p] = parent[parent[p]]
            p = parent[p]
        return p

    for a, b, c in triangles:
        r = find(positions[a])
        parent[find(positions[b])] = r
        parent[find(positions[c])] = r
    pieces = defaultdict(set)
    for p in parent:
        pieces[find(p)].add(p)
    if any(len(part) != 8 for part in pieces.values()):
        raise ValueError('Original glazing is no longer a collection of cuboids')
    return sorted(bounds(part) for part in pieces.values())


def same_bounds(a, b):
    return all(abs(x-y) <= EPS for av, bv in zip(a, b) for x, y in zip(av, bv))


def quarter(box, suffix):
    lo, hi = map(list, box)
    thin = min(range(3), key=lambda k: hi[k]-lo[k])
    broad = [k for k in range(3) if k != thin]
    row, col = divmod('ABCD'.index(suffix), 2)
    for axis, half in zip(broad, (col, row)):
        mid = (lo[axis]+hi[axis]) * .5
        if half == 0:
            hi[axis] = mid
        else:
            lo[axis] = mid
    return tuple(lo), tuple(hi)


def sub(a, b):
    return tuple(x-y for x, y in zip(a, b))


def cross(a, b):
    return (a[1]*b[2]-a[2]*b[1], a[2]*b[0]-a[0]*b[2], a[0]*b[1]-a[1]*b[0])


def dot(a, b):
    return sum(x*y for x, y in zip(a, b))


class BreakableHouseWindows(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.panes = list(read())
        cls.originals = {n: original_boxes(v, t) for n, v, t in groups(SOURCES)}

    def test_quarters_cover_each_original_box_without_changing_its_bounds(self):
        counts, logical, coverage = Counter(), defaultdict(list), defaultdict(list)
        self.assertEqual(len(self.panes), 48)
        for group, n in SOURCES.items():
            self.assertEqual(len(self.originals[group]), n)
        for name, vertices, triangles in self.panes:
            group, section = name.split('@')
            opening, suffix = section.rsplit('_', 1)
            self.assertIn(suffix, 'ABCD')
            self.assertEqual(len(triangles), 12, name)
            points = {p[:3] for p in vertices}
            self.assertEqual(len(points), 8, name)
            piece = bounds(points)
            dims = [piece[1][k]-piece[0][k] for k in range(3)]
            axis = dims.index(min(dims))
            self.assertIn(axis, (0, 2), name)
            self.assertTrue(.005 < dims[axis] < .04, name)
            matches = [i for i, original in enumerate(self.originals[group])
                       if same_bounds(quarter(original, suffix), piece)]
            self.assertEqual(len(matches), 1, name)
            counts[group] += 1
            logical[section].append(group)
            coverage[(group, matches[0])].append((opening, suffix))
        self.assertEqual(dict(counts), {g: 4*n for g, n in SOURCES.items()})
        for owner, sections in coverage.items():
            self.assertEqual(len({name for name, _ in sections}), 1, owner)
            self.assertCountEqual([suffix for _, suffix in sections], 'ABCD', owner)
        self.assertEqual(len(coverage), sum(SOURCES.values()))
        self.assertEqual(len(logical), 44)
        for suffix in 'ABCD':
            self.assertCountEqual(logical['BedroomWest_'+suffix],
                                  ['Outside__BronzeGlass', 'Shell__BronzeGlass'])
        self.assertEqual(sum(len(v) == 2 for v in logical.values()), 4)

    def test_each_triangle_has_an_outward_matching_normal_and_nondegenerate_uv(self):
        for name, vertices, triangles in self.panes:
            lo, hi = bounds([v[:3] for v in vertices])
            orientations = Counter()
            self.assertEqual(len(vertices), 24, name)
            for tri in triangles:
                a, b, c = (vertices[i] for i in tri)
                normals = [v[3:6] for v in (a, b, c)]
                n = normals[0]
                self.assertEqual(normals, [n]*3, name)
                axis = max(range(3), key=lambda k: abs(n[k]))
                sign = 1 if n[axis] > 0 else -1
                self.assertEqual(n, tuple(sign if k == axis else 0 for k in range(3)), name)
                plane = hi[axis] if sign > 0 else lo[axis]
                self.assertTrue(all(abs(v[axis]-plane) <= EPS for v in (a,b,c)),
                                f'{name}: normal must point away from the cuboid')
                self.assertGreater(dot(cross(sub(b[:3], a[:3]), sub(c[:3], a[:3])), n), 1e-8,
                                   f'{name}: triangle winding must match the original ABQ archive')
                u, v = sub(b[6:], a[6:]), sub(c[6:], a[6:])
                self.assertGreater(abs(u[0]*v[1]-u[1]*v[0]), 1e-6,
                                   f'{name}: collapsed UV island')
                orientations[(axis, sign)] += 1
            self.assertEqual(orientations, Counter({(axis, sign): 2 for axis in range(3) for sign in (-1, 1)}), name)

    def test_live_dispatch(self):
        gun = (ART.parent/'Game/Revolver.cs').read_text(encoding='utf-8-sig')
        for required in ('windows.TryBreak(hit.house', 'glass.TryBreak(hit.house)', 'hit.vehicleOwner.StrikeSurface(hit.car'):
            self.assertIn(required, gun)

    def test_player_probe_targets_a_real_quarter_not_a_removed_whole_pane(self):
        src = (ART.parent/'Game/HouseWindowProbe.cs').read_text(encoding='utf-8-sig')
        self.assertIn('"HouseWindow_"+opening+"_"', src)
        self.assertIn('Target quarter', src)
