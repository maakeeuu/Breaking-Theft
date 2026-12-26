"""Repeatable motion-data contracts, not an aesthetic or game QA substitute.
Usage: python Tools/check_phase2_motion.py [--native path-to-Blender-export.bytes]
"""
import argparse,struct,hashlib,math,json,sys
from pathlib import Path
src=Path(__file__).resolve().parents[1]
sys.path.insert(0,str(src/'SourceArt/Recipes'))
from vex_phase2_library import KINDS,CHANNELS,N,pose
def rd(path):
 b=path.read_bytes();assert struct.unpack_from('<5i',b)==(0x32584556,2,2,len(KINDS),N)
 assert len(b)==20+2*len(KINDS)*N*len(CHANNELS)*12; data=struct.unpack_from('<%df'%((len(b)-20)//4),b,20)
 assert all(math.isfinite(x) for x in data)
 return data
def entry(data,actor,kind,fi,channel):
 i=(((actor*len(KINDS)+KINDS.index(kind))*N+fi)*len(CHANNELS)+channel)*3
 return data[i:i+3]
def qmul(a,b):
 x,y,z,w=a;X,Y,Z,W=b
 return (w*X+x*W+y*Z-z*Y,w*Y+y*W+z*X-x*Z,w*Z+z*W+x*Y-y*X,w*W-x*X-y*Y-z*Z)
def rot(v):
 x,y,z=[math.radians(x)*.5 for x in v];return qmul(qmul((0,math.sin(y),0,math.cos(y)),(math.sin(x),0,0,math.cos(x))),(0,0,math.sin(z),math.cos(z)))
def angle(a,b):return math.degrees(2*math.acos(min(1,abs(sum(x*y for x,y in zip(rot(a),rot(b)))))))
def main():
 ap=argparse.ArgumentParser();ap.add_argument('--native',type=Path);args=ap.parse_args()
 data=rd(src/'Albuquerque/Assets/Resources/VEXMotionPhaseII.bytes'); seeds=json.loads((src/'SourceArt/CharacterAnimationPhaseII/CapturedGaitSeeds.json').read_text())
 assert seeds['walk']['cyclePairs']==[[134,265]] and seeds['run']['cyclePairs']==[[48,140]]
 source={v:seeds[v]['samples'] for v in ('walk','run')};block=N*42;unique=set()
 for j in (0,1):
  for i,key in enumerate(KINDS):
   pos=(j*len(KINDS)+i)*block
   raw=struct.pack('<%df'%block,*data[pos:pos+block]);assert raw not in unique,(j,key);unique.add(raw)
   for f in (0,12,24,36,48):
    model=pose(key,f/48,bool(j),source)
    for k,n in enumerate(CHANNELS):
     assert max(abs(x-y) for x,y in zip(entry(data,j,key,f,k),model[n]))<1e-4,(key,n,f)
   if i<18:
    for c in range(len(CHANNELS)):
     assert max(abs(x-y) for x,y in zip(entry(data,j,key,0,c),entry(data,j,key,48,c)))<.001,(key,c)
  # Distinct signed pelvis, upper spine, thorax and arm excursions; in both actor profiles.
  for key in ('Walk','Jog','Run','Sprint','StairUp','StairDown'):
   r=lambda c,v:max(entry(data,j,key,i,c)[v] for i in range(N))-min(entry(data,j,key,i,c)[v] for i in range(N))
   assert r(1,1)>6 and r(2,0)>1 and r(3,0)>2 and r(6,0)>9,(j,key)
  assert angle(entry(data,j,'Sprint',12,7),entry(data,j,'Walk',12,7))>20
  print(('Walter','Jesse')[j],'normal hip vertical mm',round(rng(data,j,'Walk',0,1)*1000,1),'normal pelvis/chest axial deg',round(rng(data,j,'Walk',1,1),2),round(rng(data,j,'Walk',3,1),2),'sprint elbow travel deg',round(rng(data,j,'Sprint',7,0),2))
 if args.native:
  b=rd(args.native);worstAngle=0;worstOff=0;worstFoot=0
  for j in (0,1):
   for k in KINDS:
    for f in range(N):
     for c in range(len(CHANNELS)):
      x=entry(data,j,k,f,c);y=entry(b,j,k,f,c)
      if c==0:worstOff=max(worstOff,max(abs(a-b) for a,b in zip(x,y)))
      elif c>=12:worstFoot=max(worstFoot,max(abs(a-b) for a,b in zip(x,y)))
      else:worstAngle=max(worstAngle,angle(x,y))
  print('maximum native/runtime orientation difference deg=',worstAngle,'offset m=',worstOff,'foot channel diff=',worstFoot)
  assert worstAngle<.1 and worstOff<.0001 and worstFoot<.001
 print('PASS 94 unique density/closure/authorship contracts; asset bytes',20+len(data)*4)
def rng(d,j,k,c,v):return max(entry(d,j,k,f,c)[v] for f in range(N))-min(entry(d,j,k,f,c)[v] for f in range(N))
if __name__=='__main__':main()
