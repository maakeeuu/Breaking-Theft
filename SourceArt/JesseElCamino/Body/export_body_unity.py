"""Unity export-only body packet: explicit triangulation, corrected Y reflection, metre scale.
Canonical .blend is not edited/saved. Four arch panels use exact exterior cage and robust X-offset inner closure.
Usage: blender -b canonical.blend --python export_body_unity.py -- output.fbx
"""
import bpy,bmesh,math,sys,os,json
from mathutils import Vector,Matrix
from mathutils.bvhtree import BVHTree
try:out=sys.argv[sys.argv.index('--')+1]
except:raise SystemExit("output .fbx required")
S=Matrix.Diagonal((1,-1,1,1));S3=S.to_3x3()
affected={'SM_EC_Fender_L','SM_EC_Fender_R','SM_EC_Quarter_L','SM_EC_Quarter_R'}
asset=bpy.data.collections['JEC_Body_Asset']
objs=list(asset.all_objects)
bpy.context.view_layer.update()
oldworld={o:o.matrix_world.copy() for o in objs}
dg=bpy.context.evaluated_depsgraph_get()
reports=[]
def depth(o):return 0 if not o.parent else 1+depth(o.parent)
def add_tri(faces,uvsets,normals,Ids,UV,N):
 faces.append(tuple(Ids));normals.append(tuple(Vector(a) for a in N))
 for name,arr in UV.items():uvsets[name].append(tuple(tuple(a) for a in arr))
