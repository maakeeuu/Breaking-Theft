"""Piermont surface inferences. Bake-time only. See Reports/Yards.md for provenance."""

import math

import numpy as np
import shapely as sh
from scipy.ndimage import gaussian_filter, label
from scipy.spatial import cKDTree
from shapely.ops import nearest_points


# Each name uses the district's gravel UV scale. Keep the original material for
# ambiguous samples, holes in the aerial survey and the outer transition strip.
TONES = ("yardLight", "yardOchre", "yardEarth", "yardSage", "yardRose")
TILE = "nm_m_3510652_se_13_1_20110522_20110823"


def survey_yards(path):
    """Derive outlines once from a NAIP RGB+NIR crop and the 2010 ground hits."""
    import tifffile
    from survey import cfg, out, read, save, wgs

    if cfg["id"] != "Piermont":
        raise ValueError("This observation is specific to Piermont")
    with tifffile.TiffFile(path) as src:
        page = src.pages[0]
        if page.geotiff_tags["GeographicTypeGeoKey"] != 4326:
            raise ValueError("Expected a WGS84 crop")
        dx, dz, _ = page.tags[33550].value
        lon0, lat0 = page.tags[33922].value[3:5]
        image = page.asarray()

    # Classify at metre centres, in local X (south), Z (east). Discard alpha,
    # shadows and roof spill. Returns alone cannot identify colour or land use.
    x, z = np.mgrid[-254:276, -260:272] + 0.5
    lon, lat = wgs(x, z)
    rows = np.floor((lat0 - lat) / dz).astype(int)
    cols = np.floor((lon - lon0) / dx).astype(int)
    if (
        rows.min() < 0
        or cols.min() < 0
        or rows.max() >= len(image)
        or cols.max() >= image.shape[1]
        or image.shape[-1] != 5
    ):
        raise ValueError("Incomplete NAIP coverage or missing NIR/validity band")
    r, g, b, nir, alpha = image[rows, cols].astype(float).transpose(2, 0, 1)
    ground = np.asarray(read(out / "SiteEvidence.json")["returns"])
    distance, hits = cKDTree(ground[:, :2]).query(np.stack((x, z), axis=-1), k=4)
    reflectance = np.median(ground[hits, 2], axis=-1)
    observed = (distance[:, :, 0] < 2.45) & (alpha > 0)
    light = (r + g + b) / 3
    green = (nir - r) / (nir + r + 1)
    warm = r - b
    # Compare local classes, not individual pixels. Avoid baking foliage
    # shadows or blue water into the soil. Green means probable vegetation.
    bare = observed & (green < 0.01) & (light > 66) & (b - r < 18)
    evidence = (
        bare & (light > 137) & (reflectance >= 115),
        bare & (warm >= 18) & (light <= 137),
        bare & (light < 106) & (reflectance < 127),
        observed & (green > 0.13) & (nir > 72) & (light > 37),
        bare & (warm >= 28) & (r - g > 9),
    )
    scores = np.stack([gaussian_filter(layer.astype(float), 1.65) for layer in evidence])
    scores[-1] *= 1.48  # Red is a subset of the warm class.
    best = np.where(scores.max(axis=0) > 0.29, scores.argmax(axis=0) + 1, 0)
    areas = []
    for i, name in enumerate(TONES, 1):
        ids, _ = label(best == i)
        keep = (ids != 0) & (np.bincount(ids.ravel())[ids] >= 8)
        a, c = x[keep], z[keep]
        areas.append(sh.coverage_union_all(sh.box(a - 0.5, c - 0.5, a + 0.5, c + 0.5)))
    # Simplify shared borders together so that adjacent gravel colours touch
    # along identical edges. Store compact inferred contours only, no pixels.
    areas = sh.coverage_simplify(areas, 1.32)
    if not sh.coverage_is_valid(areas):
        raise ValueError("Invalid survey coverage")
    shapes = {}
    for name, area in zip(TONES, areas):
        rings = [
            [[[int(a), int(c)] for a, c in ring.coords[:-1]] for ring in [p.exterior, *p.interiors]]
            for p in sh.get_parts(area)
        ]
        shapes[name] = rings
        print(name, len(rings), round(area.area))
    save(out / "YardSurvey.json", dict(source=TILE, surfaces=shapes))


