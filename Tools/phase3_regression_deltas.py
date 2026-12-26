"""Measure like-for-like discontinuity classes across different native recording times.
Compares measured absolute jumps per route, not a phase-locked frame or normative pass."""
import argparse,csv,json
import numpy as np
from phase3_integrity import read
from phase3_evidence import QA
def extract(run,film):
 a,n=read(run/'metrics');labels={int(r['sequence']):r['label'] for r in csv.DictReader((run/'metrics/sequences.csv').open())}
 t=a['real'];dt=np.diff(t);same=(a['actor'][1:]==a['actor'][:-1])&(a['film'][1:]==film)&(a['film'][:-1]==film)&(a['seq'][1:]==a['seq'][:-1])&(np.diff(a['frame'])==1)&(dt>.001)&(dt<=.042)
 dy=np.diff(a['bones'][:,0,1]);rootdy=np.diff(a['root'][:,1]);required=a['reach_ik'][:,0];app=a['reach_ik'][:,1];lists={}
 lock=a['lock'];none0=lock[:-1].sum(axis=1)==0;none1=lock[1:].sum(axis=1)==0;new=(lock[1:]>lock[:-1]).any(axis=1);ground=(a['ground'][:-1]>0)&(a['ground'][1:]>0)
 for h in (0,1):
  for key,cond in {'all':np.ones_like(same),'both_swing_level_root':none0&none1&(abs(rootdy)<=.003),'first_foot_lock':none0&~none1,'any_new_foot_lock':new,'new_foot_lock_on_static_root':new&(abs(rootdy)<=.003),'while_ground_bit_held':ground,'ground_acquired':(a['ground'][:-1]==0)&(a['ground'][1:]!=0)}.items():
   mask=same&(a['actor'][1:]==h)&cond;arr=np.where(mask)[0];k=('Walter','Jesse')[h]+'/'+key
   if len(arr)==0:lists[k]={'n':0};continue
   j=int(arr[np.argmax(np.abs(dy[arr]))]);rows=[]
   for i in arr[np.argsort(-np.abs(dy[arr]))[:3]]:
    rows.append(dict(frame=int(a['frame'][i+1]),native_real_s=round(float(t[i+1]),6),phase=labels[int(a['seq'][i+1])],dt_ms=round(float(dt[i]*1000),3),hip_mm=round(float(dy[i]*1000),2),real_root_mm=round(float(rootdy[i]*1000),2),before_after_required_mm=[round(float(v)*1000,1) for v in required[i:i+2]],before_after_applied_mm=[round(float(v)*1000,1) for v in app[i:i+2]],locks=lock[i:i+2].tolist()))
   lists[k]={'n':len(arr),'abs_delta_p95_mm':round(float(np.percentile(abs(dy[arr])*1000,95)),2),'worst':rows[0],'top3':rows}
 return lists
def main():
 ap=argparse.ArgumentParser();ap.add_argument('package');a=ap.parse_args().package;dest=QA/(a+'-Knee');report={}
 for film in (22,26,28,29):
  base=QA/('R03-Knee' if film in [22,26] else 'R03-Review')
  report[str(film)]={'R03':extract(base,film),a:extract(dest,film)}
  for hero in ('Walter','Jesse'):
   x='both_swing_level_root' if film==26 else 'any_new_foot_lock'
   y=hero+'/'+x;print(film,y,[(key,row[y]['worst']['hip_mm'] if row[y]['n'] else None) for key,row in report[str(film)].items()])
 (dest/'metrics/regression-delta.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
if __name__=='__main__':main()
