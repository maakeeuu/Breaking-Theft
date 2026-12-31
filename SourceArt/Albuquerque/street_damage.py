"""Blender 5.3. Re-run after GIS bake. Edit the props in metres, Blender Z up.
The mask strips only identified faces. Validate before publishing either half.
Run in background with --factory-startup --python-exit-code 1 --python this.py.
"""
import bpy,bmesh,math,random
from mathutils import Vector
from math import cos,sin,pi
from pathlib import Path
import numpy as np
import gzip,struct,io
target=Path(__file__).resolve().parents[2]/"Albuquerque/Assets/World/Piermont/Resources"
f=(target/"Piermont.bytes").open("rb")
def readI(b=f):return int.from_bytes(b.read(4),"little",signed=True)
_,ext,n=readI(),readI(),readI()
nrows=ext*4+1
h=np.frombuffer(f.read(nrows*nrows*4),"<f4").reshape(nrows,nrows)
sur=np.frombuffer(f.read(nrows*nrows),"u1").reshape(nrows,nrows)
def floor(x,z):return h[round((z+ext)*2),round((x+ext)*2)]
def parse(data):
 p=io.BytesIO(gzip.decompress(data))
 for _ in range(readI(p)):
  name=p.read(p.read(1)[0]).decode()
  t=np.frombuffer(p.read(readI(p)*12),"<f4").reshape((-1,3,3))
  yield name,t
raw={}
for i in range(n):
 x,z=readI(),readI()
 for b in range(6):raw[x,z,b]=f.read(readI())
from collections import Counter
from functools import lru_cache

@lru_cache(maxsize=16)
def ground_cell(tx,tz):
 # Use the visible triangles, including small lips at the edge of a sidewalk.
 # The driving height field is too coarse for placing posts on sloping curbs.
 return [(name,t,t.min(axis=1),t.max(axis=1)) for name,t in parse(raw[tx,tz,0])]

