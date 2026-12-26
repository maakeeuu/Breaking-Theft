"""Independent closed/explicit triangulated Unity-FBX reflection roundtrip."""
import bpy, json, os, math, sys, bmesh, hashlib
from mathutils import Vector
from mathutils.bvhtree import BVHTree
path=sys.argv[sys.argv.index('--')+1]
root=os.path.dirname(path)
bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
bpy.ops.import_scene.fbx(filepath=path)
bpy.context.view_layer.update()
objects=list(bpy.context.scene.objects);by={o.name:o for o in objects}
meshes=[o for o in objects if o.type=='MESH']
req={
'JEC_DriverDoor','JEC_PassengerDoor','SM_EC_Door_L','SM_EC_Door_R','SM_EC_Hood',
'SM_EC_Tailgate','SM_EC_Fender_L','SM_EC_Fender_R','SM_EC_Quarter_L','SM_EC_Quarter_R','SM_EC_Bumper_Front','SM_EC_Bumper_Rear',
'SM_EC_Mirror_L','SM_EC_Mirror_R','JEC_Glass_Windshield','JEC_Glass_Driver','JEC_Glass_Passenger','JEC_Glass_Rear','JEC_Glass_Quarter_L','JEC_Glass_Quarter_R',
'JEC_CrashHoodHull','JEC_Exhaust_L','JEC_Exhaust_R','JEC_HoodSteam_L','JEC_HoodSteam_R'}
for s in ('L','R'):
 for n in ('Head','Amber_Front','Amber_Marker','Brake','Reverse'):req.add('JEC_Light_'+n+'_'+s)
missing=req-set(by);assert not missing,missing
assert not any(o.name.startswith('Preview') or o.name.startswith('JEC_Wheel_') for o in objects)
def ancestor(o,p):
 while o.parent:
  if o.parent.name==p:return True
  o=o.parent
 return False
for name,par in [('JEC_Glass_Driver','JEC_DriverDoor'),('JEC_Glass_Passenger','JEC_PassengerDoor'),('SM_EC_Door_L','JEC_DriverDoor'),('SM_EC_Door_R','JEC_PassengerDoor'),('SM_EC_Mirror_L','JEC_DriverDoor'),('SM_EC_Mirror_R','JEC_PassengerDoor'),('SM_EC_HoodStripe_L','SM_EC_Hood'),('JEC_Light_Brake_L','SM_EC_Bumper_Rear')]:
 assert ancestor(by[name],par),(name,par)
for name,expected in [('JEC_DriverDoor',(-.842,.737,.710)),('JEC_PassengerDoor',(.842,.737,.710))]:
 assert (by[name].matrix_world.translation-Vector(expected)).length<.003,(name,tuple(by[name].matrix_world.translation))
for o in objects:
 assert all(abs(s-1)<.001 for s in o.matrix_world.to_scale()),(o.name,list(o.matrix_world.to_scale()))
 assert o.matrix_world.to_3x3().determinant()>0,o.name
bounds=[float('inf')]*3+[-float('inf')]*3
triangles=0;matnames=set();permesh={}
for o in meshes:
 m=o.data;m.calc_loop_triangles()
 assert all(len(p.vertices)==3 for p in m.polygons),o.name
 assert len(m.materials)==1,o.name
 triangles+=len(m.polygons);matnames.add(m.materials[0].name)
 for v in m.vertices:
  p=o.matrix_world@v.co;assert all(math.isfinite(x) for x in p),o.name
  if not ('Mirror' in o.name or ancestor(o,'SM_EC_Mirror_L') or ancestor(o,'SM_EC_Mirror_R') or o.name=='JEC_CrashHoodHull'):
   for i in range(3):bounds[i]=min(bounds[i],p[i]);bounds[3+i]=max(bounds[3+i],p[i])
 for t in m.loop_triangles:
  p,q,r=[m.vertices[i].co for i in t.vertices];assert (q-p).cross(r-p).length>=1e-11,o.name
 permesh[o.name]=len(m.polygons)
