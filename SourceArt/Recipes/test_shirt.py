"""Check Walter.blend at rest and through both actions. Run with Blender in background."""
import bpy
import bmesh
from mathutils.bvhtree import BVHTree

scene = bpy.context.scene
rig = scene.objects['WalterRig']
shirt = scene.objects['Shirt body']
trim = scene.objects['Shirt finishing']
skin = scene.objects['Cranium']

def require(ok, message):
    if not ok:
        raise RuntimeError(message)

def check_pattern():
    mesh = bmesh.new()
    mesh.from_mesh(shirt.data)
    remaining = set(mesh.verts)
    islands = 0
    while remaining:
        queue = [remaining.pop()]
        islands += 1
        for vertex in queue:
            for edge in vertex.link_edges:
                other = edge.other_vert(vertex)
                if other in remaining:
                    remaining.remove(other)
                    queue.append(other)
    require(islands == 1, 'Detached shirt panel or sleeve')
    require(all(e.is_boundary or e.is_contiguous for e in mesh.edges), 'Open or reversed interior edge')
    boundary = {e for e in mesh.edges if e.is_boundary}
    loops = 0
    while boundary:
        queue = [boundary.pop()]
        loops += 1
        for edge in queue:
            for vertex in edge.verts:
                incident = [e for e in vertex.link_edges if e.is_boundary]
                require(len(incident) == 2, 'Branched fabric boundary')
                for e in incident:
                    if e in boundary:
                        boundary.remove(e)
                        queue.append(e)
    require(loops == 4, 'Expected one neck, two wrists and one waist')
    # The front of the shirt points along Blender -Y.
    middle = min(mesh.faces, key=lambda f:(f.calc_center_median().x**2+(f.calc_center_median().z-1.42)**2+(f.calc_center_median().y+.13)**2))
    print('Front normal',middle.normal[:])
    require(middle.normal.y < 0, 'Shirt turned inside out')
    mesh.free()
    for obj in [shirt, trim]:
        for v in obj.data.vertices:
            require(0 < len(v.groups) <= 4 and abs(sum(g.weight for g in v.groups)-1) < .0001, 'Invalid skinning on ' + obj.name)
    print('Pattern OK. Single continuous shell with four openings and valid weights.')

def collisions(label):
    dg = bpy.context.evaluated_depsgraph_get()
    cloth, details, head = [BVHTree.FromObject(o,dg) for o in (shirt,trim,skin)]
    counts = len(cloth.overlap(cloth)),len(cloth.overlap(head)),len(details.overlap(head))
    print(label, 'shirt self / neck / trim-neck',counts,flush=True)
    if counts[0]:
        print('Samples at rest',[(tuple(round(e,3) for e in shirt.data.polygons[i].center),tuple(round(e,3) for e in shirt.data.polygons[j].center)) for i,j in cloth.overlap(cloth)[:3]])
    return sum(counts)

check_pattern()
require(len(rig.data.bones) == 17, 'Unexpected bone count')
original_action = rig.animation_data.action if rig.animation_data else None
original_frame = scene.frame_current
rig.animation_data_create()
try:
    count = collisions('Rest')
    for name, frames in [('Breathing',[1,61,121,181]),('Stride',range(1,31))]:
        act = bpy.data.actions[name]
        rig.animation_data.action = act
        rig.animation_data.action_slot = act.slots[0]
        for frame in frames:
            scene.frame_set(frame)
            count += collisions(f'{name} {frame}')
    require(count==0, f'Found {count} intersecting polygon pairs')
    print('SHIRT CHECK OK')
finally:
    rig.animation_data.action = original_action
    scene.frame_set(original_frame)
