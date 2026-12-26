"""Photograph final body + independently frozen detail blend, without saving/exporting assets."""
import bpy, os, math
from mathutils import Vector
ROOT=os.path.dirname(os.path.abspath(__file__))
# Body .blend must already be loaded via blender -b.
scene=bpy.context.scene
dpath=os.path.join(os.path.dirname(ROOT),'Details','ElCaminoDetails.blend')
with bpy.data.libraries.load(dpath,link=False) as (src,dst):
 assert 'JEC_DetailAsset' in src.collections
 dst.collections=['JEC_DetailAsset']
for c in dst.collections:scene.collection.children.link(c)
for o in bpy.data.objects:
 if o.name.startswith(('Preview_Tire_','Preview_Rim_','Preview_Hub_','Preview_Floor')):o.hide_render=True
bpy.ops.mesh.primitive_plane_add(size=180,location=(0,0,-.007))
floor=bpy.context.object;floor.name='RenderOnly_StudioPlane';floor.data.materials.append(bpy.data.materials['JEC_Preview_Floor'])
# Cycles and packed detail textures, camera/lighting changes are preview-only.
scene.render.engine='CYCLES';scene.cycles.samples=48;scene.cycles.use_denoising=True
try:
 prefs=bpy.context.preferences.addons['cycles'].preferences;prefs.compute_device_type='OPTIX';prefs.get_devices()
 usable=[d for d in prefs.devices if d.type!='CPU']
 if usable:
  for d in prefs.devices:d.use=(d.type!='CPU')
  scene.cycles.device='GPU'
except Exception as e:print(e)
cam=bpy.data.objects['Preview_Camera'];camd=cam.data;scene.camera=cam;camd.clip_end=250
scene.render.resolution_x=1600;scene.render.resolution_y=1000;scene.render.resolution_percentage=100
scene.render.image_settings.file_format='PNG';scene.render.film_transparent=False
scene.view_settings.view_transform='AgX';scene.view_settings.look='AgX - Medium High Contrast';scene.view_settings.exposure=-.25
out=os.path.join(ROOT,'FinalPreview');os.makedirs(out,exist_ok=True)
views=[
 ('Front34',(6.2,-7.2,2.9),(0,-.05,.72),False,0,58),
 ('Rear34',(-6.1,7.2,2.9),(0,.1,.76),False,0,58),
 ('Side',(-8.8,0,.92),(0,0,.74),True,5.75,52),
 ('Top',(0,0,9),(0,0,.74),True,5.75,52),
 ('Front',(0,-8.6,2.17),(0,-.18,.74),True,3.45,52),
 ('Rear',(0,8.6,2.18),(0,.2,.75),True,3.45,52)]
for name,eye,target,ortho,scale,lens in views:
 cam.location=eye;cam.rotation_euler=(Vector(target)-cam.location).to_track_quat('-Z','Y').to_euler()
 if name=='Top':cam.rotation_euler=(0,0,math.pi/2)
 camd.type='ORTHO' if ortho else 'PERSP';camd.ortho_scale=scale if ortho else 6
 camd.lens=lens
 scene.render.filepath=os.path.join(out,'JesseElCamino_'+name+'.png')
 bpy.ops.render.render(write_still=True)
print('JEC_FINAL_PREVIEW_DONE')
