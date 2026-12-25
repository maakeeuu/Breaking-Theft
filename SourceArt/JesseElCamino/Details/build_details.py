"""Original 1981 El Camino cabin/rolling detail geometry. Metres; +X right, -Y front, +Z up."""
from pathlib import Path
import bpy, math, json, bmesh
from mathutils import Vector, Matrix
from math import sin,cos,pi
ROOT=Path(__file__).parent; TEX=ROOT/"Textures"
bpy.ops.object.select_all(action="SELECT"); bpy.ops.object.delete(use_global=False)
for d in list(bpy.data.materials):bpy.data.materials.remove(d)
scene=bpy.context.scene;scene.unit_settings.system="METRIC";scene.unit_settings.scale_length=1
materials=[]
def linear(v):return v/12.92 if v<=.04045 else ((v+.055)/1.055)**2.4
def color(code):
 c=code.lstrip("#");return tuple(linear(int(c[i:i+2],16)/255) for i in (0,2,4))
def mat(name,code,rough,metal=0,mapstem=""):
 m=bpy.data.materials.new(name);m.use_nodes=True;m.diffuse_color=(*color(code),1)
 nodes=m.node_tree.nodes;links=m.node_tree.links;bs=nodes.get("Principled BSDF")
 bs.inputs["Base Color"].default_value=(*color(code),1);bs.inputs["Roughness"].default_value=rough;bs.inputs["Metallic"].default_value=metal
 files={}
 if mapstem:
  for suf in ("Base","Normal","Mask"):
   path=TEX/(mapstem+"_"+suf+".png")
   if not path.exists():continue
   img=bpy.data.images.load(str(path),check_existing=True);img.pack()
   n=nodes.new("ShaderNodeTexImage");n.image=img;n.label=path.name;n.location=(-740,-260*len(files));files[suf]="Textures/"+path.name
   if suf=="Base":links.new(n.outputs["Color"],bs.inputs["Base Color"])
   elif suf=="Normal":
    img.colorspace_settings.name="Non-Color";nr=nodes.new("ShaderNodeNormalMap");nr.inputs["Strength"].default_value=(.85 if mapstem=="RoadTire" else .42);links.new(n.outputs["Color"],nr.inputs["Color"]);links.new(nr.outputs[0],bs.inputs["Normal"])
   elif suf=="Mask":
    img.colorspace_settings.name="Non-Color";sep=nodes.new("ShaderNodeSeparateColor");links.new(n.outputs["Color"],sep.inputs[0]);links.new(sep.outputs["Red"],bs.inputs["Metallic"])
    inv=nodes.new("ShaderNodeMath");inv.operation="SUBTRACT";inv.inputs[0].default_value=1;links.new(n.outputs["Alpha"],inv.inputs[1]);links.new(inv.outputs[0],bs.inputs["Roughness"])
 materials.append(dict(name=name,baseColor=("#FFFFFF" if "Base" in files else code),surface="opaque",metallic=metal,smoothness=1-rough,alpha=1,baseMap=files.get("Base",""),normalMap=files.get("Normal",""),maskMap=files.get("Mask",""),normalScale=(.85 if mapstem=="RoadTire" else .42),emissionColor="#000000",emissionIntensity=0))
 return m
red=mat("JEC_Interior_RedVinyl","#972E35",.52,mapstem="RedVinyl")
burg=mat("JEC_Interior_DashVinyl","#4D2223",.63,mapstem="DashVinyl")
black=mat("JEC_Interior_BlackVinyl","#1F1D1E",.56,mapstem="BlackVinyl")
carpet=mat("JEC_Interior_RedCarpet","#54161B",.88,mapstem="RedCarpet")
belt=mat("JEC_Interior_Belt","#232121",.82,mapstem="BeltWeave")
thread=mat("JEC_Interior_Stitch","#733039",.77)
alum=mat("JEC_Wheel_Aluminum","#CAC6BB",.31,.76,mapstem="Aluminum")
charcoal=mat("JEC_Wheel_Charcoal","#2F2E2D",.48,.67,mapstem="WheelCharcoal")
tiremat=mat("JEC_Wheel_RoadTire","#242321",.83,mapstem="RoadTire")
steel=mat("JEC_Chassis_Steel","#555557",.60,.8)
rubber=mat("JEC_Interior_Rubber","#161617",.83)
needle=mat("JEC_Interior_Pointer","#D75835",.43)
yellow=mat("JEC_Interior_ShiftLight","#E4B642",.31)
gauge=mat("JEC_Interior_Cluster","#FFFFFF",.48,mapstem="Cluster")
tachface=mat("JEC_Interior_TachFace","#FFFFFF",.41,mapstem="Tach")
controls=mat("JEC_Interior_Controls","#FFFFFF",.50,mapstem="Controls")
mirror=mat("JEC_Interior_Mirror","#A8AAB0",.15,.84)
badges=mat("JEC_Interior_Badges","#FFFFFF",.48,mapstem="Badges")
def coll(name):
 c=bpy.data.collections.new(name);scene.collection.children.link(c);return c
C=coll("JEC_DetailAsset");R=coll("JEC_Preview")
def link(o,co=C):co.objects.link(o);return o
def parent(o,p):
 if p:
  bpy.context.view_layer.update();w=o.matrix_world.copy();o.parent=p;o.matrix_world=w
 return o
def empty(name,loc=(0,0,0),basis=None,p=None):
 e=link(bpy.data.objects.new(name,None));e.empty_display_type="PLAIN_AXES";e.empty_display_size=.035
 if basis is not None:e.matrix_world=Matrix.Translation(Vector(loc))@basis.to_4x4()
 else:e.location=loc
 return parent(e,p)
def normals(o):
 bm=bmesh.new();bm.from_mesh(o.data);bmesh.ops.recalc_face_normals(bm,faces=bm.faces);bm.to_mesh(o.data);bm.free()
def uv_metric(o,tile=.25):
 d=o.data;uv=d.uv_layers.active or d.uv_layers.new(name="UVMap")
 for f in d.polygons:
  axis=max(range(3),key=lambda j:abs(f.normal[j]));a,b=((1,2),(0,2),(0,1))[axis]
  for li in f.loop_indices:
   p=d.vertices[d.loops[li].vertex_index].co;uv.data[li].uv=(p[a]/tile,p[b]/tile)
def mesh(name,verts,faces,m,p=None,smooth=False,uv=None,loc=None,recalc=True):
 d=bpy.data.meshes.new(name+"_Mesh");d.from_pydata(verts,[],faces);d.update()
 o=link(bpy.data.objects.new(name,d));d.materials.append(m)
 if loc is not None:o.location=loc
 if recalc:normals(o)
 for f in d.polygons:f.use_smooth=smooth
 if uv is not None:
  l=d.uv_layers.new(name="UVMap")
  for f in d.polygons:
   for li in f.loop_indices:l.data[li].uv=uv(f,d.loops[li].vertex_index)
 else:uv_metric(o)
 return parent(o,p)
def apply_mod(o,mod):
 bpy.context.view_layer.objects.active=o;bpy.ops.object.modifier_apply(modifier=mod.name)
def bevel(o,amount=.008,segments=2):
 if amount<=0:return
 md=o.modifiers.new("Edge radii","BEVEL");md.width=amount;md.segments=1 if amount<.004 else segments;md.limit_method="ANGLE";md.angle_limit=.25;apply_mod(o,md)
def box(name,loc,dimensions,m,p=None,r=.006,rotation=None):
 x,y,z=[q*.5 for q in dimensions]
 verts=[(-x,-y,-z),(x,-y,-z),(x,y,-z),(-x,y,-z),(-x,-y,z),(x,-y,z),(x,y,z),(-x,y,z)]
 if rotation is not None:verts=[tuple(rotation @ Vector(v)) for v in verts]
 o=mesh(name,verts,[(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)],m,p,loc=loc)
 bevel(o,min(r,min(dimensions)*.46));uv_metric(o)
 if r>=.004:
  for f in o.data.polygons:f.use_smooth=True
  md=o.modifiers.new("Flat face weighted normals","WEIGHTED_NORMAL");md.keep_sharp=True;md.weight=60;apply_mod(o,md)
 return o
