"""Targeted Branding update: split window vinyl into pane-owned decals only."""
from pathlib import Path
import bpy,sys
src=Path(__file__).resolve().parent
repo=src.parents[2]
blend=src.parent/'SaulBranding.blend'
fbx=repo/'Albuquerque/Assets/Art/SaulOffice/SaulBranding.fbx'
bpy.ops.wm.open_mainfile(filepath=str(blend))
bpy.context.preferences.filepaths.save_version=0
brand=bpy.data.collections['01 | Period storefront & game mural']
def print_only(o):
    return o.type=='MESH' and len(o.data.materials)==1 and o.data.materials[0].name=='SGB_WindowPrint'
def sig(o):
    return (len(o.data.vertices),len(o.data.polygons),tuple(tuple(v.co) for v in o.data.vertices),tuple(m.name for m in o.data.materials),tuple(tuple(uv.uv) for uv in o.data.uv_layers.active.data))
original={o.name:sig(o) for o in brand.objects if o.type=='MESH' and not print_only(o)}
old=[o for o in brand.objects if print_only(o)]
assert len(old)==1 or len(old)==6
for o in old:
    bpy.data.objects.remove(o,do_unlink=True)
def mesh(n,vs,fs,ms,uv):
    me=bpy.data.meshes.new(n);me.from_pydata(vs,[],fs);me.materials.append(bpy.data.materials[ms]);me.update()
    o=bpy.data.objects.new(n,me);brand.objects.link(o)
    l=me.uv_layers.new(name='UVMap')
    for f in me.polygons:
        for i in f.loop_indices:l.data[i].uv=uv[me.loops[i].vertex_index]
    return o
sys.path.insert(0,str(src));sys.dont_write_bytecode=True
from storefront_prints import create_storefront_prints
prints=create_storefront_prints(mesh)
assert original == {o.name:sig(o) for o in brand.objects if o.type=='MESH' and not print_only(o)}
for o in prints:
    assert o.data.materials[0].name=='SGB_WindowPrint'
    print(o.name,o['pane_owner'],[tuple(round(c,5) for c in v.co) for v in o.data.vertices],[tuple(round(c,6) for c in l.uv) for l in o.data.uv_layers.active.data])
bpy.ops.object.select_all(action='DESELECT')
for o in brand.objects:o.select_set(True)
bpy.context.view_layer.objects.active=prints[0]
bpy.ops.export_scene.fbx(filepath=str(fbx),use_selection=True,object_types={'MESH'},apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',axis_forward='-Z',axis_up='Y',use_space_transform=True,bake_space_transform=False,add_leaf_bones=False,bake_anim=False,path_mode='STRIP',embed_textures=False)
bpy.ops.wm.save_as_mainfile(filepath=str(blend),compress=True,relative_remap=False)
print('SIX_PRINTS_EXPORTED; EXTERIOR CABINET, BAIL BONDS, AND CONSTITUTION GEOMETRY/UV IDENTICAL')
