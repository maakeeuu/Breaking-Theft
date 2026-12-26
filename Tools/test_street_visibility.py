"""Offline regression for camera depth in the baked and regenerated street scene."""
from itertools import product
from math import dist
from pathlib import Path
import re
import unittest


ROOT = Path(__file__).resolve().parents[1]


def main_camera_far(scene):
    docs = re.split(r"^--- !u!", scene, flags=re.MULTILINE)
    main_ids = {d.splitlines()[0].split("&")[1] for d in docs
                if d.startswith("1 &") and "  m_TagString: MainCamera\n" in d}
    cameras = [d for d in docs if d.startswith("20 &") and
               any(f"  m_GameObject: {{fileID: {key}}}\n" in d for key in main_ids)]
    if len(cameras) != 1:
        raise ValueError(f"expected exactly one MainCamera, found {len(cameras)}")
    return float(re.search(r"^  far clip plane: ([\d.]+)$", cameras[0], re.M)[1])


class StreetVisibility(unittest.TestCase):
    def test_baked_and_regenerated_camera_cover_drive(self):
        scene = (ROOT / "Albuquerque/Assets/WhiteResidence.unity").read_text()
        generator = (ROOT / "Albuquerque/Assets/Editor/Residence.cs").read_text()
        baked = main_camera_far(scene)
        generated = float(re.search(r"\bcam\.farClipPlane\s*=\s*([\d.]+)", generator)[1])
        self.assertEqual(baked, generated, "recreating the scene must preserve the camera range")

        # Conservative envelopes, not a graphics benchmark. The player can drive
        # from -45 to +50 (Street.cs); the drive lane reaches z=-7.79. Include
        # gravel down to -80, the far poles and the flanking houses (front.py,
        # aztek.py). Depth along any view direction is <= Euclidean distance.
        pivots = list(product((-45, 50), (.8, 1), (-27.9, -7.79)))
        scenery = list(product((-65.1, 66.2), (-.4, 12.5), (-80.1, 27.1)))
        longest = max(dist(a, b) for a in pivots for b in scenery)
        chase_boom = 6.55 + .76  # Car.View: furthest third-person camera
        self.assertGreater(baked, longest + chase_boom,
                           "the far plane clips authored scenery on the car route")


if __name__ == "__main__":
    unittest.main()
