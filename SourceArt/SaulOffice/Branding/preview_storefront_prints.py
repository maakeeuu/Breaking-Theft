"""Blender-only visual proof of the pane-specific artwork (not gameplay/physics QA)."""
from pathlib import Path
import bpy
from mathutils import Vector
src=Path(__file__).resolve().parent
bpy.ops.wm.open_mainfile(filepath=str(src.parent/'SaulBranding.blend'))
sc=bpy.context.scene
prints=[o for o in bpy.data.objects if o and o.name.startswith('PRINT_SAUL_')]
assert len(prints)==6
for o in bpy.data.objects:
    if o:o.hide_render=not o.name.startswith('PRINT_SAUL_')
def block(name,loc,dimensions,mat):
    bpy.ops.mesh.primitive_cube_add(size=1,location=loc);o=bpy.context.object;o.name=name;o.dimensions=dimensions;o.data.materials.append(mat);return o
def mat(n,color,rough=.75):
    m=bpy.data.materials.new(n);m.use_nodes=True;m.node_tree.nodes.get('Principled BSDF').inputs['Base Color'].default_value=(*color,1);m.node_tree.nodes.get('Principled BSDF').inputs['Roughness'].default_value=rough;return m
# Isolated visual fixture matching the actual left-bank window boundaries, NOT exported.
# The same lettering object meshes and material are loaded from SaulBranding.blend above.
back=mat('Review neutral shop interior',(.26,.26,.23))
glazing=mat('Review tinted glazing',(.16,.20,.21),.34)
metal=mat('Review dark mullion',(.036,.039,.037),.42)
l,r=-5.89,-.696;step=(r-l)/3
block('Proof back wall',((l+r)/2,-5.22,1.825),(r-l,.05,2.1),back)
glass={}
for i in range(3):
    for row,z0,z1 in [('LOW',.786,2.273),('TOP',2.347,2.883)]:
        lo=l+step*i+.035;hi=l+step*(i+1)-.035
        glass['PRINT_SAUL_L%02d_%s'%(i+1,row)]=block('Proof pane %s %d'%(row,i+1),((lo+hi)/2,-5.505,(z0+z1)/2),(hi-lo,.009,z1-z0),glazing)
for i in range(4):
    x=l+step*i
    block('Proof frame vertical', (x,-5.56,1.83),(.07,.058,2.18),metal)
for z in [.74,2.31,2.92]:
    block('Proof frame horizontal',((l+r)/2,-5.566,z),(r-l+.07,.056,.075),metal)
bpy.ops.object.camera_add(location=((l+r)/2,-12,1.82));cam=bpy.context.object
cam.rotation_euler=(Vector(((l+r)/2,-5.5,1.82))-cam.location).to_track_quat('-Z','Y').to_euler();cam.data.type='ORTHO';cam.data.ortho_scale=5.52;sc.camera=cam
bpy.ops.object.light_add(type='AREA',location=((l+r)/2,-9.5,4.2));o=bpy.context.object;o.data.energy=430;o.data.shape='DISK';o.data.size=5
o.rotation_euler=(Vector(((l+r)/2,-5.5,1.82))-o.location).to_track_quat('-Z','Y').to_euler()
sc.world.node_tree.nodes['Background'].inputs[1].default_value=.55;sc.render.engine='CYCLES';sc.cycles.samples=6;sc.cycles.use_denoising=True;sc.render.threads_mode='FIXED';sc.render.threads=2
sc.render.resolution_x=900;sc.render.resolution_y=390;sc.render.resolution_percentage=100
sc.render.image_settings.file_format='PNG';sc.render.filepath=str(src/'StorefrontPrintsIntact.png');bpy.ops.render.render(write_still=True)
print('INTACT_RENDER_DONE')
hidden='PRINT_SAUL_L02_LOW';bpy.data.objects[hidden].hide_render=True;glass[hidden].hide_render=True
sc.render.filepath=str(src/'StorefrontPrintsSeparated.png');bpy.ops.render.render(write_still=True)
assert sum(not ob.hide_render for ob in prints)==5
print('MIDDLE_PANE_HIDDEN_RENDER_DONE')
