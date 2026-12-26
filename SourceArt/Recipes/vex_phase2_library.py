"""Produce actor-specific in-place semantic trajectories from calibrated gait captures and original movement studies.
Input: CapturedGaitSeeds.json (vex_phase2_capture.py). No network or third party dependencies. Units m/deg.
Output: PhaseIIPoseBank.bytes used by PoseBank2, editable native Animator's reference via vex_phase2_blender.py.
"""
from pathlib import Path
import math,sys,struct,json,hashlib
HERE=Path(__file__).resolve().parents[2]
KINDS="Neutral Relaxed Alert Slow Walk Brisk Jog Run Sprint Backward StrafeL StrafeR DiagL DiagR StairUp StairDown StairQuickUp StairQuickDown PivotL90 PivotR90 PivotL180 PivotR180 WalkStartL WalkStartR RunStartL RunStartR SprintStartL SprintStartR WalkStopL WalkStopR RunStopL RunStopR SprintStopL SprintStopR StandJump RunJump LandSoft LandHard Vault Mantle Sit Rise Door Phone CarIn CarOut Recover".split()
CHANNELS="offset pelvis lumbar chest neck head armL foreL wristL armR foreR wristR footL footR".split()
N=49
def limit(x,l,h):return max(l,min(h,x))
def mix(a,b,t):return a+(b-a)*t
def curve(seq,t):
 # Shape-preserving Hermite through authored breakdowns; no overshoot at extrema.
 t=limit(t,0,1);u=t*(len(seq)-1);i=min(len(seq)-2,int(u));u-=i
 p,q=seq[i],seq[i+1];v=q-p
 def slope(a,b):return 2*a*b/(a+b) if a*b>0 else 0
 s=slope(p-seq[i-1],v) if i else v;e=slope(v,seq[i+2]-q) if i+2<len(seq) else v
 return (2*u**3-3*u*u+1)*p+(u**3-2*u*u+u)*s+(-2*u**3+3*u*u)*q+(u**3-u*u)*e
def capture(d,p):
 # p=0/1 is measured L ankle anterior maximum, left contact seed.
 p=p%1;u=p*48;i=int(u);v=u-i;a=d[i];b=d[i+1]
 return {k:[mix(x,y,v) for x,y in zip(a[k],b[k])] for k in a}
def blend(a,b,t):return {k:[mix(x,y,t) for x,y in zip(a[k],b[k])] for k in a}
def mirrored(a):
 r={}
 for k,v in a.items():
  if k.endswith(('L','R')): src=k[:-1]+('R' if k[-1]=='L' else 'L'); v=a[src]
  else:v=a[k]
  r[k]=list(v) if k.startswith('foot') else [-v[0],v[1],v[2]] if k=='offset' else [v[0],-v[1],-v[2]]
 return r
def kparams(k):
 # capture mixture, pelvis vertical gain, upper arm gain, chest pitch, elbow extra, rocker gain, swing gain
 return {
 'Slow':(0,.69,.65,-.5,-1,.76,.73),'Walk':(0,.87,.94,.2,0,.98,1),
 'Brisk':(.12,.95,1.08,1.2,2,1.04,1.08),'Jog':(.87,.75,.9,1,1,.82,.86),
 'Run':(1,.84,1,2.4,6,.87,.96),'Sprint':(1,1.01,1.24,6.4,13,.92,1.15),
 'Backward':(0,.75,.69,-3,8,.35,.64),'StrafeL':(0,.58,.4,.5,7,.38,.72),'StrafeR':(0,.58,.4,.5,7,.38,.72),
 'DiagL':(.04,.77,.71,1.,4,.78,.85),'DiagR':(.04,.77,.71,1.,4,.78,.85),
 'StairUp':(.05,.81,.82,8.,8,.54,1.27),'StairDown':(0,.75,.55,-1.,4,.40,.86),
 'StairQuickUp':(.45,.82,.98,11.,12,.53,1.32),'StairQuickDown':(.20,.75,.84,1.5,9,.44,.97)
 }.get(k,(0,.85,.85,0,0,.85,.9))
