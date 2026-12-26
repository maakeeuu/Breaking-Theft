"""Offline geometry/provenance gate for the A1A Car Wash landmark.

A static pass means the authored prefab is present and the current site/roads
are compatible with its enabled solid box colliders. It is not a claim that the
car wash was rendered or driven through. --strict additionally requires actual
Unity evidence; pending evidence is intentionally a failure in that mode.
"""
from __future__ import annotations

import argparse
import json
import math
import re
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
ASSETS = ROOT / "Albuquerque/Assets"
CITY = ASSETS / "Game/CityBuildings.cs"
ROAD = ASSETS / "Game/RoadNetwork.cs"
PREFAB = ASSETS / "Resources/Landmarks/A1ACarWash.prefab"
PROGRESS = ROOT / "Progress.md"
HANDOFF = ROOT / "Handoff.md"
DOC = ROOT / "Tools/CarWashQA.md"
EVIDENCE = ROOT / "Tools/carwash_qa_evidence.json"
NUMBER = r"(-?[0-9]+(?:\.[0-9]+)?)f?"
EPS = 1e-4


def scalar(text, field):
    return int(re.search(r"(?m)^  "+field+r":\s*(-?\d+)\s*$", text)[1])


def ref(text, field):
    return int(re.search(r"(?m)^  "+field+r":\s*\{fileID:\s*(-?\d+)\}", text)[1])


def vector(text, field, keys="xyz"):
    body = re.search(r"(?m)^  "+field+r":\s*\{([^}]+)\}", text)[1]
    values = dict(re.findall(r"([xyzw]):\s*([-0-9.eE+]+)", body))
    return tuple(float(values[k]) for k in keys)


def mul(a, b):
    return tuple(tuple(sum(a[i][k]*b[k][j] for k in range(3)) for j in range(3)) for i in range(3))


def apply(matrix, v):
    return tuple(sum(row[k]*v[k] for k in range(3)) for row in matrix)


def add(a, b):
    return tuple(x+y for x, y in zip(a, b))


def rotation(q, scale):
    x,y,z,w = q
    rows = ((1-2*(y*y+z*z), 2*(x*y-z*w), 2*(x*z+y*w)),
            (2*(x*y+z*w), 1-2*(x*x+z*z), 2*(y*z-x*w)),
            (2*(x*z-y*w), 2*(y*z+x*w), 1-2*(x*x+y*y)))
    return tuple(tuple(row[j]*scale[j] for j in range(3)) for row in rows)


def prefab_solids(text, anchor):
    # Parse only Unity's GameObject, Transform and BoxCollider records.
    # Exact hierarchy transforms are used, not assumptions about a global origin.
    objects, transforms, by_game, boxes = {}, {}, {}, []
    for m in re.finditer(r"(?ms)^--- !u!(\d+) &(-?\d+)\b[^\n]*\n(.*?)(?=^--- !u!|\Z)", text):
        ty, ident, body = int(m[1]), int(m[2]), m[3]
        if ty == 1:
            objects[ident] = body
        elif ty == 4:
            transforms[ident] = body
            by_game[ref(body, "m_GameObject")] = ident
        elif ty == 65:
            boxes.append(body)
    cache = {0: (((1,0,0),(0,1,0),(0,0,1)), tuple(anchor), True)}

    def world(ident):
        if ident not in cache:
            body = transforms[ident]
            pmat, ppos, pact = world(ref(body, "m_Father"))
            local = rotation(vector(body, "m_LocalRotation", "xyzw"),
                             vector(body, "m_LocalScale"))
            pos = add(ppos, apply(pmat, vector(body, "m_LocalPosition")))
            active = pact and scalar(objects[ref(body, "m_GameObject")], "m_IsActive") == 1
            cache[ident] = (mul(pmat, local), pos, active)
        return cache[ident]

    for body in boxes:
        obj = ref(body, "m_GameObject")
        if scalar(objects[obj], "m_Layer") != 0 or scalar(body, "m_Enabled") != 1 or scalar(body, "m_IsTrigger"):
            continue
        matrix, origin, active = world(by_game[obj])
        if not active:
            continue
        size = vector(body, "m_Size")
        if min(size) <= 0:
            raise ValueError("Nonpositive physical car-wash box")
        centre = add(origin, apply(matrix, vector(body, "m_Center")))
        # Conservative world-space bounds; the gate rejects overlap candidates
        # rather than ignoring them. Unity's real drive-through remains required.
        ext = tuple(sum(abs(row[j])*size[j]*.5 for j in range(3)) for row in matrix)
        bounds = tuple(c-e for c,e in zip(centre,ext)), tuple(c+e for c,e in zip(centre,ext))
        name = re.search(r"(?m)^  m_Name:\s*(.*?)$", objects[obj])[1]
        yield name, bounds


