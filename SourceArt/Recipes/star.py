"""Blender 5.3. Run star_art.py first, then blender -b --factory-startup --python star.py -- --views.
Somsoung Star. 650 x 1250 elevation, contact envelope 53 x 104 x 11.9 mm.
"""
import bpy, math, struct, gzip, json, sys
import numpy as np
from math import sin, cos, pi
from pathlib import Path
from mathutils import Vector
from collections import defaultdict

root=Path(__file__).resolve().parents[2]
assets=root/'Albuquerque/Assets'
out=assets/'Interface/Resources/NM'
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene
sc.render.engine='CYCLES'
sc.cycles.samples=9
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
def mat(name,color,rough=.41,metal=0,light=0):
    m=bpy.data.materials.new(name)
    m.use_nodes=True
    p=m.node_tree.nodes.get('Principled BSDF')
    rgba=tuple((int(color[i:i+2],16)/255.)**2.2 for i in (0,2,4))+(1,)
    p.inputs['Base Color'].default_value=rgba
    p.inputs['Roughness'].default_value=rough
    p.inputs['Metallic'].default_value=metal
    if light:
        p.inputs['Emission Color'].default_value=rgba
        p.inputs['Emission Strength'].default_value=light
    pal[name]=m
    return m
def paint(name):
    m=mat(name,'ffffff',.255)
    tree=m.node_tree
    tex=tree.nodes.new('ShaderNodeTexImage')
    tex.image=bpy.data.images.load(str(out/(name+'.png')))
    tex.location=(-550,140)
    tree.links.new(tex.outputs[0],tree.nodes.get('Principled BSDF').inputs['Base Color'])
    return m

front=paint('StarFront')
back=paint('StarBack')
blush=mat('StarRose','ec92a6',.32,.34)
rim=mat('StarTrim','d38a99',.175,.84)
silver=mat('StarChrome','ddd8d6',.19,.87)
dark=mat('StarDark','261b26',.46,.17)
glass=mat('StarLens','14203a',.105,.4)
lcd=mat('StarLCD','110914',.29)
def pos(x,y,d):
    return ((x-325)/100,-d/100,(625-y)/100)
def mesh(name,verts,faces,m,smooth=False):
    me=bpy.data.meshes.new(name)
    me.from_pydata(verts,[],faces)
    me.update()
    ob=bpy.data.objects.new(name,me)
    sc.collection.objects.link(ob)
    me.materials.append(m)
    if smooth:
        for f in me.polygons: f.use_smooth=len(f.vertices)==4
    return ob

# Closed lozenges with subtly arched ends. Planar caps retain hard normals.
def outline(x,y,w,h,r,crown=0,n=9):
    rt,rb=r if isinstance(r,tuple) else (r,r)
    q=[]
    for i,(dx,dy) in enumerate(((1,-1),(1,1),(-1,1),(-1,-1))):
        r=min(w/2-.001,h/2-.001,rb if dy>0 else rt)
        for j in range(n+1):
            t=(i-1+j/n)*pi/2
            q.append((dx*(w*.5-r)+cos(t)*r,dy*(h*.5-r)+sin(t)*r))
        if i%2==1 and crown:
            q.extend([(dx*(w*.5-r)*(1-j/9),dy*h*.5) for j in range(1,18)])
    return [(x+u,y+v*(1-2*crown/h*(2*u/w)**2)) for u,v in q]
def solid(name,x,y,w,h,r,layers,m,crown=0,warp=None,n=9):
    V=[];F=[]
    for d,trim in layers:
        p=outline(x,y,w-2*trim,h-2*trim,tuple(max(.01,a-trim) for a in r) if isinstance(r,tuple) else max(.01,r-trim),crown,n)
        count=len(p)
        k=len(V)
        if k:
            for i in range(count):
                a=k+i;b=k+(i+1)%count
                F.append((a-count,a,b,b-count))
        V.extend(pos(*((u,v,d) if warp is None else warp(u,v,d))) for u,v in p)
    F.extend([tuple(range(count)),tuple(range(len(V)-1,len(V)-1-count,-1))])
    return mesh(name,V,F,m,True)

def pill(name,x,y,w,h,r,d,t,m,b=.55,warp=None,n=6):
    return solid(name,x,y,w,h,r,[(d-t,0),(d-b*.68,0),(d-b*.2,b*.25),(d,b)],m,0,warp,n)
