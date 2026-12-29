"""Offline evidence viewer. Run check_capture.py RUN_DIR PERF_LOG OUTPUT_DIR.

Requires numpy, pyproj and shapely 2. Run log/metrics sit beside RUN_DIR.
No bake imports, Unity launch, network access or changes to the captured PNGs.
"""

import argparse
import base64
import csv
import gzip
import hashlib
import html
import io
import json
import math
import re
import struct
from pathlib import Path

import numpy as np
import shapely as sh
from pyproj import Transformer

BASE = Path(__file__).resolve().parents[1]
PACKED = BASE.parents[1] / "Albuquerque/Assets/World/Piermont/Resources/Piermont.bytes"
BANDS = ("ground", "solid", "base", "far", "mid", "near")
ESC = html.escape


def district(name):
    return json.loads((BASE / "District" / (name + ".json")).read_text("utf8"))


def sha(data):
    return hashlib.sha256(data).hexdigest()


def unpack(glass_counts=None):
    """Read the actual six gzip packets per cell, independently of bake.py."""
    data = PACKED.read_bytes()
    stream = io.BytesIO(data)
    if stream.read(4) != b"ABQ1":
        raise ValueError("Unknown district format")
    extent, n = struct.unpack("<ii", stream.read(8))
    side = extent * 4 + 1
    grade = np.frombuffer(stream.read(side**2 * 4), "<f4").reshape(side, side)
    mask = np.frombuffer(stream.read(side**2), "u1").reshape(side, side)
    if not np.isfinite(grade).all() or mask.max() > 2:
        raise ValueError("Unexpected grade or surface code")
    cells, solids = {}, []
    for _ in range(n):
        key = struct.unpack("<ii", stream.read(8))
        if key in cells:
            raise ValueError(f"Duplicate cell {key}")
        cells[key] = {}
        for band in BANDS:
            (length,) = struct.unpack("<i", stream.read(4))
            packet = io.BytesIO(gzip.decompress(stream.read(length)))
            (count,) = struct.unpack("<i", packet.read(4))
            total = 0
            for _ in range(count):
                length = packet.read(1)[0]
                if length >= 128:
                    raise ValueError("Unsupported long material key")
                material=packet.read(length).decode()
                (size,) = struct.unpack("<i", packet.read(4))
                v = np.frombuffer(packet.read(12 * size), "<f4").reshape(
                    size // 3, 3, 3
                )
                if not np.isfinite(v).all():
                    raise ValueError(f"Nonfinite {key} {band}")
                total += len(v)
                if glass_counts is not None and material=="glass":
                    glass_counts[key,band]=len(v)
                if band == "solid":
                    solids.append(v)
            if packet.read(1):
                raise ValueError("Trailing mesh data")
            cells[key][band] = total
    if stream.read(1):
        raise ValueError("Trailing cell data")
    # Project actual tall vertical faces onto XZ. No tracing of paint or textures.
    v = np.concatenate(solids).astype(float)
    normal = np.cross(v[:, 1] - v[:, 0], v[:, 2] - v[:, 0])
    walls = v[(np.abs(normal[:, 1]) < 1e-5) & (np.ptp(v[:, :, 1], axis=1) > 1)]
    segments = set()
    for tri in walls:
        ends = {tuple(p) for p in tri[:, [0, 2]].round(4)}
        if len(ends) == 2:
            segments.add(tuple(sorted(ends)))
    return sha(data), cells, grade, mask, np.array(sorted(segments))


def audit(cfg, world, buildings, roads, cells, grade, mask, walls):
    expected = {tuple(c["cell"]): c["triangles"] for c in world["cells"]}
    if set(expected) != set(cells):
        raise ValueError("WorldCells does not describe this binary")

    def totals(rows):
        return {k: sum(v[k] for v in rows.values()) for k in BANDS}

    east, north = cfg["origin"]
    utm = Transformer.from_crs(cfg["inputCrs"], cfg["crs"], always_xy=True).transform
    errors = []
    for b in buildings:
        e, n = utm(*b["lonLat"])
        errors.append(math.dist((north - n, e - east), b["at"]))
    indexed = {b["id"]: b for b in world["buildings"]}
    tree = sh.STRtree(sh.linestrings(walls))
    missing, worst = [], 0
    for b in buildings:
        if b["id"] not in indexed or b["profile"].startswith("Walter"):
            continue
        line = sh.segmentize(sh.LineString(b["outline"]), 1)
        # Query via spatial index rather than comparing each point to every edge.
        pts = sh.points(line.coords)
        _, d = tree.query_nearest(pts, return_distance=True, all_matches=False)
        worst = max(worst, float(np.max(d)))
        if np.max(d) > 0.05:
            missing.append(b["id"])
    origin = (len(grade) - 1) // 2
    axis = np.concatenate(
        [
            np.array(sh.segmentize(sh.LineString(r["line"]), 1).coords)[1:-1]
            for r in roads
        ]
    )
    raster = np.rint(axis * 2).astype(int) + origin
    asphalt = mask[raster[:, 1], raster[:, 0]] == 1
    return {
        "packets": len(cells) * len(BANDS),
        "packed": totals(cells),
        "registry": totals(expected),
        "differentCells": sum(cells[c] != expected[c] for c in cells),
        "indexed": len(indexed),
        "outsideIndex": sorted({b["id"] for b in buildings} - set(indexed)),
        "maxCoordinateRoundtripM": round(max(errors), 6),
        "solidEdges": len(walls),
        "maxWallSampleDistanceM": round(worst, 5),
        "wallsBeyond5cm": missing,
        "roadSamples": len(axis),
        "roadOffAsphalt": int((~asphalt).sum()),
        "gradeRangeM": [float(grade.min()), float(grade.max())],
    }


