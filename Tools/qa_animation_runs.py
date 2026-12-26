"""Run one targeted ordered QA route set from a verified independent VEX candidate. Each launch refuses concurrent user game/editor; never closes an unrelated player. Stops if the package no longer matches the delivery hash."""
import argparse, csv, hashlib, io, json, os, re, subprocess, sys
from pathlib import Path
from qa_animation_films import digest
from record_animation_window import instance_check
def main():
    p=argparse.ArgumentParser();p.add_argument('package');p.add_argument('set',choices=['walk','native','world','physics','matched','film','rest','all','house-jesse','house-walter','stage','acting','cost','movement','ejection','f6']);p.add_argument('--suffix',default='');p.add_argument('--no-video',action='store_true');args=p.parse_args()
    base=Path(__file__).resolve().parents[2];root=base/'QA'/'AnimationPhaseII'
    if not args.package.isalnum() or (args.suffix and not args.suffix.isalnum()):raise ValueError('simple label required')
    source=root/'Packages'/args.package/'Breaking Theft.exe';manifest=json.loads((root/f'package-{args.package}.json').read_text('utf-8'))
    dll=source.parent/'Breaking Theft_Data'/'Managed'/'Assembly-CSharp.dll'
    sha=manifest['Breaking Theft_Data/Managed/Assembly-CSharp.dll']['sha256']
    def r(name,route,duration,options=''):return (name,route,duration,options.split())
    routes={
        'walk':[r('Walk','phase2',110,'--walk-audit --phase2-film')],
        'native':[r('NativeWalter','stairs',185,'--phase2-film'),r('NativeJesse','stairs-jesse',185,'--phase2-film')],
        'world':[r('WorldWalter','world',105,'--phase2-film'),r('WorldJesse','world',105,'--phase2-film --jesse')],
        'physics':[r('BodyWalter','body',80,'--phase2-film'),r('BodyJesse','body',80,'--phase2-film --jesse')],
        'matched':[r('Matched','lab-perf',120)],
        'film':[r('Showcase','phase2',380,'--phase2-film')],
        'acting':[r('Acting','acting',120,'--phase2-film')],
        'cost':[r('Cost','lab-perf',120,'--no-video --phase2-film --resource-samples')],
        'movement':[r('Movement','movement',120,'--no-video')],
        'ejection':[r('Ejection','fall',135,'--no-video')],
        'f6':[r('F6','f6',90,'--no-video')]}
    routes['house-jesse']=routes['native'][1:];routes['house-walter']=routes['native'][:1]
    routes['stage']=routes['world']+routes['physics']+routes['acting']
    routes['rest']=routes['matched']+routes['cost']+routes['movement']+routes['ejection']+routes['f6']
    routes['all']=sum([routes[k] for k in ('film','native','world','physics','acting','rest')],[])
    failure=[]
    for name,route,sec,opts in routes[args.set]:
        if digest(dll)!=sha:raise ValueError('immutable package contents no longer match recorded checksum')
        instance_check()
        out=root/(args.package+'-'+name+args.suffix)
        cmd=[sys.executable,'-B',str(Path(__file__).with_name('record_animation_window.py')),str(source),str(out),route,'--seconds',str(sec),'--width','1280','--height','720','--hz','35']+opts
        if args.no_video and '--no-video' not in cmd:cmd.append('--no-video')
        print('BEGIN',out,flush=True)
        result=subprocess.run(cmd)
        if result.returncode:failure.append((name,result.returncode))
        print('END',name,result.returncode,flush=True)
    if failure:print('FAILED',failure);sys.exit(1)
if __name__=='__main__':main()