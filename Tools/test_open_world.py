"""Offline geometry contracts for the 25 km world. Run from the repo; no Unity or GPU required."""
import ast
import gzip
import io
import itertools
from pathlib import Path
import re
import struct
import unittest

ROOT = Path(__file__).resolve().parents[1]
STREET = ROOT / "Albuquerque/Assets/Game/Street.cs"
MESA = ROOT / "Albuquerque/Assets/Interface/Resources/NM/Mesa.abq"
JESSE = ROOT / "Albuquerque/Assets/Game/JesseHouseSite.cs"
VALUES = dict(Limit=12500., West=-55., East=60., Far=-28., Curb=-17.5, WalkFront=-15.65,
              LotW=-5.85, LotE=21.4, LotN=20.5, Desert=-.05)


def number(s):
    """The constructor's static atlas is specified using literals and named constants only."""
    s = re.sub(r"(?<=[0-9])f\b", "", s.strip())
    sign = -1 if s.startswith("-") else 1
    key = s[1:] if sign < 0 else s
    return sign * (VALUES[key] if key in VALUES else float(ast.literal_eval(key)))


def spans(text, name):
    return [tuple(map(number, args.split(","))) for args in re.findall(r"\b" + name + r"\(([^()]*)\);", text)]


def excavated_south(street, site):
    """Model the actual two authored excavation rectangles, rather than a stale
    one-rectangle desert. Validate the source uses these four disjoint remainder
    strips and preserves the generated sand/physical slab calls.
    """
    required = (
        "Rect.MinMaxRect(-Limit,-Limit,Limit,-80f)",
        "foreach(var cut in JesseHouseSite.Excavation)",
        "Mathf.Max(r.xMin,cut.xMin)", "Mathf.Min(r.xMax,cut.xMax)",
        "Mathf.Max(r.yMin,cut.yMin)", "Mathf.Min(r.yMax,cut.yMax)",
        "Remainder(r.xMin,x0,r.yMin,r.yMax)",
        "Remainder(x1,r.xMax,r.yMin,r.yMax)",
        "Remainder(x0,x1,r.yMin,z0)",
        "Remainder(x0,x1,z1,r.yMax)",
        "foreach(var r in south)Sand(r.xMin,r.xMax,r.yMin,r.yMax);",
    )
    for expression in required:
        if expression not in street:
            raise AssertionError(f"source excavation contract missing: {expression}")
    centre = re.search(r"Centre\s*=\s*new\(([^()]*)\)",site)
    assert centre is not None, "missing Jesse parcel centre"
    cx,_,cz=map(number,centre.group(1).split(","))
    author=re.findall(r"WorldCut\(([-.0-9f, ]+)\)",site)
    cuts=[]
    for args in author:
        x0,x1,z0,z1=map(number,args.split(","))
        cuts.append((cx-x1,cx-x0,cz-z1,cz-z0))
    assert len(cuts)==2, "must have both surveyed stair and basement excavation"
    assert cx==-10620 and cz==-3875.1
    assert author==[".83f, 2.65f, 3f, 8.16f","2.12f, 6.32f, -1.67f, 5.37f"]
    south=[(-12500.,12500.,-12500.,-80.)]
    for cut in cuts:
        pieces=[]
        a,b,c,d=cut
        for x,X,z,Z in south:
            x0,x1,z0,z1=max(x,a),min(X,b),max(z,c),min(Z,d)
            if x1<=x0 or z1<=z0:
                pieces.append((x,X,z,Z))
            else:
                pieces.extend(r for r in ((x,x0,z,Z),(x1,X,z,Z),(x0,x1,z,z0),(x0,x1,z1,Z))
                              if r[1]>r[0] and r[3]>r[2])
        south=pieces
    return south,cuts


def inside(p, span):
    x, z = p
    x0, x1, z0, z1 = span[:4]
    return x0 < x < x1 and z0 < z < z1


