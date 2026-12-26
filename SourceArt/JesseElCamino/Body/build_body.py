# Authored 1981 El Camino TV picture-car body. Blender 5.x; no imported car meshes.
# Axes: metres X right, Y negative nose, Z up. Origin ground midpoint of axles.
import bpy, math, os, json, sys, bmesh
from mathutils import Vector, Matrix
from math import sin,cos,pi,sqrt
ROOT=os.path.dirname(os.path.abspath(__file__))
bpy.ops.object.select_all(action='SELECT'); bpy.ops.object.delete(use_global=False)
for d in list(bpy.data.collections):
    if d.name!="Collection" and d.users==0: bpy.data.collections.remove(d)
scene=bpy.context.scene
scene.unit_settings.system='METRIC';scene.unit_settings.length_unit='METERS'
scene.unit_settings.scale_length=1.0

def collection(name,parent=None):
    c=bpy.data.collections.new(name); (parent or scene.collection).children.link(c); return c
ASSET=collection('JEC_Body_Asset')
COL_BODY=collection('01_Panelwork',ASSET)
COL_CAB=collection('02_CabinGlassTrim',ASSET)
COL_BED=collection('03_PickupBed',ASSET)
COL_FRONT=collection('04_FrontFascia',ASSET)
COL_REAR=collection('05_RearFascia',ASSET)
COL_UNDER=collection('06_Underbody',ASSET)
COL_PROXY=collection('07_RuntimeProxyAnchors',ASSET)
PREVIEW=collection('JEC_Preview_Only')
MATS={}; MATINFO={}
def srgb(a):
    return a/12.92 if a<=.04045 else ((a+.055)/1.055)**2.4
def color(h):
    h=h.lstrip('#'); return tuple(srgb(int(h[i:i+2],16)/255) for i in (0,2,4))
def mat(name,hexcol,metal,rough,coat=0,trans=0,alpha=1,emissive=None):
    m=bpy.data.materials.new(name);m.use_nodes=True
    p=m.node_tree.nodes.get('Principled BSDF'); rgb=color(hexcol)
    p.inputs['Base Color'].default_value=(*rgb,1)
    p.inputs['Metallic'].default_value=metal
    p.inputs['Roughness'].default_value=rough
    p.inputs['Coat Weight'].default_value=coat
    p.inputs['Coat Roughness'].default_value=.13
    p.inputs['Transmission Weight'].default_value=trans
    p.inputs['IOR'].default_value=1.48
    p.inputs['Alpha'].default_value=alpha
    m.diffuse_color=(*rgb,alpha)
    if emissive:
        p.inputs['Emission Color'].default_value=(*color(emissive),1);p.inputs['Emission Strength'].default_value=0
    MATS[name]=m
    MATINFO[name]={'baseColor_sRGB':'#'+hexcol,'baseColorLinear':list(rgb),
        'metallic':metal,'roughness':rough,'smoothness':1-rough,'coatWeight':coat,
        'transmission':trans,'alpha':alpha,'emissionOff':True,'emissiveColor_sRGB':('#'+emissive) if emissive else None}
    return m
PAINT=mat('JEC_Body_BlackPaint','090B0D',.19,.18,.72)
RED=mat('JEC_Body_RedStripe','C8261F',.05,.25,.58)
CHROME=mat('JEC_Body_Chrome','D3DADE',.96,.14)
CHROMEDARK=mat('JEC_Body_SatinMetal','7E888D',.86,.34)
RUBBER=mat('JEC_Body_Rubber','191B1D',0,.76)
DARK=mat('JEC_Body_Grille','17191C',.12,.52)
SLAT=mat('JEC_Body_GrilleSlat','303336',.25,.46)
INNER=mat('JEC_Body_InnerMetal','21252A',.42,.51)
BED=mat('JEC_Body_BedPaint','1F2427',.38,.46,.10)
VINYL=mat('JEC_Body_RoofVinyl','090A0B',0,.86)
VINYL.node_tree.nodes.get('Principled BSDF').inputs['Specular IOR Level'].default_value=.12
GLASS=mat('JEC_Body_Glass','B3C5C1',0,.09,0,0,.12)
# Realistic clear pane: a mostly transparent sheet with angle-dependent Fresnel reflection;
# no opaque diffuse glass tint or artificial milky haze in Blender.
gn=GLASS.node_tree.nodes;gl=GLASS.node_tree.links
gout=gn.get('Material Output');tr=gn.new('ShaderNodeBsdfTransparent');tr.inputs['Color'].default_value=(.94,.97,.96,1)
gb=gn.get('Principled BSDF');gb.inputs['Base Color'].default_value=(.045,.055,.06,1)
gb.inputs['Metallic'].default_value=1;gb.inputs['Roughness'].default_value=.10;gb.inputs['Alpha'].default_value=1
# Thin sheet Schlick reflection: ABS(dot(N, incoming)) makes both sides
# equally clear at normal incidence; no backface internal-reflection artifact.
geo=gn.new('ShaderNodeNewGeometry');dv=gn.new('ShaderNodeVectorMath');dv.operation='DOT_PRODUCT'
gl.new(geo.outputs['Normal'],dv.inputs[0]);gl.new(geo.outputs['Incoming'],dv.inputs[1])
ab=gn.new('ShaderNodeMath');ab.operation='ABSOLUTE';gl.new(dv.outputs['Value'],ab.inputs[0])
sub=gn.new('ShaderNodeMath');sub.operation='SUBTRACT';sub.inputs[0].default_value=1;gl.new(ab.outputs[0],sub.inputs[1])
pow5=gn.new('ShaderNodeMath');pow5.operation='POWER';pow5.inputs[1].default_value=5;gl.new(sub.outputs[0],pow5.inputs[0])
fr=gn.new('ShaderNodeMath');fr.operation='MULTIPLY_ADD';fr.inputs[1].default_value=.96;fr.inputs[2].default_value=.04;gl.new(pow5.outputs[0],fr.inputs[0])
mix=gn.new('ShaderNodeMixShader')
gl.new(fr.outputs[0],mix.inputs[0]);gl.new(tr.outputs[0],mix.inputs[1]);gl.new(gb.outputs[0],mix.inputs[2]);gl.new(mix.outputs[0],gout.inputs['Surface'])
MIRROR=mat('JEC_Body_Mirror','CAD1D4',1,.12)
HEAD=mat('JEC_Light_Head','9DA8A6',.18,.24,.25,0,1,'FFF4E4')
SIGNAL=mat('JEC_Light_FrontSignal','BFBCA2',.13,.31,.15,0,1,'FF9D20')
AMBER=mat('JEC_Light_Amber','CF6814',.09,.29,.26,0,1,'FF7810')
BRAKE=mat('JEC_Light_Red','9B1716',.08,.24,.22,0,1,'FF2B17')
REVERSE=mat('JEC_Light_Reverse','B5B6A9',.14,.31,.2,0,1,'FFF1D8')
PLATE=mat('JEC_Plate_Base','D7BD78',0,.50)
PLATERED=mat('JEC_Plate_Ink','8A352B',0,.60)
PLATEGRAY=mat('JEC_Plate_Back','252421',.1,.60)
ENG=mat('JEC_Body_EngineIron','4B5557',.72,.45)
ENGINEBLACK=mat('JEC_Body_EngineBlack','171B1F',.26,.55)
PROXYMAT=mat('JEC_Body_Proxy','CFA24B',0,.58)
# A separate labelled material for optional roof stripe authoring.
ROOFRED=mat('JEC_Body_RoofStripe','D92E26',.15,.24,.46)
vinylpath=os.path.join(ROOT,'Textures','VinylNormal.png')
if os.path.exists(vinylpath):
    im=bpy.data.images.load(vinylpath,check_existing=True);im.colorspace_settings.name='Non-Color';im.pack()
    nodes=VINYL.node_tree.nodes;tn=nodes.new('ShaderNodeTexImage');tn.image=im
    nn=nodes.new('ShaderNodeNormalMap');nn.inputs['Strength'].default_value=.38
    VINYL.node_tree.links.new(tn.outputs['Color'],nn.inputs['Color']);VINYL.node_tree.links.new(nn.outputs['Normal'],nodes.get('Principled BSDF').inputs['Normal'])

def link(obj,col,parent=None,pivot=None):
    for c in list(obj.users_collection): c.objects.unlink(obj)
    col.objects.link(obj)
    if pivot is not None:
        # Store mesh coordinates relative to the required local hinge.
        if obj.type=='MESH':
            v=Vector(pivot);obj.data.transform(Matrix.Translation(-v));obj.location=v
        else: obj.location=pivot
    if parent:
        w=obj.matrix_world.copy()
        bpy.context.view_layer.update()
        w=obj.matrix_world.copy()
        obj.parent=parent; obj.matrix_world=w
    return obj

def empty(name,loc,col,parent=None):
    o=bpy.data.objects.new(name,None);o.empty_display_type='PLAIN_AXES';o.empty_display_size=.075
    col.objects.link(o);o.location=loc
    if parent:
        bpy.context.view_layer.update();w=o.matrix_world.copy();o.parent=parent;o.matrix_world=w
    return o

def normal_fix(v,f):
    me=bpy.data.meshes.new('tmp')
    me.from_pydata(v,[],f);me.update()
    bm=bmesh.new();bm.from_mesh(me);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(me);bm.free()
    fs=[tuple(p.vertices) for p in me.polygons]
    bpy.data.meshes.remove(me);return fs

def uv_auto(me):
    # Material-coloured car panels need stable planar local metre coordinates.
    # Shared/tiled islands are intentional, not unique texture baking.
    uv=me.uv_layers.new(name='UVMap')
    for p in me.polygons:
        n=p.normal; ax=max(range(3),key=lambda j:abs(n[j]))
        jj=[i for i in range(3) if i!=ax]
        for li in p.loop_indices:
            co=me.vertices[me.loops[li].vertex_index].co
            uv.data[li].uv=(co[jj[0]],co[jj[1]])

