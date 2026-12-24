"""Saul Goodman & Associates: period strip mall shell, hand-built real-scale meshes.
Rebuild: blender -b --factory-startup --python SourceArt/SaulOffice/ArchitectureBuild.py
Optional Blender CLI arg after '--': --preview. Blender meters, X along shops, -Y faces street, +Z up.
The hero tenant intentionally has no outside portico: the classical columns are in the private study.
"""
import bpy, math, sys, os, json
from pathlib import Path
from mathutils import Vector
from math import sin,cos,pi
SRC=Path(__file__).resolve().parent
REPO=SRC.parent.parent
ART=REPO/'Albuquerque'/'Assets'/'Art'/'SaulOffice'
ART.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene
sc.unit_settings.system='METRIC'; sc.unit_settings.scale_length=1
def collection(n):
    c=bpy.data.collections.new(n); sc.collection.children.link(c); return c
arch=collection('01_Architecture'); equip=collection('02_Service_equipment'); proxies=collection('03_Unity_collision_and_orientation'); studio=collection('04_Preview_only')
mats={}
def lin(s): return s/12.92 if s<.04045 else ((s+.055)/1.055)**2.4
def mater(n,color,rough=.6,metal=0.,grain=0.,alpha=1.):
    m=bpy.data.materials.new(n); mats[n]=m; co=tuple(lin(int(color[i:i+2],16)/255) for i in [0,2,4]); m.diffuse_color=(*co,alpha); m.use_nodes=True
    nd=m.node_tree.nodes; lk=m.node_tree.links; p=nd.get('Principled BSDF'); p.inputs['Base Color'].default_value=(*co,1);p.inputs['Roughness'].default_value=rough;p.inputs['Metallic'].default_value=metal
    if n in ('ABQ_Glass','ABQ_GlassBlue'):
        p.inputs['Transmission Weight'].default_value=.48; p.inputs['Alpha'].default_value=alpha;p.inputs['IOR'].default_value=1.46
    if grain:
        tex=nd.new('ShaderNodeTexNoise');tex.inputs['Scale'].default_value=grain;tex.inputs['Detail'].default_value=2.2
        coord=nd.new('ShaderNodeTexCoord');lk.new(coord.outputs['Object'],tex.inputs['Vector'])
        b=nd.new('ShaderNodeBump');b.inputs['Strength'].default_value=.15;b.inputs['Distance'].default_value=.014;lk.new(tex.outputs['Fac'],b.inputs['Height']);lk.new(b.outputs['Normal'],p.inputs['Normal'])
    return m
for args in [
('ABQ_Stucco','cebda5',.89,0,66),('ABQ_Fascia','73897e',.70,.03,45),('ABQ_Flashing','aeb4ac',.42,.51),('ABQ_RibbedMetal','bec2b9',.44,.43),('ABQ_DarkFrame','3d483f',.36,.5),('ABQ_Glass','789184',.15,.06,0,.36),('ABQ_Slab','aaa392',.87,0,84),('ABQ_Roof','8c897e',.9,0,31),('ABQ_Equipment','a3a99b',.56,.36),('ABQ_Seal','383d3a',.82),('ABQ_Clay','a25048',.68,0,54),('ABQ_WarmMetal','897e68',.56,.45),('ABQ_Fastener','b7bab1',.33,.68),('ABQ_PanelBlue','38516a',.67,.05)]:
    mater(*args)
for args in [('ABQ_SageBrick','75927a',.82,0,45),('ABQ_Soffit','8f897e',.86,0,72),('ABQ_Downlight','f8edde',.38,0),('ABQ_KickRed','a32324',.62,0,52),('ABQ_GlassBlue','324d6a',.24,.06,0,.79),('SGP_Cream','ded5bc',.65),('SGP_Millwork','c8bda7',.56),('SGP_Woodlight','a87a4d',.72)]:mater(*args)
p=mats['ABQ_Downlight'].node_tree.nodes.get('Principled BSDF');p.inputs['Emission Color'].default_value=(1.,.89,.71,1);p.inputs['Emission Strength'].default_value=2.1
# Preview-only original painted-brick pattern. Unity uses the matching
# UV-mapped PBR textures produced by the material artist.
bm=mats['ABQ_SageBrick']; nd=bm.node_tree.nodes; lk=bm.node_tree.links
pr=nd.get('Principled BSDF'); coord=nd.new('ShaderNodeTexCoord'); brick=nd.new('ShaderNodeTexBrick')
brick.inputs['Scale'].default_value=1.;brick.inputs['Brick Width'].default_value=.25;brick.inputs['Row Height'].default_value=1/13
brick.inputs['Mortar Size'].default_value=.003;brick.inputs['Mortar Smooth'].default_value=.001
brick.inputs['Color1'].default_value=(.165,.261,.179,1);brick.inputs['Color2'].default_value=(.231,.326,.237,1);brick.inputs['Mortar'].default_value=(.134,.183,.137,1)
lk.new(coord.outputs['UV'],brick.inputs['Vector']);lk.new(brick.outputs['Color'],pr.inputs['Base Color'])
bb=nd.new('ShaderNodeBump');bb.invert=True;bb.inputs['Strength'].default_value=.27;bb.inputs['Distance'].default_value=.013
lk.new(brick.outputs['Fac'],bb.inputs['Height']);lk.new(bb.outputs['Normal'],pr.inputs['Normal'])

def norm(a): return Vector(a).normalized()
batch={}
def setup(n,bevel=.0,cat=arch):
    if n not in batch: batch[n]={'v':[],'f':[],'m':[],'smooth':[],'bev':bevel,'col':cat,'origin':(0,0,0),'rot':0}
    return batch[n]
def poly(n,vs,fs,m,bev=0,cat=arch,smooth=False):
    a=setup(n,bev,cat);off=len(a['v']);a['v']+=list(vs);a['f'] += [tuple(off+i for i in f) for f in fs];a['m'] += [m]*len(fs);a['smooth'] += [smooth]*len(fs)
def box(n,pt,size,m,bev=0,cat=arch):
    cx,cy,cz=pt;x,y,z=[s*.5 for s in size]
    vs=[(cx+dx*x,cy+dy*y,cz+dz*z) for dx,dy,dz in [(-1,-1,-1),(1,-1,-1),(1,1,-1),(-1,1,-1),(-1,-1,1),(1,-1,1),(1,1,1),(-1,1,1)]]
    poly(n,vs,[(3,2,1,0),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)],m,bev,cat)
