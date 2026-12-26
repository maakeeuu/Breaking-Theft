"""Original A1A Car Wash architectural shell for Breaking Theft.
Reference period Breaking Bad S4, especially Salud, Open House and Cornered.
Rebuild: blender -b --factory-startup -t 3 --python-exit-code 7 --python SourceArt/A1ACarWash/ArchitectureBuild.py -- --preview
X is long axis, west short end -X. Y is width, public side -Y. Z up.
Metre-scale reconstruction; no downloaded geometry/material scans.
"""
import bpy, math, sys, json, random
from pathlib import Path
from mathutils import Vector
from math import sin,cos,pi,sqrt,atan2
SRC=Path(__file__).resolve().parent; REPO=SRC.parent.parent
ART=REPO/'Albuquerque'/'Assets'/'Art'/'A1ACarWash';ART.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True);sc=bpy.context.scene
sc.unit_settings.system='METRIC';sc.unit_settings.scale_length=1
def collection(n):
    c=bpy.data.collections.new(n);sc.collection.children.link(c);return c
shell=collection('01_Shell');roof=collection('02_Roof');detail=collection('03_Detail');inside=collection('04_Tunnel_and_Lobby');proxies=collection('05_Game_collision_markers');studio=collection('06_Preview_studio')
mats={}
def lin(s):return s/12.92 if s<.04045 else ((s+.055)/1.055)**2.4
def rgb(h):return tuple(lin(int(h[i:i+2],16)/255) for i in [0,2,4])
def material(n,hexcol,rough=.6,metal=0.,grain=0.,alpha=1.):
    m=bpy.data.materials.new(n);mats[n]=m;m.diffuse_color=(*rgb(hexcol),alpha)
    m.use_nodes=True;nd=m.node_tree.nodes;lk=m.node_tree.links;p=nd.get('Principled BSDF')
    p.inputs['Base Color'].default_value=(*rgb(hexcol),1);p.inputs['Roughness'].default_value=rough;p.inputs['Metallic'].default_value=metal
    if n=='CW_Glass':
        p.inputs['Transmission Weight'].default_value=.60;p.inputs['Alpha'].default_value=.46;p.inputs['IOR'].default_value=1.46
    if n in ('CW_GlassOpaqueGrey','CW_GlassSkyBlue'):
        p.inputs['Transmission Weight'].default_value=.04 if n=='CW_GlassSkyBlue' else 0.;p.inputs['Alpha'].default_value=alpha;p.inputs['IOR'].default_value=1.46
    if n=='CW_GlassFrost':
        p.inputs['Transmission Weight'].default_value=.18;p.inputs['Alpha'].default_value=.86;p.inputs['IOR'].default_value=1.46
    if grain:
        tex=nd.new('ShaderNodeTexNoise');tex.inputs['Scale'].default_value=grain;tex.inputs['Detail'].default_value=2.2
        coord=nd.new('ShaderNodeTexCoord');lk.new(coord.outputs['Object'],tex.inputs['Vector']);b=nd.new('ShaderNodeBump')
        b.inputs['Strength'].default_value=.18;b.inputs['Distance'].default_value=.012;lk.new(tex.outputs['Fac'],b.inputs['Height']);lk.new(b.outputs['Normal'],p.inputs['Normal'])
    return m
for args in [
('CW_Shingle','755c49',.91,0,85),('CW_RedBrown','683d36',.72,0,61),('CW_Concrete','ada89c',.85,0,55),
('CW_Glass','7898a2',.16,.06,0,.46),('CW_GlassFrost','89b2c5',.44,.05,0,.86),('CW_GlassOpaqueGrey','d0d0cc',.60,.03,0,.98),('CW_GlassSkyBlue','a8c4d6',.18,.03,0,.93),('CW_Frame','85888b',.4,.51),
('CW_Seal','333838',.9),('CW_Stucco','dad6c8',.88,0,62),('CW_InteriorWall','a6aa9f',.78,0,64),('CW_RoofMembrane','555452',.89,0,51),
('CW_Flashing','a0a4a4',.47,.54),('CW_Metal','788089',.43,.64),('CW_Gutter','657075',.47,.45),('CW_Tile','858d88',.55,0,70),
('CW_WhiteEnamel','e7e8dc',.36,.15),('CW_Brick','87594b',.88,0,48)]:material(*args)
# Original procedural shingle/brick preview shader. Runtime artist supplies tile PBR maps on the same UVs.
def preview_brick(n,c1,c2,mortar,w,h,gap,bump):
    m=mats[n];nd=m.node_tree.nodes;lk=m.node_tree.links;p=nd.get('Principled BSDF')
    tc=nd.new('ShaderNodeTexCoord');b=nd.new('ShaderNodeTexBrick');b.inputs['Scale'].default_value=1.
    b.inputs['Brick Width'].default_value=w;b.inputs['Row Height'].default_value=h
    b.inputs['Mortar Size'].default_value=gap;b.inputs['Mortar Smooth'].default_value=gap*.12
    b.inputs['Color1'].default_value=(*rgb(c1),1);b.inputs['Color2'].default_value=(*rgb(c2),1);b.inputs['Mortar'].default_value=(*rgb(mortar),1)
    if n=='CW_Shingle':
        b.offset=.31;b.offset_frequency=2;b.squash=1.35;b.squash_frequency=3
    lk.new(tc.outputs['UV'],b.inputs['Vector']);lk.new(b.outputs['Color'],p.inputs['Base Color'])
    d=nd.new('ShaderNodeBump');d.invert=True;d.inputs['Distance'].default_value=bump;d.inputs['Strength'].default_value=.33
    lk.new(b.outputs['Fac'],d.inputs['Height']);lk.new(d.outputs['Normal'],p.inputs['Normal'])
preview_brick('CW_Shingle','5c493a','9a8161','423328',.21,.185,.0025,.018)
preview_brick('CW_Brick','89584b','a37860','887f72',.232,.0769,.005,.009)
preview_brick('CW_InteriorWall','a4a995','cccbc2','8c938b',.4,.20,.004,.004)
batch={}
def setup(n,bevel=0,cat=shell):
    if n not in batch:batch[n]={'v':[],'f':[],'m':[],'smooth':[],'bevel':bevel,'col':cat,'origin':(0,0,0),'rot':(0,0,0)}
    return batch[n]
def poly(n,vs,fs,m,bev=0,cat=shell,smooth=False):
    a=setup(n,bev,cat);off=len(a['v']);a['v']+=list(vs);a['f'] += [tuple(off+i for i in f) for f in fs];a['m'] += [m]*len(fs);a['smooth'] += [smooth]*len(fs)
