"""Native FBX audit for the S3 landscape pass; no game/editor launch.
Report compares against the previous verified Environment.fbx if supplied.
Run Blender background: --python audit_screen_accuracy.py -- <baseline FBX> <JSON output>
"""
from pathlib import Path
import bpy,sys,math,json,hashlib
from mathutils import Vector
from mathutils.bvhtree import BVHTree
src=Path(__file__).resolve().parent
art=src.parents[2]/'Albuquerque/Assets/Art/JesseHouse'
args=sys.argv[sys.argv.index('--')+1:]
old=Path(args[0]);out=Path(args[1]);new=art/'Environment.fbx'
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def sig(o):
    m=o.data if o.type=='MESH' else None
    if not m:return (o.type, tuple(tuple(round(v,6) for v in row) for row in o.matrix_world), o.parent.name if o.parent else None)
    t=(tuple(tuple(round(v,6) for v in o.matrix_world@x.co) for x in m.vertices),tuple((tuple(p.vertices),p.material_index) for p in m.polygons),tuple(x.name if x else None for x in m.materials))
    return hashlib.sha256(repr(t).encode()).hexdigest()
def load(p):
    bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=str(p));bpy.context.view_layer.update();return {o.name:o for o in bpy.context.scene.objects}
A=load(old);old_sig={n:sig(o) for n,o in A.items()}
B=load(new);new_sig={n:sig(o) for n,o in B.items()}
unchanged=[k for k in old_sig if k in new_sig and new_sig[k]==old_sig[k]]
rear=[k for k in old_sig if 'RearTree' in k or any(k.endswith('_'+s) for s in ('RearBeds','SideGarden','BackBush','CourtShrub','Courtyard'))]
assert all(k in unchanged for k in rear),[k for k in rear if k not in unchanged]
# Prove unrelated garage driveway, previous sidewalk path joints, arch mortar,
# moving gate parent markers and basement-facing lot boundary remain intact.
protected=[k for k in old_sig if k.startswith(('Walk_','MCOL_Walk_','COL_GarageDrive_','Site_Garage_Drive','Gate_Masonry_Mortar','Gate_Stone_Piers','COL_YardGatePier_','COL_Gate_Arch_')) or k in ('HINGE_JESSE_YARDGATE','SWING_JESSE_YARDGATE','COL_Courtyard_Garage_Return')]
assert all(k in unchanged for k in protected),[k for k in protected if k not in unchanged]
errors=[];triangles=0;coll=[];bbox={};detail_tri=0;material_set=set()
for n,o in B.items():
    if o.type!='MESH':continue
    m=o.data;m.calc_loop_triangles();tris=list(m.loop_triangles);triangles+=len(tris)
    if n.startswith('Detail_'):detail_tri+=len(tris)
    vv=[tuple(o.matrix_world@v.co) for v in m.vertices]
    bbox[n]=[[min(v[i] for v in vv),max(v[i] for v in vv)] for i in range(3)]
    if any(not math.isfinite(q) for v in vv for q in v):errors.append((n,'nonfinite'))
    if any(t.area<1e-10 for t in tris):errors.append((n,'degenerate',sum(t.area<1e-10 for t in tris)))
    if not m.uv_layers:errors.append((n,'UV missing'))
    if any(not(-13.61<=v[0]<=23.61 and -12.11<=v[1]<=15.11 and -.31<=v[2]<=14.01) for v in vv):errors.append((n,'out of parcel'))
    if n.startswith(('COL_','MCOL_','SCOL_')):
        coll.append(n)
        if n.startswith('COL_') and len({tuple(round(q,5) for q in v) for v in vv})!=8:errors.append((n,'box corner count'))
    else:material_set.update([x.name for x in m.materials if x])
# Native UV actual lot bounds and three matching path joins.
luv=B['Site_Lawn'].data.uv_layers.active.data
assert min(p.uv.x for p in luv)>=-.001 and max(p.uv.x for p in luv)<=1.001 and min(p.uv.y for p in luv)>=-.001 and max(p.uv.y for p in luv)<=1.001
assert all(k in unchanged for k in ('MCOL_Walk_Front_Curve','MCOL_Walk_Left_Curve','MCOL_Walk_Gate_Approach'))
# No new tree/branch/leaf penetrates the occupied part of the house (separate
# intentional porch pots and wall ivy are excluded from this foliage check).
occupied=[(-5.80,.24,.34,2.12,4.30,4.10),(-5.80,-2.70,.34,2.05,-.10,2.70),(2.44,-3.18,.79,6.56,4.34,6.20),(12.18,-3.0,0.,18.10,3.55,2.65)]
for n,o in B.items():
    if o.type!='MESH' or not n.startswith(('TreeTrunk_','TreeBoughs_','TreeCanopy_','Detail_TreeTwigs_','Detail_TreeNearLeaves_','ScreenShrubCanopy_','ScreenShrubWood_','ScreenConifer')) or n.endswith('_RearTree'):continue
    for v in o.data.vertices:
        p=o.matrix_world@v.co
        if any(a<p.x<d and b<p.y<e and c<p.z<f for a,b,c,d,e,f in occupied):errors.append((n,'occupied room intrusion',tuple(round(q,3) for q in p)));break
