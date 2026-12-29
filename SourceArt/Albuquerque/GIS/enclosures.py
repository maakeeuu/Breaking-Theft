"""Fit backyard dividers to building gaps and measured crests, in metres.

The footprint partition is an architectural estimate, not a parcel map.
The bake requires only the normalized district files. No address or parcel
identifiers, municipal coordinates or lot polygons are imported here.
"""
import math
from collections import Counter
from typing import NamedTuple

import numpy as np
import shapely as sh
from scipy.sparse import coo_matrix
from scipy.sparse.linalg import lsqr
from scipy.spatial import cKDTree


def _gaps(houses):
    """Single shared edge between neighbours, including T junctions."""
    seeds, owners = [], []
    for i, footprint in enumerate(houses):
        hull = footprint.convex_hull.buffer(-.14)
        if hull.is_empty:
            continue
        # A centroid Voronoi split can run right through an L-shaped home.
        points = list(sh.segmentize(hull.exterior, 1.8).coords)[:-1]
        seeds.extend(points)
        owners.extend([i] * len(points))
    if not seeds:
        return []
    parts = sh.get_parts(sh.voronoi_polygons(sh.MultiPoint(seeds), ordered=True))
    owners = np.asarray(owners)
    cells = [sh.coverage_union_all(parts[owners == i]) for i in range(len(houses))]
    simple = sh.coverage_simplify(cells, 1.65)
    return sh.union_all([cell.boundary for cell in simple])


def _axis(line):
    a, b = line.coords[0], line.coords[-1]
    return np.subtract(b, a) / math.dist(a, b)


def _evidence(ctx):
    rows = ctx['read'](ctx['out'] / 'YardLines.json')
    return sh.STRtree([sh.LineString([(x, z), (u, v)]) for x, z, u, v, *_ in rows]), rows


def _match(line, obs):
    """Require parallel support over an interval, not just a corner hit."""
    tree, rows = obs
    axis = _axis(line)
    origin = line.coords[0]
    best = None
    for i in tree.query(line, predicate='dwithin', distance=2.3):
        measured = tree.geometries[i]
        fit = abs(axis @ _axis(measured))
        if fit < .88:
            continue
        u, v = sorted((np.array(measured.coords) - origin) @ axis)
        span = min(v, line.length) - max(u, 0)
        if span < 2:
            continue
        offset = line.interpolate((min(v, line.length) + max(u, 0)) / 2).distance(measured)
        if offset > 2.3:
            continue
        rank = span * fit**3 / (1 + offset)
        if best is None or rank > best[0]:
            best = rank, measured, rows[i]
    return best


