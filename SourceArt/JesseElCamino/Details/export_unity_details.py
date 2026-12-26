"""Export canonical Blender details to the measured Unity 6000.7 FBX convention.

Canonical source +X right, -Y front, +Z up. Actual Unity bake preserved X but
reversed longitudinal Z. Export packet only reflects Blender world Y. The
source .blend remains canonical, and reflected corner normals/UVs are checked.
"""
from pathlib import Path
import bpy
from mathutils import Matrix, Vector

def export_unity_details(filepath,objects):
    objects=list(objects)
    S=Matrix.Diagonal((1,-1,1,1)); S3=S.to_3x3()
    bpy.context.view_layer.update()
    world={o:o.matrix_world.copy() for o in objects}
    original_data={o:o.data for o in objects if o.type=="MESH"}
    copied=[]
    def depth(o):
        d=0
        while o.parent is not None:d+=1;o=o.parent
        return d
    ordered=sorted(objects,key=depth)
    def snapshot_uv(m):
        return {(layer.name,p.index,m.loops[i].vertex_index):tuple(layer.data[i].uv)
                for layer in m.uv_layers for p in m.polygons for i in p.loop_indices}
    try:
        for o,original in original_data.items():
            m=original.copy();copied.append(m);o.data=m
            olduv=snapshot_uv(m)
            oldnorm={(p.index,m.loops[i].vertex_index):m.corner_normals[i].vector.copy()
                     for p in m.polygons for i in p.loop_indices}
            m.transform(S);m.flip_normals();m.update()
            assert olduv==snapshot_uv(m),("UV reflection correspondence changed",o.name)
            newnorm=[None]*len(m.loops)
            for p in m.polygons:
                for i in p.loop_indices:
                    newnorm[i]=tuple((S3@oldnorm[(p.index,m.loops[i].vertex_index)]).normalized())
            m.normals_split_custom_set(newnorm);m.update()
            for p in m.polygons:
                for i in p.loop_indices:
                    assert m.corner_normals[i].vector.dot(Vector(newnorm[i]))>=.995,(o.name,"corner normal reflection")
        for o in ordered:
            o.matrix_world=S@world[o]@S;bpy.context.view_layer.update()
            assert max(abs(o.matrix_world[i][j]-(S@world[o]@S)[i][j]) for i in range(4) for j in range(4))<.0005,(o.name,"reflected transform")
            assert o.matrix_world.to_3x3().determinant()>0,(o.name,"negative determinant")
            assert max(abs(v-1) for v in o.matrix_world.to_scale())<.001,(o.name,"nonunit scale")
        bpy.ops.object.select_all(action="DESELECT")
        for o in objects:o.select_set(True)
        bpy.context.view_layer.objects.active=objects[0]
        bpy.ops.export_scene.fbx(filepath=str(filepath),use_selection=True,axis_forward="-Z",axis_up="Y",
            global_scale=1,apply_unit_scale=True,apply_scale_options="FBX_SCALE_ALL",
            object_types={"EMPTY","MESH"},use_mesh_modifiers=True,use_triangles=True,bake_anim=False,
            path_mode="RELATIVE",add_leaf_bones=False,mesh_smooth_type="FACE",use_custom_props=True)
        print("JEC Unity-reflected export",filepath, "objects",len(objects))
    finally:
        for o,m in original_data.items():o.data=m
        for o in ordered:
            o.matrix_world=world[o];bpy.context.view_layer.update()
        for m in copied:
            if not m.users:bpy.data.meshes.remove(m)

if __name__=="__main__":
    root=Path(__file__).parent
    bpy.ops.wm.open_mainfile(filepath=str(root/"ElCaminoDetails.blend"))
    export_unity_details(root/"ElCaminoDetails.fbx",bpy.data.collections["JEC_DetailAsset"].objects)
