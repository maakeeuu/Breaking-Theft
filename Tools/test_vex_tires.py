"""Fresh Mesa archive and handling contracts. The runtime complement is -abqTest -abqTires."""
import math
import re
import unittest
from pathlib import Path
from test_mesa_window_queries import read, nearest, sub

GAME=Path(__file__).resolve().parents[1]/'Albuquerque/Assets/Game'
TIRES=(GAME/'MesaTires.cs').read_text()
DYN=(GAME/'CarDynamics.cs').read_text()

class Damage(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        _,scene=read()
        cls.scene=list(scene)
        for bounds,faces in scene:
            if not faces[0][0].startswith('Wheel__'): continue
            for z in (1.375,-1.375):
                def reflect(p):return (-p[0],p[1],z+1.375-p[2])
                refl=[(name,reflect(a),reflect(b),reflect(c)) for name,a,b,c in faces]
                box=((-bounds[0][1],-bounds[0][0]),bounds[1],(z+1.375-bounds[2][1],z+1.375-bounds[2][0]))
                cls.scene.append((box,refl))

    def test_actual_four_rubber_targets_and_negative_hub(self):
        for i in range(4):
            side=1 if i%2 else -1
            z=1.375 if i<2 else -1.375
            origin=(side*3.0,1.38,z)
            target=(side*.9,.255,z+.267)
            part,distance=nearest(self.scene,origin,sub(target,origin))
            tyre='Spare' if i==2 else 'Wheel'
            self.assertIn(part,(tyre+'__Rubber',tyre+'__Tread'),(i,part,distance))
            # The metal in the centre remains a separately hittable first surface.
            hub=(side*.915,.355,z)
            first,_=nearest(self.scene,origin,sub(hub,origin))
            self.assertTrue(first.startswith(tyre+'__'),first)
            self.assertNotIn(first.split('__')[1],('Rubber','Tread'))

    def test_radial_drop_and_pressure_time_match_any_frame_rate(self):
        num=lambda name:float(re.search(name+r'=([\d.]+)f',TIRES)[1])
        radius=.355;loss=num('RadiusLoss');seconds=num('EmptySeconds')
        self.assertGreater(radius-loss,.222)   # authored rim should not touch/clamp through road
        for hz in (20,30,60,144):
            dt=1/hz;f=0
            for i in range(round(4*hz)):
                f=min(1.,f+dt/seconds)
                if i==hz:self.assertTrue(.25<f<.4)
                center=radius-loss*f;outside=radius*(1-loss/radius*f)
                self.assertAlmostEqual(center-outside,0.,places=6)
            self.assertEqual(f,1)
        self.assertIn('if((Mask&(1<<i))!=0)return true;',TIRES)
        self.assertIn('spin[i].localRotation=Quaternion.Inverse(yaw)*axleAngle;',TIRES)

    def test_front_gate_is_asymmetric_and_ignores_minor_damage(self):
        gate=re.search(r'closing>=([\d.]+)f && Condition<=([\d.]+)f && local.z>([\d.]+)f && \(toLocal\*normal\).z<-([\d.]+)f',DYN)
        speed,condition,nose,cos=(float(s) for s in gate.groups())
        def enabled(v,c,z,n):return v>=speed and c<=condition and z>nose and n< -cos
        self.assertTrue(enabled(22,.69,2.1,-.95))
        for test in ((1.8,.4,2.,-1.),(8,.4,2.,-1.),(18,.75,-2.1,1.),(18,.75,1.5,-.11),(18,.85,2.,-1.)):
            self.assertFalse(enabled(*test),test)
        self.assertLess(float(re.search(r'magnitude=Mathf.Lerp\([\d.]+f,([\d.]+)f',DYN)[1]),.03)

    def test_losses_remain_modest_and_symmetric(self):
        influences=list(map(float,re.search(r'Pull=([\d.]+)f\*.*?\+([\d.]+)f\*',TIRES).groups()))
        grip=float(re.search(r'grip\*=1f-([\d.]+)f\*model.Tires.Total',DYN)[1])
        amp=float(re.search(r'Shake=([\d.]+)f',TIRES)[1])
        self.assertGreater(1.-4*grip,.8)
        self.assertTrue(0<amp<.004)
        for mask in range(16):
            flats=[int(bool(mask & 1<<i)) for i in range(4)]
            pull=influences[0]*(flats[1]-flats[0])+influences[1]*(flats[3]-flats[2])
            self.assertLess(abs(pull),.024)
            for kph in (40.,90.):
                angle=math.radians(pull*34/(1+.0056*(kph/3.6)**2))
                self.assertLess(abs(math.degrees(angle)),.52)

if __name__=='__main__':unittest.main()