def partition(ctx, soil):
    """Cut the original surface into disjoint regions before triangulation."""
    if ctx["cfg"]["id"] != "Piermont":
        return [("gravel", soil, -0.028)]
    features = ctx["read"](ctx["out"] / "YardSurvey.json")["surfaces"]
    # Light aggregate at the NW corner in Down (D1). The drive, house and
    # rounded sidewalk take precedence over this approximate visible extent.
    corner = sh.box(-9.75, -36.6, 4.35, -29.8)
    patches = []
    claimed = sh.Polygon()
    for name in TONES:
        area = sh.MultiPolygon([sh.Polygon(edge, holes) for edge, *holes in features[name]])
        # Smooth the stepped 1 m sample boundary before clipping it to hard
        # features. The unsurveyed ground fills every interstice exactly once.
        area = area.buffer(0.63, quad_segs=3).buffer(-1.26, quad_segs=3).buffer(0.63, quad_segs=3)
        area = area.simplify(0.11).difference(claimed)
        area = area.union(corner) if name == "yardLight" else area.difference(corner)
        claimed = claimed.union(area)
        patches.append(area)
    # Intersect against the actual baked drives and walks, not a second copy
    # of their layout. The protected lot is already subtracted from soil.
    remainder = soil.difference(sh.union_all(patches))
    parts = [("gravel", remainder, -0.028)]
    parts.extend((name, soil.intersection(area), -0.028) for name, area in zip(TONES, patches))
    ctx["_yard_surfaces"] = {name: area for name, area, _ in parts}
    return parts


def _drive_joints(ctx):
    """Continue the walk's joint detail on the existing concrete aprons."""
    for house in ctx["index"]:
        if not house.get("driveway"):
            continue
        drive = sh.Polygon(house["driveway"]).difference(ctx["walk"]).difference(ctx["home"])
        if drive.geom_type != "Polygon" or drive.is_empty:
            continue
        along = np.asarray(house["facing"], dtype=float)
        across = np.array([-along[1], along[0]])
        pts = np.array(drive.exterior.coords)
        span = pts @ along
        # The garage apron is already a single concrete mesh. Short, narrow
        # inset joints avoid any additional coplanar driveway surfaces.
        middle = np.asarray(drive.centroid.coords[0])
        for offset in np.arange(span.min() + 2.1, span.max() - 0.45, 2.1):
            p = middle + along * (offset - middle @ along)
            line = sh.LineString([p - across * 4, p + across * 4]).intersection(drive)
            if line.geom_type != "LineString" or line.length < 1:
                continue
            ctx["key"] = ctx["cell"](*p)
            ctx["flat"](
                line.buffer(0.011, cap_style="flat").intersection(drive),
                lambda x, z: ctx["height"](x, z) + 0.006,
                "near",
                "joint",
            )


def _aggregate(ctx, x, z, size, angle, mat):
    """Low, embedded fragments of crushed stone under dry shrubs."""
    y = ctx["height"](x, z) - 0.028
    top = (x, y + 0.68 * size, z)
    rim = []
    for i, length in enumerate((0.92, 0.79, 1.0, 0.86, 0.73)):
        theta = angle + math.tau * i / 5
        rim.append(
            (x + math.cos(theta) * size * length, y - size * 0.19, z + math.sin(theta) * size * length)
        )
    for a, b in zip(rim, rim[1:] + rim[:1]):
        ctx["tri"]("near", mat, top, b, a)


def survey_lines(src):
    """Fit narrow ridges of LiDAR first returns. Preserve unsampled gaps."""
    import survey as s
    from scipy.ndimage import map_coordinates

    pts = np.load(src / "points.npy")
    x, z = s.N - pts[:, 1], pts[:, 0] - s.E
    t = s.read(s.out / "Terrain.json")
    dem = np.array(t["z"]).reshape(t["h"], t["w"])
    h = pts[:, 2] - map_coordinates(
        dem, [(s.N - x - t["n"]) / t["step"], (s.E + z - t["e"]) / t["step"]], order=1
    )
    active = (h >= 0.95) & (h < 2.1) & (pts[:, 5] == 1) & (pts[:, 3] == 1) & sh.contains_xy(s.box, x, z)
    returns = np.column_stack((x[active], z[active]))
    y = h[active]
    # Local validation only. Neither axes nor endpoints are snapped to lot boundaries.
    parcel_edges = sh.union_all([sh.LineString(r) for r in s.read(src / "parcel-check.json").values()])
    near = parcel_edges.buffer(1.7)
    sh.prepare(near)
    mask = sh.contains_xy(near, *returns.T)
    hits, y = returns[mask], y[mask]
    tree = cKDTree(hits)
    choices = {}
    for i, around in enumerate(tree.query_ball_tree(tree, 15)):
        ids = np.asarray(around)
        ids = ids[np.abs(y[ids] - y[i]) < 0.24]
        if len(ids) < 5:
            continue
        rel = hits[ids] - hits[i]
        distance = np.linalg.norm(rel, axis=1)
        ends = np.flatnonzero((distance > 4) & (ids > i))
        if not len(ends):
            continue
        direction = rel[ends] / distance[ends, None]
        across = np.abs(direction[:, 0, None] * rel[:, 1] - direction[:, 1, None] * rel[:, 0])
        support = across < 0.22
        for row in np.flatnonzero(support.sum(axis=1) >= 5):
            d = direction[row]
            order = np.argsort(rel @ d)
            sel = ids[order[support[row, order]]]
            along = hits[sel] @ d
            for group in np.split(sel, np.flatnonzero(np.diff(along) > 3.6) + 1):
                if len(group) < 5 or group[0] != i:
                    continue
                points = hits[group]
                length = np.linalg.norm(points[-1] - points[0])
                if length < 4.5 or np.std(y[group]) > 0.15:
                    continue
                centre = points.mean(axis=0)
                axis = np.linalg.svd(points - centre, full_matrices=False)[2][0]
                if abs(axis @ d) < 0.99:
                    continue
                t = (points - centre) @ axis
                a, b = centre + axis * t.min(), centre + axis * t.max()
                choices[tuple(group)] = (a, b, np.median(y[group]), len(group))
    walls = []
    occupied = []
    for a, b, h, n in sorted(choices.values(), key=lambda c: -np.linalg.norm(c[0] - c[1])):
        line = sh.LineString([a, b])
        if not near.covers(line) or any(other.distance(line) < 0.65 for other in occupied):
            continue
        walls.append([*a, *b, h, n])
        occupied.append(line)
    s.save(s.out / "YardLines.json", np.round(walls, 2).tolist())
    print("Candidate wall segments", len(walls))


