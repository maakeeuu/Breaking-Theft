"""Offline checks for the exact archive -> inset payload -> shipped scene path."""
import json
import math
import re
import unittest

from house_openings import ART, FACES, PATCH, encode, groups

def chunks(values,n):
    return [tuple(values[i:i+n]) for i in range(0,len(values),n)]

def apply(vertices, triangles, patch):
    chosen={}
    for i,expected in enumerate(chunks(patch['old'],8)):
        index=[j for j,v in enumerate(vertices) if all(sum((v[k]-expected[k])**2 for k in ks)<4e-10
            for ks in (range(3),range(3,6),range(6,8)))]
        if len(index)!=1: raise ValueError(f"{patch['name']}: {expected}: {index}")
        chosen[index[0]]=i//4
    keep=[t for t in triangles if not (all(i in chosen for i in t) and len({chosen[i] for i in t})==1)]
    if len(keep)!=len(triangles)-4: raise ValueError("unexpected source patches")
    v=chunks(patch['add'],8); t=chunks(patch['tris'],3)
    return vertices+v, keep+[tuple(len(vertices)+i for i in tri) for tri in t]

def crosses(x,y,lo,hi,verts,triangles):
    hits=[]
    for tri in triangles:
        p,q,r=[verts[i] for i in tri]
        ab=(q[0]-p[0],q[1]-p[1]);ac=(r[0]-p[0],r[1]-p[1]);d=(x-p[0],y-p[1])
        det=ab[0]*ac[1]-ab[1]*ac[0]
        if abs(det)<1e-10: continue
        u=(d[0]*ac[1]-d[1]*ac[0])/det;v=(ab[0]*d[1]-ab[1]*d[0])/det
        z=p[2]+u*(q[2]-p[2])+v*(r[2]-p[2])
        if min(u,v,1-u-v)>=-1e-6 and lo<z<hi:hits.append(z)
    return hits

class HouseGlazing(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.patches={g['name']:g for g in json.loads(PATCH.read_text())['groups']}
        cls.mesh={name:(v,t) for name,v,t in groups(set(FACES)|{
            'BronzeGlass','Shell__BronzeGlass','Outside__BronzeGlass','Day','Shell__Day','Ensuite__Sheer'})}
        cls.final={name:apply(*cls.mesh[name],p) for name,p in cls.patches.items()}
        cls.scene=(ART.parent/'WhiteResidence.unity').read_text()
        docs=re.split(r'(?=^--- !u!)',cls.scene,flags=re.M)
        names={re.search(r'!u!1 &(\d+)',s)[1]:re.search(r'^  m_Name: (.*)$',s, re.M)[1]
               for s in docs if s.startswith('--- !u!1 &')}
        cls.render={names[re.search(r'm_GameObject: \{fileID: (\d+)\}',s)[1]]:s
                    for s in docs if s.startswith('--- !u!23 &')}
    def test_exact_payload_and_original_frame_geometry(self):
        self.assertEqual(PATCH.read_text(),encode())
        self.assertEqual(set(self.patches),set(FACES))
        for name,(v,t) in self.final.items():
            old,old_t=self.mesh[name]
            self.assertEqual(v[:len(old)],old)
            retained=[tri for tri in t if max(tri)<len(old)]
            self.assertEqual(len(retained),len(old_t)-4)
            retained_set=set(retained)
            self.assertEqual(retained,[tri for tri in old_t if tri in retained_set])
            for tri in t[len(retained):]:
                p,q,r=[v[i] for i in tri]
                a=[j-i for i,j in zip(p[:3],q[:3])];b=[j-i for i,j in zip(p[:3],r[:3])]
                cross=[a[(k+1)%3]*b[(k+2)%3]-a[(k+2)%3]*b[(k+1)%3] for k in range(3)]
                self.assertGreater(sum(c*n for c,n in zip(cross,p[3:6])),1e-7,(name,tri))
                self.assertTrue(all(math.isfinite(x) for vtx in (p,q,r) for x in vtx))
    def test_real_through_openings_not_glass_painted_over_solids(self):
        for name in FACES:
            _,(near,far),hole=FACES[name]
            for u in (.12,.34,.72,.93):
                for v in (.11,.83):
                    x=hole[0]+u*(hole[2]-hole[0]);y=hole[1]+v*(hole[3]-hole[1])
                    if name=='Ensuite__Oak' and 17.78<x<17.83:continue
                    self.assertTrue(crosses(x,y,near-.001,far+.001,*self.mesh[name]),name)
                    self.assertFalse(crosses(x,y,near-.001,far+.001,*self.final[name]),name)
            # Original surrounding board still occludes on both sides.
            rect=FACES[name][0]; x=(rect[0]+hole[0])/2;y=(rect[1]+hole[1])/2
            self.assertGreaterEqual(len(crosses(x,y,near-.001,far+.001,*self.final[name])),2,name)
        self.assertTrue(crosses(17.807,2.52,6.795,6.851,*self.final['Ensuite__Oak']))  # actual central mullion
    def test_baked_transparent_surfaces_and_generated_lighting(self):
        film=(ART.parent/'Materials/WindowFilm.mat.meta').read_text().split('guid: ')[1].splitlines()[0]
        for n in ('BronzeGlass','Shell__BronzeGlass','Outside__BronzeGlass','Ensuite__Sheer',
                  'Outside__WindowFilm','Slider__WindowFilm'):
            s=self.render[n];self.assertIn(film,s);self.assertIn('  m_CastShadows: 0\n',s)
            self.assertIn('  m_RayTracingMode: 0\n',s);self.assertIn('  m_Enabled: 1\n',s)
        for n in ('Day','Shell__Day'): self.assertIn('  m_Enabled: 0\n',self.render[n])
        for a,b,n in [('Day','BronzeGlass',4),('Shell__Day','Shell__BronzeGlass',6)]:
            for k in (a,b): self.assertEqual(len(self.mesh[k][1]),12*n,k)
        self.assertEqual(len(self.mesh['Outside__BronzeGlass'][1]),12)
        self.assertEqual(len(self.mesh['Ensuite__Sheer'][1]),12)  # solid plate, not fabric folds
        sheer=(ART.parent/'Materials/Sheer.mat').read_text()
        for prop in ('_SurfaceType: 1','_DOUBLESIDED_ON','_ZWrite: 0','m_CustomRenderQueue: 3000',
                     'a: 0.33}', 'a91168346141eb6489f3ac1f1a4ba389'):
            self.assertIn(prop,sheer)
        self.assertNotIn('_EMISSIVE_COLOR_MAP',sheer)
        day=(ART.parent/'Game/DayNight.cs').read_text()
        for n in ('Day','Sheer','Shell__BronzeGlass','Ensuite__Sheer'):
            self.assertNotIn('case "'+n+'":',day)
        for n in ('case "Crawl__CwVent":','l.type==LightType.Rectangle','light.intensity=intensity*'):
            self.assertIn(n,day)
        for n in ('Sheer','Bedroom__Sheer','Nursery__Sheer'):
            self.assertIn('  m_Enabled: 1\n',self.render[n])
        self.assertNotIn('m_DisplayAreaLightEmissiveMesh: 1',self.scene)
