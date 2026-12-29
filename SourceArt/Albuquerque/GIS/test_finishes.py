"""Check the material inputs shipped with Piermont, independent of Unity."""
from pathlib import Path
import re
import unittest

import numpy as np
from PIL import Image


ROOT = Path(__file__).resolve().parents[3] / "Albuquerque/Assets/World/Piermont"
SURFACES = {
    "slab": "concrete_pavement_02",
    "road": "asphalt_03",
    "block": "concrete_brick_wall_001",
    "render": "beige_wall_002",
    "terracotta": "roof_tiles",
}


class Finishes(unittest.TestCase):
    def test_surface_maps_and_channels(self):
        asset = (ROOT / "Resources/PiermontFinishes.asset").read_text(encoding="utf-8")
        seen = set()
        for field, tile in SURFACES.items():
            shape = None
            for key, suffix in (("Color", "diff*_2k"), ("Normal", "nor_gl_2k"), ("Mask", "arm_1k")):
                with self.subTest(field=field, key=key):
                    path, = ROOT.glob(tile+"_"+suffix+".jpg")
                    meta = Path(str(path)+".meta").read_text(encoding="utf-8")
                    guid = re.search(r"^guid: ([a-f0-9]{32})$", meta, re.M)[1]
                    self.assertNotIn(guid, seen)
                    seen.add(guid)
                    self.assertIn(field+key+": {fileID: 2800000, guid: "+guid+", type: 3}", asset)
                    self.assertIn("enableMipMap: 1", meta)
                    self.assertIn("sRGBTexture: "+str(int(key == "Color")), meta)
                    self.assertIn("textureType: "+str(int(key == "Normal")), meta)
                    with Image.open(path) as img:
                        if key == "Color":
                            shape = img.size
                            self.assertEqual(img.width, 2048)
                        if key == "Normal":
                            self.assertEqual(shape, img.size)
                            self.assertIn("flipGreenChannel: 0", meta)
                            self.assertGreater(np.asarray(img)[::16,::16,2].mean(), 185)
                        if key == "Mask":
                            self.assertEqual(shape, (2*img.width, 2*img.height))
                            # Unity importer selectors are packed low channel first.
                            swizzle = int(re.search(r"swizzle: ([0-9]+)", meta)[1])
                            self.assertEqual(list(swizzle.to_bytes(4, "little")), [8, 0, 9, 5])
                            self.assertIn("alphaUsage: 1", meta)
                            self.assertIn("textureFormat: 25", meta.split("buildTarget: Standalone")[1])

    def test_branch_tiles_keep_gaps_and_detail(self):
        with Image.open(ROOT / "PiermontBoughs.png") as atlas:
            self.assertEqual(atlas.size, (2048, 2048))
            alpha = np.asarray(atlas)[:, :, 3]
            for row in np.vsplit(alpha, 2):
                for tile in np.hsplit(row, 2):
                    self.assertGreater((tile > 81).mean(), .20)
                    self.assertLess((tile > 81).mean(), .60)
                    self.assertEqual(tile[:16, :].max(), 0)
                    self.assertEqual(tile[-16:, :].max(), 0)
                    self.assertEqual(tile[:, :16].max(), 0)
                    self.assertEqual(tile[:, -16:].max(), 0)