def overlap(a, b):
    return all(min(a[1][k], b[1][k])-max(a[0][k], b[0][k]) > EPS for k in range(3))


def road_lanes(text):
    # Use the actual authored horizontal and vertical centre/width intervals.
    # The independent A1A player probe samples a standing-height road envelope
    # (bottom .07 m) and keeps a small margin from the road edges.
    directional = re.split(r"if\s*\(\s*!vertical\s*\)", text, maxsplit=1)
    if len(directional) != 2:
        raise ValueError("Cannot resolve horizontal/vertical road declarations")
    branches = re.split(r"\belse\b", directional[1], maxsplit=1)
    if len(branches) != 2:
        raise ValueError("Cannot resolve vertical road declarations")
    horizontal, vertical = branches
    add = re.compile(r"\bAdd\s*\(\s*"+NUMBER+r"\s*,\s*"+NUMBER+r"\s*,\s*"+NUMBER+r"\s*,\s*"+NUMBER+r"\s*,\s*(?:true|false)\s*\)")
    h = [tuple(map(float, m.groups())) for m in add.finditer(horizontal)]
    v = [tuple(map(float, m.groups())) for m in add.finditer(vertical)]
    # These are the surveyed access corridor identities, not an outdated
    # landmark coordinate. A move of the site must still join both corridors.
    hh = [q for q in h if q[0] == -1800]
    vv = [q for q in v if q[0] == 75]
    if len(hh) != 1 or len(vv) != 1:
        raise ValueError("A1A road corridors are missing or ambiguous")
    z, x0, x1, width = hh[0]
    hhalf = width*.5-.15
    x, z0, z1, width = vv[0]
    vhalf = width*.5-.12
    return ((min(x0,x1), .07, z-hhalf), (max(x0,x1), 2.53, z+hhalf)), ((x-vhalf, .07, min(z0,z1)), (x+vhalf, 2.53, max(z0,z1)))


def fail(msg, errors):
    errors.append(msg)


def static_errors():
    errors = []
    try:
        src = CITY.read_text(encoding="utf-8-sig")
        method = re.search(r"void\s+CarWash\s*\([^)]*\)\s*\{(?P<body>.*?)(?=\n\s*\}\s*\n\s*void\s+|\Z)", src, re.S)
        if not method:
            fail("CityBuildings.CarWash entry point is missing", errors)
        elif ("Resources.Load<GameObject>(\"Landmarks/A1ACarWash\")" not in method["body"] or
              any(c in method["body"] for c in ("A1A building","A1A canopy","GameObject.CreatePrimitive"))):
            fail("CarWash does not exclusively instantiate the authored landmark", errors)
        coords = NUMBER+r"\s*,\s*"+NUMBER+r"\s*,\s*"+NUMBER
        match = re.search(r"\bCarWash\s*\(\s*new\s+Vector3\(\s*"+coords+r"\s*\)\s*\)", src)
        if not match and re.search(r"\bCarWash\s*\(\s*CarWashCentre\s*\)", src):
            match = re.search(r"\bVector3\s+CarWashCentre\s*=\s*new(?:\s+Vector3)?\s*\(\s*"+coords+r"\s*\)", src)
        if not match:
            fail("A1A site anchor cannot be resolved", errors)
        else:
            anchor = tuple(map(float, match.groups()))
            h, v = road_lanes(ROAD.read_text(encoding="utf-8-sig"))
            solids = list(prefab_solids(PREFAB.read_text(encoding="utf-8-sig"), anchor))
            if not solids:
                fail("A1A prefab has no enabled physical boxes", errors)
            else:
                # The physical site must remain adjacent to BOTH access roads,
                # not just avoid them by moving the entire site into the desert.
                site_lo = tuple(min(b[0][i] for _, b in solids) for i in range(3))
                site_hi = tuple(max(b[1][i] for _, b in solids) for i in range(3))
                if not (h[0][0] <= site_lo[0] <= site_hi[0] <= h[1][0] and
                        -1 <= site_lo[2]-h[1][2] <= 4 and
                        v[0][2] <= site_lo[2] <= site_hi[2] <= v[1][2] and
                        -1 <= site_lo[0]-v[1][0] <= 4):
                    fail("A1A site no longer meets both road shoulders", errors)
                for name, bounds in solids:
                    if overlap(bounds,h) or overlap(bounds,v):
                        fail("solid intersects the A1A road driving envelope: "+name, errors)
    except (OSError, ValueError, TypeError, KeyError) as exc:
        fail(f"A1A static geometry cannot be verified: {exc}", errors)
    for path in (PROGRESS, HANDOFF):
        if not path.is_file() or "A1A" not in path.read_text(encoding="utf-8-sig"):
            fail(f"{path.name} does not describe the A1A landmark", errors)
    if not DOC.is_file():
        fail("Tools/CarWashQA.md is missing", errors)
    if not EVIDENCE.is_file():
        fail("Tools/carwash_qa_evidence.json is missing", errors)
    return errors