def bar(n,a,b,w,h,m,bev=0,cat=arch):
    a,b=Vector(a),Vector(b);d=(b-a).normalized();v=d.cross(Vector((0,0,1)) if abs(d.z)<.95 else Vector((0,1,0))).normalized();k=d.cross(v).normalized();rg=[(-1,-1),(1,-1),(1,1),(-1,1)]
    vs=[tuple(p+v*w*.5*i+k*h*.5*j) for p in (a,b) for i,j in rg]
    poly(n,vs,[(3,2,1,0),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)],m,bev,cat)
def cyl(n,a,b,r,m,steps=12,cat=arch,r2=None):
    a,b=Vector(a),Vector(b);d=(b-a).normalized();v=d.cross(Vector((0,0,1)) if abs(d.z)<.9 else Vector((0,1,0))).normalized();k=d.cross(v);r2=r if r2 is None else r2
    vs=[tuple(p+rr*(v*cos(2*pi*i/steps)+k*sin(2*pi*i/steps))) for p,rr in [(a,r),(b,r2)] for i in range(steps)]
    faces=[tuple(range(steps-1,-1,-1)),tuple(range(steps,2*steps))]+[(i,(i+1)%steps,(i+1)%steps+steps,i+steps) for i in range(steps)]
    poly(n,vs,faces,m,0,cat);setup(n)['smooth'][-steps:]=[True]*steps
def prismx(n,x0,x1,yz,m,bev=.0,cat=arch):
    # CCW looking from +X: horizontal coordinate Y, vertical Z
    area=sum(yz[i][0]*yz[(i+1)%len(yz)][1]-yz[(i+1)%len(yz)][0]*yz[i][1] for i in range(len(yz)))
    if area<0: yz=list(reversed(yz))
    s=len(yz);vs=[(x,y,z) for x in (x0,x1) for y,z in yz]
    faces=[tuple(range(s-1,-1,-1)),tuple(range(s,s*2))]+[(i,(i+1)%s,(i+1)%s+s,i+s) for i in range(s)]
    poly(n,vs,faces,m,bev,cat)
def col(n,p,s,rotation=0):
    name='COL_'+n;box(name,(0,0,0),s,'ABQ_Seal',cat=proxies);a=setup(name);a['origin']=p;a['rot']=rotation
# Real shell: no front slab behind the shopfront. Low-pitch membrane with lifted parapet/coping.
box('A01_Tenant_Foundation',(0,2,-.045),(36,15,.21),'ABQ_Slab',.011)
for x in [-17.88,17.88]: 
    box('A02_Stucco_Shell',(x,2,2.50),(.24,15,4.90),'ABQ_Stucco',.012)
    col('Side_'+str(x),(x,2,2.5),(.24,15,5))
for x in [-6,6]:
    box('A03_Tenant_PartyWalls',(x,2,2.18),(.16,14.55,4.24),'ABQ_Stucco',.007)
    col('Tenant_'+str(x),(x,2,2.2),(.16,14.55,4.4))
backy=9.38
rear_doors=[-12.8,1.9,12.8]; stops=[(-17.759,rear_doors[0]-.6),(rear_doors[0]+.6,rear_doors[1]-.6),(rear_doors[1]+.6,rear_doors[2]-.6),(rear_doors[2]+.6,17.759)]
for l,r in stops: box('A02_Stucco_Shell',((l+r)/2,backy,2.50),(r-l,.24,4.90),'ABQ_Stucco',.012)
for x in rear_doors: box('A02_Stucco_Shell',(x,backy,3.727),(1.2,.24,2.446),'ABQ_Stucco',.012)
col('Rear',(0,backy,2.46),(36,.24,4.92))
col('Floor',(0,2,-.04),(36,15,.2))
box('A04_Cold_Roof_Deck',(0,2,4.44),(35.74,14.73,.14),'ABQ_Roof',.013);col('Roof',(0,2,4.44),(35.74,14.73,.14))
# Segmented pressed-metal coping with low drips, stops at expansion pockets.
for x0,x1,front in [(-17.759,-6,True),(-6,6,True),(6,17.759,True)]:
    cx=(x0+x1)/2;box('A05_Painted_Parapet',(cx,-5.385,4.21),(x1-x0-.015,.23,1.47),'ABQ_Fascia',.008)
    for x in [x0+.025,x1-.025]:box('A06_Fascia_Folds',(x,-5.515,4.32),(.040,.034,1.22),'ABQ_Flashing',.003)
for y in [-5.4,9.38]:
    for i in range(12):
        l=-18+3*i;box('A07_Parapet_Capping',(l+1.50,y,4.967),(2.994,.329,.065),'ABQ_Flashing',.009)
        for side in (-1,1):box('A07_Parapet_Capping',(l+1.50,y+side*.151,4.925),(2.994,.029,.052),'ABQ_Flashing',.003)
        box('A07_Parapet_Capping',(l+.022,y,5.004),(.044,.336,.014),'ABQ_Fastener',.002)
for x in [-17.88,17.88]:
    for j in range(5):box('A07_Parapet_Capping',(x,-3.99+3*j,4.965),(.334,2.995,.073),'ABQ_Flashing',.008)
# Street shopfront; mullions have visible EPDM seals and snap-on bar caps; inset glass.
# The pane key is stable across re-export; its matching COL_PANE_... is the
# only collider occupying the transparent aperture. All dimensions in metres.
def glass(key,pt,size,parent=None,hinge=None,mat='ABQ_Glass'):
    n='PANE_'+key
    centre=Vector(pt)
    if parent:
        ob=Vector(hinge or (0,0,0)); box(n,pt,size,mat)
        setup(n)['origin']=(0,0,0);setup(n)['parent']=parent
        col('PANE_'+key,pt,(size[0],.025,size[2]))
        setup('COL_PANE_'+key)['parent']=parent
    else:
        box(n,(0,0,0),size,mat)
        setup(n)['origin']=pt
        col('PANE_'+key,pt,(size[0],.025,size[2]))
