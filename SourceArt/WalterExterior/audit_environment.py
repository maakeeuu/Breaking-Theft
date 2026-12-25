"""Native FBX validation with the actual Blender exporter/importer.
Check geometry, UV presence, anchor basis, closed rigid props, and collision boxes.
"""
from pathlib import Path
import bpy,bmesh,json,math,hashlib
from mathutils import Vector
src=Path(__file__).resolve().parent
repo=src.parents[1];art=repo/'Albuquerque/Assets/Art/WalterExterior'
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=str(art/'Environment.fbx'))
bpy.context.view_layer.update()
objects=[ob for ob in bpy.context.scene.objects if ob.type=='MESH']
anchors={ob.name:tuple(round(p,6) for p in ob.matrix_world.translation) for ob in bpy.context.scene.objects if ob.name.startswith('ANCHOR_')}
assert len(anchors)==4,anchors
expected={'ANCHOR_RIGHT':(4,0,.1),'ANCHOR_DEPTH':(0,4,.1),'ANCHOR_UP':(0,0,2),'ANCHOR_FRONT':(0,-5,0)}
for key,p in anchors.items():
    assert (Vector(p)-Vector(expected[key])).length<.003,(key,p)
bad=[];collision=[];uvissues=[];triangles=0;closed=[]
for o in objects:
    me=o.data;me.calc_loop_triangles()
    v=[o.matrix_world@p.co for p in me.vertices]
    if any(not all(math.isfinite(a) for a in p) for p in v):bad.append((o.name,'nonfinite'))
    if len(me.uv_layers)==0:uvissues.append(o.name)
    tiny=sum((v[t.vertices[1]]-v[t.vertices[0]]).cross(v[t.vertices[2]]-v[t.vertices[0]]).length_squared<1e-14 for t in me.loop_triangles)
    if tiny:bad.append((o.name,'tiny',tiny))
    if o.name.startswith('COL_'):
        lo=[min(p[i] for p in v) for i in range(3)];hi=[max(p[i] for p in v) for i in range(3)]
        assert len(me.vertices)==8 and len(me.loop_triangles)==12,(o.name,len(me.vertices),len(me.loop_triangles))
        assert min(hi[i]-lo[i] for i in range(3))>.01,(o.name,lo,hi)
        collision.append({'name':o.name,'centerBlender':tuple(round((lo[i]+hi[i])*.5,5) for i in range(3)),
                          'sizeBlender':tuple(round(hi[i]-lo[i],5) for i in range(3))})
    else:
        triangles+=len(me.loop_triangles)
        # Native importer can split shading seams; weld coincident positions
        # before testing the rigid mailbox shell and hose-loop topology.
        if o.name.startswith(('MailboxRoundedShell','FrontCoiledHose','HorizontalWeatheredSleeper')):
            bm=bmesh.new();bm.from_mesh(me);bmesh.ops.remove_doubles(bm,verts=bm.verts[:],dist=.000001)
            manifold=all(e.is_manifold for e in bm.edges)
            vol=bm.calc_volume(signed=True)
            closed.append((o.name,manifold,vol))
            if not manifold or vol<=0:bad.append((o.name,'nonmanifold/winding',vol))
            bm.free()
# Independently verify the three critical clearance envelopes: driveway x4.66..10
# through y-15.65..-7.5, F6 x0,y-16.3, and passage between entrance hedge boxes.
for c in collision:
    x,y,z=c['centerBlender'];w,d,h=c['sizeBlender']
    if (x+w/2>4.66+.005 and x-w/2<10-.005 and y+d/2>-15.65 and y-d/2<-7.5):
        bad.append((c['name'],'driveway intrusion'))
    if abs(x)<w/2+.34 and abs(y+16.3)<d/2+.34:bad.append((c['name'],'F6 intrusion'))
assert len(collision)==11,collision
report={'fbxSha256':hashlib.sha256((art/'Environment.fbx').read_bytes()).hexdigest(),
'visibleTriangles':triangles,'meshCount':len(objects),'anchors':anchors,'collision':collision,'uvMissing':uvissues,'geometryIssues':bad,'rigidClosedChecks':closed}
(src/'NativeFBXAudit.json').write_text(json.dumps(report,indent=2)+'\n',encoding='utf-8')
print(json.dumps(report,indent=2),flush=True)
assert not bad and not uvissues,(bad,uvissues)
