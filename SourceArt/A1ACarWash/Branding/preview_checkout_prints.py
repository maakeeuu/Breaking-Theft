"""Read-only proof of current counter display and greeting cards on the prop artist's actual meshes."""
from pathlib import Path
import bpy,json,sys
from mathutils import Vector
src=Path(__file__).resolve().parent
repo=src.parents[2]
art=repo/'Albuquerque/Assets/Art/A1ACarWash'
bpy.ops.wm.open_mainfile(filepath=str(src.parent/'A1ABranding.blend'))
sc=bpy.context.scene
# Load two new print materials into this proof scene only; do not save or modify any FBX/.blend.
code=(src/'author_signs.py').read_text(encoding='utf-8-sig')
a=code.index('def linear(');b=code.index('materials={',a);exec(code[a:b])
records={r['name']:r for r in json.loads((art/'A1AMaterialCatalog.json').read_text(encoding='utf-8-sig'))['materials']}
for name in ['A1P_EnergyDisplayPrint','A1P_GreetingPrint']:
    if name not in bpy.data.materials:make(records[name])
materials={m.name:m for m in bpy.data.materials}
for o in bpy.data.objects:
    if o:o.hide_render=not o.name.startswith('Interior | cashier A1A round badge')
with bpy.data.libraries.load(str(src.parent/'A1AProps.blend'),link=False) as (a,b):
    b.objects=[n for n in a.objects if n.startswith(('Lobby_','Detail_LobbyMerchPrint_','Detail_LobbyPackagedRings','Detail_EnergyPrint_','Detail_GreetingPrint_','DOOR_A1A_STAFF'))]
props=[]
for o in b.objects:
    if not o or o.type!='MESH':continue
    sc.collection.objects.link(o);o.hide_render=False;props.append(o)
    for i,m in enumerate(o.data.materials):
        if not m:continue
        n=m.name.split('.')[0]
        if n in materials and m!=materials[n]:o.data.materials[i]=materials[n]
# Validate actual authored per-cell UVs against the atlas. Body side slots may use ordinary materials.
for pref,mat,cols,rows in [('Detail_EnergyPrint_','A1P_EnergyDisplayPrint',2,2),('Detail_GreetingPrint_','A1P_GreetingPrint',4,2)]:
    group=[o for o in props if o.name.startswith(pref)]
    assert group
    for o in group:
        cell=int(o.name.rsplit('_',1)[1]);col,row=cell%cols,cell//cols
        for pol in o.data.polygons:
            if o.data.materials[pol.material_index].name!=mat:continue
            for li in pol.loop_indices:
                u,v=o.data.uv_layers.active.data[li].uv
                assert (col-.001)/cols<=u<=(col+1.001)/cols and 1-(row+1.001)/rows<=v<=1-(row-.001)/rows,(o.name,u,v)
    print('ATLAS_UV_OK',mat,len(group))
def area(n,p,aim,power,color,size):
    bpy.ops.object.light_add(type='AREA',location=p);o=bpy.context.object;o.name=n;o.data.energy=power;o.data.color=color;o.data.shape='DISK';o.data.size=size
    o.rotation_euler=(Vector(aim)-o.location).to_track_quat('-Z','Y').to_euler()
area('Checkout local soft daylight',(-19.1,-2.14,3.08),(-19.0,-3.69,1.48),120,(1,.92,.79),2.5)
area('Window fill',(-16.8,-5.58,2.4),(-18.9,-3.9,1.3),120,(.83,.91,1),2.25)
sc.world.node_tree.nodes['Background'].inputs[1].default_value=.28
bpy.ops.object.camera_add(location=(-20.9,-1.62,1.94));cam=bpy.context.object
cam.rotation_euler=(Vector((-18.0,-4.24,1.54))-cam.location).to_track_quat('-Z','Y').to_euler();cam.data.lens=34;sc.camera=cam
sc.render.engine='CYCLES';sc.cycles.samples=4;sc.cycles.use_denoising=True;sc.render.threads_mode='FIXED';sc.render.threads=1
sc.render.resolution_x=1000;sc.render.resolution_y=600;sc.render.resolution_percentage=100;sc.render.image_settings.file_format='PNG'
sc.render.filepath=str(src/'A1A_CheckoutPrintProof.png');bpy.ops.render.render(write_still=True)
print('A1A_CHECKOUT_PROOF_DONE')
