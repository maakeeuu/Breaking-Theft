"""Independent offline transfer audit. Verifies source image bytes/decoded mask pixels, serialized texture GUIDs and alpha settings."""
import argparse,collections,io,json,pathlib,re,struct,hashlib
import numpy as np
from PIL import Image
def run(glb,project,final=False):
    p=pathlib.Path(project); manifest=json.loads((p/'Assets/Editor/SchoolRestoration/G15Materials.json').read_text(encoding='utf8')); f=open(glb,'rb');f.seek(12);size,_=struct.unpack('<I4s',f.read(8));d=json.loads(f.read(size));off=f.tell()+8
    gs={m['name']:m for m in d['materials']};out={};checks=collections.Counter();texguids=set();matguids=set()
    def read(info):
        t=d['textures'][info['index']];i=d['images'][t['source']];v=d['bufferViews'][i['bufferView']];f.seek(off+v.get('byteOffset',0));return f.read(v['byteLength'])
    def guid(asset):
        return re.search(r'(?m)^guid: ([a-f0-9]{32})',pathlib.Path(str(asset)+'.meta').read_text(encoding='utf8'))[1]
    for r in manifest['materials']:
        g=gs[r['name']];pbr=g['pbrMetallicRoughness'];loc=p/r['asset']
        text=loc.read_text(encoding='utf8');matguids.add(guid(loc))
        for key,info in [('colorMap',pbr.get('baseColorTexture')),('normalMap',g.get('normalTexture')),('maskMap',pbr.get('metallicRoughnessTexture')),('emissiveMap',g.get('emissiveTexture'))]:
            if not info:assert not r[key];continue
            checks[key]+=1;asset=p/r[key];tid=guid(asset);texguids.add(tid)
            i='1' if r['vertexTint'] else '';slot={'colorMap':'_BaseColorMap'+i,'normalMap':'_NormalMap'+i,'maskMap':'_MaskMap'+i,'emissiveMap':'_EmissiveColorMap'}[key]
            assert re.search(r'(?m)^    - '+slot+r':\n\s+m_Texture: \{fileID: 2800000, guid: '+tid,text), (loc.name,slot)
            if final:
                mt=pathlib.Path(str(asset)+'.meta').read_text(encoding='utf8')
                assert re.search(r'(?m)^  alphaUsage: 1$',mt),asset.name
                assert re.search(r'(?m)^    sRGBTexture: '+str(int(key in ('colorMap','emissiveMap')))+'$',mt),asset.name
            raw=read(info)
            if key=='maskMap':
                src=np.array(Image.open(io.BytesIO(raw)).convert('RGB'));dst=np.array(Image.open(asset).convert('RGBA'));ao=g.get('occlusionTexture');assert src.shape[:2]==dst.shape[:2]
                # Independent expected sample from each entire source input, all channels checked on every pixel.
                assert np.array_equal(src[:,:,2],dst[:,:,0]);assert np.array_equal(src[:,:,1],255-dst[:,:,3]);assert np.all(dst[:,:,2]==255)
                if ao:assert ao['index']==info['index'] and np.array_equal(src[:,:,0],dst[:,:,1])
                else: assert np.all(dst[:,:,1]==255)
                checks['packedPixelChecks']+=src.shape[0]*src.shape[1]
            else:assert raw==asset.read_bytes(),asset
        if r['alpha']=='BLEND' or r['trans']>0:assert '_SURFACE_TYPE_TRANSPARENT' in text;checks['transparent']+=1
        if r['vertexTint']:assert '_LAYER_MASK_VERTEX_COLOR_MUL' in text;checks['panelPatina']+=1
    assert len(texguids)==246 and len(matguids)==360
    report={'sourceMaterials':len(gs),'nativeMaterials':len(matguids),'uniqueUnityTextures':len(texguids),'bindings':dict(checks),'sourcePayloadParity':True}
    if final:
        pref=(p/'Assets/Resources/Landmarks/WalterSchool.prefab').read_text(encoding='utf8')
        groups=re.findall(r'(?ms)^  m_Materials:\n((?:  - \{[^\n]*\}\n)+)',pref);slots=[]
        for group in groups:
            assert group.count('fileID: 2100000')==group.count('  - {'),group[:90];slots+=re.findall(r'guid: ([a-f0-9]{32})',group)
        assert len(slots)==4944 and set(slots)==matguids
        report.update(prefabRenderers=len(groups),exactPrefabSlots=len(slots),verifiedAlphaInputs=246)
    print(json.dumps(report,indent=2));return report
if __name__=='__main__':
    a=argparse.ArgumentParser();a.add_argument('glb',type=pathlib.Path);a.add_argument('project',type=pathlib.Path);a.add_argument('--final',action='store_true');a.add_argument('--report',type=pathlib.Path);args=a.parse_args();res=run(args.glb,args.project,args.final)
    if args.report:args.report.write_text(json.dumps(res,indent=2)+'\n',encoding='utf8')
