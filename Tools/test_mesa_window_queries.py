"""Shipped Mesa archive: verify optical blockers, separable openings and independent door pivot.

A geometry-level ray test, not a Unity playmode test. Python standard library only.
"""
import gzip
import math
from pathlib import Path
import struct
import unittest

ARCHIVE = Path(__file__).resolve().parents[1] / 'Albuquerque/Assets/Interface/Resources/NM/Mesa.abq'
NAMES = ('FrontWindshield','FrontPassenger','FrontDriver','RearSideLeft','RearSideRight',
         'QuarterLeft','QuarterRight','RearHatchUpper','RearHatchLower')
def add(a,b): return tuple(u+v for u,v in zip(a,b))
def sub(a,b): return tuple(u-v for u,v in zip(a,b))
def mul(a,k): return tuple(x*k for x in a)
def dot(a,b): return sum(u*v for u,v in zip(a,b))
def cross(a,b): return (a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0])
def unit(a): return mul(a,1/math.sqrt(dot(a,a)))

def pose(p,part,angle,opened=False):
    if part=='Door':
        co,si=math.cos(angle),math.sin(angle)
        return (-.865+p[0]*co+p[2]*si,p[1],.926-p[0]*si+p[2]*co)
    if part in ('Liftglass','Tailgate'):
        pivot,turn=((0,1.583,-1.32),71) if part=='Liftglass' else ((0,.638,-2.148),-89)
        tilt=math.radians(turn) if opened else 0
        co,si=math.cos(tilt),math.sin(tilt)
        return add(pivot,(p[0],p[1]*co-p[2]*si,p[1]*si+p[2]*co))
    if part=='Wheel': return add((-.794,.355,1.375),p)
    if part=='Spare': return add((-.794,.355,-1.375),p)
    if part=='Steering': return add((-.39,1.043,.61),p)
    if part=='SpeedNeedle': return add((-.39,1.089,.78),p)
    if part=='TachNeedle': return add((-.505,1.089,.78),p)
    return p

def read(angle=0,opened=False):
    chunks=[]; centers={}
    with gzip.open(ARCHIVE,'rb') as f:
        u32=lambda:struct.unpack('<I',f.read(4))[0]
        for _ in range(u32()):
            n=f.read(u32()).decode(); nv,ni=u32(),u32()
            raw=f.read(nv*32); rawind=f.read(ni*4);part,finish=n.split('__')
            if part=='Course': continue
            v=[pose(p[:3],part,angle,opened) for p in struct.iter_unpack('<8f',raw)]
            tr=list(struct.iter_unpack('<3I',rawind)); target=[n]*len(tr)
            if n in ('Body__Windshield','Body__DarkGlass','Door__Windshield','Body__RearGlass','Liftglass__RearGlass'):
                parent=list(range(nv))
                def root(i):
                    while parent[i]!=i: parent[i]=parent[parent[i]];i=parent[i]
                    return i
                for a,b,c in tr:
                    head=root(a);parent[root(b)]=head;parent[root(c)]=head
                groups={}
                for j,face in enumerate(tr):groups.setdefault(root(face[0]),[]).append(j)
                for faces in groups.values():
                    pts={i for j in faces for i in tr[j]}
                    middle=tuple(sum(v[i][k] for i in pts)/len(pts) for k in range(3))
                    if part=='Door': id=2
                    elif finish=='Windshield':id=0 if len(faces)==192 else 1
                    elif finish=='DarkGlass':id=3 if middle[0]<0 else 4
                    else:id={144:7,96:8}.get(len(faces),5 if middle[0]<0 else 6)
                    for j in faces:target[j]=NAMES[id]
                    centers[NAMES[id]]=middle
            for i in range(0,len(tr),48):
                faces=[(target[j],v[a],v[b],v[c]) for j,(a,b,c) in enumerate(tr[i:i+48],i)]
                xyz=[p for _,a,b,c in faces for p in (a,b,c)]
                box=tuple((min(p[k] for p in xyz),max(p[k] for p in xyz)) for k in (0,1,2))
                chunks.append((box,faces))
    return centers,chunks