def disc(name,x,y,r,d,t,m,b=.6,sides=48):
    # Revolved profiles avoid duplicate vertices at quadrant boundaries.
    V=[];F=[]
    for Z,R in [(d-t,r-b*.32),(d-b,r),(d-b*.2,r-b*.23),(d,r-b)]:
        k=len(V)
        for i in range(sides):
            a=2*pi*i/sides
            V.append(pos(x+R*cos(a),y+R*sin(a),Z))
            if k:
                a=k+i;u=k+(i+1)%sides
                F.append((a-sides,a,u,u-sides))
    F.extend([tuple(range(sides)),tuple(range(len(V)-1,len(V)-1-sides,-1))])
    return mesh(name,V,F,m,True)


# Back shell, battery-cover seam, plated perimeter, front glass and brushed chin.
solid('Ceramic battery cover',325,625,626,1228,101,
      [(-70,44),(-69.6,32),(-67,22),(-60,12),(-48,4),(-34,1),(-19,0),(-13,2)],back,n=17)
solid('Cover split',325,625,624,1226,99,[(-16,1),(-8,0)],dark,n=14)
solid('Rose gold rail',325,625,626,1228,101,
      [(-10,2),(-7,0),(24,0),(32,1),(45,5),(56,10),(61,15),(63,21),(62,25)],rim,n=17)
solid('Bright chamfer',325,625,610,1212,93,[(51,0),(54,1),(59,6)],silver,n=16)
solid('Glass seat',325,625,588,1190,82,[(60,0),(63.4,1),(64,3.8)],dark,n=15)
pill('Pearl fascia',325,558.5,578,1045,(78,4),65,3,front,1.8,n=18)
pill('Chin',325,1149,578,134,(3,73),65.3,4,blush,2,n=16)
pill('LCD gasket',325,628,479,791,7,65.6,1.1,dark,.55)
mesh('Capacitive panel',[pos(x,y,66) for x,y in [(91,238),(91,1018),(559,1018),(559,238)]],[(0,1,2,3)],lcd)

pill('Receiver',325,104,188,37,18,68.3,4,silver,4.8)
pill('Speaker felt',325,104,174,25,12,68.6,1.5,dark,1)
for j in range(-1,2):
    for i in range(-9,10):
        disc('Speaker mesh',325+i*8.6+2*(j%2),104+j*7.2,1.65,68.96,.5,silver,.24,8)
for x in [158,492]:
    pill('Key split',x,1142,133,56,28,65.9,1.1,dark,.5)
    pill('Call key',x,1142,130,53,26,68.4,3.6,blush,3.4)
    dy=3 if x==158 else -4
    pill('Phone bar',x,1136+dy,65,13,6,69.5,1.5,silver,1.2)
    for k in (-1,1):
        pill('Phone end',x+k*26,1141+dy,14,18,6,69.9,1.7,silver,1.1)
    if x==492:
        for i,j in [(-9,0),(9,0),(0,9)]:
            disc('End pips',x+i,1146+j,4,69.4,1.5,silver,.7,12)
for j,(w,h,d,t,m) in enumerate([(106,96,66,2,dark),(102,92,68,3,silver),(89,79,68.4,2,dark),(81,71,69.9,2,front)]):
    pill('Return key',325,1145,w,h,23-j*2,d,t,m,min(2,t*.75),n=10)

def reverse(u,v,d):return 650-u,v,-d
def rear(name,x,y,w,h,r,d,t,m,b):
    return pill(name,x,y,w,h,r,d,t,m,b,reverse,10)
rear('Camera well',140,217,117,287,32,70.3,5,dark,1.4)
rear('Camera plate',140,217,113,282,31,72.8,5,silver,4.5)
for y,rad,m in [(137,45,glass),(229,32,silver)]:
    rear('Retainer',140,y,2*rad,2*rad,rad,74.2,3,dark,1.4)
    rear('Lens ring',140,y,2*rad-5,2*rad-5,rad,75.4,3,silver,2)
    rear('Optical surface',140,y,2*rad-15,2*rad-15,rad,76.1,2,m,1.45)
rear('Iris',140,137,45,45,22,76.5,1,dark,.5)
rear('Pupil',140,137,28,28,14,76.8,1,glass,.6)
# Shallow engraved numeral on the 3.2 megapixel camera plate.
for i,segments in enumerate(['abgcd','abged']):
    for seg,(x,y,w,h) in zip('abcdefg',[(0,-17,20,4),(10,-8,4,17),(10,9,4,17),(0,17,20,4),(-10,9,4,17),(-10,-8,4,17),(0,0,20,4)]):
        if seg in segments:rear('Resolution',122+36*i+x,307+y,w,h,1,73,1,dark,.35)
