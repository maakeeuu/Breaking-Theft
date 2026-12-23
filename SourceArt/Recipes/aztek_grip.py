"""Blender 5.3, background factory startup. Bake two poses in memory, never save the actors."""
from pathlib import Path
import math, struct
import bpy
from mathutils import Vector as V, Matrix
from mathutils.kdtree import KDTree

root = Path(__file__).resolve().parents[2]
editor = root/'Albuquerque/Assets/Editor'
frame = (Matrix.Rotation(math.radians(-21),3,'Z') @ Matrix.Rotation(math.radians(25),3,'Y')
         @ Matrix(((0,1,0),(0,0,1),(1,0,0))))
rotate = Matrix.Rotation(math.radians(66),3,'Y')
centre = V((69,-40,-11))
pivot = rotate @ centre

def mirror(p):
    return V((-p.x,p.y,p.z))

def shape(p):
    # Reuse the closed grasp's finger topology. Map the palm and knuckles
    # onto a 31 mm section of the 356 mm steering wheel, in millimetres.
    q=rotate @ (centre+frame @ V((-p.x,p.z,-p.y)))
    weight=min(1,max(0,(67+q.z)/34))
    curve=math.sqrt(max(0,178**2-q.y*q.y))-178
    r=math.hypot(q.x,q.z)
    if r>.001:
        gap=max(0,16.3-r)
        q.x+=q.x/r*gap*weight
        q.z+=q.z/r*gap*weight
    q.x+=curve*weight
    # With a -90 degree rotation about the wrist X axis in Unity.
    return (pivot-q)*.001

for name,mesh,source in [('Walter','Tailoring','HandsetGrip'),('Jesse','JP_Hands','JesseGrip')]:
    bpy.ops.wm.open_mainfile(filepath=str(root/'SourceArt'/(name+'.blend')))
    obj=bpy.data.objects[mesh]
    data=obj.data
    raw=(editor/(source+'.bytes')).read_bytes()
    wrist=V((-.255,-.026,.887)) if name=='Jesse' else bpy.data.objects['WalterRig'].data.bones['WW_HandR'].head_local
    tree=KDTree(len(raw)//36)
    deltas=[]
    for i,rec in enumerate(struct.iter_unpack('<9f',raw)):
        bind=mirror(V(rec[:3]))
        posed=mirror(V(rec[3:6]))
        tree.insert(bind,i)
        deltas.append(wrist+shape((posed-wrist)*1000)-bind)
    tree.balance()
    ids=[]
    for side in 'RL':
        group=obj.vertex_groups['WW_Hand'+side].index
        for v in data.vertices:
            if not any(g.group==group and g.weight>.99 for g in v.groups):continue
            ids.append((v.index,v.co.copy()))
            p=v.co if side=='R' else mirror(v.co)
            _,index,d=tree.find(p)
            assert d<.004, (name,side,v.index,d)
            delta=deltas[index]
            # The two original hands differ slightly around the thumb.
            if d>.000002:
                near=tree.find_n(p,6)
                w=[1/max(1e-12,r*r) for _,_,r in near]
                delta=sum((deltas[j]*s for (_,j,_),s in zip(near,w)),V())/sum(w)
            v.co+=mirror(delta) if side=='L' else delta
    assert len(ids)==len(deltas)*2
    data.update()
    with (editor/(name+'Wheel.bytes')).open('wb') as out:
        for i,old in ids:
            v=data.vertices[i]
            out.write(struct.pack('<9f',*mirror(old),*mirror(v.co),*mirror(v.normal)))
    print('Wheel pose',name,len(ids),'wrist offset',pivot)
