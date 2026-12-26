"""Phase III source, not a retargeted game skeleton. Read *bare* CMU semantic skeleton samples.
The ASF/AMC loader has distal named points, the GLB source has proximal named pivots.
Use the mapped anatomical landmark convention in both cases; never import skins or code.
Blender -b --python-exit-code 1 --python this.py -- RAW_FOLDER OUT_JSON
"""
import sys,math,json,struct,hashlib
from pathlib import Path
from statistics import median,mean
from mathutils import Vector as V,Quaternion as Q
import bisect
sys.path.insert(0,str(Path(__file__).parent))
from vex_phase2_capture import read_asf,read_amc,fk
def glb(path):
 b=path.read_bytes();n=struct.unpack_from('<I',b,12)[0];g=json.loads(b[20:20+n]);data=b[28+n:];nodes=g['nodes'];anim=g['animations'][0];chan={}
 def buf(i):
  a=g['accessors'][i];v=g['bufferViews'][a['bufferView']];z={'SCALAR':1,'VEC3':3,'VEC4':4}[a['type']]
  assert a['componentType']==5126 and 'sparse' not in a;offset=v.get('byteOffset',0)+a.get('byteOffset',0);step=v.get('byteStride',z*4)
  return [struct.unpack_from('<%df'%z,data,offset+k*step) for k in range(a['count'])]
 for c in anim['channels']:
  s=anim['samplers'][c['sampler']];chan[c['target']['node'],c['target']['path']]=(buf(s['input']),buf(s['output']))
 times=[v[0] for v in next(iter(chan.values()))[0]];parents={ch:i for i,k in enumerate(nodes) for ch in k.get('children',[])}
 def sample(i,k,t,default):
  key=i,k
  if key not in chan:return default
  ts,vals=chan[key];times1=[x[0] for x in ts] if len(ts)!=len(times) else times
  ix=max(0,min(len(ts)-1,bisect.bisect_right(times1,t+.000001)-1));return vals[ix]
 rows=[]
 for t in times:
  pos={};rot={};ps=[];rs=[]
  for i,node in enumerate(nodes):
   q=sample(i,'rotation',t,node.get('rotation',(0,0,0,1)));q=Q((q[3],q[0],q[1],q[2]));v=V(sample(i,'translation',t,node.get('translation',(0,0,0))))
   if i in parents:
    j=parents[i];v=ps[j]+rs[j]@v;q=rs[j]@q
   ps.append(v);rs.append(q);pos[node['name']]=v;rot[node['name']]=q
  rows.append(pos)
 return rows,round(1/median(b-a for a,b in zip(times,times[1:])))
def amc(path):
 bones,h=read_asf(path.with_name(path.name[:2]+'.asf'))
 frames=[]
 for f in read_amc(path):
  end,rot=fk(f,bones,h);pos={'root':end['root']}
  for group in h:
   for c in group[1:]:pos[c]=end[group[0]]
  frames.append(pos)
 return frames,120
