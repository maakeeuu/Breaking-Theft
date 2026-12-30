"""Compare runs of equal windows in the actual ABQ1 far meshes (no Unity needed)."""
import argparse
import gzip
import io
import json
from pathlib import Path
import struct
import numpy as np
from scipy.spatial import cKDTree


def read_panes(data):
    inp = io.BytesIO(data)
    magic, size, cells = struct.unpack('<4sii', inp.read(12))
    if magic != b'ABQ1':
        raise ValueError('Not a district')
    inp.seek((size*4 + 1)**2 * 5, 1)
    for _ in range(cells):
        inp.seek(8, 1)
        for band in range(6):
            length = int.from_bytes(inp.read(4), 'little')
            if band != 3:
                inp.seek(length, 1)
                continue
            mesh = io.BytesIO(gzip.decompress(inp.read(length)))
            for _ in range(int.from_bytes(mesh.read(4), 'little')):
                name = mesh.read(mesh.read(1)[0])
                nv = int.from_bytes(mesh.read(4), 'little')
                vertices = mesh.read(12 * nv)
                if name == b'glass':
                    yield np.frombuffer(vertices, '<f4').reshape(-1, 6, 3)


def measure(data):
    # The long-range inserts cover the complete opening. Three adjacent
    # panes of equal size/height count once per middle pane, including
    # overlapping triples. Reject windows on the far side of the street.
    p = np.concatenate(list(read_panes(data))).astype(float)
    low, high = p.min(axis=1), p.max(axis=1)
    centre = (low+high)*.5
    width = np.linalg.norm((high-low)[:, [0, 2]], axis=1)
    normals = np.cross(p[:, 1]-p[:, 0], p[:, 2]-p[:, 0])
    normals /= np.linalg.norm(normals, axis=1)[:, None]
    axes = np.cross(normals, [0, 1, 0])
    dims = np.column_stack((width, low[:, 1], high[:, 1]))
    tree = cKDTree(centre[:, [0, 2]])
    repeated = []
    for i, ids in enumerate(tree.query_ball_tree(tree, 5)):
        nearest = {}
        for j in ids:
            if i == j or normals[i] @ normals[j] < .99999:
                continue
            delta = centre[j]-centre[i]
            if abs(delta[1]) > 1 or abs(delta @ normals[i]) > .02:
                continue
            lateral = delta @ axes[i]
            if abs(lateral) - (width[i]+width[j])*.5 > 2.2:
                continue
            side = lateral > 0
            if side not in nearest or abs(lateral) < nearest[side][0]:
                nearest[side] = abs(lateral), j
        if len(nearest) == 2 and all(np.abs(dims[i]-dims[j]).max() <= .02
                                     for _, j in nearest.values()):
            repeated.append(centre[i].round(3).tolist())
    return dict(panes=len(p), matchingTriples=len(repeated), centres=repeated)


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('packet', type=Path)
    args = parser.parse_args()
    print(json.dumps(measure(args.packet.read_bytes()), indent=2))
