"""Jesse Pinkman House — original Spanish Colonial Revival envelope.
Blender 5.3, metre units, local front photograph porch -Y, second street facade -X.
Source plans and listing pictures supplied by owner, 322 16th Street SW.
Rebuild: blender -b --factory-startup -t 3 --python-exit-code 7 --python SourceArt/JesseHouse/ArchitectureBuild.py -- --preview
"""
import bpy, math, sys, json, random
from pathlib import Path
from mathutils import Vector
from math import sin,cos,pi,sqrt,atan2
SRC=Path(__file__).resolve().parent; REPO=SRC.parent.parent; ART=REPO/'Albuquerque'/'Assets'/'Art'/'JesseHouse'; ART.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True);sc=bpy.context.scene
sc.unit_settings.system='METRIC';sc.unit_settings.scale_length=1
def collection(n):
 c=bpy.data.collections.new(n);sc.collection.children.link(c);return c
shell=collection('01_Exterior_shell');roof=collection('02_Terracotta_roof');details=collection('03_Architectural_trim');paneg=collection('04_Independent_glazing');doors=collection('05_Doors');proxies=collection('06_Physics_and_hinges');studio=collection('07_Preview_only')
mats={}
def rgb(hexcol):
 def f(s):return s/12.92 if s<.04045 else ((s+.055)/1.055)**2.4
 return tuple(f(int(hexcol[i:i+2],16)/255) for i in [0,2,4])
def material(n,hexcol,rough=.6,metal=0.,grain=0.,alpha=1.):
 m=bpy.data.materials.new(n);mats[n]=m;m.diffuse_color=(*rgb(hexcol),alpha)
 m.use_nodes=True;nd=m.node_tree.nodes;lk=m.node_tree.links;p=nd.get('Principled BSDF')
 p.inputs['Base Color'].default_value=(*rgb(hexcol),1);p.inputs['Roughness'].default_value=rough;p.inputs['Metallic'].default_value=metal
 if n=='JH_Glass':
  p.inputs['Transmission Weight'].default_value=.60;p.inputs['Alpha'].default_value=.45;p.inputs['IOR'].default_value=1.46
 if grain:
  tex=nd.new('ShaderNodeTexNoise');tex.inputs['Scale'].default_value=grain;tex.inputs['Detail'].default_value=2.2;tc=nd.new('ShaderNodeTexCoord');lk.new(tc.outputs['Object'],tex.inputs['Vector']);b=nd.new('ShaderNodeBump');b.inputs['Strength'].default_value=.18;b.inputs['Distance'].default_value=.009;lk.new(tex.outputs['Fac'],b.inputs['Height']);lk.new(b.outputs['Normal'],p.inputs['Normal'])
 return m
for a in [('JH_Stucco','dfd7bf',.89,0,61),('JH_RoofTile','a36d50',.89,0,55),('JH_Stone','986a5a',.91,0,26),('JH_Brick','745349',.89,0,70),('JH_Trim','eae6d5',.55,.03),('JH_Wood','5d3d2c',.66,0,27),('JH_Glass','91b8bd',.14,.02,0,.45),('JH_Metal','372e29',.43,.65),('JH_InteriorWall','e9dbbd',.86,0,54),('JH_Tile','a67652',.81,0,52),('JH_Plaster','e3dac6',.81,0,52),('JH_Hardwood','8d5b31',.52,0,38),('JH_RoofMortar','75675b',.90,0,58),('JH_Seal','5b5146',.91),('JH_Concrete','b8aea0',.87,0,68),('JH_GarageDoor','63432d',.63,0,31),('JH_Lead','807d74',.5,.55),('JH_Diamond','493c35',.90,0,25)]:
 material(*a)
batch={}
def setup(n,bevel=0,cat=shell):
 if n not in batch:batch[n]={'v':[],'f':[],'m':[],'sm':[],'bev':bevel,'cat':cat,'origin':(0,0,0),'rot':(0,0,0)}
 return batch[n]
def poly(n,vs,fs,m,bev=0,cat=shell,smooth=False):
 a=setup(n,bev,cat);off=len(a['v']);a['v']+=list(vs);a['f'] += [tuple(off+i for i in f) for f in fs];a['m']+=([m]*len(fs) if isinstance(m,str) else list(m));a['sm'] += [smooth]*len(fs)
def box(n,pt,sz,m,bev=0,cat=shell):
 cx,cy,cz=pt;x,y,z=[s*.5 for s in sz];assert x>0 and y>0 and z>0,(n,sz)
 vs=[(cx+dx*x,cy+dy*y,cz+dz*z) for dx,dy,dz in [(-1,-1,-1),(1,-1,-1),(1,1,-1),(-1,1,-1),(-1,-1,1),(1,-1,1),(1,1,1),(-1,1,1)]]
 poly(n,vs,[(3,2,1,0),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)],m,bev,cat)
def bar(n,a,b,w,h,m,bev=0,cat=details):
 a,b=Vector(a),Vector(b);d=(b-a).normalized();v=d.cross(Vector((0,0,1)) if abs(d.z)<.95 else Vector((0,1,0))).normalized();k=d.cross(v).normalized();ring=[(-1,-1),(1,-1),(1,1),(-1,1)]
 vs=[tuple(p+v*w*.5*i+k*h*.5*j) for p in (a,b) for i,j in ring]
 poly(n,vs,[(3,2,1,0),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)],m,bev,cat)
def cyl(n,a,b,r,m,steps=12,cat=details,r2=None):
 a,b=Vector(a),Vector(b);d=(b-a).normalized();v=d.cross(Vector((0,0,1)) if abs(d.z)<.9 else Vector((0,1,0))).normalized();k=d.cross(v);r2=r if r2 is None else r2
 vs=[tuple(p+rr*(v*cos(2*pi*i/steps)+k*sin(2*pi*i/steps))) for p,rr in [(a,r),(b,r2)] for i in range(steps)]
 faces=[tuple(range(steps-1,-1,-1)),tuple(range(steps,2*steps))]+[(i,(i+1)%steps,(i+1)%steps+steps,i+steps) for i in range(steps)]
 poly(n,vs,faces,m,0,cat);setup(n)['sm'][-steps:]=[True]*steps
def signed_area(p):return sum(p[i][0]*p[(i+1)%len(p)][1]-p[(i+1)%len(p)][0]*p[i][1] for i in range(len(p)))*.5
def convex(p):
 return list(p) if signed_area(p)>0 else list(reversed(p))
class Plane:
 # clockwise directed perimeter; local D positive toward room interior.
 def __init__(self,a,b):
  self.a=Vector(a); delta=Vector(b)-self.a;self.u=delta.normalized();self.length=delta.length;self.ins=Vector((self.u.y,-self.u.x));self.yaw=atan2(self.u.y,self.u.x)
 def p(self,u,d,z):return (self.a.x+self.u.x*u+self.ins.x*d,self.a.y+self.u.y*u+self.ins.y*d,z)
 def at(self,x,y):return (Vector((x,y))-self.a).dot(self.u)
def extrude(n,pl,d0,d1,p,m,bev=0,cat=shell,interior=None):
 # local (U,Z) counterclockwise, extrusion into D. Positive U × Z equals rightward inward D.
 p=convex(p);N=len(p)
 def corner_u(u,d):
  if n=='A01_Wall_Shell' and hasattr(pl,'miter'):
   if abs(u)<1e-5:return u+d*pl.miter[0]
   if abs(u-pl.length)<1e-5:return u+d*pl.miter[1]
  return u
 vs=[pl.p(corner_u(u,d),d,z) for d in (d0,d1) for u,z in p]
 faces=[tuple(range(N-1,-1,-1)),tuple(range(N,2*N))]+[(j,(j+1)%N,(j+1)%N+N,j+N) for j in range(N)]
 mm=[m,interior or m]+[m]*N;poly(n,vs,faces,mm,bev,cat)
def plane_box(n,pl,uc,d,z,w,t,h,m,bev=0,cat=shell,interior=None):
 p=[(uc-w*.5,z-h*.5),(uc+w*.5,z-h*.5),(uc+w*.5,z+h*.5),(uc-w*.5,z+h*.5)]
 extrude(n,pl,d-t*.5,d+t*.5,p,m,bev,cat,interior)
def col(n,p,sz,rot=(0,0,0),parent=None):
 k='COL_'+n;box(k,(0,0,0),sz,'JH_Seal',cat=proxies);a=setup(k);a['origin']=p;a['rot']=rot
 if parent:a['parent']=parent
def pcol(n,pl,u,d,z,w,t,h):
 col(n,pl.p(u,d,z),(w,t,h),rot=(0,0,pl.yaw))
def mcol(n,pl,d0,d1,p):
 extrude('MCOL_'+n,pl,d0,d1,p,'JH_Seal',0,proxies)
def rectangle(n,pl,u0,u1,z0,z1,t=.24,mar='JH_Stucco',group='A01_Wall_Shell',coll=True):
 if u1-u0<1e-5 or z1-z0<1e-5:return
 plane_box(group,pl,(u0+u1)/2,t*.5,(z0+z1)/2,u1-u0,t,z1-z0,mar,0,shell,'JH_InteriorWall')
 if coll:pcol('WALL_'+n,pl,(u0+u1)/2,t*.5,(z0+z1)/2,u1-u0,t,z1-z0)
pane_keys=[];door_specs=[];garage_specs=[]
def panel_key(key):
 n='PANE_JESSE_'+key
 assert n not in pane_keys,n;pane_keys.append(n);return n
def pane_rect(key,pl,u0,u1,z0,z1,d=.125,mat='JH_Glass'):
 assert u1>u0 and z1>z0,(key,u0,u1,z0,z1)
 n=panel_key(key);plane_box(n,pl,(u0+u1)/2,d,(z0+z1)/2,u1-u0,.013,z1-z0,mat,0,paneg)
 pcol('PANE_JESSE_'+key,pl,(u0+u1)/2,d,(z0+z1)/2,u1-u0,.032,z1-z0)