def opaque_col(n,pt,size,parent=None):
    col(n,pt,size)
    if parent:setup('COL_'+n)['parent']=parent
door_markers=[]
def hero_storefront(door,dw):
    # Approved user photo: left entry, one narrow sidelight and five full-height
    # windows to its right. No fictitious horizontal transom through these windows.
    # Stable pane and print IDs R01..R06 use the historical LOW suffix for the
    # one real pane in each vertical opening; ENTRY_TOP remains a separate transom.
    btm=.74; upper=2.92
    boundaries=[-4.184,-3.584,-1.9152,-.2464,1.4224,3.0912,4.76]
    for i,(l,r) in enumerate(zip(boundaries,boundaries[1:])):
        bay='SAUL_R'+str(i+1).zfill(2);xc=(l+r)/2
        box('A10_Hero_Red_KickPanels',(xc,-5.39,(btm+.065)/2),(r-l-.014,.222,btm-.065),'ABQ_KickRed',.006)
        opaque_col('FRAME_'+bay+'_KICK',(xc,-5.39,(btm+.065)/2),(r-l,.222,btm-.065))
        box('A11_Aluminum_Extrusions',(xc,-5.505,btm+.019),(r-l,.106,.045),'ABQ_Flashing',.003)
        opaque_col('FRAME_'+bay+'_SILL',(xc,-5.505,btm+.019),(r-l,.118,.061))
        z0,z1=.786,2.883
        glass(bay+'_LOW',(xc,-5.505,(z1+z0)/2),(r-l-.070,.009,z1-z0),mat='ABQ_GlassBlue' if i==0 else 'ABQ_Glass')
        box('A11_Aluminum_Extrusions',(xc,-5.50,upper),(r-l,.102,.049),'ABQ_Flashing',.003)
        box('A13_EPDM_Glazing_Beads',(xc,-5.548,upper),(r-l-.03,.010,.060),'ABQ_Seal')
        opaque_col('FRAME_'+bay+'_HEAD',(xc,-5.50,upper),(r-l,.122,.074))
        for j,xx in ([(0,l),(1,r)] if i==0 else [(i+1,r)]):
            # Photo has continuous vertical silver mullions to the ground
            # around the red kick panels, not a featureless sheet beneath them.
            base=.073
            box('A11_Aluminum_Extrusions',(xx,-5.50,(base+upper)/2),(.067,.139,upper-base+.047),'ABQ_Flashing',.004)
            box('A13_EPDM_Glazing_Beads',(xx,-5.548,(btm+upper)/2),(.075,.019,upper-btm+.047),'ABQ_Seal')
            box('A14_Mullion_Covers',(xx,-5.574,(base+upper)/2),(.045,.022,upper-base+.047),'ABQ_Flashing',.002)
            opaque_col('FRAME_SAUL_R_MULLION'+str(j),(xx,-5.50,(base+upper)/2),(.078,.171,upper-base+.047))
        box('A15_Head_Stucco_Infill',(xc,-5.39,3.235),(r-l,.22,.585),'ABQ_Fascia',.004)
    # Opaque sage-painted brick return and pier: genuinely solid masonry on
    # both faces, matching the old shell depth and not blocking any pane.
    for side,l,r in [('LEFT',-5.89,door-dw*.5-.07),('RIGHT',boundaries[-1],5.89)]:
        xc=(l+r)/2; z0,z1=.065,3.5275
        box('A18_Hero_Sage_Brick_Piers',(xc,-5.39,(z0+z1)/2),(r-l,.24,z1-z0),'ABQ_SageBrick',.004)
        opaque_col('FRAME_SAUL_BRICK_'+side,(xc,-5.39,(z0+z1)/2),(r-l,.24,z1-z0))