def mesh_packet(o):
 target_closed=o.name in affected
 repair=target_closed and not o.get('JEC_ClosedPanel',False)
 if repair:me=o.data
 else:
  localdg=bpy.context.evaluated_depsgraph_get();eo=o.evaluated_get(localdg);me=eo.to_mesh(preserve_all_data_layers=True,depsgraph=localdg)
 me.calc_loop_triangles()
 verts=[Vector(v.co) for v in me.vertices]
 uvnames=[uv.name for uv in me.uv_layers]
 if not uvnames:uvnames=['UVMap']
 uvsets={name:[] for name in uvnames}
 faces=[];normals=[]
 corner=[Vector(n.vector) for n in me.corner_normals]
 assert len(corner)==len(me.loops),(o.name,len(corner),len(me.loops))
 orig_tris=len(me.loop_triangles)
 assert len(me.materials)==1,o.name
 material=o.data.materials[0]
 def uv_at(li,v):
  return {name:tuple(me.uv_layers[name].data[li].uv) if name in me.uv_layers else (v.x,v.y) for name in uvnames}
 def append(source_ids,source_loops,reverse=False,offset=0):
  ids=list(source_ids);ls=list(source_loops)
  if reverse:ids.reverse();ls.reverse()
  uv={name:[uv_at(li,verts[vid])[name] for li,vid in zip(ls,ids)] for name in uvnames}
  ns=[-corner[li] if reverse else corner[li] for li in ls]
  add_tri(faces,uvsets,normals,[i+offset for i in ids],uv,ns)
 for tri in me.loop_triangles: append(tri.vertices,tri.loops)
 if repair:
  n=len(verts);sign=-1 if o.name.endswith('_L') else 1
  # The source exterior cage is exact; only the sub-millimetre problematic
  # modifier strip is replaced with an inward 4 mm returns shell along X.
  # Each original (y,z) cell remains monotone. No normal-offset spike at arch endpoint.
  verts.extend([Vector((v.x-sign*.004,v.y,v.z)) for v in verts[:n]])
  for tri in me.loop_triangles:append(tri.vertices,tri.loops,True,n)
  ed={}
  for p in me.polygons:
   ids=list(p.vertices);ls=list(p.loop_indices)
   for i,a in enumerate(ids):
    b=ids[(i+1)%len(ids)];key=tuple(sorted((a,b)))
    ed.setdefault(key,[]).append((a,b,ls[i],ls[(i+1)%len(ls)]))
  assert all(len(x)<=2 for x in ed.values()),o.name
  for x in ed.values():
   if len(x)!=1:continue
   a,b,la,lb=x[0]
   # reverse directed outer boundary; then join inner edge
   for ids,orig_ls,orig_ids in [((b,a,a+n),(lb,la,la),(b,a,a)),((b,a+n,b+n),(lb,la,lb),(b,a,b))]:
    P,Q,R=[verts[i] for i in ids];nn=(Q-P).cross(R-P).normalized()
    uv={name:[uv_at(li,verts[vid])[name] for li,vid in zip(orig_ls,orig_ids)] for name in uvnames}
    add_tri(faces,uvsets,normals,ids,uv,[nn,nn,nn])
 if target_closed:
  # Closed authored or repaired sheet; independently check no disjoint triangle overlaps.
  bv=BVHTree.FromPolygons(verts,faces,all_triangles=True,epsilon=0)
  disjoint=[]
  for a,b in bv.overlap(bv):
   if a>=b or set(faces[a])&set(faces[b]):continue
   disjoint.append((a,b))
  if disjoint:
   print('PANEL_INTERSECTION_PAIRS',o.name,len(disjoint),disjoint[:10])
   # BVH overlap may include numerical coplanar proximity at shared geometric corners.
   # The repair must not knowingly ship actual unrelated intersections.
   raise RuntimeError(f'{o.name} non-adjacent triangle overlap: {len(disjoint)}')
 # Actual Unity view is left-handed; the canonical Blender preview's readable
 # label orientation is mirrored by the semantic Y conversion. Correct ONLY
 # three badges and the rear plate UV, not the car geometry or rig.
 label_fix='none'
 if o.name=='SM_EC_Plate':
  # Rear-facing Unity camera looks +Z; increasing U must follow +X.
  uvsets={k:[tuple((1.0-u,v) for u,v in a) for a in arr] for k,arr in uvsets.items()}
  label_fix='rear_license_u_flip'
 elif o.name in {'SM_EC_RearSS','SM_EC_SideSS_L','SM_EC_SideSS_R'}:
  # Rear badge belongs at car-right (+X), with readable SS silhouette. Side
  # badge centers remain at Y=-0.53; each glyph is reflected about its own
  # transverse placement plane to read correctly from the respective Unity camera.
  if o.name=='SM_EC_RearSS':
   world_ref=Matrix.Diagonal((-1,1,1,1));label_fix='rear_badge_readable_and_vehicle_right'
  else:
   center=Vector((0,-.530,0));world_ref=Matrix.Translation(center)@S@Matrix.Translation(-center)
   label_fix='side_badge_readable_center_unchanged'
  local_ref=oldworld[o].inverted()@world_ref@oldworld[o]
  normal_ref=local_ref.to_3x3().inverted().transposed()
  verts=[local_ref@v for v in verts]
  faces=[tuple(reversed(f)) for f in faces]
  normals=[tuple(normal_ref@n for n in reversed(ns)) for ns in normals]
  uvsets={k:[tuple(reversed(a)) for a in arr] for k,arr in uvsets.items()}
 # Reflect and reverse triangle winding; preserve each original corresponding UV and normal.
 rverts=[S3@v for v in verts]
 rfaces=[tuple(reversed(f)) for f in faces]
 rnorm=[[S3@n for n in reversed(ns)] for ns in normals]
 ruv={k:[tuple(reversed(a)) for a in arr] for k,arr in uvsets.items()}
 if not repair:eo.to_mesh_clear()
 new=bpy.data.meshes.new(o.name+'_UnityTriangles')
 new.from_pydata(rverts,[],rfaces);new.update()
 new.materials.append(material)
 assert len(new.polygons)==len(rfaces)
 assert all(len(p.vertices)==3 for p in new.polygons)
 # m.from_pydata retains face ordering. Every UV and corner normal must map to exact loop.
 for name,arr in ruv.items():
  uv=new.uv_layers.new(name=name)
  for p,coords in zip(new.polygons,arr):
   for li,co in zip(p.loop_indices,coords):uv.data[li].uv=co
 for p in new.polygons:p.use_smooth=True
 flat=[(0.,0.,1.)]*len(new.loops)
 for p,ns in zip(new.polygons,rnorm):
  for li,n in zip(p.loop_indices,ns):flat[li]=tuple(n.normalized())
 new.normals_split_custom_set(flat);new.update()
 actual=[Vector(n.vector) for n in new.corner_normals]
 dots=[a.dot(Vector(b)) for a,b in zip(actual,flat)]
 mindot=min(dots)
 assert mindot>.995,(o.name,mindot)
 for name,arr in ruv.items():
  for p,coords in zip(new.polygons,arr):
   for li,co in zip(p.loop_indices,coords):assert (Vector(new.uv_layers[name].data[li].uv)-Vector(co)).length<1e-6,o.name
 # Every triangle nondegenerate. Panel shell manifold; canonical glass intentionally open.
 zero=0
 for p in new.polygons:
  a,b,c=[new.vertices[i].co for i in p.vertices];zero+=(b-a).cross(c-a).length<1e-11
 assert zero==0,(o.name,zero)
 if target_closed:
  bm=bmesh.new();bm.from_mesh(new)
  wrong=sum(not e.is_manifold for e in bm.edges);vol=bm.calc_volume();bm.free()
  assert wrong==0 and vol>0,(o.name,wrong,vol)
 else:vol=None
 return new,{'name':o.name,'sourceTriangles':orig_tris,'exportTriangles':len(new.polygons),
   'repair':'exact_outer_cage_x_offset_shell' if repair else ('authored_closed_rolled_panel_explicit_triangles' if target_closed else 'exact_evaluated_triangles'),'minCornerNormalDot':mindot,
   'nonDegenerate':True,'closedPanelVolume':vol,'uvCorrespondence':'exact_or_intentional_label_flip','labelCorrection':label_fix}
