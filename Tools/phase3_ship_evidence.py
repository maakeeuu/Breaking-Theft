"""Independently decode every delivered frame and package only verified evidence. No game ZIP."""
from pathlib import Path
import argparse, csv, hashlib, json, statistics, zipfile
import numpy as np
from PIL import Image,ImageDraw,ImageOps,ImageStat
from visual_qa_decode import decode
from phase3_films import IDS
from phase3_evidence import QA,BASE,require
from qa_animation_films import digest
def verify(d,out,ids):
 out.mkdir(parents=True,exist_ok=True);rows=[];flags=[]
 for k in ids:
  files=list(d.glob(f'{k:02d}-*.mp4'))
  if len(files)!=1:raise ValueError((k,files))
  f=files[0];meta=json.loads(f.with_suffix('.json').read_text());duration=meta['seconds'];cuts=(np.arange(20)+.25)*duration/20;j=0;n=0;last=0;ds=[];sc=Image.new('RGB',(960,5*155),(20,24,28));draw=ImageDraw.Draw(sc);flat=0;st=None;maxflat=0;dup=0;prev=None;changed=0
  for t,img in decode(f):
   if n:
    delta=t-last
    if delta<=0:flags.append(f'{f.name} invalid PTS at {n}')
    ds.append(delta)
   last=t;n+=1;thumb=img.convert('L').resize((48,27));h=hashlib.sha256(thumb.tobytes()).digest();dup+=int(prev==h);changed+=int(prev!=h);prev=h
   if ImageStat.Stat(thumb).stddev[0]<2.1:
    flat+=1
    if st is None:st=t
   elif st is not None:maxflat=max(maxflat,t-st);st=None
   while j<20 and t>=cuts[j]:
    xy=(j%4*240,j//4*155);im=ImageOps.contain(img,(239,134));sc.paste(im,xy);draw.text((xy[0]+3,xy[1]+135),f'{k:02d} / {t:.2f} s',fill='white');j+=1
  if st is not None:maxflat=max(maxflat,duration-st)
  if n!=meta['captured_frames'] or meta['sha256']!=digest(f) or abs(last-duration)>.4 or j<19:flags.append(f'{f.name} integrity/duration mismatch')
  if maxflat>.35 or changed<=3:flags.append(f'{f.name} possible blank/static section requires optical review')
  if meta['audio_tracks']!=0 or meta['interpolated'] or n<4:flags.append(f'{f.name} source format/frames')
  row={'file':f.name,'sha256':meta['sha256'],'managed_sha256':meta['managed_sha256'],'decoded_frames':n,'last_decoded_pts_s':round(last,3),'seconds':duration,'speed':meta['speed'],'interval_ms_p50_p95_p99':[round(float(x*1000),3) for x in np.percentile(ds,[50,95,99])],'same_thumbnail_adjacent':dup,'flat_frames':flat,'longest_flat_s':round(maxflat,3),'genuine_count':changed};rows.append(row)
  sc.save(out/(f.stem+'.jpg'),quality=88);print(f.name,n,duration,'blank run',round(maxflat,3),flush=True)
 if len({r['managed_sha256'] for r in rows})!=1:flags.append('mixed final builds')
 (out/'decoded-manifest.json').write_text(json.dumps({'videos':rows,'flags':flags},indent=2));return flags
def makezip(files,dst,compressed):
 if dst.exists():raise FileExistsError(dst)
 keys=set()
 with zipfile.ZipFile(dst,'x',zipfile.ZIP_DEFLATED if compressed else zipfile.ZIP_STORED,allowZip64=True) as arc:
  for name,p in files:
   if name in keys:raise ValueError('duplicate evidence archive keys')
   keys.add(name);arc.write(p,name)
 with zipfile.ZipFile(dst) as arc:
  corrupt=arc.testzip()
  if corrupt:raise ValueError('corrupt '+corrupt)
 print(dst,dst.stat().st_size,digest(dst),flush=True)
def main():
 ap=argparse.ArgumentParser();ap.add_argument('package');ap.add_argument('mode',choices=['verify','zip']);ap.add_argument('--ids',type=int,nargs='+');p=ap.parse_args();exe=require(p.package)
 d=QA/(p.package+'-Videos-Final');out=QA/(p.package+'-FinalReview');ids=p.ids or IDS
 if set(ids)-set(IDS):raise ValueError('parkour excluded')
 if p.mode=='verify':
  flags=verify(d,out,ids)
  if flags:print(flags);raise SystemExit(2)
  return
 dec=json.loads((out/'decoded-manifest.json').read_text())
 if dec['flags'] or len(dec['videos'])!=len(IDS) or {r['managed_sha256'] for r in dec['videos']}!={digest(exe.parent/'Breaking Theft_Data/Managed/Assembly-CSharp.dll')}:raise ValueError('incomplete/mixed verification')
 notes=BASE/'Source/SourceArt/CharacterAnimationPhaseIII';report=QA/(p.package+'-Reports')
 report.mkdir(exist_ok=True);extra=[]
 for n in ('PhaseIIIVisualAudit.md','JointIntegrityReport.md','MotionContinuityReport.md','PerformanceReport.md','FinalReport.ru.md','Progress.md','Handoff.md','IndependentQA.ru.md'):
  options=[report/n,notes/n,QA/(p.package+'-Performance')/n]
  f=next((x for x in options if x.is_file()),None)
  if not f:raise FileNotFoundError(n)
  extra.append((n,f))
 extra.extend([('Verification/decoded-manifest.json',out/'decoded-manifest.json'),('Verification/physics-performance.json',QA/(p.package+'-Performance')/'Performance.json'),('Verification/joints.json',QA/(p.package+'-Review')/'metrics/phase3-integrity.json')])
 extra.append(('Verification/native-gates.json',QA/(p.package+'-gate-summary.json')))
 extra.append(('Verification/player-package.json',QA/('package-'+p.package+'.json')))
 # Do not silently drop non-passing stress/control attempts. Raw data stays on PC;
 # small manifests/log verdicts in the report archive document what actually happened.
 candidates=sorted(set(QA.glob(p.package+'-*'))|set(QA.glob('R09-Loaded-*'))|set(QA.glob('R09-Interrupted-*')))
 for src in candidates:
  if '-Loaded-' not in src.name and '-Interrupted-' not in src.name:continue
  for rel in ['capture.json','Player.log']:
   if (src/rel).is_file():extra.append(('Load-and-capture-caveats/'+src.name+'/'+rel,src/rel))
 for filename in ['ReleaseManifest.json','ChangedFiles.txt']:
  src=next((x for x in [report/filename,notes/filename] if x.is_file()),None)
  if src:extra.append((filename,src))
 controlled=QA/(p.package+'-StopPivot')/'metrics/random-stop-comparison.json'
 if controlled.is_file():extra.append(('Verification/random-stop-comparison.json',controlled))
 oldrisks=QA/'R09-Review/review-windows/risk-optical-000.jpg'
 if p.package!='R09' and oldrisks.is_file():extra.append(('Comparison/R09-random-and-stop-events.jpg',oldrisks))
 halt=QA/(p.package+'-NearStop')/'metrics/near-extension-acquisitions.json'
 if halt.is_file():extra.append(('Verification/near-extension-acquisitions.json',halt))
 for candidate in ('NearStop','StairContact','StopPivot'):
  for sheet in sorted((QA/(p.package+'-'+candidate)/'review-windows').glob('*.jpg')):
   extra.append(('Control-'+candidate+'/'+sheet.name,sheet))
 stair=QA/(p.package+'-StairContact')/'metrics/first-second-anchors.json'
 if not stair.is_file():stair=QA/(p.package+'-Review')/'metrics/first-second-anchors.json'
 if stair.is_file():extra.append(('Verification/first-second-anchors.json',stair))
 if not controlled.is_file():
  alternate=QA/(p.package+'-Review')/'metrics/random-stop-comparison.json'
  if alternate.is_file():extra.append(('Verification/random-stop-comparison.json',alternate))
 if p.package not in ('R09','R10'):
  oldstair=QA/'R10-Review/review-windows/risk-optical-000.jpg'
  if oldstair.is_file():extra.append(('Comparison/R10-stair-and-walk-events.jpg',oldstair))
 physical=QA/'Physics'/(p.package+'-body-evidence.json')
 if physical.is_file():extra.append(('Verification/body-physical-evidence.json',physical))
 for actor in ('Walter','Jesse'):
  body=QA/(p.package+'-Body'+actor)
  for rel in ['native-fall-constraint.csv','body-native-stills/native-stills.json']:
   file=body/rel
   if file.is_file():extra.append(('Verification/'+actor+'/'+rel,file))
 overlay_names={'Animation_Debug_F7_PhaseII.png':'01-F7-history-on-skeleton.png','Animation_Debug_F7_F12_PhaseIII.png':'02-F12-history-off-skeleton.png','Animation_Debug_F7_NoSkeleton.png':'03-history-on-skeleton-off.png'}
 for f in sorted((QA/(p.package+'-Showcase')/'metrics').glob('Animation_Debug_F7*.png')):
  extra.append(('Actual-F7/'+overlay_names.get(f.name,f.name),f))
 for f in sorted((QA/(p.package+'-Review')/'review-windows').glob('*.jpg')):extra.append(('Risk-replays/'+f.name,f))
 for f in sorted(out.glob('*.jpg')):extra.append(('Contact-sheets/'+f.name,f))
 (d/'readme.txt').write_text('Реальные записи Windows-билда Breaking Theft, Phase III. Ролика № 12 нет: паркур исключён из задания. № 24 и 25: исходные кадры воспроизводятся вдвое медленнее; промежуточные кадры не генерировались. В № 19 и 35 отдельно подписаны старые сборки и измеренная человеческая походка. Все остальные видео сняты с одного финального кандидата Phase III. Звука нет. Источники и длительности указаны в manifest.json.',encoding='utf-8-sig')
 archive=QA/(p.package+'-Delivery');archive.mkdir(exist_ok=True)
 makezip([(f.name,f) for f in sorted(d.iterdir()) if f.is_file()],archive/'PhaseIII-Gameplay-Videos.zip',False)
 makezip(extra,archive/'PhaseIII-Reports.zip',True)
if __name__=='__main__':main()