def shop(a,b,door,dw,hero,tag):
    upper=2.92;mid=2.31
    if hero:
        hero_storefront(door,dw)
    else:
        for side,(l,r) in enumerate([(a,door-dw*.5-.066),(door+dw*.5+.066,b)]):
            btm=(.74 if side==0 else .238) if hero else .37
            k=3 if hero else max(2,round((r-l)/1.78))
            sw='L' if side==0 else 'R'
            face='ABQ_Clay' if ((hero and side==0) or (tag=='WEST' and side==0)) else 'ABQ_Fascia'
            box('A10_Spandreled_Kickwalls',((l+r)/2,-5.39,(btm+.065)/2),(r-l,.222,btm-.065),face,.007)
            opaque_col('FRAME_'+tag+'_'+sw+'_KICK',((l+r)/2,-5.39,(btm+.065)/2),(r-l,.222,btm-.065))
            box('A11_Aluminum_Extrusions',((l+r)/2,-5.505,btm+.019),(r-l,.106,.045),'ABQ_Flashing',.003)
            opaque_col('FRAME_'+tag+'_'+sw+'_SILL',((l+r)/2,-5.505,btm+.019),(r-l,.118,.061))
            for i in range(k):
                lo=l+(r-l)*i/k;hi=l+(r-l)*(i+1)/k
                bay=tag+'_'+sw+str(i+1).zfill(2)
                for row,z0,z1 in [('LOW',btm+.046,mid-.037),('TOP',mid+.037,upper-.037)]:
                    glass(bay+'_'+row,((lo+hi)/2,-5.505,(z1+z0)/2),(hi-lo-.070,.009,z1-z0))
                for rail,z in [('MID',mid),('HEAD',upper)]:
                    box('A11_Aluminum_Extrusions',((lo+hi)/2,-5.50,z),(hi-lo,.102,.049),'ABQ_DarkFrame',.003)
                    box('A13_EPDM_Glazing_Beads',((lo+hi)/2,-5.548,z),(hi-lo-.03,.010,.060),'ABQ_Seal')
                    opaque_col('FRAME_'+bay+'_'+rail,((lo+hi)/2,-5.50,z),(hi-lo,.122,.074))
                for j,xx in (([(0,lo),(1,hi)]) if i==0 else [(i+1,hi)]):
                    box('A11_Aluminum_Extrusions',(xx,-5.50,(btm+upper)/2),(.049,.139,upper-btm+.047),'ABQ_DarkFrame',.004)
                    box('A13_EPDM_Glazing_Beads',(xx,-5.548,(btm+upper)/2),(.075,.019,upper-btm+.047),'ABQ_Seal')
                    box('A14_Mullion_Covers',(xx,-5.574,(btm+upper)/2),(.037,.022,upper-btm+.047),'ABQ_Flashing',.002)
                    opaque_col('FRAME_'+tag+'_'+sw+'_MULLION'+str(j), (xx,-5.50,(btm+upper)/2),(.078,.171,upper-btm+.047))
            box('A15_Head_Stucco_Infill',((l+r)/2,-5.39,3.235),(r-l,.22,.585),'ABQ_Fascia',.004)
    head='A11_Aluminum_Extrusions';frame='ABQ_Flashing' if hero else 'ABQ_DarkFrame'
    for edge,xx in [('LEFT',door-dw*.5-.036),('RIGHT',door+dw*.5+.036)]:
        box(head,(xx,-5.50,1.49),(.07,.14,2.86),frame,.005)
        opaque_col('FRAME_'+tag+'_ENTRY_JAMB_'+edge,(xx,-5.50,1.49),(.07,.14,2.86))
    box(head,(door,-5.50,2.315),(dw+.056,.14,.075),frame,.005)
    opaque_col('FRAME_'+tag+'_ENTRY_LINTEL',(door,-5.50,2.315),(dw+.056,.14,.075))
    glass(tag+'_ENTRY_TOP',(door,-5.505,2.613),(dw,.010,.526),mat='ABQ_GlassBlue' if hero else 'ABQ_Glass')
    box(head,(door,-5.50,upper),(dw+.06,.14,.055),frame,.004)
    opaque_col('FRAME_'+tag+'_ENTRY_HEAD',(door,-5.50,upper),(dw+.06,.14,.074))
    box('A15_Head_Stucco_Infill',(door,-5.39,3.235),(dw+.14,.22,.585),'ABQ_Fascia',.004)
    box('A16_Accessible_Threshold',(door,-5.51,.0715),(dw+.08,.261,.027),'ABQ_Flashing',.004)
    opaque_col('FRAME_'+tag+'_THRESHOLD',(door,-5.51,.0715),(dw+.08,.261,.027))
    dn='DOOR_'+tag+'_ENTRY' if hero else 'A17_'+tag+'_EntryLeaf';ww=dw-.022;hh=2.204
    pos=(door-dw*.5,-5.50,.085)
    pieces=[('LEFT',(.037,0,hh*.5),(.074,.052,hh),frame),
            ('RIGHT',(ww-.037,0,hh*.5),(.074,.052,hh),frame),
            ('BOTTOM',(ww*.5,0,.11),(ww-.146,.052,.22),'ABQ_Flashing'),
            ('TOP',(ww*.5,0,hh-.045),(ww-.146,.052,.09),frame)]
    def wpt(pt):return tuple(Vector(pos)+Vector(pt))
    for role,pt,sz,mat in pieces:
        box(dn,pt,sz,mat,.004)
        if hero:
            opaque_col('DOOR_'+tag+'_ENTRY_'+role,pt,sz,parent=dn)
        else:
            opaque_col('DECOR_'+tag+'_ENTRY_'+role,wpt(pt),sz)
    pane_pt=(ww*.5,0,(.22+hh-.09)*.5)
    pane_sz=(ww-.147,.009,hh-.31)
    if hero:
        glass(tag+'_ENTRY_LEAF',pane_pt,pane_sz,parent=dn)
        door_markers.append((tag+'_ENTRY',dn,pi*.5))
        # Door-mounted Venetian blinds follow the actual hinged leaf, never
        # join its breakable glazing or create an invisible glass blocker.
        n='A17_Saul_Entry_Blinds'
        box(n,(ww*.5,.062,hh-.105),(ww-.204,.050,.050),'SGP_Millwork',.003)
        box(n,(ww*.5,.062,.247),(ww-.204,.047,.034),'SGP_Millwork',.003)
        for j in range(34):
            z=hh-.15-j*.053
            a=math.radians(16); yc=.063
            section=[(yc+u*cos(a)-v*sin(a),z+u*sin(a)+v*cos(a)) for u,v in [(-.022,-.003),(.022,-.003),(.022,.003),(-.022,.003)]]
            prismx(n,.105,ww-.105,section,'SGP_Cream',0)
        for x in [.19,ww-.19]:
            cyl(n,(x,.046,.255),(x,.046,hh-.126),.0025,'SGP_Woodlight',6)
        setup(n)['origin']=(0,0,0);setup(n)['parent']=dn

    else:
        glass(tag+'_ENTRY_LEAF',wpt(pane_pt),pane_sz)
    for s in (-1,1):
        for z in [.87,1.09]:cyl(dn,(ww-.092,s*.035,z),(ww-.092,s*.096,z),.014,'ABQ_Fastener',10)
        cyl(dn,(ww-.092,s*.096,.87),(ww-.092,s*.096,1.09),.016,'ABQ_Fastener',12)
    box(dn,(.125,.051,hh-.075),(.17,.067,.067),'ABQ_Equipment',.007)
    rec=setup(dn);rec['origin']=pos;rec['rot']=0.0
shop(-17.72,-6.11,-9.6,1.05,False,'WEST');shop(-5.89,5.89,-4.88,1.26,True,'SAUL');shop(6.11,17.72,14.15,1.05,False,'EAST')
# Only opaque head-wall collision; never fill a window/door opening below its rail.
opaque_col('FRONT_HEAD_WALL',(0,-5.39,(2.957+4.945)*.5),(35.52,.23,4.945-2.957))
for j,x in enumerate([-17.85,-6,6,17.85]):
    box('A18_Tenant_Pier',(x,-5.47,1.814),(.23,.33,3.50),'ABQ_Fascia',.014)
    box('A18_Tenant_Pier',(x,-5.57,.196),(.28,.29,.26),'ABQ_Slab',.01)
    opaque_col('FRAME_PIER'+str(j),(x,-5.47,1.814),(.23,.33,3.50))
    opaque_col('FRAME_PIER_BASE'+str(j),(x,-5.57,.196),(.28,.29,.26))

