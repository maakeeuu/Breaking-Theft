"""Blender 5.3 export for shared, material-indexed static meshes and physical proxies."""
from pathlib import Path
import bpy, sys, json, struct, gzip, math, random, array
from math import pi, sin, cos, sqrt, radians
from mathutils import Vector as V, Euler, Matrix
import numpy as np

SOURCE=Path(__file__).resolve().parent
PROJECT=SOURCE.parents[1]
ASSETS=PROJECT/'Albuquerque/Assets'
DATA=ASSETS/'Game/Resources/StreetLife'
ART=ASSETS/'Art/StreetLife'
X,Y,Z=(V(v) for v in ((1,0,0),(0,1,0),(0,0,1)))
def mat(angles):
    if isinstance(angles,Matrix):return angles
    return Euler(tuple(map(radians,angles))).to_matrix()

def basis(tangent,up=Z):
    w=V(tangent).normalized()
    u=(V(up) if abs(w.dot(up))<.998 else Y).cross(w).normalized()
    return u,w.cross(u)

def mix(a,b,t):return a+(b-a)*t
def unit(x):return max(0.,min(x,1.))
def steps(n,a=0.,b=1.):return [mix(a,b,i/n) for i in range(n+1)]
def circle(n):return [(cos(i*2*pi/n),sin(i*2*pi/n)) for i in range(n)]

