"""Blender -b SourceArt/Walter.blend --python SourceArt/Recipes/handset_grip.py

Make a right-hand shape for a 45 x 108 x 14 mm phone. Never saves the source.
The Editor importer maps the result onto the FBX, including vertices split at UV seams.
"""
from pathlib import Path
import math
import struct
import bpy
from mathutils import Matrix, Vector

out = Path(__file__).resolve().parents[2] / "Albuquerque/Assets/Editor/HandsetGrip.bytes"
mesh = bpy.data.objects["Tailoring"].data
group = bpy.data.objects["Tailoring"].vertex_groups["WW_HandR"].index
wrist = bpy.data.objects["WalterRig"].data.bones["WW_HandR"].head_local

# In handset space +x is right, +y is up, -z faces the reader.
# Keep these two transforms in sync with WalterMotion.Limb.HoldHandset.
frame = (Matrix.Rotation(math.radians(-21), 3, 'Z') @
         Matrix.Rotation(math.radians(25), 3, 'Y') @
         Matrix(((0,1,0),(0,0,1),(1,0,0))))
origin = Vector((65, -59, -11))
def unity(v):
    return Vector((-v.x, v.z, -v.y))

def to_phone(v):
    return origin + frame @ unity(v - wrist) * 1000

def from_phone(p):
    u = frame.transposed() @ (p - origin) / 1000
    return wrist + Vector((-u.x, -u.z, u.y))

# The Tailoring mesh has ten separate islands for this hand. Preserve its
# original rings and transport each finger cross-section along the new curl.
ids = [v.index for v in mesh.vertices if any(g.group == group and g.weight > .99 for g in v.groups)]
if len(ids) != 2062 or ids[-1] - ids[0] != 2061:
    raise ValueError("Hand topology changed. Review the grip against Walter.blend")
original = [mesh.vertices[i].co.copy() for i in ids]
rest = [to_phone(p) for p in original]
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

# Seat the heel and broad palm against the battery cover. Back off at
# the wrist to keep the seam at the shirt cuff in the original place.
for i, p in enumerate(rest[:700]):
    x,y,z = p
    distal = (wrist.z - original[i].z)*1000
    w = ease(3, 60, distal)
    z = z + (13 - .27*z)*w
    t = ease(45, 80, distal)
    x += (2-.08*(y+16))*t + 5*ease(83,111,distal)
    y += 2*t
    z = z*(1-.26*t)
    z += ease(44,23,x)*max(0., 8-z)
    posed[i] = Vector((x,y,z))

for digit, (start, high, reach) in enumerate([(700,9,0),(1016,-10,3),(1332,-28,1),(1648,-45,-4)]):
    path = [(10-5*digit,high,28-2*digit), (-2-4*digit,high,24-1.6*digit),
            (-14-2*digit,high,20-1.1*digit), (-24,high-1,17-.7*digit),
            (-31,high-2,10), (-33,high-3,1), (-32,high-4,-7),
            (-28+reach*.4,high-5,-13), (-24+reach,high-6,-15)]
    morph_finger(start, 12, path, .92)
    knuckle = start+108
    center = sum(rest[knuckle:knuckle+208], Vector()) / 208
    for i in range(knuckle, knuckle+208):
        posed[i] = Vector(path[1]) + (rest[i]-center)*.92

# Thumb opposes the curled fingers and rests on the upper keypad.
morph_finger(1964, 14, [(49,-27,11),(43,-14,1),(38,-7,-4),
                        (30.6,-5,-12),(22,-6,-18),(12,-9,-18),(7,-11,-18)], .92)

for i, point in zip(ids, posed):
    mesh.vertices[i].co = from_phone(point)
mesh.update()
def mesh_space(v):
    return -v.x, v.y, v.z
with out.open("wb") as stream:
    for i, old in zip(ids, original):
        v = mesh.vertices[i]
        stream.write(struct.pack("<9f", *mesh_space(old), *mesh_space(v.co), *mesh_space(v.normal)))
print(f"Handset grip: {len(ids)} vertices, {out.stat().st_size} bytes")

