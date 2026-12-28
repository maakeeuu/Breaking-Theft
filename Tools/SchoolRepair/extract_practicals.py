"""Write exact G15 scene-world photometry and independent geometry anchor points (glTF right-handed coordinates)."""
import argparse,json,struct,uuid,collections,pathlib,numpy as np
from math import degrees
def export(glb,project):
    with glb.open('rb') as f:f.seek(12);size,_=struct.unpack('<I4s',f.read(8));d=json.loads(f.read(size))
    nodes=d['nodes'];cache={}
    def trs(n):
        if 'matrix' in n:return np.array(n['matrix']).reshape(4,4).T
        x,y,z,w=n.get('rotation',[0,0,0,1]);r=np.array([[1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w)],[2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w)],[2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)]])
        a=np.eye(4);a[:3,:3]=r@np.diag(n.get('scale',[1,1,1]));a[:3,3]=n.get('translation',[0,0,0]);return a
    def visit(i,parent):
        a=parent@trs(nodes[i]);cache[i]=a
        for c in nodes[i].get('children',[]):visit(c,a)
    for i in d['scenes'][d.get('scene',0)]['nodes']:visit(i,np.eye(4))
    src=d['extensions']['KHR_lights_punctual']['lights'];rows=[];anchors=[];cnt=collections.Counter(n.get('name') for n in nodes)
    for i,n in enumerate(nodes):
        if i not in cache:continue
        w=cache[i];pos=w[:3,3].tolist()
        if 'KHR_lights_punctual' in n.get('extensions',{}):
            l=src[n['extensions']['KHR_lights_punctual']['light']]
            assert l['type'] in ('spot','point')
            row=dict(name=n['name'],zone=n['extras']['fixture_circuit'],pos=pos,direction=(-w[:3,2]/np.linalg.norm(w[:3,2])).tolist(),color=l.get('color',[1,1,1]),cd=l['intensity'],range=l['range'],spot=l['type']=='spot',outer=degrees(2*l.get('spot',{}).get('outerConeAngle',0)),inner=degrees(2*l.get('spot',{}).get('innerConeAngle',0)))
            rows.append(row)
        if 'mesh' in n and cnt[n['name']]==1 and np.linalg.norm(pos)>0.1:
            anchors.append(dict(name=n['name'],pos=pos))
    # Do not use absolute coordinates from source for placement without verifying the actual FBX axis/parity.
    # Limit file size; distribution includes several ancestries & elevations.
    import random
    random.Random(2201).shuffle(anchors);anchors=anchors[:180]
    assert len(rows)==112 and len(anchors)>=60
    out=project/'Assets/Editor/SchoolRestoration/G15Lights.json'
    out.write_text(json.dumps(dict(schema=1,fixtures=rows,anchors=anchors),indent=1,ensure_ascii=False)+'\n',encoding='utf8')
    uid=uuid.uuid5(uuid.NAMESPACE_URL,'urn:breaking-theft:school-g15:'+out.relative_to(project).as_posix()).hex
    pathlib.Path(str(out)+'.meta').write_text('fileFormatVersion: 2\nguid: '+uid+'\nTextScriptImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n',encoding='utf8')
    print('G15 practicals',len(rows),collections.Counter(x['zone'] for x in rows),'anchor ranges:',np.ptp([r['pos'] for r in anchors],axis=0))
if __name__=='__main__':
    a=argparse.ArgumentParser();a.add_argument('glb',type=pathlib.Path);a.add_argument('project',type=pathlib.Path,nargs='?',default=pathlib.Path(__file__).resolve().parents[2]/'Albuquerque');args=a.parse_args();export(args.glb,args.project)
