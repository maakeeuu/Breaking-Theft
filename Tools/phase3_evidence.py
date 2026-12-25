"""Run/encode only the requested final Phase III scenarios, under one hashed package.
opt-in QA project; no code pushes, install, background desktop grab or fabricated samples."""
from pathlib import Path
import argparse, csv, json, os, shutil, subprocess, sys
from record_animation_window import instance_check
from qa_animation_films import digest
BASE=Path(__file__).resolve().parents[2]; QA=BASE/'QA'/'AnimationPhaseIII'; OLD=BASE/'QA'/'AnimationPhaseII'
def require(package):
 if not package.isalnum() or len(package)>20:raise ValueError('simple label required')
 exe=QA/'Packages'/package/'Breaking Theft.exe';manifest=json.loads((QA/('package-'+package+'.json')).read_text())
 lib='Breaking Theft_Data/Managed/Assembly-CSharp.dll'
 if digest(exe.parent/lib)!=manifest[lib]['sha256']:raise ValueError('changed candidate DLL')
 return exe
def run_one(exe,label,route,sec,opts,where,px,height,hz=60):
 d=QA/label
 if d.exists():
  cp=d/'capture.json';op=d/'owner.json'
  if cp.is_file() and op.is_file() and (json.loads(op.read_text()).get('source')==str(exe)) and json.loads(cp.read_text()).get('exit')==0:
   print('already completed',label,flush=True);return 0
  raise ValueError(f'not overwriting incomplete or unsuccessful evidence at {d}')
 instance_check();cmd=[sys.executable,'-B',str(Path(__file__).with_name('record_animation_window.py')),str(exe),str(d),route,'--seconds',str(sec),'--width',str(px),'--height',str(height),'--hz',str(hz)]+opts.split()+(['--phase3-diagnostics'] if route in ('phase2','phase3','acting','body','world','stairs','stairs-jesse') else [])
 print('RUN',label,flush=True);return subprocess.run(cmd).returncode
def main():
 ap=argparse.ArgumentParser();ap.add_argument('package');ap.add_argument('group',choices=['knee','stop-pivot','stair-contact','near-stop','walk','first','films','native','world','physics','body-walter','body-jesse','acting','movement','matched','cost','cost2','ejection','rest','all']);p=ap.parse_args()
 x=require(p.package)
 def r(name,route,sec,opts='--phase2-film'):return (name,route,sec,opts)
 g={'knee':[r('Knee','phase3',100,'--phase2-film --phase3-knee')],'first':[r('Review','phase3',410)],'walk':[r('OpticalWalk','phase2',145,'--walk-audit --phase2-film')],'films':[r('Showcase','phase2',410)],'native':[r('NativeWalter','stairs',200),r('NativeJesse','stairs-jesse',200)],'world':[r('WorldWalter','world',125),r('WorldJesse','world',125,'--phase2-film --jesse')],'physics':[r('BodyWalter','body',80),r('BodyJesse','body',80,'--phase2-film --jesse')],'acting':[r('Acting','acting',150)],'movement':[r('Movement','movement',165)],'matched':[r('Matched','lab-perf',140,'--phase2-film --resource-samples')],'cost':[r('CostA','lab-perf',140,'--no-video --phase2-film --resource-samples')],'cost2':[r('CostB','lab-perf',140,'--no-video --phase2-film --resource-samples')],'rest':[r('Ejection','fall',135,'--no-video'),r('F6','f6',90,'--no-video')]}
 g['near-stop']=[r('NearStop','phase3',300,'--phase2-film --phase3-near-stop')];g['stair-contact']=[r('StairContact','phase3',130,'--phase2-film --phase3-stair-contact')];g['stop-pivot']=[r('StopPivot','phase3',130,'--phase2-film --phase3-stop-pivot')];g['body-walter']=g['physics'][:1];g['body-jesse']=g['physics'][1:];g['ejection']=g['rest'][:1]
 g['all']=sum((g[s] for s in ['first','films','native','world','physics','acting','movement','matched','cost','cost2','rest']),[])
 failed=[]
 for (n,route,sec,op) in g[p.group]:
  if (QA/(p.package+'-no-further-runs.flag')).is_file():
   print('Stopped before',n,': superseded candidate; finished and unstarted routes are distinct.',flush=True);return
  ret=run_one(x,p.package+'-'+n,route,sec,op,QA,1280,720,60)
  print('END',n,ret,flush=True)
  if ret:failed.append([n,ret])
 if failed:print('FAILED',failed);sys.exit(1)
if __name__=='__main__':main()
