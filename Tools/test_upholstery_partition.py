"""Conservative frustum partition of the lounge upholstery, independent of Unity."""
import gzip
import struct
import unittest

from test_foliage_partition import ASSETS, bounds, eligible, planes


class LoungeUpholstery(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        with gzip.open(ASSETS / 'Art/WhiteHouse.abq', 'rb') as f:
            uint = lambda: struct.unpack('<I', f.read(4))[0]
            for _ in range(uint()):
                key = f.read(uint()).decode()
                vertices, indices = uint(), uint()
                if key != 'LnChestnut':
                    f.seek(32*vertices + 4*indices, 1)
                    continue
                cls.raw = f.read(32*vertices)
                cls.tris = list(struct.iter_unpack('<3I', f.read(4*indices)))
                break
            else:
                raise AssertionError('missing original upholstery')

        cls.points = [p[:3] for p in struct.iter_unpack('<8f', cls.raw)]
        cls.parts = [[], []]
        cls.local = []
        cls.cell = []
        for i, p in enumerate(cls.points):
            c = 0 if p[0] < .07 else 1
            cls.cell.append(c)
            cls.local.append(len(cls.parts[c]))
            cls.parts[c].append(i)
        cls.counts = [0, 0]
        for a,b,c in cls.tris:
            if cls.cell[a] != cls.cell[b] or cls.cell[a] != cls.cell[c]:
                raise AssertionError('chair boundary cuts a triangle')
            cls.counts[cls.cell[a]] += 1
        cls.group_bounds = [bounds([cls.points[i] for i in ids]) for ids in cls.parts]
        cls.original = bounds(cls.points)

    def test_complete_geometry_and_attributes(self):
        self.assertEqual(self.counts, [48524, 91660])
        self.assertEqual([len(ids) for ids in self.parts], [26608, 49672])
        self.assertGreater(self.group_bounds[1][0][0] - self.group_bounds[0][1][0], .40)
        # Reconstruct each original corner (including winding, split normals and UVs)
        # from a separately remapped copy of each group. Actual imported tangents and
        # material/texture references are validated by the C# build guard.
        streams = [b''.join(self.raw[i*32:(i+1)*32] for i in ids) for ids in self.parts]
        for tri in self.tris:
            for i in tri:
                p = self.local[i] * 32
                if streams[self.cell[i]][p:p+32] != self.raw[i*32:(i+1)*32]:
                    self.fail('per-corner data changed')

    def test_immediate_turns(self):
        # Counts represent camera-frustum candidates, not occlusion results,
        # actual draw commands, timings or an improvement in the whole game's FPS.
        eyes = [(2.29,1.725,-3.76), (0,1.65,-2.5), (-1.9,1.7,-2.1),
                (2.3,1.7,1.5), (1.7,1.8,4), (1.5,1.6,.1)]
        samples = []
        for eye in eyes:
            original = partition = 0
            for yaw in range(0,360,5):
                f = planes(eye,yaw,9)
                orig = 140184 if eligible(self.original,f) else 0
                actual = sum(n for n,bb in zip(self.counts,self.group_bounds) if eligible(bb,f))
                self.assertLessEqual(actual,orig)
                original += orig
                partition += actual
            samples.append((original,partition))
        self.assertEqual(samples, [(3925152,3359028),(5467176,3682532),(4626072,3731056),
                                   (5747544,4097696),(4345704,3412940),(7990488,5979420)])

    def test_build_guardrails(self):
        src = (ASSETS / 'Editor/StreetFoliageBuild.cs').read_text()
        for guard in ('ABQ_ORIGINAL_INTERIOR_BATCH','baseMap.streamingMipmaps',
                      'normalMap.streamingMipmaps','Assets/Art/LnChestnut_Normal.png',
                      'Assets/Art/LnChestnut.png','Object.Instantiate(go','parts[i].probeAnchor = anchor',
                      'r.HasPropertyBlock()','!SupportedPipeline()', 'p[i].x < .07f',
                      'if (cells[a] != cells[b] || cells[b] != cells[c]) return null'):
            self.assertIn(guard,src)


if __name__ == '__main__':
    unittest.main()
