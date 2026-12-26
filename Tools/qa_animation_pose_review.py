"""Independent visual & numerical readback. For raw player MKV+CSV only; labels use measured game/capture clock fit, do not trust solver goals."""
import argparse,csv,io,json,math,re,statistics
from pathlib import Path
from collections import defaultdict
from PIL import Image,ImageDraw,ImageOps
from qa_animation_films import frames,BASE
def pct(a,q):
    a=sorted(x for x in a if math.isfinite(x))
    return round(a[min(len(a)-1,max(0,int(round(q*(len(a)-1)))))],4) if a else None
def stats(v):return {k:pct(v,q) for k,q in [('p05',.05),('p50',.5),('p95',.95)]}
def main():
    a=argparse.ArgumentParser();a.add_argument('run',type=Path);args=a.parse_args();d=args.run.resolve()
    if not d.is_relative_to(BASE):raise ValueError('VEX phase II QA only')
    rows=list(csv.DictReader((d/'metrics'/'visual-poses.csv').open(encoding='utf-8-sig')))
    epoch=json.loads((d/'capture_epoch.json').read_text())['record_start_epoch_s'];txt=(d/'Player.log').read_text('utf-8',errors='replace')
    offset=[float(utc)/1000-epoch-float(real) for utc,real in re.findall(r'PHASEII_FILM id=\d+ (?:BEGIN|END) utc=(\d+) frame=\d+ game=[\d.]+ real=([\d.]+)',txt)]
    if not offset:raise ValueError('no clock alignment')
    off=statistics.median(offset);spread=max(offset)-min(offset)
    recs=defaultdict(list)
    for r in rows: recs[(r['actor'],r['segment'])].append(r)
    metrics={};queries=[]
    for (actor,seg),rr in recs.items():
        key=actor+'-'+seg
        # Ignore first .38s of steady-state gait class for distribution. Keep exact raw logs.
        moving=[r for r in rr if float(r['real_s'])-float(rr[0]['real_s'])>=.38] or rr
        v=lambda col:[float(r[col]) for r in moving]
        load=[];allk=[]
        for r in moving:
            for sd in ('L','R'):
                k=float(r['knee'+sd]);allk.append(k)
                if r[sd+'lock']=='1':load.append(k)
        hip=v('hipHeight');py=v('pelvisYaw');cy=v('chestYaw')
        metrics[key]={'frames':len(rr),'measured_window_s':round(float(rr[-1]['real_s'])-float(rr[0]['real_s']),3),'knee_all_deg':stats(allk),'knee_locked_deg':stats(load),'hip_height_m':stats(hip),'hip_vertical_p95_minus_p05_m':round(pct(hip,.95)-pct(hip,.05),4),'hip_lateral':stats(v('hipLateral')),'pelvis_yaw':stats(py),'chest_yaw':stats(cy),'counter_yaw':stats(v('counterYaw')),'trunk_pitch':stats(v('trunkPitch')),'trunk_roll':stats(v('trunkRoll')),'all_full_framed':all(r['visibleHead']=='1' and r['visibleFeet']=='1' for r in rr)}
        if seg in ('normal_straight','normal_threequarter','normal_rear','slow_profile','sprint','turn180','ascending','descending','standing_jump','idle_front'):
            # Focus on a full gait cycle or action: enough samples to see swing, not still-pose cherry picking.
            t0=float(rr[0]['real_s']);duration=float(rr[-1]['real_s'])-t0
            start=t0+min(.58,duration*.15);end=min(t0+duration,start+(1.6 if 'idle' not in seg else 2.0))
            for i in range(12):queries.append((1000*(off+start+(end-start)*i/11),key,i))
    out=d/'independent-review';out.mkdir(exist_ok=True)
    (out/'stats.json').write_text(json.dumps({'clock_offset_s':off,'clock_spread_s':spread,'segments':metrics},indent=2))
    sheets={};queries.sort();q=0
    for t,raw in frames(d):
        if q>=len(queries):break
        while q<len(queries) and t>=queries[q][0]:
            tick,key,i=queries[q];sheet=sheets.setdefault(key,Image.new('RGB',(960,702),'#171c20'))
            im=Image.open(io.BytesIO(raw));w,h=im.size
            # Only evidence thumbnails crop side whitespace; all final takes contain full client.
            im=im.crop((int(w*.34),0,int(w*.66),h));im=ImageOps.contain(im,(240,210))
            x=(i%4)*240;y=(i//4)*234;sheet.paste(im,(x+(240-im.width)//2,y))
            ImageDraw.Draw(sheet).text((x+3,y+212),f'{key} {t/1000:.2f}s',fill='white')
            q+=1
    for key,s in sheets.items():s.save(out/(key+'.jpg'),quality=92)
    for k in metrics:
        if 'normal_straight' in k:print(k,json.dumps(metrics[k]),flush=True)
    print(f'{len(metrics)} measured segments, {len(sheets)} detailed visual strips, clock spread {spread*1000:.2f}ms')
if __name__=='__main__':main()