"""Encode only real, consecutive HDRP game-camera samples, on the recorded game-time clock.

Use the project's existing Windows Media Foundation H.264 encoder + decoder; no
network dependencies, desktop capture, licensed audio, interpolation or AI footage.
"""
import argparse
import csv
import hashlib
import json
import statistics
import sys
from pathlib import Path
from PIL import Image, ImageOps, ImageStat

ROOT = Path(__file__).resolve().parents[3]
sys.path.insert(0, str(ROOT / 'Tools'))
from encode_animation_excerpt import Encoder, nv12
from visual_qa_decode import decode

def main():
    arg = argparse.ArgumentParser()
    arg.add_argument('frames', type=Path)
    arg.add_argument('output', type=Path)
    args = arg.parse_args()
    src=args.frames.resolve(); out=args.output.resolve()
    if out.exists() or out.suffix.lower() != '.mp4':
        raise ValueError('A fresh .mp4 target is required')
    rows=list(csv.DictReader((src/'timing.csv').open(encoding='utf-8-sig')))
    if len(rows)<46: raise ValueError('Incomplete walkthrough')
    for i,r in enumerate(rows):
        if int(r['image']) != i+1 or i and int(r['unityFrame']) != int(rows[i-1]['unityFrame'])+1:
            raise ValueError('Missed/misordered native capture at '+str(i+1))
    paths=sorted(src.glob('*.jpg'))
    if len(rows)!=len(paths) or [p.name for p in paths]!=[f'{i+1:06}.jpg' for i in range(len(rows))]:
        raise ValueError('Timing does not match all input images')
    with Image.open(paths[0]) as im:w,h=im.size
    gt=[float(r['gameTime']) for r in rows];rt=[float(r['realTime']) for r in rows]
    if any(b<=a for a,b in zip(gt,gt[1:])):raise ValueError('Non-monotonic game time')
    dt=statistics.median(b-a for a,b in zip(gt,gt[1:]));end=gt[-1]+dt
    enc=Encoder(out,w,h,round(1/dt),3_800_000)
    try:
        for i,p in enumerate(paths):
            with Image.open(p) as im:
                if im.size!=(w,h):raise ValueError('Frame size changed')
            pts=round((gt[i]-gt[0])*10_000_000);until=round(((gt[i+1] if i+1<len(gt) else end)-gt[0])*10_000_000)
            enc.frame(pts,until-pts,nv12(p.read_bytes(),w,h))
    finally:enc.close()
    n=0;bad=0;last=None;source_hashes=set()
    contact=Image.new('RGB',(960,720),0);slots=sorted(set(round(k*(len(rows)-1)/11) for k in range(12)))
    for t,im in decode(out):
        if last is not None and t<=last:raise ValueError('Non-monotonic decoded PTS')
        if im.size!=(w,h):raise ValueError('Bad decode resolution')
        th=im.resize((40,24));stat=ImageStat.Stat(th.convert('L'));bad+=int(stat.stddev[0]<2.25)
        source_hashes.add(hashlib.sha256(th.tobytes()).hexdigest())
        if n in slots:
            k=slots.index(n);contact.paste(ImageOps.contain(im,(320,180)),(320*(k%3),180*(k//3)))
        n+=1;last=t
    if n!=len(rows) or bad or len(source_hashes)<20:raise ValueError(f'Bad video QA: decoded={n} expected={len(rows)} flat={bad} distinct={len(source_hashes)}')
    contact.save(out.with_suffix('.contact.jpg'),quality=88)
    meta={'file':out.name,'origin':'native HDRP game camera at played world positions, RGB frames; no desktop or audio', 'encoded_frames':len(rows),'decoded_frames':n,'decode_flat_frames':bad,'resolution':[w,h],'seconds_game_time':round(end-gt[0],4),'seconds_wall_capture':round(rt[-1]-rt[0],4),'timing':'Unity game-time PTS; do not use recording render speed to measure FPS','video_sha256':hashlib.sha256(out.read_bytes()).hexdigest(),'first_unity_frame':int(rows[0]['unityFrame']),'last_unity_frame':int(rows[-1]['unityFrame'])}
    out.with_suffix('.json').write_text(json.dumps(meta,indent=2),encoding='utf-8');print(json.dumps(meta))
if __name__=='__main__':main()
