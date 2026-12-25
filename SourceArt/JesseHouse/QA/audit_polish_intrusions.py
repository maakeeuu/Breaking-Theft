"""Read-only targeted Jesse house source audit for the owner's polish.

Run inside Blender: blender -b -t 2 -P audit_polish_intrusions.py -- --out audit.json <Architecture.fbx> [Environment.fbx]
Examines exterior roof/eave/fascia/tiles and tree geometry in conservative
*interior* occupied volumes. Detects sampled penetration and exact triangle
plane crossings through upper flooring (not just nearly coplanar overlaps).
Intentional interior beams are excluded; geometry ownership and visible
classification remain subject to actual Unity screenshots. No art writes.
"""
import argparse, collections, hashlib, json, math, pathlib, sys
import bpy
from mathutils import Vector

# Blender authoring X,Y horizontal / Z elevation. Insets are intentionally
# inside the finish walls so porch/roof eaves and legitimate envelope joints
# are not flagged just because they touch exterior wall thickness.
UPPER = [
    ('UpperMaster',-9.08,.54,4.79,10.56,3.77,6.27),
    ('UpperEastRear',2.62,6.46,4.79,10.56,3.77,6.27),
    ('UpperTower',2.47,6.46,-3.18,4.23,3.77,6.27),
    ('UpperEastWing',6.98,9.05,.39,4.16,3.77,6.27),
    ('UpperBay',9.44,9.76,1.20,3.22,3.77,6.27),
    ('UpperLanding',1.25,2.37,8.0,10.51,3.77,6.27),
]
MAIN = [
    ('MainLiving',-5.77,.25,.30,4.30,.35,3.17),
    ('MainFamily',-6.57,.84,4.78,10.53,.81,3.25),
    ('MainCentral',2.48,3.48,1.72,10.50,.81,3.25),
    ('MainDining',2.43,6.44,-3.16,1.46,.81,3.25),
    ('MainKitchen',3.76,8.97,1.87,6.22,.81,3.25),
    ('MainNook',6.95,8.97,.34,1.48,.81,3.25),
    ('MainBathLaundry',3.76,6.44,6.57,10.53,.81,3.25),
]
FLOOR = 3.80

def inside(v, room, eps=0.0, two=False):
    _,x0,x1,y0,y1,z0,z1=room
    return x0-eps <= v.x <= x1+eps and y0-eps <= v.y <= y1+eps and (two or z0-eps <= v.z <= z1+eps)

def sample_triangle(a,b,c):
    yield a
    yield b
    yield c
    yield (a+b)*.5
    yield (b+c)*.5
    yield (c+a)*.5
    yield (a+b+c)/3

def plane_points(a,b,c,z):
    for p,q in ((a,b),(b,c),(c,a)):
        if abs(p.z-z)<1e-6: yield p
        d=q.z-p.z
        if abs(d)>1e-10:
            t=(z-p.z)/d
            if 0<t<1: yield p+(q-p)*t

