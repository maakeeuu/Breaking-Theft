"""Render four original branch meshes to a coverage-preserving HDRP cutout atlas.

blender -b --factory-startup --python-exit-code 1 -P canopy.py -- output.png [resolution]
Run in a separate Blender process. Geometry is modelled in XY, camera looks down -Z.
"""
import json
from math import cos, sin, sqrt
from pathlib import Path
import sys

import bpy
from mathutils import Vector

args = sys.argv[sys.argv.index('--')+1:]
out = Path(args[0]).resolve()
resolution = int(args[1]) if len(args)>1 else 2048
scene = bpy.context.scene
for obj in list(scene.objects):
    bpy.data.objects.remove(obj, do_unlink=True)

def unit(a):
    return Vector((cos(a), sin(a), 0))


def branch(slot):
    verts, faces, colors = [], [], []
    def polygon(points, color):
        start = len(verts)
        faces.append(tuple(range(start, start+len(points))))
        verts.extend(points)
        colors.extend([(*color,1)]*len(points))

    def stem(a,b,r):
        side = Vector((a.y-b.y,b.x-a.x,0)).normalized()*r
        polygon([a-side,b-side*.52,b+side*.52,a+side],(.083,.064,.03))

    def blade(root,angle,length,width,seed):
        # The folded midrib separates two slightly different leaf faces.
        tip = root + unit(angle)*length
        tip.z += .011*sin(5.1*seed)
        rib = root.lerp(tip,.46)+Vector((0,0,.0027))
        normal = unit(angle+1.5708)*width
        # Bake local occlusion into the cluster, preserving deep interior values
        # even after the whole spray resolves to a few pixels.
        v = (.55+.22*sin(seed*4.9)+.12*sin(seed*.58)+.44*root.y+.68*root.z)
        base = (.064+.029*sin(seed),.112+.039*sin(seed),.031+.014*cos(seed))
        for sign in (-1,1):
            wing=normal*sign
            mid=(rib+wing).copy()
            mid.z-=.004
            gain=v*(1+.17*sign*cos(2.4*seed))
            pigment=tuple(max(.004,q*gain) for q in base)
            polygon([root,root.lerp(tip,.23)+wing*.76,mid,rib],pigment)
            polygon([rib,mid,root.lerp(tip,.74)+wing*.69,tip],pigment)

    needle=slot==3
    prev=Vector((0,0,0))
    phi=slot*2.7
    tiers=11 if needle else (8,9,7)[slot]
    for level in range(tiers):
        t=(level+1)/tiers
        p=Vector((.052*sin(t*4+phi)-.052*sin(phi),t*.85,.016*sin(t*5)))
        stem(prev,p,.011-.008*t)
        prev=p
        for sign in (-1,1):
            key=level*3.47+phi+sign
            extent=.429*sqrt(1-(1.64*t-.67)**2)*(.80+.23*sin(key)+.12*cos(key*.53))
            if level not in (0,tiers-1) and sin(key*3.47)>.87:
                extent*=.35
            angle=1.5708-sign*(1.32-.47*t+.18*cos(key))
            count=8 if needle else 6
            a=p
            for j in range(1,count+1):
                u=j/count
                b=p+unit(angle+.18*sign*sin(3*u+key))*extent*u
                b.z+=.076*sin(key+u)
                stem(a,b,.0045*(1.2-u))
                a=b
                side=1 if j%2 else -1
                if j==1 or (j!=count and sin(key+j*2.24)>.83):
                    continue
                az=angle+side*(1.19-.38*u+.33*sin(key+j))
                length=(.161+.069*sin(j*2.1+key))*(1.07-u*.35)
                c=b+unit(az)*length
                c.z+=.04*cos(j+key)
                stem(b,c,.0022)
                # Separate sprays at the base instead of overlapping each
                # blade with its neighbour. Keep more individual tips.
                leaf_count=11 if needle else 8
                for k in range(leaf_count):
                    s=(k+1)/leaf_count
                    root=b.lerp(c,s)
                    seed=key+j*9.3+k*3.1
                    size=(.067+.022*cos(seed))*(1-.26*s)*(.92+.145*cos(key+j))
                    d=az+(-1 if k%2 else 1)*(.97-.55*s+.27*sin(seed))
                    blade(root,d,size,size*(.105 if needle else (.265-.024*slot)),seed)
    # Reserve a transparent margin in every quadrant, even on smaller mips.
    lo = [min(v[i] for v in verts) for i in range(2)]
    hi = [max(v[i] for v in verts) for i in range(2)]
    points=[((v.x-lo[0])/(hi[0]-lo[0])*.942+.029+slot%2,
             (v.y-lo[1])/(hi[1]-lo[1])*.942+.029+slot//2,v.z) for v in verts]
    mesh=bpy.data.meshes.new('Bough '+str(slot))
    mesh.from_pydata(points,[],faces)
    assert not mesh.validate()
    attribute=mesh.color_attributes.new(name="albedo",type="FLOAT_COLOR",domain="POINT")
    attribute.data.foreach_set("color",[value for row in colors for value in row])
    item=bpy.data.objects.new(mesh.name,mesh)
    scene.collection.objects.link(item)
    mesh.materials.append(material)
    return len(faces)


material=bpy.data.materials.new('Foliage albedo')
material.use_nodes=True
nodes=material.node_tree.nodes
nodes.clear()
pigment=nodes.new('ShaderNodeVertexColor')
pigment.layer_name='albedo'
emission=nodes.new('ShaderNodeEmission')
output=nodes.new('ShaderNodeOutputMaterial')
material.node_tree.links.new(pigment.outputs[0],emission.inputs[0])
material.node_tree.links.new(emission.outputs[0],output.inputs[0])
sizes=[branch(i) for i in range(4)]
lens=bpy.data.cameras.new('Orthographic')
lens.type='ORTHO'
lens.ortho_scale=2
camera=bpy.data.objects.new('Atlas camera',lens)
camera.location=(1,1,4)
scene.collection.objects.link(camera)
scene.camera=camera
scene.render.engine='CYCLES'
scene.cycles.samples=6
scene.cycles.use_denoising=False
scene.render.film_transparent=True
scene.render.resolution_x=scene.render.resolution_y=resolution
scene.render.resolution_percentage=100
scene.render.image_settings.file_format='PNG'
scene.render.image_settings.color_mode='RGBA'
scene.view_settings.view_transform='Standard'
scene.render.filepath=str(out)
if len(args)>2:
    bpy.ops.wm.save_as_mainfile(filepath=str(Path(args[2]).resolve()))
bpy.ops.render.render(write_still=True)
print(json.dumps(dict(output=str(out),faces=sizes,size=resolution)))