def parse_log(path):
    log = path.read_text("utf8", errors="replace")

    def pick(pattern):
        m = re.search(pattern, log)
        return m[1] if m else ""

    meta = path.with_suffix(".metrics")
    metrics = (
        {k: int(v) for k, v in re.findall(r"(\w+)=(-?\d+)", meta.read_text())}
        if meta.exists()
        else {}
    )
    poses = {}
    for name, p, q, w, h, lens in re.findall(
        r"ABQ CAMERA CAPTURE (\S+) eye=\(([^)]+)\) rotation=\(([^)]+)\) size=(\d+)x(\d+) fov=([\d.]+)",
        log,
    ):
        poses[name] = {
            "eye": list(map(float, p.split(","))),
            "q": list(map(float, q.split(","))),
            "w": int(w),
            "h": int(h),
            "fov": float(lens),
        }
    fixed = {}
    for name, quality, n, mean, p95 in re.findall(
        r"ABQ TEST frames (\w+) (quality=\d+ DXR=\w+) n=(\d+) mean=([\d.]+)ms p95=([\d.]+)ms",
        log,
    ):
        fixed[name] = {
            "settings": quality,
            "n": int(n),
            "mean": float(mean),
            "p95": float(p95),
        }
    return {
        "log": path.name,
        "guid": pick(r"buildGuid=(\w+)"),
        "districtHash": pick(r"PIERMONT DATA ([0-9a-f]{64})"),
        "render": [
            dict(name=cam, frames=int(n), elapsed=float(ms), fps=float(fps), p95=float(p95), low=float(low))
            for cam,n,ms,fps,p95,low in re.findall(
                r"PIERMONT HDRP (\w+) n=(\d+) ms=([\d.]+) fps=([\d.]+) p50=[\d.]+ p95=([\d.]+) p99=[\d.]+ low1=([\d.]+)",log
            )
        ],
        "gpu": pick(r"ABQ TEST ([^\r\n]+ vSync=\d+)"),
        "clock": pick(r"ABQ FIXED PERF clock=(\S+)"),
        "quality": pick(r"ABQ quality (\d+, DXR ambient occlusion \w+)"),
        "metrics": metrics,
        "poses": poses,
        "fixed": fixed,
        "complete": pick(r"ABQ (?:PIERMONT|FIXED PERF) complete. Passed = (\w+)"),
        "errors": re.findall(r"^ABQ TEST FAIL (.+)", log, re.MULTILINE),
        "checkpoints": re.findall(
            r"^ABQ TEST PASS ((?:Piermont .*? grounded=|far checkpoint|near cells|Mesa crossing|F6 .*?arrival=|front door|Piermont only HouseWindow).*?)$",
            log,
            re.MULTILINE,
        ),
    }


def curve(points, close=False):
    return (
        "M" + " ".join(f"{x:.2f},{y:.2f}" for x, y in points) + ("Z" if close else "")
    )


def overlay(camera, grade, roads, buildings):
    # Pinhole projection of the separately normalized footprints at ground height.
    # Camera rotations and positions are only as precise as the player log.
    w, h = camera["w"], camera["h"]
    x, y, z, t = camera["q"]
    rotation = np.array(
        [
            [1 - 2 * (y * y + z * z), 2 * (x * y - z * t), 2 * (x * z + y * t)],
            [2 * (x * y + z * t), 1 - 2 * (x * x + z * z), 2 * (y * z - x * t)],
            [2 * (x * z - y * t), 2 * (y * z + x * t), 1 - 2 * (x * x + y * y)],
        ]
    )
    f = h / (2 * math.tan(math.radians(camera["fov"] * 0.5)))

    def projected(points):
        xy = np.array(points)
        col, row = np.rint(xy.T * 2 + (len(grade) - 1) / 2).astype(int)
        pos = np.column_stack([xy[:, 0], grade[row, col], xy[:, 1]])
        local = (pos - camera["eye"]) @ rotation
        if local[:, 2].min() <= 0:
            raise ValueError("Overview is not facing district")
        return local[:, :2] / local[:, 2, None] * [f, -f] + [w / 2, h / 2]

    lines = "".join(curve(projected(r["line"])) for r in roads)
    outlines = "".join(curve(projected(b["outline"]), True) for b in buildings)
    return (
        f'<svg class="layer" viewBox="0 0 {w} {h}"><g fill="none" stroke-width="{h / 870:.2f}">'
        f'<path d="{outlines}" stroke="#79f5ec"/><path d="{lines}" stroke="#ffb143"/></g></svg>'
    )


def plan(cfg, world, roads, buildings, cells, walls, collision=False):
    # Orient like Overview, game +X to the right, +Z up. Show extent including
    # empty outer cells without presenting those as reconstructed city blocks.
    size = world["size"]
    left, bottom, right, top = cfg["bounds"]
    parts = [
        '<svg viewBox="-305 -365 670 670" role="img"><rect x="-305" y="-365" width="670" height="670" fill="#112735"/>'
    ]
    if not collision:
        for (i, j), totals in cells.items():
            x, z = i * size, j * size
            d = math.hypot(x + size / 2 - 4, z + size / 2 + 16.3)
            band = "near" if d < 73 else "mid" if d < 170 else "far"
            color = {"near": "#168c83", "mid": "#255065", "far": "#173644"}[band]
            label = f"{i}, {j} · {band} · " + " / ".join(
                f"{k} {totals[k]}" for k in BANDS
            )
            parts.append(
                f'<rect x="{x}" y="{-z - size}" width="{size}" height="{size}" fill="{color}" stroke="#496575" stroke-width=".7"><title>{label}</title></rect>'
            )
    parts.append('<g pointer-events="none" transform="scale(1,-1)">')
    for road in roads:
        parts.append(
            f'<path d="{curve(road["line"])}" stroke="#426174" stroke-width="{road["width"]}" fill="none"/>'
        )
    outlines = "".join(
        curve(b["outline"], True) for b in buildings if b["id"] != "192924027"
    )
    parts.append(f'<path d="{outlines}" fill="#b3d3d5" opacity=".70"/>')
    home = next(b for b in buildings if b["id"] == "192924027")
    parts.append(f'<path d="{curve(home["outline"], True)}" fill="#ffbe67"/>')
    if collision:
        parts.append(
            f'<path d="{"".join(curve(s) for s in walls)}" fill="none" stroke="#ec8371" stroke-width="1.25"/>'
        )
    else:
        parts.append('<circle cx="4" cy="-16.3" r="4" fill="white"/>')
    dx, dz = cfg["trueNorthXZ"]
    parts.append(
        f'<rect x="{left}" y="{bottom}" width="{right - left}" height="{top - bottom}" fill="none" stroke="#ffbe67" stroke-dasharray="6 4" stroke-width="1.25"/></g>'
    )
    parts.append(
        f'<path d="M-194,-322 l{dx * 55},{-dz * 55} m0,0 l10,-5 v10 Z M-278,276 h100 M-278,271 v10 M-178,271 v10" stroke="white" fill="none" stroke-width="2"/><g fill="white" font-size="15"><text x="-274" y="-318">N</text><text x="-162" y="281">100 м</text></g></svg>'
    )
    return "".join(parts)


