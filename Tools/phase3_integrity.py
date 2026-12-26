"""Audit actual final presentation transforms from the native observer. No inference of unseen animation.
Sharp supported locomotion events are separately located by source frame and time; impacts are not judged by a walk threshold."""
from pathlib import Path
import argparse, csv, json, math
import numpy as np
from qa_animation_films import digest
QA=Path(__file__).resolve().parents[2]/'QA'/'AnimationPhaseIII'
def dist(a):
 a=np.asarray(a);a=a[np.isfinite(a)]
 if not len(a):return {'n':0}
 return {'n':int(len(a)),**{label:round(float(v),5) for label,v in zip(['p50','p90','p95','p99','max'],np.percentile(a,[50,90,95,99,100]))}}
def read(d):
 names=(d/'bones.txt').read_text().splitlines();ty=np.dtype([('frame','<i4'),('actor','<i4'),('film','<i4'),('seq','<i4'),('real','<f8'),('game','<f8'),('dt','<f4'),('root','<f4',3),('rootq','<f4',4),('phase','<i4',2),('lock','<i4',2),('pelvis_offset','<f4'),('ground','<i4'),('feet','<f4',(4,3)),('reach_ik','<f4',6),('bones','<f4',(len(names),7))])
 a=np.fromfile(d/'pose-stream.bin',dtype=ty)
 if not len(a) or (d/'pose-stream.bin').stat().st_size%ty.itemsize:raise ValueError('incomplete native recording')
 if not np.all(np.isfinite(a['bones'])):raise ValueError('nonfinite final transform')
 if np.max(abs(np.linalg.norm(a['bones'][:,:,3:],axis=-1)-1))>.005:raise ValueError('nonunit native quaternion')
 return a,names
def unit(a):return a/np.maximum(np.linalg.norm(a,axis=-1,keepdims=True),1e-10)
def vecdelta(a,b):return np.degrees(np.arccos(np.clip(np.sum(unit(a)*unit(b),axis=-1),-1,1)))
def quatdiff(q0,q1):
 # q1 * inverse(q0), flipped onto shortest hemisphere. Not Euler finite-difference.
 q0=q0.astype(np.float64);q1=q1.astype(np.float64)
 dot=(q0*q1).sum(axis=-1,keepdims=True);q1=np.where(dot<0,-q1,q1)
 a,b=q0[...,:3],q1[...,:3];v=-a*q1[...,3:]+b*q0[...,3:]-np.cross(b,a)
 w=np.clip((q1*q0).sum(axis=-1,keepdims=True),-1,1);length=np.linalg.norm(v,axis=-1,keepdims=True)
 return np.degrees(2*np.arctan2(length,w))*v/np.maximum(length,1e-12)
