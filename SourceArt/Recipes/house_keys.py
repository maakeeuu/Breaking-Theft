"""Blender 5.3 --background --factory-startup --python SourceArt/Recipes/house_keys.py"""
from collections import defaultdict
from math import cos, sin, tau, radians
from pathlib import Path
import gzip
import struct

import bpy
import numpy as np
from mathutils import Vector
from mathutils.geometry import tessellate_polygon

root = Path(__file__).resolve().parents[2]
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.unit_settings.system = 'METRIC'
scene.unit_settings.length_unit = 'MILLIMETERS'

# Draw in mm. Blender +Y becomes forward in the game and +Z becomes up.
def finish(name, hex_colour, metallic, smoothness):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    rgb = [int(hex_colour[i:i+2],16)/255 for i in (0,2,4)]
    colour = tuple(((v+.055)/1.055)**2.4 for v in rgb)+(1,)
    mat.diffuse_color = colour
    surface = mat.node_tree.nodes.get('Principled BSDF')
    surface.inputs['Base Color'].default_value = colour
    surface.inputs['Metallic'].default_value = metallic
    surface.inputs['Roughness'].default_value = 1-smoothness
    return mat


silver = finish('KeyNickel', 'D1D6DE', .94, .68)
brass = finish('KeyBrass', 'DDA558', .88, .61)
teal = finish('KeyTag', '119C98', .08, .38)
ivory = finish('KeyEnamel', 'F4F1D9', .02, .44)


def part(name, mat, verts, faces, smooth=False):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata([tuple(a*.001 for a in v) for v in verts], [], faces)
    mesh.update()
    assert not mesh.validate(), name
    for polygon in mesh.polygons:
        polygon.use_smooth = smooth
    mesh.materials.append(mat)
    scene.collection.objects.link(bpy.data.objects.new(name, mesh))


# The wire changes elevation through the three eyelets, then rests on the table.
def wire():
    path = []
    heights = [4,7.05,7.05,7.05,4,.95,.95,.95,4,7.05,7.05,5,2]+[.95]*11
    for i,height in enumerate(heights):
        t = i*tau/len(heights)
        path.append(Vector((15*cos(t), 15*sin(t), height)))
    verts, faces = [], []
    for i, centre in enumerate(path):
        tangent = (path[(i+1)%len(path)]-path[i-1]).normalized()
        radial = Vector((centre.x,centre.y,0)).normalized()
        up = radial.cross(tangent).normalized()
        for j in range(5):
            phi = j*tau/5
            verts.append(centre + .98*(radial*cos(phi) + up*sin(phi)))
            a, b = 5*i+j, 5*i+(j+1)%5
            faces.append((a,(a+5)%(5*len(path)),(b+5)%(5*len(path)),b))
    part('Wire loop',silver,verts,faces,True)


def mount(angle, direction, length, half):
    t, a = radians(angle), radians(direction)
    def place(x,y,z):
        return (15*cos(t)+cos(a)*y+sin(a)*x,
                15*sin(t)+sin(a)*y-cos(a)*x,
                4-(4-half)*y/length+z)
    return place


def ccw(poly):
    area = sum(x*y1-y*x1 for (x,y),(x1,y1) in zip(poly,poly[1:]+poly[:1]))
    return poly if area>0 else poly[::-1]


# Punched silhouettes with a single bevel on the bow and fob. Keep the notch
# profiles coarser than the heads so the two keys still read at a distance.
def plate(name, material, place, outline, half, bevel=0, hole=False):
    outside = ccw(outline)
    rings = [outside]
    if hole:
        rings.append([(2.85*cos(i*tau/8),-2.85*sin(i*tau/8)) for i in range(8)])
    layers = [(-half, .9),(-half+bevel,1),(half-bevel,1),(half,.9)] if bevel else [(-half,1),(half,1)]
    verts, faces = [], []
    count = sum(map(len,rings))
    centre = sum(y for x,y in outside)/len(outside)
    for k,(z,factor) in enumerate(layers):
        loops=[]
        for j,ring in enumerate(rings):
            points=[(x*factor,centre+(y-centre)*factor) if j==0 else (x,y) for x,y in ring]
            loops.append([Vector((x,y,0.)) for x,y in points])
            offset = len(verts)
            for i,(x,y) in enumerate(points):
                verts.append(place(x,y,z))
                if k:
                    p, q = offset+i, offset+(i+1)%len(ring)
                    faces.append((p-count,q-count,q,p))
        if k in (0,len(layers)-1):
            triangles=tessellate_polygon(loops)
            assert len(triangles)==count+(0 if hole else -2), name
            for tri in triangles:
                faces.append(tuple(k*count+i for i in (tri if k else tri[::-1])))
    part(name,material,verts,faces)


def stamping(name, mat, place, shape, height):
    outline = ccw(shape)
    face = list(range(len(outline)))
    verts = [place(x,y,height*sign) for sign in (1,-1) for x,y in outline]
    part(name, mat, verts, [face, [i+len(face) for i in face[::-1]]])


