"""Planting and inset paving for Piermont. All unmeasured details are inferred.

Use frontages, driveway/entry paths, known landscaping, local NAIP classes and
the free space between existing features. The result is baked, never scattered
by the player. See Reports/Yards.md for sources and accuracy.
"""
from collections import Counter, defaultdict
from dataclasses import dataclass, field
from math import ceil, cos, dist, pi, sin, sqrt, tau

import numpy as np
import shapely as sh
from shapely.geometry.polygon import orient
from shapely.ops import nearest_points


# These are visual constraints, not authoritative private lot polygons.
ARROYO = "683022168"    # 3825 Piermont
TURF = "589146196"      # 3816 Piermont
PATIO = "683022049"     # 3822 Espejo
PATH = "785699937"      # 3813 Espejo
CORNER = "754732313"    # 3833 Piermont
LIGHT_STONE = frozenset((TURF, CORNER, "203989792"))
DRY_FRONT = frozenset((ARROYO, PATH, PATIO))
GOLDEN = pi * (3 - sqrt(5))


def _rectangle(origin, side, front, lo, hi, start, end):
    return sh.Polygon([origin + a*side + b*front for a, b in
                       ((lo, start), (lo, end), (hi, end), (hi, start))])


def _pieces(shape, threshold=0.):
    return [p for p in sh.get_parts(shape) if p.geom_type == "Polygon" and p.area > threshold]


def _rounded(plot, radius):
    """Quadratic fillets on clipped contours, staying inside the planting envelope."""
    rough = plot.simplify(.085)
    if rough.interiors:
        # A hole can be a tree well, gate or footpath. Do not bridge it.
        return rough
    ring = np.asarray(rough.exterior.coords[:-1])
    d = np.roll(ring, -1, axis=0) - ring
    scale = np.minimum(.46, radius/np.maximum(np.linalg.norm(d, axis=1), .00001))
    right = d*scale[:,None]
    left = -np.roll(right, 1, axis=0)
    t = np.linspace(0, 1, 5)[None,:,None]
    smooth = sh.Polygon((ring[:,None,:]+left[:,None,:]*(1-t)**2 +
                         right[:,None,:]*t**2).reshape((-1,2)))
    if not smooth.is_valid:
        return rough
    # At re-entrant corners the arc can cut across a reserved path or another
    # planter. Clip just those overshoots, then remove very short chords.
    inside = max(_pieces(smooth.intersection(plot)), key=lambda g:g.area, default=rough)
    return inside.simplify(.026)


def _subtract(area, obstacles):
    # Clip against local features only. A 500 m strip of sidewalk should not
    # force every planter to be differenced against the entire street network.
    ids = obstacles.query(area, predicate="intersects")
    if len(ids):
        mask = sh.union_all(sh.intersection(obstacles.geometries[ids], sh.envelope(area)))
        return area.difference(mask)
    return area


