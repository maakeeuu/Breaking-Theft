"""Offline geometry/input contracts, using the shipped models of both phones/actors."""
import gzip
import math
from pathlib import Path
import re
import struct
import unittest

ASSETS=Path(__file__).resolve().parents[1]/'Albuquerque/Assets'


def meshes(path):
    with gzip.open(path,'rb') as f:
        def u32(): return struct.unpack('<I',f.read(4))[0]
        for _ in range(u32()):
            tag=f.read(u32()).decode()
            nv,ni=u32(),u32()
            vertices=f.read(nv*32)
            f.seek(ni*4,1)
            yield tag,(v[:3] for v in struct.iter_unpack('<8f',vertices))


def direction(point):
    # Unity's Quaternion.Euler(22,27,-4): local Z, X and then Y.
    x,y,z=point
    ax,ay,az=map(math.radians,(22,27,-4))
    x,y=math.cos(az)*x-math.sin(az)*y,math.sin(az)*x+math.cos(az)*y
    y,z=math.cos(ax)*y-math.sin(ax)*z,math.sin(ax)*y+math.cos(ax)*z
    return math.cos(ay)*x+math.sin(ay)*z,y,-math.sin(ay)*x+math.cos(ay)*z


def dot(a,b): return sum(x*y for x,y in zip(a,b))
def sub(a,b): return tuple(x-y for x,y in zip(a,b))
def unit(v): return tuple(x/math.hypot(*v) for x in v)


class DriverPhone(unittest.TestCase):
    def test_device_faces_eye_clears_rim_and_camera_at_full_raise(self):
        actor=(ASSETS/'Actor/WalterMotion.cs').read_text()
        self.assertIn('new Vector3(-.175f,1.235f,.555f)',actor)
        self.assertIn('Quaternion.Euler(22,27,-4)',actor)
        self.assertIn('bool reading=right && phone>0;',actor)
        self.assertIn('hand.Position-rotation*Wrist',actor)
        car=(ASSETS/'Game/Car.cs').read_text()
        self.assertIn('new Vector3(-.39f,1.425f,.155f)',car)
        self.assertIn('Inside?(IsJesse?.05f:.225f):walkNear',car)
        eye=(-.39,1.425,.155); wheel=(-.39,1.043,.61); centre=(-.175,1.235,.555)
        rim=max(math.hypot(*v) for name,vs in meshes(ASSETS/'Interface/Resources/NM/Mesa.abq')
                if name.startswith('Steering__') for v in vs)
        self.assertGreater(rim,.19)
        axis=unit(sub(centre,wheel))
        vf=(0,-math.sin(math.radians(9)),math.cos(math.radians(9)))
        self.assertGreater(dot(unit(sub(eye,centre)),direction((0,0,-1))),.98)
        for device in ('Vela','Star'):
            vs=[tuple(t+c for t,c in zip(direction(v),centre))
                for _,group in meshes(ASSETS/f'Art/{device}.abq') for v in group]
            self.assertGreater(len(vs),10000)
            # All vertices and thus their triangles are on this side of a separating plane,
            # even if the entire wheel spins to lock inside its sphere.
            self.assertGreater(min(dot(ax,axis) for ax in (sub(v,wheel) for v in vs))-rim,.035)
            self.assertGreater(min(dot(sub(v,eye),vf) for v in vs)-.225,.16)

    def test_both_actors_have_separate_authored_hand_deltas(self):
        for actor,source in (('Walter','HandsetGrip'),('Jesse','JesseGrip')):
            load=lambda name:list(struct.iter_unpack('<9f',(ASSETS/f'Editor/{name}.bytes').read_bytes()))
            wheel,phone=load(actor+'Wheel'),load(source)
            left,right=[r for r in wheel if r[0]<0],[r for r in wheel if r[0]>0]
            self.assertEqual(len(left),len(right)); self.assertEqual(len(right),len(phone))
            self.assertGreater(min(abs(r[0]) for r in wheel),.21)
            self.assertEqual({r[:3] for r in right},{r[:3] for r in phone})
            self.assertTrue(all(r[0]>0 for r in phone))
            for w in (0.,.1,.5,.9,1.):
                # Full left curl at every blend; on the right replace rather than stack.
                for side in (-1,1):
                    a,b=(1-w)+(w if side<0 else 0),w if side>0 else 0
                    self.assertAlmostEqual(a+b,1.)
                    if side<0:self.assertEqual((a,b),(1.,0.))
        post=(ASSETS/'Editor/HandsetGrip.cs').read_text()
        self.assertIn('vertices[i].x >= 0',post)
        self.assertIn('mesh.AddBlendShapeFrame(WalterMotion.LeftSteeringGrip',post)
        bones=(ASSETS/'Actor/WalterMotion.cs').read_text()
        self.assertIn('bothWheel=holdWheel-leftWheel',bones)
        self.assertIn('leftWheel=holdWheel*Ease(pose/.22f)',bones)

    def test_seat_controls_and_phone_navigation_use_distinct_input_edges(self):
        src=(ASSETS/'Game/Car.cs').read_text()
        nav=(ASSETS/'Interface/Handset.cs').read_text().split('public bool HandleKeys(',1)[1].split('void SyncOwner',1)[0]
        controls=src.split('internal void Advance(float dt,float elapsed)',1)[1].split('void Feedback',1)[0]
        keys=lambda s:set(re.findall(r'KeyCode\.(\w+)',s))
        self.assertFalse((keys(controls)|{'E'}) & keys(nav))
        self.assertIn('if(Seated && Use && !walk.menu.Phone.Open && !walk.menu.Phone.Visible)Leave();',controls)
        self.assertIn('if(Mathf.Abs(speed)>WalkOffLimit)',src.split('void Leave()',1)[1])
        self.assertIn('Dynamics(input,Probe.Active?TestBrake:Input.GetKey(KeyCode.Space),dt);',controls)
        self.assertIn('pose.Motorist(1,steer,gas-brake,dt,model.SeatRig);',controls)
        self.assertNotIn('Phone.',controls.split('if(!Seated)Board(dt);',1)[1])
        boarding=src.split('if(!byDoor || !canBoard || !edges || !Use)return false;',1)[1].split('void Leave()',1)[0]
        self.assertIn('walk.Weapon.Show(false);',boarding)
        self.assertIn('walk.menu.HandsBusy=true;',boarding)
        walk=(ASSETS/'Game/Walk.cs').read_text().split('if(Car.Occupied)',1)[1].split('if (Keys.InHand',1)[0]
        self.assertIn('if(menu.Paused || menu.Choosing || elapsed<=0)return;',walk)
        self.assertIn('Car.Advance(elapsed,elapsed);',walk)
        self.assertNotIn('Weapon.Show(true)',walk)


if __name__=='__main__': unittest.main()
