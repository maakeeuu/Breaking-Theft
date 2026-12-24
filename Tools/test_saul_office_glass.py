"""Audit the office prefab wiring; runtime interaction is covered by the Unity player probe."""
import re
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
ASSETS = ROOT / "Albuquerque/Assets"
GAME = ASSETS / "Game"
PREFAB = ASSETS / "Resources/Landmarks/SaulOffice.prefab"


def docs(text):
    return {int(i): (int(t), src) for t, i, src in
            re.findall(r"^--- !u!(\d+) &(-?\d+)\r?\n(.*?)(?=^--- !u!|\Z)", text, re.M | re.S)}


def ref(src, field):
    return int(re.search(rf"^  {field}: {{fileID: (-?\d+)}}", src, re.M).group(1))


class OfficeGlassAuthoring(unittest.TestCase):
    def test_exact_independent_baked_refs(self):
        guid = re.search(r"guid: (\w+)", (GAME/"SaulOfficePane.cs.meta").read_text()).group(1)
        data = docs(PREFAB.read_text(encoding="utf-8"))
        marks = [s for t,s in data.values() if t == 114 and "guid: " + guid + "," in s]
        self.assertGreater(len(marks), 1, "bake the office with per-section markers")
        claimed = set()
        lettered = 0
        for src in marks:
            query, movement, glass = (ref(src, f) for f in ("query", "movement", "glass"))
            self.assertEqual((data[query][0], data[movement][0], data[glass][0]), (65, 65, 23))
            query_object = ref(data[query][1], "m_GameObject")
            self.assertEqual(query_object, ref(src, "m_GameObject"))
            self.assertIn("  m_Layer: 30\n", data[query_object][1])
            self.assertNotEqual(query_object, ref(data[movement][1], "m_GameObject"))
            self.assertNotIn("  m_Layer: 30\n", data[ref(data[movement][1], "m_GameObject")][1])
            self.assertIn("  m_IsTrigger: 0\n", data[query][1])
            labels = re.search(r"^  lettering:(?: \[\]|\n((?:  - \{fileID: \d+\}\n)+))", src, re.M)
            self.assertIsNotNone(labels)
            decals = [int(x) for x in re.findall(r"fileID: (\d+)", labels.group(1) or "")]
            lettered += bool(decals)
            local = [query, movement, glass] + decals
            self.assertEqual(len(local), len(set(local)))
            self.assertTrue(claimed.isdisjoint(local), "a shared reference would break a neighbor")
            claimed.update(local)
            for d in decals:
                self.assertEqual(data[d][0], 23)
        self.assertGreater(lettered, 0, "lettering must follow the glass on the sections that carry it")


if __name__ == "__main__":
    unittest.main()