def pane_poly(key,pl,p,d=.125):
 n=panel_key(key);extrude(n,pl,d-.0065,d+.0065,p,'JH_Glass',0,paneg)
 extrude('COL_PANE_JESSE_'+key,pl,d-.016,d+.016,p,'JH_Seal',0,proxies)
def frame(n,pl,uc,d,z,w,t,h,coll=False,mat='JH_Trim'):
 plane_box('A10_Window_Frames',pl,uc,d,z,w,t,h,mat,.002,details)
 if coll:pcol('FRAME_'+n,pl,uc,d,z,w,t,h)
def rect_window(key,pl,u,w,lo,hi,cols=2,rows=2,trimstone=False):
 left=u-w*.5;right=u+w*.5;rail=.046
 # Vertical outer jambs are uninterrupted; heads and sills butt precisely
 # BETWEEN the jambs. No stacked coplanar face at frame corners.
 jl=left+.053;jr=right-.053;zb=lo+.053;zt=hi-.053
 for j,uu in enumerate([left,right]):frame(key+'_JAMB'+str(j),pl,uu+(1 if j==0 else -1)*.018,.123,(lo+hi)/2,.070,.16,hi-lo+.034,True)
 for j,z in enumerate([lo,hi]):frame(key+'_RAIL'+str(j),pl,(jl+jr)/2,.123,z+(1 if j==0 else -1)*.018,jr-jl,.16,.070,True)
 verts=[left+.05+(w-.10)*j/cols for j in range(cols+1)]
 levels=[lo+.05+(hi-lo-.1)*k/rows for k in range(rows+1)]
 for j,uu in enumerate(verts[1:-1],1):frame(key+'_V'+str(j),pl,uu,.123,(zb+zt)/2,rail,.145,zt-zb,True)
 # Each horizontal rail is cut to fit its own bay, not laid over the mullions.
 for k,z in enumerate(levels[1:-1],1):
  for j in range(cols):
   a=verts[j]+rail*.5 if j else jl;b=verts[j+1]-rail*.5 if j<cols-1 else jr
   frame(key+'_H'+str(k)+'_B'+str(j),pl,(a+b)/2,.123,z,b-a,.145,rail,True)
 for j in range(cols):
  for k in range(rows):
   # Glazing edges penetrate the solid sash by one millimetre like real seats.
   pane_rect(key+'_C%02d_R%02d'%(j+1,k+1),pl,verts[j]+(.022 if j else .002),verts[j+1]-(.022 if j<cols-1 else .002),levels[k]+(.022 if k else .002),levels[k+1]-(.022 if k<rows-1 else .002))
 plane_box('A11_Exterior_Sills',pl,u,-.034,lo-.045,w+.13,.19,.09,'JH_Trim',.007,details)
 if trimstone:
  for ss in [-1,1]:weathered_jamb(key+'_JAMBSTONE_'+str(ss),pl,u+ss*(w*.5+.095),lo-.03,hi+.09,.15,'JH_Brick')
  plane_box('A12_Stone_Window_Head',pl,u,-.039,hi+.08,w+.32,.105,.15,'JH_Stone',.008,details)
rng=random.Random(479)
def weathered_jamb(key,pl,u,lo,hi,w,material='JH_Brick'):
 # Separate imperfect masonry units; stone courses are geometry not baked lines.
 z=lo;i=0
 while z<hi-.035:
  h=min((.145+rng.random()*.04) if material=='JH_Brick' else (.21+rng.random()*.11),hi-z)
  rr=.014+rng.random()*.028
  p=[(u-w/2+.009,z+.009),(u+w/2-.008,z+.007),(u+w/2+rr*.45,z+h*.6),(u+w/2-.004,z+h-.009),(u-w/2+.006,z+h-.006),(u-w/2-rr*.4,z+h*.40)]
  if h>.026:extrude('A13_Weathered_Masonry',pl,-.108-rng.random()*.022,-.005,p,material,.003,details)
  z+=h;i+=1
def arch_brick(key,pl,u,spring,r,thick=.16,base=None,mat='JH_Brick'):
 pieces=20 if r>.75 else 15
 for j in range(pieces):
  a=j*pi/pieces+.009;b=(j+1)*pi/pieces-.009;re=r+thick+rng.uniform(-.014,.016)
  p=[(u+r*cos(a),spring+r*sin(a)),(u+re*cos(a),spring+re*sin(a)),(u+re*cos(b),spring+re*sin(b)),(u+r*cos(b),spring+r*sin(b))]
  extrude('A14_Radial_Brick_Voussoirs',pl,-.096-rng.random()*.021,.006,p,mat,.002,details)
 if base is not None:
  for s in [-1,1]:weathered_jamb(key+'_SIDE_'+str(s),pl,u+s*(r+thick*.50),base,spring,thick,mat)
def inset_polygon(p,gap=.021):
 p=convex(p);out=[]
 for i,pv in enumerate(p):
  q=Vector(pv);prev=Vector(p[(i-1)%len(p)]);nxt=Vector(p[(i+1)%len(p)])
  a=(q-prev).normalized();b=(nxt-q).normalized()
  na=Vector((-a.y,a.x));nb=Vector((-b.y,b.x));m=(na+nb).normalized()
  move=gap/max(.3,m.dot(na));out.append(tuple(q+move*m))
 return out
def arch_window(key,pl,u,w,lo,spring,cols=4,rows=3):
 r=w/2;top=spring+r;left=u-r;right=u+r;d=.125
 # Square lower set, but the lower set head is the shared spring rail.
 rect_window(key,pl,u,w,lo,spring,cols,rows,False)
 # Shared arched perimeter; radial arch ring in true geometry.
 ring=[(u+r*cos(i*pi/32),spring+r*sin(i*pi/32)) for i in range(33)]
 for j,(a,b) in enumerate(zip(ring,ring[1:])):
  ag=j*pi/32;bg=(j+1)*pi/32
  # The annular rim uses matching radial end faces, no coplanar laps.
  q=[(u+(r-.036)*cos(ag),spring+(r-.036)*sin(ag)),(u+(r+.025)*cos(ag),spring+(r+.025)*sin(ag)),(u+(r+.025)*cos(bg),spring+(r+.025)*sin(bg)),(u+(r-.036)*cos(bg),spring+(r-.036)*sin(bg))]
  extrude('A15_Fanlight_Arch_Perimeter',pl,d-.076,d+.076,q,'JH_Trim',0,details)
  ang=atan2(b[0]-a[0],b[1]-a[1])
  col('FRAME_'+key+'_ARCH_%02d'%j,pl.p((a[0]+b[0])/2,d,(a[1]+b[1])/2),(.065,.15,math.dist(a,b)+.006),rot=(0,ang,pl.yaw))
 # Six radial rays split inner and outer fan by one concentric semicircle.
 rr=r*.40;N=6
 for j in range(1,N):
  a=j*pi/N;p0=pl.p(u,d,spring);p1=pl.p(u+r*cos(a),d,spring+r*sin(a))
  # Spokes meet the concentric sash between two trimmed lengths.
  for ra,rb in [(0,rr-.024),(rr+.024,r-.035)]:
   bar('A16_Fanlight_Spokes',pl.p(u+ra*cos(a),d,spring+ra*sin(a)),pl.p(u+rb*cos(a),d,spring+rb*sin(a)),.132,.037,'JH_Trim',0,details)
  # geometry convex frame collider around actual ray
  col('FRAME_'+key+'_SPOKE'+str(j),pl.p(u+.5*r*cos(a),d,spring+.5*r*sin(a)),(.037,.14,r),rot=(0,atan2(cos(a),sin(a)),pl.yaw))
 for j in range(N):
  a=j*pi/N;b=(j+1)*pi/N
  pa=(u+rr*cos(a),spring+rr*sin(a));pb=(u+rr*cos(b),spring+rr*sin(b))
  # Real segmented ring. End joints are butt joints.
  q=[(u+(rr-.023)*cos(a),spring+(rr-.023)*sin(a)),(u+(rr+.023)*cos(a),spring+(rr+.023)*sin(a)),(u+(rr+.023)*cos(b),spring+(rr+.023)*sin(b)),(u+(rr-.023)*cos(b),spring+(rr-.023)*sin(b))]
  extrude('A16_Fanlight_Spokes',pl,d-.072,d+.072,q,'JH_Trim',0,details)
  col('FRAME_'+key+'_FANRING'+str(j),pl.p((pa[0]+pb[0])/2,d,(pa[1]+pb[1])/2),(.037,.14,math.dist(pa,pb)),rot=(0,atan2(pb[0]-pa[0],pb[1]-pa[1]),pl.yaw))
  inside=inset_polygon([(u,spring),pa,pb],.018)
  outside=inset_polygon([pa]+[(u+r*cos(a+(b-a)*t/5),spring+r*sin(a+(b-a)*t/5)) for t in range(6)]+[pb],.018)
  pane_poly(key+'_FAN_IN_%02d'%(j+1),pl,inside,d)
  pane_poly(key+'_FAN_OUT_%02d'%(j+1),pl,outside,d)
 arch_brick(key,pl,u,spring,r,.16,lo)
