"""Blender 5.3 | South Valley salvage, Albuquerque.
Command: blender -b --factory-startup --python-exit-code 17 --python SouthValley.py -- <working-folder>
Each module is one mesh per detail level, re-instanced by placement. Coordinates
use Blender metres (+X east, +Y north). The compact package stores the exact
triangulated Blender mesh, UVs and placement table for the HDRP editor import.
"""
import bpy, math, sys, os, random, json, struct, gzip, array
from pathlib import Path
from math import sin, cos, pi, sqrt, radians, atan2, fabs
from mathutils import Vector as V, Matrix, Euler
root=Path(__file__).resolve().parents[3]
output=root/'Albuquerque/Assets/Art/BloodCargo/Salvage'
preview=Path(sys.argv[sys.argv.index('--')+1]);preview.mkdir(exist_ok=True,parents=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene
def material(name,rgb,normal,mask=None):
 m=bpy.data.materials.new(name);m.use_nodes=True;m.use_backface_culling=False
 nt=m.node_tree; sh=next(n for n in nt.nodes if n.type=='BSDF_PRINCIPLED')
 def tex(path,noncolor=False):
  t=nt.nodes.new("ShaderNodeTexImage");t.image=bpy.data.images.load(str(path))
  if noncolor:t.image.colorspace_settings.name='Non-Color'
  return t
 a=tex(rgb)
 nt.links.new(a.outputs['Color'],sh.inputs['Base Color'])
 n=tex(normal,True)
 conv=nt.nodes.new('ShaderNodeNormalMap')
 nt.links.new(n.outputs['Color'],conv.inputs['Color'])
 conv.inputs['Strength'].default_value=.65
 nt.links.new(conv.outputs[0],sh.inputs['Normal'])
 sh.inputs['Roughness'].default_value=.79
 if mask:
  maskTex=tex(mask,True); maskTex.image.alpha_mode='CHANNEL_PACKED'
  split=nt.nodes.new("ShaderNodeSeparateColor")
  nt.links.new(maskTex.outputs[0],split.inputs[0]);nt.links.new(split.outputs[0],sh.inputs['Metallic'])
  inv=nt.nodes.new("ShaderNodeMath");inv.operation='SUBTRACT';inv.inputs[0].default_value=1
  nt.links.new(maskTex.outputs[1],inv.inputs[1]);nt.links.new(inv.outputs[0],sh.inputs['Roughness'])
 return m
pier=root/'Albuquerque/Assets/World/Piermont'
rust=material('SalvagePaint',output/'SalvagePaint.jpg',output/'SalvagePaint_Normal.png',output/'SalvagePaint_Mask.png')
dirt=material('Sand',pier/'gravelly_sand_diff_2k.jpg',pier/'gravelly_sand_nor_gl_2k.jpg')
gravel=material('Gravel',pier/'gravel_floor_diff_2k.jpg',pier/'gravel_floor_nor_gl_2k.jpg')
assets={};layout=[]
X=V((1,0,0));Y=V((0,1,0));Z=V((0,0,1))
def mix(a,b,t):return V(a)+(V(b)-V(a))*t
def mat(rot):
 return Euler(tuple(map(radians,rot))).to_matrix()
def basis(d):
 u=(Z if abs(d.z)<.85 else X).cross(d).normalized()
 return u,d.cross(u).normalized()
def atlas(tile,u,v):
 if tile<0:return u,v
 return (tile%8+.022+.956*u)/8,1-(tile//8+.978-.956*v)/4
class Geometry:
 def __init__(self,lod,seed):
  self.v=[];self.f=[];self.uv=[];self.lod=lod;self.seed=seed
  self.random=random.Random(seed)
  self.offset=V((0,0,0));self.rotation=None;self.warp=None
 def group(self,offset=(0,0,0),rot=None,warp=None):
  self.offset=V(offset);self.rotation=mat(rot) if rot is not None else None;self.warp=warp
 def face(self,tile,points,uv=None,flip=False):
  if not uv:
   if len(points)==4:
    w=(V(points[1])-V(points[0])).length;h=(V(points[2])-V(points[1])).length
    p=1 if tile>=28 else min(1,max(.08,w/1.6))
    q=1 if tile>=28 else min(1,max(.08,h/1.6))
    rng=self.random;s=rng.random()*(1-p);t=rng.random()*(1-q)
    uv=[(s,t),(s+p,t),(s+p,t+q),(s,t+q)]
   else:uv=[(.5+.485*cos(2*pi*i/len(points)),.5+.485*sin(2*pi*i/len(points))) for i in range(len(points))]
  n=len(self.v)
  for p,tex in zip(points,uv):
   v=V(p)
   if self.warp:v=self.warp(v)
   if self.rotation is not None:v=self.rotation@v
   self.v.append(v+self.offset)
   self.uv.append(atlas(tile,*tex))
  self.f.append(tuple(range(n,n+len(points))) if not flip else tuple(range(n+len(points)-1,n-1,-1)))
 def shell(self,tile,rings,cap=True,loop=False):
  n=len(rings[0])
  for a,b in zip(rings,rings[1:]+([rings[0]] if loop else [])):
   for i in range(n):self.face(tile,[a[i-1],a[i],b[i],b[i-1]])
  if cap:
   self.face(tile,rings[0],flip=True);self.face(tile,rings[-1])
 def block(self,tile,center,size,r=0,rot=None):
  x,y,z=(k/2 for k in size)
  if self.lod>=1:r=0
  r=min(r,x*.88,y*.88)
  profile=[(-x+r,-y),(x-r,-y),(x,-y+r),(x,y-r),(x-r,y),(-x+r,y),(-x,y-r),(-x,-y+r)] if r>0 else [(-x,-y),(x,-y),(x,y),(-x,y)]
  cm=V(center);m=mat(rot) if rot else Matrix.Identity(3)
  self.shell(tile,[[cm+m@V((a,b,c)) for a,b in profile] for c in (-z,z)])
 def beam(self,tile,start,end,w,h=None):
  if h is None:h=w
  p=V(start);q=V(end);d=(q-p).normalized();a,b=basis(d);a*=w*.5;b*=h*.5
  self.shell(tile,[[t-a-b,t+a-b,t+a+b,t-a+b] for t in (p,q)],self.lod==0)
 def rod(self,tile,start,end,r,s=8,endr=None,cap=True):
  p=V(start);q=V(end);d=(q-p).normalized();a,b=basis(d)
  if self.lod>=1:s=max(4,s//2)
  if self.lod>=2:s=min(s,5)
  ring=[a*cos(i*2*pi/s)+b*sin(i*2*pi/s) for i in range(s)]
  self.shell(tile,[[t+k*e for e in ring] for t,k in [(p,r),(q,r if endr is None else endr)]],cap)
 def axle(self,tile,center,direction,profile,sides=16,close=False):
  # profile (distance along axle,radius), wind from rear to front
  p=V(center);d=V(direction).normalized();a,b=basis(d)
  if self.lod>=1:sides=max(6,sides//2)
  ring=[a*cos(i*2*pi/sides)+b*sin(i*2*pi/sides) for i in range(sides)]
  self.shell(tile,[[p+d*t+k*e for e in ring] for t,k in profile],not close,close)
 def tire(self,p,axis,r=.347,rim=False):
  d=V(axis).normalized();p=V(p)
  profile=[(-.29,.58),(-.32,.82),(-.273,.951),(-.21,1),(.21,1),(.273,.951),(.32,.82),(.29,.58)] if not self.lod else [(-.26,.59),(-.27,1),(.27,1),(.26,.59)]
  self.axle(14,p,d,[(a*r,b*r) for a,b in profile],20,True)
  if rim:self.axle(10,p,d,[(a*r,b*r) for a,b in [(-.28,.6),(.29,.6),(.29,.53),(.14,.46),(.15,.23),(.22,.15)]],14)
 def mesh(self,name,mat):
  me=bpy.data.meshes.new(name)
  me.from_pydata(self.v,[],self.f)
  me.update()
  layer=me.uv_layers.new(name='SalvageUV')
  layer.data.foreach_set('uv',array.array('f',(component for f in self.f for i in f for component in self.uv[i])))
  me.materials.append(mat)
  me.calc_loop_triangles()
  return me

def module(name,build,bounds=None,levels=3,material=rust,size=6,seed=1):
 meshes=[]
 for lod in range(levels):
  g=Geometry(lod,seed)
  build(g)
  me=g.mesh(name+'_'+str(lod),material)
  meshes.append(me)
 assets[name]=(meshes,bounds or [],size)
def place(name,x,y,z=0,yaw=0,scale=1):
 meshes,_,_=assets[name]
 obj=bpy.data.objects.new(name,meshes[0]);sc.collection.objects.link(obj)
 obj.location=(x,y,z);obj.rotation_euler.z=radians(yaw);obj.scale=(scale,scale,scale)
 layout.append([name,x,y,z,yaw,scale])
 return obj
def proxy(x,y,z,w,d,h,yaw=0):return [x,y,z,w,d,h,yaw]
def card(g,tile,p,w,h,ang=0):
 center=V(p);u=V((cos(radians(ang)),sin(radians(ang)),0))*(w*.5);v=Z*(.5*h)
 g.face(tile,[center-u-v,center+u-v,center+u+v,center-u+v],[(0,0),(1,0),(1,1),(0,1)])
def strip(g,tile,pts,width,offset=0):
 for a,b in zip(pts,pts[1:]):
  p=V(a);q=V(b);u=Z.cross(q-p).normalized()*.5*width
  g.face(tile,[p-u,q-u,q+u,p+u])

def vehicle(g,variant,base,rot,seed,paint,damaged):
 # Five donor bodies. Coordinates are in metres, nose at +X. All LODs
 # sample the same buck, parts list and deformation, including the cutouts.
 rng=random.Random(seed)
 truck=variant<2; long=variant==1; sedan=variant==2; estate=variant==3; van=variant==4
 high=g.lod==0; mid=g.lod<2
 back,front,w,cowl,belt,canopy,roofF,roofB,rear=[
  (-2.43,2.42,.959,1.04,.97,1.60,.55,-.39,-.503),
  (-2.81,2.43,.968,1.17,1.03,1.65,.72,-.706,-.86),
  (-2.29,2.25,.904,.982,.844,1.38,.203,-.976,-1.778),
  (-2.43,2.24,.906,1.05,.891,1.44,.419,-1.974,-2.262),
  (-2.44,2.12,.969,1.469,.995,1.76,.79,-2.182,-2.373)][variant]
 noseDrop=[.053,.052,.175,.094,.186][variant]
 rearDrop=.045 if sedan else .013
 axles=(back+(.974 if long else .878),front-(.828 if truck else .768))
 radius=.436 if truck else .394
 cut=rng.choice((-1,1))
 crush=rng.uniform(.17,.398) if damaged else rng.uniform(.033,.077)
 buck=rng.uniform(.052,.126) if damaged else .014
 phase=rng.random()*6.28
 bare=seed%13 in (0,4,9) or damaged and seed%13 in (5,10,12)
 headlightLost=damaged and seed%9 in (0,1,3,6,8)
 severed=damaged and seed%9 in (2,7)
 hinge=damaged and not bare and seed%17 in (2,10,13)
 missing=(cut if damaged and seed%9 not in (4,5) or seed%7==3 else 0)
 trim=11 if (variant in (0,3) or seed%3==1) else 13
 rearGlass=not damaged or seed%3==2
 up=canopy-.065
 roofWidth=w*(.817 if sedan else .867 if truck else .884)
 post= -.324 if not truck else rear
 zhub=.205
 axleA,axleB=axles
 left=axleA+radius; right=axleB-radius
 sill=.124
 midDoor=max(left+.04,post)
 def sat(x):return min(1,max(0,x))
 def end(x):return sat((x-cowl)/(front-cowl))
 def tail(x):return sat((back+.589-x)/.589)
 def top(x):return belt-noseDrop*end(x)**1.56-rearDrop*tail(x)**2
 def width(x):return w-(.145 if sedan or van else .094)*sat((x-front+.571)/.571)**2-.075*tail(x)**2
 def deform(v):
  x,y,z=v
  d=end(x)**1.43*(.53+.47*cut*y)*crush
  dent=sat(1-abs(x+.67))**2*sat(-cut*y)*sat(z*3)*buck
  a=sin(10*x+8*y+5*z+phase)*(1-.855*sat((end(x)-.76)/.19))
  # A bent lower rail, folded front corner, shallow side impact and a
  # crushed roof edge. The sill and wheel contacts stay on the ground.
  load=sat((z-.045)*4.9)
  pinch=buck*sat((z-belt)*2.1)*sat(1-abs(x-.17))*sat(cut*y+.15)
  return V((x-load*d*(1+.18*a),y+cut*(dent-.27*d-.39*pinch)*load,
            z+load*(d*(.326*a-.34)-pinch-.187*dent)))
 g.group(base,rot,deform)
 F=g.face;B=g.block;E=g.beam;R=g.rod;A=g.axle
 def loft(tile,rows,flip=False,uv=None):
  # Continuous UVs across curved sheet metal.
  for j,(aa,bb) in enumerate(zip(rows,rows[1:])):
   for i in range(len(aa)-1):
    if uv:
     tex=[uv[j][i],uv[j][i+1],uv[j+1][i+1],uv[j+1][i]]
    else:tex=None
    F(tile,[aa[i],aa[i+1],bb[i+1],bb[i]],tex,flip=flip)
 def cable(tile,p,r=.013,n=6):
  for a,b in zip(p,p[1:]):R(tile,a,b,r,n,cap=False)
 def bodyY(x,z):
  a=sat((z-sill)/(top(x)-sill))
  return width(x)-.096*sat(1-a/.27)**1.45-.055*sat((a-.765)/.235)**1.45
 def seam(tile,pts,thickness=.009):
  for a,b in zip(pts,pts[1:]):E(tile,a,b,thickness)
 # Underbody, tunnel, frame rails, differentials and exhaust.
 B(12,((front+back)*.5,0,.131),(front-back-.245,w*1.419,.121),.079)
 if not mid:
  B(12,((front+back)*.5,0,.045),(front-back-.377,w*1.287,.09))
 if mid:
  for side in (-1,1):
   B(12,((back+front)*.5,.524*side,.052),(front-back-.259,.086,.102))
  for x in axles:
   R(12,(x,-.858,zhub),(x,.858,zhub),.049,8)
   if high:
    A(12,(x,0,zhub),Y,[(-.208,.05),(-.107,.127),(.092,.127),(.20,.052)],10)
    for k in (-1,1):
     E(10,(x-.253,k*.525,.071),(x,.83*k,.243),.063,.055)
     E(12,(x+.263,k*.527,.069),(x,.83*k,.241),.071,.046)
  if high:
   R(12,(back+.163,-.463,.201),(axleA+.118,-.463,.167),.04)
   A(10,(back+.221,-.462,.206),-X,[(0,.044),(.264,.047),(.272,.038),(.207,.034)],10,True)
   R(13,(.66,0,.105),(-1.5,0,.079),.044)
 # Belt crease and side skin, including stamped fenders with returns into
 # the wells. Each vertical station follows the height of the cutout.
 for k in (-1,1):
  doorOut=k==missing
  doorL=rear+.038 if truck else midDoor
  doorR=min(right-.017,cowl-.016)
  if doorOut:
   doorL=max(doorL,left+.012)
  def skin(x,z,u=0):return V((x,k*(bodyY(x,z)+u),z))
  def wall(xz,arch=False):
   if len(xz)<2:return
   rows=[];uv=[]
   profile=(0,.26,.735,.86,.968,1) if high else (0,.739,1) if mid else (0,1)
   for v in profile:
    row=[];tex=[]
    for x,z0 in xz:
     z=z0+(top(x)-z0)*v
     flare=.021*(1-v) if arch else 0
     row.append(skin(x,z,flare))
     tex.append((.035+.93*(x-xz[0][0])/(xz[-1][0]-xz[0][0]),.071+z*.858))
    rows.append(row);uv.append(tex)
   loft(paint,rows,k==1,uv)
   if not mid:return
   for (x,z0),(xx,z1) in zip(xz,xz[1:]):
    a=skin(x,z0,.021 if arch else 0);b=skin(xx,z1,.021 if arch else 0)
    if arch:
     inner=V((0,-k*.238,0))
     F(12,[a,a+inner,b+inner,b],flip=k==1)
     if high:
      def flare(x,z):
       center=axleA if x<0 else axleB
       return V((x+.036*(x-center)/radius,skin(x,z,.026).y,z+max(0,z-.2)*.066))
      F(13 if van else paint,[a,b,flare(xx,z1),flare(x,z0)],flip=k==1)
      F(10,[a,b,b+V((0,-k*.028,.007)),a+V((0,-k*.028,.007))],flip=k<0)
    if high:
     p=skin(x,top(x));q=skin(xx,top(xx))
     F(10,[p,q,q-Y*(k*.048),p-Y*(k*.048)],flip=k<0)
     E(trim,p+Z*.004,q+Z*.004,.016,.018)
     if arch:
      F(13,[a+inner,b+inner,V((b.x,k*.655,.139)),V((a.x,k*.655,.139))],flip=k==1)
  for Xc in axles:
   count=11 if high else 6 if mid else 3
   archway=[(Xc-radius,sill)]+[(Xc-.973*radius*cos(pi*j/count),.305+radius*.917*sin(pi*j/count)) for j in range(count+1)]+[(Xc+radius,sill)]
   wall(archway,True)
   if mid:
    # Brake disc with exposed spindle, broken pads or a stripped rim.
    axle=V((Xc,.821*k,zhub));out=Y*k
    salvaged=(seed+variant+(1 if Xc>0 else 0)+2*k)%6
    if salvaged==0:
     A(12,axle,out,[(-.075,.199),(.077,.202),(.077,.178),(-.016,.136),(.022,.061)],18)
     if high:
      for i in range(7):
       q=axle+V((cos(i*2*pi/7)*.138,0,sin(i*2*pi/7)*.138))
       R(27,q,q+.021*out,.029,7)
    else:
     A(21,axle,out,[(-.055,.133),(-.028,.154),(.026,.154),(.038,.063),(.073,.057)],14)
     if high:
      B(10,(Xc-.128,k*.82,.248),(.068,.137,.129),.012,(0,-26,0))
      R(12,(Xc,.724*k,.223),(Xc,.739*k,.574),.042,8)
      for j in range(4):R(13,(Xc,k*.731,.368+j*.043),(Xc,k*.731,.39+j*.043),.069,8)
    if high:
     R(10,axle+.031*out,axle+.095*out,.039,9)
     for i in range(5):
      q=axle+V((.078*cos(i*1.257),0,.078*sin(i*1.257)))
      R(11,q+.024*out,q+.061*out,.009,5)
  wall([(back,sill+.066),(back+.118,sill+.033),(axleA-radius,sill)])
  wall([(axleB+radius,sill),(front-.094,sill+.049),(front,sill+.096)])
  def panel(start,stop):
   if stop<=start+.001:return
   segments=max(1,int((stop-start)/.391)) if high else 1
   wall([(start+(stop-start)*i/segments,sill) for i in range(segments+1)])
   if mid:
    for z,col,t in [(.275,13,.057),(belt*.703,trim,.027)]:
     a=skin(start,z,.004);b=skin(stop,z,.004)
     E(col,a,b,t,t)
  if doorOut:
   panel(left,doorL);panel(doorR,right)
   if mid:
    for x,d in [(doorL,-1),(doorR,1)]:
     seq=[skin(x,z) for z in (.176,.373,belt-.148,top(x))]
     inner=V((d*.055,-k*.121,-.008))
     loft(paint,[seq,[p+inner for p in seq]],k*d<0)
     E(paint,seq[0]+inner*.48,seq[-1]+inner*.48,.066,.081)
     for j in range(2):
      if high:B(10,(x,k*(w-.055),.345+.317*j),(.069,.065,.044))
    if high:
     B(13,((doorL+doorR)/2,k*(w-.094),.214),(doorR-doorL,.092,.032))
     for n in range(4):B(10,(doorL+.074+n*.035,k*(w-.129),.235),(.012,.062,.007))
    B(12,((doorL+doorR)/2,k*(w-.216),.195),(doorR-doorL,.374,.07))
  else:panel(left,right)
  B(paint,((left+right)*.5,k*(w-.094),.15),(right-left+.038,.112,.089))
  if mid:
   xs=[left+.012,doorL,doorR]
   for x in xs:
    if x>=left and x<=right:
     seam(13,[skin(x,z,.004) for z in (.155,.289,.533,top(x)-.144,top(x))],.012)
   for x in ([] if doorOut else [doorL+.176])+([] if truck else [left+.139]):
    if x>right:continue
    B(13,skin(x,belt-.104,.006),(.196,.025,.055),.018)
    B(trim,skin(x,belt-.089,.024),(.151,.031,.023),.012)
   if not doorOut and high:
    p=skin(doorR-.087,belt-.05)
    E(13,p,p+V((-.079,k*.18,.099)),.048,.053)
    B(13,p+V((-.087,k*.183,.096)),(.112,.202,.126),.047,(2,4,0))
    E(paint,p+V((-.043,k*.114,.151)),p+V((-.047,k*.256,.151)),.018,.032)
    B(11,p+V((-.146,k*.183,.096)),(.012,.172,.095),.005)
   if truck:
    E(13,skin(rear-.061,.159,.008),skin(rear-.061,belt,.003),.028)
    if high:
     E(11,skin(back,belt-.022),skin(rear-.057,belt-.022),.041)
     for x in [back+.22,rear-.217]:B(13,skin(x,belt-.014,-.018),(.097,.05,.034))
  # A and C-/D-pillars join the belt at the ends of the openings. The
  # shoulders bow out and the rain rail returns under the roof edge.
  sideAt=k*(w-.055)
  doorBase=V((cowl,sideAt,belt))
  quarter=V((rear,k*(width(rear)-.055),top(rear)))
  brow=V((roofF,k*roofWidth,up));tailCorner=V((roofB,k*roofWidth,up))
  E(paint,doorBase-Z*.048,brow,.078,.073)
  E(paint,quarter-Z*.042,tailCorner,.124,.105)
  E(paint,tailCorner-X*.012,brow+X*.017,.067,.067)
  if not truck:
   lowPost=V((post,sideAt,belt))
   upperPost=V((post-.077,k*roofWidth,up))
   E(13 if van else paint,lowPost-Z*.036,upperPost,.083,.086)
   if doorOut:E(paint,lowPost,skin(post,.166,-.044),.061,.077)
   if estate or van:
    E(paint,(-1.36,sideAt,belt-.018),(-1.397,k*roofWidth,up),.098)
   # Broad sail panels keep the coupe and the wagon distinct.
   p=quarter+X*(.532 if sedan else .24)
   q=tailCorner+X*(.193 if sedan else .141)
   F(paint,[quarter,p,q,tailCorner],flip=k==1)
   if mid:
    E(13,p,q,.024)
    r=V((post-.069,k*(w-.077),belt+.025))
    s=upperPost-X*.054
    if rearGlass or (estate and k!=cut) or van:
     F(15,[p,r,s,q],flip=k>0)
     if high:
      E(13,p,r,.024)
      E(13,q,s,.028)
    if high and sedan:
     E(trim,(rear+.306,sideAt,.885),tailCorner+X*.126,.016)
    if high and van:
     for z in [belt+.12,belt+.17,belt+.22]:
      E(13,(-2.127,sideAt,z),(-1.68,sideAt,z),.026)
  if mid:
   E(13,doorBase-X*.066,brow-X*.04,.025)
   E(13,tailCorner-Z*.034,brow-Z*.034,.022)
   E(trim,tailCorner+Y*(k*.029)+Z*.022,brow+Y*(k*.029)+Z*.022,.015)
   if not doorOut:
    E(13,(doorL,sideAt,belt+.007),doorBase,.026)
    if seed%3==0:
     # Partially rolled-down side glass.
     z=.11+.06*(seed%4)
     F(15,[(doorL,k*(w-.073),belt),(cowl-.044,k*(w-.073),belt),
           (cowl-.051-z*1.22,k*(w-.107),belt+z),(doorL-.013,k*(w-.107),belt+z)],flip=k>0)
 # Compound-curved outer panels. Transverse controls set the central crown,
 # swages and folded bonnet lip. One pass fits both the boot and the bonnet.
 cross=([-1,-.927,-.71,-.647,-.493,0,.493,.647,.71,.927,1] if high else
        [-1,-.72,0,.72,1] if mid else [-1,0,1])
 def sheet(start,stop,shape,steps):
  rows=[];tex=[]
  for j in range(steps+1):
   t=j/steps;x=start+(stop-start)*t
   rows.append([shape(x,s,t) for s in cross])
   tex.append([(.045+.91*t,.5+.483*s) for s in cross])
  loft(paint,rows,True,tex)
  if high:
   for row,winding in ((rows[0],True),(rows[-1],False)):
    loft(10,[row,[p-Z*.031 for p in row]],winding)
  return rows
 def crown(x,s,t):
  return V((x-.037*(1-2*t)*(1-s*s),s*roofWidth,
   up+.011+.034*(1-s*s)+.018*sin(pi*t)-.013*sat((abs(s)-.85)/.15)))
 topRows=sheet(roofB,roofF,crown,8 if high else 4 if mid else 1)
 for row in (topRows[0],topRows[-1]):
  if high:seam(paint,[p-Z*.018 for p in row],.042)
  else:E(paint,row[0],row[-1],.063,.055)
 if mid:
  if van or estate:
   for k in (-1,1):
    for t in (.139,.852):
     x=roofB+(roofF-roofB)*t
     B(13,(x,k*.622,canopy-.001),(.131,.067,.099),.014)
    E(10,(roofB+(roofF-roofB)*.139,k*.622,canopy+.038),(roofB+(roofF-roofB)*.852,k*.622,canopy+.038),.047)
  if truck or van:
   for s in [-.566,-.28,0,.28,.566]:
    seam(paint,[crown(roofB+(roofF-roofB)*t,s,t)+Z*.003 for t in (.12,.54,.88)],.026)
  # Dark laminated remnants sit inside the rubber channel with real
  # apertures. The retained corners vary per shell, as do the wiper arms.
  for isFront in (True,False):
   sign=1 if isFront else -1
   lower=cowl if isFront else rear
   upper=roofF if isFront else roofB
   lowerW=width(lower)-.055
   def glass(s,h):
    return V((lower+(upper-lower)*h+sign*(.04*(1-s*s)-.005),
              s*(lowerW+(roofWidth-lowerW)*h),
              top(lower)+(up-top(lower))*h+.029*h*(1-s*s)))
   for s in (-.96,.96):E(13,glass(s,0),glass(s,1),.027)
   for h in (.014,.931):
    seam(13,[glass(s,h) for s in (-.975,-.488,0,.488,.975)],.024)
   if (not isFront and rearGlass) or (isFront and (seed%7==5 or not damaged and seed%5!=1)):
    loft(15,[[glass(s,h) for s in (-.969,-.58,0,.58,.969)] for h in (0,1)],not isFront)
    if high and isFront:
     fracture=random.Random(seed*121)
     center=fracture.uniform(-.581,.581)
     def chip(u,v):return glass(u,v)+V((.008,0,.012))
     origin=chip(center,.553)
     chips=[]
     for i in range(8):
      ang=i*2*pi/8+fracture.uniform(-.24,.24)
      middle=chip(center+.113*cos(ang),.553+.113*sin(ang))
      ang+=fracture.uniform(-.32,.32)
      distance=fracture.uniform(.157,.36)
      tip=chip(center+distance*cos(ang),.553+1.14*distance*sin(ang))
      E(8,origin,middle,.0023)
      E(8,middle,tip,.002)
      if i and i%3:E(8,chips[-1],middle,.0016)
      chips.append(middle)
   elif high:
    fragments=random.Random(seed*161+55+sign)
    for s in (-1,1):
     if fragments.random()<.25:continue
     edge=[];baseEdge=[]
     run=fragments.uniform(.29,.83)
     rise=fragments.uniform(.21,.797)
     for n in range(12):
      t=n/11
      x=s*(.963-run*t)
      h=rise*(1-t)**2*fragments.uniform(.54,1.08)+.053
      edge.append(glass(x,h))
      baseEdge.append(glass(x,.012))
     loft(15,[baseEdge,edge],flip=(s>0)==isFront)
     for n in range(11):
      if fragments.random()<.47:E(8,edge[n],edge[n+1],.006)
     if rise>.48:E(8,baseEdge[0],edge[3],.005)
     if fragments.random()<.48:
      p=glass(.96*s,.923)
      for n in range(6):
       a=glass((.964-.041*n)*s,.729+fragments.uniform(-.083,.07)+.013*n)
       b=glass((.931-.047*n)*s,.732+fragments.uniform(-.074,.095)+.017*n)
       F(15,[p,a,b],flip=(s>0)==isFront)
       E(8,a,b,.006)
   if high and isFront and seed%4!=3:
    for s in ((-.84,-.044) if seed%3 else (-.044,)):
     E(10,glass(s,.035),glass(s+.39,.119),.014)
     E(13,glass(s+.099,.11),glass(s+.773,.13),.017)
 # Load beds, tail tubs, folded rear seats and cabin floor.
 if truck:
  B(paint,(rear+.019,0,.537),(.088,w*1.89,.839))
  B(12,((back+rear)/2,0,.366),(rear-back,w*1.81,.068))
  if mid:
   for k in (-1,1):
    B(10,((rear+back)/2,k*(w-.093),.66),(rear-back-.099,.075,belt-.331))
    B(paint,(axleA,k*.712,.54),(.878,.371,.342),.134)
   if high:
    for j in range(-5,6):
     B(10 if j%3 else paint,((back+rear)/2,j*.143,.406),(rear-back-.14,.052,.026))
    if seed%3==0:
     g.tire((axleA,.019,.506),(0,0,1),.32,True)
    elif damaged:
     for j in range(5):E(10,(back+.269,-.521+j*.174,.434),(rear-.244,.204+j*.07,.477),.054,.031)
 else:
  if sedan:
   sheet(back,rear,lambda x,s,t:V((x,s*(width(x)-.055),top(x)+.024*(1-s*s))),4 if high else 1)
   if mid:
    E(13,(rear,-.85,belt),(rear,.85,belt),.026)
  elif mid:
   B(12,((back-1.17)/2,0,.353),(-1.17-back,w*1.687,.105))
   for k in (-1,1):B(14,(axleA,k*.691,.517),(.949,.277,.41),.113)
  if mid and not van:
   B(14,(-.973,0,.638),(.216,1.392,.654),.065,(0,-14,0))
   B(16,(-.746,0,.381),(.517,1.393,.217),.11)
   if high:
    for k in (-1,1):B(14,(-1.074,k*.463,.989),(.166,.293,.123),.046,(0,-8,0))
 # Dash, seats and shift tunnel. Shape the foam using horizontal sections.
 B(13,(cowl-.045,0,belt*.585),(.168,1.612,belt*.824),.033)
 if mid:
  def foam(tile,x,y,profile):
   rings=[]
   for z,dx,d,h in profile:
    rings.append([(x+dx+a*d,y+b*h,z) for a,b in
                  [(-.72,-1),(.67,-1),(1,-.71),(1,.71),(.67,1),(-.72,1),(-1,.8),(-1,-.8)]])
   g.shell(tile,rings)
  seatX=.171 if not van else .43
  for k in (-1,1):
   y=k*.423
   if (seed+k)%7:
    col=16 if variant in (0,2,4) else 14
    foam(col,seatX,y,[(.29,0,.227,.232),(.445,.02,.254,.251),(.498,.021,.212,.211)])
    foam(col,seatX-.222,y,[(.361,0,.079,.208),(.564,-.011,.092,.259),(.921,-.101,.075,.22),(.97,-.11,.05,.164)])
    if high:
     for b in (-1,1):
      R(11,(seatX-.331,y+b*.074,.939),(seatX-.337,y+b*.074,1.055),.011,6)
      E(14,(seatX-.14,y+b*.209,.519),(seatX-.24,y+b*.183,.854),.047,.042)
     foam(col,seatX-.331,y,[(1.018,0,.051,.131),(1.112,-.013,.064,.148),(1.158,-.026,.041,.119)])
     for j in range(4):E(13,(seatX-.12-j*.018,y-.151,.561+j*.071),(seatX-.12-j*.018,y+.151,.561+j*.071),.007)
   else:
    for s in (-1,1):B(10,(seatX,y+s*.168,.257),(.58,.035,.038))
  B(14,(cowl-.205,0,belt-.153),(.335,1.601,.267),.097)
  B(13,(seatX+.12,0,.339),(.895,.226,.221),.042)
  if high:
   B(13,(cowl-.306,.423,belt-.056),(.273,.519,.161),.077)
   for y in (-.653,-.166,.149,.689):
    B(10,(cowl-.38,y,belt-.132),(.032,.145,.081))
    for j in range(3):B(13,(cowl-.402,y,belt-.153+.021*j),(.014,.131,.011))
   R(12,(cowl-.264,.422,belt-.23),(cowl-.562,.422,belt-.032),.041)
   p=V((cowl-.562,.422,belt-.032))
   A(13,p,(-.883,0,.672),[(-.019,.174),(.019,.174),(.019,.147),(-.019,.147)],20,True)
   E(13,p-Y*.163,p+Y*.163,.039,.037)
   B(14,p,(.066,.118,.074),.021,(0,32,0))
   R(13,(seatX+.242,0,.42),(seatX+.195,0,.585),.017)
   R(14,(seatX+.195,0,.566),(seatX+.193,0,.612),.034)
 # Longitudinal swages, turned-under lip and compressed hood latch. A
 # removed hood exposes real geometry down to the cross-member.
 def bonnet(x,s,t):
  rise=.046*(1-s*s)+.019*sat(1-abs(abs(s)-.647)*14)
  bend=crush*sat(t*2-1)*(.19+.15*cut*s)*sin(11*t+3*s) if damaged else 0
  lift=.227*sat((t-.186)/.814)**1.421*(1+.371*cut*s) if hinge else 0
  return V((x+.047*(1-s*s)*end(x)**2-lift*.117,s*(width(x)-.055),top(x)+rise+bend*(1-s*s)+lift))
 if not bare or not mid:
  rows=sheet(cowl,front,bonnet,9 if high else 4 if mid else 1)
  if high:
   if hinge:
    B(12,((cowl+front)*.5,0,.47),((front-cowl)*.8,.913,.511),.077)
    for side in (-1,1):
     B(10,((cowl+front)*.5,side*.243,.713),((front-cowl)*.57,.196,.091),.024)
    B(13,(front-.105,0,.526),(.066,1.116,.507))
   for s in (-.927,.927):
    seam(13,[bonnet(cowl+(front-cowl)*t,s,t)+Z*.003 for t in (0,.25,.5,.75,.976)],.011)
   for j in range(10):
    y=-.447+j*.099
    E(13,(cowl+.03,y,top(cowl)+.041),(cowl+.094,y,top(cowl+.094)+.043),.013)
 else:
  length=front-cowl; engineX=(front+cowl)*.5
  def pos(x,y,z):return V((cowl+x*length,y,z))
  for k in (-1,1):
   rail=[bonnet(cowl+t*length,k,t) for t in (0,.25,.5,.75,1)]
   loft(paint,[rail,[p-Y*(k*.118) for p in rail]],flip=k<0)
   seam(10,[p-Y*(k*.11) for p in rail],.037)
   B(12,(engineX,k*.541,.453),(length*.891,.116,.592),.041)
   A(10,pos(.445,k*.563,.595),Z,[(0,.176),(.179,.107),(.214,.079)],12)
   R(12,pos(.445,k*.563,.799),pos(.445,k*.563,.831),.043,9)
   B(10,pos(.453,k*.173,.617),(.56*length,.187,.219),.043,(k*-27,0,0))
   B(12,pos(.453,k*.18,.741),(.507*length,.144,.069),.026)
   if high:
    for j in range(4):
     x=.252+j*.138
     cable(10,[pos(x,k*.228,.648),pos(x,k*.314,.61),pos(x+.014,k*.347,.511),pos(.312,k*.382,.316)],.027)
     R(13,pos(x,k*.218,.773),pos(x,k*.043,.785),.016,6)
    for j in (-1,0,1):
     B(11,pos(.452,k*.178+j*.038,.78),(.445*length,.011,.012))
  B(12,pos(.441,0,.425),(.584*length,.472,.358),.029)
  B(13,pos(.887,0,.603),(.081,.877,.376),.027)
  B(10,pos(.887,0,.803),(.102,.926,.044),.015)
  if high:
   for s in (-.834,.831):
    p=pos(.164,s*w,.462)
    R(10,p,p+Z*.276,.034)
    R(21,p+Z*.211,p+Z*.268,.048)
  if high:
   # Cast filter housing, pulleys, starter battery, radiator and hoses.
   A(13,pos(.403,0,.756),Z,[(0,.181),(.054,.189),(.081,.172),(.096,.089)],19)
   A(10,pos(.403,0,.842),Z,[(0,.137),(.012,.148),(.026,.073)],19)
   R(11,pos(.403,0,.851),pos(.403,0,.882),.016)
   for k in (-1,1):
    A(10,pos(.712,k*.127,.534),X,[(0,.091),(.048,.091),(.052,.073),(.069,.036)],13)
    R(12,pos(.179,k*.501,.401),pos(.179,k*.501,.706),.073,10)
    cable(13,[pos(.197,k*.36,.672),pos(.114,k*.248,.793),pos(.088,k*.175,.839),pos(.271,k*.174,.751)],.023)
    cable(13,[pos(.868,k*.334,.79),pos(.745,k*.406,.824),pos(.627,k*.388,.841),pos(.564,k*.227,.704)],.031,8)
    for j in range(3):
     cable(27,[pos(.642,k*(.363+.036*j),.371),pos(.766,k*(.405+.039*j),.743),
               pos(.887,k*(.478+.013*j),.787),pos(.957,k*(.522+.041*j),.582)],.009,5)
   for j in range(13):B(10,pos(.846,-.376+j*.062,.608),(.02,.012,.329))
   B(13,pos(.707,-.58,.689),(.21,.255,.197),.018)
   B(14,pos(.707,-.58,.804),(.221,.269,.048),.018)
   for j in (-1,1):R(19 if j<0 else 10,pos(.706,-.58+j*.079,.827),pos(.706,-.58+j*.079,.857),.021)
 # Tapered front/rear valances over folded bumpers. The different lamp
 # housings, impact strips and grilles separate the five vehicle families.
 for k,x in [(-1,back),(1,front)]:
  height=top(x)
  panelW=width(x)-.055
  def nose(s,z,d=0):
   return V((x+k*(d+.047*(1-s*s)),s*panelW,z))
  gap=k<0 and truck and damaged
  if not gap:
   line=[-1,-.817,-.423,0,.423,.817,1] if mid else [-1,0,1]
   fascia=[[nose(s,z,d) for s in line] for z,d in
        ((.184,-.068),(.282,.005),(height-.095,.005),(height,0))]
   loft(paint,fascia,flip=k<0)
   # Turn the end skin into its fender, around the lamp and under the
   # corner of the bumper. No daylight through the front of the shell.
   for j in (-1,1):
    sillZ=sill+(.096 if k==1 else .066)
    side=[V((x,j*bodyY(x,z),z)) for z in [sillZ+(height-sillZ)*v for v in (.0,.26,.735,.86,.968,1)]]
    topEdge=[nose(j,sillZ+(height-sillZ)*v,.018) for v in (.0,.26,.735,.86,.968,1)]
    loft(paint,[side,topEdge],flip=j*k<0)
    if mid:
     p=V((x-k*.022,j*panelW,(height+.274)/2))
     B(10,p,(.147,.069,height-.265),.023)
     B(18 if k>0 else 19,(x-k*.072,j*(width(x)+.013),height-.138),(.102,.025,.048),.011)
   if high and k>0:
    if bare or hinge:
     beamHeight=height-.019
     row=[nose(s,beamHeight,0) for s in line]
     loft(10,[row,[p-X*.092 for p in row]])
     seam(10,row,.04)
    else:
     lip=[V((p.x,p.y,height-.033)) for p in rows[-1]]
     loft(13,[lip,rows[-1]])
  else:
   B(10,(x,0,.294),(.076,1.63,.118))
  if not mid:continue
  # The protective bar wraps around the body. Bent ends and missing
  # rub strips make the impact direction legible in silhouette.
  finish=10 if damaged else 11 if truck or estate else paint
  pts=[]
  for s in (-1.134,-1.082,-.947,-.714,0,.714,.947,1.082,1.134):
   a=sat((abs(s)-.921)/.213)
   sag=(.123*sat((s*cut-.53)*2.1) if damaged and k>0 else 0)
   if severed and k>0:sag+=.141*sat((.55-s*cut)*.91)
   pts.append(nose(s,.302-sag,.131-.283*a*a+(.245*sag if severed else 0)))
  def bar(profile,tile):
   rings=[[p+V((k*d,0,z)) for z,d in profile] for p in pts]
   for aa,bb in zip(rings,rings[1:]):
    for i in range(len(aa)-1):F(tile,[aa[i],bb[i],bb[i+1],aa[i+1]],flip=k<0)
   for ring in (rings[0],rings[-1]):F(tile,ring)
  bar([(-.096,-.092),(-.084,-.014),(-.038,.014),(.044,.014),(.078,-.023),(.083,-.113)],finish)
  if high:
   bar([(-.022,.013),(-.016,.031),(.016,.031),(.022,.013)],13)
   for s in (-.502,.502):
    offset=.141*sat((.55-s*cut)*.91) if severed and k>0 else 0
    B(13,nose(s,.31-offset,.144+offset*.245),(.068,.072,.191),.02,(0,k*3,0))
  if k<0:
   for j in (-1,1):
    if truck or van:
     B(paint,(back,j*(w-.164),height*.639),(.155,.171,height-.328),.035)
     center=V((back-.079,j*(w-.164),height-.241))
     B(13,center,(.054,.151,.371),.026)
     B(19,center-X*.029,(.035,.13,.342),.015)
     if high:
      B(20,center-X*.05-Z*.067,(.013,.111,.063))
      B(18,center-X*.049+Z*.107,(.015,.119,.078))
    else:
     p=nose(j*.687,height-.143,.043)
     B(13,p,(.071,.481,.212),.029)
     B(19,p-X*.041,(.043,.465,.186),.019)
     if high:
      B(20,p-X*.064-Y*(j*.168),(.022,.094,.127))
      B(18,p-X*.062+Y*(j*.178),(.025,.078,.152))
      B(13,p-X*.07,(.014,.467,.011))
   if not gap:
    B(13,nose(0,height-.119,.025),(.049,.223,.071),.018)
    if high:
     B(11,nose(0,height-.105,.062),(.027,.162,.026))
     for side in (-1,1):E(13,nose(side*.754,.405,.022),nose(side*.754,height-.027,.022),.015)
  else:
   center=height-(.227 if truck else .171)
   broad=.443 if sedan else .494 if truck else .427
   tall=.163 if truck else .103
   # Slats track the same curved grille surface as the apertures, even
   # across a compressed nose. Never bridge the dent with a straight bar.
   divs=8 if high else 2
   def grille(y,z,d):return nose(y*broad/panelW,center+tall*z,d)
   ys=[j*2/divs-1 for j in range(divs+1)]
   loft(27,[[grille(y,z,.055) for y in ys] for z in (-1,0,1)])
   if high:
    for s in (-1,1):
     seam(11,[grille(y,s,.095) for y in ys],.016)
     E(10,grille(s,-1,.088),grille(s,1,.088),.02)
    for n in range(1,7 if truck else 5):
     if severed and n%3!=1:continue
     z=2*n/(7 if truck else 5)-1
     seam(trim if n%2 else 10,[grille(y,z,.084) for y in ys],.017)
    for y in ys[1:-1]:
     E(12,grille(y,-1,.068),grille(y,1,.068),.012)
    B(11,grille(0,0,.101),(.029,.121,.078),.008)
    B(6,grille(0,0,.119),(.009,.099,.057))
    B(13,nose(0,.439,.018),(.057,.712,.068),.017)
   else:
    for z in [-.67,0,.67]:seam(10,[grille(y,z,.089) for y in ys],.021)
   for j in (-1,1):
    widthLamp=panelW-broad-.018
    yLamp=j*(broad+widthLamp*.5+.013)
    q=V((front+.055,yLamp,center+.029))
    blown=headlightLost and j==cut
    B(13,q,(.078,widthLamp+.021,tall*1.89),.019)
    if variant in (0,3):
     count=1 if variant==0 else 2
     for i in range(count):
      p=q+V((.037,(i-(count-1)*.5)*.167,.013))
      radiusLamp=.105 if truck else .074
      A(10 if blown else 11,p,X,[(0,radiusLamp),(.023,radiusLamp),(.024,radiusLamp*.844),(.009,radiusLamp*.803)],16,True)
      if not blown or i:
       A(20,p,X,[(.008,radiusLamp*.844),(.029,radiusLamp*.67),(.036,radiusLamp*.25)],16)
      elif high:R(27,p,p+X*.014,radiusLamp*.77)
    elif not blown:
     B(20,q+V((.041,-.027*j,.006)),(.031,widthLamp-.086,.127 if not truck else .149),.013)
     if high:
      B(11,q+V((.059,j*.034,.004)),(.013,.014,.143))
      B(18,q+V((.044,j*(widthLamp*.5-.028),.008)),(.029,.044,.146))
    if high:
     B(18,q+V((.033,0,-tall-.036)),(.049,widthLamp*.671,.047),.013)
     if blown:
      R(10,q+X*.043,q+X*.058,.059,10)
      R(27,q+X*.052,q+X*.06,.047,10)
     if blown:
      cable(13,[q+V((.044,.074,0)),q+V((.133,.06,-.063)),q+V((.105,.007,-.191)),q+V((.061,.012,-.202))],.009,5)
  if high and ((k<0 and not gap) or (k>0 and seed%7==4 and not damaged)):
   B(10,(x+k*.197,0,.315),(.033,.338,.178),.014)
   if seed%9==5:card(g,30,(x+k*.218,0,.315),.328,.157,90*k)
   else:
    for side in (-1,1):R(11,(x+k*.207,side*.132,.376),(x+k*.225,side*.132,.376),.008,6)
 g.group()


def shovel(g):
 # Cable excavator, chain shoes, drive sprockets, articulated boom and magnet.
 B=g.block;E=g.beam;R=g.rod;A=g.axle;med=g.lod<2;high=g.lod==0
 B(12,(0,0,.91),(5.4,3.8,.73),.15)
 for s in (-1,1):
  y=s*2.08
  ring=[]
  for k in (-1,1):
   for j in range(10):
    t=(j/9-.5)*pi
    ring.append((k*(2.76+.74*cos(t)),.873+k*.74*sin(t)))
  g.shell(13,[[(x,v,z) for x,z in reversed(ring)] for v in (y-.54,y+.54)])
  if med:
   for j in range(-2,3):
    r=.687 if abs(j)==2 else .457
    A(10 if abs(j)==2 else 12,(j*1.38,y,.87 if abs(j)==2 else .662),(0,s,0),[(.524,r),(.63,r),(.64,r*.81),(.559,r*.74),(.553,r*.43),(.715,r*.354)],16)
   for i in range(-8,9):
    for h in (.101,1.645):B(12,(i*.34,y,h),(.311,1.19,.13))
   if high:
    for k in (-1,1):
     for i in range(1,8):
      t=(i/8-.5)*pi
      B(12,(k*(2.76+.78*cos(t)),y,.873+.78*sin(t)),(.262,1.19,.122),0,(0,90-degrees(t),0))
 A(12,(0,0,1.39),Z,[(0,1.83),(.25,1.94),(.49,1.94),(.53,1.75),(.84,1.69)],24)
 B(17,(-.63,0,2.38),(7.48,5.01,.57),.48)
 B(17,(-1.06,0,3.55),(6.12,4.14,1.94),.41)
 B(6,(-3.92,0,3.33),(1.2,4.59,1.75),.36)
 B(17,(-3.94,0,4.15),(1.26,4.55,.47),.39)
 for k in (-1,1):
  B(13,(-1.52,k*2.083,3.64),(2.93,.11,1.16))
  if med:
   for x in range(-8,9):B(17,(-1.44+.161*x,k*2.149,3.64),(.088,.098,1.181),0,(0,0,12))
   B(17,(.981,k*2.089,3.56),(1.65,.074,1.553),.043)
   for h in (3.15,3.95):B(10,(1.59,k*2.16,h),(.126,.04,.131))
   B(12,(.36,k*2.141,3.62),(.076,.056,.278))
   B(13,(-.81,k*2.451,2.579),(6.91,.236,.123))
   for j in range(9):R(18,(-4+j*.81,k*2.504,2.588),(-4+j*.81,k*2.504,3.64),.034)
   for z in (3.05,3.64):R(18,(-4,k*2.504,z),(2.48,k*2.504,z),.034)
 # Glass cage with pitched windshield and rain visor
 B(17,(2.93,-1.69,3.15),(2.13,1.67,1.42),.223)
 g.shell(15,[[(1.878,-2.445,3.72),(3.89,-2.445,3.72),(3.89,-.987,3.72),(1.878,-.987,3.72)],
             [(1.878,-2.445,5.48),(3.51,-2.445,5.48),(3.51,-.987,5.48),(1.878,-.987,5.48)]])
 B(17,(2.825,-1.698,5.56),(2.19,1.733,.166),.104)
 if med:
  for y in (-2.47,-.958):
   for t,p in [(1.86,1.86),(2.87,2.87),(3.93,3.52)]:E(17,(t,y,3.7),(p,y,5.56),.083)
  for y in (-2.181,-1.185):B(20,(3.945,y,3.255),(.116,.277,.233),.03)
  for i in range(8):R(10,(-2.39,-2.759,.696+.32*i),(-1.735,-2.759,.696+.32*i),.029)
  for x in (-2.39,-1.735):R(18,(x,-2.759,.696),(x,-2.759,3.134),.04)
  for y in (-1,1):
   R(12,(-2,y,4.4),(-2,y,5.88),.119,12)
   R(10,(-2,y,5.79),(-1.76,y,5.96),.131)
   B(28,(-4.553,y*1.205,3.556),(.028,1.243,.57))
  card(g,31,(2.838,-2.534,3.142),.676,.524)
 # Mast, twin hoists and diagonal bracing
 for k in (-1,1):
  for x in (-2.52,1.37):E(12,(x,k*.945,4.45),(-.83,k*.775,8.48),.243)
  if med:
   for z in (5.54,6.76):E(10,(-2.52+(z-4.45)*.421,k*.93,z),(1.37-(z-4.45)*.546,k*.93,z),.11)
 R(10,(-.83,-1.05,8.48),(-.83,1.05,8.48),.36,12)
 start=V((2.26,.39,3.43));end=V((20.73,.39,22.26))
 def corner(i,j):
  t=j/14
  m=.58+.6*sin(pi*t)
  return mix(start,end,t)+V((.762*m*(1 if i in (0,1) else -1),m*(1 if i in (0,3) else -1),-.762*m*(1 if i in (0,1) else -1)))
 for i in range(4):
  for j in range(14):
   a=corner(i,j);b=corner(i,j+1)
   E(12,a,b,.149)
   E(10 if j%3 else 12,a,corner((i+(1 if j%2 else -1))%4,j+1),.093)
   if med or j%4==0:E(12,a,corner((i+1)%4,j),.11)
 for k in (-1,1):
  R(27,(-.83,k*.74,8.48),end+Y*k*.64,.049)
  R(27,(-3.21,k*.74,4.411),(-.83,k*.74,8.48),.047)
  if med:R(27,(-.83,k*.74,8.48),corner(3 if k==1 else 2,8),.042)
 R(18,end-Y*1.06,end+Y*1.06,.542,16)
 base=V((20.73,.39,7.1))
 for k in (-1,1):
  R(27,end+Y*k*.46,base+Y*k*.218,.041)
  R(10,base,base+V((k*1.09,0,-1.83)),.054)
  R(10,base,base+V((0,k*1.09,-1.83)),.054)
 A(17,base,Z,[(-.411,.29),(.466,.29)],10)
 A(12,base,Z,[(-2.31,1.61),(-1.91,1.61),(-1.79,1.132),(-1.651,.967)],20)
 A(17,base,Z,[(-2.299,1.63),(-2.082,1.63)],20)

# Detailed salvage. All disconnected components are built in Blender.
# A module is one draw with an atlas, including its smaller torn sections.
def hose(g,pts,r,tile=13):
 rings=[];u=None
 for i,p in enumerate(pts):
  f=(pts[min(len(pts)-1,i+1)]-pts[max(i-1,0)]).normalized()
  if u==None:u,v=basis(f)
  else:
   v=f.cross(u).normalized()
   u=v.cross(f).normalized()
  sides=5 if not g.lod else 3
  rings.append([p+r*(cos(2*pi*j/sides)*u+sin(2*pi*j/sides)*v) for j in range(sides)])
 g.shell(tile,rings,False)

def refuse(g,shape,color,p):
 B=g.beam;R=g.rod;F=g.face
 if shape==0:
  # Torn folded quarter panel with inner skin and a folded lip.
  lines=[(p(-.52,-.35,.04),p(.48,-.4,.11)),(p(-.47,-.27,.13),p(.5,-.31,.24)),
    (p(-.44,.15,.115),p(.52,.23,-.04)),(p(-.54,.39,-.07),p(.43,.34,-.16))]
  if g.lod:lines.pop(1)
  g.shell(color,[[a,b,b-Z*.017,a-Z*.017] for a,b in lines])
 elif shape==1:
  # Pinched channel section.
  a,b,c=p(-.93,0,0),p(.27,.015,.045),p(.88,-.088,-.13)
  B(color,a,b,.084,.098);B(color,b,c,.084,.098)
  if not g.lod:
   for s in (-.058,.058):
    B(10,p(-.93,0,s),p(.27,.015,.045+s),.173,.016)
    B(10,p(.27,.015,.045+s),p(.88,-.088,-.13+s),.173,.016)
 elif shape==2:
  # Window or door surround. Open centre, gutters, cross brace.
  a=[p(-.6,-.46,0),p(.55,-.4,.06),p(.33,.31,.08),p(-.45,.31,.01)]
  for i in range(4):B(color,a[i-1],a[i],.052,.065)
  B(10,p(-.57,-.3,0),p(.51,-.24,.059),.04)
  if not g.lod:
   B(color,p(-.16,-.37,.024),p(-.215,.32,.045),.024)
   B(14,p(-.38,.268,.012),p(.3,.27,.078),.019)
 elif shape==3:
  # Exhaust, torn insulation and coupling.
  path=[p(-.95,-.16,0),p(-.3,-.15,.095),p(.12,.15,.17),p(.84,.16,.03)]
  for i in range(3):R(color,path[i],path[i+1],.049,7,cap=False)
  R(10,p(-.8,-.157,.022),p(-.424,-.154,.071),.123,9)
 elif shape==4:
  # Salvaged finned heat exchanger with end tanks.
  B(13,p(-.52,0,.0),p(.52,0,0),.05,.05)
  for s in (-1,1):
   B(color,p(s*.47,-.32,0),p(s*.47,.32,0),.097,.084)
   B(10,p(-.46,.31*s,0),p(.46,.31*s,0),.052)
  F(13,[p(-.46,-.31,0),p(.46,-.31,0),p(.46,.31,0),p(-.46,.31,0)])
  for i in range(0,22,1 if g.lod==0 else 4):
   x=(i-10.5)*.039; B(10,p(x,-.3,.019),p(x,.3,.019),.017,.041)
  R(10,p(.46,-.21,0),p(.46,-.21,.171),.038,6)
 elif shape==5:
  for k in range(3 if not g.lod else 1):
   pts=[]
   for i in range(24):
    t=i*.322+k*.81
    pts.append(p((.57+.08*cos(4*t+k))*cos(t),.51*sin(t)+.076*k,.079*sin(3*t+k)+.12*k-.019*i))
   hose(g,pts,.025 if k==0 else .015,14 if k!=2 else 21)
 else:
  g.tire(p(0,0,0),p(0,0,1)-p(0,0,0),.332,shape==7)

def scrap(g,rx,ry,h,amount,seed):
 # Jumbled layers run down to soil level, including the lowest-poly version.
 rng=random.Random(seed);U=rng.uniform;C=rng.choice
 n=23
 rings=[]
 for k in range(6):
  ring=[]
  for i in range(n):
   t=2*pi*i/n;s=U(.79,1.08)*[.96,.894,.755,.57,.31,.105][k]
   z=[-.043,.224,.398,.554,.771,.878][k]*U(.781,1.118)
   ring.append((s*cos(t)*rx,s*sin(t)*ry,z*h))
  rings.append(ring)
 g.shell(13,rings)
 for i in range(amount):
  t=U(0,2*pi);r=U(.07,1.071)**.67
  pos=V((r*rx*cos(t),r*ry*sin(t),max(.04,(.976-r**1.59)*h*U(.817,1.062)) ))
  color=C([10,12,10,21,22,12,8,2,7,21,13,11,4,0,5])
  w=U(.47,1.439);d=U(.338,1.198)
  turn=mat((U(-52,64),U(-69,75),U(0,360)))
  def p(x,y,z):return pos+turn@V((x*w,y*d,z))
  if g.lod==2 and i>amount*.148:break
  if g.lod==1 and i>amount*.52:break
  if i%31==1 and not g.lod:refuse(g,5,13,p)
  elif i%26==2 and g.lod<2:refuse(g,6,color,p)
  elif i%37==4 and not g.lod:refuse(g,4,color,p)
  elif i%10==0:refuse(g,2,color,p)
  elif i%7==0:refuse(g,1,color,p)
  elif i%8==0:refuse(g,3,color,p)
  elif i%5==1 and not g.lod:refuse(g,0,color,p)
  else:
   a=p(-.47,-.5,.04);b=p(.51,-.5,-.137);c=p(.536,.28,.036);e=p(-.5,.33,.138)
   g.face(color,[a,b,c,e])
   g.face(color,[e,c,p(.43,.58,.181),p(-.34,.66,.28)])
   if not g.lod:g.face(color,[a,e,p(-.572,.23,-.043),p(-.687,-.405,-.21)])
   g.face(12,[a,b,p(.43,-.45,-.188),p(-.45,-.5,-.043)])

def overflow(g):
 # A skip in the middle of unloading; hardware stays fixed across LODs.
 dumpster(g,0,True)
 g.group((-2.84,.49,0));scrap(g,2.921,3.519,2.993,392,873);g.group()
 g.group((-1.29,-3.193,0));scrap(g,2.53,1.737,1.093,157,1201);g.group()
 fixed=[
 (4,8,-2.91,-2.27,1.56,68,7,-24),(2,5,-2.49,.051,2.87,33,12,-28),
 (0,3,-1.69,-.88,2.346,13,-56,30),(3,21,-1.521,-1.67,1.985,14,-37,32),
 (7,14,.32,-1.42,2.62,64,-39,8),(2,10,-.62,.73,2.71,44,23,9),
 (0,8,-.74,-2.05,2.39,18,24,16),(1,12,-3.18,.81,2.83,-5,-49,17),
 (4,10,-.53,1.412,2.63,81,12,21),(2,7,-4.32,-1.83,1.11,65,21,30),
 (5,13,-1.37,.46,2.849,45,11,42),(5,13,-.253,-1.04,2.966,24,17,31),
 (6,14,-3.12,-4.042,.32,76,26,23),(3,11,-.19,-3.838,.673,0,18,16)]
 for j,(k,c,x,y,z,rx,ry,rz) in enumerate(fixed):
  if g.lod==2 and k in [4,5,6,7]:continue
  g.group((x,y,z),(rx,ry,rz))
  refuse(g,k,c,lambda a,b,c:V((a*1.42,b*1.19,c)))
 g.group()
 if g.lod==2:return
 rng=random.Random(725);U=rng.uniform
 for j in range(8 if not g.lod else 3):
  pts=[]
  for i in range(25):
   t=i*pi/10+j*.421
   pts.append(V((-.11+.87*cos(t)+.078*sin(3*t+j),-.41+.93*sin(t)+.071*j+.087*cos(4*t),2.71+.411*sin(t+j*.51)+.253*sin(2*t+j))))
  hose(g,pts,U(.018,.032),[13,14,12][j%3])
 for j in range(4):
  hose(g,[V((-.47+.119*j+(.16+.014*i)*cos(.64*i+.43*j)+.034*i*sin(4*j),-1.11-i*(.238+.028*sin(2*j))+.061*sin(i),max(.038,2.681+.155*sin(.76*i+j*.7)-max(0,i-7-j*.37)*(.296+.036*cos(j))))) for i in range(19)],.024,14)
 for j in range(57 if not g.lod else 23):
  a=U(-3.13,-.42);dist=U(3.84,5.1)
  x=dist*cos(a)-1.345;y=1.054*dist*sin(a)-.73
  g.group((x,y,.097),(U(-22,22),U(-22,22),U(0,360)))
  start=len(g.v)
  if j%9==0:g.tire((0,0,.024),Z,.333,j%18==0)
  elif j%5==0:g.rod(12,(-.54,0,0),(.29,.24,.051),.057,8)
  else:refuse(g,j%3,[10,21,12,4,5][j%5],lambda a,b,c:V((.61*a,.42*b,.46*c)))
  lift=.009-min(pt.z for pt in g.v[start:])
  for pt in g.v[start:]:pt.z+=lift
 g.group()
def dumpster(g,tile,filled):
 B=g.block;E=g.beam
 for k in (-1,1):
  B(12,(k*.615,0,.122),(.144,5.71,.222))
  B(tile,(k*1.232,0,1.126),(.084,5.988,1.933))
  B(tile,(0,k*2.951,1.126),(2.414,.102,1.928))
  for z in (.268,2.028):
   B(tile,(k*1.241,0,z),(.164,6.119,.155),.031)
   B(tile,(0,k*2.984,z),(2.589,.167,.155),.024)
  if g.lod<2:
   for i in range(9):
    B(tile,(k*1.316,-2.861+i*.712,1.14),(.116,.123,1.757),.016)
   for i in range(-1,2):B(tile,(i*.788,k*3.073,1.124),(.124,.114,1.719),.023)
   B(28,(k*.488,-3.027,1.685),(.525,.023,.228))
   if not g.lod:
    g.rod(12,(k*.918,-3.135,.892),(k*.918,-3.135,2.067),.034)
    for z in (.949,1.833):B(10,(k*.918,-3.15,z),(.124,.137,.118))
 B(12,(0,0,.192),(2.439,5.887,.105))
 if filled:
  g.group((0,0,1.82));scrap(g,1,2.57,.733,96,3011+tile);g.group()
 else:
  card(g,31,(0,-3.153,1.221),.691,.478)
def workbench(g):
 # Salvaged shop table. Leave centre clear for the transit case.
 B=g.block;E=g.beam;R=g.rod
 for k in (-1,1):
  for j in (-1,1):
   x=k*1.327;y=j*.386
   B(12,(x,y,.377),(.072,.072,.756),.009)
   B(10,(x,y,.028),(.144,.144,.052),.012)
   if not g.lod:
    R(11,(x,y,.795),(x,y,.8),.013,8)
    E(12,(x,y,.458),(x*.791,y,.724),.034)
  B(3,(0,k*.409,.693),(2.832,.071,.118))
  B(3,(k*1.345,0,.308),(.064,.824,.07))
 B(12,(0,.377,.276),(2.686,.083,.061))
 for i in range(6):B(23,(0,(i-2.5)*.167,.768),(3,.165,.064),.011)
 for k in (-1,1):B(10,(k*1.46,0,.757),(.079,1.022,.085),.01)
 if g.lod<2:
  for i in range(3):
   g.axle([0,5,3][i],(1.127+.097*i,.285-.11*i,.8),Z,[(0,.045),(.014,.049),(.199,.047),(.216,.034)],10)
   R(13,(1.127+.097*i,.285-.11*i,1.015),(1.127+.097*i,.285-.11*i,1.053),.023)
  B(1,(-1.136,.193,.935),(.324,.316,.25),.044)
  B(10,(-1.136,.118,1.13),(.209,.183,.217))
  for j in (-1,1):
   B(1,(-1.136,.118+j*.12,1.194),(.24,.075,.209),.016)
   B(10,(-1.136,.118+j*.12,1.281),(.268,.063,.078))
  R(11,(-1.136,-.226,1.137),(-1.136,.423,1.137),.026)
  R(10,(-1.164,-.214,1.01),(-1.094,-.214,1.261),.015)
  for i in range(3):R(10,(-.976,-.282+.036*i,.814),(-.613,-.324+.04*i,.815),.012)

from math import degrees
module("Pendulum",shovel,[proxy(-.14,0,.859,6.913,5.17,1.697),proxy(-.59,0,3.052,7.627,4.424,2.919),proxy(2.948,-1.719,4.269,1.916,1.55,2.532)],size=31)
module("Return",workbench,[proxy(0,0,.399,3.01,1.012,.799)],levels=2,size=3)
place("Pendulum",23,18,yaw=34)
place("Return",0,1)
for i,t in enumerate([0,22,3,7]):
 module("RollOff"+str(i),lambda g:dumpster(g,t,i!=0),[proxy(0,0,1.052,2.61,6.083,2.104)],size=7)
place("RollOff0",-3.61,-4.76,yaw=-3)

def tin(g,w,h,tile,center=(0,0,0),yaw=0,pitch=.142):
 # Roll formed galvalume panel with shallow trapezoid corrugations.
 p=V(center);m=mat((0,0,yaw));n=max(2,round(w/pitch))
 a=0
 for i in range(n if not g.lod else 1):
  for b,d in ([(i+.486,.026),(i+.701,0),(i+.817,0),(i+1,.026)] if not g.lod else [(n,.018)]):
   u=a/n;v=b/n;prev=.026 if a%1<.52 else 0
   g.face(tile,[p+m@V((x*w-w/2,-y,z*h-h/2)) for x,y,z in [(u,prev,0),(v,d,0),(v,d,1),(u,prev,1)]],[(u,0),(v,0),(v,1),(u,1)])
   a=b
def fence(g,t):
 B=g.block;E=g.beam;R=g.rod;rng=random.Random(920+t)
 for i in range(8):
  tile=rng.choice([22,10,8,21,5,10,4,8]);height=rng.uniform(2.435,2.597)
  tin(g,1.251,height,tile,((i-3.5)*1.25,0,height*.5))
 for z in (.416,1.919):B(12,(0,.059,z),(10,.088,.084))
 for j in range(4):
  x=j*2.5-5
  R(12,(x,.127,0),(x,.127,2.581),.057,8)
  if g.lod<2:
   E(12,(x,.127,2.576),(x,-.285,3.126),.047)
   if not g.lod:
    for z in (.416,1.919):R(10,(x,-.044,z),(x,.136,z),.023)
 if g.lod<2:
  for i in (.3,.65,1):
   p=mix((0,.127,2.576),(0,-.285,3.126),i)
   R(27,p-X*5,p+X*5,.011,4)
  if t==2:card(g,31,(2.002,-.053,1.536),.663,.518)
def entrance(g):
 B=g.block;R=g.rod;E=g.beam;med=g.lod<2
 for k in (-1,1):
  x=5.823*k
  R(12,(x,0,0),(x,0,7.885),.166,12)
  R(10,(x,0,.063),(x,0,.957),.196,12)
  R(18,(x,0,.077),(x,0,.843),.202,12)
  E(12,(x,0,3.776),(k*3.47,0,6.115),.166)
  E(12,(x,0,7.761),(k*3.451,0,6.052),.173)
  # Retracted sliding gates leave the full lane clear.
  for z in (.149,1.546,2.986):B(3,(k*8.829,-.347,z),(5.692,.121,.137))
  for j in range(4):
   B(3,(k*(6.041+j*1.854),-.347,1.543),(.138,.127,2.963))
   if j<3:
    E(12,(k*(6.041+j*1.854),-.345,.226),(k*(7.895+j*1.854),-.345,2.916),.076)
    tin(g,1.755,2.73,3,(k*(6.948+j*1.854),-.235,1.572))
  card(g,31,(k*6.909,-.439,1.845),.836,.631)
  for y in (-1.651,1.616):
   R(18,(x,y,0),(x,y,.981),.109,12)
   for z in (.534,.778):R(6,(x,y,z),(x,y,z+.125),.112,12)
  if med:
   for j in range(3):
    R(12,(x,-.682,.96+j*.643),(x,-.369,.96+j*.643),.077)
   B(28,(k*6.036,-.425,.858),(.157,.013,1.135))
 for z in (5.158,7.918):
  B(12,(0,0,z),(12.154,.285,.233),.04)
  if med:B(10,(0,-.196,z),(12.19,.133,.077))
 B(12,(0,-.032,6.537),(10.864,.231,2.73),.023)
 card(g,29,(0,-.162,6.532),10.779,2.637)
 card(g,29,(0,.097,6.532),10.779,2.637,180)
 for x in range(-5,6,2):
  E(12,(x,.125,5.189),(x,.125,7.92),.07)
 for x in (-3.57,0,3.57):
  for k in (-1,1):
   R(12,(x,0,7.922),(x,k*.622,8.371),.049)
   R(12,(x,k*.618,8.365),(x,k*1.193,8.373),.047)
   g.axle(12,(x,k*1.193,8.37),(0,k*.33,1),[(-.21,.326),(-.19,.33),(-.031,.153),(.132,.066)],12)
   if med:R(20,(x,k*1.264,8.148),(x,k*1.187,8.345),.198,12)
def cabin(g):
 B=g.block;E=g.beam;R=g.rod
 # Decommissioned portable scale office on sleepers, shutters down.
 for x in (-3.91,-1.47,1.47,3.91):B(12,(x,0,.164),(.322,4.234,.324),.07)
 B(10,(0,0,.351),(8.958,4.23,.177),.033)
 for k in (-1,1):
  for j in range(5):tin(g,1.777,2.863,8 if j!=4 else 5,((j-2)*1.777,k*2.042,1.826),180 if k>0 else 0)
  tin(g,4.121,2.86,8,(k*4.426,0,1.826),k*90)
  for x in (-4.414,4.414):B(12,(x,k*2.051,1.783),(.116,.13,2.937))
  for z in (.616,.833):
   B(3,(0,k*2.088,z),(8.91,.068,.134))
   B(3,(k*4.474,0,z),(.066,4.16,.128))
  # Recessed sliding panes with two different blinds.
  for x in (-2.823,2.788):
   B(13,(x,k*2.122,1.959),(1.878,.073,1.411))
   B(15,(x,k*2.16,1.944),(1.771,.04,1.303))
   for z in (1.281,2.627):B(11,(x,k*2.204,z),(1.898,.123,.057))
   for u in (-.906,0,.906):B(10,(x+u,k*2.197,1.943),(.049,.073,1.332))
   B(3,(x,k*2.39,2.806),(2.205,.79,.068),.02,(k*-17,0,0))
   if g.lod<2:
    for i in range(6 if x>0 else 11):B(5,(x,k*2.196,2.538-i*.092),(1.786,.071,.082),0,(k*16,0,0))
    for j in (-1,1):E(10,(x+j*.84,k*2.183,2.13),(x+j*.84,k*2.778,2.671),.026)
 B(8,(0,0,3.271),(9.311,4.493,.158),.086)
 B(12,(0,0,3.185),(9.133,4.343,.115))
 B(13,(0,-2.16,1.562),(1.282,.154,2.372))
 B(3,(0,-2.241,1.552),(1.166,.084,2.258),.018)
 B(15,(0,-2.303,2.068),(.78,.033,.69))
 card(g,31,(0,-2.347,1.997),.58,.403)
 R(11,(.446,-2.239,1.361),(.446,-2.418,1.361),.052)
 for i in range(2):B(10,(0,-2.683-.344*i,.093*(2-i)),(1.752,.811+.331*i,.185*(2-i)),.028)
 B(12,(2.472,0,3.465),(2.42,1.53,.271))
 B(8,(2.472,0,3.931),(2.131,1.28,.732),.063)
 for k in (-1,1):
  B(13,(2.453,k*.662,3.954),(1.91,.071,.504))
  if g.lod<2:
   for j in range(6):B(10,(2.458,k*.688,3.745+j*.082),(1.916,.065,.044))
 for x in (-3.415,-2.226):
  R(12,(x,.83,3.24),(x,.83,4.36),.104,12)
  R(10,(x,.83,4.332),(x,.83,4.501),.222,12,.079)
 if g.lod<2:
  for k in (-1,1):
   for j in range(13):B(10,((j-6)*.692,k*1.137,3.359),(.034,2.231,.018))
  for k in (-1,1):
   R(10,(k*.93,-2.456,.274),(k*.93,-2.456,1.452),.032)
   R(10,(k*.93,-3.546,.072),(k*.93,-3.546,1.074),.032)
   R(10,(k*.93,-3.546,1.074),(k*.93,-2.456,1.452),.032)
  B(10,(4.734,-.791,1.423),(.419,.797,.951))
  for j in (-1,1):R(12,(4.743,-.793+j*.224,.087),(4.743,-.793+j*.224,1.981),.033)
  R(12,(-3.928,-1.833,3.288),(-3.928,-1.833,6.913),.035)
  for j in range(-3,4):R(10,(-4.794,-1.832+.194*j,6.721),(-3.091,-1.832+.194*j,6.721),.018)
  R(10,(-3.928,-2.547,6.721),(-3.928,-1.106,6.721),.021)

def silo(g):
 B=g.block;E=g.beam;R=g.rod;A=g.axle
 for x in (-2.27,2.27):
  for y in (-2.27,2.27):
   B(10,(x,y,.316),(.923,.903,.626),.109)
   B(12,(x,y,3.861),(.251,.276,6.958))
   E(12,(x,y,.887),(-x,y,6.858),.126)
   E(12,(x,y,.887),(x,-y,6.858),.126)
 A(10,(0,0,0),Z,[(2.794,.564),(3.748,.567),(6.896,3.301),(7.346,3.32)],24)
 A(8,(0,0,0),Z,[(7.32,3.205),(17.914,3.205),(19.043,.39),(19.41,.386)],32)
 for z in (7.534,10.088,12.681,15.224,17.832):R(12,(0,0,z),(0,0,z+.126),3.249,32)
 for z in (15.63,16.458):R(0,(0,0,z),(0,0,z+.699),3.237,32)
 if g.lod<2:
  for x in (-.327,.327):R(12,(x,-3.593,0),(x,-3.593,18.783),.038)
  for i in range(58):
   z=i*.317+.144;R(12,(-.327,-3.593,z),(.327,-3.593,z),.031)
  for i in range(14):A(12,(0,-3.619,3.887+i*1.056),Z,[(0,.533),(.057,.533),(.057,.503),(0,.503)],12,True)
  for k in (-1,1):
   R(12,(k*3.373,0,0),(k*3.373,0,19.363),.109)
   R(10,(k*3.373,0,19.363),(0,0,19.363),.114)
def flood(g):
 R=g.rod;B=g.block;E=g.beam
 R(12,(0,0,0),(0,0,11.882),.236,10,.126)
 R(18,(0,0,.015),(0,0,1.31),.247,10)
 for z in (.612,1.068):R(6,(0,0,z),(0,0,z+.13),.251,10)
 for k in (-1,1):
  E(12,(0,0,10.681),(k*1.61,0,11.824),.088)
  for j in (1,2):
   x=k*(j-.5)*.833
   B(12,(x,-.219,11.748),(.796,.414,.663),.052,(26,0,0))
   B(20,(x,-.426,11.644),(.711,.035,.532),.021,(26,0,0))
 B(10,(0,0,11.818),(3.446,.168,.139))
 B(10,(0,-.211,1.825),(.563,.287,.792),.031)

for i in range(4):module("Tin"+str(i),lambda g:fence(g,i),[proxy(0,.034,1.275,10,.19,2.55)],size=10)
module("SouthValley",entrance,[proxy(k*8.793,0,1.518,6.132,.867,3.036) for k in (-1,1)]+[proxy(0,0,6.51,11.972,.338,2.868)]+[proxy(k*5.823,j*1.625,.478,.255,.255,.956) for k in (-1,1) for j in (-1,1)],size=13)
module("Scales",cabin,[proxy(0,0,1.65,8.986,4.379,3.314),proxy(0,-2.878,.199,1.756,1.49,.398)],size=11)
module("Hopper",silo,[proxy(0,0,9.428,4.887,4.991,18.856)],size=21)
module("Flood",flood,[proxy(0,0,5.811,.423,.433,11.622)],size=12)
place("SouthValley",0,-84.4)
rnd=random.Random(3872);U=rnd.uniform;C=rnd.choice
for k in (-1,1):
 for j in range(10):place("Tin"+str(rnd.randrange(4)),k*(10.482+9.95*j),-84.43)
 for j in range(17):place("Tin"+str(rnd.randrange(4)),k*104.782,-79.466+9.935*j,yaw=90*k)
for j in range(21):place("Tin"+str(rnd.randrange(4)),-99.812+j*9.98,84.43,yaw=180)
place("Scales",-11.61,-75.632,yaw=90)
place("Scales",-84,52.4,yaw=11)
for x in [57.87,65.681,73.492]:place("Hopper",x,74.9,yaw=19 if x>63 else -21,scale=.938 if x>67 else 1)
for x,y,a in [(-18,-73,38),(19,-75,-48),(-62,-54,9),(-77,19,-79),(18,-39,117),(10,9,-36),(-20,21,55),(45,39,133),(74,-43,67),(28,72,-12),(-35,70,23),(-82,71,-9)]:
 place("Flood",x,y,yaw=a)

def workshop(g):
 # Breaker's bay with weathered translucent-looking corrugated roof,
 # exposed truss gutters, a chain hoist and open front. Width 17m.
 B=g.block;E=g.beam;R=g.rod;A=g.axle;med=g.lod<2
 for i in range(-2,3):
  x=4.201*i
  for k in (-1,1):
   B(10,(x,k*4.106,.198),(.572,.572,.398),.042)
   B(3,(x,k*4.106,2.623),(.186,.186,5.241))
   E(12,(x,k*4.62,4.809),(x,0,6.41),.166)
   E(12,(x,0,4.851),(x,k*4.25,4.851),.118)
   E(3,(x,k*4.106,3.414),(x,k*2.568,4.793),.107)
   if med:
    for j in range(3):E(10,(x,k*j*1.1,4.879),(x,k*(j+1)*1.1,6.362-(j+1)*.38),.072)
  E(12,(x,0,4.819),(x,0,6.32),.142)
 for k in (-1,1):
  B(12,(0,k*4.639,4.827),(17.778,.195,.18))
  for j in range(4):B(10,(0,k*(.354+1.316*j),6.348-(.354+1.316*j)*.357),(17.6,.096,.127))
  for j in range(13):
   x=1.36*(j-6)
   B(8 if j not in (1,5,11) else 5,(x,k*2.354,5.728),(1.36,5,.074),0,(-19.1*k,0,0))
   if med:
    for t in range(5):B(10,(x+(t-2)*.272,k*2.36,5.776),(.038,5,.037),0,(-19.1*k,0,0))
  tin(g,4.193,4.539,8,(k*8.404,2.031,2.361),k*90)
  B(12,(k*8.43,0,3.859),(.154,8.231,.142))
 for i in range(8):tin(g,2.102,4.737,4 if i in (0,5) else 8,((i-3.5)*2.1,4.135,2.389),180)
 B(18,(0,-.637,4.576),(16.949,.247,.245))
 for j in (-1,1):
  B(12,(0,-.637,4.576+j*.132),(16.978,.412,.066))
 B(18,(2.353,-.635,4.31),(.712,.654,.322))
 R(6,(2.353,-.635,4.289),(2.353,-.635,2.193),.026)
 R(18,(2.353,-.897,2.312),(2.353,-.423,2.312),.218,12)
 if med:
  for i in range(8):
   t=pi*(.44+i*.162)
   R(12,(2.353+.151*cos(t),-.635,2.018+.151*sin(t)),(2.353+.151*cos(t+.511),-.635,2.018+.151*sin(t+.511)),.033)
  for i in range(3):
   for j in (-1,1):B(10,(j*6.132,3.396,.25+i*.796),(3.932,1.08,.087))
   for j in (-1,1):
    for k in (-1,1):B(10,(j*6.132+k*1.886,3.135,1.074),(.066,.066,2.103))
  for i in range(6):
   for k in (-1,1):B([3,5,12,10][(i+k)%4],(k*(4.782+.55*i),3.431,1.264),(.472,.677,.332),.034)
  card(g,31,(-3.144,4.064,1.892),.972,.66)
  for x in (-5.191,5.191):
   B(28,(x,-4.717,4.855),(2,.022,.196))
 # White and yellow painted bollard sleeves
 for i in range(-2,3):
  for z in (.397,1.057):B(18,(4.201*i,-4.102,z+.169),(.198,.198,.338))

def stackparts(g,variant):
 B=g.block;E=g.beam;R=g.rod;A=g.axle
 high=g.lod==0;med=g.lod<2
 rng=random.Random(137+variant);U=rng.uniform
 if variant==0:
  for j in range(5):
   x,y,k=[(-.803,-.083,4),(.05,-.21,6),(.751,.121,3),(.436,.89,2),(-.385,.776,4)][j]
   for i in range(k):
    if med:g.tire((x+U(-.067,.067),y+U(-.067,.067),.111+i*.216),Z,.351,rim=i==k-1 and j==1)
   if not med:R(14,(x,y,0),(x,y,k*.216),.341,7)
  if med:g.tire((.656,-.719,.338),(.133,1,.49),.351)
 if variant==1:
  for j,(x,y) in enumerate([(-.65,.192),(.03,.241),(.69,.168),(-.342,-.462),(.384,-.517)]):
   colour=[3,12,0,1,7][j]
   A(colour,(x,y,0),Z,[(.013,.318),(.047,.326),(.076,.314),(.863,.314),(.885,.332),(.922,.329),(.921,.299),(.911,.293)],16)
   if med:
    for z in (.276,.597):R(10,(x,y,z),(x,y,z+.031),.327,16)
    R(12,(x+.177,y,.897),(x+.177,y,.944),.057)
    card(g,28,(x,y-.323,.457),.19,.162)
 if variant==2:
  for k in range(5):
   g.group((U(-.081,.081),U(-.042,.042),k*.157),(0,0,U(-8,8)))
   for j in (-1,0,1):B(23,(.611*j,0,.063),(.088,1.092,.131))
   if med:
    for j in range(7):B(23,(0,(j-3)*.153,.143),(1.401,.136,.03))
   else:B(23,(0,0,.143),(1.4,1.016,.031))
  g.group()
  for i in range(3):
   B(12,(-.233+i*.287,.118,.954),(.226,.531,.356),.048)
   B(10,(-.233+i*.287,.118,1.16),(.247,.576,.081),.021)
   if med:
    for k in (-1,1):R(11,(-.233+i*.287,.117+k*.217,1.19),(-.233+i*.287,.117+k*.217,1.236),.026)
 if variant==3:
  for j in range(5):
   g.group((U(-.89,.89),U(-.391,.391),.201+.128*j),(U(-5,5),U(-23,23),U(-19,19)))
   B(12,(0,0,0),(1.861,.059,.418),.024)
   B(10,(0,0,.214),(1.916,.24,.051))
   B(21,(0,0,-.214),(1.916,.24,.051))
   if med:
    R(12,(-1,-.28,0),(1.11,-.28,0),.127,9)
    R(10,(-1.06,-.28,0),(-.92,-.28,0),.157,9)
  g.group()
def tumble(g,seed):
 # Two leaf shapes per angled twig keep cover readable at eye level.
 rng=random.Random(seed);U=rng.uniform
 for j in range(28 if not g.lod else 18):
  t=j*2.4;d=V((cos(t),sin(t),0));side=Z.cross(d)
  length=U(.372,1.024);height=U(.53,1.222)*(.834+.327*(1-length))
  p=d*.058;q=d*length+Z*height
  m=mix(p,q,.516)+d*.102+side*U(-.062,.062)
  if not g.lod:
   g.rod(23,p,m,.012,4,.008,False)
   g.rod(23,m,q,.008,4,.004,False)
  for i in range(7 if not g.lod else 4):
   a=mix(m,q,i/6 if not g.lod else i/3)
   k=(-1)**i
   b=a+d*U(.035,.136)+side*U(.061,.208)*k+Z*U(.036,.202)
   e=d*.028+Z*.038 if not g.lod else d*.081+Z*.078
   if not g.lod:g.rod(23,a,b,.006,4,.002,False)
   col=25 if i%3 else 26
   g.face(col,[a,mix(a,b,.62)+e,b,mix(a,b,.48)-e])
   if not g.lod:
    for k in (-1,1):
     c=mix(a,b,.38)
     g.face(col,[c,c+side*.046*k+Z*.058,b+side*.073*k+Z*.042,c+side*.077*k])
  if not g.lod:
   for s in (-1,1):
    p=d*U(.179,.675);h=U(.117,.415)
    g.face(26,[p,p+side*.017,p+Z*h+side*s*.076])
YARD_GRADE=.007
def litter(g,seed):
 # Preserve the scattering sequence, separating intersecting fragments locally.
 rng=random.Random(seed);U=rng.uniform
 detail=random.Random(seed+850);D=detail.uniform
 occupied=[]
 for j in range(34):
  start=len(g.v)
  x=U(-2.741,2.741);y=U(-1.551,1.551);crush=U(.56,.94)
  g.group((x,y,0),(U(-3,3),U(-1.2,1.2),U(-180,180)))
  if j%8==0:
   # Buckled tin with a pinched waist, rolled edges and bare metal ends.
   rings=[]
   for u,r in [(-.095,.034),(-.078,.043),(D(-.034,.036),.043),(.073,.043),(.091,.036)]:
    ring=[]
    for k in range(6):
     a=k*pi/3
     dent=D(.24,.62) if len(rings)==2 and k in (1,2) else 1
     ring.append((u,r*cos(a)*dent,r*sin(a)*dent*crush))
    rings.append(ring)
   g.shell([0,5,8,7][j//8%4],rings,False)
   g.face(10,rings[0],flip=True);g.face(11,rings[-1])
  elif j%5==1:
   # Mitred elbow so the short arm also rests on the dirt.
   rings=[]
   for u,v,dx,dy in [(-.237,0,0,1),(.224,0,-1,1),(.224,D(.062,.16),-1,0)]:
    rings.append([(u+dx*.014*cos(t),v+dy*.014*cos(t),.014*sin(t)) for t in (k*2*pi/5 for k in range(5))])
   g.shell(12,rings,False);g.face(10,rings[0],flip=True);g.face(10,rings[-1])
  elif j%3==0:
   # Torn offcuts. Fold a corner upward and keep a visible cut edge.
   rings=[]
   for k in range(3+j%2):
    u=-.092+.18*k/(2+j%2)
    a=(u,D(-.123,-.079),D(0,.012))
    b=(u+D(-.013,.018),D(.084,.129),D(.024,.058) if k==1 else D(0,.013))
    rings.append([a,b,V(b)+Z*.003,V(a)+Z*.003])
   g.shell(detail.choice([8,10,12,21,2]),rings)
  else:
   v=U(.031,.14)
   foot=[(v*D(.38,.56)*cos(a),v*D(.29,.48)*sin(a)) for a in (k*2*pi/5 for k in range(5))]
   g.shell(rng.choice([12,21,24,24,24,10]),[[(a,b,0) for a,b in foot],
    [(a*D(.48,.98),b*D(.52,.96),v*D(.138,.47)) for a,b in foot]])
  # Ground each independent fragment after rotation, not by its pivot.
  points=g.v[start:]
  dz=YARD_GRADE-min(pt.z for pt in points)
  x0=min(p.x for p in points);x1=max(p.x for p in points)
  y0=min(p.y for p in points);y1=max(p.y for p in points)
  for i in range(160):
   r=i*.004
   dx=r*cos(i*2.4);dy=r*sin(i*2.4)
   if all(x1+dx+.01<a or x0+dx>b+.01 or y1+dy+.01<c or y0+dy>d+.01 for a,b,c,d in occupied):
    occupied.append((x0+dx,x1+dx,y0+dy,y1+dy))
    break
  else:raise ValueError(f'No clear spot for loose scrap {seed}:{j}')
  for pt in points:pt+=V((dx,dy,dz))
 g.group()
def tirebay(g):
 B=g.block
 for x in (-2.873,0,2.873):
  for k in (-1,1):B(3,(x,k*.304,1.281),(.068,.068,2.559))
 for j in range(3):
  for k in (-1,1):B(18,(0,k*.238,.153+j*.807),(5.807,.069,.061))
  if g.lod<2:
   for i in range(20):
    if (i+j*7)%7 not in (3,5) and i not in (9,10):
     g.tire(((i-9.5)*.28,0,.454+j*.807),X,.362,rim=(i+j)%3==0)
  else:
   for k in (-1,1):g.rod(14,(k*.159,0,.454+j*.807),(k*2.811,0,.454+j*.807),.337)

def terrain(g):
 # Short irregular skirt against the existing desert avoids a razor-straight seam.
 rng=random.Random(551)
 def face(pts):g.face(-1,pts,[(x/210+.5,y/170+.5) for x,y,z in pts])
 z=YARD_GRADE
 face([(-105,-85,z),(105,-85,z),(105,85,z),(-105,85,z)])
 for i in range(4):
  turn=mat((0,0,90*i))
  n,w,h=(70,105,85) if i%2==0 else (60,85,105)
  a=b=None
  for j in range(n+1):
   x=(2*j/n-1)*w
   d=rng.uniform(.31,1.969)
   if i==0 and abs(x)<8:d=.072
   p=turn@V((x,-h,z));q=turn@V((x*(w+d)/w,-h-d,-.071))
   if j:face([a,b,q,p])
   a,b=p,q
def terrain_material():
 nt=dirt.node_tree
 sh=next(n for n in nt.nodes if n.type=='BSDF_PRINCIPLED')
 vec=nt.nodes.new("ShaderNodeTexCoord")
 scale=nt.nodes.new('ShaderNodeVectorMath');scale.operation='MULTIPLY';scale.inputs[1].default_value=(31,25,1)
 nt.links.new(vec.outputs['UV'],scale.inputs[0])
 for n in list(nt.nodes):
  if n.type=='TEX_IMAGE':nt.links.new(scale.outputs[0],n.inputs[0])
 wear=nt.nodes.new('ShaderNodeTexImage');wear.image=bpy.data.images.load(str(output/'YardWear_Mask.png'))
 wear.image.colorspace_settings.name='Non-Color';wear.image.alpha_mode='CHANNEL_PACKED'
 sep=nt.nodes.new('ShaderNodeSeparateColor');nt.links.new(wear.outputs[0],sep.inputs[0])
 gain=nt.nodes.new("ShaderNodeMath");gain.operation='MULTIPLY';gain.inputs[1].default_value=1.71
 nt.links.new(sep.outputs[0],gain.inputs[0])
 tint=nt.nodes.new("ShaderNodeVectorMath");tint.operation='SCALE'
 nt.links.new(sh.inputs['Base Color'].links[0].from_socket,tint.inputs[0])
 nt.links.new(gain.outputs[0],tint.inputs['Scale']);nt.links.new(tint.outputs[0],sh.inputs['Base Color'])
terrain_material()
module("Runout",terrain,levels=1,material=dirt,size=274)
place("Runout",0,0)
module("Shed",workshop,[proxy(4.201*i,k*4.106,2.607,.282,.294,5.214) for i in range(-2,3) for k in (-1,1)]+[proxy(0,4.114,2.367,16.943,.226,4.734),proxy(0,0,5.364,17.713,9.117,.968)]+[proxy(k*8.387,2.041,2.323,.178,4.263,4.646) for k in (-1,1)]+[proxy(k*6.132,3.395,1.04,3.936,1.182,2.08) for k in (-1,1)],size=19)
module("Rack",tirebay,[proxy(0,0,1.28,5.795,.768,2.56)],size=6)
for i,(w,d,h) in enumerate([(2.285,1.371,.894),(1.951,1.233,.931),(1.351,1.029,1.103),(2.24,1.017,.675)]):
 module("Parts"+str(i),lambda g:stackparts(g,i),[proxy(0,0,h*.5,w,d,h)],size=2.66)
for i in range(4):
 module("Sage"+str(i),lambda g:tumble(g,i+643),levels=2,size=2)
 module("Loose"+str(i),lambda g:litter(g,i+61),levels=1,size=5)
for i,(rx,ry,h,n) in enumerate([(7.2,5.2,4.178,778),(5.392,6.327,3.813,628),(6.943,6.885,5.812,977),(4.13,3.14,2.269,481),(2.391,2.441,1.739,253)]):
 module("Scrap"+str(i),lambda g:scrap(g,rx,ry,h,n,233+i),[proxy(0,0,h*.204,rx*1.45,ry*1.49,h*.585),proxy(0,0,h*.654,rx*.83,ry*.87,h*.571),proxy(0,0,h*.161,rx*1.462,ry*1.452,h*.44,45)],size=max(rx,ry)*2.6)


module('Overflow',overflow,[proxy(0,0,1.04,2.64,6.17,2.08),
 proxy(-2.87,.45,.72,4.52,5.13,1.5),proxy(-2.86,.34,1.883,2.97,3.407,1.246),
 proxy(-1.32,-3.22,.31,3.72,2.16,.65)],size=10)
place('Overflow',14.7,-10.65,yaw=-9)


# Receiving, dismantling, storage and ferrous sorting have different traffic patterns.
# Driveway is clear to the turnaround; on foot a parallel lane bypasses the scales.
rng=random.Random(437814)
U=rng.uniform;C=rng.choice
def loose(x,y):
 place("Loose"+str(rng.randrange(4)),x,y,yaw=U(-180,180))
def parts(x,y,k=None,yaw=None):
 place("Parts"+str(k if k!=None else rng.randrange(4)),x,y,yaw=U(-26,26) if yaw==None else yaw)
def brush(x,y,s=1):
 place("Sage"+str(rng.randrange(4)),x,y,yaw=U(-180,180),scale=s)
def pile(i,x,y,yaw=None):
 place('Scrap'+str(i),x,y,yaw=U(-180,180) if yaw==None else yaw)
 for j in range(3):
  a=U(0,6.28);r=[7.2,6.2,7.6,4.4,2.7][i]
  loose(x+cos(a)*r,y+sin(a)*r)
def skip(i,x,y,yaw=0):
 place('RollOff'+str(i),x,y,yaw=yaw)
 loose(x,y-2.8)
# Active bay at the guard's back. Keep the playable sightlines and patrol open.
place("Shed",.91,15.3)
place("Rack",-5.31,18.18,yaw=1)
place("Rack",-11.82,13.61,yaw=-89)
parts(-5,12,2);parts(7.5,12,1);parts(-9.96,9.81,0);parts(9.76,3.55,3)
parts(-3.52,-8.51,1);parts(3.54,-8.459,0)
skip(1,-12,-4.41,12);pile(3,-16.93,-6.32)
skip(3,14.67,1.255,-14)
for x,y in [(0,2.92),(-1.98,-3.15),(3.86,-2.62),(-5.41,-14.62),(4.34,-15.86),(-7.48,5.75),(4,9.6),(10.17,-2.427),(-8.24,-3.13)]:loose(x,y)
for x,y,s in [(-1.53,-19,1.31),(-.83,-18.54,.99),(.91,-18.24,1.08),(1.54,-18.3,1.42),(.18,-18.12,.64),(-3.53,-16.8,.761),(2.63,-15.45,.561),(-7.62,-9.41,.84),(-8.15,3.96,1.1),(8.64,-2.89,1.14)]:brush(x,y,s)
# Second covered strip with stock grouped by material.
for x,y,a in [(-64,74.9,1),(-83,-45.5,-89),(26,-62.2,179),(89,34.4,91)]:
 place('Shed',x,y,yaw=a)
 t=radians(a)
 for j in range(5):
  dx=-7+j*3.48;dy=U(-3.49,1.39)
  parts(x+dx*cos(t)-dy*sin(t),y+dx*sin(t)+dy*cos(t),j%4,a+U(-12,12))
  loose(x+dx*cos(t)+4*sin(t),y+dx*sin(t)-4*cos(t))
for x,y,a in [(-20,-79,6),(-9,-66,88),(-50,-76,4),(-73,69,87),(-95,3,83),(-95,-12,93),(12,57,-132),(22,-55,19),(31,-55,163),(79,-42,7),(89,22,12)]:
 place('Rack',x,y,yaw=a)
for x,y in [(-15,-74),(-11,-68),(-12,-63),(-9,-60),(-23,-77),(-12,-58),(13,-77),(16,-71),(16,-63),(16,-35),(-10,-40),(22,-43),(19,15),(12,21),(32,13),(32,21),(-80,53),(-78,49),(-84,46),(-92,8),(-89,8)]:
 parts(x,y);loose(x,y)
for i,(x,y,a) in enumerate([(10,-54,4),(-13,-31,7),(18,28,92),(22,32,89),(29,36,95),(53,67,0),(60,66,2),(66,65,-3),(71,65,6),(78,65,1),(-30,-75,-12),(-94,26,10),(-13,24,94),(10,-30,-12),(37,-65,11),(31,6,118)]):
 skip(i%4,x,y,a)
# Graded scrap feedstock under the crane and in the far sorting area.
for i,x,y in [(0,37,26),(1,24,44),(3,35,13),(4,31,31),(2,46,43),(0,56,47),(1,64,43),(4,53,35),(3,69,54),(1,42,66),(2,36,74),(3,23,75),(2,93,67),(0,97,51),(0,97,5),(3,95,-8),(1,85,-61),(2,92,-73),(0,76,-76),(1,49,-73),(2,-94,-69),(0,-79,-72),(2,-94,72),(1,-94,56),(1,-62,-71),(3,-24,-30),(3,-35,7),(4,-28,-46),(3,20,-30),(0,-33,64),(1,-19,73),(3,5,73),(4,19,3),(3,-18,18),(1,-28,43),(4,45,2),(0,-97,-26)]:
 pile(i,x,y)
# Untrimmed shrubbery follows the outside ditch and the windblown inside edges.
for j in range(108):
 x=U(-110,110);y=C([-1,1])*U(82,90)
 if not(abs(x)<9 and y<0):brush(x,y,U(.58,1.462))
 y=U(-84,84);x=C([-1,1])*U(102,110)
 brush(x,y,U(.5,1.45))
for j in range(52):
 x=C([-1,1])*U(9,99);y=U(-80,80)
 loose(x,y)
 if j%3==0:brush(x,y,U(.45,.841))
# Individual cars use shared meshes and physically stacked origins.
heights=[1.60,1.65,1.38,1.44,1.76]
for i in range(25):
 v=i%5
 color=[8,7,3,4,0,9,2,22,1,5,7,3,0,8,4,2,1,9,5,22,4,5,8,2,3][i]
 length=[4.84,5.21,4.48,4.63,4.46][v]
 hulls=[proxy(-.058,0,.446,length-.113,1.842 if v<2 else 1.74,.841),
        proxy([.148,-.02,-.25,-.829,-.714][v],0,.706+heights[v]*.332,[1.36,1.59,1.891,2.98,3.11][v],1.61,heights[v]*.45)]
 module('Wreck'+str(i),lambda g:vehicle(g,v,(0,0,0),(0,0,0),971+i*11,color,i%4!=3),hulls,size=5.8)
def cars(x,y,angle,n=1):
 z=.013
 for j in range(n):
  i=rng.randrange(25);a=angle+C([0,180])+U(-3.41,3.41)
  place('Wreck'+str(i),x+U(-.107,.11),y+U(-.075,.075),z,a)
  z+=heights[i%5]-.048
 if rng.random()<.54:loose(x,y-.88)
cars(-3.52,-11.68,90,3);cars(3.54,-11.58,90,2)
cars(-9.96,1.19,86,2);cars(10.811,8.231,54,1)
cars(12.54,-20.56,-24);cars(-10.784,-21.027,27,2)
# Hand-picked vehicles at intake, including single hulks off the scales.
for x,y,a,n in [(-10,-53,7,1),(-12,-46,-6,1),(9,-39,98,1),(11,-46,79,1),(9,-61,82,1),(-18,-17,3,2),(-21,-10,86,3),(-17,5,15,2),(12,29,79,2),(-6,26,7,1),(6,26,-4,1),(-15,36,52,2),(16,-48,105,1),(9,-24,8,1),(-9,-29,93,2),(22,-23,-10,2),(27,-17,4,3),(33,-13,70,2),(32,-9,4,1),(-26,11,101,2)]:cars(x,y,a,n)
# Long rows in the west are broken by transverse tow lanes.
for x in [-88,-74,-61,-50,-36]:
 for y in range(-58,61,4):
  if abs(y+38)<4 or abs(y-14)<4 or abs(y+14)<4 or abs(y-46)<4:continue
  if (x==-88 and (y<-32 or y>38)) or (x==-36 and (y>53 or abs(y-6)<6)):continue
  if rng.random()<.19:continue
  cars(x+U(-.52,.52),y+U(-.225,.225),U(-8,8),C([1,1,2,2,3]))
for x in [41,52,63,76,86]:
 for y in range(-53,20,4):
  if abs(y+26)<4 or (x==41 and y>-6) or (x==86 and y<-31):continue
  if rng.random()<.21:continue
  cars(x+U(-.368,.368),y,8+U(-5,5),C([1,1,1,2]))
for x in range(-12,17,4):
 for y in [37,49,63]:
  if rng.random()<.19:continue
  cars(x,y,90+U(-7,7),C([1,2,3]))
for x in [-54,-43,-32,-21,23,36,49,61,72]:
 if x not in (-32,49,72):cars(x,-71,103,2)
print("SOUTH VALLEY",len(layout),"placements;",sum(1 for item in layout if item[0].startswith('Wreck')),"bodies",flush=True)
# PACKAGE
exec(compile((Path(__file__).parent/'ExportYard.py').read_text('utf8'),'ExportYard.py','exec'))