def mesh(name,v,f,material,col,parent=None,pivot=None,smooth=False,closed=False,target=None,solid=0,bev=0,seg=2):
    if closed:f=normal_fix(v,f)
    if target:
        # Orient open panel outward, using non-degenerate face normals.
        avg=Vector((0,0,0))
        for q in f:
            if len(q)>=3:avg+=(Vector(v[q[1]])-Vector(v[q[0]])).cross(Vector(v[q[2]])-Vector(v[q[0]]))
        if avg.dot(Vector(target))<0:f=[tuple(reversed(q)) for q in f]
    me=bpy.data.meshes.new(name+'_Mesh');me.from_pydata(v,[],f);me.validate(verbose=False);me.update()
    o=bpy.data.objects.new(name,me);col.objects.link(o);me.materials.append(material)
    uv_auto(me)
    for p in me.polygons:p.use_smooth=smooth
    if solid:
        mod=o.modifiers.new('Stamped sheet thickness','SOLIDIFY');mod.thickness=solid;mod.offset=-1;mod.use_even_offset=True
    if bev:
        mod=o.modifiers.new('Machined edge radius','BEVEL');mod.width=bev;mod.segments=seg;mod.limit_method='ANGLE';mod.angle_limit=math.radians(24)
        mod.affect='EDGES'
        try:
            mod.harden_normals=True
        except:pass
    if smooth and bev:
        wn=o.modifiers.new('Weighted panel normal','WEIGHTED_NORMAL');wn.keep_sharp=True;wn.weight=40
    if pivot is not None:
        me.transform(Matrix.Translation(-Vector(pivot)));o.location=pivot
    if parent:
        bpy.context.view_layer.update();w=o.matrix_world.copy();o.parent=parent;o.matrix_world=w
    return o

def grid(name,us,vs,fn,material,col,parent=None,pivot=None,target=(0,0,1),solid=.005,bev=0,smooth=True):
    v=[tuple(fn(u,w)) for u in us for w in vs];nv=len(vs)
    f=[(i*nv+j,(i+1)*nv+j,(i+1)*nv+j+1,i*nv+j+1) for i in range(len(us)-1) for j in range(len(vs)-1)]
    return mesh(name,v,f,material,col,parent,pivot,smooth,False,target,solid,bev)

def box(name,loc,dimensions,material,col,parent=None,bev=.008,seg=2):
    x,y,z=loc;a,b,c=[d/2 for d in dimensions]
    bev=min(bev,min(dimensions)*.26)
    v=[(x+i*a,y+j*b,z+k*c) for i,j,k in [(-1,-1,-1),(1,-1,-1),(1,1,-1),(-1,1,-1),(-1,-1,1),(1,-1,1),(1,1,1),(-1,1,1)]]
    return mesh(name,v,[(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)],material,col,parent,None,bev>0,True,None,0,bev,seg)

def batch_boxes(name,items,material,col,parent=None,bev=.002):
    verts=[];faces=[]
    for loc,dimensions in items:
        x,y,z=loc;a,b,c=[d/2 for d in dimensions];i=len(verts)
        verts.extend([(x+p*a,y+q*b,z+r*c) for p,q,r in [(-1,-1,-1),(1,-1,-1),(1,1,-1),(-1,1,-1),(-1,-1,1),(1,-1,1),(1,1,1),(-1,1,1)]])
        faces.extend([tuple(i+j for j in f) for f in [(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)]])
    return mesh(name,verts,faces,material,col,parent,None,bev>0,True,None,0,bev,2)

def ringloft(name,stations,material,col,parent=None,bev=.004):
    # stations each contain a closed perimeter of matching vertex count
    n=len(stations[0]);v=[p for row in stations for p in row]
    f=[tuple(reversed(range(n)))]+[(i*n+j,(i+1)*n+j,(i+1)*n+((j+1)%n),i*n+((j+1)%n)) for i in range(len(stations)-1) for j in range(n)]
    f.append(tuple(range((len(stations)-1)*n,len(stations)*n)))
    return mesh(name,v,f,material,col,parent,None,True,True,None,0,bev,2)

def tube(name,points,r,material,col,parent=None,cyclic=False,res=1):
    curve=bpy.data.curves.new(name+'_Path','CURVE');curve.dimensions='3D';curve.resolution_u=1
    curve.bevel_depth=r;curve.bevel_resolution=res;curve.resolution_u=1;curve.use_fill_caps=True
    spl=curve.splines.new('POLY');spl.points.add(len(points)-1)
    for p,co in zip(spl.points,points):p.co=(*co,1)
    spl.use_cyclic_u=cyclic
    o=bpy.data.objects.new(name,curve);col.objects.link(o);curve.materials.append(material)
    bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o
    bpy.ops.object.convert(target='MESH');o=bpy.context.object
    for p in o.data.polygons:p.use_smooth=True
    if parent:
        bpy.context.view_layer.update();w=o.matrix_world.copy();o.parent=parent;o.matrix_world=w
    return o

def uv_ellipsoid(name,loc,scale,material,col,parent=None,segments=24,rings=12):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=segments,ring_count=rings,location=loc)
    o=bpy.context.object;o.name=name;o.scale=scale;bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    o.data.materials.append(material)
    for p in o.data.polygons:p.use_smooth=True
    return link(o,col,parent)
def cylinder(name,loc,r,depth,material,col,parent=None,axis='Z',verts=32,bev=.002):
    rot=(0,0,0)
    if axis=='X':rot=(0,pi/2,0)
    if axis=='Y':rot=(pi/2,0,0)
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts,radius=r,depth=depth,rotation=rot,location=loc)
    o=bpy.context.object;o.name=name;bpy.ops.object.transform_apply(location=False,rotation=True,scale=True)
    o.data.materials.append(material)
    for p in o.data.polygons:p.use_smooth=len(p.vertices)==4
    if bev:
        m=o.modifiers.new('Turned edge','BEVEL');m.width=bev;m.segments=2;m.limit_method='ANGLE';m.angle_limit=.3
    return link(o,col,parent)
def text_mesh(name,txt,loc,size,material,col,parent=None,normal='rear',extr=.00035):
    cu=bpy.data.curves.new(name+'_Text','FONT');cu.body=txt;cu.align_x='CENTER';cu.align_y='CENTER';cu.size=size;cu.extrude=extr;cu.bevel_depth=0;cu.resolution_u=1
    o=bpy.data.objects.new(name,cu);col.objects.link(o);cu.materials.append(material)
    o.location=loc
    if normal=='rear': basis=Matrix(((-1,0,0),(0,0,1),(0,1,0))).transposed() # corrected by columns below
    if normal=='rear': basis=Matrix(((-1,0,0),(0,0,1),(0,1,0))) # columns world -X,+Z,+Y
    elif normal=='L':basis=Matrix(((0,0,-1),(-1,0,0),(0,1,0))) # local X = -Y, local Y=+Z normal=-X
    elif normal=='R':basis=Matrix(((0,0,1),(1,0,0),(0,1,0))) # local X=+Y, Y=+Z normal=+X
    else:basis=Matrix(((1,0,0),(0,0,-1),(0,1,0)))
    o.rotation_euler=basis.to_euler()
    bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o;bpy.ops.object.convert(target='MESH');o=bpy.context.object
    if parent:
        bpy.context.view_layer.update();w=o.matrix_world.copy();o.parent=parent;o.matrix_world=w
    return o

# Original block-style italic SS badge, shaped like the actual picture car's chrome/red trim.
def ss_badge(name,loc,material,col,parent=None,side=0):
    # S polygon with angled ends and broad horizontal bars; two glyphs.
    shape=[(-.050,.024),(.046,.024),(.039,.010),(-.012,.010),(-.018,.004),(.027,.004),(.038,-.007),(.030,-.024),(-.058,-.024),(-.050,-.010),(.007,-.010),(.012,-.004),(-.032,-.004),(-.045,.006)]
    points=[];faces=[]
    for j in [0,1]:
        g=-.031+j*.062;off=len(points)
        for u,v in shape:
            uu=g+u*.58+v*.20;vv=v*.75
            if side==0:points.append((loc[0]-uu,loc[1],loc[2]+vv))
            elif side==-1:points.append((loc[0],loc[1]-uu,loc[2]+vv))
            else:points.append((loc[0],loc[1]+uu,loc[2]+vv))
        faces.append(tuple(range(off,off+len(shape))))
    return mesh(name,points,faces,material,col,parent,None,False,False,(0,1,0) if side==0 else (side,0,0),.0014,.0004)
# Primary body section dimensions. Verified silhouette is angular G-body, not rounded GTA.
# y : shoulder x, belt height, rocker height. A narrow taper wraps both end caps.
ST=[(-2.44,.865,.947,.356),(-2.30,.886,.965,.302),(-1.86,.908,.985,.257),
    (-1.487,.913,.998,.253),(-1.07,.909,1.010,.246),(-.74,.905,1.024,.245),
    (-.14,.908,1.025,.245),(.62,.912,1.016,.245),(1.04,.913,1.005,.250),
    (1.487,.913,1.003,.258),(2.00,.909,.993,.271),(2.38,.897,.980,.313),(2.51,.875,.966,.341)]
def interp(y,col):
    for a,b in zip(ST,ST[1:]):
        if y<=b[0]+1e-8:
            t=max(0,min(1,(y-a[0])/(b[0]-a[0])));return a[col]*(1-t)+b[col]*t
    return ST[-1][col]
def side_x(y,z):
    W=interp(y,1);bt=interp(y,2);lo=interp(y,3)
    t=max(0,min(1,(z-lo)/(bt-lo)))
    # Sculpted rocker → lower crease → broad shoulder → inset upper cap.
    profile=[(0,-.076),(.035,-.061),(.085,-.047),(.20,-.023),(.38,-.009),(.56,-.001),(.68,0),(.78,-.003),(.86,-.011),(.925,-.024),(.965,-.037),(1,-.053)]
    for (a,x),(b,X) in zip(profile,profile[1:]):
        if t<=b:return W+x+(X-x)*(t-a)/(b-a)
    return W-.053
AXLES=(-1.487,1.487)
ARCH_R=.397
def arch_low(y):
    base=interp(y,3)
    for c in AXLES:
        d=abs(y-c)
        # Exact circular arch top with vertical continuation below hub center.
        if d<=ARCH_R+1e-8:return max(base,.335+sqrt(max(0,ARCH_R*ARCH_R-d*d)))
    return base
