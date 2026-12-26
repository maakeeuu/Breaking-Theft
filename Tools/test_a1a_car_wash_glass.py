"""Static audit of the A1A landmark's independently shatterable authored glazing.

This checks the serialized prefab only. A Unity runtime probe is still required
to verify aiming, collision ordering, shards, sound and the surviving geometry.
"""
from collections import Counter, defaultdict
import json
from pathlib import Path
import re
import unittest

ROOT = Path(__file__).resolve().parents[1]
ASSETS = ROOT / "Albuquerque/Assets"
ART = ASSETS / "Art/A1ACarWash/Baked"
PREFAB = ASSETS / "Resources/Landmarks/A1ACarWash.prefab"
SCRIPT = ASSETS / "Game/SaulOfficePane.cs.meta"
PREFIX = "PANE_A1A_"


def docs(text):
    return {int(i): (int(t), src) for t, i, src in
            re.findall(r"^--- !u!(\d+) &(-?\d+)\r?\n(.*?)(?=^--- !u!|\Z)", text, re.M | re.S)}


def field(src, key):
    return re.search(rf"^  {key}: (.*)$", src, re.M).group(1)


def ref(src, key):
    return int(re.fullmatch(r"\{fileID: (-?\d+)\}", field(src, key)).group(1))


def vec(src, key):
    value = field(src, key)
    return tuple(float(x) for x in re.findall(r"\w+: ([^, }]+)", value))


def guid(src):
    return re.search(r"guid: ([0-9a-f]{32})", src).group(1)


def meta_guid(path):
    return guid(path.read_text(encoding="utf-8-sig"))


def arch_ids():
    # The source has twelve bays on each long elevation, with the public
    # entrance splitting S00 into two glass strips on the left and one right.
    tags = [f"N{i:02d}" for i in range(12)] + [f"S{i:02d}" for i in range(1,12)]
    ids = {f"SIDE_{tag}_{n:02d}" for tag in tags for n in range(1,4)}
    ids.update(("SIDE_S00L_01","SIDE_S00L_02","SIDE_S00R_01",
                "PUBLIC_ENTRY_TRANSOM","PUBLIC_ENTRY_LEAF"))
    for end in ("WEST","EAST"):
        ids.update(f"UPPER_{end}_{c:02d}_{r:02d}" for c in range(1,11) for r in range(1,4))
        ids.update(f"GROUND_{end}_{n:02d}" for n in range(1,6))
        ids.update(f"SHUTTER_{end}_{n:02d}" for n in range(1,9))
    return ids


