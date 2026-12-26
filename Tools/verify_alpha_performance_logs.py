"""Validate actual Unity build/player geometry evidence, not a graphics benchmark.

Normal build and terrain logs are required. Optional A/B control logs must be
from a clean Editor build with both extra-batch flags and a player launched
with -abqTest -abqOriginalTerrain, respectively. No files are modified.
"""
import argparse
from pathlib import Path
import re
import sys

PARTITIONS={
    "Street__FtLeaf2": (3936,42464,7622,8570),
    "Street__FtLeaf0": (1786,13630,2380,2706),
    "Street__FtLeaf1": (4124,41564,7132,8158),
    "Street__FtLeaf3": (1678,21834,3814,4256),
    "Street__FtLeaf4": (268,6242,1454,542),
    "LnChestnut": (48524,91660),
    "LnPiping": (12672,23040),
}
BASELINE={"Street__FtLeaf2","LnChestnut"}
PART_RE=re.compile(r"ABQ (?:foliage|upholstery): (\S+) -> (\d+) native culling groups; triangles ([\d/]+);")
TERRAIN_RE=re.compile(r"ABQ TERRAIN renderChunks=(\d+) vertices=(\d+) triangles=(\d+)")
FINGERPRINT_RE=re.compile(r"ABQ TERRAIN FINGERPRINT faces=(\d+) sum=([0-9a-f]{16}) xor=([0-9a-f]{16})")

def read(path):
    return Path(path).read_text(encoding="utf-8-sig",errors="replace")

def check_build(text,control=False):
    found={}
    for name,groups,counts in PART_RE.findall(text):
        found.setdefault(name,set()).add((int(groups),tuple(map(int,counts.split("/")))))
    wanted=BASELINE if control else set(PARTITIONS)
    errors=[]
    for name in sorted(wanted):
        counts=PARTITIONS[name]
        expected={(len(counts),counts)}
        if found.get(name)!=expected:
            errors.append(f"{name}: expected {expected}, found {found.get(name, 'missing')}")
    if control:
        unexpected=(set(found)&set(PARTITIONS))-BASELINE
        if unexpected:errors.append(f"control unexpectedly partitioned {sorted(unexpected)}")
        for marker in ("ABQ foliage: original additional batches (A/B control).",
                       "ABQ upholstery: original piping batch (A/B control)."):
            if marker not in text:errors.append(f"control marker missing: {marker}")
    return errors

def check_terrain(text,chunks):
    found={tuple(map(int,m)) for m in TERRAIN_RE.findall(text)}
    expected={(chunks,64844,32422)}
    return [] if found==expected else [f"expected {expected}, found {found or 'missing'}"]

def check_fingerprints(normal,control):
    if control is None:
        return ["fingerprint comparison needs both normal and single-batch control player logs"]
    a={tuple(m) for m in FINGERPRINT_RE.findall(normal)}
    b={tuple(m) for m in FINGERPRINT_RE.findall(control)}
    if len(a)!=1 or len(b)!=1:
        return [f"expected one consistent fingerprint per log, found {a or 'missing'} / {b or 'missing'}"]
    if next(iter(a))[0]!="32422" or next(iter(b))[0]!="32422":
        return ["fingerprint has incorrect triangle count"]
    return [] if a==b else [f"normal {a} differs from control {b}"]

def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--build-log",required=True)
    parser.add_argument("--terrain-log",required=True)
    parser.add_argument("--control-build-log")
    parser.add_argument("--control-terrain-log")
    parser.add_argument("--require-terrain-fingerprint",action="store_true",
                        help="compare -abqVerifyTerrainGeometry evidence across normal and single batch")
    args=parser.parse_args()
    normal=read(args.terrain_log)
    control=read(args.control_terrain_log) if args.control_terrain_log else None
    checks=[("normal build",check_build(read(args.build_log))),
            ("normal terrain",check_terrain(normal,100))]
    if args.control_build_log:
        checks.append(("control build",check_build(read(args.control_build_log),control=True)))
    if control is not None:
        checks.append(("control terrain",check_terrain(control,1)))
    if args.require_terrain_fingerprint or (control is not None and
        ("ABQ TERRAIN FINGERPRINT" in normal or "ABQ TERRAIN FINGERPRINT" in control)):
        checks.append(("actual terrain corner streams",check_fingerprints(normal,control)))
    problems=0
    for label,errors in checks:
        if errors:
            problems+=len(errors)
            for err in errors:print(f"FAIL {label}: {err}")
        else:print(f"PASS {label}: exact logged geometry counts")
    if problems:return 1
    print("Geometry evidence checked. This is not a FPS or visual-parity test.")
    return 0

if __name__=="__main__":
    sys.exit(main())
