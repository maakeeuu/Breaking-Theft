"""Walter White exterior factual revision. Blender metres X east, Y north, Z up.
Unique Walter meshes, original procedural PBR maps, precise replacement locations.
"""
from pathlib import Path
import bpy,math,random,json,struct,gzip
from mathutils import Vector
import numpy as np
from math import sin,cos,pi,sqrt
src=Path(__file__).resolve().parent
repo=src.parents[1]
art=repo/'Albuquerque/Assets/Art/WalterExterior'; tex=art/'Textures'
tex.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene
sc.unit_settings.system='METRIC';sc.unit_settings.scale_length=1
bpy.context.preferences.filepaths.save_version=0
rng=random.Random(3082010)
def linear(v):return v/12.92 if v<=.04045 else ((v+.055)/1.055)**2.4
def colour(h):return (*[linear(int(h[i:i+2],16)/255) for i in [1,3,5]],1)
def emit_png(name,arr,is_data=True):
    size=arr.shape[0]
    im=bpy.data.images.new(name,width=size,height=size,alpha=True,is_data=is_data)
    im.colorspace_settings.name='Non-Color' if is_data else 'sRGB'
    im.alpha_mode='STRAIGHT'; im.pixels.foreach_set(np.ascontiguousarray(arr,dtype='f').ravel())
    im.filepath_raw=str(tex/name);im.file_format='PNG';im.save();bpy.data.images.remove(im)
# Seamless original rounded river gravel, layered pebble silhouettes with
# gentle shoulder highlights and natural interstices; no Voronoi/paver pattern.
n=768;meters=1.52;r=np.random.default_rng(308)
palette=np.array([[.46,.44,.40],[.63,.60,.55],[.52,.50,.48],[.35,.35,.34],
                  [.69,.67,.64],[.58,.53,.45],[.42,.39,.35],[.48,.46,.43],
                  [.57,.58,.57],[.36,.40,.41],[.75,.72,.68]])
col=np.full((n,n,3),[.39,.37,.33],dtype=np.float64)
height=np.zeros((n,n),dtype=np.float64)
cover=np.zeros((n,n),dtype=np.float64)
def paint_pebble(rx,ry,top):
    cx,cy=r.integers(0,n,2);theta=r.uniform(0,2*pi);c=cos(theta);s=sin(theta)
    rad=int(max(rx,ry)*1.24)+2
    yy,xx=np.mgrid[-rad:rad+1,-rad:rad+1]
    u=(xx*c+yy*s)/rx;v=(-xx*s+yy*c)/ry
    a=np.arctan2(v,u);perturb=1+.09*sin(theta)*np.sin(3*a+theta)+.05*np.sin(a*5+theta*2)
    d=np.sqrt(u*u+v*v)/perturb
    good=d<1.;z=np.sqrt(np.clip(1-d*d,0,1))*top
    ix=(cx+xx)%n;iy=(cy+yy)%n
    keep=good&(z>height[iy,ix]+.00003)
    if not np.any(keep):return
    iy=iy[keep];ix=ix[keep];zz=z[keep];dd=d[keep]
    pigment=palette[r.integers(len(palette))]+r.uniform(-.043,.043)
    grain=r.normal(0,.022,(len(ix),1))
    # True rounded highlights and small speckles rather than opaque black grout.
    tone=.83+.20*(1-dd**2)+.04*(-u[keep]+v[keep])
    col[iy,ix]=np.clip(pigment[None,:]*tone[:,None]+grain,0,1)
    height[iy,ix]=zz;cover[iy,ix]=np.clip(1-dd**3,.3,1)
# Small gravel fills crevices; larger tumbled stones overlap the small field.
for i in range(3300):
    radius=r.uniform(3.0,7.4);paint_pebble(radius,radius*r.uniform(.58,1.10),r.uniform(.0018,.0045))
for i in range(1260):
    radius=r.uniform(10.0,23.5);paint_pebble(radius,radius*r.uniform(.62,1.08),radius/n*meters*r.uniform(.35,.68))
for i in range(115):
    radius=r.uniform(21.,30.5);paint_pebble(radius,radius*r.uniform(.65,.97),radius/n*meters*r.uniform(.40,.62))