def _straighten(lines, houses, obs):
    """Fit shared joints once so that a straightened divider cannot pull apart.

    The sparse fit balances the original free space, nearby wall direction and
    measured wall crests. An oblique or wedge-shaped lot need not be orthogonal.
    """
    pts, row, col, values, rhs = {}, [], [], [], []
    def equation(indices, coefficients, value, weight):
        row.extend([len(rhs)] * len(indices))
        col.extend(indices)
        values.extend([c * weight for c in coefficients])
        rhs.append(value * weight)

    def point(p):
        if p not in pts:
            i = len(pts) * 2
            pts[p] = i
            equation([i], [1], p[0], 1)
            equation([i + 1], [1], p[1], 1)
        return pts[p]

    house_index = sh.STRtree(houses)
    axes = []
    for hull in sh.oriented_envelope(houses):
        a = _axis(sh.LineString(hull.exterior.coords[:2]))
        axes.append([a, np.array([-a[1], a[0]])])
    edges = []
    for line in sh.get_parts(lines):
        if line.geom_type != 'LineString':
            continue
        points = list(line.coords)
        for a, b in zip(points, points[1:]):
            if math.dist(a, b) < .02:
                continue
            edge = sh.LineString([a, b])
            u, v = point(a), point(b)
            edges.append((u//2, v//2))
            fit = _match(edge, obs)
            if fit:
                p = _axis(fit[1])
                normal = np.array([-p[1], p[0]])
                rhs0 = normal @ fit[1].coords[0]
                for i in (u, v):
                    equation([i, i+1], normal, rhs0, 1.9)
            else:
                orient = axes[house_index.nearest(edge.centroid)]
                direction = _axis(edge)
                p = max(orient, key=lambda ax: abs(ax @ direction))
                if abs(p @ direction) < .75:
                    continue
                normal = np.array([-p[1], p[0]])
            x, z = normal
            equation([u, u+1, v, v+1], [x, z, -x, -z], 0, 3.2)
    if not edges:
        return sh.LineString()
    system = coo_matrix((values, (row, col)), shape=(len(rhs), 2*len(pts))).tocsr()
    solved = lsqr(system, rhs, atol=1e-10, btol=1e-10)[0].reshape(-1, 2)
    # A straightening target can be inside the next house, particularly on
    # staggered rows. Ease both endpoints back towards the original free gap
    # before clipping. Always move the junction including all incident bays.
    corners = np.array(list(pts))
    idx = np.array(edges)
    for _ in range(3):
        touch = sh.linestrings(solved[idx])
        where = house_index.query(touch, predicate='dwithin', distance=.61)[0]
        if not len(where):
            break
        affected = np.unique(idx[where])
        solved[affected] = .45*solved[affected] + .55*corners[affected]
    # Collapse a sub-pier offset into one junction rather than two interleaved
    # caps and a few centimetres of wall.
    for i, j in sorted(cKDTree(solved).query_pairs(.59)):
        solved[i] = solved[j] = (solved[i] + solved[j]) / 2
    return sh.union_all(sh.linestrings(solved[np.array(edges)]), grid_size=.005)


def _clear_corners(sections, woods, stop):
    """Shift a junction as a unit if the original pier collides with a tree."""
    links = {}
    for i, line in enumerate(sections):
        for j in (0,-1):
            links.setdefault(line.coords[j], []).append((i,j))
    # Restrict the search to conflicting corners. Other measured endpoints stay put.
    for p, adjacent in links.items():
        if len(adjacent) < 2:
            continue
        point = sh.Point(p)
        trees = woods.query(point, predicate="dwithin", distance=.75)
        if not any(sections[i].intersects(woods.geometries[t]) for t in trees for i,j in adjacent):
            continue
        far = [sections[i].coords[-1-j] for i,j in adjacent]
        origin = np.asarray(p)
        for radius in (.25, .48, .72, .96):
            for k in range(8):
                angle = math.pi*k/4
                q = origin + radius*np.array([math.cos(angle),math.sin(angle)])
                spans = [sh.LineString([q,b]) for b in far]
                if all(g.length>.7 and stop.disjoint(g) for g in spans):
                    for (i,j),g in zip(adjacent,spans):
                        sections[i] = g if j==0 else sh.reverse(g)
                    break
            else:
                continue
            break


def _resume(runs, stop, walk):
    """Tie an isolated back end to the first neighbouring span in its path."""
    from shapely.ops import nearest_points
    degree = Counter(p for g in runs for p in (g.coords[0],g.coords[-1]))
    index = sh.STRtree(runs)
    for i,g in enumerate(runs):
        for a,b in [(g.coords[0],g.coords[1]),(g.coords[-1],g.coords[-2])]:
            start = sh.Point(a)
            if degree[a] != 1 or start.distance(walk) < 13 or start.distance(stop) < .35:
                continue
            nearby = index.query(start, predicate='dwithin', distance=10.)
            j = min((k for k in nearby if k != i), key=lambda k:(runs[k].distance(start), k), default=None)
            if j is None:
                continue
            other = runs[j]
            target = nearest_points(other,start)[0]
            direct = np.subtract(target.coords[0], a)
            reach = np.linalg.norm(direct)
            if reach < .75 or (direct@np.subtract(a,b)) < .55*reach*math.dist(a,b):
                continue
            # Reuse an existing post when it is close to the projected contact.
            nodes = np.asarray(other.coords)
            distances = np.linalg.norm(nodes-target.coords[0],axis=1)
            if distances.min() < .72:
                contact = nodes[distances.argmin()]
            else:
                contact = np.array(target.coords[0])
            link = sh.LineString([a, contact])
            if not stop.disjoint(link) or link.length < .7 or link.crosses(other):
                continue
            core = sh.LineString([link.interpolate(.28),link.interpolate(-.28)])
            if any(k != i and k != j for k in index.query(core,predicate="dwithin",distance=.22)):
                continue
            if distances.min() >= .72:
                parts = sh.linestrings(np.stack((nodes[:-1], nodes[1:]), axis=1))
                n = np.argmin(sh.distance(parts,target))
                runs[j] = sh.LineString(np.insert(nodes,n+1,contact,axis=0))
            runs[i] = sh.LineString([contact, *g.coords] if a == g.coords[0] else [*g.coords, contact])
            index = sh.STRtree(runs)
            break


def _bypass(graph, trees, stop):
    """Keep both ends of a divider and dogleg round a trunk if space permits."""
    woods = sh.STRtree(trees)
    sections = sh.get_parts(graph)
    _clear_corners(sections, woods, stop)
    index = sh.STRtree(sections)
    changed = []
    for i, line in enumerate(sections):
        hits = woods.query(line, predicate='intersects')
        if not len(hits):
            continue
        a, b = np.array([line.coords[0], line.coords[-1]])
        u = _axis(line)
        n = np.array([-u[1], u[0]])
        # One straight bay across the whole group with short angled returns.
        group = sh.get_coordinates(woods.geometries[hits]) - a
        start, end = (group @ u).min() - .28, (group @ u).max() + .28
        if start < .5 or line.length-end < .5:
            continue
        shift = group @ n
        first = max(0., start - .95)
        last = min(line.length, end + .95)
        # Do not introduce a tiny piece between a corner and the first pier.
        if first < .65:
            first = 0.
        if line.length-last < .65:
            last = line.length
        for offset in sorted([shift.min()-.16, shift.max()+.16], key=abs):
            if abs(offset) > 1.6:
                continue
            path = sh.LineString([a+u*first, a+u*start+n*offset,
                                  a+u*end+n*offset, a+u*last])
            if not path.disjoint(stop):
                continue
            inner = sh.LineString(path.coords[1:3])
            if any(j != i for j in index.query(inner, predicate='dwithin', distance=.45)):
                continue
            if any(path.crosses(other) for other in changed):
                continue
            pts = [a, *path.coords[1:-1], b]
            if first > 0:
                pts.insert(1, a+u*first)
            if last < line.length:
                pts.insert(-1, a+u*last)
            sections[i] = sh.LineString(pts)
            changed.append(path)
            break
    return sh.union_all(sections, grid_size=.005)


def _rear_returns(runs, stop, walk):
    """At the survey edge a missing neighbour can leave two long stubs.

    Join only parallel returns facing away from the street on the same block.
    Keep the end posts shared with both returns, and never close a road.
    """
    degree = Counter(p for g in runs for p in (g.coords[0], g.coords[-1]))
    tips = []
    for line in runs:
        for p, q in [(line.coords[0], line.coords[1]), (line.coords[-1], line.coords[-2])]:
            point = sh.Point(p)
            if degree[p] == 1 and point.distance(walk) > 13 and point.distance(stop) > .4:
                tips.append((np.array(p), np.subtract(p,q)/math.dist(p,q)))
    if not tips:
        return []
    network = sh.union_all(runs)
    accepted = []
    for i,j in sorted(cKDTree([p for p,u in tips]).query_pairs(33.)):
        a, u = tips[i]
        b, v = tips[j]
        length = math.dist(a,b)
        if length < 7 or u@v < .73:
            continue
        direction = (b-a)/length
        if max(abs(direction@u), abs(direction@v)) > .58:
            continue
        link = sh.LineString([a,b])
        interior = sh.LineString([a+direction*.52,b-direction*.52])
        if (link.distance(stop) > .15 and interior.distance(network) > .30
                and all(interior.distance(other) > .3 for other in accepted)):
            accepted.append(link)
    return accepted


def _network(ctx, houses, obs):
    """Keep side/back yards private, leave street-facing approaches open."""
    margin = sh.box(*ctx['cfg']['bounds']).buffer(6, join_style='mitre')
    outside = ctx['walk'].buffer(4.0, quad_segs=3)
    inside = margin.intersection(sh.union_all(houses).buffer(19, quad_segs=3))
    rough = _gaps(houses).intersection(inside).difference(outside)
    graph = _straighten(rough, houses, obs)
    trees = [sh.Point(t['at']).buffer(.38 + .012*t['h'], quad_segs=4)
             for t in ctx['canopy']]
    # Keep period landmarks along Orlando untouched, including the gate.
    fixed = sh.union_all([sh.box(2.2, -58.2, 5, -42), sh.box(20, -56, 22.4, -43),
                          ctx['home'].buffer(.72), ctx['walk'].buffer(3.2),
                          sh.union_all(ctx['drives']).buffer(.59, quad_segs=3),
                          *trees])
    stop = sh.union_all([fixed, ctx['footprints'].buffer(.53, quad_segs=3)])
    sh.prepare(stop)
    graph = _bypass(graph, trees, stop)
    # Keep a supported crest at the edge of a block even where the opposite
    # house is outside the survey. Avoid a second fence along the same divide.
    extra = []
    for measured in obs[0].geometries:
        if measured.length > 8.5 and graph.distance(measured) > 3:
            extra.append(measured)
    # Z shows the side gate beside the south neighbour's projecting garage.
    # Continue through the centre of the passage between the two side walls.
    # On San Gabriel the listing records a front wall, but gives no height.
    # Keep it low and set back from the occupied side of the driveway.
    graph = graph.difference(sh.box(38.4, -10., 41.9, 8.))
    for start, tail in [((40.4, 8.), [(41.04, 6.45), (40.76, -6.8)]),
                        ((139.8, 143.58), [(140.5, 139.75), (136.25, 138.9)])]:
        point = sh.Point(start)
        edge = min(sh.get_parts(graph), key=point.distance)
        contact = edge.interpolate(edge.project(point))
        if contact.distance(point) < .8:
            extra.append(sh.LineString([contact, *tail]))
    clipped = sh.union_all([graph, *extra], grid_size=.005).difference(stop)
    merged = sh.line_merge(clipped)
    runs = [line.simplify(.23) for line in sh.get_parts(merged) if line.length > .48]
    # Never leave a short isolated section behind when a drive or tree trims it.
    ends = Counter(p for g in runs for p in (g.coords[0], g.coords[-1]))
    kept = []
    for g in runs:
        links = sum(ends[p] > 1 for p in (g.coords[0], g.coords[-1]))
        if g.length >= (.48 if links == 2 else 3.7 if links else 8.5):
            kept.append(g)
    kept.extend(_rear_returns(kept, stop, ctx['walk']))
    _resume(kept,stop,ctx["walk"])
    # Re-node the graph after pruning. Short returns are allowed only while
    # attached. Joining again also removes degree-two nodes left by pruning.
    result = []
    for line in sh.get_parts(sh.line_merge(sh.union_all(kept))):
        if line.length >= 8.5 or any(ends[p] >= 3 for p in (line.coords[0], line.coords[-1])):
            result.append(line)
    return result, fixed


def _gates(ctx, houses, profiles, runs, fixed):
    """Side returns terminate at a real divider, never in the middle of a lawn.

    A pedestrian gate is in the open position along the side of the house.
    Reserve its actual swing leaf as well as a clear passage past it.
    """
    barriers = sh.STRtree(runs)
    sh.prepare(fixed)
    reserved = []
    for house, profile in zip(houses, profiles):
        if 'facing' not in profile or profile.get('profile') in ('OrlandoNW', 'OrlandoSW'):
            continue
        front = np.array(profile['facing'])
        ring = sh.orient_polygons(house).exterior
        face = max(np.asarray(ring.coords) @ front)
        choices = []
        for a, b in zip(ring.coords, list(ring.coords)[1:]):
            length = math.dist(a, b)
            if length < 3.2:
                continue
            side = np.array([b[1]-a[1], a[0]-b[0]]) / length
            if abs(side @ front) > .40:
                continue
            start, end = sorted([a, b], key=lambda p: -np.dot(front, p))
            back = np.subtract(end, start) / length
            for step in (1.25, 2.4, 3.7, 5.2):
                if step + 1.65 > length:
                    continue
                p = start + step*back
                if face - front @ p > 8.0:
                    break
                # The jamb stands outside the inset window frames.
                base = p + .31*side
                search = sh.LineString([base, base + 7.5*side])
                ids = barriers.query(search, predicate='intersects')
                if not len(ids):
                    continue
                hits = sh.intersection(barriers.geometries[ids], search)
                k = np.argmin(sh.distance(hits, sh.Point(base)))
                contact = hits[k]
                if contact.geom_type != 'Point':
                    continue
                length_to_wall = contact.distance(sh.Point(base))
                if length_to_wall < 1.78:
                    continue
                # The gate swing must not cut a projecting wall, driveway,
                # nearby tree or another side gate. Use the full access path.
                stop = np.asarray(contact.coords[0])
                apron = sh.Polygon([base-.6*back, stop-.6*back, stop+1.65*back, base+1.65*back])
                if fixed.intersects(apron) or ctx['footprints'].intersects(apron):
                    continue
                clear = sh.LineString([base + .17*side, base + .17*side + 1.39*back])
                corridor = clear.buffer(.19).union(sh.LineString([base+.89*side, base+.89*side+1.60*back]).buffer(.58))
                if len(barriers.query(corridor, predicate='intersects')):
                    continue
                link = sh.LineString([base, stop])
                if any(link.distance(other) < .68 for other in reserved):
                    continue
                score = min(3.1, length_to_wall) - .32 * step - .16 * (face - front @ p)
                choices.append((score, link, clear, profile))
                break
        if choices:
            _, link, leaf, profile = max(choices, key=lambda val: val[0])
            reserved.append(link)
            yield link, leaf, profile


def wall_clearance(ctx):
    """Shared obstacle index for the ground, gardens and vegetation passes."""
    records = {p['id']: p for p in ctx['index']}
    homes = [row for row in ctx['buildings'] if 78 < row['area'] < 560
             and row['use'] != 'business' and row['id'] in records]
    houses = [sh.Polygon(row['outline']) for row in homes]
    profiles = [records[row['id']] for row in homes]
    obs = _evidence(ctx)
    runs, fixed = _network(ctx, houses, obs)
    gates = list(_gates(ctx, houses, profiles, runs, fixed))
    obstacles = [g.buffer(.235, cap_style='square', quad_segs=3) for g in runs]
    for link, leaf, profile in gates:
        obstacles.extend([link.buffer(.20, cap_style='square'), leaf.buffer(.20),
                          sh.LineString([link.coords[0], link.interpolate(1.6)]).buffer(1.5)])
    obstacles.extend([sh.box(3.12, -57.25, 4.60, -42.75), sh.box(20, -56, 22.4, -43)])
    ctx['_fence_area'] = sh.union_all(obstacles)
    ctx['_yard_clearance'] = sh.STRtree(obstacles + [ctx['home'], ctx['footprints']])
    ctx['_enclosures'] = runs, gates, obs, sh.STRtree(houses), profiles
    return ctx['_yard_clearance']


class Treatment(NamedTuple):
    kind: str
    face: str
    cap: str
    height: float
    span: float


def _treatment(line, profile, crest):
    """Crest heights take precedence. Material choices are local inferences."""
    at = line.interpolate(.5, normalized=True)
    if profile['id'] == '683022318' and at.y > 112:
        return Treatment('iron', 'sand', 'trim', 1.54, 2.85)
    if crest:
        *_, height, samples, strength = crest[2]
        finish = 'stone' if strength < 55 else 'sand' if strength < 145 else 'cream'
        block = {'stone':'blockGray', 'sand':'blockSand', 'cream':'blockIvory'}
        return Treatment('block', block[finish], 'putty' if strength < 55 else 'trim', height, 3.8)
    finish = profile.get('finish')
    if finish in ('masonry', 'adobe'):
        return Treatment('brick', 'brick' if finish == 'masonry' else 'masonry', 'buff', 1.62, 3.25)
    if finish == 'siding' or (profile.get('covering') == 'cedar' and finish == 'buff'):
        return Treatment('boards', 'wood', 'siding', 1.77, 2.58)
    if finish == 'stone':
        return Treatment('stone', 'fieldstone', 'stone', 1.48, 3.45)
    if finish == 'cream':
        return Treatment('plaster', 'cream', 'sand', 1.58, 4.1)
    if finish == 'putty':
        return Treatment('block', 'blockGray', 'cream', 1.74, 3.7)
    return Treatment('plaster', finish or 'stucco', 'trim', 1.68, 3.85)


def _box(ctx, a, b, width, lo, hi, material, *, detail=False, lift=0, bottom=False, between_posts=False):
    """A closed-top oriented rail with optional slope and a matching query mesh."""
    dx, dz = b[0]-a[0], b[1]-a[1]
    half = .5*width / math.hypot(dx, dz)
    lateral = np.array([-dz*half, dx*half])
    corners = [a-lateral, b-lateral, b+lateral, a+lateral]
    def ring(y):
        return [(p[0], y+offset, p[1]) for p,offset in zip(corners, (0,lift,lift,0))]
    p, q = ring(lo), ring(hi)
    quad = ctx['quad']
    for band, mat in ([('near', material)] if detail else [('base', material), ('solid', 'solid')]):
        # The side ends of rails and wall leaves are completely inside the
        # shared piers. Preserve the solid shell used for gameplay queries.
        for i in ((1, 3) if between_posts and band != 'solid' else range(4)):
            quad(band, mat, p[i-1], q[i-1], q[i], p[i])
        quad(band, mat, *reversed(q))
        if bottom:
            quad(band, mat, *p)


def _post(ctx, p, tangent, top, style):
    size = .159 if style.kind == 'boards' else .282
    a = tangent*(size*.5)
    _box(ctx, p-a, p+a, size, ctx['height'](*p)-.17, top+.084, style.face)
    cap = tangent*(size*.5+.026)
    _box(ctx, p-cap, p+cap, size+.052, top+.077, top+.141, style.cap,
         detail=True, bottom=True)


def _metalwork(ctx, a, b, sill, head, material):
    """Open ironwork. The holes between bars remain clear for ray queries."""
    dx = b-a
    length = np.linalg.norm(dx)
    u = dx/length
    for y in (sill+.122, head-.12):
        _box(ctx, a, b, .053, y-.023, y+.023, material, bottom=True)
    count = max(1, round(length/.165))
    for j in range(count):
        p = a+dx*((j+.5)/count)
        _box(ctx, p-u*.014, p+u*.014, .028, sill, head, material, bottom=True)


def _span(ctx, start, end, style, posts):
    """Follow grade in shallow steps with corner piers shared across runs."""
    a, b = np.array(start), np.array(end)
    length = math.dist(a,b)
    if length < .02:
        return
    n = math.ceil(length/style.span)
    tangent = (b-a)/length
    normal = np.array([-tangent[1],tangent[0]])
    points = np.linspace(a,b,n+1)
    for p,q in zip(points,points[1:]):
        center = (p+q)*.5
        ctx['key'] = ctx['cell'](*center)
        ground = [ctx['height'](*v) for v in (p,center,q)]
        h = sum(ground)/3 + style.height
        low = min(ground) - .155
        for pt in (p,q):
            k = tuple(pt)
            previous = posts.get(k)
            if not previous:
                posts[k] = (h,tangent,style)
            else:
                # The taller board bay must not narrow a masonry corner post.
                old_height, old_axis, old_style = previous
                if (style.kind!='boards', h) > (old_style.kind!='boards', old_height):
                    posts[k] = (max(h, old_height), tangent, style)
                else:
                    posts[k] = (max(h, old_height), old_axis, old_style)
        if math.dist(p,q)<.23:
            continue
        # Stop just inside the column so no coplanar ends from neighbouring
        # bays overlap. The reveal behind the cap catches the afternoon sun.
        inset = .052 if style.kind=='boards' else .076
        x,y = p+tangent*inset, q-tangent*inset
        if style.kind=='boards':
            _box(ctx,x,y,.057,low,h,style.face,between_posts=True)
            side = normal*.042
            for z in (h-.24,h-1.29):
                _box(ctx,x+side,y+side,.043,z-.041,z+.041,style.cap,detail=True,bottom=True,between_posts=True)
            _box(ctx,x,y,.103,h-.006,h+.038,style.cap,detail=True,bottom=True,between_posts=True)
            # Narrow battens on the outward face stand proud of the timber.
            # The continuous backing and rails remain visible in the gaps.
            boards = max(1,round(math.dist(x,y)/.196))
            for i in range(1,boards):
                seam = x + (y-x)*(i/boards)
                c = seam-.032*normal
                _box(ctx,c-tangent*.014,c+tangent*.014,.017,low,h-.007,style.cap,detail=True)
                # Shallow V joints on the reverse side meet the cross rails.
                # Their two faces are inset relative to the rail, and stand
                # clear of the board backing by 5-11 mm at this distance.
                edge = seam+.034*normal
                for a,b in ((edge-.008*tangent,edge+.006*normal),
                            (edge+.006*normal,edge+.008*tangent)):
                    ctx['quad']('near','shadow',(a[0],low,a[1]),(b[0],low,b[1]),
                                (b[0],h-.008,b[1]),(a[0],h-.008,a[1]))
        else:
            top = h-.82 if style.kind=='iron' else h
            _box(ctx,x,y,.18,low,top-.061,style.face,between_posts=True)
            _box(ctx,x,y,.228,top-.063,top,style.cap,between_posts=True)
            if style.kind=='iron':
                _metalwork(ctx,x,y,top-.005,h,'bronze')


def _gate(ctx, link, leaf, profile, posts):
    """Stationary, swung inward. A clear path runs past the open leaf."""
    a,b = np.array(link.coords)
    x,y = np.array(leaf.coords)
    tangent = _axis(link)
    h = min(ctx['height'](*p) for p in (a,x,y)) + 1.52
    style = _treatment(link,profile,None)
    start = a+1.57*tangent
    _span(ctx,start,b,style,posts)
    ctx['key'] = ctx['cell'](*a)
    posts[tuple(a)] = (h,tangent,style)
    # Offset from the hinge pier so that hinge hardware visibly bridges
    # the gap, without drawing a second coincident face.
    direction = _axis(leaf)
    if style.kind=='iron' or profile.get('finish') in ('cream','stone'):
        _metalwork(ctx,x,y,h-1.415,h,'bronze')
        for p in (x,y):
            _box(ctx,p-direction*.021,p+direction*.021,.055,h-1.43,h+.012,'bronze',bottom=True)
        kind = 'iron'
    else:
        _box(ctx,x,y,.052,h-1.44,h,'wood',bottom=True)
        for i in range(1,10):
            mid = x+(y-x)*(i/10)
            _box(ctx,mid-direction*.006,mid+direction*.006,.06,h-1.438,h-.002,'shadow',detail=True)
        _box(ctx,x+.037*tangent,y+.037*tangent,.032,h-1.34,h-1.275,
             'siding',detail=True,lift=1.08,bottom=True)
        kind = 'wood'
    for z in (h-.22,h-1.2):
        _box(ctx,a,x+direction*.165,.092,z-.041,z+.041,'metal',detail=True,bottom=True)
        _box(ctx,x,y,.075,z-.034,z+.034,'bronze',detail=True,bottom=True)
    profile['sideGate'] = dict(kind=kind, hinge=np.round(x,3).tolist(), confidence='Inferred')


def build(ctx):
    runs,gates,obs,houses,profiles = ctx['_enclosures']
    posts,totals = {},Counter()
    supported = 0
    for line in runs:
        profile = profiles[houses.nearest(line.interpolate(.5,normalized=True))]
        crest = _match(line,obs) if math.dist(line.coords[0],line.coords[-1])>.01 else None
        style = _treatment(line,profile,crest)
        # A low plinth topped by ironwork keeps the shorter street returns
        # visually open. Keep sheltered rear runs and recorded crests solid.
        if (not crest and line.length < 17 and line.distance(ctx['walk']) < 8
                and profile.get('finish') in ('cream','putty')):
            style = Treatment('iron','putty','cream',1.45,3.2)
        supported += crest is not None
        totals[style.kind] += 1
        for a,b in zip(line.coords,list(line.coords)[1:]):
            treatment = style
            if profile['id']=='683022541' and min(a[0],b[0]) > 136 and min(a[1],b[1]) > 138:
                treatment = Treatment('court','putty','cream',.96,3.8)
            _span(ctx,a,b,treatment,posts)
    for link,leaf,profile in gates:
        _gate(ctx,link,leaf,profile,posts)
    for p,(top,tangent,style) in posts.items():
        ctx['key'] = ctx['cell'](*p)
        _post(ctx,np.array(p),tangent,top,style)
    print('Enclosures',len(runs),'length',round(sum(line.length for line in runs),1),
          'crest matches',supported,'piers',len(posts),'open gates',len(gates),dict(totals))