@dataclass
class GardenPlan:
    paving: dict = field(default_factory=lambda: defaultdict(list))
    beds: list = field(default_factory=list)
    lawns: list = field(default_factory=list)
    trenches: list = field(default_factory=list)
    boxes: list = field(default_factory=list)

    def cut(self, parts, soil):
        """Repartition, never layer. The surface height is unchanged."""
        regions = {name: area for name, area, _ in parts}
        # Bed colours take precedence over a larger field or swath of lawn.
        groups = defaultdict(list)
        for bed, finish, *_ in self.beds:
            groups[finish].append(bed)
        for run in self.trenches:
            groups["yardEarth"].append(run.buffer(.44, quad_segs=3))
        claimed = sh.Polygon()
        overlays = {}
        fields = defaultdict(list)
        for finish, pieces in self.lawns:
            fields[finish].extend(pieces)
        if "yardSage" in fields:
            grass = sh.union_all(fields["yardSage"])
            # Fade the outside of an irrigated lawn into dry grass, keeping
            # both classes in the same cut surface as the neighbouring gravel.
            fields["yardFringe"] = [grass.buffer(.26,quad_segs=3).simplify(.05)]
        for finish, plots in [*groups.items(), *fields.items()]:
            area = sh.union_all(plots).intersection(soil).difference(claimed)
            overlays[finish] = overlays.get(finish, sh.Polygon()).union(area)
            claimed = claimed.union(area)
        for finish, area in regions.items():
            cut = area.difference(claimed)
            overlays[finish] = overlays.get(finish, sh.Polygon()).union(cut)
        return [(name, area, -.028) for name, area in overlays.items()]

    def build(self, ctx, shrubs):
        counts = Counter()
        occupied = [sh.Point(x, z).buffer(r*1.03, quad_segs=3) for x, z, r, _ in shrubs]
        occupied.extend(sh.Point(*tree["at"]).buffer(.48) for tree in ctx["canopy"])
        occupied.extend(sh.Point(*p).buffer(.48) for p, *_ in self.boxes)
        # Bushes along the street in the period observations are authored outside
        # Shrubs.json. Leave them enough room to spread over the aggregate.
        occupied.extend((sh.box(20, -10, 27, -6.2), sh.box(-17, -10.4, -7, -4.5),
                         sh.box(-6, -40, 2, -37), sh.box(1, -60, 24, -40)))
        reserve = sh.STRtree(occupied)
        for pos, sign, finish in self.boxes:
            ctx["key"] = ctx["cell"](*pos)
            _mailbox(ctx, pos, sign, finish)
        for line in self.trenches:
            _arroyo(ctx, line)
        for bed, finish, edge, side, plot, kind in self.beds:
            n = _plant(ctx, bed, finish, side, kind, reserve, counts)
            plot["plants"] += n
            if edge:
                _edge(ctx, bed, edge)
        print("Gardens planted", dict(counts), "borders", sum(bool(b[2]) for b in self.beds),
              "mailboxes", len(self.boxes))


def _mailbox(ctx, pos, sign, finish):
    """Two front gardens where a freestanding mailbox is visible from the street."""
    x, z = pos
    floor = ctx["height"](x,z) - .028
    box = ctx["prism"]
    box(x,z,.108,.108,floor-.13,1.15,"wood","base",True)
    box(x,z,.19,.5,floor+.98,.06,"wood","base")
    box(x,z,.234,.473,floor+1.04,.18,finish,"base")
    # Barrel roof and separate end plates, flag and front handle.
    arc = [(x+.117*cos(i*pi/6),floor+1.22+.117*sin(i*pi/6)) for i in range(7)]
    for (x0,y0),(x1,y1) in zip(arc,arc[1:]):
        lo,hi = z-.2365,z+.2365
        ctx["quad"]("base", finish, (x0,y0,lo),(x1,y1,lo),(x1,y1,hi),(x0,y0,hi))
        ctx["tri"]("base",finish, (x,floor+1.22,hi),(x0,y0,hi),(x1,y1,hi))
        ctx["tri"]("base",finish, (x,floor+1.22,lo),(x1,y1,lo),(x0,y0,lo))
    box(x,z+sign*.243,.086,.038,floor+1.25,.025,"metal","near")
    box(x+.124,z,.021,.024,floor+1.105,.262,"oxblood","near")
    box(x+.124,z-.036,.022,.062,floor+1.308,.059,"oxblood","near")


