"""Windshield surface contracts on shipped geometry (no Unity installation required)."""
import math
from pathlib import Path
import unittest
from test_mesa_window_archive import archive, components

GAME=Path(__file__).resolve().parents[1]/'Albuquerque/Assets/Game'

class ShippedWindshield(unittest.TestCase):
    def setUp(self):
        v,t=archive()[0]['Body__Windshield']
        self.v = v
        self.t=max(components(v,t),key=len)

    def test_chart_is_one_to_one_on_every_face(self):
        def uv(i):
            x,y,z=self.v[i][:3];return x,.6*y-.8*z
        signs=[]
        for a,b,c in self.t:
            a,b,c=map(uv,(a,b,c));signs.append((b[0]-a[0])*(c[1]-a[1])-(c[0]-a[0])*(b[1]-a[1]))
        self.assertTrue(min(signs)>1e-6 or max(signs)<-1e-6)
        self.assertIn('p.y*.6f-p.z*.8f', (GAME/'WindshieldFilm.cs').read_text())

    def test_visible_edge_remnants_keep_under_five_percent_of_real_pane(self):
        from collections import Counter
        edges=Counter(tuple(sorted((f[n],f[(n+1)%3]))) for f in self.t for n in range(3))
        area=remains=0
        for f in self.t:
            a,b,c=[self.v[i][:3] for i in f]
            p=[bi-ai for ai,bi in zip(a,b)];q=[ci-ai for ai,ci in zip(a,c)]
            face=.5*math.sqrt(sum((p[(i+1)%3]*q[(i+2)%3]-p[(i+2)%3]*q[(i+1)%3])**2 for i in range(3)))
            area+=face
            for n in range(3):
                if edges[tuple(sorted((f[n],f[(n+1)%3])))]==1:
                    remains+=face*.26*.76 # max depth toward internal vertex times edge-length fraction
        self.assertGreater(remains,.003*area)
        self.assertLess(remains,.05*area)

    def test_gun_and_real_body_crossing_have_distinct_entry_points(self):
        s=(GAME/'MesaWindows.cs').read_text()
        self.assertIn('film.Puncture(',s)
        crossing=s.split('internal bool CrossFront(',1)[1].split('internal void Shatter(',1)[0]
        self.assertIn('Release(', crossing)
        self.assertNotIn('Shatter(new MesaSurface',crossing)
        self.assertIn('if(id==0 && !film.Punctured)',s)
        self.assertIn('film.TearOut()',s)
        self.assertIn('PlayerWindshield()', (GAME/'PlayerHitsProbe.cs').read_text())
