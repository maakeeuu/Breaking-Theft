from pathlib import Path
import struct,numpy as np,math
from mathutils.bvhtree import BVHTree
D=Path(__file__).parent
fac=[[0,1,3],[0,3,2],[4,6,7],[4,7,5],[0,4,5],[0,5,1],[2,3,7],[2,7,6],[0,2,6],[0,6,4],[1,5,7],[1,7,3]]
def bv(src):
 f=src.open('rb');r=lambda:struct.unpack('<i',f.read(4))[0];hdr=r();count=r(); vv=[];ff=[];ln=0
 for i in range(count):
  n=f.read(r()).decode();k=r();nv=r();nf=r();v=np.frombuffer(f.read(nv*12),'<f4').reshape(-1,3);ix=np.frombuffer(f.read(nf*12),'<i4').reshape(-1,3)
  if not (n.startswith('ART.Stair') or ('EXT.Gallery' in n and 'envelope' in n)):continue
  if k==4:
   a,b=v.tolist();v=np.array([[x,y,z] for x in (a[0],b[0]) for y in (a[1],b[1]) for z in (a[2],b[2])]);ix=np.array(fac)
  vv.append(v);ff.append(ix+ln);ln+=len(v)
 return BVHTree.FromPolygons(np.concatenate(vv).tolist(),np.concatenate(ff).tolist(),all_triangles=True)
tree=bv(D/'SchoolContact.sgc');holes=[]
for lane,(x,z0,sgn,y) in enumerate([(-26.87,-9.95,-1,.285),(-28.4,-13.43,1,2.3865)]):
 for k in range(13):
  z=z0+sgn*k*.29
  for dz in [0,-.00015,.00015,-.00065,.00065]:
   y0=y+k*4.203/24
   h=tree.ray_cast((x,y0+.10,z+dz),(0,-1,0),.37)
   if h[0] is None:holes.append((lane,k,dz))
print('Exact art seam ray misses',len(holes),holes,flush=True)
