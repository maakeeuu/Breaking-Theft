"""Native Blender comparison proof, using final replacement meshes plus unchanged
legacy exterior archive as context. No scene/game asset write."""
from pathlib import Path
import bpy,gzip,struct,json,math,sys
from mathutils import Vector
import numpy as np
src=Path(__file__).resolve().parent
repo=src.parents[1];art=repo/'Albuquerque/Assets/Art'
bpy.ops.wm.open_mainfile(filepath=str(src/'Environment.blend'))
sc=bpy.context.scene
meta=json.loads((art/'House.json').read_text(encoding='utf-8-sig'))
oldDisable=set(json.loads((art/'WalterExterior/WalterLegacyReplacement.json').read_text())['disableRenderers'])
matdefs={m['name']:m for m in meta['materials']}
mats={}
def lin(x):return x/12.92 if x<.04045 else ((x+.055)/1.055)**2.4
def color(h):return (*[lin(int(h[i:i+2],16)/255) for i in [1,3,5]],1)
def material(key):
    if key in mats:return mats[key]
    rec=matdefs[key];m=bpy.data.materials.new('Legacy_'+key)
    m.use_nodes=True;m.diffuse_color=color(rec['color'])
    node=m.node_tree.nodes.get('Principled BSDF');node.inputs['Base Color'].default_value=m.diffuse_color
    node.inputs['Metallic'].default_value=rec['metallic'];node.inputs['Roughness'].default_value=1-rec['smoothness']
    if rec['texture'] and (art/rec['texture']).exists() and key not in ('YWater','YGlass','WindowFilm','BronzeGlass'):
        im=bpy.data.images.load(str(art/rec['texture']),check_existing=True)
        tx=m.node_tree.nodes.new('ShaderNodeTexImage');tx.image=im
        mix=m.node_tree.nodes.new('ShaderNodeMixRGB');mix.blend_type='MULTIPLY';mix.inputs[0].default_value=1;mix.inputs[1].default_value=m.diffuse_color
        m.node_tree.links.new(tx.outputs['Color'],mix.inputs[2]);m.node_tree.links.new(mix.outputs[0],node.inputs['Base Color'])
    if key=='YWater':node.inputs['Roughness'].default_value=.21;node.inputs['Base Color'].default_value=(.025,.23,.27,1)
    if key in ('WindowFilm','BronzeGlass'):node.inputs['Base Color'].default_value=(.17,.23,.24,1);node.inputs['Roughness'].default_value=.23
    mats[key]=m;return m
context=bpy.data.collections.new('Proof_only_existing_exterior');sc.collection.children.link(context)
f=gzip.open(art/'WhiteHouse.abq','rb');readint=lambda:struct.unpack('<i',f.read(4))[0]
for _ in range(readint()):
    key=f.read(readint()).decode();nv,ni=readint(),readint()
    if (not key.startswith(('Street__','Backyard__','Outside__','EntryLeaf__','Slider__','Springboard__','Shell__','Dining__')) and key not in ('Eggshell','Ceiling','BronzeGlass','Sash','Edging')) or key in oldDisable:
        f.seek(nv*32+ni*4,1);continue
    surf=key.split('__')[-1]
    if surf not in matdefs or surf=='Day':f.seek(nv*32+ni*4,1);continue
    arr=np.frombuffer(f.read(nv*32),dtype='<f4').reshape(nv,8)
    inds=np.frombuffer(f.read(ni*4),dtype='<i4').reshape(-1,3)[:,[0,2,1]]
    v=arr[:,[0,2,1]].copy()
    # Full geometry for exterior/yard; exclude remote neighborhood street backdrop
    # only if outside proof view, not for rendering inside actual game.
    me=bpy.data.meshes.new(key);me.from_pydata(v.tolist(),[],inds.tolist());me.update()
    me.materials.append(material(surf))
    uv=me.uv_layers.new(name='UVMap')
    loopidx=np.empty(len(me.loops),dtype=np.int32);me.loops.foreach_get('vertex_index',loopidx)
    uv.data.foreach_set('uv',np.ascontiguousarray(arr[loopidx,6:8]).ravel())
    if surf.startswith(('FtLeaf','YGreen','YOlive','YBrush','YLime')):
        for poly in me.polygons:poly.use_smooth=True
    ob=bpy.data.objects.new(key,me);context.objects.link(ob)
f.close()
sun=bpy.data.lights.new('Proof sun','SUN');sun.energy=3.;sun.angle=.12
s=bpy.data.objects.new('Proof sun',sun);sc.collection.objects.link(s);s.rotation_euler=(.65,-.48,-.68)
cam=bpy.data.objects.new('Proof camera',bpy.data.cameras.new('Proof camera'));sc.collection.objects.link(cam);sc.camera=cam
sc.render.engine='CYCLES';sc.cycles.samples=6;sc.cycles.use_denoising=True
sc.render.threads_mode='FIXED';sc.render.threads=1
sc.render.resolution_x=1440;sc.render.resolution_y=810;sc.render.resolution_percentage=100
sc.view_settings.view_transform='AgX';sc.render.image_settings.file_format='PNG'
out=src/'Previews';out.mkdir(exist_ok=True)
views=[
 ('01_Front_Street',(-10.2,-28.3,1.56),(4.20,-6.8,1.42),36),
 ('02_Front_Entry',(5.0,-11.2,1.62),(3.3,-4.7,1.02),33),
 ('03_Mailbox',(11.95,-18.3,1.54),(10.67,-15.27,.83),49),
 ('04_Back_Pool',(2.4,11.38,1.62),(12.7,12.85,.92),30),
 ('05_Back_Windows',(6.28,10.06,1.6),(6.75,7.40,.75),31),
 ('06_Retaining_Bed',(4.7,14.4,1.61),(11.3,17.90,.83),35)
]
if '--focused' in sys.argv:
    views=[v for v in views if v[0] in ('01_Front_Street','02_Front_Entry','03_Mailbox','05_Back_Windows')]
for name,pos,focus,lens in views:
    cam.location=pos;cam.rotation_euler=(Vector(focus)-cam.location).to_track_quat('-Z','Y').to_euler();cam.data.lens=lens
    sc.render.filepath=str(out/(name+'.png'));bpy.ops.render.render(write_still=True)
print('WALTER proof renders:',[v[0] for v in views],flush=True)