def cycle(k,p,j,src):
 w,vg,ag,ct,el,rock,lh=kparams(k)
 # Relaxed character allows shoulder to trail and hand to settle, not just increased timescale.
 # Use stride-aligned source for feet; only upper limb phase is delayed.
 g=blend(capture(src['walk'],p),capture(src['run'],p),w)
 ar=blend(capture(src['walk'],p+(-.042 if j else .018)),capture(src['run'],p+(-.026 if j else .012)),w)
 s='Stair' in k;side=-1 if k.endswith('L') else 1
 v={};v['offset']=[g['root'][0]*(1.21 if j else .83),g['root'][1]*vg,g['root'][2]*.55]
 # Local bind axes have a straight lumbar column; distribute forward inclination differently through the chain.
 # The centre planes and asymmetric raw features are retained, not a phase-locked swivel of the chest.
 for nm,profile in [('pelvis',(0.55,.91,.73)),('lumbar',(.8,.96,.78)),('chest',(.8,1.08,.83)),('neck',(.35,.38,.42)),('head',(.23,.25,.24))]:
  x,y,z=g[nm];i=('pelvis','lumbar','chest','neck','head').index(nm)
  v[nm]=[x*profile[0]+ct*(.54,.8,1,.42,.16)[i]+((1.3,1.9,2.6,.6,-.5)[i] if j else (.8,-.4,-.7,.1,.2)[i]),
         y*profile[1]*(1.1 if j else .87),z*profile[2]*(1.20 if j else .81)]
 # Deliberate transverse weight transfer only on loaded limb; source includes quiet + vigorous torsion.
 v['chest'][1]+=(g['lumbar'][1]-g['pelvis'][1])*(.23 if j else .15)
 # The shoulder girdle is not the vector along one spinal vertebra. Derive a delayed transverse
 # shoulder transfer from contralateral humeri; keep the measured thorax independent of pelvis.
 armTransfer=ar['armr'][0]-ar['arml'][0]+8.4
 gain=(.09 if k=='Slow' else .23 if k in ('Brisk','StairQuickUp') else .19 if j else .165)*(1-.83*w)
 v['chest'][1]+=armTransfer*gain;v['lumbar'][1]+=armTransfer*gain*.31;v['neck'][1]+=armTransfer*gain*.20
 v['head'][1]+=(v['chest'][1]-v['pelvis'][1])*.075
 if k=='Sprint':
  v['lumbar'][0]+=1.7;v['chest'][0]+=1.4
 if k.startswith(('Diag','Strafe')):
  fac=.54 if k.startswith('Diag') else 1
  v['pelvis'][1]+=side*9.5*fac;v['chest'][1]-=side*6.5*fac;v['chest'][2]-=side*2.6*fac
  v['offset'][0]+=side*.007*fac
 if k=='Backward':
  v['pelvis'][0]-=2.7;v['chest'][0]-=2.5
 for n,sign in [('L',-1),('R',1)]:
  l=n.lower();au=ar['arm'+l];fr=ar['fore'+l]
  if k=='Backward':au=[-au[0],au[1],au[2]];fr=[.60*fr[0]-.75*au[0],fr[1],fr[2]]
  a=au[0]*ag*(1.09 if j else .88)+(2 if j else -.5)
  f=(a+(fr[0]-ar['arm'+l][0])*(.89 if j else .68)-el)
  # Calibrated source neutral arm has a mild elbow bend, not an inverted elbow.
  # The source actor pumps the wrist markedly even when walking. Re-stage the normal pace: swing the
  # humerus from the shoulder first; retain a small delayed elbow bend, not an open hand conducting.
  quiet=(1-w)*(.67 if s else 1)
  diff=fr[0]-ar['arm'+l][0]
  a+=quiet*((.13 if j else .11)*au[0]+.055*diff)
  walkElbow=8-(21 if j else 19)*limit((9-diff)/58,0,1)
  f=mix(f,a+walkElbow-el*.31,quiet)
  f=limit(f,a-113,a+9);lag=ar['fore'+l][2]
  spread=sign*(1.2+(.7 if j else .2)+1.8*w)
  ff=limit(fr[2]*.32,-8,8)+spread
  v['arm'+n]=[a,v['chest'][1]*.65+sign*(2.3+2*w),limit(au[2]*.31,-4,4)+spread]
  v['fore'+n]=[f,v['chest'][1]*.45+sign*(1.4+3.1*w)+lag*.09,ff]
  v['wrist'+n]=[f+limit((fr[0]-a)*mix(.028,.11,w),-8,3),v['chest'][1]*.30+sign*(5+2*w)+lag*.11,ff*.76]
  if k.startswith('Strafe'):
   v['arm'+n][2]+=sign*(7+3*(sign==side));v['fore'+n][2]+=sign*7
  aheight=g['shoe'+l][1];ap=g['shoe'+l][0];pitch=g['shoe'+l][2]
  # Foot pitch offset calibrated during loaded midstance on each take, not its raw foot-bone diagonal.
  pitch=limit((pitch-16)*(.81 if not j else .90)*rock,-19,53)
  v['foot'+n]=[ap,aheight*lh,pitch]
 return v