def cyl(name,a,b,r,m,p=None,n=24,r2=None):
 a,b=Vector(a),Vector(b);axis=(b-a).normalized();u=axis.cross(Vector((0,0,1)))
 if u.length<.05:u=axis.cross(Vector((0,1,0)))
 u.normalize();v=axis.cross(u).normalized();r2=r if r2 is None else r2
 pts=[tuple(q+rr*(cos(2*pi*i/n)*u+sin(2*pi*i/n)*v)) for q,rr in ((a,r),(b,r2)) for i in range(n)]
 f=[tuple(range(n-1,-1,-1)),tuple(range(n,2*n))]+[(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)]
 o=mesh(name,pts,f,m,p,True);o.data.polygons[0].use_smooth=False;o.data.polygons[1].use_smooth=False;return o
def tube(name,points,r,m,p=None,sides=8):
 pts=list(map(Vector,points));verts=[]
 for i,cur in enumerate(pts):
  t=(pts[min(i+1,len(pts)-1)]-pts[max(i-1,0)]).normalized();u=t.cross(Vector((0,0,1)))
  if u.length<.1:u=t.cross(Vector((0,1,0)))
  u.normalize();v=t.cross(u).normalized()
  for j in range(sides):verts.append(tuple(cur+r*(cos(j*2*pi/sides)*u+sin(j*2*pi/sides)*v)))
 fs=[tuple(range(sides-1,-1,-1)),tuple(range((len(pts)-1)*sides,len(pts)*sides))]
 for i in range(len(pts)-1):
  for j in range(sides):fs.append((i*sides+j,i*sides+(j+1)%sides,(i+1)*sides+(j+1)%sides,(i+1)*sides+j))
 return mesh(name,verts,fs,m,p,True)
def rect(name,x0,x1,y,z0,z1,m,p=None):
 return mesh(name,[(x0,y,z0),(x1,y,z0),(x1,y,z1),(x0,y,z1)],[(3,2,1,0)],m,p,False,lambda f,i:((0,0),(1,0),(1,1),(0,1))[i],recalc=False)
def disc(name,center,r,m,p=None,n=96):
 x,y,z=center;vs=[center]+[(x+r*cos(a*2*pi/n),y,z+r*sin(a*2*pi/n)) for a in range(n)]
 return mesh(name,vs,[(0,(i+1)%n+1,i+1) for i in range(n)],m,p,False,lambda f,i:((vs[i][0]-x)/r*.5+.5,(vs[i][2]-z)/r*.5+.5),recalc=False)
def join_parts(name,objects,p):
 if not objects:return
 bpy.ops.object.select_all(action="DESELECT")
 for o in objects:o.select_set(True)
 bpy.context.view_layer.objects.active=objects[0]
 if len(objects)>1:bpy.ops.object.join()
 o=bpy.context.view_layer.objects.active;o.name=name;o.data.name=name+"_Mesh"
 bpy.ops.object.select_all(action="DESELECT");parent(o,p);return o
def batch(group):
 bins={}
 for o in list(group.children):
  if o.type=="MESH":bins.setdefault(o.data.materials[0],[]).append(o)
 for m,objs in bins.items():join_parts(group.name+"_"+m.name.split("_")[-1],objs,group)
