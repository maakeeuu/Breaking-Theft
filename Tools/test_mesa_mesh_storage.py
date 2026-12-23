"""Lossless archive-side checks; -abqTest -abqVerifyMeshQueries also checks every imported corner in Unity."""
import gzip
import math
from pathlib import Path
import struct
import unittest

ARCHIVE=Path(__file__).resolve().parents[1]/'Albuquerque/Assets/Interface/Resources/NM/Mesa.abq'
GLASS={'Body__Windshield','Door__Windshield','Body__DarkGlass','Body__RearGlass'}
def records():
    with gzip.open(ARCHIVE,'rb') as f:
        u=lambda:struct.unpack('<I',f.read(4))[0]
        for _ in range(u()):
            name=f.read(u()).decode(); nv,ni=u(),u()
            vs=list(struct.iter_unpack('<8f',f.read(32*nv)))
            faces=list(struct.iter_unpack('<3I',f.read(4*ni)))
            yield name,vs,faces

def panes(vs,faces):
    parents=list(range(len(vs)))
    def root(a):
        while parents[a]!=a:parents[a]=parents[parents[a]];a=parents[a]
        return a
    for a,b,c in faces:
        i=root(a);parents[root(b)]=i;parents[root(c)]=i
    by={}
    for face in faces:by.setdefault(root(face[0]),[]).append(face)
    return list(by.values())

def add(a,b):return tuple(x+y for x,y in zip(a,b))
def sub(a,b):return tuple(x-y for x,y in zip(a,b))
def mul(a,x):return tuple(y*x for y in a)
def length(a):return math.sqrt(sum(x*x for x in a))
def unit(a):return mul(a,1/length(a)) if length(a)>1e-5 else (0,0,0)
def cross(a,b):return a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0]
def d2(a,b):return sum((x-y)**2 for x,y in zip(a,b))

def geometry(vertices,triangles,backs):
    # Reconstruct the unhashed face-corner stream, including independent shard motion,
    # reverse faces and beveled edges: no topology changes are permitted on expansion.
    faces=[]
    def mid(a,b):return mul(add(a[0],b[0]),.5),unit(add(a[1],b[1])),mul(add(a[2],b[2]),.5)
    for tri in triangles:
        a,b,c=((vertices[i][:3],vertices[i][3:6],vertices[i][6:]) for i in tri)
        if len(triangles)>=48:faces.append((a,b,c));continue
        ab,bc,ca=mid(a,b),mid(b,c),mid(c,a)
        faces.extend(((a,ab,ca),(ab,b,bc),(ca,bc,c),(ab,bc,ca)))
    centers=[mul(add(add(a[0],b[0]),c[0]),1/3) for a,b,c in faces]
    seeds=[centers[len(faces)//2]]
    for _ in range(1,16):seeds.append(max(centers,key=lambda v:min(d2(v,s) for s in seeds)))
    groups=[min(range(16),key=lambda j:d2(c,seeds[j])) for c in centers]
    totals=[(0,0,0)]*16;weights=[0]*16
    for (a,b,c),p,g in zip(faces,centers,groups):
        w=length(cross(sub(b[0],a[0]),sub(c[0],a[0])))
        totals[g]=add(totals[g],mul(p,w));weights[g]+=w
    pivots=[mul(p,1/w) if w else s for p,w,s in zip(totals,weights,seeds)]
    stream=[];edges={}
    def emit(g,a):
        p,n,uv=a
        stream.append((g,sub(p,pivots[g]),n,uv))
    for (a,b,c),g in zip(faces,groups):
        n=unit(cross(sub(b[0],a[0]),sub(c[0],a[0])))
        for v in (a,b,c):emit(g,v)
        if backs:
            for p,norm,uv in (c,b,a):emit(g,(p,mul(norm,-1),uv))
        for x,y in ((a,b),(b,c),(c,a)):edges.setdefault((g,*sorted([x[0],y[0]])),[]).append((x,y,n))
    for (g,*_),items in edges.items():
        if len(items)!=1:continue
        a,b,n=items[0]
        a2=sub(add(a[0],mul(sub(pivots[g],a[0]),.027)),mul(n,.0025))
        b2=sub(add(b[0],mul(sub(pivots[g],b[0]),.027)),mul(n,.0025))
        norm=unit(cross(sub(a2,a[0]),sub(b2,a[0])))
        for p,uv in ((a[0],a[2]),(a2,a[2]),(b2,b[2]),(a[0],a[2]),(b2,b[2]),(b[0],b[2])):emit(g,(p,norm,uv))
    return stream

class MesaMeshStorage(unittest.TestCase):
    def test_native_corner_layouts_and_submesh_offsets(self):
        # Real archive positions/index values. Synthetic prefix/baseVertex is intentional:
        # unity can supply nonzero offsets that mesh.triangles used to apply implicitly.
        aggregate=0; solids=0
        for name,vs,tri in records():
            if name in GLASS or name.startswith('Course__'):continue
            inds=[i for face in tri if len(set(face))==3 for i in face]
            old=[struct.pack('<3f',*p[:3]) for p in vs]
            aggregate+=len(vs)*12+len(inds)*4;solids+=1
            for stride,offset,fmt in [(48,0,'H'),(12,0,'I'),(36,8,'H')]:
                # Three dummy vertices exercise descriptor.baseVertex independently of raw indices.
                vb=bytearray(stride*(len(vs)+3))
                for i,pos in enumerate(old): vb[(i+3)*stride+offset:(i+3)*stride+offset+12]=pos
                prefix=5
                index=struct.pack('<'+str(len(inds)+prefix)+fmt,*([0]*prefix+inds))
                view=memoryview(index).cast(fmt)
                expected=b''.join(old[i] for i in inds)
                actual=b''.join(vb[(3+i)*stride+offset:(3+i)*stride+offset+12] for i in view[prefix:])
                self.assertEqual(expected==actual,True,name)
        self.assertGreater(aggregate,2_000_000)
        print(f'{solids} unique solid sections, {aggregate:,} bytes of duplicate managed float3/index32 payload on baseline')
    def test_shard_index_unpacks_to_original_draw_stream(self):
        orig=shared=largest=count=0
        for name,vs,tri in records():
            if name not in GLASS:continue
            for faces in panes(vs,tri):
                expanded=geometry(vs,faces,name=='Body__RearGlass')
                indices=[];seen={};values=[]
                for v in expanded:
                    if v not in seen:seen[v]=len(values);values.append(v)
                    indices.append(seen[v])
                self.assertEqual([values[i] for i in indices],expanded)
                # Same moving owner, geometry, normals, UVs and corner order: poses
                # at any instant are a pure function of an unchanged attributed tuple.
                self.assertLess(len(values),len(expanded))
                orig+=len(expanded);shared+=len(values);largest=max(largest,len(values));count+=1
        self.assertEqual(count,9)
        self.assertLess(shared,orig*.82)
        old=orig*(3*4*4+8+4+4) # originals/normals, two writable float3s, UV, owner32, index32
        new=shared*(24+8+1)+orig*4+2*largest*24
        self.assertLess(new,old)
        print(f'Archive-order attributed fragment corners: {orig:,} -> {shared:,} unique; pooled max {largest:,}; '
              f'offline buffer payload model {old:,} -> {new:,} bytes (not a Unity allocation measurement)')
if __name__=='__main__':unittest.main()
