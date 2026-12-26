"""VEX Phase II. Extract contact-aligned low-dimensional movement from licensed CMU ASF/AMC.
Run with Blender 5.3 -b --python PATH -- INPUT_DIR OUTPUT_JSON. No file/network operations outside supplied args.
Adapted locomotion data is for game use, not standalone resale. No third-party executable code.
"""
from pathlib import Path
import math,sys,re,json,hashlib
from mathutils import Vector as V,Euler,Matrix
from statistics import median,mean
D=math.degrees
def mat(values): return Euler(tuple(map(math.radians,values)),'XYZ').to_matrix()
def read_asf(path):
 sections=path.read_text().split(':bonedata',1)[1].split(':hierarchy'); bones={}
 for block in re.findall(r'\bbegin\s+(.*?)\s+end\b',sections[0],re.S):
  lines={t[0]:t[1:] for l in block.splitlines() if (t:=l.strip().split())}
  name=lines['name'][0]; axis=mat(list(map(float,lines['axis'][:3]))); length=float(lines['length'][0])*.0254/.45
  bones[name]=(V(tuple(map(float,lines['direction'])))*length,axis,axis.inverted(),lines.get('dof',[]))
 hierarchy=[l.strip().split() for l in sections[1].splitlines() if len(l.strip().split())>1]
 return bones,hierarchy
def read_amc(path):
 frames=[]; f=None
 for l in path.read_text().splitlines():
  t=l.strip().split()
  if not t or t[0].startswith(('#',':')):continue
  if len(t)==1 and t[0].isdigit():f={};frames.append(f)
  else:f[t[0]]=list(map(float,t[1:]))
 return frames
def fk(data,bones,hierarchy):
 r=data['root']; pos={'root':V(r[:3])*.0254/.45}; rot={'root':mat(r[3:])}
 for h in hierarchy:
  parent=h[0]
  for child in h[1:]:
   direction,c,ci,dof=bones[child];a=[0.,0.,0.]
   for key,val in zip(dof,data.get(child,[])):a['xyz'.index(key[1])]=val
   rot[child]=rot[parent]@c@mat(a)@ci;pos[child]=pos[parent]+rot[child]@direction
 return pos,rot
