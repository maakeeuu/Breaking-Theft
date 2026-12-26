"""Static Jesse-house validation. The interactive player probe covers shot/door behavior."""
from collections import defaultdict, Counter
import math
import re
from pathlib import Path
import unittest

ROOT=Path(__file__).resolve().parents[1]
ASSETS=ROOT/"Albuquerque/Assets"
GAME=ASSETS/"Game"
PREFAB=ASSETS/"Resources/Landmarks/JesseHouse.prefab"
PREFIX="PANE_JESSE_"


def docs(text):
    return {int(i):(int(t),src) for t,i,src in
            re.findall(r"^--- !u!(\d+) &(-?\d+)\r?\n(.*?)(?=^--- !u!|\Z)",text,re.M|re.S)}


def field(src,key):
    return re.search(rf"^  {key}: (.*)$",src,re.M).group(1)


def ref(src,key):
    return int(re.fullmatch(r"\{fileID: (-?\d+)\}",field(src,key)).group(1))


def vec(text):
    return tuple(float(x) for x in re.findall(r"[xyz]: ([^, }]+)",text))


def dot(a,b):
    return sum(x*y for x,y in zip(a,b))


def sub(a,b):
    return tuple(x-y for x,y in zip(a,b))


def cross(a,b):
    return (a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0])


def expected_panes():
    # Authored exterior schedule frozen by architecture, not derived from
    # baked renderer names. Dropping a whole window therefore fails this test.
    groups={
        "BATH_E":(1,1),"BATH_UP_E":(1,1),"BED_BAY_E":(3,2),
        "DINING_TOWER_S":(3,3),"LIVING_S":(3,2),"LIVING_W_ARCH":(4,3),
        "MASTER_W1":(2,3),"MASTER_W2":(2,3),"TOWER_S":(2,3),
        "WING_CLERESTORY_1":(2,1),"WING_CLERESTORY_2":(2,1),
    }
    for name in ("FAMILY_A_L","FAMILY_A_R","FAMILY_B_L","FAMILY_B_R"):
        groups[name]=(2,3)
    for name in ("FAMILY_N1","FAMILY_N2","FAMILY_N3","GARAGE_REAR","GARAGE_W",
                 "KITCHEN_E1","KITCHEN_E2","KITCHEN_S","LAUNDRY_E","LAUNDRY_N",
                 "MASTER_N1","MASTER_N2","TOWER_W1","TOWER_W2",
                 "BED_N1","BED_N2","BED_REAR_E","BED_SIDE_S","DINING_E"):
        groups[name]=(2,2)
    rectangles={f"{PREFIX}{name}_C{c:02d}_R{r:02d}"
                for name,(columns,rows) in groups.items()
                for c in range(1,columns+1) for r in range(1,rows+1)}
    radial={f"{PREFIX}LIVING_W_ARCH_FAN_{ring}_{i:02d}"
            for ring in ("IN","OUT") for i in range(1,7)}
    leaves={f"{PREFIX}{name}_C{c:02d}_R{r:02d}":"DOOR_JESSE_"+name
            for name in ("FAMILY_A_L","FAMILY_A_R","FAMILY_B_L","FAMILY_B_R")
            for c in range(1,3) for r in range(1,4)}
    return rectangles,radial,leaves


def script_guid(name):
    return re.search(r"guid: (\w+)",(GAME/(name+".cs.meta")).read_text()).group(1)


