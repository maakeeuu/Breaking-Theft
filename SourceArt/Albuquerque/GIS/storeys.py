"""Fit the upper mass independently from the garage roof using 2010 USGS first returns."""

import numpy as np
from scipy.ndimage import map_coordinates
from scipy.spatial import cKDTree
from survey import *


def fit(rec, xy, h):
    # Isolated trees, chimneys and the tips of gables are not a second storey.
    good = (h > 5.28) & (h < 8.5)
    if good.sum() < 32 or good.mean() < 0.235:
        return
    cluster = cKDTree(xy[good])
    core = cluster.query_ball_point(xy[good], 2.65, return_length=True) >= 5
    high = xy[good][core]
    if len(high) < 30 or np.percentile(h[good][core], 65) < 5.64:
        return
    poly = sh.Polygon(rec["outline"])
    # Find the extent of the upper roof along the actual building axes. Extend
    # a boundary to the outline only if there is no low wing in the intervening strip.
    rect = np.array(poly.minimum_rotated_rectangle.exterior.coords)
    axes = np.diff(rect, axis=0)[:2]
    axes /= np.linalg.norm(axes, axis=1)[:, None]
    outer = np.array(poly.exterior.coords) @ axes.T
    bounds = []
    for i, axis in enumerate(axes):
        pair = []
        for sign in (-1, 1):
            edge = max(outer[:, i] * sign)
            end = np.percentile(high @ axis * sign, 97) + 1.15
            beyond = xy @ axis * sign > end
            if edge - end < 1.6 or ((h < 4.6) & beyond).sum() < 5:
                end = edge + 0.02
            else:
                # Snap to an existing return of the facade when possible.
                corner = min(outer[:, i] * sign, key=lambda v: abs(v - end))
                if abs(corner - end) < 1:
                    end = corner + 0.01
            pair.append(sign * end)
        bounds.append(pair)
    (a, b), (c, d) = bounds
    limit = sh.Polygon(np.array([[a, c], [a, d], [b, d], [b, c]]) @ axes)
    sections = [p for p in sh.get_parts(poly.intersection(limit)) if p.geom_type == "Polygon"]
    if not sections:
        return
    upper = max(sections, key=lambda p: p.area)
    if upper.area < 34:
        return
    if upper.area / poly.area > 0.89:
        upper = poly
    else:
        # Remove narrow slivers produced by clipping an oblique recess.
        upper = upper.simplify(0.12)
    core = sh.contains_xy(upper, xy[:, 0], xy[:, 1]) & (h > 4.65) & (h < 8.4)
    if core.sum() < 28:
        return
    median = np.median(h[core])
    eave, rise, axis, offset = median, 0, None, 0
    residual = np.median(abs(h[core] - median)) * 0.84
    for direction in axes:
        v = np.array(upper.exterior.coords) @ direction
        # A long wing can put the ridge well off the footprint centreline.
        radius = np.ptp(v) / 2
        for delta in np.linspace(-0.42, 0.42, 15):
            x = 1 - abs(xy[core] @ direction - (v.max() + v.min()) / 2 - delta * radius) / radius
            pitch, lo = np.polyfit(x, h[core], 1)
            error = np.median(abs(h[core] - lo - x * pitch))
            if pitch > 0.54 and error < residual:
                residual = error
                eave = max(5.12 + pitch * abs(delta), lo)
                rise = np.clip(lo + pitch - eave, 0.5, 2.4)
                axis = [round(float(t), 6) for t in direction]
                offset = round(float(delta * radius), 3)
    low = h[(h < 4.45) & (~sh.contains_xy(upper, xy[:, 0], xy[:, 1]))]
    return dict(
        samples=int(good.sum()),
        total=len(h),
        estimated=True,
        outline=points(upper.exterior) if upper != poly else None,
        apron=round(float(np.clip(np.median(low) if len(low) else 3.1, 2.78, 3.55)), 2),
        eave=round(float(eave), 2),
        rise=round(float(rise), 2),
        axis=axis,
        offset=offset,
    )


def survey(cache):
    pts = np.load(cache / "points.npy")
    x, z = N - pts[:, 1], pts[:, 0] - E
    cloud = np.column_stack((x, z))
    terrain = read(out / "Terrain.json")
    dem = np.array(terrain["z"]).reshape(terrain["h"], terrain["w"])
    h = pts[:, 2] - map_coordinates(
        dem,
        [(N - x - terrain["n"]) / terrain["step"], (E + z - terrain["e"]) / terrain["step"]],
        order=1,
    )
    index = cKDTree(cloud)
    data = {}
    for rec in read(out / "BuildingRegistry.json"):
        if rec["profile"].startswith("Walter"):
            continue
        poly = sh.Polygon(rec["outline"]).buffer(-0.55)
        ids = np.array(index.query_ball_point(rec["at"], math.sqrt(rec["area"]) * 1.6), int)
        ids = ids[sh.contains_xy(poly, x[ids], z[ids]) & (h[ids] > 1.9) & (pts[ids, 6] == 1)]
        result = fit(rec, cloud[ids], h[ids])
        if result:
            data[rec["id"]] = result
    save(out / "UpperRoofs.json", data)
    print("Upper masses", len(data), "with low wings", sum(bool(v["outline"]) for v in data.values()))


if __name__ == "__main__":
    survey(Path(sys.argv[1]))