emit_png('WHX_RiverStone_Base.png',np.dstack((col,np.ones((n,n)))),False)
# Central-difference tangent normals, periodic borders preserved.
dx=(np.roll(height,-1,1)-np.roll(height,1,1))/(2*meters/n);dy=(np.roll(height,-1,0)-np.roll(height,1,0))/(2*meters/n)
normal=np.stack((-dx,-dy,np.ones_like(dx)),axis=-1);normal/=np.linalg.norm(normal,axis=-1,keepdims=True)
emit_png('WHX_RiverStone_Normal.png',np.dstack((normal*.5+.5,np.ones((n,n)))))
emit_png('WHX_RiverStone_Mask.png',np.stack((np.zeros((n,n)),.48+.52*cover,np.zeros((n,n)),.11+.045*cover),axis=-1))
# Original tileable weathered sleeper timber. Fine horizontal grey/brown grain,
# darker weathering checks, no image source or exaggerated rust.
woodN=512
wy,wx=np.mgrid[0:woodN,0:woodN]*(2*pi/woodN)
warped=wy+.025*np.sin(wx*3)+.011*np.sin(wx*7+wy*2)
grain=.045*np.sin(warped*74)+.031*np.sin(warped*113+.21*np.sin(wx*5))+.018*np.sin(warped*231)
grain+=.035*np.sin(wy*9+wx*.0)+r.normal(0,.012,(woodN,woodN))
weather=.06*np.sin(wx*2+wy*4)+.04*np.sin(wx*5+wy*7)
checking=np.minimum(0,np.sin(warped*41+.09*np.sin(wx*11))+.91)*.27
val=grain+weather+checking
woodcol=np.stack((.46+val,.427+val,.371+val),axis=-1)
emit_png('WHX_Sleeper_Base.png',np.dstack((np.clip(woodcol,0,1),np.ones((woodN,woodN)))),False)
dwood=(np.roll(grain,-1,0)-np.roll(grain,1,0))*2
wn=np.stack((np.zeros_like(dwood),-dwood,np.ones_like(dwood)),axis=-1);wn/=np.linalg.norm(wn,axis=-1,keepdims=True)
emit_png('WHX_Sleeper_Normal.png',np.dstack((wn*.5+.5,np.ones((woodN,woodN)))))
emit_png('WHX_Sleeper_Mask.png',np.stack((np.zeros((woodN,woodN)),np.clip(.85+val,.55,1),np.zeros((woodN,woodN)),np.full((woodN,woodN),.16)),axis=-1))
# Close irregular weathered grain on the mailbox wooden post and stones are local materials.
records=[]; materials={}
def material(name,color,smooth=.14,metal=0,base='',normal='',mask='',normalScale=1,emission=0):
    name='WHX_'+name
    rec=dict(name=name,baseColor=color,metallic=metal,smoothness=smooth,normalScale=normalScale,tileX=1,tileY=1,
             baseMap='Textures/'+base if base else '',normalMap='Textures/'+normal if normal else '',maskMap='Textures/'+mask if mask else '',
             surface='opaque',alpha=1.,alphaCutoff=.32,emissionColor='#e9cf9e' if emission else '#000000',emissionIntensity=emission)
    records.append(rec);m=bpy.data.materials.new(name);m.use_nodes=True;m.diffuse_color=colour(color)
    nd=m.node_tree.nodes;lk=m.node_tree.links;bs=nd.get('Principled BSDF')
    bs.inputs['Base Color'].default_value=m.diffuse_color;bs.inputs['Metallic'].default_value=metal;bs.inputs['Roughness'].default_value=1-smooth
    if base:
        im=bpy.data.images.load(str(tex/base));im.filepath='//../../Albuquerque/Assets/Art/WalterExterior/Textures/'+base
        node=nd.new('ShaderNodeTexImage');node.image=im;lk.new(node.outputs['Color'],bs.inputs['Base Color'])
    if normal:
        im=bpy.data.images.load(str(tex/normal));im.colorspace_settings.name='Non-Color';im.filepath='//../../Albuquerque/Assets/Art/WalterExterior/Textures/'+normal
        node=nd.new('ShaderNodeTexImage');node.image=im;norm=nd.new('ShaderNodeNormalMap');norm.inputs['Strength'].default_value=normalScale
        lk.new(node.outputs['Color'],norm.inputs['Color']);lk.new(norm.outputs['Normal'],bs.inputs['Normal'])
    if emission:
        bs.inputs['Emission Color'].default_value=colour('#e9cf9e');bs.inputs['Emission Strength'].default_value=emission
    materials[name]=m;return name
