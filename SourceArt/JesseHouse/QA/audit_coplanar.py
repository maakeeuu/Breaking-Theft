"""Read-only combined FBX coplanar surface candidate audit.

Run inside Blender: blender -b -t 2 -P audit_coplanar.py -- --out report.json <fbx...>
Reports geometrically overlapping, similarly facing triangles on nearly the same
plane, NOT just equal bounds or touching edges. Intended abutting/interior faces,
foliage and concealed structural surfaces require human triage; this is not an
assertion that every candidate is a visible z-fight. Never saves or edits art.
"""
import argparse
import collections
import json
import math
import pathlib
import sys
import time
import bpy

EPS = 0.0008  # metres, inspect actual source coordinates, not far-city world floats
NORMAL_BIN = 2000
PLANE_BIN = EPS
CELL = 0.65
MIN_AREA = 0.00004
MIN_OVERLAP = 0.00002


def area(poly):
    if len(poly) < 3:
        return 0.0
    return abs(sum(poly[i][0] * poly[(i+1) % len(poly)][1] - poly[i][1] * poly[(i+1) % len(poly)][0] for i in range(len(poly)))) * .5


def intersection(a, b):
    """Sutherland-Hodgman (convex triangle clip); boundary-only contacts yield 0."""
    sign = ((b[1][0]-b[0][0])*(b[2][1]-b[0][1])-(b[1][1]-b[0][1])*(b[2][0]-b[0][0]))
    if abs(sign) < 1e-14:
        return 0.0
    sign = 1 if sign > 0 else -1
    p = list(a)
    for i, u in enumerate(b):
        v = b[(i+1) % 3]
        dx, dy = v[0]-u[0], v[1]-u[1]
        def dist(w):
            return sign*(dx*(w[1]-u[1])-dy*(w[0]-u[0]))
        if not p:
            return 0.0
        out = []
        for j, x in enumerate(p):
            y = p[(j+1) % len(p)]; ax, ay = dist(x), dist(y)
            ix, iy = ax >= -1e-11, ay >= -1e-11
            if ix:
                out.append(x)
            if ix != iy and abs(ax-ay) > 1e-16:
                t = ax/(ax-ay)
                out.append((x[0]+(y[0]-x[0])*t, x[1]+(y[1]-x[1])*t))
        p = out
    return area(p)


def excluded(o):
    n = o.name.upper()
    return (o.type != 'MESH' or n.startswith(('COL_', 'MCOL_', 'SHOT_', 'QA_', 'HINGE_', 'SWING_', 'MARKER_', 'LIGHT_'))
            or '_LOD1' in n or '_LOD2' in n or '_LOD3' in n or n.startswith('STUDIO_'))


def bbox(tri):
    return min(p[0] for p in tri), min(p[1] for p in tri), max(p[0] for p in tri), max(p[1] for p in tri)


