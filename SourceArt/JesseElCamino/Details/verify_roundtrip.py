from pathlib import Path
import bpy,bmesh,json,math
from mathutils import Vector, Matrix
ROOT=Path(__file__).parent
bpy.ops.object.select_all(action="SELECT");bpy.ops.object.delete(use_global=False)
bpy.ops.import_scene.fbx(filepath=str(ROOT/"ElCaminoDetails.fbx"))
objects={o.name:o for o in bpy.context.scene.objects}
ref=json.loads((ROOT/"Validation.json").read_text(encoding="utf-8"))
S=Matrix.Diagonal((1,-1,1)) if ref.get("exportReflectionY",False) else Matrix.Identity(3)
errors=[]
def check(ok,label):
 if not ok:errors.append(label)
for n,a in ref["anchors"].items():
 o=objects.get(n);check(o is not None,"missing anchor "+n)
 if o:
  check((o.matrix_world.translation-S@Vector(a["position"])).length<.003,"position "+n+" "+str(o.matrix_world.translation));check(all(abs(v-1)<.001 for v in o.matrix_world.to_scale()),n+" non-unit anchor scale")
  expected=S@Matrix(a["basis"]).transposed()@S; got=o.matrix_world.to_3x3()
  check(max(abs(got[i][j]-expected[i][j]) for i in range(3) for j in range(3))<.003,"basis "+n)
for n in ["FL","FR","RL","RR"]:
 key="JEC_Wheel_"+n;o=objects[key+"_Tire"];anchor=objects[key]
 check(o.parent==anchor,"tire parent "+n);vs=[o.matrix_world@v.co for v in o.data.vertices]
 b=[(min(v[i] for v in vs),max(v[i] for v in vs)) for i in range(3)]
 check(abs((b[2][1]-b[2][0])-.67)<.006,"diameter "+n+str(b))
 check(abs(b[2][0])<.006,"ground contact "+n+str(b))
 bm=bmesh.new();bm.from_mesh(o.data);check(all(e.is_manifold for e in bm.edges),"tire nonmanifold "+n);bm.free()
 o.data.calc_loop_triangles()
 print(key, "bounds",b,"tris",len(o.data.loop_triangles))
for name in ('JEC_SpeedNeedle_Pointer','JEC_TachNeedle_Pointer'):
 o=objects.get(name);check(o is not None,'missing needle face '+name)
 if o:
  normal=o.matrix_world.to_3x3().inverted().transposed() @ o.data.polygons[0].normal
  print(name,'world normal',list(normal.normalized()))
  check(normal.normalized().y*S[1][1]>.99,name+' faces away from driver')
mesh_objs=[o for o in bpy.context.scene.objects if o.type=="MESH"]
check(len(mesh_objs)==ref["mesh_count"],"mesh count")
for o in mesh_objs:
 check(len(o.data.materials)==1,o.name+" not single mat")
 check(bool(o.data.uv_layers),o.name+" missing UV")
 check(all(abs(v-1)<.001 for v in o.matrix_world.to_scale()),o.name+" non-unit world scale "+str(o.matrix_world.to_scale()))
 o.data.calc_loop_triangles()
 check(not any(f.area<1e-10 for f in o.data.polygons),o.name+" degenerate")
total=sum(len(o.data.loop_triangles) for o in mesh_objs)
print("ROUNDTRIP mesh",len(mesh_objs),"triangles",total,"anchors",len(ref["anchors"]),"errors",errors)
assert not errors,errors
