"""Blender 5.3. Call build() on an empty scene. Dimensions below are mm.

The mould opens in +Z. The two side handles sit on the existing hand targets.
Coordinates are baked into the meshes so the hinge and grip details can be batched.
"""

from math import cos, sin, pi
import bpy
import bmesh


# Local frames: each face's U to the right, V up, W out of the case.
TOP, FRONT, BACK, RIGHT, LEFT = range(5)


def frame(side, u, v, w):
    return ((u, v, w), (u, -w, v), (-u, w, v), (w, u, v), (-w, -u, v))[side]


def emit(name, material, points, faces, uv=None):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata([tuple(a * .001 for a in p) for p in points], [], faces)
    if uv:
        layer = mesh.uv_layers.new(name='Atlas')
        for i, (x, y) in enumerate(uv):
            layer.data[i].uv = (x / 1024., 1 - y / 1024.)
    else:
        bm = bmesh.new()
        bm.from_mesh(mesh)
        bm.normal_update()
        for f in bm.faces:
            f.smooth = len(f.verts) == 4
        # Keep broad faces flat, with smooth specular rolloff on the die radii.
        for e in bm.edges:
            e.smooth = e.is_manifold and e.calc_face_angle() < .91 and all(f.smooth for f in e.link_faces)
        bm.to_mesh(mesh)
        bm.free()
    mesh.update()
    mesh.materials.append(bpy.data.materials.get(material) or bpy.data.materials.new(material))
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    return obj


def loft(name, mat, side, centre, rings):
    n = len(rings[0])
    x, y, z = centre
    vertices = [frame(side, x + a, y + b, z + d) for ring in rings for a, b, d in ring]
    faces = [tuple(reversed(range(n)))]
    for j in range(len(rings)-1):
        for i in range(n):
            a, b = n*j+i, n*j+(i+1) % n
            faces.append((a, b, b+n, a+n))
    faces.append(tuple(range(len(vertices)-n, len(vertices))))
    return emit(name, mat, vertices, faces)


def mould(name, mat, profile, segments=5, side=TOP, centre=(0, 0, 0)):
    # A profile is a stack of rounded rectangles (height, width, depth, corner radius).
    rings = []
    for z, w, d, r in profile:
        ring = []
        for k, (a, b) in enumerate(((1, 1), (-1, 1), (-1, -1), (1, -1))):
            for i in range(segments+1):
                t = (k + i / segments) * pi * .5
                ring.append((a*(w*.5-r)+r*cos(t), b*(d*.5-r)+r*sin(t), z))
        rings.append(ring)
    return loft(name, mat, side, centre, rings)


def pad(name, mat, side, centre, size, r, bevel, segments=2):
    w, d, h = size
    b = min(bevel, h*.46, r*.87)
    return mould(name, mat, [
        (-h*.5, w-2*b, d-2*b, r-b), (-h*.5+b, w, d, r),
        (h*.5-b, w, d, r), (h*.5, w-2*b, d-2*b, r-b)
    ], segments, side, centre)


def spindle(name, mat, side, centre, profile, n=14):
    return loft(name, mat, side, centre,
                [[(r*cos(t*2*pi/n), r*sin(t*2*pi/n), h) for t in range(n)]
                 for h, r in profile])


def pin(side, centre):
    spindle("Rivet head", "Alloy", side, centre, [(-.6, 3.2), (.7, 3.2), (1.3, 2.4)], 10)


def tag(side, centre, size, artwork):
    x, y, z = centre
    w, h = size
    corners = [frame(side, x+a*w*.5, y+b*h*.5, z)
               for a, b in ((-1,-1), (1,-1), (1,1), (-1,1))]
    emit("Inventory print", "Print", corners, [(0,1,2,3)], artwork)


def shell():
    mould("Tapered lower tub", "Shell", [
        (-134, 390, 251, 22), (-133, 405, 266, 24), (-129, 416, 277, 26),
        (-123, 420, 281, 27), (-115, 422, 283, 27), (41, 435, 296, 28),
        (51, 434, 295, 27)])
    mould("Base skid rail", "Dark", [
        (-138, 402, 266, 25), (-137, 411, 275, 26), (-133, 420, 284, 28),
        (-128, 424, 288, 29), (-118, 425, 289, 29), (-116, 422, 286, 28)])
    mould("Receiver bead", "Dark", [
        (43, 430, 292, 27), (47, 449, 311, 29), (51, 456, 318, 31),
        (55, 460, 320, 31), (65, 460, 320, 31), (67, 457, 317, 30)])
    pad("Perimeter seal", "Rubber", TOP, (0,0,70), (453,313,8), 29, 1.5, 6)
    mould("Upper gasket rail", "Dark", [
        (73, 456, 316, 29), (75, 460, 320, 31), (83, 460, 320, 31),
        (86, 455, 315, 30), (87, 448, 308, 29)])
    mould("Lid", "Shell", [
        (83, 451, 311, 30), (93, 450, 310, 30), (105, 443, 303, 30),
        (114, 434, 294, 28), (120, 420, 282, 26), (123, 403, 267, 23)])
    # Flat central landing for the cash envelope, with a moulded shadow line.
    pad("Lid recess", "Dark", TOP, (0,0,124), (263,266,5), 14, 2, 4)
    pad("Inset lid panel", "Shell", TOP, (0,0,129), (254,260,12), 12, 4, 4)
    for s in (-1, 1):
        for x in (143, 169, 195):
            w = 17 if x == 143 else 14
            d = 273 if x != 195 else 235
            mould("Stacking rib", "Dark", [(103,w+7,d+4,8),(121,w+4,d,8),
                (131,w,d-16,6),(134,w-4,d-24,4),(135,w-8,d-33,2)], 3, TOP, (s*x,0,0))
        for t in (-1, 1):
            # The deep diagonal corner bumper wraps two faces at the same time.
            p = (s*182,t*112,0)
            mould("Crush guard", "Dark", [
                (-137,60,55,17), (-129,75,68,23), (-107,76,71,22),
                (38,85,80,26), (50,85,80,25)], 4, TOP, p)
            pad("Grip foot", "Rubber", TOP, (s*182,t*112,-136), (53,42,8), 10, 3)
            for x in (48, 79, 159):
                mould("Cast web", "Shell", [
                    (-123,12,9,4), (-109,18,18,6), (38,21,28,8), (51,24,32,8)
                ], 2, TOP, (s*x,t*138,0))
    pad("ID plaque surround", "Rubber", TOP, (0,58,134.5), (153,77,2), 5, .8)
    tag(TOP, (0,58,135.7), (145,68), [(731,916),(900,921),(902,845),(733,839)])
    # Real printed barcode from the same sheet, located away from the lid hinge.
    pad("Scan plate", "Dark", BACK, (0,-39,145), (76,30,5), 4, 1.2)
    tag(BACK, (0,-39,147.7), (69,23), [(620,509),(789,509),(789,451),(620,451)])


