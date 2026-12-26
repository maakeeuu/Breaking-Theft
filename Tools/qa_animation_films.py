"""Assemble the requested final gameplay set using only UTC-bracketed frames from one real Windows candidate package. Each take keeps native wall timing, no interpolation, no sound, no game/window control. Clip 19 is the only intentionally labelled cross-build comparison."""
import argparse, csv, io, json, os, re, statistics, time, collections, hashlib
from pathlib import Path
import numpy as np
from PIL import Image,ImageDraw,ImageFont,ImageOps
from encode_animation_excerpt import Encoder,jpegs,nv12
NAMES=['Walter Idle and Body Mechanics','Jesse Idle and Body Mechanics','Walter Slow and Normal Walk','Jesse Slow and Normal Walk','Walter Run and Sprint','Jesse Run and Sprint','Starts Stops and Direction Changes','Walter Stair Ascent and Descent','Jesse Stair Ascent and Descent','Real Jesse House Full Movement Test','Jumping and Landing','Vault and Mantle','Sitting and Standing','Door Interaction','Phone Interaction and Facial Acting','Vehicle Entry and Exit','Active Balance and Physical Reactions','Falls and Recovery','Previous Build vs New Build','Uninterrupted Final Gameplay']
BASE=Path(__file__).resolve().parents[2]/'QA'/'AnimationPhaseII'
def read(p):return json.loads(Path(p).read_text('utf-8-sig'))
def digest(p):
    h=hashlib.sha256()
    with Path(p).open('rb') as f:
        for chunk in iter(lambda:f.read(1024*1024),b''):h.update(chunk)
    return h.hexdigest()
def frames(src):
    rows=list(csv.DictReader((src/'capture_frames.csv').open('r',encoding='utf-8-sig')))
    for row,jpeg in zip(rows,jpegs(src/'gameplay.mkv')):yield int(row['actual_capture_ms']),jpeg
def bounds(src):
    log=(src/'Player.log').read_text('utf-8',errors='replace')
    epoch=read(src/'capture_epoch.json')['record_start_epoch_s']*1000
    openids={};bounds=[]
    for found in re.finditer(r'PHASEII_FILM id=(\d+) (BEGIN|END) utc=(\d+) frame=(\d+)',log):
        k,act,t,f=found.groups();k=int(k);t=int(t)-epoch
        if act=='BEGIN':
            if k in openids:raise ValueError(f'{src}: duplicate BEGIN {k}')
            openids[k]=(t,int(f))
        elif k in openids:
            start,f0=openids.pop(k)
            if t-start<200:raise ValueError(f'Too-short actual take: {k} {t-start}')
            bounds.append((k,start,t,f0,int(f)))
    if openids:raise ValueError(f'Unclosed chapters in {src}: {openids}')
    return sorted(bounds,key=lambda a:a[1])
class Output:
    def __init__(self,k,out,slow=1):
        self.target=out/f'{k:02d}-{NAMES[k-1].replace(" ","-")}.mp4';self.frames=0;self.total=0;self.parts=[];self.last=None;self.slow=slow
        if self.target.exists():raise FileExistsError(self.target)
        self.enc=Encoder(self.target,1280,720,30,int(2.6e6));self.part=None
    def before(self,src,k,t0,t1,f0,f1):
        self.part=dict(source=src.name,raw_player_frames=[f0,f1],requested_window_ms=[round(t0),round(t1)],samples=0,from_ms=None,to_ms=None);self.parts.append(self.part);self.last=None
    def put(self,t,jpeg):
        if self.part['from_ms'] is None:self.part['from_ms']=t
        if self.last is not None:
            t0,raw=self.last;delta=round((t-t0)*10000*self.slow)
            if delta<=0:return
            self.enc.frame(self.total,delta,nv12(raw,1280,720));self.total+=delta;self.frames+=1
        self.last=(t,jpeg);self.part['to_ms']=t;self.part['samples']+=1
    def end(self,t1):
        if self.last is None:raise ValueError('No captured frame in marker range')
        t,raw=self.last;dt=round(max(1,min(250,t1-t))*10000*self.slow);self.enc.frame(self.total,dt,nv12(raw,1280,720));self.total+=dt;self.frames+=1;self.last=None
    def close(self,sha):
        self.enc.close()
        if self.frames<8 or self.total<.35e7:raise ValueError(f'Empty chapter: {self.target}')
        info=dict(name=self.target.name,parts=self.parts,seconds=round(self.total/1e7,3),captured_frames=self.frames,audio_tracks=0,interpolated=False,speed=1/self.slow,sha256=digest(self.target),managed_sha256=sha)
        self.target.with_suffix('.json').write_text(json.dumps(info,indent=2));return info