def timing(run):
    with (run / "PiermontTiming.csv").open(encoding="utf-8-sig") as file:
        samples = list(csv.DictReader(file))
    times = np.array([float(i["elapsed_s"]) for i in samples])
    frame = np.array([float(i["frame_ms"]) for i in samples])
    cells = np.array([int(i["active_cells"]) for i in samples])
    if not (np.all(np.diff(times) > 0) and np.all(frame > 0)):
        raise ValueError("Bad timing data")
    p95 = float(np.sort(frame)[math.ceil(len(frame) * 0.95) - 1])
    summary = {
        "n": len(frame),
        "seconds": times[-1],
        "fps": len(frame) / times[-1],
        "p50": float(np.median(frame)),
        "p95": p95,
        "peak": float(frame.max()),
        "cells": [int(cells.min()), int(cells.max())],
    }
    x = times / times[-1] * 945 + 42
    ymax = math.ceil(frame.max() / 5) * 5
    y = lambda v: 175 - v * 152 / ymax
    chart = [
        '<svg viewBox="0 0 1000 209" role="img" aria-label="Время игрового кадра в миллисекундах">'
    ]
    for i in np.linspace(0, ymax, 5):
        chart.append(
            f'<path d="M42 {y(i)}H987" stroke="#354d5b"/><text x="0" y="{y(i) + 4}">{i:g}</text>'
        )
    for i in range(math.floor(times[-1]) + 1):
        chart.append(f'<text x="{38 + i * 945 / times[-1]}" y="200">{i} с</text>')
    chart.append(
        f'<path d="{curve(zip(x, y(frame)))}" stroke="#54dbc3" stroke-width="1.6" fill="none"/><path d="M42 {y(p95)}H987" stroke="#ffbe67" stroke-dasharray="7 4"/></svg>'
    )
    return summary, "".join(chart)


LABELS = {
    "LaPlaya": "Улица La Playa · два этажа",
    "UpperWing": "Скаты и низкое крыло",
    "LowWing": "Гараж перед верхним этажом",
    "BayCourt": "Bay Court · перепад высот",
    "Veneer": "Частичная кирпичная облицовка",
    "CrossGables": "Поперечные коньки на La Playa",
    "Recess": "Откосы и рамы вблизи",
    "PiermontBays": "Парные ворота и клумба между заездами",
    "PiermontFront": "Светлая кладка и сине-серые рамы на Piermont",
    "GravelBed": "Гравий и посадки у дороги",
    "Espejo": "Красный кирпич и светлые фронтоны на Espejo",
    "EspejoPath": "Тропинка и почтовый ящик",
    "GardenWalls": "Длинные стены, ограды и посадки вдоль границ",
    "DryCreek": "Сухое русло с камнями",
    "PaleGable": "Двойной фронтон. Сравните расположение окон и ворот с Espejo",
    "Timber": "Тёмные стойки и переплёты на Piermont",
    "Ironwork": "Пролёты с металлической решёткой",
    "Canopy": "Ветви со стороны заднего двора",
    "RearBorder": "Посадки вдоль деревянного забора",
    "Treetops": "Кроны между соседними участками",
    "BoardFence": "Деревянная ограда и поперечины",
    "OpenGate": "Боковой проход с открытой калиткой",
    "BlockWall": "Ограждение между дворами",
    "Brick": "Кирпичный фасад",
    "Siding": "Деревянная обшивка",
    "Courtyards": "Покрытия дворов между улицами",
    "GarageRake": "Примыкание гаража к дому на Пирмонте",
    "OrlandoRake": "Скат со стороны Орландо",
    "SouthRake": "Подшивка фронтона",
    "RearJunction": "Стык стен в глубине участка",
    "SideRun": "Боковое ограждение у гаража",
    "CanopyNight": "Крона ночью",
    "PatioRoof": "Терраса за южным домом",
    "Garage": "Дом Уайтов со стороны улицы",
    "PiermontEast": "Piermont по направлению +X",
    "PiermontWest": "Piermont по направлению −X",
    "PiermontNight": "Дом Уайтов ночью",
    "HouseContext": "Дом Уайтов и соседи",
    "Verge": "Обочина и озеленение",
    "Fronts": "Соседний фасад",
    "FrontsMid": "Тот же фасад · средняя детализация",
    "FrontsFar": "Тот же фасад · дальняя детализация",
    "SouthGable": "Южный сосед",
    "OrlandoGate": "Стена и ворота у Orlando",
    "Hedge": "Южная изгородь на Orlando",
    "Restaurant": "Los Pollos · вид с парковки при проверке F6",
    "Block": "Квартал сверху под углом",
    "Orlando": "Перекрёсток Orlando",
    "WalterStreet": "Уолтер на улице",
    "JesseStreet": "Джесси на улице",
    "MesaParked": "Mesa после торможения",
    "GlassBefore": "Окно перед выстрелом",
    "GlassAfter": "Окно после выстрела",
    "Interior": "Дом изнутри",
    "Overview": "Обзор с высоты",
}


