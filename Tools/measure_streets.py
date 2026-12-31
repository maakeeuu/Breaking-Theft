"""Collect real Windows process counters alongside an ABQ performance probe.

Run with py Tools/measure_streets.py PID path/to/log. Requires psutil and pywin32.
The game must be displaying frames. The process CPU fraction uses all logical CPUs.
"""
import csv
import json
from pathlib import Path
import re
from statistics import mean
import sys
import time

import psutil
import win32pdh as pdh


def capture(pid, path):
    proc = psutil.Process(pid)
    if proc.name().lower() != "breaking theft.exe":
        raise RuntimeError("Not the ABQ player")
    q = pdh.OpenQuery()
    engines = pdh.AddEnglishCounter(q, r"\GPU Engine(*)\Utilization Percentage")
    memory = pdh.AddEnglishCounter(q, r"\GPU Process Memory(*)\Dedicated Usage")
    names = ("seconds", "cpu_pct", "gpu_3d_pct", "dedicated_mib", "working_set_mib")
    pattern = re.compile(r"ABQ TEST frames (\w+).*? n=(\d+) mean=([\d.,]+)ms p95=([\d.,]+)ms elapsed=(\d+)ms")
    start = time.perf_counter()
    prefix = f"pid_{pid}_"
    samples = []
    results = {}
    pdh.CollectQueryData(q)
    proc.cpu_percent()

    def values(counter, suffix=""):
        try:
            v = pdh.GetFormattedCounterArray(counter, pdh.PDH_FMT_DOUBLE | pdh.PDH_FMT_NOCAP100)
            return [x for k, x in v.items() if k.startswith(prefix) and k.endswith(suffix)]
        except pdh.error:
            return []

    def measure():
        if not path.exists():
            return
        for match in pattern.finditer(path.read_text(encoding="utf-8", errors="replace")):
            name, n, ms, p95, duration = match.groups()
            if name in results:
                continue
            t = time.perf_counter() - start
            # Exclude first/last 0.6s for PDH intervals and log-flush uncertainty.
            rows = [s for s in samples if .6 < t - s[0] < int(duration) * .001 - .6]
            avg = float(ms.replace(",", "."))
            result = dict(n=int(n), mean_ms=avg, fps=round(1000/avg, 2),
                          p95_ms=float(p95.replace(",", ".")), counter_samples=len(rows))
            if rows:
                for i, label in enumerate(names[1:], 1):
                    result[label] = round(mean(s[i] for s in rows), 2)
                result["peak_mib"] = round(max(s[3] for s in rows), 2)
            results[name] = result
            print(name, result, flush=True)

    try:
        with path.with_suffix(".counters.csv").open("x", newline="") as stream:
            out = csv.writer(stream)
            out.writerow(names)
            while proc.is_running():
                time.sleep(.35)
                pdh.CollectQueryData(q)
                gpu = values(engines, "_3D")
                used = values(memory)
                if gpu and used:
                    row = (time.perf_counter()-start, proc.cpu_percent()/psutil.cpu_count(),
                           max(gpu), sum(used)/1048576, proc.memory_info().rss/1048576)
                    samples.append(row)
                    out.writerow(row)
                else:
                    proc.cpu_percent()
                measure()
    except psutil.NoSuchProcess:
        pass
    finally:
        pdh.CloseQuery(q)
        measure()
        path.with_suffix(".metrics.json").write_text(json.dumps(results, indent=2))
    if not results or not samples:
        raise RuntimeError("No matching frame windows or GPU counters")


if __name__ == "__main__":
    capture(int(sys.argv[1]), Path(sys.argv[2]))
