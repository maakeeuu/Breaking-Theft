"""Actual steering/road-load/drift contracts; last-generation 1.8g assist is not a goal."""
import unittest
try:
    from .vehicle_weight_contracts import run
except ImportError:
    from vehicle_weight_contracts import run
class Handling(unittest.TestCase):
    def test_steering_collision_and_suspension(self): self.assertIn('CORNERS/CONTACT PASS',run('corner'))
if __name__=='__main__': unittest.main()