def gallery(run, log, layer):
    cards = []
    overview = ""
    for name, p in log["poses"].items():
        path = run / (name + ".camera.png")
        raw = path.read_bytes()
        if raw[:8] != b"\x89PNG\r\n\x1a\n" or struct.unpack(">II", raw[16:24]) != (
            p["w"],
            p["h"],
        ):
            raise ValueError(f"{path} size/header does not match log")
        p["sha256"] = sha(raw)
        title = ESC(LABELS.get(name, name))
        tag = (
            "Обзорная точка"
            if name
            in {
                "Garage",
                "PiermontEast",
                "PiermontWest",
                "Overview",
                "Fronts",
                "FrontsMid", "FrontsFar", "OrlandoGate", "Hedge", "SouthGable", "Restaurant",
                "LaPlaya", "UpperWing", "LowWing", "BayCourt", "Veneer", "Brick", "Siding", "Courtyards", "PatioRoof",
                "CrossGables", "Recess", "PiermontBays", "BlockWall", "PiermontFront", "GravelBed",
                "Espejo", "EspejoPath", "GardenWalls", "DryCreek", "PaleGable", "Timber",
                "GarageRake", "OrlandoRake", "SouthRake", "RearJunction", "SideRun", "CanopyNight",
                "Ironwork", "BoardFence", "OpenGate", "Canopy", "RearBorder", "Treetops",
                "Orlando",
                "Verge",
                "Block",
                "HouseContext",
                "PiermontNight",
            }
            else "Камера игрока"
        )
        image = base64.b64encode(raw).decode()
        note = f"{tag} · {p['w']} × {p['h']} · FOV {p['fov']:g}°"
        caption = f"<figcaption><b>{title}</b><br>{note}<br>{ESC(path.name)} · XYZ {p['eye']}</figcaption>"
        img = f'<img loading="lazy" src="data:image/png;base64,{image}" alt="{title}">'
        card = f'<figure><div class="photo">{img}{layer if name == "Overview" else ""}</div>{caption}</figure>'
        if name == "Overview":
            overview = card
        else:
            cards.append(card)
    return overview, "".join(cards)


def performance(base, perf):
    compare = (
        base["guid"] != perf["guid"]
        and base["gpu"] == perf["gpu"]
        and base["clock"] == perf["clock"]
        and base["complete"] == perf["complete"] == "True"
    )
    rows = []
    if perf["render"]:
        old = {r["name"]:r for r in base["render"]}
        for sample in perf["render"]:
            name=sample["name"]
            ref=old.get(name)
            before="—"
            if (compare and ref and name in perf["poses"]
                    and base["poses"].get(name)==perf["poses"].get(name)
                    and base["quality"]==perf["quality"] and base["quality"]):
                before=f"{ref['fps']:.2f}"
            rows.append(f"<tr><td>{ESC(name)}</td><td>{before}</td><td>{sample['fps']:.2f}</td>"
                        f"<td>{sample['p95']:.2f}</td><td>{sample['low']:.2f}</td></tr>")
        return (
            f"<p>{ESC(perf['gpu'])} · {ESC(perf['guid'])}</p>"
            "<table><thead><tr><th>Точка</th><th>FPS до</th><th>FPS после</th>"
            "<th>p95, мс</th><th>1% low, FPS</th></tr></thead><tbody>"
            + "".join(rows) + "</tbody></table>"
        )
    for name, current in perf["fixed"].items():
        previous = base["fixed"].get(name)
        before = delta = "—"
        if (
            compare
            and previous
            and previous["settings"] == current["settings"]
            and base["poses"].get(name) == perf["poses"].get(name)
            and name in perf["poses"]
        ):
            before = f"{previous['mean']:.2f} / {previous['p95']:.2f}"
            delta = f"{(current['mean'] / previous['mean'] - 1) * 100:+.1f}%"
        rows.append(
            f"<tr><td>{ESC(name)}</td><td>{current['n']}</td><td>{before}</td>"
            f"<td>{current['mean']:.2f} / {current['p95']:.2f}</td><td>{delta}</td></tr>"
        )
    return (
        f"<p>{ESC(perf['gpu'])} · {ESC(perf['log'])} · {ESC(perf['guid'])}</p>"
        f"<table><thead><tr><th>Точка</th><th>Кадры</th><th>База, мс</th><th>Замер, мс</th><th>Δ среднего</th></tr></thead>"
        f"<tbody>{''.join(rows)}</tbody></table><p>Среднее / p95 на неподвижной камере. "
        f"База {ESC(base['log'])} · {ESC(base['guid'])}. Прочерк означает отсутствие отдельного "
        "сопоставимого замера. Сравнение требует одинаковых камеры, настроек, разрешения, времени суток и видеокарты.</p>"
    )


STYLE = """
:root{color-scheme:dark;--a:#77dfca;--b:#ffbf70;--line:#364d5d}
body{background:#0b1c28;color:#ecf0ea;font:16px/1.53 "Segoe UI",sans-serif;margin:0}
main{max-width:1180px;padding:38px 5vw 76px;margin:auto}
header,section,footer{margin:0 0 42px;border-top:1px solid var(--line);padding-top:24px}
h1,h2,h3{font-weight:550;line-height:1.2;margin:6px 0 14px}
h1{font-size:clamp(38px,6vw,74px);letter-spacing:-.04em}h2{font-size:30px}
nav{display:flex;flex-wrap:wrap;gap:8px 26px;margin:17px 0}
a,label,small{color:var(--a)}small{font-weight:650;letter-spacing:.13em}
p,figcaption,summary{color:#bfd2df;overflow-wrap:anywhere}figcaption{font-size:14px;padding:10px 0}
b{color:#f3f6f1}em{color:var(--b);font-style:normal}
summary,label,img{cursor:pointer}img{cursor:zoom-in}
.stats,.two,.grid{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(100%,165px),1fr));gap:22px}
.stats{padding:18px 0}.stats b{font-size:26px;font-variant-numeric:tabular-nums;display:block}
.two{grid-template-columns:repeat(auto-fit,minmax(min(100%,400px),1fr))}
.grid{grid-template-columns:repeat(auto-fit,minmax(min(100%,315px),1fr))}
figure{margin:0}.photo{position:relative}img,svg{width:100%;display:block}
.layer{position:absolute;inset:0;pointer-events:none}
#gis:not(:checked)~figure .layer{display:none}input{accent-color:var(--a)}
label{display:inline-block;margin-bottom:16px}
table{width:100%;border-collapse:collapse;font-variant-numeric:tabular-nums}
th,td{text-align:right;border-bottom:1px solid var(--line);padding:10px 6px}
th:first-child,td:first-child{text-align:left}.scroll{overflow:auto}
text{font-family:"Segoe UI",sans-serif;font-size:14px;fill:#cee0ec}
pre,code{font:13px/1.65 Consolas,monospace;white-space:pre-wrap;overflow-wrap:anywhere;color:#c1d6e0}
dialog{max-width:94vw;border:0;background:#112735}dialog::backdrop{background:#020b11eb}
dialog img{max-height:80vh;object-fit:contain;cursor:zoom-out}
"""


