"""Focused static/evidence gate for the A1A Car Wash landmark.

Default mode checks that the project has the expected integration point and QA docs.
--strict additionally requires a completed Unity evidence manifest and rejects the known
primitive placeholder. It intentionally does not claim that a headless run is visual QA.
"""
from __future__ import annotations
import argparse, json, re, sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
CITY = ROOT / "Albuquerque/Assets/Game/CityBuildings.cs"
PROGRESS = ROOT / "Progress.md"
HANDOFF = ROOT / "Handoff.md"
DOC = ROOT / "Tools/CarWashQA.md"
EVIDENCE = ROOT / "Tools/carwash_qa_evidence.json"


def fail(msg: str, errors: list[str]) -> None:
    errors.append(msg)
    print(f"FAIL: {msg}")


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--strict", action="store_true", help="require completed Unity evidence")
    args = ap.parse_args()
    errors: list[str] = []
    if not CITY.is_file():
        fail(f"missing {CITY}", errors)
        return 2
    src = CITY.read_text(encoding="utf-8", errors="replace")
    if not re.search(r"void\s+CarWash\s*\(", src):
        fail("CityBuildings.CarWash entry point is missing", errors)
    if "CarWash(new Vector3(101f, 0, -1800f))" not in src.replace("\n", " "):
        fail("verified A1A site anchor is missing", errors)
    for path, marker in ((PROGRESS, "CARWASH_QA_START"), (HANDOFF, "CARWASH_QA_START")):
        if not path.is_file() or marker not in path.read_text(encoding="utf-8", errors="replace"):
            fail(f"{path.name} has no {marker} handoff section", errors)
    if not DOC.is_file():
        fail("Tools/CarWashQA.md is missing", errors)
    if not EVIDENCE.is_file():
        fail("Tools/carwash_qa_evidence.json is missing", errors)
        evidence = {}
    else:
        try:
            evidence = json.loads(EVIDENCE.read_text(encoding="utf-8-sig"))
        except Exception as exc:
            fail(f"evidence JSON is invalid: {exc}", errors)
            evidence = {}
    if args.strict:
        if evidence.get("status") != "pass":
            fail("evidence status is not pass; real Unity visual QA is incomplete", errors)
        if not evidence.get("visual_unity_inspection_complete"):
            fail("visual_unity_inspection_complete is false", errors)
        if not evidence.get("sources_and_assumptions_documented"):
            fail("sources_and_assumptions_documented is false", errors)
        method = re.search(r"void\s+CarWash\s*\([^)]*\)\s*\{(?P<body>.*?)(?=\n\s*\}\s*\n\s*void\s+|\Z)", src, re.S)
        body = method.group("body") if method else src
        if "A1A building" in body or "A1A canopy" in body or "GameObject.CreatePrimitive" in body:
            fail("known primitive CarWash placeholder remains in the implementation", errors)
    if errors:
        print(f"carwash QA gate: {len(errors)} issue(s)")
        return 2
    print("carwash QA static gate: PASS")
    if not args.strict:
        print("note: --strict is intentionally blocked until Unity screenshots and drive-through evidence exist")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
