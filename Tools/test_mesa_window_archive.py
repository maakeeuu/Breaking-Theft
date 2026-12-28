"""Asset-side contract for the nine independent Mesa window panes (no Unity install).

Verifies geometry IDs independently of Unity's optional mesh.Optimize ordering.
These tests do NOT assert player presentation, HDRP behavior, or game interaction.
"""
import gzip
import math
from pathlib import Path
import random
import struct
import unittest

ARCHIVE = Path(__file__).resolve().parents[1] / 'Albuquerque/Assets/Interface/Resources/NM/Mesa.abq'
# (face count, unique vertex count, lateral side [-1 L / 1 R / 0 centre or local driver door])
EXPECTED = {
    'Body__Windshield': [(15, 16, 1), (192, 125, 0)],
    'Door__Windshield': [(15, 16, 0)],
    'Body__DarkGlass': [(12, 13, -1), (12, 13, 1)],
    'Body__RearGlass': [(12, 13, -1), (12, 13, 1)],
    'Liftglass__RearGlass': [(96, 75, 0), (144, 100, 0)],
}
NOT_WINDOW = {'Body__Reflect', 'Door__Reflect', 'Cabin__CabGlass', 'Body__GlassRib'}


def archive():
    records = {}
    seen = set()
    with gzip.open(ARCHIVE, 'rb') as f:
        u32 = lambda: struct.unpack('<I', f.read(4))[0]
        for _ in range(u32()):
            name = f.read(u32()).decode('utf-8')
            nv, ni = u32(), u32()
            seen.add(name)
            if name not in EXPECTED:
                f.seek(nv * 32 + ni * 4, 1)
                continue
            assert name not in records, 'duplicate archive key'
            assert ni % 3 == 0
            vertices = list(struct.iter_unpack('<8f', f.read(nv * 32)))
            triangles = list(struct.iter_unpack('<3I', f.read(ni * 4)))
            records[name] = (vertices, triangles)
    return records, seen


def components(vertices, triangles):
    # Topology, not triangle order, UV values, or a spatial threshold.
    parents = list(range(len(vertices)))
    def root(i):
        while i != parents[i]:
            parents[i] = parents[parents[i]]
            i = parents[i]
        return i
    for a,b,c in triangles:
        parents[root(b)] = root(a)
        parents[root(c)] = root(a)
    groups = {}
    for tri in triangles:
        groups.setdefault(root(tri[0]), []).append(tri)
    return list(groups.values())


def identity(vertices, triangles):
    ids = {i for tri in triangles for i in tri}
    x = sum(vertices[i][0] for i in ids) / len(ids)
    side = -1 if x < -.5 else 1 if x > .5 else 0
    return len(triangles), len(ids), side


class MesaWindowArchive(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.records, cls.seen = archive()

    def test_authored_panes_and_non_windows(self):
        self.assertEqual(self.records.keys(), EXPECTED.keys())
        self.assertTrue(NOT_WINDOW.issubset(self.seen))
        total = 0
        for key,(verts,tris) in self.records.items():
            groups = components(verts,tris)
            self.assertEqual(sorted(identity(verts, g) for g in groups), EXPECTED[key])
            total += len(groups)
            self.assertEqual(sum(len(g) for g in groups), len(tris))
        self.assertEqual(total,9)

    def test_vertex_and_triangle_permutation(self):
        rng = random.Random(7141)
        for key,(verts,tris) in self.records.items():
            perm = list(range(len(verts)))
            rng.shuffle(perm)
            new_verts = [None] * len(verts)
            for i,j in enumerate(perm):
                new_verts[j] = verts[i]
            remapped = [tuple(perm[i] for i in tri) for tri in tris]
            rng.shuffle(remapped)
            self.assertEqual(sorted(identity(new_verts,g) for g in components(new_verts, remapped)), EXPECTED[key])

    def test_normals_match_corrected_winding(self):
        count = 0
        for verts,triangles in self.records.values():
            for tri in triangles:
                a,b,c = (verts[i] for i in tri)
                e = [b[i]-a[i] for i in range(3)]
                f = [c[i]-a[i] for i in range(3)]
                n = (e[1]*f[2]-e[2]*f[1], e[2]*f[0]-e[0]*f[2], e[0]*f[1]-e[1]*f[0])
                length = math.sqrt(sum(x*x for x in n))
                self.assertGreater(length, 1e-10)
                for v in (a,b,c):
                    self.assertGreater(sum(n[i]*v[3+i] for i in range(3)) / length, .99)
                count += 1
        self.assertEqual(count,510)


if __name__ == '__main__':
    unittest.main()