# Blank neighboring storefronts have scale / local life without inventing trademarked graphics.
for l,r in [(-17.65,-10.25),(6.22,13.50),(14.78,17.65)]:
    count=round((r-l)/1.55)
    for k in range(count):
        xx=l+(r-l)*(k+.5)/count;ww=(r-l)/count-.07
        box('A19_Neighbor_ShadeCassettes',(xx,-5.26,2.78),(ww,.090,.095),'ABQ_Equipment',.005)
        # closed/slightly differing heights to avoid tiled look.
        drop=16+((k*7+count)%7)
        for i in range(drop):box('A19_Neighbor_Blind_Slats',(xx,-5.25,2.68-.078*i),(ww,.055,.039),'ABQ_WarmMetal',.001)
# Shed canopy metal is profiled, not a flat white awning texture: mesh profiles in cross section
# run continuously along the sloped pan with staggered standing seams, rolled drip, closure and brackets.
yA,zA=-7.65,3.30;yB,zB=-5.445,4.04
slope=(zB-zA)/(yB-yA)
def ez(y):return zA+slope*(y-yA)
prismx('A20_Canopy_Liner',-18.0,18.0,[(yA,zA-.09),(yB,zB-.09),(yB,zB-.017),(yA,zA-.017)],'ABQ_RibbedMetal',.006)
# Build skin as continuous folded sheet profile across full piece (cap section end faces only).
for sheet in range(30):
    x0=-18+1.2*sheet;samples=[(0.,0.)]
    for j in range(5):
        d=.24*j
        samples.extend([(d+.034,0.),(d+.052,.034),(d+.077,.034),(d+.094,0.),(d+.214,0.),(d+.219,.007),(d+.228,.007),(d+.233,0.)])
    samples.append((1.196,0.));s=len(samples)
    vs=[(x0+x,yA,zA+dz) for x,dz in samples]+[(x0+x,yB,zB+dz) for x,dz in samples];fs=[(i,i+1,s+i+1,s+i) for i in range(s-1)]
    poly('A21_Folded_Slope_Sheets',vs,fs,'ABQ_RibbedMetal')
    # tall roll joints raised by about 3cm, sheet overlap under them
    bar('A22_Canopy_Roll_Seams',(x0+.004,yA,zA+.022),(x0+.004,yB,zB+.022),.025,.032,'ABQ_Flashing',.003)
    for yy in [-7.56,-6.55,-5.56]:cyl('A23_Roofing_Fasteners',(x0+.055,yy,ez(yy)+.033),(x0+.055,yy,ez(yy)+.041),.011,'ABQ_Fastener',8)
for i in range(12):
    l=-18+3*i
    prismx('A24_Formed_Drip_Edge',l+.003,l+2.996,[(yA-.041,zA+.022),(yA+.073,zA+.035),(yA+.088,zA+.004),(yA-.014,zA-.037),(yA-.02,zA-.133),(yA-.062,zA-.14),(yA-.063,zA-.015)],'ABQ_Flashing',.002)
    prismx('A24_Formed_Drip_Edge',l+.005,l+2.995,[(-5.41,4.016),(-5.422,4.146),(-5.488,4.146),(-5.488,4.062),(-5.598,4.028),(-5.587,4.008)],'ABQ_Flashing',.003)
for x in [-17.96,17.96]:
    bar('A24_Formed_Drip_Edge',(x,yA-.026,zA-.054),(x,yB,zB-.054),.091,.192,'ABQ_Flashing',.006)
for xx in [-17.78,-15,-12,-9,-6,-3,0,3,6,9,12,15,17.78]:
    bar('A25_Hollow_Canopy_Rafters',(xx,yA+.085,zA-.112),(xx,yB-.025,zB-.112),.054,.097,'ABQ_Equipment',.007)
    # commercial steel knee brackets / gusset plates, installed above shop head.
    for xq in [xx-.027, xx+.027]:
        prismx('A26_Knee_Brackets',xq-.004,xq+.004,[(-5.52,3.36),(-5.52,3.83),(-6.19,3.59)],'ABQ_WarmMetal',.002)
    bar('A26_Knee_Brackets',(xx,-5.55,3.40),(xx,-6.33,3.66),.043,.05,'ABQ_Equipment',.003)
    box('A26_Knee_Brackets',(xx,-5.54,3.60),(.139,.052,.57),'ABQ_DarkFrame',.005)
# Retain the adjacent shop battens. Hero canopy in the approved reference has
# a warmly textured soffit, with four circular recessed opal lamps.
for seg in range(6):
    l=seg*6-18; x=l+3
    if -6 < x < 6:continue
    box('A27_Canopy_Light_Battens',(x,-6.18,3.646),(1.24,.125,.061),'ABQ_Equipment',.009)
    box('A27_Canopy_Light_Battens',(x,-6.18,3.603),(1.13,.098,.039),'ABQ_Flashing',.008)
ya,yb=-7.605,-5.445
prismx('A27_Saul_Soffit',-6,6,[(ya,ez(ya)-.111),(yb,ez(yb)-.111),(yb,ez(yb)-.088),(ya,ez(ya)-.088)],'ABQ_Soffit',.002)
downlight_markers=[]
for j,x in enumerate([-4.8,-1.7,1.4,4.5],1):
    y=-6.18
    cyl('A27_Saul_Downlight_Rims',(x,y,3.657),(x,y,3.701),.192,'ABQ_DarkFrame',28)
    cyl('A27_Saul_Downlight_Rims',(x,y,3.642),(x,y,3.659),.183,'ABQ_Flashing',28)
    cyl('A27_Saul_Downlight_Opal',(x,y,3.635),(x,y,3.651),.153,'ABQ_Downlight',28)
    downlight_markers.append(('LIGHT_SAUL_DOWN_%02d'%j,(x,y,3.63)))
# Two thin front end piers and one tenant division support; never block door.
for x in [-17.86,-6.0,6.0,17.86]:
    box('A28_Canopy_End_Posts',(x,-7.42,1.66),(.101,.104,3.19),'ABQ_Fascia',.008)
    box('A28_Canopy_End_Posts',(x,-7.42,.101),(.17,.17,.078),'ABQ_Equipment',.006)
    col('CanopyPost_'+str(x),(x,-7.42,1.66),(.111,.111,3.22))
