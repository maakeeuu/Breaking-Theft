"""Independent exact before/after Unity-facing body FBX comparison.
Only plate U and three SS glyph meshes may differ. No Unity execution.
Usage: blender -b --python verify_labels.py -- OLD.fbx NEW.fbx report.json
"""
import bpy, json, os, sys, hashlib, struct, math
from mathutils import Vector
args=sys.argv[sys.argv.index('--')+1:];oldpath,newpath,reportpath=args
special={'SM_EC_Plate','SM_EC_RearSS','SM_EC_SideSS_L','SM_EC_SideSS_R'}
def sha(path):
 with open(path,'rb') as f:return hashlib.sha256(f.read()).hexdigest().upper()
def snap(path):
 bpy.ops.wm.read_factory_settings(use_empty=True)
 bpy.ops.import_scene.fbx(filepath=path)
 bpy.context.view_layer.update()
 out={}
 for o in bpy.context.scene.objects:
  common={'parent':o.parent.name if o.parent else None,'type':o.type,
          'matrix':tuple(v for row in o.matrix_world for v in row)}
  if o.type=='MESH':
   m=o.data;m.calc_loop_triangles()
   v=[tuple(o.matrix_world@x.co) for x in m.vertices]
   faces=[tuple(p.vertices) for p in m.polygons]
   uv={layer.name:[tuple(d.uv) for d in layer.data] for layer in m.uv_layers}
   ns=[tuple((o.matrix_world.to_3x3().inverted().transposed()@n.vector).normalized()) for n in m.corner_normals]
   normals=[{m.loops[li].vertex_index:ns[li] for li in p.loop_indices} for p in m.polygons]
   assert all(len(f)==3 for f in faces),o.name
   mats=tuple(mat.name for mat in m.materials)
   # Independent hash covers actual packet vertices, winding, per-corner UV, normals and material.
   h=hashlib.sha256()
   for p in v:h.update(struct.pack('<3f',*p))
   for f in faces:h.update(struct.pack('<3I',*f))
   for name,arr in sorted(uv.items()):
    h.update(name.encode())
    for p in arr:h.update(struct.pack('<2f',*p))
   for n in ns:h.update(struct.pack('<3f',*n))
   for mat in mats:h.update(mat.encode())
   common.update({'hash':h.hexdigest(),'nverts':len(v),'ntri':len(faces),'mats':mats})
   if True:
    common.update({'v':v,'f':faces,'uv':uv,'n':normals,
      'loops':[tuple(m.loops[li].vertex_index for li in p.loop_indices) for p in m.polygons]})
  out[o.name]=common
 return out
a=snap(oldpath);b=snap(newpath)
assert a.keys()==b.keys()
changed=[]
for name,old in a.items():
 new=b[name]
 assert old['parent']==new['parent'] and old['type']==new['type'],name
 assert max(abs(x-y) for x,y in zip(old['matrix'],new['matrix']))<1e-6,name
 if old['type']!='MESH':continue
 assert (old['nverts'],old['ntri'],old['mats'])==(new['nverts'],new['ntri'],new['mats']),name
 if old['hash']!=new['hash']:changed.append(name)
assert special<=set(changed),changed
# Blender evaluated/reimported corner normals may differ at floating point
# round-off even when identical source mesh is re-exported. Prove exact index
# topology and UV/position/normal equivalence on every non-label object.
roundoff=[]
for name in changed:
 if name in special:continue
 p=a[name];q=b[name]
 assert p['f']==q['f'] and p['loops']==q['loops'],(name,'topology/winding differs')
 pos=max((max(abs(x-y) for x,y in zip(P,Q)) for P,Q in zip(p['v'],q['v'])),default=0)
 assert pos<1e-5,(name,'position',pos)
 assert p['uv'].keys()==q['uv'].keys(),(name,'UV layer names')
 uv=max((max(abs(x-y) for x,y in zip(P,Q)) for k in p['uv'] for P,Q in zip(p['uv'][k],q['uv'][k])),default=0)
 assert uv<1e-6,(name,'UV delta',uv)
 ndot=min((Vector(N).normalized().dot(Vector(q['n'][i][v]).normalized()) for i,ns in enumerate(p['n']) for v,N in ns.items()),default=1.)
 assert ndot>.99999,(name,'normal dot',ndot)
 roundoff.append({'mesh':name,'maxPositionDeltaMetres':pos,'maxUVDelta':uv,'minNormalDot':ndot})
def maxp(x,y):return max(abs(a-b) for a,b in zip(x,y))
def cycleeq(a,b):
 return any(tuple(a)==tuple(b[i:]+b[:i]) for i in range(len(b)))
