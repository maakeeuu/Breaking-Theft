"""Audit first and second planted-anchor acquisitions at true rate varied stairs; no pass fabrication."""
import argparse,csv,json
import numpy as np
from phase3_integrity import read
from phase3_evidence import QA
def review(folder):
 d=QA/folder/'metrics';a,_=read(d);seq=list(csv.DictReader((d/'sequences.csv').open()));labels={int(x['sequence']):x for x in seq}; onset={};rates={}
 for s in seq:
  if s['label']=='first_treads':
   key=s['actor'];onset[key]=onset.get(key,0)+1
  if s['film']=='28':rates[int(s['sequence'])]=onset.get(s['actor'],1)
 delta=np.diff(a['real']);same=(np.diff(a['frame'])==1)&(a['actor'][1:]==a['actor'][:-1])&(a['film'][1:]==28)&(a['film'][:-1]==28)&(delta>0)&(delta<.08)
 h=np.diff(a['bones'][:,0,1]);root=np.diff(a['root'][:,1]);reach=np.diff(a['reach_ik'][:,1]);lock=a['lock']
 result=[]
 for hero in (0,1):
  for trial in sorted(set(rates.values())):
   ids=np.array([rates.get(int(x),0) for x in a['seq'][1:]])
   mask=same&(a['actor'][1:]==hero)&(ids==trial)
   for label,contact in [('any_continuous',np.ones_like(mask)),('first_acquire',(lock[:-1].sum(axis=1)==0)&(lock[1:].sum(axis=1)>0)),('second_acquire',(lock[:-1].sum(axis=1)==1)&(lock[1:].sum(axis=1)==2))]:
    v=np.where(mask&contact)[0]
    if not len(v):continue
    worst=int(v[np.argmax(abs(h[v]))]);rec={'actor':('Walter','Jesse')[hero],'trial':trial,'capture_target_hz':([30,60,-1][trial-1] if folder.endswith('StairContact') else 'normal playback'),'class':label,'native_pairs':len(v),'measured_dt_ms_p50_p95':np.round(np.percentile(delta[v]*1000,[50,95]),2).tolist(),'hip_abs_p95_max_mm':np.round(np.percentile(abs(h[v])*1000,[95,100]),2).tolist(),'max_event':{'frame':int(a['frame'][worst+1]),'phase':labels[int(a['seq'][worst+1])]['label'],'real_s':round(float(a['real'][worst+1]),6),'hip_mm':round(float(h[worst])*1000,3),'root_mm':round(float(root[worst])*1000,3),'dt_ms':round(float(delta[worst])*1000,3),'delta_applied_mm':round(float(reach[worst])*1000,3),'locks':lock[worst:worst+2].tolist()}};result.append(rec)
 return result
def main():
 ap=argparse.ArgumentParser();ap.add_argument('run');p=ap.parse_args();d=QA/p.run
 if not d.resolve().is_relative_to(QA) or not (d/'metrics/pose-stream.bin').is_file():raise ValueError(d)
 body={run:review(run) for run in ['R10-Review',p.run]};(d/'metrics/first-second-anchors.json').write_text(json.dumps(body,indent=2))
 for k in body:
  for row in body[k]:
   if row['class']=='first_acquire':print(k,row['actor'],row['trial'],row['class'],row['native_pairs'],row['max_event'])
if __name__=='__main__':main()
