"""Blender 5.3, --background --factory-startup --python vela.py
Build the Vela handheld and the transparent front elevation used by the HUD.
Drawing units are the pixels of a 480 x 1200 elevation. Body = 440 x 1140.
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
sc.cycles.samples=12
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
case=mat('Carbon','181c23',.39,.12)
rim=mat('Rim','c1c8cc',.23,.73)
shade=mat('Slot','04060b',.58)
keys=mat('Keymat','10141d',.29,.21)
glass=mat('Glass','060811',.09,.22)
steel=mat('Pad','353945',.32,.64)
silver=mat('Badge','c6cfd8',.29,.55)
red=mat('End','ff435a',.27,.1,.51)
green=mat('Send','42f4a6',.3,.12,.52)
ring=mat('Coral','cb4663',.25,.5,.18)
lit=mat('Ink','abdfff',.36,.1,1.3)
rib=mat('Rib','3c6798',.3,.33,.32)
lcd=mat('Screen','080b12',.35)
def pos(x,y,d):
    return ((x-240)/100,-d/100,(600-y)/100)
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
    r=min(w/2-.001,h/2-.001,r)
    q=[]
    for i,(dx,dy) in enumerate(((1,-1),(1,1),(-1,1),(-1,-1))):
        for j in range(n+1):
            t=(i-1+j/n)*pi/2
            q.append((dx*(w*.5-r)+cos(t)*r,dy*(h*.5-r)+sin(t)*r))
        if i%2==1 and crown:
            q.extend([(dx*(w*.5-r)*(1-j/9),dy*h*.5) for j in range(1,18)])
    return [(x+u,y+v*(1-2*crown/h*(2*u/w)**2)) for u,v in q]
def solid(name,x,y,w,h,r,layers,m,crown=0,warp=None,n=9):
    V=[];F=[]
    for d,trim in layers:
        p=outline(x,y,w-2*trim,h-2*trim,max(.01,r-trim),crown,n)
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

solid('Lower housing',240,600,440,1140,66,[(-72,41),(-71,28),(-65,16),(-56,7),(-41,1.6),(-25,0),(-8,0),(-6,1)],case,24)
solid('Chassis seam',240,600,437,1137,66,[(-6.3,0),(-2.2,0)],shade,24)
solid('Upper housing',240,600,440,1140,66,[(-2.4,1),(-1,0),(25,1),(39,4),(51,9),(58,17),(60,23)],case,24)
solid('Pearl piping',240,579,415,1080,47,[(48,1),(57,0),(60,2),(61,4)],rim,21)
solid('Membrane',240,579,396,1062,40,[(55,1),(60,0),(62,1.6),(63,4)],keys,21)
solid('Smoked lens',240,313,385,517,39,[(60,0),(63,0),(64,1),(64.6,3)],glass,16)
pill('LCD gasket',240,375,314,315,11,65.6,2,case,1.7)
mesh('Colour LCD',[pos(x,y,66) for x,y in [(90,225),(90,525),(390,525),(390,225)]],[(0,1,2,3)],lcd)

def slit(x,y,w,h,ang=0):
    fn=lambda u,v,d:(u,v+(u-x)*ang,d)
    pill('Earpiece lip',x,y,w+4,h+4,h/2,65.8,1.4,steel,1,fn)
    pill('Sound port',x,y,w,h,h/2,66.1,1,shade,.7,fn)
    for i in range(-int(w/2)+5,int(w/2)-3,5):
        pill('Acoustic mesh',x+i,y,1,h-3,.4,66.24,.5,keys,.15,fn,2)
slit(145,135,80,10,-.118)
slit(335,135,80,10,.118)
slit(240,170,32,8)
pill('Microphone lip',355,1078,25,12,6,63.8,1.5,steel,.8)
pill('Microphone',355,1078,21,10,5,64,1,shade)

# Two cut sails share a V-shaped keel. Mirror on the battery door.
def emblem(x,y,d,scale,side):
    def sail(points,m,offset):
        verts=[pos(x+side*scale*u,y+scale*v,d+side*offset) for u,v in points]
        ob=mesh('Vela sail',verts,[tuple(range(len(points)))],m)
        if ob.data.polygons[0].normal.y*side>0:ob.data.flip_normals()
    disc('Medallion',x,y,40*scale,d if side==1 else d+2,2,steel if side==1 else keys,.84,64)
    disc('Inset',x,y,37.4*scale,d+.42 if side==1 else d+1.6,1.93,case if side==1 else shade,.65,64)
    m=silver if side==1 else steel
    sail([(-29,-18),(-10,-13),(-4,-2),(-9,11)],m,.94)
    sail([(-6,15),(9,-19),(26,-24),(1,26)],m,.94)
emblem(240,121,66,1,1)

# Direction rocker and separate machined centre key.
for r,d,m,b in [(96,64.7,steel,1),(93,65.5,shade,.8),(89.5,70,steel,4),(86,70.5,keys,1.8),
                 (46,71,shade,1),(41,72.8,ring,2),(33.5,73.4,shade,1.1),(31.6,74.8,steel,1.5)]:
    disc('Navigation',240,699,r,d,9,m,b,80)
for r in range(30,2,-2):
    disc('Turned finish',240,699,r,75+.026*(31-r),.55,keys if r%4 else steel,.35)
for dx,dy in [(0,-65),(-64,0),(64,0),(0,65),(-132,-28),(132,-28)]:
    z=70.5 if abs(dx)<100 else 63
    disc('Key seat',240+dx,699+dy,7,z+.5,1.8,shade,.4,16)
    disc('Tactile dot',240+dx,699+dy,4.9,z+1,1.8,lit,.6,16)
for base,width,gap in [(718,168,105),(800,168,81),(854,168,0),(918,168,0),(982,168,0),(1046,168,0)]:
    curve=lambda u,v,d:(u,v-18*((u-240)/168)**2,d)
    for s in [-1,1] if gap else [0]:
        x=240+s*(gap+width)/2
        w=width-gap if gap else width*2
        # Subdivide bowed strips along the length instead of bending the ends only.
        V=[];F=[]
        for i in range(41):
            u=x+w*(i/40-.5)
            k=len(V)
            for dy,z in [(-5,62.5),(-4,65),(-2,66.4),(2,66.4),(4,65),(5,62.5)]:
                V.append(pos(*curve(u,base+dy*(.44 if i in (0,40) else 1),z)))
            if k:
                for j in range(5):F.append((k-6+j,k-5+j,k+j+1,k+j))
        mesh('Arched separator',V,F,rib,True)

font=bpy.data.fonts.load('C:/Windows/Fonts/arialbd.ttf')
def label(t,x,y,w,h,m=lit,z=64,back=False):
    data=bpy.data.curves.new(t,'FONT')
    data.body=t;data.align_x='CENTER';data.align_y='CENTER'
    data.font=font;data.resolution_u=4
    obj=bpy.data.objects.new(t,data)
    sc.collection.objects.link(obj)
    data.materials.append(m)
    bpy.context.view_layer.update()
    xs,ys,_=zip(*obj.bound_box)
    sx=w/(max(xs)-min(xs));sy=h/(max(ys)-min(ys))
    obj.location=pos(x-sx*(max(xs)+min(xs))*.5,y+sy*(max(ys)+min(ys))*.5,z)
    obj.rotation_euler=(pi*.5,0,pi if back else 0)
    obj.scale=(sx*.01,sy*.01,1)
    obj['print']=True

# The keypad uses monoline square numerals, with the legends inset on the sides.
glyphs={
'1': [[(6,0),(11,0),(13,1),(13,26)]],
'2': [[(1,0),(18,0),(21,2),(21,6),(19,9),(3,17),(1,20),(1,26),(21,26)]],
'3': [[(0,0),(20,0),(10,11),(18,11),(21,14),(21,22),(18,26),(0,26)]],
'4': [[(9,0),(0,17),(22,17)],[(17,9),(17,26)]],
'5': [[(20,0),(1,0),(1,11),(17,11),(21,14),(21,22),(17,26),(1,26)]],
'6': [[(16,0),(2,13),(1,16),(1,22),(4,26),(18,26),(21,23),(21,15),(18,12),(4,12)]],
'7': [[(0,0),(21,0),(10,16),(10,26)]],
'8': [[(5,13),(1,10),(1,4),(5,0),(17,0),(21,4),(21,10),(17,13),(5,13),(1,16),(1,22),(5,26),(17,26),(21,22),(21,16),(17,13)]],
'9': [[(6,26),(19,13),(21,10),(21,4),(17,0),(5,0),(1,4),(1,10),(4,13),(19,13)]],
'0': [[(6,0),(16,0),(20,3),(21,7),(21,19),(20,23),(16,26),(6,26),(2,23),(1,19),(1,7),(2,3),(6,0)]],
'*': [[(-2,13),(24,13)],[(4,1),(18,25)],[(4,25),(18,1)]],
'#': [[(6,2),(6,24)],[(17,2),(17,24)],[(-1,8),(24,8)],[(-1,18),(24,18)]]}
def digit(g,x,y):
    cu=bpy.data.curves.new('Pictogram','CURVE')
    cu.dimensions='3D';cu.bevel_depth=.021;cu.bevel_resolution=1
    cu.use_fill_caps=True
    cu.materials.append(lit)
    for path in glyphs[g]:
        sp=cu.splines.new('POLY');sp.points.add(len(path)-1)
        for pp,(u,v) in zip(sp.points,path):pp.co=(*pos(x+u-11,y+v-13,64),1)
    ob=bpy.data.objects.new('Key '+g,cu)
    sc.collection.objects.link(ob)
    ob['print']=True
label('SEND',104,750,72,20,green)
label('PWR',380,729,40,11,red)
label('END',374,750,54,20,red)
for i,(g,leg) in enumerate(zip('123456789*0#',['_.@','ABC','DEF','GHI','JKL','MNO','PQRS','TUV','WXYZ','__','+',''])):
    row,col=divmod(i,3)
    x=[98,219,385][col]
    y=824+row*64-12*(col!=1)
    digit(g,x,y)
    if leg:label(leg,[133,256,345][col],y+7,12*len(leg),12)
disc('Homing dot',240,884,6,66,4,lit,1.3,18)
mesh('Shift arrow',[pos(x,y,64) for x,y in [(272,1027),(276,1027),(276,1021),(280,1021),(274,1014),(268,1021),(272,1021)]],[tuple(range(7))],lit)
for x,y in [(149,1010),(340,1010)]:
    pill('Lock',x,y,14,12,2,64,.6,lit,.2)
    pill('Keyhole',x,y,8,7,1,64.5,.5,keys,.2)
    disc('Loop',x,y-6,5.5,63.85,1.6,lit,.4,16)
    disc('Loop hole',x,y-6,3,64,1.6,keys,.3,16)
for x in [325,330,350,355]:
    pill('Vibrate',x,1009,2,8,1,64,1,lit,.3)
# Back shell, battery catch, recessed fasteners and power port.
pill('Cover joint',240,766,390,3,1.4,-71,2.1,shade,.35)
emblem(240,341,-72.6,1.16,-1)
pill('Rear well',240,943,237,126,22,-70.3,3.8,shade,1)
pill('Carrier plate',240,965,221,69,11,-71.7,3.2,keys,1)
pill('Battery release',240,900,144,24,7,-73,5.2,steel,1)
label('TRACFONE',240,965,175,29,silver,-75.1,True)
for x in [70,410]:
    disc('Screw seat',x,1073,16,-56,16,shade,2,24)
    disc('Torx bolt',x,1073,10,-70,3,steel,2,24)
    disc('Socket',x,1073,5,-72,1.6,shade,.6,6)
    for y in [914,936,958,980]:
        pill('Grip',x+(31 if x<240 else -31),y,3,10,1,-72,2,shade,.5)
for w,h,x,m in [(42,82,461,shade),(32,72,462,rim),(21,62,463,shade),(7,49,464,steel)]:
    solid('Side connector',240,814,w,h,7,[(213,0),(x-240,0.5)],m,0,lambda u,v,d:(240+d,v,230-u),4)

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
cam.type='ORTHO';cam.ortho_scale=12
aim(sc.camera,(0,-32,0))
sc.render.resolution_x=720;sc.render.resolution_y=1800
sc.render.resolution_percentage=100
sc.render.filepath=str(out/'Vela.png')
bpy.context.preferences.filepaths.save_version=0
# Keep only the geometry of the legends, no font binary in the project.
bpy.ops.object.select_all(action='DESELECT')
for ob in list(sc.objects):
    if ob.type=='FONT':
        ob.select_set(True)
        bpy.context.view_layer.objects.active=ob
bpy.ops.object.convert(target='MESH')
bpy.ops.object.select_all(action='DESELECT')
bpy.data.fonts.remove(font,do_unlink=True)
bpy.ops.wm.save_as_mainfile(filepath=str(root/'SourceArt/Vela.blend'),compress=True)

# The game shares HouseImporter's surface batches. Use metre units, Y up, face -Z.
# Bake studio front onto key surfaces to avoid subpixel geometry for print in-game.
def export():
    groups=defaultdict(list)
    dg=bpy.context.evaluated_depsgraph_get()
    for ob in sc.objects:
        if ob.type!='MESH' or (ob.get('print') and ob.name!='TRACFONE') or ob.name.startswith(('Turned','Acoustic','Grip')):continue
        obj=ob.evaluated_get(dg);me=obj.to_mesh()
        me.calc_loop_triangles()
        name=me.materials[0].name
        key='VelaBody'
        if name=='Screen':key='VelaLCD'
        elif name in ['Rim','Badge']:key='VelaMetal'
        elif ob.name.startswith(('Membrane','Smoked','Navigation','Arched','Homing','Key seat','Tactile')):key='VelaKeys'
        elif name=='Slot' or ob.name.startswith('Vela sail'):key='VelaSlot'
        for tri in me.loop_triangles:
            for i in reversed(tri.loops):
                x,y,z=obj.matrix_world @ me.vertices[me.loops[i].vertex_index].co
                nx,ny,nz=(obj.matrix_world.to_quaternion() @ me.corner_normals[i].vector).normalized()
                u,v=(x+2.4)/4.8,(z+6)/12
                if key=='VelaLCD':u,v=(x+1.5)/3,(z-.75)/3
                groups[key].append((x*.045/4.4,z*.108/11.4,y*.014/1.53,nx,nz,ny,u,v))
        obj.to_mesh_clear()
    with (assets/'Art/Vela.abq').open('wb') as stream,gzip.GzipFile(fileobj=stream,mode='wb',mtime=0) as f:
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
    sc.render.resolution_x=550;sc.render.resolution_y=1050
    cam.ortho_scale=13
    sc.cycles.samples=6
    for angle in range(0,360,45):
        aim(sc.camera,(30*sin(math.radians(angle)),-30*cos(math.radians(angle)),5))
        sc.render.filepath=str(root.parent/'work'/f'Case{angle}.png')
        bpy.ops.render.render(write_still=True)

