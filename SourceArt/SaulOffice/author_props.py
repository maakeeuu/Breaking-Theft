"""Saul office, Breaking Bad period. Original Blender meshes, metre scale.
Run from project root: blender -b -t 2 -P SourceArt/SaulOffice/author_props.py
Set SG_PREVIEW=1 to additionally render review stills. No external model dependencies.
"""
import bpy,bmesh,math,random,os,sys
from math import sin,cos,pi,sqrt
from mathutils import Vector,Matrix,Euler
from pathlib import Path
src=Path(__file__).resolve().parent
repo=src.parents[1]
art=repo/'Albuquerque/Assets/Art/SaulOffice'
art.mkdir(exist_ok=True,parents=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene
sc.unit_settings.system='METRIC'
sc.unit_settings.scale_length=1
bpy.context.preferences.filepaths.save_version=0
random.seed(26621)
# sRGB swatches; Blender's diffuse and BSDF inputs take linear values.
palette={'Asphalt':('555258',.95,0),'Patch':('494548',.96,0),'Tar':('3c3b39',.78,0),'Concrete':('bdb4a1',.88,0),'Curb':('c0ad92',.88,0),'Ochre':('be9855',.89,0),'Stripe':('d7cdb5',.92,0),'ADA':('4a6f83',.92,0),'Iron':('444440',.62,.35),'Steel':('959798',.39,.6),'Cabinet':('a5a18e',.64,.15),'Rubber':('312e2b',.86,0),'Dust':('ac9271',.94,0),'Bush':('707055',.9,0),'Sage':('8a8864',.9,0),'ClothRed':('b04643',.65,0),'ClothIvory':('e6ded2',.63,0),'Liberty':('c0c6a9',.64,0),'Seam':('969b81',.77,0),'Fold':('b0b69c',.75,0),'Tablet':('b4b99e',.66,0),'Flame':('e39445',.52,0),'FireTip':('b65139',.6,0),'Gold':('b0975b',.44,.45),'Brass':('977b45',.4,.62),'Cream':('ded5bc',.6,0),'Millwork':('c8bda7',.63,0),'Parchment':('b5a078',.92,0),'Walnut':('543620',.49,0),'Veneer':('825b3f',.63,0),'Woodline':('513a2d',.73,0),'Woodlight':('a87a4d',.64,0),'Oxblood':('734c39',.55,0),'Leather':('493b30',.59,0),'Moss':('5b6857',.75,0),'Carpet':('344962',.94,0),'LobbyFloor':('9b8569',.9,0),'Paper':('ded8bc',.88,0),'Folder':('bc996b',.83,0),'Lamp':('ece4a8',.36,0),'LampGreen':('53775e',.34,.08),'BookNavy':('405165',.77,0),'BookBurgundy':('764b44',.77,0),'Leaf':('4d6550',.83,0),'Terra':('ad755c',.9,0),'Glow':('ece9d2',.36,0),'Glass':('c4cdbe',.22,.04)}
palette.update({'TileBlack':('373634',.37,0),'TileCream':('c9c0a5',.38,0),'OfficePlaster':('a99f89',.83,0)})
mats={}
def lin(x): return x/12.92 if x<=.04045 else ((x+.055)/1.055)**2.4
for tag,(he,rough,metal) in palette.items():
    c=[lin(int(he[i:i+2],16)/255) for i in (0,2,4)]+[1]
    m=bpy.data.materials.new('SGP_'+tag);m.diffuse_color=c;m.use_nodes=True
    p=m.node_tree.nodes.get('Principled BSDF');p.inputs['Base Color'].default_value=c;p.inputs['Roughness'].default_value=rough;p.inputs['Metallic'].default_value=metal
    if tag in ('Glow','Lamp'):
        p.inputs['Emission Color'].default_value=c;p.inputs['Emission Strength'].default_value=.28
    if tag=='Glass': p.inputs['Alpha'].default_value=.23;m.diffuse_color=(*c[:3],.23);m.surface_render_method='DITHERED'
    mats[tag]=m
cols={n:bpy.data.collections.new(n) for n in ('Environment','Interior','Collision_Environment','Collision_Interior','Review')}
for c in cols.values(): sc.collection.children.link(c)
stage='Environment';name='Lot';agg={};xf=Matrix.Identity(4)
def move(x=0,y=0,z=0,a=0,rx=0,ry=0):
    global xf;xf=Matrix.Translation((x,y,z))@Euler((rx,ry,a)).to_matrix().to_4x4()
def grp(n):
    global name;name=n
def geo(mat,verts,faces,smooth=False):
    key=(stage,name)
    v,f,ms,sm=agg.setdefault(key,([],[],[],[]));base=len(v)
    v.extend(tuple(xf@Vector(p)) for p in verts);f.extend([tuple(base+i for i in p) for p in faces]);ms.extend([mat]*len(faces));sm.extend([smooth]*len(faces))
def box(mat,x,y,z,w,d,h,b=0):
    if b<=.0001:
        vs=[(x+i*w/2,y+j*d/2,z+k*h/2) for k in (-1,1) for j in (-1,1) for i in (-1,1)];geo(mat,vs,[(0,2,3,1),(4,5,7,6),(0,1,5,4),(1,3,7,5),(3,2,6,7),(2,0,4,6)]);return
    b=min(b,w*.47,d*.47,h*.47)
    # clipped edge profile with individual corner triangles, retaining broad flat faces.
    vs=[];fs=[];mp={}
    def vid(p):
        key=tuple(round(n,6) for n in p)
        if key not in mp: mp[key]=len(vs);vs.append((x+p[0],y+p[1],z+p[2]))
        return mp[key]
    hs=[w/2,d/2,h/2]
    def p(i,j,k,s,t,u,major):
        o=[0,0,0]
        for ax,sg in ((i,s),(j,t),(k,u)):o[ax]=sg*(hs[ax]-(0 if ax==major else b))
        return vid(o)
    for i in range(3):
        j,k=(i+1)%3,(i+2)%3
        for s in (-1,1):
            fs.append([p(i,j,k,s,t,u,i) for t,u in [(-1,-1),(1,-1),(1,1),(-1,1)]][::s])
        for s in (-1,1):
            for t in (-1,1): fs.append([p(i,j,k,s,t,-1,i),p(i,j,k,s,t,1,i),p(i,j,k,s,t,1,j),p(i,j,k,s,t,-1,j)])
    for s in (-1,1):
        for t in (-1,1):
            for u in (-1,1):fs.append([p(0,1,2,s,t,u,i) for i in range(3)])
    geo(mat,vs,fs)
def lathe(mat,x,y,prof,n=24,smooth=True):
    vs=[(x+rx*cos(a*2*pi/n),y+ry*sin(a*2*pi/n),z) for z,rx,ry in prof for a in range(n)]
    fs=[(r*n+j,r*n+(j+1)%n,(r+1)*n+(j+1)%n,(r+1)*n+j) for r in range(len(prof)-1) for j in range(n)]
    fs+=[tuple(reversed(range(n))),tuple((len(prof)-1)*n+j for j in range(n))];geo(mat,vs,fs,smooth)
def tube(mat,points,r,n=8,oval=1):
    if isinstance(r,(int,float)):r=[r]*len(points)
    pts=[Vector(p) for p in points];vs=[]
    for i,(p,rad) in enumerate(zip(pts,r)):
        direct=(pts[min(i+1,len(pts)-1)]-pts[max(i-1,0)]).normalized()
        aux=Vector((0,1,0)) if abs(direct.y)<.85 else Vector((1,0,0))
        v=direct.cross(aux).normalized();u=direct.cross(v).normalized()
        vs.extend(tuple(p+rad*(cos(j*2*pi/n)*v+sin(j*2*pi/n)*u*oval)) for j in range(n))
    fs=[(i*n+j,i*n+(j+1)%n,(i+1)*n+(j+1)%n,(i+1)*n+j) for i in range(len(pts)-1) for j in range(n)]
    fs.extend([tuple(reversed(range(n))),tuple((len(pts)-1)*n+j for j in range(n))]);geo(mat,vs,fs,True)
def bulb(mat,x,y,z,rx,ry,rz,n=20,nr=12):
    prof=[(z+rz*sin(t),max(.002,rx*cos(t)),max(.002,ry*cos(t))) for t in [-pi/2+pi*j/nr for j in range(nr+1)]]
    lathe(mat,x,y,prof,n)
def ring(mat,c,normal,rad,th,n=28):
    norm=Vector(normal).normalized();v=norm.cross(Vector((0,0,1)) if abs(norm.z)<.95 else Vector((0,1,0))).normalized();u=norm.cross(v).normalized();pts=[Vector(c)+rad*(v*cos(j*2*pi/n)+u*sin(j*2*pi/n)) for j in range(n+1)];tube(mat,pts,th,7)
def collider(n,x,y,z,w,d,h):
    global stage,name
    s0,n0=stage,name;stage='Collision_'+s0;name='COL_'+n;box('Iron',x,y,z,w,d,h);stage,name=s0,n0
def swingbox(mat,p1,p2,th,h,z):
    x,y=p1; a,b=p2;v=Vector((a-x,b-y));nx,ny=-v.y/v.length*th/2,v.x/v.length*th/2;vs=[(u+side*nx,vv+side*ny,zz) for zz in (z-h/2,z+h/2) for u,vv in (p1,p2) for side in (-1,1)];geo(mat,vs,[(0,1,3,2),(4,6,7,5),(0,4,5,1),(2,3,7,6),(1,5,7,3),(0,2,6,4)])
def surface(mat,pts,z):geo(mat,[(x,y,z) for x,y in pts],[tuple(range(len(pts)))])
def label(txt,xyz,height,mat,maxw=None):
    font=bpy.data.curves.new(txt,'FONT');font.body=txt;font.size=height;font.align_x='CENTER';font.align_y='CENTER';font.extrude=.0006;font.resolution_u=3
    o=bpy.data.objects.new(txt,font);cols[stage].objects.link(o);o.matrix_world=xf@Matrix.Translation(xyz)@Euler((pi/2,0,0)).to_matrix().to_4x4();o.data.materials.append(mats[mat]);bpy.context.view_layer.update()
    if maxw and o.dimensions.x>maxw:o.scale*=maxw/o.dimensions.x
    deps=bpy.context.evaluated_depsgraph_get();bpy.context.view_layer.update();mesh=bpy.data.meshes.new_from_object(o.evaluated_get(deps));inv=xf.inverted()@o.matrix_world
    geo(mat,[inv@v.co for v in mesh.vertices],[tuple(p.vertices) for p in mesh.polygons]);bpy.data.objects.remove(o,do_unlink=True);bpy.data.meshes.remove(mesh)

# FORECOURT. Flat asphalt driveway meets the city's street shoulder at local Y=-18.90.
grp('Surf_Forecourt')
box('Asphalt',0,-8.30,-.089,41.8,21.2,.10,.018)
box('Asphalt',0,8.0,-.09,41.8,7.6,.096,.014)
for x in (-19.4,19.4):box('Asphalt',x,3.8,-.091,3.0,12.4,.10,.02)
collider('Apron',0,-9.6,-.113,41.8,18.6,.15)
for side in (-1,1):
    collider('ServiceLane'+str(side),side*19.4,3.6,-.118,2.95,16.3,.15)
grp('Surf_ConcreteWalk')
for i in range(19):
    center=-17.1+i*1.9; box('Concrete',center,-6.61,.011,1.891,2.23,.09,.009)
for i in range(23):
    x=-17.6+1.6*i
    if abs(x)>.86: box('Curb',x,-7.76,.006,1.591,.22,.11,.015)
# Flush cut curb ramp centered along entry line. Side joints, not a blocking lip.
for x0,x1,z0,z1 in [(-1.32,-.87,.05,-.025),(-.87,.87,-.025,-.025),(.87,1.32,-.025,.05)]:
    geo('Curb',[(x0,-7.88,z0),(x1,-7.88,z1),(x1,-7.47,.056),(x0,-7.47,.056)],[(0,1,2,3)])
collider('Walk',0,-6.605,.004,36.03,2.21,.102)
# Diagonal hatch + accessibility symbol belongs to the individual closest space.
grp('Mark_Parking')
for i in list(range(-5,0))+list(range(0,6)):
    x=i*2.86+.25
    swingbox('Stripe',(x,-12.83),(x,-8.13),.082,.009,-.032)
for x in (-2.61,.25):
    swingbox('ADA',(x-.085,-12.68),(x-.085,-8.26),.08,.009,-.031)
for j in range(8):
    y=-12.63+j*.56
    swingbox('Stripe',(.28,y),(1.38,min(-8.18,y+1.05)),.067,.01,-.030)
# Wheelchair pavement stencil: a partial circular sweep, spine and bent legs, small head.
move(-1.18,-10.65,-.028)
surface('ADA',[(-.52,-.65),(.52,-.65),(.52,.65),(-.52,.65)],0)
pts=[(-.114+.31*cos(a*pi/180),-.12+.31*sin(a*pi/180),.004) for a in range(85,339,9)]
tube('Stripe',pts,.029,5)
tube('Stripe',[(-.13,.21,.005),(-.073,-.03,.005),(.17,-.03,.005),(.30,-.286,.005),(.39,-.24,.005)],.035,5)
tube('Stripe',[(-.07,.116,.005),(.22,.116,.005)],.027,5)
lathe('Stripe',-.145,.333,[(.003,.075,.075),(.008,.075,.075)],16);move()
grp('Forecourt_WheelStops')
for i in [-5,-4,-3,-2,-1,1,2,3,4]:
    x=(i+.52)*2.86+.24;box('Curb',x,-8.96,.053,1.66,.25,.175,.038)
    for sx in (-.57,.57):
        lathe('Iron',x+sx,-8.96,[(.132,.016,.016),(.142,.017,.017)],10)
    collider('Stop%02d'%(i+5),x,-8.96,.054,1.63,.24,.17)
grp('Mark_SurfaceWear')
rng=random.Random(44)
for j in range(22):
    x=rng.uniform(-19.1,19.1);y=rng.uniform(-18.05,-10);pts=[(x,y,-.035)]
    for k in range(rng.randint(3,8)):
        pts.append((pts[-1][0]+rng.uniform(.14,.55),pts[-1][1]+rng.uniform(-.35,.35),-.035))
    for k in range(len(pts)-1):
        p,q=pts[k:k+2];swingbox('Tar',p[:2],q[:2],rng.uniform(.012,.026),.002,-.033)
    if j%3==0:
        q=pts[2];swingbox('Tar',q[:2],(q[0]-.42,q[1]+.31),.015,.002,-.033)
for x,y,s in [(-7.4,-12,1.2),(9.3,-10.57,.8),(4.1,-15,.69),(-14.3,-14.5,.9)]:
    pts=[(x+(s+rng.uniform(-.14,.12))*cos(j*pi/7),y+(.43*s+rng.uniform(-.04,.04))*sin(j*pi/7)) for j in range(14)]
    surface('Patch',pts,-.036)
# Desert planting pockets sit clear of both access lanes. Low masonry and xeric woody shrubs.
def shrub(x,y,z,sz):
    for j in range(24):
        ang=j*2.4;dx=sz*cos(ang)*sqrt((j+.3)/24);dy=sz*sin(ang)*sqrt((j+.3)/24)
        ht=sz*(.39+.65*max(0,1-(j/24)**2));tip=(x+dx,y+dy,z+ht)
        tube('Woodline',[(x,y,z),(x+dx*.6,y+dy*.6,z+ht*.56),tip],[.012*sz,.010*sz,.006*sz],5)
        bulb('Bush' if j%3 else 'Sage',*tip,.16*sz,.15*sz,.16*sz,7,5)
for s in (-1,1):
    grp('Forecourt_Planter_'+str(s));x=s*18.79;y=-11.1
    lathe('Curb',x,y,[(-.037,.95,2.15),(.10,.95,2.15),(.145,.89,2.08)],22)
    lathe('Dust',x,y,[(.143,.855,2.035),(.149,.855,2.035)],22)
    shrub(x,y-.62,.15,.65);shrub(x+.08,y+.47,.15,.85)
    for j in range(16):
        a=j*2.39;r=.59*(j%8)/8
        bulb('Curb',x+r*cos(a),y+1.8*r*sin(a),.16,.045,.055,.038,7,4)
# freestanding twin shoebox lot lamps; not all cars should collide with decorative spokes.
for i,(x,y) in enumerate([(-19.70,-7.42),(19.70,-7.42)]):
    grp('LotLight_'+str(i))
    lathe('Concrete',x,y,[(-.04,.29,.29),(.47,.29,.29),(.5,.26,.26)],16)
    box('Iron',x,y,.52,.33,.33,.05,.009)
    lathe('Iron',x,y,[(.54,.088,.088),(4.40,.065,.065),(5.10,.046,.046)],12)
    box('Iron',x,y,4.99,1.20,.092,.09,.008)
    for s in (-1,1):
        box('Iron',x+.6*s,y,5.04,.54,.32,.13,.032)
        box('Glow',x+.6*s,y,4.974,.415,.232,.025,.02)
    collider('LightBase'+str(i),x,y,.24,.56,.56,.55)
# Rear power conduit/meter banks; keep vents and main architecture readable.
grp('Service_MeterBank')
for i in range(2):
    x=-7.55+i*.64;y=9.62
    box('Cabinet',x,y,1.39,.49,.2,.79,.023)
    tube('Steel',[(x,y+.05,1.50),(x,y+.19,1.50)],[.148,.132],24)
    tube('Glow',[(x,y+.18,1.5),(x,y+.20,1.50)],.097,24)
    tube('Steel',[(x-.13,y,.04),(x-.13,y,.99)],.032,12);tube('Iron',[(x+.13,y,.07),(x+.13,y,.997)],.019,10)
# Rooftop inflatable. Sewn cylindrical gores, soft spiral robe, right arm/torch on viewer left.
# Raise the inflatable on a welded, ballasted equipment stand to clear the original parapet.
# Camera road eye 1.62m at Y -26: fascia top 5.005 at Y -5.56; at front stripe Y -5.07,
# sight-line height 5.086m. Stripe starts Z5.38, so it remains visible from the street.
LIB_X,LIB_Y,LIB_Z=-4.4,-4.15,5.32
grp('Liberty_RoofStand');move(LIB_X,LIB_Y,4.51)
for xx in (-1.09,1.09):
    box('Iron',xx,0,.052,.25,1.58,.104,.018)
    box('Cabinet',xx,0,.129,.19,1.44,.05,.009)
    for yy in (-.64,.64):
        box('Steel',xx,yy,.445,.087,.089,.65,.005)
        box('Iron',xx,yy,.172,.158,.17,.041,.008)
        for h in (.18,.737):
            tube('Steel',[(xx-.095,yy,h),(xx+.095,yy,h)],.014,8)
    for side in (-1,1):
        tube('Iron',[(xx,side*.62,.174),(xx,-side*.62,.775)],.035,7)
for yy in (-.64,.64):
    box('Iron',0,yy,.763,2.40,.11,.105,.006)
    tube('Steel',[(-1.07,yy,.18),(1.07,yy,.76)],.032,8)
# Subtle braced anchoring straps transfer tension down from the elevated plate to the ballast frame.
for side in (-1,1):
    tube('Iron',[(side*1.50,.78,.872),(side*1.09,.64,.20)],.014,6)
    box('Steel',side*1.50,.78,.831,.16,.13,.040,.006)
grp('Liberty_RoofAnchor');move(LIB_X,LIB_Y,LIB_Z)
box('Iron',0,0,.045,2.60,1.69,.09,.035)
for x in (-1.20,1.20):
    for y in (-.69,.69):box('Rubber',x,y,.075,.17,.18,.09,.025)
# soft striped multilobed pedestal with rounded rectangular elliptical outline.
def stripe_base():
    vs=[];fs=[];ma=[];N=64;pro=[(.06,.91),(.11,.97),(.20,1),(.48,1),(.60,.97),(.66,.88)]
    def sg(a,p):return math.copysign(abs(a)**p,a)
    for zz,rr in pro:
        for i in range(N):
            t=2*pi*i/N;k=rr*(1+.012*cos(t*16));vs.append((1.39*k*sg(cos(t),.67),.92*k*sg(sin(t),.67),zz+.009*cos(t*16)))
    for row in range(len(pro)-1):
        for i in range(N):
            face=(row*N+i,row*N+(i+1)%N,(row+1)*N+(i+1)%N,(row+1)*N+i);geo('ClothRed' if (i//4)%2==0 else 'ClothIvory',[vs[v] for v in face],[(0,1,2,3)],True)
    geo('ClothIvory',vs[-N:],[tuple(range(N))])
stripe_base()
grp('Liberty_GoredRobe')
P=[(.63,.67,.45,.11),(.73,.72,.47,.10),(.85,.70,.46,.085),(1.14,.67,.45,.075),(1.44,.63,.40,.04),(1.74,.61,.41,.035),(1.92,.56,.40,.05),(2.14,.49,.36,.065),(2.35,.50,.35,.048),(2.55,.56,.37,.03),(2.77,.67,.40,.002),(2.96,.66,.39,-.018),(3.10,.57,.34,-.037),(3.19,.39,.26,-.04),(3.24,.29,.23,-.04)]
def robe(z,t):
    j=next((k for k in range(len(P)-1) if P[k+1][0]>=z),len(P)-2)
    a,b=P[j:j+2];q=max(0,min(1,(z-a[0])/(b[0]-a[0])));rx,ry,cx=[a[k]*(1-q)+b[k]*q for k in (1,2,3)];wave=(.030*cos(10*t+.48*z)+.011*sin(19*t+.22*z)+.010*cos(5.15*z+3*t))
    return (cx+(rx+wave)*cos(t),.012+(ry+wave*.6)*sin(t),z)
N=48;vs=[robe(z[0],j*2*pi/N) for z in P for j in range(N)];fs=[(i*N+j,i*N+(j+1)%N,(i+1)*N+(j+1)%N,(i+1)*N+j) for i in range(len(P)-1) for j in range(N)];geo('Liberty',vs,fs,True)
def cloth_path(mat,coords,rr=.013):
    pts=[]
    for z,a in coords:
        p=Vector(robe(z,a));p.x+=.004*cos(a);p.y+=.004*sin(a);pts.append(p)
    tube(mat,pts,rr,6)
for i in range(10):
    t=i*2*pi/10;cloth_path('Fold',[(.69+2.42*j/19,t+.08*sin(j*.26+i)) for j in range(20)],.009)
# Overlapping diagonal wrapped sash, sewn hem and terminal folds.
for i in range(3):
    off=.07*i;coords=[(min(3.12,1.51+off+.99*j/21+.14*sin(j*pi/21)), -2.94+2.68*j/21) for j in range(22)]
    cloth_path('Liberty' if i!=1 else 'Fold',coords,.031 if i!=1 else .018)
grp('Liberty_ArmsAndCrown')
# Left side of image: raised right sleeve/arm bending outward into vertical torch.
tube('Liberty',[(-.43,-.01,2.91),(-.63,-.045,3.02),(-.80,-.08,3.21),(-.89,-.10,3.42),(-.96,-.12,3.59)],[.29,.282,.235,.215,.21],24,.91)
tube('Fold',[(-.91,-.12,3.45),(-.97,-.12,3.56),(-1.01,-.12,3.65)],[.235,.23,.197],23,.88)
tube('Liberty',[(-1.00,-.12,3.54),(-1.05,-.14,3.75),(-1.09,-.145,3.98),(-1.11,-.14,4.08)],[.162,.151,.125,.129],20)
bulb('Liberty',-1.11,-.14,4.13,.144,.146,.18)
for j in range(3):tube('Fold',[(-1.22,-.23,4.08+j*.046),(-1.15,-.267,4.07+j*.046),(-1.06,-.27,4.08+j*.046)],[.020,.024,.014],6)
lathe('Tablet',-1.116,-.145,[(4.09,.064,.064),(4.30,.068,.068),(4.36,.129,.129),(4.41,.148,.148),(4.46,.125,.125)],20)
# Fluted soft flame, leaning tip and short twisting tongues.
tube('Flame',[(-1.12,-.145,4.42),(-1.14,-.145,4.52),(-1.10,-.14,4.65),(-1.13,-.15,4.77),(-1.075,-.15,4.85)],[.106,.122,.083,.045,.004],18)
tube('FireTip',[(-1.18,-.226,4.49),(-1.21,-.205,4.60),(-1.17,-.19,4.72)],[.042,.044,.002],11)
# bent supporting arm and distinct tablet at chest.
tube('Liberty',[(.43,0,2.94),(.62,-.09,2.87),(.72,-.16,2.64),(.71,-.24,2.53),(.60,-.33,2.56),(.47,-.42,2.77)],[.28,.25,.225,.21,.194,.146],22)
tube('Fold',[(.65,-.30,2.54),(.58,-.34,2.58),(.51,-.39,2.67)],[.198,.195,.172],18)
move(LIB_X+.32,LIB_Y-.41,LIB_Z+2.96,ry=-.20);box('Tablet',0,0,0,.45,.12,.65,.065);box('Seam',0,-.063,.0,.35,.016,.52,.017)
for i in range(3):box('Fold',0,-.076,.12-i*.08,.22-i*.02,.008,.014,.003)
move(LIB_X,LIB_Y,LIB_Z)
bulb('Liberty',.432,-.46,2.78,.13,.11,.15)
# Individual soft contours and minimal stitched facial features, in proportion to costume.
bulb('Fold',-.055,.035,3.50,.324,.285,.37)
lathe('Liberty',-.055,-.075,[(3.18,.117,.13),(3.23,.19,.175),(3.34,.235,.205),(3.55,.245,.21),(3.64,.204,.188),(3.72,.13,.12)],28)
for s in (-1,1):
    x=-.055+s*.097; tube('Seam',[(x-.041,-.267,3.48),(x,-.282,3.485),(x+.041,-.262,3.479)],[.007,.009,.006],7);bulb('Liberty',-.055+s*.226,-.093,3.418,.043,.046,.077,12,8)
bulb('Liberty',-.055,-.278,3.426,.037,.049,.051,14,9)
tube('Fold',[(-.109,-.261,3.337),(-.056,-.269,3.329),(.005,-.261,3.338)],.008,7)
# crown-band and seven fabric rays fan across skyline, not a rigid cone helmet.
lathe('Tablet',-.055,-.012,[(3.56,.289,.24),(3.61,.304,.251),(3.69,.278,.23)],28)
for i in range(7):
    a=pi*.05+i*pi*.90/6;u=cos(a);v=sin(a)
    tube('Liberty',[(-.055+.235*u,-.018,3.60+.12*v),(-.055+.32*u,-.006,3.62+.23*v),(-.055+.60*u,.028,3.58+.51*v)],[.084,.062,.007],11,.61)
for s in (-1,1):
    for j in range(3):
        x=-.055+s*(.219+.023*j)
        tube('Fold',[(x,.015+j*.05,3.61),(x+s*.040,.039+j*.064,3.46),(x+s*.067,.022+j*.06,3.28)],[.036,.054,.03],8)
# Guy lines from rooftop lugs, keep subtle. Safety bridle, welded D-rings.
grp('Liberty_Tether')
for side in (-1,1):
    tube('Seam',[(side*.64,.21,1.66),(side*1.16,.51,.51),(side*1.50,.78,.062)],.011,5)
    box('Steel',side*1.50,.78,.048,.15,.11,.033,.007)
move()

# RECEPTION. The checkerboard tile floor is an original modeled pattern, not a copied image.
# Kept inside the existing slab and shell; flush transition to blue carpet at Y1.55.
stage='Interior';move();grp('Surf_ReceptionFloors')
box('LobbyFloor',0,-1.975,.066,11.76,7.05,.014)
box('Carpet',0,5.34,.071,11.76,7.86,.02)
for ix in range(25):
    a=-5.88+ix*.48;b=min(5.88,a+.48)
    if b<=a:continue
    for iy in range(15):
        c=-5.50+iy*.48;d=min(1.55,c+.48)
        if d<=c:continue
        box('TileBlack' if (ix+iy)%2 else 'TileCream',(a+b)/2,(c+d)/2,.077,(b-a)-.003,(d-c)-.003,.008,.001)
grp('Reception_Partitions')
# The study wall has a centred door, straight across from the central porthole/desk.
# Waiting-room side retains 1970s timber paneling; a warm upper plaster band recreates the reference.
Y=1.55;lh=.078;top=4.375;door_specs={}
def wallspan(tag,x1,x2,z1,z2):
    if z1<2.78:
        hh=min(z2,2.78);box('Veneer',(x1+x2)/2,Y,(z1+hh)/2,x2-x1,.135,hh-z1,.006)
    if z2>2.78:
        ll=max(z1,2.78);box('OfficePlaster',(x1+x2)/2,Y,(ll+z2)/2,x2-x1,.135,z2-ll,.004)
    collider(tag,(x1+x2)/2,Y,(z1+z2)/2,x2-x1,.135,z2-z1)
wallspan('LobbyWest',-5.86,-.684,lh,top)
wallspan('LobbyEast',.684,5.87,lh,top)
wallspan('LobbyLintel',-.684,.684,2.54,top)
for i in range(47):
    x=-5.78+i*.252
    lo=.081 if abs(x)>.684 else 2.55
    box('Woodline',x,Y-.072,(2.772+lo)/2,.010,.008,2.772-lo)
for a,b in [(-5.87,-.684),(.684,5.87)]:
    box('Woodline',(a+b)/2,Y-.072,.149,b-a,.055,.14,.006)
    box('Veneer',(a+b)/2,Y-.077,2.777,b-a,.035,.038,.004)
# Office-facing wall: cream plaster above stained low panelling, as viewed FROM centre porthole.
grp('Office_ReverseWall')
for a,b in [(-5.87,-.684),(.684,5.87)]:
    box('OfficePlaster',(a+b)/2,Y+.078,2.30,b-a,.025,2.49,.004)
    box('Veneer',(a+b)/2,Y+.085,.62,b-a,.041,1.08,.007)
    for z in (.14,1.15):box('Millwork',(a+b)/2,Y+.102,z,b-a,.050,.07,.006)
box('OfficePlaster',0,Y+.078,3.015,1.37,.025,.95,.004)
# Cashier is on EAST side of waiting room, left of interior-to-exterior camera.
# Staff chamber is wholly inside hero tenant. Exterior doorway on west is unobstructed.
X=3.75
grp('Reception_StaffAlcove')
def staffspan(tag,y0,y1,z0,z1):
    if z0<2.78:
        hh=min(z1,2.78);box('Veneer',X,(y0+y1)/2,(z0+hh)/2,.135,y1-y0,hh-z0,.004)
    if z1>2.78:
        ll=max(z0,2.78);box('OfficePlaster',X,(y0+y1)/2,(ll+z1)/2,.135,y1-y0,z1-ll,.004)
    collider(tag,X,(y0+y1)/2,(z0+z1)/2,.135,y1-y0,z1-z0)
staffspan('CashierReturnSouth',-5.50,-5.17,lh,top)
staffspan('CashierDoorHeader',-5.17,-3.85,2.34,top)
staffspan('CashierReturnMid',-3.85,-3.25,lh,top)
staffspan('CashierSillWall',-3.25,-.20,lh,1.04)
staffspan('CashierHeaderWall',-3.25,-.20,2.27,top)
staffspan('CashierReturnNorth',-.20,1.55,lh,top)
for i in range(28):
    yy=-5.38+i*.252
    if -5.17<yy<-3.85:bounds=[(2.40,2.772)]
    elif -3.25<yy<-.20:bounds=[(.081,1.02),(2.28,2.772)]
    else:bounds=[(.081,2.772)]
    for a,b in bounds:box('Woodline',X-.072,yy,(a+b)/2,.008,.010,b-a)
for a,b in [(-5.50,-5.17),(-3.85,1.55)]:
    box('Woodline',X-.084,(a+b)/2,.149,.055,b-a,.14,.006)
    box('Veneer',X-.084,(a+b)/2,2.777,.035,b-a,.038,.004)
# Three separate aluminium cashier panes, each isolated from another and from frame collisions.
grp('Reception_ServiceHatch')
ya,yb=-3.25,-.20;n=3
for i in range(n+1):
    yy=ya+(yb-ya)*i/n
    box('Millwork',X-.04,yy,1.655,.20,.063,1.26,.008);collider('CashierMullion'+str(i),X-.04,yy,1.655,.20,.063,1.26)
for i,z in enumerate((1.04,2.27)):
    box('Millwork',X-.025,(ya+yb)/2,z,.22,(yb-ya)+.075,.076,.008)
    collider('CashierCrossbar'+str(i),X-.025,(ya+yb)/2,z,.22,(yb-ya)+.075,.076)
for i in range(n):
    yy=ya+(yb-ya)*(i+.5)/n;w=(yb-ya)/n-.063;tag='SAUL_RECEPTION_%02d'%(i+1)
    grp('PANE_'+tag);box('Glass',X,yy,1.655,.012,w,1.154)
    collider('PANE_'+tag,X,yy,1.655,.012,w,1.154)
grp('Reception_ServiceHatch')
box('Walnut',X-.055,(ya+yb)/2,1.029,.53,3.16,.077,.022)
collider('ServiceSill',X-.055,(ya+yb)/2,1.029,.53,3.16,.077)
move(X-.080,-.01,1.63,a=-pi/2)
box('Gold',0,0,0,.62,.025,.19,.012);label('RECEPTION',(0,-.018,.003),.086,'Woodline',.55);move()
# Staff desk and phone remain handmade original props.

def phone(x,y,z):
    box('Iron',x,y,z+.031,.23,.18,.057,.017);box('Cabinet',x+.033,y-.026,z+.065,.12,.08,.012,.007)
    for i in range(3):
        for j in range(3):box('Iron',x-.004+i*.029,y-.054+j*.023,z+.074,.013,.012,.007,.002)
    tube('Rubber',[(x-.058,y+.016,z+.088),(x-.057,y+.051,z+.093),(x+.104,y+.055,z+.094),(x+.106,y+.026,z+.088)],[.032,.023,.023,.032],9)
def paperstack(x,y,z,w=.27,d=.20,h=.055):
    box('Folder',x,y,z+h*.5,w+.013,d+.009,h,.004)
    for i in range(3):
        box('Paper',x+(.002 if i==1 else -.002),y-.003,z+h+.003+i*.004,w-.01,d-.009,.003)
grp('Reception_StaffDesk')
move(4.03,-1.725,0,a=pi*.50)
box('Veneer',0,0,.86,3.00,.54,.075,.014)
for x in (-1.20,1.20):
    box('Woodline',x,0,.46,.39,.45,.69,.01)
    for z in (.27,.48,.68):
        box('Veneer',x,-.234,z,.349,.026,.18,.006);box('Cabinet',x,-.254,z,.13,.025,.025,.005)
phone(-.98,.02,.9);paperstack(.66,.035,.90,.24,.18,.022)
move();collider('StaffCounter',4.03,-1.725,.49,.54,3.00,.81)
# Back wall creates a useful ~1.07m walking aisle; files aren't jammed into the cashier desk.
for i,yy in enumerate((-1.95,-1.35)):
    move(5.58,yy,.08,a=-pi*.50)
    box('Cabinet',0,0,.60,.52,.45,1.2,.018)
    for j in range(3):
        z=.26+j*.35;box('Steel',0,-.235,z,.465,.025,.30,.009);box('Cabinet',0,-.255,z+.05,.19,.019,.066,.007);box('Iron',0,-.27,z-.03,.165,.02,.021,.005)
    move();collider('StaffCabinet_'+str(i),5.58,yy,.68,.45,.52,1.20)
move(5.57,.58,0,a=-pi*.50)
box('Woodline',0,0,.86,1.35,.43,.075,.012)
for xx in (-.54,.54):box('Veneer',xx,0,.447,.23,.40,.73,.01)
box('Iron',-.14,-.01,.918,.78,.28,.05,.009)
for j in range(6):
    x=-.44+j*.09;hh=.25+(j%3)*.016
    box('Folder' if j%3 else 'BookBurgundy',x,-.01,.947+hh*.50,.076,.25,hh,.003)
    box('Paper',x,-.136,.947+hh-.042,.055,.007,.031)
paperstack(.43,0,.90,.25,.18,.014)
move();collider('StaffConsole',5.57,.58,.49,.43,1.35,.81)
# Closed rebated frame to side-room from reception (normal west).
grp('Reception_StaffDoorTrim')
for yy in (-5.17,-3.85):
    box('Walnut',X,yy,1.20,.21,.10,2.24,.006)
    collider('StaffDoorJamb'+str(yy),X,yy,1.20,.21,.10,2.24)
box('Walnut',X,-4.51,2.34,.23,1.54,.12,.007)

def fit_door_stops(did,pivot,yaw,w,h,opening):
    # Closed operating reveal is 3mm per side and over the head. A dark 26mm
    # rebated stop seals the view behind the leaf without restricting its swing;
    # stops sit on the side opposite the opening direction.
    grp('Reception_DoorStops')
    move(*pivot,a=yaw)
    yy=-math.copysign(.049,opening)
    for xx in (.009,w-.009):
        box('Woodline',xx,yy,h*.50,.026,.026,h+.004,.0015)
    box('Woodline',w*.50,yy,h-.009,w+.006,.026,.026,.0015)
    box('Woodline',w*.50,0,-.004,w+.006,.154,.003,.001)
    move()

def make_door(did,pivot,yaw,w,h,opening,ornate):
    grp('DOOR_'+did);move(*pivot,a=yaw)
    box('Walnut',w/2,0,h/2,w,.072,h,.0025)
    fwidth=w*.355
    for dz,hh in [(h*.25,h*.30),(h*.68,h*.40)]:
        for s in (-1,1):
            for dx in (w*.27,w*.73):
                box('Woodline',dx,s*.038,dz,fwidth,.024,hh,.017)
                box('Veneer',dx,s*.057,dz,fwidth-.070,.014,hh-.075,.017)
    for s in (-1,1):
        box('Brass',w-.105,s*.047,1.002,.058,.022,.13,.009);bulb('Brass',w-.105,s*.075,1.047,.034,.033,.034,12,8)
    for z in (.17,h-.19):
        lathe('Brass',.020,0,[(z-.045,.021,.021),(z+.045,.021,.021)],12)
    door_specs[did]=(Matrix.Translation(pivot)@Euler((0,0,yaw)).to_matrix().to_4x4(),opening)
    collider('DOOR_'+did+'_Leaf',w/2,0,h/2,w,.072,h)
    move()
    fit_door_stops(did,pivot,yaw,w,h,opening)
grp('Reception_TrimAndDoor')
for x in (-.718,.718):
    box('Walnut',x,Y,1.30,.126,.22,2.47,.006);box('Veneer',x,Y-.117,1.30,.065,.028,2.45,.004)
    collider('StudyDoorJamb'+str(x),x,Y,1.30,.126,.22,2.47)
box('Walnut',0,Y,2.545,1.56,.23,.14,.008);box('Gold',0,Y-.119,2.545,.54,.015,.075,.006)
# True 3 mm operating reveal at left/right jamb and head. Study leaf opens north,
# staff leaf opens east, away from the patron side of the counter.
make_door('SAUL_STUDY',(.652,Y,.085),pi,1.304,2.387,-pi/2,True)
make_door('SAUL_SECRETARY',(X,-5.117,.085),pi/2,1.214,2.192,-pi/2,False)

def chair(x,y,z,ang,style):
    global name
    move(x,y,z,a=ang)
    m='Leather' if style=='waiting' else ('Oxblood' if style=='boss' else 'Leather')
    # +Y is the chair's rear; face is -Y.
    w=.52 if style=='waiting' else (.70 if style=='boss' else .61); d=.43 if style=='waiting' else .53
    box(m,0,-.013,.435,w,d,.108 if style!='boss' else .14,.046)
    if style=='boss':
        lathe('Iron',0,0,[(.10,.055,.055),(.36,.047,.047),(.39,.118,.118)],14)
        for k in range(5):
            a=k*2*pi/5;xx,yy=.31*cos(a),.31*sin(a);tube('Walnut',[(0,0,.137),(xx*.65,yy*.65,.127),(xx,yy,.080)],[.043,.038,.033],8)
            bulb('Rubber',xx,yy,.052,.044,.036,.049,9,6)
    else:
        for xx in (-w*.39,w*.39):
            for yy in (-d*.35,d*.35):
                tube('Iron' if style=='waiting' else 'Walnut',[(xx*1.10,yy*1.14,.017),(xx,yy,.40)],[.022,.025],8)
                bulb('Rubber',xx*1.10,yy*1.14,.020,.023,.023,.016,8,4)
        for xx in (-w*.40,w*.40):tube('Steel' if style=='waiting' else 'Walnut',[(xx,d*.35,.40),(xx,d*.52,.77)],[.021,.021],9)
    hz=.66 if style=='boss' else (.34 if style=='waiting' else .40)
    box(m,0,d*.47,.49+hz*.5,w*.97,.109,hz,.048)
    if style=='boss':
        for zz in (.68,.86,1.02):
            for xx in (-.20,0,.20):bulb('Woodline',xx,d*.47-.056,zz,.016,.009,.016,9,6)
    for xx in (-w*.52,w*.52):
        tube('Iron' if style=='waiting' else 'Walnut',[(xx,-d*.34,.40),(xx,-d*.26,.60),(xx,-d*.20,.65),(xx,d*.23,.66),(xx,d*.35,.61)],[.016,.016,.018,.019,.017],8)
        box('Rubber' if style=='waiting' else 'Walnut',xx,-.003,.655,.048,d*.58,.034,.011)
    move()
grp('StaffChair')
chair(4.43,-2.61,.083,-pi/2,'waiting')
collider('StaffChair',4.43,-2.61,.50,.53,.61,.83)
grp('Reception_LinkedSeats')
# Wide storefront: front line faces waiting area, rear row faces it, and two paired
# central benches stand back-to-back on either side of the clear x±.80 approach.
def seatrow(tag,xs,y,yaw):
    for x in xs:chair(x,y,.081,yaw,'waiting')
    tube('Steel',[(xs[0]-.21,y,.41),(xs[-1]+.21,y,.41)],.038,10)
    collider('RowSeats'+tag,(xs[0]+xs[-1])/2,y,.48,(xs[-1]-xs[0])+.60,.55,.80)
seatrow('Front',[-3.10,-2.36,-1.62,-.88,-.14,.60,1.34,2.08],-4.89,pi)
seatrow('BackWest',[-4.82,-4.08,-3.34,-2.60,-1.86],.96,0)
seatrow('BackEast',[1.48,2.22],.96,0)
seatrow('CenterLeftA',[-2.70,-1.96,-1.22],-3.10,0)
seatrow('CenterLeftB',[-2.70,-1.96,-1.22],-2.50,pi)
seatrow('CenterRightA',[1.24,1.98],-3.10,0)
seatrow('CenterRightB',[1.24,1.98],-2.50,pi)
grp('Reception_SlatBlinds')
# Match the asymmetrical facade partition exactly: narrow sidelite followed by five
# wider bays, corresponding to independently breakable storefront panes.
bays=[-4.184,-3.584,-1.9152,-.2464,1.4224,3.0912,4.760]
for l,r in zip(bays[:-1],bays[1:]):
    x0=l+.044;x1=r-.044;w=x1-x0;xc=(x0+x1)/2;y=-5.29
    box('Millwork',xc,y,2.85,w,.066,.057,.006)
    for k in range(36):
        z=2.803-k*.054
        move(xc,y,z,rx=math.radians(13))
        box('Cream',0,0,0,w,.055,.006,.0017)
        move()
    box('Millwork',xc,y,.865,w,.061,.041,.004)
    for xx in (x0+.067,x1-.067):
        tube('Woodlight',[(xx,y-.020,.865),(xx,y-.020,2.834)],.0024,5)
        tube('Woodlight',[(xx,y+.019,.865),(xx,y+.019,2.834)],.0024,5)
    tube('Woodlight',[(x1-.06,y-.013,2.82),(x1-.06,y-.013,.82)],.0028,5)
    bulb('Cream',x1-.06,y-.013,.809,.01,.01,.023,9,5)

# Waiting room wall details: stippled pinboard, leaflets and analog clock; water dispenser.
grp('Reception_Notices')
box('Walnut',2.68,Y-.09,1.65,1.40,.07,.85,.025);box('Folder',2.68,Y-.130,1.65,1.31,.026,.76,.009)
for i,(x,z) in enumerate([(2.30,1.77),(2.64,1.70),(3.,1.78),(2.99,1.46)]):
    box('Paper',x,Y-.148,z,.21 if i!=1 else .27,.004,.26 if i!=3 else .15)
    for k in range(4):box('Woodline',x,Y-.151,z+.062-k*.029,.12*(1-.09*(k%3)),.004,.005)
    bulb('BookBurgundy',x,Y-.153,z+.10,.008,.006,.008,7,5)
def clock(x,y,z,r):
    tube('Iron',[(x,y,z),(x,y-.055,z)],r,32);tube('Paper',[(x,y-.054,z),(x,y-.060,z)],r*.91,32)
    for j in range(12):
        a=pi/2-j*pi/6;tube('Iron',[(x+r*.72*cos(a),y-.062,z+r*.72*sin(a)),(x+r*.86*cos(a),y-.062,z+r*.86*sin(a))],.006,5)
    tube('Iron',[(x,y-.067,z),(x-.074,y-.067,z+.034)],.008,6);tube('Iron',[(x,y-.068,z),(x+.047,y-.068,z+.116)],.005,6)
clock(-1.18,Y-.081,2.38,.223)
grp('Reception_WaterAndTable')
move(3.25,.78,.08)
box('Cabinet',0,0,.45,.44,.40,.89,.029);box('Iron',0,-.201,.57,.30,.017,.24,.011);box('Steel',0,-.221,.444,.31,.095,.026,.006)
for xx,mm in [(-.08,'BookBurgundy'),(.08,'BookNavy')]:box(mm,xx,-.232,.68,.054,.041,.045,.009)
lathe('ADA',0,0,[(.90,.095,.095),(.97,.088,.088),(1.015,.15,.15),(1.07,.166,.166),(1.27,.166,.166),(1.34,.148,.148),(1.365,.116,.116)],24)
for zz in [1.09,1.17,1.24]:lathe('Steel',0,0,[(zz,.166,.166),(zz+.008,.169,.169)],24)
move()
collider('LobbyWater',3.25,.78,.52,.44,.40,.89);collider('LobbyCoffeeTable',-5.28,.02,.29,1.00,.56,.47)
box('Veneer',-5.28,.02,.48,1.00,.56,.05,.025)
for dx in (-.41,.41):
    for dy in (-.21,.21):tube('Woodline',[(-5.28+dx,.02+dy,.085),(-5.28+dx,.02+dy,.47)],.024,8)
paperstack(-5.47,.04,.51,.28,.22,.019);paperstack(-5.08,.01,.51,.34,.23,.014)
# Back wall and side returns in shallow faceted octagon, with paneled bases and fluted columns.
grp('Office_FacetedBackdrop')
segments=[((-5.29,6.85),(-3.30,8.92)),((-3.30,8.92),(3.30,8.92)),((3.30,8.92),(5.29,6.85))]
for i,(p,q) in enumerate(segments):
    xx,yy=p;vx,vy=q[0]-xx,q[1]-yy;length=math.hypot(vx,vy);ang=math.atan2(vy,vx);move((xx+q[0])/2,(yy+q[1])/2,0,a=ang)
    box('Parchment',0,0,1.805,length,.075,3.47,.01)
    collider('OfficeBackdrop'+str(i),0,0,1.805,length,.11,3.47)
    box('Millwork',0,-.069,.533,length,.085,.91,.008)
    for k,zz,ww in [(0,.142,.13),(1,.215,.039),(2,1.005,.074),(3,1.076,.042),(4,3.47,.074)]:
        box('Cream',0,-.10,zz,length,.115,ww,.008)
    count=max(3,round(length/.83));ww=length/count
    for j in range(count):
        x=-length*.5+(j+.5)*ww
        box('Cream',x,-.118,.593,ww-.096,.029,.617,.022)
        box('Millwork',x,-.138,.593,ww-.146,.018,.557,.018)
    move()
def column(x,y):
    # Classical architectural prop: fluted taper with bases, rings, carved volute scrolls.
    move(x,y,0)
    box('Cream',0,0,.165,.61,.60,.18,.013)
    prof=[(.25,.275,.275),(.28,.296,.296),(.32,.294,.294),(.35,.25,.25),(.39,.254,.254),(.432,.225,.225)]
    lathe('Cream',0,0,prof,36)
    vs=[];N=72
    for z,rad in [(.40,.219),(.495,.210),(.62,.21),(1.67,.208),(2.68,.190),(3.02,.177),(3.105,.189)]:
        for k in range(N):
            t=2*pi*k/N;r=rad+.012*(.5+.5*cos(t*18));vs.append((r*cos(t),r*sin(t),z))
    geo('Cream',vs,[(i*N+k,i*N+(k+1)%N,(i+1)*N+(k+1)%N,(i+1)*N+k) for i in range(6) for k in range(N)],True)
    lathe('Cream',0,0,[(3.059,.193,.193),(3.088,.218,.218),(3.112,.215,.215),(3.147,.247,.247),(3.203,.258,.258),(3.250,.228,.228)],36)
    for s in (-1,1):
        tube('Millwork',[(s*.226,.11,3.246),(s*.226,-.168,3.246)],.087,18)
        pts=[]
        for j in range(32):
            a=j*.30;r=.072*(1-j/37);pts.append((s*.226+r*cos(a),-.173,3.243+r*sin(a)))
        tube('Cream',pts,.012,7)
    box('Cream',0,0,3.357,.59,.56,.142,.014);collider('Column_%s_%s'%(x,y),0,0,1.76,.58,.58,3.34);move()
for x,y in [(-5.22,6.83),(-3.30,8.78),(-1.10,8.77),(1.10,8.77),(3.30,8.78),(5.22,6.83)]:column(x,y)
grp('Office_PortholeLightBoxes')
def porthole(x,y,ang):
    move(x,y,0,a=ang);z=3.04
    tube('Millwork',[(0,.08,z),(0,-.15,z)],.397,40)
    tube('Glow',[(0,-.15,z),(0,-.156,z)],.324,40)
    ring('Cream',(0,-.152,z),(0,1,0),.350,.031,46)
    ring('Gold',(0,-.160,z),(0,1,0),.326,.009,46);move()
for x in (-2.21,0,2.21):porthole(x,8.85,0)
porthole(-4.295,7.855,math.atan2(2.07,1.99));porthole(4.295,7.855,math.atan2(-2.07,1.99))

grp('Office_ExecutiveDesk')
# Broad paneled knee-hole desk with proud mouldings, brass drawer pulls and leather blotter.
dx=0;dy=5.81
box('Walnut',dx,dy,.855,2.60,1.10,.095,.023)
box('Veneer',dx,dy,.91,2.67,1.125,.048,.018)
box('Walnut',dx,dy,.941,2.61,1.08,.016,.006)
box('Moss',dx-.02,dy-.028,.953,1.05,.48,.012,.008)
for s in (-1,1):
    x=dx+s*.91
    box('Walnut',x,dy,.48,.67,.91,.705,.014)
    box('Woodline',x,dy,.132,.72,.95,.092,.008)
    for yy in (dy-.461,dy+.461):
        face=-1 if yy<dy else 1
        box('Veneer',x,yy,.48,.53,.024,.57,.022)
        box('Walnut',x,yy+face*.018,.48,.457,.012,.50,.017)
    for j in range(3):
        z=.282+j*.214;box('Veneer',x,dy+.476,z,.535,.025,.184,.01);tube('Brass',[(x-.082,dy+.49,z+.025),(x-.073,dy+.518,z+.025),(x+.073,dy+.518,z+.025),(x+.082,dy+.49,z+.025)],.010,6)
    for x2 in (x-.297,x+.297): box('Woodlight',x2,dy-.457,.466,.033,.039,.591,.006)
box('Walnut',0,dy-.35,.51,1.25,.126,.61,.013)
box('Veneer',0,dy-.425,.512,1.06,.029,.459,.019)
collider('StudyDesk',dx,dy,.506,2.62,1.10,.88)
grp('Office_DeskObjects')
phone(.82,dy+.15,.956)
for j in range(5):paperstack(-.92+(.012 if j%2 else 0),dy-.07+j*.003,.952+.04*j,.35,.245,.023)
paperstack(.32,dy-.20,.955,.27,.198,.006)
for j in range(4):box('Cabinet',.32,dy-.255+j*.024,.974,.17-j*.013,.002,.001)
# Name plaque angled wooden base, brass face, readable original lettering. 
box('Walnut',.48,dy-.42,.975,.48,.128,.045,.009)
box('Brass',.48,dy-.445,1.040,.432,.022,.097,.004)
label('SAUL GOODMAN',(.48,dy-.459,1.04),.048,'Woodline',.40)
def banker_lamp(x,y,z):
    lathe('Brass',x,y,[(z,.12,.096),(z+.018,.136,.111),(z+.038,.116,.094),(z+.051,.083,.074),(z+.077,.056,.052),(z+.089,.035,.035)],24)
    tube('Brass',[(x,y,z+.08),(x,y,z+.28),(x,y-.025,z+.304)],.020,12)
    for s in (-1,1):tube('Brass',[(x,y,z+.23),(x+s*.131,y,z+.242),(x+s*.16,y-.01,z+.287),(x+s*.16,y-.015,z+.356)],.011,9)
    # trough shade in streaked amber glass, luminous underside.
    vs=[];n=20
    for xx in (-.174,.174):
        for j in range(n):
            t=-.20+3.53*j/(n-1);vs.append((x+xx,y-.020+.090*cos(t),z+.342+.085*sin(t)))
    geo('Lamp',vs,[(j,j+1,n+j+1,n+j) for j in range(n-1)]+[tuple(range(n-1,-1,-1)),tuple(n+j for j in range(n))],True)
    tube('Brass',[(x-.181,y+.065,z+.331),(x+.181,y+.065,z+.331)],.005,7)
    tube('Brass',[(x+.130,y+.022,z+.31),(x+.132,y+.025,z+.192)],.0028,5);bulb('Brass',x+.132,y+.025,z+.186,.008,.008,.012,8,5)
banker_lamp(-.72,dy+.242,.956)
# Upright hardback spines in a brass bookend on right.
for j,(hh,mm) in enumerate([(.246,'BookNavy'),(.291,'BookBurgundy'),(.263,'Walnut'),(.288,'BookNavy')]):
    x=1.02+j*.045;z=.957+hh*.5;box(mm,x,dy+.14,z,.040,.164,hh,.003)
    for zz in (.986,.957+hh-.038):box('Gold',x,dy+.056,zz,.033,.003,.008)
for k in range(3):
    x=.25+k*.027;tube('Walnut',[(x,dy+.20,.96),(x+.015,dy+.19,1.127)],.004,6)
lathe('Brass',.282,dy+.20,[(.954,.05,.05),(1.035,.04,.04),(1.044,.045,.045)],14)
grp('Office_Seating')
chair(0,7.13,.08,0,'boss');chair(-.90,4.36,.08,pi-.15,'guest');chair(.83,4.36,.08,pi+.16,'guest')
for s,x,y in [('Chief',0,7.13),('West',-.90,4.36),('East',.83,4.36)]:collider('StudyChair'+s,x,y,.50,.66,.55,.84)
# Dark leather conversation settee and occasional table, not a row of cubes.
grp('Office_SetteeAndLamp')
# Viewed in REVERSE from central circular window: sofa appears to camera left (+X)
# along the low front wall; reception door remains at visual centre.
move(3.76,2.28,.08,a=pi)
box('Walnut',0,0,.246,2.12,.80,.167,.037)
for x in (-.85,.85):
    for y in (-.31,.31):lathe('Walnut',x,y,[(0,.047,.047),(.178,.067,.067)],10)
for j in range(3):
    box('Leather',-.62+.62*j,-.015,.411,.61,.67,.185,.071);box('Leather',-.62+.62*j,.256,.691,.615,.205,.44,.066)
for s in (-1,1):
    box('Leather',s*.963,-.01,.555,.192,.775,.318,.078)
    tube('Oxblood',[(s*.965,-.337,.617),(s*.965,-.29,.708),(s*.965,.29,.716)],[.071,.083,.083],12)
move();collider('StudySettee',3.76,2.28,.53,2.12,.87,.88)
lathe('Walnut',2.24,2.26,[(.079,.23,.23),(.123,.22,.22),(.16,.11,.11),(.56,.051,.051),(.62,.10,.10),(.638,.38,.38),(.681,.382,.382)],22)
lathe('Brass',2.24,2.26,[(.682,.125,.125),(.715,.119,.119),(.747,.066,.066),(.783,.050,.050),(.916,.028,.028),(1.083,.022,.022)],18)
lathe('Cream',2.24,2.26,[(1.045,.22,.22),(1.064,.228,.228),(1.387,.131,.131),(1.399,.121,.121)],24)
collider('StudySideTable',2.24,2.26,.38,.76,.76,.60)
# Separate low conversation coffee table, easily navigated around.
grp('Study_CoffeeTable')
box('Walnut',3.76,3.40,.41,1.20,.62,.063,.024)
for dx in (-.47,.47):
    for dy in (-.22,.22):box('Walnut',3.76+dx,3.40+dy,.25,.058,.058,.29,.01)
paperstack(3.85,3.40,.45,.27,.20,.016)
collider('StudyCoffeeTable',3.76,3.40,.25,1.20,.62,.38)
# Visitor meeting table opposite the couch, off the through-route.
grp('Study_MeetingTable')
lathe('Walnut',-3.29,3.22,[(.081,.30,.30),(.115,.30,.30),(.15,.16,.16),(.60,.065,.065),(.685,.17,.17),(.718,.53,.53),(.758,.53,.53),(.78,.515,.515)],36)
paperstack(-3.25,3.20,.782,.27,.19,.021)
lathe('Brass',-3.48,3.35,[(.783,.085,.085),(.803,.082,.082),(.95,.018,.018),(1.05,.026,.026)],18)
lathe('Lamp',-3.48,3.35,[(1.001,.13,.13),(1.017,.14,.14),(1.16,.078,.078)],24)
chair(-3.28,2.42,.081,pi,'guest');chair(-3.28,4.04,.081,0,'guest')
collider('StudyMeetingTable',-3.29,3.22,.42,1.06,1.06,.68)
collider('StudyMeetingChairNorth',-3.28,4.04,.50,.65,.56,.84)
collider('StudyMeetingChairSouth',-3.28,2.42,.50,.65,.56,.84)
# Framed certificates, plausible original typographic props, no copyrighted image textures.
grp('Office_ReverseWallFrames')
for i,(x,z,w,h) in enumerate([(-4.32,2.56,.45,.62),(-3.64,2.29,.63,.40),(-2.87,2.77,.66,.42),(-1.92,2.37,.48,.56),
                               (2.90,2.58,.65,.42),(3.80,2.32,.42,.55),(4.55,2.63,.66,.44)]):
    box('Walnut',x,Y+.115,z,w,.065,h,.015);box('Gold',x,Y+.151,z,w-.058,.022,h-.058,.008)
    box('Paper',x,Y+.165,z,w-.11,.008,h-.11)
    for j in range(4):box('Woodline',x,Y+.170,z+.10-j*.05,(w-.15)*(.78 if j%2 else .90),.004,.008)
# case shelf in study with grouped varied spines and blind-stamped foil banding,
# compact sideboard on opposite wall keeps aisle open.

grp('Office_LawLibrary')
move(-5.37,4.42,.09,a=pi/2)
box('Walnut',0,.010,.948,2.64,.35,1.89,.015)
for sx in (-1.285,1.285):box('Veneer',sx,-.175,.951,.074,.085,1.90,.006)
for z in (.12,.63,1.14,1.69,1.89):box('Veneer',0,-.093,z,2.65,.44,.055,.010)
r=random.Random(582)
for row,zz in enumerate((.154,.664,1.174)):
    x=-1.2
    for j in range(28):
        w=r.uniform(.054,.109);h=r.uniform(.218,.395);d=r.uniform(.15,.199);mac=['BookBurgundy','BookNavy','Walnut','Leather'][(j//4+row)%4]
        box(mac,x+w/2,-.188,zz+h/2,w-.004,d,h,.004)
        for z1 in (zz+.033,zz+h-.037):box('Gold',x+w/2,-.188-d/2-.002,z1,w*.78,.004,.006)
        x+=w
        if x>1.17:break
move();collider('CabinetBooks',-5.37,4.42,1.0,.48,2.68,1.90)
# Both free-standing flags are inside the private study, with a clear 1m+ air gap to each
# sloping octagonal wall. Sewn silk panels have a real back face, stitched edges and folds.
# Deliberately drape toward the room's centre, not into the wall or toward the front of the desk.
grp('Office_Flags')
flag_clearances=[]
for idx,(x,y,side) in enumerate([(-4.14,6.54,1),(4.14,6.54,-1)]):
    grp('Office_Flags')
    # Heavy circular brass plinth, turned moulding, tube, separate finial and clip loops.
    lathe('Brass',x,y,[(.084,.178,.178),(.098,.190,.190),(.126,.190,.190),(.149,.154,.154),(.166,.106,.106),(.198,.060,.060),(.229,.039,.039),(2.64,.019,.019)],24)
    lathe('Gold',x,y,[(2.595,.028,.028),(2.635,.028,.028),(2.654,.038,.038)],20)
    bulb('Gold',x,y,2.702,.041,.041,.054,14,9)
    for z in (2.53,1.25):
        ring('Gold',(x,y,z),(0,0,1),.027,.007,18)
        tube('Brass',[(x+side*.017,y-.021,z),(x+side*.041,y-.045,z),(x+side*.052,y-.045,z-.018)],.009,8)
    W,H=30,39
    def flagpoint(t,v,face=0):
        # Fold arcs start near the pole and become looser at the free edge;
        # gravity sags the fly edge; no airborne wind-driven flat sheet.
        w=.62+.095*sin(pi*(v+.07))
        dx=.048+w*t+.012*sin(9*t+2*v)*t
        wave=(.041*sin(2*pi*3.1*t+2.6*v)+.032*sin(2*pi*1.35*t-.97*v))*(.36+.64*t)
        yy=y-.050+wave*t+.018*t*sin(3.5*v)
        zz=2.53-1.28*v-(.31+.095*v)*t+.026*t*sin(10*t+2.1*v)
        return (x+side*dx,yy+face*.0030,zz)
    def face_mat(t,v):
        if idx:return 'Ochre'
        return 'BookNavy' if v<7/13 and t<.40 else ('ClothRed' if int(v*13)%2==0 else 'ClothIvory')
    # Thickness ~6 mm; shared welded seams prevent flipped/missing one-sided fragments in HDRP.
    for j in range(H):
        for k in range(W):
            t,u=k/W,(k+1)/W;v,a=j/H,(j+1)/H
            mm=face_mat((t+u)*.5,(v+a)*.5)
            for face in (-1,1):
                corners=[flagpoint(t,v,face),flagpoint(u,v,face),flagpoint(u,a,face),flagpoint(t,a,face)]
                geo(mm,corners,[(0,1,2,3) if side*face==-1 else (3,2,1,0)],True)
                for px,py,pz in corners:
                    wy=8.92-(max(3.30,abs(px))-3.30)*2.07/1.99
                    flag_clearances.append((wy-py)*1.99/math.hypot(1.99,2.07))
    for j in range(H):
        v,a=j/H,(j+1)/H
        for t in (0.,1.):
            mm=face_mat(t,(v+a)*.5)
            geo(mm,[flagpoint(t,v,-1),flagpoint(t,a,-1),flagpoint(t,a,1),flagpoint(t,v,1)],[(0,1,2,3)],True)
    for k in range(W):
        t,u=k/W,(k+1)/W
        for v in (0.,1.):
            mm=face_mat((t+u)*.5,v-.00001 if v==1 else v)
            geo(mm,[flagpoint(t,v,-1),flagpoint(u,v,-1),flagpoint(u,v,1),flagpoint(t,v,1)],[(0,1,2,3)],True)
    # Face-correct closed appliques on BOTH sides of the cloth. Unity HDRP culls back faces:
    # each little sewn patch has an inner/outer cap and rim with a consistent outside normal.
    # A minimum 9.3 mm centre-plane offset keeps the cap above the tessellated fold.
    grp('Office_FlagNM_Insignia' if idx else 'Office_FlagUS_Insignia')
    def patch(mm,uvs,tri=False):
        ct0=sum(t for t,v in uvs)/len(uvs);cv0=sum(v for t,v in uvs)/len(uvs)
        # A tiny inset between adjacent elements avoids welding coplanar internal walls.
        uvs=[(ct0+(t-ct0)*.997,cv0+(v-cv0)*.997) for t,v in uvs]
        n=len(uvs);area=sum(uvs[i][0]*uvs[(i+1)%n][1]-uvs[(i+1)%n][0]*uvs[i][1] for i in range(n))
        for face in (-1,1):
            # Two independent watertight, 4.5 mm-thick micro-appliques, not hidden single sheets.
            ps=[flagpoint(t,v,face*4.60) for t,v in uvs]+[flagpoint(t,v,face*3.10) for t,v in uvs]
            forward=area*side*face>0
            loop=list(range(n)) if forward else list(range(n-1,-1,-1))
            ps.append(flagpoint(ct0,cv0,face*4.60));ps.append(flagpoint(ct0,cv0,face*3.10))
            fs=[]
            for j in range(n):
                a,b=loop[j],loop[(j+1)%n]
                fs += [(2*n,a,b),(2*n+1,b+n,a+n),(a+n,b+n,b,a)]
            geo(mm,ps,fs,False)

    if idx:
        # New Mexico state flag: Zia sun, four groups of four rays.
        ct,cv=.56,.47;rad_t,rad_v=.066,.035
        for k in range(32):
            a,b=2*pi*k/32,2*pi*(k+1)/32
            patch('ClothRed',[(ct+(rad_t+.011)*cos(a),cv+(rad_v+.006)*sin(a)),(ct+(rad_t+.011)*cos(b),cv+(rad_v+.006)*sin(b)),(ct+rad_t*cos(b),cv+rad_v*sin(b)),(ct+rad_t*cos(a),cv+rad_v*sin(a))])
        for i in range(4):
            q=(i-1.5)*.021
            for sg in (-1,1):
                t0=ct+sg*.080;t1=ct+sg*(.182+.028*(1-abs(q)/.032))
                for x0,x1 in zip([t0+(t1-t0)*j/6 for j in range(6)],[t0+(t1-t0)*(j+1)/6 for j in range(6)]):
                    v=cv+q*.50;patch('ClothRed',[(x0,v-.004),(x1,v-.004),(x1,v+.004),(x0,v+.004)])
                t=ct+q;v0=cv+sg*.043;v1=cv+sg*(.102+.014*(1-abs(q)/.032))
                for y0,y1 in zip([v0+(v1-v0)*j/4 for j in range(4)],[v0+(v1-v0)*(j+1)/4 for j in range(4)]):
                    patch('ClothRed',[(t-.007,y0),(t+.007,y0),(t+.007,y1),(t-.007,y1)])
    else:
        # 50 cream embroidered stars; material and stripe boundaries align with folded cloth.
        for row in range(9):
            count=6 if row%2==0 else 5
            v=.031+row*.057
            for k in range(count):
                t=.035+(k+(0 if count==6 else .5))*.064
                outline=[]
                for l in range(10):
                    a=-pi/2+l*pi/5;r=1 if l%2==0 else .44
                    outline.append((t+r*.016*cos(a),v+r*.010*sin(a)))
                patch('ClothIvory',outline)
print('SGP flags minimum orthogonal distance from canted wallpaper',round(min(flag_clearances),3),'m')
assert min(flag_clearances)>.70, 'Flag fabric intersects canted wall'

# New acoustic suspended ceilings, warm local details only. Finish plane over study
# nearly meets the raised columns/circular windows as in the supplied reverse image.
grp('Interior_Ceiling')
for x0,x1,y0,y1,z in [(-5.87,5.87,-5.40,1.55,3.65),(-5.87,5.87,1.55,9.21,3.56)]:
    box('OfficePlaster',(x0+x1)/2,(y0+y1)/2,z+.02,x1-x0,y1-y0,.04)
    for k in range(20):
        x=x0+k*.62
        if x<x1:box('Millwork',x,(y0+y1)/2,z-.004,.015,y1-y0,.010)
    for k in range(14):
        y=y0+k*.62
        if y<y1:box('Millwork',(x0+x1)/2,y,z-.004,x1-x0,.015,.010)
# Recessed lobby practicals against the finished ceiling, no hovering fixtures.
grp('Interior_LightTrims')
for x,y in [(-2.70,-2.14),(2.10,-2.14),(-2.65,.72),(4.76,-1.85)]:
    box('Cabinet',x,y,3.6225,1.16,.43,.055,.014)
    box('Glow',x,y,3.588,1.05,.35,.018,.006)
    for j in range(7):box('Millwork',x-.435+j*.145,y,3.575,.012,.35,.010)
# Three subtle suspended studio track lamps at the reverse wall view.
for x in (-2.25,0,2.25):
    y=4.95
    box('Iron',x,y,3.545,.18,.18,.038,.006)
    tube('Steel',[(x,y,3.525),(x,y,3.425)],.025,10)
    tube('Iron',[(x,y-.025,3.40),(x,y+.063,3.32),(x,y+.14,3.27)],[.088,.106,.111],22)
    tube('Glow',[(x,y+.135,3.273),(x,y+.150,3.265)],.088,24)

# Material islands packed per authored group, with meaningful 0.5x metre UVs by dominant face axis.
def instantiate():
    for (co,nam),(verts,faces,ms,sm) in agg.items():
        mesh=bpy.data.meshes.new(nam);mesh.from_pydata(verts,[],faces);mesh.update();names=list(dict.fromkeys(ms))
        for m in names:mesh.materials.append(mats[m])
        idx={m:i for i,m in enumerate(names)}
        for p,m,smooth in zip(mesh.polygons,ms,sm):p.material_index=idx[m];p.use_smooth=smooth
        # Weld per input mesh without merging separated material island surfaces.
        bm=bmesh.new();bm.from_mesh(mesh)
        try:
            bmesh.ops.remove_doubles(bm,verts=bm.verts[:],dist=.000004)
            bmesh.ops.recalc_face_normals(bm,faces=bm.faces[:])
            bm.to_mesh(mesh)
        finally:bm.free()
        mesh.update();uv=mesh.uv_layers.new(name='Surface_metres_div2')
        for face in mesh.polygons:
            dominant=max(range(3),key=lambda j:abs(face.normal[j]));a,b=((1,2),(0,2),(0,1))[dominant]
            for li in face.loop_indices:
                p=mesh.vertices[mesh.loops[li].vertex_index].co;uv.data[li].uv=(p[a]*.5,p[b]*.5)
        ob=bpy.data.objects.new(nam,mesh);cols[co].objects.link(ob)
        if nam.startswith('COL_'):ob.hide_render=True;ob.display_type='WIRE'
        else:ob['description']='Authored in metres, Blender +Z up / front -Y; editable material islands.'
    # Move the door geometry and collider to local pivot coordinates after mesh creation.
    # The empty markers survive FBX import and make closed/open poses explicit.
    for did,(mat,open_yaw) in door_specs.items():
        leaf=bpy.data.objects['DOOR_'+did];co=bpy.data.objects['COL_DOOR_'+did+'_Leaf']
        inv=mat.inverted()
        for v in leaf.data.vertices:v.co=inv@v.co
        leaf.matrix_world=mat
        for v in co.data.vertices:v.co=inv@v.co
        co.parent=leaf;co.matrix_parent_inverse=Matrix.Identity(4);co.matrix_basis=Matrix.Identity(4)
        for key in ('HINGE_','SWING_'):
            ob=bpy.data.objects.new(key+did,None);cols['Interior'].objects.link(ob)
            ob.parent=leaf;ob.matrix_parent_inverse=Matrix.Identity(4)
            ob.rotation_euler=(0,0,0 if key=='HINGE_' else open_yaw)
            ob.empty_display_type='ARROWS';ob.empty_display_size=.14
    bpy.context.view_layer.update()
    for did,(mat,open_yaw) in door_specs.items():
        ob=bpy.data.objects['DOOR_'+did];swing=bpy.data.objects['SWING_'+did]
        print('DOOR_CONTRACT',did,'pivot',tuple(round(v,3) for v in ob.matrix_world.translation),'local yaw',round(swing.rotation_euler.z,4))

instantiate()
def camera(n,loc,target,lens):
    dat=bpy.data.cameras.new(n);dat.lens=lens;o=bpy.data.objects.new(n,dat);cols['Review'].objects.link(o);o.location=loc;o.rotation_euler=(Vector(target)-o.location).to_track_quat('-Z','Y').to_euler();return o
def light(n,pos,watts,col,size,aim):
    d=bpy.data.lights.new(n,'AREA');d.energy=watts;d.shape='DISK';d.size=size;d.color=col
    o=bpy.data.objects.new(n,d);cols['Review'].objects.link(o);o.location=pos;o.rotation_euler=(Vector(aim)-o.location).to_track_quat('-Z','Y').to_euler();return o
cams=[camera('Sculpt review: sewn Liberty',(-10,-13.45,8.71),(-4.39,-4.14,7.75),48),camera('Half-octagonal study',(-2.36,2.01,1.87),(0.14,7.18,1.58),27),camera('Waiting room from storefront',(.78,-5.27,1.64),(-1.06,1.20,1.45),23),camera('Forecourt markings',(16,-27,9),(0,-5,1.4),35)]
light('Softbox warm key',(-4.5,-8,13),1950,(1,.91,.78),6,(0,3,1));light('Softbox sky',(6,-1,11),1450,(.78,.86,1),7,(0,4,.9));light('Study fill',(-2.1,3.1,3.40),155,(1,.87,.70),3,(0,7,.8));light('Study rim',(2.4,7.5,3.4),125,(1,.92,.78),2.2,(0,5,.9))
sc.world=bpy.data.worlds.new('New Mexico sky review');sc.world.use_nodes=True;sc.world.node_tree.nodes.get('Background').inputs[0].default_value=(.51,.59,.70,1);sc.world.node_tree.nodes.get('Background').inputs[1].default_value=.63
sc.camera=cams[1];sc.render.engine='CYCLES';sc.cycles.samples=6;sc.cycles.use_denoising=True
sc.render.resolution_x=720;sc.render.resolution_y=480;sc.render.resolution_percentage=100
sc.world.color=(.52,.59,.7);sc.view_settings.view_transform='AgX';sc.view_settings.look='AgX - Medium High Contrast'
bpy.ops.object.select_all(action='DESELECT')
for kind in (['Interior'] if os.getenv('SG_INTERIOR_ONLY')=='1' else (['Environment'] if os.getenv('SG_ENV_ONLY')=='1' else ['Environment','Interior'])):
    for o in list(cols[kind].objects)+list(cols['Collision_'+kind].objects):o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=str(art/(kind+'.fbx')),use_selection=True,object_types={'MESH','EMPTY'},use_mesh_modifiers=True,
        global_scale=1,apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',axis_forward='-Z',axis_up='Y',use_space_transform=True,bake_space_transform=False,add_leaf_bones=False,mesh_smooth_type='FACE',bake_anim=False,path_mode='AUTO',use_custom_props=False)
    bpy.ops.object.select_all(action='DESELECT')
# No external file references or version backups. Source ready for manual edit/re-export.
bpy.ops.wm.save_as_mainfile(filepath=str(src/'OfficeProps.blend'),compress=True)
for co in cols:
    if co=='Review':continue
    print(co,'objects',len(cols[co].objects),'triangles',sum(sum(len(p.vertices)-2 for p in o.data.polygons) for o in cols[co].objects if o.type=='MESH'))
if os.getenv('SG_PREVIEW')=='1':
    dest=Path(os.environ['SG_PREVIEW_DIR']);dest.mkdir(exist_ok=True,parents=True)
    for i,cam in enumerate(cams):
        sc.camera=cam;sc.render.filepath=str(dest/(['liberty','study','waiting','forecourt'][i]+'.png'));bpy.ops.render.render(write_still=True)
if os.getenv('SG_INTERIOR_PREVIEW')=='1':
    dest=Path(os.environ['SG_PREVIEW_DIR']);dest.mkdir(exist_ok=True,parents=True)
    views=[('reception-reference',camera('Reception from high west rear',(-5.10,.97,2.92),(0.80,-3.10,1.15),19.7)),
           ('study-reference-reverse',camera('From central porthole',(0,8.48,3.02),(0,1.55,1.60),22.0))]
    sc.render.resolution_x=960;sc.render.resolution_y=540
    for fn,cam in ([] if os.getenv('SG_SECRETARY_PREVIEW_ONLY')=='1' else views):
        sc.camera=cam;sc.render.filepath=str(dest/(fn+'.png'));bpy.ops.render.render(write_still=True)
    for did in door_specs:
        ob=bpy.data.objects['DOOR_'+did];ob.rotation_euler.z+=door_specs[did][1]
    sc.camera=camera('Inside cashier from doorway',(4.61,-4.40,1.62),(4.48,-1.4,1.03),22)
    sc.render.filepath=str(dest/'secretary-reference-clear-aisle.png');bpy.ops.render.render(write_still=True)
print('SAUL_PROPS_FINISHED')

