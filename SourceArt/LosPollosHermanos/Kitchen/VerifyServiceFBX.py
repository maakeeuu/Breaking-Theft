"""Independent FBX roundtrip: verify asset delivered to integration, not in-memory construction objects."""
from pathlib import Path
import math, json, bpy
from mathutils import Vector
src=Path(__file__).resolve().parent
repo=src.parents[2]
art=repo/'Albuquerque/Assets/Art/LosPollos'
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=str(art/'Service.fbx'))
o=bpy.data.objects
def pt(n):return o[n].matrix_world.translation.copy()
def near(a,b,t=.0003):assert (Vector(a)-Vector(b)).length<t,(a,b)
near(pt('LP_ORIGIN_SVC'),(0,0,0));near(pt('LP_RIGHT_SVC'),(1,0,0));near(pt('LP_IN_SVC'),(0,1,0))
for n in ('SVC_Office_Leaf','TIP_SVC_OFFICE','COL_SVC_OfficeLeaf'):assert o[n].parent.name=='DOOR_SVC_OFFICE',n
hinge=pt('DOOR_SVC_OFFICE');tip=pt('TIP_SVC_OFFICE');assert .985<(hinge-tip).length<.992
def bounds(obj):
 vs=[obj.matrix_world@Vector(v) for v in obj.bound_box];return [min(v[i] for v in vs) for i in range(3)],[max(v[i] for v in vs) for i in range(3)]
colls=[ob for ob in o if ob.name.startswith('COL_')];fixed=[ob for ob in colls if ob.parent!=o['DOOR_SVC_OFFICE']]
for ob in colls:
 assert len(ob.data.vertices)==8,(ob.name,len(ob.data.vertices));lo,hi=bounds(ob);assert min(hi[k]-lo[k] for k in range(3))>.005,(ob.name,lo,hi)
route=sorted([ob.name for ob in o if ob.name.startswith('QA_WALK_')]);assert len(route)==10
samples=0
for a,b in zip(route,route[1:]):
 v=pt(a);d=pt(b)-v;n=math.ceil(d.length/.095)
 for j in range(n+1):
  p=v+d*(j/n);samples+=1
  for ob in fixed:
   lo,hi=bounds(ob)
   if hi[2]<p.z+.05 or lo[2]>=p.z+1.79:continue
   dx=max(lo[0]-p.x,0,p.x-hi[0]);dy=max(lo[1]-p.y,0,p.y-hi[1])
   assert dx*dx+dy*dy>.245**2,(a,b,j,n,ob.name,str(p))
for n in ('MANAGER','VISITOR'):
 p=pt('SEAT_SVC_'+n);lo,hi=bounds(o['COL_SEAT_SVC_'+n])
 assert abs(p.z-hi[2])<.025,(n,p,hi)
 assert math.dist((p.x,p.y),tuple(pt('FACE_SVC_'+n))[:2])>.25,n
# Features seen from aisle cannot all face wall as in discarded first export.
vat=o['SVC_Vat_A'];mesh=vat.data
dark=[p.center for p in mesh.polygons if mesh.materials[p.material_index].name=='LPK_Amber']
assert dark;cent=sum(((vat.matrix_world@v).x for v in dark),0)/len(dark);assert cent>-6.13,cent
for tag in ('Kitchen','Office'):
 a=pt('QA_CAM_SVC_'+tag);b=pt('QA_LOOK_SVC_'+tag);assert (a-b).length>2 and a.z>1.3
assert len([i for i in o if i.type=='CAMERA' or i.type=='LIGHT'])==0,'review rigs must not ship'
report=dict(check='FBX round trip, worker asset only',route_samples=samples,walk_radius_m=.245,hinge_to_tip_m=(hinge-tip).length,
fixed_box_count=len(fixed),F6_tested=False,unity_runtime_tested=False,
route_markers=route, control_facing_x_world=cent)
(src/'ServiceRoundtripQA.json').write_text(json.dumps(report,indent=2))
print('SVC_ROUNDTRIP_PASS',report)
