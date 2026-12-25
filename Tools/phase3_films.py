"""Phase III evidence archive. All game takes are real, UTC-bracketed final-player window samples.
Real-time clips retain measured PTS. 24/25 have explicit 0.5x playback (no interpolated frames)."""
from pathlib import Path
import argparse, csv, io, json, os, re, statistics, sys
from PIL import Image,ImageDraw,ImageFont
import numpy as np
from qa_animation_films import NAMES as OLDN, read, digest, bounds
from encode_animation_excerpt import Encoder,nv12
from phase3_evidence import BASE,QA,OLD,require
NAMES=OLDN+['Joint Integrity Close-Up','Knee and Ankle Stability','Elbow and Shoulder Stability','Slow Motion Walk Cycle','Slow Motion Run Cycle','Rapid Direction Changes','Continuous Locomotion Transitions','Stair Transition Close-Up','IK Singularity Stress Test','Randomized Input Stress Test','Animation to Physics Transition','Physics to Animation Transition','Sliding Door Threshold','Frame Pacing Comparison','Phase II vs Phase III Full Comparison','Uninterrupted Final Gameplay and Return']
IDS=[i for i in range(1,37) if i!=12]
class Source:
 def __init__(self,d,approved=None):
  self.d=d;self.owner=read(d/'owner.json');self.cp=read(d/'capture.json');self.raw=d/'gameplay.mkv'
  if self.cp['capture_error'] or self.cp['samples']<6 or self.cp['desktop_captured'] or not self.cp['silent']:raise ValueError(f'not an owned native recording {d}')
  if approved and Path(self.owner['source']).resolve()!=approved.resolve():raise ValueError('not final immutable executable')
  idx=d/'phase3-window-index.npz';self.sha=self.owner['managed_sha256_at_launch']
  if idx.is_file():
   with np.load(idx) as ar:
    if int(ar['bytes'])!=self.raw.stat().st_size:raise ValueError('changed original recording')
    self.ts=ar['ts'];self.offset=ar['offset'];self.length=ar['length']
  else:
   self.ts=np.array([int(r['actual_capture_ms']) for r in csv.DictReader((d/'capture_frames.csv').open())],dtype='i8')
   off=[];length=[];data=bytearray();base=0
   with self.raw.open('rb') as f:
    while True:
     more=f.read(1024*1024);data.extend(more);pos=0
     while True:
      a=data.find(b'\xff\xd8\xff',pos)
      if a<0:pos=max(pos,len(data)-2);break
      b=data.find(b'\xff\xd9',a+3)
      if b<0:pos=a;break
      off.append(base+a);length.append(b+2-a);pos=b+2
     if pos:del data[:pos];base+=pos
     if not more:break
   self.offset=np.array(off,dtype='i8');self.length=np.array(length,dtype='i4')
   if not len(off)==len(self.ts)==self.cp['samples']:raise ValueError(f'incomplete raw movie {d.name}: {len(off)}/{len(self.ts)}')
   # All new index files live under Phase III, including indices of archival sources.
   if d.is_relative_to(QA):np.savez(idx,bytes=self.raw.stat().st_size,ts=self.ts,offset=self.offset,length=self.length)
  self.f=self.raw.open('rb')
  # The Phase I archival comparison predates UTC film chapter emission. It is
  # used solely with its original native stage CSV, never as a final chapter.
  self.intervals=[] if d.resolve()==(OLD/'PriorMatched').resolve() and not (d/'capture_epoch.json').is_file() else bounds(d)
 def window(self,lo,hi):return np.where((self.ts>=lo)&(self.ts<hi))[0]
 def jpeg(self,i):
  self.f.seek(int(self.offset[i]));return self.f.read(int(self.length[i]))
 def close(self):self.f.close()
def seal(f,meta):
 meta.update(name=f.name,audio_tracks=0,interpolated=False,sha256=digest(f));f.with_suffix('.json').write_text(json.dumps(meta,indent=2));return meta
