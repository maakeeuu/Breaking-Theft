"""Analyze post-pose runtime observations, never a simulation or a substitute for playing.
python Tools/analyze_animation_lab.py <frames.csv> [--out metrics.json]
CPU/GPU counters absent in non-development builds stay null. Results are not
a human quality score and do not claim parity with reference games.
"""
import argparse, csv, itertools, json, math, statistics
from pathlib import Path
def num(s):
    try:return float(s)
    except (ValueError,TypeError):return float('nan')
def vals(v):return [n for n in v if math.isfinite(n)]
def stats(v):
    a=sorted(vals(v))
    if not a:return None
    def pct(p):return a[max(0,math.ceil(p*len(a))-1)]
    return dict(n=len(a),p50=round(statistics.median(a),5),p95=round(pct(.95),5),p99=round(pct(.99),5),max=round(a[-1],5),min=round(a[0],5))
def v2(r,k):return num(r[k+'_x']),num(r[k+'_z'])
def speed(r):return math.hypot(*v2(r,'motor_v'))
def f(r,k):return num(r[k])
def placements(a,side,rise):
    # The automatic scene's toe coordinate system: flat at world Y=26, first nosing
    # at world Z=-100. Top faces of EIGHT separate physical boxes, not an IK index.
    # A mere toe passing near the step is insufficient; SAME actual shoe vertex must
    # stay near the top and below 0.40 m/s for at least 45 ms. No phase/solver label.
    last=None; began=None;prev=None;events=[];last_emitted=None
    for r in a:
        candidates=[]
        if prev is not None and f(r,'air')==0:
            dt=f(r,'time_s')-f(prev,'time_s')
            if .0001<dt<.18:
                for j in 'hmt':
                    k=side+j;g=f(r,k+'_gap');g0=f(prev,k+'_gap');y=f(r,k+'_y')-g
                    t=round((y-26)/rise) if math.isfinite(y) else 0
                    if not (1<=t<=8 and abs((26+t*rise)-y)<.018 and abs(g)<=.024 and abs(g0)<=.030):continue
                    vel=math.dist(v2(r,k),v2(prev,k))/dt
                    if vel>.40:continue
                    z=f(r,k+'_z')+100
                    if not(-.025<=z<=8*.37+.17):continue
                    candidates.append((abs(g)+vel*.02,t))
        tread=min(candidates)[1] if candidates else None
        if tread!=last:last=tread;began=f(r,'time_s')
        if tread is not None and f(r,'time_s')-began>=.045 and last_emitted!=tread:
            events.append((round(began,4),side,tread));last_emitted=tread
        prev=r
    return events
def geo_contact(a,s):
    # Do NOT trust planted/released labels for this veto. A ground-level material
    # point may never pop across the floor in one render frame just because the
    # solver silently switched stance. Identify unlabelled large co-planar hops.
    arrivals=[];peak=0;bad=[]
    for p,r in zip(a,a[1:]):
        if int(r['ground'])!=1 or int(r['air']) or int(p['air']):continue
        candidates=[]
        for j in 'hmt':
            pg=f(p,s+j+'_gap');g=f(r,s+j+'_gap')
            if not(math.isfinite(g) and math.isfinite(pg)) or max(abs(pg),abs(g))>.021:continue
            travel=math.dist(v2(p,s+j),v2(r,s+j))
            candidates.append((max(abs(pg),abs(g)),travel,j))
        if not candidates:continue
        _,travel,j=min(candidates);cm=100*travel;peak=max(peak,cm);arrivals.append(cm)
        if cm>6:bad.append({'frame':int(r['frame']),'witness':j,'step_cm':round(cm,3),'marked_stance':r['left_stance' if s=='l' else 'right_stance']=='1'})
    return {'coplanar_adjacent_frame_cm':stats(arrivals),'pops_over_6cm':len(bad),'largest_events':sorted(bad,key=lambda r:-r['step_cm'])[:6]}
