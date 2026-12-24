"""Read-only proof of current reception props using exact game material catalog and moved A1A wall badge."""
from pathlib import Path
import bpy
from mathutils import Vector
src=Path(__file__).resolve().parent
bpy.ops.wm.open_mainfile(filepath=str(src.parent/'A1ABranding.blend'))
sc=bpy.context.scene
materials={m.name:m for m in bpy.data.materials}
for o in bpy.data.objects:
    if o:o.hide_render=not o.name.startswith('Interior | cashier A1A round badge')
with bpy.data.libraries.load(str(src.parent/'A1AProps.blend'),link=False) as (a,b):
    b.objects=[n for n in a.objects if n.startswith(('Lobby_','Merch_','A1P_Merch','Detail_LobbyMerchPrint_','DOOR_A1A_STAFF'))]
props=[]
for o in b.objects:
    if not o or o.type!='MESH':continue
    sc.collection.objects.link(o);o.hide_render=False;props.append(o)
    for i,m in enumerate(o.data.materials):
        if not m:continue
        n=m.name.split('.')[0]
        if n in materials and m!=materials[n]:
            o.data.materials[i]=materials[n]
print('RECEPTION_PROOF_OBJECTS',[o.name for o in props])
bpy.context.view_layer.update()
dg=bpy.context.evaluated_depsgraph_get()
case=bpy.data.objects['Interior | cashier A1A round badge | case']
# Ray from behind badge case towards the actual slatwall, not from across the room.
# The slatwall base is X -12.125, projected rim/grooves -12.130.
wall=next((o for o in props if o.name.startswith('Lobby_StaffPartition')),None)
if wall:
    inv=wall.matrix_world.inverted()
    for y,z in [(-2.12,2.11),(-2.30,2.30),(-1.93,1.94)]:
        origin=inv@Vector((-12.131,y,z));direction=(inv.to_3x3()@Vector((1,0,0))).normalized()
        ok,p,n,i=wall.evaluated_get(dg).ray_cast(origin,direction,distance=.25)
        if ok:print('BADGE_BACK_WALL_CLEARANCE_M',round((wall.matrix_world@p).x+12.132,5),'at',y,z)
        else:print('BADGE_WALL_RAY_MISSED',y,z)
def area(n,p,aim,power,color,size):
    bpy.ops.object.light_add(type='AREA',location=p);o=bpy.context.object;o.name=n;o.data.energy=power;o.data.color=color;o.data.shape='DISK';o.data.size=size
    o.rotation_euler=(Vector(aim)-o.location).to_track_quat('-Z','Y').to_euler()
area('Lobby soft key',(-17.8,-3.15,3.05),(-12.2,-2.62,1.55),190,(1,.86,.72),2.6)
area('Lobby task wash',(-13.8,-2.15,2.94),(-12.2,-2.12,2.05),105,(1,.89,.76),1.2)
area('Window daylight fill',(-15.8,-5.58,2.42),(-13.8,-2.5,1.6),125,(.82,.9,1),2.1)
sc.world.node_tree.nodes['Background'].inputs[1].default_value=.22
bpy.ops.object.camera_add(location=(-20.4,-2.07,1.72));cam=bpy.context.object
cam.rotation_euler=(Vector((-13.35,-2.94,1.66))-cam.location).to_track_quat('-Z','Y').to_euler();cam.data.lens=27;sc.camera=cam
sc.render.engine='CYCLES';sc.cycles.samples=6;sc.cycles.use_denoising=True;sc.render.threads_mode='FIXED';sc.render.threads=2
sc.render.resolution_x=1100;sc.render.resolution_y=680;sc.render.resolution_percentage=100;sc.render.image_settings.file_format='PNG'
sc.render.filepath=str(src/'A1A_ReceptionMaterialsProof.png');bpy.ops.render.render(write_still=True)
print('A1A_RECEPTION_PROOF_DONE')
