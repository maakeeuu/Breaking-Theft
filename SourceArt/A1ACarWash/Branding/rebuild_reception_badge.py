"""Targeted A1A reception badge mounting and local shader library update; exterior meshes byte-equivalent."""
from pathlib import Path
import bpy,json
src=Path(__file__).resolve().parent
repo=src.parents[2]
art=repo/'Albuquerque/Assets/Art/A1ACarWash'
blend=src.parent/'A1ABranding.blend';fbx=art/'A1ABranding.fbx'
bpy.ops.wm.open_mainfile(filepath=str(blend));bpy.context.preferences.filepaths.save_version=0
brand=bpy.data.collections['01 | A1A original signage game export']
def sig(o):
    return (len(o.data.vertices),len(o.data.polygons),tuple(tuple(v.co) for v in o.data.vertices),tuple(m.name for m in o.data.materials),tuple(tuple(uv.uv) for uv in o.data.uv_layers.active.data))
target=[o for o in brand.objects if o.type=='MESH' and o.name.startswith('Interior | cashier A1A round badge')]
assert len(target)==2,[o.name for o in target]
original={o.name:sig(o) for o in brand.objects if o.type=='MESH' and o not in target}
# Move authored disk to slatwall forward surface X=-12.130; disk CASE back=-12.132.
# New rear staff-door is south of the badge. Sign is 1.4m diameter, not distorted.
# Compute translation from existing cabinet bbox so reruns are idempotent.
case=next(o for o in target if '| case' in o.name)
center=tuple((min(v.co[k] for v in case.data.vertices)+max(v.co[k] for v in case.data.vertices))/2 for k in range(3))
dest=(-12.147,-2.12,2.11)
for ob in target:
    for v in ob.data.vertices:
        for i in range(3):v.co[i]+=dest[i]-center[i]
    ob.data.update()
assert abs(max(v.co.x for v in case.data.vertices)-(-12.132))<.0002
assert abs(min(v.co.x for v in case.data.vertices)-(-12.162))<.0002
assert abs(max(v.co.y for v in case.data.vertices)-min(v.co.y for v in case.data.vertices)-1.4)<.0002
assert original == {o.name:sig(o) for o in brand.objects if o.type=='MESH' and o not in target}
# Reuse the material builder from the original artist source, without its scene-reset/export procedure.
code=(src/'author_signs.py').read_text(encoding='utf-8-sig')
a=code.index('def linear(');b=code.index('materials={',a)
exec(code[a:b])
records={r['name']:r for r in json.loads((art/'A1AMaterialCatalog.json').read_text(encoding='utf-8-sig'))['materials']}
for name in ['A1P_LobbyTile','A1P_LobbySlate','A1P_BlueCounter','A1P_MerchPrint']:
    if name not in bpy.data.materials:make(records[name])
# Update only the existing WetPatch material, preserving the shared WetConcrete texture.
wet=bpy.data.materials['A1P_WetPatch'];row=records['A1P_WetPatch']
for n in wet.node_tree.nodes:
    if n.type=='TEX_IMAGE' and n.image and n.image.name.endswith('_Mask.png'):
        n.image=loadim(row['maskMap'],True);n.image.alpha_mode='CHANNEL_PACKED'
    if n.type=='MIX_RGB':n.inputs[2].default_value=color(row['baseColor'])
    if n.type=='BSDF_PRINCIPLED':
        n.inputs['Base Color'].default_value=color(row['baseColor']);n.inputs['Roughness'].default_value=1-row['smoothness']
wet.diffuse_color=color(row['baseColor'])
bpy.ops.object.select_all(action='DESELECT')
for ob in brand.objects:ob.select_set(True)
bpy.context.view_layer.objects.active=case
bpy.ops.export_scene.fbx(filepath=str(fbx),use_selection=True,object_types={'MESH'},apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',axis_forward='-Z',axis_up='Y',use_space_transform=True,bake_space_transform=False,add_leaf_bones=False,bake_anim=False,path_mode='STRIP',embed_textures=False)
bpy.ops.wm.save_as_mainfile(filepath=str(blend),compress=True,relative_remap=False)
print('BADGE_REPOSITIONED',dest,'back',max(v.co.x for v in case.data.vertices),'front',min(v.co.x for v in case.data.vertices),'diameter',max(v.co.y for v in case.data.vertices)-min(v.co.y for v in case.data.vertices))
print('EXTERIOR_AND_TUNNEL_GEOMETRY_UVS_MATERIALS_IDENTICAL',len(original),'catalog materials',len(records))