def samples(a,b,arch=None):
    ys={a,b}
    for st in ST:
        if a<st[0]<b:ys.add(st[0])
    for i in range(1,math.ceil((b-a)/.155)):ys.add(a+(b-a)*i/math.ceil((b-a)/.10))
    if arch is not None:
        for i in range(27):
            theta=pi*i/26;y=arch+ARCH_R*cos(theta)
            if a<y<b:ys.add(y)
        for y in (arch-ARCH_R-.006,arch+ARCH_R+.006):
            if a<y<b:ys.add(y)
    return sorted(ys)
def front_corner_roll(y):return .029*max(0,min(1,1-(y+2.44)/.125))**2
def rear_corner_roll(y):return .025*max(0,min(1,(y-2.36)/.15))**2
def panel(name,s,a,b,material,parent=None,arch=None):
    us=samples(a,b,arch);vs=[0,.05,.12,.27,.45,.62,.75,.84,.91,.96,1]
    def fn(y,t):
        low=arch_low(y);hi=interp(y,2);z=low+t*(hi-low)
        yy=y
        if arch is not None:
            if arch<0:yy+=front_corner_roll(y)*((z-interp(y,3))/(hi-interp(y,3)))**1.8
            else:yy-=rear_corner_roll(y)*((z-interp(y,3))/(hi-interp(y,3)))**1.8
        return (s*side_x(y,z),yy,z)
    if arch is None:return grid(name,us,vs,fn,material,COL_BODY,parent,None,(s,0,0),.006,.0025)
    # Clean stamped arch sheet: exact outer shape, inner offset purely along X,
    # closed returns preserve vertical arch endpoints without modifier bow ties.
    ov=[fn(y,t) for y in us for t in vs];nv=len(vs);n=len(ov)
    of=[(i*nv+j,(i+1)*nv+j,(i+1)*nv+j+1,i*nv+j+1) for i in range(len(us)-1) for j in range(len(vs)-1)]
    if s<0:of=[tuple(reversed(f)) for f in of]
    v=ov+[(x-s*.004,y,z) for x,y,z in ov]
    fs=of+[tuple(n+i for i in reversed(f)) for f in of]
    ed={}
    for f in of:
        for i,k in enumerate(f):
            l=f[(i+1)%len(f)];ed.setdefault(tuple(sorted((k,l))),[]).append((k,l))
    for e in ed.values():
        if len(e)==1:
            k,l=e[0];fs.append((l,k,k+n,l+n))
    o=mesh(name,v,fs,material,COL_BODY,parent,None,True,True)
    # Keep exterior shading continuous but do not bleed thin edge normals into paint.
    for p in o.data.polygons:
        if p.index>=2*len(of):p.use_smooth=False
    o['JEC_ClosedPanel']=True
    o['closure']='explicit 4 mm local-X stamped sheet returns'
    return o

# Door hinges must be independent Blender empties at exact exterior front junction.
doors={}
for s,suf,anchor in [(-1,'L','JEC_DriverDoor'),(1,'R','JEC_PassengerDoor')]:
    dr=empty(anchor,(s*.842,-.737,.710),COL_CAB);doors[s]=dr
    panel('SM_EC_Fender_'+suf,s,-2.44,-.747,PAINT,None,AXLES[0])
    panel('SM_EC_Door_'+suf,s,-.739,.618,PAINT,dr)
    panel('SM_EC_Quarter_'+suf,s,.626,2.51,PAINT,None,AXLES[1])
    # Thin dark seam returns, real rocker molding and separate handle hardware.
    for a,b,tag,par in [(-.739,.618,'Door',dr),(-1.07,-.747,'Front',None),(.626,1.06,'Rear',None)]:
        pts=[(s*(side_x(y,.274)+.003),y,.274) for y in (a,(a+b)*.5,b)]
        tube('SM_EC_RockerChrome_'+suf+'_'+tag,pts,.009,CHROME,COL_BODY,par,res=1)
    h_y=.493;h_z=.916;x=s*(side_x(h_y,h_z)+.0065)
    box('SM_EC_HandleRecess_'+suf,(x-s*.003,h_y,h_z),(.010,.146,.040),RUBBER,COL_CAB,dr,.008)
    box('SM_EC_Handle_'+suf,(x+s*.004,h_y+.007,h_z+.002),(.011,.121,.023),CHROME,COL_CAB,dr,.009)
    cylinder('SM_EC_Lock_'+suf,(x-s*.002,h_y+.020,h_z-.046),.010,.008,CHROME,COL_CAB,dr,'X',16,.001)
    badge_y=-.53;badge_z=.61;badge_x=s*(side_x(badge_y,badge_z)+.0035)
    ss_badge('SM_EC_SideSS_'+suf,(badge_x,badge_y,badge_z),CHROME,COL_BODY,dr,s)
    # Rolled edge of stamped wheel openings, arch flare body colour, dark inner return.
    for c,tag in [(AXLES[0],'Front'),(AXLES[1],'Rear')]:
        us=[pi*i/32 for i in range(33)];vs=[0,.22,.78,1]
        def arch_fn(a,t):
            radius=ARCH_R+t*.024;y=c+radius*cos(a);z=.335+radius*sin(a)
            x=side_x(y,z)+.004*sin(pi*t)
            return s*x,y,z
        grid('SM_EC_ArchLip_'+suf+'_'+tag,us,vs,arch_fn,PAINT,COL_BODY,None,None,(s,0,0),.004,0)
        # Wheel wells wrap inward from outer edge, no black holes through shell.
        def well_fn(a,t):
            y=c+(ARCH_R+.006)*cos(a);z=.335+(ARCH_R+.006)*sin(a)
            return s*(side_x(y,z)*(1-t)+.592*t),y,z
        grid('SM_EC_WheelWell_'+suf+'_'+tag,us,[0,.15,.45,.75,1],well_fn,INNER,COL_UNDER,None,None,(0,0,-1),.006,0)
        # Inside wheelhouse end wall: no light/sky visible around tyre.
        cap=[(s*.575,c,.37),(s*.575,c+ARCH_R+.01,.195)]
        cap += [(s*.575,c+(ARCH_R+.01)*cos(a),.335+(ARCH_R+.01)*sin(a)) for a in us]
        cap += [(s*.575,c-ARCH_R-.01,.195)]
        mesh('SM_EC_WheelHouseBacking_'+suf+'_'+tag,cap,[(0,i,i+1) for i in range(1,len(cap)-1)]+[(0,len(cap)-1,1)],ENGINEBLACK,COL_UNDER,None,None,False,False,(s,0,0),.008,0)
    # Side rear marker on quarter, precise thin rectangular red lens.
    y=2.285;z=.480
    xx=s*(side_x(y,z)+.003)
    box('SM_EC_RearMarkerFrame_'+suf,(xx,y,z),(.015,.134,.043),DARK,COL_REAR,None,.005)
    box('JEC_Light_RearMarker_'+suf,(xx+s*.009,y,z),(.015,.114,.028),BRAKE,COL_REAR,None,.005)

# Hood skin, black paint plus coplanar-following thin stripe sheets.
# Nose central ridge shifts forward slightly; cap taper follows upper shoulder.
def hood_width(y):return side_x(y,interp(y,2))-.030
def hood_fn(y,x01):
    w=hood_width(y);x=x01*w
    t=(y+2.435)/1.655
    yy=y-.022*(1-x01*x01)*(1-max(0,min(1,t)))**4+front_corner_roll(y)*abs(x01)**5
    z=.947+.090*t-.012*t*t+.016*(1-x01*x01)-.005*abs(x01)**6
    # Mild Picador-inspired rolled outer lip (8mm additional radius) and rounded nose edge, keeping true 1981 form.
    z-=.008*max(0,(abs(x01)-.88)/.12)**2 + .009*max(0,1-t/.04)**2
    return (x,yy,z)
def unique_station(vals):return sorted(set(round(v,6) for v in vals))
hood_y=unique_station([-2.435,-2.415,-2.34,-2.10,-1.88,-1.60,-1.36,-1.10,-.91,-.80,-.783]+[-2.435+i*(2.435-.783)/22 for i in range(23)])
hood_u=unique_station([-1,-.985,-.94,-.83,-.65,-.52,-.4,-.23,-.10,0,.10,.23,.4,.52,.65,.83,.94,.985,1]+[-1+i*2/34 for i in range(35)])
hood=grid('SM_EC_Hood',hood_y,hood_u,hood_fn,PAINT,COL_BODY,None,None,(0,0,1),.006,0)
# Subdivide decal samples against the actual black panel interpolation, not a separate analytic sheet.
from bisect import bisect_right
def hood_surface(y,u):
    i=max(0,min(len(hood_y)-2,bisect_right(hood_y,y)-1));j=max(0,min(len(hood_u)-2,bisect_right(hood_u,u)-1))
    a,b=hood_y[i],hood_y[i+1];c,d=hood_u[j],hood_u[j+1]
    t=max(0,min(1,(y-a)/(b-a)));q=max(0,min(1,(u-c)/(d-c)))
    A=Vector(hood_fn(a,c));B=Vector(hood_fn(b,c));C=Vector(hood_fn(b,d));D=Vector(hood_fn(a,d))
    return tuple(A.lerp(B,t).lerp(D.lerp(C,t),q))
# Front fender upper margins, accurately separated from hood panel by a narrow shut line.
for s,suf in [(-1,'L'),(1,'R')]:
    def top_f(y,t):
        xx=side_x(y,interp(y,2));h=hood_width(y)
        edge=hood_fn(y,s)[2]+.002; outer=interp(y,2)
        return s*(h+.004+(xx-h-.004)*t),y+front_corner_roll(y),edge*(1-t)+outer*t+.007*sin(pi*t)
    grid('SM_EC_FenderTop_'+suf,hood_y,[0,.25,.75,1],top_f,PAINT,COL_BODY,None,None,(0,0,1),.006,.0016)

