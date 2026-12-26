"""Extract the nearest real native-window image to each BodyStill UTC marker. No game launch."""
import argparse, csv, io, json, hashlib, re
from pathlib import Path
from bisect import bisect_left
from PIL import Image
from phase3_films import Source
from qa_animation_films import read

def picture(im):
    light, dark, pink = 0., 1., 0
    px=im.load(); w,h=im.size
    for y in range(1,49):
        for x in range(1,65):
            # Unity's GetPixel has a bottom-left origin, unlike PIL.
            r,g,b=px[x*w//65, h-1-y*h//49]
            pink+=r>242.25 and g<12.75 and b>242.25
            l=(.299*r+.587*g+.114*b)/255
            light=max(l,light);dark=min(l,dark)
    return dict(pink=int(pink),contrast=round(light-dark,5),has_picture=bool(pink<64 and light-dark>.05))
MARK=re.compile(r'PHASEIII_BODY_STILL name=(Animation_[A-Za-z_]+) utc=(\d+) frame=(\d+) game=([\d\.]+) real=([\d\.]+)')
def extract(folder):
    run=Path(folder).resolve();log=(run/'Player.log').read_text('utf-8',errors='replace')
    marks=list(MARK.finditer(log))
    if not marks: raise ValueError(f'No film markers: {run}')
    clock=read(run/'capture_epoch.json')['record_start_epoch_s']*1000
    source=Source(run)
    out=run/'body-native-stills';out.mkdir(exist_ok=True)
    rows=[];names=set()
    try:
        for mark in marks:
            name,utc,frame,game,real=mark.groups();t=int(utc)-clock
            if name in names: raise ValueError(f'Duplicate marker: {name}')
            names.add(name)
            if not source.ts[0]<=t<=source.ts[-1]:raise ValueError(f'Marker outside native recording: {name}')
            i=bisect_left(source.ts,t);options=[k for k in (i-1,i) if 0<=k<len(source.ts)]
            k=min(options,key=lambda k:abs(float(source.ts[k])-t));native_ms=int(source.ts[k])
            blob=source.jpeg(k)
            with Image.open(io.BytesIO(blob)) as img: im=img.convert('RGB')
            dest=out/(name+'.png');im.save(dest)
            rows.append(dict(name=name,png=dest.name,size=dest.stat().st_size,dimensions=im.size,
                unity_marker_frame=int(frame),game_s=float(game),realtime_s=float(real),marker_utc_ms=int(utc),
                capture_index=int(k),window_sample_ms=native_ms,marker_ms_from_start=round(t,3),sample_minus_marker_ms=round(native_ms-t,3),
                source_jpeg_sha256=hashlib.sha256(blob).hexdigest(),png_sha256=hashlib.sha256(dest.read_bytes()).hexdigest(),**picture(im)))
    finally:source.close()
    info=dict(run=run.name,source_file='gameplay.mkv',player_sha256=source.sha,
        note='Original full native window MJPEG decoded to PNG. Samples nearest to UTC marker; Unity marker is not asserted to be the exact same displayed frame. HasPicture thresholds evaluated independently on captured pixels.',
        stills=rows,all_have_picture=all(r['has_picture'] for r in rows))
    (out/'native-stills.json').write_text(json.dumps(info,indent=2,ensure_ascii=False),encoding='utf-8')
    print(f'{run.name}: {len(rows)} native stills; all_have_picture={info["all_have_picture"]}; max |clock offset|={max(abs(r["sample_minus_marker_ms"]) for r in rows):.2f}ms')
    if not info['all_have_picture']:raise ValueError(f'Black/low contrast/junk native still: {run}')
if __name__=='__main__':
    ap=argparse.ArgumentParser(description=__doc__);ap.add_argument('run',nargs='+')
    for folder in ap.parse_args().run:extract(folder)
