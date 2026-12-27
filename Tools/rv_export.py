"""Blender 5.3 -b --factory-startup --disable-autoexec Walter_White_RV_Rev2.blend --python-exit-code 1 --python Tools/rv_export.py
Export the user's packed coach to Unity. The input file is never saved.
"""
import bpy
import gzip
import json
import re
import struct
import uuid
import zlib
import numpy as np
from pathlib import Path
from collections import defaultdict

root=Path(__file__).resolve().parents[1]/'Albuquerque'/'Assets'
target=root/'Game/Resources/Rv'
target.mkdir(exist_ok=True)
# Unity coordinates. The original drawing's fore-aft centre is the midpoint of the bumpers.
pivots={
    'Shell':(0,0,0), 'Door':(1.247,1.524,1.828), 'Steering':(-.632,1.665,3.535),
    'FL':(-.990,.475,3.390), 'FR':(.990,.475,3.390),
    'RL':(-1.010,.475,-1.131), 'RR':(1.010,.475,-1.131)
}

def meta(path,kind=None):
    guid=uuid.uuid5(uuid.NAMESPACE_URL,'abq/coach/rev2/'+path.name).hex
    data=f'fileFormatVersion: 2\nguid: {guid}\n'
    if path.is_dir(): data+='folderAsset: yes\n'
    if kind:
        suffix={'c':'','n':'_Normal','m':'_Mask'}[kind]
        spec=(root/('Actor/JPAtlas'+suffix+'.png.meta')).read_text()
        spec=spec[spec.index('TextureImporter:'):]
        spec=re.sub(r'maxTextureSize: \d+', 'maxTextureSize: 4096',spec)
        spec=re.sub(r'textureCompression: \d+','textureCompression: 1',spec)
        if path.name.startswith('Palette'):
            spec=spec.replace('enableMipMap: 1','enableMipMap: 0').replace('filterMode: 1','filterMode: 0').replace('textureCompression: 1','textureCompression: 0')
        data+='\n'.join(line.rstrip() for line in spec.splitlines())+'\n'
    Path(str(path)+'.meta').write_text(data,encoding='utf-8',newline='\n')

def srgb(a):
    return np.where(a<=.0031308,12.92*a,1.055*np.maximum(0,a)**(1/2.4)-.055)

def png(name,pixels,kind):
    # Blender pixels have bottom-up row order. PNG stores top-down pixel rows.
    h,w,c=pixels.shape
    b=np.clip(np.rint(pixels[::-1]*255),0,255).astype('u1')
    b[:,1:]-=b[:,:-1].copy()
    def chunk(tag,body):
        return struct.pack('>I',len(body))+tag+body+struct.pack('>I',zlib.crc32(tag+body))
    rows=np.column_stack([np.ones(h,dtype='u1'),b.reshape(h,-1)])
    data=chunk(b'IHDR',struct.pack('>IIBBBBB',w,h,8,2 if c==3 else 6,0,0,0))
    data+=chunk(b'IDAT',zlib.compress(rows.tobytes(),5))+chunk(b'IEND',b'')
    p=target/(name+'.png')
    p.write_bytes(b'\x89PNG\r\n\x1a\n'+data)
    meta(p,kind)