rear('Decimal',140,323,5,5,2,73,1,dark,.35)
mesh('Cover arrow',[pos(650-x,y,-70.2) for x,y in [(305,92),(344,92),(324,115)]],[(0,2,1)],rim)
for sign,center,length in [(-1,267,185),(1,372,89),(1,979,108)]:
    def flank(u,v,d):return (325+sign*d,v,sign*(325-u))
    pill('Rail slot',325,center,53,length,16,313.7,6,dark,1.8,flank)
    pill('Rocker',325,center,46,length-5,14,317.8,6,silver,4,flank)
    if sign<0:pill('Volume detent',325,center,33,5,2,318.1,1.2,rim,.8,flank)


def mapping(x,z,name):
    if name=='StarLCD':return (x+2.34)/4.68,(z+3.93)/7.8
    return (.5+(-x if name=='StarBack' else x)/6.5,.5+z/12.5)
for ob in sc.objects:
    me=ob.data
    if me.materials[0] in (front,back,lcd):
        uvs=me.uv_layers.new(name='Case')
        for i,loop in enumerate(me.loops):
            x,_,z=me.vertices[loop.vertex_index].co
            uvs.data[i].uv=mapping(x,z,me.materials[0].name)
def aim(o,location):
    o.location=location
    o.rotation_euler=(Vector((0,0,0))-o.location).to_track_quat('-Z','Y').to_euler()
def softbox(loc,w,h,power,color):
    lamp=bpy.data.lights.new('Softbox','AREA')
    lamp.shape='RECTANGLE';lamp.size=w;lamp.size_y=h
    lamp.energy=power;lamp.color=color
    obj=bpy.data.objects.new('Softbox',lamp);sc.collection.objects.link(obj)
    aim(obj,loc)
softbox((-6,-6.5,6),4,12,550,(.9,.94,1))
softbox((-4,-13,7.8),6.1,7.3,210,(.86,.94,1))
softbox((5,-3,1),1.6,10,330,(.78,.87,1))
softbox((0,-4,12),11,3,680,(1,.96,.93))
softbox((2,6,6),7,8,700,(.9,.94,1))
softbox((-7,-3,-5),6,1.5,210,(.94,.97,1))
cam=bpy.data.cameras.new('Orthographic')
sc.camera=bpy.data.objects.new('Camera',cam)
sc.collection.objects.link(sc.camera)
cam.type='ORTHO';cam.ortho_scale=12.5
aim(sc.camera,(0,-32,0))
sc.render.resolution_x=1300;sc.render.resolution_y=2500
sc.render.resolution_percentage=100
sc.render.filepath=str(out/'Star.png')
bpy.context.preferences.filepaths.save_version=0

softbox((-4,7,-4),4,7,440,(1,.94,.96))
bpy.ops.wm.save_as_mainfile(filepath=str(root/'SourceArt/Star.blend'),compress=True,relative_remap=True)
def export():
    groups=defaultdict(list)
    dg=bpy.context.evaluated_depsgraph_get()
    for ob in sc.objects:
        if ob.type!='MESH' or ob.name.startswith('Speaker mesh'):continue
        obj=ob.evaluated_get(dg);me=obj.to_mesh()
        me.calc_loop_triangles()
        key=me.materials[0].name
        for tri in me.loop_triangles:
            for i in reversed(tri.loops):
                x,y,z=obj.matrix_world @ me.vertices[me.loops[i].vertex_index].co
                nx,ny,nz=(obj.matrix_world.to_quaternion() @ me.corner_normals[i].vector).normalized()
                u,v=mapping(x,z,key)
                groups[key].append((x*.053/6.26,z*.104/12.28,y*.0119/1.40,nx,nz,ny,u,v))
        obj.to_mesh_clear()
    with (assets/'Art/Star.abq').open('wb') as stream,gzip.GzipFile(fileobj=stream,mode='wb',mtime=0) as f:
        def num(i):f.write(struct.pack('<i',i))
        num(len(groups))
        for key in sorted(groups):
            num(len(key));f.write(key.encode())
            verts,index=np.unique(np.asarray(groups[key],dtype='<f4').round(7),axis=0,return_inverse=True)
            print(key,len(verts),len(index)//3,'triangles')
            num(len(verts));num(index.size)
            f.write(verts.tobytes());f.write(index.astype('<i4').tobytes())
export()
bpy.ops.render.render(write_still=True)

if '--views' in sys.argv:
    sc.cycles.samples=6
    for angle in [180,27]:
        aim(sc.camera,(30*sin(math.radians(angle)),-30*cos(math.radians(angle)),3 if angle==27 else 0))
        sc.render.filepath=str(root.parent/'work/star'/f'Case{angle}.png')
        bpy.ops.render.render(write_still=True)
