"""Blender 5.3 -b --factory-startup -P SourceArt/Mallet.py.
Overhead mallet, impact point (128,130) in a 512 by 768 image. All modeling dimensions are in pixels.
"""
import bpy
from math import sin, cos, tau
from random import Random
from pathlib import Path
from mathutils import Vector

if not bpy.app.background:
    raise RuntimeError("Run as a standalone background job.")
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
sc.render.engine = 'CYCLES'
sc.cycles.samples = 32
sc.cycles.use_denoising = True
sc.cycles.max_bounces = 10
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
sc.render.resolution_x, sc.render.resolution_y = 512,768
sc.render.resolution_percentage = 100
sc.render.film_transparent = True
sc.render.image_settings.file_format = 'PNG'
sc.render.image_settings.color_mode = 'RGBA'
sc.render.filepath = str(Path(__file__).resolve().parents[1] /
                         'Albuquerque/Assets/Interface/Resources/NM/Mallet.png')
sc.world = bpy.data.worlds.new("Softbox surround")
sc.world.color = (.12,.145,.16)
sc.view_settings.look = 'AgX - Medium High Contrast'


def link(name, data, location):
    obj = bpy.data.objects.new(name, data)
    sc.collection.objects.link(obj)
    obj.location = location
    return obj


cam = link('Overhead', bpy.data.cameras.new('Telecentric'), (0,0,30))
cam.data.type = 'ORTHO'
cam.data.ortho_scale = 7.68
sc.camera = cam


def softbox(pos, size, power, tint):
    src = bpy.data.lights.new('Strip', 'AREA')
    src.shape = 'RECTANGLE'
    src.size, src.size_y = size
    src.energy = power
    src.color = tint
    lamp = link('Strip', src, pos)
    lamp.rotation_euler = Vector(pos).to_track_quat('Z','Y').to_euler()


softbox((-8,8,11), (4,13), 2400, (1,.81,.62))
softbox((8,-1,7), (3,11), 780, (.77,.88,1))
softbox((0,-8,-3), (9,3), 1400, (1,.8,.54))
softbox((-4,-5,9), (3,12), 530, (.98,.94,.87))


def surface(name, low, high, rough, metallic, scale, bump):
    m = bpy.data.materials.new(name)
    if not m.node_tree:
        m.use_nodes = True
    nodes = m.node_tree.nodes
    wire = m.node_tree.links.new
    s = nodes.get('Principled BSDF').inputs
    s['Roughness'].default_value = rough
    s['Metallic'].default_value = metallic
    vec = nodes.new('ShaderNodeVectorMath')
    vec.operation = 'MULTIPLY'
    wire(nodes.new('ShaderNodeTexCoord').outputs['Object'],vec.inputs[0])
    vec.inputs[1].default_value = scale

    def grain(freq):
        n = nodes.new('ShaderNodeTexNoise')
        n.inputs['Scale'].default_value = freq
        n.inputs['Detail'].default_value = 5
        n.inputs['Roughness'].default_value = .67
        wire(vec.outputs[0],n.inputs['Vector'])
        return n.outputs['Fac']

    ramp = nodes.new('ShaderNodeValToRGB')
    a,b = ramp.color_ramp.elements
    a.position,b.position = .32,.68
    a.color,b.color = (*low,1),(*high,1)
    wire(grain(4.5),ramp.inputs[0])
    wire(ramp.outputs[0],s['Base Color'])
    n = nodes.new('ShaderNodeBump')
    n.inputs['Strength'].default_value = bump
    n.inputs['Distance'].default_value = .012
    wire(grain(28),n.inputs['Height'])
    wire(n.outputs['Normal'],s['Normal'])
    return m


steel = surface('Forged steel',(.18,.16,.13),(.65,.66,.65),.37,.91,(1,1,1),.23)
face = surface('Hammered face',(.055,.058,.058),(.42,.43,.46),.32,.94,(1,1,1),.25)
rim = surface('Turned edge',(.35,.34,.28),(.79,.81,.84),.21,.94,(.9,.9,6),.15)
black = surface('Gunmetal',(.009,.011,.014),(.075,.079,.08),.39,.72,(1,1,1),.37)
oak = surface('Oil-stained ash',(.077,.024,.009),(.48,.23,.081),.53,0,(7,7,.28),.36)
cloth = surface('Canvas tape',(.008,.009,.009),(.062,.065,.060),.76,.05,(1.8,1.8,1.6),.6)
brass = surface('Aged brass',(.12,.05,.009),(.53,.31,.095),.39,.81,(1,1,2),.57)


