"""Verify actual H.264 in all specified films by decoding all samples. Save contacts distributed through each whole clip, hashes, PTS and blank/flat alerts; never invent or interpolate a frame."""
import argparse, csv, hashlib, json, statistics
from pathlib import Path
from PIL import Image,ImageDraw,ImageOps,ImageStat
from visual_qa_decode import decode
from qa_animation_films import digest,BASE
def main():
 a=argparse.ArgumentParser();a.add_argument('folder',type=Path);a.add_argument('out',type=Path);a.add_argument('--ids',type=int,nargs='+');p=a.parse_args();d=p.folder.resolve();dest=p.out.resolve()
 if not all(x.is_relative_to(BASE) for x in (d,dest)):raise ValueError('VEX QA only')
 ids=p.ids or list(range(1,21));catalog=sorted([f for f in d.glob('*.mp4') if int(f.name[:2]) in ids])
 if len(catalog)!=len(set(ids)):raise ValueError('missing or duplicate films')
 dest.mkdir(exist_ok=True,parents=True);report=[];issues=[];package=set()
 for f in catalog:
  meta=json.loads(f.with_suffix('.json').read_text());sha=meta.get('managed_sha256') or meta.get('new',{}).get('managed_sha256_at_launch')
  if not sha:raise ValueError(f'No capture provenance: {f}')
  package.add(sha);duration=meta['seconds'];cut=[duration*(k+.3)/18 for k in range(18)];shot=0;last=None;n=0;dup=0;blank=0;maxdark=0;startdark=None;diffs=[];sz=None;prev=None;changed=0
  contact=Image.new('RGB',(960,6*200),(18,21,24));dr=ImageDraw.Draw(contact)
  for t,img in decode(f):
   n+=1;sz=img.size
   if last is not None:
    if t<last:issues.append(f'{f.name} timestamp reversal')
    diffs.append(t-last)
   last=t;thumb=img.convert('L').resize((42,24));v=ImageStat.Stat(thumb);flat=v.stddev[0]<2.25
   h=hashlib.sha256(thumb.tobytes()).digest();changed+=int(prev!=h);prev=h
   if flat:
    blank+=1
    if startdark is None:startdark=t
   elif startdark is not None:maxdark=max(maxdark,t-startdark);startdark=None
   while shot<18 and t>=cut[shot]:
    im=ImageOps.contain(img,(320,179));x=shot%3*320;y=shot//3*200;contact.paste(im,(x+(320-im.width)//2,y+(178-im.height)//2));dr.text((x+4,y+179),f'{f.name[:2]}    {t:.2f} s',fill='white');shot+=1
  if startdark is not None:maxdark=max(maxdark,duration-startdark)
  if sz is None:raise ValueError('zero decoded samples')
  row={'file':f.name,'sha256':digest(f),'decoded_frames':n,'last_decoded_pts_s':round(last,4),'declared_seconds':duration,'captured_samples':meta['captured_frames'],'decoded_size':sz,'change_count':changed,'low_contrast_frames':blank,'longest_low_contrast_s':round(maxdark,4),'median_delta_s':round(statistics.median(diffs),5) if diffs else None,'managed_sha256':sha,'audio_metadata_tracks':meta['audio_tracks'],'interpolated':meta['interpolated'],'speed':meta.get('speed',1)}
  if row['sha256']!=meta['sha256'] or n!=meta['captured_frames'] or abs(last-duration)>.28 or shot<17 or row['audio_metadata_tracks']!=0 or row['interpolated']:issues.append(f'{f.name} integrity/duration mismatch: '+str(row))
  if maxdark>.35:issues.append(f'{f.name} requires visual review: low contrast for {maxdark:.2f}s')
  contact.save(dest/f'{f.stem}.jpg',quality=90);report.append(row);print(f.name,n,duration,'blank run',round(maxdark,3),flush=True)
 if len(package)!=1:issues.append('More than one final candidate digest')
 (dest/'decoded-manifest.json').write_text(json.dumps({'videos':report,'flags':issues,'hashes':sorted(package)},indent=2));print('FINAL integrity flags:',issues,flush=True)
 if issues:raise SystemExit(2)
if __name__=='__main__':main()
