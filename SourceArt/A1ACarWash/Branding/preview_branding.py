"""Read-only render proof of actual A1A signage and catalog materials on the authored shell."""
from pathlib import Path
import sys
import bpy
from mathutils import Vector
src=Path(__file__).resolve().parent
bpy.ops.wm.open_mainfile(filepath=str(src.parent/'A1ABranding.blend'))
sc=bpy.context.scene
brand=bpy.data.collections['01 | A1A original signage game export']
original_materials={m.name:m for m in bpy.data.materials}
def load_meshes(path,accept):
    with bpy.data.libraries.load(str(path),link=False) as (a,b):
        b.objects=[n for n in a.objects if accept(n)]
    found=[]
    for o in b.objects:
        if not o or o.type!='MESH':continue
        sc.collection.objects.link(o);o.hide_render=False;found.append(o)
        for j,m in enumerate(o.data.materials):
            if not m:continue
            base=m.name.split('.')[0]
            if base in original_materials:o.data.materials[j]=original_materials[base]
    return found
shell=load_meshes(src.parent/'A1AArchitecture.blend',lambda n:n.startswith(('A','Detail_')))
assert any(o.name.startswith('A10_Steep_Shingle') for o in shell)
# Use local proxy-free architectural meshes; if completed props source exists, include actual environment and interior.
prop_paths=[p for p in src.parent.glob('*.blend') if 'prop' in p.name.lower()]
props=[]
if prop_paths:
    props=load_meshes(prop_paths[0],lambda n:not n.startswith(('COL_','LIGHT_','Preview','STUDIO')))
print('PROOF_ACTUAL_ASSEMBLY',len(shell),len(props))
# Temporary ground only if props were not yet available (shell and branding always actual).
if not props:
    bpy.ops.mesh.primitive_cube_add(size=1,location=(0,0,-.09));o=bpy.context.object;o.name='Review ground only';o.dimensions=(80,42,.08);o.data.materials.append(original_materials['A1P_Asphalt'])
# Lighting/camera are independent proof only.
sc.world.node_tree.nodes['Background'].inputs[0].default_value=(.51,.64,.79,1);sc.world.node_tree.nodes['Background'].inputs[1].default_value=.48
bpy.ops.object.light_add(type='SUN',location=(-24,-18,30));sun=bpy.context.object;sun.rotation_euler=Vector((.45,.52,-1)).to_track_quat('-Z','Y').to_euler();sun.data.energy=2.3;sun.data.angle=.11
def cam(pos,aim,lens):
    bpy.ops.object.camera_add(location=pos);o=bpy.context.object;o.rotation_euler=(Vector(aim)-o.location).to_track_quat('-Z','Y').to_euler();o.data.lens=lens;return o
sc.render.engine='CYCLES';sc.cycles.samples=6;sc.cycles.use_denoising=True;sc.render.threads_mode='FIXED';sc.render.threads=2
sc.render.resolution_x=1200;sc.render.resolution_y=720;sc.render.resolution_percentage=100;sc.render.image_settings.file_format='PNG'
views=[('A1A_RoofMaterialProof',(-24,-21,6.8),(-9,-5.7,7.0),43),('A1A_PylonProof',(23,-23.8,4.2),(36.8,-16.1,4.25),37),('A1A_ReferenceBrandingProof',(-43,-45,2.1),(5,-1.7,4.3),31)]
if '--final' in sys.argv:views=views[1:]
if '--welcome' in sys.argv:
    views=[('A1A_WelcomeProof',(26,-22,3.8),(28,-14.1,3.3),38)]
    sc.render.resolution_x=960;sc.render.resolution_y=480;sc.cycles.samples=4
for n,pos,aim,lens in views:
    sc.camera=cam(pos,aim,lens);sc.render.filepath=str(src/(n+'.png'));bpy.ops.render.render(write_still=True);print(n,'DONE',flush=True)