def box(n,pt,size,m,bev=0,cat=shell):
    cx,cy,cz=pt;x,y,z=[s*.5 for s in size]
    assert x>0 and y>0 and z>0,(n,size)
    vs=[(cx+dx*x,cy+dy*y,cz+dz*z) for dx,dy,dz in [(-1,-1,-1),(1,-1,-1),(1,1,-1),(-1,1,-1),(-1,-1,1),(1,-1,1),(1,1,1),(-1,1,1)]]
    poly(n,vs,[(3,2,1,0),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)],m,bev,cat)
def bar(n,a,b,w,h,m,bev=0,cat=shell):
    a,b=Vector(a),Vector(b);d=(b-a).normalized();v=d.cross(Vector((0,0,1)) if abs(d.z)<.95 else Vector((0,1,0))).normalized();k=d.cross(v).normalized();rg=[(-1,-1),(1,-1),(1,1),(-1,1)]
    vs=[tuple(p+v*w*.5*i+k*h*.5*j) for p in (a,b) for i,j in rg]
    poly(n,vs,[(3,2,1,0),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)],m,bev,cat)
def cyl(n,a,b,r,m,steps=12,cat=detail,r2=None):
    a,b=Vector(a),Vector(b);d=(b-a).normalized();v=d.cross(Vector((0,0,1)) if abs(d.z)<.9 else Vector((0,1,0))).normalized();k=d.cross(v);r2=r if r2 is None else r2
    vs=[tuple(p+rr*(v*cos(2*pi*i/steps)+k*sin(2*pi*i/steps))) for p,rr in [(a,r),(b,r2)] for i in range(steps)]
    faces=[tuple(range(steps-1,-1,-1)),tuple(range(steps,2*steps))]+[(i,(i+1)%steps,(i+1)%steps+steps,i+steps) for i in range(steps)]
    poly(n,vs,faces,m,0,cat);setup(n)['smooth'][-steps:]=[True]*steps
def prismx(n,x0,x1,yz,m,bev=0,cat=shell):
    area=sum(yz[i][0]*yz[(i+1)%len(yz)][1]-yz[(i+1)%len(yz)][0]*yz[i][1] for i in range(len(yz)))
    if area<0:yz=list(reversed(yz))
    s=len(yz);vs=[(x,y,z) for x in (x0,x1) for y,z in yz]
    faces=[tuple(range(s-1,-1,-1)),tuple(range(s,s*2))]+[(i,(i+1)%s,(i+1)%s+s,i+s) for i in range(s)]
    poly(n,vs,faces,m,bev,cat)
def col(n,p,s,rotation=(0,0,0)):
    name='COL_'+n;box(name,(0,0,0),s,'CW_Seal',cat=proxies);a=setup(name);a['origin']=p;a['rot']=rotation
def pairbox(n,pt,sz,mat,collider=None,bev=.004,cat=shell):
    box(n,pt,sz,mat,bev,cat)
    if collider:col(collider,pt,sz)
# The single stable gameplay identity pairs each authored glass mesh and its
# own exact thin collision proxy. No merged visual or broad bay behind it.
def pane(key,pt,sz,mat='CW_Glass',cat=shell,thickaxis=1):
    label='PANE_A1A_'+key
    box(label,(0,0,0),sz,mat,0,cat);setup(label)['origin']=pt
    phys=list(sz);phys[thickaxis]=max(.030,phys[thickaxis])
    col(label,pt,tuple(phys))
def panel_frame(name,pt,sz):
    col('FRAME_'+name,pt,sz)
def curved_frame_col(name,x,a,b,w=.112,depth=.144):
    dy,dz=b[0]-a[0],b[1]-a[1]
    ln=math.hypot(dy,dz)
    if ln>1e-5:
        col('FRAME_'+name,(x,(a[0]+b[0])/2,(a[1]+b[1])/2),(depth,w,ln+.016),rotation=(atan2(-dy,dz),0,0))

L=24.5; Y=6.05; E=7.0; T=5.60; eave=3.50;peak=9.30; cap=8.78
roadTop=-.04; lobbyTop=.055; laneLo=.9; laneHi=5.7; portalTop=3.38
openX=-21.65; dw=1.30
N=12; grid=[-L+2*L*i/N for i in range(N+1)]
# Foundation follows road-height along vehicle path; public lobby raised slightly
# with a low accessible threshold, not a blocking invisible floor.
pairbox('A01_Tunnel_Slab',(0,(.55+6.14)/2,roadTop-.095),(49,6.14-.55,.19),'CW_Concrete','TunnelSlab',.007,inside)
pairbox('A02_Lobby_Slab',(0,(-6.14+.55)/2,lobbyTop-.095),(49,6.69,.19),'CW_Concrete','LobbySlab',.007,inside)
# Separate smooth transition on foot at public entry, flush to existing sidewalk.
pairbox('A03_Public_Entry_Threshold',(openX,-6.075,.035),(dw+.04,.28,.039),'CW_Flashing','PublicThreshold',.004)
# Structural ceiling only over the lobby. Wash tunnel is enclosed by the new dedicated slab and stepped shutter alcoves; exterior upper glazing is retained.
pairbox('A04_Lobby_Ceiling',(0,(-6.11+.55)/2,3.535),(48.56,6.66,.15),'CW_Stucco','LobbyCeiling',.006,inside)
pairbox('A05_Central_Partition',(0,.43,1.77),(48.58,.24,3.43),'CW_InteriorWall','CentralPartition',.009,inside)
pairbox('A05_Central_Partition',(0,.44,.47),(48.58,.255,.79),'CW_Tile',None,.004,inside)
# Capped parapets and steep shingle sides: trapezoidal/transverse profile,
# continuous shallow coping over two raised longitudinal fins, NOT a peak.
sl=sqrt((E-T)**2+(peak-eave)**2)
def slope_y(z):return E-(E-T)*(z-eave)/(peak-eave)
for side,tag in [(-1,'South'),(1,'North')]:
    profile=[(side*E,eave),(side*T,peak),(side*(T-.145),peak-.017),(side*(E-.145),eave+.016)]
    prismx('A10_Steep_Shingle_Mansards',-L,L,profile,'CW_Shingle',.003,roof)
    a=atan2(side*(eave-peak),E-T)
    col('RoofSlope_'+tag,(0,side*(E+T-.145)*.5,(eave+peak)*.5),(49,sl,.145),rotation=(a,0,0))
    # Underlying eave, copper-dark flashing, dark continuous underside.
    prismx('A11_Continuous_Eave',-L-.027,L+.027,[(side*(E-.18),eave+.085),(side*(E+.035),eave+.074),(side*(E+.037),eave-.103),(side*(E-.128),eave-.125)],'CW_RedBrown',.008,roof)
    prismx('A12_Parapet_Capping',-L-.03,L+.03,[(side*(T+.042),peak-.067),(side*(T+.043),peak+.012),(side*(T-.197),peak+.012),(side*(T-.196),peak-.052)],'CW_Flashing',.005,roof)
    for j in range(14):
        x=-L+3.5*j
        box('Detail_Roof_Coping_Joints',(x,side*(T-.082),peak+.016),(.025,.25,.012),'CW_Flashing',0,detail)
    # Thin sculpted course laps on true eave bands give a physical layered
    # edge without tessellating every shingle into a large game mesh.
    rng=random.Random(44+(side>0))
    for z in [eave+.13,eave+.32]:
        yy=side*(slope_y(z)+.006);x=-L
        while x<L-.012:
            w=min(.18+rng.random()*.15,L-x)
            end=x+w-.005
            if end>x+.008:
                prismx('Detail_Shingle_Lower_Course_Edges',x,end,[(yy,z),(yy+side*.008,z+.010),(yy+side*.006,z+.044),(yy-side*.004,z+.043)],'CW_Shingle',0,detail)
            x+=w
    # Folded gutter lower hem and intermittent straps; downpipes positioned at
    # only documented-looking end/side service edges, not in the vehicle lane.
    for j in range(14):
        x0=-L+3.5*j
        prismx('A13_Roof_Gutter',x0+.003,min(x0+3.497,L),[(side*(E-.13),eave-.107),(side*(E-.06),eave-.205),(side*(E+.081),eave-.205),(side*(E+.13),eave-.10)],'CW_Gutter',.003,roof)
    for x in [-23.9,-12.3,12.3,23.9]:
        bar('A14_Drain_Returns',(x,side*(E+.04),eave-.18),(x,side*6.28,3.06),.095,.095,'CW_Gutter',.003,detail)
        bar('A14_Drain_Returns',(x,side*6.28,3.06),(x,side*6.28,.27),.091,.091,'CW_Gutter',.003,detail)
        for z in [.54,1.75,2.77]:
            box('Detail_Drain_Straps',(x,side*6.27,z),(.136,.117,.037),'CW_Flashing',0,detail)