class World(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.src = STREET.read_text()
        # Constructor data between hole definition and obstacle declaration.
        atlas = cls.src.split("// Exact holes", 1)[1].split("void Solid(", 1)[0]
        # The southern terrain is generated *before* the literal Sand calls,
        # after subtracting the Jesse retaining/stair enclosure.
        south,cls.excavation = excavated_south(cls.src,JESSE.read_text())
        cls.sand = south + spans(atlas, "Sand")
        cls.floors = spans(atlas, "Slab")
        # Ramp plus existing house/pool are authored surfaces, not desert.
        cls.ramp = (4.09, 10.57, -17.5, -17.28)
        cls.lot = (-5.85, 21.4, -15.65, 20.5)

    def test_partition_has_no_voids_and_leaves_existing_interior_and_water_open(self):
        rectangles = [r[:4] for r in self.sand + self.floors] + [self.ramp, self.lot]
        # Include every excavation edge in the sampling grid. The two
        # overlapping cuts are the only deliberately absent desert surface.
        edges=rectangles+self.excavation
        xs = sorted({q for a,b,_,_ in edges for q in (a,b)})
        zs = sorted({q for _,_,a,b in edges for q in (a,b)})
        self.assertEqual((xs[0],xs[-1],zs[0],zs[-1]), (-12500,12500,-12500,12500))
        for xa,xb in zip(xs,xs[1:]):
            for za,zb in zip(zs,zs[1:]):
                p = ((xa+xb)/2,(za+zb)/2)
                excavated=any(inside(p,cut) for cut in self.excavation)
                self.assertEqual(sum(inside(p,r) for r in rectangles),0 if excavated else 1,p)
        self.assertEqual(len(self.sand),13) # same physical parcels after both excavation cuts
        for cut in self.excavation:
            p=((cut[0]+cut[1])/2,(cut[2]+cut[3])/2)
            self.assertFalse(any(inside(p,r) for r in self.sand),p)
        for p in [(0,0),(7,13),(17.57,2)]:
            self.assertTrue(inside(p,self.lot) and not any(inside(p,r) for r in self.sand+self.floors))

    def test_authored_collision_heights_and_former_endpoints(self):
        def read_ground(x,z):
            matching=[r[4] for r in self.floors if inside((x,z),r)]
            matching += [-.05 for r in self.sand if inside((x,z),r)]
            self.assertEqual(len(matching),1,(x,z))
            return matching[0]
        for x in (-54.,-46.,-45.,0.,49.,50.,59.):
            self.assertEqual(read_ground(x,-22.7),-.095)
            self.assertEqual(read_ground(x,-28.7),-.022)
            self.assertEqual(read_ground(x,-17.71),-.085)
            self.assertEqual(read_ground(x,-16.3),0.)
        for x,z in itertools.product((-12499.,0.,12499.),(-12499.,12499.)):
            self.assertEqual(read_ground(x,z),-.05)
        for x in (-56.,61.):
            self.assertEqual(read_ground(x,-22.7),-.05)
        self.assertIn('In(p.x,4.09f,10.57f)',self.src)
        self.assertIn('Mathf.Lerp(-.08f,0,Mathf.InverseLerp(Curb,-17.28f,p.z))',self.src)
        self.assertIn('new Vector3(4.09f,-.08f,Curb)',self.src)
        self.assertIn('new Vector3(10.57f,0,-17.28f)',self.src)
        self.assertIn('Physics.ComputePenetration(hull,to,next,other,pos,rot',self.src)
        self.assertIn('Physics.CheckCapsule',self.src)
        self.assertNotIn('static bool Paved(',self.src)

    def test_cash_uses_real_supported_ground(self):
        # Map pan, world bounds and navigation are tested against the actual
        # C# implementation in test_map_navigation.py and the Player map probe.
        keys=(ROOT/"Albuquerque/Assets/Game/HouseKeys.cs").read_text()
        sample=keys.split("bool Sample(Vector3 from",1)[1].split("float height=",1)[0]
        self.assertLess(sample.index("Physics.Raycast(from,Vector3.down,out sample,range,Mask)"),sample.index("Street.TryOpenGround"))
        self.assertIn("return floor && Street.TryOpenGround",sample)
        self.assertIn("!sample.collider.attachedRigidbody",sample)
        self.assertIn("Mathf.Abs(sample.point.y-y)<.008f",sample)
        self.assertIn("Sample(from,.12f,false,out var foot)",keys)

    def test_runtime_course_asset_has_lane_paint_poles_and_wire_not_end_markers(self):
        stream=io.BytesIO(gzip.decompress(MESA.read_bytes()))
        def u32(): return struct.unpack("<I",stream.read(4))[0]
        groups={}
        for _ in range(u32()):
            tag=stream.read(u32()).decode(); nv,ni=u32(),u32()
            vertices=stream.read(nv*32); stream.seek(ni*4,1)
            if tag.startswith("Course__"):
                groups[tag]=ni
                if tag=="Course__Wire":
                    self.assertTrue(all(y>4 for (y,) in struct.iter_unpack("<4xf24x",vertices)))
        self.assertEqual(stream.read(1),b"")
        self.assertEqual(set(groups),{"Course__Post","Course__Wire","Course__RoadPaint"})
        self.assertTrue(all(groups.values()))


if __name__ == "__main__":
    unittest.main()
