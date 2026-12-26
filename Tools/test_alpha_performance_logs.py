"""Regression tests for the player's/build callback's own geometry evidence."""
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest

VERIFY=Path(__file__).with_name("verify_alpha_performance_logs.py")
PARTS={
    "Street__FtLeaf2":(3936,42464,7622,8570),
    "Street__FtLeaf0":(1786,13630,2380,2706),
    "Street__FtLeaf1":(4124,41564,7132,8158),
    "Street__FtLeaf3":(1678,21834,3814,4256),
    "Street__FtLeaf4":(268,6242,1454,542),
    "LnChestnut":(48524,91660),
    "LnPiping":(12672,23040),
}

def part(name):
    counts=PARTS[name]
    family="foliage" if name.startswith("Street") else "upholstery"
    return f"ABQ {family}: {name} -> {len(counts)} native culling groups; triangles {'/'.join(map(str,counts))}; original materials/colliders retained."

class RuntimeGeometryEvidence(unittest.TestCase):
    def run_verify(self,build,terrain,control_build=None,control_terrain=None,require_fingerprint=False):
        self.assertTrue(VERIFY.is_file(),"runtime geometry evidence verifier is missing")
        with tempfile.TemporaryDirectory() as d:
            args=[sys.executable,"-B",str(VERIFY)]
            if require_fingerprint:args.append("--require-terrain-fingerprint")
            for flag,content in (("--build-log",build),("--terrain-log",terrain),
                                 ("--control-build-log",control_build),("--control-terrain-log",control_terrain)):
                if content is None:continue
                p=Path(d)/flag[2:];p.write_text(content,encoding="utf-8")
                args.extend((flag,str(p)))
            return subprocess.run(args,capture_output=True,text=True,encoding="utf-8")

    def test_normal_and_controls_confirm_exact_geometry(self):
        build="\n".join(map(part,PARTS))
        ctrl="\n".join((part("Street__FtLeaf2"),part("LnChestnut"),
                        "ABQ foliage: original additional batches (A/B control).",
                        "ABQ upholstery: original piping batch (A/B control)."))
        normal="ABQ TERRAIN renderChunks=100 vertices=64844 triangles=32422"
        control="ABQ TERRAIN renderChunks=1 vertices=64844 triangles=32422"
        result=self.run_verify(build,normal,ctrl,control)
        self.assertEqual(result.returncode,0,result.stdout+result.stderr)

    def test_missing_partition_or_lost_triangle_fails(self):
        build="\n".join(map(part,PARTS))
        terrain="ABQ TERRAIN renderChunks=100 vertices=64844 triangles=32422"
        for broken in (build.replace(part("Street__FtLeaf4"),"ABQ foliage: original batch retained: geometry differs"),
                       build.replace("12672/23040","12672/23039")):
            result=self.run_verify(broken,terrain)
            self.assertNotEqual(result.returncode,0)
        result=self.run_verify(build,terrain.replace("32422","32421"))
        self.assertNotEqual(result.returncode,0)

    def test_actual_stream_fingerprint_must_match_control(self):
        build="\n".join(map(part,PARTS))
        normal="ABQ TERRAIN renderChunks=100 vertices=64844 triangles=32422"
        control="ABQ TERRAIN renderChunks=1 vertices=64844 triangles=32422"
        stamp="\nABQ TERRAIN FINGERPRINT faces=32422 sum=0123456789abcdef xor=feed0123456789ab"
        result=self.run_verify(build,normal+stamp,control_terrain=control+stamp,require_fingerprint=True)
        self.assertEqual(result.returncode,0,result.stdout+result.stderr)
        result=self.run_verify(build,normal+stamp,control_terrain=control+stamp.replace("feed","dead"),
                               require_fingerprint=True)
        self.assertNotEqual(result.returncode,0)
        result=self.run_verify(build,normal+stamp,control_terrain=control,require_fingerprint=True)
        self.assertNotEqual(result.returncode,0)
        result=self.run_verify(build,normal+stamp,require_fingerprint=True)
        self.assertNotEqual(result.returncode,0)

    def test_control_cannot_contain_new_partition_or_wrong_terrain_count(self):
        build="\n".join(map(part,PARTS))
        ctrl="\n".join((part("Street__FtLeaf2"),part("LnChestnut"),part("LnPiping"),
                        "ABQ foliage: original additional batches (A/B control).",
                        "ABQ upholstery: original piping batch (A/B control)."))
        terrain="ABQ TERRAIN renderChunks=100 vertices=64844 triangles=32422"
        result=self.run_verify(build,terrain,ctrl,terrain)
        self.assertNotEqual(result.returncode,0)

if __name__=="__main__":
    unittest.main()