def opening_wall(id,pl,a,z0,z1,t=.24,mar='JH_Stucco'):
 # Openings sorted along each real shell edge. Rectangular sections plus the
 # true convex curved spandrel close every visible joint.
 cursor=0
 for i,o in enumerate(sorted(a,key=lambda o:o['u'])):
  u=o['u'];w=o['w'];lo=o['lo'];hi=o['hi'];l=u-w/2;r=u+w/2
  assert l>=cursor-1e-4 and r<=pl.length+1e-4,(id,o,cursor,pl.length)
  rectangle(id+'_LEFT'+str(i),pl,cursor,max(cursor,l),z0,z1,t,mar)
  rectangle(id+'_BASE'+str(i),pl,l,r,z0,lo,t,mar)
  if o['kind'] in ('ARCHWIN','ARCH'):
   radius=w/2;spring=o['spring'];top=spring+radius
   # Split over the curved hole into individually convex true-wall segments.
   steps=32
   pts=[(u+radius*cos(pi-j*pi/steps),spring+radius*sin(pi-j*pi/steps)) for j in range(steps+1)]
   for j,(aa,bb) in enumerate(zip(pts,pts[1:])):
    poly2=[aa,bb,(bb[0],z1),(aa[0],z1)]
    if (z1-max(aa[1],bb[1]))>1e-5:
     extrude('A01_Wall_Shell',pl,0,t,poly2,mar,0,shell,'JH_InteriorWall')
     mcol('ARCHWALL_'+id+'_'+str(i)+'_'+str(j),pl,0,t,poly2)
   if o['kind']=='ARCHWIN':arch_window(o['id'],pl,u,w,lo,spring,o.get('cols',4),o.get('rows',3))
   elif o.get('trim',True):arch_brick(o['id'],pl,u,spring,radius,.16,lo)
  else:
   rectangle(id+'_HEAD'+str(i),pl,l,r,hi,z1,t,mar)
   if o['kind']=='WIN':rect_window(o['id'],pl,u,w,lo,hi,o.get('cols',2),o.get('rows',2),o.get('stone',False))
   if o['kind']=='DOOR':make_door(o['id'],pl,u,w,lo,hi,o.get('flip',False),o.get('glass',False))
   if o['kind']=='FRENCH':
    leafwidth=w/2
    door_trim(o['id'],pl,u,w,lo,hi)
    make_door(o['id']+'_L',pl,u-w*.25,leafwidth,lo,hi,False,True,False)
    make_door(o['id']+'_R',pl,u+w*.25,leafwidth,lo,hi,True,True,False)
  cursor=r
 rectangle(id+'_LAST',pl,cursor,pl.length,z0,z1,t,mar)
def door_trim(id,pl,u,w,lo,hi,mat='JH_Trim'):
 left=u-w/2;right=u+w/2
 # Full-depth installed reveal liners. The head spans OVER the two jambs,
 # whose ends stop at its underside. The linings overlap masonry only in depth.
 zl=lo+.012;zh=hi-.022
 for j,uu in enumerate([left+.005,right-.005]):
  plane_box('A17_Fixed_Door_Liners',pl,uu,.120,(zl+zh)/2,.038,.251,zh-zl,mat,0,details)
  pcol('DOOR_'+id+'_JAMB'+str(j),pl,uu,.120,(zl+zh)/2,.038,.251,zh-zl)
 plane_box('A17_Fixed_Door_Liners',pl,u,.120,hi-.007,w+.028,.251,.030,mat,0,details)
 pcol('DOOR_'+id+'_LINTEL',pl,u,.120,hi-.007,w+.028,.251,.030)
 # Trim casings run on BOTH wall faces, over actual masonry with a
 # proud 18mm profile, and butt below the header rather than overlapping.
 for dd in [-.016,.256]:
  for uu in [left-.018,right+.018]:
   plane_box('A17_Fixed_Door_Casings',pl,uu,dd,(lo+hi)/2,.066,.030,hi-lo,mat,.0018,details)
  plane_box('A17_Fixed_Door_Casings',pl,u,dd,hi+.032,w+.102,.030,.064,mat,.0018,details)
 # Weather stops lie outward of the closed leaf, overlapping its projection
 # without obstructing the swung leaf. No light leaking around the perimeter.
 for uu in [left+.035,right-.035]:
  plane_box('A17_Door_Stops',pl,uu,.058,(zl+zh-.024)/2,.027,.039,zh-.024-zl,mat,.0012,details)
 plane_box('A17_Door_Stops',pl,u,.058,zh-.012,w-.043,.039,.024,mat,.0012,details)
 plane_box('A17_Door_Thresholds',pl,u,.12,lo+.004,w+.045,.29,.012,'JH_Concrete',.003,details)
 pcol('DOOR_'+id+'_THRESHOLD',pl,u,.12,lo+.004,w+.045,.29,.012)
def dframe(dn,name,pt,sz,mat='JH_Wood',phys=True,bev=.004):
 box(dn,pt,sz,mat,bev,doors)

 if phys:col('DOOR_'+name,pt,sz,parent=dn)
def dpane(dn,key,pt,sz):
 n=panel_key(key);box(n,(0,0,0),sz,'JH_Glass',0,paneg);setup(n)['origin']=pt;setup(n)['parent']=dn
 ct=list(sz);ct[1]=max(.03,ct[1]);col('PANE_JESSE_'+key,pt,tuple(ct),parent=dn)
def make_door(id,pl,u,w,lo,hi,flip=False,glazed=False,trim=True):
 if trim:door_trim(id,pl,u,w,lo,hi,'JH_Wood' if id=='FRONT' else 'JH_Trim')
 # All new pedestrian doors have authored closed rest leaf, measured hinge,
 # signed 90-degree swing and moving child pane/physical proxies.
 dn='DOOR_JESSE_'+id;gap=.029;meeting=.003 if glazed and not trim else gap;ww=w-gap-meeting;hh=hi-lo-.047;zbase=lo+.019
 hinge_u=u+w/2-gap if flip else u-w/2+gap
 pos=pl.p(hinge_u,.170,zbase);yaw=pl.yaw+(pi if flip else 0);swing=pi/2 if flip else -pi/2
 inward=1 if flip else -1;leaf_offset=-inward*.055
 if glazed:
  b=.083;bot=.20;top=.095
  for role,x in [('HINGE',b/2),('LATCH',ww-b/2)]:
   dframe(dn,'JESSE_'+id+'_'+role,(x,0,hh*.5),(b,.052,hh),'JH_Trim')
  dframe(dn,'JESSE_'+id+'_BOTTOM',(ww/2,0,bot/2),(ww-2*b,.052,bot),'JH_Trim')
  dframe(dn,'JESSE_'+id+'_TOP',(ww/2,0,hh-top/2),(ww-2*b,.052,top),'JH_Trim')
  lows=[bot+(hh-top-bot)*k/3 for k in range(4)];xs=[b+(ww-2*b)*j/2 for j in range(3)]
  dframe(dn,'JESSE_'+id+'_VERT',(xs[1],0,(bot+hh-top)/2),(.034,.051,hh-top-bot),'JH_Trim')
  for k,z in enumerate(lows[1:-1]):
   for j in range(2):
    a=xs[j]+(.017 if j else 0);q=xs[j+1]-(.017 if j==0 else 0)
    dframe(dn,'JESSE_'+id+'_HORZ'+str(k)+'_B'+str(j),((a+q)/2,0,z),(q-a,.051,.035),'JH_Trim')
  for j in range(2):
   for k in range(3):
    ax=xs[j]+(.016 if j else -.001);bx=xs[j+1]-(.016 if j==0 else -.001)
    az=lows[k]+(.016 if k else -.001);bz=lows[k+1]-(.016 if k<2 else -.001)
    dpane(dn,id+'_C%02d_R%02d'%(j+1,k+1),((ax+bx)/2,0,(az+bz)/2),(bx-ax,.012,bz-az))
 else:
  dframe(dn,'JESSE_'+id+'_LEAF',(ww/2,0,hh/2),(ww,.068,hh),'JH_Wood',True,.006)
  # Spanish style stained inset vertical fields, stiles and cross panel mouldings,
  # mirrored on both visible faces, subtle pale/satin hardware.
  for s in [-1,1]:
   for dz,h in [(hh*.28,hh*.41),(hh*.75,hh*.36)]:
    # Separate raised panels have restrained moulded relief and a definite
    # buried rear face. Nothing lies exactly on the base door face.
    for x in [ww*.28,ww*.72]:
     box(dn,(x,s*.037,dz),(ww*.32,.019,h),'JH_Wood',.007,doors)
     box(dn,(x,s*.046,dz),(ww*.26,.012,h-.064),'JH_Wood',.005,doors)
 for s in [-1,1]:
  cyl(dn,(ww-.088,0,.98),(ww-.088,s*.078,.98),.017,'JH_Metal',12,doors)
  cyl(dn,(ww-.088,s*.078,.98),(ww-.088,s*.108,.98),.037,'JH_Metal',14,doors)
 # A slim overlapping meeting stile on one French leaf screens the
 # centre crack. Non-structural rubber lip (not a barrier to the other leaf).
 if glazed and not trim and flip:
  box(dn,(ww+.001,-inward*.033,hh/2),(.026,.016,hh-.016),'JH_Seal',.001,doors)
 # Move the leaf and its exact child pane/frame proxies behind the hinge axis.
 # It then swings INWARD clear of the actual jamb through the full 90 degrees.
 rec=setup(dn);rec['v']=[(x,y+leaf_offset,z) for x,y,z in rec['v']]
 for child in list(batch.values()):
  if child.get('parent')==dn:
   x,y,z=child['origin'];child['origin']=(x,y+leaf_offset,z)
 for z in [.23,hh-.24]:
  cyl(dn,(0,0,z-.045),(0,0,z+.045),.016,'JH_Metal',12,doors)
  box(dn,(.021,leaf_offset+inward*.029,z),(.047,.014,.078),'JH_Metal',.002,doors)
 rec['origin']=pos;rec['rot']=(0,0,yaw);door_specs.append((id,dn,swing))
def win(id,c,w,lo,hi,cols=2,rows=2,stone=False):return dict(id=id,c=c,w=w,lo=lo,hi=hi,kind='WIN',cols=cols,rows=rows,stone=stone)
def awin(id,c,w,lo,spring,cols=4,rows=3):return dict(id=id,c=c,w=w,lo=lo,hi=spring+w/2,spring=spring,kind='ARCHWIN',cols=cols,rows=rows)
def ped(id,c,w,lo,hi,flip=False,glass=False):return dict(id=id,c=c,w=w,lo=lo,hi=hi,kind='DOOR',flip=flip,glass=glass)
def french(id,c,w,lo,hi):return dict(id=id,c=c,w=w,lo=lo,hi=hi,kind='FRENCH')
def passage(id,c,w,lo,spring,trim=True):return dict(id=id,c=c,w=w,lo=lo,hi=spring+w/2,spring=spring,kind='ARCH',trim=trim)
# Exact miter data at every corner of the two dimensioned polygons.
MITER={}
def ring_miters(ids,p):
 for i,id in enumerate(ids):
  a=Vector(p[i]);b=Vector(p[(i+1)%len(p)]);prev=Vector(p[i-1]);nxt=Vector(p[(i+2)%len(p)])
  u=(b-a).normalized();v=(a-prev).normalized();w=(nxt-b).normalized()
  cs=v.x*u.y-v.y*u.x;ce=u.x*w.y-u.y*w.x
  MITER[id]=(-1 if cs>0 else 1 if cs<0 else 0,1 if ce>0 else -1 if ce<0 else 0)