def _edge(ctx, bed, mat):
    """Closed, two-sided garden edging. Each successive strip shares its mitres."""
    ring = np.asarray(orient(bed).exterior.coords[:-1])
    d = np.roll(ring,-1,axis=0)-ring
    normals = np.column_stack((d[:,1], -d[:,0])) / np.maximum(1e-8,np.linalg.norm(d,axis=1)[:,None])
    bisect = normals + np.roll(normals,1,axis=0)
    thickness = .043 if mat == "brick" else .067
    shift = thickness*bisect / np.maximum(.7,np.sum(bisect*normals,axis=1)[:,None])
    prev = None
    ctx["key"] = ctx["cell"](*ring[0])
    for i in range(-1,len(ring)):
        p = ring[i]
        a,b = p-shift[i],p+shift[i]
        y = ctx["height"](*p) - .028
        top = y + (.067 if mat == "brick" else .085)
        current = [(a[0],y-.096,a[1]), (a[0],top,a[1]),
                   (b[0],top,b[1]), (b[0],y-.096,b[1])]
        if prev is not None:
            for j in range(3):
                ctx["quad"]("near", mat, prev[j],current[j],current[j+1],prev[j+1])
        prev = current


def _rock(ctx, x, z, size, angle, mat, y):
    """Partly buried cobble with shoulders, a flattened crown and a tilted rim."""
    rim,shoulder = [],[]
    crown = size*(.32+.105*sin(angle))
    for i, scale in enumerate((.97,.83,.76,.94,.87,.69)):
        a = angle + i*tau/6
        dx,dz = size*cos(a)*scale, size*sin(a)*scale
        rim.append((x+dx,y-size*.19,z+dz))
        shoulder.append((x+.73*dx,y+crown*(.58+.22*sin(a)),z+.69*dz))
    cap = (x+.08*size*cos(angle), y+crown, z+.08*size*sin(angle))
    for j in range(len(rim)):
        ctx["quad"]("near",mat,rim[j-1],shoulder[j-1],shoulder[j],rim[j])
        ctx["tri"]("near",mat,cap,shoulder[j],shoulder[j-1])


def _arroyo(ctx, line):
    """The river rock band visible across the light front yard on Piermont."""
    for i in range(ceil(line.length*5)):
        d = (i+.5)*.2
        a = np.array(line.interpolate(max(.0,d-.1)).coords[0])
        b = np.array(line.interpolate(min(line.length,d+.1)).coords[0])
        u = (b-a)/max(dist(a,b),.0001)
        for j in (-1,0,1):
            x,z = (a+b)*.5 + np.array([-u[1],u[0]])*(j*.24+.05*sin(i*1.83+j))
            ctx["key"] = ctx["cell"](x,z)
            _rock(ctx,x,z,.144+.034*cos(i*2.7+j),i+j,
                  ("stone","buff","fieldstone","fieldstone","putty")[(i+2*j)%5],ctx["height"](x,z)-.028)


def _rosette(ctx, x, z, y, radius, angle, upright):
    """Folded blades from the basal crown. Outer leaves bow down, inner leaves rise."""
    quad = ctx["quad"]
    foot = (x, y-.054, z)
    mat = "yucca" if upright else "rush"
    # Use a compact silhouette at the middle distance, with no view-facing cards.
    for group,total in (("near",14 if upright else 12), ("mid",5)):
        for j in range(total):
            t = j/total
            u = angle + j*GOLDEN
            dx,dz = cos(u),sin(u)
            length = radius*(.89-.58*t+.067*cos(u*2.7))
            w = radius*(.087 if upright else .036) * (1.85 if group=="mid" else 1)
            h = radius*(.32 + 1.16*t + .14*cos(u*3))*(1 if upright else .84)
            mid = min(.49*radius, length*.46)
            bend = y + .63*h + (.17*radius if not upright else 0)
            curl = (.05 if upright else .17)*radius*sin(u+angle)
            tip = (x+dx*length-dz*curl,y+h,z+dz*length+dx*curl)
            left = (x+dx*mid-w*dz,bend,z+dz*mid+w*dx)
            right = (x+dx*mid+w*dz,bend,z+dz*mid-w*dx)
            shade = ("rush" if upright else "yucca") if j%5==1 else mat
            quad(group,shade,foot,left,tip,right)
    if upright and radius>.43 and sin(angle*2.1)>.38:
        # A single branching inflorescence above a mature rosette. Smaller
        # plants and middle distance retain only the blade silhouette.
        top = (x+.13*radius*dx,y+radius*2.38,z+.13*radius*dz)
        ctx["cylinder"](foot,top,.015,.007,"twig","near",4)
        for i in range(6):
            u = angle+i*GOLDEN
            axis = np.array([cos(u),0,sin(u)])
            base = np.asarray(top) + (np.asarray(foot)-top)*(.012+.054*i)
            tip = base + axis*(.070+.008*i) + np.array([0,.077,0])
            ctx["cylinder"](base,tip,.009,.038,"cream" if i%3 else "rush","near",3)


