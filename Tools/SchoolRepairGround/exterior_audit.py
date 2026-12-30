"""Local offline audit of exterior *grade only* against preserved input. Unity CC QA is separate."""
import struct,numpy as np,json
from mathutils.bvhtree import BVHTree
from pathlib import Path
D=Path(__file__).parent
fac=[[0,1,3],[0,3,2],[4,6,7],[4,7,5],[0,4,5],[0,5,1],[2,3,7],[2,7,6],[0,2,6],[0,6,4],[1,5,7],[1,7,3]]
def load(path):
 f=path.open('rb');r=lambda:struct.unpack('<i',f.read(4))[0];hdr=r();count=r(); vv=[];ff=[];ln=0
 for i in range(count):
  n=f.read(r()).decode();k=r();nv=r();nf=r();v=np.frombuffer(f.read(nv*12),'<f4').reshape(-1,3);pol=np.frombuffer(f.read(nf*12),'<i4').reshape(-1,3)
  if k not in [1,6]:continue
  if k==6:
   a,b=v.tolist();v=np.array([[x,y,z] for x in (a[0],b[0]) for y in (a[1],b[1]) for z in (a[2],b[2])]);pol=np.array(fac)
  vv.append(v);ff.append(pol+ln);ln+=len(v)
 return BVHTree.FromPolygons(np.concatenate(vv).tolist(),np.concatenate(ff).tolist(),all_triangles=True)
aa=load(D/'SchoolContact.sgc');bb=load(D/'SchoolContact.final');errors=[];miss0=miss1=0;worst=None
for x in np.arange(-35.891,43.,.22):
 for z in np.arange(-61.697,35.,.22):
  if not (-30<=x<=32 and -24<=z<=35 or -36<=x<=43 and -61.8<=z<=-15.8):continue
  p=(x,2.7,z);a=aa.ray_cast(p,(0,-1,0),5);b=bb.ray_cast(p,(0,-1,0),5)
  if a[0]==None:miss0+=1
  if b[0]==None:miss1+=1
  if a[0]!=None and b[0]!=None:
   e=abs(a[0].y-b[0].y);errors.append(e)
   if worst is None or e>worst[0]:worst=[e,x,z]
r={'joint_samples':len(errors),'original_misses':miss0,'new_misses':miss1,'median_error_m':np.median(errors),'p99_error_m':np.quantile(errors,.99),'max_error_m_xz':worst,'over_1cm':sum(e>.01 for e in errors)}
(D/'exterior_coverage.json').write_text(json.dumps(r,indent=2));print(r,flush=True)
