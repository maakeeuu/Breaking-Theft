"""Print comparable actual-player gait, supported knee reversals, native stair contact and slider failures."""
from pathlib import Path
import argparse, csv, json, re
import numpy as np
from phase3_evidence import QA,OLD
from phase3_knee_witness import analyze,baseline
def sums(d):
 p=d/'metrics/visual-poses.csv'
 if not p.is_file():return {}
 with p.open() as f:r=list(csv.DictReader(f))
 lookup={}
 for actor,seg in sorted(set((s['actor'],s['segment']) for s in r)):
  a=[s for s in r if (s['actor'],s['segment'])==(actor,seg)];hip=np.array([float(x['hipHeight']) for x in a]);real=np.array([float(x['real_s']) for x in a]);k=np.array([[float(x['kneeL']),float(x['kneeR'])] for x in a]);root=np.array([float(x['rootY']) for x in a]);lock=np.array([[int(x['Llock']),int(x['Rlock'])] for x in a])
  if len(a)<4:continue
  dy=np.diff(hip);i=np.argmax(abs(dy));changes=np.where(np.any(lock[1:]!=lock[:-1],axis=1))[0];flat=np.where((abs(np.diff(root))<.001)&(np.diff(real)<.042))[0]
  lookup[actor+'/'+seg]={'samples':len(a),'knee_deg_p05_p50_p95':np.percentile(k,[5,50,95]).round(3).tolist(),'hip_delta_abs_p95_mm':round(float(np.percentile(abs(dy)*1000,95)),3),'hip_delta_abs_max_mm':round(float(abs(dy[i])*1000),3),'per_switch_worst_mm':round(float(max(abs(dy[changes]))*1000),3) if len(changes) else None,'peak_frame':int(a[i+1]['frame']),'dt_ms':round(float((real[i+1]-real[i])*1000),3),'peak_flat_hip_mm':round(float(max(abs(dy[flat]))*1000),3) if len(flat) else None}
 return lookup
def main():
 ap=argparse.ArgumentParser();ap.add_argument('package');a=ap.parse_args();d=QA/(a.package+'-Knee');report={'candidate':a.package,'routes':{},'prior_showcase':sums(OLD/'C04-Showcase')}
 for p in (QA/(a.package+'-Showcase'),QA/(a.package+'-OpticalWalk')):
  if p.is_dir():report[p.name]=sums(p)
 for run in sorted(QA.glob(a.package+'-*')):
  if not (run/'Player.log').is_file():continue
  s=(run/'Player.log').read_text(encoding='utf-8',errors='replace').splitlines();row={}
  row['passes']=sum('ABQ TEST PASS' in l for l in s);row['failures']=[x for x in s if 'ABQ TEST FAIL' in x];row['physics_and_gait']=[x for x in s if any(tag in x for tag in ('PHASEII_BODY ','individual rendered treads ','skinned-sole vs independent visual tread','ABQ TEST PASS slide ','ABQ TEST FAIL slide ','ABQ BODY contact '))];row['exceptions']=[x[:500] for x in s if ('Exception:' in x or 'DllNotFound' in x)]
  q=run/'capture.json';row['capture']=json.loads(q.read_text()) if q.is_file() else {'status':'not complete'};report['routes'][run.name]=row
 dst=QA/(a.package+'-gate-summary.json');dst.write_text(json.dumps(report,indent=2));print('wrote',dst)
 for k,x in report['routes'].items():print(k,x['passes'],'pass',len(x['failures']),'fail',x['failures'][:8],x['exceptions'][:4])
if __name__=='__main__':main()
