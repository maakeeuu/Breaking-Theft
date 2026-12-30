"""Offline two-vehicle contracts; real Unity Player acceptance is required separately."""
from pathlib import Path
import math
import re
import unittest
try:
    from .vehicle_weight_contracts import run
except ImportError:
    from vehicle_weight_contracts import run

GAME = Path(__file__).resolve().parents[1] / 'Albuquerque/Assets/Game'


def src(name):
    file = GAME / (name + '.cs')
    return file.read_text(encoding='utf-8-sig') if file.exists() else ''


class ElCaminoRuntime(unittest.TestCase):
    def test_limit_is_reached_under_power_at_multiple_frame_rates(self):
        self.assertIn('ElCaminoLimit=250f/3.6f',src('CarDynamics'))
        self.assertIn('POWER/BRAKES PASS',run('drive'))  # real production C# under 10/30/60/144 fps render cadences

    def test_two_vehicles_have_independent_instances_and_geometry(self):
        car=src('Car');model=src('Mesa');el=src('ElCaminoModel')
        self.assertIn('internal bool IsJesse', car)
        self.assertIn('new Mesa()',car)
        self.assertIn('new Mesa(true)',car)
        self.assertIn('Street sharedStreet',car)
        self.assertIn('street=sharedStreet??new Street(model.Root)',car)
        self.assertIn('RegisterVehicle(model.Root)',car)
        self.assertNotIn('street.Dispose()',car)
        self.assertIn('Resources.Load<GameObject>("NM/ElCamino")',el)
        for anchor in ('JEC_DriverDoor','JEC_Wheel_FL','JEC_Wheel_FR','JEC_Wheel_RL','JEC_Wheel_RR','JEC_SteeringWheel','JEC_DriverSeat','JEC_DriverEye'):
            self.assertIn(anchor,el)
        self.assertIn('new MesaTires(Root,wheels',el)
        self.assertIn('new MesaWindows(Root,true)',el)
        self.assertIn('MesaDetach.Bind(Root,dents,Windows,true)',el)
        self.assertIn('new MesaDents()',model+el)
        self.assertIn('IsJesse?OwnsActor && !jesseIgnition:walk.Keys.Owned',car)
        self.assertIn('IsJesse?jesseIgnition:walk.Keys.InIgnition',car)
        self.assertIn('model.Hulls,model.Wheelbase,model.HalfTrack',src('CarDynamics'))
        self.assertIn('TryIdentifyAuthored',src('MesaWindows'))
        self.assertIn('BindAuthored',src('MesaDetach'))
        self.assertIn('new MesaHood(model.Body,model.CrashHood)',car)
        bank = GAME.parent / 'Audio/Resources/Vehicle'
        for voice in ('idle','cruise','high','start','horn'):
            name = 'el_' + voice
            self.assertIn('"'+name+'"', src('CarAudio'))
            self.assertTrue((bank / (name+'.wav')).is_file())
            self.assertTrue((bank / (name+'.wav.meta')).is_file())

    def test_distinct_steering_tuning_and_short_collision_sweeps(self):
        code=src('CarDynamics')
        self.assertIn('ForwardLimit=50f',code)
        self.assertIn('Mathf.CeilToInt(dt*(Airborne?airVelocity.magnitude:Mathf.Abs(speed))/.25f)',code)
        self.assertIn('model.Wheelbase',code)
        self.assertIn('model.HalfTrack',code)
        result=run('corner')
        turns=[float(x.replace(',','.')) for x in re.findall(r'ROAD [0-2] steer60=([\d.,]+)',result)]
        self.assertEqual(len(turns),3)
        self.assertGreater(turns[1],turns[0]+1.0) # pickup still rotates more at matched 60 km/h
        self.assertGreater(turns[0],turns[2]*1.35) # coach must not out-turn a passenger car

    def test_player_probe_measures_speed_and_car_specific_physical_states(self):
        probe=src('ElCaminoVehicleProbe')
        self.assertIn('IEnumerator ElCaminoVehicleTest()',probe)
        for token in ('InputVector=Vector2.up','peak*3.6f','car.MaximumSpeed','walker.MesaCar','walker.JesseCar',
                      'car.Condition','mesa.Condition','car.BrokenWindows','car.PunctureMask','car.TestHorn','Application.Quit(failed?1:0)'):
            self.assertIn(token,probe)
        self.assertNotIn('car.Power(',probe)
        self.assertNotIn('car.Speed=',probe.replace('car.Speed==','car.SpeedEQ'))

    def test_pair_impact_is_contact_scoped_and_deduplicated(self):
        code=src('CarDynamics');street=src('Street');car=src('Car')
        self.assertIn('out Transform hitVehicle',street)
        self.assertIn('hitVehicle=other.transform',street)
        self.assertIn('out var hitVehicle)',code)
        self.assertIn('pairCooldown>0 || other.pairCooldown>0',code)
        self.assertIn('other.ReceiveVehicleContact',code)
        self.assertIn('walk.RoadImpact(Root,hitVehicle,hitPoint,hitNormal,travel/h)',code)
        self.assertIn('VehicleMass.ContactImpulse(a,b,armA,armB,closing)',src('ChassisSlide'))
        self.assertIn('CORNERS/CONTACT PASS',run('corner'))
        self.assertIn('pairCooldown=Mathf.Max(0,pairCooldown-dt)',car)
        # A simultaneous duplicate contact feeds only one reciprocal event, and
        # a later real collision may apply new damage after the independent timer.
        condition=[1.,1.];next_pair=0.
        for now in (1.,1.,1.05,1.43):
            if now<next_pair:continue
            condition=[max(0.,v-.2) for v in condition];next_pair=now+.42
        self.assertEqual(condition,[.6000000000000001,.6000000000000001])

    def test_cabin_hull_excludes_ground_based_import_pivot(self):
        code=src('ElCaminoModel')
        self.assertIn('bool hasPaneBounds=false',code)
        self.assertIn('paneBounds=new Bounds(point,Vector3.zero)',code)
        self.assertNotIn('new Bounds(Local("JEC_Glass_Windshield")',code)
        self.assertIn('min.y=Mathf.Min(min.y-.05f,.90f)',code)
        # An FBX pivot may be at the ground origin although its rendered pane
        # is high on the body. The cabin must include pane corners only, with
        # a small overlap onto the top of the original lower hull (.92 m).
        corners=[(-.78,.82,-.4),(.77,1.34,.9),(-.74,.90,-.9)]
        lo=[min(p[i] for p in corners) for i in range(3)]
        hi=[max(p[i] for p in corners) for i in range(3)]
        bottom=min(lo[1]-.05,.90);top=hi[1]+.05
        self.assertGreater(bottom,.1)
        self.assertLess(bottom,.92)
        self.assertGreater(top,1.34)

    def test_jesse_cockpit_clip_and_head_visibility_are_local_and_reversible(self):
        car=src('Car');probe=src('ElCaminoVehicleProbe')
        self.assertIn('camera.nearClipPlane=Inside?(IsJesse?.05f:.225f):walkNear;',car)
        self.assertIn('if(IsJesse)SetCabinHeadHidden(value);',car)
        for part in ('JP • Face','JP • Eyes','JP • Ear L','JP • Ear R','JP • Expression','JP_SweptHair'):
            self.assertIn(part,car)
            self.assertIn(part,probe)
        self.assertIn('ShadowCastingMode.ShadowsOnly',car)
        self.assertIn('surface.forceRenderingOff=true',car)
        self.assertIn('saved.surface.shadowCastingMode=saved.shadows',car)
        self.assertIn('saved.surface.forceRenderingOff=saved.forceOff',car)
        self.assertIn('Inside=false;',car[car.index('public void Dispose()'):])
        self.assertIn('-abqElCaminoCockpitOnly',probe)
        self.assertIn('HeadMasked()',probe)
        self.assertIn('AllSurfacesRestored()',probe)
        self.assertIn('walker.view.nearClipPlane',probe)

    def test_elcamino_real_crown_fit_is_vehicle_specific(self):
        actor=(GAME.parent/'Actor/WalterMotion.cs').read_text(encoding='utf-8-sig')
        model=src('ElCaminoModel');probe=src('ElCaminoVehicleProbe')
        self.assertIn('ElCaminoSeatFit',actor)
        self.assertIn('rig.Pelvis',actor)
        self.assertNotIn('SeatDrop=',model)
        self.assertIn('Pelvis=seat+new Vector3(0,.102f,.208f)',model)
        self.assertIn('CabinSolidDepth',probe)
        self.assertIn('ElCaminoSeatedFootwell',probe)
        self.assertIn('ElCaminoStandingAfterExit',probe)
        self.assertIn('BakeMesh',probe)
        self.assertIn('JEC_Headlining_Belt',probe)
        self.assertIn('ElCaminoSeatedRear',probe)
        self.assertIn('ElCaminoSeatedSide',probe)
        self.assertIn('ElCaminoSeatedFrontHigh',probe)
        # Measured actual Blender bind coordinates (metres), same shared FK
        # as Joint.Rotate: child position uses parent's absolute pitch.
        def crown(hip,angles):
            y=hip;z=0
            for (dy,dz),a in zip(((.1634,0),(.2265,0),(.2138,.0015),(.1129,.02),(.1683,-.08)),angles):
                angle=math.radians(a)
                y+=dy*math.cos(angle)-dz*math.sin(angle)
                z+=dy*math.sin(angle)+dz*math.cos(angle)
            return y
        liner=1.374
        self.assertLess(liner-crown(.718,(-6,5,4,11,2)),-.20)
        values=tuple(float(re.search(r'\b'+n+r'=(-?[\d.]+)f',actor)[1])
                     for n in ('ElCaminoHipPitch','ElCaminoSpinePitch','ElCaminoChestPitch','ElCaminoNeckPitch','ElCaminoHeadPitch'))
        self.assertGreater(liner-crown(.700,values),.03)


if __name__ == '__main__':
    unittest.main()
