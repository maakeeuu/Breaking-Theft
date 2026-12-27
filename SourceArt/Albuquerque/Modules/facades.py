"""Loma del Rey residential details. Run in a fresh Blender background process."""
import json
from math import cos, sin, tau
from pathlib import Path

import bpy
import bmesh
from mathutils import Vector

OUT = Path(__file__).resolve().parent
# Hex values are for preview. The district packer binds its own shared HDRP materials.
PALETTE = {
    'cream': ('e2d6be', .64, .02), 'trim': ('765349', .57, .04),
    'wood': ('89563b', .52, .03), 'bronze': ('77502e', .31, .70),
    'glass': ('3c565e', .15, .29), 'shadow': ('29262a', .73, .01),
    'metal': ('968d7d', .38, .52), 'concrete': ('afa395', .81, .01),
    'stucco': ('c5a488', .91, .01)
}
MODULES = {
    'garage': (4.9, 2.15), 'garageRibbed': (4.9, 2.15),
    'window': (1.7, 1.22), 'windowTall': (1.22, 1.6),
    'entry': (1.08, 2.18), 'vent': (.7, .38), 'porchpost': (.16, 2.4)
}


def materials():
    result = {}
    for key, (hex_rgb, rough, metallic) in PALETTE.items():
        mat = bpy.data.materials.new(key)
        color = tuple((channel / 255.0) ** 2.2 for channel in bytes.fromhex(hex_rgb)) + (1,)
        mat.diffuse_color, mat.roughness, mat.metallic = color, rough, metallic
        node = mat.node_tree.nodes.get('Principled BSDF')
        node.inputs['Base Color'].default_value = color
        node.inputs['Roughness'].default_value = rough
        node.inputs['Metallic'].default_value = metallic
        result[key] = mat
    return result


