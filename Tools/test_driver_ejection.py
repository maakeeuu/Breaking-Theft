"""Static integration guards; physical behavior is checked by the opt-in player probe."""
from pathlib import Path
import unittest

GAME = Path(__file__).resolve().parents[1] / 'Albuquerque/Assets/Game'

class DriverEjection(unittest.TestCase):
    def test_normal_impact_only(self):
        dynamics=(GAME/'CarDynamics.cs').read_text()
        impact=dynamics.split('void Impact(',1)[1].split('void Power(',1)[0]
        self.assertIn('if((Seated || ExitingAtSpeed) && closing>=EjectClosing)', impact)
        self.assertIn('rotation*new Vector3(slip,0,speed)', impact)
        self.assertLess(impact.index('normal.sqrMagnitude'),impact.index('closing>=EjectClosing'))
    def test_voluntary_and_forced_paths_share_exit(self):
        car=(GAME/'Car.cs').read_text()
        self.assertIn('if(Mathf.Abs(speed)>WalkOffLimit)',car)
        self.assertIn('internal Vector3 ReleaseForward {get;private set;}',car)
        self.assertIn('internal float ReleaseSpeed {get;private set;}',car)
        self.assertIn('Eject(crashVelocity,crashClosing)',car)
        self.assertIn('!walk.menu.Phone.Open && !walk.menu.Phone.Visible',car)
    def test_articulated_temporary_body(self):
        rig=(GAME/'DriverFall.cs').read_text()
        self.assertIn('AddComponent<CharacterJoint>()',rig)
        self.assertIn('AddComponent<Rigidbody>()',rig)
        self.assertIn('capsule.excludeLayers=StartedInSeat?~(1|(1<<MesaHood.Layer)):~1',rig)
        self.assertIn('OnCollisionEnter(Collision', (GAME/'DriverFallContact.cs').read_text())
        self.assertIn('transform.Find("Walter")',rig)
    def test_crash_starts_in_seat_and_crosses_actual_front_glass(self):
        car=(GAME/'Car.cs').read_text()
        launch=car.split('void Eject(',1)[1].split('void ReleaseDriver(',1)[0]
        self.assertIn('pose.Motorist(1,steer,gas-brake,',launch)
        self.assertNotIn('pose.Drive(',launch)
        self.assertIn('CrossFront(', (GAME/'MesaWindows.cs').read_text())
        rig=(GAME/'DriverFall.cs').read_text()
        self.assertIn('Vector3.Cross(spin,part.Body.worldCenterOfMass-centre)',rig)
        self.assertIn('walk.Car.CrossWindshield(',rig)
    def test_moving_exit_and_standup_delay_controls(self):
        car=(GAME/'Car.cs').read_text()
        self.assertIn('state=State.MovingLeaving',car)
        self.assertIn('pose.Bailout(phase,dt)',car.split('void MovingExit(',1)[1].split('void Eject(',1)[0])
        rig=(GAME/'DriverFall.cs').read_text()
        self.assertIn('BeginRecovery(',rig)
        self.assertIn('GettingUp',rig)
        self.assertIn('RiseFromFall(',rig)
    def test_progressive_real_contacts_no_launch_damage(self):
        rig=(GAME/'DriverFall.cs').read_text()
        self.assertNotIn('launchEnergy',rig)
        self.assertIn('hit.impulse',rig)
        self.assertIn('nextImpact=age+.24f',rig)
        self.assertIn('frictionImpulse',rig)
        self.assertIn('FlushContactStep()',rig)
        self.assertIn('float observed=Mathf.Max(Mathf.Max(0,energy-UsefulContactEnergy)*.59f,pendingGlassDose)',rig)
        self.assertIn('fresh=loaded && (entered || !lastLoadedContact.TryGetValue',rig)
        self.assertIn('available=observed+traumaReserve',rig)
        self.assertIn('contactPeak>UsefulContactEnergy || slideWork>UsefulContactEnergy || pendingGlassDose>0',rig)
        self.assertIn('VehicleTraumaDose(',rig)
        self.assertIn('OnCollisionStay', (GAME/'DriverFallContact.cs').read_text())
    def test_crash_camera_uses_rendered_pose_and_limited_readability(self):
        rig=(GAME/'DriverFall.cs').read_text()
        self.assertIn('parts[3].Body.transform.position',rig)
        self.assertIn('AdvanceCrashView(dt)',rig)
        self.assertIn('Time.timeScale=.075f',rig)
        self.assertIn('ApproachImpactView()', (GAME/'Car.cs').read_text())
        self.assertIn('Time.fixedDeltaTime=savedFixed',rig)
        self.assertIn('Vector3.MoveTowards(cam.position',rig)
        self.assertIn('Quaternion.Slerp(cam.rotation',rig)
    def test_hood_collision_and_coast_are_scoped(self):
        car=(GAME/'Car.cs').read_text()
        hood=(GAME/'MesaHood.cs').read_text()
        self.assertIn('EnableHoodContact();',car)
        self.assertIn('new(1.038f,1.128f,.858f,.043f)',hood)
        self.assertIn('new(2.163f,.873f,.799f,.087f)',hood)
        self.assertIn('collider.convex=true',hood)
        self.assertIn('collider.excludeLayers=~(1<<2)',hood)
        self.assertIn('Dynamics(Vector2.zero,false,dt);',car.split('internal void Coast(',1)[1])
        self.assertIn('speed*.94f',car)
        self.assertIn('Car.Coast(Time.deltaTime)',(GAME/'Walk.cs').read_text())
        self.assertIn('PhysicsMaterialCombine.Maximum',(GAME/'DriverFall.cs').read_text())
    def test_airborne_impulse_and_heavy_contact_are_separate(self):
        car=(GAME/'Car.cs').read_text()
        rig=(GAME/'DriverFall.cs').read_text()
        self.assertIn('Mathf.Lerp(.60f,1.35f',car)
        self.assertIn('FirstGroundAge=Mathf.Max(0,Time.fixedTime-launchFixed)',rig)
        self.assertIn('c.separation<=skin*1.25f && impulse>=limb.mass*.015f',rig)
        self.assertIn('LaunchGroundClearance',rig)
        self.assertIn('cam.position+=focus-lastCameraFocus',rig)
        self.assertIn('body.mass=mass*massScale',rig)
        self.assertIn('bounciness=0f',rig)
        self.assertIn('p.Body.angularDamping=StartedInSeat?1.4f:2.3f',rig)
        self.assertIn('p.Body.angularVelocity=p.Body.angularVelocity.normalized*7.2f',rig)
        self.assertIn('returnView=GettingUp?',rig)
    def test_recovery_and_revive_release_body(self):
        walk=(GAME/'Walk.cs').read_text()
        self.assertIn('Fall?.Clear();',walk.split('void Revive()',1)[1].split('void Update',1)[0])
        rig=(GAME/'DriverFall.cs').read_text()
        self.assertIn('RestingSupport(out hoodOnly)',rig)
        self.assertIn('ShiftFromHood();return false;',rig)
        self.assertIn('if(Fall.Active)', walk)
        self.assertIn('Car.Occupied',walk)