# Main red width relative to hood ±0.06–.34m; black separator then red pinstripe.
# Rounded outline at front and rear follows the real vinyl stripe border.
def stripe_band(name,s,x1,x2,ya,yb,fn,wfunc,parent,material,col,offset=.0007):
    ys=[ya,ya+.008,ya+.025]
    ys+= [ya+(yb-ya)*i/24 for i in range(1,24) if ya+.025 < ya+(yb-ya)*i/24 < yb-.025]
    ys += [yb-.025,yb-.008,yb]
    # small corner radii; band boundaries meet flush in x, not thick plastic decals
    def surf(y,t):
        dist=min(y-ya,yb-y);corner=max(0,.009-dist)
        inner=x1+corner*.26;outer=x2-corner*.55
        xx=s*(inner+(outer-inner)*t);v=Vector(fn(y,xx/wfunc(y)));v.z+=offset
        return tuple(v)
    return grid(name,ys,[0,.25,.5,.75,1],surf,material,col,parent,None,(0,0,1),0,0)
for s,suf in [(-1,'L'),(1,'R')]:
    stripe_band('SM_EC_HoodStripe_'+suf,s,.068,.343,-2.419,-.803,hood_surface,hood_width,hood,RED,COL_BODY)
    stripe_band('SM_EC_HoodPinInner_'+suf,s,.056,.060,-2.426,-.796,hood_surface,hood_width,hood,RED,COL_BODY)
    stripe_band('SM_EC_HoodPinOuter_'+suf,s,.351,.355,-2.426,-.796,hood_surface,hood_width,hood,RED,COL_BODY)
    # Front/rear pinstripe crossbars, intentionally narrow separate from main.
    for yy,tag in [(-2.426,'Nose'),(-.800,'Cowl')]:
        def stripe_bar(y,t):
            xx=s*(.057+(.355-.057)*t);p=Vector(hood_surface(y,xx/hood_width(y)));p.z+=.001
            return tuple(p)
        grid('SM_EC_HoodPin_'+suf+'_'+tag,[yy,yy+.0035],[0,.25,.75,1],stripe_bar,RED,COL_BODY,hood,None,(0,0,1),0,0)
# Front cowl and weather gap between hood/windscreen.
grid('SM_EC_Cowl',[-.782,-.765,-.70],[-1,-.7,0,.7,1],lambda y,u:(u*.833,y,1.025+.015*(1-abs(u))),PAINT,COL_BODY,None,None,(0,0,1),.008,.002)
batch_boxes('SM_EC_CowlVents',[((i*.038,-.739,1.043),(.022,.021,.005)) for i in range(-14,15)],DARK,COL_BODY,None,0)
# Actual crash hood shape with conservative convex closed ring, never visible.
hull_verts=[]
for y,z,w in [(-2.405,.945,.81),(-.795,1.030,.835)]:
    hull_verts += [(-w,y,z-.045),(w,y,z-.045),(w,y,z),(-w,y,z)]
proxy=mesh('JEC_CrashHoodHull',hull_verts,[(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)],PROXYMAT,COL_PROXY,None,None,False,True)
proxy.hide_render=True;proxy.display_type='WIRE';proxy['runtime']='disable visual renderer and use collider only'
for s,suf in [(-1,'L'),(1,'R')]:
    empty('JEC_HoodSteam_'+suf,(s*.43,-1.99,1.00),COL_PROXY)

# Cabin glass curvature and metal framing. No black opaque window fill.
def wind_fn(t,u):
    w=.763*(1-t)+.646*t;x=u*w
    y=-.798*(1-t)-.299*t - .016*(1-u*u)
    z=1.045*(1-t)+1.377*t+.012*(1-u*u)
    return (x,y,z)
us=[0,.04,.16,.34,.52,.7,.87,.96,1];vs=[-1,-.97,-.9,-.72,-.45,0,.45,.72,.9,.97,1]
wind=grid('JEC_Glass_Windshield',us,vs,wind_fn,GLASS,COL_CAB,None,None,(0,-1,0),0,0)
def glass_perimeter(fn):
    return [fn(0,u) for u in vs]+[fn(t,1) for t in us[1:]]+[fn(1,u) for u in reversed(vs[:-1])]+[fn(t,-1) for t in reversed(us[1:-1])]
tube('SM_EC_WindshieldGasket',glass_perimeter(wind_fn),.008,RUBBER,COL_CAB,None,True,2)
tube('SM_EC_WindshieldChrome',[(x,y-.006,z+.0015) for x,y,z in glass_perimeter(wind_fn)],.0045,CHROME,COL_CAB,None,True,1)
# Stamped roof with gently curved transverse crown. Black vinyl upper matches verified 2013 TV prop.
ROOF_Y=[-.305,-.278,-.18,.05,.30,.50,.605,.650]
ROOF_X=[-1,-.98,-.92,-.76,-.57,-.30,0,.30,.57,.76,.92,.98,1]
def roof_w(y):return .650 + .017*sin(pi*(y+.305)/.955)
def roof_fn(y,u):
    z=(1.410-.017*abs((y-.17)/.48)**2)-.036*abs(u)**3
    return (roof_w(y)*u,y,z)
roof=grid('SM_EC_Roof',ROOF_Y,ROOF_X,roof_fn,VINYL,COL_CAB,None,None,(0,0,1),.013,.0035)
# Separate editable stripe option, kept disabled for TV roof unless approved.
# The build's roof pattern setting is explicit, never two alternatives in FBX.
ROOF_STRIPES=os.environ.get('JEC_ROOF_STRIPES','0')=='1'
if ROOF_STRIPES:
    for s,suf in [(-1,'L'),(1,'R')]:
        for x1,x2,tag in [(.068,.343,'Main'),(.056,.060,'Inner'),(.351,.355,'Outer')]:
            stripe_band('SM_EC_RoofStripe_'+suf+'_'+tag,s,x1,x2,-.278,.622,roof_fn,roof_w,roof,ROOFRED,COL_CAB)
# Rear windshield angled gently from roof to front bed bulkhead.
def rear_glass_fn(t,u):
    w=.733*(1-t)+.646*t
    return (u*w,0.852*(1-t)+.616*t+.012*(1-u*u),1.020*(1-t)+1.366*t+.012*(1-u*u))
rear=grid('JEC_Glass_Rear',us,vs,rear_glass_fn,GLASS,COL_CAB,None,None,(0,1,0),0,0)
tube('SM_EC_RearGlassGasket',glass_perimeter(rear_glass_fn),.008,RUBBER,COL_CAB,None,True,2)
tube('SM_EC_RearGlassChrome',[(x,y+.006,z+.0015) for x,y,z in glass_perimeter(rear_glass_fn)],.0065,CHROME,COL_CAB,None,True,2)
# Continuous roof header/back flashing closes the shadow gap under perimeter.
grid('SM_EC_WindshieldHeader',[0,.18,.75,1],vs,lambda t,u:tuple(Vector(wind_fn(1,u)).lerp(Vector(roof_fn(-.305,u)),t)),PAINT,COL_CAB,None,None,(0,-1,1),.008,.001)
grid('SM_EC_RearRoofHeader',[0,.18,.75,1],vs,lambda t,u:tuple(Vector(rear_glass_fn(1,u)).lerp(Vector(roof_fn(.650,u)),t)),PAINT,COL_CAB,None,None,(0,1,1),.008,.001)
# Cabin side aperture. Curved glazed plane on the door, not a closed opaque cube.
for s,suf,gname in [(-1,'L','JEC_Glass_Driver'),(1,'R','JEC_Glass_Passenger')]:
    dr=doors[s]
    def side_glass(t,u):
        low_y=-.726+1.336*u
        high_y=-.257+.748*u
        y=low_y*(1-t)+high_y*t
        z=(1.025-.011*u)*(1-t)+(1.351+.009*sin(pi*u))*t
        x=(.851-.011*sin(pi*u))*(1-t)+(.651-.006*sin(pi*u))*t
        return (s*x,y,z)
    grid(gname,us,[0,.04,.14,.35,.60,.83,.96,1],side_glass,GLASS,COL_CAB,dr,None,(s,0,0),0,0)
    # Door-mounted perimeter chrome; lower belt molding separate with gasket.
    side_pts=[side_glass(0,u) for u in [0,.15,.4,.65,.85,1]]+[side_glass(t,1) for t in us[1:]]+[side_glass(1,u) for u in [1,.85,.65,.4,.15,0]]+[side_glass(t,0) for t in reversed(us[1:-1])]
    tube('SM_EC_DoorWindowSeal_'+suf,side_pts,.009,RUBBER,COL_CAB,dr,True,1)
    tube('SM_EC_DoorWindowChrome_'+suf,[(x+s*.004,y,z) for x,y,z in side_pts],.0045,CHROME,COL_CAB,dr,True,1)
    # Body A pillar: true narrow stamped band, joining windshield and roof/door aperture.
    def ap(t,u):
        wx,wy,wz=wind_fn(t,s)
        sx,sy,sz=side_glass(t,0)
        return (wx*(1-u)+sx*u,wy*(1-u)+sy*u,wz*(1-u)+sz*u)
    grid('SM_EC_APillar_'+suf,us,[0,.2,.6,1],ap,PAINT,COL_CAB,None,None,(s,-.3,0),.013,.002)
    # Roof drip rail along top of side glass, static fixed to roof.
    tube('SM_EC_RoofDripChrome_'+suf,[(s*(roof_w(y)+.002),y,roof_fn(y,s)[2]-.006) for y in ROOF_Y[1:-1]],.004,CHROME,COL_CAB,None,res=1)
    # Rear sail: stepped G-body flying buttress, from roof rear edge onto bed rail.
    # Two distinct strips follow side-window rear, then rear glass outer edge.
    def sail(t,u):
        # lower at rail; upper at roof; staggered taper along y
        near=Vector(side_glass(t,1))
        near.x+=s*.005
        # A broad smoothly curved flying buttress runs from rear roof crown
        # onto rear quarter rail; the interior rear window remains further forward.
        back=Vector((s*(.857*(1-t)+.653*t),.645+.450*(1-t)**1.85,1.016*(1-t)+1.373*t))
        p=near.lerp(back,u);p.x+=s*.010*sin(pi*u)*sin(pi*t)
        return tuple(p)
    def sail_opaque(t,u):return sail(t,.38*(1-.55*t)+(1-.38*(1-.55*t))*u)
    grid('SM_EC_SailPanel_'+suf,us,[0,.075,.22,.46,.7,.9,1],sail_opaque,VINYL,COL_CAB,None,None,(s,.25,0),.012,.003)
    def qglass(t,u):return sail(t,.38*(1-.55*t)*u)
    grid('JEC_Glass_Quarter_'+suf,us,[0,.25,.5,.75,1],qglass,GLASS,COL_CAB,None,None,(s,0,0),0,0)
    qpts=[qglass(0,u) for u in [0,.5,1]]+[qglass(t,1) for t in us[1:]]+[qglass(1,u) for u in [.5,0]]+[qglass(t,0) for t in reversed(us[1:-1])]
    tube('SM_EC_QuarterChrome_'+suf,[(x+s*.004,y,z) for x,y,z in qpts],.0055,CHROME,COL_CAB,None,True,1)
    # Transition from bottom of sail to bed rail.
    ylist=[.623,.72,.81,.90,1.03,1.095]
    grid('SM_EC_SailFoot_'+suf,ylist,[0,.25,.75,1],lambda y,t:(s*(.742+(side_x(y,interp(y,2))-.742)*t),y,interp(y,2)+.005*(1-t)),PAINT,COL_CAB,None,None,(0,0,1),.007,.002)
    # Mirror casing four loft sections; polished normal flow, rear-facing reflective glass.
    mirror=empty('SM_EC_Mirror_'+suf,(s*.944,-.637,1.035),COL_CAB,dr)
    box('SM_EC_MirrorMount_'+suf,(s*.871,-.705,1.022),(.047,.128,.071),RUBBER,COL_CAB,mirror,.016)
    box('SM_EC_MirrorStem_'+suf,(s*.931,-.679,1.055),(.100,.055,.061),PAINT,COL_CAB,mirror,.016)
    def mk_ring(y,cx,cz,rx,rz):
        return [(s*(cx+rx*cos(i*2*pi/24)),y,cz+rz*sin(i*2*pi/24)) for i in range(24)]
    ringloft('SM_EC_MirrorHousing_'+suf,[mk_ring(-.757,.974,1.076,.034,.021),mk_ring(-.725,.984,1.078,.081,.047),mk_ring(-.635,.989,1.076,.105,.054),mk_ring(-.561,.986,1.076,.101,.052),mk_ring(-.555,.986,1.076,.094,.047)],PAINT,COL_CAB,mirror,.002)
    # glass inset, face aligned to +Y
    ringloft('SM_EC_MirrorGlass_'+suf,[mk_ring(-.554,.986,1.076,.092,.044),mk_ring(-.550,.986,1.076,.090,.042)],MIRROR,COL_CAB,mirror,.001)
