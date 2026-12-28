"""Weld/dissolve *coplanar* proxy detail. Run with native Blender. Do not edit visual art."""
from pathlib import Path
import struct,numpy as np,bmesh,bpy,math
from mathutils import Vector
D=Path(__file__).parent
inp=(D/'SchoolContact.sgc').open('rb');out=(D/'SchoolContact.phy').open('wb')
u=lambda:struct.unpack('<i',inp.read(4))[0]
magic=u();count=u();out.write(struct.pack('<II',magic,count));before=after=0
for _ in range(count):
 n=inp.read(u());k,nv,nf=struct.unpack('<iii',inp.read(12));v=inp.read(nv*12);f=inp.read(nf*12)
 if nf>80:
  vs=np.frombuffer(v,dtype='<f4').reshape(-1,3)
  fs=np.frombuffer(f,dtype='<i4').reshape(-1,3)
  data=bpy.data.meshes.new('Scratch');data.from_pydata(vs.tolist(),[],fs.tolist());data.update()
  bm=bmesh.new();bm.from_mesh(data)
  try:
   # Preserve true geometric boundaries. No arbitrary target-ratio simplification on stairs.
   bmesh.ops.dissolve_limit(bm,angle_limit=math.radians(.36),use_dissolve_boundaries=False,verts=bm.verts[:],edges=bm.edges[:],delimit=set())
   bmesh.ops.triangulate(bm,faces=bm.faces[:]);bm.verts.index_update(); vv=np.asarray([pt.co[:] for pt in bm.verts],dtype='<f4')
   ff=np.asarray([[p.index for p in fa.verts] for fa in bm.faces if len(fa.verts)==3],dtype='<i4')
   if len(ff) and len(ff)<nf:
    v=vv.tobytes();f=ff.tobytes();nv=len(vv)
  finally:bm.free();bpy.data.meshes.remove(data)
 before+=nf;nf=len(f)//12;after+=nf
 out.write(struct.pack('<i',len(n)));out.write(n);out.write(struct.pack('<iii',k,nv,nf));out.write(v);out.write(f)
out.close();print('PLANAR COLLISION DERIVATIVE',count,'nodes',before,'->',after,flush=True)