def lerp(a,b,t):return a+(b-a)*t
def clip(v,a,b):return max(a,min(b,v))
def extract(path,bones,hierarchy,isrun):
 fs=[fk(f,bones,hierarchy) for f in read_amc(path)];up=V((0,1,0))
 front=fs[-1][0]['root']-fs[0][0]['root'];front.y=0;front.normalize()
 right=front.cross(up).normalized()
 def local(v):return V((v.dot(right),v.y,v.dot(front)))
 def angles_rot(r):
  u=local(r@up); x=local(r@V((-1,0,0)));return [D(math.atan2(u.z,u.y)),D(math.atan2(-x.z,x.x)),D(math.atan2(x.y,x.x))]
 def arm(v,ref):
  v=local(v).normalized();return [D(math.atan2(-v.z,-v.y))-ref,0,D(math.asin(clip(v.x,-1,1)))]
 rows=[]
 for pos,rot in fs:
  row={};row['root']=list(local(pos['root']))
  for dest,b in [('pelvis','root'),('lumbar','lowerback'),('chest','thorax'),('neck','lowerneck'),('head','head')]:row[dest]=angles_rot(rot[b])
  for s in 'lr':
   # Rotate relative to the game's A-pose; avoid injecting CMU T-pose offsets into the game.
   sh=arm(pos[s+'humerus']-pos[s+'clavicle'],8.5);fo=arm(pos[s+'radius']-pos[s+'humerus'],-12.5)
   sh[2]-=(-1 if s=='l' else 1)*14.4;fo[2]-=(-1 if s=='l' else 1)*4.0
   row['arm'+s]=sh;row['fore'+s]=fo
   ank=local(pos[s+'tibia']-pos['root']);foot=local(pos[s+'foot']-pos[s+'tibia'])
   row['shoe'+s]=[ank.z,pos[s+'tibia'].y,D(math.atan2(-foot.y,max(.001,foot.z)))]
  rows.append(row)
 # Heel strike just after maximum forward ankle excursion. Auto-detect complete ipsilateral cycles.
 trace=[r['shoel'][0] for r in rows];peaks=[]
 for n in range(3,len(trace)-3):
  if trace[n]==max(trace[n-3:n+4]) and (not peaks or n-peaks[-1]>32):peaks.append(n)
 pairs=[(a,b) for a,b in zip(peaks,peaks[1:]) if (55 if isrun else 92)<b-a<(125 if isrun else 180)]
 if not pairs:raise ValueError(('no closed cycle',len(rows),peaks))
 data=[]
 for a,b in pairs:
  # Recover stable torso/root from actual measurement. Retain lateral sway; remove linear world travel.
  ss=[]
  for i in range(49):
   u=i/48;f=a+(b-a)*u;ix=min(len(rows)-2,int(f));t=f-ix
   v={k:[lerp(x,y,t) for x,y in zip(rows[ix][k],rows[ix+1][k])] for k in rows[ix]}
   for j in (0,2):v['root'][j]-=lerp(rows[a]['root'][j],rows[b]['root'][j],u)
   ss.append(v)
  step=(rows[b]['root'][2]-rows[a]['root'][2])*.5
  floor=min(r['shoe'+s][1] for r in ss for s in 'lr')
  for r in ss:
   for s in 'lr':
    z,y,p=r['shoe'+s];r['shoe'+s]=[z/step,max(0,y-floor),p]
  data.append(ss)
 vals=[{k:[mean(d[i][k][j] for d in data) for j in range(3)] for k in rows[0]} for i in range(49)]
 # Zero cycle-wide drift at the seam (short symmetric correction), remove natural yaw bias from studio path.
 for k in vals[0]:
  for j in range(3):
   seam=(vals[0][k][j]+vals[-1][k][j])/2; d0=seam-vals[0][k][j];d1=seam-vals[-1][k][j]
   for i,z in enumerate(vals):
    z[k][j]+=d0*max(0,1-i/7)**2+d1*max(0,1-(48-i)/7)**2
 for k in ('pelvis','lumbar','chest','neck','head'):
  bias=mean(r[k][1] for r in vals)
  for r in vals:r[k][1]-=bias
 for j in range(3):
  offset=(max(r['root'][1] for r in vals) if j==1 else mean(r['root'][j] for r in vals))
  for r in vals:r['root'][j]-=offset
 print(path.name,'frames',len(fs),'peaks',peaks,'cycles',pairs,'selected step',step,'chest',[(round(min(r['chest'][i] for r in vals),1),round(max(r['chest'][i] for r in vals),1)) for i in range(3)],'arm',[(round(min(r[k][0] for r in vals),1),round(max(r[k][0] for r in vals),1)) for k in ('arml','forel')])
 return dict(name=path.name,fps=120,frames=len(fs),cyclePairs=[[a+1,b+1] for a,b in pairs],samples=vals)
if __name__=='__main__':
 ip,out=map(Path,sys.argv[sys.argv.index('--')+1:]);a=ip/'02.asf';b,h=read_asf(a)
 payload=dict(credit='CMU Graphics Lab Motion Capture Database, NSF EIA-0196217. Embedded game use; do not resell standalone.',url='https://mocap.cs.cmu.edu/search.php?subjectnumber=2',source_sha256={p.name:hashlib.sha256(p.read_bytes()).hexdigest() for p in (a,ip/'02_01.amc',ip/'02_03.amc')},walk=extract(ip/'02_01.amc',b,h,False),run=extract(ip/'02_03.amc',b,h,True))
 out.parent.mkdir(parents=True,exist_ok=True);out.write_text(json.dumps(payload,separators=(',',':')),encoding='utf-8')
