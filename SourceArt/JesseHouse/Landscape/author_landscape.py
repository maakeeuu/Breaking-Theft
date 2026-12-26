"""Jesse Pinkman residence – original real-scale landscape, trees, paths, gate and site.
Blender X width/front -Y/Z up. Shared site bounds X[-13.5,23.5],Y[-12,15].
Keep house, porch, garage and basement footprint free of exterior ground meshes.
"""
from pathlib import Path
import bpy,math,random,json
from mathutils import Vector
from math import sin,cos,pi,sqrt
src=Path(__file__).resolve().parent
repo=src.parents[2]
art=repo/'Albuquerque/Assets/Art/JesseHouse'
records=json.loads((art/'JesseMaterialCatalog.json').read_text(encoding='utf-8-sig'))['materials']
bpy.ops.wm.read_factory_settings(use_empty=True);sc=bpy.context.scene
sc.unit_settings.system='METRIC';sc.unit_settings.scale_length=1
bpy.context.preferences.filepaths.save_version=0
rng=random.Random(3221605)
def linear(h):x=int(h,16)/255;return x/12.92 if x<=.04045 else ((x+.055)/1.055)**2.4
def color(h):return (*[linear(h[i:i+2]) for i in [1,3,5]],1)
def loadim(p,non=False):
    im=bpy.data.images.load(str(art/p),check_existing=True);im.colorspace_settings.name='Non-Color' if non else 'sRGB'
    im.filepath='//../../Albuquerque/Assets/Art/JesseHouse/'+p
    return im
def make(r):
    m=bpy.data.materials.new(r['name']);m.use_nodes=True;m.use_fake_user=True
    nd=m.node_tree.nodes;lk=m.node_tree.links;bs=nd.get('Principled BSDF');bs.location=(280,180)
    c=color(r['baseColor']);m.diffuse_color=(*c[:3],r['alpha'])
    bs.inputs['Base Color'].default_value=c;bs.inputs['Alpha'].default_value=r['alpha'];bs.inputs['Metallic'].default_value=r['metallic'];bs.inputs['Roughness'].default_value=1-r['smoothness']
    tc=nd.new('ShaderNodeTexCoord');tc.location=(-920,330);vector=tc.outputs['UV']
    if r['tileX']!=1 or r['tileY']!=1:
        scale=nd.new('ShaderNodeVectorMath');scale.operation='MULTIPLY';scale.inputs[1].default_value=(r['tileX'],r['tileY'],1);lk.new(vector,scale.inputs[0]);vector=scale.outputs[0]
    if r['baseMap']:
        d=nd.new('ShaderNodeTexImage');d.label='Original sRGB albedo / print';d.location=(-680,340);d.image=loadim(r['baseMap']);lk.new(vector,d.inputs['Vector'])
        mult=nd.new('ShaderNodeMixRGB');mult.blend_type='MULTIPLY';mult.inputs[0].default_value=1;mult.inputs[2].default_value=c;mult.location=(-170,330)
        lk.new(d.outputs['Color'],mult.inputs[1]);lk.new(mult.outputs['Color'],bs.inputs['Base Color'])
        if r['surface']=='cutout':lk.new(d.outputs['Alpha'],bs.inputs['Alpha'])
    if r['normalMap']:
        d=nd.new('ShaderNodeTexImage');d.location=(-680,-40);d.label='Tangent normal, linear';d.image=loadim(r['normalMap'],True);lk.new(vector,d.inputs['Vector'])
        n=nd.new('ShaderNodeNormalMap');n.location=(-150,-35);n.inputs['Strength'].default_value=r['normalScale'];lk.new(d.outputs['Color'],n.inputs['Color']);lk.new(n.outputs['Normal'],bs.inputs['Normal'])
    if r['maskMap']:
        d=nd.new('ShaderNodeTexImage');d.location=(-680,-390);d.label='HDRP: R metal, G AO, B detail, A smoothness';d.image=loadim(r['maskMap'],True);d.image.alpha_mode='CHANNEL_PACKED';lk.new(vector,d.inputs['Vector'])
        inv=nd.new('ShaderNodeMath');inv.operation='SUBTRACT';inv.inputs[0].default_value=1;inv.location=(-130,-345);lk.new(d.outputs['Alpha'],inv.inputs[1]);lk.new(inv.outputs[0],bs.inputs['Roughness'])
        sep=nd.new('ShaderNodeSeparateColor');lk.new(d.outputs['Color'],sep.inputs[0]);lk.new(sep.outputs[0],bs.inputs['Metallic'])
    if r['surface'] in ('glass','cutout'):m.surface_render_method='DITHERED'
    if r['emissionIntensity']>0:bs.inputs['Emission Color'].default_value=color(r['emissionColor']);bs.inputs['Emission Strength'].default_value=r['emissionIntensity']
    return m
materials={r['name']:make(r) for r in records}
cols={n:bpy.data.collections.new(n) for n in ('01_Site_and_Paths','02_Courtyard_Walls','03_Trees_and_Lawn','04_Planting_and_Ivy','05_Interaction_and_Collision','06_Proof_Only')}
for c in cols.values():sc.collection.children.link(c)
geo_data={}
stage='01_Site_and_Paths'
# Prune complete rear-tree components before emitting geometry. Polygon clipping
# tests the padded west-wall/porch/roof envelope (not merely vertex containment).
# Descendants are still generated to consume identical RNG, but cannot emit if
# the supporting branch was pruned; all other parcel geometry stays identical.
rear_pruned={}
def rear_hits_wall(verts,faces,trunk=False):
    lo=(-9.53,4.32,3.30 if trunk else .80);hi=(6.94,11.03,7.84)
    if any(max(v[i] for v in verts)<lo[i] or min(v[i] for v in verts)>hi[i] for i in range(3)):return False
    for face in faces:
        poly=[tuple(verts[i]) for i in face]
        for ax,lim,sgn in [(i,lo[i],1) for i in range(3)]+[(i,hi[i],-1) for i in range(3)]:
            if not poly:break
            clipped=[];a=poly[-1];da=(a[ax]-lim)*sgn
            for b in poly:
                db=(b[ax]-lim)*sgn
                if (da>=0)!=(db>=0):
                    t=da/(da-db);clipped.append(tuple(a[j]+(b[j]-a[j])*t for j in range(3)))
                if db>=0:clipped.append(b)
                a,da=b,db
            poly=clipped
        if poly:return True
    return False
