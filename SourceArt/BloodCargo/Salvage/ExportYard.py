"""SouthValley.py post-pass. Export only meshes actually placed on the lot.
Run in the authoring script's globals after layout. Unity reads the packet at
editor bake time only. Supply yard_packet_path to test outside the repository.
"""
import gzip
import struct
from pathlib import Path
import numpy as np


def write_yard_mesh(stream, mesh):
    # A vertex for each split Blender corner preserves hard edges, cap normals
    # and atlas islands. Exchanging Y/Z is a reflection, so reverse winding once.
    corners = len(mesh.loops)
    coords = np.empty(len(mesh.vertices) * 3, np.float32)
    source = np.empty(corners, np.int32)
    normals = np.empty(corners * 3, np.float32)
    uv = np.empty(corners * 2, np.float32)
    mesh.vertices.foreach_get("co", coords)
    mesh.loops.foreach_get("vertex_index", source)
    mesh.corner_normals.foreach_get("vector", normals)
    mesh.uv_layers.active.data.foreach_get("uv", uv)
    vertices = coords.reshape(-1, 3)[source]
    indices = np.empty(len(mesh.loop_triangles) * 3, np.int32)
    mesh.loop_triangles.foreach_get("loops", indices)
    triangles = indices.reshape(-1, 3)
    # Some folded strips pinch to a point. Remove only zero-area triangles.
    a, b, c = (vertices[triangles[:, k]] for k in range(3))
    area = np.cross(b - a, c - a)
    keep = np.einsum("ij,ij->i", area, area) > 1e-18
    triangles = triangles[keep]
    area = area[keep]
    if not len(triangles):
        raise ValueError(f"{mesh.name} contains no faces")
    flat = np.column_stack((vertices[:, (0, 2, 1)],
                            normals.reshape(-1, 3)[:, (0, 2, 1)],
                            uv.reshape(-1, 2))).astype("<f4", copy=False)
    if not np.isfinite(flat).all():
        raise ValueError(f"Nonfinite coordinates in {mesh.name}")
    # A heavily folded polygon can triangulate through its own plane. Keep its
    # cap winding consistent with the authored corner normals on both sides.
    flipped = np.einsum("ij,ij->i", area, normals.reshape(-1, 3)[triangles[:, 0]]) < 0
    triangles[flipped] = triangles[flipped][:, (0, 2, 1)]
    stream.write(struct.pack("<ii", corners, triangles.size))
    stream.write(flat.tobytes())
    stream.write(triangles[:, (0, 2, 1)].astype("<i4", copy=False).tobytes())
    return len(triangles)


def export_yard(destination, modules, objects):
    destination = Path(destination)
    tmp = destination.with_suffix(".tmp")
    names = list(dict.fromkeys(row[0] for row in objects))
    module_indices = {name: i for i, name in enumerate(names)}
    surfaces = {"SalvagePaint": 0, "Sand": 1, "Gravel": 2}
    with tmp.open("wb") as file, gzip.GzipFile(
            filename="", fileobj=file, mode="wb", compresslevel=4, mtime=0) as stream:
        stream.write(struct.pack("<4sii", b"SVY1", len(names), len(objects)))
        for key in names:
            meshes, contacts, size = modules[key]
            if not key.replace("_", "").isalnum() or not 1 <= len(meshes) <= 3:
                raise ValueError(key)
            encoded = key.encode("ascii")
            stream.write(struct.pack("<i", len(encoded)) + encoded)
            surface = surfaces[meshes[0].materials[0].name]
            stream.write(struct.pack("<iifi", surface, len(meshes), size, len(contacts)))
            for x, y, z, w, d, h, angle in contacts:
                if min(w, d, h) <= 0:
                    raise ValueError(f"Invalid contact in {key}")
                stream.write(struct.pack("<7f", x, z, y, w, h, d, -angle))
            counts = [write_yard_mesh(stream, mesh) for mesh in meshes]
            print("YARD", key, "triangles", *counts, flush=True)
        for key, x, y, z, yaw, scale in objects:
            stream.write(struct.pack("<i5f", module_indices[key], x, z, y, -yaw, scale))
    tmp.replace(destination)
    print("YARD export", len(names), "modules", len(objects), "instances", destination, flush=True)


export_yard(globals().get("yard_packet_path", Path(__file__).with_name("Yard.mesh.gz")), assets, layout)
