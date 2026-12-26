"""Geometry-level contracts for the nine staged vehicle glass meshes."""
from collections import Counter
import math
import random
from pathlib import Path
import unittest
from test_mesa_window_archive import archive, components

GAME=Path(__file__).resolve().parents[1]/'Albuquerque/Assets/Game'

def sub(a,b):return tuple(x-y for x,y in zip(a,b))
def add(a,b):return tuple(x+y for x,y in zip(a,b))
def mul(a,x):return tuple(z*x for z in a)
def dot(a,b):return sum(x*y for x,y in zip(a,b))
def cross(a,b):return (a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0])
def length(a):return math.sqrt(dot(a,a))
def unit(a):return mul(a,1/length(a))
def mid(a,b):return mul(add(a,b),.5)
def area(a,b,c):return .5*length(cross(sub(b,a),sub(c,a)))
def view(v,t):
    n=(0.,0.,0.)
    for a,b,c in t:n=add(n,cross(sub(v[b],v[a]),sub(v[c],v[a])))
    n=unit(n);u=(0.,0.,1.) if abs(n[0])>.7 else (1.,0.,0.)
    u=unit(sub(u,mul(n,dot(u,n))));up=cross(n,u)
    return n,lambda p:(dot(p,u),dot(p,up))

def split(poly,chart,a,b):
    if not poly:return [],[]
    def side(p):
        x,y=chart(p);return (b[0]-a[0])*(y-a[1])-(b[1]-a[1])*(x-a[0])
    inside=[];outside=[];last=poly[-1];d0=side(last)
    for p in poly:
        d=side(p)
        if d*d0<0:
            q=add(last,mul(sub(p,last),d0/(d0-d)));inside.append(q);outside.append(q)
        if d>=0:inside.append(p)
        if d<=0:outside.append(p)
        last=p;d0=d
    return inside,outside
def punch(mesh,chart,center,r=.022):
    ring=[(center[0]+r*math.cos(i*math.tau/12),center[1]+r*math.sin(i*math.tau/12)) for i in range(12)]
    keep=[]
    for tri in mesh:
        p=list(tri)
        for i in range(12):
            p,out=split(p,chart,ring[i],ring[(i+1)%12])
            keep.extend((out[0],out[k-1],out[k]) for k in range(2,len(out)))
    return keep