river=material('RiverStone','#ffffff',.11,base='WHX_RiverStone_Base.png',normal='WHX_RiverStone_Normal.png',mask='WHX_RiverStone_Mask.png',normalScale=.8)
stones=[material('Pebble'+str(i),c,.12) for i,c in enumerate(('#898580','#9e998c','#a59f94','#686764','#b2aea7','#84776a','#786f62','#969189'))]
redstone=[material('RedStone'+str(i),c,.10) for i,c in enumerate(('#864e3b','#a56a4c','#68594d'))]
bark=[material('Bark'+str(i),c,.12) for i,c in enumerate(('#6e6253','#8a7966','#62594d'))]
greys=[material('Hedge'+str(i),c,.11) for i,c in enumerate(('#34432b','#475637','#586b3d','#303a28','#677547'))]
greens=[material('TreeLeaf'+str(i),c,.16) for i,c in enumerate(('#485634','#576744','#62764a','#758554','#3d4a36'))]
wood=[material('MailboxWood'+str(i),c,.26) for i,c in enumerate(('#6f4f3d','#584132','#89674d'))]
black=material('MailboxPaint','#333431',.25,.25)
blackedge=material('MailboxEdge','#232525',.19,.35)
red=material('Flag','#913e36',.34,.40)
galv=material('BrassSpigot','#8d805a',.48,.65)
hoserubber=material('GardenHose','#2e4933',.28)
hoseend=material('HoseCoupler','#9d8f6c',.48,.52)
brick=[material('WalkEdging'+str(i),c,.10) for i,c in enumerate(('#a46c59','#895748','#b17d66'))]
matwalk=material('PorchMat','#3d5437',.18)
stringBlack=material('StringCord','#3b3d36',.22)
stringGlow=material('StringLamp','#eee0bc',.28,emission=2.2)
stringSocket=material('StringSocket','#32372d',.19)
sleeper=material('WeatheredSleeper','#ffffff',.16,base='WHX_Sleeper_Base.png',normal='WHX_Sleeper_Normal.png',mask='WHX_Sleeper_Mask.png',normalScale=.72)
# The S5E4 birthday lights are visible only for that sequence. Current S1-S3 composition:
# do not add event-specific decorations permanently.
cols={}
for n in ('Front_Gravel','Back_Gravel','Front_Tree','Front_Planting','Front_Fittings','Back_Timber','Back_Planting','Collision','Legend'):
    c=bpy.data.collections.new(n);sc.collection.children.link(c);cols[n]=c
pack={}
def add(group,name,mat,verts,faces,uv=None,smooth=False):
    key=(group,name,mat,smooth)
    V,F,U=pack.setdefault(key,([],[],[]));off=len(V)
    V.extend([tuple(v) for v in verts]);F.extend([tuple(i+off for i in f) for f in faces])
    U.extend([tuple(u) for u in uv] if uv else [(v[0]/1.52,v[1]/1.52+v[2]/1.52) for v in verts])
def box(group,name,mat,center,dim,angle=0):
    x,y,z=center;a,b,c=[q*.5 for q in dim]
    vs=[(i*a,j*b,k*c) for k in (-1,1) for j in (-1,1) for i in (-1,1)]
    vs=[(x+u*cos(angle)-v*sin(angle),y+u*sin(angle)+v*cos(angle),z+w) for u,v,w in vs]
    add(group,name,mat,vs,[(0,2,3,1),(4,5,7,6),(0,1,5,4),(1,3,7,5),(3,2,6,7),(2,0,4,6)])
def plane(group,name,x0,x1,y0,y1,z):
    # Above old grade only one millimetre. Physically existing floor remains;
    # all rectangles are disjoint and never cover driveway/public sidewalk.
    add(group,name,river,[(x0,y0,z),(x1,y0,z),(x1,y1,z),(x0,y1,z)],[(0,1,2,3)],
        [(x0/1.52,y0/1.52),(x1/1.52,y0/1.52),(x1/1.52,y1/1.52),(x0/1.52,y1/1.52)])
def stone(group,name,mat,x,y,z,rx,ry,h,angle):
    v=[];f=[];n=7
    # closed rounded, flattened individual stone, 2 rings plus cap, varied contours.
    for j,(scale,zz) in enumerate(((.70,-.012),(1.,h*.15),(.76,h*.72))):
        for i in range(n):
            t=i*2*pi/n+(j%2)*.10;a=rx*cos(t)*scale*rng.uniform(.88,1.12);b=ry*sin(t)*scale*rng.uniform(.89,1.11)
            v.append((x+a*cos(angle)-b*sin(angle),y+a*sin(angle)+b*cos(angle),z+zz*rng.uniform(.88,1.12)))
    v.append((x+rx*.05,y-ry*.04,z+h));top=len(v)-1
    f.append(tuple(reversed(range(n))))
    for j in range(2):
        for i in range(n):a=j*n+i;b=j*n+(i+1)%n;f.append((a,b,b+n,a+n))
    for i in range(n):f.append((2*n+i,2*n+(i+1)%n,top))
    add(group,name,mat,v,f,smooth=True)
