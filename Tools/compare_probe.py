#!/usr/bin/env python3
"""Compare matched Breaking Theft player Probe logs; no game settings are changed.

Example: python Tools/compare_probe.py --base main1.log main2.log main3.log --candidate alpha1.log alpha2.log alpha3.log

Run each finished Windows build with identical -abqTest flags, same driver, display and
foreground workload. Alternate builds after one warm-up run each. Higher frame time is
worse. Values below are medians across runs, not pooled frame percentiles.
"""
import argparse
import re
import statistics
import sys
from pathlib import Path

NUMBER = r"(\d+(?:[.,]\d+)?)"
CONFIG = re.compile(r"ABQ TEST (.+ \d+x\d+ vSync=\d+)\s*$")
FRAMES = re.compile(r"ABQ TEST frames (\S+) quality=(\d+) DXR=(True|False) n=(\d+) mean=" + NUMBER + r"ms p95=" + NUMBER + r"ms\s*$")
WALK = re.compile(r"ABQ TEST (walk) quality=(\d+) n=(\d+) mean=" + NUMBER + r"ms\s*$")


def parse(log):
    configs, passed, metrics = [], [], {}
    for line in log.splitlines():
        if m := CONFIG.search(line):
            configs.append(m[1])
        if m := re.search(r"ABQ TEST complete at .*?Passed = (True|False)", line):
            passed.append(m[1])
        if m := FRAMES.search(line):
            name, quality, dxr, count, mean, p95 = m.groups()
            values = {"mean": mean, "p95": p95}
        elif m := WALK.search(line):
            name, quality, count, mean = m.groups()
            dxr, values = "-", {"mean": mean}
        else:
            continue
        if int(count) <= 0:
            raise ValueError(f"{name}: no samples")
        for stat, text in values.items():
            key = (name, quality, dxr, stat)
            value = float(text.replace(",", "."))
            if key in metrics or not 0 < value < float("inf"):
                raise ValueError(f"{key}: duplicate or invalid sample")
            metrics[key] = value
    if len(configs) != 1 or passed != ["True"]:
        raise ValueError("expected one complete, passing standard Probe run")
    if not {"Quality0", "Quality1", "Quality2", "walk"} <= {k[0] for k in metrics}:
        raise ValueError("missing standard Probe timings")
    return configs[0], metrics


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--base", type=Path, nargs="+", required=True)
    parser.add_argument("--candidate", type=Path, nargs="+", required=True)
    args = parser.parse_args()
    base, candidate = args.base, args.candidate
    if len(base) != len(candidate) or len(base) < 3:
        parser.error("supply the same number of logs per build (at least three)")
    if len({p.resolve() for p in base + candidate}) != 2 * len(base):
        parser.error("each run needs a distinct log")
    runs = []
    for path in base + candidate:
        try:
            runs.append(parse(path.read_text(encoding="utf-8-sig")))
        except (ValueError, OSError) as exc:
            parser.error(f"{path}: {exc}")
    config, first = runs[0]
    if any(c != config or m.keys() != first.keys() for c, m in runs):
        parser.error("GPU/API/resolution/vSync or scenario/quality/DXR differ between logs")
    print(config, f"| {len(base)} runs/build | medians; negative delta is better")
    print("sample / quality / DXR / metric       base ms   candidate ms     delta")
    for key in sorted(first):
        values = [m[key] for _, m in runs]
        before = statistics.median(values[:len(base)])
        after = statistics.median(values[len(base):])
        print(f"{' / '.join(key):36} {before:8.2f} {after:14.2f} {100*(after/before-1):+8.1f}%")
    return 0


if __name__ == "__main__":
    sys.exit(main())