def pose(k,p,j,src):
 if k in KINDS[3:18]:return cycle(k,p,j,src)
 if k in ('Neutral','Relaxed','Alert'):
  q=0 if k=='Neutral' else .7 if k=='Relaxed' else -.7
  h=curve([0,.1,.8,.55,-.15,-.6,-.25,0],p);l=curve([0,-.3,-.55,-.1,.7,.5,.1,0],p)
  a={n:[0.,0.,0.] for n in CHANNELS};a['offset']=[(.007 if j else .004)*h+q*.004,0,.002*l]
  a['pelvis']=[-.6,h*.82,l*.62];a['lumbar']=[(2.1 if j else .5)+h*.55,l*1.1,-.65*l]
  a['chest']=[(3.1 if j else .7)+h*.82-q*.5,l*(1.7 if j else 1.15),-l*1.3+q*.5]
  a['neck']=[.3+h*.42,l*.8,.15*l];a['head']=[-.5+h*.31,l*.45,-.22*l]
  for s,sg in [('L',-1),('R',1)]:
   a['arm'+s]=[sg*(h*.11+q*1.3),sg*.7,sg*(1.7+q*.65)];a['fore'+s]=[-3.4-(2.3 if j else 0)+sg*l*.7,sg*2.1,sg*(2.2+q*.7)];a['wrist'+s]=[a['fore'+s][0]+sg*l*.63,sg*(3.3+h*.51),sg*.95]
  return a
 if 'Start' in k or 'Stop' in k:
  start='Start' in k;run=k.startswith('Run');sp=k.startswith('Sprint');speed='Sprint' if sp else 'Run' if run else 'Walk'
  gait=cycle(speed,(.04+p*(.61 if start else .50))%1,j,src);rel=pose('Neutral',.2+.5*p,j,src)
  g=curve([0,.07,.30,.68,.94,1] if start else [1,.94,.58,.24,.06,0],p);a=blend(rel,gait,g)
  strength=1.35 if sp else 1.14 if run else .78
  gather=curve([0,.45,1,.54,.11,0],p);drive=curve([0,.22,.71,1,.64,.20],p)
  a['offset'][0]+=(-.017 if start else -.021)*gather
  a['offset'][1]-=(.022 if start else .034)*strength*gather;a['offset'][2]+=(.023 if start else -.038)*drive
  for n,mx in [('pelvis',5.4),('lumbar',8.4),('chest',10.),('neck',4.),('head',2.1)]:a[n][0]+=(1 if start else -.75)*mx*strength*drive;a[n][1]+=gather*(2 if n in ('pelvis','lumbar') else -2.4)
  a['foreR'][0]-=7*gather;a['armL'][0]+=5*gather
  return mirrored(a) if k.endswith('R') else a
 if k.startswith('Pivot'):
  deg=180 if '180' in k else 90;side=1 if 'R' in k else -1
  a=cycle('Walk',p,j,src);a=blend(pose('Neutral',p,j,src),a,.36)
  # Eyes/chest first, pelvis follows a planted pivot. Addends relative to steering root.
  for n,vals in [('head',[0,12,24,16,6,0]),('neck',[0,9,16,10,3,0]),('chest',[0,3,14,12,4,0]),('lumbar',[0,1,6,8,2,0]),('pelvis',[0,-3,-5,2,4,0])]:
   a[n][1]+=side*curve(vals,p)*(1.12 if deg==180 else .76)
  a['offset'][0]+=side*.026*curve([0,-.25,-1,.2,.6,0],p);a['offset'][1]-=.025*curve([0,.4,1,.7,.1,0],p)
  return a
 # Actor-specific original transitions for jumping, contact anticipations and balance recovery.
 # These curves are phase-defined absolute modifications to rest, not loops played at different speeds.
 typ={
 'StandJump':([0,24,9,-3,14,0],[0,-.064,.018,.024,-.062,0],[0,20,-28,-14,18,0]),
 'RunJump':([2,10,18,11,15,2],[0,-.025,.016,.034,-.044,0],[0,20,-41,-21,17,0]),
 'LandSoft':([1,7,10,5,1,0],[0,-.026,-.036,-.018,0,0],[0,6,14,5,0,0]),
 'LandHard':([2,14,25,22,10,0],[0,-.046,-.091,-.073,-.031,0],[0,8,33,42,19,0]),
 'Vault':([0,12,38,30,11,0],[0,-.041,-.052,.014,-.025,0],[0,-12,-29,-32,7,0]),
 'Mantle':([0,18,46,57,27,0],[0,-.065,-.076,.016,-.025,0],[0,-22,-48,-36,12,0]),
 'Sit':([0,14,33,29,8,2],[0,-.025,-.105,-.18,-.21,-.20],[0,-15,-33,-19,-4,0]),
 'Rise':([4,18,36,22,7,0],[-.20,-.20,-.16,-.08,-.018,0],[0,-9,-31,-13,5,0]),
 'Door':([0,3,8,7,2,0],[0,-.005,-.014,-.015,-.004,0],[0,-5,-22,-15,2,0]),
 'Phone':([0,1,2,.8,1,0],[0,0,-.001,0,0,0],[0,-3,-13,-10,-3,0]),
 'CarIn':([0,11,33,44,21,5],[0,-.022,-.075,-.132,-.155,-.15],[0,-11,-38,-25,-11,-4]),
 'CarOut':([5,27,33,23,7,0],[-.15,-.15,-.108,-.038,-.012,0],[-4,-27,-34,-16,3,0]),
 'Recover':([0,-9,7,13,4,0],[0,-.015,-.039,-.026,-.008,0],[0,-13,-31,-18,-5,0])
 }[k]
 a=pose('Neutral',p,j,src);flex=curve(typ[0],p);sag=curve(typ[1],p);arm=curve(typ[2],p);jfac=1.10 if j else .92;a['offset'][1]+=sag
 for n,m in [('pelvis',.48),('lumbar',.79),('chest',1),('neck',.44),('head',.22)]:a[n][0]+=m*flex
 for s,sign in [('L',-1),('R',1)]:
  w=.60 if s=='L' and k in ('Door','Phone','CarIn') else 1
  a['arm'+s][0]+=w*arm*jfac;a['fore'+s][0]+=w*arm*1.55*jfac;a['wrist'+s][0]+=w*arm*1.42*jfac
  if k.startswith('Land') or k=='Recover':a['arm'+s][2]+=sign*abs(arm)*.59
 return a
def make():
 src={k:d['samples'] for k,d in json.loads((HERE/'SourceArt/CharacterAnimationPhaseII/CapturedGaitSeeds.json').read_text()).items() if k in ('walk','run')}
 out=HERE/'Albuquerque/Assets/Resources/VEXMotionPhaseII.bytes';out.parent.mkdir(exist_ok=True,parents=True)
 with out.open('wb') as f:
  f.write(struct.pack('<5i',0x32584556,2,2,len(KINDS),N))
  for j in (False,True):
   for k in KINDS:
    for i in range(N):
     row=pose(k,i/(N-1),j,src);f.write(struct.pack('<%df'%(3*len(CHANNELS)),*(v for n in CHANNELS for v in row[n])))
 print('Asset',len(KINDS)*2,'clips',N,'samples each',out.stat().st_size,'bytes',hashlib.sha256(out.read_bytes()).hexdigest())
if __name__=='__main__':make()
