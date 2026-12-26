"""Compare uncaptured, same-route release players on the same PC. No imputed unavailable Unity timings. Do not equate GPU engine busy time, CPU process time, and frame latency."""
import argparse,csv,json,math,re,statistics
from pathlib import Path
from qa_animation_films import BASE
def percentile(a,q):
 a=sorted(x for x in a if math.isfinite(x))
 if not a:return None
 n=(len(a)-1)*q;i=int(n);return round(a[i]+(a[min(i+1,len(a)-1)]-a[i])*(n-i),5)
def dist(a):return {'n':len(a),'p50':percentile(a,.5),'p95':percentile(a,.95),'p99':percentile(a,.99)}
def readcsv(p):return list(csv.DictReader(p.open(encoding='utf-8-sig')))
def readrun(d):
 o=json.loads((d/'owner.json').read_text());rr=readcsv(d/'metrics'/'frames.csv');times=list(map(lambda r:float(r['time_s']),rr))
 def vs(key,scale=1,positive=False):return [float(r[key])*scale for r in rr if r[key] and math.isfinite(float(r[key])) and (float(r[key])>0 if positive else float(r[key])>=0)]
 outs=readcsv(d/'owned-process-cost.csv')
 # Scope the hardware-counter window to steady gameplay. OS process creation vs Unity's clock
 # origin can differ during boot; omitting 3s at both edges avoids classifying the loader as play.
 lo=times[0]+3;hi=times[-1]-3;records=[]
 for r in outs:
  t=float(r['unix_s'])-o['timestamp_epoch'];dt=float(r['interval_s'])
  if t-dt>=lo and t<=hi and dt>0 and r['busiest_3d_engine_percent'] and r['cpu_core_percent']:records.append((t-dt,t,r))
 engine=sum((y-x)*float(r['busiest_3d_engine_percent'])/100 for x,y,r in records);cpu=sum((y-x)*float(r['cpu_core_percent'])/100 for x,y,r in records)
 denom=sum(y-x for x,y,r in records)
 # Count actual Unity frame-counter increments between neighbouring window endpoints, incl.
 # frames outside telemetry labels. Uncertain <one-frame tails per interval; explicitly estimate.
 def frame_at(t):
  import bisect
  i=max(0,min(len(times)-2,bisect.bisect_right(times,t)-1));dt=times[i+1]-times[i]
  return int(rr[i]['frame']) if dt<=0 else int(rr[i]['frame'])+(int(rr[i+1]['frame'])-int(rr[i]['frame']))*(t-times[i])/dt
 nframe=sum(frame_at(y)-frame_at(x) for x,y,r in records)
 def mean_cost(s):return round(1000*s/nframe,4) if nframe else None
 cfg=re.search(r'ABQ ANIMATION (.+?perfOnly=True)',(d/'Player.log').read_text('utf-8',errors='replace'))
 gpu=vs('gpu_frame_ms',positive=True);ct=vs('cpu_frame_ms',positive=True);fx=vs('physics_ns',1e-6,positive=True);gc=vs('gc_bytes')
 p=d/'metrics'/'physics-step.csv';pvals=[float(x['fixed_3d_node_inclusive_ms']) for x in readcsv(p)] if p.is_file() else []
 return {'run':d.name,'package':o['source'],'managed_sha256':o['managed_sha256_at_launch'],'configuration':cfg.group(1) if cfg else None,'telemetry_frames':len(rr),'route_span_s':round(times[-1]-times[0],3),'dt_ms':dist(vs('wall_dt_s',1000,True)),'motor_cost_ms':dist(vs('motor_thread_ns',1e-6,True)),'pose_cost_ms':dist(vs('ground_pose_thread_ns',1e-6,True)),'pose_alloc_bytes':dist(vs('ground_pose_thread_alloc_bytes')),'motor_alloc_bytes':dist(vs('motor_thread_alloc_bytes')),'gc_all_frame_bytes':dist(gc),'engine_physics_profiler_marker_ms':dist(fx),'native_physics_fixed_step_inclusive_ms':dist(pvals),'cpu_frame_latency_unity_ms':dist(ct),'gpu_frame_latency_unity_ms':dist(gpu),'process_hardware':{'valid_intervals':len(records),'steady_window_s':round(denom,4),'estimated_rendered_frames_in_intervals':round(nframe,2),'cpu_core_seconds':round(cpu,4),'gpu_busiest_3d_engine_busy_seconds':round(engine,4),'cpu_core_ms_per_rendered_frame_est':mean_cost(cpu),'gpu_3d_occupied_ms_per_rendered_frame_est':mean_cost(engine),'mean_gpu_3d_util_percent':round(100*engine/denom,2) if denom else None,'mean_cpu_percent_one_core':round(100*cpu/denom,2) if denom else None},'heroes':sorted(set(r['hero'] for r in rr)),'stages':sorted(set(r['stage'] for r in rr))}
def main():
 a=argparse.ArgumentParser();a.add_argument('baseline',type=Path);a.add_argument('current',type=Path);a.add_argument('out',type=Path);p=a.parse_args()
 if not all(x.resolve().is_relative_to(BASE) for x in (p.baseline,p.current,p.out)):raise ValueError('VEX QA paths only')
 old=readrun(p.baseline);new=readrun(p.current)
 if old['stages']!=new['stages'] or old['heroes']!=new['heroes'] or old['configuration']!=new['configuration']:raise ValueError('unmatched route/renderer/configuration: cannot compare')
 rr={'baseline':old,'new':new,'notes':['No video or screenshots recorded during these measured regions. Same extant quality preset, renderer, actual pixel dimensions, fixed step, vsync and scripted inputs.','Process core ms can exceed wall time. GPU 3D occupied time derives from the actual process GPU utilization over sampling intervals, not a graphics-queue timestamp or a per-frame GPU latency.','0 samples: profiler counter unavailable in this player; not a 0-ms measurement. New fixed-step inclusively measures the engine PhysicsFixedUpdate PlayerLoop node including solver waits. No inference of baseline physics cost if not recorded.','One run per package on this hardware; frame-time tails depend on machine and thermal/background load; this is not a universal FPS claim.']}
 p.out.write_text(json.dumps(rr,indent=2));print(json.dumps(rr,indent=2))
if __name__=='__main__':main()
