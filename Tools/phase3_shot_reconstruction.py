"""Extract R09 stress observer states for a standalone source-sampler regression.
Actual post-pose root, capture times, sequence and actor are observed. Root-local
travel, target command, and pose clock are reconstructed from the probe's public
input code; exact internal live phase is not in this native stream, so regression
sweeps the initial phase instead of claiming native replay.
"""
from pathlib import Path
import math,csv,sys
import numpy as np
from phase3_integrity import read
def main(src,out):
 a,_=read(src);seq={int(r['sequence']):r['label'] for r in csv.DictReader((src/'sequences.csv').open())}
 # System.Random(seed) legacy subtractive sequence as used by the Mono player.
 m=2147483647;s=[0]*56;mj=161803398-625102;s[55]=mj;mk=1
 for i in range(1,55):
  ii=21*i%55;s[ii]=mk;mk=mj-mk
  if mk<0:mk+=m
  mj=s[ii]
 for k in range(4):
  for i in range(1,56):
   s[i]-=s[1+(i+30)%55]
   if s[i]<0:s[i]+=m
 ix=0;iy=21
 def rng():
  nonlocal ix,iy
  ix=ix%55+1;iy=iy%55+1;n=s[ix]-s[iy]
  if n==m:n-=1
  if n<0:n+=m
  s[ix]=n;return n/m
 cmds=[]
 for tick in range(76):
  angle=rng()*2*math.pi;rng();gait=['Walk','Walk','Jog','Run','Sprint'][int(rng()*5)];direction=np.array([math.cos(angle),math.sin(angle)])
  cmds.append((gait,direction if tick%5!=1 else np.zeros(2)))
 assert cmds[14][0]=='Walk' and cmds[15][0]=='Walk' and np.linalg.norm(cmds[16][1])==0
 with out.open('w',newline='') as f:
  w=csv.writer(f);w.writerow(['actor','frame','dt','vx','vz','yaw','gait','targetX','targetZ'])
  for actor in (0,1):
   rows=a[(a['actor']==actor)&(a['film']==30)];origin=rows[0]['root'][[0,2]]
   for p,r in zip(rows,rows[1:]):
    tick=int(seq[int(p['seq'])].split('_')[-1])
    if not 12<=tick<=17:continue # no jump/other mechanics; 3 recorded command interruptions
    d=(r['root'][[0,2]]-p['root'][[0,2]])/max(.0001,float(r['game']-p['game']))
    yaw=2*math.atan2(float(r['rootq'][1]),float(r['rootq'][3]))
    gait,target=cmds[tick]
    offset=p['root'][[0,2]]-origin
    if np.max(np.abs(offset))>7:target=-offset/max(1e-7,np.linalg.norm(offset))
    w.writerow([actor,int(r['frame']),float(r['game']-p['game']),float(d[0]),float(d[1]),yaw,gait,float(target[0]),float(target[1])])
if __name__=='__main__':main(*map(Path,sys.argv[1:]))