class ShippedWindshield(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.panes=[]
        for key,(v,t) in archive()[0].items():
            for faces in components(v,t):
                cls.panes.append((key,[x[:3] for x in v],faces))

    def test_chart_is_one_to_one_on_every_face(self):
        self.assertEqual(len(self.panes),9)
        for key,v,t in self.panes:
            n,chart=view(v,t)
            with self.subTest(pane=key,faces=len(t)):
                for a,b,c in t:
                    local=unit(cross(sub(v[b],v[a]),sub(v[c],v[a])))
                    self.assertGreater(dot(local,n),.90)
                    a,b,c=map(chart,(v[a],v[b],v[c]))
                    self.assertGreater((b[0]-a[0])*(c[1]-a[1])-(c[0]-a[0])*(b[1]-a[1]),1e-6)

    def test_first_perforation_at_different_points_on_each_real_pane(self):
        for key,v,t in self.panes:
            _,chart=view(v,t)
            mesh=[tuple(v[i] for i in f) for f in t]
            whole=sum(area(*f) for f in mesh)
            points=[mul(add(add(*f[:2]),f[2]),1/3) for f in mesh]
            for i in (0,len(points)//3,len(points)-1):
                center=chart(points[i])
                with self.subTest(pane=key,faces=len(t),point=i):
                    kept=punch(mesh,chart,center)
                    ratio=sum(area(*f) for f in kept)/whole
                    self.assertGreater(ratio,.90)
                    self.assertLess(ratio,.99999)

    def test_random_spokes_reach_entire_authored_pane_from_varying_impacts(self):
        def cross2(a,b):return a[0]*b[1]-a[1]*b[0]
        for key,v,t in self.panes:
            _,chart=view(v,t)
            ids={i for f in t for i in f}
            xs,ys=zip(*(chart(v[i]) for i in ids))
            edges=Counter(tuple(sorted((f[n],f[(n+1)%3]))) for f in t for n in range(3))
            border=[(chart(v[a]),chart(v[b])) for (a,b),count in edges.items() if count==1]
            centers=[chart(mul(add(add(v[f[0]],v[f[1]]),v[f[2]]),1/3)) for f in (t[0],t[len(t)//2],t[-1])]
            signatures=set()
            for center in centers:
                for seed in range(12):
                    rng=random.Random(seed)
                    count=rng.randrange(16,23)
                    gaps=[rng.uniform(.60,1.43) for _ in range(count)];total=sum(gaps)
                    angle=rng.uniform(0,math.tau);ends=[]
                    for gap in gaps:
                        direction=(math.cos(angle),math.sin(angle));far=0
                        for a,b in border:
                            p=sub(a,center);edge=sub(b,a);det=cross2(direction,edge)
                            if abs(det)<1e-8:continue
                            reach=cross2(p,edge)/det;along=cross2(p,direction)/det
                            if reach>=0 and -.0001<=along<=1.0001:far=max(far,reach)
                        ends.append(add(center,mul(direction,far)))
                        angle+=math.tau*gap/total
                    # Like the runtime, also seed irregular branches towards actual
                    # extremal boundary vertices; ray samples alone miss sharp corners.
                    for axis in range(2):
                        coords=[p[axis] for seg in border for p in seg]
                        span=max(coords)-min(coords)
                        for extreme in (min(coords),max(coords)):
                            choices=[p for seg in border for p in seg if abs(p[axis]-extreme)<span*.025]
                            ends.append(rng.choice(choices))
                    ex,ey=zip(*ends)
                    with self.subTest(pane=key,faces=len(t),seed=seed):
                        self.assertGreater((max(ex)-min(ex))/(max(xs)-min(xs)),.82)
                        self.assertGreater((max(ey)-min(ey))/(max(ys)-min(ys)),.82)
                    signatures.add((count,tuple(round(x,4) for e in ends for x in e)))
            self.assertGreaterEqual(len(signatures),30)
        s=(GAME/'WindshieldFilm.cs').read_text()
        self.assertIn('new(System.Guid.NewGuid().GetHashCode())',s)
        self.assertIn('var random=new System.Random(w.Seed)',s)
        self.assertIn('RayExtent(w.Center,dir)',s)
        self.assertIn('EdgeBranches(ink,skin,w,random)',s)
        self.assertIn('Crack(ink,skin,w.Center,rings[0,i]',s)

    def test_visible_edge_remnants_keep_under_five_percent_of_every_pane(self):
        for key,v,t in self.panes:
            _,chart=view(v,t)
            edges=Counter(tuple(sorted((f[n],f[(n+1)%3]))) for f in t for n in range(3))
            total=boundary=scraps=0
            for f in t:
                a=area(*(v[i] for i in f));total+=a
                boundary+=a*sum(edges[tuple(sorted((f[n],f[(n+1)%3])))]==1 for n in range(3))
            depth=min(.22,.035*total/max(.001,boundary*.76))
            for f in t:
                for n in range(3):
                    a,b,c=(v[f[(n+j)%3]] for j in range(3))
                    if edges[tuple(sorted((f[n],f[(n+1)%3])))]!=1:continue
                    x,y=chart(mid(a,b));s=(9.7*x+12.23*y+.31)%1
                    if s>=.22:scraps+=area(add(a,mul(sub(b,a),.12)),add(a,mul(sub(b,a),.88)),add(mid(a,b),mul(sub(c,mid(a,b)),depth*(.4+.6*s))))
            with self.subTest(pane=key,faces=len(t)):
                self.assertGreater(scraps/total,.001)
                self.assertLess(scraps/total,.05)

    def test_gun_and_real_body_crossing_have_distinct_entry_points(self):
        s=(GAME/'MesaWindows.cs').read_text()
        self.assertIn('if(pane.Impacts==0)',s)
        self.assertIn('InverseTransformPoint(hit.Point)',s)
        self.assertIn('pane.Puncture(',s)
        crossing=s.split('internal bool CrossFront(',1)[1].split('internal void Shatter(',1)[0]
        self.assertIn('Release(', crossing)
        self.assertNotIn('Shatter(new MesaSurface',crossing)
        self.assertIn('films[id].TearOut()',s)
        self.assertIn('new WindshieldFilm[9]',s)
        self.assertIn('PlayerPane(', (GAME/'PlayerHitsProbe.cs').read_text())

    def test_cracks_are_depth_tested_two_tone_hdrp_geometry(self):
        s=(GAME/'WindshieldFilm.cs').read_text()
        shader=(GAME/'Resources/ABQ/MesaPaneCracks.shader').read_text()
        self.assertIn('Web(ink,skin,w)',s)
        self.assertIn('Impacts=2;CrackCoverage=0',s)
        self.assertIn('Color(.080f,.102f,.112f,.80f)',s)
        self.assertIn('Color(.77f,.83f,.85f,root?.88f:.79f)',s)
        self.assertIn('w*=.60f',s)
        self.assertIn('Cull Off ZWrite Off ZTest LEqual',shader)
        self.assertIn('ForwardOnly',shader)
        self.assertIn('fracture.renderQueue=3030',s)
        self.assertIn('Transparent+30',shader)
        self.assertNotIn('GetCurrentExposureMultiplier()',shader)