# Outer shell mating returns (not upholstery). Close daylight at roof/cabin and door belt,
# leave independent hinges/cards/windows and realistic panel gaps intact.
for s,suf in [(-1,'L'),(1,'R')]:
    dr=doors[s]
    # Inner door window belt return: black steel and gasket connect shell top to door card.
    def beltret(y,t):
        z=interp(y,2)-.009
        xo=side_x(y,interp(y,2))-.004
        return s*(.815*(1-t)+xo*t),y,z+.005*sin(pi*t)
    grid('SM_EC_DoorBeltReturn_'+suf,[-.727,-.69,-.45,-.08,.23,.49,.607],[0,.12,.35,.7,1],beltret,RUBBER,COL_CAB,dr,None,(0,0,1),.006,.001)
    # Static rocker inner jamb at cabin floor height. Thin closed lip, not a blocking invisible collider.
    box('SM_EC_InnerSill_'+suf,(s*.795,-.038,.406),(.122,1.396,.109),INNER,COL_CAB,None,.012)
    # Roof under-edge between fixed vinyl roof and side glass perimeter.
    def roofret(y,t):
        # roof edge and inside return taper; glass coordinates not moved
        v=Vector(roof_fn(y,s));inner=Vector((s*(roof_w(y)-.034),y,v.z-.024))
        return tuple(v.lerp(inner,t))
    grid('SM_EC_RoofUnderReturn_'+suf,[-.28,-.20,.02,.28,.46,.59],[0,.16,.52,.86,1],roofret,RUBBER,COL_CAB,None,None,(s,0,-1),.004,.0009)
# Wiper arms and blades, near cowl, black metal.
for s,suf in [(-1,'L'),(1,'R')]:
    pts=[(s*.34,-.783,1.047),(s*.265,-.754,1.066),(s*.112,-.733,1.084)]
    tube('SM_EC_WiperArm_'+suf,pts,.006,DARK,COL_CAB,res=1)
    tube('SM_EC_WiperBlade_'+suf,[(s*.055,-.731,1.093),(s*.29,-.752,1.069),(s*.50,-.775,1.047)],.008,RUBBER,COL_CAB,res=1)

# Ribbed empty pickup bed, real depth. No camper shell and no movie bed insert.
# Floor cross section: individual shallow stamped channels, not drawn-on stripes.
yb0=.665;yb1=2.470
xs=[-.771]
for i in range(17):
    c=-.72+i*.09
    xs += [c-.032,c-.024,c+.024,c+.032]
xs += [.771];xs=sorted(set(x for x in xs if -.771<=x<=.771))
def bed_z(x):
    nearest=min(abs(x-(-.72+i*.09)) for i in range(17))
    if nearest<=.024:return .674
    if nearest>=.032:return .654
    return .654+.020*(.032-nearest)/.008
grid('SM_EC_BedCorrugatedFloor',[yb0,yb0+.02,yb1-.02,yb1],xs,lambda y,x:(x,y,bed_z(x)),BED,COL_BED,None,None,(0,0,1),.009,0)
for s,suf in [(-1,'L'),(1,'R')]:
    # Outer rail is painted body, with authentic chrome lip.
    def rail(y,t):
        x0=side_x(y,interp(y,2));x1=.772
        return (s*(x1+t*(x0-x1)),y,interp(y,2)+.009*sin(pi*t))
    ry=[.875,1.10,1.30,1.487,1.75,2.0,2.28,2.49]
    grid('SM_EC_BedRail_'+suf,ry,[0,.10,.35,.7,1],rail,PAINT,COL_BED,None,None,(0,0,1),.008,.002)
    tube('SM_EC_BedChromeLip_'+suf,[(s*.775,y,interp(y,2)+.008) for y in ry],.008,CHROME,COL_BED,res=1)
    # Inward sloping wall stamped channels. Front panel meets wheel tub.
    def innerwall(y,t):
        bottom=.656;top=interp(y,2)
        return (s*(.760+.016*t+.006*sin(pi*t)),y,bottom+(top-bottom)*t)
    grid('SM_EC_BedInnerWall_'+suf,ry,[0,.07,.22,.45,.70,.90,1],innerwall,BED,COL_BED,None,None,(-s,0,0),.010,.0015)
    for j,z in enumerate([.752,.867]):
        tube('SM_EC_BedWallRib_'+suf+'_'+str(j),[(s*.750,y,z) for y in [.91,1.15,1.42,1.80,2.13,2.40]],.008,BED,COL_BED,res=1)
    # Wheel tubs protrude inward, smooth semi-cylindrical stamped housings.
    # Radius based on wheel crown and actual wheel clearance.
    xstations=[.553,.574,.628,.705,.766]
    def tub_x(x,a):
        rr=.366 if x>.60 else .328
        y=AXLES[1]+rr*cos(a)
        z=.656+.139*sin(a)*(0.94+.06*(x-.553)/.213)
        return (s*x,y,z)
    grid('SM_EC_BedWheelTub_'+suf,xstations,[i*pi/32 for i in range(33)],tub_x,BED,COL_BED,None,None,(0,0,1),.016,.002)
    # Circular-segment inner cap, closes rounded wheel tub end.
    cv=[(s*.553,AXLES[1],.656)]+[tub_x(.553,pi*i/32) for i in range(33)]
    mesh('SM_EC_BedTubCap_'+suf,cv,[(0,i,i+1) for i in range(1,33)],BED,COL_BED,None,None,True,False,(-s,0,0),.010,.0014)
# Front bed bulkhead rib reinforcement.
grid('SM_EC_BedBulkhead',[0,.12,.33,.60,.83,1],[-1,-.95,-.7,0,.7,.95,1],lambda t,u:(u*(.752+.005*t),.665+.191*t,.656+.368*t),BED,COL_BED,None,None,(0,1,0),.025,.006)
for j,z in enumerate([.748,.845,.938]):
    y=.665+.191*(z-.656)/.368+.015
    tube('SM_EC_BedBulkheadRib_'+str(j),[(-.715,y,z),(-.68,y+.010,z),(.68,y+.010,z),(.715,y,z)],.015,BED,COL_BED,res=1)

# Rear tailgate has subtly bowed sheet, black center plate pocket, broad red bands.
def tail_width(z):return .874-.034*abs((z-.70)/.31)**1.4-.014*max(0,(z-.85)/.115)**2
def tail_fn(z,u):
    w=tail_width(z)
    x=u*w;y=2.505-.047*abs(u)**4-.032*((z-.70)/.31)**2
    # recessed central plate well
    # Plate bezel encloses the shallow pocket; avoid a second coincident painted recess surface.
    y+=0
    return (x,y,z)
zrows=[.391,.414,.48,.548,.563,.58,.67,.745,.756,.78,.85,.927,.964]
ux=[-1,-.99,-.975,-.95,-.9,-.75,-.55,-.4,-.23,-.209,-.18,0,.18,.209,.23,.4,.55,.75,.9,.95,.975,.99,1]
tail=grid('SM_EC_Tailgate',zrows,ux,tail_fn,PAINT,COL_REAR,None,None,(0,1,0),.011,.003)
# Sample the actual panel grid continuously to keep decal paint flush.
def tail_surface(z,u):
    i=max(0,min(len(zrows)-2,bisect_right(zrows,z)-1));j=max(0,min(len(ux)-2,bisect_right(ux,u)-1))
    a,b=zrows[i],zrows[i+1];c,d=ux[j],ux[j+1]
    t=max(0,min(1,(z-a)/(b-a)));q=max(0,min(1,(u-c)/(d-c)))
    A=Vector(tail_fn(a,c));B=Vector(tail_fn(b,c));C=Vector(tail_fn(b,d));D=Vector(tail_fn(a,d))
    return tuple(A.lerp(B,t).lerp(D.lerp(C,t),q))
