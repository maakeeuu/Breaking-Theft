"""Resume a single already-authorized immutable QA candidate; no branch writes, no second Player.
This is the assembly / recording helper, not a visual pass oracle or a game archive."""
import argparse,json,subprocess,sys
from pathlib import Path
from phase3_evidence import QA,require
TOOLS=Path(__file__).resolve().parent
def run(script,*args):
 rc=subprocess.run([sys.executable,'-B',str(TOOLS/script),*map(str,args)]).returncode
 if rc:raise SystemExit(rc)
def main():
 a=argparse.ArgumentParser();a.add_argument('package');a.add_argument('mode',choices=['review','remaining','encode']);p=a.parse_args();require(p.package)
 def check():
  if (QA/(p.package+'-no-further-runs.flag')).exists():raise SystemExit('Superseded; no new run or movie.')
 r=QA/(p.package+'-Review');check()
 if p.mode=='review':
  run('phase3_evidence.py',p.package,'first')
  run('phase3_integrity.py',r/'metrics');run('phase3_review_windows.py',r);run('phase3_risk_gallery.py',r)
  run('phase3_random_stop_report.py','R09-Review',r.name);run('phase3_anchor_gate.py',r.name)
  print('Review metrics ready for independent interpretation.',flush=True);return
 if p.mode=='remaining':
  # Data from earlier actual gates on THIS package are resumed via owner/source/hash checks.
  for group in ['films','native','world','physics','acting','movement','matched','cost','cost2','rest']:
   check();run('phase3_evidence.py',p.package,group)
  print('Finished native capture and matched measurements.',flush=True)
 check()
 # Native full-suite evidence must be complete before producing deliverable media; no encoding during matched timings.
 for name in ['Review','Showcase','NativeWalter','NativeJesse','WorldWalter','WorldJesse','BodyWalter','BodyJesse','Acting','Movement','Matched','CostA','CostB','Ejection','F6']:
  raw=QA/(p.package+'-'+name);out=json.loads((raw/'capture.json').read_text())
  if out['capture_error'] or out['exit']!=0:raise ValueError('Native route incomplete/failed: '+name)
 run('phase3_gate_report.py',p.package);run('phase3_performance.py',p.package)
 run('phase3_films.py',p.package);run('phase3_ship_evidence.py',p.package,'verify')
if __name__=='__main__':main()