frontRects=[(-5.84,2.945,-15.645,-5.085),(2.955,4.655,-15.645,-9.225),(10.005,21.395,-15.645,-3.245)]
for num,(x0,x1,y0,y1) in enumerate(frontRects):
    plane('Front_Gravel','Ground_'+str(num),x0,x1,y0,y1,-.011)
    # PBR tile covers every inch; visible relief stones in independently batched regions.
    count=int((x1-x0)*(y1-y0)*5)
    for i in range(count):
        radius=rng.uniform(.025,.055);x=rng.uniform(x0+radius,x1-radius);y=rng.uniform(y0+radius,y1-radius)
        if (x+.76)**2+(y+10.56)**2<.22**2:continue
        stone('Front_Gravel','DETAIL_StoneField_'+str(num),rng.choice(stones),x,y,-.011,radius,radius*rng.uniform(.72,1.02),radius*rng.uniform(.35,.76),rng.uniform(0,pi))
# Existing 0.544 m elevated timber bed. Existing thin scattering stays:
# replace exposed sandy appearance with continuous gravel, not new floor physics.
plane('Back_Gravel','Raised_RiverStone',-5.586,21.136,17.201,20.326,.546)
for i in range(275):
    radius=rng.uniform(.035,.075);x=rng.uniform(-5.50+radius,21.04-radius);y=rng.uniform(17.23+radius,20.26-radius)
    stone('Back_Gravel','DETAIL_Raised_RoundedStones',rng.choice(stones),x,y,.546,radius,radius*rng.uniform(.70,1.11),radius*rng.uniform(.36,.75),rng.uniform(0,pi))
# Tree, cactus-column analogue and clipped hedge foliage: tapered branches with individually
# posed oval leaves; thick blocky canopy lobes removed. Collision only trunk and solid hedge bodies.
def tube(group,name,mat,points,radii,sides=8):
    pts=[Vector(p) for p in points];v=[];f=[];u=None
    closed=(pts[0]-pts[-1]).length<1e-5
    if closed:pts=pts[:-1];radii=radii[:-1]
    for i,p in enumerate(pts):
        d=((pts[(i+1)%len(pts)]-pts[(i-1)%len(pts)]) if closed else (pts[min(i+1,len(pts)-1)]-pts[max(i-1,0)])).normalized()
        u=d.orthogonal().normalized() if u is None else (u-d*u.dot(d)).normalized()
        if u.length<.05:u=d.orthogonal().normalized()
        w=d.cross(u)
        for j in range(sides):
            a=2*pi*j/sides;v.append(p+(u*cos(a)+w*sin(a))*radii[i])
    if not closed:f.append(tuple(reversed(range(sides))))
    for i in range(len(pts) if closed else len(pts)-1):
        for j in range(sides):
            a=i*sides+j;b=i*sides+(j+1)%sides;k=((i+1)%len(pts))*sides
            f.append((a,b,k+(j+1)%sides,k+j))
    if not closed:f.append(tuple(range(len(v)-sides,len(v))))
    add(group,name,mat,v,f,smooth=True)
def leaf(group,name,mat,p,d,length,width,roll):
    p=Vector(p);d=Vector(d).normalized();s=d.orthogonal().normalized()
    s.rotate(__import__('mathutils').Quaternion(d,roll));normal=d.cross(s)
    tip=p+d*length
    mid=p+d*(length*.47)+normal*length*.075
    v=[p,p+d*(length*.20)-s*width*.35,mid-s*width*.5,p+d*length*.77-s*width*.32,
        tip,p+d*length*.77+s*width*.32,mid+s*width*.5,p+d*length*.20+s*width*.35,mid]
    f=[(i,(i+1)%8,8) for i in range(8)]
    add(group,name,mat,v,f,smooth=True)
def leafcluster(group,name,center,rad,count,palette,length=.12,width=.058):
    p=Vector(center)
    for i in range(count):
        a=rng.uniform(0,2*pi);u=rng.uniform(-1,1);rho=rng.uniform(.23,1.)**.6
        q=sqrt(max(0,1-u*u))
        c=p+Vector((rad[0]*rho*cos(a)*q,rad[1]*rho*sin(a)*q,rad[2]*rho*u))
        d=(c-p)*.42+Vector((rng.uniform(-.28,.28),rng.uniform(-.28,.28),rng.uniform(-.21,.17)))
        if d.length<.02:d=Vector((0,1,0))
        leaf(group,name,rng.choice(palette),c,d,rng.uniform(.72,1.35)*length,rng.uniform(.7,1.25)*width,rng.uniform(-pi,pi))
