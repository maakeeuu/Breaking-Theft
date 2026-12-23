"""Validate every shipped pane, independent of the grouping generator."""
from collections import Counter,defaultdict
import gzip,struct,unittest
from house_openings import ART,groups

OUT=ART.parent/'Interface/Resources/NM/HousePanes.abq'
SOURCES={'BronzeGlass':4,'Shell__BronzeGlass':6,'Outside__BronzeGlass':1,'Ensuite__Sheer':1}
def read():
    with gzip.open(OUT,'rb') as f:
        def uint():return struct.unpack('<I',f.read(4))[0]
        for _ in range(uint()):
            name=f.read(uint()).decode();nv,ni=uint(),uint()
            yield name,list(struct.iter_unpack('<8f',f.read(32*nv))),list(struct.iter_unpack('<3I',f.read(4*ni)))

def face(v,t):
    a,b,c=(v[i] for i in t)
    return min((a,b,c),(b,c,a),(c,a,b))

class BreakableHouseWindows(unittest.TestCase):
    def test_individual_closed_panes_match_all_original_faces(self):
        self.assertTrue(OUT.is_file(),'Missing independent glazing targets')
        expected={n:Counter(face(v,t) for t in tris) for n,v,tris in groups(SOURCES)}
        result=defaultdict(Counter);counts=Counter();logical=defaultdict(list)
        for name,v,tris in read():
            g,k=name.split('@');counts[g]+=1;logical[k].append(g)
            self.assertEqual(len(tris),12)
            pts={p[:3] for p in v};self.assertEqual(len(pts),8)
            dims=[max(p[i] for p in pts)-min(p[i] for p in pts) for i in range(3)]
            axis=dims.index(min(dims));self.assertIn(axis,(0,2));self.assertTrue(.005<dims[axis]<.04)
            for sign in (-1,1):
                self.assertEqual(sum(all(sign*v[i][axis+3]>.99 for i in t) for t in tris),2)
            result[g].update(face(v,t) for t in tris)
        self.assertEqual(dict(result),expected);self.assertEqual(dict(counts),SOURCES)
        self.assertEqual(len(logical),11)
        self.assertCountEqual(logical['BedroomWest'],['Outside__BronzeGlass','Shell__BronzeGlass'])
    def test_live_dispatch(self):
        gun=(ART.parent/'Game/Revolver.cs').read_text()
        for required in ('windows.TryBreak(hit.house','glass.TryBreak(hit.house)','walk.Car.StrikeSurface(hit.car'):
            self.assertIn(required,gun)
