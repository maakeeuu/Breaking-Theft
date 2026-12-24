"""Read-only proof of actual Jesse architecture, interior and original landscape/material library."""
from pathlib import Path
import bpy
from mathutils import Vector
src=Path(__file__).resolve().parent
bpy.ops.wm.open_mainfile(filepath=str(src.parent/'Landscape.blend'))
sc=bpy.context.scene
materials={m.name:m for m in bpy.data.materials}
def load(path):
    with bpy.data.libraries.load(str(path),link=False) as (a,b):
        b.objects=[n for n in a.objects if not n.startswith(('COL_','MCOL_','STUDIO_','Preview_','LIGHT_','HINGE_','SWING_')) and 'Proof' not in n and 'Camera' not in n]
    result=[]
    for o in b.objects:
        if not o or o.type!='MESH':continue
        sc.collection.objects.link(o);o.hide_render=False;result.append(o)
        for j,m in enumerate(o.data.materials):
            if not m:continue
            n=m.name.split('.')[0]
            if n in materials and m!=materials[n]:o.data.materials[j]=materials[n]
    return result
arch=load(src.parent/'Architecture.blend')
inside=load(src.parent/'Interior.blend')
print('JESSE_ACTUAL_ASSEMBLY',len(arch),len(inside))
# Render-only context ground under the lot, like the existing game terrain.
bpy.ops.mesh.primitive_cube_add(size=1,location=(1,-5,-.10));o=bpy.context.object;o.name='Proof road/ground below lot';o.dimensions=(80,74,.06);o.data.materials.append(materials['JHL_Driveway'])
sc.world.node_tree.nodes['Background'].inputs[0].default_value=(.51,.64,.78,1);sc.world.node_tree.nodes['Background'].inputs[1].default_value=.55
bpy.ops.object.light_add(type='SUN',location=(-24,-18,30));sun=bpy.context.object;sun.rotation_euler=Vector((.35,.49,-1)).to_track_quat('-Z','Y').to_euler();sun.data.energy=2.0;sun.data.angle=.13
def cam(pos,aim,lens):
    bpy.ops.object.camera_add(location=pos);o=bpy.context.object;o.rotation_euler=(Vector(aim)-o.location).to_track_quat('-Z','Y').to_euler();o.data.lens=lens;return o
sc.render.engine='CYCLES';sc.cycles.samples=6;sc.cycles.use_denoising=True;sc.render.threads_mode='FIXED';sc.render.threads=2
sc.render.resolution_x=1200;sc.render.resolution_y=720;sc.render.resolution_percentage=100;sc.render.image_settings.file_format='PNG'
views=[('JesseLandscapeFrontProof',(-12.2,-26.6,2.00),(3.8,-1.3,3.60),29),('JesseLandscapePorchProof',(-7.3,-11.5,1.67),(-1.9,-2.1,2.3),27),('JesseLandscapeYardProof',(15,-11.0,1.9),(8.2,-2.1,2.1),27)]
for n,pos,aim,lens in views:
    sc.camera=cam(pos,aim,lens);sc.render.filepath=str(src/(n+'.png'));bpy.ops.render.render(write_still=True);print(n,'DONE',flush=True)