def path_for(out,k):return out/f'{k:02d}-{NAMES[k-1].replace(" ","-")}.mp4'
def make_clip(out,k,srcs,sha,overlays=None):
 dest=path_for(out,k);parts=[(src,b) for src in srcs for b in src.intervals if b[0]==k]
 if dest.exists():
  row=read(dest.with_suffix('.json'))
  if row.get('managed_sha256')==sha and digest(dest)==row['sha256']:return row
  raise ValueError(f'refusing partial or stale {dest}')
 if not parts:raise ValueError('Missing actual event brackets for '+str(k))
 speed=.5 if k in (24,25) else 1;duration=0;n=0;summary=[];enc=Encoder(dest,1280,720,30,int(3.8e6))
 try:
  for path,(id_,lo,hi,f0,f1) in parts:
   ids=path.window(lo,hi);ts=path.ts[ids]
   if len(ids)<4 or ts[-1]<hi-290:raise ValueError(f'truncated {path.d.name}/{k}: {len(ids)}, end {ts[-1] if len(ids) else None} vs {hi}')
   idx0=n
   for j,i in enumerate(ids):
    delta=(ts[j+1]-ts[j]) if j+1<len(ids) else max(1,min(250,hi-ts[j]))
    if delta<=0:continue
    stamp=int(round(delta*10000/speed));jpg=path.jpeg(i)
    if k==34:
     im=Image.open(io.BytesIO(jpg)).convert('RGB');dr=ImageDraw.Draw(im);overlay=(overlays or {}).get((path.d.name,f0),'Measured intervals: see frame pacing report')
     dr.rectangle((10,12,710,44),fill=(14,20,26));dr.text((18,18),overlay,fill='white',font=ImageFont.truetype('C:/Windows/Fonts/segoeui.ttf',16));bb=io.BytesIO();im.save(bb,'JPEG',quality=95);jpg=bb.getvalue()
    enc.frame(duration,stamp,nv12(jpg,1280,720));duration+=stamp;n+=1
   summary.append({'source':str(path.d),'original_player_frames':[f0,f1],'source_ms':[int(ts[0]),int(ts[-1])],'frames':n-idx0,'observed_capture_hz':round((len(ts)-1)*1000/max(1,ts[-1]-ts[0]),3),'original_png_size':[path.cp['width'],path.cp['height']]})
 finally:enc.close()
 return seal(dest,dict(parts=summary,managed_sha256=sha,seconds=round(duration/1e7,4),captured_frames=n,speed=speed,source='Final native opt-in Windows Player; timestamps are actual window samples, not synthetic present.'))
def stage_times(run,hero,tag):
 # Each immutable matched run wrote the CSV once immediately after its last sampled
 # settle frame. The Windows creation clock anchors Unity realtime to wall time. This
 # avoids the roughly 0.8-1.1s native player startup offset vs external Popen observed
 # independently at native UTC chapter brackets. No gait/optical frame synthesis.
 p=run/'metrics/frames.csv';rr=list(csv.DictReader(p.open()));chosen=[r for r in rr if r['hero']==hero and r['stage']==tag]
 st=p.stat();born=getattr(st,'st_birthtime',st.st_ctime);clock=run/'capture_epoch.json'
 if clock.is_file():capture=read(clock)['record_start_epoch_s']
 elif run.resolve()==(OLD/'PriorMatched').resolve():
  # VEX's pre-UTC-clock recorder created its raw MKV immediately before the first
  # window sample. On three retained runs with both clocks the difference is <=1ms.
  rawstat=(run/'gameplay.mkv').stat();capture=getattr(rawstat,'st_birthtime',rawstat.st_ctime)
 else:raise ValueError('missing current capture epoch')
 launch=read(run/'owner.json')['timestamp_epoch'];epoch=born-float(rr[-1]['time_s'])
 if not chosen or not .1<epoch-launch<3 or abs(st.st_mtime-born)>4:raise ValueError(f'Native comparison clock cannot be verified for {run}.')
 return tuple((float(r['time_s'])+epoch-capture)*1000 for r in (chosen[0],chosen[-1]))