def cells(bb):
    lx, ly, hx, hy = bb
    for x in range(math.floor(lx/CELL), math.floor(hx/CELL)+1):
        for y in range(math.floor(ly/CELL), math.floor(hy/CELL)+1):
            yield x, y


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--out', required=True)
    parser.add_argument('fbx', nargs='+')
    a = parser.parse_args(sys.argv[sys.argv.index('--')+1:])
    start = time.monotonic()
    bpy.ops.wm.read_factory_settings(use_empty=True)
    source = {}
    for file in a.fbx:
        old = set(bpy.data.objects)
        importer = bpy.ops.wm.fbx_import if hasattr(bpy.ops.wm, 'fbx_import') else bpy.ops.import_scene.fbx
        result = importer(filepath=str(pathlib.Path(file).resolve()))
        if 'FINISHED' not in result:
            raise RuntimeError(f'FBX import failed: {file}: {result}')
        for o in set(bpy.data.objects)-old:
            source[o.name] = pathlib.Path(file).name
    buckets = collections.defaultdict(list)
    total = degenerate = nonfinite = tiny = 0
    mesh_count = 0
    for o in bpy.data.objects:
        if excluded(o):
            continue
        mesh_count += 1
        m = o.data
        m.calc_loop_triangles()
        verts = [o.matrix_world @ q.co for q in m.vertices]
        for face in m.loop_triangles:
            total += 1
            v = tuple(verts[i] for i in face.vertices)
            if not all(math.isfinite(x) for p in v for x in p):
                nonfinite += 1; continue
            cross = (v[1]-v[0]).cross(v[2]-v[0]); narea = cross.length*.5
            if narea < 1e-10:
                degenerate += 1; continue
            if narea < MIN_AREA:
                tiny += 1; continue
            n = cross.normalized()
            axis = max(range(3), key=lambda k: abs(n[k]))
            ij = tuple(k for k in range(3) if k != axis)
            tri = tuple((float(p[ij[0]]), float(p[ij[1]])) for p in v)
            bb = bbox(tri)
            material = m.materials[face.material_index].name if face.material_index < len(m.materials) and m.materials[face.material_index] else '<none>'
            d = float(n.dot(v[0]))
            key = tuple(round(float(c)*NORMAL_BIN) for c in n)
            record = (source.get(o.name, '<unknown>'),o.name,material,narea,tuple(n),d,axis,tri,bb,tuple(sum(vk[k] for vk in v)/3 for k in range(3)))
            buckets[key].append(record)
    counts = collections.Counter(); same = different = comparisons = 0; top = []; topsame = []
    for records in buckets.values():
        if len(records) < 2:
            continue
        # All triangles in a directional normal group have the same dominant
        # projection axis except rare equal-component ties; retain axis in key.
        grid = collections.defaultdict(list)
        for i, r in enumerate(records):
            rs, ro, rm, ra, rn, rd, rx, rt, rb, rc = r
            plane = math.floor(rd/PLANE_BIN)
            hit = set()
            rcells = tuple(cells(rb))
            for x, y in rcells:
                for shift in (-1, 0, 1):
                    hit.update(grid.get((rx,plane+shift,x,y), ()))
            for j in hit:
                ss, so, sm, sa, sn, sd, sx, st, sb, sc = records[j]
                # Near-plane offsets and parallel normals, never crossing oblique triangles.
                if abs(rd-sd) > EPS or sum(rn[k]*sn[k] for k in range(3)) < .9999995:
                    continue
                if min(rb[2],sb[2])-max(rb[0],sb[0]) < 1e-6 or min(rb[3],sb[3])-max(rb[1],sb[1]) < 1e-6:
                    continue
                comparisons += 1
                overlap = intersection(rt,st)/max(abs(rn[rx]),.001)
                if overlap < MIN_OVERLAP:
                    continue
                # Important: retain same-material candidate count as well; material
                # equality doesn't prove identical UV or appearance. Interiors vs
                # visible pairs are triaged from native previews and final player.
                desc = 'same_material' if rm == sm else 'different_material'
                same += int(rm == sm); different += int(rm != sm)
                key = tuple(sorted((f'{rs}/{ro}:{rm}', f'{ss}/{so}:{sm}')))
                counts[(desc,key)] += 1
                row = dict(kind=desc, a=dict(source=rs,object=ro,material=rm,centroid=rc), b=dict(source=ss,object=so,material=sm,centroid=sc),
                           overlap_m2=round(overlap,7), separation_m=round(abs(rd-sd),7),normal=rn)
                # Retain greatest overlapping surface candidates, plus the groups below.
                if desc == 'same_material':
                    topsame.append(row)
                    if len(topsame) >= 300:
                        topsame = sorted(topsame,key=lambda z:z['overlap_m2'],reverse=True)[:120]
                else:
                    top.append(row)
                if len(top) >= 500:
                    top = sorted(top,key=lambda z:(z['kind']=='different_material',z['overlap_m2']),reverse=True)[:200]
            for x,y in rcells:
                grid[(rx,plane,x,y)].append(i)
    report = dict(inputs=[str(pathlib.Path(f).resolve()) for f in a.fbx], meshes=mesh_count, triangles=total,
                  degenerate=degenerate, nonfinite=nonfinite, tiny_ignored=tiny, plane_tolerance_m=EPS,
                  min_triangle_m2=MIN_AREA,min_overlap_m2=MIN_OVERLAP, candidate_comparisons=comparisons,
                  candidate_pairs_same_material=same,candidate_pairs_different_material=different,
                  overlap_groups=[dict(kind=k[0], pair=k[1], count=v) for k,v in counts.most_common(100)],
                  largest_candidates=sorted(top,key=lambda z:(z['kind']=='different_material',z['overlap_m2']),reverse=True)[:120],
                  largest_same_material=sorted(topsame,key=lambda z:z['overlap_m2'],reverse=True)[:120],
                  elapsed_seconds=round(time.monotonic()-start,2),
                  limitation='Candidates are geometric same-facing near-plane overlap, not visibility. Concealed abutting pieces, intended contact, UV-only and sub-threshold decorations need visual/source triage. Very near angle-bin boundaries may not be compared.')
    path = pathlib.Path(a.out)
    path.parent.mkdir(parents=True,exist_ok=True)
    path.write_text(json.dumps(report,indent=2),encoding='utf-8')
    print('JESSE NATIVE OVERLAP AUDIT', json.dumps({k:v for k,v in report.items() if k not in ('largest_candidates','largest_same_material','overlap_groups','inputs')}))


if __name__ == '__main__':
    main()