ring_miters(['B1_REAR','B1_REAR_E','B1_KITCHEN_RETURN','B1_KITCHEN_E','B1_KITCHEN_S','B1_TOWER_E','B1_TOWER_S','B1_TOWER_W','B1_LIVING_S','B1_LIVING_W','B1_JOG','B1_FAMILY_W'],
[(-6.86,10.85),(6.76,10.85),(6.76,6.39),(9.26,6.39),(9.26,.10),(6.76,.10),(6.76,-3.48),(2.20,-3.48),(2.20,0),(-6.08,0),(-6.08,4.50),(-6.86,4.50)])
ring_miters(['B2_REAR','B2_REAR_E','B2_E_JOG','B2_BAY_E1','B2_BAY_BACK','B2_BAY_OUT','B2_BAY_FRONT','B2_BAY_E2','B2_E_FRONT','B2_TOWER_E','B2_TOWER_S','B2_TOWER_W','B2_WING_FRONT','B2_TOWER_WEST'],
[(-9.35,10.85),(6.76,10.85),(6.76,4.50),(9.38,4.50),(9.38,3.54),(10.02,3.54),(10.02,.87),(9.38,.87),(9.38,.10),(6.76,.10),(6.76,-3.48),(2.20,-3.48),(2.20,4.50),(-9.35,4.50)])
ring_miters(['GARAGE_N','GARAGE_E','GARAGE_S','GARAGE_W'],[(12.,3.76),(18.30,3.76),(18.30,-3.2),(12.,-3.2)])
MITER.update({'PORCH_FRONT':(0,-1),'PORCH_WEST':(1,0),'SIDE_UPPER_PORCH':(1,-1),'SIDE_PORCH_RETURN':(0,-1),'SIDE_PORCH_REAR_RETURN':(1,0)})

def wall(id,a,b,z0,z1,ops=(),t=.24,mat='JH_Stucco'):
 pl=Plane(a,b);pl.miter=MITER.get(id,(0,0));horizontal=abs(a[1]-b[1])<.001
 oo=[]
 for o in ops:
  v=dict(o);v['u']=pl.at(o['c'] if horizontal else a[0],a[1] if horizontal else o['c']);oo.append(v)
 opening_wall(id,pl,oo,z0,z1,t,mat)
 return pl
ground=-.045;main=.77;living=.32;upper=3.80;upperWallBase=3.775;uCeil=6.52
# MAIN LEVEL; dimensioned, stepped plan. All exterior openings correspond to
# visible architecture and provided plan, including rear/laundry/kitchen.
wall('B1_REAR',(-6.86,10.85),(6.76,10.85),ground,upperWallBase,[
 win('FAMILY_N1',-4.56,1.10,1.70,2.88),win('FAMILY_N2',-2.94,1.10,1.70,2.88),win('FAMILY_N3',-1.25,1.10,1.70,2.88),
 ped('LAUNDRY_REAR',2.25,.98,main,2.88),win('LAUNDRY_N',5.05,.94,1.75,2.78)])
wall('B1_REAR_E',(6.76,10.85),(6.76,6.39),ground,upperWallBase,[win('LAUNDRY_E',9.32,.93,1.72,2.82),win('BATH_E',7.0,.62,2.10,2.85,1,1)])
wall('B1_KITCHEN_RETURN',(6.76,6.39),(9.26,6.39),ground,upperWallBase,[ped('KITCHEN_SIDE',7.65,.94,main,2.89,True)])
wall('B1_KITCHEN_E',(9.26,6.39),(9.26,.10),ground,upperWallBase,[win('KITCHEN_E1',4.55,1.15,1.77,2.85),win('KITCHEN_E2',1.53,1.12,1.66,2.84)])
wall('B1_KITCHEN_S',(9.26,.10),(6.76,.10),ground,upperWallBase,[win('KITCHEN_S',8.00,1.04,1.72,2.82)])
wall('B1_TOWER_E',(6.76,.10),(6.76,-3.48),ground,upperWallBase,[win('DINING_E',-1.57,1.08,1.47,2.71,2,2)])
wall('B1_TOWER_S',(6.76,-3.48),(2.20,-3.48),ground,upperWallBase,[win('DINING_TOWER_S',4.48,1.80,1.24,2.83,3,3,True)])
wall('B1_TOWER_W',(2.20,-3.48),(2.20,0),ground,upperWallBase,[])
wall('B1_LIVING_S',(2.20,0),(-6.08,0),ground,3.58,[ped('FRONT',-4.87,1.10,living,2.43,True),win('LIVING_S',-2.33,1.65,1.05,2.52,3,2)])
wall('B1_LIVING_W',(-6.08,0),(-6.08,4.50),ground,3.58,[awin('LIVING_W_ARCH',2.10,1.82,.80,2.55,4,3)])
wall('B1_JOG',(-6.08,4.50),(-6.86,4.50),ground,upperWallBase,[])
wall('B1_FAMILY_W',(-6.86,4.50),(-6.86,10.85),ground,upperWallBase,[french('FAMILY_A',7.30,1.52,main,2.91),french('FAMILY_B',9.46,1.52,main,2.91)])
# UPPER LEVEL shape; no floor/solid envelope is built in lowered vaulted living.
wall('B2_REAR',(-9.35,10.85),(6.76,10.85),upperWallBase,uCeil,[
 win('MASTER_N1',-4.28,1.17,4.55,5.75),win('MASTER_N2',-1.78,1.02,4.65,5.75),win('BED_N1',2.73,1.03,4.58,5.78),win('BED_N2',4.91,1.12,4.58,5.78)])
wall('B2_REAR_E',(6.76,10.85),(6.76,4.50),upperWallBase,uCeil,[win('BED_REAR_E',8.59,1.12,4.55,5.80),win('BATH_UP_E',5.64,.63,4.99,5.79,1,1)])
wall('B2_E_JOG',(6.76,4.50),(9.38,4.50),upperWallBase,uCeil,[])
wall('B2_BAY_E1',(9.38,4.50),(9.38,3.54),upperWallBase,uCeil,[])
wall('B2_BAY_BACK',(9.38,3.54),(10.02,3.54),upperWallBase,uCeil,[])
wall('B2_BAY_OUT',(10.02,3.54),(10.02,.87),upperWallBase,uCeil,[win('BED_BAY_E',2.20,1.45,4.56,5.81,3,2)])
wall('B2_BAY_FRONT',(10.02,.87),(9.38,.87),upperWallBase,uCeil,[])
wall('B2_BAY_E2',(9.38,.87),(9.38,.10),upperWallBase,uCeil,[])
wall('B2_E_FRONT',(9.38,.10),(6.76,.10),upperWallBase,uCeil,[win('BED_SIDE_S',8.02,1.02,4.65,5.81)])
wall('B2_TOWER_E',(6.76,.10),(6.76,-3.48),upperWallBase,uCeil,[])
wall('B2_TOWER_S',(6.76,-3.48),(2.20,-3.48),upperWallBase,uCeil,[win('TOWER_S',4.48,.96,4.65,5.96,2,3)])
wall('B2_TOWER_W',(2.20,-3.48),(2.20,4.50),upperWallBase,uCeil,[win('TOWER_W1',-1.94,.97,4.65,5.86),win('TOWER_W2',.96,.97,4.65,5.86)])
wall('B2_WING_FRONT',(2.20,4.50),(-9.35,4.50),upperWallBase,uCeil,[win('WING_CLERESTORY_1',-.54,.83,5.41,6.01,2,1),win('WING_CLERESTORY_2',-4.16,.85,5.41,6.01,2,1)])
wall('B2_TOWER_WEST',(-9.35,4.50),(-9.35,10.85),upperWallBase,uCeil,[win('MASTER_W1',6.10,.87,4.55,5.72,2,3),win('MASTER_W2',9.32,1.18,4.48,5.77,2,3)])
# Hermetic porch support arches at true exterior coordinates. Separate stone
# faces on wide piers, handmade radial brick voussoirs follow each opening.
def clip_half(poly,n,k):
 out=[]
 for i,a in enumerate(poly):
  b=poly[(i+1)%len(poly)];a=Vector(a);b=Vector(b);da=a.dot(n)-k;db=b.dot(n)-k
  if da<=1e-8:out.append(tuple(a))
  if (da<=0)!=(db<=0):
   t=da/(da-db);out.append(tuple(a+(b-a)*t))
 return out
def stone_pier(pl,u0,u1,z0,z1):
 width=u1-u0
 if width<.10:return
 # Irregular clipped Voronoi stones, varied courses/depth. Each stone is
 # individual Colorado sandstone rubble, NOT a repeating brick grid.
 dx=.28;dz=.30;nx=max(1,round(width/dx));nz=max(2,round((z1-z0)/dz))
 sites=[]
 for j in range(nz):
  for i in range(nx):
   x=u0+width*(i+.5)/nx+rng.uniform(-.26,.26)*width/nx
   z=z0+(z1-z0)*(j+.5)/nz+rng.uniform(-.30,.30)*(z1-z0)/nz
   sites.append(Vector((x,z)))
 for i,p in enumerate(sites):
  cell=[(u0,z0),(u1,z0),(u1,z1),(u0,z1)]
  for j,q in enumerate(sites):
   if i==j:continue
   n=q-p;k=(q.length_squared-p.length_squared)*.5
   cell=clip_half(cell,n,k)
   if len(cell)<3:break
  if len(cell)<3 or abs(signed_area(cell))<.003:continue
  c=sum(map(Vector,cell),Vector((0,0)))/len(cell);scale=rng.uniform(.85,.93)
  cell=[tuple(c+(Vector(v)-c)*scale) for v in cell]
  # Stone faces have gently asymmetric shoulders and different proud depths.
  extrude('A18_Individual_Fieldstones',pl,-.090-rng.uniform(.00,.065),-.004,cell,'JH_Stone',0,details)