def travel_plot(series, ms, title):
    """Show sustained slow sections independently of single-frame spikes."""
    starts = np.cumsum(ms) - ms
    groups = []
    for bucket in np.unique((starts // 2000).astype(int)):
        idx = np.flatnonzero((starts >= 2000 * bucket) & (starts < 2000 * (bucket + 1)))
        if ms[idx].sum() < 1900:  # Skip the short tail in this diagnostic only.
            continue
        groups.append((1000 / ms[idx].mean(), series[idx[0]], series[idx[-1]], int(bucket)))
    if not groups:
        return ""
    low, first, last, _ = min(groups, key=lambda group: group[0])
    ceiling = max(80, 10 * math.ceil(max(group[0] for group in groups) / 10))
    width = 428 / len(groups)
    target = 130 - 120 * 60 / ceiling
    bars = []
    for i, (fps, begin, end, bucket) in enumerate(groups):
        height = 120 * fps / ceiling
        color = "#f3af7b" if begin is first else "#73ccb6"
        hint = f"{2*bucket}–{2*bucket+2} с · {fps:.2f} FPS · кадры {begin['frame']}–{end['frame']}"
        bars.append(f'<rect x="{40+i*width:.2f}" y="{130-height:.2f}" width="{width*.86:.2f}" '
                    f'height="{height:.2f}" fill="{color}"><title>{ESC(hint)}</title></rect>')
    position = ""
    if all(k in first for k in ("x", "z")):
        position = f" · x {float(first['x']):.1f}, z {float(first['z']):.1f} м"
    return (
        f'<figure><b>{ESC(title)}</b><svg viewBox="0 0 480 158" role="img" aria-label="{ESC(title)} · FPS">'
        + "".join(bars)
        + f'<path d="M37,{target:.2f}h431" stroke="#f4f8fc" stroke-dasharray="4 4"/>'
        + f'<text x="8" y="{target+5:.2f}">60</text><text x="40" y="151">0 с</text>'
        + f'<text x="468" y="151" text-anchor="end">{2*len(groups)} с</text></svg>'
        + f'<figcaption>Минимум {low:.2f} FPS · кадры {int(first["frame"])}–{int(last["frame"])}'
        + position + "</figcaption></figure>"
    )


def moving_camera(run, log, warnings):
    """Keep film encoding and static poses out of the walking/driving measurements."""
    path = run.parent / "travel" / "Travel.csv"
    if not path.is_file():
        return {}, ""
    other = parse_log(run.parent / "travel.log")
    if (other["errors"] or other["complete"] != "True" or other["metrics"].get("exit") != 0
            or any(other[k] != log[k] for k in ("guid", "districtHash", "quality", "gpu"))):
        warnings.append("Замер в движении не подтверждён.")
        return {}, ""
    with path.open(encoding="utf-8-sig") as src:
        rows = list(csv.DictReader(src))
    result, table, charts = {}, [], []
    for key, title in [("02-FrontDoor","Вход и выход"), ("03-Walk","Пешком по району"),
                       ("15-Jesse","Пробежка"), ("07-Driving","Езда и торможение")]:
        series = [r for r in rows if r["leg"] == key]
        ms = np.array([float(r["ms"]) for r in series])
        frames = [int(r["frame"]) for r in series]
        if (len(ms) < 12 or not np.isfinite(ms).all() or min(ms) <= 0
                or any(b != a+1 for a,b in zip(frames, frames[1:]))):
            warnings.append("Неполный замер в движении " + key)
            continue
        charts.append(travel_plot(series, ms, title))
        ordered = np.sort(ms)
        p95 = ordered[math.ceil(.95*len(ms))-1]
        low = 1000 / ordered[-math.ceil(.01*len(ms)):].mean()
        speed = 1000 / ms.mean()
        result[key] = dict(frames=len(ms), elapsed=ms.sum(), fps=speed, p95=p95,
                           low=low, worst=ordered[-1], aboveBudget=int((ms>1000/60).sum()))
        table.append(f"<tr><td>{title}</td><td>{len(ms)}</td><td>{speed:.2f}</td>"
                     f"<td>{p95:.2f}</td><td>{low:.2f}</td><td>{ordered[-1]:.2f}</td></tr>")
    return result, (
        "<h3>Движение с отрисовкой HDRP</h3>"
        "<p>Камера игрока в отдельном прохождении. Измерены интервалы между завершёнными "
        "кадрами с ожиданием GPU без кодирования видео и без вывода на монитор.</p>"
        '<div class="scroll"><table><thead><tr><th>Отрезок</th><th>Кадры</th><th>FPS</th>'
        "<th>p95, мс</th><th>1% low</th><th>Макс., мс</th></tr></thead><tbody>"
        + "".join(table) + "</tbody></table></div>"
        + "<p>Средний FPS за каждые две секунды. Пунктир отмечает 60 FPS, оранжевый столбец "
          "показывает самый медленный отрезок и начало его пути в координатах Unity. "
          "В таблице учтены все кадры, на графике опущен неполный хвост короче 1,9 с.</p>"
        + '<div class="two">' + "".join(charts) + "</div>"
    )


def compare_builds(output, run, log, earlier, baseline):
    """Compare original frames at verified matching poses, without resampling."""
    old = json.loads(earlier.read_text(encoding="utf8"))["run"]
    if not old["guid"] or old["guid"] != baseline["guid"] or old["districtHash"] != baseline["districtHash"]:
        raise ValueError("Photo baseline differs from previous.log")
    if any(old[k] != log[k] for k in ("gpu", "quality")):
        raise ValueError("Photo comparison requires the same hardware and quality")
    views = {
        "Canopy": "Крона снизу", "Treetops": "Кроны сверху", "RearBorder": "Посадки у ограды",
        "SouthGable": "Свес гаража", "BlockWall": "Кладка", "PiermontEast": "Улица",
        "BoardFence": "Задний двор", "PiermontBays": "Парные ворота",
        "GardenWalls": "Границы участков", "Fronts": "Соседний дом",
        "DryCreek": "Сухое русло", "Espejo": "Кирпичная облицовка",
        "GravelBed": "Посадки у дороги", "FrontsMid": "Средняя дистанция",
        "FrontsFar": "Дальний план", "Courtyards": "Планировка дворов",
    }
    sources = []
    matched = []
    for name in views:
        if name not in old["poses"] or name not in log["poses"]:
            continue
        a, b = old["poses"][name], log["poses"][name]
        if any(a[k] != b[k] for k in ("eye", "q", "fov", "w", "h")):
            continue
        file = name + ".camera.png"
        for root, pose in ((earlier.parent.parent/"district", a), (run, b)):
            raw = (root/file).read_bytes()
            if sha(raw) != pose["sha256"]:
                raise ValueError("Changed capture " + str(root/file))
            sources.append("data:image/png;base64," + base64.b64encode(raw).decode())
        matched.append(name)
    if not matched:
        raise ValueError("No matching cameras")
    buttons = "".join(f'<button type="button">{views[key]}</button>' for key in matched)
    page = """<!doctype html><html lang="ru"><meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>Пирмонт · сравнение сборок</title>
<style>
*{box-sizing:border-box}body{margin:0 auto;width:min(1440px,96%);padding:2vh 0;background:#111917;color:#ebeee9;font:16px/1.5 system-ui,sans-serif}
header,nav,footer{display:flex;flex-wrap:wrap;gap:8px;align-items:center}header,footer{justify-content:space-between}
h1{font-size:clamp(22px,3vw,34px);line-height:1.2;margin:.2em 0}p,footer{color:#c3d1c9;margin:.6em 0}a{color:#badb90}
button{color:#eee;background:#263631;border:1px solid #496157;padding:7px 12px;border-radius:4px;cursor:pointer;font:inherit;font-size:14px}
button[aria-pressed=true]{background:#c9e39c;color:#152717;border-color:#c9e39c}button:hover{border-color:white}
figure{margin:14px auto 4px;position:relative;aspect-ratio:16/9;width:min(100%,126vh);--x:50%;background:#29342b}
img{position:absolute;width:100%;height:100%;inset:0}#old{clip-path:inset(0 calc(100% - var(--x)) 0 0)}
i{position:absolute;left:var(--x);height:100%;border-left:2px solid white;box-shadow:0 0 4px #000}
i:before{content:'↔';position:absolute;left:-20px;top:48%;background:white;color:#1b332d;border-radius:50%;width:38px;text-align:center;line-height:38px;font-style:normal;font-size:22px}
b{position:absolute;top:12px;left:12px;background:#0d1414dc;font-weight:550;font-size:14px;color:#fff;padding:6px 12px;border-radius:4px}
b.right{right:12px;left:auto}input{width:100%;height:100%;position:absolute;inset:0;cursor:ew-resize;opacity:0;margin:0}
figure:focus-within{outline:2px solid #c9e39c}footer{font-size:14px}
</style><header><h1>Piermont Drive NE</h1><a href="index.html">Все снимки и замеры</a></header>
<p>Выберите ракурс и перетащите границу на кадре. Стрелки клавиатуры тоже работают.</p>
<nav>BUTTONS</nav>
<figure><img id="new" alt="Новая сборка"><img id="old" alt="Предыдущая сборка"><i></i>
<b>Было · PREV</b><b class="right">Стало · NEXT</b>
<input type="range" value="50" min="0" max="100" aria-label="Доля кадра предыдущей сборки"></figure>
<footer><span id="name"></span><span>Windows Player · HDRP · 1920 × 1080 · Одна точка и объектив</span></footer>
<script>
const pics=PHOTOS,keys=KEYS;
const btns=[...document.querySelectorAll('button')],slider=document.querySelector('input');
function show(n){
  btns.forEach((b,j)=>b.setAttribute('aria-pressed',j===n));
  document.getElementById('old').src=pics[2*n];
  document.getElementById('new').src=pics[2*n+1];
  document.getElementById('name').textContent=btns[n].textContent+' · '+keys[n];
}
btns.forEach((b,n)=>b.onclick=()=>show(n));
slider.oninput=()=>slider.parentElement.style.setProperty('--x',slider.value+'%');
show(0);
</script></html>"""
    page = page.replace("BUTTONS", buttons).replace("PREV", old["guid"][:8]).replace("NEXT", log["guid"][:8])
    page = page.replace("KEYS", json.dumps(matched)).replace("PHOTOS", json.dumps(sources))
    output.mkdir(exist_ok=True, parents=True)
    (output/"Compare.html").write_text(page, encoding="utf-8")
    return matched


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for key in ["run", "perf_log", "output"]:
        parser.add_argument(key, type=Path)
    parser.add_argument("--measurements", type=Path,
                        help="Directory with the paired baseline, repeats and GPU samples")
    parser.add_argument("--repeat-under-load", action="store_true",
                        help="Show the concurrent GPU workload separately from the baseline")
    parser.add_argument("--reverse", type=Path, help="Paired measurements in reverse order")
    parser.add_argument("--compare", type=Path, help="Previous build Review/checks.json")
    args = parser.parse_args()
    run = args.run.resolve()
    metrics_dir = args.measurements.resolve() if args.measurements else run.parent
    output = args.output.resolve()
    if output == run:
        parser.error("Use a separate output directory")
    log = parse_log(run.with_suffix(".log"))
    perf = parse_log(args.perf_log)
    base = parse_log(metrics_dir / ("previous.log" if perf["render"] else "base.log"))
    cfg, world, buildings, roads = [
        district(n)
        for n in ("DistrictDefinition", "WorldCells", "BuildingRegistry", "Roads")
    ]
    glass={}
    digest, cells, grade, mask, walls = unpack(glass)
    audit_data = audit(cfg, world, buildings, roads, cells, grade, mask, walls)
    stats, chart = timing(run)
    overview, cards = gallery(
        run, log, overlay(log["poses"]["Overview"], grade, roads, buildings)
    )
    reverse = {}
    second_table = ""
    if args.reverse:
        for key, first in (("hdrp", perf), ("previous", base)):
            second = parse_log(args.reverse / (key + ".log"))
            fields = ("guid", "districtHash", "gpu", "clock", "quality", "poses")
            if (any(second[k] != first[k] for k in fields)
                    or second["errors"] or second["complete"] != "True"
                    or not second["render"]
                    or [r["name"] for r in second["render"]] != [r["name"] for r in first["render"]]):
                raise ValueError(f"Reverse measurements differ from {key} conditions")
            reverse[key] = second
        second_table = ("<h3>Повтор в обратном порядке. Сначала новая сборка</h3>"
                        '<div class="scroll">' + performance(reverse["previous"], reverse["hdrp"]) + "</div>")
    compared = compare_builds(output, run, log, args.compare, base) if args.compare else []
    compare_link = '<a href="Compare.html">Сравнение с предыдущей сборкой</a>' if compared else ""
    lmap = plan(cfg, world, roads, buildings, cells, walls)
    cmap = plan(cfg, world, roads, buildings, cells, walls, True)
    warnings = list(log["errors"])
    expected_windows={key:0 for key in cells}
    for building in world["buildings"]:
        if "windows" not in building:continue
        count=building["windows"]
        expected_windows[tuple(building["cell"])]+=sum(count)
        if building["levels"]==2 and min(count)==0:
            warnings.append("Пропущен ряд окон у "+building["id"])
    if any(expected_windows.values()):
        # A pane comprises a single quad at long range, a closed glass
        # module at the two shorter distances. Verify the actual packet.
        for key,count in expected_windows.items():
            for band,faces in (("near",12),("mid",12),("far",2)):
                if glass.get((key,band),0)!=faces*count:
                    warnings.append(f"Проверить окна {key} {band}")
        audit_data["windows"]=sum(expected_windows.values())
        audit_data["upperWindows"]=sum(b.get("windows",[0,0])[1] for b in world["buildings"])
    rendered = []
    loaded = []
    render_rows = []
    load_note = ""
    samples = [metrics_dir/"previous-load.csv", metrics_dir/"hdrp-load.csv"]
    if reverse:
        samples.extend([args.reverse/"hdrp-load.csv", args.reverse/"previous-load.csv"])
    for path in samples:
        if not path.exists():
            continue
        with path.open(encoding="utf-8-sig") as src:
            load = [float(row["background3D"]) for row in csv.DictReader(src)
                    if float(row["player3D"] or 0)>0 and row["background3D"]]
        if load:
            load_note += f" {ESC(path.parent.name)}/{ESC(path.stem)} · медиана {np.median(load):.0f}%."
    if load_note:
        load_note = ("<p>Параллельно запущена другая игра. Занятость движка 3D этой игрой "
                     "при ненулевой загрузке Player по счётчикам Windows." + load_note +
                     " Нагрузки различаются, сравнение ориентировочное.</p>")
    for filename in ["hdrp.log", "hdrp-repeat.log"]:
        if not (metrics_dir/filename).is_file():
            continue
        measurement = parse_log(metrics_dir/filename)
        if measurement["guid"]!=log["guid"] or measurement["districtHash"]!=digest or measurement["complete"]!="True":
            warnings.append("Замер не подтверждён " + filename)
            continue
        extra=args.repeat_under_load and filename=="hdrp-repeat.log"
        (loaded if extra else rendered).extend(measurement["render"])
        label="С дополнительной нагрузкой" if extra else filename
        for r in measurement["render"]:
            render_rows.append(f'<tr><td>{ESC(r["name"])}</td><td>{label}</td><td>{r["fps"]:.2f}</td>'
                               f'<td>{r["low"]:.2f}</td><td>{r["p95"]:.2f}</td></tr>')
    speed = sum(r['frames'] for r in rendered)*1000/sum(r['elapsed'] for r in rendered) if rendered else 0
    heading = f'{speed:.2f} FPS' if rendered else 'Нет данных'
    if log["districtHash"] != digest or perf["districtHash"] != digest:
        warnings.append("Не подтверждена идентичность загруженных данных и Piermont.bytes.")
    if log["complete"] != "True" or log["metrics"].get("exit", 0) != 0:
        warnings.append("Прохождение маршрута не подтверждено.")
    if perf["guid"] != log["guid"]:
        warnings.append(
            "Идентификаторы сборки маршрута и фиксированного замера различаются."
        )
    if (
        audit_data["outsideIndex"]
        or audit_data["wallsBeyond5cm"]
        or audit_data["differentCells"]
        or audit_data["roadOffAsphalt"]
    ):
        warnings.append("Есть отклонения в данных пакета. Подробности в checks.json.")

    def mib(key):
        value = log["metrics"].get(key, 0)
        return f"{value / 1048576:.0f} МиБ" if value > 0 else "нет данных"

    travel, travel_table = moving_camera(run, log, warnings)
    status = " ".join(warnings) if warnings else "Маршрут завершён по журналу игрока."
    a = audit_data
    body = f"""<!doctype html><html lang="ru"><meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1"><title>Piermont · Проверка района</title>
<style>{STYLE}</style><main><header><small>BREAKING THEFT &nbsp; / &nbsp; ALBUQUERQUE &nbsp; · &nbsp; {ESC(run.name)}</small>
<h1>Piermont Drive NE</h1>
<p>Windows Player · {ESC(log["gpu"])} · {ESC(log["guid"])}</p>
<nav>{compare_link}<a href="#geo">Проекция GIS</a><a href="#cells">Ячейки и коллизии</a>
<a href="#perf">Производительность</a><a href="#photos">Игровые кадры</a></nav>
<em>{ESC(status)}</em></header>
<section id="geo"><small>01 &nbsp; / &nbsp; РАЙОН</small><h2>План на игровом кадре</h2>
<p>Проекция по позиции, углу обзора и повороту камеры из журнала игрока. Бирюзовые линии показывают
нормализованные контуры на уровне земли, оранжевые линии показывают оси улиц. Вынос кровли, высота,
перспектива и округление камеры влияют на совпадение. Нажмите на кадр для просмотра оригинала без разметки.</p>
<input type="checkbox" id="gis" checked> <label for="gis">Показать расчётный слой GIS</label>{overview}
<div class="stats"><div><b>{cfg["area"] / 10000:g} га</b>границы района</div><div><b>{len(buildings)}</b>контуров</div>
<div><b>{sum(sh.LineString(r["line"]).intersection(sh.box(*cfg["bounds"])).length for r in roads) / 1000:.3f} км</b>осей в квадрате 500 × 500 м</div>
<div><b>{len(world["trees"])}</b>оценок крон в пакете</div></div>
<p>Проверено {a["roadSamples"]} внутренних точек осей с шагом до метра.
Вне маски асфальта оказались {a["roadOffAsphalt"]}. Максимальное расхождение координат центров после
повторного преобразования из WGS 84 в EPSG:{cfg["crs"]} составило {a["maxCoordinateRoundtripM"]:.6f} м.
Это проверка согласованности вычислений. Она не устанавливает точность исходной съёмки или вид улицы в 2009 году.</p></section>
<section id="cells"><small>02 &nbsp; / &nbsp; УСТРОЙСТВО МИРА</small><h2>Ячейки и физические границы</h2>
<p>Две расчётные схемы в осях кадра. Север слева, реконструируемый участок выделен пунктиром.
Дом Уайтов обозначен жёлтым. Его исходная физика находится в отдельной сцене и не входит в пакет района.</p>
<div class="two"><figure>{lmap}<figcaption><b>Расчёт уровней детализации</b><br>
Светлая точка показывает положение игрока у дома (4, −16.3). Бирюзовые ячейки ближе 73 м, синие до 170 м.
Показан исходный выбор по расстоянию до центра ячейки без учёта предыдущего состояния и задержек загрузки.
Наведите курсор на ячейку, чтобы увидеть количество треугольников.</figcaption></figure>
<figure>{cmap}<figcaption><b>Проекция коллайдеров из Piermont.bytes</b><br>
Красным показаны {a["solidEdges"]} отрезков строго вертикальных граней выше метра.
Количество контуров с выборочным отклонением свыше 5 см — {len(a["wallsBeyond5cm"])}.
Сверка с реестром не охватывает проходимость, наклонные поверхности и местоположение реальных стен.</figcaption></figure></div>
<p>В пакете {len(cells)} ячеек со стороной {world["size"]} м, включая зоны перехода.
Прочитано {a["packets"]} пакетов. Расхождения количества треугольников с WorldCells.json найдены в {a["differentCells"]} ячейках.</p>
<details><summary>Контрольные точки маршрута и фактические счётчики ячеек</summary>
<pre>{ESC(chr(10).join(log["checkpoints"]))}</pre></details></section>
<section id="perf"><small>03 &nbsp; / &nbsp; ПРОИЗВОДИТЕЛЬНОСТЬ</small><h2>Отрисовка HDRP · {heading}</h2>
{load_note}
{'<p>Среднее в заголовке относится к первому прогону. Во время второго запуска видеокарту занимала другая игра. Результаты этого запуска приведены отдельно в таблице.</p>' if loaded else ''}
{('<p>В заголовке первая серия новой сборки. Обе серии в таблицах «Фиксированные камеры» ниже.</p>' if reverse else '')}
<p>Среднее по суммарному времени всех точек. Синхронное чтение одного пикселя с GPU включает ожидание видеокарты.
Вывод кадров на монитор не измерялся. Время p95 дано в миллисекундах.</p>
<div class="scroll"><table><thead><tr><th>Точка</th><th>Прогон</th><th>FPS</th><th>1% low</th><th>p95</th></tr></thead>
<tbody>{''.join(render_rows)}</tbody></table></div>
{travel_table}
<h3>Отдельная проверка игрового цикла</h3>
<p>Скрытое окно, частота обновления игрового цикла. Вывод на экран может пропускаться.
Отдельные замеры отрисовки HDRP приведены в PerformanceReport.md.
Камера на тротуаре у дома · {ESC(log["gpu"])} · {stats["n"]} кадров за {stats["seconds"]:.2f} с.
Пунктир указывает 95-й процентиль, по вертикали показаны миллисекунды.</p>{chart}
<div class="stats"><div><b>{stats["fps"]:.2f}</b>кадров в секунду</div><div><b>{stats["p50"]:.2f} мс</b>медиана</div>
<div><b>{stats["p95"]:.2f} мс</b>p95</div><div><b>{stats["peak"]:.2f} мс</b>самый долгий кадр</div></div>
<p>По файлу измерений процесса за запуск рабочий набор составил {mib("workingSet")}, выделенная видеопамять — {mib("dedicatedGPU")}.
Короткая неподвижная выборка не характеризует производительность в движении.</p>
<h3>Фиксированные камеры</h3><div class="scroll">{performance(base, perf)}</div>{second_table}</section>
<section id="photos"><small>04 &nbsp; / &nbsp; ИЗОБРАЖЕНИЯ</small><h2>Кадры Windows Player</h2>
<p>Оригиналы PNG с камеры HDRP без интерфейса. Названия файлов, размеры и позиции взяты из журнала.
Обзорные точки сняты специально поставленной камерой. Нажмите на изображение, чтобы увеличить.</p>
<div class="grid">{cards}</div></section>
<footer><p>© <a href="https://www.openstreetmap.org/copyright">OpenStreetMap contributors</a> · ODbL 1.0.
Рельеф и оценка крон по <a href="https://registry.opendata.aws/usgs-lidar/">USGS 3DEP</a>, NM_Albuquerque_2010.
Схемы построены по пакету из проекта. Сверка SHA-256 с журналом игрока · {"совпадает" if log["districtHash"]==digest else "нет подтверждения"}.</p>
<code>Piermont.bytes · SHA-256 {digest}</code></footer></main>
<dialog><img alt=""><p></p></dialog>
<script>const box=document.querySelector('dialog');document.querySelectorAll('figure img').forEach(im=>im.onclick=()=>{{
box.querySelector('img').src=im.src;box.querySelector('p').textContent=im.alt;box.showModal();
}});box.onclick=()=>box.close()</script></html>"""
    output.mkdir(exist_ok=True, parents=True)
    info = {
        "run": log,
        "performance": perf,
        "baseline": base,
        "stats": stats,
        "render": rendered,
        "travel": travel,
        "underLoad": loaded,
        "reverse": reverse,
        "compared": compared,
        "sha256": digest,
        "audit": a,
        "warnings": warnings,
    }
    (output / "checks.json").write_text(
        json.dumps(info, indent=2, ensure_ascii=False, allow_nan=False), encoding="utf8"
    )
    (output / "index.html").write_text(body, encoding="utf8")
    print(output, len(log["poses"]), "captures", len(warnings), "warnings")


if __name__ == "__main__":
    main()
