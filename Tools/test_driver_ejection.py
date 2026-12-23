"""Static integration guards; physical behavior is checked by the opt-in player probe."""
from pathlib import Path
import unittest

GAME = Path(__file__).resolve().parents[1] / 'Albuquerque/Assets/Game'

class DriverEjection(unittest.TestCase):
    def test_normal_impact_only(self):
        dynamics=(GAME/'CarDynamics.cs').read_text()
        impact=dynamics.split('void Impact(',1)[1].split('void Power(',1)[0]
        self.assertIn('if(Seated && closing>=EjectClosing)', impact)
        self.assertIn('rotation*new Vector3(slip,0,speed)', impact)
        self.assertLess(impact.index('normal.sqrMagnitude'),impact.index('closing>=EjectClosing'))
    def test_voluntary_and_forced_paths_share_exit(self):
        car=(GAME/'Car.cs').read_text()
        self.assertIn('if(Mathf.Abs(speed)>WalkOffLimit)',car)
        self.assertIn('Eject(crashVelocity,crashClosing)',car)
        self.assertIn('!walk.menu.Phone.Open && !walk.menu.Phone.Visible',car)
    def test_articulated_temporary_body(self):
        rig=(GAME/'DriverFall.cs').read_text()
        self.assertIn('AddComponent<CharacterJoint>()',rig)
        self.assertIn('AddComponent<Rigidbody>()',rig)
        self.assertIn('excludeLayers=~1',rig)
        self.assertIn('OnCollisionEnter(Collision', (GAME/'DriverFallContact.cs').read_text())
        self.assertIn('transform.Find("Walter")',rig)
    def test_recovery_and_revive_release_body(self):
        walk=(GAME/'Walk.cs').read_text()
        self.assertIn('Fall?.Clear();',walk.split('void Revive()',1)[1].split('void Update',1)[0])
        self.assertIn('if(Fall.Active)', walk)
        self.assertIn('Car.Occupied',walk)
