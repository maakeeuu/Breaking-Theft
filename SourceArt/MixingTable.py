"""Blender 5.3 --background --factory-startup --python SourceArt/MixingTable.py
Append -- --tray or -- --shards for the empty and fractured tray variants.
All dimensions use a 1920 x 1080 layout, 100 px per model unit.
"""
from pathlib import Path
from math import sin, cos, pi, tau, radians
from random import Random
import sys
import bpy
from mathutils import Vector

if not bpy.app.background:
    raise RuntimeError('Run in a separate background Blender process')

bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
rand = Random(31)
dest = Path(__file__).resolve().parents[1] / 'Albuquerque/Assets/Interface/Resources/NM'
sc.render.engine = 'CYCLES'
sc.cycles.samples = 40
sc.cycles.use_denoising = True
sc.cycles.max_bounces = 16
sc.cycles.transmission_bounces = 12
sc.cycles.transparent_max_bounces = 16
sc.cycles.sample_clamp_indirect = 4
prefs = bpy.context.preferences.addons['cycles'].preferences
for backend in ('OPTIX', 'CUDA', 'HIP', 'METAL'):
    try:
        prefs.compute_device_type = backend
    except TypeError:
        continue
    prefs.refresh_devices()
    if any(d.type == backend for d in prefs.devices):
        sc.cycles.device = 'GPU'
        for d in prefs.devices:
            d.use = d.type == backend
        break
sc.render.resolution_x, sc.render.resolution_y, sc.render.resolution_percentage = 1920, 1080, 100
sc.render.image_settings.file_format = 'JPEG'
sc.render.image_settings.quality = 97
shards = '--shards' in sys.argv
if shards: sc.cycles.samples=68
tray = shards or '--tray' in sys.argv
sc.render.filepath = str(dest / ('Shards.jpg' if shards else 'FreezingTray.jpg' if tray else 'MixingTable.jpg'))
sc.world = bpy.data.worlds.new('Window bounce')
sc.world.color = (.055, .074, .089)
sc.view_settings.look = 'AgX - Medium High Contrast'

def xyz(x, y, z):
    return ((x-960)/100, (540-y)/100, z/100)

def link(name, data, p):
    obj = bpy.data.objects.new(name, data)
    sc.collection.objects.link(obj)
    obj.location = p
    return obj

cam = link('Bench', bpy.data.cameras.new('Taking lens'), (0, 0, 25))
cam.data.type = 'ORTHO'
cam.data.ortho_scale = 19.2
sc.camera = cam

def surface(name, base, metal=0, rough=.48, patina=0, glow=None):
    mat = bpy.data.materials.new(name)
    if not mat.node_tree:
        mat.use_nodes = True
    nodes = mat.node_tree.nodes
    wire = mat.node_tree.links.new
    s = nodes.get('Principled BSDF').inputs
    s['Base Color'].default_value = (*base,1)
    s['Metallic'].default_value = metal
    s['Roughness'].default_value = rough
    if glow:
        s['Emission Color'].default_value = (*glow,1)
        s['Emission Strength'].default_value = 1
    if patina:
        tex = nodes.new('ShaderNodeTexCoord').outputs['Object']
        def noise(freq):
            n = nodes.new('ShaderNodeTexNoise')
            n.inputs['Scale'].default_value = freq
            n.inputs['Detail'].default_value = 5
            n.inputs['Roughness'].default_value = .7
            wire(tex,n.inputs['Vector'])
            return n.outputs['Fac']
        grime = noise(3.1)
        ramp = nodes.new('ShaderNodeValToRGB')
        a,b = ramp.color_ramp.elements
        a.position, b.position = .245,.65
        a.color = (*[v*.46 for v in base], 1)
        b.color = (*[v*1.1 for v in base], 1)
        wire(grime, ramp.inputs[0])
        wire(ramp.outputs[0], s['Base Color'])
        bump = nodes.new('ShaderNodeBump')
        bump.inputs['Strength'].default_value = patina
        bump.inputs['Distance'].default_value = .009
        wire(noise(52),bump.inputs['Height'])
        wire(bump.outputs[0],s['Normal'])
    return mat