# Lowered roof membrane across the narrow top between sign-bearing parapets.
pairbox('A15_Flat_Central_Roof',(0,0,8.71),(48.83,10.97,.16),'CW_RoofMembrane','FlatRoof',.012,roof)
for y in [-5.37,5.37]:
    prismx('A16_Cant_Flashing',-L+.10,L-.10,[(y-.10,8.79),(y+.10,8.79),(y,8.91)],'CW_Flashing',.003,roof)
for j in range(10):
    box('Detail_Membrane_Laps',(0,-4.95+j*1.10,8.794),(48.72,.026,.008),'CW_RoofMembrane',0,detail)
# Modest ventilation stacks and boxed service curbs are recessed below parapets.
for x,y in [(-16.5,-1.7),(-1.7,1.25),(13.8,-1.5)]:
    box('A17_Roof_Vent_Bases',(x,y,8.86),(1.34,.9,.13),'CW_Flashing',.009,roof)
    box('A17_Roof_Vent_Bases',(x,y,9.01),(1.18,.75,.22),'CW_Metal',.014,roof)
    box('A17_Roof_Vent_Bases',(x,y,9.155),(1.28,.87,.075),'CW_Flashing',.009,roof)
    for j in range(7):
        box('Detail_RoofVent_Louvers',(x-.46+j*.153,y-.392,9.02),(.12,.023,.08),'CW_Seal',.002,detail)
# Street-level storefronts: repeated narrow mullions set back behind the
# slanted reddish fins, masonry aprons, distinct lintels and renewal trim.
def side_window(tag,lo,hi,side):
    if hi-lo<.15:return
    g='A21_'+tag+'_Aprons';base=roadTop if side>0 else lobbyTop
    pairbox(g,((lo+hi)/2,side*(Y-.08),(.76+base)/2),(hi-lo,.20,.76-base),'CW_Brick',None,.006)
    y=side*Y
    count=max(1,round((hi-lo)/1.18))
    for j in range(count):
        a=lo+(hi-lo)*j/count;b=lo+(hi-lo)*(j+1)/count
        if b-a>.10:
            pane('SIDE_'+tag+'_%02d'%(j+1),((a+b)/2,y,1.817),(b-a-.050,.015,2.018))
        for xx in ([a,b] if j==0 else [b]):
            box('A23_Side_Window_Mullions',(xx,y,1.817),(.059,.134,2.12),'CW_Frame',.003)
            box('A24_Glazing_Rubber_Gaskets',(xx,y+side*.074,1.817),(.079,.014,2.11),'CW_Seal')
            panel_frame('SIDE_'+tag+'_MULLION_'+str(round(xx,4)),(xx,y,1.817),(.079,.15,2.12))
    for z,label in [(.778,'Sill'),(2.862,'Head')]:
        pairbox('A23_Side_Window_Mullions',((lo+hi)/2,y,z),(hi-lo,.134,.069),'CW_Frame',None,.003)
    pairbox('A25_Lower_Headwall',((lo+hi)/2,side*(Y-.065),(2.896+3.455)/2),(hi-lo,.23,3.455-2.896),'CW_Stucco',None,.003)
for side,tag in [(-1,'S'),(1,'N')]:
    for j,(a,b) in enumerate(zip(grid,grid[1:])):
        lo=a+.123;hi=b-.123
        if j==0 and side==-1:
            side_window('S00L',lo,openX-dw*.5-.07,side)
            side_window('S00R',openX+dw*.5+.07,hi,side)
        else:
            side_window(tag+str(j).zfill(2),lo,hi,side)
        for z in [2.91,3.28]:
            box('Detail_Lower_Header_Band',((lo+hi)/2,side*(Y+.066),z),(hi-lo,.026,.046),'CW_RedBrown',.001,detail)
    for j,x in enumerate(grid):
        # Slanted solid exterior support follows the mansard eave geometry.
        # Its toe is beside the recessed glazing; clear lane and door remain.
        xx=max(-L+.12,min(L-.12,x));w=.243 if 0<j<N else .235
        yz=[(side*6.01,.07),(side*6.24,.07),(side*7.07,3.48),(side*6.78,3.48)]
        prismx('A26_RedBrown_Sloping_Fins',xx-w/2,xx+w/2,yz,'CW_RedBrown',.009,shell)
        box('A27_Fin_Feet',(xx,side*6.125,.131),(.30,.30,.15),'CW_Concrete',.008)
        col('Fin_'+tag+str(j),(xx,side*6.525,1.775),(.28,.28,sqrt(.8**2+3.41**2)),rotation=(atan2(-side*.8,3.41),0,0))
        box('A28_Window_Pier',(xx,side*Y,1.78),(w,.216,3.42),'CW_RedBrown',.005)
        col('WindowPier_'+tag+str(j),(xx,side*Y,1.78),(w,.216,3.42))
