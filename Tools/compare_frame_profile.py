"""Compare complete matched independent invocations of -abqTest -abqPerfProfile."""
import argparse
import json
import math
import statistics
from pathlib import Path

VIEWS=('Interior','PatioDoor','Exterior')
METRICS=('wall_ms','cpu_total_ms','cpu_main_ms','cpu_render_ms','gpu_ms','draws','setpass','triangles','gc_alloc_bytes')
ENV=('schema','frames','engine','cpu','device','graphicsVersion','backend','os','videoMB','threads','ramMB',
     'width','height','vSync','targetFps','quality','dxr','development','frameTimingStats')


def parse(text):
    env, poses, series, completed = [], {}, {}, []
    for line in text.splitlines():
        if line.startswith('ABQ PERF ENV '):
            env.append(json.loads(line.removeprefix('ABQ PERF ENV ')))
        elif line.startswith('ABQ PERF POSE '):
            p=json.loads(line.removeprefix('ABQ PERF POSE '))
            view=p['view']
            if view in poses:
                raise ValueError(f'duplicate camera: {view}')
            poses[view]=p
        elif line.startswith('ABQ PERF SERIES '):
            s=json.loads(line.removeprefix('ABQ PERF SERIES '))
            key=s['view'],s['metric']
            if key in series or type(s['n']) is not int or not 0<=s['n']<=240:
                raise ValueError(f'duplicate or invalid count: {key}')
            for field in ('mean','p50','p95'):
                if not math.isfinite(s[field]) or s[field]<0:
                    raise ValueError(f'bad value: {key} {field}')
            if s['n'] and s['p50']>s['p95']:
                raise ValueError(f'bad percentile order: {key}')
            series[key]=s
        elif line.startswith('ABQ PERF COMPLETE pass='):
            completed.append(line.rsplit('=',1)[1])
    if len(env)!=1 or completed!=['True'] or 'ABQ TEST FAIL' in text:
        raise ValueError('not one completed passing diagnostic run')
    env=env[0]
    if env['schema']!=1 or env['frames']!=240 or env['quality']!=1 or not env['run'] or not env['buildGuid']:
        raise ValueError('unknown schema, different preset or missing build/run provenance')
    if set(poses)!=set(VIEWS) or set(series)!={(v,m) for v in VIEWS for m in METRICS}:
        raise ValueError('missing or unexpected scene/counter')
    for v in VIEWS:
        w=series[v,'wall_ms']
        if w['n']!=240 or w['p50']<=0 or w['mean']<=0 or poses[v]['gc0Collections']<0:
            raise ValueError('incomplete wall sample, invalid GC or time')
        cam=poses[v]
        if not math.isfinite(cam['fov']) or not 0<cam['fov']<180:
            raise ValueError('invalid camera')
        for field in ('actor','eye','forward'):
            if not all(math.isfinite(cam[field][axis]) for axis in 'xyz'):
                raise ValueError('invalid camera pose')
    return env,poses,series


def compare(before,after):
    if len(before)!=len(after) or len(before)<3:
        raise ValueError('need >=3 distinct runs per build, equal group sizes')
    all_runs=[*before,*after]
    e0,p0,_=all_runs[0]
    if len({e['run'] for e,_,_ in all_runs})!=len(all_runs):
        raise ValueError('duplicate run ID (copied log is not a new run)')
    if any(len({e['buildGuid'] for e,_,_ in group})!=1 for group in (before,after)) or before[0][0]['buildGuid']==after[0][0]['buildGuid']:
        raise ValueError('each group must be one build and A/B must be different builds')
    for e,ps,_ in all_runs:
        if any(e[k]!=e0[k] for k in ENV):
            raise ValueError('hardware, graphics backend, resolution, settings or timing mode differ')
        for v,p in ps.items():
            ref=p0[v]
            for field,eps in (('actor',.025),('eye',.025),('forward',.005)):
                if math.dist([p[field][k] for k in 'xyz'],[ref[field][k] for k in 'xyz'])>eps:
                    raise ValueError(f'{v}: {field} camera mismatch')
            if abs(p['fov']-ref['fov'])>.025:
                raise ValueError(f'{v}: FOV mismatch')
    rows=[]
    for view in VIEWS:
        for m in METRICS:
            for stat in (('mean','p95') if m.endswith('_ms') else ('mean',)):
                if any(s[view,m]['n']<.90*e['frames'] for e,_,s in all_runs):
                    rows.append((view,m,stat,None,None))
                    continue
                rows.append((view,m,stat,*(statistics.median(s[view,m][stat] for _,_,s in g) for g in (before,after))))
        rows.append((view,'gc0_collections','count',*(statistics.median(p[view]['gc0Collections'] for _,p,_ in g) for g in (before,after))))
    return rows


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    for side in ('base','candidate'): parser.add_argument('--'+side,nargs='+',type=Path,required=True)
    args=parser.parse_args()
    try:
        base,cand=[[parse(p.read_text(encoding='utf-8-sig')) for p in paths] for paths in (args.base,args.candidate)]
        rows=compare(base,cand)
    except (OSError,ValueError,TypeError,KeyError) as exc: parser.error(str(exc))
    e=base[0][0]
    print(f"{e['device']} / {e['backend']} / {e['width']}x{e['height']} quality={e['quality']} DXR={e['dxr']} "
          f"(medians of {len(base)} independent launch summaries per build; missing counters stay unavailable)")
    for view,metric,stat,a,b in rows:
        values='unavailable/insufficient on one or both builds' if a is None else f'{a:.3f} -> {b:.3f}'+(f' ({(b/a-1)*100:+.1f}%)' if a else '')
        print(f'{view:10} {metric:20} {stat:6} {values}')
    return 0


if __name__=='__main__': raise SystemExit(main())
