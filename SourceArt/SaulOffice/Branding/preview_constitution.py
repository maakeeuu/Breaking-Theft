from pathlib import Path
import bpy
from mathutils import Vector
src=Path(__file__).resolve().parent
bpy.ops.wm.open_mainfile(filepath=str(src.parent/'SaulBranding.blend'))
sc=bpy.context.scene
for o in bpy.data.objects:
    if o:o.hide_render=not o.name.startswith('Private study |')
with bpy.data.libraries.load(str(src.parent/'OfficeProps.blend'),link=False) as (data_from,data_to):
    data_to.objects=[n for n in data_from.objects if n.startswith('Office_')]
print('INTERIOR_PREVIEW_OBJECTS',[o.name for o in data_to.objects if o])
for o in data_to.objects:
    if not o:continue
    sc.collection.objects.link(o);o.hide_render=False
    if o.type=='MESH':
        for j,mat in enumerate(o.data.materials):
            if not mat:continue
            n=mat.name.split('.')[0]
            if n in bpy.data.materials and mat!=bpy.data.materials[n]:
                o.data.materials[j]=bpy.data.materials[n]
def cam_at(name,pos,aim,lens):
    bpy.ops.object.camera_add(location=pos);o=bpy.context.object;o.name=name;o.rotation_euler=(Vector(aim)-o.location).to_track_quat('-Z','Y').to_euler();o.data.lens=lens;return o
def light(name,loc,aim,power,color,size):
    bpy.ops.object.light_add(type='AREA',location=loc);o=bpy.context.object;o.name=name;o.rotation_euler=(Vector(aim)-o.location).to_track_quat('-Z','Y').to_euler();o.data.energy=power;o.data.color=color;o.data.shape='DISK';o.data.size=size
sc.camera=cam_at('Constitution review from desk visitor',(-.08,3.55,1.63),(0.08,7.88,2.0),23)
light('Warm study fill',(0,4.46,3.33),(0,8.0,1.5),300,(1,.82,.60),3.3)
for i,x in enumerate((-3.9,-2.16,0,2.16,3.9)):
    light('Parchment wall wash %d'%i,(x,6.8,3.32),(x,8.2,1.98),48,(1,.75,.49),1.05)
sc.world.node_tree.nodes['Background'].inputs[1].default_value=.22
sc.render.engine='CYCLES';sc.cycles.samples=6;sc.cycles.use_denoising=True;sc.render.threads_mode='FIXED';sc.render.threads=2
sc.render.resolution_x=1040;sc.render.resolution_y=650;sc.render.resolution_percentage=100
sc.render.image_settings.file_format='PNG';sc.render.filepath=str(src/'ConstitutionProof.png')
bpy.ops.render.render(write_still=True)
print('CONSTITUTION_PROOF_RENDER_DONE')
