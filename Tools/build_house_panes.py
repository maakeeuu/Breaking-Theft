"""Bake independent copies of the 12 archived film cuboids without altering WhiteHouse.abq.
Usage: python -B Tools/build_house_panes.py [--check]
"""
import argparse
import gzip
import io
from pathlib import Path
import struct
from house_openings import ART, groups

OUT=ART.parent/'Interface/Resources/NM/HousePanes.abq'
# Archived slab centres (metres). BedroomWest has two skins in one aperture.
SOURCES={
 'BronzeGlass':[('LoungeFront',(0,1.55,-5.087)),('DiningWest',(-3.137,1.5,4.33)),
                ('LoungeWestSouth',(-3.137,1.53,-1.93)),('LoungeWestNorth',(-3.137,1.53,1.94))],
 'Shell__BronzeGlass':[('Nursery',(12.37,1.95,-3.267)),('Junior',(16.32,1.95,-3.267)),
                ('Breakfast',(5,1.555,7.147)),('Kitchen',(8.72,1.7575,7.147)),
                ('BedroomWest',(11.99,1.485,7.147)),('BedroomEast',(15.31,1.485,7.147))],
 'Outside__BronzeGlass':[('BedroomWest',(11.951,1.317,7.203))],
 'Ensuite__Sheer':[('BathTransom',(17.805,2.492,6.844))]}

def bake():
    import math
    pieces={}
    for group,vertices,tris in groups(SOURCES):
        specs=SOURCES[group]
        owner=[min(specs,key=lambda s:math.dist(s[1],v[:3]))[0] for v in vertices]
        if any(not owner[a]==owner[b]==owner[c] for a,b,c in tris):
            raise ValueError(f'{group}: triangle bridges separate panes')
        for key,center in specs:
            selected=[t for t in tris if owner[t[0]]==key]
            used=sorted({i for t in selected for i in t})
            xyz={vertices[i][:3] for i in used}
            if len(used)!=24 or len(selected)!=12 or len(xyz)!=8:
                raise ValueError(f'{key}: authored cuboid changed')
            axes=[{p[i] for p in xyz} for i in range(3)]
            if not all(len(a)==2 for a in axes) or math.dist(center,[(min(a)+max(a))/2 for a in axes])>.001:
                raise ValueError(f'{key}: bounds changed')
            m={old:new for new,old in enumerate(used)}
            data=struct.pack('<II',len(used),3*len(selected))
            data+=b''.join(struct.pack('<8f',*vertices[i]) for i in used)
            data+=b''.join(struct.pack('<3I',*(m[i] for i in t)) for t in selected)
            pieces[group+'@'+key]=data
    keys=[g+'@'+key for g,specs in SOURCES.items() for key,_ in specs]
    return struct.pack('<I',len(keys))+b''.join(struct.pack('<I',len(k))+k.encode()+pieces[k] for k in keys)

if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('--check',action='store_true');args=p.parse_args()
    content=bake()
    if args.check:
        if content!=gzip.decompress(OUT.read_bytes()):raise SystemExit('Stale house window geometry')
    else:
        with OUT.open('wb') as f, gzip.GzipFile(filename='',fileobj=f,mode='wb',mtime=0) as g:g.write(content)
