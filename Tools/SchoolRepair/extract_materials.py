"""Extract the approved G15 GLB's materials; never reads/writes source blend/FBX or source project.
Usage: py extract_materials.py Walter_White_School.glb [isolated Unity project]
"""
import argparse, hashlib, io, json, pathlib, re, struct, uuid
from collections import Counter
import numpy as np
from PIL import Image

def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('glb', type=pathlib.Path)
    parser.add_argument('project', type=pathlib.Path, nargs='?', default=pathlib.Path(__file__).resolve().parents[2]/'Albuquerque')
    args=parser.parse_args()
    root=args.project.resolve()
    assets=root/'Assets/Art/School/G15'
    textureDir=assets/'Textures'; materialDir=assets/'Materials'
    editor=root/'Assets/Editor/SchoolRestoration'; editor.mkdir(exist_ok=True,parents=True)
    for fd in [assets,textureDir,materialDir]: fd.mkdir(exist_ok=True,parents=True)
    def guid(p): return uuid.uuid5(uuid.NAMESPACE_URL,'urn:breaking-theft:school-g15:'+p.relative_to(root).as_posix()).hex
    def write(p,b):
        if not p.exists() or p.read_bytes()!=b: p.write_bytes(b)
    def store(p,s): write(p,s.encode('utf8'))
    def meta(p,body): store(pathlib.Path(str(p)+'.meta'),'fileFormatVersion: 2\nguid: '+guid(p)+'\n'+body)
    for fd in [editor,assets,textureDir,materialDir]:
        meta(fd,'folderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n')
    f=args.glb.open('rb')
    assert struct.unpack('<4sII',f.read(12))[0:2]==(b'glTF',2)
    size,t=struct.unpack('<I4s',f.read(8));assert t==b'JSON'
    d=json.loads(f.read(size));size,t=struct.unpack('<I4s',f.read(8));assert t==b'BIN\x00'
    off=f.tell(); records=[]; outputs={}; inputs=set()
    def data(i):
        b=d['bufferViews'][d['images'][i]['bufferView']]
        assert b['buffer']==0; f.seek(off+b.get('byteOffset',0));return f.read(b['byteLength'])
    def src(info):
        if not info:return None,None
        assert 'texCoord' not in info and 'extensions' not in info
        t=d['textures'][info['index']]; i=t['source'];inputs.add(i); sa=d['samplers'][t['sampler']]
        wx,wy=sa.get('wrapS',10497),sa.get('wrapT',10497)
        assert wx==wy and wx in (33071,10497)
        return i,wx==33071
    metaSeed=pathlib.Path(__file__).with_name('texture_template.meta.txt')
    mt=metaSeed.read_text(encoding='utf-8-sig')
    def tex(b,name,role,clamp,suffix):
        h=hashlib.sha256(b).hexdigest();key=(h,role,clamp)
        if key in outputs:return outputs[key]
        path=textureDir/(role+'_'+re.sub('[^A-Za-z0-9_-]+','_',name)[:54]+'_'+h[:10]+('_C' if clamp else '_R')+suffix)
        write(path,b)
        # Deterministic settings independently verified in Unity; retain alpha, use linear data maps.
        pmeta=re.sub(r'^guid: .*$', 'guid: '+guid(path),mt,flags=re.M)
        def field(k,v):
            nonlocal pmeta
            pmeta=re.sub(r'(?m)^(\s*'+k+r': )[^\r\n]*',lambda m:m[1]+str(v),pmeta)
        for k,v in {'enableMipMap':1,'sRGBTexture':int(role=='Color'),'textureType':1 if role=='Normal' else 0,'convertToNormalMap':0,'flipGreenChannel':0,'maxTextureSize':4096,'filterMode':2,'aniso':8,'wrapU':int(clamp),'wrapV':int(clamp),'wrapW':int(clamp),'nPOTScale':0,'alphaUsage':1,'alphaIsTransparency':0,'textureCompression':2,'compressionQuality':75,'overridden':0,'textureFormat':-1,'isReadable':0,'ignorePngGamma':1,'streamingMipmaps':0,'crunchedCompression':0,'mipMapsPreserveCoverage':0}.items():field(k,v)
        store(pathlib.Path(str(path)+'.meta'),pmeta); outputs[key]=path.relative_to(root).as_posix();return outputs[key]
    def direct(info,role):
        i,clamp=src(info)
        if i is None:return ''
        entry=d['images'][i];return tex(data(i),entry['name'],role,clamp,'.jpg' if entry['mimeType']=='image/jpeg' else '.png')
    def mask(m,pbr):
        i,clamp=src(pbr.get('metallicRoughnessTexture'));ao,ac=src(m.get('occlusionTexture'))
        if i is None and ao is None:return ''
        assert i is not None and (ao is None or ao==i and ac==clamp)
        rgb=np.asarray(Image.open(io.BytesIO(data(i))).convert('RGB'))
        out=np.empty((*rgb.shape[:2],4),np.uint8)
        out[:,:,0]=rgb[:,:,2];out[:,:,1]=rgb[:,:,0] if ao is not None else 255
        out[:,:,2]=255;out[:,:,3]=255-rgb[:,:,1]
        assert np.array_equal(255-out[:,:,3],rgb[:,:,1]) and np.array_equal(out[:,:,0],rgb[:,:,2])
        o=io.BytesIO();Image.fromarray(out).save(o,format='PNG',compress_level=2)
        return tex(o.getvalue(),d['images'][i]['name'],'Mask',clamp,'.png')
    for idx,m in enumerate(d['materials']):
        p=m['pbrMetallicRoughness'];ex=m.get('extensions',{});n=m['name'];slug=re.sub('[^A-Za-z0-9_-]+','_',n).strip('_')[:64];mat=(materialDir/('%03d_%s.mat'%(idx,slug)))
        emStrength=ex.get('KHR_materials_emissive_strength',{}).get('emissiveStrength',1)
        rec=dict(name=n,asset=mat.relative_to(root).as_posix(),baseColor=p.get('baseColorFactor',[1,1,1,1]),metal=p.get('metallicFactor',1),rough=p.get('roughnessFactor',1),normalScale=m.get('normalTexture',{}).get('scale',1),aoStrength=m.get('occlusionTexture',{}).get('strength',1),ao='occlusionTexture' in m,doubleSided=m.get('doubleSided',False),alpha=m.get('alphaMode','OPAQUE'),alphaCut=m.get('alphaCutoff',.5),emission=[x*emStrength for x in m.get('emissiveFactor',[0,0,0])],trans=ex.get('KHR_materials_transmission',{}).get('transmissionFactor',0),ior=ex.get('KHR_materials_ior',{}).get('ior',1.5),coat=ex.get('KHR_materials_clearcoat',{}).get('clearcoatFactor',0),spec=ex.get('KHR_materials_specular',{}).get('specularFactor',1),aniso=ex.get('KHR_materials_anisotropy',{}).get('anisotropyStrength',0),colorMap=direct(p.get('baseColorTexture'),'Color'),normalMap=direct(m.get('normalTexture'),'Normal'),maskMap=mask(m,p),emissiveMap=direct(m.get('emissiveTexture'),'Color'),vertexTint=n in {'stucco_sand | precast batch','stucco_rose | precast batch','PLZ | cast promenade concrete / cure and patina'})
        records.append(rec)
    assert len(records)==360 and len(set(m['name'] for m in records))==360
    assert len(inputs)==246
    p=editor/'G15Materials.json';store(p,json.dumps({'schema':1,'materials':records},ensure_ascii=False,indent=1)+'\n')
    meta(p,'TextScriptImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n')
    print('G15 source:',len(records),'materials,',len(inputs),'distinct source images,',len(outputs),'deduplicated Unity textures',dict(Counter(k[1] for k in outputs)))
    print('Bindings', {key:sum(bool(m[key]) for m in records) for key in ('colorMap','normalMap','maskMap','ao','emissiveMap','vertexTint')})
if __name__=='__main__':main()
