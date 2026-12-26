"""Local VEX exterior pass regression checks. No editor/player, network or branch changes."""
import gzip,json,re,struct,subprocess,unittest
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
ASSETS=ROOT/"Albuquerque/Assets"
BASE="eb9d1dc8cfec6145a7135ffb17cefa400da8ab5f"

def archive(raw):
    data=gzip.decompress(raw); n,=struct.unpack_from("<i",data,0); i=4; records={}
    for _ in range(n):
        start=i; length,=struct.unpack_from("<i",data,i); i+=4
        key=data[i:i+length].decode("utf-8"); i+=length
        verts,indices=struct.unpack_from("<ii",data,i); i+=8
        assert verts>=0 and indices>=0 and indices%3==0
        i+=32*verts+4*indices
        assert key not in records
        records[key]=data[start:i]
    assert i==len(data)
    return records

def original(path):
    return subprocess.check_output(["git","show",f"{BASE}:{path}"],cwd=ROOT)

def parse_yaml(path):
    return {int(i):(int(t),s) for t,i,s in re.findall(r"^--- !u!(\d+) &(-?\d+)\r?\n(.*?)(?=^--- !u!|\Z)",path.read_text(encoding="utf-8-sig"),re.M|re.S)}

def field(body,key):
    return re.search(rf"^  {key}: (.*)$",body,re.M).group(1)

def ref(body,key):
    return int(re.fullmatch(r"\{fileID: (-?\d+)\}",field(body,key)).group(1))

class ExteriorPass(unittest.TestCase):
    def test_walter_baked_prefab_and_physical_query_identity(self):
        path=ASSETS/"Resources/Landmarks/WalterExterior.prefab"
        self.assertTrue(path.is_file(),"Walter exterior must be a baked runtime prefab, not a standalone render")
        data=parse_yaml(path)
        names={i:field(s,"m_Name") for i,(t,s) in data.items() if t==1}
        transforms={ref(s,"m_GameObject"):i for i,(t,s) in data.items() if t==4}
        physical={};queries={}
        for i,(kind,body) in data.items():
            if kind not in (64,65):continue
            obj=ref(body,"m_GameObject"); name=names[obj]; layer=field(data[obj][1],"m_Layer")
            self.assertEqual(field(body,"m_Enabled"),"1")
            self.assertEqual(field(body,"m_IsTrigger"),"0")
            if layer=="0":physical[name]=(kind,body,transforms[obj])
            elif layer=="30":queries[name]=(kind,body,transforms[obj])
            else:self.fail(f"unknown Walter collider layer {layer}: {name}")
        self.assertGreater(len(physical),0,"new hard exterior props must have authored solid proxies")
        self.assertEqual(set(queries),{"SHOT_"+k for k in physical})
        for name,(kind,body,t) in physical.items():
            qkind,qbody,qt=queries["SHOT_"+name]
            self.assertEqual(qkind,kind)
            self.assertEqual(ref(data[qt][1],"m_Father"),t)
            self.assertEqual(field(data[qt][1],"m_LocalPosition"),"{x: 0, y: 0, z: 0}")
            self.assertEqual(field(data[qt][1],"m_LocalRotation"),"{x: 0, y: 0, z: 0, w: 1}")
            self.assertEqual(field(data[qt][1],"m_LocalScale"),"{x: 1, y: 1, z: 1}")
            self.assertRegex(qbody,r"  m_ExcludeLayers:\n    serializedVersion: 2\n    m_Bits: 4294967295")
            for k in (("m_Size","m_Center") if kind==65 else ("m_Mesh","m_Convex")):
                self.assertEqual(field(body,k),field(qbody,k))
        self.assertTrue(any(t==205 for t,s in data.values()),"Walter local render LOD groups missing")

    def test_walter_archive_only_explicit_exterior_records_changed(self):
        path=ASSETS/"Art/WalterExterior/WalterLegacyReplacement.json"
        self.assertTrue(path.is_file(),"explicit legacy replacement manifest required")
        manifest=json.loads(path.read_text(encoding="utf-8-sig"))
        self.assertEqual(manifest["version"],1)
        rel="Albuquerque/Assets/Art/WhiteHouse.abq"
        before=archive(original(rel));after=archive((ROOT/rel).read_bytes())
        self.assertEqual(list(before),list(after),"retain every original archive record key/order")
        changed={k for k in before if before[k]!=after[k]}
        selected=set(manifest.get("changedMeshRecords",[]))
        self.assertEqual(changed,selected,"every altered archive record must be explicitly audited")
        self.assertTrue(all(k.startswith(("Street__","Backyard__")) for k in selected),"interior/shell/moving mechanisms untouched")
        self.assertTrue(all(k.startswith(("Street__","Backyard__")) for k in manifest.get("disableRenderers",[])))

    def test_walter_audited_foliage_partition_still_exact(self):
        leaf=archive((ASSETS/"Art/WhiteHouse.abq").read_bytes())["Street__FtLeaf2"]
        keylen,=struct.unpack_from("<i",leaf);offset=4+keylen
        n,m=struct.unpack_from("<ii",leaf,offset);offset+=8
        self.assertEqual((n,m),(65684,32842*3))
        cells=[]
        for i in range(n):
            x,=struct.unpack_from("<f",leaf,offset+i*32);cells.append(0 if x<-16 else 1 if x<6.8 else 2 if x<20 else 3)
        indices=struct.unpack_from(f"<{m}i",leaf,offset+n*32);counts=[0]*4
        self.assertEqual(set(indices),set(range(n)))
        for a,b,c in zip(indices[::3],indices[1::3],indices[2::3]):
            self.assertEqual(cells[a],cells[b]);self.assertEqual(cells[a],cells[c]);counts[cells[a]]+=1
        self.assertEqual(counts,[3936,14340,5996,8570])

    def test_existing_building_architecture_interior_and_brands_unchanged(self):
        for site,files in {"SaulOffice":["Architecture.fbx","Interior.fbx","SaulBranding.fbx"],"A1ACarWash":["Architecture.fbx","Interior.fbx","A1ABranding.fbx"],"JesseHouse":["Architecture.fbx","Interior.fbx"]}.items():
            for filename in files:
                rel=f"Albuquerque/Assets/Art/{site}/{filename}"
                self.assertEqual((ROOT/rel).read_bytes(),original(rel),rel)
        for rel in ("Albuquerque/Assets/WhiteResidence.unity","Albuquerque/Assets/Art/House.json","Albuquerque/Assets/Art/HouseOpenings.json","Albuquerque/Assets/Interface/Resources/NM/ShotTargets.prefab"):
            self.assertEqual((ROOT/rel).read_bytes().replace(b"\r\n",b"\n"),original(rel).replace(b"\r\n",b"\n"),rel)

if __name__=="__main__":unittest.main()