cream = surface('Powder coat', (.58,.56,.45), .32, .45, .54)
shell = surface('Case', (.23,.255,.24), .47, .39, .46)
steel = surface('Worn nickel', (.52,.5,.46), .86,.29,.19)
trim = surface('Charcoal trim', (.044,.053,.052), .16,.37,.31)
ink = surface('Graphite', (.009,.014,.012),0,.55)
black = surface('Vulcanite', (.014,.019,.018),.05,.46,.22)
brass = surface('Antique brass', (.64,.37,.115),.78,.27,.12)
copper = surface('Vermilion', (.63,.056,.017),.17,.35,.29)
# Rounded closed profiles, alloy bevels, linked duplicates.
cache = {}
def solid(name, material, pos, verts, faces, edge=0):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts,[],faces)
    mesh.materials.append(material)
    mesh.validate()
    obj = link('SM_'+name, mesh, pos)
    if edge:
        b = obj.modifiers.new('Machined edges','BEVEL')
        b.width, b.segments = edge/100, 4
        obj.modifiers.new('Plane normals','WEIGHTED_NORMAL')
    return obj

def block(x,y,z,w,h,d,m,e=0,angle=0,r=0):
    key = w,h,d,m,e,r
    p = xyz(x,y,z)
    if key not in cache:
        points = []
        if r:
            for i,(sx,sy) in enumerate(((1,1),(-1,1),(-1,-1),(1,-1))):
                segments=40 if r>200 else 12
                for j in range(segments+1):
                    a = (i+j/segments)*pi/2
                    points.append(((w/2-r)*sx+r*cos(a),(h/2-r)*sy+r*sin(a)))
        else:
            points = [(w/2,h/2),(-w/2,h/2),(-w/2,-h/2),(w/2,-h/2)]
        n=len(points)
        verts=[(px/100,py/100,t*d/200) for t in (-1,1) for px,py in points]
        faces=[list(reversed(range(n))),list(range(n,2*n))]
        faces.extend((i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n))
        obj = solid(m.name,m,p,verts,faces,e)
        cache[key]=obj
    else:
        obj=cache[key].copy()
        sc.collection.objects.link(obj)
        obj.location=p
    obj.rotation_euler.z=angle
    return obj

def disc(x,y,z,r,h,m,e=0):
    return block(x,y,z,r*2,r*2,h,m,e,r=r-.0001)

def cord(points, radius, m):
    curve=bpy.data.curves.new('Wire','CURVE')
    curve.dimensions='3D'
    curve.bevel_depth=radius/100
    curve.bevel_resolution=5
    curve.resolution_u=22
    spline=curve.splines.new('BEZIER')
    spline.bezier_points.add(len(points)-1)
    for knot,p in zip(spline.bezier_points,points):
        knot.co=xyz(*p)
        knot.handle_left_type=knot.handle_right_type='AUTO'
    curve.materials.append(m)
    link('SM_Lead',curve,(0,0,0))

def fastener(x,y,z):
    disc(x,y,z,10,1,ink)
    disc(x,y,z+1,8.5,4,steel,1.8)
    a=rand.random()*pi
    for theta in (a, a+pi/2):
        block(x,y,z+3.1,10,2.7,.3,ink,.1,theta)

def lamp(name,location,aim,power,size,color):
    data=bpy.data.lights.new(name,'AREA')
    data.energy=power
    data.size=size
    data.color=color
    obj=link(name,data,xyz(*location))
    obj.rotation_euler=(Vector(xyz(*aim))-obj.location).to_track_quat('-Z','Y').to_euler()
    return obj


