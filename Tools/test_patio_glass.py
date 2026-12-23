"""Offline authoring checks for the two separable patio panes; no game launch needed."""
from collections import Counter
import gzip
from pathlib import Path
import random
import re
import struct
import unittest

ROOT = Path(__file__).resolve().parents[1]
ASSETS = ROOT / "Albuquerque/Assets"
NAMES = ("Outside__WindowFilm", "Slider__WindowFilm")


def docs(path):
    return {int(i): (int(t), text) for t, i, text in
            re.findall(r"^--- !u!(\d+) &(-?\d+)\r?\n(.*?)(?=^--- !u!|\Z)", path.read_text(), re.M | re.S)}


def obj(doc, name):
    ids = [i for i,(typ,txt) in doc.items() if typ == 1 and f"  m_Name: {name}\n" in txt]
    if len(ids) != 1:
        raise ValueError(f"{name}: expected exactly one matching authored object, found {len(ids)}")
    i = ids[0]
    return doc[i][1], {typ: body for typ,body in doc.values() if f"  m_GameObject: {{fileID: {i}}}\n" in body}


def vec(txt, name):
    return tuple(map(float,re.search(r"^  "+name+r": \{x: ([^,]+), y: ([^,]+), z: ([^}]+)\}",txt,re.M).groups()))


def panes():
    result = {}
    with gzip.open(ASSETS / "Art/WhiteHouse.abq","rb") as f:
        def uint(): return struct.unpack("<I",f.read(4))[0]
        for _ in range(uint()):
            name = f.read(uint()).decode()
            nv,ni = uint(),uint()
            if "WindowFilm" not in name:
                f.seek(nv*32+ni*4,1)
                continue
            vertices = [row[:3] for row in struct.iter_unpack("<8f",f.read(nv*32))]
            indices = list(struct.iter_unpack("<3I",f.read(ni*4)))
            result[name] = vertices,indices
    return result


class PatioGlassAuthoring(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.scene = docs(ASSETS / "WhiteResidence.unity")
        cls.targets = docs(ASSETS / "Interface/Resources/NM/ShotTargets.prefab")
        cls.geo = panes()

    def test_exact_panes_and_query_mesh(self):
        self.assertEqual(set(self.geo),set(NAMES))
        for name in NAMES:
            _,scene = obj(self.scene,name)
            go,proxy = obj(self.targets,name)
            self.assertIn("  m_Layer: 30\n",go)
            self.assertIn("  m_Enabled: 1\n",scene[23])
            self.assertIn("  m_IsTrigger: 0\n",proxy[64])
            mesh = lambda text: re.search(r"^  m_Mesh: (.+)$",text,re.M)[1]
            self.assertEqual(mesh(scene[33]),mesh(proxy[64]))
            vertices,tri = self.geo[name]
            self.assertEqual((len(vertices),len(tri)),(24,12))
            self.assertEqual(len(set(vertices)),8)
            for d,extent in enumerate((1.552,2.087,.01)):
                values = [p[d] for p in vertices]
                self.assertAlmostEqual(max(values)-min(values),extent,places=4)
        src = (ASSETS/"Game/PatioGlass.cs").read_text()
        self.assertNotIn("Contains(\"Glass\")",src)
        self.assertNotIn("Resources.Load",src)
        self.assertNotIn("AddComponent<Rigidbody>",src)

    def test_open_center_but_frame_remains_solid(self):
        for name,blocker in zip(NAMES,("Overhead Fixed patio glass","Patio slider")):
            _,comp = obj(self.scene,blocker)
            trans = vec(comp[4],"m_LocalPosition")
            center = vec(comp[65],"m_Center")
            size = vec(comp[65],"m_Size")
            lo = [a+b-c/2 for a,b,c in zip(trans,center,size)]
            hi = [a+b+c/2 for a,b,c in zip(trans,center,size)]
            vertices,_ = self.geo[name]
            a,b = ([fn(p[d] for p in vertices) for d in range(3)] for fn in (min,max))
            self.assertTrue(all(lo[d] < a[d] < b[d] < hi[d] for d in (0,1)))
            bars = [(lo[0],a[0],lo[1],hi[1]),(b[0],hi[0],lo[1],hi[1]),
                    (a[0],b[0],lo[1],a[1]),(a[0],b[0],b[1],hi[1])]
            area = sum((x1-x0)*(y1-y0) for x0,x1,y0,y1 in bars)
            self.assertAlmostEqual(area + (b[0]-a[0])*(b[1]-a[1]), size[0]*size[1])
            for ix in range(101):
                for iy in range(101):
                    x = lo[0]+(ix+.5)/101*size[0]
                    y = lo[1]+(iy+.5)/101*size[1]
                    self.assertEqual(sum(x0 <= x < x1 and y0 <= y < y1 for x0,x1,y0,y1 in bars),
                                     int(not (a[0] <= x < b[0] and a[1] <= y < b[1])))

    def test_fracture_faces_cover_intact_rectangle(self):
        mix = lambda a,b,t: tuple(u+(v-u)*t for u,v in zip(a,b))
        def area(a,b,c): return ((b[0]-a[0])*(c[1]-a[1])-(b[1]-a[1])*(c[0]-a[0]))/2
        corners = [(-.776,-1.0435),(.776,-1.0435),(.776,1.0435),(-.776,1.0435)]
        for seed in range(50):
            rand = random.Random(seed)
            focus = (rand.uniform(-.14,.14),rand.uniform(-.19,.19))
            rim = []
            for i,c in enumerate(corners):
                rim += [c,mix(c,corners[(i+1)%4],rand.uniform(.35,.65))]
            ring = [mix(focus,p,rand.uniform(.28,.48)) for p in rim]
            edges = Counter(); total = 0
            for i in range(8):
                j=(i+1)%8
                for a,b,c in ((focus,ring[i],ring[j]),(ring[i],rim[i],rim[j]),(ring[i],rim[j],ring[j])):
                    self.assertGreater(area(a,b,c),0)
                    total += area(a,b,c)
                    for x,y in ((a,b),(b,c),(c,a)): edges[tuple(sorted([x,y]))] += 1
            self.assertAlmostEqual(total,1.552*2.087)
            self.assertEqual(Counter(edges.values()),{1:8,2:32})

if __name__ == "__main__":
    unittest.main()
