"""Audit and selectively cut legacy street vegetation from native WhiteHouse.abq.

Regenerate just old front recipe in Blender and match exact triangle position
signatures. No coordinate filtering through shared neighbor geometry.
Archive unchanged unless --apply and expected old target hashes all match.
"""
import bpy,sys,struct,gzip,json,hashlib,collections
from pathlib import Path
import numpy as np
from mathutils import Vector
src=Path(__file__).resolve().parent
repo=src.parents[1]
recipes=repo/'SourceArt/Recipes'
archive=repo/'Albuquerque/Assets/Art/WhiteHouse.abq'
# Safe rerun on an already patched working tree: preserve the original audited
# before/after record instead of producing a misleading second missing-face report.
audit=src/'LegacyArchiveAudit.json'
if audit.exists():
    previous=json.loads(audit.read_text(encoding='utf-8-sig'))
    with gzip.open(archive,'rb') as current:
        current_sha=hashlib.sha256(current.read()).hexdigest()
    if previous.get('exactSignatureMatch') and current_sha==previous.get('afterUncompressedSha256'):
        print('WALTER ARCHIVE: audited patch already applied; no writes')
        raise SystemExit(0)
# House helper definitions only; never execute the full house scene.
old_globals={'__file__':str(recipes/'house.py'),'__name__':'old_front_audit'}
text=(recipes/'house.py').read_text(encoding='utf-8-sig')
exec(compile(text[:text.index('# Sunken living room')],str(recipes/'house.py'),'exec'),old_globals)
old_globals['block']=lambda *args,**kwargs:None
old_globals['zone']='Street'
ext=(recipes/'exterior.py').read_text(encoding='utf-8-sig')
start=ext.index('def shoots(')
end=ext.index("zone='Crawl'",start)
exec(compile(ext[start:end],str(recipes/'exterior.py'),'exec'),old_globals)
front=(recipes/'front.py').read_text(encoding='utf-8-sig')
# Instrument group identity before each shrub, keeping exact geometry and RNG.
front=front.replace('        shrub(*params)',"        group('AuditShrub_'+str(params[0])); shrub(*params); flush()")
front=front.replace('    for i in range(18):\n        spray((10.18', "    group('AuditGarageColumn')\n    for i in range(18):\n        spray((10.18")
exec(compile(front,str(recipes/'front.py'),'exec'),old_globals)
old_globals['front']()
# The actual S1E4 sleeper retaining wall is weathered, not orange wood;
# reconstruct the exact old timber components and replace only those faces.
yard=(recipes/'yard.py').read_text(encoding='utf-8-sig')
yard=yard.replace('    for j in range(11):\n        x=-4.411+j*2.437', "    group('AuditTimberRetaining')\n    for j in range(11):\n        x=-4.411+j*2.437")
# The rear window shot shows clipped pairs with slender exposed stems; the
# present seven uniform objects fill the entire two-window line. Preserve
# separate nearby bushes and all other yard geometry with instrumented flushes.
yard=yard.replace('    for i in range(7):\n        x=4.046+i*.955',"""    group('AuditRearPrior')
    for k,(v,f) in batches.items():
        if f:geo(k,v,f,smooth=k not in ['YSand','YSeam','YPatio'])
    batches={k:([],[]) for k in batches}
    group('AuditRearWindowShrubs')
    for i in range(7):
        x=4.046+i*.955""")
yard=yard.replace("    collision('Window shrubs',6.855,7.482,6.648,.737,1.349)", """    collision('Window shrubs',6.855,7.482,6.648,.737,1.349)
    for k,(v,f) in batches.items():
        if f:geo(k,v,f,smooth=k not in ['YSand','YSeam','YPatio'])
    batches={k:([],[]) for k in batches}
    group('AuditRearRemaining')""")
# Restrict retaining identity to original log mat only; original group also
# contained the narrow side substrate but the old YSand surfaces are preserved.
old_globals['zone']='Backyard'
exec(compile(yard,str(recipes/'yard.py'),'exec'),old_globals)
old_globals['yard']()
bpy.context.view_layer.update()
dg=bpy.context.evaluated_depsgraph_get()
targets=('Front trees_','AuditShrub_-2.48_','AuditShrub_1.97_','AuditShrub_10.79_','AuditGarageColumn_','AuditTimberRetaining_YLog','AuditRearWindowShrubs_')
def tri_sign(v):
    # 10 micrometer fixed-point signature; canonical independent of index order and winding.
    q=np.round(v.astype(np.float32),5)
    q=np.rint(q*100000).astype(np.int32)
    return tuple(sorted(tuple(map(int,p)) for p in q))
