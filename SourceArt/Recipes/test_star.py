"""Blender 5.3 headless. Check Jesse's fully raised hand against the shipped Star mesh."""
import bpy, gzip, struct
import numpy as np
from pathlib import Path
from mathutils import Vector as V, Matrix
from mathutils.kdtree import KDTree
from mathutils.bvhtree import BVHTree

assets=Path(__file__).resolve().parents[2]/'Albuquerque/Assets'
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=str(assets/'Actor/Jesse.fbx'),use_anim=False)
obj=next(x for x in bpy.data.objects if x.name.startswith('JP_Hands'))
m=obj.data
data=np.fromfile(assets/'Editor/JesseGrip.bytes',dtype='<f4').reshape(-1,9)
assert len(data)==3630
assert np.isfinite(data).all() and np.allclose(np.linalg.norm(data[:,6:],axis=1),1,atol=.0002)
tree=KDTree(len(data))
for i,p in enumerate(data[:,:3]*(-1,1,1)):tree.insert(p,i)
tree.balance()
bind={v.index:i for v in m.vertices for p,i,d in [tree.find(v.co)] if d<.000002}
print('Matched',len(set(bind.values())),len(bind),len(data),data[0])
assert len(set(bind.values()))==len(data)
m.calc_loop_triangles()
triangles=np.array([[bind[i] for i in tri.vertices] for tri in m.loop_triangles if tri.vertices[0] in bind])
from math import radians
wrist = V((-255,-26,887))
grip = (Matrix.Rotation(radians(-21),3,'Z') @ Matrix.Rotation(radians(25),3,'Y')
        @ Matrix(((0,1,0),(0,0,1),(1,0,0))))
origin = V((65,-59,-11))
def frame(p):
    d=p-wrist
    return origin+grip @ V((-d.x,d.z,-d.y))
def positions(sample):
    return np.array([frame(V(p)*1000) for p in sample[:,3:6]*(-1,1,1)])
pts=positions(data)

char_bvh=BVHTree.FromPolygons(pts,triangles,all_triangles=True)

def abq(path):
    with gzip.open(str(path),'rb') as f:
        def count():return struct.unpack('<i',f.read(4))[0]
        for j in range(count()):
            name=f.read(count()).decode()
            nv,ni=count(),count()
            vertices=np.frombuffer(f.read(nv*32),'<f4').reshape(nv,8)
            faces=np.frombuffer(f.read(ni*4),'<i4').reshape(-1,3)
            yield name,vertices[:,:3]*1e3,faces,vertices[:,6:]
        assert not f.read(1)

parts=set()
total=0
for name,p,polys,uv in abq(assets/'Art/Star.abq'):
    parts.add(name)
    total+=len(polys)
    hits=char_bvh.overlap(BVHTree.FromPolygons(p,polys,all_triangles=True))
    assert not hits,(name,len(hits),'intersections')
    if name=='StarLCD':
        assert sorted(map(tuple,uv))==[(0,0),(0,1),(1,0),(1,1)]
        assert np.all(p[:,2]<0)
assert parts=={'Star'+s for s in ('LCD','Front','Back','Trim','Dark','Rose','Chrome','Lens')}
# The digit loops precede the palm in jesse_hands.py.
for i,j in char_bvh.overlap(char_bvh):
    if i>=j:continue
    a,b=triangles[i],triangles[j]
    if set(a).isdisjoint(b):
        assert not (2295<=min(a[0],b[0])<2807<=max(a[0],b[0])),('thumb-palm',a,b)
print('STAR GRIP OK',len(data),'hand vertices',total,'triangles in',len(parts),'surfaces')
