"""Rebuild the tiny measured window insets without Blender or changing WhiteHouse.abq.
Run from any directory with Python 3. Each ABQ vertex is
position(3), authored corner normal(3), UV0(2). Mesh and UV drift fails closed.
"""
import gzip
import json
import math
from pathlib import Path
import struct

ROOT = Path(__file__).resolve().parents[1]
ART = ROOT / "Albuquerque/Assets/Art"
ARCHIVE = ART / "WhiteHouse.abq"
PATCH = ART / "HouseOpenings.json"

# World metres (XY rectangle facing Z): broad interior and exterior faces only.
# Opening sits just inside the original pane; the bath's opaque structural openings
# are slightly wider than its oak liner so the three surfaces never z-fight.
BATH = (17.250, 2.334, 18.360, 2.650)
ROUGH = (17.242, 2.326, 18.368, 2.658)
FACES = {
    "Outside__Sash": ((11.554, .0115, 12.348, 2.1965), (7.1395, 7.1965), (11.657, .545, 12.245, 2.089)),
    "Ensuite__Oak": ((17.1975, 2.293, 18.4125, 2.691), (6.850, 6.938), BATH),
    "Ensuite__BathBlue": ((16.0095, .130, 18.5385, 2.880), (6.925, 6.951), ROUGH),
    "Shell__Eggshell": ((15.61, 0, 18.55, 2.90), (6.960, 7.120), ROUGH),
}

def groups(wanted):
    with gzip.open(ARCHIVE, "rb") as f:
        def integer(): return struct.unpack("<i", f.read(4))[0]
        for _ in range(integer()):
            name = f.read(integer()).decode()
            nv, ni = integer(), integer()
            if name not in wanted:
                f.seek(32*nv + 4*ni, 1)
                continue
            vertices = list(struct.iter_unpack("<8f", f.read(32*nv)))
            indices = list(struct.iter_unpack("<3i", f.read(4*ni)))
            yield name, vertices, indices

def corners(rect):
    x, y, X, Y = rect
    return ((x,y), (X,y), (X,Y), (x,Y))

def cut(name, vertices, triangles):
    rect, (near,far), hole = FACES[name]
    x,y,X,Y = rect
    old, add, tris = [], [], []
    def add_vertex(p,n,uv):
        add.append(tuple(round(i, 6) for i in (*p,*n,*uv)))
        return len(add)-1
    def quad(a,b,c,d,reverse=False):
        tris.extend((a,c,b,a,d,c) if reverse else (a,b,c,a,c,d))
    def ring(outer, inner, z, sign, uv):
        layers = [[add_vertex((*p,z),(0,0,sign),uv(*p)) for p in corners(r)] for r in (outer,inner)]
        for i in range(4):
            j = (i+1)%4
            quad(layers[0][i],layers[0][j],layers[1][j],layers[1][i],sign<0)
    def jamb(z0,z1):
        cs = corners(hole)
        for i,n in enumerate(((0,1,0),(-1,0,0),(0,-1,0),(1,0,0))):
            a,b = cs[i],cs[(i+1)%4]
            length = math.dist(a,b)
            ids = [add_vertex((*p,z),n,uv) for p,z,uv in (
                (a,z0,(0,0)),(a,z1,(0,z1-z0)),(b,z1,(length,z1-z0)),(b,z0,(length,0)))]
            quad(*ids)
    for z,sign in ((near,-1),(far,1)):
        # The neighbouring wall block shares spatial corners with the face,
        # but has its own UV island. Select triangles, then the four used corners.
        candidates = [[i for i,v in enumerate(vertices) if all(abs(a-b)<.00002
            for a,b in zip(v[:6], (*p,z,0,0,sign)))] for p in corners(rect)]
        pool = set().union(*candidates)
        removed = [t for t in triangles if set(t) <= pool]
        selected = set().union(*(set(t) for t in removed))
        ids = [set(cc) & selected for cc in candidates]
        if len(removed)!=2 or any(len(c)!=1 for c in ids):
            raise ValueError(f"{name}: expected two triangles on one broad face")
        ids = [next(iter(c)) for c in ids]
        uvs = [vertices[i][6:] for i in ids]
        old.extend(tuple(round(t,6) for t in vertices[i]) for i in ids)
        def uv(a,b):
            return tuple(uvs[0][k]+(a-x)/(X-x)*(uvs[1][k]-uvs[0][k])+
                (b-y)/(Y-y)*(uvs[3][k]-uvs[0][k]) for k in (0,1))
        if any(abs(a-b)>.00002 for a,b in zip(uv(X,Y),uvs[2])):
            raise ValueError(f"{name}: source UVs are no longer affine")
        ring(rect,hole,z,sign,uv)
    if name=="Ensuite__Oak":
        # Carry the wood reveal through the 27 cm composite wall, then cap the
        # tiny seam around the opening on the exterior without covering plaster.
        jamb(near,7.121)
        ring((17.228,2.312,18.382,2.672), hole, 7.121, 1, uv)
    else:
        jamb(near,far)
    return dict(name=name, old=[i for v in old for i in v], add=[i for v in add for i in v], tris=tris)

def encode():
    patches = {n:cut(n,v,t) for n,v,t in groups(FACES)}
    if patches.keys()!=FACES.keys(): raise ValueError("Missing source groups")
    def numbers(row): return ", ".join(format(v,".8g") for v in row)
    def rows(vals): return ",\n".join("      "+numbers(vals[i:i+8]) for i in range(0,len(vals),8))
    return '{ "groups": [\n' + ',\n'.join('  { "name": '+json.dumps(k)+
        ',\n    "old": [\n'+rows(p["old"])+'\n    ], "add": [\n'+rows(p["add"])+
        '\n    ], "tris": ['+numbers(p["tris"])+'] }' for k in FACES for p in [patches[k]])+'\n] }\n'

if __name__ == "__main__":
    PATCH.write_text(encode(), encoding="utf-8")
