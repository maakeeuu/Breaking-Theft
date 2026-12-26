"""Read-only native FBX comparison of the two foliage density revisions."""
from pathlib import Path
import bpy,hashlib,numpy as np,json
src=Path(__file__).resolve().parent;repo=src.parents[1]
old=repo.parents[0]/'TestTemp/WalterTree_beforeRefine.fbx'
new=repo/'Albuquerque/Assets/Art/WalterExterior/Environment.fbx'
def packets(path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(path));bpy.context.view_layer.update()
    result={}
    for o in bpy.context.scene.objects:
        h=hashlib.sha256();h.update(np.asarray(o.matrix_world,dtype='<f4').tobytes())
        if o.type=='MESH':
            m=o.data;m.calc_loop_triangles()
            for sequence,key,n,dtype in [(m.vertices,'co',3,'<f4'),(m.loop_triangles,'vertices',3,'<i4'),(m.uv_layers.active.data,'uv',2,'<f4')]:
                a=np.empty((len(sequence),n),dtype=dtype);sequence.foreach_get(key,a.ravel());h.update(a.tobytes())
            h.update(str(tuple(mat.name for mat in m.materials)).encode())
        result[o.name]=h.hexdigest()
    return result
a=packets(old);b=packets(new)
assert a.keys()==b.keys()
changed=sorted(k for k in a if a[k]!=b[k])
expected=[k for k in a if k.startswith(('Leaves_WHX_TreeLeaf','GarageRightTallColumn_WHX_Hedge')) and not k.endswith('TallColumn_WHX_Hedge4')]
assert set(changed)==set(expected),(changed,expected)
report={'beforeSha256':hashlib.sha256(old.read_bytes()).hexdigest(),'afterSha256':hashlib.sha256(new.read_bytes()).hexdigest(),
        'objects':len(a),'changedOnlyApprovedLeafMeshes':changed,'unchangedObjects':len(a)-len(changed),'positionsTopologyUVMaterialTransformAllOtherObjectsIdentical':True}
(src/'FoliageRefineAudit.json').write_text(json.dumps(report,indent=2)+'\n',encoding='utf-8')
print(json.dumps(report,indent=2))