# Wheel geometry: actual TV picture-car black five spokes with silver edge chamfers.
def lathe_x(name,center,sign,profile,m,p,n=120,deform=False):
 verts=[];N=len(profile)
 for ax,r,vv in profile:
  for i in range(n):
   a=2*pi*i/n;rr=r
   if deform and .31<vv<.69 and abs((i/n*58+(vv if vv>.5 else -vv)*5.5)%1-.5)<.065:rr-=.0017
   verts.append((sign*ax,rr*cos(a),rr*sin(a)))
 fs=[(k*n+i,k*n+(i+1)%n,((k+1)%N)*n+(i+1)%n,((k+1)%N)*n+i) for k in range(N) for i in range(n)]
 o=mesh(name,verts,fs,m,p,True,loc=center);uv=o.data.uv_layers.active
 for f in o.data.polygons:
  us=[(o.data.loops[li].vertex_index%n)/n for li in f.loop_indices]
  for li,u in zip(f.loop_indices,us):
   vv=profile[o.data.loops[li].vertex_index//n][2]
   if max(us)-min(us)>.5 and u<.1:u+=1
   uv.data[li].uv=(u,vv)
 return o
def wheel(label,center,width):
 sign=1 if center[0]>0 else -1;w=empty("JEC_Wheel_"+label,center);h=width*.5
 pro=[(-h*.70,.191,0),(-h*.89,.206,.05),(-h*.99,.249,.12),(-h,.285,.20),(-h*.92,.309,.28),(-h*.78,.327,.34),(-h*.5,.334,.40),(0,.335,.50),(h*.5,.334,.60),(h*.78,.327,.66),(h*.92,.309,.72),(h,.285,.77),(h*.99,.249,.84),(h*.89,.206,.91),(h*.70,.191,.97),(h*.50,.186,1),(-h*.50,.186,0)]
 tw=lathe_x(w.name+"_Tire",center,sign,pro,tiremat,w,112,True)
 rp=[(-h*.76,.188,0),(-h*.71,.196,.1),(h*.60,.196,.2),(h*.72,.201,.3),(h*.85,.201,.4),(h*.84,.187,.5),(h*.66,.183,.6),(-h*.67,.183,.8)]
 dark=[lathe_x(w.name+"_Barrel",center,sign,rp,charcoal,w,72)]
 lp=[(h*.72,.188,0),(h*.82,.203,.2),(h*.9,.203,.4),(h*.91,.190,.6),(h*.85,.187,.8)]
 bright=[lathe_x(w.name+"_Lip",center,sign,lp,alum,w,72)]
 xface=h*.83;xhub=h*.72
 for j in range(5):
  a=2*pi*j/5+pi/2;rv=Vector((0,cos(a),sin(a)));tv=Vector((0,-sin(a),cos(a)))
  def world(ax,r,t):return tuple(Vector(center)+Vector((sign*ax,0,0))+r*rv+t*tv)
  profile=[(.045,.031),(.082,.032),(.151,.024),(.189,.026)];n=len(profile)
  ol=[(r,-wh) for r,wh in profile]+[(r,wh) for r,wh in reversed(profile)]
  vs=[world(xhub+(xface-xhub)*(r-.045)/.144+dep,r,t) for dep in (-.009,0) for r,t in ol];N=len(ol)
  fs=[tuple(range(N-1,-1,-1)),tuple(range(N,2*N))]+[(k,(k+1)%N,(k+1)%N+N,k+N) for k in range(N)]
  dark.append(mesh(w.name+"_Spoke",vs,fs,charcoal,w))
  for side in (-1,1):
   q=[world(xhub+(xface-xhub)*(r-.045)/.144+.0015,r,side*wh) for r,wh in profile]
   q += [world(xhub+(xface-xhub)*(r-.045)/.144+.0035,r,side*(wh-.0060)) for r,wh in reversed(profile)]
   kN=len(q);qs=q+[tuple(Vector(a)+Vector((-sign*.002,0,0))) for a in q]
   fs=[tuple(range(kN)),tuple(range(2*kN-1,kN-1,-1))]+[(k,(k+1)%kN,(k+1)%kN+kN,k+kN) for k in range(kN)]
   bright.append(mesh(w.name+"_SpokeEdge",qs,fs,alum,w))
 hub1=Vector(center)+Vector((sign*h*.66,0,0));hub2=Vector(center)+Vector((sign*h*.91,0,0))
 dark.append(cyl(w.name+"_Hub",hub1,hub2,.054,charcoal,w,48,.041))
 dark.append(cyl(w.name+"_Cap",hub2,Vector(center)+Vector((sign*h*.99,0,0)),.032,charcoal,w,32,.024))
 for j in range(5):
  a=2*pi*j/5+pi/10;v=Vector(center)+Vector((sign*h*.81,.050*cos(a),.050*sin(a)))
  bright.append(cyl(w.name+"_Lug",v,v+Vector((sign*.014,0,0)),.008,alum,w,6,.007))
 join_parts(w.name+"_Rim",dark,w);join_parts(w.name+"_Machined",bright,w)
 cyl(w.name+"_BrakeDisk",Vector(center)+Vector((sign*.008,0,0)),Vector(center)+Vector((sign*.026,0,0)),.126,steel,w,56)
 return w
for label,x,y,width in [("FL",-.732,-1.487,.215),("FR",.732,-1.487,.215),("RL",-.735,1.487,.235),("RR",.735,1.487,.235)]:
 wheel(label,(x,y,.335),width)


# Cabin liners fitted to actual assembled G-body shell window/roof contours.
# Closed thin shell patches provide physical trim reveals instead of floating slabs.
def panel(name,rows,cols,fn,offset,material,p,smooth=True):
 front=[Vector(fn(t,u)) for t in rows for u in cols]
 n=len(front);w=len(cols);nr=len(rows)
 vs=[tuple(v) for v in front]+[tuple(v+Vector(offset)) for v in front]
 fs=[];edgecount={}
 for i in range(nr-1):
  for j in range(w-1):
   f=(i*w+j,i*w+j+1,(i+1)*w+j+1,(i+1)*w+j);fs.append(f)
   for a,b in zip(f,f[1:]+f[:1]):
    e=tuple(sorted((a,b)));edgecount[e]=edgecount.get(e,0)+1
 faces=fs+[tuple(n+i for i in f[::-1]) for f in fs]+[(a,b,n+b,n+a) for (a,b),c in edgecount.items() if c==1]
 o=mesh(name,vs,faces,material,p,smooth);uv_metric(o,.23);return o
def wind_liner_edge(t,s):
 w=.763*(1-t)+.646*t
 return Vector((s*w,-.798*(1-t)-.299*t,1.045*(1-t)+1.377*t))
def roof_liner_w(y):return .650+.017*sin(pi*(y+.305)/.955)
def roof_liner_z(y,u):return 1.410-.017*abs((y-.17)/.48)**2-.036*abs(u)**3
def door_front_edge(t,s):
 return Vector((s*(.851*(1-t)+.651*t),-.726*(1-t)-.257*t,1.025*(1-t)+1.351*t))
def side_rear_edge(t,s):
 return Vector((s*(.851*(1-t)+.651*t),.610*(1-t)+.491*t,1.014*(1-t)+1.351*t))
def rear_glass_edge(t,s):
 return Vector((s*(.733*(1-t)+.646*t),.852*(1-t)+.616*t,1.020*(1-t)+1.366*t))
# Cabin assemblies; front and rear of each seat actually modeled.
cabin=empty("JEC_Cabin")
# Driver-only recessed floor: original passenger/centre floor remains exactly
# .47 m. The left footwell/seat pan is .35 m, its bottom .315 m, just above
# the unmodified outer body underfloor top .31 m.
box("JEC_PassengerFloorPan",(.320,.02,.444),(.900,1.52,.052),carpet,cabin,.018)
box("JEC_DriverRecessedFloorPan",(-.4325,-.110,.3325),(.605,1.260,.035),carpet,cabin,.009)
panel("JEC_DriverRearFloorRamp",[.48,.52,.57,.62,.67,.78],[0,.18,.5,.82,1],
 lambda y,u:(-.735+.605*u,y,.35+.12*min(1,max(0,(y-.48)/.19))),(0,0,-.025),carpet,cabin)
# Center transmission tunnel side extends down into the recessed driver's well.
panel("JEC_DriverTunnelCarpetReturn",[-.725,-.5,0,.30,.52,.67],[0,.16,.50,.84,1],
 lambda y,u:(-.145+.015*u,y,.35+.142*u),( .014,0,0),carpet,cabin)
# Four fixed rail mounting feet bridge the lowered rail bottom to the pan.
for xx in (-.542,-.242):
 for yy in (-.160,.226):
  box("JEC_DriverRailMount",(xx,yy,.355),(.057,.067,.010),steel,cabin,.003)
box("JEC_TransmissionTunnel",(0,-.05,.545),(.26,1.37,.17),carpet,cabin,.06)
box("JEC_FrontFirewall",(0,-.741,.638),(1.485,.035,.336),carpet,cabin,.008)
# Rear enclosure contours follow the front bed bulkhead and rear window lower seal.
rear_rows=[(.47,.684,.755),(.58,.675,.756),(.69,.694,.754),(.83,.745,.746),(.974,.808,.730),(1.005,.829,.720)]
panel("JEC_RearCabinBulkhead",list(range(len(rear_rows))),[-1,-.9,-.6,0,.6,.9,1],lambda t,u:(u*rear_rows[t][2],rear_rows[t][1]-.012*(1-u*u),rear_rows[t][0]),(0,.012,0),black,cabin)
# Parcel shelf under rear glass base, no view into cargo bed below glass.
panel("JEC_RearParcelShelfContour",[0,.18,.45,.75,1],[-1,-.9,-.5,0,.5,.9,1],
 lambda t,u:(u*(.724-.013*t),.590+.247*t-.004*(1-u*u),.986+.025*t+.007*(1-u*u)),(0,0,-.013),black,cabin)
tube("JEC_RearShelfFrontLip",[(-.713,.595,.989),(-.58,.590,.999),(0,.588,1.003),(.58,.590,.999),(.713,.595,.989)],.006,burg,cabin,10)
# Full forward carpet toe board rising ahead of the pedals.
panel("JEC_PassengerToeBoard",[0,.18,.45,.75,1],[0,.15,.4,.7,1],
 lambda t,u:(-.130+u*(.888-.014*t),-.580-.155*t,.470+.165*t),(0,-.011,-.012),carpet,cabin)
# Driver toe board starts further forward with a taller gradual rise; the
# relocated pedals remain behind the board at rest and the original firewall.
panel("JEC_DriverToeBoard",[0,.12,.32,.55,.78,1],[0,.15,.4,.7,1],
 lambda t,u:(-.735+.605*u+(.014*t)*(1-u),-.650-.085*t,.350+.140*t),(0,-.011,-.012),carpet,cabin)
# The center seam between high passenger and low driver toe boards is a
# continuous carpeted transmission-tunnel reveal, not a crack into chassis.
panel("JEC_DriverToeBoardSideReveal",[0,.18,.45,.75,1],[0,.25,.5,.75,1],
 lambda t,u:(-.134+.005*u,(-.650-.085*t)*(1-u)+(-.580-.155*t)*u,(.350+.140*t)*(1-u)+(.470+.165*t)*u),(.009,0,0),carpet,cabin)

for side in (-1,1):
 x=.76*side
 box("JEC_InnerSill",(x,.04,.48),(.087,1.33,.072),black,cabin,.012)
 box("JEC_ScuffPlate",(x,.02,.522),(.073,1.20,.016),alum,cabin,.005)
 for t in range(5):box("JEC_SillRib",(x+(t-2)*.012,.02,.531),(.0018,1.08,.0025),charcoal,cabin,0)
 if side<0:
  box("JEC_DriverFootwellMat",(-.414,-.500,.358),(.43,.280,.010),rubber,cabin,.018)
  for j in range(12):box("JEC_DriverMatRib",(-.414,-.621+j*.022,.366),(.38,.0035,.003),rubber,cabin,0)
 else:
  box("JEC_FootwellMat",(.414,-.48,.478),(.43,.39,.010),rubber,cabin,.018)
  for j in range(15):box("JEC_MatRib",(.414,-.66+j*.025,.486),(.38,.0035,.003),rubber,cabin,0)
 # Continuous footwell kick panel and floor-to-door-sill return. Avoid open
 # triangular gaps in front of door cards while preserving the hinge clearances.
 panel("JEC_KickPanel_"+str(side),[0,.12,.43,.72,1],[0,.12,.45,.78,1],
  lambda t,u:(side*(.756+.053*u-.016*t),(-.758+.28*u)-.050*t*u,(.353+.585*t) if side<0 else (.473+.465*t)), (side*.012,0,0),burg,cabin)
 panel("JEC_RockerCarpetReturn_"+str(side),[-.715,-.53,0,.45,.603],[0,.2,.6,1],
  lambda y,u:(side*((.718+.108*u) if side<0 else (.742+.084*u)),y,(.350+.161*u) if side<0 else (.470+.041*u)),(0,0,-.012),carpet,cabin)
 # Lower rear corner trim blends tapered seat-back bulkhead into door/lower sail.
 panel("JEC_RearQuarterLower_"+str(side),[0,.18,.50,.82,1],[0,.18,.48,.8,1],
  lambda t,u:(side*(.760+.033*(1-u)-.024*t),.47+.335*u-.023*(1-t)*u,.483+.51*t),(side*.012,0,0),black,cabin)
 # Molded quarter beltline closes the shelf edge below quarter glass.
 panel("JEC_RearCornerShelf_"+str(side),[0,.2,.6,1],[0,.3,.7,1],
  lambda t,u:(side*(.710+.094*u-.026*t),.601+.225*t+.016*u,1.003-.007*u+.005*t),(0,0,-.014),black,cabin)
 if side<0:
  panel("JEC_DriverRearQuarterCarpetReturn",[.45,.50,.58,.67,.72],[0,.2,.6,1],
   lambda y,u:(-.736-.043*u,y,(.35+.12*min(1,max(0,(y-.48)/.19)))*(1-u)+.490*u),(-.010,0,0),carpet,cabin)
head=empty("JEC_Headlining")
# Tailored bowed woven headlining, fitted 22 mm below real vinyl roof.
ys=[-.294,-.270,-.18,.05,.30,.50,.605,.623]
us2=[-1,-.95,-.8,-.52,-.22,0,.22,.52,.8,.95,1]
panel("JEC_HeadlinerContoured",ys,us2,lambda y,u:(u*(roof_liner_w(y)-.018),y,roof_liner_z(y,u)-.028),(0,0,.011),belt,head)
# Header liner closes roof/windshield and roof/rear-glass joints without covering panes.
# Overlapping molded header returns: start on true inner glass edge, then
# meet the bowed liner above, rather than leaving a visible sky slit.
panel("JEC_FrontHeaderPadding",[0,.2,.65,1],us2,
 lambda t,u:(u*(.630*(1-t)+(roof_liner_w(-.275)-.018)*t),
             (-.291-.014*(1-u*u))*(1-t)-.275*t,
             (1.346+.012*(1-u*u))*(1-t)+(roof_liner_z(-.275,u)-.028)*t),
 (0,0,.009),black,head)
panel("JEC_RearHeaderPadding",[0,.2,.65,1],us2,
 lambda t,u:(u*((roof_liner_w(.598)-.018)*(1-t)+.630*t),
             .598*(1-t)+.625*t,
             (roof_liner_z(.598,u)-.028)*(1-t)+(1.342-.026*abs(u)**3)*t),
 (0,0,.010),black,head)
tube("JEC_RearHeaderSeal",[(u*.628,.625,1.342-.026*abs(u)**3) for u in us2],.006,black,head,10)
# Resting visors sit up against the headliner, not across the driver's sightline.
for x in (-.36,.36):
 box("JEC_SunVisor",(x,-.241,1.340),(.47,.108,.019),burg,head,.011,Matrix.Rotation(.035,3,'X'))
 # Two small visor mounts and an inboard clip, scaled as actual cabin hardware.
 box("JEC_VisorMount",(x+( .20 if x>0 else -.20),-.285,1.345),(.050,.027,.014),black,head,.005)
 box("JEC_VisorClip",(x-( .19 if x>0 else -.19),-.282,1.344),(.033,.023,.016),black,head,.004)
for side in (-1,1):
 # Narrow fixed A-pillar trim follows documented windshield/door window boundary.
 panel("JEC_InnerAPillar_"+str(side),[0,.15,.4,.7,.9,1],[0,.15,.45,.8,1],
  lambda t,u:tuple(wind_liner_edge(t,side).lerp(door_front_edge(t,side),u)+Vector((-side*.017,.014,-.008))),(side*.008,-.006,.004),black,head)
 # Roof side rail curled return between the liner and upper door glass weatherstrip.
 tube("JEC_HeadlinerSideBinding_"+str(side),[(side*(.644-.008*sin(pi*j/10)),-.256+.745*j/10,1.331+.011*sin(pi*j/10)) for j in range(11)],.014,black,head,10)
 # Inner opaque rear corner only: starts at quarter-glass trailing boundary and
 # terminates at the rear windshield gasket. Quarter window aperture remains open.
 def rear_trim(t,u):
  near=side_rear_edge(t,side)+Vector((side*.005,0,0))
  far=Vector((side*(.857*(1-t)+.653*t),.645+.450*(1-t)**1.85,1.016*(1-t)+1.373*t))
  q=near.lerp(far,.38*(1-.55*t));q.x+=side*.010*sin(pi*.38*(1-.55*t))*sin(pi*t)
  rr=rear_glass_edge(t,side)
  return tuple(q.lerp(rr,u)+Vector((-side*.018,-.015,-.012)))
 panel("JEC_InnerRearSail_"+str(side),[0,.12,.35,.60,.82,1],[0,.15,.5,.8,1],rear_trim,(side*.008,.006,.004),burg,head)

tube("JEC_MirrorMount",[(0,-.34,1.306),(0,-.30,1.265),(0,-.23,1.245)],.008,black,head,12)
box("JEC_RearViewMirrorCase",(0,-.22,1.243),(.244,.027,.067),black,head,.014)
box("JEC_RearViewMirrorGlass",(0,-.204,1.243),(.221,.003,.049),mirror,head,.006)
def grid_shell(name,verts,nr,nc,m,p,skip=(),rear_material=None):
 fs=[];edgecount={};cnt=nr*nc
 for i in range(nr-1):
  for j in range(nc-1):
   if (i,j) in skip:continue
   f=(i*nc+j,i*nc+j+1,(i+1)*nc+j+1,(i+1)*nc+j);fs.append(f)
   for a,b in zip(f,f[1:]+f[:1]):
    e=tuple(sorted((a,b)));edgecount[e]=edgecount.get(e,0)+1
 faces=fs+[tuple(cnt+i for i in f[::-1]) for f in fs]+[(a,b,cnt+b,cnt+a) for (a,b),c in edgecount.items() if c==1]
 o=mesh(name,verts,faces,m,p,True)
 if rear_material:
  o.data.materials.append(rear_material)
  for f in o.data.polygons:
   if f.index>=len(fs):f.material_index=1
 mod=o.modifiers.new("Upholstery contours","SUBSURF");mod.levels=1;apply_mod(o,mod);uv_metric(o,.19)
 if rear_material:
  bpy.ops.object.select_all(action="DESELECT");o.select_set(True);bpy.context.view_layer.objects.active=o
  before=set(bpy.data.objects)
  bpy.ops.object.mode_set(mode="EDIT");bpy.ops.mesh.select_all(action="SELECT");bpy.ops.mesh.separate(type="MATERIAL");bpy.ops.object.mode_set(mode="OBJECT")
  after=[q for q in bpy.data.objects if q not in before]
  for q in [o]+after:
   bpy.ops.object.select_all(action="DESELECT");q.select_set(True);bpy.context.view_layer.objects.active=q
   bpy.ops.object.material_slot_remove_unused()
   assert len(q.data.materials)==1
  bpy.ops.object.select_all(action="DESELECT")
 return o
def seat_back(name,cx,g):
 rows=[(.69,.205,.320),(.735,.228,.329),(.81,.231,.345),(.89,.220,.372),(.97,.216,.402),(1.035,.231,.431),
       (1.091,.223,.458),(1.132,.214,.475),(1.162,.198,.492),(1.192,.179,.514),(1.238,.167,.535),(1.264,.139,.552),(1.279,.104,.565)]
 us=[-1,-.84,-.63,-.43,-.26,0,.26,.43,.63,.84,1];nc=len(us);verts=[];front=[]
 for side in (0,1):
  for i,(z,w,y) in enumerate(rows):
   for j,u in enumerate(us):
    x=w*u
    if i in (7,8,9) and j in (4,6):x=(-1 if j==4 else 1)*({7:.052,8:.081,9:.036}[i])
    zv=z+(-.006 if i==7 else .009) if i in (7,9) and j==5 else z
    bolster=math.exp(-((abs(u)-.74)/.20)**2)*(.091 if i<7 else .037)
    fy=y-bolster+(abs(u)**5)*.021;th=.084+.018*(1-abs(u)) if i<10 else .056
    yy=fy if side==0 else y+th-abs(u)**3*.033
    verts.append((cx+x,yy,zv-abs(u)**6*(.011 if i<11 else .018)))
    if side==0:front.append(verts[-1])
 grid_shell(name+"_Backrest",verts,len(rows),nc,red,g,[(i,j) for i in (7,8) for j in (4,5)],black)
 for j in (3,7):
  pts=[(front[i*nc+j][0],front[i*nc+j][1]-.006,front[i*nc+j][2]) for i in range(1,7)]
  tube(name+"_BackPanelSeam",pts,.0017,thread,g,7)
 for i in (3,5):
  pts=[(front[i*nc+j][0],front[i*nc+j][1]-.005,front[i*nc+j][2]) for j in range(3,8)]
  tube(name+"_BackInsetSeam",pts,.0015,thread,g,7)
 box(name+"_RearShell",(cx,.441,.895),(.376,.034,.335),black,g,.058,Matrix.Rotation(-.22,3,'X'))
def cushion(name,cx,g):
 rows=[(-.292,.169,.630),(-.27,.214,.652),(-.20,.235,.663),(-.10,.241,.668),(.0,.240,.663),(.12,.231,.643),(.24,.207,.626),(.31,.184,.619)]
 us=[-1,-.82,-.63,-.40,0,.40,.63,.82,1];n=len(us);verts=[];top=[]
 for side in (0,1):
  for y,w,z in rows:
   for u in us:
    bulge=.061*math.exp(-((abs(u)-.74)/.22)**2)-.018*abs(u)**6
    v=(cx+w*u,y,z+bulge if side==0 else .548+abs(u)**4*.013);verts.append(v)
    if side==0:top.append(v)
 grid_shell(name+"_Cushion",verts,len(rows),n,red,g)
 for j in (2,6):
  pts=[(top[i*n+j][0],top[i*n+j][1],top[i*n+j][2]+.006) for i in range(1,len(rows)-1)]
  tube(name+"_CushionSeam",pts,.0017,thread,g,7)
 box(name+"_SeatBase",(cx,.037,.535),(.43,.56,.052),black,g,.035)
 for s in (-1,1):
  box(name+"_SeatRail",(cx+.15*s,.033,.498),(.040,.50,.037),steel,g,.005)
  box(name+"_PlasticSideSupport",(cx+.217*s,.145,.594),(.053,.32,.115),black,g,.023)
 tube(name+"_SeatSlider",[(cx-.14,-.26,.53),(cx+.13,-.26,.53),(cx+.15,-.20,.51)],.008,steel,g,8)
for side,label in [(-1,"Driver"),(1,"Passenger")]:
 x=.392*side;g=empty("JEC_"+label+"SeatModel");cushion(g.name,x,g);seat_back(g.name,x,g)
 tube(g.name+"_BeltStalk",[(x-side*.20,.25,.51),(x-side*.21,.19,.61),(x-side*.18,.12,.68)],.009,belt,g,8)
 box(g.name+"_Buckle",(x-side*.20,.12,.682),(.044,.045,.080),black,g,.009)
 box(g.name+"_BuckleRelease",(x-side*.20,.12,.725),(.031,.036,.009),red,g,.003)
 # Upper restraint mounts are fixed to the cabin, while buckle/seat rails
 # travel with the adjustable driver's bucket. Compensate upper belt vertices
 # before lowering driver assembly so the belt meets its body mounting point.
 xouter=x+side*.24;raise_belt=(.120,.080,.040,0) if side<0 else (0,0,0,0)
 path=[(xouter,.64,1.115+raise_belt[0]),(xouter,.60,.92+raise_belt[1]),(xouter,.52,.78+raise_belt[2]),(xouter,.44,.58)]
 vs=[(px+s*.023,py,pz) for px,py,pz in path for s in (-1,1)]
 band=mesh(g.name+"_BeltStrap",vs,[(i,i+1,i+3,i+2) for i in (0,2,4)],belt,g,False,recalc=False)
 mod=band.modifiers.new("Belt thickness","SOLIDIFY");mod.thickness=.002;apply_mod(band,mod)
 box(g.name+"_BeltTop",(xouter,.642,1.116+(.120 if side<0 else 0)),(.059,.035,.060),charcoal,g,.009)
 batch(g)
 if side<0:g.location.z-=.120
empty("JEC_DriverSeat",(-.392,.188,.598));empty("JEC_PassengerSeat",(.392,.188,.718))
empty("JEC_DriverEye",(-.392,.120,1.215));empty("JEC_DriverThreshold",(-1.07,-.04,0))
for s,label in [(-1,"Driver"),(1,"Passenger")]:
 g=empty("JEC_"+label+"DoorTrim")
 box(g.name+"_Card",(s*.839,-.061,.709),(.050,1.296,.530),burg,g,.025)
 box(g.name+"_FrontJambReturn",(s*.831,-.717,.709),(.045,.018,.510),burg,g,.007)
 box(g.name+"_RearJambReturn",(s*.831,.595,.709),(.045,.018,.510),burg,g,.007)
 box(g.name+"_VinylInsert",(s*.808,-.070,.756),(.035,1.155,.335),red,g,.024)
 # Belt molding follows the genuine door glass lower edge rather than a flat box.
 panel(g.name+"_UpperBeltMolding",[0,.08,.28,.5,.72,.92,1],[0,.18,.55,.88,1],
  lambda t,u:(s*(.851-.011*sin(pi*t)-.049+.043*u),-.725+1.333*t,1.025-.011*t-.027+.017*u),(0,0,-.022),black,g)
 tube(g.name+"_InnerWindowSeal",[(s*(.851-.011*sin(pi*t)-.008),-.725+1.333*t,1.025-.011*t-.009) for t in [0,.10,.25,.5,.75,.9,1]],.006,black,g,10)
 box(g.name+"_HorizontalBelt",(s*.790,-.06,.841),(.017,1.10,.030),black,g,.003)
 box(g.name+"_AluminumStrip",(s*.783,-.06,.857),(.006,1.075,.006),alum,g,.002)
 box(g.name+"_LowerPocket",(s*.802,.08,.54),(.048,.78,.118),black,g,.017)
 box(g.name+"_Armrest",(s*.760,-.03,.744),(.095,.58,.076),red,g,.025)
 tube(g.name+"_Pull",[(s*.735,-.26,.773),(s*.721,-.22,.789),(s*.721,-.02,.789),(s*.735,.025,.773)],.018,black,g,12)
 box(g.name+"_LatchRecess",(s*.777,-.430,.883),(.013,.154,.055),black,g,.012)
 tube(g.name+"_LatchHandle",[(s*.764,-.471,.884),(s*.757,-.450,.885),(s*.757,-.365,.891)],.008,alum,g,8)
 cyl(g.name+"_CrankBase",(s*.789,-.316,.782),(s*.772,-.316,.782),.030,charcoal,g,24)
 tube(g.name+"_Crank",[(s*.771,-.316,.782),(s*.764,-.294,.815),(s*.763,-.284,.838)],.007,alum,g,8)
 cyl(g.name+"_CrankKnob",(s*.769,-.284,.838),(s*.744,-.284,.838),.012,black,g,16)
 box(g.name+"_LockPin",(s*.825,.493,1.025),(.016,.017,.024),black,g,.005);batch(g)
empty("JEC_DoorPull",(-.721,-.145,.789))
dash=empty("JEC_Dashboard")
box("JEC_DashTop",(0,-.650,.985),(1.48,.244,.105),burg,dash,.028)
box("JEC_DashCover",(0,-.650,1.043),(1.46,.244,.019),carpet,dash,.012)
# Solid defroster shelf underneath lower windshield line; dark edge does not
# project onto exterior cowl/hood. This seals the dash to the actual windshield base.
panel("JEC_DashDefrosterShelf",[0,.12,.4,.75,1],[-1,-.9,-.55,0,.55,.9,1],
 lambda t,u:(u*(.752-.025*t),(-.783-.009*(1-u*u))*(1-t)-.702*t,1.028+.013*t+.005*(1-u*u)),(0,0,-.014),black,dash)
for x in (-.37,.37):
 box("JEC_DefrostVentStrip",(x,-.755,1.044),(.36,.043,.007),black,dash,.004)
 for j in range(12):box("JEC_DefrostVentSlat",(x-.154+j*.028,-.754,1.049),(.014,.036,.003),charcoal,dash,0)

box("JEC_DashLower",(0,-.691,.824),(1.44,.207,.246),burg,dash,.024)
box("JEC_ClusterHood",(-.392,-.565,.927),(.675,.130,.255),black,dash,.025)
box("JEC_ClusterRecess",(-.392,-.490,.930),(.577,.016,.231),charcoal,dash,.008)
X0,X1,Y,Z0,Z1=-.665,-.119,-.478,.816,1.045
rect("JEC_ClusterFace",X0,X1,Y,Z0,Z1,gauge,dash)
for x in (-.733,-.059):
 box("JEC_DashVentRecess",(x,-.580,.924),(.097,.086,.195),black,dash,.012)
 for j in range(7):box("JEC_DashVentSlat",(x,-.529,.846+j*.023),(.073,.020,.008),charcoal,dash,.003)
 box("JEC_DashVentSlider",(x,-.516,.908),(.019,.011,.029),black,dash,.003)
box("JEC_DashGlovebox",(.433,-.567,.863),(.516,.036,.182),burg,dash,.012)
box("JEC_GloveboxSeam",(.433,-.545,.960),(.501,.009,.006),black,dash,.002)
cyl("JEC_GloveboxLock",(.433,-.545,.869),(.433,-.534,.869),.017,alum,dash,24)
box("JEC_PassengerDashTrim",(.447,-.557,.975),(.515,.015,.013),alum,dash,.003)
# Steering wheel reference: red top/bottom, black grips and three broad dark spokes.
theta=math.radians(19.5);U=Vector((1,0,0));V=Vector((0,-sin(theta),cos(theta)));N=U.cross(V).normalized()
basis=Matrix((U,V,N)).transposed();steer_loc=Vector((-.392,-.338,.883));steering=empty("JEC_SteeringWheel",steer_loc,basis)
def sw(x,y,z=0):return tuple(steer_loc+U*x+V*y+N*z)
cyl("JEC_SteeringColumn",sw(0,0,.018),sw(0,0,.232),.046,black,dash,32,.055)
cyl("JEC_SteeringCollar",sw(0,0,.055),sw(0,0,.096),.060,charcoal,dash,32)
for s in (-1,1):
 tube("JEC_ColumnStalk",[sw(s*.04,.005,.085),sw(s*.088,.022,.087),sw(s*.128,.030,.091)],.006,alum,dash,10)
 cyl("JEC_ColumnStalkGrip",sw(s*.115,.027,.092),sw(s*.149,.035,.094),.012,black,dash,16)
radius=.176
def torus_arc(name,a,b,m,p):
 seg=max(8,int((b-a)/(2*pi)*108));S=12;vs=[]
 for j in range(seg+1):
  t=a+(b-a)*j/seg;rv=cos(t)*U+sin(t)*V
  for k in range(S):
   a2=2*pi*k/S;vs.append(tuple(steer_loc+rv*(radius+.0155*cos(a2))+N*(.0125*sin(a2))))
 fs=[tuple(range(S-1,-1,-1)),tuple(range(seg*S,(seg+1)*S))]+[(j*S+k,j*S+(k+1)%S,(j+1)*S+(k+1)%S,(j+1)*S+k) for j in range(seg) for k in range(S)]
 mesh(name,vs,fs,m,p,True)
for name,a,b,m in [("RedTop",37,143,red),("BlackLeft",143,220,black),("RedBottom",220,320,red),("BlackRight",320,397,black)]:
 torus_arc("JEC_Steer_"+name,math.radians(a),math.radians(b),m,steering)
def local_slab(name,outline,near,far,m,p):
 vs=[sw(x,y,z) for z in (near,far) for x,y in outline];n=len(outline)
 fs=[tuple(range(n-1,-1,-1)),tuple(range(n,2*n))]+[(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)]
 o=mesh(name,vs,fs,m,p);bevel(o,.003,2);return o
local_slab("JEC_Steer_SpokeHub",[(-.081,.047),(-.060,.057),(.060,.057),(.081,.047),(.067,-.017),(.036,-.072),(.022,-.117),(-.022,-.117),(-.036,-.072),(-.067,-.017)],-.017,.003,charcoal,steering)
for s in (-1,1):local_slab("JEC_Steer_SideSpoke",[(s*.045,.029),(s*.158,.035),(s*.169,.006),(s*.052,-.015)],-.008,.005,black,steering)
local_slab("JEC_Steer_LowerSpoke",[(-.029,-.049),(.029,-.049),(.025,-.164),(-.025,-.164)],-.011,.005,charcoal,steering)
local_slab("JEC_Steer_LowerLeather",[(-.026,-.112),(.026,-.112),(.023,-.166),(-.023,-.166)],-.017,-.009,red,steering)
cyl("JEC_SteerHorn",sw(0,0,-.017),sw(0,0,-.028),.039,black,steering,48)
cyl("JEC_SteerHornInset",sw(0,0,-.027),sw(0,0,-.030),.028,charcoal,steering,40)
r=.026;n=48;pts=[sw(0,0,-.031)]+[sw(r*cos(i*2*pi/n),r*sin(i*2*pi/n),-.031) for i in range(n)]
uvs=[(.25,.5)]+[(.25+.245*cos(i*2*pi/n),.5+.49*sin(i*2*pi/n)) for i in range(n)]
mesh("JEC_SteerGTBadge",pts,[(0,(i+1)%n+1,i+1) for i in range(n)],badges,steering,False,lambda f,i:uvs[i],recalc=False)
for a in [0,2*pi/5,4*pi/5,6*pi/5,8*pi/5]:
 cyl("JEC_SteerFastener",sw(.047*cos(a),.047*sin(a),-.016),sw(.047*cos(a),.047*sin(a),-.019),.004,steel,steering,12)
batch(steering)
empty("JEC_SteeringGrip_L",sw(-radius*.92,radius*.38,-.010),basis,steering)
empty("JEC_SteeringGrip_R",sw(radius*.92,radius*.38,-.010),basis,steering)
key_pos=Vector((-.292,-.402,.861));keyN=Vector((0,-1,0));keyU=Vector((1,0,0));keyV=keyN.cross(keyU)
key_basis=Matrix((keyU,keyV,keyN)).transposed();ign=empty("JEC_Ignition",key_pos,key_basis)
cyl("JEC_IgnitionBezel",key_pos+Vector((0,-.008,0)),key_pos+Vector((0,.010,0)),.019,alum,dash,24)
box("JEC_KeySlot",tuple(key_pos+Vector((0,.012,0))),(.011,.003,.003),black,dash,.001)
keygroup=empty("JEC_IgnitionKey",tuple(key_pos+Vector((0,.013,0))),key_basis,ign)
box("JEC_KeyBlade",tuple(key_pos+Vector((0,.023,0))),(.007,.032,.0025),alum,keygroup,.001)
box("JEC_KeyHead",tuple(key_pos+Vector((0,.046,0))),(.032,.025,.009),black,keygroup,.006)
for j in range(4):box("JEC_KeyNotch",tuple(key_pos+Vector((.0035,.012+j*.005,0))),(.003,.002,.0017),steel,keygroup,.0004)
batch(keygroup)


# Independent analog needles with pivot basis. OEM 0-85 MPH and 0-10,000 RPM external tach.
gauge_basis=Matrix((Vector((1,0,0)),Vector((0,0,1)),Vector((0,-1,0)))).transposed()
def pointer(name,center,length,angle):
 p=empty(name,center,gauge_basis);a=math.radians(angle);dx=cos(a);dz=sin(a);x,y,z=center
 pts=[(x-.006*dz,y+.004,z+.006*dx),(x+.006*dz,y+.004,z-.006*dx),(x+dx*length,y+.004,z+dz*length)]
 mesh(name+"_Pointer",pts,[(0,2,1)],needle,p,False,recalc=False)
 cyl(name+"_Hub",(x,y+.003,z),(x,y+.008,z),.007,charcoal,p,20);return p
speed_center=(X0+(X1-X0)*410/2048,Y+.002,Z0+(Z1-Z0)*(1-484/1024))
pointer("JEC_SpeedNeedle",speed_center,.062,220)
tachgroup=empty("JEC_TachAssembly");tx,ty,tz=(.045,-.463,.996)
cyl("JEC_TachHousing",(tx,ty-.060,tz),(tx,ty,tz),.073,alum,tachgroup,72)
cyl("JEC_TachInnerRim",(tx,ty-.005,tz),(tx,ty+.005,tz),.068,charcoal,tachgroup,72)
disc("JEC_TachDial",(tx,ty+.006,tz),.063,tachface,tachgroup)
pointer("JEC_TachNeedle",(tx,ty+.008,tz),.054,310)
box("JEC_TachShiftPod",(tx+.046,ty+.014,tz-.015),(.041,.024,.054),alum,tachgroup,.009)
cyl("JEC_TachShiftButton",(tx+.037,ty+.027,tz+.001),(tx+.037,ty+.033,tz+.001),.006,needle,tachgroup,24)
cyl("JEC_TachShiftKnob",(tx+.052,ty+.027,tz-.022),(tx+.052,ty+.035,tz-.022),.008,black,tachgroup,24)
tube("JEC_TachLampMount",[(tx+.04,ty-.035,tz+.032),(tx+.069,ty-.041,tz+.073)],.009,alum,tachgroup,10)
cyl("JEC_TachShiftLight",(tx+.069,ty-.070,tz+.080),(tx+.069,ty-.013,tz+.080),.028,alum,tachgroup,48)
cyl("JEC_TachShiftLens",(tx+.069,ty-.013,tz+.080),(tx+.069,ty-.007,tz+.080),.026,yellow,tachgroup,40)
batch(tachgroup)
box("JEC_CenterStack",(0,-.508,.771),(.282,.143,.228),black,dash,.018)
rect("JEC_CenterControlsFace",-.124,.124,-.431,.673,.865,controls,dash)
for z in (.821,.790):box("JEC_HVACSlider",(-.037,-.426,z),(.019,.013,.009),alum,dash,.002)
for x in (-.093,.093):cyl("JEC_RadioKnob",(x,-.432,.717),(x,-.418,.717),.019,charcoal,dash,28)
# Driver pedal faces move forward 65 mm and down 105 mm to match the
# recessed footwell and the articulated actor target. Upper firewall attachment
# points remain original; pedal arms extend rather than floating.
for name,x,y,z,w,h in [("Clutch",-.548,-.612,.448,.059,.072),("Brake",-.421,-.620,.452,.066,.071),("Gas",-.305,-.627,.424,.045,.111)]:
 tube("JEC_"+name+"PedalArm",[(x,-.691,.754),(x,-.671,.590),(x,y-.008,z)],.008,steel,dash,8)
 rot=Matrix.Rotation(math.radians(18),3,'X')
 box("JEC_"+name+"PedalPlate",(x,y,z),(w,.014,h),rubber,dash,.005,rot)
 for j in range(5):box("JEC_"+name+"PedalRib",(x,y+.010,z-h*.34+j*h*.17),(w*.81,.004,.004),black,dash,.001,rot)
empty("JEC_PedalGas",(-.305,-.589,.424));empty("JEC_PedalBrake",(-.421,-.583,.452));empty("JEC_FootRest",(-.565,-.546,.380))
console=empty("JEC_CenterConsole")
box("JEC_ConsoleBase",(0,-.020,.584),(.253,.86,.237),burg,console,.038)
for s in (-1,1):box("JEC_ConsoleRedRail",(s*.104,-.055,.687),(.052,.79,.087),red,console,.019)
box("JEC_ConsoleCenter",(0,-.096,.705),(.174,.480,.038),black,console,.021)
box("JEC_ArmrestHousing",(0,.260,.750),(.190,.316,.129),black,console,.036)
box("JEC_ArmrestTop",(0,.272,.823),(.196,.312,.062),black,console,.029)
tube("JEC_ArmrestSeam",[(-.085,.137,.839),(-.085,.387,.839),(.085,.387,.839),(.085,.137,.839)],.0019,thread,console,6)
levels=[(.715,.070,.103),(.728,.071,.103),(.737,.050,.069),(.752,.057,.080),(.765,.037,.055),(.779,.045,.055),(.790,.026,.037),(.805,.029,.035),(.816,.018,.021)]
n=48;pts=[]
for z,rx,ry in levels:
 for j in range(n):
  a=2*pi*j/n;xx=math.copysign(abs(cos(a))**.64,cos(a))*rx;yy=math.copysign(abs(sin(a))**.64,sin(a))*ry
  pts.append((xx,-.193+yy,z+.002*cos(a*6)))
fs=[tuple(range(n-1,-1,-1)),tuple(range((len(levels)-1)*n,len(levels)*n))]+[(i*n+j,i*n+(j+1)%n,(i+1)*n+(j+1)%n,(i+1)*n+j) for i in range(len(levels)-1) for j in range(n)]
mesh("JEC_ShiftBoot",pts,fs,black,console,True)
tube("JEC_ShifterShaft",[(0,-.193,.801),(0,-.181,.855),(0,-.152,.870)],.009,alum,console,12)
box("JEC_TShifterGrip",(0,-.148,.879),(.114,.038,.038),alum,console,.012,Matrix.Rotation(.13,3,'Y'))
mesh("JEC_ShifterBadge",[(-.040,-.127,.867),(.040,-.127,.867),(.040,-.127,.891),(-.040,-.127,.891)],[(3,2,1,0)],badges,console,False,lambda f,i:((.52,.26),(.98,.26),(.98,.74),(.52,.74))[i],recalc=False)
cyl("JEC_TShifterRedButton",(-.064,-.148,.879),(-.057,-.148,.879),.012,red,console,24)
box("JEC_ParkingBrake",(0,.031,.759),(.037,.135,.026),black,console,.010,Matrix.Rotation(-.18,3,'X'))
# Visible underside detail. Stylized nonfunctional suspension/exhaust silhouettes.
under=empty("JEC_ChassisDetails")
for s in (-1,1):
 if s>0:
  box("JEC_ChassisRail",(s*.44,.03,.337),(.085,3.98,.12),charcoal,under,.013)
 else:
  # Concealed driver's frame section must not protrude into the new low
  # cabin pan. The frame outside that local footwell is unchanged.
  box("JEC_DriverChassisRailFront",(-.44,-1.39,.337),(.085,1.14,.12),charcoal,under,.013)
  box("JEC_DriverChassisRailRear",(-.44,1.37,.337),(.085,1.30,.12),charcoal,under,.013)
  sections=[(-.82,.277,.397),(-.74,.245,.310),(-.65,.245,.310),(.40,.245,.310),(.52,.245,.310),(.62,.256,.351),(.72,.277,.397)]
  vs=[]
  for yy,lo,hi in sections:
   vs += [(-.4825,yy,lo),(-.3975,yy,lo),(-.3975,yy,hi),(-.4825,yy,hi)]
  fs=[(0,3,2,1),tuple(range((len(sections)-1)*4,len(sections)*4))]
  for i in range(len(sections)-1):
   for j in range(4):fs.append((i*4+j,i*4+(j+1)%4,(i+1)*4+(j+1)%4,(i+1)*4+j))
  mesh("JEC_DriverChassisRailRecess",vs,fs,charcoal,under,False)
 for y in (-1.487,1.487):
  cyl("JEC_SuspensionLink",(s*.43,y+.08,.31),(s*.62,y,.332),.026,steel,under,14)
  pts=[]
  for i in range(49):
   a=2*pi*4.4*i/48;pts.append((s*.575+.047*cos(a),y+.047*sin(a),.27+.16*i/48))
  tube("JEC_CoilSpring",pts,.009,charcoal,under,6)
 tube("JEC_TailPipe",[(s*.35,-1.18,.278),(s*.35,.43,.260),(s*.36,1.07,.280),(s*.48,1.48,.412),(s*.50,1.88,.301),(s*.56,2.24,.282),(s*.56,2.37,.281)],.026,steel,under,12)
 box("JEC_Muffler",(s*.35,.32,.266),(.175,.474,.106),steel,under,.038)
 # Exterior exhaust tips/animated anchors belong to the separate body asset.
cyl("JEC_RearAxle",(-.69,1.487,.335),(.69,1.487,.335),.037,charcoal,under,24)
cyl("JEC_Differential",(-.115,1.487,.335),(.115,1.487,.335),.115,charcoal,under,38)
tube("JEC_Driveshaft",[(0,-1.02,.355),(0,.42,.335),(0,1.44,.335)],.038,steel,under,16)
for g in (cabin,head,dash,console,under):batch(g)
# Export and machine-readable contract.
bpy.context.view_layer.update()
for o in C.objects:
 if o.type=="MESH":
  assert len(o.data.materials)==1,(o.name,len(o.data.materials))
  if not o.data.uv_layers:uv_metric(o)
  bm=bmesh.new();bm.from_mesh(o.data);loose=[v for v in bm.verts if not v.link_edges]
  if loose:bmesh.ops.delete(bm,geom=loose,context="VERTS");bm.to_mesh(o.data)
  bm.free()
  assert min(o.scale)>0 and not o.modifiers,(o.name,list(o.modifiers))
  for f in o.data.polygons:assert f.area>1e-10,(o.name,"degenerate polygon",f.index,f.area)
  o.data.calc_loop_triangles()
anchors={o.name:{"position":list(o.matrix_world.translation),"basis":[list(o.matrix_world.to_3x3().col[i]) for i in range(3)],"parent":o.parent.name if o.parent else None} for o in C.objects if o.type=="EMPTY"}
stats={"mesh_count":sum(o.type=="MESH" for o in C.objects),"triangles":sum(len(o.data.loop_triangles) for o in C.objects if o.type=="MESH"),"materials":len(materials),"per_mesh":[{"name":o.name,"triangles":len(o.data.loop_triangles),"uvs":len(o.data.uv_layers),"materials":len(o.data.materials)} for o in C.objects if o.type=="MESH"],"anchors":anchors,"steering_normal":list(N),"wheelbase":2.974,"diameter":.670,"exportReflectionY":True,
"notes":"Blender +X right, -Y front,+Z up. Single-material renderer meshes. Door trims world-preserving reparent under respective body door pivots. Gauge needle root +Z points front, speed 0-85 mph, tach 0-10000 rpm; needle visual zero at angle 220/310 degrees in Blender XZ (X positive angle; increasing = negative rotation about local +Z by 260/260deg)."}
(ROOT/"Materials.json").write_text(json.dumps({"version":1,"materials":materials},indent=2),encoding="utf-8")
(ROOT/"Validation.json").write_text(json.dumps(stats,indent=2),encoding="utf-8")
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/"ElCaminoDetails.blend"),compress=True)
# Canonical source stays -Y front. Only Unity FBX packet is reflected to
# compensate measured import convention, with positive transforms and corrected winding.
import sys
sys.path.insert(0,str(ROOT))
from export_unity_details import export_unity_details
export_unity_details(ROOT/"ElCaminoDetails.fbx",C.objects)
import hashlib
stats["fbx_sha256"]=hashlib.sha256((ROOT/"ElCaminoDetails.fbx").read_bytes()).hexdigest().upper()
stats["blend_sha256"]=hashlib.sha256((ROOT/"ElCaminoDetails.blend").read_bytes()).hexdigest().upper()
(ROOT/"Validation.json").write_text(json.dumps(stats,indent=2),encoding="utf-8")
print("JEC BUILD",json.dumps({k:v for k,v in stats.items() if k!="anchors"}))
def camera(name,location,target,lens=45):
 d=bpy.data.cameras.new(name);o=link(bpy.data.objects.new(name,d),R);o.location=location;o.rotation_euler=(Vector(target)-o.location).to_track_quat("-Z","Y").to_euler();d.lens=lens;d.clip_start=.035;return o
