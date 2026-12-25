"""Phase III bank/clock audit, including actual export from a reopened Blender file.
Writes per-study evidence. This does not substitute for viewing final in-engine movement.
Usage: python Tools/check_phase3_motion.py --native ... --report motion-audit.json
"""
import sys,math,json,struct,argparse,hashlib
from pathlib import Path
from statistics import median,mean
P=Path(__file__).resolve().parents[1];sys.path.insert(0,str(P/'SourceArt/Recipes'));sys.path.insert(0,str(P/'Tools'))
from vex_phase2_library import KINDS,CHANNELS,N
from check_phase2_motion import angle
def summary(q):a=sorted(q);return {'max':round(max(a),8),'median':round(median(a),8),'p95':round(a[round((len(a)-1)*.95)],8)}
def semdur(k,j):
 if k in KINDS[:3]:return 'variable idle clock; ~8.5s Jesse / ~10.8s Walter plus deterministic drift'
 if k in KINDS[3:9]:
  vals={'Slow':.9,'Walk':1.39,'Brisk':2.08 if j else 1.98,'Jog':3.05 if j else 2.86,'Run':4.56 if j else 4.22,'Sprint':6.24 if j else 5.76};v=vals[k]
  sm=lambda x:(lambda x:x*x*(3-2*x))(max(0,min(1,x)))
  step=(.42+.215*sm((v-.40)/.99)+.10*sm((v-1.42)/.71)+.21*sm((v-1.95)/1.28)+.21*sm((v-3.1)/1.42)+.21*sm((v-4.55)/1.45))*(.972 if j else 1.)
  return {'nominal_mps':v,'nominal_step_m':round(step,4),'nominal_cycle_s':round(2*step/v,4),'basis':'root distance; not a fixed-time clip'}
 if 'Stair' in k:return 'actual tread depth, signed root travel, chosen cadence; no universal duration'
 if 'Start' in k:return .43 if k.startswith('Walk') else .55
 if 'Stop' in k:return .38 if k.startswith('Walk') else .54 if k.startswith('Run') else .66
 if k.startswith('Land'):return 'impact envelope: 0.31s or 0.43s; actual impact severity selects time'
 if k in ('Vault','Mantle'):return 'inactive; historical source retained, no gameplay or testing'
 return 'driven by actor/context phase (not equal to sampling fps)'
def main():
 ap=argparse.ArgumentParser();ap.add_argument('--native',type=Path);ap.add_argument('--report',type=Path);args=ap.parse_args()
 res=P/'Albuquerque/Assets/Resources';old=(res/'VEXMotionPhaseII.bytes').read_bytes();delta=(res/'VEXMotionPhaseIII.bytes').read_bytes()
 full=bytearray(old);head,ver,count=struct.unpack_from('<3I',delta);assert (head,ver)==(0x33445856,1)
 sz=N*42*4;at=12;changed=set()
 for _ in range(count):
  slot=struct.unpack_from('<I',delta,at)[0];assert slot not in changed and slot<2*len(KINDS) and KINDS[slot%len(KINDS)] not in ('Vault','Mantle')
  changed.add(slot);dst=20+slot*sz;full[dst:dst+sz]=delta[at+4:at+4+sz];at+=4+sz
 assert len(delta)==at;native=args.native.read_bytes() if args.native else None
 if native:assert len(native)==len(full)
 studies=[];qerr=[];perr=[];ferr=[];oldJump=[];oldKink=[];maxGap=0
 for slot in range(94):
  j,k=divmod(slot,len(KINDS));name=KINDS[k];hd=20+slot*sz;row={'actor':'Jesse' if j else 'Walter','study':name,'phase_samples':N,'runtime_timebase':semdur(name,j),'refined':slot in changed}
  if name in ('Vault','Mantle'):
   row['status']='inactive retained, not exercised';studies.append(row);continue
  rr=list(struct.iter_unpack('<42f',full[hd:hd+sz]));oldrr=list(struct.iter_unpack('<42f',old[hd:hd+sz]));assert all(math.isfinite(x) for r in rr for x in r)
  largest=0;worst=0;drifts=[];lin=[]
  for i in range(1,len(rr)):
   for c in range(1,12):
    ic=c*3;x=rr[i][ic:ic+3];y=rr[i-1][ic:ic+3];dist=angle(x,y);largest=max(largest,dist)
    assert max(abs(u-v) for u,v in zip(x,y))<90,(name,c,i,'branch crossing')
    if i+1<N:
     # An old polyline has one velocity jump at each knot. Phase III's evaluated monotone-Hermite
     # left/right derivatives are the SAME tangent, not an assertion that acceleration is C2.
     a=oldrr[i-1][ic:ic+3];b=oldrr[i][ic:ic+3];d=oldrr[i+1][ic:ic+3];lin.append(math.dist([z-y for z,y in zip(d,b)],[y-x for x,y in zip(a,b)]))
  maxGap=max(maxGap,largest);row['max_joint_degrees_per_sample']=round(largest,6);row['prior_piecewise_knot_velocity_step_deg_per_sample']=summary(lin)
  if k<18:
   gap=max(abs(x-y) for x,y in zip(rr[0],rr[-1]));assert gap<.001,(name,gap);row['cycle_seam_abs_max']=gap
   row['pelvis_vertical_mm']=round((max(r[1] for r in rr)-min(r[1] for r in rr))*1000,3)
   row['pelvis_yaw_range_deg']=[round(min(r[4] for r in rr),3),round(max(r[4] for r in rr),3)]
   row['chest_yaw_range_deg']=[round(min(r[10] for r in rr),3),round(max(r[10] for r in rr),3)]
   row['left_ankle_rise_peak_m']=round(max(r[37] for r in rr),4)
  if native and slot in changed:
   rr2=list(struct.iter_unpack('<42f',native[hd:hd+sz]))
   for a,b in zip(rr,rr2):
    perr.append(math.dist(a[:3],b[:3]));ferr.append(max(abs(x-y) for x,y in zip(a[36:],b[36:])))
    qerr.extend(angle(a[ii:ii+3],b[ii:ii+3]) for ii in range(3,36,3))
  studies.append(row)
 report={'bank_sha256':hashlib.sha256(full).hexdigest(),'delta_sha256':hashlib.sha256(delta).hexdigest(),'native_samples_checked':len(perr),'native_segment_angle_deg':summary(qerr) if qerr else None,'native_hip_position_m':summary(perr) if perr else None,'native_shoe_channels':summary(ferr) if ferr else None,'max_authored_segment_angle_between_sample_knots_deg':maxGap,'total_original_studies':94,'active_studies_reviewed':90,'changed_studies':count,'parkour':'four dormant historical studies excluded; no gameplay or tests','studies':studies}
 if args.report:args.report.write_text(json.dumps(report,indent=2),encoding='utf-8')
 print({k:v for k,v in report.items() if k!='studies'})
 if native:assert max(perr)<.0001 and max(ferr)<.00001 and max(qerr)<.1
if __name__=='__main__':main()