def main(d):
 d=d.resolve()
 if not d.is_relative_to(QA):raise ValueError('private VEX PhaseIII evidence only')
 a,n=read(d);seg={int(r['sequence']):r for r in csv.DictReader((d/'sequences.csv').open())}
 b=a['bones'];pos=b[:,:,:3];q=b[:,:,3:];t=a['real'];df=np.diff(a['frame']);dt=np.diff(t);same=(a['actor'][1:]==a['actor'][:-1])&(a['film'][1:]==a['film'][:-1])&(df>=1)&(df<=2)&(dt>.0005)&(dt<.20)
 rot=quatdiff(q[:-1],q[1:]);rotdeg=np.linalg.norm(rot,axis=-1)
 posdelta=np.diff(pos,axis=0);linvel=posdelta/np.maximum(dt[:,None,None],.0005);vel=rot/np.maximum(dt[:,None,None],.0005);dd=(dt[1:]+dt[:-1])*.5;acc=(vel[1:]-vel[:-1])/dd[:,None,None];jerk=(acc[1:]-acc[:-1])/((dd[1:]+dd[:-1])*.5)[:,None,None]
 linacc=(linvel[1:]-linvel[:-1])/dd[:,None,None];linjerk=(linacc[1:]-linacc[:-1])/((dd[1:]+dd[:-1])*.5)[:,None,None]
 chainJ=[('left_knee',3,4,5),('right_knee',9,10,11),('left_elbow',6,7,8),('right_elbow',12,13,14)]
 def context(i):
  r=seg[int(a['seq'][i])];return {'hero':r['actor'],'film':int(a['film'][i]),'sequence':r['label'],'frame':int(a['frame'][i]),'real_s':round(float(t[i]),5),'game_s':round(float(a['game'][i]),5)}
 out={'binary_source_sha256':digest(d/'pose-stream.bin'),'rendered_snapshots':int(len(a)),'joints':n,'notes':['Quaternion neighbourhoods use hemisphere-corrected quaternion log, not wrapped Euler angles.','Derivatives divide by measured real seconds; dt and actual post-LateUpdate positions are retained. Stops, contacts and landings may genuinely accelerate.','Nearly straight / folded bend planes are undefined; these frames are counted and not reported as physical flips. Large events require optical review, not test threshold tuning.'],'routes':{},'risk_events':[],'target_rate':[]}
 for (actor,film) in sorted(set(zip(a['actor'],a['film']))):
  if not film:continue
  label=('Walter' if actor==0 else 'Jesse')+'-'+str(film);sel=(a['actor']==actor)&(a['film']==film);mask=same&sel[1:]&sel[:-1]
  inds=np.where(mask)[0];ds=dt[mask];m2=mask[1:]&mask[:-1];m3=m2[1:]&m2[:-1]
  if not len(inds):continue
  dy=np.diff(pos[:,0,1]);pf=int(inds[np.argmax(abs(dy[inds]))]);changes=(a['lock'][1:]!=a['lock'][:-1]).any(axis=1)&mask;sw=np.where(changes)[0]
  slow=(a['ground'][1:]>0)&(a['ground'][:-1]>0)&(dt<=.042)&mask
  high=np.where(slow&(np.abs(dy)>.045))[0]
  groups={}
  for j,name in enumerate(n):
   groups[name]={'rotation_step_deg':dist(rotdeg[mask,j]),'angular_rate_deg_s':dist(np.linalg.norm(vel[mask,j],axis=-1)),'angular_accel_deg_s2':dist(np.linalg.norm(acc[m2,j],axis=-1)), 'angular_jerk_deg_s3':dist(np.linalg.norm(jerk[m3,j],axis=-1))}
   groups[name].update(local_translation_step_mm=dist(np.linalg.norm(posdelta[mask,j],axis=-1)*1000),local_linear_velocity_m_s=dist(np.linalg.norm(linvel[mask,j],axis=-1)),local_linear_acceleration_m_s2=dist(np.linalg.norm(linacc[m2,j],axis=-1)),local_linear_jerk_m_s3=dist(np.linalg.norm(linjerk[m3,j],axis=-1)))
   # Isolated ordinary swing discontinuities can leave hip and plane tests green.
   # Conservative optical triage only; high-speed ballistics / impacts are excluded, not called defects by threshold.
   gentle=np.array([seg[int(ix)]['label'].startswith(('steady_standing','knee_ankle','walk_cycle','joint_angle','midstride_stop')) for ix in a['seq'][1:]],dtype=bool)
   cap=6.0 if ('Knee' in name or 'Foot' in name or 'Toe' in name) else 7.5 if ('Hand' in name or 'Elbow' in name) else 4.0
   distances=np.linalg.norm(posdelta[:,j],axis=-1);risk=np.where(mask&gentle&(dt<.045)&(distances>np.maximum(.04,cap*dt)))[0]
   groups[name]['ordinary_high_step_flags']=len(risk)
   for i in sorted(risk,key=lambda i:-distances[i])[:2]:out['risk_events'].append({**context(i+1),'kind':'sudden_translation_'+name,'observed_mm':round(float(distances[i]*1000),2),'dt_ms':round(float(dt[i]*1000),2)})
  route={'snapshots':int(sel.sum()),'measured_wall_dt_ms':dist(ds*1000),'vertical_hip_delta_mm':dist(abs(dy[mask])*1000),'worst_hip':{**context(pf+1),'dt_ms':float(dt[pf]*1000),'signed_mm':float(dy[pf]*1000),'previous_lock':a['lock'][pf].tolist(),'lock':a['lock'][pf+1].tolist()},'contact_switch_abs_hip_mm':dist(abs(dy[sw])*1000),'supported_45mm_events_le42ms':len(high),'joints':groups,'hinges':{}}
  for i in sorted(high,key=lambda i:-abs(dy[i]))[:4]:out['risk_events'].append({**context(i+1),'kind':'supported_hip_step','observed_mm':round(float(dy[i]*1000),2),'dt_ms':round(float(dt[i]*1000),2)})
  for label2,i,j,k in chainJ:
   upper=pos[:,j]-pos[:,i];lower=pos[:,k]-pos[:,j];bend=vecdelta(upper,lower);plane=unit(np.cross(unit(upper),unit(lower)))
   good=mask&(bend[1:]>18)&(bend[:-1]>18)&(bend[1:]<158)&(bend[:-1]<158);angles=vecdelta(plane[1:],plane[:-1])
   flagged=np.where(good&(angles>80)&(dt<.055))[0];route['hinges'][label2]={'flex_deg':dist(bend[sel]),'well_defined_plane_delta_deg':dist(angles[good]),'excluded_near_singular':int((mask&~good).sum()),'large_temporal_reversals':len(flagged)}
   for i in sorted(flagged,key=lambda i:-angles[i])[:4]:out['risk_events'].append({**context(i+1),'kind':'plane_'+label2,'delta_deg':round(float(angles[i]),2),'dt_ms':round(float(dt[i]*1000),2)})
  for side in range(2):
   g=np.where(mask&(a['lock'][:-1,side]>0)&(a['lock'][1:,side]>0))[0]
   route['L' if side==0 else 'R']={'same_stance_world_drift_mm':dist(np.linalg.norm(np.diff(a['feet'][:,2+side],axis=0)[g],axis=1)*1000),'ik_weight_delta':dist(abs(np.diff(a['reach_ik'][:,2+side]))[mask])}
  route['reach_drop_discontinuity_mm']=dist(abs(np.diff(a['reach_ik'][:,1]))[mask]*1000)
  out['routes'][label]=route
 for s in seg.values():
  if not s['label'].startswith('fps_'):continue
  sl=a[a['seq']==int(s['sequence'])];dt0=np.diff(sl['real']);dp=np.linalg.norm(np.diff(sl['root'][:,[0,2]],axis=0),axis=-1)
  if len(sl)>6:out['target_rate'].append({**s,'measured_Hz':round(float((len(sl)-1)/(sl['real'][-1]-sl['real'][0])),3),'frame_ms':dist(dt0*1000),'travel_m':round(float(dp.sum()),4),'game_seconds':round(float(sl['game'][-1]-sl['game'][0]),4),'actual_mps':round(float(dp.sum()/(sl['game'][-1]-sl['game'][0])),4)})
 from phase3_knee_witness import analyze, baseline
 rows=[]
 L=vecdelta(pos[:,4]-pos[:,3],pos[:,5]-pos[:,4]);R=vecdelta(pos[:,10]-pos[:,9],pos[:,11]-pos[:,10])
 for i,row in enumerate(a):
  seq=seg[int(row['seq'])]; rows.append((('Walter','Jesse')[int(row['actor'])],seq['label'],int(row['frame']),float(row['real']),float(L[i]),float(R[i]),bool(row['lock'][0]),bool(row['lock'][1]),bool(row['ground'])))
 out['knee_tremor']=analyze(rows);out['C04_knee_tremor']=baseline()
 (d/'phase3-integrity.json').write_text(json.dumps(out,indent=2));print('samples',len(a),'routes',len(out['routes']),'events for optical review',len(out['risk_events']))
if __name__=='__main__':
 p=argparse.ArgumentParser();p.add_argument('metrics',type=Path);main(p.parse_args().metrics)