class Part:
    """Profile sweeps. Distances d are positive outwards toward the street (-Y)."""
    def __init__(self, low):
        self.low = low
        self.v = []
        self.f = []
        self.mat = []

    def sweep(self, mat, rings, closed=False):
        first, count = len(self.v), len(rings[0])
        for ring in rings:
            self.v.extend(ring)
        before = len(self.f)
        if not closed:
            self.f.append(tuple(reversed(range(first, first + count))))
        for j in range(len(rings) if closed else len(rings) - 1):
            a = first + j * count
            b = first + (j + 1) % len(rings) * count
            for i in range(count):
                k = (i + 1) % count
                self.f.append((a+i, a+k, b+k, b+i))
        if not closed:
            self.f.append(tuple(range(len(self.v) - count, len(self.v))))
        self.mat.extend([mat] * (len(self.f) - before))

    def panel(self, mat, x, z, width, height, profile, closed=False, tilt=0):
        rings = []
        for inset, depth in profile:
            dx, dz = width / 2 - inset, height / 2 - inset
            assert dx > 0 and dz > 0
            rings.append([(x + i*dx, -depth + tilt*j*dz, z + j*dz)
                          for i, j in ((-1,-1), (1,-1), (1,1), (-1,1))])
        self.sweep(mat, rings, closed)

    def slab(self, mat, x, z, w, h, back, front, bevel=0, tilt=0):
        profile = [(0, back)]
        if bevel and not self.low:
            profile += [(0, front - bevel), (bevel, front)]
        else:
            profile.append((0, front))
        self.panel(mat, x, z, w, h, profile, tilt=tilt)

    def casing(self, mat, x, z, w, h, back, front, face):
        if self.low:
            profile = [(0, back), (0, front), (face, front), (face, back)]
        else:
            profile = [(0, back), (0, front-.004), (.004, front),
                       (face-.006, front), (face, front-.006), (face, back)]
        self.panel(mat, x, z, w, h, profile, True)

    def handle(self, x, z, profile):
        self.sweep('bronze', [[(x + radius*cos(i*tau/12), -d, z + radius*sin(i*tau/12))
                               for i in range(12)] for radius, d in profile])

    def garage(self, ribbed):
        self.slab('shadow', 0, 1.075, 4.888, 2.135, .011, .046)
        self.casing('trim', 0, 1.075, 4.9, 2.15, .014, .147, .074)
        finish = 'metal' if ribbed else 'cream'
        for row in range(4):
            z = .325 + row * .5
            self.slab(finish, 0, z, 4.735, .491, .039, .069, .004)
            if self.low:
                continue
            if ribbed:
                for i in range(5):
                    self.slab('cream', 0, z + (i-2)*.092, 4.721, .071, .066, .078, .006)
            else:
                for col in range(8):
                    self.panel('cream', (col-3.5)*.586, z, .524, .382,
                               [(0, .068), (.013, .081), (.028, .081), (.049, .0715)])
        if not self.low:
            self.slab('shadow', 0, .574, .195, .084, .043, .088, .004)
            self.slab('metal', 0, .581, .166, .027, .084, .119, .006)
            self.handle(0, .538, [(.014, .082), (.014, .091), (.011, .095)])

    def window(self, w, h, tall):
        # Deep weather strip, stepped metal frame, glazing channel and projected sill.
        z = h / 2 + .02
        self.slab('shadow', 0, z, w-.044, h-.065, .012, .031)
        self.casing('stucco', 0, z, w-.022, h-.04, .015, .116, .062)
        self.casing('bronze', 0, z, w-.138, h-.156, .033, .085, .039)
        self.slab('concrete', 0, .029, w, .058, .011, .193, .006)
        self.slab('glass', 0, z, w-.206, h-.224, .027, .047)
        if tall:
            self.slab('metal', 0, .68, w-.203, .052, .042, .093, .004)
            if not self.low:
                self.slab('bronze', 0, .704, w-.231, .022, .087, .108, .002)
                self.slab('cream', 0, 1.442, w-.218, .103, .045, .078, .004)
                for i in range(11):
                    self.slab('metal', 0, 1.367-i*.05, w-.227, .026, .043, .055, tilt=.25)
        else:
            self.slab('metal', .186, z, .048, h-.213, .042, .093, .004)
            if not self.low:
                self.slab('bronze', .167, z, .023, h-.241, .088, .105, .002)
                self.slab('cream', 0, h-.136, w-.222, .067, .045, .078, .004)
                for i in range(9):
                    self.slab('metal', -.306, h-.19-i*.043, .921, .024, .044, .053, tilt=.20)
                self.slab('bronze', .232, z, .028, .132, .045, .075, .004)
        if not self.low:
            self.slab('metal', 0, .068, w-.135, .025, .078, .16, .003)

    def entry(self):
        self.slab('shadow', 0, 1.09, 1.061, 2.167, .012, .04)
        self.casing('cream', 0, 1.09, 1.08, 2.18, .017, .154, .072)
        self.slab('wood', 0, 1.089, .921, 2.02, .036, .081, .006)
        self.slab('concrete', 0, .036, 1.065, .067, .011, .189, .005)
        if self.low:
            return
        for sign in (-1, 1):
            for z, h in ((.443,.525), (1.182,.789), (1.831,.312)):
                self.panel('wood', sign*.198, z, .331, h,
                           [(0,.077), (0,.091), (.017,.095), (.034,.084), (.056,.101)])
        self.handle(.4, 1.153, [(.034,.079), (.034,.091), (.028,.096)])
        self.handle(.4, .978, [(.039,.078), (.039,.086), (.021,.091), (.017,.117),
                                (.029,.129), (.032,.141), (.026,.153), (.019,.159)])
        self.slab('bronze', .4, 1.153, .004, .019, .094, .098)
        self.handle(0, 1.62, [(.014,.079), (.013,.088), (.009,.091)])

    def vent(self):
        self.slab('shadow', 0, .19, .681, .365, .011, .035)
        self.casing('trim', 0, .19, .7, .38, .013, .091, .037)
        if not self.low:
            for i in range(6):
                self.slab('metal', 0, .066+i*.049, .622, .037, .025, .064, tilt=.52)

    def porchpost(self):
        self.slab('wood', 0, 1.20, .123, 2.326, .029, .152, .004)
        for z in (.057, 2.343):
            self.slab('cream', 0, z, .16, .114, .011, .171, .004)
            if not self.low:
                self.slab('trim', 0, .13 if z<1 else 2.27, .146, .035, .018, .164, .003)

    def object(self, name, mats, collection):
        mesh = bpy.data.meshes.new(name)
        mesh.from_pydata(self.v, [], self.f)
        assert not mesh.validate(), name
        mesh.update()
        for key in dict.fromkeys(self.mat):
            mesh.materials.append(mats[key])
        # Each face uses a one-metre repeating UV basis. Shared origins on all flat faces.
        uv = mesh.uv_layers.new(name='Metres')
        for face, kind in zip(mesh.polygons, self.mat):
            face.material_index = mesh.materials.find(kind)
            axis = Vector((0,0,1)) if abs(face.normal.z)<.998 else Vector((0,1,0))
            u = axis.cross(face.normal).normalized()
            v = face.normal.cross(u)
            for loop in face.loop_indices:
                p = mesh.vertices[mesh.loops[loop].vertex_index].co
                uv.data[loop].uv = p.dot(u), p.dot(v)
        obj = bpy.data.objects.new(name, mesh)
        collection.objects.link(obj)
        return obj