def light(name,location,target,power,size,col=(1,1,1)):
 d=bpy.data.lights.new(name,"AREA");o=link(bpy.data.objects.new(name,d),R);o.location=location;o.rotation_euler=(Vector(target)-o.location).to_track_quat("-Z","Y").to_euler();d.energy=power;d.shape="DISK";d.size=size;d.color=col
scene.world.color=(.20,.20,.20)
scene.render.engine="CYCLES";scene.cycles.samples=16;scene.cycles.use_denoising=True
scene.render.resolution_percentage=100;scene.render.image_settings.file_format="PNG";scene.view_settings.view_transform="AgX";scene.view_settings.look="AgX - Medium High Contrast";scene.view_settings.exposure=-1.05
light("Key",(1,-2.5,3.8),(0,0,.7),700,3.5,(1,.91,.80));light("Fill",(-2,1,2.9),(0,0,.8),320,3.0,(.86,.94,1));light("CabinFill",(0,.10,1.28),(0,-.4,.7),18,.5)
# RH renderer preview only: reflect semantic X so the display matches the expected
# logical left-handed Unity view. Source and FBX were finalized before reflection.
flip=Matrix.Diagonal((-1,1,1,1))
for o in C.objects:
 if not o.parent:o.matrix_world=flip@o.matrix_world
