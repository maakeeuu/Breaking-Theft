from pathlib import Path
import bpy
from mathutils import Vector
src=Path(__file__).resolve().parent
repo=src.parents[2]
blend=src.parent/'SaulBranding.blend'
fbx=repo/'Albuquerque/Assets/Art/SaulOffice/SaulBranding.fbx'
bpy.ops.wm.open_mainfile(filepath=str(blend))
bpy.context.preferences.filepaths.save_version=0
ob=bpy.data.objects['Private study | constitutional text mural']
assert len(ob.data.vertices)==4 and len(ob.data.polygons)==1 and ob.data.materials[0].name=='SGB_Parchment'
# Props artist's 75mm deep wall is centred Y=8.92, inside face Y=8.8825.
# 25mm offset towards camera avoids occlusion, while columns and portholes remain forward.
for v in ob.data.vertices:
    v.co.y=8.8575
    if v.co.z<1.09:v.co.z=1.09
for l in ob.data.uv_layers.active.data:
    if l.uv.y<.001:l.uv.y=(1.09-.875)/(3.325-.875)
ob.data.update()
assert ob.data.polygons[0].normal.y < -.999
assert max(v.co.y for v in ob.data.vertices)<8.86
print('MURAL verified:', [tuple(round(c,5) for c in v.co) for v in ob.data.vertices], list(ob.data.polygons[0].normal))
bpy.ops.object.select_all(action='DESELECT')
for o in bpy.data.collections['01 | Period storefront & game mural'].objects:o.select_set(True)
bpy.context.view_layer.objects.active=ob
bpy.ops.export_scene.fbx(filepath=str(fbx),use_selection=True,object_types={'MESH'},apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',axis_forward='-Z',axis_up='Y',use_space_transform=True,bake_space_transform=False,add_leaf_bones=False,bake_anim=False,path_mode='STRIP',embed_textures=False)
bpy.ops.wm.save_as_mainfile(filepath=str(blend),compress=True,relative_remap=False)
print('MURAL_UPDATED_ONLY')