def _bank_positions(area, phase):
    """Plant along the inside of a curved boundary, including the short return.

    The old perimeter sample moved *both* ways across the soil edge and could
    miss almost all of a long narrow bed. An eroded ring has space on all sides.
    Sample alternating depths, leaving room for a lower fringe between shrubs.
    """
    for inset in (.73, .49, .29):
        for piece in _pieces(area.buffer(-inset, quad_segs=2), .18):
            rim = piece.exterior
            steps = max(3, ceil(rim.length/(2.25*inset)))
            for i in range(steps):
                # A long bank can reach its budget before all points are
                # processed. Visit both ends and the middle from the start.
                f = (phase*.07 + i*GOLDEN/tau) % 1
                yield rim.interpolate(f, normalized=True).coords[0]


def _plant(ctx, bed, finish, side, kind, reserve, counts):
    """An asymmetric clump of perennials, small shrubs and local stone."""
    import foliage
    safe = bed.buffer(-.095,quad_segs=2)
    if safe.is_empty:
        return 0
    # A surveyed shrub or a tree can cover the old centre of a planting bed.
    # Place the anchor in the largest remaining pocket before adding outliers.
    planting = _subtract(safe, reserve)
    if planting.is_empty:
        return 0
    centre = np.asarray(sh.maximum_inscribed_circle(planting,tolerance=.055).coords[0])
    normal = np.asarray([-side[1],side[0]])
    phase = float(centre @ side)*.61 + float(centre @ normal)*.38
    width,length = np.ptp((np.asarray(bed.exterior.coords)-centre) @ np.stack((side,normal),axis=1),axis=0)
    limit = min(15 if kind=="bank" else 10, max(2, ceil(sqrt(bed.area)*(2.25 if kind=="bank" else 1.94))))
    bank = _bank_positions(planting, phase) if kind=="bank" else None
    placed = []
    count = 0
    sh.prepare(safe)
    for j in range(125 if bank else 46):
        a = phase + GOLDEN*j
        # Alternate a tight cluster at the crown of the bed with an outlier.
        s = 0 if j==0 else .19+.27*((j*7)%11)/10
        if bank and j:
            pos = next(bank, None)
            if pos is None:
                break
            x,z = pos
        else:
            x,z = centre+s*(cos(a)*width*side+sin(a)*length*normal)
        if not sh.contains_xy(safe,x,z):
            continue
        p = sh.Point(x,z)
        target = (.89 if kind=="bank" else .76) if count==0 else .49
        if bank and 0 < count < 5:
            target = .68
        radius = min(p.distance(planting.boundary)-.047, target+.12*sin(a))
        for px,pz,r in placed:
            radius = min(radius, dist((x,z),(px,pz))-r-.045)
        if radius < .195 or len(reserve.query(p,predicate="dwithin",distance=radius+.045)):
            continue
        ctx["key"] = ctx["cell"](x,z)
        y = ctx["height"](x,z)-.028
        placed.append((x,z,radius))
        if count and cos(a*1.37) < -.62 and kind not in ("shrub","bank"):
            _rock(ctx,x,z,radius,a,"stone" if finish=="mulch" else "fieldstone",y)
            counts["stone"]+=1
        elif (kind=="shrub" or kind=="bank" and (not count or radius>.43) or
              count==0 and sin(phase)>-.27 or radius>.42 and sin(phase+a)>.68):
            pigment = "olive" if cos(phase)>.35 else "leaf"
            h = radius*((1.73 if kind=="bank" else 1.32)+.43*cos(a))
            bud = (x,y+.34*h,z)
            # A visible root and two inclined shoots ground the foliage,
            # including the sparser second level of detail on a bank.
            for layer in ("near","mid"):
                ctx["cylinder"]((x,y-.08,z),bud,radius*.068,radius*.028,"twig",layer,4)
            # A continuous hedge shares its outline with the next plant.
            # Smaller bushes along that line only need one projecting spray.
            for direction in ((a,) if bank and radius < .59 else (a,a+2.41)):
                end = foliage.offset(bud,direction,.38*radius,.12*h)
                ctx["cylinder"]((x,y-.04,z),end,radius*.043,radius*.015,"twig","near",3)
                foliage.spray(end,radius*.49,h*.46,direction,pigment,"near",4,6)
            foliage.spray(bud,radius*.84,h*.68,a,pigment,"near",5,8)
            foliage.spray(bud,radius*.84,h*.68,a,pigment,"mid",4,2)
            counts["shrub"]+=1
            count+=1
        else:
            yucca = kind=="dry" and (not count or sin(phase+a)>.4)
            _rosette(ctx,x,z,y,radius,a,yucca)
            counts["yucca" if yucca else "grass"]+=1
            count+=1
        if len(placed)>=limit:
            break
    return count


