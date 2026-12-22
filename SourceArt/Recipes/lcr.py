"""Static inventory prop. Blender 5.3, background mode, -- --studio for both renders.
The supplied profile reference is the drawing plane. The pivot sits in the palm.
"""
import bpy, bmesh, gzip, struct, sys
import numpy as np
from math import cos, sin, tau, pi, exp, copysign
from mathutils import Vector
from pathlib import Path
from collections import defaultdict

root=Path(__file__).resolve().parents[2]
assets=root/'Albuquerque/Assets'
proof=root.parent/'work/inventory'
proof.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene
sc.render.engine='CYCLES'
sc.cycles.samples=16
sc.cycles.max_bounces=4
sc.cycles.use_denoising=True
sc.render.film_transparent=True
sc.view_settings.view_transform='AgX'
sc.view_settings.look='AgX - Medium High Contrast'
sc.render.image_settings.file_format='PNG'
sc.render.image_settings.color_mode='RGBA'
sc.world=bpy.data.worlds.new('Studio')
sc.world.use_nodes=True
sc.world.node_tree.nodes.get('Background').inputs[0].default_value=(.24,.27,.34,1)
pal={}
def mat(name,color,rough,metal,noise):
    m=bpy.data.materials.new('LCR'+name)
    m.use_nodes=True
    tree=m.node_tree
    p=tree.nodes.get('Principled BSDF')
    rgba=tuple((int(color[i:i+2],16)/255.)**2.2 for i in (0,2,4))+(1,)
    m.diffuse_color=rgba
    p.inputs['Base Color'].default_value=rgba
    p.inputs['Roughness'].default_value=rough
    p.inputs['Metallic'].default_value=metal
    if noise:
        coord=tree.nodes.new('ShaderNodeTexCoord');coord.location=(-960,0)
        tex=tree.nodes.new('ShaderNodeTexNoise');tex.location=(-740,0)
        bump=tree.nodes.new('ShaderNodeBump');bump.location=(-440,0)
        tex.inputs['Scale'].default_value=noise
        tex.inputs['Detail'].default_value=3
        bump.inputs['Strength'].default_value=.48 if name=='Rubber' else .14
        bump.inputs['Distance'].default_value=.008 if name=='Rubber' else .0012
        tree.links.new(coord.outputs['Object'],tex.inputs['Vector'])
        tree.links.new(tex.outputs['Fac'],bump.inputs['Height'])
        tree.links.new(bump.outputs[0],p.inputs['Normal'])
    pal[m.name]=m
    return m

frame=mat('Frame','424853',.31,.72,75)
poly=mat('Polymer','34383e',.43,.08,87)
rubber=mat('Rubber','202328',.55,0,66)
steel=mat('Steel','c3c4c6',.34,.86,140)
chrome=mat('Polish','dedee4',.21,.88,0)
dark=mat('Dark','0d1016',.41,.12,0)

def pos(x,y,d=0):return ((x-68)/40,d/40,(204-y)/40)
def mesh(name,verts,faces,m,smooth=False,edge=0):
    me=bpy.data.meshes.new(name)
    me.from_pydata([pos(*v) for v in verts],[],faces)
    bm=bmesh.new();bm.from_mesh(me)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    bm.to_mesh(me);bm.free()
    me.update()
    ob=bpy.data.objects.new(name,me)
    sc.collection.objects.link(ob)
    me.materials.append(m)
    for f in me.polygons:f.use_smooth=smooth and len(f.vertices)<=4
    if edge:
        b=ob.modifiers.new('Rolled rim','BEVEL')
        b.width=edge/40;b.segments=3;b.limit_method='ANGLE';b.angle_limit=.62
        b.harden_normals=True
        b=ob.modifiers.new('Planar reflections','WEIGHTED_NORMAL');b.keep_sharp=True
    return ob

def shell(name,loops,m,edge=0,ring=False):
    n=len(loops[0]);k=len(loops)*n
    faces=[]
    for a in range(0,k if ring else k-n,n):
        b=(a+n)%k
        for i in range(n):
            j=(i+1)%n
            faces.append((a+i,a+j,b+j,b+i))
    if not ring:faces.extend([tuple(range(n-1,-1,-1)),tuple(range(k-n,k))])
    return mesh(name,[v for loop in loops for v in loop],faces,m,True,edge)