def compare(out,k,old1,old2,now,human,sha):
 dest=path_for(out,k)
 if dest.exists():
  rec=read(dest.with_suffix('.json'))
  if rec['managed_sha256']==sha and rec['sha256']==digest(dest):return rec
  raise ValueError('stale comparison')
 ref=[Image.open(human/f'side_{i:03}.png').convert('RGB') for i in range(32)]
 w,h=1280,560;enc=Encoder(dest,w,h,30,3000000);n=0;length=0;parts=[];font=ImageFont.truetype('C:/Windows/Fonts/segoeui.ttf',19);small=ImageFont.truetype('C:/Windows/Fonts/segoeui.ttf',14)
 stages=['start_walk','brisk'] if k==19 else ['idle','start_walk','walk_stop','brisk','jog','run_enter','sprint_enter','sprint_brake','turn90','reverse','jump_approach','jump_land','recover']
 actual=[{r['stage'] for r in csv.DictReader((d.d/'metrics/frames.csv').open())} for d in [old1,old2,now]]
 stages=[s for s in stages if all(s in v for v in actual)]
 if len(stages)<2:raise ValueError('no matched activities')
 try:
  for actor in ['Walter','Jesse']:
   for tag in stages:
    sources=[old1,old2,now];interval=[stage_times(d.d,actor,tag) for d in sources];cliplen=min(b-a for a,b in interval)-240
    if cliplen<300:continue
    starts=[a+120 for a,b in interval];samples=now.window(starts[2],starts[2]+cliplen);ts=now.ts[samples]
    if len(samples)<4:raise ValueError('incomplete paired comparison')
    for j,i in enumerate(samples):
     rel=int(ts[j])-starts[2];dt=int(ts[j+1]-ts[j]) if j+1<len(ts) else max(1,int(np.median(np.diff(ts))))
     if dt<=0:continue
     disp=Image.new('RGB',(w,h),(19,23,29));dr=ImageDraw.Draw(disp)
     for c,src in enumerate(sources):
      ii=i if c==2 else int(np.clip(np.searchsorted(src.ts,starts[c]+rel,side='right')-1,0,len(src.ts)-1))
      im=Image.open(io.BytesIO(src.jpeg(ii))).convert('RGB');im.thumbnail((420,236));disp.paste(im,(c*425,36));dr.text((c*425+8,8),['Phase I prior','Phase II C04','Phase III final'][c],font=font,fill='white')
     dur=max(0,rel);measured=ref[int((dur%1072)*30/1000)%32].resize((185,185));disp.paste(measured,(30,317))
     dr.text((250,325),f'{actor} / {tag}. Matched route at original speed, not gait-phase locked.',font=font,fill='white')
     dr.text((250,373),'Lower left: measured human walking reference only, not sprint/turn mocap.',font=small,fill=(200,230,220));dr.text((250,410),'Horst et al. (2019), adapted marker reconstruction, DOI 10.17632/svx74xcrjr.2, CC BY 4.0.',font=small,fill=(200,230,220))
     dr.text((250,460),'Reference only. No footage or animations extracted from GTA V. No optical interpolation.',font=small,fill='white');blob=io.BytesIO();disp.save(blob,'JPEG',quality=91)
     enc.frame(length,dt*10000,nv12(blob.getvalue(),w,h));length+=dt*10000;n+=1
    parts.append({'actor':actor,'stage':tag,'native_ranges_ms':interval})
 finally:enc.close()
 return seal(dest,dict(seconds=round(length/1e7,3),captured_frames=n,speed=1,managed_sha256=sha,comparison_sha256=[old1.sha,old2.sha,now.sha],source_owners=[s.owner for s in [old1,old2,now]],parts=parts,alignment='UTC file-creation instant at last native CSV frame + measured stage times; no phase locking',reference='https://doi.org/10.17632/svx74xcrjr.2 (CC BY 4.0)'))
def main():
 ap=argparse.ArgumentParser();ap.add_argument('package');ap.add_argument('--ids',type=int,nargs='+');p=ap.parse_args();exe=require(p.package);sha=digest(exe.parent/'Breaking Theft_Data/Managed/Assembly-CSharp.dll')
 ids=p.ids or IDS
 if set(ids)-set(IDS):raise ValueError('out of scope chapter (e.g. vault #12)')
 out=QA/(p.package+'-Videos-Final');out.mkdir(exist_ok=True)
 runs=['Showcase','Review','NativeWalter','NativeJesse','WorldWalter','WorldJesse','BodyWalter','BodyJesse','Acting','Movement']
 src=[Source(QA/(p.package+'-'+k),exe) for k in runs if (QA/(p.package+'-'+k)/'capture.json').is_file()]
 if any(s.sha!=sha for s in src):raise ValueError('mixed candidate')
 old=[];pacer={}
 try:
  for s in src:
   nd=s.d/'metrics/phase3-integrity.json'
   if not nd.is_file():continue
   reports=read(nd)['target_rate'];fl=[b for b in s.intervals if b[0]==34]
   if len(fl)==len(reports):
    for b,r in zip(fl,reports):pacer[s.d.name,b[3]]=f"{('Walter','Jesse')[int(r['actor'])]} | cap {r['target_Hz']} | observed {r['measured_Hz']:.1f} Hz | P50/P95 {r['frame_ms']['p50']:.1f}/{r['frame_ms']['p95']:.1f} ms"
  for k in ids:
   if k in (19,35):
    if not old:old.extend([Source(OLD/'PriorMatched'),Source(OLD/'C04-Matched'),Source(QA/(p.package+'-Matched'),exe)])
    row=compare(out,k,*old,OLD/'BaselineAudit/HumanReference-30Hz',sha)
   else: row=make_clip(out,k,src,sha,pacer)
   print(row['name'],row['seconds'],row['captured_frames'],flush=True)
 finally:
  for s in src+old:s.close()
 records=[read(f.with_suffix('.json')) for f in sorted(out.glob('*.mp4'))];(out/'manifest.json').write_text(json.dumps(records,indent=2))
if __name__=='__main__':main()