# Merge only continuous OPAQUE front sill/apron/head bands; each actual
# window pane and each vertical frame remains independently represented.
# Door gap stays cut through both south bands and uses its dedicated lintel.
for side,tag in [(-1,'S'),(1,'N')]:
    base=roadTop if side>0 else lobbyTop
    spans=[(-L,L)] if side>0 else [(-L,openX-dw*.5-.07),(openX+dw*.5+.07,L)]
    for i,(l,r) in enumerate(spans):
        panel_frame('SIDE_'+tag+'_BASE_'+str(i),((l+r)/2,side*(Y-.035),(base+.8125)/2),(r-l,.24,.8125-base))
        panel_frame('SIDE_'+tag+'_CONTINUOUS_HEAD_'+str(i),((l+r)/2,side*(Y-.035),(2.8275+3.455)/2),(r-l,.24,3.455-2.8275))

# Customer entrance with independent fixed framing, transom and moving leaf.
for edge,x in [('L',openX-dw*.5-.036),('R',openX+dw*.5+.036)]:
    pairbox('A29_Entry_Frames',(x,-Y,1.48),(.073,.15,2.85),'CW_Frame','PublicJamb_'+edge,.005)
pairbox('A29_Entry_Frames',(openX,-Y,2.279),(dw+.065,.15,.082),'CW_Frame','PublicLintel',.004)
pane('PUBLIC_ENTRY_TRANSOM',(openX,-Y,2.586),(dw,.015,.526))
pairbox('A29_Entry_Frames',(openX,-Y,2.876),(dw+.07,.15,.08),'CW_Frame','PublicHeaderRail',.004)
pairbox('A25_Lower_Headwall',(openX,-Y+.06,3.18),(dw+.14,.23,.55),'CW_Stucco','PublicHeader',.004)
# Customer entry is now a fully authored working hinged door. The root
# has the real hinge pivot in its closed pose. Every moving part including
# glazing and exactly four narrow frame proxies lives under this root;
# the header, threshold, jambs and independent transom remain in the shell.
hinge=(openX-dw*.5,-Y,.074);ww=dw-.022;hh=2.152
dn='DOOR_A1A_PUBLIC_ENTRY'
parts=[('LEFT',.036,.072,hh,hh*.5),('RIGHT',ww-.036,.072,hh,hh*.5),('BOTTOM',ww*.5,ww-.144,.21,.105),('TOP',ww*.5,ww-.144,.075,hh-.0375)]
for role,u,w,h,z in parts:
    box(dn,(u,0,z),(w,.056,h),'CW_Frame',.003)
    name='FRAME_PUBLIC_LEAF_'+role
    col(name,(u,0,z),(w,.057,h))
    setup('COL_'+name)['parent']=dn
pane('PUBLIC_ENTRY_LEAF',(ww*.5,0,(.21+hh-.075)*.5),(ww-.146,.012,hh-.285),thickaxis=1)
setup('PANE_A1A_PUBLIC_ENTRY_LEAF')['parent']=dn
setup('COL_PANE_A1A_PUBLIC_ENTRY_LEAF')['parent']=dn
for s in [-1,1]:
    cyl(dn,(ww-.11,s*.092,.88),(ww-.11,s*.092,1.12),.016,'CW_Flashing',10)
    for z in [.88,1.12]:
        cyl(dn,(ww-.11,s*.022,z),(ww-.11,s*.092,z),.014,'CW_Flashing',10)
# Thin hardware avoids self intersection with the adjacent jamb in the
# closed pose. Collisions remain on the actual structural frame and glass.
setup(dn)['origin']=hinge
door_markers=[('A1A_PUBLIC_ENTRY',dn,pi*.5)]

# Short ends: large trapezoidal/rectilinear upper curtainwall with rounded
# upper corners under the shorter header, side shingle fins higher than face.
z0=3.63;zc=7.92;zt=8.58
w0=6.30;wc=5.38;radius=.76
def outerw(z):return slope_y(z)-.12
def innerw(z):
    if z<=zc:return w0+(wc-w0)*(z-z0)/(zc-z0)
    t=min(1.,max(0.,(z-zc)/(zt-zc)))
    return wc-radius+radius*sqrt(max(0.,1-t*t))
curveZ=[zc+(zt-zc)*sin(pi*.5*i/12) for i in range(1,13)]
levels=[z0,zc]+curveZ
perimeter=[(-w0,z0),(w0,z0)]+[(innerw(z),z) for z in levels[1:]]+[(-innerw(z),z) for z in reversed(levels[1:])]
def clipped(poly,axis,k,keep_min):
    out=[]
    for i,a in enumerate(poly):
        b=poly[(i+1)%len(poly)];da=a[axis]-k;db=b[axis]-k;ia=da>=-1e-8 if keep_min else da<=1e-8;ib=db>=-1e-8 if keep_min else db<=1e-8
        if ia:out.append(a)
        if ia!=ib:
            f=da/(da-db);out.append(tuple(a[j]+(b[j]-a[j])*f for j in (0,1)))
    clean=[]
    for a in out:
        if not clean or math.dist(a,clean[-1])>1e-6:clean.append(a)
    if len(clean)>2 and math.dist(clean[0],clean[-1])<1e-6:clean.pop()
    return clean
def rectangle_clip(a,b,c,d):
    p=perimeter
    for axis,k,imin in [(0,a,True),(0,b,False),(1,c,True),(1,d,False)]:
        if not p:return []
        p=clipped(p,axis,k,imin)
    return p
