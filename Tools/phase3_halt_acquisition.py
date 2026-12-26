"""Audit every actual near-stop new plant, including the complete before/after hinge window."""
import argparse,csv,json
import numpy as np
from phase3_integrity import read,vecdelta
from phase3_evidence import QA
def rows(folder):
 d=QA/folder/'metrics';a,_=read(d);seq={int(x['sequence']):x for x in csv.DictReader((d/'sequences.csv').open())};P=a['bones'][:,:,:3];out=[]
 for side,th in enumerate([3,9]):
  flex=vecdelta(P[:,th+1]-P[:,th],P[:,th+2]-P[:,th+1]);switch=(a['lock'][:-1,side]==0)&(a['lock'][1:,side]>0)
  for prev in np.where(switch&(a['film'][1:]==22)&(a['film'][:-1]==22)&(np.diff(a['frame'])==1)&(a['seq'][:-1]==a['seq'][1:]))[0]:
   nxt=prev+1;s=seq[int(a['seq'][nxt])];name=s['label']
   if not name.startswith('midstride_stop'):continue
   lo=max(0,prev-2);hi=min(len(a),nxt+4);dt=(a['real'][nxt]-a['real'][prev])*1000
   prevdt=(a['real'][prev]-a['real'][prev-1])*1000;d0=float(flex[prev]-flex[prev-1]);de=float(flex[nxt]-flex[prev]);ds=np.linalg.norm(P[nxt,th+1]-P[prev,th+1])*1000
   out.append(dict(actor=('Walter','Jesse')[a['actor'][nxt]],side='LR'[side],stage=name,frame=int(a['frame'][nxt]),real_s=round(float(a['real'][nxt]),6),dt_ms=round(float(dt),4),flex_sequence_deg=np.round(flex[lo:hi].astype(float),3).tolist(),previous_flex_deg=round(float(flex[prev]),3),current_flex_deg=round(float(flex[nxt]),3),delta_deg=round(de,3),prior_rate_dps=round(d0/(prevdt/1000),3),rate_dps=round(de/(dt/1000),3),knee_mm=round(float(ds),3),ankle_mm=round(float(np.linalg.norm(P[nxt,th+2]-P[prev,th+2]))*1000,3)))
 labels=[s['label'] for s in seq.values() if s['label'].startswith('midstride_stop')]
 return dict(commanded_halts=len(labels),sample_count=len(a),observed_new_plants=len(out),all_new_plants=out,largest_new_hinge_changes=sorted(out,key=lambda r:-abs(r['delta_deg']))[:12])
def main():
 ap=argparse.ArgumentParser();ap.add_argument('run');p=ap.parse_args();d=QA/p.run
 if not d.resolve().is_relative_to(QA) or not (d/'metrics/pose-stream.bin').is_file():raise ValueError(d)
 results={k:rows(k) for k in ['R11-Review',p.run]};(d/'metrics/near-extension-acquisitions.json').write_text(json.dumps(results,indent=2))
 for k,v in results.items():print(k,'actual stops',v['commanded_halts'],'new plants',v['observed_new_plants'],'worst:',v['largest_new_hinge_changes'][:3])
 from phase3_review_windows import extract
 res=results[p.run]['largest_new_hinge_changes'];cases=[(r['frame'],r['real_s'],f"{r['actor']} {r['side']} {r['stage']} hinge {r['delta_deg']:.1f}deg/{r['dt_ms']:.1f}ms") for r in res[:8]]
 if cases:extract(d,cases,'new-lock-hinge-worst.jpg')
if __name__=='__main__':main()