def _patio(ctx, house, footprint, front, blocked, wet):
    """Fit one small open patio to a rear elevation, outside the footings."""
    if "patio" in house:
        return
    direct = house["id"] in (PATIO, TURF)
    if not direct and (house["profile"] != "Ranch" or footprint.area < 140):
        return
    candidates = []
    ring = orient(footprint).exterior.coords
    for a, b in zip(ring, ring[1:]):
        length = dist(a, b)
        if length < 3.65:
            continue
        side = np.subtract(b, a) / length
        normal = np.array([side[1], -side[0]])
        if front @ normal > -.78:
            continue
        for frac in (.5, .28, .72):
            origin = a + frac*length*side
            w = min(3.1 if direct else 2.45, length*min(frac,1-frac)-.22)
            if w < 1.4:
                continue
            depth = min(3.8, w*1.52)
            slab = _rectangle(origin, side, normal, -w, w, .025, depth)
            if len(blocked.query(slab, predicate="intersects")):
                continue
            if max(ctx["height"](*p) for p in slab.exterior.coords) - min(
                    ctx["height"](*p) for p in slab.exterior.coords) > .3:
                continue
            # A bright return alone can be bare gravel. Only infer additional
            # hardscape at coherent, bright, level, non-vegetated rear bays.
            power = np.median([ctx["reflectance"](origin + side*x + normal*d)
                               for x in (-w*.6, 0, w*.6) for d in (1., depth*.8)])
            if not direct and (power < 132 or wet.intersection(slab).area > slab.area*.2):
                continue
            candidates.append((power + slab.area, slab))
    if candidates:
        return max(candidates, key=lambda a: a[0])[1]