def chunks(audit,files,ids,out,slow):
    subset=set(ids or (list(range(1,19))+[20]));owners=[read(p/'owner.json') for p in files]
    hashes={o['managed_sha256_at_launch'] for o in owners}
    sources={str(Path(o['source']).resolve()) for o in owners}
    if len(hashes)!=1 or len(sources)!=1:raise RuntimeError('The final clips must all come from one physically independent package.')
    sha=next(iter(hashes))
    if not Path(next(iter(sources))).is_relative_to(BASE/'Packages'):raise ValueError('not an immutable QA package')
    expected=collections.Counter()
    for src in files:
        for k,*_ in bounds(src):
            if k in subset:expected[k]+=1
    missing=subset-set(expected)
    if missing:raise ValueError(f'No valid native brackets for {missing}; do not invent a clip.')
    writers={};complete=[]
    for src in files:
        active=[b for b in bounds(src) if b[0] in subset]
        if not active:continue
        pos=0;enc=None
        for t,raw in frames(src):
            while pos<len(active) and t>=active[pos][2]:
                k,lo,hi,*_=active[pos]
                if not enc:raise ValueError(f'No images for {src}/{k}')
                enc.end(hi);expected[k]-=1
                if expected[k]==0:
                    complete.append(writers.pop(k).close(sha));print('wrote',k,complete[-1]['seconds'],flush=True)
                pos+=1;enc=None
            if pos>=len(active):break
            k,lo,hi,f0,f1=active[pos]
            if t<lo:continue
            if not enc:
                if k not in writers:writers[k]=Output(k,out,slow)
                enc=writers[k];enc.before(src,k,lo,hi,f0,f1)
            enc.put(t,raw)
        if pos<len(active):
            # A final player HWND can disappear within one native timestamp.
            if pos==len(active)-1 and enc and enc.last and enc.last[0]>=active[pos][2]-150:
                k=active[pos][0];enc.end(active[pos][2]);expected[k]-=1
                if expected[k]==0:complete.append(writers.pop(k).close(sha))
            else:raise ValueError(f'{src}: recording truncated before all chapters.')
    return complete
def stage_times(run,hero,tag):
    rows=list(csv.DictReader((run/'metrics'/'frames.csv').open()));r=[x for x in rows if x['hero']==hero and x['stage']==tag]
    if not r:raise ValueError((run,hero,tag))
    # Unity realtime vs external startup alignment: Popen wall sample and first capture
    # differ by driver startup ticks. See catalog evidence. No claim phase-locked to gait.
    launch=read(run/'owner.json')['timestamp_epoch'];clock=run/'capture_epoch.json'
    first=read(clock)['record_start_epoch_s'] if clock.is_file() else (run/'gameplay.mkv').stat().st_ctime
    return (float(r[0]['time_s'])-(first-launch))*1000,(float(r[-1]['time_s'])-(first-launch))*1000