# Paint overlay tracks actual tailgate curvature with constant tailgate stripe width.
for s,suf in [(-1,'L'),(1,'R')]:
    for x1,x2,tag in [(.065,.392,'Main'),(.051,.055,'Inner'),(.401,.405,'Outer')]:
        def tstripe(z,t):
            w=tail_width(z);x=s*(x1+(x2-x1)*t)
            v=Vector(tail_surface(z,x/w));v.y+=.00085
            return tuple(v)
        grid('SM_EC_TailgateStripe_'+suf+'_'+tag,[.415,.45,.548,.563,.58,.67,.745,.756,.78,.85,.927,.950],[0,.25,.75,1],tstripe,RED,COL_REAR,tail,None,(0,1,0),0,0)
box('SM_EC_TailgateInside',(0,2.463,.812),(1.532,.035,.302),BED,COL_BED,tail,.015)
for j,z in enumerate([.710,.804,.886]):
    tube('SM_EC_TailgateRib_'+str(j),[(-.698,2.442,z),(-.66,2.435,z),(.66,2.435,z),(.698,2.442,z)],.012,BED,COL_BED,tail,res=1)
tube('SM_EC_TailgateTopChrome',[(x,y,z+.005) for x,y,z in [tail_fn(.964,u) for u in [-1,-.98,-.9,-.7,-.4,0,.4,.7,.9,.98,1]]],.008,CHROME,COL_REAR,tail,res=2)
# inset registration panel, rounded chrome outline and actual prop text.
box('SM_EC_PlatePocket',(0,2.508,.650),(.400,.013,.199),DARK,COL_REAR,tail,.020)
# Chrome surround using actual rounded perimeter polyline.
def rounded_rect(cx,cz,w,h,r,y):
    ps=[]
    for x,z,a in [(cx+w/2-r,cz+h/2-r,0),(cx-w/2+r,cz+h/2-r,90),(cx-w/2+r,cz-h/2+r,180),(cx+w/2-r,cz-h/2+r,270)]:
        for i in range(8):
            t=math.radians(a+i*90/7)
            ps.append((x+r*cos(t),y,z+r*sin(t)))
    return ps
tube('SM_EC_PlateChrome',rounded_rect(0,.650,.400,.200,.025,2.515),.008,CHROME,COL_REAR,tail,True,2)
box('SM_EC_PlateBacking',(0,2.513,.654),(.331,.009,.157),PLATEGRAY,COL_REAR,tail,.005)
pmesh=mesh('SM_EC_Plate',[(-.1645,2.519,.5765),(.1645,2.519,.5765),(.1645,2.519,.7315),(-.1645,2.519,.7315)],[(0,1,2,3)],PLATE,COL_REAR,tail,None,False,False,(0,1,0))
for p in pmesh.data.polygons:
    for li in p.loop_indices:
        co=pmesh.data.vertices[pmesh.data.loops[li].vertex_index].co
        pmesh.data.uv_layers.active.data[li].uv=((.1645-co.x)/.329,(co.z-.5765)/.155)
platepath=os.path.join(ROOT,'Textures','Plate.png')
if os.path.exists(platepath):
    im=bpy.data.images.load(platepath,check_existing=True);im.pack()
    nodes=PLATE.node_tree.nodes;tn=nodes.new('ShaderNodeTexImage');tn.image=im
    PLATE.node_tree.links.new(tn.outputs['Color'],nodes.get('Principled BSDF').inputs['Base Color'])
for x in [-.125,.125]:
    cylinder('SM_EC_PlateScrew_'+str(x),(x,2.522,.720),.004,.006,CHROMEDARK,COL_REAR,tail,'Y',12,.0005)
ss_badge('SM_EC_RearSS',(-.651,2.497,.596),RED,COL_REAR,tail,0)

# Curved quarter returns close the thin tailgate-to-body seam while remaining distinct.
for s,suf in [(-1,'L'),(1,'R')]:
    def ret(z,t):
        tailp=Vector(tail_fn(z,s))
        zt=max(0,min(1,(z-interp(2.51,3))/(interp(2.51,2)-interp(2.51,3))))
        sidep=Vector((s*side_x(2.51,z),2.51-rear_corner_roll(2.51)*zt**1.8,z))
        p=tailp.lerp(sidep,t);p.y+=.002*sin(pi*t)
        return tuple(p)
    grid('SM_EC_RearCornerReturn_'+suf,[.391,.414,.48,.58,.67,.78,.85,.927,.964],[0,.25,.5,.75,1],ret,PAINT,COL_REAR,None,None,(s,1,0),.006,.002)

# Front fascia has a wide V-pattern horizontal black grille and one rectangle per side.
# Longitudinal grille sweep gives slight point in plan exactly like front-on prop.
front=empty('SM_EC_FrontFascia',(0,-2.423,.735),COL_FRONT)
# body surround main backing, actual opening and horizontal strip positions
def front_y(x):
    ax=abs(x);return -2.430+.030*(ax/.870)+.016*max(0,(ax-.77)/.10)**2
def fbox(name,x0,x1,z0,z1,depth,material,parent=front,bev=.002):
    stations=[]
    for x in sorted(set([x0,x1]+[q for q in (-.83,-.77,0,.77,.83) if x0<q<x1])):
        y=front_y(x)
        stations.append([(x,y,z0),(x,y-depth,z0),(x,y-depth,z1),(x,y,z1)])
    return ringloft(name,stations,material,COL_FRONT,parent,min(bev,min(abs(depth),z1-z0)*.25))
fbox('SM_EC_GrilleBack',-.487,.487,.650,.906,-.048,DARK,front,.004)
# Each slat is a continuous V ridge, joined as a single mesh with closed cross sections.
gv=[];gf=[]
for j in range(12):
    z=.666+j*.0194
    rings=[[(x,front_y(x)-.006,z-.004),(x,front_y(x)-.020,z-.004),(x,front_y(x)-.020,z+.0035),(x,front_y(x)-.008,z+.005)] for x in [-.476,0,.476]]
    n=4;off=len(gv);gv += [pt for row in rings for pt in row]
    fs=[(0,3,2,1)]+[(r*n+k,(r+1)*n+k,(r+1)*n+(k+1)%4,r*n+(k+1)%4) for r in range(2) for k in range(4)]+[(8,9,10,11)]
    gf += [tuple(off+i for i in f) for f in fs]
mesh('SM_EC_GrilleSlats',gv,gf,SLAT,COL_FRONT,front,None,True,True,None,0,.0009)
# Real narrow black divider at point and upper/lower surround.
fbox('SM_EC_GrilleTop',-.860,.860,.906,.946,.015,PAINT,front,.004)
fbox('SM_EC_GrilleLower',-.860,.860,.621,.656,.009,PAINT,front,.004)
box('SM_EC_GrilleRidge',(0,-2.454,.782),(.010,.020,.245),DARK,COL_FRONT,front,.003)
fbox('SM_EC_FrontValance',-.860,.860,.548,.626,-.055,PAINT,front,.004)
# Header closes front hood lip and continues the red stripe down onto its visible upper face.
def header(t,u):
    p=Vector(hood_fn(-2.435,u));x=p.x
    q=Vector((x,front_y(x)-.012,.946))
    return tuple(p.lerp(q,t))
grid('SM_EC_HoodHeader',[0,.18,.7,1],hood_u,header,PAINT,COL_FRONT,front,None,(0,0,1),.005,0)
for s,suf in [(-1,'L'),(1,'R')]:
    for x1,x2,tag in [(.068,.343,'Main'),(.056,.060,'Inner'),(.351,.355,'Outer')]:
        def hdrstripe(t,u):
            x=s*(x1+(x2-x1)*u);p=Vector(header(t,x/hood_width(-2.435)));p.z+=.0008;p.y-=.0003;return tuple(p)
        grid('SM_EC_HeaderStripe_'+suf+'_'+tag,[0,.18,.7,1],[0,.3,.7,1],hdrstripe,RED,COL_FRONT,front,None,(0,0,1),0,0)
for s,suf in [(-1,'L'),(1,'R')]:
    # Head lamp housings and narrow clear turn indicator, no red tape.
    x=s*.682;Y=front_y(x)-.006
    box('SM_EC_HeadHousing_'+suf,(x,Y,.788),(.355,.075,.238),DARK,COL_FRONT,front,.012)
    box('SM_EC_HeadBezel_'+suf,(x+s*.045,Y-.041,.799),(.257,.025,.166),CHROMEDARK,COL_FRONT,front,.014)
    box('JEC_Light_Head_'+suf,(x+s*.045,Y-.054,.799),(.231,.024,.145),HEAD,COL_FRONT,front,.014)
    # Fluted headlamp lens: 16 machined fine vertical lines of subtle glass/silver.
    ribs=[((x+s*.045+j*.012,Y-.068,.801),(.0017,.0025,.118)) for j in range(-8,9)]
    batch_boxes('SM_EC_HeadLensFlutes_'+suf,ribs,REVERSE,COL_FRONT,front,0)
    xx=s*.505
    box('SM_EC_IndicatorBezel_'+suf,(xx,Y-.031,.795),(.089,.021,.169),DARK,COL_FRONT,front,.006)
    box('JEC_Light_Amber_Front_'+suf,(xx,Y-.046,.795),(.071,.021,.149),SIGNAL,COL_FRONT,front,.007)
    batch_boxes('SM_EC_FrontSignalFlutes_'+suf,[((xx+j*.010,Y-.058,.795),(.0016,.002,.128)) for j in range(-3,4)],REVERSE,COL_FRONT,front,0)
    # Corner marker wraps to outer flank, angular rectangular amber assembly.
    side_xx=s*.867
    box('SM_EC_MarkerGasket_'+suf,(side_xx,-2.356,.787),(.036,.137,.183),DARK,COL_FRONT,front,.008)
    box('JEC_Light_Amber_Marker_'+suf,(side_xx+s*.018,-2.360,.788),(.035,.118,.165),AMBER,COL_FRONT,front,.011)
    batch_boxes('SM_EC_CornerFlutes_'+suf,[((side_xx+s*.036,-2.360+i*.018,.788),(.003,.002,.128)) for i in range(-2,3)],AMBER,COL_FRONT,front,0)
    # thin lower side wrap closes fender nose above bumper
    # A small wrapped body-colour corner closes the nose sheet behind the lamp.
    box('SM_EC_FrontFenderCorner_'+suf,(s*.843,-2.384,.574),(.073,.123,.093),PAINT,COL_FRONT,front,.012)

