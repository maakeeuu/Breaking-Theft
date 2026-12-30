# /// script
# requires-python = ">=3.12"
# dependencies = ["laspy[lazrs]", "numpy", "pyproj", "requests", "shapely", "scipy"]
# ///
"""Recreate spring 2010 terrain and infer dominant roof forms / canopy peaks.

Run with uv run --python 3.12 piermont_lidar.py working-directory.
Optional --osm takes an Overpass out geom dump of building ways for the area.
The working directory is an external cache. Keep tiles, contacts and point
clouds outside the Unity project. USGS 3DEP public domain; roof and canopy
outputs use OpenStreetMap contributors' building geometries under ODbL 1.0.
"""

import argparse
import concurrent.futures
import json
from pathlib import Path

import laspy
import numpy as np
import requests
import shapely
from pyproj import Transformer
from scipy.ndimage import gaussian_filter
from scipy.spatial import cKDTree


def project(src, dst, x, y):
    return Transformer.from_crs(src, dst, always_xy=True).transform(x, y)


from district_config import cfg
bb = cfg['lidarEnvelope']
L, B = project(4326, 3857, *bb[:2])
R, T = project(4326, 3857, *bb[2:])
src = "https://usgs-lidar-public.s3.us-west-2.amazonaws.com/NM_Albuquerque_2010/"


def file(key):
    path = cache / "source" / key
    path.parent.mkdir(parents=True, exist_ok=True)
    if not path.exists():
        for i in range(3):
            try:
                r = requests.get(src + key, timeout=30)
                r.raise_for_status()
                path.write_bytes(r.content)
                break
            except Exception:
                if i == 2:
                    raise
    return path


def read(k):
    return json.loads(file(k).read_bytes())


def intersects(k):
    d, a, b, c = map(int, k.split("-"))
    x, y, z, r, _t, _h = ext
    w = (r - x) / 2**d
    return (
        x + w * a <= R
        and x + w * (a + 1) >= L
        and y + w * b <= T
        and y + w * (b + 1) >= B
        and z + w * c <= 2300
        and z + w * (c + 1) >= 1400
    )


def hierarchy(base="0-0-0-0"):
    for k, n in read("ept-hierarchy/" + base + ".json").items():
        if not intersects(k):
            continue
        if n < 0:
            yield from hierarchy(k)
        else:
            yield k


def points(k):
    p = laspy.read(file("ept-data/" + k + ".laz"))
    x, y, z = p.xyz.T
    m = (x >= L) & (x <= R) & (y >= B) & (y <= T)
    return np.column_stack(
        (
            x,
            y,
            z,
            p.classification,
            p.intensity,
            p.return_number,
            p.number_of_returns,
            p.OriginId,
        )
    )[m]