def compare(before,after,human,out):
    dst=out/'19-Previous-Build-vs-New-Build.mp4'
    if dst.exists():raise FileExistsError(dst)
    imgs=[Image.open(human/f'side_{i:03}.png').convert('RGB') for i in range(32)]
    stage_pairs=[]
    for hero in ('Walter','Jesse'):
        for seg in ('start_walk','brisk'):
            p=stage_times(before,hero,seg);q=stage_times(after,hero,seg)
            stage_pairs.append((hero,seg,p[0]+120,q[0]+120,min(p[1]-p[0],q[1]-q[0])-220))
    font=ImageFont.truetype(r'C:\Windows\Fonts\segoeui.ttf',19);small=ImageFont.truetype(r'C:\Windows\Fonts\segoeui.ttf',14)
    enc=Encoder(dst,1280,380,30,2700000);n=0;tEncoder=0
    def thin(run,ranges):
        keep=[[] for _ in ranges];j=0
        for stamp,raw in frames(run):
            while j<len(ranges) and stamp>=ranges[j][1]+120:j+=1
            if j==len(ranges):break
            if stamp>=ranges[j][0]-120:keep[j].append((stamp,raw))
        return keep
    aa=thin(before,[(p,p+length) for _,_,p,q,length in stage_pairs])
    bb=thin(after,[(q,q+length) for _,_,p,q,length in stage_pairs])
    try:
        for i,(hero,segment,p,q,length) in enumerate(stage_pairs):
            actual=[s for s in bb[i] if q<=s[0]<q+length]
            if len(actual)<3:raise ValueError('Unmatched comparison window')
            start=actual[0][0];old=0
            for j,(stamp,raw) in enumerate(actual):
                target=p+(stamp-start)
                while old+1<len(aa[i]) and aa[i][old+1][0]<=target:old+=1
                dt=(actual[j+1][0]-stamp) if j+1<len(actual) else (stamp-actual[j-1][0]);dt=max(1,dt)
                frame=Image.new('RGB',(1280,380),(26,29,33));dr=ImageDraw.Draw(frame)
                for col,v in enumerate((aa[i][old][1],raw)):
                    im=Image.open(io.BytesIO(v));im.thumbnail((495,278));frame.paste(im,(col*500,40))
                ref=imgs[int(((stamp-start)%1072)*30/1000)%32].resize((268,268))
                frame.paste(ref,(1006,45))
                dr.text((8,8),f'Previous / {hero} / {segment}',font=font,fill='white')
                dr.text((508,8),f'New / {hero} / {segment}',font=font,fill=(178,230,202))
                dr.text((1012,8),'Human / measured markers',font=small,fill='white')
                dr.text((8,325),'Original-speed gameplay, same scripted route and camera; reference cycle loops, not phase-locked.',font=small,fill='white')
                dr.text((8,347),'Human gait: Horst et al. (2019), adapted marker reconstruction, DOI 10.17632/svx74xcrjr.2, CC BY 4.0.',font=small,fill=(207,212,214))
                blob=io.BytesIO();frame.save(blob,'JPEG',quality=92);enc.frame(tEncoder,dt*10000,nv12(blob.getvalue(),1280,380));tEncoder+=dt*10000;n+=1
    finally:enc.close()
    info=dict(name=dst.name,seconds=round(tEncoder/1e7,3),captured_frames=n,audio_tracks=0,interpolated=False,previous=read(before/'owner.json'),new=read(after/'owner.json'),comparison='Same stages; source sampled at actual recorded time. Human 1.072 s loop, not phase-locked.',reference='https://doi.org/10.17632/svx74xcrjr.2',license='CC BY 4.0',stage_windows_ms=stage_pairs,sha256=digest(dst))
    dst.with_suffix('.json').write_text(json.dumps(info,indent=2));return info
def main():
    a=argparse.ArgumentParser();a.add_argument('out',type=Path);a.add_argument('runs',type=Path,nargs='*');a.add_argument('--ids',type=int,nargs='+');a.add_argument('--slow',type=int,choices=[1,2],default=1);a.add_argument('--comparison',type=Path,nargs=3,metavar=('BASELINE','FINAL','HUMAN'));args=a.parse_args()
    o=args.out.resolve()
    if not o.is_relative_to(BASE):raise ValueError('dedicated QA output only')
    for s in list(args.runs)+list(args.comparison or []):
        if not s.resolve().is_relative_to(BASE):raise ValueError('dedicated VEX input only')
    o.mkdir(parents=True,exist_ok=True)
    if args.runs:chunks(BASE,args.runs,args.ids,o,args.slow)
    if args.comparison:compare(*args.comparison,o)
    records=[read(p) for p in sorted(o.glob('*.json')) if p.name!='manifest.json']
    (o/'manifest.json').write_text(json.dumps(records,indent=2));print(f'{len(records)} actual MP4 descriptions',flush=True)
if __name__=='__main__':main()