def spline(points,n=4,closed=False):
    out=[]
    for i in range(len(points)-int(not closed)):
        a,b,c,d=[np.asarray(points[k%len(points) if closed else max(0,min(len(points)-1,k))]) for k in range(i-1,i+3)]
        for j in range(n):
            u=j/n
            out.append(b+.5*u*(c-a+u*(2*a-5*b+4*c-d+u*(3*b-a-3*c+d))))
    if not closed:out.append(points[-1])
    return out

def plate(name,points,w,m,e=1,d=0):
    return shell(name,[[(x,y,D) for x,y in points] for D in (d-w,d+w)],m,e)

def export():
    groups=defaultdict(list)
    dg=bpy.context.evaluated_depsgraph_get()
    for ob in sc.objects:
        if ob.type!='MESH' or ob.get('studio'):continue
        obj=ob.evaluated_get(dg);me=obj.to_mesh()
        me.calc_loop_triangles()
        key=me.materials[0].name
        for tri in me.loop_triangles:
            for i in reversed(tri.loops):
                x,y,z=obj.matrix_world @ me.vertices[me.loops[i].vertex_index].co
                nx,ny,nz=(obj.matrix_world.to_quaternion() @ me.corner_normals[i].vector).normalized()
                groups[key].append((-y*.0166,z*.0166,x*.0166,-ny,nz,nx,(x+1.7)/10.5,(z+2.35)/7.45))
        obj.to_mesh_clear()
    with (assets/'Art/LCR.abq').open('wb') as stream,gzip.GzipFile(fileobj=stream,mode='wb',mtime=0) as f:
        def num(i):f.write(struct.pack('<i',i))
        num(len(groups))
        for key in sorted(groups):
            num(len(key));f.write(key.encode())
            verts,index=np.unique(np.asarray(groups[key],dtype='<f4').round(7),axis=0,return_inverse=True)
            print(key,len(verts),len(index)//3,'triangles')
            num(len(verts));num(index.size)
            f.write(verts.tobytes());f.write(index.astype('<i4').tobytes())

def signed(a,p):return copysign(abs(a)**p,a)
# Rounded rubber contour, asymmetric heel, finger relief and flared shoulder.
grip=spline([(76,86,118,17),(80,65,123,24),(89,58,125,27),(110,53,134,30),
    (129,48,154,32),(144,42,164,34),(169,31,166,35),(190,22,171,35),
    (196,19,167,35),(198,18,137,35),(204,16,124,35),(218,11,117,35),
    (232,9,120,35),(242,9,125,35),(247,9,119,35),(256,11,110,34),
    (264,15,106,32),(273,26,105,29),(278,46,104,26),(282,67,104,20),(288,88,102,12),(290,96,100,3)],3)
def griploop(y,l,r,w):
    return [((l+r+(r-l)*signed(cos(a),.8))/2,y,w*signed(sin(a),.8)) for a in np.arange(48)*tau/48]
shell('Grip',[griploop(*p) for p in grip],poly)
if '--grip' in sys.argv:
    export()
    raise SystemExit(0)

def spindle(name,x,y,d,profile,m,side=False,n=44):
    def points(t,r):
        for i in range(n):
            a=i*tau/n
            u,v=r*cos(a),r*sin(a)
            yield (x+u,y+v,d+t) if side else (x+t,y+v,d+u)
    return shell(name,[list(points(*p)) for p in profile],m)
def disc(name,x,y,d,r,t,m):
    b=min(r*.17,.65,t*.25)
    return spindle(name,x,y,d,[(-t*.5,r-b),(-t*.5+b,r),(t*.5-b,r),(t*.5,r-b)],m,True,24)
def ring(name,x,y,d,r,b,m,side=False):
    sections=[]
    for j in range(8):
        offset=b*sin(tau*j/8)
        radius=r+b*cos(tau*j/8)
        pts=[]
        for i in range(36):
            u,v=radius*cos(tau*i/36),radius*sin(tau*i/36)
            pts.append((x+u,y+v,d+offset) if side else (x+offset,y+v,d+u))
        sections.append(pts)
    return shell(name,sections,m,ring=True)

# Arched frame around the contrasting steel insert.
plate('Upper',[(74,92),(81,73),(90,59),(101,48),(117,37),(136,29),(151,20),
    (161,13),(174,12),(301,10),(310,11),(327,17),(396,18),(404,23),(399,55),(393,76),(345,77),
    (334,82),(326,89),(321,98),(320,125),(313,126),(188,128),(155,123),
    (134,112),(123,89),(143,71),(148,86),(154,94),(166,101),(183,106),
    (291,105),(295,102),(295,31),(292,27),(195,29),(164,38),(151,47),
    (139,61),(129,72),(128,82)],18.5,frame,1.5)
# Separate gently rounded lower and rear castings.
plate('Lower',[(83,82),(94,60),(115,45),(134,36),(153,25),(166,18),(170,34),(150,43),
    (140,55),(137,69),(141,82),(150,91),(166,98),(191,99),(192,107),
    (293,107),(313,114),(318,122),(318,138),(307,140),(291,139),
    (269,134),(227,130),(208,129),(186,133),(175,139),(163,153),(158,161),
    (136,152),(100,125)],22,poly,2.1)
plate('Rear casting',[(75,97),(80,76),(88,62),(102,47),(120,36),(140,27),(156,16),
    (168,14),(171,32),(153,41),(145,48),(137,60),(135,70),(138,82),
    (146,91),(155,98),(162,110),(173,120),(192,124),(320,123),
    (320,136),(303,136),(277,133),(253,130),(224,128),(200,129),(185,133),
    (174,141),(163,156),(143,141),(120,116)],24.6,poly,1.5)
plate('Top rail',[(168,12),(302,9),(310,10),(320,14),(326,18),(169,19)],14,frame,1.2)
plate('Top moulding',[(175,12),(305,9),(314,12),(176,15)],6,poly,.5)
# Rounded shoulder behind silver flutes.
spindle('Shield',139,67,0,[(0,5),(2,13),(7,20),(14,26),(24,30),(38,32),(51,33),(54,31)],frame)
spindle('Rear collar',165,67,0,[(0,2),(2,10),(6,17),(11,20),(25,23),(29,21)],frame)
spindle('Rear ring',191,67,0,[(0,29),(2,32),(4,33),(6,32)],dark)
spindle('Pivot',194,67,0,[(0,33),(1,36),(4,36),(6,33)],chrome)
spindle('Front ring',292,66,0,[(0,33),(1,36),(4,34),(6,31)],dark)

# Fluted brushed finish with a softly rolled lip at either edge.
loops=[]
for x,rad,k in [(197,34,0),(198,36,0),(200,37,0),(220,37,0),(228,37,0),
         (231,37,.04),(234,37,.21),(237,37,.48),(240,37,.73),(244,37,.96),
         (248,37,1),(270,37,1),(290,37,1),(292,36.5,.9),(293,35,.77)]:
    loop=[]
    for i in range(100):
        a=tau*i/100
        f=max(0,-cos(5*a))
        r=rad-k*5.2*f**.72
        loop.append((x,67+sin(a)*r,-cos(a)*r))
    loops.append(loop)
shell('Flutes',loops,steel)
for i in range(5):
    ang=(i+.065)*tau/5
    def detent(x,n):
        return [(x,67+sin(ang)*n+cos(ang)*q,-cos(ang)*n+sin(ang)*q)
                for q in (-4.2,4.2)]
    shell('Index',[[*detent(x,35),*detent(x,37.28)[::-1]] for x in (210,221)],frame,.25)
    shell('Cutout',[[*detent(x,36),*detent(x,t)[::-1]] for x,t in ((205,36.8),(208,37.45),(216,37.34))],steel,.18)

# Profile and contrasting top facet of the short nose.
plate('Underlug',[(294,23),(348,19),(399,19),(404,23),(401,56),(393,76),
    (344,77),(331,81),(317,98),(298,102),(296,96)],17,frame,2)
spindle('Nose',294,41,0,[(0,20.4),(3,20.8),(16,20.8),(56,21),(101,21),(107,20.8),
    (109,20.4),(111,18.5),(112,17.4)],frame)
spindle('Lip',403,41,0,[(0,15),(2,17),(3.5,17),(4.5,15)],frame)
spindle('Inset',407,41,0,[(0,12),(.6,12),(.8,11)],dark)
ring('Rim',407.5,41,0,12,.5,steel)
spindle('Shadow',407.7,41,0,[(0,9),(.25,8)],dark,n=32)
plate('Ramp',[(349,22),(352,14),(356,12),(393,3),(400,4),(403,9),(403,20)],7,frame,1.1)
plate('Front facet',[(352,20),(354,15),(394,5),(397,8),(398,13),(382,12),(374,18)],7.5,steel,.7)
plate('Blade',[(356,12),(393,3),(401,4),(402,10),(383,10),(369,14)],3.5,poly,.7)


# Single continuous loop around the curved lower opening.
outside=spline([(172,131),(164,149),(162,177),(170,197),(188,207),(215,209),
    (245,202),(268,188),(285,171),(298,150),(293,135),(260,124),(218,124),(194,126)],4,True)
inside=spline([(182,138),(169,149),(166,174),(177,191),(192,197),(213,198),
    (242,191),(260,180),(273,167),(278,154),(274,144),(252,135),(219,132),(198,133)],4,True)
shell('Guard',[[(x,y,j) for x,y in loop] for j,loop in [(-11,outside),(-11,inside),
    (11,inside),(11,outside)]],poly,1.9,True)
plate('Silver crescent',[(182,138),(201,131),(226,128),(220,135),(216,142),(213,151),
    (213,158),(216,166),(220,172),(226,177),(234,180),(236,184),(231,185),
    (222,182),(216,177),(211,171),(207,162),(204,149),(195,147),(188,144)],7,steel,1.4)

for s in [-1,1]:
    for x,y,r in [(159,29,5.5),(144,101,4.2)]:
        disc('Bushing',x,y,s*24.4,r,1.7,frame)
        disc('Pin',x,y,s*25.55,r*.62,1.1,dark)
        ring('Pin rim',x,y,s*25.2,r*.78,.35,steel,True)
    disc('Crest seat',119,61,s*24.9,12.5,2,frame)
    disc('Crest',119,61,s*25.7,11.5,1.25,dark)
    ring('Crest edge',119,61,s*26.2,11.2,.37,frame,True)
    for k in (-1,1):
        wing=[(119+k*x,61+y) for x,y in ((0,-3),(7,-6),(9,-9),(8,-2),(6,2),(4,1),(3,6),(0,9))]
        plate('Insignia',wing,.4,frame,.2,s*26.5)
    disc('Medallion',119,60,s*26.9,3.8,.8,poly)
    for x in [245,261,283,293]:
        disc('Mark',x,114,s*22.05,1.8,.6,dark)
    for x in [253,275]:
        disc('Pin',x,114,s*22.25,2.1,.7,frame)
        ring('Pin groove',x,114,s*22.54,1.7,.3,dark,True)
    for x in [152,156]:
        disc('Pivot detail',x,55,s*18,1.6,.8,poly)

    disc('Blade pin',389,14,s*7.7,2.6,.65,frame)
    disc('Blade pin centre',389,14,s*8.1,1.45,.36,dark)
for j in range(10):
    t=j*3.1
    plate('Blade grooves',[(358+t,12.5-t*.24),(358.7+t,12.35-t*.24),
          (361.5+t,15-t*.24),(360.8+t,15.2-t*.24)],4.6,frame,.1)

# Graphic relief. Converted into a mesh here, no font dependency in the scene.
def stamp(label,x,y,d,w,h,m):
    cu=bpy.data.curves.new('Lettering','FONT');cu.body=label
    cu.align_x='CENTER';cu.align_y='CENTER'
    cu.shear=.2;cu.resolution_u=3;cu.space_character=1.07
    cu.extrude=.008
    ob=bpy.data.objects.new('Lettering',cu);sc.collection.objects.link(ob)
    ob.location=pos(x,y,d)
    cu.materials.append(m)
    bpy.context.view_layer.objects.active=ob
    ob.select_set(True)
    bpy.ops.object.convert(target='MESH')
    ob.select_set(False)
    ob.scale.x=w/40/ob.dimensions.x;ob.scale.y=h/40/ob.dimensions.y
    ob.rotation_euler.x=pi*.5
    return ob
stamp('RUGER  LCR',351,41,-21.04,73,7.6,poly)
stamp('.38 SPECIAL',373,67,-18.54,34,4.7,poly)

# Form the patterned inset with its own continuous layer of faceted ridges.
# The rubber stays within the hand silhouette and follows the heel curvature.
grip=np.array(grip)
edge=np.array([(154,67,81),(159,55,92),(166,45,103),(177,38,116),
       (190,32,124),(198,27,118),(207,22,110),(221,19,104),
       (239,17,105),(247,18,104),(257,22,99),(266,30,96),
       (273,47,94),(278,67,92),(282,84,91)])
def rubberpoint(x,y,dh,s):
    l,r,w=[np.interp(y,grip[:,0],col) for col in grip.T[1:]]
    q=min(.998,abs(2*x-l-r)/(r-l))
    return (x,y,s*(w*(1-q**2.5)**.4+dh))
for s in [-1,1]:
    V=[];F=[]
    rng=np.random.default_rng(38)
    nx,ny=38,49
    for j in range(ny+1):
        y=154+128*j/ny
        l,r=[np.interp(y,edge[:,0],col) for col in edge.T[1:]]
        for i in range(nx+1):
            bound=i in (0,nx) or j in (0,ny)
            u=i if bound else i+rng.uniform(-.27,.27)+(.38 if j%2 else 0)
            h=-.35 if bound else rng.uniform(.14,1.13)
            V.append(rubberpoint(l+(r-l)*u/nx,y if bound else y+rng.uniform(-.35,.35),h,s))
            k=len(V)-1
            if j and i:
                a=(k-nx-2,k-nx-1,k,k-1)
                if s<0:a=a[::-1]
                F.extend([(a[0],a[1],a[2]),(a[0],a[2],a[3])])
    mesh('Pebbled insert',V,F,rubber)

export()


if '--mesh' in sys.argv:raise SystemExit(0)

def aim(o,location,target=Vector(pos(208,146))):
    o.location=Vector(location)+target
    o.rotation_euler=(target-o.location).to_track_quat('-Z','Y').to_euler()
def softbox(loc,w,h,power,color):
    lamp=bpy.data.lights.new('Softbox','AREA')
    lamp.shape='RECTANGLE';lamp.size=w;lamp.size_y=h
    lamp.energy=power;lamp.color=color
    obj=bpy.data.objects.new('Softbox',lamp);sc.collection.objects.link(obj)
    aim(obj,loc)
softbox((-4,-5,6),4,13,700,(.88,.94,1))
softbox((-1,-6,-4),8,2,360,(.86,.94,1))
softbox((5,-3,1),2,9,340,(1,.93,.86))
softbox((0,-4,12),11,3,640,(1,.94,.87))
softbox((2,6,6),7,8,740,(.85,.94,1))
softbox((-7,-3,-5),6,1.5,170,(.94,.97,1))
softbox((-6,.2,2),1.2,8,355,(1,.89,.73))
softbox((2,.4,-6),5,1.1,220,(.83,.9,1))
cam=bpy.data.cameras.new('Profile')
sc.camera=bpy.data.objects.new('Camera',cam)
sc.collection.objects.link(sc.camera)
cam.type='ORTHO';cam.ortho_scale=10.72
aim(sc.camera,(0,-32,0))
sc.render.resolution_x=760;sc.render.resolution_y=530
sc.render.resolution_percentage=100
sc.render.filepath=str(assets/'Interface/Resources/NM/LCR.png')
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(root/'SourceArt/LCR.blend'),compress=True,relative_remap=True)
bpy.ops.render.render(write_still=True)
if '--studio' in sys.argv or '--preview' in sys.argv:
    preview='--preview' in sys.argv
    sc.render.resolution_x=960 if preview else 1920
    sc.render.resolution_y=540 if preview else 1080
    sc.render.film_transparent=False
    cam.type='PERSP';cam.lens=107
    sc.cycles.samples=6 if preview else 20
    aim(sc.camera,(20,-34,11),Vector(pos(197,136)))
    # Keep neutral reflections while presenting the silhouette against a dark background.
    nodes=sc.world.node_tree.nodes
    links=sc.world.node_tree.links
    path=nodes.new('ShaderNodeLightPath')
    mix=nodes.new('ShaderNodeMixRGB')
    mix.inputs[1].default_value=(.24,.27,.34,1)
    mix.inputs[2].default_value=(.028,.034,.049,1)
    links.new(path.outputs['Is Camera Ray'],mix.inputs[0])
    links.new(mix.outputs[0],nodes.get('Background').inputs[0])
    sc.render.filepath=str(proof/'LCRStudio.png')
    bpy.ops.render.render(write_still=True)
