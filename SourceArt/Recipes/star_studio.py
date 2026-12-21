"""Blender 5.3, background. Product view without the fingers covering the print."""
import bpy
from pathlib import Path
from math import radians
from mathutils import Vector

root=Path(__file__).resolve().parents[2]
bpy.ops.wm.open_mainfile(filepath=str(root/'SourceArt/Star.blend'))
sc=bpy.context.scene
lcd=bpy.data.materials['StarLCD']
nt=lcd.node_tree
image=nt.nodes.new('ShaderNodeTexImage')
image.image=bpy.data.images.load(str(root/'Albuquerque/Assets/Interface/Resources/NM/StarLcd.png'))
# The LCD uses the wallpaper tile at the top left of the atlas.
panel=sc.objects['Capacitive panel']
for loop in panel.data.uv_layers.active.data:
    loop.uv=loop.uv*.2497+Vector((.00015,.75015))
emission=nt.nodes.new('ShaderNodeEmission')
emission.inputs['Strength'].default_value=1.28
nt.links.new(image.outputs['Color'],emission.inputs['Color'])
nt.links.new(emission.outputs[0],nt.nodes.get('Material Output').inputs[0])
body=[o for o in sc.objects if o.type=='MESH']
for obj in body:
    rev=obj.copy()
    sc.collection.objects.link(rev)
    obj.rotation_euler.z=radians(12)
    obj.location=(-3.75,-1,6.14)
    rev.rotation_euler.z=radians(163)
    rev.location=(3.75,.95,6.14)
bpy.ops.mesh.primitive_plane_add(size=200, location=(0,0,-.002))
floor=bpy.data.materials.new('Studio slate')
floor.diffuse_color=(.038,.021,.036,1)
floor.use_nodes=True
p=floor.node_tree.nodes.get('Principled BSDF')
p.inputs['Base Color'].default_value=floor.diffuse_color
p.inputs['Roughness'].default_value=.31
bpy.context.object.data.materials.append(floor)
for ob in sc.objects:
    if ob.type=='LIGHT':ob.location.z+=6.14
cam=sc.camera
cam.location=(0,-55,11.8)
cam.rotation_euler=(Vector((0,0,6.08))-cam.location).to_track_quat('-Z','Y').to_euler()
cam.data.ortho_scale=25
sc.render.resolution_x=1920
sc.render.resolution_y=1080
sc.cycles.samples=16
sc.render.film_transparent=False
sc.render.filepath=str(root.parent/'work/star/StarStudio.png')
bpy.ops.render.render(write_still=True)
