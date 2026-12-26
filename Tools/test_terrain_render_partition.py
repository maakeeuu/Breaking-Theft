"""Read-only preflights for exact terrain geometry and its runtime culling batches.
The C# player's actual mesh/collider payload must also be verified by the runtime probe.
No Unity process is launched by this offline test.
"""
from pathlib import Path
import math
import re
import struct
import unittest

ROOT = Path(__file__).resolve().parents[1]
STREET = ROOT / "Albuquerque/Assets/Game/Street.cs"

def f32(n):
    return struct.unpack("<f", struct.pack("<f", n))[0]

def subtract_rect(rect, cut):
    x,z,X,Z = rect
    x0,z0,x1,z1 = max(x,cut[0]),max(z,cut[1]),min(X,cut[2]),min(Z,cut[3])
    if x0>=x1 or z0>=z1:
        return [rect]
    return [r for r in ((x,z,x0,Z),(x1,z,X,Z),(x0,z,x1,z0),(x0,z1,x1,Z))
            if r[0]<r[2] and r[1]<r[3]]

def reference_cells():
    # Fixed surveyed extent and excavation from the audited 8258692.
    cx,cz=f32(-10620),f32(-3875.1)
    cuts=[(f32(cx-f32(2.65)), f32(cz-f32(8.16)), f32(cx-f32(.83)), f32(cz-f32(3))),
          (f32(cx-f32(6.32)), f32(cz-f32(5.37)), f32(cx-f32(2.12)), f32(cz+f32(1.67)))]
    rects=[(-12500,-12500,12500,-80)]
    for cut in cuts:
        rects=[part for old in rects for part in subtract_rect(old,cut)]
    rects += [(-12500,-80,-65,-29.65),(65,-80,12500,-29.65),(-12500,-29.65,-55,27),
              (60,-29.65,12500,27),(-5.85,20.5,21.4,27),(-12500,27,12500,12500)]
    for rect in rects:
        x,z0,X,Z=map(f32,rect)
        while x<X:
            nx=min(f32(x+200),X)
            z=z0
            while z<Z:
                nz=min(f32(z+200),Z)
                yield (x,z,nx,nz)
                z=f32(z+200)
            x=f32(x+200)

def key(cell,tile):
    x,z,X,Z=cell
    return tuple(math.floor(f32(f32(f32(a+b)*.5)+12500)/tile)
                 for a,b in ((x,X),(z,Z)))

class TerrainPartition(unittest.TestCase):
    def setUp(self):
        self.src=STREET.read_text(encoding="utf-8")

    def test_partition_is_present_and_cells_are_not_clipped(self):
        # The old implementation draws the entire 25km world through one renderer.
        # Fail if the new culling key is missing or it is not applied to each whole source cell.
        match=re.search(r"const float TerrainTileSize\s*=\s*(\d+)f",self.src)
        self.assertIsNotNone(match,"no spatial desert render tile size")
        tile=int(match[1])
        self.assertIn("TerrainTile((x+nx)*.5f,(z+nz)*.5f)",self.src)
        self.assertIn("const float Cell=200f",self.src)
        self.assertIn("new Vector3(x,Desert,z)",self.src)
        self.assertIn("new Vector3(x,Desert,nz)",self.src)
        self.assertIn("new Vector3(nx,Desert,nz)",self.src)
        self.assertIn("new Vector3(nx,Desert,z)",self.src)
        cells=list(reference_cells())
        self.assertEqual(len(cells),16211)
        groups={}
        for cell in cells:
            groups.setdefault(key(cell,tile),[]).append(cell)
        self.assertEqual(len(groups),100)
        self.assertLess(max(map(len,groups.values())),1000,
                        "a giant render batch defeats the frustum-culling goal")
        self.assertCountEqual([c for batch in groups.values() for c in batch],cells)
        self.assertEqual(4*sum(map(len,groups.values())),64844)
        self.assertEqual(2*sum(map(len,groups.values())),32422)

    def test_preserve_physical_ground_and_uv_ownership(self):
        self.assertIn("Slab(x0,x1,z0,z1,Desert);",self.src)
        self.assertIn("ground.AddComponent<BoxCollider>()",self.src)
        self.assertIn("ground.AddComponent<MeshCollider>().sharedMesh=rampMesh;",self.src)
        self.assertIn("new Vector2(v.x,v.z)*.53f",self.src)
        self.assertIn("surface.shadowCastingMode=ShadowCastingMode.Off;",self.src)
        self.assertIn("ABQ_ORIGINAL_TERRAIN_BATCH",self.src)
        self.assertIn("-abqOriginalTerrain",self.src)
        self.assertRegex(self.src, r"OriginalTerrainBatch\s*=\s*Probe\.Active\s*&&",
                         "benchmark switch must not affect regular user settings")
        self.assertIn("ABQ TERRAIN",self.src,"actual player probe must report built geometry")
        self.assertNotIn("surface.gameObject.AddComponent<MeshCollider>",self.src)

    def test_qa_fingerprint_covers_all_actual_corner_streams(self):
        self.assertIn("-abqVerifyTerrainGeometry",self.src)
        self.assertRegex(self.src,r"VerifyTerrainGeometry\s*=\s*Probe\.Active\s*&&")
        for actual_stream in ("mesh.vertices","mesh.normals","mesh.tangents","mesh.uv","mesh.GetIndices(0)"):
            self.assertIn(actual_stream,self.src)
        self.assertIn("ABQ TERRAIN FINGERPRINT",self.src)
        self.assertIn("BitConverter.SingleToInt32Bits",self.src)
        self.assertIn("fingerprint?.Add(mesh)",self.src)

    def test_dust_checks_actual_paved_surface_before_desert(self):
        body=self.src.split("internal static bool IsDustSurface(Vector3 p)",1)[1]
        body=body.split("internal static bool TryOpenGround",1)[0]
        self.assertIn("RoadNetwork.IsPaved(p)",body)
        self.assertIn("CityBuildings.IsPavedLandmark(p)",body)
        self.assertIn("JesseHouseSite.AuthoredParcel(p)",body)
        self.assertRegex(body,r"In\(p\.z,-29\.65f,WalkFront\)")
        self.assertIn("SideDrive(p,-15.27f,-5.83f)",body)
        self.assertIn("SideDrive(p,30.58f,-5.17f)",body)
        self.assertNotIn("p.z<WalkFront",body,"old strip incorrectly blocks desert forever to south")

if __name__=="__main__":
    unittest.main()
