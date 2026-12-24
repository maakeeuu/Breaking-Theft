"""Read-only targeted Blender audit of imported Saul office FBX files.
blender -b -t 2 -P SourceArt/SaulOffice/QA/audit_fbx.py -- --out D:/qa/audit.json /paths/to/exports.fbx
Does not open Unity, write to the source assets, save a scene or render preview art.
"""
import argparse
import hashlib
import json
import math
import sys
from pathlib import Path

import bpy
from mathutils import Vector

def extent(points):
    if not points:
        return None
    return [[round(fn(p[i] for p in points), 4) for i in range(3)] for fn in (min, max)]

def is_collision(name):
    upper = name.upper()
    return upper.startswith(('COL_', 'UCX_', 'BOX_', 'COLLIDER_')) or 'COLLISION' in upper

def imported_fbx(path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    # Use Blender's maintained FBX importer where available.
    if hasattr(bpy.ops.wm, 'fbx_import'):
        op = bpy.ops.wm.fbx_import
    else:
        op = bpy.ops.import_scene.fbx
    result = op(filepath=str(path))
    if 'FINISHED' not in result:
        raise RuntimeError(f'{path.name}: FBX import did not finish: {result}')
    meshes = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    if not meshes:
        raise ValueError(f'{path.name}: no imported mesh')
    rows = []
    all_bound_pts = []
    for o in sorted(meshes, key=lambda a: a.name):
        mesh = o.data
        mesh.calc_loop_triangles()
        points = [o.matrix_world @ Vector(p) for p in o.bound_box]
        bad_verts = sum(not all(map(math.isfinite, v.co)) for v in mesh.vertices)
        zero_faces = sum(p.area < 1e-12 for p in mesh.polygons)
        bad_normals = sum(not all(map(math.isfinite, p.normal)) for p in mesh.polygons)
        uv_active = mesh.uv_layers.active
        # foreach_get keeps the loop small even for the full merged environment.
        bad_uv = 0
        if uv_active:
            from array import array
            coord = array('f', [0]) * (len(uv_active.uv) * 2)
            uv_active.uv.foreach_get('vector', coord)
            bad_uv = sum(not math.isfinite(x) for x in coord)
        coll = is_collision(o.name)
        if not coll:
            all_bound_pts.extend(points)
        rows.append(dict(name=o.name, collision_by_name=coll, bounds=extent(points),
                         tris=len(mesh.loop_triangles), vertices=len(mesh.vertices),
                         surfaces=[s.name if s else None for s in mesh.materials],
                         uv_layers=[u.name for u in mesh.uv_layers],
                         nonfinite_vertices=bad_verts, nonfinite_uv_components=bad_uv,
                         nonfinite_polygon_normals=bad_normals, zero_area_faces=zero_faces))
    visual = [o for o in rows if not o['collision_by_name']]
    summary = dict(filename=path.name, bytes=path.stat().st_size,
                   sha256=hashlib.sha256(path.read_bytes()).hexdigest(),
                   visible_meshes_by_name=len(visual), collider_meshes_by_name=len(rows)-len(visual),
                   tris_imported_total=sum(o['tris'] for o in rows),
                   tris_in_visual_meshes=sum(o['tris'] for o in visual),
                   visible_bounds_blender_m=extent(all_bound_pts),
                   visual_without_uv=[o['name'] for o in visual if not o['uv_layers']],
                   visual_zero_area_faces=sum(o['zero_area_faces'] for o in visual),
                   nonfinite_vertices=sum(o['nonfinite_vertices'] for o in rows),
                   nonfinite_uv_components=sum(o['nonfinite_uv_components'] for o in rows),
                   nonfinite_polygon_normals=sum(o['nonfinite_polygon_normals'] for o in rows),
                   material_names=sorted({m for o in visual for m in o['surfaces'] if m}))
    return dict(summary=summary, meshes=rows)

def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--out', type=Path, required=True)
    parser.add_argument('paths', type=Path, nargs='+')
    args = parser.parse_args(sys.argv[sys.argv.index('--')+1:])
    if args.out.suffix.lower() != '.json':
        raise ValueError('Output must be an audit JSON, not an asset.')
    results=[]
    for p in args.paths:
        if p.suffix.lower() != '.fbx':
            raise ValueError(f'Expected an FBX: {p}')
        results.append(imported_fbx(p.resolve(strict=True)))
    args.out.parent.mkdir(parents=True, exist_ok=True)
    output = dict(blender=bpy.app.version_string, units='metres; native import axis to Blender Z-up',
                  limits='Statistics of exported geometry. Numerical normals are not a winding check. Does not verify HDRP appearance, LOD draw calls, actual colliders or gameplay.',
                  assets=results)
    args.out.write_text(json.dumps(output,indent=2,ensure_ascii=False)+'\n', encoding='utf-8')
    for item in results:
        s=item['summary']
        print('SAUL_QA_FBX',s['filename'],s['visible_meshes_by_name'],'visual meshes;',
              s['tris_in_visual_meshes'],'visual tris;',len(s['visual_without_uv']),'without UV;',
              s['visible_bounds_blender_m'])
    if any(res['summary'][key] for res in results for key in
           ('nonfinite_vertices','nonfinite_uv_components','nonfinite_polygon_normals')):
        raise RuntimeError('Nonfinite mesh data; see JSON.')

if __name__ == '__main__':
    main()