def area(p):return abs(sum(p[i][0]*p[(i+1)%len(p)][1]-p[(i+1)%len(p)][0]*p[i][1] for i in range(len(p)))*.5) if len(p)>2 else 0
for side,end in [(-1,'WEST'),(1,'EAST')]:
    x=side*L; xf=x-side*.022; x0=min(x-side*.20,x);x1=max(x-side*.20,x)
    # Continuous red-brown face ring. Individual strips reconstruct rounded
    # outline without using transparent/alfa tricks or overlapping pane bounds.
    for lo,hi in zip(levels,levels[1:]):
        for s in [-1,1]:
            yz=[(s*innerw(lo),lo),(s*outerw(lo),lo),(s*outerw(hi),hi),(s*innerw(hi),hi)]
            prismx('A31_Upper_End_Face_Rings',x0,x1,yz,'CW_RedBrown',0)
    for lo,hi in [(3.49,z0),(zt,cap)]:
        prismx('A31_Upper_End_Face_Rings',x0,x1,[(-outerw(lo),lo),(outerw(lo),lo),(outerw(hi),hi),(-outerw(hi),hi)],'CW_RedBrown',0)
    # A heritage aluminum storefront grid, tinted frosted blue above a
    # transparent lower band. The two upper corners use clipped real meshes.
    ygrid=[-6.4+1.28*j for j in range(11)]
    zgrid=[z0,4.78,6.70,zt]
    for j,(a,b) in enumerate(zip(ygrid,ygrid[1:])):
        for k,(lo,hi) in enumerate(zip(zgrid,zgrid[1:])):
            p=rectangle_clip(a+.032,b-.032,lo+.025,hi-.025)
            if area(p)>.0005:
                key='UPPER_'+end+'_%02d_%02d'%(j+1,k+1)
                # Checker seen identically from the exterior of either end.
                # Top-left grey, second row opposite; bottom row clear.
                outside_col=(9-j) if side<0 else j
                glazing='CW_Glass' if k==0 else ('CW_GlassOpaqueGrey' if (outside_col+2-k)%2==0 else 'CW_GlassSkyBlue')
                prismx('PANE_A1A_'+key,xf-.009,xf+.009,p,glazing,0)
                ymin=min(v[0] for v in p);ymax=max(v[0] for v in p);zmin=min(v[1] for v in p);zmax=max(v[1] for v in p)
                col('PANE_A1A_'+key,(xf,(ymin+ymax)/2,(zmin+zmax)/2),(.036,ymax-ymin,zmax-zmin))
    for y in ygrid[1:-1]:
        p=rectangle_clip(y-.031,y+.031,z0,zt)
        if area(p)>.001:
            prismx('A33_Upper_End_Mullions',xf-.065,xf+.065,p,'CW_Frame',0)
            zmin=min(v[1] for v in p);zmax=max(v[1] for v in p)
            panel_frame('UPPER_'+end+'_VERT_'+str(round(y,4)),(xf,y,(zmin+zmax)/2),(.135,.062,zmax-zmin))
    for z in zgrid[1:-1]:
        p=rectangle_clip(-8,8,z-.029,z+.029)
        if area(p)>.001:
            prismx('A33_Upper_End_Mullions',xf-.069,xf+.069,p,'CW_Frame',0)
            ymin=min(v[0] for v in p);ymax=max(v[0] for v in p)
            panel_frame('UPPER_'+end+'_HORZ_'+str(round(z,3)),(xf,(ymin+ymax)/2,z),(.14,ymax-ymin,.058))
    # Seamless curved aluminum ring instead of intersecting little bars.
    # Mitered offset contours produce a watertight analytic extrusion.
    outer=[];inner=[];count=len(perimeter)
    for i,p in enumerate(perimeter):
        p=Vector(p);pa=Vector(perimeter[(i-1)%count]);pb=Vector(perimeter[(i+1)%count])
        a=(p-pa).normalized();b=(pb-p).normalized()
        na=Vector((a.y,-a.x));nb=Vector((b.y,-b.x))
        m=(na+nb).normalized();f=.057/max(.25,m.dot(na));outer.append(tuple(p+m*f));inner.append(tuple(p-m*f))
    vs=[(xx,y,z) for xx in [xf-.073,xf+.073] for loop in [outer,inner] for y,z in loop]
    faces=[]
    for i in range(count):
        j=(i+1)%count
        faces.extend([(j,i,count+i,count+j),(2*count+i,2*count+j,3*count+j,3*count+i),
                      (i,j,2*count+j,2*count+i),(count+j,count+i,3*count+i,3*count+j)])
    poly('A34_Upper_Curtainwall_Glazing_Perimeter',vs,faces,'CW_Frame',0)
    for i,a in enumerate(perimeter):curved_frame_col('UPPER_'+end+'_PERIM_'+str(i),xf,a,perimeter[(i+1)%count])

    box('A35_End_Sill_Flashing',(xf,0,z0-.048),(.241,12.76,.09),'CW_Flashing',.005)
    # Opaque upper surround uses only narrow frame and masonry bands.
    # No box overlaps a transparent framed cell centre.
    for q,(lo1,hi1) in enumerate(zip(levels,levels[1:])):
        inner_width=max(innerw(lo1),innerw(hi1))+.060
        outside=min(outerw(lo1),outerw(hi1))
        if outside-inner_width>.012:
            for s in [-1,1]:
                col('FRAME_UPPER_'+end+'_RING_'+str(q)+'_'+str(s),(x-side*.095,s*(inner_width+outside)/2,(lo1+hi1)/2),(.19,outside-inner_width,hi1-lo1))
    for label,lo1,hi1 in [('BASE',3.49,z0-.057),('HEAD',zt+.057,cap)]:
        col('FRAME_UPPER_'+end+'_'+label,(x-side*.095,0,(lo1+hi1)/2),(.19,2*min(outerw(lo1),outerw(hi1)),hi1-lo1))
    # Lower end: brick plinths and light showroom/customer windows on south
    # half; actual raised overhead vehicle shutter on north tunnel opening.
    low=-6.05;hi=.90; yq=-.10
    for lo1,hi1 in [(low,-5.88),(yq,hi),(laneHi,6.16)]:
        pairbox('A36_End_Portal_Piers',(x-side*.10,(lo1+hi1)/2,(roadTop+portalTop)/2),(.27,hi1-lo1,portalTop-roadTop),'CW_Stucco','Portal_'+end+'_Pier_'+str(lo1),.008)
    l,r=-5.88,-.10;cy=(l+r)/2;ywid=r-l
    pairbox('A37_End_Ground_Aprons',(x-side*.10,cy,(lobbyTop+.77)/2),(.25,ywid,.77-lobbyTop),'CW_Brick','FRAME_GROUND_'+end+'_APRON',.005)
    pairbox('A37_End_Headwall',(x-side*.098,cy,3.187),(.24,ywid,.596),'CW_Stucco','FRAME_GROUND_'+end+'_HEAD',.004)
    for j in range(5):
        a=l+ywid*j/5;b=l+ywid*(j+1)/5
        pane('GROUND_'+end+'_%02d'%(j+1),(x-side*.032,(a+b)/2,1.84),(.015,b-a-.068,2.00),thickaxis=0)
        for y in ([a,b] if j==0 else [b]):
            pairbox('A39_End_Ground_Frames',(x-side*.03,y,1.84),(.125,.068,2.105),'CW_Frame','FRAME_GROUND_'+end+'_MULLION_'+str(round(y,4)),.003)
    for z in [.807,2.868]:
        pairbox('A39_End_Ground_Frames',(x-side*.036,cy,z),(.125,ywid,.069),'CW_Frame','FRAME_GROUND_'+end+'_RAIL_'+str(z),.003)
    # Actual clear 4.8×3.42m vehicle opening: jamb outside lane, lintel and
    # raised numbered door segments mounted above lane. No full-size collider.
    pairbox('A40_Portal_Lintel',(x-side*.10,(laneLo+laneHi)/2,(portalTop+3.63)/2),(.27,4.80,3.63-portalTop),'CW_RedBrown','Portal_'+end+'_Lintel',.006)
    for y in [laneLo-.071,laneHi+.071]:
        box('A41_Raised_Shutter_Guide',(x-side*.28,y,1.738),(.128,.110,3.55),'CW_Flashing',.004,inside)
        col('Portal_'+end+'_Track_'+str(y),(x-side*.28,y,1.738),(.128,.110,3.55))
        cyl('Detail_TrackAnchors',(x-side*.305,y,3.47),(x-side*.305,y,5.59),.028,'CW_Metal',12,detail)
    shutterX=x-side*.29
    # Raised eight-column sectional shutter, with actual panel frames and
    # lower translucent vision band. Window wall remains visible around it.
    for row in range(4):
        z=3.47+row*.48
        if row!=1:panel_frame('SHUTTER_'+end+'_SOLID_ROW_'+str(row),(shutterX,(laneLo+laneHi)/2,z+.23),(.074,4.80,.458))
        for j in range(8):
            y=laneLo+.30+j*.60
            if row==1:
                pane('SHUTTER_'+end+'_%02d'%(j+1),(shutterX,y,z+.23),(.022,.583,.458),'CW_GlassFrost',inside,0)
            else:
                box('A42_Raised_Shutter_Sections',(shutterX,y,z+.23),(.074,.583,.458),'CW_WhiteEnamel',.002,inside)
            if j<7:
                box('A43_Shutter_Section_Joints',(shutterX-side*.044,y+.30,z+.24),(.045,.022,.47),'CW_Frame',0,inside)
                if row==1:panel_frame('SHUTTER_'+end+'_VERT_'+str(row)+'_'+str(j),(shutterX-side*.044,y+.30,z+.24),(.045,.022,.47))
        box('A43_Shutter_Section_Joints',(shutterX,(laneLo+laneHi)/2,z+.477),(.102,4.84,.041),'CW_Frame',0,inside)
        panel_frame('SHUTTER_'+end+'_HORZ_'+str(row),(shutterX,(laneLo+laneHi)/2,z+.477),(.102,4.84,.041))
    box('A44_Raised_Shutter_RubberEdge',(shutterX,(laneLo+laneHi)/2,3.456),(.115,4.84,.039),'CW_Seal',.003,inside)
    panel_frame('SHUTTER_'+end+'_RUBBEREDGE',(shutterX,(laneLo+laneHi)/2,3.456),(.115,4.84,.039))
    # Side mount opener drums and brackets, overhead only.
    cyl('A45_Shutter_Overhead_Axle',(shutterX,laneLo-.12,5.48),(shutterX,laneHi+.12,5.48),.032,'CW_Metal',14,inside)
    for y in [laneLo-.06,laneHi+.06]:
        cyl('A45_Shutter_Overhead_Axle',(shutterX,y-.05,5.48),(shutterX,y+.05,5.48),.12,'CW_Flashing',18,inside)