usedTextures=set()
def tex(img,kind,orm=False,metal=0):
    # Repack only what is needed. Retain the full-resolution side livery.
    if not img:return ''
    name=img.name.split('.')[0]+'_'+kind
    if name in usedTextures:return name
    usedTextures.add(name)
    if kind=='c' and not img.name.startswith('RV_ABS'):
        data=img.packed_file.data
        assert data[:4]==b'\x89PNG',img.name
        p=target/(name+'.png')
        p.write_bytes(data)
        meta(p,kind)
        return name
    w,h=img.size
    a=np.empty(w*h*4,dtype=np.float32)
    img.pixels.foreach_get(a)
    a=a.reshape(h,w,4)
    if kind=='m':
        # The source ORM has AO in R, roughness in G and metal in B.
        # HDRP takes metal in R, AO in G, detail in B and smoothness in A.
        if orm:a=np.stack((a[:,:,2],a[:,:,0],np.zeros((h,w),'f'),1-a[:,:,1]),axis=2)
        else:a=np.stack((np.full((h,w),metal,'f'),np.ones((h,w),'f'),np.zeros((h,w),'f'),1-a[:,:,0]),axis=2)
    else:a=a[:,:,:3]
    limit=(1536 if name.startswith('RV_') else 1024) if kind!='m' else 1024
    while max(h,w)>limit and h%8==0 and w%8==0:
        a=a.reshape(h//2,2,w//2,2,-1).mean(axis=(1,3))
        w,h=w//2,h//2
    if kind=='n':
        v=a*2-1
        a=.5+.5*v/np.maximum(np.linalg.norm(v,axis=2,keepdims=True),.001)
    if kind=='c':a=srgb(a)
    png(name,a,kind)
    return name

swatches=[]
materials=[]
mappings={}
def material(m):
    if m.name in mappings:return mappings[m.name]
    n=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
    s=n.inputs
    uv=''
    def image(socket):
        nonlocal uv
        if not s[socket].links:return None
        node=s[socket].links[0].from_node
        if node.type in ('SEPARATE_COLOR','NORMAL_MAP'):node=node.inputs['Color'].links[0].from_node
        if node.inputs['Vector'].links:uv=node.inputs['Vector'].links[0].from_node.uv_map
        return node.image
    name=m.name
    base=image('Base Color')
    normal=image('Normal')
    rough=image('Roughness')
    metal=s['Metallic'].default_value
    smooth=1-s['Roughness'].default_value
    rgb=srgb(np.array(s['Base Color'].default_value[:3])).tolist()
    alpha=1.
    lighting=0
    if name.startswith('Glass /'):
        alpha=.33 if 'smoky' in name else .135
        if 'swept' in name:rgb=[.118,.16,.17]
        base=rough=None
    if name.startswith('Optics / pressed'):alpha=.18; lighting=1
    if name.startswith('Optics / aged silvered'):lighting=1
    if name.startswith('RV.Emissive.'):
        lighting=1 if '.Head.' in name else 2 if name.endswith('.Amber') else 3 if name.endswith('.Red') else 4 if '.Rear.' in name else 5 if '.Reverse.' in name else 6
        name='Lamp'+str(lighting)
    if not (base or normal or rough or lighting or alpha<1):
        slot=len(swatches)
        swatches.append((rgb,[metal,1,0,smooth]))
        colourMap='PaletteColor';mask='PaletteMask';metal=0;smooth=1
        sample=((slot%8+.5)/8,(slot//8+.5)/8)
        name='Enamel and textiles'
        rgb=[1,1,1]
    else:
        sample=None
        colourMap=tex(base,'c')
        mask=tex(rough,'m',s['Metallic'].is_linked,metal)
        if base:rgb=[1,1,1]
    if name not in [f['name'] for f in materials]:
        strength=s['Normal'].links[0].from_node.inputs[0].default_value if normal else 0
        materials.append(dict(name=name,r=rgb[0],g=rgb[1],b=rgb[2],a=alpha,
            color=colourMap,normal=tex(normal,'n'),mask=mask,
            metal=metal,smooth=smooth,strength=strength,lamp=lighting))
    index=next(i for i,f in enumerate(materials) if f['name']==name)
    mappings[m.name]=(index,uv,sample)
    return mappings[m.name]

def palette():
    assert len(swatches)<=64
    for i,name in enumerate(('PaletteColor','PaletteMask')):
        cells=np.zeros((8,8,3+i),dtype='f')
        for k,colour in enumerate(swatches):cells[k//8,k%8,:]=colour[i]
        png(name,np.repeat(np.repeat(cells,8,axis=0),8,axis=1),'m' if i else 'c')


# Collapse visible detail into mesh batches, while retaining the genuine pivots.
# Small fittings below 18 cm and the interior batches fade out separately at distance.
def part(o):
    if o in doorParts:return 'Door',0
    if o.name.startswith('Cab_20_'):return 'Steering',1
    if o.name.startswith(('FL_','FR_','RL_','RR_')):
        detail=any(key in o.name for key in ('Moldmark','Hub_Nuts','Interrupted_Tread','InnerDual_Tread','Brake_Drum'))
        return o.name[:2],int(detail)
    if o.name.startswith('Cab_'):return 'Shell',1
    if o.name.startswith(('RV','Entry')):return 'Shell',0
    if o.users_collection[0].name=='RV_Chassis':return 'Shell',2
    return 'Shell',int(max(o.dimensions)<.18 and 'lamp' not in o.name and 'Light' not in o.name)

def field(seq,key,n,t='f'):
    a=np.empty(len(seq)*n,dtype=t)
    seq.foreach_get(key,a)
    return a.reshape(-1,n)

def batches():
    dg=bpy.context.evaluated_depsgraph_get()
    groups=defaultdict(lambda:defaultdict(list))
    for src in bpy.data.objects:
        if src.type!='MESH' or src.hide_render: continue
        if src.name.startswith(('Cab_40_', 'Cab_50_', 'Cab_52_', 'Bay interior |')):continue
        obj=src.evaluated_get(dg)
        mesh=obj.data
        mtx=np.array(obj.matrix_world)
        matrix=mtx[[0,2,1],:3]
        p,tier=part(src)
        pos=field(mesh.vertices,'co',3)@matrix.T+(mtx[[0,2,1],3]-pivots[p])
        if not len(pos):continue
        ids=field(mesh.loops,'vertex_index',1,'i').flatten()
        normal=field(mesh.corner_normals,'vector',3)@np.linalg.inv(matrix)
        normal/=np.maximum(np.linalg.norm(normal,axis=1,keepdims=True),.0001)
        loopPos=pos[ids,:]
        triangles=field(mesh.loop_triangles,'loops',3,'i')
        if np.linalg.det(matrix)<0:triangles=triangles[:,[0,2,1]]
        matids=field(mesh.loop_triangles,'material_index',1,'i').ravel()
        for mat in np.unique(matids):
            materialID,uvName,sample=material(mesh.materials[mat])
            idx=triangles[matids==mat].ravel()
            values=np.empty((len(idx),8),dtype='<f4')
            values[:,:3]=loopPos[idx].round(5)
            values[:,3:6]=normal[idx].round(4)
            uvs=mesh.uv_layers.get(uvName) or mesh.uv_layers.active
            if sample:values[:,6:]=sample
            elif uvs:values[:,6:]=field(uvs.data,'uv',2)[idx].round(6)
            else:values[:,6:]=0
            assert np.isfinite(values).all(),src.name
            if materials[materialID]['lamp']:batch=(p,0)
            else:batch=(p,tier)
            groups[batch][materialID].append(values)
    return groups

def write():
    meta(target)
    groups=batches()
    palette()
    summary=target/'Finishes.json'
    summary.write_text(json.dumps({'finishes':materials},indent=2,ensure_ascii=False)+'\n',encoding='utf-8',newline='\n')
    meta(summary)
    geometry=target/'Bounder.bytes'
    total=0
    with gzip.GzipFile(filename=geometry,mode='wb',mtime=0,compresslevel=5) as f:
        f.write(struct.pack('<4si',b'RV02',len(groups)))
        for (p,tier),surfaces in sorted(groups.items()):
            v=[]
            indices=[]
            ranges=[]
            offset=0
            for mat,fragments in sorted(surfaces.items()):
                a=np.concatenate(fragments)
                # Reuse vertices only where split normals AND UVs agree.
                u,first,inv=np.unique(a.view('V32').ravel(),return_index=True,return_inverse=True)
                ordered=np.argsort(first)
                vertices=a[first[ordered]]
                idx=(np.argsort(ordered)[inv].reshape(-1,3)+offset).astype('<u4')
                idx=idx[(idx[:,0]!=idx[:,1])&(idx[:,0]!=idx[:,2])&(idx[:,1]!=idx[:,2])]
                if not len(idx):continue
                indices.append(idx)
                ranges.append((mat,idx.size))
                v.append(vertices)
                offset+=len(vertices)
            vertices=np.concatenate(v)
            idx=np.concatenate(indices)
            assert idx.max()<len(vertices)
            f.write(struct.pack('<ii3fiii',list(pivots).index(p),tier,*pivots[p],len(vertices),idx.size,len(ranges)))
            f.write(vertices.tobytes())
            f.write(idx.tobytes())
            for mat,n in ranges:f.write(struct.pack('<ii',mat,n))
            total+=len(idx)
            print(p,tier,'vertices',offset,'triangles',len(idx),'materials',len(ranges))
    meta(geometry)
    print(total,'triangles;',len(materials),'materials;',len(usedTextures)+2,'textures;',geometry.stat().st_size,'bytes of geometry')

if __name__ == '__main__':
    doorParts=set(bpy.data.objects['Door.Entry.R | forward hinge pivot'].children_recursive)
    write()
