"""Reference facade proof from actual authored Architecture/Branding/Props. Never saved into the game scene."""
from pathlib import Path
import bpy
from mathutils import Vector
src=Path(__file__).resolve().parent
bpy.ops.wm.open_mainfile(filepath=str(src.parent/'SaulBranding.blend'))
sc=bpy.context.scene
brand=bpy.data.collections['01 | Period storefront & game mural']
for o in bpy.data.objects:
    if o:o.hide_render=not (o.name in brand.objects and not o.name.startswith('Private study |'))
def import_objects(path,accept):
    with bpy.data.libraries.load(str(path),link=False) as (a,b):
        b.objects=[n for n in a.objects if accept(n)]
    for o in b.objects:
        if not o:continue
        if o.name not in sc.collection.objects:sc.collection.objects.link(o)
        o.hide_render=False
        if o.type=='MESH':
            for j,m in enumerate(o.data.materials):
                if not m:continue
                n=m.name.split('.')[0]
                if n in bpy.data.materials and m!=bpy.data.materials[n]:
                    o.data.materials[j]=bpy.data.materials[n]
    return [o for o in b.objects if o]
arch=import_objects(src.parent/'SaulArchitecture.blend',lambda n:n.startswith(('A','PANE_','DOOR_SAUL_ENTRY')))
props=import_objects(src.parent/'OfficeProps.blend',lambda n:n.startswith(('Reception_SlatBlinds','Liberty_')))
print('PROOF_LINKED',len(arch),len(props))
# Sky, camera and the same four little sign lamps added only to the nonexported render scene.
def light(kind,n,p,target,energy,color,size=None):
    bpy.ops.object.light_add(type=kind,location=p);o=bpy.context.object;o.name=n;o.data.energy=energy;o.data.color=color;o.rotation_euler=(Vector(target)-o.location).to_track_quat('-Z','Y').to_euler()
    if kind=='AREA':o.data.shape='DISK';o.data.size=size or 1
    if kind=='SPOT':o.data.spot_size=.96;o.data.spot_blend=.56;o.data.shadow_soft_size=.06
    return o
sc.world.node_tree.nodes['Background'].inputs[0].default_value=(.24,.32,.49,1);sc.world.node_tree.nodes['Background'].inputs[1].default_value=.32
light('AREA','Dusk frontage fill',(-5,-15,8),(0,-5.45,3),1300,(.72,.80,1),10)
for i,x in enumerate((-1.60,-.20,1.25,2.70)):light('SPOT','Sign wash %d'%i,(x,-5.85,4.18),(x,-5.665,4.62),14,(1,.86,.65))
for x in (-4.65,-1.30,1.60,4.4):light('SPOT','Canopy down',(x,-6.15,3.55),(x,-5.68,1.4),105,(1,.88,.71))
bpy.ops.object.camera_add(location=(-8.6,-14.5,2.35));cam=bpy.context.object
cam.rotation_euler=(Vector((.45,-5.5,2.7))-cam.location).to_track_quat('-Z','Y').to_euler();cam.data.lens=27;sc.camera=cam
sc.render.engine='CYCLES';sc.cycles.samples=6;sc.cycles.use_denoising=True;sc.render.threads_mode='FIXED';sc.render.threads=2
sc.render.resolution_x=1200;sc.render.resolution_y=720;sc.render.resolution_percentage=100
sc.render.image_settings.file_format='PNG';sc.render.filepath=str(src/'ReferenceFacadeProof.png');bpy.ops.render.render(write_still=True)
print('REFERENCE_FACADE_PROOF_DONE')