wire()
gold = mount(120,110,65,1.05)
steel = mount(60,55,66,1.05)
tag = mount(0,-12,32,1.55)
plate('Brass bow',brass,gold,[
    (-5,-4),(0,-5.3),(5,-4),(9,-.6),(11,4),(11,9),(9,13),(6.1,17),
    (-6.1,17),(-9,13),(-11,9),(-11,4),(-9,-.6)],1.42,.48,True)
plate('Nickel bow',silver,steel,[
    (-7,-3.3),(0,-5),(7,-3.3),(11,1),(11,11),(6,17),
    (-6,17),(-11,11),(-11,1)],1.42,.48,True)
plate('Brass blade',brass,gold,[
    (-6.7,16.3),(6.7,16.3),(6.7,19.5),(4,19.5),(4,29),(1.2,32),
    (4,35),(4,41),(1.4,44),(4,47),(4,51),(.5,54.5),(3,57),
    (3,61),(0,65),(-4,62),(-4,19.5),(-6.7,19.5)],1.05)
plate('Nickel blade',silver,steel,[
    (-6.5,16.3),(6.5,16.3),(6.5,19.5),(4.2,19.5),(4.2,26),(1,29),
    (4.2,32),(4.2,37),(1.6,40),(4.2,43),(4.2,49),(.7,53),
    (3.3,56),(3.3,62),(-.4,66),(-4.2,63),(-4.2,19.5),(-6.5,19.5)],1.05)
# Two slanted facets on each polished keyway reflect light as the keys turn.
for mat,place in ((silver,steel),(brass,gold)):
    for side in (-1,1):
        rail = [place(x,y,side*z) for y in (19.8,61.3) for x,z in
                ((-3.4,1.05),(-2.2,1.38),(-1.6,1.05))]
        faces=[(0,1,4,3),(1,2,5,4)]
        part('Rolled spine',mat,rail,faces if side==1 else [f[::-1] for f in faces])
stamping('Embossed diamond',silver,gold,[(0,5),(4,8.5),(0,12),(-4,8.5)],1.49)
stamping('Maker shield',teal,steel,[(-7,4.7),(7,4.7),(5.5,10.7),(3,13),(-3,13),(-5.5,10.7)],1.48)
for x in (-3,0,3):
    stamping('Flutes',silver,steel,[(x-.53,6.1),(x+.53,6.1),(x+.53,10.2),(x-.53,10.2)],1.55)
plate('Enamel fob',teal,tag,[
    (-3.8,-4.8),(3.8,-4.8),(11,8),(11,23),(6.7,31),
    (4.8,32),(-4.8,32),(-6.7,31),(-11,23),(-11,8)],1.55,.61,True)
def badge(name, path):
    stamping(name,ivory,tag,[(y,x+15) for x,y in path],1.61)
badge('Porch',[(-5,-5),(-5,.2),(0,3.55),(5,.2),(5,-5),
               (1.45,-5),(1.45,-1),(-1.45,-1),(-1.45,-5)])
badge('Roof',[(-7,1), (0,6),(4,3.2),(4,5.4),(5.3,5.4),(5.3,2.2),(7,1),
              (6.2,-.12),(0,4.2),(-6.2,-.12)])


# Project each triangle along its strongest normal axis. This keeps all four
# meshes tangent-safe, including the thin perimeter of each milled edge.
def export():
    groups = defaultdict(list)
    for obj in scene.objects:
        mesh = obj.data
        mesh.calc_loop_triangles()
        key = mesh.materials[0].name
        for tri in mesh.loop_triangles:
            axis = max(range(3),key=lambda a:abs(tri.normal[a]))
            for corner in reversed(tri.loops):
                p = mesh.vertices[mesh.loops[corner].vertex_index].co
                n = mesh.corner_normals[corner].vector
                groups[key].append((p.x,p.z,p.y,n.x,n.z,n.y,
                                    p[(axis+1)%3]*10+.5,p[(axis+2)%3]*10+.5))
    allverts = np.concatenate(list(groups.values()))[:,:3]
    print('Bounds (m)',allverts.min(0),allverts.max(0))
    total = sum(len(rows)//3 for rows in groups.values())
    assert total <= 900
    print('Triangles',total)
    target = root/'Albuquerque/Assets/Art/HouseKeys.abq'
    with target.open('wb') as stream, gzip.GzipFile(fileobj=stream,mode='wb',mtime=0) as f:
        f.write(struct.pack('<i',len(groups)))
        for key in sorted(groups):
            verts,index = np.unique(np.asarray(groups[key],dtype='<f4').round(7),axis=0,return_inverse=True)
            print(key,len(verts),index.size//3)
            f.write(struct.pack('<i',len(key)))
            f.write(key.encode())
            f.write(struct.pack('<ii',len(verts),index.size))
            f.write(verts.tobytes())
            f.write(index.astype('<i4').tobytes())


floor = min(v.co.z for obj in scene.objects for v in obj.data.vertices)
for obj in scene.objects:
    for vert in obj.data.vertices:
        vert.co.z -= floor
    obj.data.update()
export()
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type == 'VIEW_3D':
            view = area.spaces.active
            view.region_3d.view_distance = .17
            view.region_3d.view_location = (0,.026,0)
            view.clip_start = .0001
            view.shading.color_type = 'MATERIAL'
bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_as_mainfile(filepath=str(root/'SourceArt/HouseKeys.blend'),compress=True)