def turn(axis, name, profile, surface, slope=0, step=0):
    # The origin of the lathe profile is the local pivot of each part.
    n = 128
    verts,faces = [],[]
    for i,(r,z) in enumerate(profile):
        for j in range(n):
            angle = tau*j/n
            k = i*n+j
            l = i*n+(j+1)%n
            height = z+slope*(sin(angle)+.07*sin(8*angle+step))
            verts.append((.01*r*cos(angle),.01*r*sin(angle),.01*height))
            if i:
                faces.append((k-n,l-n,l,k))
    geo = bpy.data.meshes.new(name)
    faces += [tuple(reversed(range(n))),tuple(range(len(verts)-n,len(verts)))]
    geo.from_pydata(verts,[],faces)
    geo.materials.append(surface)
    geo.polygons.foreach_set('use_smooth',[True]*(len(faces)-2)+[False,False])
    obj = link(name,geo,(0,0,0))
    obj.parent = axis


# Angling the upper face away from the handle exposes the lower, dark shoe.
head = link('Head',None,(-1.28,2.54,1))
axis = Vector((-.20,.095,1)).normalized()
head.rotation_euler = axis.to_track_quat('Z','Y').to_euler()
turn(head,'Core',[(71,-188),(76,-186),(79,-181),(79,-161),(74,-153),
    (65,-150),(59,-138),(58,-130),(58,-58),(62,-48),(71,-41),(72,-26)],black)
turn(head,'Foot',[(73,-195),(79,-193),(83,-188),(83,-178),(82,-175),
    (80,-174),(80,-170),(83,-168),(83,-161),(81,-157),(75,-154)],steel)
turn(head,'Knuckle',[(66,-44),(77,-40),(81,-36),(81,-23),(77,-21),
    (77,-17),(81,-16),(81,-9),(78,-5),(74,-3),(71,-3)],rim)
turn(head,'Crown',[(71,-6),(72,-4),(72,-2),(70,-1),(65,0),(60,0)],face)
turn(head,'Shoulder',[(74,-21),(78,-21),(78,-17),(74,-17)],black)
turn(head,'Tool mark',[(66,-1.7),(68,-1.45),(68,-.65),(66,-.48)],rim)
for radius in (55,57):
    turn(head,'Machining',[(radius+.6,-1),(radius+.55,.08),(radius,.08),(radius,-1)],black)

# Small random scoring marks interrupt the circular polish.
rng = Random(23)
cuts = bpy.data.curves.new('Old scratches','CURVE')
cuts.dimensions = '3D'
cuts.bevel_depth = .0032
cuts.materials.append(black)
scratches = link('Old scratches',cuts,(0,0,0))
scratches.parent = head
for _ in range(90):
    a = rng.uniform(0,tau)
    r = 51*rng.random()**.5
    x,y = r*cos(a),r*sin(a)
    b = rng.uniform(-.45,1.35)
    size = rng.uniform(1,9)
    line = cuts.splines.new('POLY')
    line.points.add(2)
    for j,p in enumerate(line.points):
        p.co = (.01*(x+(j-1)*size*cos(b)),.01*(y+(j-1)*size*sin(b)),0,1)
        p.radius = 1 if j==1 else .06

haft = link('Handle',None,head.location-axis*.97)
shaft = Vector((1.78,-3.29,0))-Vector((haft.location.x,haft.location.y,0))
haft.rotation_euler = shaft.to_track_quat('Z','Y').to_euler()
turn(haft,'Grip',[(27,15),(35,61),(35,93),(32,133),(28,192),(27,248),
    (30,294),(34,327),(34,593),(37,612),(40,627),(40,634),(36,639),(30,640)],oak)
turn(haft,'Collar',[(43,24),(44,46),(44,58),(43,64),(40,68),(39,111),
    (41,114),(41,122),(39,126),(32,129)],black)
turn(haft,'Ferrule',[(37,81),(40,84),(40,101),(39,104),(37,105)],brass)
for z in (67,111):
    turn(haft,'Nickel band',[(40,z),(41,z+1),(41,z+4),(40,z+5)],rim)
for j in range(13):
    z = 303 + j*23
    r = 39 + 2*cos(.51*j)+.34*sin(11*j)
    turn(haft,'Overwrap',[(34,z),(r-1,z+.8),(r,z+4),(r,z+19),
         (r-.4,z+23),(r-2,z+24),(34,z+25)],cloth,6+.5*sin(j),j)
turn(haft,'Tape end',[(37,598),(42,600),(42,615),(40,618),(36,619)],cloth)
turn(haft,'Pommel',[(37,619),(42,620),(43,625),(43,631),(42,633),(39,634)],black)
turn(haft,'Pin stripe',[(41,622),(44,623),(44,626),(42,627)],brass)

bpy.ops.render.render(write_still=True)