def crystal(name,tint):
    m=surface(name,tint,0,.045)
    nodes=m.node_tree.nodes
    wire=m.node_tree.links.new
    shader=nodes.get('Principled BSDF')
    shader.inputs['Transmission Weight'].default_value=1
    shader.inputs['IOR'].default_value=1.48
    # Keep the glass' shadow transparent without enabling caustic paths.
    path=nodes.new('ShaderNodeLightPath')
    shadow=nodes.new('ShaderNodeBsdfTransparent')
    shadow.inputs[0].default_value=(*[v*.91 for v in tint],1)
    mix=nodes.new('ShaderNodeMixShader')
    wire(path.outputs['Is Shadow Ray'],mix.inputs[0])
    wire(shader.outputs[0],mix.inputs[1])
    wire(shadow.outputs[0],mix.inputs[2])
    wire(mix.outputs[0],nodes.get('Material Output').inputs[0])
    return m

# Revolution profiles progress from the outside wall to the inner floor.
def turn(x,y,z,profile,m,lip=0,steps=144):
    verts,faces=[],[]
    for radius,height in profile:
        for i in range(steps):
            a=tau*i/steps
            dr=lip*max(0,cos(a-2.37))**122*max(0,(height-285)/135)**2
            verts.append(((radius+dr)*cos(a)/100,(radius+dr)*sin(a)/100,height/100))
    for j in range(len(profile)):
        t=j*steps
        b=((j+1)%len(profile))*steps
        for i in range(steps):
            k=(i+1)%steps
            faces.append((t+i,t+k,b+k,b+i))
    obj=solid(m.name,m,xyz(x,y,z),verts,faces)
    for p in obj.data.polygons:
        p.use_smooth=True
    return obj

def ring(x,y,z,r,d,m):
    return turn(x,y,z,[(r+d*cos(tau*i/10),d*sin(tau*i/10)) for i in range(10)],m)

glass=crystal('Borosilicate',(.95,.997,.99))
amber=crystal('Ochre',(.88,.52,.17))
smoke=crystal('Smoke',(.68,.76,.75))
desk=surface('Aged laminate',(.26,.205,.157),.1,.48,.76)
burner=surface('Oiled steel',(.058,.058,.056),.48,.61,.41)
lens=surface('Off',(.17,.019,.004),.35,.2)
cork=surface('Cork',(.43,.214,.09),.02,.73,1)
cloth=surface('Twill',(.18,.27,.25),.02,.95,.8)
paper=surface('Stationery',(.68,.61,.4),0,.76,.33)
chalk=surface('Grains',(.85,.84,.72),.04,.8,.33)
brine=surface('Water stains',(.132,.088,.05),.09,.61,.2)
block(960,540,-35,4000,3000,70,desk)
for i in range(120):
    x=rand.uniform(0,1920)
    y=rand.uniform(0,1080)
    block(x,y,.04,rand.uniform(20,175),rand.uniform(.28,1.2),.06,cream if i%7==0 else brine,angle=rand.uniform(-2,2))
for x,y,r in ((137,434,75),(1639,242,92),(1827,658,82),(303,750,67)):
    ring(x,y,.12,r,.8,brine)
    ring(x-1,y+2,.16,r-4,.4,brine)
    for i in range(19):
        t=rand.random()*tau
        d=rand.gauss(r,17)
        disc(x+d*cos(t),y+d*sin(t),.1,rand.uniform(.6,4.2),.15,brine)

# Two spare vessels and their stoppers, tucked at the back of the bench.
for x,y,r,m in ((133,194,112,glass),(280 if tray else 366,63,88,amber),(1874,387,118,glass)):
    turn(x,y,1,[(r-2,7),(r,32),(r,91),(r-6,124),(r*.44,176),(r*.38,190),
                (r*.38,235),(r*.42,239),(r*.42,246),(r*.35,247),
                (r*.34,240),(r*.34,189),(r*.39,174),(r-12,121),(r-6,90),
                (r-6,30),(r-13,15),(r-22,11),(r-27,11),(1,11),(.01,11),(.01,0),(1,0),(r-27,0),(r-22,0)],m)
    ring(x,y,9,r-9,3,m)