def geom(name,mat,verts,faces,uv=None,smooth=False,emit=True):
    if not emit:return False
    if name.endswith('_RearTree') and name.startswith(('TreeTrunk_','TreeBoughs_','TreeTwigs_','TreeCanopy_','TreeNearLeaves_')):
        if rear_hits_wall(verts,faces,name.startswith('TreeTrunk_')):
            rear_pruned[name]=rear_pruned.get(name,0)+1
            return False
    key=(stage,name)
    v,f,ms,uvs,sm=geo_data.setdefault(key,([],[],[],[],[]));base=len(v)
    v.extend(tuple(x) for x in verts);f.extend([tuple(base+i for i in p) for p in faces]);ms.extend([mat]*len(faces))
    sm.extend([smooth]*len(faces));uvs.extend([None if uv is None else [uv[i] for i in p] for p in faces]);return True
def box(name,mat,x,y,z,w,d,h):
    vs=[(x+i*w/2,y+j*d/2,z+k*h/2) for k in (-1,1) for j in (-1,1) for i in (-1,1)]
    geom(name,mat,vs,[(0,2,3,1),(4,5,7,6),(0,1,5,4),(1,3,7,5),(3,2,6,7),(2,0,4,6)])
def oriented_box_verts(c,w,d,h,angle=0):
    c=Vector(c);r=Vector((cos(angle),sin(angle),0));q=Vector((-sin(angle),cos(angle),0));u=Vector((0,0,1))
    return [tuple(c+r*s*w/2+q*t*d/2+u*k*h/2) for k in (-1,1) for t in (-1,1) for s in (-1,1)]
BOX_F=[(0,2,3,1),(4,5,7,6),(0,1,5,4),(1,3,7,5),(3,2,6,7),(2,0,4,6)]
def col(n,c,w,d,h,angle=0):
    global stage
    old=stage;stage='05_Interaction_and_Collision'
    geom('COL_'+n,'JHL_Path',oriented_box_verts(c,w,d,h,angle),BOX_F);stage=old
def topquad(n,mat,x0,x1,y0,y1,zfun,collision=None):
    v=[(x0,y0,zfun(x0,y0)),(x1,y0,zfun(x1,y0)),(x1,y1,zfun(x1,y1)),(x0,y1,zfun(x0,y1))]
    uv=[((x-XMIN)/(XMAX-XMIN),(y-YMIN)/(YMAX-YMIN)) for x,y,z in v] if n=='Site_Lawn' else None
    geom(n,mat,v,[(0,1,2,3)],uv)
    if collision:
        global stage
        old=stage;stage='05_Interaction_and_Collision';geom('MCOL_'+collision,mat,v,[(0,1,2),(0,2,3)]);stage=old
def solid_rect(n,mat,x0,x1,y0,y1,z0,z1):
    box(n,mat,(x0+x1)/2,(y0+y1)/2,(z0+z1)/2,x1-x0,y1-y0,z1-z0)
def tube(name,mat,points,radii,sides=8,noise=.06,smooth=True,emit=True):
    points=[Vector(p) for p in points]
    if isinstance(radii,(float,int)):radii=[radii]*len(points)
    vs=[];uv=[];d=0.
    theta0=rng.random()*pi*2
    for i,p in enumerate(points):
        if i:d+=(p-points[i-1]).length
        tangent=(points[min(i+1,len(points)-1)]-points[max(i-1,0)]).normalized()
        a=tangent.cross(Vector((0,0,1)))
        if a.length<.05:a=tangent.cross(Vector((0,1,0)))
        a.normalize();b=tangent.cross(a).normalized()
        for j in range(sides+1):
            t=theta0+2*pi*(j%sides)/sides
            radius=radii[i]*(1+noise*sin(t*3+i*.9)+noise*.45*cos(t*5-i*1.6))
            v=p+radius*(a*cos(t)+b*sin(t));vs.append(tuple(v))
            uv.append((j/sides*math.tau*max(.025,radii[i])*.5,d*.5))
    k=sides+1;fs=[]
    for i in range(len(points)-1):
        for j in range(sides):fs.append((i*k+j,i*k+j+1,(i+1)*k+j+1,(i+1)*k+j))
    fs.append(tuple(reversed(range(sides))));fs.append(tuple((len(points)-1)*k+j for j in range(sides)))
    return geom(name,mat,vs,fs,uv,smooth,emit)
def rock(name,mat,c,rx,ry,rz):
    c=Vector(c);n=9;vs=[];faces=[]
    for row,(h,s) in enumerate(((-.7,.74),(.0,1),(.72,.76))):
        for i in range(n):
            a=2*pi*i/n;v=rng.uniform(.85,1.14);vs.append(tuple(c+Vector((rx*cos(a)*s*v,ry*sin(a)*s*v,rz*(h+rng.uniform(-.13,.13))))))
    for row in range(2):
        for j in range(n):faces.append((row*n+j,row*n+(j+1)%n,(row+1)*n+(j+1)%n,(row+1)*n+j))
    faces.extend((tuple(reversed(range(n))),tuple(2*n+j for j in range(n))))
    geom(name,mat,vs,faces)

# Exact current footprint union from architecture, no lawn or collision over interior or basement.
HOUSE=[(-6.86,10.85),(6.76,10.85),(6.76,6.39),(9.26,6.39),(9.26,.10),(6.76,.10),(6.76,-3.48),(2.20,-3.48),(2.20,0),(-6.08,0),(-6.08,4.50),(-6.86,4.50)]
XMIN,XMAX,YMIN,YMAX=-13.5,23.5,-12,15
EXCLUDE=[(-6.08,2.2,-3.10,0),(-9.35,-6.86,4.5,10.85),(12.0,18.3,-3.20,3.76),(.83,6.32,-1.67,8.16),(11.85,18.45,-12,-3.20),(XMIN,XMAX,-12,-10.65)]
def point_in(poly,x,y):
    inside=False
    for i,p in enumerate(poly):
        a,b=p;u,v=poly[i-1]
        if (b>y)!=(v>y) and x<(u-a)*(y-b)/(v-b)+a:inside=not inside
    return inside
def ground_allowed(x,y):
    return not point_in(HOUSE,x,y) and not any(a<=x<=b and c<=y<=d for a,b,c,d in EXCLUDE)
def z_g(x,y):
    # Near road/steps perfectly gentle ground; gradual subtle lawn contour elsewhere.
    amp=.017*min(1,max(0,(y+10.65)/3))
    return .012+amp*(.58*sin(x*.31+y*.14)+.26*sin(y*.62-x*.22))