class CarWashGeometryContracts(unittest.TestCase):
    def test_prefab_solids_and_current_access_roads_do_not_overlap(self):
        errors = static_errors()
        self.assertFalse(errors, "\n".join(errors))

    def test_old_placement_really_blocks_the_road(self):
        h, v = road_lanes(ROAD.read_text(encoding="utf-8-sig"))
        solids = list(prefab_solids(PREFAB.read_text(encoding="utf-8-sig"), (101,0,-1800)))
        self.assertTrue(any(overlap(b,h) or overlap(b,v) for _, b in solids),
                        "The geometry gate must reject the old site placement")


    def test_customer_route_follows_revised_real_collider_aisle(self):
        solids = list(prefab_solids(PREFAB.read_text(encoding="utf-8-sig"), (0,0,0)))

        def blockers(a, b):
            # Conservative radius-expanded horizontal boxes, sampling every 2 cm;
            # omit floor support and overhead geometry, not counter/returns.
            steps = max(1, math.ceil(math.dist(a,b)/.02))
            found = set()
            for i in range(steps+1):
                x = a[0]+(b[0]-a[0])*i/steps
                z = a[1]+(b[1]-a[1])*i/steps
                for name,(lo,hi) in solids:
                    if (hi[1]>.22 and lo[1]<1.6 and lo[0]-.24<=x<=hi[0]+.24
                            and lo[2]-.24<=z<=hi[2]+.24):
                        found.add(name)
            return found

        entrance=(-21.65,-3.70)
        aisle=(-21.65,-2.20)
        counter=(-17.25,-2.20)
        self.assertIn("COL_LobbyCashierReturnFront", blockers(entrance,(-16.5,-3)))
        self.assertIn("COL_LobbyCashierCounter", blockers(entrance,(-16.5,-3)))
        self.assertFalse(blockers(entrance,aisle))
        self.assertFalse(blockers(aisle,counter))
        probe=(ASSETS/"Game/A1ACarWashProbe.cs").read_text(encoding="utf-8-sig")
        full=probe.split("IEnumerator A1ACarWashOnly()",1)[1].split("IEnumerator A1ACarWashFixes",1)[0]
        self.assertNotIn("WalkTo(W(-16.5f,0,-3f))",full)
        for token in ('WalkTo(W(-21.65f,0,-2.20f))', 'WalkTo(W(-17.25f,0,-2.20f))',
                      'A1A_PUBLIC_ENTRY', 'entryPeak', 'entryHit.transform.IsChildOf(entry.transform)',
                      'actual counter is reachable and physical'):
            self.assertIn(token,full)

def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--strict", action="store_true", help="require completed Unity evidence")
    ap.add_argument("--evidence", type=Path, default=EVIDENCE, help="explicit local QA evidence, without committing machine-specific paths")
    args = ap.parse_args()
    errors = static_errors()
    try:
        evidence = json.loads(args.evidence.read_text(encoding="utf-8-sig"))
    except (OSError, ValueError) as exc:
        fail(f"evidence JSON is invalid: {exc}", errors)
        evidence = {}
    if args.strict:
        if evidence.get("status") != "pass":
            fail("evidence status is not pass; real Unity visual QA is incomplete", errors)
        if not evidence.get("visual_unity_inspection_complete"):
            fail("visual_unity_inspection_complete is false", errors)
        if not evidence.get("sources_and_assumptions_documented"):
            fail("sources_and_assumptions_documented is false", errors)
        unity = evidence.get("unity", {})
        if not unity.get("build_sha"):
            fail("Unity build SHA is missing", errors)
        for key in ("resolution","quality","gpu","player_log"):
            if not unity.get(key):
                fail("Unity evidence field is missing: "+key, errors)
        if unity.get("player_log") and not Path(unity["player_log"]).is_file():
            fail("Unity player log is unavailable", errors)
        screenshots = evidence.get("screenshots", {})
        for key in ("road_front","front_45","side_canopy","tunnel_entry","tunnel_exit_parking","close_end_facade"):
            record = screenshots.get(key, {})
            path = record.get("path")
            if record.get("status") != "pass" or not path or not Path(path).is_file():
                fail("visual evidence incomplete: "+key, errors)
        interaction = evidence.get("interaction", {})
        for key in ("player_exterior","car_entry","car_exit","solid_colliders","openings_unblocked","road_access_clear","reload_no_duplicates"):
            if interaction.get(key) != "pass":
                fail("interaction evidence incomplete: "+key, errors)
    if errors:
        for error in errors:
            print("FAIL: "+error)
        print(f"carwash QA gate: {len(errors)} issue(s)")
        return 2
    print("carwash QA static geometry gate: PASS")
    if not args.strict:
        print("note: --strict requires real Unity screenshots and drive-through evidence")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