front=wall('PORCH_FRONT',(2.20,-3.10),(-6.08,-3.10),living,2.88,[passage('PORCH_FRONT_C',.82,1.90,living,1.65),passage('PORCH_FRONT_B',-1.94,1.90,living,1.65),passage('PORCH_FRONT_A',-4.70,1.90,living,1.65)],.33)
# Side arch serves the address-number/arched window photo at the original entry.
west=wall('PORCH_WEST',(-6.08,-3.10),(-6.08,0),living,2.88,[passage('PORCH_SIDE_ENTRY',-1.55,1.91,living,1.65)],.33)
# Under upper master wing, two actual walk-through tall side porch arches.
sideporch=wall('SIDE_UPPER_PORCH',(-9.35,4.50),(-9.35,10.85),main,upperWallBase,[passage('UPPER_PORCH_A',6.08,1.78,main,2.48),passage('UPPER_PORCH_B',9.23,1.78,main,2.48)],.30)
for pl,vals,lo,hi in [(front,[.0,.45,2.31,3.21,5.07,5.97,7.83,8.28],living,2.83),(west,[0,.58,2.51,3.10],living,2.82),(sideporch,[0,.69,2.47,3.83,5.61,6.35],main,3.75)]:
 # list pairs around openings; preserve exact actual visible apertures
 for a,b in zip(vals[::2],vals[1::2]):stone_pier(pl,a,b,lo,hi)
# Porch ends have return piers, not open roof floating in space.
wall('SIDE_PORCH_RETURN',(-6.86,4.50),(-9.35,4.50),main,upperWallBase,[passage('SIDE_PORCH_RETURN_OPEN',-8.10,1.32,main,2.32)],.25)
wall('SIDE_PORCH_REAR_RETURN',(-9.35,10.85),(-6.86,10.85),main,upperWallBase,[],.25)
# Porch terra-cotta paving and entry steps: physical step rises from actual grade.
def floor_box(n,centre,sz,mat,coll=True):
 box(n,centre,sz,mat,.006,shell)
 if coll:col(n,centre,sz)
floor_box('A20_Front_Porch_Slab',(-1.94,-1.55,(ground+living)/2),(8.28,3.10,living-ground),'JH_Tile')
floor_box('A21_Side_Porch_Slab',(-8.105,7.675,(ground+main)/2),(2.49,6.35,main-ground),'JH_Tile')
# Raised side veranda from grade: front portion walkway and steps lower.
for i,(y,w,z) in enumerate([(-3.45,2.00,.139),(-3.20,2.00,.32)]):
 floor_box('A22_Porch_Front_Step'+str(i),(-4.70,y,(ground+z)/2),(w,.34,z-ground),'JH_Brick')
for i,(x,z) in enumerate([(-6.49,.139),(-6.23,.32)]):
 floor_box('A23_Porch_Side_Step'+str(i),(x,-1.55,(ground+z)/2),(.34,2.02,z-ground),'JH_Brick')
# Side family porch grade stepped up to .77 from garden, outside actual doors.
for i in range(4):
 z=ground+(i+1)*(main-ground)/4;x=-10.31+i*.25
 floor_box('A24_FamilyVeranda_Step'+str(i),(x,6.10,(ground+z)/2),(.30,1.82,z-ground),'JH_Brick')
# Actual access from garden grade to both main-level rear doors, whose
# threshold is +.77m. Five 163mm risers including the top landing, 280mm treads.
# Kept independent of gameplay door and glazing assemblies.
for id,x,y,w in [('Laundry',2.25,10.85,1.44),('Kitchen',7.65,6.39,1.34)]:
 rise=(main-ground)/5
 floor_box('A26_Rear_'+id+'_Landing',(x,y+.30,(ground+main)/2),(w,.60,main-ground),'JH_Concrete')
 for j in range(1,5):
  z=main-j*rise
  floor_box('A26_Rear_'+id+'_Step'+str(j),(x,y+.60+(j-.5)*.28,(ground+z)/2),(w,.28,z-ground),'JH_Brick')

# Detached double garage; actual apertures and two independently liftable
# solid up-and-over leaves. Interior slab/fixtures furnished separately.
GY=-3.20;GX0=12.;GX1=18.30;GB=3.76;gTop=2.84
wall('GARAGE_N',(GX0,GB),(GX1,GB),ground,gTop,[win('GARAGE_REAR',15.15,1.08,1.44,2.38,2,2)])
wall('GARAGE_E',(GX1,GB),(GX1,GY),ground,gTop,[])
wall('GARAGE_W',(GX0,GY),(GX0,GB),ground,gTop,[ped('GARAGE_SIDE',2.96,.94,ground+.055,2.17,True),win('GARAGE_W',.45,.82,1.52,2.41,2,2)])
gp=Plane((GX1,GY),(GX0,GY));gp.miter=MITER['GARAGE_S']
# Front wall decomposed around two true unobstructed door openings.
for i,(l,r) in enumerate([(12,12.28),(14.88,15.42),(18.02,18.3)]):
 uc=gp.at((l+r)*.5,GY);rectangle('GARAGE_FRONT_PIER'+str(i),gp,uc-(r-l)/2,uc+(r-l)/2,ground,gTop,.24)
for id,left,right in [('MAIN',12.28,14.88),('SECOND',15.42,18.02)]:
 xc=(left+right)*.5;u=gp.at(xc,GY);w=right-left;top=2.30
 rectangle('GARAGE_HEADER_'+id,gp,u-w/2,u+w/2,top,gTop,.24)
 # Installed jambs and head fit the door with real dark weather seals.
 # Reveal liner collapses the old 21mm daylight to a few mm; exterior
 # rubber stop overlaps panel projection only on the outward side.
 for ss in [-1,1]:
  xx=u+ss*(w/2-.004)
  plane_box('A25_Garage_Opening_Trim',gp,xx,.095,(ground+top-.016)/2,.024,.219,top-.016-ground,'JH_Wood',0,details)
  pcol('GARAGE_JAMB_'+id+str(ss),gp,xx,.095,(ground+top-.016)/2,.024,.219,top-.016-ground)
  xx=u+ss*(w/2-.024)
  plane_box('A25_Garage_Seal',gp,xx,.031,(ground+top-.031)/2,.028,.026,top-.031-ground,'JH_Seal',0,details)
 pivot=top-.050
 # Fixed header valance sits outside the path of the pivoting panel; its
 # top clear opening still exceeds 2.20m with the leaf raised.
 plane_box('A25_Garage_Opening_Trim',gp,u,.016,(top+pivot)/2,w+.020,.046,top-pivot,'JH_Wood',0,details)
 pcol('GARAGE_HEADER_TRIM_'+id,gp,u,.016,(top+pivot)/2,w+.020,.046,top-pivot)
 plane_box('A25_Garage_Seal',gp,u,.033,pivot-.007,w-.032,.022,.018,'JH_Seal',0,details)
 # Root is top-centre, closed leaf descends -Z. +90 local X lifts inward +Y.
 dn='GARAGE_JESSE_'+id;h=pivot-(ground+.010);ww=w-.042
 box(dn,(0,0,-h/2),(ww,.092,h),'JH_GarageDoor',.006,doors)
 box(dn,(0,0,-h+.001),(ww,.10,.018),'JH_Seal',0,doors)
 col('GARAGE_JESSE_'+id+'_LEAF',(0,0,-h/2),(ww,.092,h),parent=dn)
 # Distinct six raised panels, no intersecting decorative rails.
 for k in range(3):
  x=(k-1)*ww*.29
  for z in [-h*.26,-h*.72]:
   box(dn,(x,-.052,z),(ww*.245,.021,h*.335),'JH_GarageDoor',.007,doors)
   box(dn,(x,-.065,z),(ww*.205,.016,h*.285),'JH_Wood',.004,doors)
 for z in [-.11,-h*.5,-h+.11]:
  box(dn,(0,-.060,z),(ww-.11,.021,.065),'JH_Wood',.003,doors)
 for y in [-.102,.102]:cyl(dn,(-.13,y,-h+.22),(.13,y,-h+.22),.018,'JH_Metal',12,doors)
 rec=setup(dn);rec['origin']=(xc,GY+.10,pivot);garage_specs.append((id,dn,pi/2))
# Low decorative fieldstone apron below the house's corner-window turret.
def simple_gable(name,pl,u0,u1,eave,ridge,mat='JH_Stucco'):
 p=[(u0,eave),(u1,eave),((u0+u1)/2,ridge)]
 extrude('A31_Gable_Walls',pl,0,.24,p,mat,0,shell,'JH_InteriorWall')
 mcol('GABLE_'+name,pl,0,.24,p)
# Sloping end walls close the high-vaulted living roof, tall master wing,
# dining/bedroom projection and detached garage. Not a standard white cube.
livingend=Plane((-6.08,0),(-6.08,4.50))
pp=[(0,3.58),(4.50,3.58),(4.50,3.66),(2.17,4.62),(0,3.91)]
extrude('A31_Gable_Walls',livingend,0,.24,pp,'JH_Stucco',0,shell,'JH_InteriorWall');mcol('LIVING_W_GABLE',livingend,0,.24,pp)
porchend=Plane((-6.08,-3.10),(-6.08,0))
pp=[(0,2.88),(3.10,2.88),(3.10,3.91),(0,2.89)]
extrude('A31_Gable_Walls',porchend,0,.33,pp,'JH_Stucco',0,shell,'JH_InteriorWall');mcol('PORCH_W_GABLE',porchend,0,.33,pp)
simple_gable('REAR_W',Plane((-9.35,4.50),(-9.35,10.85)),0,6.35,uCeil,7.57)
simple_gable('REAR_E',Plane((6.76,10.85),(6.76,4.50)),0,6.35,uCeil,7.57)
simple_gable('TOWER_S',Plane((6.76,-3.48),(2.20,-3.48)),0,4.56,uCeil,7.54)
simple_gable('GARAGE_S',gp,0,GX1-GX0,gTop,3.80)
simple_gable('GARAGE_N',Plane((GX0,GB),(GX1,GB)),0,GX1-GX0,gTop,3.80)
# Distinct diamond lattice vents under gable ridges. Dark recess with real
# rotated wood/ceramic grille, not a flat letter decal.
def diamond(key,pl,u,z,size=.24):
 p=[(u,z-size),(u+size,z),(u,z+size),(u-size,z)]
 extrude('A32_Diamond_Gable_Vents',pl,-.034,.004,p,'JH_Diamond',.002,details)
 for a,b in zip(p,p[1:]+p[:1]):bar('A32_Diamond_Gable_Vents',pl.p(a[0],-.047,a[1]),pl.p(b[0],-.047,b[1]),.035,.035,'JH_Wood',0,details)
 for q in [-.10,0,.10]:
  h=size-abs(q)-.012
  if h>.01:bar('A32_Diamond_Gable_Vents',pl.p(u+q,-.063,z-h),pl.p(u+q,-.063,z+h),.025,.021,'JH_Wood',0,details)
