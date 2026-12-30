"""Read saved Unity prefab transforms (not FBX). AABB aisle clearance is an offline health check, not a Unity capsule sweep or animation test."""
from pathlib import Path
import math,re,sys
ROOT=Path(__file__).resolve().parents[1]
s=(ROOT/'Albuquerque/Assets/Resources/Landmarks/LosPollos.prefab').read_text(encoding="utf-8-sig")
docs=re.split(r'^--- !u!(\d+) &(\d+)\r?\n',s,flags=re.M)
records={int(docs[i+1]):(int(docs[i]),docs[i+2]) for i in range(1,len(docs),3)}
def val(d,k):
 m=re.search(r'^  '+k+r': (.*)$',d,re.M)
 return m.group(1).strip() if m else None
def ref(d,k):return int(re.search(r'-?\d+',val(d,k))[0])
def v(d,k):return [float(i) for i in re.findall(r'[\w]+: ([\d.eE+-]+)',val(d,k))]
def qmul(q,v):
 x,y,z,w=q
 a,b,c=v
 tx,ty,tz=2*(y*c-z*b),2*(z*a-x*c),2*(x*b-y*a)
 return (a+w*tx+y*tz-z*ty,b+w*ty+z*tx-x*tz,c+w*tz+x*ty-y*tx)
def sub(a,b):return tuple(x-y for x,y in zip(a,b))
def add(a,b):return tuple(x+y for x,y in zip(a,b))
def mul(a,b):return tuple(x*b for x in a)
def length(a):return sum(x*x for x in a)**.5
gos={i:val(d,'m_Name') for i,(t,d) in records.items() if t==1}
trans={ref(d,'m_GameObject'):(i,d) for i,(t,d) in records.items() if t==4}
gobytrans={i:g for g,(i,d) in trans.items()}
def ancestors(g):
 while g:
  yield gos[g]
  p=ref(trans[g][1],'m_Father');g=gobytrans[p] if p else 0
def world(g,offset):
 while g:
  t=trans[g][1];offset=add(qmul(v(t,'m_LocalRotation'),offset),v(t,'m_LocalPosition'));p=ref(t,'m_Father');g=gobytrans[p] if p else 0
 return offset
solids=[];seats=[];hinges=[]
for i,(t,d) in records.items():
 if t==65:
  g=ref(d,'m_GameObject')
  if gos[g].startswith("COL_"):
   sz=v(d,'m_Size');sides=[world(g,[a*sz[0]/2,b*sz[1]/2,c*sz[2]/2]) for a in (-1,1) for b in (-1,1) for c in (-1,1)]
   solids.append((g,[min(p[k] for p in sides) for k in range(3)],[max(p[k] for p in sides) for k in range(3)]))
 if t==114 and 'Assembly-CSharp::ABQ.SaulOfficeDoor' in d:
  g=ref(d,'m_GameObject');at=world(g,[0,0,0]);along=v(d,'alongClosed');ww=float(val(d,'width'));assert abs(length(along)-1)<1e-4
  tip=add(at,mul(along,ww));assert .94<ww<1.17
  hinges.append((val(d,'doorId'),[round(n,3) for n in at],[round(n,3) for n in tip]))
 if t==114 and 'Assembly-CSharp::ABQ.SaulOfficePane' in d:
  g=ref(d,'m_GameObject'); src=list(ancestors(g))
  for k in ('glass','movement','query'):
   r=ref(d,k);typ,body=records[r];member=ref(body,'m_GameObject');chain=list(ancestors(member))
   assert [n for n in chain if n.startswith('DOOR_')]==[n for n in src if n.startswith('DOOR_')],(gos[g],k,'detached door pane')
 if t==114 and 'Assembly-CSharp::ABQ.PollosSeat' in d:
  g=ref(d,'m_GameObject');at=world(g,v(d,'localCushion'));direction=qmul(v(trans[g][1],'m_LocalRotation'),v(d,'localFacing'));direction=(direction[0],0,direction[2]);depth=float(val(d,'depth'));seats.append((g,at,direction,depth))
report={}
for g,at,d,depth in seats:
 radius=.27;sdir=(d[2],0,-d[0]);proxies=[b for b in solids if b[0]==g];assert len(proxies)==1
 _,lo,hi=proxies[0];width=(abs(sdir[0])*(hi[0]-lo[0])+abs(sdir[2])*(hi[2]-lo[2]))*.5
 def obstruction(p):
  for obj,lo,hi in solids:
   # Capsule from real floor to ~=1.78. Ignore near-floor supports and ceiling.
   if hi[1]<.2 or lo[1]>1.85:continue
   dx=max(lo[0]-p[0],0,p[0]-hi[0]);dz=max(lo[2]-p[2],0,p[2]-hi[2])
   if dx*dx+dz*dz<(.25)**2: return gos[obj]
  return None
 front=add(at,mul(d,depth*.5+radius+.058));probes=[('front',front)]; 
 for sg in (-1,1):
  for extra in (0,.17):
   p=add(add(at,mul(sdir,sg*(width+radius+.065+extra))),mul(d,min(.065,depth*.16)));probes.append(('side',p))
 valid=[name for name,p in probes if not obstruction(p)]
 report[gos[g]]=dict(valid=valid,front_block=obstruction(front))
assert len(hinges)==5 and len(report)==22
assert all(x['valid'] for x in report.values()),[(n,x) for n,x in report.items() if not x['valid']]
print('hinge foot/tip in GAME prefab',sorted(hinges))
print('actual movement/query/render references intact for all twenty panes')
print('front stance unblocked',sum('front' in v['valid'] for v in report.values()),'side or front',sum(bool(v['valid']) for v in report.values()),'of',len(report),'Seats with NO valid station',[(n,v['front_block']) for n,v in report.items() if not v['valid']])