def short_relocks(a,s):
    # Detect a stance that reappears one/two samples later on another level,
    # even if all independent tread levels were visited. Use actual sole geometry,
    # not IK target distance; 8.5cm is a substantial fraction of a riser.
    events=[]
    for i in range(1,len(a)-2):
        p=a[i-1];x=a[i]
        if p.get(s+'_locked')!='1' or x.get(s+'_locked')!='0':continue
        pos=lambda v:tuple(f(v,s+'m_'+j) for j in 'xyz')
        for k in (i+1,i+2):
            z=a[k]
            if z.get(s+'_locked')!='1':continue
            duration=f(z,'time_s')-f(p,'time_s')
            m=math.dist(pos(p),pos(z));dy=f(z,s+'m_y')-f(p,s+'m_y')
            if .0001<duration<=.105 and m>.095 and abs(dy)>.085:
                events.append(dict(side=s,frame=int(p['frame']),relock_ms=round(duration*1000,3),
                     travel_cm=round(m*100,3),vertical_cm=round(dy*100,3),first_frame_travel_cm=round(math.dist(pos(p),pos(x))*100,3)))
            break
    return events
def tabulate(rows):
    groups=itertools.groupby(rows,lambda r:(r['hero'],r['stage']))
    report={}
    for (hero,stage),items in groups:
        a=list(items);r0=a[0];b=a[max(0,len(a)*2//3):];d={'frames':len(a),
        'wall_duration_s':round(f(a[-1],'time_s')-f(r0,'command_s'),5),
        'motor_step_mps_last_third':stats(speed(r) for r in b),'render_interval_ms':stats(f(r,'wall_dt_s')*1000 for r in a),
        'peak_vertical_hip_velocity_mps':stats(abs(f(r,'hips_y')-f(prev,'hips_y'))/max(1e-6,f(r,'time_s')-f(prev,'time_s')) for prev,r in zip(a,a[1:])),
        'landed_frames':sum(r['ground']=='1' for r in a),'airborne_frames':sum(r['air']=='1' for r in a)}
        # Command timestamp to first measured nonzero motor velocity, not display hardware latency.
        if stage in ('start_walk','restart','jump_approach'):
            d['first_measured_root_response_ms']=next((round((f(r,'time_s')-f(r,'command_s'))*1000,3) for r in a if speed(r)>.035),None)
        target=max((math.hypot(*v2(r,'target_v')) for r in a),default=0)
        if target>.05:
            d['command_to_90pc_target_ms']=next((round((f(r,'time_s')-f(r,'command_s'))*1000,3) for r in a if speed(r)>=.9*target),None)
        if stage in ('walk_stop','sprint_brake','recover','settle'):
            d['time_to_rest_ms']=next((round((f(r,'time_s')-f(r,'command_s'))*1000,3) for r in a if speed(r)<.06),None)
        if len(a)>1:
            lo,hi=a[0],a[-1];delta=f(hi,'time_s')-f(lo,'time_s')
            if delta>0:d['actual_world_travel_mps']=round(sum(math.dist(v2(r,'root'),v2(s,'root')) for r,s in zip(a,a[1:]))/delta,4)
        counts=[int(r['gc_bytes']) for r in a if int(r['gc_bytes'])>=0]
        d['managed_frame_alloc_bytes_whole_player']=stats(counts)
        d['physics_sample_ms']=stats(f(r,'physics_ns')/1e6 for r in a if f(r,'physics_ns')>=0)
        d['pose_sample_ms']=stats(f(r,'pose_ns')/1e6 for r in a if f(r,'pose_ns')>=0)
        for key in ('motor_thread_ns','ground_pose_thread_ns','motor_thread_alloc_bytes','ground_pose_thread_alloc_bytes'):
            if key in r0:
                data=[f(r,key) for r in a if f(r,key)>=0];d[key]=stats(data)
                if key.endswith('bytes'):d[key+'_nonzero_frames']=sum(x>0 for x in data)
        unique={r['timing_stamp']:r for r in a if r['timing_stamp'] not in ('0','')}
        d['cpu_frame_ms']=stats(f(r,'cpu_frame_ms') for r in unique.values())
        d['gpu_frame_ms']=stats(f(r,'gpu_frame_ms') for r in unique.values())
        for s,foot in [('l','left_stance'),('r','right_stance')]:
            gaps=[];exc=[];intended=measured=contact=0;singletons=0
            for active,part in itertools.groupby(a,lambda r:r[foot]=='1' and r['ground']=='1' and r['air']=='0'):
                ph=list(part)
                if not active:continue
                intended+=len(ph);drift=[0,0];peak=0;observed=0
                for r in ph:
                    g=vals(f(r,s+j+'_gap') for j in 'hmt')
                    if g:
                        measured+=1;gaps.append(min(g)*100);contact+=abs(min(g))<=.03
                for prev,r in zip(ph,ph[1:]):
                    # At both instants use the same material point. Pick the marker nearest
                    # the support plane across the pair; do not compare heel to toe across rollover.
                    picks=[(max(abs(f(prev,s+j+'_gap')),abs(f(r,s+j+'_gap'))),j) for j in 'hmt']
                    picks=[p for p in picks if math.isfinite(p[0])]
                    if not picks:continue
                    dist,j=min(picks)
                    if dist>.03:continue # separately expose low coverage and positive vertical errors
                    pp=v2(prev,s+j);qq=v2(r,s+j)
                    drift[0]+=qq[0]-pp[0];drift[1]+=qq[1]-pp[1];peak=max(peak,math.hypot(*drift));observed+=1
                if observed>=2:exc.append(100*peak)
                elif observed==1:singletons+=1
            d[s+'_sole']={'intended_stance_samples':intended,'ray_supported_samples':measured,'within_3cm_samples':contact,
                         'support_coverage':round(contact/intended,4) if intended else None,
                         'signed_min_marker_gap_cm':stats(gaps),'absolute_gap_cm':stats(map(abs,gaps)),
                         'peak_tangent_excursion_per_stance_cm':stats(exc),'short_excluded_stances':singletons}
            d[s+'_unlabelled_contact']=geo_contact(a,s)
        if stage in ('stair_up','stair_down','stair_run_up','stair_run_down'):
            d['short_stair_relocks']=short_relocks(a,'l')+short_relocks(a,'r')
            rise=.145 if hero=='Walter' else .19
            events=sorted(placements(a,'l',rise)+placements(a,'r',rise))
            advancing=[]
            for e in events:
                if not advancing or e[2]!=advancing[-1][2]:advancing.append(e)
            direction=-1 if stage.endswith('down') else 1
            gaps=[direction*(b[2]-aa[2]) for aa,b in zip(advancing,advancing[1:])]
            reached=sorted({n for _,_,n in events})
            maxstep=2 if '_run_' in stage else 1
            missed=sorted(set(range(1,9))-set(reached))
            d['tread_sequence']={'events':events,'ordered_advances':advancing,'reached_1_to_8':reached,'missing':missed,
               'disallowed_jumps':sum(g>maxstep or g<0 for g in gaps),'same_foot_advances':sum(x[1]==y[1] for x,y in zip(advancing,advancing[1:])),
               'measured_walk_all_treads':len(reached)==8 and all(g==1 for g in gaps) if maxstep==1 else None}
        report.setdefault(hero,{})[stage]=d
    return {'version':1,'method':'Observed Unity player; terrain ray vs three rendered shoe witnesses (rigid shoe approximation). Missing profiler channels are null. No hardware-input latency claim.', 'stages':report}
def run():
    p=argparse.ArgumentParser();p.add_argument('csv',type=Path);p.add_argument('--out',type=Path);a=p.parse_args()
    with a.csv.open(encoding='utf-8-sig',newline='') as h:
        result=tabulate(csv.DictReader(h))
    raw=json.dumps(result,indent=2,ensure_ascii=False,allow_nan=False)
    if a.out:
        with a.out.open('x',encoding='utf-8') as f:f.write(raw+'\n')
    else:print(raw)
if __name__=='__main__':run()