class A1AGlassAuthoring(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.data = docs(PREFAB.read_text(encoding="utf-8-sig"))
        cls.names = {i:field(s,"m_Name") for i,(t,s) in cls.data.items() if t==1}
        cls.components = defaultdict(lambda:defaultdict(list))
        for i,(t,s) in cls.data.items():
            if t!=1 and "  m_GameObject: " in s:
                cls.components[ref(s,"m_GameObject")][t].append(i)
        script = meta_guid(SCRIPT)
        cls.markers = {i:s for i,(t,s) in cls.data.items() if t==114 and "guid: "+script+"," in s}
        cls.panes = defaultdict(list)
        for i,s in cls.markers.items():
            obj = ref(s,"m_GameObject")
            cls.panes[cls.names[obj]].append(i)
        # All architectural glass finishes are relevant, including opaque
        # tint glass; prop equipment material A1P_Glass is not a window.
        catalog=json.loads((ART.parent/"A1AMaterialCatalog.json").read_text(encoding="utf-8-sig"))
        cls.glass_guids = {m["name"]:meta_guid(ART/"Materials"/(m["name"]+".mat.meta"))
                           for m in catalog["materials"]
                           if m["surface"]=="glass" and m["name"].startswith("CW_")}
        cls.glass_mats = set(cls.glass_guids.values())

    def body(self,i):
        return self.data[i][1]

    def go(self,component):
        return ref(self.body(component),"m_GameObject")

    def only(self,obj,typ):
        result = self.components[obj][typ]
        self.assertEqual(len(result),1,f"{self.names[obj]} should have exactly one component of type {typ}")
        return result[0]

    def expected(self):
        return {PREFIX+name for name in arch_ids()}

    def test_exact_section_set_and_no_unmarked_window_material(self):
        expected = self.expected()
        self.assertEqual(len(arch_ids()),160)
        # Compare all actual objects and markers, with multiplicity, so
        # duplicated names or an unassigned glass/query cannot pass.
        for prefix,kind in (("","visual"),("COL_","movement"),("SHOT_","query")):
            ids = [name for name in self.names.values() if name.startswith(prefix+PREFIX)]
            self.assertEqual(Counter(ids),Counter(prefix+n for n in expected),kind)
        self.assertEqual({name:len(markers) for name,markers in self.panes.items()},
                         {"SHOT_"+name:1 for name in expected})
        glass_renderers = {
            i for i,(t,s) in self.data.items()
            if t==23 and any(m in s for m in self.glass_mats)
        }
        self.assertEqual(glass_renderers,{ref(s,"glass") for s in self.markers.values()},
                         "a storefront/clerestory/shutter material renderer is left unmarked or batched")

    def test_gable_rows_keep_clear_bottom_and_independent_gray_blue_upper(self):
        counts=Counter()
        for end in ("WEST","EAST"):
            for col in range(1,11):
                for row in range(1,4):
                    name=f"{PREFIX}UPPER_{end}_{col:02d}_{row:02d}"
                    marker,=self.panes["SHOT_"+name]
                    renderer=self.body(ref(self.body(marker),"glass"))
                    outside_col=10-col if end=="WEST" else col-1
                    # Both end facades alternate the upper two rows as viewed
                    # from outdoors, with clear glass across the bottom row.
                    expected="CW_Glass" if row==1 else (
                        "CW_GlassOpaqueGrey" if (outside_col+3-row)%2==0 else "CW_GlassSkyBlue")
                    actual={n for n,g in self.glass_guids.items() if g in renderer}
                    self.assertEqual(actual,{expected},name)
                    counts[expected]+=1
        self.assertEqual(counts,{"CW_Glass":20,"CW_GlassOpaqueGrey":20,"CW_GlassSkyBlue":20})

    def test_isolated_refs_meshes_and_query_pose(self):
        self.assertTrue(self.markers,"bake A1A's glass before testing")
        claimed, meshes = set(),set()
        for marker,s in self.markers.items():
            q, movement, glass = (ref(s,k) for k in ("query","movement","glass"))
            qo,mo,go = (self.go(i) for i in (q,movement,glass))
            name = self.names[go]
            with self.subTest(section=name):
                self.assertEqual((self.data[q][0],self.data[movement][0],self.data[glass][0]),(65,65,23))
                self.assertEqual(qo,self.go(marker))
                self.assertEqual(self.names[qo],"SHOT_"+name)
                self.assertEqual(self.names[mo],"COL_"+name)
                self.assertEqual(len({qo,mo,go}),3)
                for obj in (qo,mo,go):
                    self.assertEqual(field(self.body(obj),"m_IsActive"),"1")
                self.assertEqual(field(self.body(qo),"m_Layer"),"30")
                self.assertNotEqual(field(self.body(mo),"m_Layer"),"30")
                self.assertNotEqual(field(self.body(go),"m_Layer"),"30")
                self.assertEqual(self.only(qo,65),q)
                self.assertEqual(self.only(mo,65),movement)
                self.assertEqual(self.only(go,23),glass)
                self.assertEqual(field(s,"m_Enabled"),"1")
                self.assertEqual(field(s,"lettering"),"[]","A1A's current opaque signs must not be hidden with a pane")
                self.assertEqual(field(self.body(glass),"m_Enabled"),"1")
                for c in (q,movement):
                    self.assertEqual(field(self.body(c),"m_Enabled"),"1")
                    self.assertEqual(field(self.body(c),"m_IsTrigger"),"0")
                self.assertRegex(self.body(q),r"  m_ExcludeLayers:\n    serializedVersion: 2\n    m_Bits: 4294967295")
                self.assertTrue(claimed.isdisjoint((q,movement,glass)),"one hit would remove another pane")
                claimed.update((q,movement,glass))
                query_t = self.body(self.only(qo,4))
                self.assertEqual(ref(query_t,"m_Father"),self.only(mo,4))
                self.assertEqual(vec(query_t,"m_LocalPosition"),(0,0,0))
                self.assertEqual(vec(query_t,"m_LocalRotation"),(0,0,0,1))
                self.assertEqual(vec(query_t,"m_LocalScale"),(1,1,1))
                self.assertEqual(vec(self.body(q),"m_Size"),vec(self.body(movement),"m_Size"))
                self.assertEqual(vec(self.body(q),"m_Center"),vec(self.body(movement),"m_Center"))
                dims=sorted(vec(self.body(q),"m_Size"))
                self.assertGreater(dims[0],0)
                self.assertLess(dims[0],.2,"not a narrow glass slab")
                self.assertGreater(dims[1],dims[0]*2)
                mesh = guid(field(self.body(self.only(go,33)),"m_Mesh"))
                self.assertNotIn(mesh,meshes,"independent panes must not share an aggregated mesh")
                meshes.add(mesh)
                self.assertEqual(mesh,meta_guid(ART/"Meshes"/(name+".asset.meta")))

    def named(self,name):
        matches = [i for i,n in self.names.items() if n==name]
        self.assertEqual(len(matches),1,f"expected exactly one {name}")
        return matches[0]

    def ancestors(self,obj):
        t = self.only(obj,4)
        seen = set()
        while t:
            self.assertNotIn(t,seen,"cyclic prefab transform chain")
            seen.add(t)
            yield self.go(t)
            t = ref(self.body(t),"m_Father")

    def test_public_door_moves_only_its_leaf_glass_and_frame(self):
        # The public entry is now an actual hinged door rather than a fixed
        # propped-open panel. The transom and the structural aperture stay
        # stationary, and breaking the glass must not damage the moving frame.
        public = self.named("DOOR_A1A_PUBLIC_ENTRY")
        script = meta_guid(ASSETS/"Game/SaulOfficeDoor.cs.meta")
        rigs = {self.go(i):s for i,(t,s) in self.data.items()
                if t==114 and "guid: "+script+"," in s}
        self.assertEqual(set(rigs),{public,self.named("DOOR_A1A_STAFF")})
        self.assertEqual(field(rigs[public],"doorId"),"A1A_PUBLIC_ENTRY")
        self.assertEqual(field(rigs[public],"m_Enabled"),"1")
        self.assertGreater(float(field(rigs[public],"width")),1.0)
        self.assertGreater(abs(float(field(rigs[public],"openAngle"))),60.0)
        self.assertLessEqual(abs(float(field(rigs[public],"openAngle"))),110.0)
        leaf = PREFIX+"PUBLIC_ENTRY_LEAF"
        all_pane_components = set()
        for marker,s in self.markers.items():
            q, movement, glass = (ref(s,k) for k in ("query","movement","glass"))
            all_pane_components.update((q,movement,glass))
            name = self.names[self.go(glass)]
            for c in (q,movement,glass):
                obj = self.go(c)
                door_ancestors = set(self.ancestors(obj)) & set(rigs)
                self.assertEqual(door_ancestors, {public} if name==leaf else set(),
                                 f"moving door hierarchy incorrect for {self.names[obj]}")
        for suffix in ("LEFT","RIGHT","TOP","BOTTOM"):
            col = self.named("COL_FRAME_PUBLIC_LEAF_"+suffix)
            shot = self.named("SHOT_FRAME_PUBLIC_LEAF_"+suffix)
            physical, query = self.only(col,65), self.only(shot,65)
            self.assertIn(public,self.ancestors(col))
            self.assertIn(public,self.ancestors(shot))
            self.assertNotIn(physical,all_pane_components)
            self.assertNotIn(query,all_pane_components)
            self.assertEqual(ref(self.body(self.only(shot,4)),"m_Father"),self.only(col,4))
            self.assertNotEqual(field(self.body(col),"m_Layer"),"30")
            self.assertEqual(field(self.body(shot),"m_Layer"),"30")
            self.assertEqual(field(self.body(physical),"m_Enabled"),"1")
            self.assertEqual(field(self.body(query),"m_Enabled"),"1")
            self.assertEqual(vec(self.body(query),"m_Size"),vec(self.body(physical),"m_Size"))
        for suffix in ("PublicJamb_L","PublicJamb_R","PublicLintel","PublicHeaderRail","PublicHeader","PublicThreshold"):
            for prefix in ("COL_","SHOT_"):
                obj = self.named(prefix+suffix)
                self.assertTrue(set(self.ancestors(obj)).isdisjoint(rigs),f"{prefix+suffix} must stay fixed")
        frame = [i for i,(t,s) in self.data.items() if t==23
                 and public in self.ancestors(self.go(i)) and i not in all_pane_components]
        self.assertTrue(frame,"the moving leaf must have opaque frame/handle renderers in addition to its glass")
        for r in frame:
            self.assertEqual(field(self.body(r),"m_Enabled"),"1")
            self.assertFalse(any(m in self.body(r) for m in self.glass_mats))


    def test_no_whole_facade_proxy_behind_the_panes(self):
        # The old opaque box approximations spanned the complete glass walls.
        # Their continued existence would block rays or passage even after
        # the narrow, independent pane collider is disabled.
        obsolete = re.compile(r"^(?:COL_|SHOT_)(?:SideWindowBay_\w+|UpperEnd_(?:WEST|EAST)\d+|"
                              r"GroundEndBay_(?:WEST|EAST)|PublicOpenLeaf|PublicTransom|"
                              r"Portal_(?:WEST|EAST)_RaisedShutter)$")
        self.assertEqual([n for n in self.names.values() if obsolete.fullmatch(n)],[])


if __name__ == "__main__":
    unittest.main()