# Swept, rounded chrome bumper with black rub strip, actual rectangular guards.
# 1981 rear lights reside inside bumper, not on tailgate.
def bumper_sweep(name,xs,prof,matl,col,parent,front_side=True,bev=.006):
    stations=[]
    for x in xs:
        # Edge curves back from the V-shaped face.
        if front_side:base=-2.555+.065*(abs(x)/.92)**1.5 + .11*max(0,(abs(x)-.85)/.07)**2
        else:base=2.615-.065*(abs(x)/.92)**1.5 - .115*max(0,(abs(x)-.85)/.07)**2
        q=max(0,min(1,(abs(x)-.835)/.081));roll=q*q*(3-2*q)
        base+=(.024*roll if front_side else -.024*roll)
        zc=.437 # common wrap center gives contiguous top/bottom chrome/recess transition
        # Smoothly roll back the corner end cap, not round the recognizable rectangular bumper face.
        stations.append([(x,base+(dy*(1-.12*roll) if front_side else -dy*(1-.12*roll)),zc+(z-zc)*(1-.18*roll)) for dy,z in prof])
    return ringloft(name,stations,matl,col,parent,bev)
bf=empty('SM_EC_Bumper_Front',(0,-2.490,.455),COL_FRONT)
xbum=[-.916,-.907,-.896,-.878,-.855,-.833,-.64,-.33,0,.33,.64,.833,.855,.878,.896,.907,.916]
prof=[(.021,.330),(.004,.355),(0,.393),(0,.481),(.012,.521),(.041,.548),(.115,.548),(.148,.525),(.152,.380),(.123,.333)]
bumper_sweep('SM_EC_FrontChrome',xbum,prof,CHROME,COL_FRONT,bf,True,.008)
rubprof=[(-.008,.443),(-.011,.476),(.003,.490),(.022,.484),(.025,.448),(.009,.439)]
bumper_sweep('SM_EC_FrontRubberStrip',xbum,rubprof,RUBBER,COL_FRONT,bf,True,.003)
for s,suf in [(-1,'L'),(1,'R')]:
    x=s*.244;y=-2.548+.065*(abs(x)/.92)**1.5
    box('SM_EC_FrontGuardChrome_'+suf,(x,y-.012,.414),(.065,.073,.178),CHROME,COL_FRONT,bf,.012)
    box('SM_EC_FrontGuardRubber_'+suf,(x,y-.055,.414),(.044,.018,.152),RUBBER,COL_FRONT,bf,.006)
# Rear bumper segmented rail above/below real lamp recess, central chrome face.
br=empty('SM_EC_Bumper_Rear',(0,2.560,.425),COL_REAR)
bumper_sweep('SM_EC_RearChromeTop',xbum,[(0,.478),(.007,.525),(.036,.548),(.139,.548),(.150,.515),(.147,.478)],CHROME,COL_REAR,br,False,.006)
bumper_sweep('SM_EC_RearChromeBottom',xbum,[(0,.322),(.005,.365),(.025,.383),(.145,.383),(.143,.330),(.117,.319)],CHROME,COL_REAR,br,False,.006)
for a,b,tag in [(-.916,-.828,'L_End'),(-.395,.395,'Center'),(.828,.916,'R_End')]:
    xspecial=[a,(a+b)/2,b]
    bumper_sweep('SM_EC_RearChrome_'+tag,xspecial,[(0,.362),(0,.491),(.110,.491),(.136,.360)],CHROME,COL_REAR,br,False,.005)
for s,suf in [(-1,'L'),(1,'R')]:
    yy=2.615-.065*(.60/.92)**1.5
    box('SM_EC_RearLampGasket_'+suf,(s*.614,yy-.032,.428),(.429,.035,.116),DARK,COL_REAR,br,.013)
    box('JEC_Light_Brake_'+suf,(s*.666,yy-.003,.428),(.297,.018,.087),BRAKE,COL_REAR,br,.011)
    box('JEC_Light_Reverse_'+suf,(s*.462,yy-.003,.428),(.096,.018,.087),REVERSE,COL_REAR,br,.008)
    tube('SM_EC_RearLampChrome_'+suf,rounded_rect(s*.614,.428,.431,.113,.018,yy+.005),.006,CHROME,COL_REAR,br,True,1)
    # Lens facets and separate rubber bumper guard.
    batch_boxes('SM_EC_RearLensFacets_'+suf,[((s*(.541+i*.021),yy+.007,.428),(.002,.002,.071)) for i in range(13)],BRAKE,COL_REAR,br,0)
    xx=s*.373;yg=2.615-.065*(abs(xx)/.92)**1.5
    box('SM_EC_RearGuardChrome_'+suf,(xx,yg+.018,.409),(.067,.080,.187),CHROME,COL_REAR,br,.009)
    box('SM_EC_RearGuardRubber_'+suf,(xx,yg+.064,.409),(.044,.017,.155),RUBBER,COL_REAR,br,.006)

# Dark mechanical underside and engine bay volumes visible only after damage.
box('SM_EC_Underfloor',(0,.05,.265),(1.456,4.430,.090),INNER,COL_UNDER,None,.035)
for s,suf in [(-1,'L'),(1,'R')]:
    box('SM_EC_FrameRail_'+suf,(s*.515,.030,.232),(.108,3.98,.120),ENGINEBLACK,COL_UNDER,None,.018)
    # Exhaust pipe outlet is a visual prop only; anchors at actual outlets.
    tube('SM_EC_ExhaustPipe_'+suf,[(s*.60,1.585,.250),(s*.60,2.11,.228),(s*.705,2.405,.222),(s*.705,2.455,.225)],.027,CHROMEDARK,COL_UNDER,res=2)
    cylinder('SM_EC_ExhaustDark_'+suf,(s*.705,2.455,.225),.020,.007,RUBBER,COL_UNDER,None,'Y',20,.001)
    empty('JEC_Exhaust_'+suf,(s*.705,2.465,.225),COL_PROXY)
box('SM_EC_EngineBayFloor',(0,-1.604,.458),(1.465,1.439,.077),INNER,COL_UNDER,None,.025)
box('SM_EC_Firewall',(0,-.752,.760),(1.490,.056,.568),INNER,COL_UNDER,None,.026)
for s,suf in [(-1,'L'),(1,'R')]:
    box('SM_EC_EngineInnerFender_'+suf,(s*.75,-1.63,.795),(.107,1.44,.203),INNER,COL_UNDER,None,.025)
box('SM_EC_Radiator',(0,-2.240,.729),(1.244,.114,.366),ENGINEBLACK,COL_UNDER,None,.018)
box('SM_EC_EngineBlock',(0,-1.573,.641),(.620,.730,.334),ENG,COL_UNDER,None,.045)
for s,suf in [(-1,'L'),(1,'R')]:
    box('SM_EC_EngineValveCover_'+suf,(s*.255,-1.56,.795),(.232,.580,.124),CHROMEDARK,COL_UNDER,None,.024)
cylinder('SM_EC_EngineAirCleaner',(0,-1.573,.927),.242,.080,ENGINEBLACK,COL_UNDER,None,'Z',40,.012)
cylinder('SM_EC_EngineAirCleanerTrim',(0,-1.573,.968),.224,.013,CHROMEDARK,COL_UNDER,None,'Z',40,.003)
box('SM_EC_Battery',(.570,-2.025,.691),(.246,.293,.200),ENGINEBLACK,COL_UNDER,None,.010)

# Fit exact factory front/rear overhang while keeping cabin and both axles locked.
# Apply only outside wheel arches so wheel circles stay circular. Work in world metres.
bpy.context.view_layer.update()
assets=list(ASSET.all_objects)
d0=bpy.context.evaluated_depsgraph_get()
min_y,max_y=100,-100
for o in assets:
    if o.type!='MESH' or o==proxy:continue
    eo=o.evaluated_get(d0);me=eo.to_mesh()
    for v in me.vertices:
        gy=(o.matrix_world @ v.co).y;min_y=min(min_y,gy);max_y=max(max_y,gy)
    eo.to_mesh_clear()
# Preserve both arch envelopes plus wheel clearance in between.
front_cut=-1.487-.423;rear_cut=1.487+.423
def remap(y):
    if y<front_cut:return front_cut+(y-front_cut)*((-2.402-front_cut)/(min_y-front_cut))
    if y>rear_cut:return rear_cut+(y-rear_cut)*((2.719-rear_cut)/(max_y-rear_cut))
    return y
oldworld={o:o.matrix_world.copy() for o in assets}
# Reset world transforms parent-first, then reconstruct local mesh positions from exact mapped coordinates.
def depth(o):return 0 if not o.parent else depth(o.parent)+1
for o in sorted(assets,key=depth):
    old=oldworld[o];new=old.copy();new.translation.y=remap(old.translation.y);o.matrix_world=new
    bpy.context.view_layer.update()
    if o.type=='MESH':
        inv=new.inverted()
        for v in o.data.vertices:
            p=old@v.co;p.y=remap(p.y);v.co=inv@p
        o.data.update()
