"""Mesa detachable-bodywork interaction contracts. Run with the archive audit beside it.

Native physics/visual checks use the actual in-game garage route in CarFeatureProbe.
"""
import math
import unittest
from pathlib import Path
from test_mesa_detachable_archive import FRONT, REAR, read_archive, islands, selected

ROOT=Path(__file__).resolve().parents[1]
def add(a,b):return tuple(x+y for x,y in zip(a,b))
def sub(a,b):return tuple(x-y for x,y in zip(a,b))
def mul(a,x):return tuple(i*x for i in a)
def dot(a,b):return sum(x*y for x,y in zip(a,b))
def cross(a,b):return a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0]
def sq(a):return dot(a,a)
def segment(q,a,b):
    v=sub(b,a);t=max(0,min(1,dot(sub(q,a),v)/max(sq(v),1e-14)))
    return sq(sub(add(a,mul(v,t)),q))
def near(q,a,b,c):
    ab,ac=sub(b,a),sub(c,a);n=cross(ab,ac);n2=sq(n)
    if n2>1e-14:
        side=dot(sub(q,a),n);p=sub(q,mul(n,side/n2))
        if all(dot(cross(sub(y,x),sub(p,x)),n)>=0 for x,y in ((a,b),(b,c),(c,a))):return side**2/n2
    return min(segment(q,a,b),segment(q,b,c),segment(q,c,a))

class MesaDetachContacts(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.faces=[[] for _ in range(4)]
        for name,(verts,tris) in read_archive().items():
            part=islands(verts,tris)
            for i,end in enumerate((FRONT,REAR)):
                if name not in end:continue
                for faces,_ in selected(part,end[name][0]):
                    cls.faces[i].extend(tuple(verts[k][:3] for k in tris[j]) for j in faces)
            if name in ('Door__Black','Door__Reflect','Body__Black','Body__Reflect'):
                pivot=(-.865,0,.926) if name.startswith('Door') else (0,0,0)
                for faces,ids,lo,hi in part:
                    if not (lo[1]>1.1 and hi[1]<1.32 and lo[2]+pivot[2]>.60 and hi[2]+pivot[2]<.84 and
                            abs((lo[0]+hi[0])*.5+pivot[0])>.91):continue
                    cls.faces[2 if pivot[0] else 3].extend(tuple(add(verts[k][:3],pivot) for k in tris[j]) for j in faces)
        cls.boxes=[[(tuple(min(p[i] for p in tr) for i in range(3)),tuple(max(p[i] for p in tr) for i in range(3)))
                    for tr in faces] for faces in cls.faces]
    def pick(self,q,removed=(),normal=(0,0,1),closing=7.8,dented=False):
        if closing<6.5:return None
        best=.36**2;win=None
        strength=max(0,min(1,(closing-2.4)/(17-2.4)));radius=.48+.46*strength;peak=.048+.19*strength
        for i,faces in enumerate(self.faces):
            if i in removed:continue
            for tri,(lo,hi) in zip(faces,self.boxes[i]):
                if sum(max(0,a-x,x-b)**2 for x,a,b in zip(q,lo,hi))>(.36+peak)**2:continue
                if dented:
                    tri=[add(p,mul(normal,peak*max(0,1-sq(sub(p,q))/radius**2)**2)) for p in tri]
                d=near(q,*tri)
                if d<best:best=d;win=i
        return win
    def test_strong_hits_select_only_the_actual_nearby_part(self):
        self.assertEqual(list(map(len,self.faces)),[3352,8272,876,876])
        for i,p,n in ((0,(0,.55,2.26),(0,0,-1)),(1,(0,.55,-2.26),(0,0,1)),
                      (2,(-.94,1.24,.74),(1,0,0)),(3,(.94,1.24,.74),(-1,0,0))):
            self.assertEqual(self.pick(p,normal=n,dented=True),i)
            self.assertIsNone(self.pick(p,(i,),normal=n,dented=True))
        self.assertIsNone(self.pick((.94,.56,-.44)))
        self.assertIsNone(self.pick((0,1.66,0)))
    def test_garage_rear_works_at_maximum_substep_residual_without_false_parking_hits(self):
        for v in (6.6,7.8):
            for dz in (0,v/120):
                sample=(0,.55,-2.26+dz)
                self.assertEqual(self.pick(sample,closing=v,dented=True),1)
                self.assertIsNone(self.pick(sample,closing=1.5,dented=False))
    def test_preserved_dent_and_query_ownership(self):
        src=(ROOT/'Albuquerque/Assets/Game/MesaDetach.cs').read_text()
        dents=(ROOT/'Albuquerque/Assets/Game/MesaDents.cs').read_text()
        self.assertIn('if(p.Positions==null)',dents)  # topology-only private mesh isn't yet a deformed one
        self.assertIn('p.Copy=after;p.Filter.sharedMesh=after;',dents)
        self.assertIn('dents.Adopt(p.Filter,swap.Before,swap.After)',src)
        self.assertIn('windows.GeometryChanged()',src)
        self.assertIn('Object.Instantiate(live)',src)
        self.assertIn('Mesh.AcquireReadOnlyMeshData(from)',src)
        self.assertIn('NativeArray<byte>.Copy(',src)
        self.assertIn('proxy.excludeLayers=~1',src)
        self.assertIn('Time.time>=loose[i].Expires',src)
        self.assertNotIn('RecalculateNormals()',src)
    def test_dispose_does_not_enable_destroyed_component(self):
        src=(ROOT/'Albuquerque/Assets/Game/MesaDetach.cs').read_text()
        dispose=src.split('public void Dispose()',1)[1].split('void OnDestroy',1)[0]
        self.assertIn('if(this)enabled=false;',dispose)

if __name__=='__main__':unittest.main()