# Tall tunnel framing: tall service hall is not a dark rectangular box.
# Roof purlins, braced cross sections and window daylight are visible inside.
for j,x in enumerate(grid):
    xx=max(-L+.115,min(L-.115,x))
    for s in [-1,1]:
        bar('A50_Roof_Structure',(xx,s*6.79,3.55),(xx,s*5.39,8.69),.15,.18,'CW_RedBrown',.006,inside)
        if s>0:
            box('A51_Tunnel_Columns',(xx,5.91,1.763),(.18,.19,3.39),'CW_InteriorWall',.005,inside)
            col('TunnelColumn_'+str(j),(xx,5.91,1.763),(.18,.19,3.39))
    bar('A50_Roof_Structure',(xx,-5.39,8.61),(xx,5.39,8.61),.138,.19,'CW_Metal',.006,inside)
    bar('A50_Roof_Structure',(xx,-5.25,8.51),(xx,-2.61,7.23),.075,.09,'CW_Metal',.004,inside)
    bar('A50_Roof_Structure',(xx,5.25,8.51),(xx,2.61,7.23),.075,.09,'CW_Metal',.004,inside)
    bar('A50_Roof_Structure',(xx,-2.61,7.23),(xx,2.61,7.23),.079,.09,'CW_Metal',.004,inside)
    bar('A50_Roof_Structure',(xx,-2.61,7.23),(xx,0,8.56),.055,.065,'CW_Metal',.003,inside)
    bar('A50_Roof_Structure',(xx,2.61,7.23),(xx,0,8.56),.055,.065,'CW_Metal',.003,inside)
for y in [-5.2,-2.6,0,2.6,5.2]:
    box('A52_Roof_Longitudinal_Purlins',(0,y,8.48),(48.72,.085,.12),'CW_Metal',.003,inside)
for s in [-1,1]:
    for z in [4.57,6.11,7.61]:
        box('A52_Roof_Longitudinal_Purlins',(0,s*(slope_y(z)-.20),z),(48.72,.08,.105),'CW_RedBrown',.003,inside)
# Tunnel interior facing tile/wall finishing, equipment plinth mounting rails
# and protected utility conduits are fixed against actual walls, not the lane.
box('A53_Tunnel_Wall_Kerb',(0,.564,.195),(48.4,.15,.35),'CW_Concrete',.009,inside)
box('A53_Tunnel_Wall_Kerb',(0,6.00,.195),(48.4,.16,.35),'CW_Concrete',.009,inside)
for z in [3.71,4.52]:
    cyl('A54_Utility_Trunks',(-23.6,5.86,z),(23.6,5.86,z),.046,'CW_Metal',16,inside)
    for x in grid[1:-1]:
        box('Detail_UtilityConduit_Brackets',(x,5.94,z),(.095,.12,.12),'CW_Flashing',.002,detail)
for x in [-20.25,-8.25,8.25,20.25]:
    xx=x
    box('A55_Electrical_Service_Disconnect',(xx,.565,2.29),(.34,.14,.49),'CW_Metal',.009,inside)
    box('A55_Electrical_Service_Disconnect',(xx,.648,2.30),(.30,.017,.43),'CW_WhiteEnamel',.003,inside)
    box('Detail_ServiceDisconnect_Latches',(xx+.11,.659,2.32),(.023,.026,.13),'CW_Seal',.002,detail)
    cyl('A54_Utility_Trunks',(xx,.61,2.55),(xx,.61,3.40),.021,'CW_Flashing',10,inside)
