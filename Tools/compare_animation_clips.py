"""Labelled side-by-side BEFORE/AFTER original gameplay. Align at a measured
same event (snapshot lookup); no time warping or synthesis, no game audio.
Frame holds occur only if the other real recording has a lower sample cadence.
"""
import argparse, csv, io, json
from pathlib import Path
from PIL import Image,ImageOps,ImageDraw,ImageFont
from encode_animation_excerpt import Encoder, jpegs, nv12

def source(path):
    records=list(csv.DictReader((path/'capture_frames.csv').open()))
    for r,j in zip(records,jpegs(path/'gameplay.mkv')):yield int(r['actual_capture_ms']),j
def main():
    q=argparse.ArgumentParser();q.add_argument('before',type=Path);q.add_argument('after',type=Path);q.add_argument('output',type=Path);q.add_argument('--before-start',type=float,required=True);q.add_argument('--after-start',type=float,required=True);q.add_argument('--seconds',type=float,default=13);args=q.parse_args()
    base=Path(__file__).resolve().parents[2]/'QA';a=args.before.resolve();b=args.after.resolve();out=args.output.resolve()
    if not all(p.is_relative_to(base) for p in (a,b,out)) or out.exists() or out.suffix.lower()!='.mp4':raise ValueError("isolated fresh QA file only")
    it=source(a);old=None;nxt=next(it,None);samples=[];begin=None;start1=args.before_start*1000;start2=args.after_start*1000
    font=ImageFont.truetype(r'C:\Windows\Fonts\segoeui.ttf',19)
    enc=Encoder(out,1280,396,24,2800000);n=0;last_image=None;last_t=0;dur=0
    try:
        for t,bb in source(b):
            if t<start2:continue
            if t>=start2+1000*args.seconds:break
            if begin is None:begin=t
            ref=start1+(t-begin)
            while nxt and nxt[0]<=ref:old=nxt;nxt=next(it,None)
            if not old:continue
            def tile(raw):
                im=Image.open(io.BytesIO(raw));im.draft('RGB',(960,540))
                return ImageOps.pad(im.convert('RGB'),(640,360),method=Image.Resampling.BILINEAR)
            canvas=Image.new('RGB',(1280,396),(27,27,27));canvas.paste(tile(old[1]),(0,36));canvas.paste(tile(bb),(640,36))
            dr=ImageDraw.Draw(canvas);dr.text((12,4),'ДО  ·  опубликованный b93d001',font=font,fill=(245,245,245));dr.text((652,4),'ПОСЛЕ  ·  VEX / та же игровая последовательность',font=font,fill=(192,235,192))
            raw=io.BytesIO();canvas.save(raw,'JPEG',quality=94)
            cur=round((t-begin)*10000)
            if last_image is not None and cur>last_t:
                dur=cur-last_t;enc.frame(last_t,dur,last_image);n+=1
            last_t=cur;last_image=nv12(raw.getvalue(),1280,396);samples.append((t,old[0]))
        if last_image is not None and dur>0:enc.frame(last_t,dur,last_image);n+=1
    finally:enc.close()
    if n<12:raise ValueError('not enough matched native images')
    meta={'before':str(a),'after':str(b),'before_start':args.before_start,'after_start':args.after_start,
          'seconds':(last_t+dur)/1e7,'sample_count':n,'after_capture_hz':round((n-1)*1000/(samples[-1][0]-samples[0][0]),3),
          'resolution':[1280,396],'unique_before_images_used':len(set(y for x,y in samples)),'audio_tracks':0,'labels':'До / После','motion_interpolation':False}
    out.with_suffix('.json').write_text(json.dumps(meta,indent=2,ensure_ascii=False),encoding='utf-8');print(n,'real sample pairs;',round(out.stat().st_size/1e6,2),'MB')
if __name__=='__main__':main()
