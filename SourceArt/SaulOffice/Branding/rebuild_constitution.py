"""Targeted rebuild of the five Constitution prints in edit-ready branding blend.
Does not alter exterior meshes, other textures, catalog or scene settings."""
from pathlib import Path
import bpy,sys
from mathutils import Vector
src=Path(__file__).resolve().parent
repo=src.parents[2]
blend=src.parent/'SaulBranding.blend'
fbx=repo/'Albuquerque/Assets/Art/SaulOffice/SaulBranding.fbx'
bpy.ops.wm.open_mainfile(filepath=str(blend))
bpy.context.preferences.filepaths.save_version=0
brand=bpy.data.collections['01 | Period storefront & game mural']
# Replace only the old print object; preserve all exterior geometry byte-for-byte in the source meshes.
def sig(o):
    return (len(o.data.vertices),len(o.data.polygons),tuple(tuple(v.co) for v in o.data.vertices),tuple(m.name for m in o.data.materials))
original={o.name:sig(o) for o in brand.objects if o.type=='MESH' and not o.name.startswith('Private study |')}
for o in list(brand.objects):
    if o.name.startswith('Private study |'):
        assert o.data.materials[0].name=='SGB_Parchment'
        bpy.data.objects.remove(o,do_unlink=True)
m=bpy.data.materials['SGB_Parchment']
for n in m.node_tree.nodes:
    if n.type=='TEX_IMAGE' and n.image:
        n.image.filepath='//../../Albuquerque/Assets/Art/SaulOffice/Textures/SG_Constitution_Mural.png'
        n.image.reload()
        assert tuple(n.image.size)==(2048,2048)
def mesh(n,vs,fs,ms,uv):
    me=bpy.data.meshes.new(n);me.from_pydata(vs,[],fs);me.materials.append(bpy.data.materials[ms]);me.update()
    o=bpy.data.objects.new(n,me);brand.objects.link(o)
    l=me.uv_layers.new(name='UVMap')
    for f in me.polygons:
        for i in f.loop_indices:l.data[i].uv=uv[me.loops[i].vertex_index]
    o['authorship']='Original separate Constitutional parchment panels; use public-domain text and own letterwork.'
    return o
sys.path.insert(0,str(src))
from constitutional_panels import create_constitution_panels
panels=create_constitution_panels(mesh)
assert len(panels)==5
assert original == {o.name:sig(o) for o in brand.objects if o.type=='MESH' and not o.name.startswith('Private study |')}
for o in panels:
    print('PANEL_OK',o.name,tuple(o.data.polygons[0].normal),[tuple(round(c,4) for c in v.co) for v in o.data.vertices])
bpy.ops.object.select_all(action='DESELECT')
for o in brand.objects:o.select_set(True)
bpy.context.view_layer.objects.active=panels[2]
bpy.ops.export_scene.fbx(filepath=str(fbx),use_selection=True,object_types={'MESH'},apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',axis_forward='-Z',axis_up='Y',use_space_transform=True,bake_space_transform=False,add_leaf_bones=False,bake_anim=False,path_mode='STRIP',embed_textures=False)
bpy.ops.wm.save_as_mainfile(filepath=str(blend),compress=True,relative_remap=False)
print('CONSTITUTION_ATLAS_AND_5_PANELS_SAVED_EXTERIOR_GEOMETRY_UNCHANGED')
