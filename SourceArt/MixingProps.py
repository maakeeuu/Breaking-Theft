"""Blender 5.3 -b --factory-startup -P SourceArt/MixingProps.py.
Top-down prop atlas, 512 px per cell. All modeling dimensions are in pixels.
"""
import bpy
import bmesh
from math import sin, cos, radians, tau, exp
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
sc.cycles.transmission_bounces = 8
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
sc.render.resolution_x = sc.render.resolution_y = 2048
sc.render.resolution_percentage = 100
sc.render.film_transparent = True
sc.cycles.film_transparent_glass = True
sc.cycles.film_transparent_roughness = .2
sc.render.image_settings.file_format = 'PNG'
sc.render.image_settings.color_mode = 'RGBA'
sc.render.filepath = str(Path(__file__).resolve().parents[1] /
                         'Albuquerque/Assets/Interface/Resources/NM/MixingProps.png')
sc.world = bpy.data.worlds.new("Softbox surround")
sc.world.color = (.19,.215,.232)
sc.view_settings.look = 'AgX - Medium High Contrast'


def link(name, data, location):
    obj = bpy.data.objects.new(name, data)
    sc.collection.objects.link(obj)
    obj.location = location
    return obj


cam = link('Overhead', bpy.data.cameras.new('Telecentric'), (0,0,30))
cam.data.type = 'ORTHO'
cam.data.ortho_scale = 20.48
sc.camera = cam


def softbox(pos, size, power, tint):
    src = bpy.data.lights.new('Strip', 'AREA')
    src.shape = 'RECTANGLE'
    src.size, src.size_y = size
    src.energy = power
    src.color = tint
    lamp = link('Strip', src, pos)
    lamp.rotation_euler = Vector(pos).to_track_quat('Z','Y').to_euler()


softbox((-16,20,19), (11,29), 24000, (1,.81,.62))
softbox((18,-1,12), (4,31), 6400, (.77,.88,1))
softbox((0,-18,-9), (24,8), 8700, (1,.8,.54))
softbox((2,12,-16), (30,6), 11500, (1,.93,.8))


def material(name, color, rough, transmit=0, grain=0):
    m = bpy.data.materials.new(name)
    if not m.node_tree:
        m.use_nodes = True
    nodes = m.node_tree.nodes
    wire = m.node_tree.links.new
    s = nodes.get('Principled BSDF').inputs
    s['Base Color'].default_value = (*color,1)
    s['Roughness'].default_value = rough
    s['Transmission Weight'].default_value = transmit
    s['IOR'].default_value = 1.48
    if grain:
        def noise(freq):
            n = nodes.new('ShaderNodeTexNoise')
            n.inputs['Scale'].default_value = freq
            n.inputs['Detail'].default_value = 3
            wire(nodes.new('ShaderNodeTexCoord').outputs['Object'],n.inputs['Vector'])
            return n.outputs['Fac']
        ramp = nodes.new('ShaderNodeValToRGB')
        a,b = ramp.color_ramp.elements
        a.position,b.position = .32,.63
        a.color,b.color = (*[v*.47 for v in color],1),(*color,1)
        wire(noise(grain),ramp.inputs[0])
        wire(ramp.outputs[0],s['Base Color'])
        n = nodes.new('ShaderNodeBump')
        n.inputs['Strength'].default_value = .6
        n.inputs['Distance'].default_value = .014
        wire(noise(69),n.inputs['Height'])
        wire(n.outputs['Normal'],s['Normal'])
    return m


glass = material('Borosilicate',(.83,.94,.93),.055,1)
amber = material('Amber glass',(.56,.137,.025),.092,.94)
fluid = material('Syrup',(.33,.077,.009),.07,.52)
powder = material('Powder',(.83,.647,.41),.87,grain=44)
stock = material('Manila',(.84,.59,.274),.87,grain=7)
ink = material('Ink',(.015,.009,.006),.53)
enamel = material('Silkscreen',(.91,.929,.846),.53)


def mesh(name, verts, faces, mat, smooth=True):
    geo = bpy.data.meshes.new(name)
    geo.from_pydata([Vector(v)*.01 for v in verts],[],faces)
    geo.materials.append(mat)
    if smooth:
        geo.polygons.foreach_set('use_smooth',[True]*len(faces))
    obj = link(name,geo,(0,0,0))
    obj.parent = pivot
    return obj