xs=sorted(set([XMIN,XMAX]+[p[0] for p in HOUSE]+[v for a,b,c,d in EXCLUDE for v in (a,b)]+[XMIN+i*1.5 for i in range(1,25) if XMIN+i*1.5<XMAX]))
ys=sorted(set([YMIN,YMAX]+[p[1] for p in HOUSE]+[v for a,b,c,d in EXCLUDE for v in (c,d)]+[YMIN+i*1.5 for i in range(1,18) if YMIN+i*1.5<YMAX]))
for a,b in zip(xs,xs[1:]):
    for c,d in zip(ys,ys[1:]):
        if ground_allowed((a+b)*.5,(c+d)*.5):
            topquad('Site_Lawn','JHL_Grass',a,b,c,d,z_g,'JesseLawn')
# S3E2 reverse porch view and S3E6 curbside views show a separate mature
# street tree rooted in a recess at the sidewalk. Preserve the road edge and
# all prior path joins; the local sidewalk wraps around a planted pit.
PIT_X=-2.85; PIT_Y=-11.27; PIT_L=PIT_X-.66; PIT_R=PIT_X+.66
for a,b in ((XMIN,11.85),(18.45,XMAX)):
    step=1.45; n=max(1,round((b-a)/step))
    for j in range(n):
        l=a+(b-a)*j/n;r=a+(b-a)*(j+1)/n
        segs=[(l,r)] if r<=PIT_L or l>=PIT_R else [(l,min(r,PIT_L)),(max(l,PIT_R),r)]
        for k,(xl,xr) in enumerate(segs):
            if xr-xl<.015:continue
            solid_rect('Site_Front_Sidewalk','JHL_Path',xl+.003,xr-.003,-11.909,-10.65,-.06,.035)
            suffix='' if len(segs)==1 else '_'+str(k)
            col('Sidewalk_%s_%02d'%('L' if a==XMIN else 'R',j)+suffix,((xl+xr)*.5,-11.325,-.0125),xr-xl,1.35,.095)
    solid_rect('Site_Curb','JH_Concrete',a,b,-12,-11.91,-.065,.042)
topquad('Site_CurbTreePit','JHL_Soil',PIT_L,PIT_R,-11.909,-10.65,lambda x,y:.012,'CurbTreePit')
# Convex top polygon joins the unchanged sidewalk at its rear edge. The
# middle walk is 1.20m wide behind the trunk, no overlapping sidewalk slabs.
bypass=[(PIT_L-1.10,-10.65,.035),(PIT_R+1.10,-10.65,.035),
        (PIT_R+.55,-9.78,.035),(PIT_R,-9.45,.035),(PIT_L,-9.45,.035),(PIT_L-.55,-9.78,.035)]
geom('Site_CurbTreeBypass','JHL_Path',bypass,[tuple(range(len(bypass)))])
for j in range(1,len(bypass)):
    a,b=bypass[j],bypass[(j+1)%len(bypass)]
    geom('Site_CurbTreeBypass','JHL_Path',[a,b,(b[0],b[1],-.035),(a[0],a[1],-.035)],[(0,3,2,1)])
old_stage=stage;stage='05_Interaction_and_Collision'
geom('MCOL_CurbTreeBypass','JHL_Path',bypass,[(0,j,j+1) for j in range(1,len(bypass)-1)])
stage=old_stage

# Garage driveway flush with the road and garage floor, subdivided into poured slabs.
for j in range(3):
    y0=-12+j*(8.8/3);y1=y0+8.8/3
    for i in range(2):
        x0=11.85+i*3.30;x1=x0+3.30
        solid_rect('Site_Garage_Drive','JHL_Driveway',x0+.004,x1-.004,y0+.004,y1-.004,-.11,-.04)
        col('GarageDrive_%d_%d'%(j,i),((x0+x1)*.5,(y0+y1)*.5,-.075),x1-x0,y1-y0,.07)
# Curved walks are actual smooth ribbons with solid edge skirts and matching mesh collider triangles.
paths=[]
def bezier(a,b,c,d,t):
    return (1-t)**3*Vector(a)+3*(1-t)**2*t*Vector(b)+3*(1-t)*t*t*Vector(c)+t*t*t*Vector(d)
def path(name,a,b,c,d,width,endz=.045,n=38):
    pts=[bezier(a,b,c,d,i/n) for i in range(n+1)]
    verts=[];left=[];right=[]
    # The three street walks join the north edge of the sidewalk at y=-10.65.
    # A skewed endpoint normal used to leave a triangular grass notch and a
    # concrete spur across the sidewalk. Blend only the first three normals
    # to the perpendicular, preserving the original centerline, width, and
    # all later vertices (including every expansion seam and planting mask).
    street_join=abs(a[1]+10.65)<1e-6
    for i,p in enumerate(pts):
        tangent=(pts[min(n,i+1)]-pts[max(0,i-1)]).normalized();normal=Vector((-tangent.y,tangent.x))
        if street_join and i<3:
            normal=Vector((-1.,0.)).lerp(normal,i/3.).normalized()
        l=p+normal*width*.5;r=p-normal*width*.5
        zz=.035 if street_join and i==0 else .039+(endz-.039)*(i/n)
        left.append((l.x,l.y,zz));right.append((r.x,r.y,zz));verts.extend((left[-1],right[-1]))
        paths.append((p.x,p.y,width*.5))
    if street_join:
        assert all(abs(v[1]-a[1])<1e-6 and abs(v[2]-.035)<1e-6 for v in verts[:2]),name
        assert all(v[1]>=a[1]-1e-6 for v in verts),name
        assert abs(verts[1][0]-verts[0][0]-width)<1e-5,name
    # left -> right -> new right -> new left faces upward for walking collision.
    faces=[(2*i,2*i+1,2*i+3,2*i+2) for i in range(n)]
    geom(name,'JHL_Path',verts,faces)
    # A thin solid border skirt actually touches soil, keeping the path from appearing suspended.
    for arr in (left,right):
        sidevs=arr+[(x,y,min(-.025,z_g(x,y)-.025)) for x,y,z in arr]
        k=len(arr);fs=[(i,i+1,i+1+k,i+k) for i in range(k-1)]
        geom(name,'JHL_Path',sidevs,fs)
    global stage
    old=stage;stage='05_Interaction_and_Collision'
    geom('MCOL_'+name,'JHL_Path',verts,[(a,b,c) for a,b,c in [(2*i,2*i+1,2*i+3) for i in range(n)]+[(2*i,2*i+3,2*i+2) for i in range(n)]])
    stage=old
    # Narrow expansion joints, just 2 mm above slab, no extra collision surface.
    for i in range(6,n-3,6):
        l=Vector(left[i]);r=Vector(right[i]);p=pts[i];tan=(pts[i+1]-pts[i-1]).normalized();dlt=Vector((tan.x*.003,tan.y*.003,0));l.z+=.002;r.z+=.002
        geom(name+'_Seams','JHL_Soil',[tuple(l-dlt),tuple(r-dlt),tuple(r+dlt),tuple(l+dlt)],[(0,1,2,3)])
