"""Visible knee flexion tremor in truly planted intervals. This is diagnostic only: no in-game IK or smoothing is applied.
Hysteresis filters <0.35 degree numerical noise. Same-sign acceleration during a normal load/unload is NOT tremor."""
from pathlib import Path
import csv,json,statistics,collections
import numpy as np
B=Path(__file__).resolve().parents[2]/'QA'/'AnimationPhaseII'
def groupname(label):
 if label.startswith("idle_") or label.startswith("steady_standing"):return 'standing'
 if label.startswith('slow_') or label=='knee_ankle_stance_slow':return 'slow_walk'
 if label.startswith('normal_') or label in ('knee_ankle_transfer','walk_cycle_original_time'):return 'walk'
 if label in ('midstride_stop','halt'):return 'halt'
 return None
def analyze(rows):
 buckets=collections.defaultdict(list);phases=collections.defaultdict(list)
 for row in rows:
  person,label,f,t,L,R,lk,rk,ground=row;g=groupname(label)
  if g:
   for side,v,lock in [('L',L,lk),('R',R,rk)]:
    if ground:phases[person,g,side].append(v)
    key=(person,g,side);q=buckets[key]
    if not q or not lock or not ground or (q[-1] and (q[-1][-1][0]!=label or f-q[-1][-1][1]>3 or t-q[-1][-1][2]>.1)):
     if not q or q[-1]:q.append([])
    if lock and ground:q[-1].append((label,f,t,v))
 def distribution(a):
  if not a:return {'n':0}
  return {'n':len(a),'p50':round(float(np.percentile(a,50)),4),'p95':round(float(np.percentile(a,95)),4),'max':round(float(max(a)),4)}
 result={}
 for key,segments in buckets.items():
  window_s=0;reversals=[];rates=[];accels=[];worst=[];near=0;obs=0;position=[]
  for seg in segments:
   if len(seg)<5 or seg[-1][2]-seg[0][2]<.16:continue
   obs+=len(seg);position.extend(r[3] for r in seg)
   v=np.array([r[3] for r in seg]);tt=np.array([r[2] for r in seg]);delta=np.diff(tt);valid=delta>.0007
   if not np.all(valid):continue
   vel=np.diff(v)/delta;rates.extend(abs(vel));accels.extend(abs(np.diff(vel)/((delta[1:]+delta[:-1])*.5)))
   near+=int((v<25).sum());window_s+=float(tt[-1]-tt[0]);points=[];turn=0;ext=0
   for i in range(1,len(v)):
    if turn==0:
     if abs(v[i]-v[ext])>=.35:turn=1 if v[i]>v[ext] else -1;ext=i
    elif (v[i]-v[ext])*turn>=0:ext=i
    elif (v[ext]-v[i])*turn>=.35:
     points.append(ext);ext=i;turn=-turn
   for i in range(1,len(points)-1):
    a,b,c=points[i-1:i+2];left=abs(v[b]-v[a]);right=abs(v[b]-v[c]);w=tt[c]-tt[a]
    # short back-and-forth, both lobes visible: reject slow physiologic monotone flexion, timings stored for manual replay
    if .012<=w<=.30 and min(left,right)>=.35:
     amp=float(min(left,right));reversals.append(amp);worst.append({'at_frame':seg[b][1],'time_s':round(seg[b][2],4),'label':seg[b][0],'two_lobe_degrees':round(amp,3),'interval_ms':round(float(w*1000),2),'knee_deg':round(float(v[b]),3),'near_extension':bool(min(v[a],v[b],v[c])<25)})
  result['/'.join(key)]={'actual_locked_seconds':round(window_s,4),'truly_locked_samples':obs,'near_extension_samples':near,'all_grounded_readings':len(phases[key]),'recorded_locked_angle_deg':distribution(position),'angular_speed_deg_s':distribution(rates),'angular_acceleration_deg_s2':distribution(accels),'short_supported_reversal_amplitude_deg':distribution(reversals),'largest':sorted(worst,key=lambda x:-x['two_lobe_degrees'])[:7]}
 return result
def baseline():
 with (B/'C04-Showcase/metrics/visual-poses.csv').open() as f:
  return analyze(((r['actor'],r['segment'],int(r['frame']),float(r['real_s']),float(r['kneeL']),float(r['kneeR']),int(r['Llock'])!=0,int(r['Rlock'])!=0,int(r['ground'])!=0) for r in csv.DictReader(f)))
if __name__=='__main__':print(json.dumps(baseline(),indent=2))