diamond('TOWER',Plane((6.76,-3.48),(2.20,-3.48)),2.28,6.82,.20)
diamond('MASTER',Plane((-9.35,4.50),(-9.35,10.85)),3.175,6.87,.21)
diamond('GARAGE',gp,3.15,3.39,.18)
# Small Spanish iron balcony/guard and real tiled eyebrow above dining tower
# front window, with curved wrought supports on the outer face.
for x in [3.49,5.47]:
 for z in [1.18,1.68]:
  box('A33_Dining_Iron_Guard_Anchors',(x,-3.491,z),(.102,.054,.096),'JH_Metal',.004,details)
  bar('A33_Dining_Iron_Guard_Anchors',(x,-3.510,z),(x,-3.77,z),.040,.038,'JH_Metal',.003,details)
  for xx in [x-.030,x+.030]:cyl('Detail_Dining_Iron_Guard_Bolts',(xx,-3.519,z),(xx,-3.535,z),.009,'JH_Metal',8,details)
 bar('A33_Dining_Iron_Guard',(x,-3.77,1.15),(x,-3.77,1.70),.035,.035,'JH_Metal',.002)
for z in [1.18,1.68]:bar('A33_Dining_Iron_Guard',(3.46,-3.77,z),(5.50,-3.77,z),.031,.039,'JH_Metal',.002)
for k in range(10):
 x=3.56+k*.20
 cyl('A33_Dining_Iron_Guard',(x,-3.77,1.18),(x,-3.77,1.68),.018,'JH_Metal',10)
for x in [3.48,5.48]:
 # Mounting plate crosses the wall face and embeds into actual masonry.
 box('A34_Dining_Window_Awning_Mount',(x,-3.487,2.76),(.095,.038,.193),'JH_Metal',.003,details)
 bar('A34_Dining_Window_Awning_Bracket',(x,-3.475,2.79),(x,-3.95,2.91),.040,.047,'JH_Metal',.002)
 # Connect both termini of the forged scroll to its structural bracket.
 bar('A34_Dining_Window_Awning_Bracket',(x,-3.79,2.71),(x,-3.79,2.870),.026,.028,'JH_Metal',.002)
 bar('A34_Dining_Window_Awning_Bracket',(x,-3.475,2.71),(x,-3.53,2.71),.026,.028,'JH_Metal',.002)
 for j in range(10):
  a=j*pi/9;b=(j+1)*pi/9
  bar('A34_Dining_Window_Awning_Bracket',(x,-3.66-.13*cos(a),2.71-.13*sin(a)),(x,-3.66-.13*cos(b),2.71-.13*sin(b)),.024,.027,'JH_Metal')
# Authentic terra-cotta barrel-tile roofs. A continuous opaque waterproof

# structural base with real hand-laid overlapping curved clay tiles. Main
# roof surfaces intersect by valley rule rather than floating over rooms.
faces_roof=[];ridge_specs=[]
def roofplane(name,e0,e1,r0,r1,group):
 a=Vector(e0);b=Vector(e1);c=Vector(r0);d=Vector(r1);u=(b-a).normalized();v=(c-a).normalized()
 nr=u.cross(v).normalized()
 if nr.z<0:nr=-nr
 faces_roof.append(dict(name=name,a=a,b=b,c=c,d=d,u=u,v=v,n=nr,W=(b-a).length,H=(c-a).length,group=group))
def gable_x(name,x0,x1,y0,y1,eave,ridge):
 mid=(y0+y1)/2
 roofplane(name+'_S',(x0,y0,eave),(x1,y0,eave),(x0,mid,ridge),(x1,mid,ridge),name)
 roofplane(name+'_N',(x0,y1,eave),(x1,y1,eave),(x0,mid,ridge),(x1,mid,ridge),name)
 ridge_specs.append((name,(x0,mid,ridge),(x1,mid,ridge)))
def gable_y(name,x0,x1,y0,y1,eave,ridge):
 mid=(x0+x1)/2
 roofplane(name+'_W',(x0,y0,eave),(x0,y1,eave),(mid,y0,ridge),(mid,y1,ridge),name)
 roofplane(name+'_E',(x1,y0,eave),(x1,y1,eave),(mid,y0,ridge),(mid,y1,ridge),name)
 ridge_specs.append((name,(mid,y0,ridge),(mid,y1,ridge)))
gable_x('Rear_Wing',-9.62,7.04,4.26,11.12,6.56,7.66)
gable_y('Front_Tower',1.96,7.00,-3.76,7.64,6.57,7.64)
# Continuous single south slope from living ridge across veranda eave,
# with separate north slope. This removes the false stepped roof seen in
# the first shell test. Interior vaulted plaster ceiling remains unchanged.
roofplane('Vaulted_Living_S',(-6.35,-3.35,2.90),(2.22,-3.35,2.90),(-6.35,2.17,4.70),(2.22,2.17,4.70),'Vaulted_Living')
roofplane('Vaulted_Living_N',(-6.35,4.52,3.77),(2.22,4.52,3.77),(-6.35,2.17,4.70),(2.22,2.17,4.70),'Vaulted_Living')
ridge_specs.append(('Vaulted_Living',(-6.35,2.17,4.70),(2.22,2.17,4.70)))

# Lower kitchen return roof, east bedroom side shed and little bay roof.
roofplane('Kitchen_Return',(6.74,6.67,3.72),(9.51,6.67,3.72),(6.74,4.48,4.16),(9.51,4.48,4.16),'Kitchen')
roofplane('East_Upper_Wing',(9.66,-.16,6.57),(9.66,4.65,6.57),(6.60,-.16,7.19),(6.60,4.65,7.19),'Wing')
roofplane('East_Bay',(10.20,.61,6.55),(10.20,3.81,6.55),(9.44,.61,6.70),(9.44,3.81,6.70),'WingBay')
gable_y('Detached_Garage',11.77,18.53,-3.47,4.02,2.92,3.90)
roofplane('Dining_Eyebrow',(3.40,-4.06,2.89),(5.56,-4.06,2.89),(3.40,-3.43,3.08),(5.56,-3.43,3.08),'Eyebrow')
def world_at(f,u,v,z=0):return f['a']+f['u']*u+f['v']*v+f['n']*z
def surface_z_at(f,p):
 # Plan inverse; roof horizontal basis U and projection of downslope V.
 p=Vector(p)-f['a'];u=p.dot(f['u']);vx=Vector((f['v'].x,f['v'].y,0));v=Vector((p.x,p.y,0)).dot(vx)/vx.length_squared
 if -1e-4<=u<=f['W']+1e-4 and -1e-4<=v<=f['H']+1e-4:return world_at(f,u,v).z
def visible_tile(f,p):
 for other in faces_roof:
  if other==f or other['group']==f['group']:continue
  # Only planes forming intersecting major slopes; far high roofs do not
  # delete porch/eyebrow roofs beneath a legitimate projection.
  z=surface_z_at(other,p)
  if z is not None and .027<z-p.z<1.6:return False
 return True
def roofbase(f):
 a,b,c,d=f['a'],f['b'],f['c'],f['d'];n=f['n']
 vs=[tuple(p) for p in (a,b,d,c,a-n*.135,b-n*.135,d-n*.135,c-n*.135)]
 # reverse if required by face orientation.
 ring=[0,1,2,3]
 if (b-a).cross(c-a).dot(n)<0:ring=list(reversed(ring))
 fs=[tuple(ring),tuple(i+4 for i in reversed(ring))]+[(ring[(i+1)%4],ring[i],ring[i]+4,ring[(i+1)%4]+4) for i in range(4)]
 poly('A35_Roof_Structure',vs,fs,'JH_RoofMortar',0,roof)
 # Exact convex roof plate shape; collider not render.
 poly('MCOL_ROOF_'+f['name'],vs,fs,'JH_Seal',0,proxies)
def tile(f,u,v,w,l,seed):
 # clay tile profile: raised cap with depressed channels at both ends.
 rr=random.Random(seed);vv=[0,l];N=6;lift=0.010+rr.uniform(.000,.009)
 vs=[]
 for row in vv:
  for i in range(N+1):
   q=i/N;x=u+w*q;z=lift+.087*sin(pi*q)**.84+(row/l)*.014
   vs.append(tuple(world_at(f,x,v+row,z)))
 S=N+1
 fs=[(i,i+1,S+i+1,S+i) for i in range(N)]
 # Apparent scalloped tile lips are actual thickness at eave and course edge.
 for row in vv:
  for i in range(N+1):
   q=i/N;x=u+w*q;z=lift+.087*sin(pi*q)**.84+(row/l)*.014-.018
   vs.append(tuple(world_at(f,x,v+row,z)))
 for i in range(N):
  fs.append((i,2*S+i,2*S+i+1,i+1));fs.append((S+i,S+i+1,3*S+i+1,3*S+i))
  fs.append((2*S+i,3*S+i,3*S+i+1,2*S+i+1))
 fs.extend([(0,S,3*S,2*S),(N,2*S+N,3*S+N,S+N)])
 if f['u'].cross(f['v']).dot(f['n'])<0:fs=[tuple(reversed(a)) for a in fs]
 poly('RoofTile_'+f['group'],vs,fs,'JH_RoofTile',0,roof,True)