for x,y in ((288 if tray else 315,208),(1760,222)):
    disc(x,y,28,39,56,cork,5)
    ring(x,y,56,28,.8,brine)
    for i in range(27):
        a,b=rand.uniform(-24,24),rand.uniform(-24,24)
        block(x+a,y+b,56.2,rand.uniform(.5,4),1,.2,brine,angle=rand.random()*pi)

# Tray with nested spoons at back right.
existing=set(sc.objects)
for w,h,z,m in ((436,273,10,steel),(421,257,17,shell),(410,245,21,steel)):
    block(1665,73,z,w,h,10,m,4,.17,34)
for j in range(3):
    x=1567+j*19
    y=57+j*53
    block(x+121,y-27,36,217,14,9,steel,4,.23,6)
    turn(x,y,32,[(r,h) for r,h in ((6,0),(24,7),(27,11),(27,12),(24,10),(6,2),(.01,2),(.01,0))],steel)
if tray:
    for prop in set(sc.objects)-existing:
        prop.location+=Vector((1.45,.32,0))
for i in range(104):
    x,y=rand.gauss(1677 if tray else 1441,31),rand.gauss(268 if tray else 237,29)
    r=rand.uniform(.8,3.8)
    block(x,y,r,1.5*r,2.4*r,r,chalk,.3,rand.random()*pi)

# Notebook and a pencil.
existing=set(sc.objects)
for i in range(8):
    block(1667,889,3+i*1.6,445,317,1.5,paper,.4,.145+rand.random()*.05,5)
for i in range(10):
    block(1668,778+i*27,15.2,400,1,.2,shell,angle=.179)
for i in range(9):
    ring(1464+i*6,768+i*33,16,5,1.5,black)
for i in range(5):
    x=0
    for word in range(rand.randint(2,4)):
        line=[]
        for j in range(rand.randint(9,17)):
            line.append((1495+x+i*5+rand.uniform(-3,4),778+27*i-.18*x+rand.uniform(-12,4),16))
            x+=3
        cord(line,.77,trim)
        x+=10
block(1823,799,25,301,17,15,brass,2.3,.51)
block(1946,730,25,29,18,16,steel,1,.51)
block(1677,881,25,32,10,9,cork,2,.51)
block(1661,890,25,9,5,5,ink,1,.51)

if tray:
    for prop in set(sc.objects)-existing:
        prop.location+=Vector((1.5,-1.23,0))