# WALL details: formed jambs and closers across service lane, angled storm hood, hinge sets.
for side,x in enumerate(rear_doors):
    z0=.073; hh=2.20
    g='A30_Rear_Service_Entries';box(g,(x,9.455,z0+hh*.5),(1.087,.076,hh),'ABQ_Fascia',.015)
    for xx in [x-.567,x+.567]:box(g,(xx,9.485,1.176),(.073,.119,2.214),'ABQ_Flashing',.005)
    box(g,(x,9.481,2.304),(1.206,.119,.084),'ABQ_Flashing',.005);box(g,(x,9.477,2.426),(1.20,.17,.166),'ABQ_Stucco',.006)
    box(g,(x,9.567,.075),(1.435,.285,.051),'ABQ_Slab',.011)
    prismx(g,x-.73,x+.73,[(9.48,2.565),(9.48,2.61),(10.012,2.516),(10.014,2.437),(9.97,2.443),(9.97,2.465)],'ABQ_Flashing',.004)
    for zz in [.32,1.08,1.91]:
        cyl(g,(x-.51,9.52,zz),(x-.51,9.52,zz+.092),.012,'ABQ_Fastener',10)
    cyl(g,(x+.413,9.498,1.06),(x+.413,9.552,1.06),.04,'ABQ_Seal',16)
    cyl(g,(x+.42,9.552,1.06),(x+.288,9.552,1.06),.017,'ABQ_Fastener',12)
    box(g,(x-.402,9.503,2.09),(.22,.047,.09),'ABQ_Equipment',.004)
    # weathered push plate
    box(g,(x+.41,9.500,.94),(.112,.007,.41),'ABQ_WarmMetal',.004)
    # Rear louvered intake to right of each door.
    xx=x+1.67
    box('A31_Louver_Registers',(xx,9.505,2.55),(.8,.082,.64),'ABQ_DarkFrame',.006)
    for j in range(9):prismx('A31_Louver_Registers',xx-.367,xx+.367,[(9.524,2.276+j*.069),(9.579,2.246+j*.069),(9.587,2.259+j*.069),(9.532,2.288+j*.069)],'ABQ_Equipment',.002)
    # A wet-rated wall pack - small shield at rear, no realtime lights.
    xx=x-.94;box('A32_WallPack',(xx,9.538,2.42),(.18,.13,.255),'ABQ_DarkFrame',.012)
    prismx('A32_WallPack',xx-.104,xx+.104,[(9.565,2.30),(9.706,2.338),(9.706,2.405),(9.565,2.49)],'ABQ_Flashing',.009)
    box('A32_WallPack',(xx,9.63,2.445),(.232,.211,.078),'ABQ_WarmMetal',.008)
# Positive side street facade includes shallow panel control reveals and scupper returns.
for xx in [-18.008,18.008]:
    for j in range(1,5):box('A33_Stucco_Control_Joints',(xx,-5.5+3*j,2.49),(.012,.018,4.78),'ABQ_WarmMetal',.002)
for x in [-17,-8.5,8.5,17]:
    # rainheads collect from roof scuppers into stepped spouts; removable inspection bands
    box('A34_Scupper_Heads',(x,9.567,4.38),(.376,.235,.198),'ABQ_Flashing',.008)
    prismx('A34_Scupper_Heads',x-.172,x+.172,[(9.487,4.315),(9.486,4.06),(9.603,3.999),(9.73,4.31)],'ABQ_Equipment',.005)
    box('A35_Sleeved_Downspouts',(x,9.555,2.209),(.105,.100,3.605),'ABQ_Flashing',.006)
    bar('A35_Sleeved_Downspouts',(x,9.555,.444),(x,9.739,.215),.106,.102,'ABQ_Flashing',.004)
    bar('A35_Sleeved_Downspouts',(x,9.736,.22),(x,9.902,.195),.106,.102,'ABQ_Flashing',.004)
    for zz in [.69,2.18,3.71]:
        box('A35_Sleeved_Downspouts',(x,9.566,zz),(.144,.119,.036),'ABQ_WarmMetal',.002)
# Meter banks, conduit elbows, pullboxes and a lockable disconnect (rear only).
for xx in [-4.7,-4.24,-3.78,4.39]:
    box('A36_Service_Electrical',(xx,9.57,1.52),(.334,.14,.552),'ABQ_Equipment',.015,equip)
    cyl('A36_Service_Electrical',(xx,9.645,1.58),(xx,9.727,1.58),.102,'ABQ_DarkFrame',20,equip)
    cyl('A36_Service_Electrical',(xx,9.728,1.58),(xx,9.749,1.58),.087,'ABQ_Flashing',20,equip)
    box('A36_Service_Electrical',(xx,9.644,1.38),(.133,.018,.034),'ABQ_Seal',.002,equip)
    for z0,z1 in [(.20,1.22),(1.82,2.28)]:
        cyl('A36_Service_Electrical',(xx-.062,9.551,z0),(xx-.062,9.551,z1),.027,'ABQ_Flashing',10,equip)
    box('A36_Service_Electrical',(xx-.062,9.555,2.296),(.169,.100,.102),'ABQ_Equipment',.005,equip)
cyl('A36_Service_Electrical',(-4.82,9.549,2.302),(4.36,9.549,2.302),.026,'ABQ_WarmMetal',12,equip)
# Roof tar details, backside units set sufficiently far from hero sign and Liberty's plinth.
for i in range(8):
    yy=-4.89+1.69*i
    box('A40_Membrane_Lap_Seams',(0,yy,4.513),(35.69,.035,.005),'ABQ_Roof',cat=equip)
for x in [-17.76,17.76]:
    box('A41_Roof_Cant_Strips',(x,2,4.56),(.16,14.61,.12),'ABQ_Seal',.006,equip)
