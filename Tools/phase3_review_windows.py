"""Direct real-frame optical witnesses around measured events, retaining native frame timestamps.
No optical flow, simulated frames, external video, pose-only rendering or AI synthesis."""
from pathlib import Path
import argparse, csv, io, json,re
import numpy as np
from PIL import Image,ImageDraw,ImageOps
from phase3_films import Source,read
from phase3_evidence import QA
def extract(run,frames,filename,path=None):
 d=run.resolve();out=(path or d/'review-windows');out.mkdir(exist_ok=True);source=Source(d)
 try:
  epoch=read(d/'capture_epoch.json')['record_start_epoch_s'];log=(d/'Player.log').read_text(encoding='utf8',errors='replace')
  marks=[(int(f),float(r),int(utc)/1000) for utc,f,r in re.findall(r'utc=(\d+) frame=(\d+) game=\S+ real=(\S+)',log)]
  # Player log writes UTC and its unscaled high precision clock contiguously at each marker.
  if not marks:raise ValueError('no native clock alignment')
  table=Image.new('RGB',(960,len(frames)*125),(17,22,25));ink=ImageDraw.Draw(table)
  for row,(frame,real,label) in enumerate(frames):
   m=min(marks,key=lambda x:abs(x[0]-frame));center=(m[2]+real-m[1]-epoch)*1000
   for j,offset in enumerate((-120,-72,-24,24,72,120)):
    i=np.searchsorted(source.ts,center+offset);choices=[n for n in (int(i)-1,int(i)) if 0<=n<len(source.ts)]
    if not choices:continue
    ix=min(choices,key=lambda n:abs(source.ts[n]-center-offset));img=Image.open(io.BytesIO(source.jpeg(ix)));img=ImageOps.contain(img,(159,90));x=j*160;y=row*125;table.paste(img,(x,y));ink.text((x+1,y+91),f'{(source.ts[ix]-center):+.0f}ms / sample {ix}',fill='white')
   ink.text((2,row*125+105),f'{label} | native frame {frame} | unscaled {real:.5f}s',fill=(180,239,210))
  p=out/filename;table.save(p,quality=92);print(p)
 finally:source.close()
def main():
 ap=argparse.ArgumentParser();ap.add_argument('run',type=Path);p=ap.parse_args();d=p.run.resolve()
 if not d.is_relative_to(QA):raise ValueError('PhaseIII only')
 j=read(d/'metrics/phase3-integrity.json');cases=[]
 for k,r in j['knee_tremor'].items():
  if not k.endswith('/R') or '/standing/' in k:continue
  if r['largest']:
   event=r['largest'][0];cases.append((event['at_frame'],event['time_s'],k+f' peak two-lobe {event["two_lobe_degrees"]:.2f} deg'))
 for k,route in j['routes'].items():
  event=route['worst_hip']
  if k.endswith('-22') or k.endswith('-26') or k.endswith('-28'):cases.append((event['frame'],event['real_s'],k+f' hip {event["signed_mm"]:.1f} mm'))
 if not cases:raise ValueError('no recorded data')
 for i in range(0,len(cases),8):extract(d,cases[i:i+8],f'actual-contact-review-{i:02}.jpg')
if __name__=='__main__':main()