def main():
    parser=argparse.ArgumentParser()
    parser.add_argument('--out',required=True)
    parser.add_argument('fbx',nargs='+')
    args=parser.parse_args(sys.argv[sys.argv.index('--')+1:])
    bpy.ops.wm.read_factory_settings(use_empty=True)
    paths=[pathlib.Path(x).resolve() for x in args.fbx]
    source={}
    for path in paths:
        before=set(bpy.data.objects)
        importer=bpy.ops.wm.fbx_import if hasattr(bpy.ops.wm,'fbx_import') else bpy.ops.import_scene.fbx
        result=importer(filepath=str(path))
        if 'FINISHED' not in result: raise RuntimeError(f'Native import failed {path}')
        for ob in set(bpy.data.objects)-before: source[ob.name]=path.name
    grouped=collections.defaultdict(lambda:dict(sample_hits=0,floor_crossing_faces=0,examples=[]))
    mesh_stats=[]; floor_stats=[]; all_meshes=degenerate=nonfinite=missing_uv=0
    for ob in bpy.data.objects:
        if ob.type!='MESH':continue
        n=ob.name.upper()
        if n.startswith(('COL_','MCOL_','SHOT_','QA_','HINGE_','SWING_','MARKER_','LIGHT_')):continue
        mesh=ob.data
        all_meshes+=1
        if not mesh.uv_layers:missing_uv+=1
        verts=[ob.matrix_world@v.co for v in mesh.vertices]
        nonfinite+=sum(not all(math.isfinite(x) for x in v) for v in verts)
        mesh.calc_loop_triangles()
        exterior=('ROOFTILE_' in n or 'ROOF_STRUCTURE' in n or 'TILE_RIDGE_CAP' in n
                  or 'EAVE_FASCIA' in n or 'EAVE_RAFTER' in n or 'ROOF_UNDERSIDE' in n
                  or 'ROOF_CLOS' in n or 'GABLE_VERGE' in n or 'REARTREE' in n or 'REAR_TREE' in n)
        # Actual winding on topmost floor/finish planes, not polygon metadata.
        # A downward-facing one-sided floor finish can reveal the substrate or
        # lead to competing visible surface streaks in Unity. Thick slab bottom
        # faces deliberately are not part of this test.
        if (n.startswith('FINISH_') or n.startswith('FLOOR_')) and verts:
            top=max(v.z for v in verts)
            up=down=neutral=0;area_up=area_down=0.0
            for tri in mesh.loop_triangles:
                p,q,r=(verts[k] for k in tri.vertices)
                if max(abs(x.z-top) for x in (p,q,r))>.001:continue
                cross=(q-p).cross(r-p);area=cross.length*.5
                if area<1e-10:continue
                nz=cross.normalized().z
                if nz>.90:up+=1;area_up+=area
                elif nz<-.90:down+=1;area_down+=area
                else:neutral+=1
            floor_stats.append(dict(source=source.get(ob.name),object=ob.name,top=round(top,4),
                                    top_up_triangles=up,top_down_triangles=down,top_other=neutral,
                                    area_up_m2=round(area_up,5),area_down_m2=round(area_down,5)))
        edge_use=collections.Counter()
        if exterior:
            for poly in mesh.polygons:
                for edge in poly.edge_keys:edge_use[edge]+=1
            mesh_stats.append(dict(source=source.get(ob.name),object=ob.name,triangles=len(mesh.loop_triangles),
                                   boundary_edges=sum(x==1 for x in edge_use.values()),
                                   nonmanifold_edges=sum(x>2 for x in edge_use.values())))
        for t in mesh.loop_triangles:
            a,b,c=(verts[i] for i in t.vertices)
            if (b-a).cross(c-a).length*.5<1e-10:degenerate+=1
            if not exterior:continue
            local_hits=set()
            samples=list(sample_triangle(a,b,c))
            for room in UPPER+MAIN:
                hit=[s for s in samples if inside(s,room)]
                if hit:
                    g=grouped[(ob.name,room[0])]
                    g['sample_hits']+=len(hit)
                    if len(g['examples'])<8:g['examples'].append([round(x,4) for x in hit[0]])
                    local_hits.add(room[0])
            if min(a.z,b.z,c.z)<=FLOOR+.001 and max(a.z,b.z,c.z)>=FLOOR-.001:
                intersections=list(plane_points(a,b,c,FLOOR))
                for room in UPPER:
                    good=[v for v in intersections if inside(v,room,two=True)]
                    if good:
                        g=grouped[(ob.name,room[0])]
                        g['floor_crossing_faces']+=1
                        if len(g['examples'])<8:g['examples'].append([round(x,4) for x in good[0]])
    result=dict(files=[dict(path=str(p),sha256=hashlib.sha256(p.read_bytes()).hexdigest()) for p in paths],
                total_visual_meshes=all_meshes,degenerate_triangles=degenerate,nonfinite_vertices=nonfinite,
                meshes_without_uv=missing_uv,exterior_mesh_stats=mesh_stats,floor_top_winding=floor_stats,
                interior_penetration_candidate_groups=[dict(object=k[0],room=k[1],**v) for k,v in sorted(grouped.items())],
                limitation='Conservative inset box samples and triangle intersection with the actual upper floor plane. Does not prove every point on potentially irregular roof surface is free of penetration, and flags are not visual proof. Boundary edges in intentionally lapped cosmetic roof pieces may be okay if a complete opaque substrate/fascia exists; inspect below in actual game. Existing geometry only, no modifications.')
    path=pathlib.Path(args.out)
    path.parent.mkdir(parents=True,exist_ok=True)
    path.write_text(json.dumps(result,indent=2),encoding='utf-8')
    print('JESSE POLISH NATIVE',json.dumps({k:v for k,v in result.items() if k not in ('files','exterior_mesh_stats','floor_top_winding','interior_penetration_candidate_groups')}))
    print('FLOOR TOP WINDING',len(floor_stats),'groups;',
          sum(x['top_down_triangles'] for x in floor_stats),'downward top triangles,',
          sum(x['area_down_m2'] for x in floor_stats),'m2 downward top area')
    for f in floor_stats:
        if f['top_down_triangles']:print('FLOOR TOP DOWNWARD',f)
    for k,v in sorted(grouped.items(),key=lambda x:-x[1]['sample_hits'])[:25]:
        print('PENETRATION CANDIDATE',k,'samples',v['sample_hits'],'upper-floor crossings',v['floor_crossing_faces'],'examples',v['examples'][:2])

if __name__=='__main__':main()