# Folds and a stitched border on a rag.
verts,faces=[],[]
seams=[[],[]]
for j in range(85):
    for i in range(120):
        x=i*6-170
        y=j*6+660+.21*x
        wave=sin(.047*x+.031*y)+sin(.081*y+.07*x)
        z=33+8*wave+5*cos(.021*y+.036*x)+9*sin(.07*x+.011*y)
        v=(x+wave*6-(255 if tray else 0),y+wave*4,z)
        if j in (2,4): seams[j//2-1].append(v)
        verts.append(xyz(*v))
        k=j*120+i
        if i and j: faces.append((k,k-120,k-121,k-1))
rag=solid('Cloth',cloth,(0,0,0),verts,faces)
rag.modifiers.new('Weave','SOLIDIFY').thickness=.031
for p in rag.data.polygons: p.use_smooth=True
for seam in seams: cord(seam,1,cream)
existing=set(sc.objects)
for x in (94,278):
    block(x,862,92,169,114,10,smoke,4,r=39)
    for j in (-1,1):
        block(x,862+j*57,98,113,9,12,black,4,r=4)
    for j in (-1,1):
        for k in (-1,1):
            arc=[(x+j*(53+31*cos(i*pi/16)),862+k*(26+31*sin(i*pi/16)),98) for i in range(9)]
            cord(arc,5,black)
        block(x+j*84,862,98,10,54,10,black,4,r=4)
    cord([(x+76,828,72),(x+18,843,72),(x-93,888,72)],6,trim)
block(186,847,95,24,17,11,black,5)
if tray:
    for prop in set(sc.objects)-existing:
        prop.location.x-=.87

def freezing_tray():
    # Two folds of a teal kitchen towel, with the upper seam following its weave.
    teal=surface('Tea towel',(.026,.135,.134),0,.87,.96)
    seam=surface('Thread',(.39,.54,.5),0,.8,.5)
    for k in range(2):
        vs,fs=[],[]
        threads=[[] for _ in range(6)]
        for j in range(114):
            for i in range(184):
                x=(i-91.5)*6.5
                y=(j-56.5)*6.99
                t=.034*x+.021*y
                wave=2*sin(t)+sin(3*t)+sin(.059*x-.16*y)+.72*sin(.097*y)
                pos=(947+x-.048*y+wave+11*k,489+y+.048*x+1.6*wave+6*k,14+18*k+2.7*wave)
                if i in (4,5,7): threads[{4:0,5:1,7:2}[i]].append(pos)
                if j in (103,105,106): threads[{103:3,105:4,106:5}[j]].append(pos)
                vs.append(xyz(*pos))
                n=j*184+i
                if i and j: fs.append((n,n-184,n-185,n-1))
        obj=solid('Folded edge',teal,(0,0,0),vs,fs)
        obj.modifiers.new('Backing','SOLIDIFY').thickness=.11
        edge=obj.modifiers.new('Hem','BEVEL')
        edge.width=.043
        edge.segments=4
        for p in obj.data.polygons: p.use_smooth=True
        if k:
            for thread in threads: cord(thread,1.36,seam)

    base=surface('Cold base',(.074,.109,.143),.74,.61,.23,glow=(.008,.016,.027))
    frost=surface('Chilled nickel',(.59,.68,.77),.78,.23,.17)
    # Partly frozen rolled edge. Soft zones of oxide and tiny ice crystals
    # scatter the window light differently from the bare stamped metal.
    nodes=frost.node_tree.nodes
    wire=frost.node_tree.links.new
    shader=nodes.get('Principled BSDF').inputs
    noise=nodes.new('ShaderNodeTexNoise')
    noise.inputs['Scale'].default_value=4.2
    noise.inputs['Detail'].default_value=9
    noise.inputs['Roughness'].default_value=.79
    wire(nodes.get('Texture Coordinate').outputs['Object'],noise.inputs['Vector'])
    ramp=nodes.new('ShaderNodeValToRGB')
    a,b=ramp.color_ramp.elements
    a.position,b.position=.35,.55
    a.color,b.color=(.25,.25,.25,1),(.99,.99,.99,1)
    wire(noise.outputs['Fac'],ramp.inputs[0])
    wire(ramp.outputs[0],shader['Metallic'])

    block(960,487,47,1052,590,19,base,6,r=35)
    # XY contours use offsets from the shader's 1030 x 568 rounded rectangle.
    # Uniform corner centres keep the exact 24 px inner corner through the bevel.
    profile=[(0,56),(1,56.9),(5,60),(10,67),(17,108),(20,119),(25,124),
             (30,126),(38,126),(42,129),(45,133),(50,134),(55,132),(57,128),
             (57,123),(54,118),(48,118),(41,120),(30,118),(27,115),
             (20,73),(15,59),(10,52),(0,49)]
    vs,fs=[],[]
    count=100
    for extra,z in profile:
        for i,(sx,sy) in enumerate(((1,1),(-1,1),(-1,-1),(1,-1))):
            for j in range(25):
                a=(i+j/24)*pi/2
                vs.append(((491*sx+(24+extra)*cos(a))/100,(260*sy+(24+extra)*sin(a))/100,z/100))
    for j in range(len(profile)):
        t,b=j*count,((j+1)%len(profile))*count
        for i in range(count):
            k=(i+1)%count
            fs.append((t+i,b+i,b+k,t+k))
    obj=solid('Rolled rim',frost,xyz(960,487,0),vs,fs)
    for p in obj.data.polygons: p.use_smooth=True
    for sign in (-1,1):
        for y in (392,582):
            block(960+sign*582,y,107,114,48,17,steel,7,r=15)
            disc(960+sign*593,y,118,16,13,trim,4)
            disc(960+sign*593,y,124,13,9,steel,4)
        rail=[(530,392,106),(594,392,109),(635,392,118),(659,402,139),
              (667,431,149),(667,543,149),(659,572,139),(635,582,118),
              (594,582,109),(530,582,106)]
        cord([(960+sign*x,y,z) for x,y,z in rail],13,frost)
    lamp('Frost',(1493,865,510),(1075,563,0),280,3.8,(.38,.57,.84))

def broken_sheet():
    # A bisected base sheet, then slivers of different scales tipped on edge.
    # Each chip has a cut waist, a thin irregular bevel and tilted cleavage planes.
    dice=Random(601)
    u=dice.uniform
    palette=[]
    for clear,rough in ((.997,.013),(.982,.031),(.938,.06),(.882,.145)):
        mat=crystal('Fracture',(.997,.997,.997))
        nodes=mat.node_tree.nodes
        p=nodes.get('Principled BSDF').inputs
        p['Transmission Weight'].default_value=clear
        p['Roughness'].default_value=rough
        p['IOR'].default_value=1.55
        nodes.get('Transparent BSDF').inputs[0].default_value=(.49,.49,.49,1)
        palette.append((mat,[],[]))

    def shard(poly,z,t,tilt,variant):
        _,vs,fs=palette[variant]
        n=len(poly)
        idx=len(vs)
        ax,ay=u(-tilt,tilt),u(-tilt,tilt)
        cx=sum(v[0] for v in poly)/n
        cy=sum(v[1] for v in poly)/n
        slope=[(x-cx)*ax+(y-cy)*ay for x,y in poly]
        z-=min(slope)
        inset=u(.73,.97)
        top=[u(.58,1.34)*t for k in range(n)]
        for level,radius in ((0,inset),(.65,1),(1,u(.62,.95))):
            for k,(x,y) in enumerate(poly):
                r=radius*u(.95,1.03)
                vs.append(xyz(cx+(x-cx)*r,cy+(y-cy)*r,z+slope[k]+top[k]*level))
        # Pixel coordinates have a downward Y axis.
        fs.append(tuple(idx+i for i in range(n)))
        for k in range(n):
            for j in (idx,idx+n):
                p,q=j+k,j+(k+1)%n
                fs.extend([(p,p+n,q+n),(p,q+n,q)])
        for k in range(1,n-1):
            f=idx+2*n
            fs.append((f,f+k+1,f+k))

    def split(poly,depth):
        x,y=zip(*poly)
        dx,dy=max(x)-min(x),max(y)-min(y)
        if min(dx,dy)<10 or depth>14 or dx*dy<u(500,7700):
            if dice.random()<.033: return
            cx,cy=sum(x)/len(x),sum(y)/len(y)
            a=u(-.24,.24)
            r=u(.73,.99)
            shard([(cx+r*((px-cx)*cos(a)-(py-cy)*sin(a)),
                    cy+r*((px-cx)*sin(a)+(py-cy)*cos(a))) for px,py in poly],
                  57,u(7,17),.25,dice.randrange(3))
            return
        a=(0 if dx>dy else pi/2)+u(-.98,.98)
        dots=[px*cos(a)+py*sin(a) for px,py in poly]
        mid=min(dots)+(max(dots)-min(dots))*u(.23,.77)
        pieces=[[],[]]
        for k,p in enumerate(poly):
            q=poly[k-1]
            lo,hi=dots[k-1]-mid,dots[k]-mid
            if (lo>0)!=(hi>0):
                cut=tuple(a+(b-a)*lo/(lo-hi) for a,b in zip(q,p))
                pieces[0].append(cut)
                pieces[1].append(cut)
            pieces[int(hi>0)].append(p)
        for group in pieces: split(group,depth+1)

    split([(451,211),(1469,211),(1469,763),(451,763)],0)
    for count,length,t,z in ((560,46,12,66),(1000,19,6,74),(2260,5,2,81)):
        for _ in range(count):
            x,y=u(452,1468),u(210,764)
            size=min(length*u(.21,1.25),x-446,1474-x,y-204,770-y)
            ratio=u(.16,.68)
            a=u(0,tau)
            n=dice.randint(3,6)
            poly=[]
            for j in range(n):
                b=tau*(j+u(-.31,.31))/n
                dx,dy=size*cos(b),size*ratio*sin(b)
                poly.append((x+dx*cos(a)-dy*sin(a),y+dx*sin(a)+dy*cos(a)))
            shard(poly,u(z-6,z+7),min(t*u(.4,1.5),size),.52,dice.randrange(4))
    for mat,vs,fs in palette:
        solid('Cleaved fragments',mat,(0,0,0),vs,fs)
    lamp('Softbox',(1050,272,1240),(936,472,100),380,6,(1,1,1))
    lamp('Strip',(428,984,408),(926,481,100),150,.36,(1,1,1))


if tray:
    freezing_tray()
    if shards: broken_sheet()
else:
    cord([(1253,175,35),(1303,38,53),(1420,-188,9)],13,black)
    # Enamel housing, nested metal trim, pilot window and switch.
    for w,h,z,d,m,r in ((805,769,48,84,black,56),(796,765,79,31,steel,54),
                        (790,761,104,47,cream,51)):
        block(960,481,z,w,h,d,m,13,r=r)
    for x in (606,1314):
        for y in (144,818):
            fastener(x,y,128)
    for i in range(10):
        block(622+13*i,165,128,7,36,1.5,trim,.7,r=3.45)
        block(1176+13*i,165,128,7,36,1.5,trim,.7,r=3.45)
    for r,z,h,m,e in ((344,132,12,trim,5),(340,139,14,steel,6),(333,147,10,shell,4),
                      (327,151,9,steel,4),(321,156,11,trim,4),(318,162,9,burner,4)):
        disc(960,487,z,r,h,m,e)
    for r in range(274,320,4):
        ring(960,487,166.4,r,1.1,shell if r%8==2 else trim)
    for r,z,h,m in ((19,129,5,trim),(17,133,5,steel),(13,135,6,lens)):
        disc(1180,798,z,r,h,m,2)
    block(1260,798,132,64,76,11,steel,4,r=8)
    block(1260,798,138,58,70,8,ink,3,r=6)
    block(1260,798,146,46,61,13,black,4,r=5).rotation_euler.x=.26
    block(1260,782,157,17,3,1,cream)
    # Main vessel: 268px inside the curved wall and 294px rolled rim.
    turn(960,487,167,[(254,0),(268,1),(277,6),(281,15),(282,37),(282,360),
        (283,392),(286,399),(292,404),(294,409),(293,413),(289,416),
        (283,416),(276,411),(272,403),(270,391),(270,355),(270,39),
        (268,23),(261,17),(249,15),(235,15),(200,15),(4,15),(.01,15),(.01,0),(4,0),(200,0),(235,0)],glass,36,360)
    ring(960,487,174,268,4,glass)

lamp('Afternoon',(-885,-971,2260),(910,540,0),11900,1.12,(1,.68,.33))
lamp('Skylight',(1840,0,1420),(1040,480,0),1760,7,(.54,.8,1))
lamp('Bounce',(2040,920,540),(1240,635,0),580,3.8,(1,.6,.28))
for x,y,rx,ry in ((-100,490,1.3,9),(1510,1470,7,.6),(820,-410,8,1.2)):
    light=lamp('Window reflection',(x,y,1030),(960,487,420),350,rx,(1,.86,.68))
    light.data.shape='RECTANGLE'
    light.data.size_y=ry
for k in range(8):
    slat=block(648,-1260+k*229,805,4300,94,7,ink,angle=.34)
    slat.visible_camera=False
flag=block(960,1414,152,3900,1080,6,ink,angle=.008)
flag.visible_camera=False
lamp('Table bounce',(880,1260,114),(995,900,0),24,2.4,(1,.68,.39))
bpy.ops.render.render(write_still=True)