class Part:
    def __init__(self,lod=0,seed=1):
        self.v=[];self.f=[];self.uv=[];self.keys=[]
        self.lod=lod
        self.random=random.Random(seed)
        self.warp=None
        self.group()

    def group(self,at=(0,0,0),angles=None):
        self.offset=V(at)
        self.rotation=mat(angles) if angles is not None else None

    def surface(self,tile,center):return tile

    def face(self,tile,points,uv=None,flip=False):
        if len(points)<3:return
        key=tile
        if not key:return
        if uv is None and len(points)==4 and (V(points[0])-V(points[3])).length_squared<1e-14:
            points=points[:-1]
        if len(points)==3 and (V(points[1])-V(points[0])).cross(V(points[2])-V(points[0])).length_squared<1e-18:return
        self.keys.append(key)
        if uv is None:
            u=V(points[1])-V(points[0])
            v=V(points[-1])-V(points[0])
            w=u.cross(v)
            if w.length<1e-8:w=u.cross(V(points[len(points)//2])-V(points[0]))
            v=w.cross(u).normalized()
            u.normalize()
            uv=[(V(p).dot(u),V(p).dot(v)) for p in points]
        n=len(self.v)
        for p,tex in zip(points,uv):
            p=V(p)
            if self.warp:p=self.warp(p)
            if self.rotation is not None:p=self.rotation@p
            self.v.append(p+self.offset)
            self.uv.append(tex)
        f=tuple(range(n,n+len(points)))
        self.f.append(f[::-1] if flip else f)

    def mesh_for(self,kit,name):
        mesh=bpy.data.meshes.new(name)
        mesh.from_pydata(self.v,[],self.f)
        mesh.update()
        uv=mesh.uv_layers.new(name="Finish")
        uv.data.foreach_set("uv",array.array("f",(k for f in self.f for i in f for k in self.uv[i])))
        keys=list(dict.fromkeys(self.keys))
        for key in keys:mesh.materials.append(kit.materials[key])
        mesh.polygons.foreach_set('material_index',np.array([keys.index(key) for key in self.keys],dtype=np.int32))
        mesh.validate(verbose=True)
        return mesh

    def grid(self,key,rows,*,flip=False,wrap=False):
        for a,b in zip(rows,rows[1:]):
            for j in range(len(a) if wrap else len(a)-1):
                k=(j+1)%len(a)
                self.face(key,(a[j],a[k],b[k],b[j]),flip=flip)

    def shell(self,key,rows,caps=True,close=False,flip=False):
        self.grid(key,rows+[rows[0]] if close else rows,flip=flip,wrap=True)
        if caps and not close:
            self.face(key,rows[0],flip=not flip)
            self.face(key,rows[-1],flip=flip)

    def rod(self,key,a,b,r,n=10,end=None,caps=True):
        d=V(b)-V(a)
        if d.length<.00001:return
        u,v=basis(d)
        ring=[u*x+v*y for x,y in circle(n)]
        self.shell(key,[[V(c)+p*size for p in ring]for c,size in ((a,r),(b,end if end is not None else r))],caps)

    def beam(self,key,a,b,width,height,up=Z):
        u,v=basis(V(b)-V(a),up)
        u*=width*.5;v*=height*.5
        self.shell(key,[[V(c)+k for k in (-u-v,u-v,u+v,-u+v)]for c in (a,b)])

    def block(self,key,c,size,fillet=0,rot=None,segments=2):
        # A bevel with radiused vertical edges, rolled shoulders and planar end caps.
        rot=mat(rot) if rot is not None else Matrix.Identity(3)
        x,y,z=V(size)*.5
        r=min(fillet,x*.96,y*.96,z*.96)
        if not r:
            rings=[[(sx*x,sy*y,h)for sx,sy in ((1,1),(-1,1),(-1,-1),(1,-1))]for h in (-z,z)]
        else:
            rings=[]
            for sign in (-1,1):
                for t in steps(segments,0,.5*pi)[::sign]:
                    h=sign*(z-r+r*sin(t))
                    rr=r*max(.025,cos(t))
                    rings.append([(sx*(x-r)+rr*cos(a),sy*(y-r)+rr*sin(a),h)
                        for k,(sx,sy)in enumerate(((1,1),(-1,1),(-1,-1),(1,-1)))
                        for a in steps(segments,k*pi*.5,(k+1)*pi*.5)])
        self.shell(key,[[V(c)+rot@V(p) for p in row]for row in rings])

    def path(self,key,pts,r=.01,s=8,closed=False):
        ps=[]
        for p in pts:
            if not ps or (V(p)-ps[-1]).length>1e-6:ps.append(V(p))
        if len(ps)<2:return
        if len(ps)>2 and (ps[0]-ps[-1]).length<1e-5:
            closed=True;ps.pop()
        rows=[];u=None
        for j,c in enumerate(ps):
            a=ps[j-1] if j or closed else c
            b=ps[(j+1)%len(ps)] if j<len(ps)-1 or closed else c
            d=((c-a).normalized()+(b-c).normalized()).normalized()
            if u is None or abs(d.dot(u))>.993:u,v=basis(d)
            else:
                v=d.cross(u).normalized()
                u=v.cross(d)
            rows.append([c+(u*x+v*y)*r for x,y in circle(s)])
        self.shell(key,rows,caps=not closed,close=closed)
    def oval(self,tile,c,rad,n=16,s=8,rotation=None):
        rot=mat(rotation) if rotation else Matrix.Identity(3)
        rings=[]
        for i in range(s+1):
            t=pi*(i/s-.5)
            rings.append([V(c)+rot@V((rad[0]*cos(t)*cos(a*2*pi/n),rad[1]*cos(t)*sin(a*2*pi/n),rad[2]*sin(t))) for a in range(n)])
        self.shell(tile,rings,False)

    def label(self,key,center,right,up):
        p=V(center);u=V(right)*.5;v=V(up)*.5
        self.face(key,[p-u-v,p+u-v,p+u+v,p-u+v],[(0,0),(1,0),(1,1),(0,1)])

    def absorb(self,mesh,matrix,override=None):
        uv=mesh.uv_layers.active
        for f in mesh.polygons:
            key=override or mesh.materials[f.material_index].name
            self.face(key,[matrix@mesh.vertices[i].co for i in f.vertices],
                      [tuple(uv.data[j].uv) for j in f.loop_indices] if uv else None,
                      flip=matrix.to_3x3().determinant()<0)

def linear(s):
    v=int(s,16)/255
    return v/12.92 if v<=.04045 else ((v+.055)/1.055)**2.4

def world(v):return [float(v[0]),float(v[2]),float(v[1])]

def file_arg():
    return Path(sys.argv[sys.argv.index('--')+1]).resolve()

class Kit:
    def __init__(self,name):
        if not bpy.app.background:raise ValueError("Use a separate Blender process")
        bpy.ops.wm.read_factory_settings(use_empty=True)
        self.name=name
        self.materials={}
        self.objects=[]
        self.finishes=[]
        self.boxes=[]
        self.points=[]
        self.meta={}
        self.images={}
        self.finish_atlas=None
        DATA.mkdir(exist_ok=True,parents=True)
        ART.mkdir(exist_ok=True,parents=True)
        self.scene=bpy.context.scene

    def material(self,name,hexcolor,metal=0,smooth=.32,*,tex='',normal='',mask='',alpha=1,glow=0,scale=1,bump=1,two=True,clip=0):
        rgb=tuple(linear(hexcolor[i:i+2]) for i in (0,2,4))
        m=bpy.data.materials.new(name)
        m.use_nodes=True
        m.diffuse_color=(*rgb,alpha)
        nt=m.node_tree
        bs=next(n for n in nt.nodes if n.type=='BSDF_PRINCIPLED')
        bs.inputs['Base Color'].default_value=(*rgb,1)
        bs.inputs['Roughness'].default_value=1-smooth
        bs.inputs['Metallic'].default_value=metal
        if alpha<1: bs.inputs['Alpha'].default_value=alpha
        if glow:
            bs.inputs["Emission Color"].default_value=(*rgb,1)
            bs.inputs["Emission Strength"].default_value=min(4,glow*.02)
        if tex:
            path=ASSETS/tex
            assert path.exists(),path
            if tex not in self.images:self.images[tex]=bpy.data.images.load(str(path))
            t=nt.nodes.new("ShaderNodeTexImage")
            t.image=self.images[tex]
            nt.links.new(t.outputs['Color'],bs.inputs['Base Color'])
        self.materials[name]=m
        self.finishes.append(dict(name=name,color=hexcolor,metal=metal,smooth=smooth,alpha=alpha,
                                  glow=glow,scale=scale,bump=bump,two=two,clip=clip,tex=tex,normal=normal,mask=mask))
        return m

    def box(self,name,center,size,yaw=0):
        self.boxes.append(dict(key=name,c=world(center),s=world(size),yaw=-yaw))
    def point(self,name,p,yaw=0):
        self.points.append(dict(key=name,c=world(p),yaw=-yaw))

    def put(self,name,part,offset=(0,0,0),*,hidden=False,normal=True):
        mesh=part.mesh_for(self,name) if isinstance(part,Part) else part
        ob=bpy.data.objects.new(name,mesh)
        self.scene.collection.objects.link(ob)
        ob.location=offset
        ob.hide_set(hidden)
        ob.hide_render=hidden
        self.objects.append((name,ob))
        return ob

    def pack(self,mesh):
        mesh.calc_loop_triangles()
        verts=np.array([v.co[:] for v in mesh.vertices],np.float32)
        corners=len(mesh.loops)
        vi=np.empty(corners,dtype=np.int32)
        mesh.loops.foreach_get("vertex_index",vi)
        n=np.empty(corners*3,np.float32)
        mesh.corner_normals.foreach_get("vector",n)
        uv=np.empty(corners*2,np.float32)
        mesh.uv_layers.active.data.foreach_get("uv",uv)
        flat=np.column_stack((verts[vi][:,[0,2,1]],n.reshape(-1,3)[:,[0,2,1]],uv.reshape(-1,2))).astype("<f4")
        if not np.isfinite(flat).all():raise ValueError(mesh.name)
        length=len(mesh.loop_triangles)
        tc=np.empty(length*3,np.int32)
        mesh.loop_triangles.foreach_get("loops",tc)
        faces=tc.reshape(-1,3)[:,[0,2,1]]
        abc=flat[faces,:3]
        normal=np.cross(abc[:,1]-abc[:,0],abc[:,2]-abc[:,0])
        keep=np.einsum("ij,ij->i",normal,normal)>1e-18
        which=np.empty(length,np.int32)
        mesh.loop_triangles.foreach_get("material_index",which)
        streams={};slots=[]
        for index,m in enumerate(mesh.materials):
            group=faces[(which==index)&keep]
            if not len(group):continue
            name=m.name
            indices=group.ravel()
            if self.finish_atlas:
                name,tex=self.finish_atlas.translate(name,flat[indices,:3])
                if tex is not None:flat[indices,6:8]=tex
            streams.setdefault(name,[]).append(indices)
        if not streams:raise ValueError(mesh.name)
        arrays=[]
        for key,subsets in streams.items():
            idx=np.concatenate(subsets)
            slots.append((key,len(idx)))
            arrays.append(idx)
        used=np.concatenate(arrays)
        unique,ids=np.unique(flat[used],axis=0,return_inverse=True)
        idx=ids.reshape(-1).astype('<i4')
        return dict(vertices=len(unique),slots=[dict(name=n,count=c) for n,c in slots]),unique.tobytes()+idx.tobytes()

    def save(self,path):
        models=[]; chunks=[]
        for key,ob in self.objects:
            entry,data=self.pack(ob.data)
            entry['name']=key
            models.append(entry)
            chunks.append(data)
        meta=json.dumps(dict(materials=self.finishes,models=models,proxies=self.boxes,points=self.points),ensure_ascii=False,separators=(',',':')).encode('utf-8')
        target=DATA/(self.name+'.abqset')
        with target.open('wb') as f,gzip.GzipFile(filename='',fileobj=f,mode='wb',mtime=0,compresslevel=5) as z:
            z.write(b'BTK1')
            z.write(struct.pack('<I',len(meta)))
            z.write(meta)
            for data in chunks:z.write(data)
        bpy.ops.wm.save_as_mainfile(filepath=str(path),compress=True,relative_remap=False)
        print(f'{target} {len(models)} models, {sum(m["vertices"] for m in models)} vertices, {len(self.boxes)} proxies')
        for m in models[:20]:print(m['name'],sum(s['count'] for s in m['slots'])//3,'triangles',len(m['slots']),'slots')
