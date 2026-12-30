"""Sample large real supporting/blocking faces, not a reconstruction of architectural layout.
Check pre- vs post-simplification on both exterior grades and inside structural families."""
import numpy as np,struct,json,re
from pathlib import Path
from mathutils.bvhtree import BVHTree
D=Path(__file__).parent
def read(p):
 f=p.open('rb');r=lambda:struct.unpack('<I',f.read(4))[0];hdr=r();num=r();d={}
 for i in range(num):
  name=f.read(r()).decode();k=r();nv=r();nf=r();v=np.frombuffer(f.read(nv*12),'<f4').reshape(-1,3);ix=np.frombuffer(f.read(nf*12),'<i4').reshape(-1,3)
  d[name]=(k,v,ix)
 return d
raw=read(D/'SchoolContact.sgc');out=read(D/'SchoolContact.final')
samples=0;worst=0;bad=[];matched=0
for name,(k,V,F) in raw.items():
 if k not in [1,2]:continue
 if k==2 and not re.search('walls and base|structural wall|insulated wall|bearing slab|mezzanine with stair|flooring|hero_finish_blue|sprung maple floor|gallery envelope|gallery .*lining|switchback .*flights|stair .*treads|concrete concourse|glazed passage|walkway .*capped finish|jamb|column steel|double-pitch deck|main deck|wall.*glass|stepped aisles',name,re.I):continue
 original=BVHTree.FromPolygons(V.tolist(),F.tolist(),all_triangles=True);_,v,f=out[name];tree=BVHTree.FromPolygons(v.tolist(),f.tolist(),all_triangles=True)
 a,b,c=V[F[:,0]],V[F[:,1]],V[F[:,2]];N=np.cross(b-a,c-a);ar=np.linalg.norm(N,axis=1)
 mask=ar>.03; a,b,c,N,ar=a[mask],b[mask],c[mask],N[mask],ar[mask];N=N/ar[:,None]
 if not len(N):continue
 # Inset barycentric samples on every sizable triangle, far from tessellation seams.
 misses=0;local=0;num=0
 for u,w in [(1/3,1/3),(.72,.12),(.12,.72),(.12,.12)]:
  pts=a*u+b*w+c*(1-u-w)
  for p,n in zip(pts,N):
   base=original.ray_cast(p+.09*n,-n,.18);hit=tree.ray_cast(p+.09*n,-n,.18);samples+=1;num+=1
   if hit[0] is None:misses+=1;continue
   err=abs(base[3]-hit[3]) if base[0] is not None else .0;matched+=1;local=max(local,err);worst=max(worst,err)
 if misses or local>.007:bad.append([name,num,misses,round(local,5)])
r={'samples':samples,'matched':matched,'max_first_intersection_delta_m':worst,'flagged_families':bad,
   'note':'A nearer face on the same detailed assembly can occlude the sampled source triangle; first-hit shift is not necessarily a change. Follow up against linked source triangles.'}
(D/'critical-surfaces.json').write_text(json.dumps(r,indent=2,ensure_ascii=False),encoding='utf8')
print(samples,matched,worst,len(bad),'missed',sum(b[2] for b in bad),flush=True)
