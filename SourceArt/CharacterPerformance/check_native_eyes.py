"""Headless offline RGB inspection of Walter's authored ocular shapes, not a Unity/player capture.
Rows: neutral, conjugate gaze, closed. GPU lighting not imitated; use the existing packed complexion.
"""
from pathlib import Path
import bpy, numpy as np
from mathutils.geometry import barycentric_transform
from mathutils.bvhtree import BVHTree
from mathutils import Vector
base=Path(__file__).resolve().parent
head=bpy.data.objects['Cranium']; hairs=bpy.data.objects['Facial hair']
with bpy.data.libraries.load(str(base.parent/'Walter.blend')) as (src,dst):
    dst.images=['Complexion']
tex=dst.images[0];w,h=tex.size[:];pix=np.zeros(w*h*4,dtype=np.float32);tex.pixels.foreach_get(pix);pix=pix.reshape(h,w,4)
def prepare(obj,mode):
    mesh=obj.data;mesh.calc_loop_triangles();tris=list(mesh.loop_triangles)
    vertices=np.array([v.co[:] for v in mesh.vertices])
    if mode:
        key=mesh.shape_keys.key_blocks[mode]
        delta=np.array([v.co[:] for v in key.data])-vertices
        vertices+=delta
    v=[Vector(p) for p in vertices];t=BVHTree.FromPolygons(v,[list(t.vertices) for t in tris],all_triangles=True)
    return t,v,tris
panel=[];counts=[];N,M=224,69
for mode in ('','ActLeft','ActClose'):
    hd,points,tris=prepare(head,mode);hr,_,htris=prepare(hairs,mode)
    frame=np.zeros((M,N,4));frame[:,:,3]=1
    eye_count=0; iris_centres=[[],[]]
    for j in range(M):
        z=1.6775+(j+.5)/M*.036
        for i in range(N):
            x=-.059+(i+.5)/N*.118
            origin=(x,-.27,z);vec=(0,1,0);hit,_,fi,dist=hd.ray_cast(origin,vec)
            if hit is None:continue
            tr=tris[fi];uv=barycentric_transform(hit,*[points[k] for k in tr.vertices],
                *[Vector((*head.data.uv_layers.active.data[k].uv,0)) for k in tr.loops])
            c=pix[int(uv.y*h)%h,int(uv.x*w)%w,:3]
            hh,_,ii,dd=hr.ray_cast(origin,vec)
            if hh is not None and dd<dist:
                mat=hairs.data.materials[htris[ii].material_index];name=mat.name.split('.')[0]
                rgb={'WW_Iris':[.16,.061,.022],'WW_Pupil':[.013,.009,.006],
                     'WW_Glint':[.85,.85,.85],'WW_Umber':[.078,.04,.021],'WW_Whisker':[.068,.022,.013],'WW_Ash':[.167,.105,.071]}
                c=rgb.get(name,c)
                if name in ('WW_Iris','WW_Pupil','WW_Glint'):
                    eye_count+=1;iris_centres[int(x>0)].append(x*1000)
            frame[j,i,:3]=c
    counts.append((mode or 'rest',eye_count,[round(np.mean(s),3) if s else None for s in iris_centres]))
    panel.append(frame)
print('NATIVE_ACTING_EYES',counts)
assert counts[0][1]>30 and counts[2][1]<counts[0][1]*.08,counts
assert all(counts[1][2][i]<counts[0][2][i]-.25 for i in (0,1)),counts
gap=np.ones((4,N,4),dtype=np.float32)*.07;gap[:,:,3]=1
p=np.concatenate((panel[2],gap,panel[1],gap,panel[0]));im=bpy.data.images.new('Walter native neutral - saccade - closed',N,len(p));im.pixels.foreach_set(p.astype(np.float32).ravel())
im.filepath_raw=str(base/'Walter-Eyes-Native.png');im.file_format='PNG';im.save()