# Snapshot all evaluated data before mutation so modifier deps are undisturbed.
newmesh={}
for o in objs:
 if o.type=='MESH':
  print('PACK',o.name,flush=True)
  new,r=mesh_packet(o);newmesh[o]=new;reports.append(r)
# Transform canonical source hierarchies by conjugation; source .blend never written.
for o in sorted(objs,key=depth):
 expected=S@oldworld[o]@S
 if o in newmesh:
  o.modifiers.clear();o.data=newmesh[o]
 o.matrix_world=expected
 bpy.context.view_layer.update()
 d=max(abs(o.matrix_world[i][j]-expected[i][j]) for i in range(4) for j in range(4));assert d<.0005,(o.name,d)
 pos,rot,scale=o.matrix_world.decompose();assert all(abs(s-1)<.0005 for s in scale),(o.name,list(scale))
 assert o.matrix_world.to_3x3().determinant()>0,o.name
bpy.ops.object.select_all(action='DESELECT')
for o in objs:o.select_set(True)
bpy.context.view_layer.objects.active=bpy.data.objects['SM_EC_Hood']
# FBX_SCALE_ALL writes UnitScaleFactor=100 and unity-local transforms at scale 1.
bpy.ops.export_scene.fbx(filepath=out,use_selection=True,object_types={'EMPTY','MESH'},global_scale=1.0,
 apply_unit_scale=True,apply_scale_options='FBX_SCALE_ALL',axis_forward='-Z',axis_up='Y',
 use_mesh_modifiers=False,mesh_smooth_type='FACE',add_leaf_bones=False,bake_anim=False,path_mode='AUTO',use_custom_props=True,
 use_triangles=False)
report={'sourceCanonicalUnchanged':True,'transform':'reflect Y local vertices and conjugate world matrices, reverse winding, preserve UV and corner normals','fbxScale':'FBX_SCALE_ALL','allExplicitTriangles':True,'meshCount':len(reports),'triangleCount':sum(x['exportTriangles'] for x in reports),'checkedClosedPanels':sorted(affected),'labelCorrections':{r['name']:r['labelCorrection'] for r in reports if r['labelCorrection']!='none'},'reports':reports}
open(os.path.splitext(out)[0]+'.json','w',encoding='utf8').write(json.dumps(report,indent=2))
print('BODY_UNITY_EXPLICIT_TRIANGLES',len(reports),report['triangleCount'],'PASS')