def sigs(v,tri):
    return [tri_sign(v[t]) for t in tri]
remove=collections.defaultdict(collections.Counter)
for ob in bpy.context.scene.objects:
    if ob.type!='MESH' or not ob.name.startswith(targets):continue
    ev=ob.evaluated_get(dg);mesh=ev.to_mesh();mesh.calc_loop_triangles()
    v=np.empty((len(mesh.vertices),3),dtype=np.float32);mesh.vertices.foreach_get('co',v.ravel())
    A=np.array(ev.matrix_world,dtype=np.float32);v=v@A[:3,:3].T+A[:3,3]
    v=v[:,[0,2,1]]
    triangles=np.empty((len(mesh.loop_triangles),3),dtype=np.int32);mesh.loop_triangles.foreach_get('vertices',triangles.ravel())
    assert len(mesh.materials)==1
    key=('Backyard__' if ob.name.startswith(('AuditTimberRetaining','AuditRearWindowShrubs')) else 'Street__')+mesh.materials[0].name
    remove[key].update(sigs(v,triangles))
    ev.to_mesh_clear()
with gzip.open(archive,'rb') as f:raw=f.read()
header=struct.unpack_from('<i',raw,0)[0];offset=4
records=[];results={};ok=True
for i in range(header):
    old=offset;nk=struct.unpack_from('<i',raw,offset)[0];offset+=4
    k=raw[offset:offset+nk].decode('utf-8');offset+=nk
    nv,ni=struct.unpack_from('<ii',raw,offset);offset+=8
    verts=np.frombuffer(raw,dtype='<f4',count=nv*8,offset=offset).reshape(nv,8)
    offset+=nv*32
    inds=np.frombuffer(raw,dtype='<i4',count=ni,offset=offset).reshape(-1,3)
    offset+=ni*4
    packet=raw[old:offset]
    if k not in remove:
        records.append(packet);continue
    remaining=remove[k].copy()
    keep=np.ones(len(inds),dtype=bool)
    for n,s in enumerate(sigs(verts[:,:3].copy(),inds)):
        if remaining[s]>0:
            keep[n]=False;remaining[s]-=1
    missing=sum(remaining.values())
    result={'beforeVertices':nv,'beforeTriangles':ni//3,'expectedRemove':sum(remove[k].values()),
            'actualRemove':int((~keep).sum()),'missing':missing,'beforeSha256':hashlib.sha256(packet).hexdigest()}
    if missing:
        ok=False;results[k]=result;records.append(packet);continue
    kept=inds[keep].reshape(-1)
    used,inverse=np.unique(kept,return_inverse=True)
    if not len(used):
        result.update(fullRowRetainForRendererDisable=True)
        results[k]=result;records.append(packet);continue
    q=verts[used]
    new=struct.pack('<i',nk)+k.encode()+struct.pack('<ii',len(q),len(kept))+q.astype('<f4').tobytes()+inverse.astype('<i4').tobytes()
    result.update(afterVertices=len(q),afterTriangles=len(kept)//3,afterSha256=hashlib.sha256(new).hexdigest())
    if k=='Street__FtLeaf2':
        cells=np.searchsorted(np.array([-16.,6.8,20.]),q[:,0],side='right')
        tc=cells[inverse.reshape(-1,3)]
        assert np.all(tc[:,0]==tc[:,1]) and np.all(tc[:,0]==tc[:,2])
        result['splitCellTriangles']=[int((tc[:,0]==i).sum()) for i in range(4)]
        result['allRetainedVerticesReferenced']=len(np.unique(inverse))==len(q)
    results[k]=result;records.append(new)
assert offset==len(raw)
out=struct.pack('<i',len(records))+b''.join(records)
report={'exactSignatureMatch':ok,'keys':results,'allOtherRecordsByteIdentical':True,
        'beforeUncompressedSha256':hashlib.sha256(raw).hexdigest(),
        'afterUncompressedSha256':hashlib.sha256(out).hexdigest()}
print('WALTER ARCHIVE AUDIT',json.dumps(report,indent=2),flush=True)
(src/'LegacyArchiveAudit.json').write_text(json.dumps(report,indent=2)+'\n',encoding='utf-8')
if '--apply' in sys.argv:
    if not ok: raise RuntimeError('No archive change; exact legacy triangle match failed')
    tmp=archive.with_suffix('.abq.walternew')
    with gzip.GzipFile(tmp,'wb',compresslevel=5,mtime=0) as f:f.write(out)
    tmp.replace(archive)
else:
    print('audit only: no archive write')