bpy.context.view_layer.update()
PREV=ROOT/"Previews";PREV.mkdir(exist_ok=True)
views=[("CabinOverview",(1.56,1.54,1.84),(0,-.13,.77),40),("DriverCockpit",(-.392,.46,1.235),(-.25,-.66,.92),35),("WheelClose",(-1.55,-1.85,.56),(-.732,-1.487,.335),52),("SeatsFromFront",(1.4,-1.15,1.55),(0,.25,.94),45)]
# hide roof/headliner just for close assembly preview (FBX/.blend already saved)
for o in head.children:o.hide_render=True
for nm,loc,target,lens in views:
 if nm=="WheelClose":light("WheelSoftbox",(2.22,-1.56,1.02),(.732,-1.487,.335),210,1.25)
 if nm=="SeatsFromFront":
  # Remove wheel-only preview light to keep seat lighting consistent.
  q=bpy.data.objects.get("WheelSoftbox")
  if q:q.hide_render=True
 scene.camera=camera(nm,(-loc[0],loc[1],loc[2]),(-target[0],target[1],target[2]),lens);scene.render.resolution_x=900;scene.render.resolution_y=900 if nm=="WheelClose" else 690
 scene.render.filepath=str(PREV/(nm+".png"));bpy.ops.render.render(write_still=True)
print("JEC preview renders complete")