def ground(x,z):
 hits=[]
 for material,t,lo,hi in ground_cell(int(x//60),int(z//60)):
  candidates=(lo[:,0]<=x)&(hi[:,0]>=x)&(lo[:,2]<=z)&(hi[:,2]>=z)
  for a,b,c in t[candidates].astype(float):
   ab,ac=b-a,c-a
   det=ab[0]*ac[2]-ac[0]*ab[2]
   if abs(det)<1e-8:continue
   u=((x-a[0])*ac[2]-(z-a[2])*ac[0])/det
   v=((z-a[2])*ab[0]-(x-a[0])*ab[2])/det
   if min(u,v,1-u-v)>=-1e-5:hits.append((a[1]+u*ab[1]+v*ac[1],material))
 if not hits:raise ValueError(('No Piermont ground at',x,z))
 return max(hits)

def placed(kind,x,z,yaw):
 y,material=ground(x,z)
 a=math.radians(yaw)
 c,s=cos(a),sin(a)
 if kind=='stop':
  # -Z is the printed face. Traffic approaches on the driver's right lane.
  assert material=='concrete' and ground(x-2*c,z+2*s)[1]=='tar',(kind,x,z,yaw,material)
 # Check the widest projection (including lid and handle), plus a 10 cm margin.
 w,d={'stop':(.415,.075),'mail':(.15,.28),'bin':(.375,.466),'gate':(.055,.96),'lamp':(.16,.16)}[kind]
 for i in (-w-.1,0,w+.1):
  for j in (-d-.1,0,d+.1):
   u,v=x+c*i+s*j,z-s*i+c*j
   surface=ground(u,v)[1]
   assert surface not in ('tar','pave'),(kind,x,z,'overlaps travel lane or drive',u,v,surface)
 return kind,x,y,z,yaw,1,1,1

# Key by original GIS anchor so the cut masks keep removing the old geometry.
mounts={(18.45,-31.2):(18.56,-32.25,4.5),(226.3,207.95):(223.04,211.8,-175),
        (-9.16,-30.62):(-9.16,-30.62,179),(73.24,51.47):(73.24,51.47,181)}
stats=[]
cuts={};props=[]
for (x,z,b),data in raw.items():
 if b!=1:continue
 bands={j:list(parse(raw[x,z,j])) for j in (1,2,5)}
 sel={(j,m):np.zeros(len(t),bool) for j in bands for m,t in bands[j]}
 def cut(kind,origin,yaw,size,base,side,allowed):
  a=np.array([np.cos(yaw),np.sin(yaw)])
  r=np.array([-a[1],a[0]])
  for j,options in allowed.items():
   for m,t in bands[j]:
    if m not in options:continue
    centre,width,low,high=base if j!=5 else side
    # use only triangles wholly contained, so an adjacent pier is never treated as a board
    cx,cz=centre
    half=width[0]/2+abs(width[1])/2+.0005
    k=np.flatnonzero((abs(t[:,0,0]-cx)<half) & (abs(t[:,0,2]-cz)<half) &
                    (t[:,0,1]>=low) & (t[:,0,1]<=high))
    if not len(k):continue
    delta=t[k][:,:,[0,2]]-centre
    chosen=k[(np.abs(delta@a)<=width[0]/2+.0005).all(1)&(np.abs(delta@r)<=width[1]/2+.0005).all(1)&
             (t[k,:,1].max(1)<=high)&(t[k,:,1].min(1)>=low)]
    if not len(chosen):continue
    if j==1 and kind in ('post','boards'): chosen=np.arange(i-8,i+2)
    chosen=chosen[~sel[j,m][chosen]]
    sel[j,m][chosen]=True
    count[j,m]=len(chosen)
  props.append((kind, *origin, -np.degrees(yaw), *size))
  stats.append((kind,tuple(sorted(count.items()))))
 for name,t in bands[1]:
  k=np.flatnonzero(np.ptp(t[:,:,1],axis=1)<.0001)
  lens=np.sort(np.linalg.norm(t[k]-np.roll(t[k],1,1),axis=2),axis=1)
  for kind,mask in [('boards',(np.abs(lens[:,0]-.057)<.0001)&(lens[:,1]>.11)),
                    ('post',(np.abs(lens[:,0]-.159)<.0001)&(np.abs(lens[:,1]-.159)<.0001))]:
   for i in k[mask][::2]:
    y=t[i,0,1]
    lo=t[i-8:i,:,1].min()
    if y-lo<1.6:raise ValueError((x,z,kind,y,lo))
    p=t[i][:,[0,2]]
    size=np.linalg.norm(p[1]-p[0])
    centre=.5*(p[0]+p[2])
    yaw=np.arctan2(float(p[1,1]-p[0,1]),float(p[1,0]-p[0,0]))
    count={}
    base=(centre,(size,.057 if kind=='boards' else .159),lo-.002,y+.001)
    side=(centre,(size,.132),lo-.002,y+.04) if kind=='boards' else (centre,(.212,.212),y-.009,y+.058)
    cut(kind,(centre[0],y,centre[1]),yaw,(size/2.39 if kind=='boards' else 1,(y-lo)/1.96,1),base,side,
       {1:{'solid'},2:{'wood'},5:{'siding','shadow'}})
 for k,(u,v,w,d,drop,kind) in enumerate([(14.095,-16.18,.4,5.7,-1.23,'lamp'),(18.45,-31.2,.9,.4,0,'stop'),(226.3,207.95,.9,.4,0,'stop'),
     (-9.16,-30.62,.38,.55,0,'mail'),(73.24,51.47,.38,.55,0,'mail'),(4.35,-48,.23,1.96,0,'gate')]):
  if (int(u//60),int(v//60))!=(x,z):continue
  count={};center=(u,v+drop);level=floor(u,v)
  a=(center,(w,d),level-.33,level+7.7)
  cut(kind,(u,level,v),np.pi if k==2 else 0,(1,1,1),a,a,{1:{'solid'},2:{'metal','wood','cream','oxblood','bronze'},5:{'metal','oxblood'}})
  props[-1]=placed(kind,*mounts.get((u,v),(u,v,0)))
 for j in bands:
  mask=np.concatenate([sel[j,m] for m,t in bands[j]]) if bands[j] else []
  if np.any(mask):
   transitions=np.flatnonzero(np.diff(np.r_[False,mask,False])).reshape(-1,2)*3
   cuts[x,z,j]=transitions.tolist()

for key,entries in stats:
 expected={'post':(10,10),'boards':(10,6),'mail':(10,34,20),'lamp':(14,10,76),'stop':(14,408,22,8),'gate':(130,150)}
 assert tuple(n for (b,m),n in entries if b<5)==expected[key], (key,entries)
print('Detached',Counter(kind for kind,row in stats))
# Streetside refuse, outside the footpath centreline. Avoid driveway mouths.
for x,z,ang in [(18.81,-17.04,3),(19.74,-17.07,-6),(-16.5,-29.65,176),
                (30,-17.30,8),(-44.5,-15.56,-13),(43.5,-31.08,188),(-11,-16.35,4)]:
 props.append(placed('bin',x,z,ang))
bpy.ops.wm.read_factory_settings(use_empty=True)
rng=random.Random(508)
palette={'wood':'654534','siding':'a37a56','metal':'91948f','shadow':'2d2c2d','bronze':'715845','trim':'ecdfd1',
         'stopRed':'c7271e','rubber':'292d2f','bottle':'255458','ridge':'307476','flag':'ac352a','label':'dbcdab',
         'ink':'454848','post':'494738','aluminium':'c4bdab','sodium':'eee0ba','glass':'51838f','blue':'255179'}
mats={}
for k,color in palette.items():
 m=bpy.data.materials.new(k)
 m.diffuse_color=tuple((int(color[j:j+2],16)/255)**2.2 for j in (0,2,4))+(1,)
 mats[k]=m
meshes={}
def model(key):
 global bm
 bm=meshes[key]=bmesh.new()
def polygon(m,v,indices):
 for face in indices:bm.faces.new([v[i] for i in face]).material_index=list(mats).index(m)
def solid(m,points,faces,bevel=0):
 v=[bm.verts.new(p) for p in points]
 polygon(m,v,faces)
 if bevel:
  edges=set(e for p in v for e in p.link_edges)
  bmesh.ops.bevel(bm,geom=list(edges),offset=bevel,segments=2,affect='EDGES',material=list(mats).index(m))
def box(m,x,y,h,sx,sy,sz,e=0):
 solid(m,[(x+i*sx*.5,y+j*sy*.5,h+k*sz*.5) for i in [-1,1] for j in [-1,1] for k in [-1,1]],
  [(0,1,3,2),(4,6,7,5),(0,4,5,1),(2,3,7,6),(0,2,6,4),(1,5,7,3)],e)
def tube(m,a,b,r,n=10,end=None,spin=0):
 axis=(Vector(b)-Vector(a)).normalized()
 x=axis.orthogonal().normalized();y=axis.cross(x)
 loop=[x*cos(spin+2*pi*i/n)+y*sin(spin+2*pi*i/n) for i in range(n)]
 solid(m,[Vector(a)+p*r for p in loop]+[Vector(b)+p*(end or r) for p in loop],
   [tuple(reversed(range(n))),tuple(range(n,n*2))]+[(i,(i+1)%n,n+(i+1)%n,i+n) for i in range(n)])
def word(s,x,y,h,size,m):
 data=bpy.data.curves.new('Lettering','FONT');data.body=s
 data.align_x='CENTER';data.align_y='CENTER';data.size=size;data.extrude=.0009
 data.resolution_u=4;data.fill_mode='BOTH'
 obj=bpy.data.objects.new('Lettering',data);bpy.context.scene.collection.objects.link(obj)
 bpy.context.view_layer.update()
 text=obj.evaluated_get(bpy.context.evaluated_depsgraph_get());mesh=text.to_mesh()
 v=[bm.verts.new((x+p.co.x,y-p.co.z,h+p.co.y)) for p in mesh.vertices]
 polygon(m,v,[tuple(p.vertices) for p in mesh.polygons])
 text.to_mesh_clear();bpy.data.objects.remove(obj,do_unlink=True)
def picket(i):
 x=(i-6)*2.39/13
 w=2.39/13-.003
 cut=.013
 q=[(-w/2,-1.96),(w/2,-1.96),(w/2,-cut),(w/2-cut,0),(-w/2+cut,0),(-w/2,-cut)]
 solid('wood' if i in (0,3,5,8,11) else 'siding',[(x+dx,y,z) for y in (-.028,.028) for dx,z in q],
   [tuple(range(6)),tuple(reversed(range(6,12)))]+[(i,i+6,(i+1)%6+6,(i+1)%6) for i in range(6)])
def boards(part):
 for i in part:picket(i)
def rail(z):
 box('wood',0,.052,z,2.39,.044,.094)
model('boards');boards(range(13))
for step in (-.24,-1.29):rail(step)
model('post')
box('wood',0,0,-.98,.159,.159,1.96)
box('siding',0,0,.026,.211,.211,.062,.009)
for i in range(3):
 model('split'+str(i));boards(range(0 if i==0 else 4 if i==1 else 9,4 if i==0 else 9 if i==1 else 13))
model('rail');rail(0)
model('splinter')
solid('siding',[(-.012,0,-.18),(.012,.008,-.15),(.011,-.01,-.12),(-.003,0,.19)],
 [(0,1,2),(0,3,1),(1,3,2),(2,3,0)])
model('gate')
for i in range(13):
 tall=1.43+.28*sin(pi*i/12)
 tube('bronze',(0,-.9+i*.15,-.09),(0,-.9+i*.15,tall-.09),.023)
 tube('bronze',(0,-.9+i*.15,tall-.125),(0,-.9+i*.15,tall+.015),.036,6,.002)
for z in (.14,1.14):box('bronze',.03,0,z,.052,1.92,.063,.005)
model('stop')
box('metal',0,0,1.26,.072,.054,2.61,.005)
for i in range(21):
 tube('shadow',(0,-.028,.15+.087*i),(0,-.03,.15+.087*i),.009,8)
tube('aluminium',(0,-.038,2.43),(0,-.058,2.43),.415,8,spin=pi/8)
tube('trim',(0,-.058,2.43),(0,-.061,2.43),.403,8,spin=pi/8)
tube('stopRed',(0,-.061,2.43),(0,-.064,2.43),.382,8,spin=pi/8)
word('STOP',0,-.065,2.43,.218,'trim')
for z in (2.13,2.73):
 tube('metal',(0,-.064,z),(0,-.074,z),.011,6)
 tube('aluminium',(0,.026,z),(0,.055,z),.018,6)
model('lamp')
tube('metal',(0,0,.04),(0,0,6.6),.105,18,.058)
tube('metal',(0,0,-.045),(0,0,.34),.154,16,.129)
for z in (.06,.325,6.58):tube('aluminium',(0,0,z),(0,0,z+.045),.16 if z<.1 else .131 if z<1 else .071,16)
for i in range(4):
 x=.139*cos(i*pi/2);y=.139*sin(i*pi/2)
 tube('shadow',(x,y,.06),(x,y,.13),.017,6)
box('ink',0,-.097,.84,.098,.029,.25,.012)
box('label',0,-.115,.86,.066,.002,.081)
arc=[(0,-2.17*(1-cos(t*pi/28)),6.6+.72*sin(t*pi/28)) for t in range(15)]
for a,b in zip(arc,arc[1:]):tube('metal',a,b,.056,10)
box('metal',0,-2.40,7.303,.412,.779,.185,.084)
box('sodium',0,-2.4,7.21,.312,.625,.098,.042)
for i in range(9):box('aluminium',0,-2.6+i*.055,7.394,.24,.016,.028,.005)
model('mail')
box('wood',0,0,.492,.113,.113,1.112,.005)
box('siding',0,0,1.026,.213,.52,.057,.005)
box('post',0,0,1.129,.25,.498,.156,.008)
for i in range(15):
 t0=pi*i/15;t1=pi*(i+1)/15
 p=[(.125*cos(t),y,1.19+.125*sin(t)) for y in (-.25,.25) for t in (t0,t1)]
 solid('post',p,[(0,2,3,1)])
 for idx,y in [(0,-.25),(2,.25)]:
  solid('post',[p[idx],p[idx+1],(0,y,1.19)],[(0,1,2) if idx==0 else (0,2,1)])
  tube('metal',p[idx],p[idx+1],.004,6)
box('metal',0,-.26,1.24,.088,.034,.022,.005)
tube('metal',(.126,-.063,1.119),(.144,-.063,1.119),.018,10)
box('flag',.141,-.063,1.231,.012,.018,.226)
box('flag',.141,-.018,1.321,.012,.102,.049)
model('bin')
def tub():
 rings=[]
 for z,w,d in [(.053,.514,.533),(.13,.552,.565),(.875,.644,.704),(.956,.652,.72)]:
  ring=[]
  for i in range(4):
   for j in range(5):
    ang=(i+j/4)*pi/2
    ring.append((math.copysign(w*.5-.057,cos((i+.5)*pi*.5))+.057*cos(ang),math.copysign(d*.5-.057,sin((i+.5)*pi*.5))+.057*sin(ang),z))
  rings.append(ring)
 n=20
 solid('bottle',sum(rings,[]),[tuple(reversed(range(n))),tuple(range(60,80))]+
       [(k+i,k+(i+1)%n,k+n+(i+1)%n,k+n+i) for k in (0,20,40) for i in range(n)])
tub()
for z,w,d in [(.872,.672,.726),(.948,.696,.762)]:box('ridge',0,0,z,w,d,.039,.018)
for i in (-1,1):
 x=i*.321
 tube('bottle',(i*.233,-.283,.19),(i*.27,-.354,.869),.016,8,.024)
 box('bottle',x,.235,.957,.054,.106,.144,.012)
 tube('rubber',(i*.266,.222,.121),(i*.356,.222,.121),.121,24)
 tube('ink',(i*.356,.222,.121),(i*.367,.222,.121),.082,18)
 tube('aluminium',(i*.367,.222,.121),(i*.373,.222,.121),.03,10)
 tube('ridge',(i*.277,.283,.875),(i*.277,.435,.977),.025)
tube('rubber',(-.30,.435,.977),(.30,.435,.977),.029,14)
box('ink',0,-.323,.64,.242,.027,.175,.012)
box('label',0,-.345,.646,.211,.02,.146,.008)
word('ABQ',0,-.356,.65,.081,'ink')
box('aluminium',0,-.324,.395,.418,.025,.042,.006)
model('lid')
box('ridge',0,0,.99,.702,.765,.068,.025)
for i in (-2,-1,0,1,2):
 box('bottle',i*.123,0,1.023,.098,.583,.027,.012)
box('ink',0,-.383,.995,.176,.057,.043,.012)
model('pane')
box('glass',0,0,0,1,.022,1)

# Runtime stream is triangle lists per surface in Unity metre coordinates.
stream=io.BytesIO()
def emit(fmt,*a):stream.write(struct.pack('<'+fmt,*a))
def text(value):
 payload=value.encode()
 assert len(payload)<128
 emit('B',len(payload));stream.write(payload)
emit('ii',0x31445453,len(cuts))
for key,ranges in sorted(cuts.items()):
 emit('5i',*key,struct.unpack('<i',raw[key][-8:-4])[0],len(ranges))
 for row in ranges:emit('ii',*row)
emit('i',len(props))
for key,*v in props:
 text(key);emit('7f',*v)
emit('i',len(palette))
for k,hex in palette.items():text(k);text(hex)
emit('i',len(meshes))
for i,(name,bm) in enumerate(meshes.items()):
 bmesh.ops.triangulate(bm,faces=list(bm.faces))
 bm.normal_update()
 geo=bpy.data.meshes.new(name)
 bm.to_mesh(geo);bm.free()
 obj=bpy.data.objects.new(name,geo)
 bpy.context.scene.collection.objects.link(obj)
 for m in mats.values():geo.materials.append(m)
 obj.location=((i%5)*3,(i//5)*4,0)
 sections={}
 for face in geo.polygons:
  mat=list(mats)[face.material_index]
  corners=sections.setdefault(mat,[])
  n=face.normal
  for k in reversed(face.vertices):
   x,y,z=geo.vertices[k].co
   u,v=(x,y) if abs(n.z)>.8 else ((x,z) if abs(n.y)>.6 else (y,z))
   corners.append((x,z,y,n.x,n.z,n.y,u,v))
 print(name,len(geo.polygons),'triangles')
 text(name);emit('i',len(sections))
 for m,corners in sections.items():
  text(m);emit('i',len(corners))
  stream.write(np.asarray(corners,dtype='<f4').tobytes())
(target/'PiermontDamage.bytes').write_bytes(gzip.compress(stream.getvalue(),compresslevel=7,mtime=0))
if '--save-blend' in __import__('sys').argv:
 bpy.ops.wm.save_as_mainfile(filepath=__import__('sys').argv[-1])