for y in [-5.186,9.18]:box('A41_Roof_Cant_Strips',(0,y,4.56),(35.55,.14,.12),'ABQ_Seal',.006,equip)
for i,(x,y) in enumerate([(-12.35,6.41),(-2.01,6.82),(11.79,4.61)]):
    name='A42_Packaged_Air_Units'
    box(name,(x,y,4.572),(2.14,1.57,.114),'ABQ_Seal',.012,equip)
    box(name,(x,y,4.695),(2.02,1.42,.159),'ABQ_Flashing',.013,equip)
    box(name,(x,y,5.057),(1.96,1.38,.675),'ABQ_Equipment',.018,equip)
    box(name,(x,y,5.403),(2.03,1.43,.047),'ABQ_Flashing',.010,equip)
    # Service split, pull handles, bolts; front air duct louver panel.
    for qq in [x-.62,x+.52]:
        box(name,(qq,y-.704,5.047),(.016,.017,.552),'ABQ_Seal',.002,equip)
        box(name,(qq+.055,y-.715,5.08),(.022,.021,.093),'ABQ_Fastener',.002,equip)
    box(name,(x-.105,y-.71,5.084),(.62,.018,.375),'ABQ_DarkFrame',.007,equip)
    for j in range(10):box(name,(x-.105,y-.73,4.933+j*.034),(.594,.039,.018),'ABQ_Flashing',.002,equip)
    # Fan grille with concentric guard rings and safety spokes
    name='A42b_Condenser_Wire_Guards'
    for fx in [x-.49,x+.47]:
        cyl(name,(fx,y,5.423),(fx,y,5.449),.360,'ABQ_DarkFrame',32,equip)
        cyl(name,(fx,y,5.45),(fx,y,5.477),.070,'ABQ_Equipment',20,equip)
        for radius in [.11,.155,.20,.245,.29,.34]:
            vs=[(fx+(radius+rr)*cos(j*pi/12),y+(radius+rr)*sin(j*pi/12),5.476) for rr in [-.005,.005] for j in range(24)]
            poly(name,vs,[(j,24+j,24+(j+1)%24,(j+1)%24) for j in range(24)],'ABQ_Equipment',0,equip)
        for j in range(10):
            a=2*pi*j/10;bar(name,(fx+.071*cos(a),y+.071*sin(a),5.472),(fx+.346*cos(a),y+.346*sin(a),5.472),.012,.013,'ABQ_Equipment',0,equip)
    name='A42_Packaged_Air_Units'
    # Raised intake plenum and transition.
    box(name,(x+.12,y+1.10,4.715),(1.11,.82,.345),'ABQ_Equipment',.026,equip)
    for s in [-.27,.23]:box(name,(x+.12,y+1.10+s,4.896),(1.125,.037,.026),'ABQ_Flashing',.006,equip)
for j,(x,y) in enumerate([(-14.69,-.88),(4.79,7.77),(14.54,-1.16)]):
    n='A43_Vent_Flashings';cyl(n,(x,y,4.518),(x,y,4.542),.315,'ABQ_Seal',20,equip)
    cyl(n,(x,y,4.541),(x,y,4.641),.279,'ABQ_Flashing',20,equip,.141)
    cyl(n,(x,y,4.64),(x,y,4.962),.11,'ABQ_Flashing',16,equip)
    cyl(n,(x,y,4.965),(x,y,5.012),.164,'ABQ_Equipment',20,equip,.178)
# Frozen author-friendly assemblies: shared material datablocks, projected UVs in real metres.
# Road-facing vertical surfaces use X/Z, the sides Y/Z, the roof X/Y. Fine trim tiles 1m; field materials 2m.
MOVEMENT={'DOOR_SAUL_ENTRY'}
objs=[]
for name,rec in batch.items():
    me=bpy.data.meshes.new(name+'_M');me.from_pydata(rec['v'],[],rec['f']);me.update()
    ob=bpy.data.objects.new(name,me); rec['col'].objects.link(ob);ob.location=rec['origin'];ob.rotation_euler.z=rec['rot']
    used=list(dict.fromkeys(rec['m']));ix={s:i for i,s in enumerate(used)}
    for nm in used:me.materials.append(mats[nm])
    uv=me.uv_layers.new(name='UVMap')
    for pg,ma,sm in zip(me.polygons,rec['m'],rec['smooth']):
        pg.material_index=ix[ma]; pg.use_smooth=sm
        a=pg.normal;mx=max(range(3),key=lambda j:abs(a[j]))
        s=.5 if ma in ('ABQ_Stucco','ABQ_Fascia','ABQ_Slab','ABQ_Roof','ABQ_Glass','ABQ_RibbedMetal') else 1.
        for li in pg.loop_indices:
            x,y,z=me.vertices[me.loops[li].vertex_index].co
            u,v=(y,z) if mx==0 else ((x,z) if mx==1 else (x,y));uv.data[li].uv=(u*s,v*s)
    if name.startswith('COL_'):
        ob.display_type='WIRE';ob.hide_render=True;ob['purpose']='Unity box proxy; remove render component in generated prefab.'
    elif rec['bev'] and len(me.polygons)<17000 and name not in {'A19_Neighbor_Blind_Slats','A23_Roofing_Fasteners','A36_Service_Electrical','A42b_Condenser_Wire_Guards','A13_EPDM_Glazing_Beads','A17_Saul_Entry_Blinds'}:
        be=ob.modifiers.new('Machined edge bevel','BEVEL');be.width={'A07_Parapet_Capping':.002,'A30_Rear_Service_Entries':.001,'A42_Packaged_Air_Units':.002}.get(name,rec['bev']);be.segments=2 if name.startswith(('A02_','A07_','DOOR_')) else 1;be.limit_method='ANGLE';be.angle_limit=.62;be.harden_normals=True
        wn=ob.modifiers.new('Face weighted shading','WEIGHTED_NORMAL');wn.keep_sharp=True
    objs.append(ob)
byname={ob.name:ob for ob in objs}
for name,rec in batch.items():
    if rec.get('parent'):
        byname[name].parent=byname[rec['parent']]
for id,door,angle in door_markers:
    for label,rotation in [('HINGE_',0.),('SWING_',angle)]:
        o=bpy.data.objects.new(label+id,None)
        proxies.objects.link(o);o.parent=byname[door];o.location=(0,0,0);o.rotation_euler=(0,0,rotation)
        o.empty_display_type='PLAIN_AXES';o.empty_display_size=.18;objs.append(o)
bpy.context.view_layer.update()
def marker(n,p):
    o=bpy.data.objects.new(n,None);proxies.objects.link(o);o.location=p;o.empty_display_type='PLAIN_AXES';o.empty_display_size=.2;objs.append(o)
