"""Compare same seeded, native stop/pivot route on two immutable packages (no resampling)."""
import argparse,csv,json
from pathlib import Path
import numpy as np
from phase3_integrity import read
from phase3_evidence import QA
def review(folder):
 d=QA/folder/'metrics';a,_=read(d);labels={int(r['sequence']):r['label'] for r in csv.DictReader((d/'sequences.csv').open())}
 t=a['real'];dt=np.diff(t);same=(np.diff(a['frame'])==1)&(a['actor'][1:]==a['actor'][:-1])&(a['seq'][1:]==a['seq'][:-1])&(dt>0)&(dt<.042)
 h=np.diff(a['bones'][:,0,1]);root=np.diff(a['root'][:,1]);knee=np.linalg.norm(np.diff(a['bones'][:,10,:3],axis=0),axis=-1);lock=a['lock'];summary={};groups={}; events=[]
 for hero in (0,1):
  for f in (22,30):
   mask=same&(a['film'][1:]==f)&(a['actor'][1:]==hero)&(a['ground'][:-1]>0)&(a['ground'][1:]>0)&(np.abs(root)<.003)
   q=np.where(mask)[0];r=[]
   for ix in q:
    if abs(h[ix])<.042 and not(f==22 and knee[ix]>.042):continue
    r.append(dict(frame=int(a['frame'][ix+1]),actor=('Walter','Jesse')[hero],film=f,stage=labels[int(a['seq'][ix+1])],dt_ms=round(dt[ix]*1000,3),hip_mm=round(float(h[ix])*1000,2),kneeR_mm=round(float(knee[ix])*1000,2),ground_root_mm=round(float(root[ix])*1000,2),locks=[lock[ix].tolist(),lock[ix+1].tolist()],applied_drop_mm=np.round(a['reach_ik'][ix:ix+2,1].astype(float)*1000,2).tolist()))
   for stage in ['midstride_stop','rng625102_15','rng625102_16','rng625102_35']:
    indices=np.array([i for i in q if labels[int(a['seq'][i+1])]==stage],dtype=int)
    if len(indices):groups[('Walter','Jesse')[hero]+'/'+stage]=dict(n=len(indices),peak_abs_hip_mm=round(float(max(abs(h[indices])))*1000,2),peak_kneeR_mm=round(float(max(knee[indices]))*1000,2))
   summary[('Walter','Jesse')[hero]+'/'+str(f)]={'grounded_pairs':len(q),'sequence_count':len(set(a['seq'][q].tolist())),'hip_p95_p99_max_mm':[round(float(x)*1000,2) for x in np.percentile(np.abs(h[q]),[95,99,100])],'alerts':len(r)};events+=r
 return dict(routes=summary,matched_stages=groups,alerts=events)
def main():
 ap=argparse.ArgumentParser();ap.add_argument('baseline');ap.add_argument('candidate');p=ap.parse_args()
 if p.baseline not in ('R09-Review','R09-StopPivot') or not (p.candidate.endswith('-StopPivot') or p.candidate.endswith('-Review')) or not (QA/p.candidate).resolve().is_relative_to(QA):raise ValueError('QA recording only')
 results={x:review(x) for x in [p.baseline,p.candidate]}
 (QA/p.candidate/'metrics/random-stop-comparison.json').write_text(json.dumps(results,indent=2));print(json.dumps({x:r['routes'] for x,r in results.items()},indent=2))
if __name__=='__main__':main()