print('JEC_OVERHANG_REMAP',min_y,max_y,'to -2.402 / +2.719')
# Optional ground preview wheels: only visual witnesses of body clearance, NOT exported.
TIRE=mat('JEC_Preview_Tire','18191B',0,.78)
RIM=mat('JEC_Preview_Rim','494E55',.75,.28)
def preview_wheels():
    for s,suf in [(-1,'L'),(1,'R')]:
        for y,tr,w,tag in [(-1.487,.732,.215,'F'),(1.487,.735,.235,'R')]:
            x=s*tr
            # Rounded, hollow tyre cross section, metal preview spokes not production assets.
            n=56;prof=[(-.50,.207),(-.50,.279),(-.43,.310),(-.27,.332),(0,.335),(.27,.332),(.43,.310),(.50,.279),(.50,.207)]
            stations=[]
            for off,rad in prof:
                stations.append([(x+off*w,y+rad*cos(2*pi*i/n),.335+rad*sin(2*pi*i/n)) for i in range(n)])
            # torus profile closed by connecting profile first and last, not hub solid.
            v=[pt for row in stations for pt in row];f=[(j*n+i,((j+1)%len(prof))*n+i,((j+1)%len(prof))*n+(i+1)%n,j*n+(i+1)%n) for j in range(len(prof)) for i in range(n)]
            mesh('Preview_Tire_'+tag+suf,v,f,TIRE,PREVIEW,None,None,True,True)
            cylinder('Preview_Rim_'+tag+suf,(x+s*w*.49,y,.335),.210,.025,RIM,PREVIEW,None,'X',56,.003)
            cylinder('Preview_Hub_'+tag+suf,(x+s*w*.55,y,.335),.064,.025,CHROME,PREVIEW,None,'X',24,.002)
preview_wheels()

# Studio photography setup, intentionally separate from export.
FLOORMAT=mat('JEC_Preview_Floor','454A4D',.0,.60)
box('Preview_Floor',(0,0,-.06),(200,200,.11),FLOORMAT,PREVIEW,None,0)
world=bpy.data.worlds.new('JEC_StudioWorld');scene.world=world;world.use_nodes=True
world.node_tree.nodes.get('Background').inputs[0].default_value=(.19,.21,.23,1)
world.node_tree.nodes.get('Background').inputs[1].default_value=.30
def area(name,loc,power,color,size,aim,size_y=None):
    d=bpy.data.lights.new(name,'AREA');d.energy=power;d.color=color
    if size_y:d.shape='RECTANGLE';d.size=size;d.size_y=size_y
    else:d.shape='DISK';d.size=size
    o=bpy.data.objects.new(name,d);PREVIEW.objects.link(o);o.location=loc
    o.rotation_euler=(Vector(aim)-o.location).to_track_quat('-Z','Y').to_euler()
area('Preview_Key',(-4.3,-4.7,5.1),750,(1,.93,.84),5.5,(0,-.4,.7),2.3)
area('Preview_LongReflection',(4.1,.5,4.8),1000,(.88,.94,1),5.8,(0,0,.8),2.3)
area('Preview_TopStrip',(0,.5,5.3),250,(1,1,1),5.4,(0,0,0),1.3)
area('Preview_Fill',(1.6,4.4,2.6),460,(1,.94,.88),4.0,(0,.6,.7),2.4)
area('Preview_FrontFill',(0,-5,2.8),300,(.88,.94,1),4.0,(0,-.6,.6),1.6)
# neutral emissive material and lights never exported.
camd=bpy.data.cameras.new('Preview_Camera');cam=bpy.data.objects.new('Preview_Camera',camd);PREVIEW.objects.link(cam);scene.camera=cam
scene.render.engine='CYCLES';scene.cycles.samples=36;scene.cycles.use_denoising=True
scene.cycles.preview_samples=16
# CUDA/OptiX if available; safe CPU fallback.
try:
    prefs=bpy.context.preferences.addons['cycles'].preferences;prefs.compute_device_type='OPTIX';prefs.get_devices()
    usable=[d for d in prefs.devices if d.type!='CPU']
    if usable:
        for d in prefs.devices:d.use=(d.type!='CPU')
        scene.cycles.device='GPU'
except Exception as e: print('GPU fallback:',e)
scene.render.resolution_x=1440;scene.render.resolution_y=900;scene.render.resolution_percentage=100
scene.render.image_settings.file_format='PNG';scene.render.film_transparent=False
scene.view_settings.view_transform='AgX';scene.view_settings.look='AgX - Medium High Contrast';scene.view_settings.exposure=-.25
# Build object/semantic tree, count actual evaluated triangles and manifold exceptions.
bpy.context.view_layer.update()
asset_objects=list(ASSET.all_objects)
counts=[]
dg=bpy.context.evaluated_depsgraph_get()
for o in asset_objects:
    if o.type!='MESH':continue
    ev=o.evaluated_get(dg);me=ev.to_mesh();me.calc_loop_triangles()
    counts.append({'name':o.name,'vertices':len(me.vertices),'triangles':len(me.loop_triangles),'material':o.data.materials[0].name if o.data.materials else None,
      'parent':o.parent.name if o.parent else None,'submeshes':len(o.data.materials),'loc_metres':list(o.matrix_world.translation)})
    ev.to_mesh_clear()
# Ensure source and exported objects preserve explicit names, each has single material.
assert all(c['submeshes']==1 for c in counts)
assert all(c['triangles']>0 for c in counts)
# Runtime manifest uses exact HDRP material mapping names.
material_entries=[]
for name,mi in MATINFO.items():
    if name.startswith('JEC_Preview_'):continue
    material_entries.append({'name':name,'baseColor':mi['baseColor_sRGB'],'surface':'glass' if name=='JEC_Body_Glass' else 'opaque',
      'metallic':mi['metallic'],'smoothness':mi['smoothness'],'alpha':.16 if name=='JEC_Body_Glass' else 1.0,
      'baseMap':'Textures/Plate.png' if name=='JEC_Plate_Base' else '','normalMap':'Textures/VinylNormal.png' if name=='JEC_Body_RoofVinyl' else '','maskMap':'','normalScale':.38 if name=='JEC_Body_RoofVinyl' else 1,'emissionColor':mi['emissiveColor_sRGB'] or '#000000','emissionIntensity':0,
      'coatWeight':mi['coatWeight']})
with open(os.path.join(ROOT,'BodyMaterials.json'),'w',encoding='utf8') as f:json.dump({'version':1,'materials':material_entries},f,indent=2)
with open(os.path.join(ROOT,'BodyMaterialsFull.json'),'w',encoding='utf8') as f:json.dump(MATINFO,f,indent=2)
with open(os.path.join(ROOT,'BodyGeometryReport.json'),'w',encoding='utf8') as f:
    json.dump({'axes':'Blender X right; -Y front; Z up, metres, ground midpoint','wheelCenters':{'FL':[-.732,-1.487,.335],'FR':[.732,-1.487,.335],'RL':[-.735,1.487,.335],'RR':[.735,1.487,.335]},
    'body_nominal':{'length':5.121,'width':1.826,'height':1.409},'roofStripes':ROOF_STRIPES,'triangles':sum(c['triangles'] for c in counts),'meshCount':len(counts),'meshes':counts},f,indent=2)
# Save editable blend then export only authored body and semantic proxies/anchors.
bpy.ops.object.select_all(action='DESELECT')
for o in asset_objects:o.select_set(True)
bpy.context.view_layer.objects.active=hood
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(ROOT,'JesseElCamino_Body.blend'))
# Canonical Blender source, never overwrite the Unity-facing reflected packet here.
# Optional canonical FBX for offline modelling only; use export_body_unity.py for the real game packet.
if os.environ.get('JEC_CANONICAL_PREVIEW_FBX','0')=='1':
    bpy.ops.export_scene.fbx(filepath=os.path.join(ROOT,'ElCaminoBody_CanonicalPreview.fbx'),use_selection=True,
        object_types={'EMPTY','MESH'},global_scale=1.0,apply_unit_scale=True,apply_scale_options='FBX_SCALE_NONE',
        axis_forward='-Z',axis_up='Y',use_mesh_modifiers=True,mesh_smooth_type='FACE',add_leaf_bones=False,
        bake_anim=False,path_mode='AUTO',use_custom_props=True)
print('JEC_BODY_CANONICAL',len(counts),'meshes',sum(c['triangles'] for c in counts),'evaluated tris',flush=True)
# Set Renders via optional env and command, allowing fast rebuild or full orthographic review.
if os.environ.get('JEC_SKIP_RENDER','0')!='1':
    # Visual assembly only, never included in body source/FBX.
    details=os.path.join(os.path.dirname(ROOT),'Details','ElCaminoDetails.blend')
    if os.path.exists(details):
        with bpy.data.libraries.load(details,link=False) as (src,dst):
            dst.collections=['JEC_DetailAsset'] if 'JEC_DetailAsset' in src.collections else []
        for c in dst.collections:
            if c:scene.collection.children.link(c)
        for o in PREVIEW.objects:
            if o.name.startswith(('Preview_Tire_','Preview_Rim_','Preview_Hub_')):o.hide_render=True
        print('JEC_PREVIEW actual interior and wheels appended from details copy',flush=True)
    views=[('Front34',(6.2,-7.2,3.1),(0,-.1,.72),False,0),('Side',(-8.8,0,.76),(0,0,.76),True,5.98),
        ('Rear34',(-6.1,7.2,3.0),(0,.15,.75),False,0),('Front',(0,-8.6,1.53),(0,-.18,.74),True,3.5),
        ('Rear',(0,8.6,1.70),(0,.2,.75),True,3.5),('Top',(0,0,9),(0,0,.7),True,5.75)]
    pick=os.environ.get('JEC_RENDER_VIEWS','').split(',')
    os.makedirs(os.path.join(ROOT,'Preview'),exist_ok=True)
    for name,eye,target,ortho,scale in views:
        if pick[0] and name not in pick:continue
        cam.location=eye;cam.rotation_euler=(Vector(target)-cam.location).to_track_quat('-Z','Y').to_euler()
        if name=='Top':
            cam.rotation_euler=(0,0,pi/2) # landscape, nose on left
        camd.type='ORTHO' if ortho else 'PERSP'
        camd.ortho_scale=scale if ortho else 6
        camd.lens=52
        scene.render.filepath=os.path.join(ROOT,'Preview','Body_'+name+'.png')
        bpy.ops.render.render(write_still=True)
print('JEC_BODY_DONE',flush=True)
