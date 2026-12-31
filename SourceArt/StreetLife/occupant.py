from kiln import *
import bmesh

def polish(me,angle=38):
    bm=bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.remove_doubles(bm,verts=bm.verts[:],dist=.00008)
    for f in bm.faces:f.smooth=True
    for edge in bm.edges:
        edge.smooth=(edge.is_manifold and edge.calc_face_angle(0)<radians(angle)
                     and edge.link_faces[0].material_index==edge.link_faces[1].material_index)
    bm.normal_update()
    bm.to_mesh(me)
    bm.free()
    me.update()

# Articulated seated pose from the rig supplied with the project. Skin weights
# rotate around shoulder, elbow and wrist anchors, preserving the original face UV.
def seated(kit):
    with bpy.data.libraries.load(str(PROJECT/'SourceArt/NpcCharacters/Male/NPCMale.blend')) as (src,dst):
        dst.objects=[k for k in src.objects if k in ('NPM_01_Body','NPM_02_Head','NPM_03_Eye_R','NPM_03_Eye_L',
            'NPM_04_Hair_Fade_Base','NPM_06_Garment_Henley','NPCMale_Rig')]
    rig=next(o for o in dst.objects if o.type=='ARMATURE')
    rest={b.name:rig.matrix_world@b.head_local for b in rig.data.bones}
    operators={}
    for s,side in [(-1,'R'),(1,'L')]:
        shoulder,elbow,wrist=['WW_'+j+side for j in ('Arm','Elbow','Hand')]
        one,two,three=[rest[n] for n in (shoulder,elbow,wrist)]
        e=one+V((s*.063,-.117,-.229))
        w=e+V((-s*.074,-.25,.04))
        for name,a,b,c,d in ((shoulder,one,two,one,e),(elbow,two,three,e,w),(wrist,three,three+V((0,0,-.18)),w,w+V((-.04*s,-.09,.111)))):
            q=(b-a).rotation_difference(d-c)
            operators[name]=Matrix.Translation(c)@q.to_matrix().to_4x4()@Matrix.Translation(-a)
    driver=Part()
    for ob in dst.objects:
        if ob.type!='MESH':continue
        pos=[]
        me=ob.data
        for vert in me.vertices:
            world=ob.matrix_world@vert.co
            p=world.copy()
            for group in vert.groups:
                nm=ob.vertex_groups[group.group].name
                if nm in operators:p+=group.weight*((operators[nm]@world)-world)
            pos.append(V((p.x,p.y,(p.z-.915)*.912)))
        uv=me.uv_layers.active
        key='Skin' if 'Body' in ob.name or 'Head' in ob.name else 'Iris' if 'Eye' in ob.name else 'Shirt' if 'Garment' in ob.name else 'Belt'
        for face in me.polygons:
            pts=[pos[k] for k in face.vertices]
            if max(p.z for p in pts)<-.085:continue
            driver.face(key,pts,[tuple(uv.data[j].uv) for j in face.loop_indices])
    for s in (-1,1):
        driver.rod("Belt",(s*.019,-.108,.681),(s*.066,-.097,.684),.005,6)
    base=driver.mesh_for(kit,"Occupant")
    polish(base,55)
    ob=kit.put("Occupant",base,(-.423,.089,.605),hidden=True)
    mod=ob.modifiers.new("Under laminated glass","DECIMATE")
    mod.ratio=.42
    bpy.context.view_layer.objects.active=ob
    ob.hide_set(False)
    bpy.ops.object.modifier_apply(modifier=mod.name)
    ob.hide_set(True)
    ob.hide_render=True
    # Nose now faces +Y.
    ob.data.transform(Matrix.Rotation(pi,4,'Z'))
    return ob
