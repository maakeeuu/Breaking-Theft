"""Find low, shallow roofs outside the rear walls in the local 2010 USGS cloud."""

import numpy as np
from scipy.ndimage import map_coordinates
from scipy.spatial import cKDTree
from bake import (
    buildings,
    read,
    out,
    orient,
    sh,
    math,
    network,
    nearest_points,
    footprints,
    walk,
    home,
    N,
    E,
    save,
)
from pathlib import Path
import sys


def survey(cache):
    pts = np.load(cache / "points.npy")
    x, z = N - pts[:, 1], pts[:, 0] - E
    cloud = np.column_stack((x, z))
    terrain = read(out / "Terrain.json")
    dem = np.array(terrain["z"]).reshape(terrain["h"], terrain["w"])
    h = pts[:, 2] - map_coordinates(
        dem, [(N - x - terrain["n"]) / 2, (E + z - terrain["e"]) / 2], order=1
    )

    hits = (h > 2.25) & (h < 3.6) & (pts[:, 5] == 1) & (pts[:, 6] == 1)
    points2 = cloud[hits]
    samples = h[hits]
    tree2 = cKDTree(points2)
    covers = {}
    for r in buildings:
        if r["area"] < 80 or r["area"] > 465 or r["profile"].startswith("Walter"):
            continue
        poly = orient(sh.Polygon(r["outline"]), 1)
        center = np.array(r["at"])
        street = nearest_points(poly.centroid, network)[1]
        front = np.array(street.coords[0]) - center
        front /= max(np.linalg.norm(front), 0.01)
        for a, b in zip(poly.exterior.coords, list(poly.exterior.coords)[1:]):
            length = math.dist(a, b)
            if length < 3.7:
                continue
            side = (np.array(b) - a) / length
            normal = np.array([side[1], -side[0]])
            if normal @ front > -0.25:
                continue
            idx = np.array(tree2.query_ball_point((np.array(a) + b) * 0.5, length * 0.5 + 4), int)
            xw = (points2[idx] - a) @ side
            zn = (points2[idx] - a) @ normal
            sel = (xw > 0.06) & (xw < length - 0.06) & (zn > 1) & (zn < 4)
            if sel.sum() < 9:
                continue
            raw = samples[idx[sel]]
            inside = abs(raw - np.median(raw)) < 0.32
            if inside.sum() < 8 or inside.mean() < 0.78:
                continue
            u = xw[sel][inside]
            v = zn[sel][inside]
            lo = max(0.08, min(u) - 0.25)
            hi = min(length - 0.08, max(u) + 0.25)
            depth = np.percentile(v, 92) + 0.16
            if hi - lo < 3 or depth < 2.1 or np.ptp(v) < 1 or np.max(np.diff(np.sort(u))) > 2.45:
                continue
            start = a + side * lo
            end = a + side * hi
            area = sh.Polygon(
                [
                    start + normal * 0.035,
                    end + normal * 0.035,
                    end + normal * depth,
                    start + normal * depth,
                ]
            )
            if area.intersects(footprints) or area.intersects(walk) or area.intersects(home):
                continue
            covers[r["id"]] = [list(np.round(v, 3)) for v in (start, end)] + [
                round(float(depth), 2),
                round(float(np.median(raw)), 2),
                int(inside.sum()),
            ]
            break
    save(out / "CoveredPatios.json", covers)
    print("Likely low roofs", len(covers))


if __name__ == "__main__":
    survey(Path(sys.argv[1]))
