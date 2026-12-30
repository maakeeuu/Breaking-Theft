"""Roundtrip post-export validation for Los Pollos exterior. NOT a game test."""
import bpy, math, sys, json
from pathlib import Path
from mathutils import Vector
src=Path(__file__).resolve().parent
repo=src.parents[2]
bpy.ops.wm.read_factory_settings(use_empty=True)
fbx=repo/'Albuquerque/Assets/Art/LosPollos/Exterior.fbx';bpy.ops.import_scene.fbx(filepath=str(fbx),use_image_search=False)
sc=bpy.context.scene
def O(n):return sc.objects[n]
def p(n):return O(n).matrix_world.translation.copy()
og=p('LP_ORIGIN_EXT');right=p('LP_RIGHT_EXT')-og;inside=p('LP_IN_EXT')-og
up=right.cross(inside);assert abs(right.length-1)<.01 and abs(inside.length-1)<.01 and abs(up.z-1)<.001
def coords(v):
 q=v-og;return (q.dot(right),q.dot(inside),q.dot(up))
def pts(o):return [coords(o.matrix_world @ v.co) for v in o.data.vertices]
def bounds(o):
 vs=pts(o);return [[min(p[i] for p in vs),max(p[i] for p in vs)] for i in range(3)]
# Per-proxy actual min/max heights, glass/collision completeness, independent child IDs and routing.
sets={};casters=[o for o in sc.objects if o.type=='MESH' and o.name.startswith(('COL_EXT','COLM_EXT'))]
panes=[o for o in sc.objects if o.name.startswith('PANE_EXT_')]
assert len(panes)==20 and len(casters)>=125
mSlab=bounds(O('COLM_EXT_floor'));assert abs(mSlab[2][1]-.115)<.003
for id in ['EXT_ENTRY_L','EXT_ENTRY_R','EXT_STAFF']:
 d=O('DOOR_'+id);t=O('TIP_'+id)
 assert t.parent==d
 v=(t.matrix_world.translation-d.matrix_world.translation);assert .92<v.length<1.01
 child={o.name for o in d.children_recursive};ph=[n for n in child if n.startswith('PANE_EXT')];cl=[n for n in child if n.startswith('COL_EXT')]
 assert len(ph)==(0 if id.endswith('STAFF') else 2) and len(cl)>0
 sets[id]={'hinge':coords(p(d.name)),'tip':coords(p(t.name)),'panes':ph,'opaqueProxies':cl}
doorout=[o for o in sc.objects if o.name.startswith('QA_WALK_')]; vehicle=[o for o in sc.objects if o.name.startswith('QA_DRIVE_')];assert len(doorout)==10 and len(vehicle)==12
assert all(abs(coords(O('QA_WALK_10_EXT').matrix_world.translation)[i]-ref)<.003 for i,ref in enumerate((4.57,-4.23,.115)))
# Test actual pane centre support-through-opening: closed collider should be that pane/leaf, not an opaque
# shell/leaf proxy behind it. Camera never substitutes for this test. Ray through two structural wall thicknesses.
from mathutils.bvhtree import BVHTree
def tree(o):
 arr=pts(o);return BVHTree.FromPolygons(arr,[p.vertices[:] for p in o.data.polygons],all_triangles=False)
trees={o.name:tree(o) for o in casters}; hits={}
for o in panes:
 b=bounds(o);c=Vector([(l+h)/2 for l,h in b]);ax=min(range(3),key=lambda j:b[j][1]-b[j][0]);assert ax in (0,1)
 v=Vector([float(i==ax) for i in range(3)]);a=c-v*.23;over=[n for n,tr in trees.items() if tr.ray_cast(a,v,.46)[0] is not None]
 assert not over,(o.name,over);hits[o.name]=over
# The drive markers are centerline validation, not proof of travel with a car. Require side clearance across
# tested vehicle-sized 2.15m envelope: hidden decor/parcel edges cannot cross the verification route.
path=[Vector(coords(p('QA_DRIVE_'+str(i).zfill(2)+'_EXT'))) for i in range(12)]
count=0
for a,b in zip(path,path[1:]):
 v=b-a;v.z=0;distance=v.length;v.normalize();side=Vector((-v.y,v.x,0))
 for off in [-1.075,0,1.075]:
  for h in [.22,.82,1.45]:
   origin=a+side*off;origin.z=h; bad=[name for name,tr in trees.items() if tr.ray_cast(origin,v,distance)[0] is not None];assert not bad,(a,b,off,h,bad);count+=1
# Rear staff landing regrade: all genuine candidate approach distances on either side stand
# on the same .115 support; test feet clearance, shoulder width and broad ramp grade independently.
# Exclude ONLY the staff leaf itself when checking the surrounding fixed shell.
staff=sets['EXT_STAFF'];ctr=Vector((Vector(staff['hinge'])+Vector(staff['tip']))*.5); leaf=set(staff['opaqueProxies'])
landing=[]
for sign in [-1,1]:
 for dist in [1.16,1.04,.91,.80,.68]:
  y=ctr.y+sign*dist
  for dx in [-.20,0,.20]:
   x=ctr.x+dx
   floor=trees['COLM_EXT_floor'].ray_cast(Vector((x,y,.45)),Vector((0,0,-1)),.50)[0]
   assert floor is not None and abs(floor.z-.115)<.003,(sign,dist,dx,floor)
   # Low/mid/head capsule samples must not hit step walls, kitchen equipment or the fixed shell on either side.
   for h in [.17,.38,.9,1.68]:
    start=Vector((x,y,.115+h));towards=Vector((0,-sign,0))
    obstruct=[key for key,tree in trees.items() if key not in leaf and tree.ray_cast(start,towards,dist-.07)[0] is not None]
    assert not obstruct,(sign,dist,dx,h,obstruct)
   landing.append([sign,dist,dx,round(floor.z,5)])
ramp=[]
for dx in [-.50,0,.50]:
 for y in [19.80,20.,20.2,20.4,20.6,20.8,21.,21.2,21.4,21.6,21.79]:
  loc,n,idx,d=trees['COLM_EXT_floor'].ray_cast(Vector((-3.70+dx,y,.45)),Vector((0,0,-1)),.65)
  assert loc and abs(loc.z-(.115-.156*(y-19.8)/2))<.003 and n.z>.98,(dx,y,loc,n)
  ramp.append([dx,y,round(loc.z,5)])
out={'staffLandingSupportSamples':len(landing),'staffApproachClearanceRays':len(landing)*4,'staffLandingRampTopSamples':len(ramp),'staffLandingDepth':1.56,'staffLandingSlopePercent':7.8,'fbxBytes':fbx.stat().st_size,'basis':[tuple(right),tuple(inside),tuple(up)],'slabBounds':mSlab,'doors':sets,'independentApertures':len(hits),'allPaneCentresFreeOfOpaqueShell':True,'driveSegmentsSweepRays':count,'driveSweepHits':0,'physicalProxyCount':len(casters),'walkMarkers':len(doorout),'driveMarkers':len(vehicle),'scope':'Independent reimport of the exported FBX via Blender; not Unity physics proof.'}
(src/'ExteriorFbxRoundtrip.json').write_text(json.dumps(out,indent=2)+'\n',encoding='utf-8')
print('LOS_POLLOS_FBX_ROUNDTRIP '+json.dumps(out),flush=True)
