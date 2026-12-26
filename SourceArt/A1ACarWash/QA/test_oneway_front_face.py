"""Verify native front-face orientation of the isolated A1A ONE WAY arrow.

Usage: blender -b --python-exit-code 1 -P test_oneway_front_face.py
       ... -- --fbx <another Environment.fbx>
Blender 5.3.1; no scene or asset files are written.
"""
import argparse
import sys
from pathlib import Path

import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    default_fbx = Path(__file__).resolve().parents[3] / "Albuquerque/Assets/Art/A1ACarWash/Environment.fbx"
    parser.add_argument("--fbx", type=Path, default=default_fbx)
    args = parser.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(args.fbx))
    obj = bpy.data.objects["Detail_OneWaySign"]
    arrow = []
    for face in obj.data.polygons:
        vertices = [obj.matrix_world @ obj.data.vertices[v].co for v in face.vertices]
        if "Stripe" not in obj.data.materials[face.material_index].name:
            continue
        # Arrow is isolated on the roadward board face, left of the post and lettering.
        if not all(-18.013 <= v.y <= -17.974 and -36.462 <= v.x <= -36.177 and 2.456 <= v.z <= 2.644 for v in vertices):
            continue
        normal = (obj.matrix_world.to_3x3() @ face.normal).normalized()
        arrow.append((face.index, float(normal.y), face.area))
    print("ARROW_NATIVE_FACES", arrow, flush=True)
    assert arrow, "expected arrow faces missing"
    assert sum(face[2] for face in arrow) > .02, "arrow face area insufficient"
    assert all(face[1] < -.99 for face in arrow), "arrow back-facing roadward -Y"
    print("ARROW_FRONT_FACE_PASS", flush=True)
    # The road-facing plate must occlude the support shaft, not vice versa.
    mesh = obj.data
    verts = [obj.matrix_world @ v.co for v in mesh.vertices]
    tree = BVHTree.FromPolygons(verts, [tuple(p.vertices) for p in mesh.polygons], all_triangles=False)
    for z in (2.50, 2.55, 2.60):
        hit, _, index, _ = tree.ray_cast(Vector((-36.05, -18.20, z)), Vector((0, 1, 0)), .5)
        assert hit is not None, "no visible sign plate"
        material = mesh.materials[mesh.polygons[index].material_index].name
        print("CENTER_FRONT_HIT", z, float(hit.y), material, flush=True)
        assert ("Iron" in material or "Stripe" in material) and hit.y < -17.982, "support post occludes sign face"
    print("SIGN_POST_BEHIND_PLATE_PASS", flush=True)


if __name__ == "__main__":
    main()
