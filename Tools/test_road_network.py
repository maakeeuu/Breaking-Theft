"""Focused static contracts for the 25 km² road skeleton.

This test stays offline. It verifies the changed source only and does not claim
that the final road layout is a finished Albuquerque map.
"""
from pathlib import Path
import re
import unittest


ROOT = Path(__file__).resolve().parents[1]
ROAD = ROOT / "Albuquerque/Assets/Game/RoadNetwork.cs"
STREET = ROOT / "Albuquerque/Assets/Game/Street.cs"


class RoadNetworkContracts(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.road = ROAD.read_text(encoding="utf-8")
        cls.street = STREET.read_text(encoding="utf-8")

    def test_world_is_exactly_ten_by_ten_2500m_tiles(self):
        self.assertRegex(self.road, r"const float Limit\s*=\s*12500f")
        self.assertRegex(self.road, r"const float Tile\s*=\s*2500f")
        self.assertIn("for (int ix = 0; ix < 10; ix++)", self.road)
        self.assertIn("for (int iz = 0; iz < 10; iz++)", self.road)
        self.assertIn("ix * Tile - Limit", self.road)
        self.assertIn("iz * Tile - Limit", self.road)

    def test_road_mesh_is_tessellated_and_tile_seams_are_owned_once(self):
        self.assertRegex(self.road, r"const float MaxSegment\s*=\s*200f")
        self.assertIn("const float Cell=200f", self.street)
        self.assertIn("line.width + ShoulderExtraWidth, Surface + .002f", self.road)
        self.assertNotIn("AddComponent<BoxCollider>", self.road)
        self.assertNotIn("AddComponent<MeshCollider>", self.road)
        self.assertIn("GroundHeight = -.05f", self.road)
        self.assertIn("AddStrip(vertical, coordinate", self.road)
        self.assertIn("line.coordinate == z1 && iz != 9", self.road)
        self.assertIn("line.coordinate == x1 && ix != 9", self.road)
        self.assertIn("CreateSurface($\"Road asphalt {ix},{iz}\"", self.road)

    def test_authored_street_and_residence_keep_ownership(self):
        for token in (
            "OldStreetMinX", "OldStreetMaxX", "OldStreetMinZ", "OldStreetMaxZ",
            "Split(ranges, OldStreetMinX, OldStreetMaxX)",
            "Split(ranges, OldStreetMinZ, OldStreetMaxZ)",
            "BlockMinX", "BlockMaxX", "BlockMinZ", "BlockMaxZ",
        ):
            self.assertIn(token, self.road)
        self.assertIn("if(RoadNetwork.TryHeight(p,out var roadHeight))return roadHeight;", self.street)
        self.assertIn("roads=new RoadNetwork();", self.street)
        self.assertIn("roads?.Dispose();", self.street)

    def test_grid_has_major_and_local_lines(self):
        # The first slice uses explicit route segments. This catches accidental
        # reintroduction of an unbounded square grid with no real connections.
        self.assertIn("Add(-1800f, -2500f, 330f, 14f, true)", self.road)
        self.assertIn("Add(330f, -1800f, 430f, 14f, true)", self.road)
        self.assertIn("Add(-12200f, -11150f, -3855f, 14f, true)", self.road)
        self.assertIn("Add(-10550f, -4050f, -3650f, 8f, false)", self.road)


if __name__ == "__main__":
    unittest.main()