def _pave(ctx, plan, wet):
    existing = [*ctx["drives"], ctx["walk"].buffer(.35), ctx["home"].buffer(.9),
                sh.box(1, -60, 24, -40), *_pieces(ctx["_fence_area"].buffer(.36)),
                *_pieces(ctx["footprints"])]
    existing.extend(sh.Point(*t["at"]).buffer(.5) for t in ctx["canopy"])
    obstacles = sh.STRtree(existing)
    added = []
    for house, building in zip(ctx["index"], ctx["buildings"], strict=True):
        if "entry" not in house or building["use"] == "business":
            continue
        ref = house["id"]
        front = np.array(house["facing"])
        poly = sh.Polygon(building["outline"])
        if ref == PATH:
            # One plain walkway seen perpendicular to Espejo. Start just under
            # the existing stoop. The street end finishes at the sidewalk.
            pos = np.array(house["entry"])
            target = nearest_points(sh.Point(pos), ctx["walk"])[1]
            link = sh.LineString([pos + .52*front, target]).buffer(.48, cap_style="flat")
            if not any(mask.intersects(link) for mask in
                       (ctx["footprints"], ctx["_fence_area"], ctx["home"])):
                ctx["drives"].append(link)
                house["garden"]["walk"] = "concrete"
        slab = _patio(ctx, house, poly, front, obstacles, wet)
        if slab is None or any(other.distance(slab) < .7 for other in added):
            continue
        finish = "saltillo" if house["finish"] in ("cream","buff","stucco") else "fieldstone"
        ctx["drives"].append(slab)
        plan.paving[finish].append(slab)
        house["garden"]["patio"] = finish
        added.append(slab)

    # Mailboxes are on the garden side of the walk, away from the turn radius
    # and from the existing vehicle/door route. Verify clearance after paving.
    drives = sh.union_all(ctx["drives"])
    for x, z, finish in ((73.24, 51.47, "bronze"), (-9.16, -30.62, "cream")):
        p = sh.Point(x,z)
        if min(shape.distance(p) for shape in
               (drives, ctx["walk"], ctx["footprints"], ctx["_fence_area"])) > .39:
            plan.boxes.append(((x,z), 1, finish))
    print("Garden paving", len(added), "patios", round(sum(p.area for p in added), 2), "m2")

def _island(area, side, normal, width, depth, curvature):
    """Round or crescent-shaped beds follow the available planting pocket."""
    centre = np.asarray(sh.maximum_inscribed_circle(area, tolerance=.23).coords[0])
    t = np.linspace(0, tau, 32, endpoint=False)
    edge = width*np.cos(t)*(1+.12*np.sin(2*t))
    crown = depth*(np.sin(t)*(1 + .26*np.cos(t)) + curvature*np.cos(2*t))
    bulb = sh.Polygon(centre + edge[:,None]*side + crown[:,None]*normal)
    pieces = _pieces(bulb.intersection(area), 1.8)
    if pieces:
        return max(pieces, key=lambda a:a.area)


