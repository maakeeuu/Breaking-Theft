"""Geometry-level contracts for the nine staged vehicle glass meshes."""
from collections import Counter
import math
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

    def test_two_independent_perforations_on_every_real_curved_pane(self):
        for key,v,t in self.panes:
            _,chart=view(v,t)
            mesh=[tuple(v[i] for i in f) for f in t]
            whole=sum(area(*f) for f in mesh)
            points=[mul(add(add(*f[:2]),f[2]),1/3) for f in mesh]
            c1=chart(points[len(points)//3])
            c2=max(map(chart,points),key=lambda p:length(sub(p,c1)))
            with self.subTest(pane=key,faces=len(t)):
                self.assertGreater(length(sub(c1,c2)),.07)
                one=punch(mesh,chart,c1);two=punch(one,chart,c2)
                a1=sum(area(*f) for f in one);a2=sum(area(*f) for f in two)
                self.assertGreater((whole-a1)/whole,.00001)
                self.assertGreater((a1-a2)/whole,.00001)
                self.assertGreater(a2/whole,.90)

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
        self.assertIn('if(pane.Impacts<2)',s)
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
        self.assertIn('foreach(var mark in wounds)Web(ink,skin,mark)',s)
        self.assertIn('Color(.080f,.102f,.112f,.80f)',s)
        self.assertIn('Color(.77f,.83f,.85f,root?.88f:.79f)',s)
        self.assertIn('w*=.66f',s)
        self.assertIn('Cull Off ZWrite Off ZTest LEqual',shader)
        self.assertIn('ForwardOnly',shader)
        self.assertIn('fracture.renderQueue=3030',s)
        self.assertIn('Transparent+30',shader)
        self.assertNotIn('GetCurrentExposureMultiplier()',shader)
