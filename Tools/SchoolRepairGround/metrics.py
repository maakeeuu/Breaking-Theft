"""Shared inputs for metrics.py and make_contacts.py: Walter_White_School.glb [Unity project]."""
import argparse, json,re,struct, pathlib, numpy as np
from collections import Counter
parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('glb', type=pathlib.Path, help='Path to the original Walter_White_School.glb')
parser.add_argument('project', type=pathlib.Path, nargs='?', default=pathlib.Path(__file__).resolve().parents[2] / 'Albuquerque')
args = parser.parse_args()
p = args.project / 'Assets/Resources/Landmarks/WalterSchool.prefab'
s=p.read_text('utf-8')
f = args.glb.open('rb')
f.seek(12);size,tag=struct.unpack('<II',f.read(8));g=json.loads(f.read(size)); off=f.tell()+8
def mat(t,q,sc):
 x,y,z,w=q
 r=np.array([[1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w)],[2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w)],[2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)]])
 a=np.eye(4);a[:3,:3]=r*np.array(sc)[None,:];a[:3,3]=t;return a
def nums(t):return [float(i) for i in re.findall(r'\w: ([-+\d.eE]+)',t)]
fileids={}; objects={};tfs={}
for cls,id,b in re.findall(r'^--- !u!(\d+) &(-?\d+)\r?\n(.*?)(?=^--- !u!|\Z)',s,re.M|re.S):
 if cls=='1':
  name=re.search(r'm_Name: (.*)',b).group(1).strip()
  if name.startswith('"'):
   name=re.sub(r'\\x([\da-fA-F]{2})',lambda m:chr(int(m[1],16)),name[1:-1])
  objects[id]=name
 elif cls=='4':
  gid=re.search(r'm_GameObject: {fileID: (-?\d+)',b)[1]; pid=re.search(r'm_Father: {fileID: (-?\d+)',b)[1]; ps=[nums(re.search(r'm_Local'+v+r': ({[^}]+)',b)[1]) for v in ['Position','Rotation','Scale']]
  tfs[id]=(gid,pid,mat(*ps))
def world(t):
 gid,pid,m=tfs[t]; return m if pid=='0' else world(pid)@m
uw={objects[gid]:world(t) for t,(gid,_,_) in tfs.items()}
nodes=g['nodes']; wm={}
def scan(i,M):
 n=nodes[i];m=np.array(n['matrix']).reshape((4,4)).T if 'matrix' in n else mat(n.get('translation',[0]*3),n.get('rotation',[0,0,0,1]),n.get('scale',[1]*3))
 wm[i]=M@m
 for c in n.get('children',[]):scan(c,wm[i])
for n in g['scenes'][0]['nodes']:scan(n,np.eye(4))
matches=[]
for i,n in enumerate(nodes):
 name=n['name']
 if name in uw:
  a=wm[i][:3,3];b=uw[name][:3,3]
  if max(abs(a))>.1:matches.append((list(a)+[1],b))
a,b=map(np.asarray,zip(*matches));coeff,res,_,_=np.linalg.lstsq(a,b,rcond=None);print('GLBworld P to Unityworld P: ',np.round(coeff,3),'rms',np.sqrt(res/len(a)),len(a))
rec=[]
for i,n in enumerate(nodes):
 if 'mesh' not in n:continue
 m=g['meshes'][n['mesh']];bounds=[]
 for sub in m['primitives']:
  acc=g['accessors'][sub['attributes']['POSITION']]
  if acc['componentType']==5126: low,high=acc['min'],acc['max']
  else:
   low,high=acc['min'],acc['max']
   if acc.get('normalized'):
    d={5122:32767,5123:65535,5120:127,5121:255}[acc['componentType']];low=np.array(low)/d;high=np.array(high)/d
  bounds.extend([[x,y,z,1] for x in (low[0],high[0]) for y in (low[1],high[1]) for z in (low[2],high[2])])
 points=(np.asarray(bounds)@wm[i].T)@coeff; lo=points.min(axis=0);hi=points.max(axis=0)
 rec.append((n['name'],np.round(lo,3).tolist(),np.round(hi,3).tolist()))
out=pathlib.Path(__file__).parent
(out/'bounds.json').write_text(json.dumps(rec,ensure_ascii=False),encoding='utf-8')
rg=re.compile(r'(?i)floor|grade[d ]|terrain|lane asphalt|building support|bearing slab|south court paving|lower courtyard slab|base ground|science court . surface')
for line in rec:
 if rg.search(line[0]):print(line)