# Single conspicuous slim, slightly leaning tree centered in original front island.
# Screen still shows slender trunk beneath spreading, sparse broadleaf crown.
base=Vector((-.76,-10.56,-.012))
trunk=[base,base+Vector((-.025,.01,.38)),base+Vector((.06,.02,1.29)),base+Vector((.12,.03,2.10)),base+Vector((.16,.11,3.1)),base+Vector((.25,.22,4.05)),base+Vector((.39,.31,4.98))]
tube('Front_Tree','Main_TaperedTrunk',bark[1],trunk,[.132,.112,.088,.072,.054,.03,.008],11)
for i in range(5):
    a=2*pi*i/5+.13
    tube('Front_Tree','AnchoredRootFlare',bark[i%3],[base+Vector((0,0,.13)),base+Vector((cos(a)*.14,sin(a)*.16,.025)),base+Vector((cos(a)*.28,sin(a)*.26,-.019))],[.068,.047,.009],6)
branches=[(-2.10,-.62,3.52),(-1.91,.95,4.03),(-.74,-1.76,3.87),(.98,-1.94,4.31),(2.12,-.38,4.12),(1.72,1.32,4.41),(.10,1.72,4.75),(-.87,.61,5.36)]
for i,(xx,yy,zz) in enumerate(branches):
    start=base+Vector((.06,.02,1.92+i*.22))
    end=base+Vector((xx,yy,zz))
    bent=start.lerp(end,.47)+Vector((-.05,.06,.22));tube('Front_Tree','PrimaryLimbs',bark[i%3],[start,bent,end],[.053-(i%3)*.008,.031,.009],8)
    for j in range(5):
        a=j*2.399+i*.41;stem=bent.lerp(end,rng.uniform(.32,.93))
        cap=end+Vector((cos(a)*rng.uniform(.33,.90),sin(a)*rng.uniform(.40,.93),rng.uniform(-.18,.71)))
        tube('Front_Tree','SecondaryTwigs',bark[2],[stem,stem.lerp(cap,.57)+Vector((0,0,.08)),cap],[.014,.009,.0025],5)
        for k in range(3):
            off=Vector((cos(a+k*2.1)*.28,sin(a+k*2.1)*.31,(k-1)*.14))
            endleaf=cap+off
            tube('Front_Tree','TertiaryTwigs',bark[2],[cap-off*.30,endleaf],[.005,.002],5)
            leafcluster('Front_Tree','Leaves',endleaf,(.41,.42,.29),29,greens,.139,.065)
            # S1E1 shows a substantially fuller, irregular crown with many
            # overlapping small leaves and open outer twig silhouettes.
            # Preserve the old planted shape and all downstream RNG exactly.
            saved_rng=rng.getstate()
            rng.seed(308000+i*271+j*43+k*7)
            leafcluster('Front_Tree','Leaves',endleaf,(.35,.34,.28),52,greens,.137,.063)
            leafcluster('Front_Tree','Leaves',cap.lerp(endleaf,.49),(.29,.26,.23),20,greens,.115,.057)
            rng.setstate(saved_rng)
box('Collision','COL_FrontTreeTrunk',bark[1],(-.70,-10.53,1.04),(.24,.23,2.08))
# Weathered sleeper wall, matching original S1E4 three horizontal beams and
# rounded upright braces. Retains the exact old bed collision and extent.
def sleeper_beam(cx,cy,cz):
    half_d=.0865;half_h=.0895;cut=.015
    section=[(-half_d+cut,-half_h), (half_d-cut,-half_h),(half_d,-half_h+cut),
             (half_d,half_h-cut),(half_d-cut,half_h),(-half_d+cut,half_h),(-half_d,half_h-cut),(-half_d,-half_h+cut)]
    v=[(cx+side*1.214,cy+y,cz+z) for side in (-1,1) for y,z in section]
    f=[tuple(reversed(range(8))),tuple(range(8,16))]
    for j in range(8):f.append((j,(j+1)%8,(j+1)%8+8,j+8))
    add('Back_Timber','HorizontalWeatheredSleeper',sleeper,v,f)
for i in range(11):
    x=-4.411+i*2.437
    for j in range(3):sleeper_beam(x,17.164,.092+j*.182)
    tube('Back_Timber','WeatheredRoundedPost',sleeper,[(x-1.144,17.037,.003),(x-1.144+.004,17.037,.29),(x-1.144,17.037,.617)],[.108,.104,.099],10)