def semantic(fs,fps):
 up=V((0,1,0));front=fs[-1]['root']-fs[0]['root'];front.y=0
 if front.length<.28:front=(fs[len(fs)//2]['ltoes']-fs[len(fs)//2]['lfoot']);front.y=0
 front.normalize();right=front.cross(up).normalized()
 if sum((p['rfemur']-p['lfemur']).dot(right) for p in fs)<0:right.negate()
 def local(p):return V((p.dot(right),p.y,p.dot(front)))
 def basis(v,axis):
  u=local(v).normalized();a=local(axis).normalized()
  return [math.degrees(math.atan2(u.z,u.y)),math.degrees(math.atan2(-a.z,a.x)),math.degrees(math.atan2(a.y,max(.05,a.x)))]
 def arm(v,neutral):v=local(v).normalized();return [math.degrees(math.atan2(-v.z,-v.y))-neutral,0,math.degrees(math.asin(max(-1,min(1,v.x))))]
 rows=[]
 for p in fs:
  hip=p['rfemur']-p['lfemur'];sh=p['rhumerus']-p['lhumerus'];a={'root':list(local(p['root']))}
  for name,k,side in [('pelvis','lowerback',hip),('lumbar','upperback',hip*.58+sh*.42),('chest','thorax',sh),('neck','lowerneck',sh),('head','head',sh)]:
   lo,hi={'pelvis':('root','upperback'),'lumbar':('lowerback','thorax'),'chest':('upperback','lowerneck'),'neck':('thorax','head'),'head':('upperneck','head')}[name]
   a[name]=basis(p[hi]-p[lo],side)
  for s in 'lr':
   sg=1 if s=='r' else -1
   a['arm'+s]=arm(p[s+'radius']-p[s+'humerus'],8.5);a['arm'+s][2]-=sg*14.4
   a['fore'+s]=arm(p[s+'wrist']-p[s+'radius'],-12.5);a['fore'+s][2]-=sg*4
   foot=p[s+'foot'];toe=local(p[s+'toes']-foot);aft=local(foot-p['root']);a['shoe'+s]=[aft.z,foot.y,math.degrees(math.atan2(-toe.y,max(.001,toe.z)))]
  rows.append(a)
 return rows
def cyc(rows,fps,run):
 tr=[r['shoel'][0] for r in rows];fs=len(tr);peaks=[i for i in range(2,fs-2) if tr[i]==max(tr[max(0,i-2):i+3]) and tr[i]>.01]
 pairs=[(a,b) for a,b in zip(peaks,peaks[1:]) if (.44 if run else .77)<(b-a)/fps<(1.10 if run else 1.7)]
     # Take a complete right-contact cycle if the short sample begins with the opposite leg.
 if not pairs:
  rr=[r['shoer'][0] for r in rows];pp=[i for i in range(2,fs-2) if rr[i]==max(rr[i-2:i+3]) and rr[i]>.01]
  rp=[(a,b) for a,b in zip(pp,pp[1:]) if (.44 if run else .77)<(b-a)/fps<(1.10 if run else 1.7)]
  if not rp:return None,{'reason':'no complete contact cycle','peaksL':peaks,'peaksR':pp}
  pairs=rp;right_first=True
 else:right_first=False
 clips=[];speeds=[];steps=[]
 for a,b in pairs:
  step=(rows[b]['root'][2]-rows[a]['root'][2])*.5
  if step<.19:continue
  sole=min(r['shoe'+s][1] for r in rows[a:b+1] for s in 'lr');seq=[]
  for i in range(49):
   u=i/48;t=a+u*(b-a);k=min(b-1,int(t));w=t-k
   r={n:[x+(y-x)*w for x,y in zip(v,rows[k+1][n])] for n,v in rows[k].items()}
   for j in (0,2):r['root'][j]-=rows[a]['root'][j]+u*(rows[b]['root'][j]-rows[a]['root'][j])
   for s in 'lr':z,h,pi=r['shoe'+s];r['shoe'+s]=[z/step,max(0,h-sole),pi]
   seq.append(r)
  if right_first:
   # Rotate samples to this take's measured L ankle anterior maximum, not a forced mirrored take.
   cut=max(range(48),key=lambda i:seq[i]['shoel'][0]);seq=seq[cut:48]+seq[:cut]+[seq[cut]]
  clips.append(seq);speeds.append(2*step*fps/(b-a));steps.append(step)
 if not clips:return None,{'reason':'stationary cycle'}
 out=[{n:[mean(c[i][n][j] for c in clips) for j in range(3)] for n in clips[0][0]} for i in range(49)]
 for n in out[0]:
  for j in range(3):
   seam=(out[0][n][j]+out[-1][n][j])*.5; da=seam-out[0][n][j];db=seam-out[-1][n][j]
   for i,z in enumerate(out):z[n][j]+=da*max(0,1-i/8)**2+db*max(0,1-(48-i)/8)**2
   # Cyclic low-pass for source marker jitter, retaining contact landmarks and original left/right asymmetry.
   vs=[a[n][j] for a in out[:48]];b=[(.06*vs[(i-2)%48]+.24*vs[(i-1)%48]+.40*vs[i]+.24*vs[(i+1)%48]+.06*vs[(i+2)%48]) for i in range(48)]
   for i,z in enumerate(out):z[n][j]=b[i%48]
 for n in ('root','pelvis','lumbar','chest','neck','head'):
  for j in range(3):
   vals=[r[n][j] for r in out[:-1]];off=(max(vals) if j==1 else mean(vals)) if n=='root' else mean(vals) if j>0 else 0
   for r in out:r[n][j]-=off
 return out,dict(fps=fps,frames=fs,cycles=pairs,stepM=mean(steps),speedMPS=mean(speeds))
def run(raw,out):
 db={};meta={}
 for f in sorted(raw.iterdir()):
  if f.suffix not in ('.glb','.amc'):continue
  fs,fps=(glb if f.suffix=='.glb' else amc)(f);rows=semantic(fs,fps)
  t,info=cyc(rows,fps,f.name.startswith(('35_17','09_01')))
  if f.name.startswith('02_04'): # True takeoff, apex, settle; selected offline from bilateral ankle heights, not a synthetic sine.
   floor=min(r['shoel'][1]+r['shoer'][1] for r in rows)/2;heights=[min(a['shoel'][1],a['shoer'][1])-floor for a in rows]
   apex=max(range(len(rows)),key=lambda i:heights[i]);l=apex;r=apex
   while l>0 and heights[l]>.035:l-=1
   while r+1<len(rows) and heights[r]>.035:r+=1
   a=max(0,l-20);b=min(len(rows)-1,r+30);take=[]
   for ix in range(49):
    k=round(a+(b-a)*ix/48);take.append({'cmY':rows[k]['root'][1]-rows[a]['root'][1],'chest':rows[k]['chest'][0],'armL':rows[k]['arml'][0],'armR':rows[k]['armr'][0]})
   db['jump']=take;info=dict(fps=fps,frames=len(rows),start=a,takeoff=l,apex=apex,land=r,end=b,apexMinSoleM=round(heights[apex],4))
  elif f.name.startswith('16_33'):
   def speedat(i):return (rows[min(len(rows)-1,i+3)]['root'][2]-rows[max(0,i-3)]['root'][2])*fps/6
   peak=max(range(4,len(rows)-5),key=speedat)
   stop=next((i for i in range(peak,len(rows)-5) if all(abs(speedat(k))<.16 for k in range(i,i+5))),len(rows)-1)
   start=max(peak,stop-round(fps*.8));phase=[]
   for ix in range(49):
    k=round(start+(stop-start)*ix/48);phase.append(dict(speed=speedat(k),cmY=rows[k]['root'][1]-rows[start]['root'][1],chest=rows[k]['chest'][0],pelvis=rows[k]['pelvis'][0]))
   db['stop']=phase;info.update(stopBegin=start,stopEnd=stop,initialMPS=speedat(start),finalMPS=speedat(stop))
  elif t is not None:db[f.stem]=t
  info['sha256']=hashlib.sha256(f.read_bytes()).hexdigest();meta[f.name]=info;print(f.name,info)
 out.parent.mkdir(parents=True,exist_ok=True);out.write_text(json.dumps({'meta':meta,'samples':db},separators=(',',':')),encoding='utf-8')
if __name__=='__main__':run(*map(Path,sys.argv[sys.argv.index('--')+1:]))
