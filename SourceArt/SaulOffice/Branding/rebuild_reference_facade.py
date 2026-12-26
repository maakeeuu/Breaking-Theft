"""Targeted facade refresh: regenerate these original sign meshes/maps and localized material rows only."""
from pathlib import Path
import bpy,sys,json
src=Path(__file__).resolve().parent
repo=src.parents[2]
art=repo/'Albuquerque/Assets/Art/SaulOffice';tex=art/'Textures'
blend=src.parent/'SaulBranding.blend';fbx=art/'SaulBranding.fbx'
sys.path.insert(0,str(src));sys.dont_write_bytecode=True
from facade_materials import build_maps,merge_records,records
from facade_branding import create_marquee,create_storefront_prints,create_bail_panel
build_maps(tex)
catalog=art/'SaulMaterialCatalog.json'
data=json.loads(catalog.read_text(encoding='utf-8-sig'));merge_records(data['materials'])
assert len({r['name'] for r in data['materials']})==len(data['materials'])
for r in data['materials']:
    for k in ('baseMap','normalMap','maskMap'):
        assert not r[k] or (art/r[k]).exists(),str((r['name'],k,r[k]))
catalog.write_text(json.dumps(data,indent=1)+'\n',encoding='utf-8')
print('LOCAL MATERIALS READY', [r['name'] for r in records()])
bpy.ops.wm.open_mainfile(filepath=str(blend));bpy.context.preferences.filepaths.save_version=0
brand=bpy.data.collections['01 | Period storefront & game mural']
def sig(o):
    return (len(o.data.vertices),len(o.data.polygons),tuple(tuple(v.co) for v in o.data.vertices),tuple(m.name for m in o.data.materials),tuple(tuple(uv.uv) for uv in o.data.uv_layers.active.data))
original={o.name:sig(o) for o in brand.objects if o.type=='MESH' and o.name.startswith('Private study |')}
assert len(original)==5
for o in list(brand.objects):
    if o.type=='MESH' and not o.name.startswith('Private study |'):
        assert o.data.materials and all(m.name.startswith('SGB_') for m in o.data.materials)
        bpy.data.objects.remove(o,do_unlink=True)
def loadim(p,non=False):
    im=bpy.data.images.load(str(art/p),check_existing=True);im.colorspace_settings.name='Non-Color' if non else 'sRGB'
    im.filepath='//../../Albuquerque/Assets/Art/SaulOffice/'+p
    return im
def linear(x):x=int(x,16)/255;return x/12.92 if x<=.04045 else ((x+.055)/1.055)**2.4
def color(h):return (*[linear(h[i:i+2]) for i in [1,3,5]],1)
def make(r):
    m=bpy.data.materials.get(r['name']) or bpy.data.materials.new(r['name'])
    m.use_nodes=True;m.use_fake_user=True
    nd=m.node_tree.nodes;lk=m.node_tree.links;nd.clear();bs=nd.new('ShaderNodeBsdfPrincipled');out=nd.new('ShaderNodeOutputMaterial')
    lk.new(bs.outputs[0],out.inputs[0]);c=color(r['baseColor']);m.diffuse_color=(*c[:3],r['alpha'])
    bs.inputs['Base Color'].default_value=c;bs.inputs['Alpha'].default_value=r['alpha'];bs.inputs['Metallic'].default_value=r['metallic'];bs.inputs['Roughness'].default_value=1-r['smoothness']
    if r['baseMap']:
        d=nd.new('ShaderNodeTexImage');d.image=loadim(r['baseMap'])
        mult=nd.new('ShaderNodeMixRGB');mult.blend_type='MULTIPLY';mult.inputs[0].default_value=1;mult.inputs[2].default_value=c;lk.new(d.outputs['Color'],mult.inputs[1]);lk.new(mult.outputs['Color'],bs.inputs['Base Color'])
        if r['surface']=='cutout':lk.new(d.outputs['Alpha'],bs.inputs['Alpha'])
        if r['name']=='SGB_OpenPrint':lk.new(d.outputs['Color'],bs.inputs['Emission Color'])
    if r['normalMap']:
        d=nd.new('ShaderNodeTexImage');d.image=loadim(r['normalMap'],True);n=nd.new('ShaderNodeNormalMap');n.inputs['Strength'].default_value=r['normalScale'];lk.new(d.outputs['Color'],n.inputs['Color']);lk.new(n.outputs['Normal'],bs.inputs['Normal'])
    if r['maskMap']:
        d=nd.new('ShaderNodeTexImage');d.image=loadim(r['maskMap'],True);d.image.alpha_mode='CHANNEL_PACKED';inv=nd.new('ShaderNodeMath');inv.operation='SUBTRACT';inv.inputs[0].default_value=1;lk.new(d.outputs['Alpha'],inv.inputs[1]);lk.new(inv.outputs[0],bs.inputs['Roughness'])
    if r['surface'] in ('glass','cutout'):m.surface_render_method='DITHERED'
    if r['emissionIntensity']>0:
        if r['name']!='SGB_OpenPrint':bs.inputs['Emission Color'].default_value=color(r['emissionColor'])
        bs.inputs['Emission Strength'].default_value=r['emissionIntensity']
    return m
