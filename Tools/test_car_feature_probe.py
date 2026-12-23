"""Offline gate/fixture checks only. The five player flags below still require Windows Unity."""
import math
import re
import unittest
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
A=ROOT/'Albuquerque/Assets'
CODE=(A/'Game/CarFeatureProbe.cs').read_text()
CAR=(A/'Game/CarProbe.cs').read_text()
GAME=(A/'Game/CarDynamics.cs').read_text()

class VehicleQA(unittest.TestCase):
    def test_explicit_bounds_and_real_controls(self):
        for flag,func in (('-abqVehiclePhone','VehiclePhone'),('-abqBreakaway','VehicleBreakaway')):
            gate=CAR.split(f'"{flag}")>=0)',1)[1].split('}',1)[0]
            self.assertIn(f'yield return {func}(car);',gate)
            self.assertIn('Finish();',gate)
            self.assertIn('yield break;',gate)
        self.assertIn('GameObject.Find("Wall Garage").GetComponent<BoxCollider>()',CODE)
        for shortcut in ('car.Impact(','.TryDetachPart(','.Toggle()', 'car.Speed=', 'car.Position=', 'CreatePrimitive('):
            self.assertNotIn(shortcut,re.sub(r'==','Eq',CODE))
        self.assertIn('menu.TestPhoneKey=key;',CODE)
        self.assertIn('UseHatch=key==KeyCode.E;',CODE)

    def test_ordinary_garage_geometry_provides_two_distinct_impacts(self):
        # Independent 1-D idealisation of the same reverse pedal, RPM and rolling resistance.
        # The live probe above additionally requires actual garage contact and detached geometry.
        scene=(A/'WhiteResidence.unity').read_text()
        blocks=scene.split('--- !u!')
        garage=next(x for x in blocks if '\n  m_Name: Wall Garage\n' in x)
        gid=garage.split('&',1)[1].splitlines()[0]
        objs=[x for x in blocks if f'm_GameObject: {{fileID: {gid}}}' in x]
        def z(prop):
            return float(next(re.search(rf'{prop}: {{[^{{}}]*?z: ([-.\d]+)',x)[1] for x in objs if prop+':' in x))
        rear_wall=z('m_LocalPosition')-z('m_Size')/2
        rear_face_offset=2.26
        break_speed=float(re.search('BreakawayClosing=([.0-9]+)f',GAME)[1])
        def approach(start,tap):
            v=gas=0.;dt=1/120
            for _ in range(3600):
                pedal=not tap or v<1.35
                gas=max(0,min(1,gas+dt*(3.2 if pedal else -8)))
                v=min(7.8,v+gas*2.88*dt)
                v=max(0,v-(.34+.043*v+.00143*v*v)*dt)
                start+=v*dt
                if start+rear_face_offset>=rear_wall:return v
            self.fail('wall unreachable')
        self.assertLess(approach(-12.52,True),2.4)
        self.assertGreater(approach(-21.5,False),break_speed)

    def test_repeat_and_artifact_coverage(self):
        self.assertEqual(CODE.count('yield return Reverse(false);'),2)
        self.assertIn('lostSill==564 && lostTrim==7520 && lostGap==188',CODE)
        self.assertEqual(564+7520+188,8272)
        for requirement in ('car.DetachedParts==beforeCount','!part.transform.IsChildOf(root)',
                'paints.Contains','!conditionText','phone.Comms.Screen==Mobile.View.Contacts',
                'car.Speed>entrySpeed','walker.Health.Hp==hp','!phone.Visible'):
            self.assertIn(requirement,CODE)
if __name__=='__main__':unittest.main()
