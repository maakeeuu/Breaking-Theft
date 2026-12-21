"""Run in Blender background mode. Compares the authored head with the game FBX."""
from pathlib import Path

import bpy
import numpy as np


ART = Path(__file__).resolve().parents[1]
FACIAL_KEYS = {
    'JP • Eyes': {'JPBlink', 'JPLookLeft', 'JPLookRight'},
    'JP • Face': {'JPFocus', 'JPBreath'},
    'JP • Expression': {'JPFocus', 'JPBreath'},
}


def inspect_actor(source):
    objects = list(bpy.context.scene.objects)
    rig, = [obj for obj in objects if obj.type == 'ARMATURE']
    bones = {bone.name for bone in rig.data.bones}
    assert len(bones) == 17 and all(b.startswith('WW_') for b in bones), bones
    meshes = {obj.name: obj for obj in objects if obj.type == 'MESH'}
    assert set(FACIAL_KEYS) <= meshes.keys()
    peaks = {}
    triangles = 0
    for name, obj in meshes.items():
        data = obj.data
        assert obj.find_armature() == rig, name
        assert data.uv_layers.active, name
        uv = np.empty((len(data.loops), 2), dtype='f')
        data.uv_layers.active.data.foreach_get('uv', uv.ravel())
        assert np.isfinite(uv).all(), name
        data.calc_loop_triangles()
        triangles += len(data.loop_triangles)
        if name not in FACIAL_KEYS:
            continue
        keys = data.shape_keys.key_blocks
        assert FACIAL_KEYS[name] <= set(keys.keys()), name
        base = np.empty((len(data.vertices), 3), dtype='f')
        keys[0].data.foreach_get('co', base.ravel())
        for key in sorted(FACIAL_KEYS[name]):
            coords = np.empty_like(base)
            keys[key].data.foreach_get('co', coords.ravel())
            mm = np.linalg.norm(coords - base, axis=1) * 1000
            assert np.isfinite(mm).all() and keys[key].value == 0, (name, key)
            assert np.count_nonzero(mm > .01) > 100, (name, key)
            peaks[name, key] = float(mm.max())
    for image in bpy.data.images:
        if image.source != 'FILE' or not image.filepath:
            continue
        if source:
            assert image.filepath.startswith('//'), image.name
        assert Path(bpy.path.abspath(image.filepath)).is_file(), image.name
    print('Blend' if source else 'FBX', len(meshes), 'meshes', triangles, 'triangles')
    # The upper lip fibres must not be reduced with the rest of the head.
    hair = meshes['JP • Expression'].data
    return bones, peaks, (len(hair.vertices), len(hair.loop_triangles))


if __name__ == '__main__':
    if not bpy.app.background:
        raise RuntimeError('Run in a separate Blender background process.')
    bpy.ops.wm.open_mainfile(filepath=str(ART / 'Jesse.blend'), load_ui=False)
    bones, poses, hair = inspect_actor(True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    fbx = ART.parent / 'Albuquerque/Assets/Actor/Jesse.fbx'
    bpy.ops.import_scene.fbx(filepath=str(fbx), use_image_search=False)
    game_bones, game_poses, game_hair = inspect_actor(False)
    assert hair == game_hair, (hair, game_hair)
    assert bones == game_bones
    for pose, peak in poses.items():
        assert abs(peak - game_poses[pose]) < .1, (pose, peak, game_poses[pose])
    print('JESSE CHECK OK')
