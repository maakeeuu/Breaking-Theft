import bpy, math, os, json
from pathlib import Path
from mathutils import Vector
root=Path(__file__).resolve().parents[3]
art=root/'Albuquerque/Assets/Art/SaulOffice'
dest=root.parent/'SaulOfficeQA/PeriodExteriorFinalTintedPreviews'
dest.mkdir(exist_ok=True,parents=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
for nm in ['Architecture','Interior','SaulBranding','Environment']:
    bpy.ops.import_scene.fbx(filepath=str(art/(nm+'.fbx')))
for o in bpy.data.objects:
    if o.name.startswith('COL_'):o.hide_render=True
# FBX does not embed the HDRP catalog base textures; reproduce the authored
# color map in this diagnostic render (not an actual player screenshot).
catalog={m['name']:m for m in json.loads((art/'SaulMaterialCatalog.json').read_text())['materials']}
for m in bpy.data.materials:
    rec=catalog.get(m.name.split('.')[0])
    if not rec or not rec.get('baseMap') or not (art/rec['baseMap']).is_file():continue
    m.use_nodes=True;nt=m.node_tree;bs=nt.nodes.get('Principled BSDF')
    if not bs:continue
    im=nt.nodes.new('ShaderNodeTexImage');im.image=bpy.data.images.load(str(art/rec['baseMap']),check_existing=True)
    # Unity HDRP Lit multiplies base map by the catalog sRGB base tint.
    def lin(v):return v/12.92 if v<=.04045 else ((v+.055)/1.055)**2.4
    he=rec.get('baseColor','#ffffff').lstrip('#')
    tint=tuple(lin(int(he[i:i+2],16)/255) for i in (0,2,4))+(1,)
    mix=nt.nodes.new('ShaderNodeMixRGB');mix.blend_type='MULTIPLY';mix.inputs[0].default_value=1;mix.inputs[2].default_value=tint
    nt.links.new(im.outputs['Color'],mix.inputs[1]);nt.links.new(mix.outputs[0],bs.inputs['Base Color'])
    if rec.get('surface')=='cutout':
        nt.links.new(im.outputs['Alpha'],bs.inputs['Alpha'])
sc=bpy.context.scene
world=bpy.data.worlds.new('Exterior desert daylight');world.use_nodes=True
world.node_tree.nodes.get('Background').inputs[0].default_value=(.51,.64,.82,1)
world.node_tree.nodes.get('Background').inputs[1].default_value=.65;sc.world=world
sun=bpy.data.lights.new('New Mexico sun','SUN');sun.energy=3.;sun.angle=.045
o=bpy.data.objects.new('Sun',sun);sc.collection.objects.link(o);o.rotation_euler=Vector((.45,.65,-.95)).to_track_quat('-Z','Y').to_euler()
sc.render.engine='CYCLES';sc.cycles.samples=6;sc.cycles.use_denoising=True
sc.render.resolution_x=1280;sc.render.resolution_y=720;sc.render.resolution_percentage=100
sc.view_settings.view_transform='AgX';sc.view_settings.look='AgX - Medium High Contrast'
views=[
('01_ScreenWide',(-8,-34,3.8),(1,-5.5,3.2),32),
('02_ElevatedMedian',(3.8,-25.5,7.2),(1,-9.6,2.4),30),
('03_NeighborSigns_Rail',(16.6,-15.8,2.8),(10.2,-5.5,3.2),29),
('04_RearService',(8.8,27.5,5.2),(2.2,10.5,1.8),24),
('05_Aerial',(30,-32,25),(0,-.8,0),35),
('06_DetailPlant',(-10.8,-19.35,1.83),(-6.5,-17.15,.42),30),
('07_RearPlatform',(-9.0,15.2,2.55),(-15.3,9.95,.8),35)]
for name,loc,at,lens in views:
    if os.getenv('SG_PREVIEW_ONE')=='1' and name!='01_ScreenWide':continue
    if os.getenv("SG_PREVIEW_SHORT")=="1" and name not in ("01_ScreenWide","03_NeighborSigns_Rail","04_RearService","06_DetailPlant"):continue
    cam=bpy.data.cameras.new(name);cam.lens=lens;co=bpy.data.objects.new(name,cam);sc.collection.objects.link(co);co.location=loc;co.rotation_euler=(Vector(at)-co.location).to_track_quat('-Z','Y').to_euler();sc.camera=co
    sc.render.filepath=str(dest/(name+'.png'));bpy.ops.render.render(write_still=True)
print('SAUL_EXTERIOR_PREVIEWS',dest)