path('Walk_Front_Curve',(3.35,-10.65),(2.75,-8.60),(-4.65,-7.00),(-4.87,-3.40),1.23,.045)
path('Walk_Left_Curve',(-10.65,-10.65),(-12.2,-6.8),(-9.1,-2.05),(-6.40,-1.55),1.05,.043)
path('Walk_Gate_Approach',(9.83,-10.65),(9.96,-8.45),(9.54,-6.22),(9.80,-3.59),.96,.042,n=24)
path('Walk_Courtyard',(9.80,-3.59),(9.8,-1.44),(10.9,.05),(10.77,3.30),.92,.035,n=24)
def near_path(x,y,extra=0):
    return any((x-a)**2+(y-b)**2<(w+extra)**2 for a,b,w in paths)
# House's modest side courtyard patio between side wing and garage, clear of the tunnel/drive and main shell.
solid_rect('Courtyard_Paved_Apron','JHL_Path',9.38,11.75,3.3,6.05,-.035,.035)
col('Courtyard_Paved_Apron',(10.565,4.675,0),2.37,2.75,.07)

# Painted low courtyard wall with tile coping and brick-and-stone gate opening.
stage='02_Courtyard_Walls'
def wallx(n,a,b,y,h=1.64):
    solid_rect(n,'JHL_WallStucco',a,b,y-.115,y+.115,.015,h)
    col(n,((a+b)*.5,y,(h+.015)*.5),b-a,.23,h-.015)
    if n.startswith('Courtyard_Front_'):
        # S3E2: dark, separately laid brick coping along the cream front wall.
        a0,b0=a-.025,b+.025;solid_rect(n+'_CapMortar','JH_RoofMortar',a0,b0,y-.135,y+.135,h,h+.060)
        count=max(1,round((b0-a0)/.215))
        for i in range(count):
            l=a0+(b0-a0)*i/count;r=a0+(b0-a0)*(i+1)/count
            solid_rect(n+'_CapBrick','JH_Brick',l+.003,r-.003,y-.145,y+.145,h+.042,h+.085)
    else:solid_rect(n+'_Cap','JH_RoofTile',a-.025,b+.025,y-.145,y+.145,h,h+.085)
def wally(n,a,b,x,h=1.64):
    solid_rect(n,'JHL_WallStucco',x-.115,x+.115,a,b,.015,h)
    col(n,(x,(a+b)*.5,(h+.015)*.5),.23,b-a,h-.015)
    solid_rect(n+'_Cap','JH_RoofTile',x-.145,x+.145,a-.025,b+.025,h,h+.085)
wallx('Courtyard_Front_L',6.73,8.87,-3.58);wallx('Courtyard_Front_R',10.73,12.00,-3.58)
wally('Courtyard_Garage_Return',-3.58,-3.20,11.99)
# Keep street-facing front/left lawn open. Realistic private rear boundaries.
wally('Rear_Wall_Left',5.0,14.73,-13.25,1.63);wallx('Rear_Wall',-13.25,23.22,14.73,1.63);wally('Rear_Wall_Right',3.76,14.73,23.22,1.63)
gx,gy=9.80,-3.58
for i,x in enumerate((9.045,10.555)):
    box('Gate_Stone_Piers_Core','JH_Stone',x,gy,.83,.35,.30,1.63);col('YardGatePier_'+str(i),(x,gy,.83),.35,.30,1.63)
    for k in range(9):
        z=.09+k*.18
        # Irregular individual stone pieces, actual small mortar joints and rustic edges.
        box('Gate_Stone_Piers_Facing','JH_Brick' if k%3==0 else 'JH_Stone',x+rng.uniform(-.015,.015),gy-.153,z,.31,.045,.165)
        box('Gate_Stone_Piers_Facing','JH_Brick' if k%4==0 else 'JH_Stone',x+rng.uniform(-.015,.015),gy+.153,z,.31,.045,.165)
# Individually built radial masonry voussoirs around the traditional arched wrought-iron gate.
spring=1.62;ri=.58;ro=.79
# Recessed continuous mortar bed, bonded into the piers. The brick voussoirs
# remain individually detailed at their original coordinates, but their joints
# no longer expose the sky. Inner radius stays outside the pedestrian aperture;
# there are no added collision proxies or coplanar brick-facing surfaces.
mvs=[];mfs=[]
for j in range(12):
    a=j*pi/11
    for y,r in ((gy-.158,ri+.002),(gy-.158,ro-.001),(gy+.158,ri+.002),(gy+.158,ro-.001)):
        mvs.append((gx+r*cos(a),y,spring+r*sin(a)))
for j in range(11):
    i=4*j;k=i+4
    mfs.extend(((i,i+1,k+1,k),(i+2,k+2,k+3,i+3),(i,k,k+2,i+2),(i+1,i+3,k+3,k+1)))
mfs.extend(((0,2,3,1),(44,45,47,46)))
geom('Gate_Masonry_Mortar','JH_RoofMortar',mvs,mfs)
for j in range(11):
    t0=j*pi/11+.012;t1=(j+1)*pi/11-.012
    poly=[(gx+r*cos(t),spring+r*sin(t)) for r,t in ((ri,t0),(ro,t0),(ro,t1),(ri,t1))]
    vv=[(x,y,z) for y in (gy-.17,gy+.17) for x,z in poly]
    geom('Gate_Masonry_Arch','JH_Brick',vv,[(0,1,2,3),(7,6,5,4),(0,4,5,1),(1,5,6,2),(2,6,7,3),(3,7,4,0)])
    th=(t0+t1)/2;rc=(ri+ro)*.5; # overhead arch collision proxies do not intrude into pedestrian opening
    if j%2==0:col('Gate_Arch_%02d'%j,(gx+rc*cos(th),gy,spring+rc*sin(th)),.15,.29,.12)