# Window groups authenticated in rear shot: paired clipped shrubs on sparse
# woody stems, rather than a continuous uniform row. Locations align two real
# rear window openings at x3.775..6.225 and 7.97..9.47.
for index,(x,y,height,width,depth) in enumerate(((4.25,7.53,1.12,.65,.42),(5.74,7.57,1.06,.61,.41),(8.18,7.55,1.05,.59,.41),(9.25,7.54,1.11,.63,.41))):
    name='RearWindowClipped_'+str(index)
    for j in range(6):
        a=j*2.4+.2*index
        start=(x+.065*cos(a),y+.052*sin(a),.014)
        cap=(x+.34*width*cos(a),y+.30*depth*sin(a),height*.82)
        tube('Back_Planting',name+'_stems',bark[(j+index)%3],[start,(x+.12*cos(a),y+.08*sin(a),height*.48),cap],[.022,.013,.004],6)
    for j in range(14):
        a=j*2.4;ring=.57 if j<10 else .23
        p=(x+width*.50*ring*cos(a),y+depth*.50*ring*sin(a),height*(.73+rng.uniform(-.07,.15)))
        leafcluster('Back_Planting',name,p,(width*.27,depth*.29,height*.13),40,greys,.083,.045)
    box('Collision','COL_'+name,bark[2],(x,y,height*.54),(width*.83,depth*.89,height*.89))
# Small raised rim of existing tree bed is confirmed in S1E1 low side view.
for i in range(24):
    a=2*pi*i/24
    stone('Front_Gravel','TreeRing',rng.choice(stones),-.76+.80*cos(a),-10.56+.80*sin(a),-.009,.115,.084,.085,a)
def clipped_hedge(name,center,dim,palette,columns=False):
    x,y,z=center;w,d,h=dim
    # Shape clustered individually, with muted rounded-square crowns and small visible leaves.
    for ix in range(max(4,int(w*7))):
        xx=x+((ix+.5)/max(4,int(w*7))-.5)*w*.82
        for iy in range(max(4,int(d*7))):
            yy=y+((iy+.5)/max(4,int(d*7))-.5)*d*.82
            for iz in range(max(4,int(h*6))):
                # retain leaves at silhouette and slightly within, not opaque cube.
                if 1<ix<max(4,int(w*7))-2 and 1<iy<max(4,int(d*7))-2 and iz<max(4,int(h*6))-2 and iz>1:continue
                zz=z+h*(iz+.5)/max(4,int(h*6))
                a=(xx-x)/(w*.5);b=(yy-y)/(d*.5);c=(zz-z)/h
                if columns:
                    taper=1-.12*c
                    if a*a+b*b>taper:continue
                if c>.88 and (abs(a)+abs(b)>1.24):continue
                leafcluster('Front_Planting',name,(xx,yy,zz),(.075,.078,.073),11,palette,.061 if columns else .082,.030 if columns else .045)
                if columns:
                    # Thick narrow clipped evergreen seen at the garage jamb.
                    # Additional fine darker foliage overlaps around the slender
                    # existing stems; no movement or broadening of the proxy.
                    previous_rng=rng.getstate()
                    rng.seed(308111+ix*1777+iy*103+iz*19)
                    leafcluster('Front_Planting',name,(xx,yy,zz),(.081,.082,.086),13,palette[:4],.066,.027)
                    rng.setstate(previous_rng)
    for i in range(11 if columns else 6):
        ang=i*2.4
        o=(x+.09*cos(ang),y+.09*sin(ang),z+.025)
        top=(x+cos(ang)*w*.4,y+sin(ang)*d*.4,z+h*rng.uniform(.68,.95))
        tube('Front_Planting',name+'_stems',bark[2],[o,(x+(top[0]-x)*.43,y+(top[1]-y)*.43,z+h*.38),top],[.032,.016,.004],6)
    box('Collision','COL_'+name,bark[2],(x,y,z+h*.44),(w*.81,d*.81,h*.88))
# Street still S1/S3: low clipped greenery under large window, flanking entry,
# tall narrow column immediately right of garage. Leave other side plants in place.
clipped_hedge('UnderWindowLowHedge',(-2.44,-5.86,-.012),(1.05,.78,.67),greys)
clipped_hedge('EntryLeftClippedHedge',(2.30,-5.92,-.012),(1.10,1.30,1.12),greys)
clipped_hedge('EntryRightClippedHedge',(4.26,-5.88,0),(.66,1.20,1.12),greys)
clipped_hedge('GarageRightTallColumn',(10.46,-7.41,-.012),(.85,.76,2.66),greys,True)
# Curbed red brick edging associated specifically with entrance left hedge in
# S3E2 pizza sequence. Small rounded bricks match geometry and joint scale.
for i in range(5):
    box('Front_Fittings','EntryRedEdging',brick[i%3],(1.87+i*.225,-6.59,.055),(.218,.11,.13))