def latch(x):
    pad("Latch pocket", "Rubber", FRONT, (x,46,153), (65,136,18), 9, 3)
    pad("Strike plate", "Steel", FRONT, (x,90,163), (51,40,5), 6, 2)
    pad("Latch saddle", "Dark", FRONT, (x,28,164), (55,81,12), 6, 3)
    for s in (-1,1):
        pin(FRONT, (x+s*18,102,165.5))
        pin(FRONT, (x+s*19,-3,170))
        pad("Latch ear", "Steel", FRONT, (x+s*23,60,168), (6,63,12), 2.5, 1)
    pad("Over-centre clasp", "Brass", FRONT, (x,52,171), (40,80,12), 6, 3)
    pad("Thumb release", "Orange", FRONT, (x,55,177), (29,44,5), 5, 1.8)
    for z in (44,50,56,62):
        pad("Thumb ridge", "Brass", FRONT, (x,z,179.6), (22,2.4,1.9), 1, .6, 1)
    spindle("Catch cross pin", "Alloy", RIGHT, (-172,85,x),
            [(-28,3.8),(-26,5),(26,5),(28,3.8)])
    pad("Lever lip", "Dark", FRONT, (x,17,177), (41,14,9), 4, 2)
    for s in (-1, 1):
        pad("Rear hinge leaf", "Dark", BACK, (x,69+s*23,151), (78,42,20), 8, 3)
        for t in (-1,1):
            pin(BACK, (x+t*27,69+s*33,161))
    spindle("Hinge axle", "Alloy", RIGHT, (158,70,x), [(-41,5),(41,5)])
    for k in (-1,0,1):
        spindle("Hinge knuckle", "Shell", RIGHT, (158,70,x+k*27),
                [(-12,10),(-11,11),(11,11),(12,10)])


def handle(side, sign):
    pad("Hand well", "Rubber", side, (0,-4,215), (162,83,9), 24, 3, 4)
    pad("Handle backing", "Dark", side, (0,-3,219), (148,69,4), 17, 1.8, 4)
    for s in (-1,1):
        pad("Handle pedestal", "Dark", side, (s*70,14,226), (33,42,35), 9, 5, 3)
        pin(side, (s*70,15,243.5))
        pad("Skid rib", "Shell", side, (s*86,-39,214), (23,158,17), 8, 4)
    spindle("Through grip", "Steel", FRONT, (239*sign,15,0), [(-59,8),(59,8)])
    spindle("Grasp", "Rubber", FRONT, (239*sign,15,0),
            [(-54,10),(-51,13),(-44,13),(-42,11),(-14,12),(14,12),(42,11),
             (44,13),(51,13),(54,10)], 16)
    for u in (-34,-26,-18,-10,10,18,26,34):
        spindle("Grip tread", "Rubber", FRONT, (239*sign,15,u),
                [(-1.5,11),(-1,12.4),(1,12.4),(1.5,11)], 12)


def build():
    shell()
    for s in (-1,1):
        latch(s*119)
        handle(RIGHT if s == 1 else LEFT, s)
    spindle("Equalisation port", "Rubber", FRONT, (0,0,145),
            [(-3,17),(5,18),(9,16),(10,12)], 20)
    spindle("Valve collar", "Brass", FRONT, (0,0,155), [(-1,11),(2,11),(3,9)])
    spindle("Valve cap", "Dark", FRONT, (0,0,157), [(0,8),(4,8),(5,7)])
    pad("Valve slot", "Rubber", FRONT, (0,0,162.2), (10,2,1), .9, .3)
    pad("Serial recess", "Dark", FRONT, (0,-64,145), (76,33,5), 4, 1.2)
    tag(FRONT, (0,-64,147.7), (68,24), [(732,916),(899,920),(900,866),(734,862)])
    bpy.context.view_layer.update()
