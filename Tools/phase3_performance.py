"""Paired release-player performance. Never fill unavailable counter values with zero."""
from pathlib import Path
import argparse,csv,json,math,statistics
from phase3_evidence import QA,OLD
from qa_animation_report_cost import readrun,dist
def values(path,key,scale=1,positive=False):
 with path.open(encoding='utf-8-sig') as f:
  src=csv.DictReader(f)
  if key not in src.fieldnames:return []
  ret=[]
  for r in src:
   try:v=float(r[key])
   except (ValueError,TypeError):continue
   if math.isfinite(v) and (v>0 if positive else v>=0):ret.append(v*scale)
  return ret
def extra(d):
 p=d/'metrics/frames.csv';res=readrun(d)
 for key in ['handoff_sample_ns','ragdoll_present_ns','foot_solver_ns','late_anatomy_ns','main_thread_ns','render_thread_ns','cpu_main_ms','cpu_render_ms','handoff_sample_alloc_bytes','ragdoll_present_alloc_bytes','foot_solver_alloc_bytes','late_anatomy_alloc_bytes']:
  # -1 is unavailable. Positive latency samples only; report presence and rendered frames per counter.
  x=values(p,key,1e-6 if key.endswith('_ns') else 1,positive=not key.endswith('_bytes'));res[key.replace('_ns','_ms')]=dist(x)
 skin=d/'metrics/skinning-node.csv';res['engine_skinning_node_inclusive_main_thread_ms']={}
 if skin.is_file():
  h=next(csv.reader(skin.open()));k=next((k for k in h if k.endswith('_ms')),None)
  if k:res['engine_skinning_node_inclusive_main_thread_ms']=dist(values(skin,k,positive=True))
 c=d/'capture_frames.csv';ts=values(c,'actual_capture_ms');cp=json.loads((d/'capture.json').read_text())
 digest=[];rr=list(csv.DictReader(c.open()))
 for r in rr:digest.append(r['thumbnail_digest'])
 res['capture']={'target_hz':cp['requested_hz'],'actual_hz':cp['capture_hz_measured'],'resolution':[cp['width'],cp['height']],'samples':len(ts),'sample_intervals_ms':dist([b-a for a,b in zip(ts,ts[1:])]),'consecutive_duplicate_thumbnail_samples':sum(x==y for x,y in zip(digest,digest[1:])),'render_timing_source':'Unity release wall-deltas, not CFR encoding or desktop FPS; capture samples may duplicate frames when client does not present.'}
 return res
def main():
 ap=argparse.ArgumentParser();ap.add_argument('package');p=ap.parse_args();a=p.package
 # The second OLD pass follows the first NEW pass if physically possible. Prior same-machine old evidence is labelled if reused.
 oldrepeat=QA/'C04-CostB';actual=oldrepeat.is_dir()
 if not actual:oldrepeat=OLD/'C04-CostConfirm'
 runs=[QA/'C04-CostA',QA/(a+'-CostA'),oldrepeat,QA/(a+'-CostB'),QA/'C04-Capture720',QA/(a+'-Matched')]
 records=[extra(d) for d in runs];one=records[0]
 if any(r['heroes']!=one['heroes'] or r['stages']!=one['stages'] or r['configuration']!=one['configuration'] for r in records):raise ValueError('incompatible route/config: no comparison')
 notes=['Two uncaptured pairs and a separate captured pair at 1280x720, same quality/route/device, D3D11.','Physical hardware, background load and screen recording change the distribution. Frame-time percentiles are not guaranteed displayed FPS.','If FTM=False actual Unity GPU/CPU frame timings are unavailable; external process CPU/3D-engine busy time is not GPU latency.','Foot/ground/handoff/late are nested/scoped operations; never sum as independent full-frame cost. Unavailable or unused native markers have zero samples, not zero duration.','No graphics option reduced; the optional 1920x1080 capture-only pilot on C04 was used to choose a reliable observation resolution.']
 if not actual:notes.append('Control repeat B is the published Phase II session on the same PC and route; not contemporary.')
 dest=QA/(a+'-Performance');dest.mkdir(exist_ok=True)
 (dest/'Performance.json').write_text(json.dumps({'runs':records,'notes':notes},indent=2))
 lines=['# Phase III: измерения времени кадра','','Один и тот же ПК и маршрут. '+one['configuration'],'','| Замер | Кадров игры | Wall P50/P95/P99 мс | Ground pose P50/P95 мс | IK P50 мс | Физика fixed P95 мс | Частота записи |','|---|---:|---|---|---|---|---|']
 def fmt(v):return 'н/д' if v is None else f'{v:.3f}'
 for r in records:
  wall=r['dt_ms'];pose=r['pose_cost_ms'];fx=r['native_physics_fixed_step_inclusive_ms'];lines.append(f"| {r['run']} | {r['telemetry_frames']} | "+' / '.join(fmt(wall.get(k)) for k in ('p50','p95','p99'))+' | '+' / '.join(fmt(pose.get(k)) for k in ('p50','p95'))+' | '+fmt(r['foot_solver_ms'].get('p50'))+' | '+fmt(fx.get('p95'))+' | '+fmt(r['capture']['actual_hz'])+' |')
 lines+=['','Без записи и при записи измерены отдельно. Документация счётчиков, фактическое рабочее окно, разброс повторов, значения GC и ограничения: Performance.json.','Недоступный GPU-тайминг не подменялся временем CPU, частотой видео или загрузкой GPU. Визуальный уровень не оценивался по среднему FPS.']
 (dest/'PerformanceReport.md').write_text('\n'.join(lines)+'\n',encoding='utf-8');print('\n'.join(lines).encode('ascii','backslashreplace').decode(),flush=True)
if __name__=='__main__':main()