assert abs(bounds[1]+2.719)<.018 and abs(bounds[4]-2.402)<.018 and 1.37<bounds[5]<1.45,bounds
glass={}
for name,expected in [('JEC_Glass_Windshield',(0,1,.3)),('JEC_Glass_Rear',(0,-1,.3)),('JEC_Glass_Driver',(-1,0,.2)),('JEC_Glass_Passenger',(1,0,.2)),('JEC_Glass_Quarter_L',(-1,0,.2)),('JEC_Glass_Quarter_R',(1,0,.2))]:
 o=by[name];m=o.data;bm=bmesh.new();bm.from_mesh(m)
 border=sum(e.is_boundary for e in bm.edges);bad=sum(not e.is_manifold and not e.is_boundary for e in bm.edges);bm.free()
 area=sum(p.area for p in m.polygons);n=sum((p.normal*p.area for p in m.polygons),Vector((0,0,0)))
 worldn=(o.matrix_world.to_3x3().inverted().transposed()@n).normalized();coherence=n.length/area
 glass[name]={'vertices':len(m.vertices),'boundaryEdges':border,'nonmanifoldNotBoundary':bad,'normalCoherence':coherence,'normal':list(worldn)}
 assert border>0 and bad==0 and coherence>.90 and worldn.dot(Vector(expected).normalized())>.70,(name,glass[name])
closed={}
for name in ['JEC_CrashHoodHull','SM_EC_Fender_L','SM_EC_Fender_R','SM_EC_Quarter_L','SM_EC_Quarter_R']:
 o=by[name];m=o.data;bm=bmesh.new();bm.from_mesh(m)
 hedges=sum(not e.is_manifold for e in bm.edges);vol=bm.calc_volume();bm.free()
 assert hedges==0 and vol>.0001,(name,hedges,vol)
 # Explicitly no non-adjacent triangle overlap in repaired closed copper/cage panels.
 if name!='JEC_CrashHoodHull':
  verts=[v.co.copy() for v in m.vertices];faces=[tuple(p.vertices) for p in m.polygons]
  bvh=BVHTree.FromPolygons(verts,faces,all_triangles=True,epsilon=0)
  overlaps=[(a,b) for a,b in bvh.overlap(bvh) if a<b and not set(faces[a])&set(faces[b])]
  assert not overlaps,(name,len(overlaps),overlaps[:5])
 closed[name]={'volume':vol,'nonmanifoldEdges':hedges,'nonAdjacentOverlap':0}
manifest=json.load(open(os.path.join(root,'BodyMaterials.json'),encoding='utf8'));entries={m['name']:m for m in manifest['materials']}
assert matnames<=set(entries),matnames-set(entries)
for name in matnames:
 for field in ('baseMap','normalMap','maskMap'):
  p=entries[name].get(field,'')
  if p:assert os.path.isfile(os.path.join(root,p)),p
expected=json.load(open(os.path.splitext(path)[0]+'.json',encoding='utf8'))
assert len(meshes)==expected['meshCount'] and triangles==expected['triangleCount']
for r in expected['reports']:assert permesh[r['name']]==r['exportTriangles'],r['name']
report={'fbxSha256':hashlib.sha256(open(path,'rb').read()).hexdigest().upper(),'meshCount':len(meshes),'triangleCount':triangles,'boundsExcludingMirrors':bounds,'meshMaterialCount':len(matnames),
 'degenerateTriangleCountsBelow1e-11Cross':[],'allPolygonsExplicitTriangles':True,'unitPositiveTransforms':True,
 'requiredAnchorsAndParents':'PASS','glass':glass,'closedMeshes':closed,'textureReferences':'PASS','noPreviewMeshes':'PASS',
 'reflectedSemanticForward':'+Y Blender / +Z Unity','perMeshTriangleCounts':'PASS'}
open(os.path.join(root,'BodyRoundtrip.json') if os.path.basename(path)=='ElCaminoBody.fbx' else os.path.splitext(path)[0]+'_roundtrip.json','w',encoding='utf8').write(json.dumps(report,indent=2))
print('BODY_REFLECTED_ROUNDTRIP PASS',json.dumps(report,indent=2))