marker('SAUL_FrontMarker',(0,-5.50,.1));marker('SAUL_RightMarker',(4,0,.1));marker('SAUL_UpMarker',(0,0,3))
for name,pt in downlight_markers:marker(name,pt)
# Centred full-scale reproducible FBX with non-baked transforms; verify markers after Unity import.
for o in bpy.context.selected_objects:o.select_set(False)
for o in objs:o.select_set(True)
bpy.context.view_layer.objects.active=next(o for o in objs if o.name=='A02_Stucco_Shell')
bpy.ops.export_scene.fbx(filepath=str(ART/'Architecture.fbx'),use_selection=True,object_types={'EMPTY','MESH'},use_mesh_modifiers=True,axis_forward='-Z',axis_up='Y',use_space_transform=True,bake_space_transform=False,apply_scale_options='FBX_SCALE_ALL',add_leaf_bones=False,bake_anim=False,path_mode='AUTO',mesh_smooth_type='FACE',use_triangles=True)

# Preview studio (not in FBX). Neutral Southwestern sun, soft sky & dynamic reflections off green glass.
for ob in objs:ob.select_set(False)
sc.world=bpy.data.worlds.new('Late morning sky');sc.world.use_nodes=True;sc.world.node_tree.nodes['Background'].inputs['Color'].default_value=(.51,.64,.77,1);sc.world.node_tree.nodes['Background'].inputs['Strength'].default_value=.47
sunData=bpy.data.lights.new('High desert sunshine','SUN');sunData.energy=3.;sunData.angle=math.radians(3.0);sunData.color=(1,.90,.76)
sun=bpy.data.objects.new('STUDIO_Sun',sunData);studio.objects.link(sun);sun.rotation_euler=Vector((.45,.64,-.91)).to_track_quat('-Z','Y').to_euler()
me=bpy.data.meshes.new('Studio plane (excluded from FBX)');me.from_pydata([(-160,-160,.048),(160,-160,.048),(160,160,.048),(-160,160,.048)],[],[(0,1,2,3)]);floor=bpy.data.objects.new('STUDIO_Sweep',me);studio.objects.link(floor);floor.data.materials.append(mater('Preview_Aggregate','9a9588',.94,0,19))
def camera(n,eye,target,lens):
    cd=bpy.data.cameras.new(n); cam=bpy.data.objects.new(n,cd); studio.objects.link(cam);cam.location=eye;cam.rotation_euler=(Vector(target)-cam.location).to_track_quat('-Z','Y').to_euler();cd.lens=lens;return cam
cams=[camera('Facade_Daylight',(-19,-34,6.45),(-.7,-2.8,2.4),30),camera('Shopfront_Detail',(-8,-17.5,2.88),(-.08,-5.45,2.36),28),camera('Rear_Service_Lane',(24,31,11.3),(1.2,3.8,2.65),28)]
nightcam=camera('Shopfront_Night',(-6.9,-9.7,1.55),(-.25,-5.40,2.58),20)
sc.camera=cams[0];sc.render.engine='CYCLES';sc.cycles.samples=6;sc.cycles.use_denoising=True;sc.cycles.device='CPU';sc.render.threads_mode='FIXED';sc.render.threads=3
sc.render.resolution_x=1024;sc.render.resolution_y=608;sc.render.resolution_percentage=100;sc.render.image_settings.file_format='PNG';sc.render.film_transparent=False
# Keep preview environment from cluttering normal model editing. Cameras/sun are still active for F12.
floor.hide_set(True);sc.world.color=(.3,.3,.3)
for scr in bpy.data.screens:
    for area in scr.areas:
        if area.type=='VIEW_3D':
            area.spaces.active.region_3d.view_distance=31
            area.spaces.active.region_3d.view_location=(0,0,2.3)
            area.spaces.active.region_3d.view_rotation=cams[0].rotation_euler.to_quaternion()
            area.spaces.active.clip_end=350
            area.spaces.active.shading.color_type='MATERIAL'
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(SRC/'SaulArchitecture.blend'),compress=True)
dg=bpy.context.evaluated_depsgraph_get();tri=0;verts=0;coll=0;names=[]
for o in objs:
    if o.type!='MESH':continue
    if o.name.startswith('COL_'):coll+=1;continue
    ev=o.evaluated_get(dg);mesh=ev.to_mesh();mesh.calc_loop_triangles();tri+=len(mesh.loop_triangles);verts+=len(mesh.vertices);names.append(o.name);ev.to_mesh_clear()
report=dict(renderMeshes=len(names),renderTriangles=tri,renderVertices=verts,boxColliders=coll,meters='1 Blender unit = 1m',front=[0,-5.5,.1],right=[4,0,.1],up=[0,0,3],format='FBX binary + original editable Blend',source='Custom geometry generated by ArchitectureBuild.py, no downloaded meshes',facade='2008-era on-screen courthouse-themed law-office interior behind actual sage/tin-crowned Albuquerque strip frontage.',scope='Shell only; authored signage, rooftop inflatable, interior, street props supplied by other independent layers.',reference='Production designer: https://www.gq.com/story/before-better-call-saul-take-a-guided-tour-through-goodmans-breaking-bad-law-offices')
print('SAUL_ARCH_METRICS '+json.dumps(report),flush=True)
if '--preview' in sys.argv:
    preview=SRC/'ArchitecturePreviews';preview.mkdir(exist_ok=True)
    for cam in cams:
        sc.camera=cam;sc.render.filepath=str(preview/(cam.name+'.png'));bpy.ops.render.render(write_still=True)
    sc.world.node_tree.nodes['Background'].inputs['Color'].default_value=(.011,.019,.042,1)
    sc.world.node_tree.nodes['Background'].inputs['Strength'].default_value=.45
    sunData.energy=.025
    for name,pt in downlight_markers:
        dat=bpy.data.lights.new('Night '+name,'SPOT');dat.energy=75;dat.color=(1,.92,.79)
        dat.spot_size=math.radians(104);dat.spot_blend=.67;dat.shadow_soft_size=.12
        o=bpy.data.objects.new(dat.name,dat);studio.objects.link(o);o.location=pt
        o.rotation_euler=Vector((0,.30,-1)).to_track_quat('-Z','Y').to_euler()
    sc.camera=nightcam;sc.render.filepath=str(preview/(nightcam.name+'.png'));bpy.ops.render.render(write_still=True)
print('SAUL_ARCH_DONE',flush=True)
