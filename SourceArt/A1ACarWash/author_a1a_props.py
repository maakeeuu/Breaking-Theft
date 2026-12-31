"""A1A Car Wash, S4 Breaking Bad reference era. Original Blender assets, metre scale.
Source geometry authored from reference proportions, all surfaces and graphics original.
Blender X longitudinal west/east, Y+ north, +Z up. Unity local X,Z,Y respectively.
"""
import bpy,bmesh,math,random,os,sys
from math import sin,cos,pi,sqrt
from mathutils import Vector,Matrix,Euler
from pathlib import Path
src=Path(__file__).resolve().parent
repo=src.parents[1]
art=repo/'Albuquerque/Assets/Art/A1ACarWash'
art.mkdir(exist_ok=True,parents=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene
sc.unit_settings.system='METRIC';sc.unit_settings.scale_length=1
bpy.context.preferences.filepaths.save_version=0
random.seed(29485)
# sRGB swatches; HDRP companion catalog provides authored PBR surface detail.
palette={'Asphalt':('55545a',.91,0),'Patch':('49484d',.94,0),'Tar':('3a3938',.72,0),'Concrete':('aca99d',.88,0),'Curb':('b5ada0',.87,0),'CurbYellow':('b99a45',.78,0),'Stripe':('e0d9c8',.85,0),'ADA':('4b7088',.83,0),'Iron':('393b3e',.57,.35),'Steel':('a5a9ac',.36,.63),'Cabinet':('a4a59e',.64,.15),'Rubber':('252728',.86,0),'Dust':('aa9070',.94,0),'Bush':('707052',.89,0),'Sage':('8a8864',.90,0),'CanopyBlue':('28647b',.58,.22),'WetConcrete':('777d7c',.48,0),'WetPatch':('475457',.27,0),'EquipmentBlue':('284d96',.48,.13),'EquipmentGreen':('52736f',.55,.18),'BrushBlue':('345e80',.86,0),'BrushRed':('943e43',.84,0),'BrushIvory':('d9d4c3',.84,0),'HoseBlack':('2d3034',.7,0),'IvoryPlaster':('c3c0ac',.83,0),'WoodPanel':('59483c',.57,0),'CeramicCream':('c4b498',.61,0),'CeramicTan':('897c69',.55,0),'LeatherBlack':('40393a',.7,0),'Paper':('dedbd2',.88,0),'Glass':('c0d0cb',.21,.04),'Glow':('ebf1dd',.35,0),'SodaRed':('b73e37',.52,0),'BottleAmber':('c5a45c',.55,0),'BottleGreen':('5d866b',.55,0),'BottleBlue':('578ca3',.53,0),'Mud':('80705b',.88,0),'Brass':('aa8f50',.39,.53),'ShelterCanvas':('8e8970',.91,0),'DryStraw':('b3a075',.92,0),'VergeGravel':('93816c',.94,0)}
palette.update({'LobbyTile':('89776b',.64,0),'LobbySlate':('494543',.70,0),'BlueCounter':('3856ad',.48,.05),'MerchPrint':('ece4d0',.63,0)})
palette.update({'EnergyDisplayPrint':('e6ad58',.58,0),'GreetingPrint':('e4d8c3',.64,0)})
mats={}
def lin(x): return x/12.92 if x<=.04045 else ((x+.055)/1.055)**2.4
for tag,(he,rough,metal) in palette.items():
    c=[lin(int(he[i:i+2],16)/255) for i in (0,2,4)]+[1]
    m=bpy.data.materials.new('A1P_'+tag);m.diffuse_color=c;m.use_nodes=True
    p=m.node_tree.nodes.get('Principled BSDF');p.inputs['Base Color'].default_value=c;p.inputs['Roughness'].default_value=rough;p.inputs['Metallic'].default_value=metal
    if tag in ('Glow',):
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


# SITE: 76 x 38m, west and south edge align with existing road shoulders. No drive-lane lip.
L=24.5;XLOT=38;YLOT=19;ENTRY=-21.65;LANE=3.30;PITCH=49/12;FLOOR=-.04
lights=[]
def lightmark(name,x,y,z):lights.append((stage,'LIGHT_A1A_'+name,(x,y,z)))
def arrow(x,y,a):
    move(x,y,FLOOR+.006,a=a)
    surface('Stripe',[(-.13,-.78),(.13,-.78),(.13,.25),(.44,.25),(0,.93),(-.44,.25),(-.13,.25)],0)
    move()
def pavement_patch(x,y,rx,ry,z,mat,seed):
    r=random.Random(seed);pts=[]
    for j in range(24):
        a=j*2*pi/24;k=r.uniform(.76,1.14);pts.append((x+rx*k*cos(a),y+ry*k*sin(a)))
    surface(mat,pts,z)
grp('Surf_A1A_Pavement')
# Four exact bordering rectangles. Shell owns X[-24.5,24.5],Y[-6.14,6.14].
# Both lot top and tunnel top -0.040, but their interiors NEVER overlap.
for tag,x0,x1,y0,y1 in [('West',-38,-24.5,-19,19),('East',24.5,38,-19,19),
                         ('South',-24.5,24.5,-19,-6.14),('North',-24.5,24.5,6.14,19)]:
    xx=(x0+x1)/2;yy=(y0+y1)/2;w=x1-x0;d=y1-y0
    # S4E07 and Feb 2013 period views show concrete beneath detailing covers.
    # Split the VISIBLE surface, keep the EXACT existing bearing slab/collision.
    # No concrete-on-asphalt coplanar overlay. Sawcut joints are recessed 4mm.
    apron={'West':(-32.30,-24.5,-6.67,6.67),'East':(25.,31.,-14.04,-7.40),
           'North':(-21.0,18.5,7.60,13.50)}.get(tag)
    if apron:
        ax,bx,ay,by=apron
        nx=max(1,math.ceil((bx-ax)/3.2));ny=max(1,math.ceil((by-ay)/3.2))
        xs=sorted(set([x0,x1]+[ax+(bx-ax)*i/nx for i in range(nx+1)]))
        ys=sorted(set([y0,y1]+[ay+(by-ay)*j/ny for j in range(ny+1)]))
        for a,b in zip(xs[:-1],xs[1:]):
            for c,d in zip(ys[:-1],ys[1:]):
                concrete=ax-.001<=a and b<=bx+.001 and ay-.001<=c and d<=by+.001
                if concrete:
                    # Gray sealant in 12mm joints; no doubled top planes.
                    box('Tar',(a+b)/2,(c+d)/2,-.101,b-a,d-c,.114)
                    box('Concrete',(a+b)/2,(c+d)/2,-.042,b-a-.012,d-c-.012,.004)
                else:box('Asphalt',(a+b)/2,(c+d)/2,-.093,b-a,d-c,.106)
    else:box('Asphalt',xx,yy,-.093,w,d,.106)
    collider('A1A_LotSlab_'+tag,xx,yy,-.093,x1-x0,y1-y0,.106)
# Asphalt wear is primarily baked PBR. A few dark repaired seams outside marked stalls
# are actual thin strips, not stacked coplanar patches.
grp('Detail_AsphaltWear')
for points in [[(-34,-6.5),(-33.7,-6.0),(-32.8,-5.7),(-32.65,-5.1)],
               [(28.8,9.3),(29.1,9.8),(29.36,10.5)],
               [(14.3,15.1),(14.6,15.7),(15.3,15.98)],
               [(-16.1,15.1),(-15.9,15.55),(-15.5,15.87)]]:
    for a,b in zip(points[:-1],points[1:]):swingbox('Tar',a,b,.019,.004,-.036)
# Segmented curbs with genuine driveway breaks. Slab top still matches the roads.
def curbline(tag,a,b):
    x,y=a;vx=b[0]-x;vy=b[1]-y;ell=math.hypot(vx,vy);n=max(1,math.ceil(ell/1.82));dx,dy=vx/n,vy/n
    grp('Lot_Curbs')
    for j in range(n):
        xx=x+(j+.5)*dx;yy=y+(j+.5)*dy
        # Paint only lane/driveway ends; S4E03 curb shows alternating worn concrete/yellow.
        color='CurbYellow' if tag in ('S0','S2','W0','W1','W2') or (tag=='S1' and (j<3 or j>=n-3)) or (tag=='N0' and j%8 in (2,3)) else 'Curb'
        move(xx,yy,0,a=math.atan2(vy,vx));box(color,0,0,.026,ell/n-.012,.205,.132,.023);move()
    # Long oriented collider with same actual dimensions, one per run not a collider per paving block.
    move(x+vx/2,y+vy/2,0,a=math.atan2(vy,vx));collider('Curb_'+tag,0,0,.026,ell,.205,.132);move()
# South roadside curb openings: west public driveway and eastern exit X+34.
for tag,a,b in [('S0',(-37.65,-18.80),(-34.2,-18.80)),('S1',(-27.4,-18.80),(30.9,-18.80)),('S2',(36.6,-18.80),(37.65,-18.80)),
                ('W0',(-37.78,-18.80),(-37.78,-15.0)),('W1',(-37.78,-8.0),(-37.78,.05)),('W2',(-37.78,6.65),(-37.78,18.75)),
                ('N0',(-37.65,18.78),(37.65,18.78)),('E0',(37.78,-18.65),(37.78,18.65))]:curbline(tag,a,b)
# Accessible concrete footpath along the building with flush step at the public door.
grp('Surf_Walkway')
for j in range(27):
    x=-24.25+(j+.5)*(48.5/27);w=48.5/27-.012
    box('Concrete',x,-6.49,.008,w,.76,.093,.008)
collider('LobbyWalkway',0,-6.49,.008,48.5,.76,.093)
# Narrow pedestrian ramp across the shaded forecourt at x=ENTRY. Surface slope rises
# from -0.04 to +0.055 only adjacent to the lobby threshold.
grp('Surf_EntryRamp')
w=1.38;x=ENTRY
verts=[(x-w/2,-7.12,-.04),(x+w/2,-7.12,-.04),(x+w/2,-6.86,.055),(x-w/2,-6.86,.055),
       (x-w/2,-7.12,-.08),(x+w/2,-7.12,-.08),(x+w/2,-6.86,-.08),(x-w/2,-6.86,-.08)]
geo('Concrete',verts,[(0,1,2,3),(7,6,5,4),(0,4,5,1),(3,2,6,7),(1,5,6,2),(0,3,7,4)])
# Main movement uses underlying lot/slab colliders; the ramp is a small ~95mm traversable step.
grp('Mark_Parking')
# Canopied detail stalls: wide service bays, first reserved customer walkway.
for j in range(13):
    x=-L+j*PITCH
    swingbox('Stripe',(x,-7.48),(x,-11.93),.087,.006,-.035)
# Paint the pedestrian cross-hatched bay leading toward the entry. No stop on this path.
for j in range(8):
    yy=-11.80+j*.57
    swingbox('Stripe',(ENTRY-.83,yy),(ENTRY+.83,min(-7.20,yy+.58)),.074,.006,-.033)
# Ordinary customer parking along south curb, away from main turning lanes and canopy area.
for j in range(15):
    x=-24.3+j*2.85
    swingbox('Stripe',(x,-18.47),(x,-14.10),.078,.006,-.034)
# Town-access lane arrows and exit guidance. Arrows are paint, no collider.
arrow(-32.8,LANE,-pi/2);arrow(28.3,LANE,-pi/2);arrow(34.,-8.3,pi)
arrow(-31.2,-12.6,0)
# Accessible space near front lobby; compact icon and diagonal access zone.
ax,ay=-22.875,-16.30
move(ax,ay,-.035,a=pi)
surface('ADA',[(-.55,-.67),(.55,-.67),(.55,.67),(-.55,.67)],0)
# Flat paint stencil (not raised tubes), readable from the aisle approaching this stall.
def paintpath(points,width):
    for p,q in zip(points[:-1],points[1:]):swingbox('Stripe',p,q,width,.0015,.0025)
pts=[(-.11+.30*cos(a*pi/180),-.12+.30*sin(a*pi/180)) for a in range(85,339,9)]
paintpath(pts,.050)
paintpath([(-.13,.21),(-.074,-.028),(.17,-.03),(.30,-.27),(.39,-.23)],.055)
paintpath([(-.07,.116),(.22,.116)],.047)
lathe('Stripe',-.145,.333,[(.0018,.071,.071),(.0032,.071,.071)],20)
move()

# Wheel stops not under the tunnel route, not in the protected visitor doorway corridor.
grp('Detail_WheelStops')
for j in range(1,12):
    x=-L+(j+.5)*PITCH
    box('Curb',x,-7.46,.043,1.85,.24,.167,.029)
    for dx in (-.62,.62):lathe('Iron',x+dx,-7.46,[(.126,.018,.018),(.137,.017,.017)],10)
    collider('DetailStop%02d'%j,x,-7.46,.043,1.85,.23,.166)
# Along southern customer row stops close to outer curb.
for j in range(14):
    x=-24.3+(j+.5)*2.85
    box('Curb',x,-18.19,.035,1.55,.22,.15,.025)
    collider('ParkingStop%02d'%j,x,-18.19,.035,1.55,.22,.15)
# S4E03 Open House: dry, irregular weed/gravel verge beyond the north curb.
# Remove six repeated decorative xeric planters; none on the direct period view.
# Existing Street.Desert height -.05. Roots/pebbles are seated at terrain height.
grp('Surf_NorthGravelVerge')
rng=random.Random(3107)
edge=[(-37.45,19.03),(-30.,19.03),(-24.,19.03),(-18.,19.03),(-12.,19.03),(-6.,19.03),
      (0.,19.03),(6.,19.03),(12.,19.03),(18.,19.03),(24.,19.03),(30.,19.03),(37.45,19.03)]
outer=[(x,20.2+rng.uniform(.15,.83)) for x,y in edge]
# One low shallow polygon strip on terrain, never extending into road/lot.
for j in range(len(edge)-1):
    surface('VergeGravel',[edge[j],edge[j+1],outer[j+1],outer[j]],-.045)
grp('Detail_NorthDryWeeds')
# Irregular confirmed broad verge only; individual clumps vary in height and silhouette.
def drytuft(x,y,h,seed):
    r=random.Random(seed)
    for i in range(r.randrange(9,17)):
        a=r.uniform(0,2*pi);vx,vy=cos(a),sin(a);tx,ty=-vy,vx
        base_r=r.uniform(.015,.072);bx=x+vx*base_r;by=y+vy*base_r
        ht=h*r.uniform(.65,1.30);lean=ht*r.uniform(.32,.90);ww=r.uniform(.007,.015)
        p0=(bx-tx*ww*.5,by-ty*ww*.5,-.047);p1=(bx+tx*ww*.5,by+ty*ww*.5,-.047)
        p2=(bx+vx*lean*.32+tx*ww*.32,by+vy*lean*.32+ty*ww*.32,-.047+ht*.63)
        p3=(bx+vx*lean*.32-tx*ww*.32,by+vy*lean*.32-ty*ww*.32,-.047+ht*.63)
        tip=(bx+vx*lean,by+vy*lean,-.047+ht)
        # Thin folded wedge: same blade read from both sides, no coincident faces.
        fold=(bx+vx*lean*.32+vx*.002,by+vy*lean*.32+vy*.002,-.047+ht*.63)
        mat='DryStraw' if i%5!=0 else 'Sage'
        geo(mat,[p0,p1,p2,tip,p3,fold],[(0,1,5),(1,2,5),(2,3,5),(3,4,5),(4,0,5),(0,4,3,2,1)])
for k,(x,y,count,rx,ry) in enumerate([(-34.2,19.68,19,2.4,.48),(-27.9,19.90,30,3.8,.46),
    (-17.9,19.65,13,2.2,.46),(-11.2,19.82,32,3.5,.52),(-1.6,19.73,15,2.7,.45),
    (7.4,19.73,31,3.4,.49),(18.1,19.82,26,3.1,.50),(29.2,19.80,24,3.9,.45),
    (35.2,19.70,13,1.7,.45)]):
    for i in range(count):
        xx=x+rng.uniform(-rx,rx); yy=y+rng.uniform(-ry,ry)
        drytuft(xx,yy,rng.uniform(.07,.22),32000+k*100+i)
grp('Detail_NorthGravel')
for i in range(220):
    xx=rng.uniform(-37.2,37.2);yy=rng.uniform(19.08,20.38)
    rr=rng.uniform(.014,.047);hh=rng.uniform(.008,.025)
    lathe('VergeGravel' if i%3 else 'Dust',xx,yy,[(-.048,rr*.67,rr*.55),(-.038,rr,rr*.77),(-.048+hh,rr*.45,rr*.36)],5,False)

# S4E10 Salud: black/white ONE WAY, slender Galvanized post near the south-west corner.
# Direct sign is one-sided to approach; rear has steel plate and fasteners.
grp('Detail_OneWaySign')
sx,sy=-36.05,-17.95
lathe('Concrete',sx,sy,[(-.04,.16,.16),(.025,.16,.16),(.045,.13,.13)],12)
tube('Steel',[(sx,sy,.04),(sx,sy,2.68)],.032,12)
move(sx,sy-.035,2.55)  # Board assembly ahead of the support shaft; rear remains embedded.
box('Steel',0,0,0,.92,.035,.28,.009)
box('Iron',0,-.021,0,.894,.007,.255,.003)
# White arrow points screen-left when approached from the road.
ap=[(-.411,0),(-.262,.093),(-.262,.037),(-.128,.037),(-.128,-.037),(-.262,-.037),(-.262,-.093)]
geo('Stripe',[(px,-.026,pz) for px,pz in ap],[tuple(range(len(ap)))])
label('ONE WAY',(.126,-.026,-.012),.117,'Stripe',.47)
for x in (-.033,.033):box('Steel',x,.029,0,.016,.018,.016,.002)
move()
collider('OneWaySign',sx,sy,1.30,.07,.07,2.68)

# Real service areas have wet concrete and dark recessed mat/drain (S4E07).
# Thin planes above the actual apron, not solid obstacles; no material change to tunnel.
grp('Detail_ServiceWetAprons')
for i,(x,y,rx,ry) in enumerate([(-28.5,-3.3,1.9,1.2),(-27.0,4.35,1.35,.72),
                              (-17.4,10.48,2.25,1.24),(-4.4,11.38,1.55,1.0),
                              (9.5,10.1,2.1,1.2),(27.3,-10.65,1.27,1.45)]):
    pavement_patch(x,y,rx,ry,-.037,'WetPatch',245+i)
grp('Detail_ServiceDrainMats')
# Flush rolled rubber mats with shallow slot ribs, outside tunnel and lobby access.
for i,(x,y,w,d) in enumerate([(-29.15,-3.20,3.25,.78),(-17.25,10.30,3.3,.80),
                               (-4.2,11.28,3.0,.76),(9.65,10.02,3.4,.76),(27.2,-11.,2.8,.74)]):
    box('Rubber',x,y,-.031,w,d,.005,.0015)
    for k in range(int(w/.105)):
        xx=x-w/2+.065+.105*k
        box('Iron',xx,y,-.027,.023,d-.08,.003)
# S4E03 period frame: beige hip-covered temporary service shelter near right
# gable as viewed from north, local west side. It is not a public gate.
grp('Detail_PeriodCanvasShelter')
cx,cy=-25.70,11.80;hw,hd=2.15,1.83; eave=2.15;peak=3.12
ends=[(cx-hw,cy-hd,eave),(cx+hw,cy-hd,eave),(cx+hw,cy+hd,eave),(cx-hw,cy+hd,eave)]
roofverts=ends+[(cx-.82,cy,peak),(cx+.82,cy,peak)]
rooffaces=[(0,1,5,4),(1,2,5),(2,3,4,5),(3,0,4)]
geo('ShelterCanvas',roofverts+[(x,y,z-.025) for x,y,z in roofverts],rooffaces+
    [tuple(j+6 for j in reversed(f)) for f in rooffaces]+[(i,(i+1)%4,(i+1)%4+6,i+6) for i in range(4)])
for j,(x,y,_) in enumerate(ends):
    tube('Steel',[(x,y,-.04),(x,y,eave)],.035,9)
    box('Steel',x,y,-.017,.14,.14,.045,.009)
    collider('PeriodShelterPost'+str(j),x,y,1.055,.085,.085,2.19)
for i in range(4):
    a,b=ends[i],ends[(i+1)%4]
    tube('Steel',[a,b],.025,8)
# The visible north/end canvas sides are closed; south edge remains the work entrance.
for side,(p,q) in enumerate([(ends[1],ends[2]),(ends[2],ends[3]),(ends[3],ends[0])]):
    vec=Vector(q)-Vector(p); n=Vector((vec.y,-vec.x,0)).normalized()
    m=7;v=[]
    for j in range(m+1):
        p0=Vector(p)+vec*j/m;bulge=n*(.014 if j%2 else -.009)
        v.extend([tuple(p0+bulge+Vector((0,0,-2.14))),tuple(p0+bulge)])
    vv=v+[tuple(Vector(a)+n*.012) for a in v];N=len(v)
    ff=[(2*j,2*j+2,2*j+3,2*j+1) for j in range(m)]
    geo('ShelterCanvas',vv,ff+[tuple(N+i for i in reversed(f)) for f in ff]+
        [(0,1,N+1,N),(2*m,2*m+1,N+2*m+1,N+2*m)]+
        [(2*j,2*j+2,N+2*j+2,N+2*j) for j in range(m)]+
        [(2*j+1,2*j+3,N+2*j+3,N+2*j+1) for j in range(m)])
    mx,my=(p[0]+q[0])/2,(p[1]+q[1])/2
    collider('PeriodShelterSide'+str(side),mx,my,1.08,abs(p[0]-q[0]) or .065,abs(p[1]-q[1]) or .065,2.16)
# Two bins of distinct construction and colours are seen near the shelter; no generic vacuums.
grp('Detail_PeriodServiceBins')
for tag,x,y,mat,wide in [('Red',-29.1,13.3,'SodaRed',.59),('Blue',-22.7,14.4,'EquipmentBlue',.49)]:
    box(mat,x,y,.37,wide,wide*.81,.82,.055)
    box('Iron',x,y,.80,wide+.055,wide*.81+.047,.10,.018)
    box(mat,x,y,.865,wide*.88,wide*.71,.045,.012)
    box('Iron',x,y-.08,.893,.18,.042,.030,.004)
    for dx in (-wide*.34,wide*.34):
        box('Iron',x+dx,y+.12,-.008,.07,.15,.064)
    collider('PeriodBin_'+tag,x,y,.415,wide+.055,wide*.81+.047,.91)

# REAL PERIOD CANOPY: flat west end structure with ribbed blue fascia and columns.
def post(tag,x,y,z):
    grp('Canopy_Columns')
    box('Concrete',x,y,.076,.31,.31,.23,.018)
    box('Steel',x,y,.20,.245,.245,.026,.008)
    box('CanopyBlue',x,y,(z+.21)/2,.115,.115,z-.21,.008)
    box('Steel',x,y,z,.22,.22,.06,.008)
    for dx in (-.09,.09):
        for dy in (-.09,.09):lathe('Iron',x+dx,y+dy,[(.20,.015,.015),(.214,.015,.015)],8)
    collider('CanopyPost_'+tag,x,y,z*.5,.31,.31,z)
def flatcanopy(tag,x0,x1,y0,y1,soffit,postxs,postys,light_count):
    w=x1-x0;d=y1-y0;xc=(x0+x1)/2;yc=(y0+y1)/2
    grp('Canopy_'+tag+'_Roof')
    box('Iron',xc,yc,soffit+.065,w,d,.13,.01)
    box('Steel',xc,yc,soffit+.25,w-.04,d-.04,.055,.008)
    # Continuous deep fascia, sewn corrugated profiles across the exposed perimeter.
    for yy in (y0,y1):
        box('CanopyBlue',xc,yy,soffit+.19,w,.085,.38,.012)
        for k in range(int(w/.19)):
            xx=x0+.095+k*.19
            box('CanopyBlue',xx,yy+(-.042 if yy==y0 else .042),soffit+.19,.022,.021,.36,.003)
    for xx in (x0,x1):
        box('CanopyBlue',xx,yc,soffit+.19,.085,d,.38,.012)
        for k in range(int(d/.19)):
            yy=y0+.095+k*.19
            box('CanopyBlue',xx+(-.042 if xx==x0 else .042),yy,soffit+.19,.021,.022,.36,.003)
    grp('Canopy_'+tag+'_Beams')
    for xx in postxs:
        box('Steel',xx,yc,soffit-.065,.12,d-.04,.13,.008)
    for yy in postys:box('Steel',xc,yy,soffit-.075,w-.04,.12,.15,.008)
    for i in range(max(1,light_count)):
        xx=x0+(i+.5)*w/light_count
        box('Iron',xx,yc,soffit-.065,.58,.32,.115,.013)
        box('Glow',xx,yc,soffit-.129,.49,.25,.016,.006)
        lightmark('CANOPY_'+tag+'_%02d'%i,xx,yc,soffit-.16)
    for i,xx in enumerate(postxs):
        for j,yy in enumerate(postys):post(tag+'_%02d_%d'%(i,j),xx,yy,soffit-.10)
# Flat west entry canopy: posts only outside the entire tunnel approach.
flatcanopy('West',-32.30,-24.49,-6.67,6.67,3.42,[-32.05,-28.15],[-6.30,6.30],3)
# Distinct broad/freestanding service canopy documented on opposite long side in S4E03.
flatcanopy('NorthService',-21.0,18.5,7.60,13.50,3.38,[-20.73,-14.2,-7.65,-1.10,5.45,12.,18.20],[7.83,13.26],6)
# Welcome area separate at east end, front fascia has original signage from dedicated branding layer.
flatcanopy('Welcome',25.,31.,-14.04,-7.40,3.44,[25.20,30.80],[-13.78,-7.65],2)
# Repeated blue hipped shade canopies under the mansard eave, one per façade bay.
def hipfabric(xc,tag):
    w=PITCH-.055;x0=xc-w/2;x1=xc+w/2;y0=-11.22;y1=-6.66;z0=2.77;ym=(y0+y1)*.5
    vs=[(x0,y0,z0),(x1,y0,z0),(x1,y1,z0),(x0,y1,z0),(xc-.34,ym,3.32),(xc+.34,ym,3.32)]
    fs=[(0,1,5,4),(1,2,5),(2,3,4,5),(3,0,4)]
    # True thin closed canopy skin, visible top and underside. Rolled hems and welded struts.
    verts=vs+[(x,y,z-.025) for x,y,z in vs];faces=fs+[tuple(6+j for j in reversed(f)) for f in fs]
    for i,j in [(0,1),(1,2),(2,3),(3,0)]:faces.append((i,j,j+6,i+6))
    grp('Canopy_HipFabric');geo('CanopyBlue',verts,faces)
    grp('Canopy_HipStructure')
    for i,j in [(0,1),(1,2),(2,3),(3,0),(0,4),(3,4),(4,5),(1,5),(2,5)]:
        a,b=vs[i],vs[j];tube('CanopyBlue' if i<4 and j<4 else 'Steel',[(a[0],a[1],a[2]-.033),(b[0],b[1],b[2]-.033)],.019,7)
    for yy in (y0,y1):box('Steel',xc,yy,z0-.082,w,.058,.075,.006)
    box('Iron',xc,ym,z0-.06,.083,.32,.08,.008);box('Glow',xc,ym,z0-.105,.066,.26,.018,.004)
    lightmark('CANOPY_HIP_'+str(tag),xc,ym,z0-.14)
for j in range(12):hipfabric(-L+(j+.5)*PITCH,j)
for j in range(13):
    x=-L+j*PITCH
    for k,y in enumerate((-6.74,-11.02)):post('HIP_%02d_%d'%(j,k),x,y,2.67)
# Exterior lamp posts and modest service furniture, all away from the straight tunnel lane.
for i,(x,y) in enumerate([(-35.2,12.7),(-10.2,-13.06),(20.2,-15.9),(32.1,15.4)]):
    grp('Detail_LotLight')
    lathe('Concrete',x,y,[(-.04,.25,.25),(.40,.25,.25),(.44,.225,.225)],16)
    lathe('Iron',x,y,[(.43,.076,.076),(5.85,.056,.056),(6.1,.048,.048)],12)
    box('Iron',x,y,5.94,.98,.088,.085,.009)
    for k in (-1,1):
        box('Iron',x+.49*k,y,6.01,.46,.28,.105,.022);box('Glow',x+.49*k,y,5.946,.36,.21,.017,.008)
    collider('LotLamp%02d'%i,x,y,.24,.50,.50,.56)
# Period blue service supply carts, vacuum stands and bins (geometry, not new gameplay).
def bottle(x,y,z,h=.24,mat='BottleBlue'):
    r=h*.19;lathe(mat,x,y,[(z,r*.84,r*.84),(z+.025,r,r),(z+h*.69,r,r),(z+h*.84,r*.46,r*.46),(z+h*.90,r*.36,r*.36)],12)
    lathe('Paper',x,y,[(z+h*.26,r+.0013,r+.0013),(z+h*.56,r+.0013,r+.0013)],12)
    lathe('Rubber',x,y,[(z+h*.89,r*.43,r*.43),(z+h,r*.43,r*.43)],12)
def cart(x,y,a,tag):
    grp('Detail_ServiceCart')
    zz=(.061 if stage=='Interior' else -.04)-.014
    move(x,y,zz,a=a)
    for xx in (-.40,.40):
        for yy in (-.23,.23):
            tube('Steel',[(xx,yy,.17),(xx,yy,.91)],.023,8)
            tube('Steel',[(xx,yy,.18),(xx,yy,.09)],.032,8)
            tube('Rubber',[(xx-.035,yy,.078),(xx+.035,yy,.078)],.064,12)
    for shelf in (.24,.59,.91):box('EquipmentGreen',0,0,shelf,.92,.58,.067,.016)
    tube('Steel',[(-.46,.24,.91),(-.46,.24,1.06),(-.46,-.24,1.06),(-.46,-.24,.91)],.027,8)
    for j in range(5):bottle(-.34+.16*j,.026,.949,.23+(j%3)*.035,['BottleBlue','BottleBlue','BottleAmber','BottleGreen','BottleBlue'][j])
    box('BrushIvory',-.22,-.12,.638,.30,.24,.035,.01)
    move();collider('Cart_'+tag,x,y,zz+.55,.62 if a else .95,.95 if a else .62,1.07)
for j,(x,y,a) in enumerate([(-16.925,-7.13,0),(-4.675,-7.13,0),(15.7417,-7.13,0),(21.3,9.0,pi/2),(-10.2,9.0,pi/2),(26.0,-8.5,pi/2)]):cart(x,y,a,str(j))
grp('Detail_UtilityDrums')
for j,(x,y) in enumerate([(-13.95,7.52),(8.2,7.52),(22.5,-7.06)]):
    lathe('EquipmentBlue',x,y,[(-.04,.28,.28),(-.01,.30,.30),(.27,.30,.30),(.52,.295,.295),(.85,.30,.30),(.88,.28,.28)],20)
    for z in (.14,.68,.85):lathe('Iron',x,y,[(z,.302,.302),(z+.023,.302,.302)],20)
    collider('UtilityDrum'+str(j),x,y,.43,.61,.61,.90)
# One flagpole visible near the real A1A end canopy, not in a driving corridor.
grp('Detail_Flagpole');fx,fy=-34.95,-7.10
lathe('Concrete',fx,fy,[(-.04,.32,.32),(.19,.32,.32),(.22,.29,.29)],20)
lathe('Steel',fx,fy,[(.22,.056,.056),(7.7,.035,.035),(7.81,.035,.035)],14)
bulb('Brass',fx,fy,7.83,.061,.061,.077,12,8);collider('FlagBase',fx,fy,.10,.64,.64,.28)
def roadside_flag(z0,kind):
    W,H=24,26;ww=1.42;hh=.82
    def point(t,v,face):
        return fx+.045+t*ww,fy+.11*t*sin(11*t+3*v)+face*.003,z0-v*hh-.11*t+.035*t*sin(8*t+2*v)
    for i in range(W):
        for j in range(H):
            t,u=i/W,(i+1)/W;v,a=j/H,(j+1)/H
            m='Stripe' if kind else ('BrushBlue' if t<.42 and v<7/13 else ('BrushRed' if (j//2)%2==0 else 'BrushIvory'))
            # Small integrated ivory spots in blue field; geometry both sides on genuine thin fabric.
            if not kind and i<10 and j<14 and (i+j*2)%7==0:m='BrushIvory'
            for side in (-1,1):
                geo(m,[point(t,v,side),point(u,v,side),point(u,a,side),point(t,a,side)],[(0,1,2,3) if side>0 else (3,2,1,0)],True)
    for j in range(H):
        v,a=j/H,(j+1)/H
        for t in (0.,1.):
            geo('BrushIvory',[point(t,v,-1),point(t,a,-1),point(t,a,1),point(t,v,1)],[(0,1,2,3)])
    for i in range(W):
        t,u=i/W,(i+1)/W
        for v in (0.,1.):
            geo('BrushIvory',[point(t,v,-1),point(u,v,-1),point(u,v,1),point(t,v,1)],[(0,1,2,3)])
roadside_flag(7.64,0) # 2013 period flagpole; unsupported plain lower flag omitted


# WASH TUNNEL inside architecture-owned structural floor/walls; visual dry/wet operation only.
stage='Interior';move()
grp('Tunnel_WetFloor')
# The architecture slab is the ONLY bearing tunnel floor (top -0.040).
# Channel coatings and rails are thin, physically layered/inset into that concrete,
# never competing coplanar surfaces. No colliders on decorative track/grates.
box('WetPatch',0,2.38,-.039,47.8,.50,.006)
box('Iron',0,2.38,-.034,46.8,.25,.006)
for yy in (2.12,2.64):
    box('Steel',0,yy,-.033,47.4,.046,.014,.002)
for i in range(72):
    x=-23.4+i*.655
    box('Steel',x,2.38,-.030,.064,.30,.008,.0015)
for yy in (1.03,5.57):
    box('Iron',0,yy,-.039,47.9,.20,.006)
    for i in range(93):
        x=-23.9+i*.512
        box('Steel',x,yy,-.032,.080,.18,.008,.0015)
# Separate thin wet stains on the unique concrete. Every patch is disjoint from
# neighbouring patches and from the conveyor rails and the side drainage channels.
for i,(x,y,rx,ry) in enumerate([(-19.1,3.8,2.0,.62),(-14.4,4.55,1.35,.49),
        (-10,3.50,2.3,.52),(-5.3,4.42,2.3,.57),(.2,3.73,2.32,.62),
        (7.7,3.85,2.15,.66),(15.4,3.57,2.1,.56),(21.4,4.15,1.70,.65)]):
    # +3mm film above floor -0.04, no double surface. Physical floor remains untouched.
    pavement_patch(x,y,rx,ry,-.037,'WetPatch',122+i)

# Load-bearing portal frames, pipe brackets, bolted feet and caution/inspection stencils.
def portal(x,tag,kind='water'):
    grp('Tunnel_Portal_'+tag)
    for k,y in enumerate((1.10,5.50)):
        box('Steel',x,y,.030,.35,.30,.14,.012)
        box('EquipmentBlue',x,y,1.69,.176,.175,3.22,.012)
        box('Steel',x,y,3.29,.35,.30,.12,.010)
        for dx in (-.122,.122):
            for dy in (-.087,.087):lathe('Brass',x+dx,y+dy,[(.115,.019,.019),(.134,.018,.018)],8)
        # Compact protective guards fixed beside columns, safely away from centre lane.
        box('EquipmentGreen',x-.09,y,.43,.24,.22,.61,.016)
        box('Steel',x-.09,y,.11,.235,.215,.025,.004)
        collider('WashPost_'+tag+'_'+str(k),x,y,1.67,.35,.33,3.32)
        # Yellow safety placard on front side of the leg.
        move(x-.132,y,1.29,a=-pi/2);box('CurbYellow',0,0,0,.148,.014,.15,.005);label('CAUTION',(0,-.011,.020),.035,'Iron',.134);label('KEEP CLEAR',(0,-.011,-.030),.023,'Iron',.123);move()
    box('EquipmentBlue',x,3.3,3.34,.178,4.56,.176,.012)
    box('Steel',x,3.3,3.462,.29,4.44,.095,.010)
    if kind=='water':
        for xx in (x-.24,x+.24):
            tube('Steel',[(xx,1.12,.22),(xx,1.12,2.93),(xx,1.22,3.09),(xx,1.45,3.20),(xx,5.15,3.20),(xx,5.40,3.04),(xx,5.50,2.88),(xx,5.50,.22)],.040,14)
            for i in range(9):
                yy=1.62+i*.42
                tube('Brass',[(xx,yy,3.18),(xx,yy,3.11)],[.028,.018],11)
                tube('Iron',[(xx,yy,3.11),(xx,yy,3.09)],.014,10)
            for y in (1.12,5.50):
                for z in (.64,1.23,1.84,2.46):
                    dy=.067 if y<3.3 else -.067
                    tube('Brass',[(xx,y,z),(xx,y+dy,z+.020)],[.022,.015],10)
        grp('Detail_WashHoses')
        for y in (1.11,5.5):
            sy=-1 if y<3.3 else 1
            tube('HoseBlack',[(x-.24,y,2.93),(x-.51,y+sy*.10,2.48),(x-.48,y+sy*.15,1.66),(x-.75,y+sy*.13,.91),(x-.75,y+sy*.13,.52)],.029,9)
for i,x in enumerate((-20.4,-12.,-3.8,5.5,14.4,21.1)):portal(x,'%02d'%i,'water' if i in (0,1,3,5) else 'brush')
# Soft textile brushes are posed in PARKED/RETRACTED service posture. Centre passage remains
# 2.90m wide and 2.60m tall even under brush cloth; only metal supports have collision.
def brush_local(r,length,seed):
    rgen=random.Random(seed);half=length/2;core=.135
    lathe('Iron',0,0,[(-half-.075,.072,.072),(-half,.14,.14),(half,.14,.14),(half+.075,.072,.072)],22)
    # Irregular textile strips sewn in staggered lamella rings. Each strip has true rim.
    levels=max(8,int(length/.145));N=23
    for j in range(levels):
        z=-half+(j+.50)*length/levels
        lathe('EquipmentBlue',0,0,[(z-.022,core+.032,core+.032),(z+.022,core+.032,core+.032)],18)
        for k in range(N):
            t=2*pi*(k+(j%2)*.5)/N;rr=r*(.89+.10*rgen.random());tw=.09+.07*rgen.random();h=length/levels*.82
            def p(rad,ang,zz):return(rad*cos(ang),rad*sin(ang),zz)
            spots=[p(core,t-.10,z-h*.50),p(core,t+.10,z+h*.50),p(rr*.70,t+tw*.52,z+h*.42),p(rr,t+tw,z-h*.57)]
            # Cross-section folded slightly along radial path; front/back both visible.
            verts=spots+[(x,y,q+.006) for x,y,q in spots]
            geo(('BrushBlue','BrushBlue','BrushIvory','BrushRed')[(j//3+seed)%4],verts,[(0,1,2,3),(7,6,5,4),(0,4,5,1),(1,5,6,2),(2,6,7,3),(3,7,4,0)],True)
def sidebrush(x,y,tag):
    grp('Tunnel_SideBrushes')
    move(x,y,1.58);brush_local(.475,2.05,tag+5);move()
    lathe('Steel',x,y,[(-.04,.22,.22),(.026,.22,.22),(.10,.14,.14),(.48,.074,.074)],18)
    lathe('EquipmentBlue',x,y,[(2.66,.19,.19),(2.81,.21,.21),(2.96,.21,.21),(3.00,.17,.17)],22)
    tube('HoseBlack',[(x,y,2.90),(x+.25,y,3.02),(x+.38,y,3.26)],.026,8)
    collider('SideBrushMotorBase'+str(tag),x,y,.22,.43,.43,.46)
for j,x in enumerate((-7.45,8.35)):
    sidebrush(x,1.36,j*2);sidebrush(x,5.24,j*2+1)
# Horizontal cloth polishing rollers on rigid shafts above the static vehicle clearance.
for i,x in enumerate((-4.55,13.50)):
    grp('Tunnel_TopBrushes')
    move(x,3.3,3.045,rx=pi/2);brush_local(.36,3.28,i+11);move()
    for y in (1.48,5.12):
        tube('Steel',[(x,y,3.045),(x,y,3.37)],.064,12)
        tube('Steel',[(x,y,3.35),(x,y,4.82)],.035,10)
        box('Steel',x,y,4.822,.15,.15,.052,.004)
        box('EquipmentGreen',x,y,3.26,.26,.23,.26,.022)
# Warm-air drying packs: sculpted blower cylinders with louvres and supports above the car.
grp('Tunnel_Driers')
for i,x in enumerate((17.0,19.1)):
    for yy in (1.18,5.42):
        sign=1 if yy<3.3 else -1
        tube('EquipmentBlue',[(x,yy,2.76),(x,yy+sign*.24,2.78),(x,yy+sign*.38,2.82)],[.31,.27,.25],22)
        ring('Steel',(x,yy+sign*.382,2.82),(0,1,0),.205,.023,28)
        for j in range(7):
            a=2*pi*j/7;end=(x+.185*cos(a),yy+sign*.39,2.82+.185*sin(a))
            tube('Iron',[(x,yy+sign*.39,2.82),end],.012,6)
        box('EquipmentGreen',x,yy,3.13,.37,.31,.40,.025)
        tube('Steel',[(x,yy,3.08),(x,yy,4.82)],.040,10)
        box('Steel',x,yy,4.822,.15,.15,.052,.004)
    box('EquipmentBlue',x,3.30,3.35,.67,2.18,.35,.030)
    for yy in (2.48,4.12):
        tube('Steel',[(x,yy,3.51),(x,yy,4.82)],.035,10)
        box('Steel',x,yy,4.822,.15,.15,.052,.004)
    for j in range(6):
        yy=2.39+j*.365;box('Iron',x,yy,3.164,.47,.026,.022,.004)
# Connected overhead manifold supply pipes, couplings and brackets. Structural shell left clear.
grp('Detail_TunnelPipework')
for side,y in enumerate((1.0,5.60)):
    for j,(z,mat,radius) in enumerate([(3.06,'Steel',.046),(2.89,'EquipmentGreen',.039),(2.73,'HoseBlack',.024)]):
        tube(mat,[(-23.6,y,z),(23.6,y,z)],radius,12)
        for x in range(-23,24,3):
            tube('Steel',[(x-.055,y,z),(x+.055,y,z)],radius+.015,12)
        for xx in (-20.4,-12.,-3.8,5.5,14.4,21.1):
            box('Steel',xx,y+(.055 if side==0 else -.055),z,.12,.16,.09,.004)
# Wall-mounted control cabinets and floor-mounted pump equipment, with actual steel
# brackets and cables or separate bolted freestanding pedestals (never floating).
for k,x in enumerate((-17.25,-8.70,2.4,11.8,22.0)):
    tag=str(k);south=k%2==0;y=.720 if south else 5.55;sg=1 if south else -1
    grp('Tunnel_Control_'+tag)
    # A south cabinet is mounted to the actual tunnel wall at Y+.55.
    # A north cabinet beside glazing uses a frame with bolted feet, not the glass.
    if south:
        for zz in (1.23,1.64):
            box('Steel',x,.574,zz,.52,.048,.070,.005)
            for dx in (-.185,.185):
                box('Steel',x+dx,.618,zz,.078,.105,.055,.005)
                tube('Brass',[(x+dx,.558,zz),(x+dx,.598,zz)],.014,8)
    else:
        for dx in (-.21,.21):
            box('Steel',x+dx,5.75,-.004,.16,.22,.072,.010)
            box('Steel',x+dx,5.75,.91,.055,.060,1.83,.005)
            for zz in (1.23,1.64):box('Steel',x+dx,5.66,zz,.065,.18,.052,.006)
            collider('ControlStand_'+tag+'_'+str(dx),x+dx,5.75,.89,.16,.22,1.86)
        box('Iron',x,5.75,1.23,.47,.060,.077,.007)
        box('Iron',x,5.75,1.64,.47,.060,.077,.007)
    box('Cabinet',x,y,1.44,.42,.18,.64,.018)
    collider('ControlCabinet_'+tag,x,y,1.44,.42,.18,.64)
    move(x,y+sg*.105,1.58,a=pi if sg>0 else 0)
    box('Iron',0,0,.05,.22,.022,.16,.006)
    for j,mat in enumerate(('BrushRed','CurbYellow','EquipmentGreen')):
        bulb(mat,-.071+j*.071,-.020,-.063,.017,.011,.017,9,5)
    label('PUMP',(0,-.024,.152),.039,'Paper',.19);move()
    # Power cable rises from cabinet to the actual supported utility run.
    tubo_y=.58 if south else 5.75
    tube('HoseBlack',[(x,y,1.765),(x,tubo_y,1.88),(x,tubo_y,2.56),(x,1.00 if south else 5.60,2.73)],.018,9)
    # Pump rests on a grounded plinth and on four rubber feet; a hose connects control to motor.
    yp=.91 if south else 5.53
    box('Steel',x,yp,.008,.41,.35,.096,.008)
    for dx in (-.12,.12):
        for dy in (-.10,.10):box('Rubber',x+dx,yp+dy,.079,.065,.065,.046,.008)
    box('EquipmentGreen',x,yp,.393,.31,.27,.58,.019)
    box('Iron',x,yp+sg*.145,.44,.27,.028,.37,.012)
    for j in range(5):box('Steel',x,yp+sg*.167,.31+j*.045,.19,.018,.011,.004)
    tube('HoseBlack',[(x+.135,yp,.68),(x+.22,yp,.83),(x+.18,y,1.03),(x+.10,y,1.12)],.026,9)
    collider('TunnelControlUnit'+tag,x,yp,.328,.41,.35,.68)

# Hanging industrial fixtures correspond to architecture's upper pendants; lights placed
# below housing by integration, not in the vehicle envelope.
for i,x in enumerate((-20,-12,-4,4,12,20)):lightmark('WASH_%02d'%i,x,3.30,4.13)


# CUSTOMER LOBBY AND VISUALLY COMPLETE SERVICE AREA. Period S4E09 cashier ref:
# royal-blue counter, silver returns, gray slatwall, chalk/pale vertical blinds, merchandise.
grp('Lobby_FloorFinish')
# Non-drivable public floor top .062, lies on architecture-owned .055 slab.
r=random.Random(632)
for i in range(27):
    x0=-24.22+i*.46;x1=min(-12.06,x0+.46)
    if x0>=x1:continue
    for j in range(14):
        y0=-5.85+j*.46;y1=min(.29,y0+.46)
        if y0>=y1:continue
        box('LobbyTile',(x0+x1)/2,(y0+y1)/2,.059,x1-x0-.003,y1-y0-.003,.008,.001)
grp('Lobby_StaffPartition')
# True closed employee door next to the circular emblem, on the south (window) side.
# Solid grey-painted leaf, no new glazing. Staff can open it into the service space.
door_specs={}
for i,(y0,y1,z0,z1) in enumerate([(-5.84,-5.49,.055,3.14),(-4.17,.30,.055,3.14),(-5.49,-4.17,2.29,3.14)]):
    box('IvoryPlaster',-12.0,(y0+y1)/2,(z0+z1)/2,.12,y1-y0,z1-z0,.004)
    collider('LobbyPartition_'+str(i),-12.0,(y0+y1)/2,(z0+z1)/2,.12,y1-y0,z1-z0)
for i,y in enumerate((-5.49,-4.17)):
    box('Cabinet',-12.0,y,1.1415,.19,.10,2.155,.004)
    collider('StaffDoorJamb_'+str(i),-12.0,y,1.1415,.19,.10,2.155)
box('Cabinet',-12.0,-4.83,2.264,.19,1.42,.09,.005)
# The slatwall now stays clear of door. Emblem centre Y=-2.12 and forward surface X=-12.125.
box('Cabinet',-12.09,-1.96,1.97,.070,4.03,1.96,.005)
for i in range(22):
    z=1.023+i*.087
    box('Iron',-12.126,-1.96,z,.008,4.02,.010)
box('BlueCounter',-12.13,-1.96,2.99,.17,4.25,.20,.009)
# Tight rebated staff leaf, 3mm per-side operating reveal and separate hinge.
did='A1A_STAFF';pv=(-12.0,-5.437,.064);yaw=pi/2;w=1.214;h=2.153;open_yaw=-pi/2
grp('DOOR_'+did);move(*pv,a=yaw)
box('Cabinet',w*.5,0,h*.5,w,.068,h,.0025)
for side in (-1,1):
    for zz,hh in ((.53,.81),(1.60,.91)):
        box('IvoryPlaster',w*.5,side*.038,zz,w-.145,.014,hh,.003)
    box('Steel',w*.5,side*.047,1.053,w-.152,.025,.054,.008)
    box('Steel',w-.105,side*.055,1.03,.095,.030,.11,.008)
    tube('Steel',[(w-.105,side*.073,1.06),(w-.21,side*.073,1.06)],.017,10)
for z in (.18,h-.18):lathe('Steel',.019,0,[(z-.048,.021,.021),(z+.048,.021,.021)],12)
collider('DOOR_'+did+'_Leaf',w*.5,0,h*.5,w,.068,h)
# Door plaque is a physically thick mounted sign. Previous face coincided with
# the white insert outer X=-12.045 exactly. Anchor and shell thickness now explicit.
move(-12.053,-4.83,1.78,a=-pi/2)
box('EquipmentBlue',0,0,0,.32,.016,.11,.004)
label('STAFF ONLY',(0,-.013,0),.044,'Paper',.288)
# Two tiny screw heads bond sign to its plate, separate visible geometry.
for xx in (-.143,.143):bulb('Steel',xx,-.0095,0,.006,.003,.006,8,5)
# Closed decorative enamel pins: outer X=-12.059, inner X=-12.0455.
# They are not zero-thickness coplanar decals. BMesh weld/recalc ensures front-facing normals.
for i,(xx,zz) in enumerate([(-.32,-.33),(.27,-.28),(.21,-.51),(-.28,-1.04),(.24,-1.11)]):
    r=.034+(i%2)*.012
    vs=[(xx-r,-.006,zz),(xx,-.006,zz+r),(xx+r,-.006,zz),(xx,-.006,zz-r),
        (xx-r,.0075,zz),(xx,.0075,zz+r),(xx+r,.0075,zz),(xx,.0075,zz-r)]
    geo('CurbYellow' if i%2 else 'EquipmentBlue',vs,[(0,1,2,3),(7,6,5,4),(0,4,5,1),(1,5,6,2),(2,6,7,3),(3,7,4,0)])
move()

door_specs[did]=(Matrix.Translation(pv)@Euler((0,0,yaw)).to_matrix().to_4x4(),open_yaw)
# Frame stops on employee leaf's west face (opposite swing) hide all direct light gaps.
grp('Lobby_StaffDoorStops');move(*pv,a=yaw)
for xx in (.009,w-.009):box('Cabinet',xx,.0495,h*.5,.026,.024,h+.004,.0015)
box('Cabinet',w*.5,.0495,h-.009,w+.006,.024,.026,.0015)
box('Steel',w*.5,0,-.003,w+.006,.145,.003,.001);move()

# Low slate/charcoal ceramic wainscot and wood trim, per period lobby still.
grp('Lobby_Wainscot')
for a,b in [(-24.18,-22.38),(-20.92,-12.06)]:
    box('LobbySlate',(a+b)/2,-5.875,.52,b-a,.055,.92,.006)
    for i in range(max(1,round((b-a)/.45))):
        x=a+(i+.5)*(b-a)/max(1,round((b-a)/.45))
        box('Iron',x,-5.843,.53,.007,.004,.87)
    for z in (.17,.47,.77):box('Iron',(a+b)/2,-5.841,z,b-a,.004,.006)
    box('Steel',(a+b)/2,-5.836,1.02,b-a,.05,.037,.006)
box('LobbySlate',-18.1,.285,.52,12.12,.050,.92,.005)
for i in range(28):
    x=-24.14+i*.445
    box('Iron',x,.255,.52,.008,.005,.87)
for z in (.19,.48,.78):box('Iron',-18.1,.253,z,12.12,.004,.007)
box('Steel',-18.1,.245,1.013,12.1,.052,.040,.006)
# Vertical cream Venetian/PVC blinds, individually modelled with real thickness and angled
# faces. Leave clear public door and visible merchandise under controlled local lights.
grp('Lobby_VerticalBlinds')
for a,b in [(-24.15,-22.38),(-20.92,-12.08)]:
    box('Millwork' if 'Millwork' in mats else 'Cabinet',(a+b)/2,-5.78,2.96,b-a,.062,.060,.005)
    n=max(1,int((b-a)/.107))
    for j in range(n):
        xx=a+(j+.50)*(b-a)/n;aa=.34+.045*sin(j*1.7)
        move(xx,-5.77,1.99,a=aa)
        box('BrushIvory',0,0,0,.101,.010,1.86,.0025)
        move()
    for x in (a+.04,b-.04):tube('Paper',[(x,-5.75,2.96),(x,-5.75,1.00)],.004,6)
# Basic room-mounted acoustic ceiling and exactly attached recessed rectangular practicals.
grp('Lobby_Ceiling')
box('IvoryPlaster',-18.10,-2.77,3.153,12.16,6.12,.055)
for xx in (-23.70,-20.4,-17.1,-13.15):
    for yy in (-5.35,-.3):
        tube('Steel',[(xx,yy,3.177),(xx,yy,3.44)],.012,8)
        box('Steel',xx,yy,3.449,.090,.09,.026,.004)
for yy in (-5.80,.25):box('Cabinet',-18.10,yy,3.137,12.12,.035,.038,.002)
for j in range(21):
    x=-24.18+j*.60
    if x>-12.03:continue
    box('Cabinet',x,-2.77,3.120,.014,6.10,.014)
for j in range(11):
    y=-5.82+j*.60
    if y>.28:continue
    box('Cabinet',-18.10,y,3.12,12.13,.014,.014)
for i,(x,y) in enumerate([(-22.15,-3.15),(-18.65,-3.15),(-15.35,-3.12),(-13.1,-3.0)]):
    box('Iron',x,y,3.106,.84,.41,.050,.007);box('Glow',x,y,3.074,.75,.32,.022,.005)
    for j in range(6):box('Cabinet',x-.312+j*.125,y,3.059,.010,.32,.009)
    lightmark('LOBBY_%02d'%i,x,y,2.94)
# Cream and charcoal upholstered steel visitor chairs, open aisle from actual entry.
def lobbychair(x,y,a):
    move(x,y,.064,a=a)
    box('CeramicTan',0,-.014,.435,.52,.43,.105,.034)
    box('CeramicTan',0,.181,.685,.51,.092,.37,.036)
    for xx in (-.201,.201):
        tube('Steel',[(xx,-.18,.026),(xx,-.16,.40),(xx,.16,.41),(xx,.19,.87)],.024,9)
        tube('Iron',[(xx,.16,.40),(xx,.20,.025)],.021,8)
        for yy in (-.18,.20):bulb('Rubber',xx,yy,.024,.027,.027,.023,8,4)
        tube('Steel',[(xx,-.10,.40),(xx,-.10,.60),(xx,.16,.61)],.016,8)
        box('LeatherBlack',xx,.018,.612,.048,.22,.025,.008)
    move()
grp('Lobby_Seating')
for j,y in enumerate((-4.44,-3.69,-2.94)):
    lobbychair(-23.56,y,pi/2)
collider('LobbySeatWest',-23.56,-3.69,.49,.59,2.07,.84)
for j,x in enumerate((-23.52,-22.82)):
    lobbychair(x,-5.36,pi)
collider('LobbySeatSouth',-23.17,-5.36,.49,1.30,.57,.84)
# Waiting end-table with complimentary cloth and papers, away from threshold.
grp('Lobby_LowTable')
box('WoodPanel',-22.80,-1.98,.49,.79,.48,.056,.018)
for dx in (-.31,.31):
    for dy in (-.18,.18):tube('Steel',[(-22.80+dx,-1.98+dy,.067),(-22.80+dx,-1.98+dy,.47)],.021,10)
box('Paper',-22.83,-2.0,.525,.27,.19,.021,.005)
collider('LobbyTable',-22.80,-1.98,.30,.79,.48,.49)
# Recognizable period soda machine rendered as an original ICE COLD red-drink cabinet.
grp('Lobby_SodaVend');move(-23.46,-.90,.064,a=pi/2)
box('Iron',0,0,.98,.85,.82,1.96,.030)
box('Rubber',0,-.415,1.04,.77,.042,1.80,.018)
box('SodaRed',-.11,-.444,.78,.45,.022,1.01,.012)
label('ICE COLD',(0,-.445,1.77),.142,'Paper',.67)
# Original red-can raised illustration, not a copied advertising texture.
box('SodaRed',-.105,-.461,.84,.27,.021,.47,.025)
for z in (.63,1.05):box('Steel',-.105,-.474,z,.27,.013,.028,.006)
label('SODA',(-.105,-.476,.875),.072,'Paper',.232)
box('Steel',.24,-.447,1.10,.14,.026,.55,.010)
box('Iron',.24,-.468,1.27,.104,.018,.063,.008)
for j in range(6):box('Paper',.24,-.467,1.12-j*.05,.090,.014,.027,.004)
box('Rubber',-.06,-.459,.24,.63,.03,.19,.018)
box('Steel',-.06,-.48,.20,.57,.032,.036,.006)
move();collider('LobbyVending',-23.46,-.90,1.04,.82,.85,1.96)
# Single continuous shaped joinery. The counter customer-facing rail and cabinet
# front now have ONE exterior line, rather than three shifted/sunken blocks.
grp('Lobby_CashierCounter')
poly=[(-19.42,-2.69),(-13.92,-2.69),(-13.92,-4.365),(-14.62,-4.365),
      (-14.62,-3.53),(-18.72,-3.53),(-18.72,-4.365),(-19.42,-4.365)]
def inset_poly(points,dist):
    # Clockwise orthogonal plan; inward normals are the right-facing edge normals.
    out=[]
    for i,p in enumerate(points):
        a,b=points[i-1],points[(i+1)%len(points)]
        e0=Vector((p[0]-a[0],p[1]-a[1])).normalized();e1=Vector((b[0]-p[0],b[1]-p[1])).normalized()
        n0=Vector((e0.y,-e0.x));n1=Vector((e1.y,-e1.x));v=(n0+n1)*(dist/(1+n0.dot(n1)))
        out.append((p[0]+v.x,p[1]+v.y))
    return out
def cabinet_prism(mat,plan,z0,z1,b):
    # Genuine closed bevelled concave U-profile. A one-piece outer rail means no
    # overlapping top faces or offset seams at the two former separate return tables.
    inner=inset_poly(plan,b);n=len(plan)
    vs=[(x,y,z) for ring,z in [(inner,z0),(plan,z0+b),(plan,z1-b),(inner,z1)] for x,y in ring]
    fs=[tuple(reversed(range(n))),tuple(3*n+j for j in range(n))]
    fs += [(k*n+i,k*n+(i+1)%n,(k+1)*n+(i+1)%n,(k+1)*n+i) for k in range(3) for i in range(n)]
    geo(mat,vs,fs)
cabinet_prism('Steel',inset_poly(poly,.034),.063,.226,.007)
cabinet_prism('BlueCounter',inset_poly(poly,.021),.226,1.040,.006)
cabinet_prism('BlueCounter',poly,1.040,1.170,.009)
# Satin alloy end trims, like the period photographed till front; same exterior face
# on all pieces and real toe-kick reveal at the base.
for xx in (-19.33,-14.01):
    box('Steel',xx,-2.704,.633,.067,.013,.803,.003)
for tag,x0,x1,y0,y1 in [('LobbyCashierCounter',-18.72,-14.62,-3.53,-2.69),
        ('LobbyCashierReturnFront',-19.42,-18.72,-4.365,-2.69),
        ('LobbyCashierReturnRear',-14.62,-13.92,-4.365,-2.69)]:
    collider(tag,(x0+x1)/2,(y0+y1)/2,.6165,x1-x0,y1-y0,1.107)

# Inboard lower checkout work station, local floor clearance and white sloping POS.
grp('Lobby_CashierRegister')
box('BlueCounter',-17.02,-3.75,.92,1.21,.43,.09,.016)
box('Steel',-17.52,-3.75,.502,.080,.34,.78,.009)
collider('LobbyRegisterShelf',-17.02,-3.75,.92,1.21,.43,.09)
collider('LobbyRegisterLeg',-17.52,-3.75,.502,.080,.34,.78)
# Original period register housing: wedge keypad and raised display, ivory plastic.
move(-16.91,-3.77,.981,a=0)
vs=[(-.29,-.19,0),(.29,-.19,0),(.29,.19,0),(-.29,.19,0),
    (-.29,-.19,.13),(.29,-.19,.13),(.29,.19,.30),(-.29,.19,.30)]
geo('Cabinet',vs,[(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)])
for i in range(5):
    for j in range(6):
        yy=-.15+i*.053;zz=.13+((yy+.19)/.38)*.17+.007
        box('Paper' if (i+j)%5 else 'EquipmentBlue',-.203+j*.079,yy,zz,.057,.043,.012,.003)
box('Cabinet',.038,.155,.31,.32,.116,.14,.012)
box('Iron',.038,.089,.323,.245,.010,.082,.005);move()
# Small paper and receipt printer on the blue rail, narrow promotional countertop display.
box('Paper',-17.93,-3.12,1.178,.23,.17,.011,.002)
box('Cabinet',-18.22,-3.16,1.245,.23,.23,.137,.012)
box('Iron',-18.22,-3.17,1.319,.15,.046,.012,.002)
# Printed package panels are closed thin volumes with the original atlas on their
# outward face. Input corners in local geometry, normal explicitly outward; UV
# mapping later derives viewing-right from actual face normal (no mirrored cards).
def atlas_plate(prefix,cell,mat,corners,normal,back='Paper',th=.002):
    grp(prefix+'_%02d'%cell)
    norm=Vector(normal).normalized();p=[Vector(v) for v in corners]
    if (p[1]-p[0]).cross(p[2]-p[0]).dot(norm)<0:p=list(reversed(p))
    vs=[tuple(v) for v in p]+[tuple(v-norm*th) for v in p]
    geo(mat,vs,[(0,1,2,3)])
    geo(back,vs,[(7,6,5,4),(0,4,5,1),(1,5,6,2),(2,6,7,3),(3,7,4,0)])
grp('Lobby_CheckoutDisplay')
move(-19.03,-3.69,0,a=pi) # local -Y is WORLD +Y, the visitor side.
# Real open countertop rack, three narrow trays. The back is red/black and the
# visitor now sees the small energy shots themselves, not an opaque yellow block.
box('SodaRed',0,.133,1.435,.344,.024,.52,.005)
box('Iron',0,0,1.181,.370,.32,.022,.004)
for sign in (-1,1):
    x=sign*.174
    pts=[(x,-.162,1.191),(x,.145,1.191),(x,.145,1.697),(x,-.103,1.697)]
    vs=pts+[(q-sign*.018,y,z) for q,y,z in pts]
    geo('Iron',vs,[(0,1,2,3),(7,6,5,4),(0,4,5,1),(1,5,6,2),(2,6,7,3),(3,7,4,0)])
    px=sign*.177
    atlas_plate('Detail_EnergyPrint',0,'EnergyDisplayPrint',[(px,-.100,1.220),(px,.13,1.220),(px,.13,1.670),(px,-.087,1.670)],(sign,0,0),'Iron')
    grp('Lobby_CheckoutDisplay')
for i in range(3):
    zz=1.211+i*.164
    box('Iron',0,-.005,zz,.33,.278,.026,.004)
    box('SodaRed',0,-.155,zz+.013,.335,.031,.048,.004)
    atlas_plate('Detail_EnergyPrint',2,'EnergyDisplayPrint',[(-.156,-.174,zz-.006),(.156,-.174,zz-.006),(.156,-.174,zz+.031),(-.156,-.174,zz+.031)],(0,-1,0),'SodaRed')
    grp('Lobby_CheckoutDisplay')
    for j in range(4):
        for k in range(2):
            bottle(-.117+j*.078,-.069+k*.085,zz+.016,.132,'SodaRed' if (j+k)%3 else 'BottleAmber')
box('SodaRed',0,.008,1.688,.363,.260,.078,.006)
atlas_plate('Detail_EnergyPrint',1,'EnergyDisplayPrint',[(-.168,-.124,1.653),(.168,-.124,1.653),(.168,-.124,1.722),(-.168,-.124,1.722)],(0,-1,0),'SodaRed')
move()

# Several separate original small displays at the register, not the rear shelf reference.
for i in range(3):bottle(-14.35,-3.65+i*.23,1.172,.22,['BottleBlue','BottleAmber','BottleGreen'][i])
# Credenza on back slatwall: distinct second workstation under circular logo.
grp('Lobby_CashierBackCounter')
box('BlueCounter',-12.65,-1.85,.53,.70,3.25,.91,.012)
box('Steel',-12.65,-1.85,.10,.72,3.25,.095,.006)
box('BlueCounter',-12.65,-1.85,1.025,.77,3.32,.10,.009)
for i in range(5):
    yy=-3.13+i*.64
    box('Iron',-13.02,yy,.62,.010,.54,.39,.005)
    box('Steel',-13.035,yy,.77,.019,.17,.022,.005)
for i in range(4):bottle(-12.67,-3.12+i*.24,1.082,.27,['BottleBlue','BottleAmber','BottleGreen'][i%3])
box('Cabinet',-12.64,-.77,1.128,.33,.31,.103,.012)
box('Paper',-12.64,-.77,1.187,.28,.20,.012,.003)
collider('LobbyBackCounter',-12.65,-1.85,.56,.77,3.32,1.05)

# Merchandise packages are author-built three-dimensional cards and blister shapes.
# Only their front rectangles use the original 16-cell printed label atlas (not copied images).
def merchcard(x,y,z,w,h,cell):
    nm='Detail_LobbyMerchPrint_%02d'%cell;grp(nm)
    # Closed, shallow paper volume. Front faces are explicitly outward towards -Y.
    vs=[(x-w/2,y,z-h/2),(x+w/2,y,z-h/2),(x+w/2,y,z+h/2),(x-w/2,y,z+h/2),
        (x-w/2,y+.003,z-h/2),(x+w/2,y+.003,z-h/2),(x+w/2,y+.003,z+h/2),(x-w/2,y+.003,z+h/2)]
    geo('MerchPrint',vs,[(0,1,2,3)])
    # Do not duplicate unused front verts; BMesh weld yields a closed card.
    geo('Paper',vs,[(7,6,5,4),(0,4,5,1),(1,5,6,2),(2,6,7,3),(3,7,4,0)])
def display_panel(x,cw,tag):
    name0='Lobby_AccessoryWall_'+tag;grp(name0)
    # Steel furring brackets meet actual north lobby divider face at Y=.31.
    for dx in (-cw*.39,cw*.39):
        for zz in (1.24,2.67):
            box('Steel',x+dx,.258,zz,.085,.108,.073,.006)
            tube('Brass',[(x+dx,.303,zz),(x+dx,.316,zz)],.014,8)
    box('Cabinet',x,.14,1.99,cw,.13,1.78,.008)
    for j in range(16):
        z=1.14+j*.106;box('Iron',x,.068,z,cw-.03,.011,.009)
    r=random.Random(11+int(tag));cols0=max(6,int(cw/.208))
    for j in range(cols0):
        xx=x-cw/2+(j+.50)*cw/cols0
        for k in range(5):
            if (j*7+k*11)%17==0:continue
            z=1.28+k*.292+r.uniform(-.021,.020);w=r.uniform(.105,.171);h=r.uniform(.205,.260)
            mm=['BottleBlue','BottleAmber','BottleGreen','SodaRed','Paper'][r.randrange(5)]
            grp(name0);box('Paper',xx,.046,z,w,.012,h,.003)
            box(mm,xx,.033,z-.024,w*.88,.016,h*.64,.004)
            merchcard(xx,.019,z,w*.95,h*.93,r.randrange(16))
            grp(name0);tube('Steel',[(xx,.072,z+h*.50),(xx,-.026,z+h*.50)],.006,5)
    collider('AccessoryRack_'+tag,x,.10,1.97,cw,.23,1.78)
display_panel(-20.90,4.0,'0');display_panel(-16.64,3.8,'1')

grp('Detail_LobbyPackagedRings')
for i,x in enumerate((-22.40,-21.95,-18.23,-17.75)):
    z=2.05 if i<2 else 1.48
    ring('Rubber',(x,.004,z),(0,1,0),.158,.032,25)
    for j in range(10):
        a=j*2*pi/10
        bulb('CeramicTan',x+.158*cos(a),-.021,z+.158*sin(a),.018,.016,.018,7,5)
# Rack of pamphlets along south window near the cashier, like the period close-up.
grp('Lobby_MagazineRack')
# Rear card rack faces the room (+Y), not the window. Thin milky/transparent
# lips retain the actual printed original greeting cards and expose their faces.
for row,z in enumerate((.64,1.02,1.40)):
    box('Steel',-15.35,-5.52,z,1.36,.25,.034,.004)
    box('Glass',-15.35,-5.365,z+.048,1.36,.014,.078,.003)
    box('Steel',-15.35,-5.363,z+.005,1.36,.018,.018,.003)
    for j in range(6):
        x=-15.92+j*.228;move(x,-5.48,z+.129,rx=math.radians(-12))
        grp('Lobby_MagazineRack')
        box('Paper',0,0,0,.195,.026,.268,.003)
        atlas_plate('Detail_GreetingPrint',(j+row*3)%8,'GreetingPrint',[(-.092,.016,-.127),(.092,.016,-.127),(.092,.016,.127),(-.092,.016,.127)],(0,1,0),'Paper')
        move()
grp('Lobby_MagazineRack')
for x in (-16.06,-14.64):box('Steel',x,-5.52,.86,.036,.28,1.59,.005)
collider('LobbyMagazineRack',-15.35,-5.50,.90,1.43,.34,1.68)

# Visible service prep room behind the storefront. Folding laundry, blue carts, hose
# spools and shelves echo the actual S4E06 tunnel end, without claiming a cash-wash mechanic.
grp('Service_FloorFinish')
box('WetConcrete',6.12,-2.79,.058,36.16,6.12,.006)
for i,x in enumerate((-8.6,-.6,7.4,15.4)):
    grp('Service_PrepBench')
    box('Steel',x,-.60,.91,2.38,.74,.075,.016)
    for dx in (-1.01,1.01):
        for dy in (-.28,.28):tube('Steel',[(x+dx,-.60+dy,.064),(x+dx,-.60+dy,.87)],.030,9)
    box('EquipmentGreen',x,-.60,.37,2.30,.66,.054,.009)
    for k in range(6):
        bottle(x-.98+k*.23,-.61,.956,.25+(k%3)*.035,['BottleBlue','BottleAmber','BottleGreen'][k%3])
    box('BrushIvory',x+.77,-.70,.977,.43,.29,.040,.012)
    for k in range(3):box('BrushBlue',x+.77,-.70,.999+k*.018,.37,.25,.019,.005)
    collider('PrepBench_%02d'%i,x,-.60,.50,2.38,.74,.86)
    lightmark('LOBBY_SERVICE_%02d'%i,x,-2.4,3.02)
# Industrial laundry stacks with round polished-steel porthole doors.
grp('Service_LaundryMachines')
for i,x in enumerate((19.2,20.06,20.92)):
    for j in range(2):
        z=.45+j*.82
        box('Cabinet',x,-.66,z,.78,.70,.79,.024)
        box('Iron',x,-1.017,z+.30,.62,.014,.103,.007)
        for k in range(3):bulb('Steel',x+.10+.10*k,-1.027,z+.30,.022,.012,.022,11,7)
        tube('Iron',[(x,-1.017,z-.05),(x,-1.043,z-.05)],.264,32)
        ring('Steel',(x,-1.056,z-.05),(0,1,0),.235,.035,36)
        tube('Glass',[(x,-1.054,z-.05),(x,-1.065,z-.05)],.196,28)
    collider('LaundryStack'+str(i),x,-.66,.86,.79,.72,1.62)
# Representative towel trolley and shelving against divider, visible through south glass.
for i,(x,y) in enumerate([(-6.3,-4.96),(2.6,-4.96),(14.6,-4.96),(22.5,-4.78)]):
    cart(x,y,0,'Interior'+str(i))
grp('Detail_ServiceHoseDrums')
for j,x in enumerate((-10.1,4.5,17.1)):
    tube('Steel',[(x,-.21,.06),(x,-.21,1.50)],.046,12)
    tube('Steel',[(x,-.21,1.30),(x,-.405,1.30)],.085,16)
    ring('HoseBlack',(x,-.35,1.30),(0,1,0),.32,.035,32)
    ring('HoseBlack',(x,-.37,1.30),(0,1,0),.25,.033,32)
    tube('HoseBlack',[(x+.32,-.38,1.30),(x+.44,-.38,.98),(x+.40,-.40,.64),(x+.22,-.43,.54)],.029,9)
    box('EquipmentGreen',x+.22,-.45,.54,.10,.11,.20,.012)
# Geometry instantiate/export. BMesh welded normals; sensible 2m tile UVs, no imported pieces.
def instantiate():
    for (co,nam),(verts,faces,ms,sm) in agg.items():
        mesh=bpy.data.meshes.new(nam);mesh.from_pydata(verts,[],faces);mesh.update();names=list(dict.fromkeys(ms))
        for m in names:mesh.materials.append(mats[m])
        idx={m:i for i,m in enumerate(names)}
        for p,m,smooth in zip(mesh.polygons,ms,sm):p.material_index=idx[m];p.use_smooth=smooth
        bm=bmesh.new();bm.from_mesh(mesh)
        try:
            bmesh.ops.remove_doubles(bm,verts=bm.verts[:],dist=.000003)
            bmesh.ops.recalc_face_normals(bm,faces=bm.faces[:])
            # Normal recalculation may choose the back of this isolated planar road sign arrow.
            if nam=='Detail_OneWaySign':
                arrow_faces=[f for f in bm.faces if f.material_index==idx['Stripe'] and all(abs(v.co.y+18.011)<.001 and -36.462<=v.co.x<=-36.177 and 2.456<=v.co.z<=2.644 for v in f.verts)]
                assert len(arrow_faces)==1, "Expected one isolated roadward arrow face"
                if arrow_faces[0].normal.y>0:arrow_faces[0].normal_flip()
            bm.to_mesh(mesh)
        finally:bm.free()
        mesh.update();uv=mesh.uv_layers.new(name='Surface_metres_div2')
        for face in mesh.polygons:
            dominant=max(range(3),key=lambda j:abs(face.normal[j]));a,b=((1,2),(0,2),(0,1))[dominant]
            for li in face.loop_indices:
                p=mesh.vertices[mesh.loops[li].vertex_index].co
                atlas=None
                slot=mesh.materials[face.material_index].name
                for pref,mat,cols0,rows0 in [('Detail_LobbyMerchPrint_','A1P_MerchPrint',4,4),
                    ('Detail_EnergyPrint_','A1P_EnergyDisplayPrint',2,2),('Detail_GreetingPrint_','A1P_GreetingPrint',4,2)]:
                    if nam.startswith(pref) and slot==mat:atlas=(cols0,rows0,int(nam.rsplit('_',1)[1]));break
                if atlas:
                    nu,nv,cell=atlas;col=cell%nu;row=cell//nu
                    right=Vector((-face.normal.y,face.normal.x,0)).normalized()
                    fc=[mesh.vertices[v].co for v in face.vertices]
                    lu=min(q.dot(right) for q in fc);hu=max(q.dot(right) for q in fc)
                    lz=min(q.z for q in fc);hz=max(q.z for q in fc)
                    u=(p.dot(right)-lu)/max(.00001,hu-lu);v=(p.z-lz)/max(.00001,hz-lz)
                    uv.data[li].uv=((col+.016+.968*u)/nu,(nv-1-row+.016+.968*v)/nv)
                else:uv.data[li].uv=(p[a]*.5,p[b]*.5)
        ob=bpy.data.objects.new(nam,mesh);cols[co].objects.link(ob)
        if nam.startswith('COL_'):ob.hide_render=True;ob.display_type='WIRE'
        else:ob['description']='A1A original prop geometry, real metres. Artist-edited mesh; separate collider proxy layer.'
    for did,(mat,open_yaw) in door_specs.items():
        leaf=bpy.data.objects['DOOR_'+did];co=bpy.data.objects['COL_DOOR_'+did+'_Leaf']
        inv=mat.inverted()
        for v in leaf.data.vertices:v.co=inv@v.co
        leaf.matrix_world=mat
        for v in co.data.vertices:v.co=inv@v.co
        co.parent=leaf;co.matrix_parent_inverse=Matrix.Identity(4);co.matrix_basis=Matrix.Identity(4)
        for key in ('HINGE_','SWING_'):
            ob=bpy.data.objects.new(key+did,None);cols['Interior'].objects.link(ob);ob.parent=leaf
            ob.matrix_parent_inverse=Matrix.Identity(4);ob.rotation_euler=(0,0,0 if key=='HINGE_' else open_yaw)
            ob.empty_display_type='ARROWS';ob.empty_display_size=.14
    for co,nam,p in lights:
        ob=bpy.data.objects.new(nam,None);cols[co].objects.link(ob);ob.location=p;ob.empty_display_type='ARROWS';ob.empty_display_size=.14
    bpy.context.view_layer.update()
instantiate()
def camera(n,loc,target,lens):
    dat=bpy.data.cameras.new(n);dat.lens=lens;o=bpy.data.objects.new(n,dat);cols['Review'].objects.link(o);o.location=loc;o.rotation_euler=(Vector(target)-o.location).to_track_quat('-Z','Y').to_euler();return o
def lamp(n,pos,watts,col,size,aim):
    d=bpy.data.lights.new(n,'AREA');d.energy=watts;d.shape='DISK';d.size=size;d.color=col
    o=bpy.data.objects.new(n,d);cols['Review'].objects.link(o);o.location=pos;o.rotation_euler=(Vector(aim)-o.location).to_track_quat('-Z','Y').to_euler();return o
cams=[camera('Southwest period approach',(-40,-31,2.4),(-4,-2,4.5),39),
      camera('Drive-through entrance',(-31.8,3.3,1.50),(1,3.3,2.4),26),
      camera('Lobby longitudinal reference',(-21.8,-2.72,1.63),(-13.6,-3.55,1.42),22),
      camera('North canopy service path',(31,16,5.6),(0,5,3.0),30)]
lamp('Day key',(-25,-22,35),4300,(1,.90,.76),17,(0,0,2))
lamp('Day fill',(24,8,26),2800,(.72,.84,1),20,(0,0,1))
for i,x in enumerate((-21,-15,-9,-3,3,9,15,21)):lamp('Tunnel spill '+str(i),(x,3.3,4.12),125,(.82,.91,1),1.25,(x,3.3,.3))
for i,x in enumerate((-22,-18.6,-15.4,-13.1)):lamp('Lobby fluorescent '+str(i),(x,-3.1,2.96),125,(1,.95,.83),1.4,(x,-3.1,.4))
sc.world=bpy.data.worlds.new('New Mexico sky review');sc.world.use_nodes=True;sc.world.node_tree.nodes.get('Background').inputs[0].default_value=(.51,.59,.70,1);sc.world.node_tree.nodes.get('Background').inputs[1].default_value=.60
cams += [camera('Customer counter close',(-19.4,-1.64,1.72),(-16.7,-3.57,1.34),29),camera('Employee register view',(-18.30,-4.78,1.68),(-16.90,-3.65,1.30),27),camera('Staff plaque close',(-13.34,-4.83,1.65),(-12.0,-4.83,1.32),49)]
cams += [camera('S4E03 north dry verge',(-36.5,29.3,1.2),(-1.,5.,4.9),32),
         camera('S4E07 apron surface',(-30.8,-7.8,1.6),(-27.,-2.1,.0),24),
         camera('S4E10 signed approach',(-41.5,-23.7,1.4),(-26.,-8.,3.0),32)]
sc.camera=cams[0];sc.render.engine='CYCLES';sc.cycles.samples=6;sc.cycles.use_denoising=True
sc.render.resolution_x=960;sc.render.resolution_y=540;sc.render.resolution_percentage=100
sc.view_settings.view_transform='AgX';sc.view_settings.look='AgX - Medium High Contrast'
bpy.ops.object.select_all(action='DESELECT')
for kind in (['Environment'] if os.getenv('A1A_EXPORT_ENV_ONLY')=='1' else ['Environment','Interior']):
    for o in list(cols[kind].objects)+list(cols['Collision_'+kind].objects):o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=str(art/(kind+'.fbx')),use_selection=True,object_types={'MESH','EMPTY'},use_mesh_modifiers=True,
        global_scale=1,apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',axis_forward='-Z',axis_up='Y',use_space_transform=True,bake_space_transform=False,add_leaf_bones=False,mesh_smooth_type='FACE',bake_anim=False,path_mode='AUTO',use_custom_props=False)
    bpy.ops.object.select_all(action='DESELECT')
bpy.ops.wm.save_as_mainfile(filepath=str(src/'A1AProps.blend'),compress=True)
for co in cols:
    if co=='Review':continue
    print(co,'objects',len(cols[co].objects),'triangles',sum(sum(len(p.vertices)-2 for p in o.data.polygons) for o in cols[co].objects if o.type=='MESH'))
print('A1A_PROPS_CATALOG',','.join(sorted('A1P_'+m for m in palette)))
if os.getenv('A1A_PROP_PREVIEW')=='1':
    dest=Path(os.environ['A1A_PROP_PREVIEW_DIR']);dest.mkdir(exist_ok=True,parents=True)
    # Temporary shell import for joined visual inspection only; no shell gets mixed into source exports.
    before=set(bpy.data.objects)
    shell=art/'Architecture.fbx'
    if shell.exists():
        bpy.ops.import_scene.fbx(filepath=str(shell))
        for o in set(bpy.data.objects)-before:
            if o.name.startswith('COL_'):o.hide_render=True
    for i,cam in enumerate(cams):
        if os.getenv('A1A_FIX_CASHIER_ONLY')=='1' and i not in (2,4,5,6):continue
        sc.camera=cam;sc.render.filepath=str(dest/(['a1a-forecourt','a1a-tunnel','a1a-lobby','a1a-rear-canopy','a1a-checkout-customer','a1a-checkout-operator','a1a-staff-door','a1a-s4e03-north-verge','a1a-s4e07-apron','a1a-s4e10-one-way'][i]+'.png'));bpy.ops.render.render(write_still=True)
print('A1A_PROPS_FINISHED')