def lathe(name, profile, mat, spout=False):
    n = 128
    verts,faces = [],[]
    for i,(r,z) in enumerate(profile):
        for j in range(n):
            angle = tau*j/n
            k = i*n+j
            l = i*n+(j+1)%n
            lip = exp(-48*(1-cos(angle))) * max(0,(z-82)/68)**2 if spout else 0
            verts.append(((r+22*lip)*cos(angle),(r+22*lip)*sin(angle),z+4*lip))
            if i:
                faces.append((k-n,l-n,l,k))
    faces += [tuple(reversed(range(n))),tuple(range(len(verts)-n,len(verts)))]
    return mesh(name,verts,faces,mat)


def level(obj, angle, z):
    # Cut the closed fill mesh against the horizontal free surface.
    geo = obj.data
    bm = bmesh.new()
    bm.from_mesh(geo)
    normal = Vector((-sin(angle),0,cos(angle)))
    cut = bmesh.ops.bisect_plane(bm,geom=list(bm.verts)+list(bm.edges)+list(bm.faces),
                                plane_no=normal,plane_co=normal*z*.01,clear_outer=True)
    edges = [e for e in cut['geom_cut'] if isinstance(e,bmesh.types.BMEdge)]
    cap = bmesh.ops.holes_fill(bm,edges=edges)['faces']
    for f in cap:
        f.smooth = False
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    bm.to_mesh(geo)
    bm.free()


def patch(radius, u, v, w, h, mat, side=1):
    # Project the paper stock and spot colors onto the cylindrical wall.
    count = max(1,int(w/6))
    verts = []
    for i in range(count+1):
        a = (u+w*(i/count-.5))/radius
        for z in (v-h/2,v+h/2):
            verts.append((side*radius*cos(a),radius*sin(a),z))
    faces = [(i,i+2,i+3,i+1) for i in range(0,count*2,2)]
    mesh('Print',verts,faces,mat)



def bottle():
    lathe('Amber bottle',[(6,-194),(106,-194),(124,-201),(132,-201),(138,-197),
        (141,-187),(141,-178),(140,-170),(140,28),(139,46),(134,62),(124,77),
        (101,94),(70,107),(53,115),(43,122),(40,131),(40,159),(46,162),
        (46,170),(41,172),(42,181),(48,185),(49,198),(46,202),(34,202),
        (31,198),(31,128),(34,119),(49,106),(91,90),(115,74),(128,55),
        (131,32),(131,-164),(125,-178),(103,-180),(6,-176)],amber)
    fill = lathe('Liquid',[(4,-174),(113,-174),(128,-162),(129,31),(127,54),
                 (112,72),(90,88),(47,103),(31,118),(29,128),(29,199)],fluid)
    level(fill,tilt,[17,14,9,6,3,-6,-22,-55][pose])
    patch(141,-2,-62,376,172,stock)
    for z in (14,8,-132,-138):
        patch(142,-2,z,376,2,ink)
    for sign in (-1,1):
        for j in range(3):
            patch(142,sign*121,-55-9*j,44-7*j,2,ink)
    # Three slanted ink strokes on the aged paper.
    for n in (-1,0,1):
        strip = []
        for j in range(17):
            a = (j-8)*5/142
            for h in (-7,7):
                strip.append((142*cos(a),142*sin(a),h-62+n*26+j-8))
        mesh('Ink bar',strip,[(j,j+2,j+3,j+1) for j in range(0,32,2)],ink)


def beaker():
    lathe('Rolled rim',[(6,-147),(114,-147),(130,-146),(137,-143),
        (140,-138),(141,-129),(141,100),(142,131),(144,139),(149,144),
        (149,148),(147,150),(142,150),(138,147),(135,139),(134,128),
        (134,-121),(131,-129),(125,-133),(113,-134),(6,-134)],glass,True)
    fill = lathe('Fine grain',[(6,-132),(117,-132),(132,-120),(132,139)],powder,True)
    level(fill,max(0,tilt-.36),[7,7,5,-2,-8,-25,-43,-72][pose])
    for j in range(11):
        patch(141.6,0,-109+j*22,77 if j%2==0 else 41,3,enamel,-1)
    for s in (-1,1):
        patch(141.6,s*92,50,37,66,enamel,-1)


for cell in range(16):
    pose = cell%8
    tilt = radians(pose*14)*(1 if cell<8 else -1)
    pivot = link('Cell %02d'%cell,None,((cell%4-1.5)*5.12,(1.5-cell//4)*5.12,0))
    pivot.rotation_euler.y = tilt
    if cell<8:
        beaker()
    else:
        bottle()

bpy.ops.render.render(write_still=True)