# Movable gate leaf local pivot. Actual welded bars and segmented collision proxies retain visible openings.
stage='05_Interaction_and_Collision'
gate_root='DOOR_JESSE_YARDGATE';pivot=(9.22,gy,.015)
def gatebox(x,y,z,w,d,h):box(gate_root,'JHL_GateMetal',x,y,z,w,d,h)
def gatecol(n,x,y,z,w,d,h):
    geom('COL_DOOR_JESSE_YARDGATE_'+n,'JHL_GateMetal',oriented_box_verts((x,y,z),w,d,h),BOX_F)
# Narrow jambs, base rail, middle rail and arch top. Ground clearance ~4 cm.
for i,x in enumerate((.025,1.095)):
    gatebox(x,0,.82,.04,.055,1.56);gatecol('Jamb%d'%i,x,0,.82,.04,.055,1.56)
for i,z in enumerate((.10,.96)):
    gatebox(.56,0,z,1.11,.055,.045);gatecol('Rail%d'%i,.56,0,z,1.11,.055,.045)
for i in range(1,10):
    x=.025+i*.107;top=1.563
    h=top-.115
    gatebox(x,0,.115+h*.5,.014,.025,h);gatecol('Bar%02d'%i,x,0,.115+h*.5,.014,.025,h)
# Curved crown bar and two ornamental S-scrolls made from real curved iron stock.
arc=[(.56+.54*cos(t),0,1.575+.54*sin(t)) for t in [pi-j*pi/24 for j in range(25)]]
tube(gate_root,'JHL_GateMetal',arc,.025,8,0.)
for side in (-1,1):
    pts=[]
    for j in range(25):
        t=j*2*pi/24;rad=.17*(1-j/32)
        pts.append((.56+side*.22+side*rad*cos(t),0,1.32+rad*sin(t)))
    tube(gate_root,'JHL_GateMetal',pts,.012,6,.01)
gatebox(1.055,-.035,1.02,.08,.08,.065)
# Physical mounting hardware at the existing gate pivot. The original leaf,
# frame aperture and 13 narrow moving colliders remain exactly as authored.
# Preserve RNG so added hardware cannot affect any downstream landscaping.
saved_gate_rng=rng.getstate()
for hz in (.38,1.34):
    wz=pivot[2]+hz
    # Fixed iron backplate and separated hinge sleeves, on the left stone pier.
    box('Gate_Masonry_Hardware','JHL_GateMetal',9.215,gy,wz,.018,.082,.140)
    for dz in (-.048,.048):
        tube('Gate_Masonry_Hardware','JHL_GateMetal',[(pivot[0],gy,wz+dz-.017),(pivot[0],gy,wz+dz+.017)],.018,12,0.)
    # Center sleeve is welded to the movable jamb and exactly concentric with hinge.
    tube(gate_root,'JHL_GateMetal',[(0,0,hz-.027),(0,0,hz+.027)],.018,12,0.)
    gatebox(.028,0,hz,.037,.026,.046)
# The latch keeper bridges the closed 45mm stile-to-masonry gap. Its slot
# is open +Y (the leaf swing direction) instead of becoming an invisible stop.
lz=pivot[2]+1.02
box('Gate_Masonry_Hardware','JHL_GateMetal',10.376,gy,lz,.014,.078,.130)
for dz in (-.028,.028):
    box('Gate_Masonry_Hardware','JHL_GateMetal',10.3575,gy-.012,lz+dz,.039,.043,.012)
box('Gate_Masonry_Hardware','JHL_GateMetal',10.3575,gy-.031,lz,.039,.012,.044)
gatebox(1.115,0,1.02,.054,.024,.021)
rng.setstate(saved_gate_rng)
# Thin painted-iron radial fan in the arched crown, as seen in the S3E2
# courtyard gate. Retain the proven hinge, jamb, latch, gap and all IDs.
# Each added spoke and spring rail has a tightly fitted moving collider.
fan_rng=rng.getstate()
gatebox(.56,0,1.565,1.078,.027,.018);gatecol('FanSpring',.56,0,1.565,1.078,.027,.018)
for j in range(1,8):
    a=j*pi/8;start=Vector((.56,0,1.575));end=Vector((.56+.526*cos(a),0,1.575+.526*sin(a)))
    d=(end-start).normalized();side=Vector((d.z,0,-d.x));depth=Vector((0,1,0));mid=(start+end)*.5
    tube(gate_root,'JHL_GateMetal',[start,end],.008,8,0.)
    vv=[tuple(mid+side*i*.008+depth*k*.008+d*l*(end-start).length/2) for l in (-1,1) for k in (-1,1) for i in (-1,1)]
    geom('COL_DOOR_JESSE_YARDGATE_Fan%02d'%j,'JHL_GateMetal',vv,BOX_F)
rng.setstate(fan_rng)
# Static vegetation: carefully grouped around porch and trees, clear of hard paths and garage.
stage='04_Planting_and_Ivy'
def soilbed(n,cx,cy,rx,ry,count=20):
    vv=[(cx,cy,z_g(cx,cy)+.021)]
    ring=[]
    for j in range(count):
        a=j*math.tau/count;r=1+rng.uniform(-.07,.07);x=cx+rx*r*cos(a);y=cy+ry*r*sin(a)
        ring.append((x,y,z_g(x,y)+.014));vv.append(ring[-1])
    geom('Bed_'+n,'JHL_Soil',vv,[(0,1+j,1+(j+1)%count) for j in range(count)])
    for j,(x,y,z) in enumerate(ring):
        if ground_allowed(x,y) and not near_path(x,y,.21):
            rock('BedEdge_'+n,('JHL_RubbleA','JHL_RubbleB','JHL_RubbleC')[j%3],(x,y,z+.035),rng.uniform(.10,.19),rng.uniform(.08,.14),rng.uniform(.06,.12))
for n,cx,cy,rx,ry in [('FrontTree',.67,-4.75,1.34,.86),('WestPorch',-6.38,-4.21,.95,.56),('Tower',4.72,-4.12,1.16,.5),('GardenGate',7.05,-3.92,.85,.39),('EastTree',8.39,-7.12,.73,.60),('WestWindow',-6.67,2.15,.62,1.0),('RearBeds',-8.5,12.02,1.33,.75),('Courtyard',10.55,7.15,.8,.62)]:
    soilbed(n,cx,cy,rx,ry)