def pack(obj, w, h):
    mesh = obj.data
    bm = bmesh.new()
    bm.from_mesh(mesh)
    assert all(e.is_contiguous for e in bm.edges), obj.name
    assert bm.calc_volume(signed=True) > 0, obj.name
    bm.free()
    assert abs(obj.dimensions.x-w)<.00001 and abs(obj.dimensions.z-h)<.00001, obj.name
    assert max(v.co.y for v in mesh.vertices) <= -.01
    assert abs(min(v.co.z for v in mesh.vertices)) < .00001
    mesh.calc_loop_triangles()
    assert len(mesh.loop_triangles) <= 2000, obj.name
    groups = []
    for slot, mat in enumerate(mesh.materials):
        group = {'mat': mat.name, 'v': [], 't': []}
        index = {}
        for tri in mesh.loop_triangles:
            if tri.material_index != slot:
                continue
            assert tri.area > 1e-8, obj.name
            for vertex in tri.vertices:
                if vertex not in index:
                    index[vertex] = len(index)
                    group['v'].append([round(c, 5) for c in mesh.vertices[vertex].co])
                group['t'].append(index[vertex])
        groups.append(group)
    return groups


def build():
    if not bpy.app.background or bpy.data.filepath:
        raise RuntimeError('Start a new background factory session. Existing projects are protected.')
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version = 0
    scene = bpy.context.scene
    scene.unit_settings.system = 'METRIC'
    scene.unit_settings.scale_length = 1
    mats = materials()
    stats = {}
    for lod in (0,1):
        collection = bpy.data.collections.new(f'Piermont LOD{lod}')
        scene.collection.children.link(collection)
        export = {}
        for key, (w,h) in MODULES.items():
            part = Part(bool(lod))
            if key.startswith('garage'):
                part.garage(key == 'garageRibbed')
            elif key.startswith('window'):
                part.window(w, h, key == 'windowTall')
            else:
                getattr(part, key)()
            name = f'{key}_LOD{lod}'
            ob = part.object(name, mats, collection)
            x, z = {'garage': (-2.65, 2.6), 'garageRibbed': (-2.65, .05),
                    'entry': (.72, 2.58), 'window': (2.57, 3.40), 'windowTall': (1.23,.71),
                    'vent': (2.92, 1.42), 'porchpost': (4., 2.4)}[key]
            ob.location = (x, 0, z)
            bpy.context.view_layer.update()
            export[key] = pack(ob, w, h)
            stats[name] = len(ob.data.loop_triangles)
        path = OUT / ('modules_lod1.json' if lod else 'modules.json')
        path.write_text(json.dumps(export, separators=(',',':')) + '\n', encoding='utf8')
        collection.hide_render = collection.hide_viewport = bool(lod)
    bpy.ops.wm.save_as_mainfile(filepath=str(OUT / 'Piermont.blend'), compress=True)
    print(json.dumps(stats))


if __name__ == '__main__':
    build()