UPPER_OUTLINE=[(-9.35,10.85),(6.76,10.85),(6.76,4.50),(9.38,4.50),(9.38,3.54),(10.02,3.54),(10.02,.87),(9.38,.87),(9.38,.10),(6.76,.10),(6.76,-3.48),(2.20,-3.48),(2.20,4.50),(-9.35,4.50)]
def point_inside_outline(x,y,p):
 inside=False
 for (a,b),(c,d) in zip(p,p[1:]+p[:1]):
  if (b>y)!=(d>y) and x<(c-a)*(y-b)/(d-b)+a:inside=not inside
 return inside
def inhabited_upper(x,y):
 if not point_inside_outline(x,y,UPPER_OUTLINE):return False
 q=Vector((x,y));edge=1e9
 for a,b in zip(UPPER_OUTLINE,UPPER_OUTLINE[1:]+UPPER_OUTLINE[:1]):
  a,b=Vector(a),Vector(b);d=b-a;t=max(0,min(1,(q-a).dot(d)/d.length_squared))
  edge=min(edge,(q-a-t*d).length)
 return edge>.12
def exposes_eave(f,u):
 if f['group'] not in ('Rear_Wing','Front_Tower','Wing','WingBay'):return True
 # Reject an eave if its lowest trim would land inside an inhabited room;
 # two samples include the projecting rafter's far end.
 return not any(inhabited_upper(q.x,q.y) for q in (world_at(f,u,.02),world_at(f,u,.20)))
for ix,f in enumerate(faces_roof):
 roofbase(f);rows=max(1,math.ceil(f['H']/.32));pitch=f['W']/max(1,round(f['W']/.244))
 for j in range(rows):
  v=j*f['H']/rows;length=min(.39,f['H']-v+.045)
  for k in range(round(f['W']/pitch)):
   u=k*pitch;w=pitch+.018
   if visible_tile(f,world_at(f,u+w*.5,v+length*.5,.04)):tile(f,u-.009,v,w,length,ix*99999+j*441+k)
 # Eave fascia and actual exposed rafter tails; no hovering roof tiles.
 # Emit continuous facade segments only along exposed eaves; the hidden
 # intersecting eave never runs across the inhabited ceiling.
 nn=max(1,math.ceil(f['W']/.075));run=None
 for jj in range(nn+1):
  visible=jj<nn and exposes_eave(f,(jj+.5)*f['W']/nn)
  if visible and run is None:run=jj
  if not visible and run is not None:
   a=world_at(f,run*f['W']/nn,0)-Vector((0,0,.095));b=world_at(f,jj*f['W']/nn,0)-Vector((0,0,.095))
   bar('A36_Eave_Fascias',a,b,.12,.135,'JH_Wood',.004,roof);run=None
 for j in range(max(2,round(f['W']/.43))):
  u=(j+.5)*f['W']/max(2,round(f['W']/.43));p=world_at(f,u,.02,-.135);q=world_at(f,u,.28,-.152)
  if exposes_eave(f,u) and (f['group'] not in ('Rear_Wing','Front_Tower','Wing','WingBay') or not inhabited_upper(q.x,q.y)):
   bar('Detail_Eave_Rafter_Tails',p,q,.080,.125,'JH_Trim',.003,details)
for name,a,b in ridge_specs:
 a,b=Vector(a),Vector(b);d=b-a;N=max(2,math.ceil(d.length/.29));u=d.normalized()
 for j in range(N):
  aa=a+u*(d.length*j/N);bb=a+u*(d.length*(j+1)/N-.003)
  cyl('A37_Tile_Ridge_Caps',aa+Vector((0,0,.052)),bb+Vector((0,0,.052)),.125,'JH_RoofTile',12,roof)
# Central chimney real stucco stack with inset black flue; smaller side vent.
for i,(x,y,zbase,h,w,d) in enumerate([(-2.30,4.98,6.55,1.47,.80,.71),(5.95,7.96,7.02,.92,.55,.49)]):
 box('A38_Chimney_Stack',(x,y,zbase+h/2),(w,d,h),'JH_Stucco',.016,roof)
 box('A38_Chimney_Cap',(x,y,zbase+h+.043),(w+.11,d+.11,.086),'JH_Stone',.009,roof)
 cyl('A38_Chimney_Flue',(x,y,zbase+h+.07),(x,y,zbase+h+.18),.17,'JH_Metal',18,roof)
 cyl('A38_Chimney_Flue',(x,y,zbase+h+.19),(x,y,zbase+h+.23),.24,'JH_Metal',18,roof)
# Traditional address numerals by the side arch; original modeled lettering.
def number_text(txt,pos,rot,size):
 cu=bpy.data.curves.new('Address_'+txt,'FONT');cu.body=txt;cu.size=size;cu.align_x='CENTER';cu.align_y='CENTER';cu.extrude=.003;cu.resolution_u=3
 ob=bpy.data.objects.new('Address_'+txt,cu);details.objects.link(ob);ob.location=pos;ob.rotation_euler=rot;ob.data.materials.append(mats['JH_Diamond'])
 bpy.context.view_layer.update();mesh=bpy.data.meshes.new_from_object(ob.evaluated_get(bpy.context.evaluated_depsgraph_get()));vs=[tuple(ob.matrix_world@v.co) for v in mesh.vertices];fs=[tuple(p.vertices) for p in mesh.polygons]
 poly('A39_House_Numbers',vs,fs,'JH_Diamond',0,details)
 bpy.data.objects.remove(ob,do_unlink=True);bpy.data.meshes.remove(mesh)
# Backplate embedded into solid masonry pier (clear of the actual side arch).
box('A39_House_Numbers_Backplate',(-6.170,-.29,1.43),(.19,.36,.19),'JH_Stone',.007,details)
box('A39_House_Numbers_Backplate',(-6.271,-.29,1.43),(.015,.33,.166),'JH_Trim',.003,details)
number_text('322',(-6.282,-.29,1.43),(pi/2,0,-pi/2),.145)
# Exterior wall fixture bodies and empty light mount points; static authored
# lanterns with opaque glow panels (they are lamp lenses, not window panes).
lightmarks=[]
def lantern(n,p):
 x,y,z=p
 for zz,r in [(z-.20,.095),(z+.18,.112)]:
  cyl('A40_Wrought_Lantern_Housings',(x,y,zz-.025),(x,y,zz+.025),r,'JH_Metal',8,details)
 for a in range(6):
  t=a*pi/3;xx=x+.085*cos(t);yy=y+.085*sin(t);bar('A40_Wrought_Lantern_Housings',(xx,yy,z-.17),(xx,yy,z+.18),.018,.021,'JH_Metal',0,details)
 cyl('A41_Warm_Lantern_Diffusers',(x,y,z-.16),(x,y,z+.17),.068,'JH_Trim',12,details)
 lightmarks.append((n,(x,y,z)))
def bracket_lantern(n,p,wallpoint):
 x,y,z=p;wx,wy=wallpoint
 a=Vector((wx,wy,z+.04));b=Vector((x,y,z+.04))
 bar('A40_Wrought_Lantern_Brackets',a,b,.047,.045,'JH_Metal',.003,details)
 v=(b-a).normalized();bar('A40_Wrought_Lantern_Brackets',a-v*.012,a+v*.025,.115,.18,'JH_Metal',.003,details)
 lantern(n,p)
bracket_lantern('LIGHT_JESSE_ENTRY',(-4.06,-.21,2.38),(-4.06,0.0))
bracket_lantern('LIGHT_JESSE_SIDE_PORCH',(-8.88,7.68,2.82),(-9.05,7.68))
bracket_lantern('LIGHT_JESSE_GARAGE',(15.15,-3.39,2.51),(15.15,-3.20))
# Original simple rain chains/downspout termination, restrained on rear walls.
for x,y,wx,wy,top in [(-6.60,10.99,-6.60,10.85,6.50),(6.64,10.99,6.64,10.85,6.50),(9.41,6.20,9.26,6.20,3.69),(18.39,3.54,18.30,3.54,2.86)]:
 cyl('Detail_Exterior_Pipes',(x,y,.18),(x,y,top),.040,'JH_Metal',12,details)
 for z in [.54,1.82,top-.23]:
  box('Detail_Exterior_PipeStraps',(x,y,z),(.124,.109,.033),'JH_Metal',0,details)
  bar('Detail_Exterior_PipeStraps',(wx,wy,z),(x,y,z),.035,.035,'JH_Metal',0,details)
  d=Vector((wx-x,wy-y,0)).normalized();end=Vector((wx,wy,z));bar('Detail_Exterior_PipeStraps',end-d*.008,end+d*.015,.103,.071,'JH_Metal',0,details)
# Editable object assembly. Source UVs are projected in actual metre scale;
# every pane/door and collision retains own named scene object and hierarchy.
objs=[]
for name,rec in batch.items():
 me=bpy.data.meshes.new(name+'_M'); me.from_pydata(rec['v'],[],rec['f']);me.update()
 ob=bpy.data.objects.new(name,me);rec['cat'].objects.link(ob);ob.location=rec['origin'];ob.rotation_euler=rec['rot']
 used=list(dict.fromkeys(rec['m']));ix={s:i for i,s in enumerate(used)}
 for nm in used:me.materials.append(mats[nm])
 uv=me.uv_layers.new(name='UVMap')
 for pg,ma,sm in zip(me.polygons,rec['m'],rec['sm']):
  pg.material_index=ix[ma];pg.use_smooth=sm
  a=pg.normal;mx=max(range(3),key=lambda j:abs(a[j]))
  for li in pg.loop_indices:
   x,y,z=me.vertices[me.loops[li].vertex_index].co
   u,v=(y,z) if mx==0 else ((x,z) if mx==1 else (x,y));uv.data[li].uv=(u,v)
 if name.startswith(('COL_','MCOL_')):
  ob.display_type='WIRE';ob.hide_render=True;ob['purpose']='Game collision proxy; never rendered'
 elif rec['bev'] and len(me.polygons)<11000 and not name.startswith(('Detail_','DOOR_','GARAGE_')):
  bev=ob.modifiers.new('Controlled bevel','BEVEL');bev.width=rec['bev'];bev.segments=1;bev.limit_method='ANGLE';bev.angle_limit=.62;bev.harden_normals=True
  wn=ob.modifiers.new('Weighted normals','WEIGHTED_NORMAL');wn.keep_sharp=True
 objs.append(ob)
