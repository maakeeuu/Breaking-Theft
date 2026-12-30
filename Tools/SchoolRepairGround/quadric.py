"""Blender quadric simplification of physical meshes only, validated bidirectionally against source samples."""
from pathlib import Path
import struct,numpy as np,bmesh,bpy,math
from mathutils.bvhtree import BVHTree
D=Path(__file__).parent
inp=(D/'SchoolContact.phy').open('rb');out=(D/'SchoolContact.final.tmp').open('wb')
u=lambda:struct.unpack('<i',inp.read(4))[0]
magic=u();count=u();out.write(struct.pack('<II',magic,count));before=after=0;worst=0
def ok(v,f,V,F,tol):
 # Full source vertex set and deterministic centre/long-edge samples from simplified mesh.
 tree=BVHTree.FromPolygons(V.tolist(),F.tolist(),all_triangles=True)
 for p in v:
  h=tree.find_nearest(p,tol)
  if h[0] is None:return False
 tree=BVHTree.FromPolygons(v.tolist(),f.tolist(),all_triangles=True)
 centers=(V[F[:,0]]+V[F[:,1]]+V[F[:,2]])/3
 for pts in [V,centers,(V[F[:,0]]+V[F[:,1]])*.5,(V[F[:,1]]+V[F[:,2]])*.5,(V[F[:,0]]+V[F[:,2]])*.5]:
  for p in pts:
   if tree.find_nearest(p,tol)[0] is None:return False
 return True
for _ in range(count):
 n=inp.read(u());k,nv,nf=struct.unpack('<iii',inp.read(12));v=inp.read(nv*12);f=inp.read(nf*12);before+=nf
 if nf>440:
  vs=np.frombuffer(v,'<f4').reshape(-1,3);fs=np.frombuffer(f,'<i4').reshape(-1,3)
  data=bpy.data.meshes.new('Scratch');data.from_pydata(vs.tolist(),[],fs.tolist());data.update()
  obj=bpy.data.objects.new('Temp',data);bpy.context.scene.collection.objects.link(obj)
  mod=obj.modifiers.new('Contacts','DECIMATE');mod.use_collapse_triangulate=True
  try:
   tol=.006 if k==1 or any(x in n.lower() for x in [b'stair',b'floor',b'tread',b'switchback',b'wall',b'slab',b'aisle',b'jamb',b'lining',b'envelope']) else .025
   for ratio in (.035,.12,.32):
    mod.ratio=ratio;bpy.context.view_layer.update();ed=obj.evaluated_get(bpy.context.evaluated_depsgraph_get());nd=ed.to_mesh()
    nd.calc_loop_triangles();V=np.empty((len(nd.vertices),3),'<f4');F=np.empty((len(nd.loop_triangles),3),'<i4')
    nd.vertices.foreach_get('co',V.ravel());nd.loop_triangles.foreach_get('vertices',F.ravel());ed.to_mesh_clear()
    if not len(F) or len(F)>=nf:continue
    if ok(vs,fs,V,F,tol):
     nv=len(V);nf=len(F);v=V.tobytes();f=F.tobytes();worst=max(worst,tol);break
  finally:bpy.data.objects.remove(obj,do_unlink=True);bpy.data.meshes.remove(data)
 after+=nf;out.write(struct.pack('<i',len(n)));out.write(n);out.write(struct.pack('<iii',k,nv,nf));out.write(v);out.write(f)
out.close();(D/'SchoolContact.final.tmp').replace(D/'SchoolContact.final');print('CONTACT QUADRIC',count,before,'->',after,'max tolerance',worst,flush=True)
