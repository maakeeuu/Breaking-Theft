"""Offline geometry/contracts only; the actual assertion uses -abqTest -abqPlayerHits."""
from math import atan2, cos, degrees, radians, sin, sqrt
from pathlib import Path
import unittest

ROOT=Path(__file__).resolve().parents[1]
GAME=ROOT/'Albuquerque/Assets/Game'


class PlayerHitsPath(unittest.TestCase):
    def test_prior_pickup_orbit_cannot_reach_the_low_table_but_new_aim_can(self):
        # Game's own normal pickup station. The right offset eats some of the
        # horizontal reach; craning downward can't be modelled as a first-person camera.
        shoulder=.455
        ring_x,ring_z=-.412,-.562
        x,z=-.41,-1.23
        horizontal=sqrt((ring_x-x)**2+(ring_z-z)**2-shoulder**2)
        for floor in (0.,.13):
            pitch=degrees(atan2(1.535+floor-.429,horizontal))
            self.assertGreater(pitch,54)
            self.assertLess(pitch,77)
            # At the old lower limit the projected line passes well above the fixture.
            self.assertGreater(1.535+floor-horizontal*sin(radians(54))/cos(radians(54))-.429,.35)

    def test_live_probe_does_not_inject_hits_or_reposition_camera(self):
        probe=(GAME/'PlayerHitsProbe.cs').read_text()
        for forbidden in ('TryImpulse(','.ResolveShot(','.Advance(','.StrikeSurface(','.SetOrbit(',
                          '.SetPositionAndRotation(','TryReticlePoint(','TestImpact('):
            self.assertNotIn(forbidden,probe)
        for expected in ('walker.TestLook=new Vector2','walker.TestFire=true','gun.Loaded==ammo-1',
                         'gun.LastSurface==expected','TakeKeys=true','keys.Owned && keys.InHand',
                         "car.BrokenWindows==broken+1",'after.Distance>openDistance+.01f','after.Pane!=id','visibleTravel>.06f'):
            self.assertIn(expected,probe)

    def test_same_camera_branch_and_click_edge(self):
        walk=(GAME/'Walk.cs').read_text()
        self.assertIn('new Vector2(Input.GetAxisRaw("Mouse X"),Input.GetAxisRaw("Mouse Y"))',walk)
        self.assertIn('Weapon.Drawn && aimHeld ? 77f',walk)
        self.assertIn('Probe.Active ? TestFire : Input.GetMouseButtonDown(0)',walk)
        self.assertIn('Weapon.ResolveShot(view)',walk)
        self.assertIn('yaw+=look.x*2.35f*sensitivity',walk)


if __name__=='__main__':
    unittest.main()
