"""Locate real gameplay snapshots in our recorded window (no desktop capture).
Useful to select matched before/after segments despite differing load timings.
Does not interpret a low image error as proof of movement quality.
"""
import argparse, csv, io, json
from pathlib import Path
import numpy as np
from PIL import Image
from encode_animation_excerpt import jpegs
def tiny(im):
    im.draft('RGB',(192,108))
    # Drop tiny HUD/caption region near the edges; focus on the actual character/world.
    w,h=im.size
    crop=im.crop((int(w*.11),int(h*.07),int(w*.91),int(h*.89)))
    return np.asarray(crop.convert('RGB').resize((48,27),Image.Resampling.BOX),dtype=np.int16)
def locate(src,shots):
    ims=[]
    for p in shots:
        with Image.open(p) as im:ims.append(tiny(im))
    ref=np.stack(ims);best=np.full(len(ref),float('inf'));indices=np.zeros(len(ref),dtype=np.int32)
    rows=list(csv.DictReader((src/'capture_frames.csv').open()))
    for i,raw in enumerate(jpegs(src/'gameplay.mkv')):
        with Image.open(io.BytesIO(raw)) as im:a=tiny(im)
        err=np.mean(np.abs(ref-a),axis=(1,2,3))
        good=err<best;best[good]=err[good];indices[good]=i
    return [{'snapshot':p.name,'match_s':round(int(rows[k]['actual_capture_ms'])/1000,3),'rgb_abs_error':round(float(v),3)} for p,k,v in zip(shots,indices,best)]
if __name__=='__main__':
    a=argparse.ArgumentParser();a.add_argument('run',type=Path);a.add_argument('shots',nargs='+',type=Path);args=a.parse_args()
    print(json.dumps(locate(args.run,args.shots),indent=2))