# Player-requested enclosed wash hall. A continuous structural ceiling above
# every equipment module, with a higher terminal alcove for the raised doors.
# Neither external roof, high curtainwall nor drivable lane is moved.
ceiling_spans=[(-24.46,-22.75,5.75),(-22.75,22.75,4.85),(22.75,24.46,5.75)]
for i,(a,b,underside) in enumerate(ceiling_spans):
    w=b-a;xc=(a+b)/2
    pairbox('A60_Enclosed_Tunnel_Ceiling',(xc,(.55+6.11)/2,underside+.075),(w,6.11-.55,.15),'CW_Stucco','TunnelCeiling_Span'+str(i),.004,inside)
    # A true wall above the existing lobby and roadside window headers closes
    # each side. The wall is recessed inside the old upper exterior roof.
    for side,yy,base in [('North',6.05,3.455),('Partition',.43,3.485)]:
        pairbox('A61_Tunnel_Upper_Liner',(xc,yy,(base+underside+.06)/2),(w,.23,underside+.06-base),'CW_InteriorWall','TunnelCeiling_Liner_'+side+str(i),.004,inside)
    for yy in [1.0,2.38,4.22,5.85]:
        box('A62_Ceiling_Trim_Channels',(xc,yy,underside-.014),(w,.035,.028),'CW_Frame',.002,inside)
    for j in range(1,max(2,round(w/3.5))):
        xx=a+w*j/max(2,round(w/3.5))
        box('A62_Ceiling_Trim_Channels',(xx,3.33,underside-.014),(.038,5.56,.028),'CW_Frame',.002,inside)
for x in [-22.75,22.75]:
    pairbox('A63_Shutter_Alcove_Transition',(x,3.33,(4.85+5.75)/2),(.18,5.56,.90),'CW_Stucco','TunnelCeiling_Step_'+str(x),.008,inside)
    box('A62_Ceiling_Trim_Channels',(x,3.33,4.85),(.205,5.56,.045),'CW_Frame',.003,inside)

# Fixture housings and physical mount markers; lighting built separately in
# Unity HDRP from markers, no global lighting overrides.
lightmarkers=[]
for i,x in enumerate([-22,-18,-14],1):
    y=-3.;box('A56_Lobby_Ceiling_Lights',(x,y,3.414),(1.21,.27,.11),'CW_Metal',.008,inside)
    box('A56_Lobby_Ceiling_Lights',(x,y,3.347),(1.11,.22,.038),'CW_WhiteEnamel',.003,inside)
    lightmarkers.append(('LIGHT_A1A_LOBBY_%02d'%i,(x,y,3.22)))
for i,x in enumerate([-21,-15,-9,-3,3,9,15,21],1):
    y=3.30
    cyl('A57_Tunnel_Light_Suspensions',(x,y,4.43),(x,y,4.86),.019,'CW_Metal',10,inside)
    box('A58_Tunnel_Light_Housings',(x,y,4.36),(1.15,.28,.13),'CW_Metal',.008,inside)
    box('A58_Tunnel_Light_Housings',(x,y,4.265),(1.04,.23,.069),'CW_WhiteEnamel',.006,inside)
    lightmarkers.append(('LIGHT_A1A_TUNNEL_%02d'%i,(x,y,4.18)))
# Service roof access service ladder on the far rear end. Real slender rungs
# against an opaque jamb outside the wash portal, no lane collision.
x=L+.12;y=-5.66
for yy in [y-.165,y+.165]:
    cyl('A59_Rear_Service_Ladder',(x,yy,.35),(x,yy,3.4),.024,'CW_Metal',12,detail)
for j in range(10):
    z=.44+j*.29;cyl('A59_Rear_Service_Ladder',(x,y-.165,z),(x,y+.165,z),.019,'CW_Flashing',10,detail)
# Assemble Blender meshes, material slots and metre-scaled projected UVs.
# Each projection follows true local dominant plane; slope UV V is slant distance.
objs=[]
for name,rec in batch.items():
    me=bpy.data.meshes.new(name+'_M');me.from_pydata(rec['v'],[],rec['f']);me.update()
    ob=bpy.data.objects.new(name,me);rec['col'].objects.link(ob);ob.location=rec['origin'];ob.rotation_euler=rec['rot']
    used=list(dict.fromkeys(rec['m']));ix={s:i for i,s in enumerate(used)}
    for nm in used:me.materials.append(mats[nm])
    uv=me.uv_layers.new(name='UVMap')
    for pg,ma,sm in zip(me.polygons,rec['m'],rec['smooth']):
        pg.material_index=ix[ma];pg.use_smooth=sm
        a=pg.normal;mx=max(range(3),key=lambda j:abs(a[j]))
        for li in pg.loop_indices:
            x,y,z=me.vertices[me.loops[li].vertex_index].co
            u,v=(y,z) if mx==0 else ((x,z) if mx==1 else (x,y))
            if ma=='CW_Shingle':
                u=x;v=(z-eave)*sl/(peak-eave)
            uv.data[li].uv=(u,v)
    if name.startswith('COL_'):
        ob.display_type='WIRE';ob.hide_render=True;ob['purpose']='Unity oriented box proxy, never visual'
    elif rec['bevel'] and len(me.polygons)<9000 and not name.startswith('Detail_'):
        be=ob.modifiers.new('Controlled chamfer','BEVEL');be.width=.002 if name=='A55_Electrical_Service_Disconnect' else rec['bevel'];be.segments=1;be.limit_method='ANGLE';be.angle_limit=.62;be.harden_normals=True
        wn=ob.modifiers.new('Weighted normals','WEIGHTED_NORMAL');wn.keep_sharp=True
    objs.append(ob)
byname={ob.name:ob for ob in objs}
for name,rec in batch.items():
    if rec.get('parent'):
        byname[name].parent=byname[rec['parent']]
for id,dn,angle in door_markers:
    for label,rotation in [('HINGE_',0.),('SWING_',angle)]:
        o=bpy.data.objects.new(label+id,None)
        proxies.objects.link(o);o.parent=byname[dn];o.location=(0,0,0);o.rotation_euler=(0,0,rotation)
        o.empty_display_type='PLAIN_AXES';o.empty_display_size=.18;objs.append(o)
bpy.context.view_layer.update()
def marker(n,p):

    o=bpy.data.objects.new(n,None);proxies.objects.link(o);o.location=p;o.empty_display_type='PLAIN_AXES';o.empty_display_size=.22;objs.append(o)
