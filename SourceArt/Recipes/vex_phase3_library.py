"""Phase III: curated measured seeds (see MotionSources.md) and original hand-keyed adjustments.
Run with standard Python. Outputs an embedded game-only delta bank plus the QA full edit bank.
The Phase II binary is retained. The four dormant parkour studies are never opened or changed here.
"""
import json,struct,math,sys,hashlib
from pathlib import Path
from statistics import mean
from vex_phase2_library import KINDS,CHANNELS,N,pose,curve,capture,blend,limit,mix
P=Path(__file__).resolve().parents[2];D=P/'SourceArt/CharacterAnimationPhaseIII/Motion'
def ramp(p):p=limit(p,0,1);return p*p*(3-2*p)
def pulse(seq,p):return curve(seq,limit(p,0,1))
def averages(rows):return {k:[mean(r[k][i] for r in rows[:-1]) for i in range(3)] for k in rows[0]}
def adapt(base,don,w):
 # Landmark inclination is not identical to the ASF segment rest angle. Keep the calibrated bind
 # mean for rotations and borrow the measured *change*, not the donor's raw thorax bind offset.
 bm,dm=averages(base),averages(don);ans=[]
 for b,d in zip(base,don):
  row={}
  for k in b:
   v=[]
   for n in range(3):
    old=b[k][n];new=d[k][n];gain=w
    if k not in ('root','shoel','shoer'):
     new+=bm[k][n]-dm[k][n]
     if k in ('chest','lumbar','pelvis') and n==1:gain*=.88
    elif k=='root' and n==1:new=limit(new,-.11,0)
    if k in ('shoel','shoer') and n==1:new=min(new,.37)
    v.append(mix(old,new,gain))
   row[k]=v
  ans.append(row)
 return ans