class JesseGlassAuthoring(unittest.TestCase):
    def test_scoped_live_dispatch(self):
        src=(GAME/"JesseHousePane.cs").read_text()
        gun=(GAME/"Revolver.cs").read_text()
        for written in ("TryGetComponent<JesseHousePane>", "struck != query", "query.enabled = false",
                        "movement.enabled = false", "glass.enabled = false", "MesaGlassBurst.MakeChime()"):
            self.assertIn(written,src)
        for written in ("glass.TryBreak(hit.house)", "windows.TryBreak(hit.house,direction)",
                        "officeGlass.TryBreak(hit.house,direction)", "jesseGlass.TryBreak(hit.house,direction)",
                        "hit.vehicleOwner.StrikeSurface(hit.car"):
            self.assertIn(written,gun)
        self.assertIn("jesseGlass.Dispose();",gun)
        self.assertIn("jesseGlass.Broken",gun)

    def test_independent_serialized_panes(self):
        data=docs(PREFAB.read_text(encoding="utf-8-sig"))
        script=re.search(r"guid: (\w+)",(GAME/"JesseHousePane.cs.meta").read_text()).group(1)
        body=lambda i:data[i][1]
        go=lambda i:ref(body(i),"m_GameObject")
        names={i:field(s,"m_Name") for i,(t,s) in data.items() if t==1}
        components=defaultdict(lambda:defaultdict(list))
        for i,(t,s) in data.items():
            if t!=1 and "  m_GameObject: " in s:components[go(i)][t].append(i)
        def only(o,t):
            self.assertEqual(len(components[o][t]),1,names[o])
            return components[o][t][0]
        marks=[(i,s) for i,(t,s) in data.items() if t==114 and "guid: "+script+"," in s]
        self.assertGreater(len(marks),1,"rebake actual independently authored panes first")
        visual_names=[n for n in names.values() if n.startswith(PREFIX)]
        visuals=set(visual_names)
        self.assertEqual(len(visual_names),len(visuals),"duplicate authored pane visual")
        rectangles,radial,leaves=expected_panes()
        self.assertEqual((len(rectangles),len(radial),len(leaves)),(157,12,24))
        self.assertEqual(visuals,rectangles|radial)
        # Exact two overhead garage assemblies and 22 hinged leaf controllers;
        # use script GUIDs so similarly named material packets cannot count.
        hinge_guid=script_guid("SaulOfficeDoor")
        garage_guid=script_guid("JesseGarageDoor")
        hinges={go(i):s for i,(t,s) in data.items() if t==114 and "guid: "+hinge_guid+"," in s}
        garages={go(i):s for i,(t,s) in data.items() if t==114 and "guid: "+garage_guid+"," in s}
        hinge_ids=("BATH_MAIN","BATH_UPPER","BAY_CLOSET","BEDROOM_BAY","BEDROOM_NORTH","BEDROOM_TOWER",
                   "FAMILY_A_L","FAMILY_A_R","FAMILY_B_L","FAMILY_B_R","FRONT","GARAGE_SIDE","KITCHEN",
                   "KITCHEN_SIDE","LAUNDRY","LAUNDRY_REAR","MASTER","MASTER_BATH","MASTER_CLOSET",
                   "MASTER_ROBE","UPPER_STORE","YARDGATE")
        self.assertEqual(Counter(names[i] for i in hinges),Counter("DOOR_JESSE_"+n for n in hinge_ids))
        self.assertEqual(Counter(names[i] for i in garages),Counter(("GARAGE_JESSE_MAIN","GARAGE_JESSE_SECOND")))
        rigs=set(hinges)|set(garages)
        for obj,s in {**hinges,**garages}.items():
            self.assertEqual(field(s,"m_Enabled"),"1")
            self.assertEqual(names[obj].split("_",1)[1],field(s,"doorId"))
        def ancestors(obj):
            t=only(obj,4)
            seen=set()
            while t:
                self.assertNotIn(t,seen,"cyclic prefab transform chain")
                seen.add(t)
                yield go(t)
                t=ref(body(t),"m_Father")
        self.assertEqual(Counter(n for n in names.values() if n.startswith("SHOT_"+PREFIX)),
                         Counter("SHOT_"+n for n in visuals))
        # Architectural glass has its own material, unlike small interior
        # props/mirrors. No batched or unmarked window glass can remain intact.
        baked=ASSETS/"Art/JesseHouse/Baked/Materials/JH_Glass.mat.meta"
        glass_guid=re.search(r"guid: (\w+)",baked.read_text()).group(1)
        rendered_glass={i for i,(t,s) in data.items() if t==23 and glass_guid in s}
        self.assertEqual(rendered_glass,{ref(s,"glass") for _,s in marks})
        expected={"SHOT_"+n for n in visuals}
        self.assertEqual(Counter(names[go(i)] for i,_ in marks),Counter(expected))
        self.assertEqual(Counter(n for n in names.values() if n.startswith("COL_"+PREFIX)),
                         Counter("COL_"+n for n in visuals))
        seen,meshes=set(),set()
        shaped=0
        for marker,s in marks:
            query,movement,glass=(ref(s,k) for k in ("query","movement","glass"))
            qo,mo,vo=(go(i) for i in (query,movement,glass))
            name=names[vo]
            with self.subTest(pane=name):
                self.assertEqual(names[qo],"SHOT_"+name)
                self.assertEqual(names[mo],"COL_"+name)
                self.assertEqual(qo,go(marker))
                self.assertEqual(len({qo,mo,vo}),3)
                for obj in (qo,mo,vo):
                    actual={names[i] for i in set(ancestors(obj))&rigs}
                    self.assertEqual(actual,{leaves[name]} if name in leaves else set(),
                                     "moving pane and exact proxies must follow the same hinge")
                kind=data[query][0]
                self.assertEqual(kind,64 if name in radial else 65,
                                 "radial sectors require exact convex prism and rects keep exact box")
                self.assertEqual(field(s,"lettering"),"[]")
                self.assertEqual(data[movement][0],kind)
                self.assertEqual(data[glass][0],23)
                self.assertEqual(only(qo,kind),query)
                self.assertEqual(only(mo,kind),movement)
                self.assertEqual(only(vo,23),glass)
                self.assertEqual(field(body(qo),"m_Layer"),"30")
                self.assertNotEqual(field(body(mo),"m_Layer"),"30")
                self.assertEqual(field(body(query),"m_IsTrigger"),"0")
                self.assertEqual(field(body(movement),"m_IsTrigger"),"0")
                self.assertRegex(body(query),r"  m_ExcludeLayers:\n    serializedVersion: 2\n    m_Bits: 4294967295")
                for c in (query,movement,glass):
                    self.assertEqual(field(body(c),"m_Enabled"),"1")
                # Query and movement have identical local geometry and pose.
                qt=body(only(qo,4))
                self.assertEqual(ref(qt,"m_Father"),only(mo,4))
                self.assertEqual(vec(field(qt,"m_LocalPosition")),(0,0,0))
                self.assertEqual(vec(field(qt,"m_LocalScale")),(1,1,1))
                self.assertEqual(field(qt,"m_LocalRotation"),"{x: 0, y: 0, z: 0, w: 1}")
                if kind==65:
                    for k in ("m_Size","m_Center"):
                        self.assertEqual(vec(field(body(query),k)),vec(field(body(movement),k)))
                else:
                    shaped+=1
                    self.assertEqual(field(body(query),"m_Convex"),"1")
                    self.assertEqual(field(body(movement),"m_Convex"),"1")
                    self.assertEqual(field(body(query),"m_Mesh"),field(body(movement),"m_Mesh"))
                self.assertTrue(seen.isdisjoint((query,movement,glass)),"one hit would remove another pane")
                seen.update((query,movement,glass))
                mesh=field(body(only(vo,33)),"m_Mesh")
                self.assertNotIn(mesh,meshes,"merged/duplicate pane asset")
                meshes.add(mesh)
                centre=vec(field(s,"centreLocal"))
                normal=vec(field(s,"normalLocal"))
                self.assertAlmostEqual(dot(normal,normal),1.,places=4)
                polygon=re.search(r"^  outline:\n((?:  - \{[^}]+\}\n)+)",s,re.M)
                self.assertIsNotNone(polygon,"the exact shard footprint must be baked with every pane")
                points=[vec(line) for line in polygon.group(1).splitlines()]
                self.assertGreaterEqual(len(points),3)
                self.assertEqual(len(set(points)),len(points))
                # Every convex edge has positive winding around the interior aim
                # point, and lies on the same broad-side projection plane.
                for i,p in enumerate(points):
                    q=points[(i+1)%len(points)]
                    self.assertAlmostEqual(dot(sub(p,centre),normal),0.,places=4)
                    self.assertGreater(dot(cross(sub(q,p),sub(centre,p)),normal),1e-8,name)
        self.assertEqual(shaped,12,"all radial panes must be real convex shapes, not slabs")


if __name__=="__main__":
    unittest.main()
