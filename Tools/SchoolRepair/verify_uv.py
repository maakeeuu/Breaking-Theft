"""Compare authored FBX versus glTF UV payloads, accounting for the top-left glTF V convention."""
import argparse,json,struct,pathlib,zlib,collections,numpy as np
def fbxuv(p):
    f=p.open('rb');f.seek(23);ver=struct.unpack('<I',f.read(4))[0];fmt,sz=('<QQQB',25) if ver>=7500 else ('<IIIB',13)
    def header(): end,n,size,k=struct.unpack(fmt,f.read(sz));return end,n,size,f.read(k)
    def children(end):
        while f.tell()<end-sz:
            e,c,l,k=header()
            if e==0:break
            yield e,c,l,k;f.seek(e)
    def s():assert f.read(1)==b'S';n=struct.unpack('<I',f.read(4))[0];return f.read(n).split(b'\x00\x01')[0].decode('utf8')
    result={}
    while True:
        end,n,l,k=header()
        if not end:break
        if k==b'Objects':
            f.seek(l,1)
            for e,c,npb,k in children(end):
                if k!=b'Geometry':continue
                assert f.read(1)==b'L';f.read(8);name=s();s()
                for ee,cc,ll,kk in children(e):
                    if kk!=b'LayerElementUV':continue
                    f.seek(ll,1)
                    for e3,c3,l3,k3 in children(ee):
                        if k3==b'UV':
                            fmt0=f.read(1);cnt,comp,size=struct.unpack('<III',f.read(12));raw=f.read(size)
                            if comp:raw=zlib.decompress(raw)
                            result[name]=np.frombuffer(raw,'<f8' if fmt0==b'd' else '<f4').reshape(-1,2).copy()
                    break
        f.seek(end)
    return result
def run(glb,fbx):
    f=glb.open('rb');f.seek(12);size,_=struct.unpack('<I4s',f.read(8));d=json.loads(f.read(size));off=f.tell()+8
    fb=fbxuv(fbx);results=[];over=total=0
    for m in d['meshes']:
        if m['name'] not in fb:continue
        uv=fb[m['name']];gg=[]
        for prim in m['primitives']:
            a=d['accessors'][prim['attributes']['TEXCOORD_0']];v=d['bufferViews'][a['bufferView']];code=a['componentType'];t={5121:'u1',5123:'<u2',5126:'<f4'}[code];n=int(a['type'][-1]);stride=v.get('byteStride',np.dtype(t).itemsize*n);f.seek(off+v.get('byteOffset',0));buf=f.read(v['byteLength']);x=np.ndarray(shape=(a['count'],n),dtype=t,buffer=buf,offset=a.get('byteOffset',0),strides=(stride,np.dtype(t).itemsize));gg.append(x.astype(float)/({5121:255,5123:65535,5126:1}[code] if a.get('normalized') else 1))
        g=np.unique(np.rint(np.concatenate(gg)*1000).astype(np.int64),axis=0);u=np.unique(np.rint(uv*1000).astype(np.int64),axis=0);fuv=u.copy();fuv[:,1]=1000-u[:,1]
        # A neighboring quantization cell may hold the same real coordinate; test a high-precision tolerance too.
        hi=10000
        # Work with unsigned packed coordinates for fast vectorized membership on 2D quantized UVs.
        def pack(x):return (x[:,0].astype(np.uint64)<<np.uint64(32)) | (x[:,1].astype(np.uint64)&np.uint64(0xffffffff))
        gt=np.unique(np.rint(np.concatenate(gg)*hi).astype(np.int64),axis=0);ft=np.rint(uv*hi).astype(np.int64);ft[:,1]=hi-ft[:,1]
        keys=np.unique(pack(ft));rem=gt[~np.isin(pack(gt),keys)]
        for delta in ((-1,0),(1,0),(0,1),(0,-1),(-1,-1),(1,1),(-1,1),(1,-1)):
            if not len(rem):break
            rem=rem[~np.isin(pack(rem+delta),keys)]
        total+=len(gt);over+=len(rem)
        gs=set(map(tuple,g));ground=set(map(tuple,fuv));plain=set(map(tuple,u))
        score=len(ground&gs)/max(1,len(gs));nos=len(plain&gs)/max(1,len(gs));results.append((len(gs),score,nos,m['name']))
    print('high-precision UV coordinates inspected:',total,'outside 1 neighboring 1e-4 cell:',over);print('FBX UV meshes',len(fb),'GLB meshes matched',len(results))
    if results:
        correct=sum(n*s for n,s,z,k in results)/sum(a[0] for a in results);unflipped=sum(n*z for n,s,z,k in results)/sum(a[0] for a in results)
        print('UV coordinates (1e-3 grid) shared with FBX after glTF V inversion:',correct,'vs wrong unflipped:',unflipped)
        print('largest graphic UV sample:',[(n,round(s,3),round(z,3),k) for n,s,z,k in sorted(results,reverse=True)[:3]])
        print('lowest matches:',[(n,round(s,3),round(z,3),k) for n,s,z,k in sorted(results,key=lambda a:a[1])[:8]])
if __name__=='__main__':
    a=argparse.ArgumentParser();a.add_argument('glb',type=pathlib.Path);a.add_argument('fbx',type=pathlib.Path);args=a.parse_args();run(args.glb,args.fbx)