# Native physical route samples using actual exported collision triangles.
# Open the yard gate around its authored pivot before evaluating pass-through.
gate=B['DOOR_JESSE_YARDGATE'];assert all(B[k].parent==gate for k in ('HINGE_JESSE_YARDGATE','SWING_JESSE_YARDGATE'))
move=[n for n in coll if n.startswith('COL_DOOR_JESSE_YARDGATE_')];assert len(move)>=20 and all(B[n].parent==gate for n in move)
gate.rotation_euler.rotate_axis('Z',math.pi/2);bpy.context.view_layer.update()
verts=[];polys=[]
for n in coll:
    o=B[n];m=o.data;m.calc_loop_triangles();off=len(verts);verts.extend([o.matrix_world@v.co for v in m.vertices]);polys.extend([tuple(off+j for j in t.vertices) for t in m.loop_triangles])
bvh=BVHTree.FromPolygons(verts,polys,all_triangles=True)
def route(points,rad=.23,limit=.16):
    count=0;bad=[]
    for a,b in zip(points,points[1:]):
        a=Vector(a);b=Vector(b);d=b-a;axis=Vector((-d.y,d.x)).normalized();steps=max(1,math.ceil(d.length/.13))
        for j in range(steps+1):
            p=a.lerp(b,j/steps)
            for k in (-1,0,1):
                q=p+axis*k*rad;hit,norm,idx,dist=bvh.ray_cast(Vector((q.x,q.y,1.42)),Vector((0,0,-1)),2.0);count+=1
                if hit is None or hit.z>limit or hit.z<-.16 or norm.z<.60:bad.append([round(q.x,3),round(q.y,3),None if hit is None else round(hit.z,3)])
    return {'samples':count,'failed':bad[:30],'failure_count':len(bad)}
routes={
 'F6_to_steps':route([(-9,-9),(-8,-7),(-5.1,-6.8),(-4.87,-3.75)]),
 'curb_bypass':route([(-4.63,-11.15),(-4.10,-10.20),(-3.52,-10.06),(-2.20,-10.06),(-1.60,-10.20),(-1.05,-11.15)]),
 'front_gate_open':route([(9.83,-10.65),(9.82,-6.0),(9.80,-4.5),(9.80,-2.5),(10.15,-1.0),(10.77,3.30),(10.56,5.90)]),
 'garage_drive':route([(13.58,-11.9),(13.58,-3.25)],rad=.92)}
for name,res in routes.items():
    if res['failure_count']:errors.append((name,res))
# Exact catalog comparison and local maps presence.
cat=json.loads((art/'JesseMaterialCatalog.json').read_text(encoding='utf-8-sig'))['materials'];cat_by={x['name']:x for x in cat}
oldcat=json.loads((old.parent/'Catalog.before_screenaccuracy.json').read_text(encoding='utf-8-sig'))['materials'];old_by={x['name']:x for x in oldcat}
assert all(cat_by[k]==v for k,v in old_by.items() if not k.startswith('JHL_'))
assert material_set<=set(cat_by),material_set-set(cat_by)
for r in cat:
    for k in ('baseMap','normalMap','maskMap'):
        assert not r[k] or (art/r[k]).is_file(),(r['name'],k,r[k])
report={'baseline_sha256':sha(old),'final_sha256':sha(new),'objects':len(B),'triangles':triangles,'detail_triangles':detail_tri,'colliders':len(coll),'moving_yard_gate_proxies':len(move),'unchanged_objects':len(unchanged),'protected_objects_unchanged':len(protected),'rear_objects_unchanged':len(rear),'new_objects':sorted(set(B)-set(A)),'removed_objects':sorted(set(A)-set(B)),'routes':routes,'errors':errors,'pass':not errors}
out.write_text(json.dumps(report,indent=2));print('SCREEN LANDSCAPE NATIVE',json.dumps(report));assert not errors,errors[:10]