for r in records():make(r)
for mat in ['SGB_Enamel','SGB_WindowPrint']:
    for node in bpy.data.materials[mat].node_tree.nodes:
        if node.type=='TEX_IMAGE' and node.image:node.image.reload()
def mesh(n,vs,fs,ms,uv=None):
    me=bpy.data.meshes.new(n);me.from_pydata(vs,[],fs);me.materials.append(bpy.data.materials[ms]);me.update()
    o=bpy.data.objects.new(n,me);brand.objects.link(o);l=me.uv_layers.new(name='UVMap')
    for f in me.polygons:
        for i in f.loop_indices:
            vid=me.loops[i].vertex_index;v=vs[vid];l.data[i].uv=uv[vid] if uv else (v[0]*.5,(v[2] if abs(f.normal.y)>.6 else v[1])*.5)
    return o
def slab(n,sh,yf,yb,ms):
    vs=[(x,yf,z) for x,z in sh]+[(x,yb,z) for x,z in sh];l=len(sh)
    return mesh(n,vs,[tuple(range(l)),tuple(reversed(range(l,l*2)))]+[(i,i+l,(i+1)%l+l,(i+1)%l) for i in range(l)],ms)
def box(n,x0,x1,y0,y1,z0,z1,ms):return slab(n,[(x0,z0),(x1,z0),(x1,z1),(x0,z1)],y0,y1,ms)
case=create_marquee(mesh,slab,box)
prints=create_storefront_prints(mesh)
create_bail_panel(mesh,box)
# Reduce trim draw calls by established material groups, keeping print owners separate.
for tag in ('SGB_Rim','SGB_Back','SGB_Fastener','ABQ_Downlight'):
    objs=[o for o in brand.objects if o.type=='MESH' and o.data.materials[0].name==tag]
    if len(objs)>1:
        bpy.ops.object.select_all(action='DESELECT')
        for o in objs:o.select_set(True)
        bpy.context.view_layer.objects.active=objs[0];bpy.ops.object.join();bpy.context.object.name='Trim '+tag
assert original == {o.name:sig(o) for o in brand.objects if o.type=='MESH' and o.name.startswith('Private study |')}
for o in prints:print('PRINT_OWNER',o.name,o['pane_owner'],[tuple(round(c,5) for c in v.co) for v in o.data.vertices])
bpy.ops.object.select_all(action='DESELECT')
for o in brand.objects:o.select_set(True)
bpy.context.view_layer.objects.active=case
bpy.ops.export_scene.fbx(filepath=str(fbx),use_selection=True,object_types={'MESH'},apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',axis_forward='-Z',axis_up='Y',use_space_transform=True,bake_space_transform=False,add_leaf_bones=False,bake_anim=False,path_mode='STRIP',embed_textures=False)
bpy.ops.wm.save_as_mainfile(filepath=str(blend),compress=True,relative_remap=False)
print('FACADES_AND_MATERIALS_EXPORTED; CONSTITUTION GEOMETRY/UV/MATERIALS IDENTICAL')