def nearest(chunks,origin,direction,removed=(),limit=10):
    best=limit; result=None; ray=unit(direction)
    for box,faces in chunks:
        start,end=0,best
        for axis,(lo,hi) in enumerate(box):
            if abs(ray[axis])<1e-10:
                if not lo<=origin[axis]<=hi: end=-1;break
            else:
                x,y=sorted(((lo-origin[axis])/ray[axis],(hi-origin[axis])/ray[axis]))
                start=max(start,x);end=min(end,y)
        if end<start:continue
        for name,a,b,c in faces:
            if name in removed:continue
            u,v=sub(b,a),sub(c,a);p=cross(ray,v);det=dot(u,p)
            if abs(det)<1e-8:continue
            s=sub(origin,a);beta=dot(s,p)/det
            if beta<-.00001 or beta>1.00001:continue
            q=cross(s,u);gamma=dot(ray,q)/det
            if gamma<-.00001 or beta+gamma>1.00001:continue
            distance=dot(v,q)/det
            if .00005<distance<=best:best,result=distance,name
    return result,best

class CarGlassQueries(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.centers,cls.chunks=read()
    def test_driver_can_be_hit_then_only_that_opening_is_gone(self):
        target=(-.794,1.35,.308)
        origin=add(target,(-2,0,0)); direction=(1,0,0)
        first,d=nearest(self.chunks,origin,direction)
        self.assertEqual(first,'FrontDriver')
        after,farther=nearest(self.chunks,origin,direction,(first,))
        self.assertNotEqual(first,after);self.assertGreater(farther,d+.02)
        p=self.centers['FrontPassenger']
        self.assertEqual(nearest(self.chunks,add(p,(2,0,0)),(-1,0,0),(first,))[0],'FrontPassenger')
    def test_opaque_side_panel_stops_the_query(self):
        target=(-.794,.72,.308)
        name,_=nearest(self.chunks,add(target,(-2,0,0)),(1,0,0))
        self.assertIsNotNone(name);self.assertNotIn(name,NAMES)
    def test_driver_glass_follows_door_pose(self):
        centers,meshes=read(math.radians(63))
        p=centers['FrontDriver'];angle=math.radians(63)
        outward=(-math.cos(angle),0,math.sin(angle))
        self.assertGreater(math.dist(p,self.centers['FrontDriver']),.45)
        self.assertEqual(nearest(meshes,add(p,mul(outward,1)),mul(outward,-1))[0],'FrontDriver')
    def test_hinges_clear_the_case_and_both_item_slots(self):
        centers,opened=read(opened=True)
        for pane in ('RearHatchUpper','RearHatchLower'):
            self.assertGreater(centers[pane][1]-self.centers[pane][1],.3)
        # Use the actual baked transit case to check the closed load floor and tailgate.
        with gzip.open(ARCHIVE.parents[3]/'Game/Resources/Rv/TransitCase.bytes','rb') as f:
            self.assertEqual(struct.unpack('<2I',f.read(8)),(0x32305652,1))
            count=struct.unpack('<ii3f3i',f.read(32))[5]
            case=list(struct.iter_unpack('<8f',f.read(32*count)))
        anchor=(0,.769+.14,-1.776)
        _,floor=nearest(self.chunks,anchor,(0,-1,0))
        _,gate=nearest(self.chunks,anchor,(0,0,-1))
        self.assertAlmostEqual(floor,-min(p[1] for p in case),delta=.002)
        self.assertGreater(gate+min(p[2] for p in case),.03)
        for x in (-.396,0,.383):
            origin=(x,.907,-3.3)
            self.assertTrue(nearest(self.chunks,origin,(0,0,1),limit=1.53)[0].startswith('Tailgate__'))
            self.assertIsNone(nearest(opened,origin,(0,0,1),limit=1.53)[0])
            name,d=nearest(opened,(x,.90,-1.776),(0,-1,0),limit=.15)
            self.assertTrue(name.startswith('Cabin__'))
            self.assertAlmostEqual(.9-d,.769,delta=.006)

    def test_nearest_ray_to_each_authored_family(self):
        directions=[(0,.35,1),(1,0,0),(-1,0,0),(-1,0,0),(1,0,0),(-1,0,0),(1,0,0),(0,.2,-1),(0,0,-1)]
        for name,out in zip(NAMES,directions):
            with self.subTest(pane=name):
                point=self.centers[name];dir=unit(out)
                hit,d=nearest(self.chunks,add(point,mul(dir,2)),mul(dir,-1))
                self.assertEqual(hit,name)
                self.assertEqual(nearest(self.chunks,add(point,mul(dir,2)),mul(dir,-1),limit=d-.01)[0],None)

    def test_destroyed_glass_component_does_not_access_game_object(self):
        source=(ARCHIVE.parents[3]/'Game/MesaGlassBurst.cs').read_text(encoding='utf-8')
        dispose=source.split('internal void Dispose()',1)[1]
        self.assertNotIn('if(gameObject)',dispose)
        self.assertIn('if(this)Object.Destroy(gameObject);',dispose)

if __name__=='__main__':unittest.main()

