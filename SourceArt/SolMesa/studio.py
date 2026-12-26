"""Run with station.py -- --preview, or load Station.blend in Blender and run studio.py."""
import bpy,sys
from pathlib import Path
from mathutils import Vector
from math import radians
sc=bpy.context.scene
SRC=Path(bpy.data.filepath).parent
sc.render.engine='CYCLES'
sc.render.resolution_x=1440; sc.render.resolution_y=853;sc.render.resolution_percentage=100
sc.cycles.samples=6;sc.cycles.max_bounces=4;sc.cycles.use_denoising=True
sc.render.image_settings.file_format='PNG'
sc.view_settings.view_transform='AgX';sc.view_settings.look='AgX - Medium High Contrast'
sc.view_settings.exposure=-.25
def light(name,typ,loc,target,power):
    data=bpy.data.lights.new(name,typ);obj=bpy.data.objects.new(name,data);sc.collection.objects.link(obj)
    obj.location=loc;obj.rotation_euler=(Vector(target)-Vector(loc)).to_track_quat('-Z','Y').to_euler()
    data.energy=power
    return data
world=bpy.data.worlds.new('Studio');sc.world=world;world.use_nodes=True
world.node_tree.nodes.get('Background').inputs[0].default_value=(.51,.713,.932,1)
world.node_tree.nodes.get('Background').inputs[1].default_value=1.09
sun=light('Sun','SUN',(-18,-28,28),(0,0,0),4.6);sun.angle=.11;sun.color=(1,.837,.66)
back=light('Fill','AREA',(22,-17,12),(0,0,1.3),2400);back.size=20
bpy.ops.mesh.primitive_plane_add(size=350,location=(0,0,-.153))
floor=bpy.context.object
mat=bpy.data.materials.new('Caliche');mat.diffuse_color=(.42,.34,.24,1);floor.data.materials.append(mat)
bpy.ops.object.camera_add();cam=bpy.context.object;sc.camera=cam
for name,loc,at,lens in [('Road',(-25,-43,10.6),(-2,-2.1,2.1),43),('Pump',(-.5,-11.32,1.62),(-4,-6.8,1.29),46),('Market',(2.2,-4.95,1.8),(.2,7.2,2.24),20)]:
    if "--market" in sys.argv and name!="Market": continue
    cam.location=loc;cam.data.lens=lens;cam.rotation_euler=(Vector(at)-Vector(loc)).to_track_quat('-Z','Y').to_euler()
    sc.render.filepath=str(SRC/(name+'.png'));bpy.ops.render.render(write_still=True)