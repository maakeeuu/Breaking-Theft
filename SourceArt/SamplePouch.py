"""Blender 5.3 -b --factory-startup -P SourceArt/SamplePouch.py.
Clear sample envelope, top-left window (121,174) through (519,560). All modeling dimensions are in pixels.
"""
import bpy
import numpy as np
from pathlib import Path
from mathutils import Vector

if not bpy.app.background:
    raise RuntimeError("Run as a standalone background job.")
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
sc.render.engine = 'CYCLES'
sc.cycles.samples = 64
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
sc.render.resolution_x = sc.render.resolution_y = 640
sc.render.resolution_percentage = 100
sc.render.film_transparent = True
sc.render.image_settings.file_format = 'PNG'
sc.render.image_settings.color_mode = 'RGBA'
sc.render.filepath = str(Path(__file__).resolve().parents[1] /
                         'Albuquerque/Assets/Interface/Resources/NM/SamplePouch.png')
sc.world = bpy.data.worlds.new("Softbox surround")
sc.world.color = (.075,.092,.13)
sc.view_settings.look = 'AgX - Medium High Contrast'


def link(name, data, location):
    obj = bpy.data.objects.new(name, data)
    sc.collection.objects.link(obj)
    obj.location = location
    return obj


cam = link('Overhead', bpy.data.cameras.new('Telecentric'), (0,0,30))
cam.data.type = 'ORTHO'
cam.data.ortho_scale = 6.4
sc.camera = cam


def softbox(pos, size, power, tint):
    src = bpy.data.lights.new('Strip', 'AREA')
    src.shape = 'RECTANGLE'
    src.size, src.size_y = size
    src.energy = power
    src.color = tint
    lamp = link('Strip', src, pos)
    lamp.rotation_euler = Vector(pos).to_track_quat('Z','Y').to_euler()


softbox((-5,7,9), (2,11), 1620, (1,.84,.69))
softbox((8,-1,7), (2,10), 980, (.73,.88,1))
softbox((1,-6,9), (1,9), 580, (.98,.94,.87))


def gaussian(v, width):
    return np.exp(-.5*(v/width)**2)


rng = np.random.default_rng(283)
x,y = np.meshgrid(np.arange(87.,554.),np.arange(51.,594.))
h,w = x.shape
margin = np.minimum.reduce([x-87,553-x,593-y])
pinch = np.maximum(0,(22-margin)/22)
strip = np.clip((y-156)/12,0,1)
curl = np.clip((115-y)/59,0,1)
u = x + (2.1*np.sin(y*.039)+2.4*np.sin(y*.084+x*.04)+.87*np.sin(y*.24+x*.02))*(.2+.65*pinch)
v = y + 1.5*np.sin(x*.042)+.54*np.sin(x*.17)+curl*(3.3*np.cos(x*.023)+1.2*np.sin(x*.054))
z = 1.4*np.sin(x*.044+y*.022)+.64*np.sin(x*.073-y*.046)
folds = np.zeros_like(z)
crease = np.zeros_like(z)
# Creases fan out from the welded edges. Both the depth and the reflected
# light taper along each fold so the center remains transparent.
for i in range(65):
    edge = i%4
    a = rng.uniform(-1.28,1.28)+np.pi*.5*edge
    ox = [96,rng.uniform(100,540),544,rng.uniform(100,540)][edge]
    oy = [rng.uniform(170,580),160,rng.uniform(170,580),582][edge]
    dx = (x-ox)*np.cos(a)+(y-oy)*np.sin(a)
    dy = (y-oy)*np.cos(a)-(x-ox)*np.sin(a)+.00021*dx*dx
    length = rng.uniform(27,139)
    radius = rng.uniform(2,7)
    amp = rng.uniform(1,3.8)*gaussian(dx,length)
    folds += amp*(gaussian(dy,radius)-.57*gaussian(dy+radius,radius*.57))
    crease += amp*gaussian(dy+radius*.53,.92)
z += (1-pinch)*strip*(folds+1.6*np.cos((x-y)*.036))
z += curl*(3.8*np.sin(x*.084)+1.1*np.cos(x*.15))
z += .24*np.sin(y*.71+x*.128)*pinch
z += .18*rng.normal(size=z.shape)*(.25+pinch)
zipper = np.zeros_like(x)
for center,width,depth in [(117,1.4,1.6),(123,2.1,3),(130,2.7,5.2),(137,2,2.6),(143,1,1.6)]:
    zipper += depth*gaussian(y-center,width)
z += zipper + gaussian(y-54,1.3)*2 + .75*gaussian(margin-16,1.4)
alpha = .068 + .07*strip*np.minimum(crease,3)+.2*pinch+.21*gaussian(margin-16,1.6)
alpha += .31*gaussian(margin,2.2)+.24*gaussian(y-54,2)+.055*curl
alpha += np.where((y>111)&(y<149),.26,0)+.094*zipper
alpha += np.where(margin<11,.12*(1+np.cos((x+y)*1.5)),0)
alpha = np.clip(alpha,0,.91).astype('f')

# Single continuous sheet with moulded interlocking tracks and heat-sealed rim.
points = np.stack(((u-320)/100,(320-v)/100,z/100),axis=-1).astype('f')
start = np.arange(h*w).reshape(h,w)[:-1,:-1].ravel()
indices = np.stack((start,start+w,start+w+1,start+1),axis=-1).astype('i')
geo = bpy.data.meshes.new('Embossed film')
geo.vertices.add(w*h)
geo.vertices.foreach_set('co',points.ravel())
geo.loops.add(indices.size)
geo.loops.foreach_set('vertex_index',indices.ravel())
geo.polygons.add(len(start))
geo.polygons.foreach_set('loop_start',np.arange(0,indices.size,4,dtype='i'))
geo.polygons.foreach_set('use_smooth',np.ones(len(start),dtype=bool))
geo.update(calc_edges=True)
density = geo.attributes.new('density','FLOAT','POINT')
density.data.foreach_set('value',alpha.ravel())
tint = geo.attributes.new('zip','FLOAT','POINT')
tint.data.foreach_set('value',gaussian(y-130,2.4).astype('f').ravel())
link('Envelope',geo,(0,0,0))

mat = bpy.data.materials.new('Frosted film')
if not mat.node_tree:
    mat.use_nodes = True
nodes = mat.node_tree.nodes
wire = mat.node_tree.links.new
plastic = nodes.get('Principled BSDF')
plastic.inputs['Roughness'].default_value = .225
plastic.inputs['IOR'].default_value = 1.55
plastic.inputs['Metallic'].default_value = .31
color = nodes.new('ShaderNodeMixRGB')
color.inputs[1].default_value = (.61,.676,.72,1)
color.inputs[2].default_value = (.038,.198,.22,1)
stripe = nodes.new('ShaderNodeAttribute')
stripe.attribute_name = 'zip'
wire(stripe.outputs['Fac'],color.inputs[0])
wire(color.outputs[0],plastic.inputs['Base Color'])
fade = nodes.new('ShaderNodeAttribute')
fade.attribute_name = 'density'
mix = nodes.new('ShaderNodeMixShader')
wire(fade.outputs['Fac'],mix.inputs[0])
wire(nodes.new('ShaderNodeBsdfTransparent').outputs[0],mix.inputs[1])
wire(plastic.outputs[0],mix.inputs[2])
wire(mix.outputs[0],nodes.get('Material Output').inputs[0])
geo.materials.append(mat)
bpy.ops.render.render(write_still=True)