byname={ob.name:ob for ob in objs}
for name,rec in batch.items():
 if rec.get('parent'):byname[name].parent=byname[rec['parent']]
def marker(n,p,rot=(0,0,0),parent=None):
 o=bpy.data.objects.new(n,None);proxies.objects.link(o);o.location=p;o.rotation_euler=rot;o.empty_display_type='PLAIN_AXES';o.empty_display_size=.18
 if parent:o.parent=byname[parent]
 objs.append(o)
for id,dn,angle in door_specs:
 marker('HINGE_JESSE_'+id,(0,0,0),parent=dn)
 marker('SWING_JESSE_'+id,(0,0,0),(0,0,angle),parent=dn)
for id,dn,angle in garage_specs:
 marker('GARAGE_HINGE_JESSE_'+id,(0,0,0),parent=dn)
 marker('GARAGE_OPEN_JESSE_'+id,(0,0,0),(angle,0,0),parent=dn)
for n,p in [('Jesse_FrontMarker',(0,-3,.10)),('Jesse_RightMarker',(4,0,.10)),('Jesse_DepthMarker',(0,4,.10)),('Jesse_UpMarker',(0,0,3)),('Jesse_EntryMarker',(-4.87,0,.32)),('Jesse_GarageMarker',(13.58,-3.2,-.04))]+lightmarks:marker(n,p)
bpy.context.view_layer.update()
for o in bpy.context.selected_objects:o.select_set(False)
for o in objs:o.select_set(True)
bpy.context.view_layer.objects.active=next(o for o in objs if o.name=='A01_Wall_Shell')
bpy.ops.export_scene.fbx(filepath=str(ART/'Architecture.fbx'),use_selection=True,object_types={'EMPTY','MESH'},use_mesh_modifiers=True,axis_forward='-Z',axis_up='Y',use_space_transform=True,bake_space_transform=False,apply_scale_options='FBX_SCALE_ALL',add_leaf_bones=False,bake_anim=False,path_mode='AUTO',mesh_smooth_type='FACE',use_triangles=True)
# Use the material artist's actual PBR tiles in editable Blender and previews
# when the catalog is available. The runtime FBX uses the same slot names.
catfile=ART/'JesseMaterialCatalog.json'
if not catfile.exists():
 files=list(ART.glob('*MaterialCatalog.json'))
 if files:catfile=files[0]
if catfile.exists():
 for row in json.loads(catfile.read_text(encoding='utf-8-sig'))['materials']:
  n=row['name']
  if n not in mats:continue
  bm=mats[n];nd=bm.node_tree.nodes;lk=bm.node_tree.links;p=nd.get('Principled BSDF')
  color=(*rgb(row['baseColor'].lstrip('#')[:6]),1)
  p.inputs['Base Color'].default_value=color;p.inputs['Metallic'].default_value=row['metallic'];p.inputs['Roughness'].default_value=1-row['smoothness']
  tc=nd.new('ShaderNodeTexCoord');mapping=nd.new('ShaderNodeMapping');mapping.inputs['Scale'].default_value=(row['tileX'],row['tileY'],1);lk.new(tc.outputs['UV'],mapping.inputs['Vector'])
  def image_node(field,noncolor=False):
   rel=row.get(field)
   if not rel:return None
   path=ART/rel
   if not path.is_file():return None
   image=bpy.data.images.load(str(path),check_existing=True)
   if noncolor:image.colorspace_settings.name='Non-Color'
   image.filepath=bpy.path.relpath(str(path),start=str(SRC))
   t=nd.new('ShaderNodeTexImage');t.image=image;t.extension='REPEAT';lk.new(mapping.outputs['Vector'],t.inputs['Vector']);return t
  tex=image_node('baseMap')
  if tex:
   mix=nd.new('ShaderNodeMixRGB');mix.blend_type='MULTIPLY';mix.inputs[0].default_value=1;mix.inputs[1].default_value=color
   lk.new(tex.outputs['Color'],mix.inputs[2]);lk.new(mix.outputs['Color'],p.inputs['Base Color'])
  normal=image_node('normalMap',True)
  if normal:
   nm=nd.new('ShaderNodeNormalMap');nm.inputs['Strength'].default_value=row['normalScale'];lk.new(normal.outputs['Color'],nm.inputs['Color']);lk.new(nm.outputs['Normal'],p.inputs['Normal'])
  mask=image_node('maskMap',True)
  if mask:
   inv=nd.new('ShaderNodeMath');inv.operation='SUBTRACT';inv.inputs[0].default_value=1;lk.new(mask.outputs['Alpha'],inv.inputs[1]);lk.new(inv.outputs[0],p.inputs['Roughness'])
  if row.get('surface')=='glass':p.inputs['Alpha'].default_value=row['alpha']
# Preview-only stage (not exported): original material shell and cameras.
for o in objs:o.select_set(False)
sc.world=bpy.data.worlds.new('Albuquerque warm sky');sc.world.use_nodes=True;sc.world.node_tree.nodes['Background'].inputs['Color'].default_value=(.51,.64,.77,1);sc.world.node_tree.nodes['Background'].inputs['Strength'].default_value=.60
sd=bpy.data.lights.new('High desert sunshine','SUN');sd.energy=3.;sd.angle=math.radians(3.0);sd.color=(1,.90,.76)
sun=bpy.data.objects.new('STUDIO_Sun',sd);studio.objects.link(sun);sun.rotation_euler=Vector((.47,.60,-.89)).to_track_quat('-Z','Y').to_euler()
me=bpy.data.meshes.new('Preview Plane');me.from_pydata([(-100,-100,-.052),(100,-100,-.052),(100,100,-.052),(-100,100,-.052)],[],[(0,1,2,3)])
floor=bpy.data.objects.new('STUDIO_Sweep',me);studio.objects.link(floor);floor.data.materials.append(material('Preview_Grass','7d8360',.95,0,26))
def camera(n,eye,target,lens):
 cd=bpy.data.cameras.new(n);cam=bpy.data.objects.new(n,cd);studio.objects.link(cam);cam.location=eye;cam.rotation_euler=(Vector(target)-cam.location).to_track_quat('-Z','Y').to_euler();cd.lens=lens;return cam
cams=[camera('01_Front_ThreeArches',(3,-28,3.7),(1,2.3,3.2),35),
 camera('02_West_Arched_Window',(-28,3.9,3.1),(-4.0,3.2,3.3),42),
 camera('03_Rear_ThreeQuarter',(25,26,10.5),(1.2,5.1,3.7),39),
 camera('04_Corner_Reference',(-20,-18,3.15),(0.5,2.8,3.2),33),
 camera('05_Roof_Aerial',(17,-18,21),(2.2,4,3.5),39),
 camera('06_Living_Arch_Close',(-13,-1,2.25),(-6.08,1.7,2.0),39),
 camera('07_Address_And_Front_Door',(-8.6,-2.30,1.65),(-5.4,-.14,1.42),34),
 camera('08_Rear_Eaves_Low_View',(13,16,1.65),(5.5,8,4.6),32),
 camera('09_Garage_Closed_Oblique',(22,-9,1.85),(15.1,-3.1,1.32),36),
 camera('10_Window_Guard',(7.3,-7.0,1.75),(4.5,-3.6,1.9),48),
 camera('11_French_Doors',(-8.75,8.35,1.50),(-6.80,8.28,1.8),25)]

sc.camera=cams[0];sc.render.engine='CYCLES';sc.cycles.samples=6;sc.cycles.use_denoising=True;sc.cycles.device='CPU';sc.render.threads_mode='FIXED';sc.render.threads=3
sc.render.resolution_x=1440;sc.render.resolution_y=810;sc.render.resolution_percentage=100;sc.render.image_settings.file_format='PNG';sc.render.film_transparent=False
floor.hide_set(True)
for scr in bpy.data.screens:
 for ar in scr.areas:
  if ar.type=='VIEW_3D':
   ar.spaces.active.region_3d.view_distance=26;ar.spaces.active.region_3d.view_location=(0,3,3);ar.spaces.active.region_3d.view_rotation=cams[3].rotation_euler.to_quaternion();ar.spaces.active.clip_end=160;ar.spaces.active.shading.color_type='MATERIAL'
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(SRC/'Architecture.blend'),compress=True)
dg=bpy.context.evaluated_depsgraph_get();tri=verts=coll=render=0
for o in objs:
 if o.type!='MESH':continue
 if o.name.startswith(('COL_','MCOL_')):coll+=1;continue
 ev=o.evaluated_get(dg);mesh=ev.to_mesh();mesh.calc_loop_triangles();tri+=len(mesh.loop_triangles);verts+=len(mesh.vertices);render+=1;ev.to_mesh_clear()
report=dict(renderMeshes=render,triangles=tri,vertices=verts,paneCount=len(pane_keys),paneIds=pane_keys,physicsProxyCount=coll,doors=[r[0] for r in door_specs],garage=[r[0] for r in garage_specs],frame='metres, +X width, +Y rear, +Z up',source='Original model per owner photos/plan; no downloaded geometry')
print('JESSE_ARCH_METRICS '+json.dumps(report),flush=True)
if '--preview' in sys.argv:
 preview=SRC/'ArchitecturePreviews';preview.mkdir(exist_ok=True)
 for cam in cams:
  sc.camera=cam;sc.render.filepath=str(preview/(cam.name+'.png'));bpy.ops.render.render(write_still=True)
print('JESSE_ARCH_DONE',flush=True)