# Curved leaf clusters with per-cell UV atlas; small individual ivy/flower leaves use physical geometry.
def cluster(name,center,direction,length,width,cell,emit=True):
    d=Vector(direction)
    if d.length<1e-5:d=Vector((0,0,1))
    d.normalize();side=d.cross(Vector((0,0,1)))
    if side.length<.15:side=d.cross(Vector((1,0,0)))
    side.normalize()
    # random roll around the stem gives natural varied planes rather than a vertical billboard wall.
    side.rotate(__import__('mathutils').Quaternion(d,rng.uniform(0,math.tau)))
    c=Vector(center)
    vs=[tuple(c-side*width*.5),tuple(c+side*width*.5),tuple(c+side*width*.5+d*length),tuple(c-side*width*.5+d*length)]
    col,row=cell%2,cell//2;u0=(col+.012)/2;u1=(col+.988)/2;v0=1-(row+.988)/2;v1=1-(row+.012)/2
    return geom(name,'JHL_LeafCluster',vs,[(0,1,2,3)],[(u0,v0),(u1,v0),(u1,v1),(u0,v1)],False,emit)
def leaf(name,center,normal,length,width,mat,ang=0,emit=True):
    c=Vector(center);n=Vector(normal).normalized()
    a=n.cross(Vector((0,0,1)))
    if a.length<.15:a=n.cross(Vector((1,0,0)))
    a.normalize();b=n.cross(a).normalized()
    rot=__import__('mathutils').Quaternion(n,ang);a.rotate(rot);b.rotate(rot)
    # Pointed ivy leaf, curved spine and two little lobes.
    coord=[(0,-.5),(-.38,-.16),(-.52,.08),(-.30,.26),(0,.55),(.30,.26),(.52,.08),(.38,-.16)]
    vs=[tuple(c+a*x*width+b*y*length+n*(.012*(1-abs(x)))) for x,y in coord]
    vs.append(tuple(c+n*.022));uv=[(x+.5,y+.5) for x,y in coord]+[(.5,.5)]
    return geom(name,mat,vs,[(8,i,(i+1)%8) for i in range(8)],uv,False,emit)
# shrubs: physical branching skeletons with several hundred little ivy-like leaves and clusters at each, controlled shape.
def shrub(n,x,y,h,rx,ry,flower=False):
    z=z_g(x,y);c=Vector((x,y,z))
    for j in range(8):
        a=j*math.tau/8+rng.uniform(-.2,.2);b=c+Vector((rx*.62*cos(a),ry*.62*sin(a),h*.58));tip=c+Vector((rx*.88*cos(a),ry*.88*sin(a),h*.83))
        tube('ShrubStems_'+n,'JHL_Bark',[c,b,tip],[.036,.022,.006],6,.045)
    for i in range(205 if h<1.6 else 330):
        a=rng.uniform(0,math.tau);r=sqrt(rng.random());zz=rng.uniform(.20,1)
        shape=sqrt(max(.20,1-(zz-.53)**2/.34));p=c+Vector((cos(a)*r*rx*shape,sin(a)*r*ry*shape,h*zz))
        normal=Vector((cos(a)*.58,sin(a)*.58,rng.uniform(.35,.8))).normalized()
        leaf('ShrubLeaves_'+n,p,normal,rng.uniform(.08,.14),rng.uniform(.055,.105),rng.choice(['JHL_ShrubLeaf','JHL_IvyLeaf','JHL_IvyDark','JHL_IvyLight']),rng.uniform(0,math.tau))
        if flower and i%13==0:
            for j in range(5):
                ang=j*math.tau/5
                q=p+Vector((.021*cos(ang),.021*sin(ang),.018))
                leaf('RosePetals_'+n,q,normal,.045,.04,'JHL_RosePetal',ang)
            rock('RoseCenters_'+n,'JHL_FlowerCenter',(p.x,p.y,p.z+.022),.013,.013,.008)
for args in [('FrontLowRose',-5.58,-3.89,.78,.62,.40,True),('TowerRose',4.53,-3.99,.85,.74,.39,True),
             ('FrontRight',1.72,-3.89,.65,.60,.38,False),('WestEvergreen',-6.78,-4.58,2.05,.98,.70,False),
             ('GateFig',7.45,-3.91,1.55,.59,.56,False),('WindowLeft',-6.73,2.30,.72,.58,.76,True),
             ('SideGarden',-9.74,9.12,1.52,.60,.67,False),('BackBush',-8.37,12.1,1.30,1.07,.68,False),
             ('CourtShrub',10.45,7.20,1.35,.66,.54,False)]:
    n,x,y,h,rx,ry,flower=args
    if ground_allowed(x,y) and not near_path(x,y,.42):shrub(n,x,y,h,rx,ry,flower)
# Ivy anchored to outer arch edges and columns, not scattered over a clear door or glass surface.
def ivy_path(name,points,normal,count,spread=.14):
    points=[Vector(p) for p in points];normal=Vector(normal).normalized()
    tube('IvyVine_'+name,'JHL_Bark',points,[.020- .012*i/max(1,len(points)-1) for i in range(len(points))],5,.035)
    lens=[(points[i+1]-points[i]).length for i in range(len(points)-1)];total=sum(lens)
    for j in range(count):
        t=rng.random()*total;i=0
        while i<len(lens)-1 and t>lens[i]:t-=lens[i];i+=1
        p=points[i].lerp(points[i+1],t/max(.0001,lens[i]))
        p+=Vector((rng.uniform(-spread,spread)*(1-abs(normal.x)),rng.uniform(-spread,spread)*(1-abs(normal.y)),rng.uniform(-spread,spread)))+normal*rng.uniform(.018,.075)
        leaf('IvyLeaves_'+name,p,normal+Vector((rng.uniform(-.2,.2),rng.uniform(-.2,.2),rng.uniform(-.25,.25))),rng.uniform(.095,.16),rng.uniform(.085,.14),rng.choice(['JHL_IvyLeaf','JHL_IvyLight','JHL_IvyDark']),rng.uniform(0,math.tau))