for i in range(5):
    box('Front_Fittings','EntryRedEdging',brick[(i+1)%3],(2.865,-6.54+i*.225,.055),(.11,.218,.13))
# Short dark green mat along the entrance itself in that same shot.
box('Front_Fittings','EntranceMat',matwalk,(3.63,-5.00,.009),(1.05,.76,.014))
# Wall-supported green coiled watering hose in S1 wide front still, on facade
# under left living return. Mounted hook, real nozzle and tap, not a floating ring.
hx=2.48;hy=-5.15
tube('Front_Fittings','FrontHoseHook',black,[(hx,hy+.038,.77),(hx,hy-.075,.77),(hx,hy-.09,.82)],[.018,.018,.018],7)
for i in range(3):
    points=[(hx+.225*cos(a*2*pi/36),hy-.048-i*.024,.535+.235*sin(a*2*pi/36)) for a in range(37)]
    tube('Front_Fittings','FrontCoiledHose',hoserubber,points,[.016]*len(points),8)
tube('Front_Fittings','FrontHoseLooseEnd',hoserubber,[(hx+.23,hy-.09,.55),(hx+.30,hy-.09,.42),(hx+.30,hy-.09,.16),(hx+.34,hy-.13,.06)],[.015]*4,8)
tube('Front_Fittings','HoseCoupler',hoseend,[(hx+.34,hy-.13,.06),(hx+.38,hy-.13,.06)],[.023,.022],9)
tube('Front_Fittings','FrontWaterSpigot',galv,[(hx,hy+.055,.87),(hx,hy-.035,.87),(hx,hy-.055,.83)],[.019,.021,.022],9)
tube('Front_Fittings','SpigotT',galv,[(hx-.05,hy-.035,.90),(hx+.05,hy-.035,.90)],[.011,.011],7)
# Distinct dark US-style rural mailbox at right of driveway, wood post,
# round-top shell with recessed lid, flag, handle and a small cluster of red rocks.
mx,my=10.76,-15.29
box('Front_Fittings','MailboxPost',wood[0],(mx,my,.53),(.13,.129,1.06))
for k in range(3):
    box('Front_Fittings','MailboxPostGrain',wood[1+k%2],(mx-.046+k*.046,my-.065,.52),(.008,.003,rng.uniform(.60,.94)))
box('Front_Fittings','MailboxMountBoard',wood[2],(mx,my,1.045),(.22,.40,.038))
# Cross-section rectangular lower body + half round upper roof, closed end caps.
p=[(-.139,0),(.139,0),(.139,.134)]
for i in range(1,11):
    a=i*pi/10;p.append((.139*cos(a),.134+.139*sin(a)))
n=len(p);v=[];f=[]
for yy in (-.265,.265):
    v.extend([(mx+x,my+yy,1.068+z) for x,z in p])
for i in range(n):j=(i+1)%n;f.append((i,i+n,j+n,j))
f.extend([tuple(range(n)),tuple(reversed(range(n,n*2)))])
add('Front_Fittings','MailboxRoundedShell',black,v,f,smooth=True)
# Door face separated from roof by a thin real rim, not a coplanar surface.
for i in range(n):
    j=(i+1)%n
    tube('Front_Fittings','MailboxDoorRim',blackedge,[(mx+p[i][0],my-.268,1.068+p[i][1]),(mx+p[j][0],my-.268,1.068+p[j][1])],[.006,.006],6)
tube('Front_Fittings','MailboxPull',blackedge,[(mx-.052,my-.273,1.251),(mx-.052,my-.303,1.251),(mx+.052,my-.303,1.251),(mx+.052,my-.273,1.251)],[.008]*4,6)
box('Front_Fittings','MailboxFlag',red,(mx+.145,my+.065,1.22),(.011,.09,.024))
tube('Front_Fittings','MailboxFlagHinge',blackedge,[(mx+.140,my+.09,1.194),(mx+.159,my+.09,1.194)],[.015,.015],8)
for i in range(7):
    a=i*2.4;r0=rng.uniform(.20,.42)
    stone('Front_Fittings','MailboxRedRockBase',rng.choice(redstone),mx+r0*cos(a),my+r0*sin(a),-.012,rng.uniform(.11,.20),rng.uniform(.09,.16),rng.uniform(.11,.21),a)
