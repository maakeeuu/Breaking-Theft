"""Read-only checks for the Piermont crown generator and the exported HDRP cards."""
from collections import defaultdict
import gzip
import io
import json
from pathlib import Path
import struct
import unittest
from unittest.mock import patch

import numpy as np

import foliage


DISTRICT = Path(__file__).resolve().parents[1] / "District"
PACKED = DISTRICT.parents[2] / "Albuquerque/Assets/World/Piermont/Resources/Piermont.bytes"
LAYERS = ("far", "mid", "near")
PIGMENTS = {"bough", "boughSage", "boughNeedle", "boughRed"}


def sample_tree(tree, sectors, grade):
    """Keep the original quad order and trunk anchors without running bake.py."""
    fans, trunks = defaultdict(list), []

    def quad(band, key, a, b, c, d):
        if key in PIGMENTS:
            fans[band].extend((a, b, c, d))

    def cylinder(a, b, r1, r2, material, band, sides):
        if band == "solid":
            trunks.append((a, b))

    with patch.multiple(foliage, create=True, bake={"height": lambda x, z: grade},
                        quad=quad, cylinder=cylinder):
        foliage.tree(tree, sectors)
    return fans, trunks


class Canopy(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        ids = set(json.loads((DISTRICT/"WorldCells.json").read_bytes())["trees"])
        shapes = json.loads((DISTRICT/"CrownShapes.json").read_bytes())
        cls.trees = [(t, shapes.get(t["id"], {}).get("sectors"))
                     for t in json.loads((DISTRICT/"Canopy.json").read_bytes()) if t["id"] in ids]
        if not ids or {t["id"] for t, _ in cls.trees} != ids:
            raise AssertionError("Missing tree positions for the exported district")

    def test_roots_and_detail_envelopes(self):
        # Measure the full rectangles including transparent corners. These
        # guardrails check gross scale and LOD jumps, not the species or age.
        grade = 2.75
        for tree, sectors in self.trees:
            fans, trunks = sample_tree(tree, sectors, grade)
            self.assertEqual(len(trunks), 1)
            root, end = trunks[0]
            self.assertLess(root[1], grade)
            self.assertGreater(end[1], grade)
            for x, _, z in (root, end):
                self.assertEqual([x,z], tree["at"])
            counts = [len(fans[band]) for band in LAYERS]
            self.assertTrue(0 < counts[0] < counts[1] < counts[2], tree["id"])
            tops = []
            for band in LAYERS:
                v = np.asarray(fans[band])
                radius = np.linalg.norm(v[:,[0,2]]-tree["at"], axis=1).max()
                self.assertTrue(.65 < radius/tree["r"] < 1.4, (tree["id"], band))
                self.assertGreater(v[:,1].min(), grade)
                tops.append((v[:,1].max()-root[1])/tree["h"])
            self.assertTrue(min(tops) > .85 and max(tops) < 1.15, tree["id"])
            self.assertLess(max(tops)-min(tops), .12, tree["id"])

    def test_repeatable_fans_after_a_different_tree(self):
        first = sample_tree(*self.trees[0], -3.)
        sample_tree(*self.trees[-1], 6.)
        self.assertEqual(sample_tree(*self.trees[0], -3.), first)

    def test_packed_atlas_quads(self):
        # packbuf filters triangles individually. Verify the bytes Unity
        # actually reads still have complete a,b,c / a,c,d pairs per material.
        seen, layers = set(), set()
        with PACKED.open("rb") as stream:
            magic, extent, cells = struct.unpack("<4sii", stream.read(12))
            self.assertEqual(magic, b"ABQ1")
            stream.seek(5*(4*extent+1)**2, 1)
            for _ in range(cells):
                cell = struct.unpack("<ii", stream.read(8))
                for band in ("ground", "solid", "base", *LAYERS):
                    size, = struct.unpack("<i", stream.read(4))
                    if band in ("ground", "solid"):
                        stream.seek(size, 1)
                        continue
                    mesh = io.BytesIO(gzip.decompress(stream.read(size)))
                    groups, = struct.unpack("<i", mesh.read(4))
                    for _ in range(groups):
                        key = mesh.read(mesh.read(1)[0]).decode()
                        count, = struct.unpack("<i", mesh.read(4))
                        if key not in PIGMENTS:
                            mesh.seek(count*12, 1)
                            continue
                        seen.add(key)
                        layers.add(band)
                        label = (cell, band, key)
                        self.assertEqual(count % 6, 0, label)
                        q = np.frombuffer(mesh.read(count*12), "<f4").reshape(-1,6,3)
                        self.assertTrue(np.isfinite(q).all(), label)
                        self.assertTrue(np.array_equal(q[:,0], q[:,3]), label)
                        self.assertTrue(np.array_equal(q[:,2], q[:,4]), label)
                        normals = np.cross(q[:,[1,4]]-q[:,[0,3]], q[:,[2,5]]-q[:,[0,3]])
                        self.assertTrue((np.sum(normals**2, axis=2) > 1e-13).all(), label)
                        self.assertTrue((np.sum(normals[:,0]*normals[:,1], axis=1)>0).all(), label)
        self.assertEqual(seen, PIGMENTS)
        self.assertEqual(layers, {"base", *LAYERS})


if __name__ == "__main__":
    unittest.main()