# Front rightmost arch, perimeter radius 1.02 around the opening; leave passage free.
cx=.82;fy=-3.17
ivy_path('FrontRightPier',[(1.81,fy,.06),(1.78,fy,.52),(1.84,fy,1.03),(1.82,fy,1.52),(1.84,fy,2.03)],(0,-1,0),105,.10)
ivy_path('FrontArchArc',[(cx+1.04*cos(t),fy,2.03+1.04*sin(t)) for t in [j*pi/20 for j in range(21)]],(0,-1,0),126,.11)
ivy_path('FrontLeftShortPier',[(-.21,fy,.15),(-.24,fy,.78),(-.18,fy,1.28),(-.18,fy,1.83)],(0,-1,0),72,.09)
# West arched living window, X-facing exterior. Keep glazing centre open.
wy=2.10;wx=-6.15
ivy_path('WestWindowLower',[(wx,1.06,.05),(wx,1.05,.75),(wx,1.09,1.62),(wx,1.05,2.55)],(-1,0,0),103,.09)
ivy_path('WestWindowArch',[(wx,wy+1.035*cos(t),2.55+1.035*sin(t)) for t in [j*pi/20 for j in range(21)]],(-1,0,0),118,.08)
ivy_path('WestWindowUpperSide',[(wx,3.14,2.55),(wx,3.14,2.06),(wx,3.19,1.76)],(-1,0,0),45,.085)
# Optional subtle vine on courtyard pier, not across the moving gate.
ivy_path('CourtyardPier',[(10.74,gy-.19,.06),(10.73,gy-.19,.52),(10.74,gy-.19,1.04),(10.73,gy-.19,1.45)],(0,-1,0),55,.075)

# Mature cottonwood trees: tapered branched trunks, real root flares, lateral boughs and leaf clusters.
stage='03_Trees_and_Lawn'
def tree(tag,x,y,h,rx,base):
    z=z_g(x,y);c=Vector((x,y,z-.065))
    trunk=[c,c+Vector((-.04,.025,h*.12)),c+Vector((-.12,.04,h*.28)),c+Vector((-.04,-.04,h*.44)),c+Vector((.25,-.14,h*.61)),c+Vector((.22,-.38,h*.76))]
    radii=[base*1.14,base,base*.86,base*.68,base*.45,base*.15]
    if tag=='RearTree':
        # The existing root and lower trunk stay planted. Upper trunk leans
        # gently westward, away from the adjacent master bedroom facade.
        trunk[4].x=c.x-.30;trunk[5].x=c.x-.38
    assert tube('TreeTrunk_'+tag,'JHL_Bark',trunk,radii,16,.12),tag
    # Real buttress roots taper under ground; no loose hovering ends.
    for j in range(7):
        a=rng.uniform(0,math.tau);end=c+Vector((cos(a)*base*2.7,sin(a)*base*2.7,-.02))
        tube('TreeRoots_'+tag,'JHL_Bark',[c+Vector((0,0,.14)),c+Vector((cos(a)*base*1.4,sin(a)*base*1.4,.035)),end],[base*.28,base*.15,.025],7,.08)
    col('TreeTrunk_'+tag,(x-.03,y,z+1.30),base*1.65,base*1.65,2.6,.12)
    # Major branches deliberately sweep above porch/head height and out over lawn.
    tips=[];N=7 if h>9 else 6
    for i in range(N):
        a=i*math.tau/N+rng.uniform(-.32,.32)
        if sin(a)>.42:rise=.86 # roof-side boughs higher before extending into the yard behind the tree
        else:rise=.68+rng.uniform(.01,.13)
        root=trunk[2+i%3]
        end=c+Vector((cos(a)*rx*rng.uniform(.68,.92),sin(a)*rx*rng.uniform(.60,.88),h*rise))
        elbow=root.lerp(end,.48)+Vector((0,0,h*.10));mid=elbow.lerp(end,.68)+Vector((0,0,h*.045))
        rr=base*rng.uniform(.32,.43)
        bough_ok=tube('TreeBoughs_'+tag,'JHL_Bark',[root,elbow,mid,end],[rr,rr*.63,rr*.33,.018],11,.095)
        for k,pos in enumerate((elbow,mid,end)):
            for q in range(3):
                aa=a+rng.uniform(-1.35,1.35)
                out=Vector((cos(aa),sin(aa),rng.uniform(.35,1.1))).normalized()
                length=rx*rng.uniform(.26,.46);tip=pos+out*length
                # Branches at leaf height, no low branch obstructs the doorway.
                if tip.z<c.z+h*.52:tip.z=c.z+h*.52
                bend=pos.lerp(tip,.57)+Vector((0,0,.12))
                twig_ok=tube('TreeTwigs_'+tag,'JHL_Bark',[pos,bend,tip],[rr*.25,rr*.10,.007],7,.06,emit=bough_ok)
                for t in range(3):
                    a2=aa+rng.uniform(-1.7,1.7);vec=Vector((cos(a2),sin(a2),rng.uniform(.08,.92))).normalized()
                    leaf_tip=tip+vec*rng.uniform(.24,.75)
                    tip_ok=tube('TreeTwigs_'+tag,'JHL_Bark',[tip,leaf_tip],[.014,.003],5,.02,emit=twig_ok)
                    tips.append((leaf_tip,vec,tip_ok))
    # Top twig bundle. Place the cards in clustered terminal branch volumes for a full but naturally irregular crown.
    for i in range(17):
        a=rng.uniform(0,math.tau);rad=rng.uniform(.7,rx*.59)
        tip=c+Vector((rad*cos(a),rad*sin(a),h*rng.uniform(.83,1.035)))
        root=trunk[-1];mid=root.lerp(tip,.58)
        tip_ok=tube('TreeTwigs_'+tag,'JHL_Bark',[root,mid,tip],[.055,.021,.005],7,.05)
        tips.append((tip,(tip-mid).normalized(),tip_ok))
    per=7 if h>9 else 6
    for tip,d0,tip_ok in tips:
        for i in range(per):
            a=rng.uniform(0,math.tau);vec=Vector((cos(a),sin(a),rng.uniform(-.38,.86))).normalized()
            p=tip+Vector((rng.uniform(-.42,.42),rng.uniform(-.42,.42),rng.uniform(-.33,.55)))
            length=rng.uniform(.46,.79);width=length*rng.uniform(.48,.73)
            cluster('TreeCanopy_'+tag,p,vec,length,width,rng.randrange(4),emit=tip_ok)
    # Additional close-range small sprigs attached to terminal branch positions.
    for tip,d0,tip_ok in tips[::2]:
        for q in range(3):
            p=tip+Vector((rng.uniform(-.24,.24),rng.uniform(-.24,.24),rng.uniform(-.15,.22)))
            leaf('TreeNearLeaves_'+tag,p,Vector((rng.uniform(-1,1),rng.uniform(-1,1),rng.uniform(.3,1))),rng.uniform(.09,.13),rng.uniform(.075,.105),'JHL_IvyLeaf',rng.uniform(0,math.tau),emit=tip_ok)