def _plot(ctx, plan, house, footprint, front, rear, obstacles, wet, settled):
    """Separate the two planting areas with the actual façade, never a road."""
    direction = front*(-1 if rear else 1)
    side = np.array([direction[1], -direction[0]])
    centre = np.asarray(house["at"])
    outline = np.asarray(footprint.exterior.coords) - centre
    along = outline @ side
    cross = outline @ direction
    lo, hi = max(-12,along.min()), min(12,along.max())
    if hi-lo < 2:
        return
    # Inset behind the widest projecting bay to catch the entry return.
    start = max(cross.max() - 3.9, cross.max()*.53)
    end = cross.max() + (7.5 if rear else 10.)
    if rear and "_enclosures" in ctx:
        # A fixed seven-metre bed never reached the wall of a deep back yard.
        # Probe perpendicular to the rear elevation and stop at the divider.
        # Ignore isolated side returns and unsupported open land at map edges.
        hits = []
        tree = ctx["_yard_clearance"]
        for u in np.linspace(lo+.6, hi-.6, 5):
            p = centre + u*side + (cross.max()+.04)*direction
            ray = sh.LineString([p, p + 18*direction])
            ids = tree.query(ray, predicate="intersects")
            if len(ids):
                spans = sh.intersection(tree.geometries[ids], ray)
                hits.append(min(sh.distance(sh.Point(p), spans)))
        if len(hits) >= 3:
            end = max(end, cross.max()+float(np.median(hits)))
    band = _rectangle(centre, side, direction, lo, hi, start, end)
    free = _subtract(band, obstacles)
    if not free.is_empty:
        neighbours = [g for g in settled if g.intersects(free)]
        if neighbours:
            free = free.difference(sh.union_all(neighbours))
    # An opening filter removes isolated pockets, narrow slits beside drives and
    # complex outlines near clipped roofs. It never dilates beyond the envelope.
    free = free.buffer(-.63, quad_segs=2).buffer(.60, quad_segs=2)
    spaces = sorted(_pieces(free,4.2), key=lambda a:-a.area)
    if rear and end > cross.max()+7.5:
        spaces = [g for g in spaces if g.distance(footprint) < 7.5]
    if not spaces:
        return
    plot = house["garden"]
    ref = house["id"]
    key = "rear" if rear else "front"
    gardens = []
    limit = 2 if rear else 3
    for area in spaces[:2]:
        if gardens and area.area < 11.:
            continue
        shape = area.simplify(.11)
        wet_area = wet.intersection(shape).area
        green = wet_area > max(4.,.23*shape.area)
        if not rear and ref in LIGHT_STONE|DRY_FRONT:
            green = False
        if rear and ref == TURF:
            green = True
        patch = None
        if green:
            # Broaden coherent vegetation signatures to a lawn with a rounded
            # gravel margin. Leave individual shrub shadows alone.
            patch = "yardSage"
        elif not rear:
            if ref in LIGHT_STONE:
                patch = "yardLight"
            elif ref in DRY_FRONT:
                patch = "yardOchre"
        if patch:
            lawn = area.buffer(-.91,quad_segs=3).buffer(.66,quad_segs=3)
            patches = [_rounded(p,.85) for p in _pieces(lawn,5.)]
            if patches:
                plan.lawns.append((patch, patches))
                plot[key+"Surface"] = patch

        # A low transverse bed, fitted to the measured width. Additional pockets
        # on larger lots follow the wall or path instead of repeating a centre.
        local = np.asarray(area.exterior.coords) - centre
        stride = local @ side
        outward = local @ direction
        wide = stride.max()-stride.min()
        depth = outward.max()-outward.min()
        xlong = wide > depth*.82
        x, y = (side, direction) if xlong else (direction,side)
        power = ctx["reflectance"](shape.representative_point().coords[0])
        if ref == ARROYO and not rear and wide > 5:
            channel = np.array([[24.6,-33.5],[26.5,-33.2],[27.7,-33.4],[29.2,-34.0],
                                [30.5,-34.2],[33.4,-33.8],[34.3,-34.25],[35.8,-34.5]])
            runs = [r for r in sh.get_parts(sh.LineString(channel).intersection(area.buffer(-.54)))
                    if r.geom_type == "LineString" and r.length > 2.4]
            if runs:
                plan.trenches.extend(runs)
                plot["wash"] = round(sum(r.length for r in runs),2)
                area = area.difference(sh.union_all(runs).buffer(.59))
        # A long, irregular planting band takes the bare end of a rear garden.
        # Use the actual wall, not a row through the middle of the lot. The
        # remaining space can still host an open lawn or a small gravel bed.
        if rear and area.area > 38 and len(gardens)<limit:
            ribbon = ctx["_fence_area"].intersection(area.envelope.buffer(3.2))
            if not ribbon.is_empty:
                border = ribbon.buffer(2.36+.44*cos(power*.09),quad_segs=3).intersection(area)
                bank = border.buffer(-.72,quad_segs=3).buffer(.61,quad_segs=3)
                candidates = [b for b in _pieces(bank,8.) if not b.interiors]
                if candidates:
                    bed = _rounded(max(candidates,key=lambda b:b.area),.93)
                    tone = "mulch" if green else "yardEarth" if power>126 else "yardOchre"
                    plan.beds.append((bed, tone, None, side, plot, "bank"))
                    gardens.append(bed)
                    area = area.difference(bed.buffer(1.16,quad_segs=3))
        stretches = _pieces(area,3.)
        while stretches and len(gardens) < limit:
            space = max(stretches, key=lambda a:a.area)
            size = sqrt(space.area)
            broad = min(max(1.38, size*.39), 4.4)
            deep = min(max(.76, size*.195), 1.95)
            curve = .36*sin(power*.052 + depth*.18)
            # Pale aggregate and lawn take contrasting edges. Sandy yards
            # retain the observed colour outside the actual planting pockets.
            if not gardens and wet_area < 4 and power > 121:
                bed = space.buffer(-.64, quad_segs=2).buffer(.35, quad_segs=2)
                bed = bed.intersection(_rectangle(centre, side, direction,
                    stride.min(), stride.max(), outward.min(), outward.min()+min(depth*.58,2.4)))
                bed = max(_pieces(bed,2.6),key=lambda p:p.area,default=None)
            else:
                bed = None
            if bed is None:
                bed = _island(space, x, y, broad, deep, curve)
            if bed is None:
                break
            parts = _pieces(bed.buffer(-.32,quad_segs=3).buffer(.27,quad_segs=3),1.85)
            if not parts:
                break
            bed = _rounded(max(parts,key=lambda p:p.area), .56)
            if bed.area <= 1.8:
                break
            tone = "mulch" if green or power < 95 else "yardRose" if power < 143 else "yardEarth"
            edge = None
            if ref == TURF and not rear:
                tone, edge = "yardLight", "brick"
            elif not rear and ref == CORNER:
                tone = "yardLight"
            elif green or power > 142:
                edge = "fieldstone" if house["finish"] in ("stucco","buff","masonry") else "sand"
            elif not rear and power > 113:
                edge = "brick"
            kind = "shrub" if not rear and ref in (PATH,CORNER) else "grass" if green else "dry"
            # Avoid successive rings of identical edging on the same property.
            if gardens and (green or rear):
                edge = None
            plan.beds.append((bed, tone, edge, x, plot, kind))
            gardens.append(bed)
            if space.area < 33 or area.area < 47:
                break
            # A second offset island only where there is room on the other
            # side of the lawn or drive. Keep a legible swath between them.
            area = area.difference(bed.buffer(1.42, quad_segs=2))
            stretches = _pieces(area,12.)
            x, y = y, -x
        if len(gardens) >= limit:
            break
    if gardens:
        plot[key] = len(gardens)
        settled.append(free.buffer(.15, quad_segs=2))