for n,p in [('A1A_FrontMarker',(-L,0,.1)),('A1A_RightMarker',(4,0,.1)),('A1A_DepthMarker',(0,4,.1)),('A1A_UpMarker',(0,0,3)),('A1A_TunnelWest',(-L,3.3,roadTop)),('A1A_TunnelEast',(L,3.3,roadTop)),('A1A_LobbyEntry',(openX,-Y,lobbyTop))]+lightmarkers:marker(n,p)
for o in bpy.context.selected_objects:o.select_set(False)
for o in objs:o.select_set(True)
bpy.context.view_layer.objects.active=next(o for o in objs if o.name=='A10_Steep_Shingle_Mansards')
bpy.ops.export_scene.fbx(filepath=str(ART/'Architecture.fbx'),use_selection=True,object_types={'EMPTY','MESH'},use_mesh_modifiers=True,axis_forward='-Z',axis_up='Y',use_space_transform=True,bake_space_transform=False,apply_scale_options='FBX_SCALE_ALL',add_leaf_bones=False,bake_anim=False,path_mode='AUTO',mesh_smooth_type='FACE',use_triangles=True)
# Use the material artist's actual PBR tiles in editable Blender and previews
# when the catalog is available. The runtime FBX uses the same slot names.
catfile=ART/'A1AMaterialCatalog.json'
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
        norm=image_node('normalMap',True)
        if norm:
            nm=nd.new('ShaderNodeNormalMap');nm.inputs['Strength'].default_value=row['normalScale'];lk.new(norm.outputs['Color'],nm.inputs['Color']);lk.new(nm.outputs['Normal'],p.inputs['Normal'])
        mask=image_node('maskMap',True)
        if mask:
            inv=nd.new('ShaderNodeMath');inv.operation='SUBTRACT';inv.inputs[0].default_value=1;lk.new(mask.outputs['Alpha'],inv.inputs[1]);lk.new(inv.outputs[0],p.inputs['Roughness'])
            channels=nd.new('ShaderNodeSeparateColor');lk.new(mask.outputs['Color'],channels.inputs[0]);lk.new(channels.outputs['Red'],p.inputs['Metallic'])
        if row.get('surface')=='glass':
            p.inputs['Alpha'].default_value=row['alpha']

# Preview-only stage. All exterior plates share identical resolution/exposure.
for o in objs:o.select_set(False)
sc.world=bpy.data.worlds.new('Albuquerque desert sky');sc.world.use_nodes=True;sc.world.node_tree.nodes['Background'].inputs['Color'].default_value=(.48,.61,.77,1);sc.world.node_tree.nodes['Background'].inputs['Strength'].default_value=.65
sd=bpy.data.lights.new('High desert sunshine','SUN');sd.energy=3.;sd.angle=math.radians(3.0);sd.color=(1,.90,.76)
sun=bpy.data.objects.new('STUDIO_Sun',sd);studio.objects.link(sun);sun.rotation_euler=Vector((.47,.60,-.89)).to_track_quat('-Z','Y').to_euler()
me=bpy.data.meshes.new('Studio plane (excluded from FBX)');me.from_pydata([(-160,-160,-.055),(160,-160,-.055),(160,160,-.055),(-160,160,-.055)],[],[(0,1,2,3)])
floor=bpy.data.objects.new('STUDIO_Sweep',me);studio.objects.link(floor);floor.data.materials.append(material('Preview_Aggregate','928c7e',.94,0,25))
def camera(n,eye,target,lens):
    cd=bpy.data.cameras.new(n);cam=bpy.data.objects.new(n,cd);studio.objects.link(cam);cam.location=eye;cam.rotation_euler=(Vector(target)-cam.location).to_track_quat('-Z','Y').to_euler();cd.lens=lens;return cam
cams=[camera('01_Front_West',(-54,-.55,5.3),(-20,0,4.8),39),
      camera('02_Side_South',(0,-59,6.3),(0,0,4.6),35),
      camera('03_Rear_East',(43,27,9),(16,1,4.9),32),
      camera('04_Reference_Oblique',(-46,-40,2.1),(0,-.8,4.8),34),
      camera('05_Tunnel_West',(-20.9,3.3,1.72),(12,3.3,3.35),22)]
doorcams=[camera('06_PublicEntry_Closed',(-25.26,-11.2,1.65),(-21.65,-6.02,1.35),35),camera('07_PublicEntry_Open',(-25.26,-11.2,1.65),(-21.65,-6.02,1.35),35)]
gablecams=[camera('08_Checker_Gable_West',(-50,-6.5,4.8),(-24.4,0,5.4),47),camera('09_Checker_Gable_East',(50,6.5,4.8),(24.4,0,5.4),47)]
sc.camera=cams[3];sc.render.engine='CYCLES';sc.cycles.samples=6;sc.cycles.use_denoising=True;sc.cycles.device='CPU';sc.render.threads_mode='FIXED';sc.render.threads=3
sc.render.resolution_x=1600;sc.render.resolution_y=900;sc.render.resolution_percentage=100;sc.render.image_settings.file_format='PNG';sc.render.film_transparent=False
floor.hide_set(True);sc.world.color=(.3,.3,.3)
for scr in bpy.data.screens:
    for ar in scr.areas:
        if ar.type=='VIEW_3D':
            ar.spaces.active.region_3d.view_distance=48;ar.spaces.active.region_3d.view_location=(0,0,4.8);ar.spaces.active.region_3d.view_rotation=cams[3].rotation_euler.to_quaternion();ar.spaces.active.clip_end=350;ar.spaces.active.shading.color_type='MATERIAL'
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(SRC/'A1AArchitecture.blend'),compress=True)
dg=bpy.context.evaluated_depsgraph_get();tri=verts=coll=render=0
for o in objs:
    if o.type!='MESH':continue
    if o.name.startswith('COL_'):coll+=1;continue
    ev=o.evaluated_get(dg);mesh=ev.to_mesh();mesh.calc_loop_triangles();tri+=len(mesh.loop_triangles);verts+=len(mesh.vertices);render+=1;ev.to_mesh_clear()
report=dict(renderMeshes=render,triangles=tri,vertices=verts,boxColliders=coll,metres='1 unit = 1m',shell=[49,14,9.3],portalWidth=4.8,portalHeight=portalTop-roadTop,route='X -24.5 to +24.5; Y 3.30; top floor -0.04',publicDoor=[openX,-Y,lobbyTop],lights=lightmarkers,referencePeriod='Breaking Bad S4 E03/E06/E10')
print('A1A_ARCH_METRICS '+json.dumps(report),flush=True)
if '--preview' in sys.argv or '--tunnel-preview' in sys.argv or '--entry-preview' in sys.argv or '--gable-preview' in sys.argv:
    preview=SRC/'ArchitecturePreviews';preview.mkdir(exist_ok=True)
    if '--gable-preview' in sys.argv:
        views=gablecams;sc.render.resolution_percentage=80;sc.cycles.samples=4
    elif '--entry-preview' in sys.argv:
        views=doorcams
    else:
        views=cams[-1:] if '--tunnel-preview' in sys.argv else cams
    for cam in views:
        if cam==doorcams[1]:
            byname['DOOR_A1A_PUBLIC_ENTRY'].rotation_euler.z=pi*.5;bpy.context.view_layer.update()
        sc.camera=cam;sc.render.filepath=str(preview/(cam.name+'.png'))
        if cam==cams[-1]:
            for n,p in lightmarkers:
                if 'TUNNEL' not in n:continue
                l=bpy.data.lights.new('STUDIO_'+n,'AREA');l.energy=70;l.shape='RECTANGLE';l.size=1.1;l.size_y=.24;l.color=(.92,.96,1)
                o=bpy.data.objects.new('STUDIO_'+n,l);studio.objects.link(o);o.location=p
        bpy.ops.render.render(write_still=True)
print('A1A_ARCH_DONE',flush=True)