tree('MainCottonwood',.66,-4.78,10.7,4.62,.45)
tree('StreetTree',8.39,-7.12,7.75,2.85,.27)
# Smaller backyard tree keeps the front architecture as hero, and provides filtered yard shade.
tree('RearTree',-9.60,10.50,6.55,1.87,.20)
print('REAR_TREE_PRUNED',rear_pruned)
# Low grassy depth around the path, lawn edges and shade; not an expensive uniform carpet of polygons.
for i in range(1900):
    x=rng.uniform(XMIN+.18,XMAX-.18);y=rng.uniform(YMIN+1.4,YMAX-.17)
    if not ground_allowed(x,y) or near_path(x,y,.04):continue
    if (x-.66)**2+(y+4.78)**2<1.0 or (x-8.39)**2+(y+7.12)**2<.40:continue
    if rng.random()<.30 and not near_path(x,y,.85):continue
    z=z_g(x,y);a=rng.uniform(0,math.tau);height=rng.uniform(.037,.095)
    for j in range(3):
        angle=a+j*2.1;dx=cos(angle);dy=sin(angle);w=rng.uniform(.008,.015)
        pz=z+height*rng.uniform(.75,1.2);lean=rng.uniform(.016,.052)
        v=[(x-dy*w,y+dx*w,z-.003),(x+dy*w,y-dx*w,z-.003),(x+dx*lean,y+dy*lean,pz)]
        geom('Lawn_Grass_Tufts',rng.choice(['JHL_GrassBlade','JHL_GrassBlade','JHL_GrassBladeLight']),v,[(0,1,2)],[(0,0),(1,0),(.5,1)])
# Local, evidence-led replacement of the earlier sparse/generic front plants.
# It runs after the old parcel generator so all unsupported rear-yard geometry
# retains its original random stream and the previous safety-pruned tree.
exec(compile((src/'screen_accuracy_planting.py').read_text(encoding='utf-8-sig'),str(src/'screen_accuracy_planting.py'),'exec'),globals())
# Finalize mesh packets preserving explicit per-face UVs and render/collision identifiers.
objects={}
for (group,name),(v,f,ms,uvs,sms) in geo_data.items():
    me=bpy.data.meshes.new(name);me.from_pydata(v,[],f);me.update()
    names=list(dict.fromkeys(ms))
    for n in names:me.materials.append(materials[n])
    uv=me.uv_layers.new(name='Surface_metres_div2')
    for pg in me.polygons:
        pg.material_index=names.index(ms[pg.index]);pg.use_smooth=sms[pg.index]
        explicit=uvs[pg.index]
        n=pg.normal;mx=max(range(3),key=lambda j:abs(n[j]));a,b=((1,2),(0,2),(0,1))[mx]
        for j,li in enumerate(pg.loop_indices):
            xyz=me.vertices[me.loops[li].vertex_index].co;uv.data[li].uv=explicit[j] if explicit is not None else (xyz[a]*.5,xyz[b]*.5)
    ob=bpy.data.objects.new(name,me);cols[group].objects.link(ob);objects[name]=ob
    if name.startswith(('COL_','MCOL_')):ob.hide_render=True;ob.display_type='WIRE'
    if name.startswith('COL_'):assert len(me.vertices)==8,(name,len(me.vertices))
# Gate parent pivot and collision proxies are in LOCAL leaf coordinates, not static world-space geometry.
door=objects[gate_root];door.location=pivot
for name,ob in objects.items():
    if name.startswith('COL_DOOR_JESSE_YARDGATE_'):ob.parent=door
for name,ang in [('HINGE_JESSE_YARDGATE',0),('SWING_JESSE_YARDGATE',pi/2)]:
    ob=bpy.data.objects.new(name,None);cols['05_Interaction_and_Collision'].objects.link(ob);ob.parent=door;ob.location=(0,0,0);ob.rotation_euler=(0,0,ang);ob.empty_display_type='ARROWS';ob.empty_display_size=.18;objects[name]=ob
# Assert the lawn collider never covers excluded footprints or the basement.
for ob in objects.values():
    if ob.type=='MESH' and ob.name=='MCOL_JesseLawn':
        for poly in ob.data.polygons:
            p=poly.center
            assert ground_allowed(p.x,p.y),(ob.name,tuple(p))
# Validate output and save editor-ready source. All scene geometry is authored here.
bpy.context.view_layer.update()
for ob in objects.values():
    if ob.type=='MESH':
        for v in ob.data.vertices:
            p=ob.matrix_world@v.co
            assert -13.6<=p.x<=23.6 and -12.1<=p.y<=15.1 and -.30<=p.z<=14.0,(ob.name,tuple(round(q,4) for q in p))
bpy.ops.object.select_all(action='DESELECT')
for ob in objects.values():ob.select_set(True)
bpy.context.view_layer.objects.active=door
bpy.ops.export_scene.fbx(filepath=str(art/'Environment.fbx'),use_selection=True,object_types={'MESH','EMPTY'},axis_forward='-Z',axis_up='Y',use_space_transform=True,bake_space_transform=False,apply_scale_options='FBX_SCALE_ALL',add_leaf_bones=False,bake_anim=False,path_mode='STRIP',embed_textures=False,use_triangles=True,mesh_smooth_type='FACE')
world=bpy.data.worlds.new('New Mexico proof sky');sc.world=world;world.use_nodes=True;world.node_tree.nodes['Background'].inputs[0].default_value=(.51,.64,.78,1);world.node_tree.nodes['Background'].inputs[1].default_value=.55
sc.render.engine='CYCLES';sc.cycles.samples=6;sc.cycles.use_denoising=True;sc.render.threads_mode='FIXED';sc.render.threads=2;sc.view_settings.view_transform='AgX';sc.render.resolution_x=1200;sc.render.resolution_y=720;sc.render.resolution_percentage=100
bpy.ops.wm.save_as_mainfile(filepath=str(src.parent/'Landscape.blend'),compress=True,relative_remap=False)
wc=sum(len(o.data.polygons) for n,o in objects.items() if o.type=='MESH' and not n.startswith(('COL_','MCOL_')))
coll=sum(1 for n in objects if n.startswith(('COL_','MCOL_')))
tri=sum(len(o.data.loop_triangles) for o in objects.values() if o.type=='MESH')
print('JESSE_LANDSCAPE_DONE',len(objects),'visual faces',wc,'collision proxies',coll,'triangles',tri,'gate hinge',pivot)