box('Collision','COL_MailboxPost',wood[0],(mx,my,.53),(.15,.15,1.06))
box('Collision','COL_MailboxBody',black,(mx,my,1.195),(.285,.54,.27))
# No mailbox collider on road/sidewalk: center is 0.36 m inside gravel edge and to
# right of the driveway; collision boxes remain inside the property.
# Build editable material-separated mesh groups, every face gets explicit UVs.
objects=[]
for (group,name,mat,smooth),(v,f,uv) in pack.items():
    me=bpy.data.meshes.new(name+'_'+mat);me.from_pydata(v,[],f);me.update()
    me.materials.append(materials[mat])
    if smooth:
        for poly in me.polygons:poly.use_smooth=True
    layer=me.uv_layers.new(name='UVMap')
    if mat==sleeper:
        for poly in me.polygons:
            axis=max(range(3),key=lambda j:abs(poly.normal[j]))
            for li in poly.loop_indices:
                a,b,c=me.vertices[me.loops[li].vertex_index].co
                if 'Post' in name:uv2=(c/1.10,(a if axis==1 else b)/.42)
                else:uv2=((b if axis==0 else a)/1.52,(b if axis==2 else c)/.30)
                layer.data[li].uv=uv2
    else:
        for loop in me.loops:layer.data[loop.index].uv=uv[loop.vertex_index]
    ob=bpy.data.objects.new(name+'_'+mat if not name.startswith('COL_') else name,me);cols[group].objects.link(ob)
    if group=='Collision':ob.display_type='WIRE';ob.hide_render=True
    objects.append(ob)
for name,pos in [('ANCHOR_RIGHT',(4,0,.1)),('ANCHOR_DEPTH',(0,4,.1)),('ANCHOR_UP',(0,0,2)),('ANCHOR_FRONT',(0,-5,0))]:
    a=bpy.data.objects.new(name,None);cols['Legend'].objects.link(a);a.location=pos;a.empty_display_type='ARROWS';objects.append(a)
# Export only authored revision meshes, no context baseline or render-only camera.
bpy.context.view_layer.update()
for ob in objects:ob.select_set(True)
bpy.context.view_layer.objects.active=objects[0]
bpy.ops.export_scene.fbx(filepath=str(art/'Environment.fbx'),use_selection=True,object_types={'MESH','EMPTY'},
    axis_forward='-Z',axis_up='Y',use_space_transform=True,bake_space_transform=False,apply_scale_options='FBX_SCALE_ALL',
    add_leaf_bones=False,bake_anim=False,path_mode='STRIP',embed_textures=False,use_triangles=True,mesh_smooth_type='FACE')
(art/'WalterMaterialCatalog.json').write_text(json.dumps({'version':1,'materials':records},indent=2)+'\n',encoding='utf-8')
# Readable edit source includes original asset context only as a hidden/excluded
# collection for camera alignment; the FBX was exported before creating context.
report={'objects':sum(o.type=='MESH' for o in objects),'visibleTriangles':0,'collisionProxies':0,'newMeshes':[],'anchors':4}
for ob in objects:
    if ob.type!='MESH':continue
    ob.data.calc_loop_triangles()
    if ob.name.startswith('COL_'):report['collisionProxies']+=1
    else:report['visibleTriangles']+=len(ob.data.loop_triangles)
    report['newMeshes'].append({'name':ob.name,'triangles':len(ob.data.loop_triangles),'vertices':len(ob.data.vertices)})
(src/'NativeAuthorAudit.json').write_text(json.dumps(report,indent=2)+'\n',encoding='utf-8')
world=bpy.data.worlds.new('New Mexico proof sky');sc.world=world;world.use_nodes=True
world.node_tree.nodes['Background'].inputs[0].default_value=(.51,.64,.78,1);world.node_tree.nodes['Background'].inputs[1].default_value=.55
sc.render.engine='CYCLES';sc.cycles.samples=6;sc.cycles.use_denoising=True;sc.render.threads_mode='FIXED';sc.render.threads=2
sc.view_settings.view_transform='AgX';sc.render.resolution_x=1440;sc.render.resolution_y=810
bpy.ops.wm.save_as_mainfile(filepath=str(src/'Environment.blend'),compress=True,relative_remap=False)
print('WALTER EXTERIOR',json.dumps({k:v for k,v in report.items() if k!='newMeshes'}),flush=True)