def plan(ctx):
    """Fit to the actual index after driveways and fence clearance are known."""
    result = GardenPlan()
    raw = ctx["read"](ctx["out"]/"YardSurvey.json")["surfaces"]["yardSage"]
    wet = sh.MultiPolygon([sh.Polygon(edge, holes) for edge, *holes in raw])
    for h in ctx["index"]:
        if "entry" in h:
            h["garden"] = {"status":"Inferred", "plants":0}
    _pave(ctx, result, wet)
    obstacles = sh.STRtree([
        ctx["walk"].buffer(.23), ctx["home"].buffer(.75), sh.box(1, -60, 24, -40),
        *_pieces(ctx["_fence_area"].buffer(.28, quad_segs=2)),
        *_pieces(ctx["footprints"].buffer(.34, quad_segs=2)),
        *(p.buffer(.19,quad_segs=2) for p in ctx["drives"]),
        *(sh.Point(*p).buffer(.57,quad_segs=2) for p,*_ in result.boxes),
        sh.Point(18.45,-31.2).buffer(.4), sh.Point(226.3,207.95).buffer(.4),
    ])
    settled = []
    for house, building in zip(ctx["index"], ctx["buildings"], strict=True):
        if "garden" not in house:
            continue
        if building["area"] > 65 and building["use"] != "business":
            front = np.array(house["facing"],float)
            front /= np.linalg.norm(front)
            footprint = sh.Polygon(building["outline"])
            for rear in (False,True):
                _plot(ctx, result, house, footprint, front, rear, obstacles, wet, settled)
        if len(house["garden"]) <= 2:
            house.pop("garden")
    print("Garden pockets",len(result.beds),"yards",
          sum("garden" in h for h in ctx["index"]), "rock channels",len(result.trenches))
    return result