def acquire():
    global ext
    eps = read("ept.json")
    assert eps["srs"]["horizontal"] == "3857"
    ext = eps["bounds"]
    with concurrent.futures.ThreadPoolExecutor(6) as pool:
        pts = np.vstack(list(pool.map(points, list(hierarchy()))))
    sources = []
    for i in np.unique(pts[:, 7]).astype(int):
        meta = read("ept-sources/" + str(i // 100 * 100) + ".json")
        name = list(meta)[i % 100]
        info = meta[name]
        if "NAVD88) GEOID09" not in info["srs"]["wkt"]:
            raise ValueError(f"Check vertical CRS for {name}")
        sources.append(name)
    print("Source tiles, NAVD88 GEOID09 in metres:", sources)
    pts[:, 0], pts[:, 1] = project(3857, 32613, pts[:, 0], pts[:, 1])
    print("LiDAR returns by class", np.unique(pts[:, 3], return_counts=True))
    return pts


def get_buildings(path):
    if not path:
        path = cache / "osm.json"
        if not path.exists():
            west,south,east,north=cfg['osmEnvelope']
            query = f"[out:json];way[building]({south},{west},{north},{east});out geom;"
            response = requests.get(
                "https://overpass-api.de/api/interpreter",
                params={"data": query},
                timeout=90,
            )
            response.raise_for_status()
            data = response.json()
            if not data.get("elements") or data.get("remark"):
                raise ValueError("Incomplete Overpass response")
            path.write_bytes(response.content)
    return json.loads(path.read_text(encoding="utf-8-sig"))["elements"]


utm = Transformer.from_crs(4326, 32613, always_xy=True).transform
center = np.round(utm(*cfg['lidarCentre']))


def dump(filename, value):
    (cache / filename).write_text(
        json.dumps(value, separators=(",", ":"), allow_nan=False), encoding="utf-8"
    )


def surface():
    g = pts[pts[:, 3] == 2, :3]
    lookup = cKDTree(g[:, :2])
    e, n = center - 320
    y, x = np.mgrid[n : n + 641 : 2, e : e + 641 : 2]
    d, k = lookup.query(np.column_stack((x.ravel(), y.ravel())), k=12)
    z = g[k, 2]
    mean = np.average(z, axis=1, weights=(1 / (0.4 + d**2)))
    grid = gaussian_filter(mean.reshape(x.shape), sigma=0.68)
    dump(
        "terrain.json",
        {
            "e": int(e),
            "n": int(n),
            "step": 2,
            "w": x.shape[1],
            "h": x.shape[0],
            "z": grid.ravel().round(2).tolist(),
        },
    )
    print(
        "center and extrema",
        center,
        grid[160, 160],
        grid.min(),
        grid.max(),
        "distance to nearest ground return (quantiles 50/95/100%)",
        np.quantile(d[:, 0], [0.5, 0.95, 1]),
    )
    return grid


def buildings(elements):
    for i in elements:
        if i["type"] != "way" or not i.get("tags", {}).get("building"):
            continue
        poly = shapely.Polygon([utm(p["lon"], p["lat"]) for p in i["geometry"]])
        if (
            not poly.is_valid
            or poly.area < 10
            or poly.distance(shapely.Point(*center)) > 450
        ):
            continue
        yield i["id"], poly


def estimate_roof(poly, points, base):
    # Compare a flat plane, two gable directions and a hip template using capped
    # residuals. Use absolute z to avoid transferring terrain slopes to a roof.
    inside = shapely.contains_xy(poly, points[:, 0], points[:, 1])
    p = points[
        inside
        & (points[:, 2] > base + 1.6)
        & (points[:, 2] < base + 16)
        & (points[:, 5] == 1)
    ]
    box = np.array(poly.minimum_rotated_rectangle.exterior.coords)[:-1]
    axes = np.roll(box, -1, axis=0) - box
    lengths = np.linalg.norm(axes, axis=1)
    main = axes[np.argmax(lengths)] / lengths.max()
    record = {
        "kind": "unknown",
        "ground": round(base, 2),
        "points": len(p),
        "quality": 0.0,
        "axis": np.round(main, 6).tolist(),
    }
    if len(p) < 14 or len(p) / poly.area < 0.24:
        return record
    z = p[:, 2] - base
    uv = (p[:, :2] - box.mean(0)) @ np.array([main, [-main[1], main[0]]]).T
    flat = np.median(z)
    best = np.mean(np.minimum(abs(z - flat), 0.65))
    model = ("flat", main, flat, flat, abs(z - flat), 0.0)
    for j, axis in enumerate([main, np.array([-main[1], main[0]])]):
        u, v = uv[:, j], uv[:, 1 - j]
        radius = (lengths.max() if j else lengths.min()) / 2
        length = (lengths.min() if j else lengths.max()) / 2
        displacements = np.arange(
            -min(radius * 0.45, 3), min(radius * 0.45, 3) + 0.25, 0.25
        )
        dist = np.abs(v[:, None] - displacements)
        for kind in ["gable", "hip"] if j == 0 else ["gable"]:
            d = (
                dist
                if kind == "gable"
                else np.maximum(dist, np.abs(u[:, None]) - (length - radius))
            )
            # Robust line fit z = crest - risePerMetre * distanceFromRidge
            weight = np.ones_like(d)
            for iteration in range(4):
                mean = np.average(d, axis=0, weights=weight)
                dz = np.sum(weight * z[:, None], axis=0) / np.sum(weight, axis=0)
                slope = np.clip(
                    np.sum(weight * (mean - d) * (z[:, None] - dz), axis=0)
                    / np.maximum(0.001, np.sum(weight * (mean - d) ** 2, axis=0)),
                    0.10,
                    0.7,
                )
                ridge = dz + mean * slope
                residual = abs(z[:, None] - ridge + d * slope)
                weight = 1 / (0.035 + residual**2)
            scores = (
                np.mean(np.minimum(residual, 0.65), axis=0)
                + 0.022
                + 0.008 * abs(displacements)
            )
            a = int(np.argmin(scores))
            if scores[a] < best:
                best = scores[a]
                model = (
                    kind,
                    axis,
                    ridge[a] - slope[a] * radius,
                    ridge[a],
                    residual[:, a],
                    displacements[a] * (1 if j == 0 else -1),
                )
    kind, axis, eave, ridge, errors, offset = model
    quality = float(np.mean(errors < 0.3))
    record["quality"] = round(quality, 2)
    if quality < 0.35 or eave < 1.6 or eave > 14 or ridge > 16:
        return record
    record.update(
        kind=kind,
        axis=np.round(axis, 6).tolist(),
        eave=round(float(eave), 2),
        ridge=round(float(ridge), 2),
        offset=round(float(offset), 2),
    )
    return record


def profiles(grid, polys):
    from scipy.ndimage import map_coordinates

    index = cKDTree(pts[:, :2])
    records = {}
    for key, poly in polys.items():
        corner = np.array(poly.bounds).reshape(2, 2)
        xy = corner.mean(0)
        if max(abs(xy - center)) > 314:
            continue
        selected = index.query_ball_point(xy, np.linalg.norm(corner[1] - xy) + 0.3)
        base = map_coordinates(grid, ((xy - center + 320) / 2)[::-1, None], order=1)[0]
        records[key] = estimate_roof(poly, pts[selected], float(base))
    dump("roofs.json", records)
    from collections import Counter

    print(Counter(r["kind"] for r in records.values()))


def trees(grid, polys):
    from scipy.ndimage import map_coordinates, maximum_filter

    # Canopy peaks are first-return local maxima outside buildings with evidence
    # of multiple echoes. Reject narrow supports, vehicles and roof returns.
    q = pts[
        (pts[:, 3] == 1)
        & (pts[:, 5] == 1)
        & (np.max(abs(pts[:, :2] - center), axis=1) < 318)
    ]
    rc = ((q[:, :2] - center + 320) / 2).T[::-1]
    h = q[:, 2] - map_coordinates(grid, rc, order=1)
    mask = (h > 1.5) & (h < 26)
    q, h = q[mask], h[mask]
    footprint = shapely.union_all(list(polys.values())).buffer(0.85)
    shapely.prepare(footprint)
    inside = shapely.contains_xy(footprint, q[:, 0], q[:, 1])
    q, h = q[~inside], h[~inside]
    pix = np.floor(q[:, :2] - center + 320).astype(int)
    chm = np.zeros((641, 641))
    np.maximum.at(chm, (pix[:, 1], pix[:, 0]), h)
    canopy = gaussian_filter(chm, sigma=1.05)
    hits = (maximum_filter(canopy, size=7) == canopy) & (canopy > 1.3)
    y, x = np.nonzero(hits)
    coords = np.column_stack((x, y)) + center - 319.5
    idx = cKDTree(q[:, :2])
    records = []
    for xy in coords[np.argsort(-canopy[hits])]:
        if shapely.contains_xy(footprint, *xy):
            continue
        neighbors = idx.query_ball_point(xy, 3.8)
        if len(neighbors) < 10:
            continue
        H = np.percentile(h[neighbors], 97)
        if H < 3.25:
            continue
        crop = idx.query_ball_point(xy, np.clip(H * 0.52, 2.4, 6.0))
        crown = q[crop]
        vertical = h[crop]
        echoes = np.count_nonzero(crown[:, 6] > 1)
        if len(crop) < 10 or echoes < 3 or np.std(vertical) < 0.6:
            continue
        high = crown[vertical > max(1.7, H * 0.38), :2]
        if len(high) < 8:
            continue
        eigen = np.linalg.eigvalsh(np.cov(high.T))
        if eigen.min() < 0.22:
            continue
        delta = high.mean(0) - xy
        pos = xy + delta * 0.45
        radius = float(np.clip(np.sqrt(eigen.sum() * 2), 0.9, 5.8))
        if shapely.contains_xy(footprint, *pos):
            continue
        if any(
            np.linalg.norm(pos - [t["e"], t["n"]]) < max(3, (radius + t["r"]) * 0.8)
            for t in records
        ):
            continue
        records.append(
            {
                "e": round(float(pos[0]), 2),
                "n": round(float(pos[1]), 2),
                "h": round(float(H), 2),
                "r": round(radius, 2),
                "echoes": int(echoes),
            }
        )
    dump("trees.json", records)
    print(
        len(records),
        "trees",
        np.quantile([t["h"] for t in records], [0, 0.25, 0.5, 0.75, 1]),
    )


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("cache", type=Path)
    parser.add_argument("--osm", type=Path)
    args = parser.parse_args()
    cache = args.cache
    cache.mkdir(parents=True, exist_ok=True)
    pts = acquire()
    np.save(cache / 'points.npy', pts)
    grid = surface()
    polys = dict(buildings(get_buildings(args.osm)))
    profiles(grid, polys)
    trees(grid, polys)