def _walls(ctx):
    """Reserve pedestrian clearance on both sides and around the authored lots."""
    protected = sh.union_all(
        [
            ctx["home"].buffer(3.2),
            ctx["walk"].buffer(3.0),
            sh.union_all(ctx["drives"]).buffer(1.7),
            ctx["footprints"].buffer(1.25),
            sh.box(1, -60, 24, -40),  # existing block wall and hedge
            sh.union_all([sh.Point(*tree["at"]).buffer(0.38) for tree in ctx["canopy"]]),
        ]
    )
    sh.prepare(protected)
    count = 0
    length = 0.0
    for x, z, u, v, height, hits in ctx["read"](ctx["out"] / "YardLines.json"):
        line = sh.LineString([(x, z), (u, v)])
        if protected.intersects(line):
            continue
        ctx["key"] = ctx["cell"]((x + u) / 2, (z + v) / 2)
        lo, hi = ctx["height"](x, z), ctx["height"](u, v)

        # One sloping solid for collision with a narrow non-colliding coping.
        def grade(a, b):
            return lo + (hi - lo) * ((a - x) * (u - x) + (b - z) * (v - z)) / line.length**2

        ctx["shell"](
            line.buffer(0.093, cap_style="flat"),
            lambda a, b: grade(a, b) - 0.32,
            lambda a, b: grade(a, b) + height,
            "sand",
            "base",
            True,
        )
        ctx["shell"](
            line.buffer(0.124, cap_style="flat"),
            lambda a, b: grade(a, b) + height - 0.025,
            lambda a, b: grade(a, b) + height + 0.058,
            "buff",
            "base",
        )
        count += 1
        length += line.length
    print("Yard walls", count, "length", round(length, 1))


def build(ctx):
    surfaces = ctx.pop("_yard_surfaces", None)
    if not surfaces:
        return
    _drive_joints(ctx)
    _walls(ctx)
    shrubs = ctx["read"](ctx["out"] / "Shrubs.json")
    dry = sh.union_all([surfaces[name] for name in ("yardLight", "yardRose", "yardOchre")])
    dry = dry.difference(ctx["footprints"])
    sh.prepare(dry)
    count = 0
    for x, z, r, h in shrubs:
        if not sh.contains_xy(dry, x, z):
            continue
        # Resolve the aggregate only at close range. Orient each small cluster
        # along the surveyed shrub's street side rather than a world-space grid.
        street = nearest_points(sh.Point(x, z), ctx["network"])[1]
        angle = math.atan2(street.y - z, street.x - x)
        ctx["key"] = ctx["cell"](x, z)
        for turn, scale, radius, material in (
            (-0.37, 0.1, 0.9, "sand"),
            (0.06, 0.147, 1.0, "buff"),
            (0.32, 0.073, 0.91, "sand"),
            (0.53, 0.091, 1.08, "clay"),
        ):
            t = angle + turn
            a, b = x + r * radius * math.cos(t), z + r * radius * math.sin(t)
            size = max(0.064, r * scale)
            if dry.contains(sh.box(a - size, b - size, a + size, b + size)):
                _aggregate(ctx, a, b, size, t, material)
                count += 1
    print("Yard aggregate fragments", count)


if __name__ == "__main__":
    import sys

    if sys.argv[1] == "--lines":
        from pathlib import Path

        survey_lines(Path(sys.argv[2]))
    else:
        survey_yards(sys.argv[1])