def uv_by_face(m,name):
 vals=m['uv'][name];n=0;out=[]
 for fi in m['loops']:
  out.append({vid:vals[n+j] for j,vid in enumerate(fi)});n+=len(fi)
 return out
# Plate remains the same exact geometry/normal/winding; only U correction.
name='SM_EC_Plate';p=a[name];q=b[name]
assert p['v']==q['v'] and p['f']==q['f']; assert all(Vector(N).normalized().dot(Vector(q['n'][i][v]).normalized())>.99999 for i,ns in enumerate(p['n']) for v,N in ns.items())
assert p['uv'].keys()==q['uv'].keys()
for layer in p['uv']:
 for (u,v),(U,V) in zip(p['uv'][layer],q['uv'][layer]):
  assert abs(U-(1-u))<1e-6 and abs(V-v)<1e-6,(layer,u,U,v,V)
# Unity rear camera at z<0 looks +Z; x increases toward screen right.
# Exported Blender x maps to Unity x, hence U must increase with x.
uvlayer=next(iter(q['uv']));out=uv_by_face(q,uvlayer)
pairs=[(q['v'][vid][0],uv[0]) for face in out for vid,uv in face.items()]
mins=min(pairs);maxs=max(pairs)
assert maxs[0]-mins[0]>.32 and maxs[1]-mins[1]>.99,(mins,maxs)
assert max(abs(u-(x+.1645)/.329) for x,u in pairs)<1e-4,pairs
# Badges are the same surfaces under tiny intentional glyph-only reflection.
# In reflected Blender packet Y equals actual Unity Z. Screen right:
# rear +X, driver-side (-X camera) -Z, passenger-side (+X camera) +Z.
badge={}
for name,axis,center in [('SM_EC_RearSS',0,0.),('SM_EC_SideSS_L',1,.530),('SM_EC_SideSS_R',1,.530)]:
 p=a[name];q=b[name]
 for P,Q in zip(p['v'],q['v']):
  wanted=list(P);wanted[axis]=2*center-P[axis]
  assert maxp(wanted,Q)<1e-5,(name,wanted,Q)
 assert all(cycleeq(tuple(reversed(f)),g) for f,g in zip(p['f'],q['f'])),name
 for normals0,normals1 in zip(p['n'],q['n']):
  assert normals0.keys()==normals1.keys()
  for i,N in normals0.items():
   want=list(N);want[axis]*=-1
   assert Vector(want).normalized().dot(Vector(normals1[i]).normalized())>.995,(name,want,normals1[i])
 # Per-corner UV remains associated with original vertex in reversed winding.
 for layer in p['uv']:
  uv0=uv_by_face(p,layer);uv1=uv_by_face(q,layer)
  for A,B in zip(uv0,uv1):
   assert A.keys()==B.keys()
   for i,UV in A.items():assert maxp(UV,B[i])<1e-6,(name,UV,B[i])
 center_old=[sum(v[j] for v in p['v'])/len(p['v']) for j in range(3)]
 center_new=[sum(v[j] for v in q['v'])/len(q['v']) for j in range(3)]
 if axis==0:assert center_new[0]>.60,(name,center_new)
 else:assert abs((center_old[1]+center_new[1])*.5-.53)<.00001,(name,center_old,center_new)
 badge[name]={'oldCenter':center_old,'newCenter':center_new,'reflectionAxis':'X' if axis==0 else 'Z(Unity)/Y(export Blender)',
   'windingReversed':True,'UVCorrespondence':'exact','normalsReflected':'PASS',
   'projection':'rear +X' if axis==0 else ('driver side -Z' if name.endswith('_L') else 'passenger side +Z')}
report={'oldFbxSha256':sha(oldpath),'newFbxSha256':sha(newpath),
 'objects':len(a),'meshCount':sum(x['type']=='MESH' for x in a.values()),
 'triangleCount':sum(x.get('ntri',0) for x in a.values()),
 'allMatricesAndParentsUnchanged':True,'bitwiseIdenticalMeshPackets':sum(x['type']=='MESH' for x in a.values())-len(changed),
 'numericallyEquivalentUnchangedMeshes':sum(x['type']=='MESH' for x in a.values())-len(special),
 'roundoffOnlyMeshes':roundoff,
 'onlySemanticallyChangedMeshes':sorted(special),'plate':{'geometryWindingNormalsUnchanged':True,'flipUOnly':'PASS',
 'unityScreenRightUIncreases':'PASS','projectedXURange':[mins,maxs]},
 'badges':badge}
with open(reportpath,'w',encoding='utf8') as f:json.dump(report,f,indent=2)
print('BODY_LABEL_DIFF PASS',json.dumps(report,indent=2))