def bake(done,delta=None):
 base=json.loads((P/'SourceArt/CharacterAnimationPhaseII/CapturedGaitSeeds.json').read_text())
 aux=json.loads((D/'MeasuredSeeds.json').read_text())['samples'];br={k:base[k]['samples'] for k in ('walk','run')}
 orig=(P/'Albuquerque/Assets/Resources/VEXMotionPhaseII.bytes').read_bytes();full=bytearray(orig)
 blocks=[];spans=[]
 for j in (0,1):
  # Separate slow, measured brisk and jog/running drives, not a faster playback of one clone.
  w35=adapt(br['walk'],aux['35_01-walk'],.69 if not j else .49)
  w02=adapt(br['walk'],aux['02_02'],.56 if j else .44)
  r35=adapt(br['run'],aux['35_17-run-jog'],.73 if j else .82)
  r09=adapt(br['run'],aux['09_01-run'],.71 if j else .58)
  for ik,k in enumerate(KINDS):
   if k in ('Vault','Mantle'):continue
   if k not in KINDS[:38] and k!='Recover':continue
   s={'walk':w02 if k=='Brisk' or ('Run' in k and j) else w35,'run':r09 if k.startswith('Sprint') else r35}
   if k.startswith('Stair'):s={'walk':br['walk'],'run':br['run']} # Keep the verified tread paths. Torso only below.
   rows=[pose(k,i/48,bool(j),s) for i in range(49)]
   if k in KINDS[3:18]:
    for i,a in enumerate(rows):
     p=i/48;stride='Stair' not in k
     # Animators' contact / load / passing / push-off accents. Less rocking at heel contact;
     # allow the trailing arm to continue after the elbow reverses. All added arcs close at both ends.
     for limb,shift,sgn in [('L',0,-1),('R',.5,1)]:
      q=(p+shift)%1;lag=pulse([0,.30,.42,.09,-.31,-.42,-.07,0],q)
      a['wrist'+limb][2]+=sgn*lag*(2.9 if j else 1.75)
      a['fore'+limb][1]+=sgn*pulse([0,-.15,-.6,-.21,.28,.53,.18,0],q)*(2.5 if j else 1.6)
      late=pulse([0,-.06,-.2,-.12,.06,.36,.15,0],q)
      if k in ('Walk','Slow','Brisk'):
       a['arm'+limb][0]-=late*(3.4 if j else 2.4);a['wrist'+limb][0]+=lag*(1.9 if j else .9)
      elif k in ('Jog','Run','Sprint'):
       # Film 05/06 recovery appeared too bunched. Use the actual 35/09 ankle recovery
       # arc plus a limited reduction ONLY in midswing, not a lowered planted foot.
       f=a['foot'+limb];f[1]*=1-.12*ramp((q-.50)/.13)*ramp((1-q)/.10)
       a['arm'+limb][2]+=sgn*(.6+1.6*late);a['fore'+limb][0]+=3.3*late
     loading=pulse([0,-.7,-1,-.38,0,.7,1,.38,0],p)
     transfer=pulse([0,.4,.65,.14,-.12,-.55,-.58,-.16,0],p)
     a['lumbar'][2]-=loading*(.62 if j else .43);a['chest'][2]-=loading*(.93 if j else .66)
     a['neck'][2]+=transfer*(.60 if j else .42);a['head'][2]+=transfer*.29
     if k in ('Jog','Run','Sprint'):a['offset'][1]*=.90
    if k=='Sprint':
     # A short filter of *upper-limb* arcs only. Keep the attack on a contact;
     # low-pass the elbows and palms just enough to avoid the graph's pointed extrema.
     for limb in ('L','R'):
      for ch,gain in [('arm',.97),('fore',.92),('wrist',.91)]:
       n=ch+limb;tr=[r[n][0] for r in rows[:48]];basepitch=mean(tr)
       for i,r in enumerate(rows):
        ip=i%48;smooth=sum(w*tr[(ip+d)%48] for d,w in [(-2,.07),(-1,.22),(0,.42),(1,.22),(2,.07)])
        r[n][0]=basepitch+gain*(smooth-basepitch)
   elif k in ('Neutral','Relaxed','Alert'):
    for i,a in enumerate(rows):
     q=i/48;w=pulse([0,-.05,-.27,-.55,-.14,.11,.08,0],q)
     a['offset'][0]+=w*(.012 if j else .007);a['chest'][2]+=w*(1.5 if j else .8)
     a['neck'][1]+=pulse([0,-.20,-.26,.08,.28,.12,.02,0],q)*(1.7 if j else .95)
     a['armR'][2]-=w*1.1;a['wristR'][1]+=w*(2.1 if j else 1.2)
   elif 'Stop' in k:
    src=aux['stop'];mag=1 if k.startswith('Walk') else 1.22 if k.startswith('Run') else 1.34
    for i,a in enumerate(rows):
     p=i/48;e=ramp(p/.16)*ramp((1-p)/.27);ds=src[i]['speed']-src[0]['speed']
     # Observed 16_33's settling after braking: slow the sternum first, then release the arms.
     a['chest'][0]+=e*limit((src[i]['chest']-src[0]['chest'])*.45,-4,4)*mag
     a['pelvis'][0]+=e*ds*.88;a['offset'][2]+=e*ds*.005
     b=1 if k.endswith('R') else -1;a['wristL'][0]+=b*e*1.8;a['wristR'][0]-=b*e*1.6
   elif k in ('StandJump','RunJump','LandSoft','LandHard'):
    jump=aux['jump'];carry=1 if k in ('StandJump','LandHard') else .71
    for i,a in enumerate(rows):
     p=i/48
     # Motor's Air starts at takeoff, not in the countermovement. Use only takeoff->touch while
     # airborne; landing starts from touchdown. Never replay measured root ballistic Y on top of motor Y.
     start,end=(36.75,48) if k.startswith('Land') else (7.5,36.75)
     f=mix(start,end,p);ii=min(47,int(f));t=f-ii
     pitch=mix(jump[ii]['chest'],jump[ii+1]['chest'],t)
     for n,g in [('lumbar',.23),('chest',.32),('neck',.11)]:
      if k.startswith('Land'):
       e=ramp(p/.14)*ramp((1-p)/.48);a[n][0]+=limit(pitch-20,-13,28)*g*carry*e
      else:a[n][0]=mix(a[n][0],limit(pitch,-7,26)*(.76 if n=='chest' else .45 if n=='lumbar' else .23),.53)
     for limb in ('L','R'):
      z=mix(jump[ii]['arm'+limb],jump[ii+1]['arm'+limb],t);e=(ramp(p/.09)*ramp((1-p)/.35) if k.startswith('Land') else 1)
      a['arm'+limb][0]=mix(a['arm'+limb][0],limit(z*.64,-30,29),.43*e*carry)
      a['fore'+limb][0]=mix(a['fore'+limb][0],limit(z*.63-7,-39,23),.33*e*carry)
      if not k.startswith('Land'):
       # Phase II's generic jump ran a standing gather halfway through free flight.
       # Actor is already airborne here: the measured arm swing is a *single* drive/release.
       flow=limit(z*(.71 if j else .62),-34,32)
       curl=pulse([-11,-18,-15,-9,-6,-4,0],p)*(1.12 if j else .91)
       a['arm'+limb][0]=mix(a['arm'+limb][0],flow,.76)
       a['fore'+limb][0]=mix(a['fore'+limb][0],flow+curl,.81)
       a['wrist'+limb][0]=a['fore'+limb][0]+pulse([1,-.6,-2.8,-1.7,-.4,1.3,1],p)*(1.1 if j else .8)
      else:
       rel=limit(a['wrist'+limb][0]-a['fore'+limb][0],-8,8)
       a['wrist'+limb][0]=a['fore'+limb][0]+rel
   elif k.startswith('Pivot'):
    for i,a in enumerate(rows):
     p=i/48;sg=1 if 'R' in k else -1
     a['chest'][1]+=sg*pulse([0,2.1,3.8,1.1,-.7,-1.1,0],p)*(1.04 if j else .73)
     a['head'][1]+=sg*pulse([0,2.8,2.1,.1,-.6,0],p)
   elif 'Start' in k:
    for i,a in enumerate(rows):
     p=i/48;sg=1 if k.endswith('R') else -1
     pre=pulse([0,.8,1,.36,-.10,0],p)
     a['offset'][0]+=.009*sg*pre;a['pelvis'][2]+=sg*.9*pre;a['chest'][2]-=sg*.68*pre
   vals=[v for row in rows for n in CHANNELS for v in row[n]]
   assert all(math.isfinite(v) for v in vals)
   pack=struct.pack('<%df'%len(vals),*vals);start=20+(j*len(KINDS)+ik)*len(pack)
   if orig[start:start+len(pack)]==pack:continue
   full[start:start+len(pack)]=pack;blocks.append((j*len(KINDS)+ik,pack));spans.append((j,k))
 done.parent.mkdir(parents=True,exist_ok=True);done.write_bytes(full)
 out=delta or P/'Albuquerque/Assets/Resources/VEXMotionPhaseIII.bytes'
 with out.open('wb') as f:
  f.write(struct.pack('<III',0x33445856,1,len(blocks)))
  for k,b in blocks:f.write(struct.pack('<I',k));f.write(b)
 print('Measured/custom studies replaced',len(blocks),'delta bytes',out.stat().st_size,'full SHA',hashlib.sha256(full).hexdigest())
 return spans
if __name__=='__main__':bake(Path(sys.argv[1]),Path(sys.argv[2]) if len(sys.argv)>2 else None)
