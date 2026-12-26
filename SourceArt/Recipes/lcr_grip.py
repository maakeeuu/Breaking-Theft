"""Blender -b SourceArt/Walter.blend --python SourceArt/Recipes/lcr_grip.py
Author the carry pose in the local frame of the prop. Does not save Walter.blend.
"""
from pathlib import Path
import gzip
import struct
import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

assets = Path(__file__).resolve().parents[2] / "Albuquerque/Assets"
out = assets / 'Editor/LcrGrip.bytes'
mesh = bpy.data.objects["Tailoring"].data
group = bpy.data.objects["Tailoring"].vertex_groups["WW_HandR"].index
wrist = bpy.data.objects["WalterRig"].data.bones["WW_HandR"].head_local

# Same wrist offset and -90 X rotation as WalterMotion.Limb. Units here are mm.
frame = Matrix(((1,0,0),(0,0,1),(0,-1,0)))
origin = Vector((7, 5, -75))
def unity(v):
    return Vector((-v.x, v.z, -v.y))

def to_prop(v):
    return origin + frame @ unity(v - wrist) * 1000

def from_prop(p):
    u = frame.transposed() @ (p - origin) / 1000
    return wrist + Vector((-u.x, -u.z, u.y))

# The Tailoring mesh has ten separate islands for this hand. Preserve its
# original rings and transport each finger cross-section along the new curl.
ids = [v.index for v in mesh.vertices if any(g.group == group and g.weight > .99 for g in v.groups)]
if len(ids) != 2062 or ids[-1] - ids[0] != 2061:
    raise ValueError("Hand topology changed. Review the grip against Walter.blend")
original = [mesh.vertices[i].co.copy() for i in ids]
rest = [to_prop(p) for p in original]
posed = rest.copy()

def morph_finger(start, sides, path, thickness):
    rings = [rest[start+i*sides:start+(i+1)*sides] for i in range(len(path))]
    old = [sum(ring, Vector()) / sides for ring in rings]
    new = list(map(Vector, path))
    def tangent(curve, i):
        return (curve[min(i+1, len(curve)-1)] - curve[max(i-1, 0)]).normalized()
    rotation = tangent(old, 0).rotation_difference(tangent(new, 0))
    for j, ring in enumerate(rings):
        if j:
            # Parallel transport prevents a twist when a finger turns around the edge.
            rotation = (tangent(new,j-1).rotation_difference(tangent(new,j)) @
                        rotation @ tangent(old,j).rotation_difference(tangent(old,j-1)))
        for k, point in enumerate(ring):
            posed[start + j*sides + k] = new[j] + rotation @ (point-old[j]) * thickness

def ease(a, b, x):
    t = min(1., max(0., (x-a)/(b-a)))
    return t*t*(3-2*t)


# Curve the palm from the back to the outside of the grip. Keep the cuff
# vertices at their bind locations and narrow the distal end at the knuckles.
for i, p in enumerate(rest[:700]):
    x, y, z = p
    distal = z - origin.z
    w = ease(8, 92, distal)
    x = x + w*(21 - .57*(x - origin.x))
    z -= w*(10 + .20*(p.x - origin.x)) + 11*ease(85,112,distal)
    y -= w*(11 + .16*y)
    # The palm approaches the backstrap diagonally. Sculpt a continuous
    # pressure surface there, leaving the opposite side free for the thumb.
    push = (17 - x) * ease(-46,-14,z - .28*y)
    posed[i] = Vector((x + max(0,push), y, z))

# The index rests by the frame. The other three fingers wrap successively
# lower, with the little finger supporting the rounded heel.
paths = [
 [(27,22,-9),(27,25,5),(26,27,18),(24,29,30),(22,31,42),
  (21,31,53),(20,32,63),(18,32,72),(16,31,79)],
 [(29,5,-6),(28,4,8),(26,0,20),(20,-6,29),(8,-9,34),
  (-5,-9,34),(-16,-9,30),(-22,-8,20),(-22,-7,11)],
 [(27,-14,-10),(26,-16,2),(24,-19,14),(18,-23,24),(9,-26,29),
  (-3,-27,29),(-14,-27,25),(-20,-26,16),(-21,-25,8)],
 [(24,-31,-16),(23,-33,-6),(21,-36,4),(17,-39,13),(10,-42,19),
  (0,-43,20),(-9,-43,16),(-15,-42,10),(-16,-40,4)]]
for digit, path in enumerate(paths):
    start = 700 + digit * 316
    morph_finger(start,12,path,.91)
    for k in range(12):
        v = posed[start+k]
        posed[start+k] = Vector(path[0]) + (v - Vector(path[0]))*.65
    knuckle = start+108
    center = sum(rest[knuckle:knuckle+208],Vector()) / 208
    for i in range(knuckle,knuckle+208):
        posed[i] = Vector(path[1]) + (rest[i]-center)*.63

morph_finger(1964,14,[(4,19,-47),(-10,22,-34),(-18,24,-21),(-23,25,-7),
                      (-25,22,8),(-25,18,20),(-23,17,29)],.86)

# Ensure the actor and prop do not intersect at full weight. The FBX
# postprocessor later maps this same deformation to every split UV vertex.
def prop_surfaces():
    with gzip.open(assets/'Art/LCR.abq','rb') as f:
        def count(): return struct.unpack('<i',f.read(4))[0]
        for j in range(count()):
            name=f.read(count()).decode()
            nv,ni=count(),count()
            vertices=np.frombuffer(f.read(nv*32),'<f4').reshape(nv,8)
            faces=np.frombuffer(f.read(ni*4),'<i4').reshape(-1,3)
            yield name,vertices[:,:3]*1e3,faces

mesh.calc_loop_triangles()
faces=[[i-ids[0] for i in t.vertices] for t in mesh.loop_triangles if ids[0]<=min(t.vertices) and max(t.vertices)<=ids[-1]]
palm=BVHTree.FromPolygons(posed,faces,all_triangles=True)
for name,verts,triangles in prop_surfaces():
    hits=palm.overlap(BVHTree.FromPolygons(verts,triangles,all_triangles=True))
    print(name,len(hits),'intersections')
    if hits:
        raise ValueError(f"{name} intersects the right-hand pose at {len(hits)} triangles")

for i, point in zip(ids, posed):
    mesh.vertices[i].co = from_prop(point)
mesh.update()
def mesh_space(v):
    return -v.x, v.y, v.z
with out.open("wb") as stream:
    for i, old in zip(ids, original):
        v = mesh.vertices[i]
        stream.write(struct.pack("<9f", *mesh_space(old), *mesh_space(v.co), *mesh_space(v.normal)))
print(f"LCR grip: {len(ids)} vertices, {out.stat().st_size} bytes")
