"""Bake each authored house window as four independently breakable sections."""
import argparse, gzip, math, struct
from pathlib import Path
from house_openings import ART, groups
OUT=ART.parent/'Interface/Resources/NM/HousePanes.abq'
SOURCES={
 'BronzeGlass':[('LoungeFront',(0,1.55,-5.087)),('DiningWest',(-3.137,1.5,4.33)),
                ('LoungeWestSouth',(-3.137,1.53,-1.93)),('LoungeWestNorth',(-3.137,1.53,1.94))],
 'Shell__BronzeGlass':[('Nursery',(12.37,1.95,-3.267)),('Junior',(16.32,1.95,-3.267)),
                ('Breakfast',(5,1.555,7.147)),('Kitchen',(8.72,1.7575,7.147)),
                ('BedroomWest',(11.99,1.485,7.147)),('BedroomEast',(15.31,1.485,7.147))],
 'Outside__BronzeGlass':[('BedroomWest',(11.951,1.317,7.203))],
 'Ensuite__Sheer':[('BathTransom',(17.805,2.492,6.844))]}

def cube(cx, cy, cz, key, mins, maxs):
    # Split the two broad axes into a 2x2 grid; preserve the authored depth.
    ext=[maxs[i]-mins[i] for i in range(3)]
    thin=min(range(3), key=lambda i: ext[i])
    broad=[i for i in range(3) if i!=thin]
    out=[]
    for row in range(2):
      for col in range(2):
        lo=list(mins); hi=list(maxs)
        axis=broad[0]; cut=(mins[axis]+maxs[axis])*.5
        if col==0: hi[axis]=cut
        else: lo[axis]=cut
        axis=broad[1]; cut=(mins[axis]+maxs[axis])*.5
        if row==0: hi[axis]=cut
        else: lo[axis]=cut
        x0,y0,z0=lo; x1,y1,z1=hi
        pos=[(x0,y0,z0),(x1,y0,z0),(x1,y1,z0),(x0,y1,z0),
             (x0,y0,z1),(x1,y0,z1),(x1,y1,z1),(x0,y1,z1)]
        # Match the original ABQ archive: triangle cross products point
        # along each outward normal. Keep the same cuboid corners/diagonals.
        faces=[((0,3,2,1),(0,0,-1)),((4,5,6,7),(0,0,1)),
               ((0,1,5,4),(0,-1,0)),((3,7,6,2),(0,1,0)),
               ((0,4,7,3),(-1,0,0)),((1,2,6,5),(1,0,0))]
        verts=[]; tris=[]
        for corners,normal in faces:
            base=len(verts)
            # Project UV0 onto the two axes of this face, including side walls.
            axes=[k for k in range(3) if normal[k]==0]
            for i in corners:
                v=pos[i]
                uv=tuple((v[k]-lo[k])/(hi[k]-lo[k]) for k in axes)
                verts.append((*v,*normal,*uv))
            tris.extend(((base,base+1,base+2),(base,base+2,base+3)))
        data=struct.pack('<II',len(verts),len(tris)*3)
        data+=b''.join(struct.pack('<8f',*v) for v in verts)
        data+=b''.join(struct.pack('<3I',*t) for t in tris)
        suffix=('A','B','C','D')[row*2+col]
        out.append((key+'_'+suffix,data))
    return out

def bake():
    pieces={}
    for group,vertices,tris in groups(SOURCES):
        specs=SOURCES[group]
        for key,center in specs:
            # The archived source is a single cuboid per authored opening.
            owner=[min(specs,key=lambda s:math.dist(s[1],v[:3]))[0] for v in vertices]
            selected=[t for t in tris if owner[t[0]]==key]
            used=sorted({i for t in selected for i in t})
            if len(used)!=24 or len(selected)!=12:
                raise ValueError(f'{group}@{key}: authored cuboid changed')
            xyz=[vertices[i][:3] for i in used]
            mins=tuple(min(p[a] for p in xyz) for a in range(3))
            maxs=tuple(max(p[a] for p in xyz) for a in range(3))
            actual=tuple((mins[a]+maxs[a])/2 for a in range(3))
            if math.dist(center,actual)>.001: raise ValueError(f'{key}: bounds changed')
            for section,data in cube(*center,key,mins,maxs): pieces[group+'@'+section]=data
    keys=[g+'@'+key+'_'+suffix for g,specs in SOURCES.items() for key,_ in specs for suffix in ('A','B','C','D')]
    return struct.pack('<I',len(keys))+b''.join(struct.pack('<I',len(k))+k.encode()+pieces[k] for k in keys)

if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('--check',action='store_true');args=p.parse_args()
    content=bake()
    if args.check:
        if content!=gzip.decompress(OUT.read_bytes()):raise SystemExit('Stale house window geometry')
    else:
        with OUT.open('wb') as f, gzip.GzipFile(filename='',fileobj=f,mode='wb',mtime=0) as g:g.write(content)
