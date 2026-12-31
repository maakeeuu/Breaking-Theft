"""Neutral studio proof for a .blend file, in an isolated background scene."""
import bpy,sys
from mathutils import Vector
from math import radians
from pathlib import Path
assert bpy.app.background
a=sys.argv[sys.argv.index('--')+1:]
out=Path(a[0])
sc=bpy.context.scene
sc.render.engine='CYCLES'
sc.cycles.samples=12
sc.cycles.max_bounces=7
sc.cycles.use_denoising=True
try:
    prefs=bpy.context.preferences.addons['cycles'].preferences
    prefs.compute_device_type='OPTIX'
    prefs.get_devices()
    if any(d.type=='OPTIX' for d in prefs.devices):
        for d in prefs.devices:d.use=(d.type=='OPTIX')
        sc.cycles.device='GPU'
except (TypeError,RuntimeError) as err:print(err)
sc.view_settings.look='AgX - Medium High Contrast'
sc.render.resolution_x=1280
sc.render.resolution_y=740
sc.render.resolution_percentage=100
sc.world=bpy.data.worlds.new("Sky")
sc.world.use_nodes=True
bg=next(n for n in sc.world.node_tree.nodes if n.type=='BACKGROUND')
env=sc.world.node_tree.nodes.new('ShaderNodeTexEnvironment')
env.image=bpy.data.images.load(str(Path(bpy.utils.system_resource('DATAFILES'))/'studiolights/world/courtyard.exr'))
sc.world.node_tree.links.new(env.outputs[0],bg.inputs[0])
bg.inputs[1].default_value=.85
bpy.ops.mesh.primitive_plane_add(size=220,location=(0,0,-.0001))
ground=bpy.context.object
m=bpy.data.materials.new('Studio concrete')
m.use_nodes=True
bs=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
bs.inputs[0].default_value=(.158,.158,.146,1)
bs.inputs['Roughness'].default_value=.737
ground.data.materials.append(m)
bpy.ops.object.light_add(type='SUN', location=(0,0,10))
key=bpy.context.object
key.data.energy=2.28
key.data.angle=.063
key.rotation_euler=(radians(-33),radians(27),radians(-16))
for loc,width,power in [((-5,0,4),5,227),((4,2,6),4,365)]:
    bpy.ops.object.light_add(type='AREA',location=loc)
    l=bpy.context.object
    l.data.energy=power
    l.data.shape='RECTANGLE'
    l.data.size=width
    l.data.size_y=1.28
    l.rotation_euler=(-Vector(loc)).to_track_quat('-Z','Y').to_euler()
bpy.ops.object.camera_add()
sc.camera=bpy.context.object
cam=sc.camera
for j,s in enumerate(a[1:]):
    p=[float(x) for x in s.split(",")]
    for ob in sc.objects:
        if ob.type=='MESH' and ob!=ground and not ob.hide_get():
            ob.hide_render=abs(ob.location.x-p[3])>3 and len(p)<8
    cam.location=p[:3]
    cam.rotation_euler=(Vector(p[3:6])-cam.location).to_track_quat('-Z','Y').to_euler()
    cam.data.lens=p[6]
    sc.render.filepath=str(out)+str(j)+'.png'
    bpy.ops.render.render(write_still=True)
