"""Reduce timestamped, game-window-only QA captures to chapter overview contacts for an independent reviewer. Full-resolution raw and final films remain authoritative."""
import argparse, csv, io, json
from pathlib import Path
from PIL import Image,ImageDraw,ImageOps,ImageFont
from qa_animation_films import frames,bounds,BASE
def main():
 ap=argparse.ArgumentParser();ap.add_argument('runs',type=Path,nargs='+');ap.add_argument('--ids',type=int,nargs='+');args=ap.parse_args()
 for d in args.runs:
    d=d.resolve()
    if not d.is_relative_to(BASE):raise ValueError(d)
    shots=[]; sheets={}
    for i,(k,start,end,f0,f1) in enumerate(bounds(d)):
        if args.ids and k not in args.ids:continue
        samples=12 if k not in (10,20) else 18;sheet=Image.new('RGB',(960,(samples//3)*207),(19,23,25))
        key=(k,i);sheets[key]=sheet
        for n in range(samples):shots.append((start+(end-start)*(n+.30)/samples,key,n))
    shots.sort();p=0
    for stamp,b in frames(d):
        if p>=len(shots):break
        while p<len(shots) and stamp>=shots[p][0]:
            desired,key,num=shots[p];out=sheets[key];im=Image.open(io.BytesIO(b)).convert('RGB');im.thumbnail((320,180));x=num%3*320;y=num//3*207
            out.paste(im,(x,y));ImageDraw.Draw(out).text((x+3,y+181),f'{d.name} #{key[0]:02} {stamp/1000:.2f}s',fill='white')
            p+=1
    root=d/'independent-review';root.mkdir(exist_ok=True)
    for (k,i),sheet in sheets.items():sheet.save(root/f'film-{k:02}-part-{i:02}.jpg',quality=92)
    print(d.name,len(sheets),'sheets',p,'/',len(shots),flush=True)
if __name__=='__main__':main()
