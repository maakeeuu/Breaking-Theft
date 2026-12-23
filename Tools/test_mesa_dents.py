"""Offline audit of the actual authored collision-dent targets (no Unity install).

For the playing build, also run the opt-in -abqTest -abqCar -abqDamage route.
These asset checks are not a frame-time benchmark or a substitute for that route.
"""
import gzip
import math
from pathlib import Path
import re
import struct
import unittest


ROOT = Path(__file__).resolve().parents[1]
GAME = ROOT / "Albuquerque/Assets/Game"
ARCHIVE = ROOT / "Albuquerque/Assets/Interface/Resources/NM/Mesa.abq"


def read_shells():
    code = (GAME / "MesaDents.cs").read_text(encoding="utf-8-sig")
    selection = re.search(r"if\(finish is not \((.*?)\)\)return;", code, re.S).group(1)
    finishes = set(re.findall(r'"([^"]+)"', selection))
    shells = {}
    with gzip.open(ARCHIVE, "rb") as stream:
        read_int = lambda: struct.unpack("<i", stream.read(4))[0]
        for _ in range(read_int()):
            name = stream.read(read_int()).decode()
            section, finish = name.split("__", 1)
            n, m = read_int(), read_int()
            coords = stream.read(n * 32)
            stream.read(4 * m)
            if section not in {"Body", "Door"} or finish not in finishes:
                continue
            # The aztek importer stores the driver door relative to its hinge.
            offset = (-.865, 0, .926) if section == "Door" else (0, 0, 0)
            shells[name] = [tuple(x + offset[i] for i, x in enumerate(v[:3]))
                            for v in struct.iter_unpack("<8f", coords)]
    return code, shells


class DentAssets(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.code, cls.shells = read_shells()

    def test_registration_budget_covers_real_meshes(self):
        def limit(key):
            return int(re.search(key + r"=(\d+)", self.code).group(1))
        self.assertIn("Body__Pearl", self.shells)
        self.assertIn("Door__Pearl", self.shells)
        self.assertNotIn("Body__Windshield", self.shells)
        self.assertNotIn("Door__Windshield", self.shells)
        self.assertLessEqual(len(self.shells), limit("MaxParts"))
        self.assertLessEqual(max(map(len, self.shells.values())), limit("MaxPartVertices"))
        self.assertLessEqual(sum(map(len, self.shells.values())), limit("MaxTotalVertices"))

    def test_contact_marks_actual_panels_not_opposite_body(self):
        # Quarter-strength collision at four distinct sides of the actual mesh.
        strength = .25
        radius = .48 + (.94-.48)*strength
        peak = .048 + (.238-.048)*strength
        for shell, point in (("Body__Pearl", (.35,.69,2.26)), ("Body__Trim", (0,.67,-2.25)),
                             ("Body__Pearl", (.93,.75,.35)), ("Door__Pearl", (-.93,.75,.34))):
            points = self.shells[shell]
            depths = [peak * max(0, 1-math.dist(point, v)**2 / radius**2)**2 for v in points]
            self.assertGreater(max(depths), .015, shell)
            self.assertTrue(any(x == 0 for x in depths), shell)
            self.assertTrue(all(d == 0 for d, v in zip(depths, points) if math.dist(v,point) >= radius))
            self.assertLessEqual(max(depths), peak)

    def test_shading_transform_has_no_singularities(self):
        # Maximum radial derivative of peak*(1-r*r/R*R)^2 is
        # 8*peak/(3*sqrt(3)*R); every local lighting frame stays invertible.
        for t in (0, .25, .5, .75, 1):
            slope = 8*(.048+(.238-.048)*t)/(3*math.sqrt(3)*(.48+(.94-.48)*t))
            self.assertLess(slope, 1)


if __name__ == "__main__":
    unittest.main()
