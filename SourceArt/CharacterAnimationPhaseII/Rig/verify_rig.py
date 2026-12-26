"""Check source neutral geometry, topology, shape fidelity and actual evaluated Blender skinning.
No game scene or source asset is modified. Writes only the compact RigAudit.json beside the rig."""
from pathlib import Path
import math, json, hashlib, gzip,struct
import bpy, numpy as np
from mathutils import Quaternion, Vector
D=Path(__file__).resolve().parent;R=D.parents[2]
A=R/'Albuquerque/Assets/Actor'; total={}
def coords(o):
    a=np.empty((len(o.data.vertices),3),np.float32);o.data.vertices.foreach_get('co',a.ravel());return a
def hasharr(a):return hashlib.sha256(a.tobytes()).hexdigest()
def meshfacts(o):
    m=o.data;a=coords(o)
    indices=np.empty(len(m.loops),dtype=np.int32);m.loops.foreach_get('vertex_index',indices)
    edges=np.empty((len(m.edges),2),dtype=np.int32);m.edges.foreach_get('vertices',edges.ravel())
    mats=np.empty(len(m.polygons),dtype=np.int32);m.polygons.foreach_get('material_index',mats)
    uvs=[]
    for l in m.uv_layers:
        uv=np.empty((len(l.data),2),dtype=np.float32);l.data.foreach_get('uv',uv.ravel());uvs.append(hasharr(uv))
    return dict(pos=hasharr(a),loops=hasharr(indices),edges=hasharr(edges),materials=hasharr(mats),uv=uvs)
def evalmesh(o):
    eo=o.evaluated_get(bpy.context.evaluated_depsgraph_get());m=eo.to_mesh()
    a=np.empty((len(m.vertices),3),np.float32);m.vertices.foreach_get('co',a.ravel());eo.to_mesh_clear();return a
def report(obj,after,deflect=None):
    p=coords(obj);e=np.empty((len(obj.data.edges),2),np.int32);obj.data.edges.foreach_get('vertices',e.ravel())
    p0,p1=p[e[:,0]],p[e[:,1]];mid=(p0+p1)*.5
    lens=np.linalg.norm(p0-p1,axis=1);posed=np.linalg.norm(after[e[:,0]]-after[e[:,1]],axis=1);base=(lens>.0007)&(lens<.07)
    masks={'Rknee':(abs(mid[:,2]-.505)<.07)&(mid[:,0]<-.05),
           'Relbow':(abs(mid[:,2]-1.171)<.075)&(mid[:,0]<-.14),
           'Rshoulder':(abs(mid[:,2]-1.417)<.075)&(mid[:,0]<-.1)&(mid[:,0]>-.27),
           'lumbar':(mid[:,2]>1.05)&(mid[:,2]<1.32)&(abs(mid[:,0])<.16),
           'Rtoe':(mid[:,2]<.085)&(mid[:,1]<-.09)&(mid[:,0]<-.075)}
    res={}
    for key,sel in masks.items():
        ss=sel&base
        if ss.sum()<25:continue
        ratios=posed[ss]/lens[ss]
        res[key]={'edges':int(ss.sum()),'edge_length_ratio_p05_p50_p95':[round(float(t),4) for t in np.percentile(ratios,[5,50,95])]}
    return res
def groups(o):
    return [g.name for g in o.vertex_groups]
def shape_info(o):
    if not o.data.shape_keys:return {}
    return {s.name:len(s.data) for s in o.data.shape_keys.key_blocks}
def weight_invariants(o):
    count=0;worst=0;max_weights=0
    for v in o.data.vertices:
        ww=[g.weight for g in v.groups if g.weight>.00001]
        if not ww:count+=1;continue
        worst=max(worst,abs(sum(ww)-1));max_weights=max(max_weights,len(ww))
    return (count,round(worst,6),max_weights)
def actor(a,native):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    if native:bpy.ops.wm.open_mainfile(filepath=str(D/(a+'-PhaseII.blend')))
    else:bpy.ops.import_scene.fbx(filepath=str(A/(a+'.fbx')))
    ar=next(x for x in bpy.context.scene.objects if x.type=='ARMATURE')
    os={o.name:o for o in bpy.context.scene.objects if o.type=='MESH'}
    data={n:meshfacts(o) for n,o in os.items()}
    keys={n:shape_info(o) for n,o in os.items() if o.data.shape_keys}
    vg={n:groups(o) for n,o in os.items()}; inv={n:weight_invariants(o) for n,o in os.items()}
    deform={};neutral={}
    for n,o in os.items():
        dz=np.linalg.norm(evalmesh(o)-coords(o),axis=1)
        neutral[n]=round(float(dz.max()),8)
    def rotate(name,theta,axis):
        # Apply global-axis rotation around this actual rest pivot, through its own
        # local Blender basis; descendants/parent hierarchy still forward-evaluate.
        b=ar.pose.bones[name];q=b.bone.matrix_local.to_quaternion()
        b.rotation_mode='QUATERNION';b.rotation_quaternion=q.inverted()@Quaternion(Vector(axis),math.radians(theta))@q
    rotate('WW_KneeR',104,(1,0,0));rotate('WW_ElbowR',-92,(1,0,0))
    rotate('WW_ArmR',65,(0,1,0));rotate('WW_Spine',9,(1,0,0));rotate('WW_Chest',11,(0,0,1));rotate('WW_FootR',18,(1,0,0))
    if native:
        # Helpers are driven in the standalone player by the completed drivers.
        # Evaluate the corresponding matrices in the authoring space for this pose:
        cfg=json.loads((R/'Albuquerque/Assets/Interface/Resources/NM/AnatomyPhaseII.json').read_text(encoding='utf8'))
        bpy.context.view_layer.update()
        for b in cfg['bones']:
            kind=b['kind'];pb=ar.pose.bones[b['name']]
            if kind in ('digit','jaw'):continue
            if kind=='toe':rotate(b['name'],-6,(1,0,0));continue
            if not b['driver']:continue
            par=ar.pose.bones[b['parent']];drv=ar.pose.bones[b['driver']]
            pd=par.matrix.to_quaternion()@par.bone.matrix_local.to_quaternion().inverted()
            dd=drv.matrix.to_quaternion()@drv.bone.matrix_local.to_quaternion().inverted()
            target=pd.slerp(dd,b['blend'])
            if kind=='twist':
                axis=(drv.bone.head_local-par.bone.head_local).normalized()
                rel=pd.inverted()@dd
                v=axis*Vector((rel.x,rel.y,rel.z)).dot(axis);tw=Quaternion((rel.w,*v));tw.normalize();target=pd@Quaternion().slerp(tw,b['blend'])
            basis=pb.bone.matrix_local.to_quaternion()
            pb.rotation_mode='QUATERNION';pb.rotation_quaternion=basis.inverted()@pd.inverted()@target@basis
    bpy.context.view_layer.update()
    radii={}
    for part,bone,par in [('Tailoring' if a=='Walter' else 'JPJeans','WW_KneeR','WW_ThighR'),('Shirt body' if a=='Walter' else 'JP_SleeveR','WW_ElbowR','WW_ArmR')]:
        o=os[part];jo=ar.pose.bones[bone];pa=ar.pose.bones[par];rnd=coords(o)
        pivot=np.array(jo.bone.head_local); before=rnd-pivot
        sel=(rnd[:,0]<-.05)&(abs(before[:,2])<.015)&(abs(before[:,1])>.015)
        # Compare shell surface only, not aliased opposite-side cloth or the torso in the same mesh.
        sel&=(abs(before[:,0])<(.12 if 'Knee' in bone else .085))
        world_axis=(pa.matrix.to_quaternion()@pa.bone.matrix_local.to_quaternion().inverted())@Vector((1,0,0))
        axis=np.array(world_axis);actual=evalmesh(o)-np.array(jo.head)
        r0=np.linalg.norm(before[sel,1:],axis=1)
        rr=np.linalg.norm(actual[sel]-np.outer(actual[sel]@axis,axis),axis=1)/r0
        radii[bone]={'sample_count':int(sel.sum()),'median_retained_radius':round(float(np.median(rr)),4)}
    for n in ('Shirt body','Tailoring','JP_Tee','JPJeans','JP_SleeveR','JP_Zipfront'):
        if n in os:deform[n]=report(os[n],evalmesh(os[n]))
    for b in ar.pose.bones:b.rotation_quaternion.identity()
    bpy.context.view_layer.update();finger={}
    if native:
        hand=os['Tailoring' if a=='Walter' else 'JP_Hands']
        for side in ('R','L'):
            for d in ('Thumb','Index','Middle','Ring','Little'):
                group=hand.vertex_groups['DEF_'+d+'3'+side].index
                mask=np.array([any(g.group==group and g.weight>.35 for g in v.groups) for v in hand.data.vertices])
                if not mask.any():raise RuntimeError('unweighted distal digit '+d)
                for i,angle in [(1,18),(2,26),(3,12)]:rotate('DEF_'+d+str(i)+side,angle,(0,1,0))
                bpy.context.view_layer.update()
                delta=np.linalg.norm(evalmesh(hand)-coords(hand),axis=1)
                othermask=np.array([any(hand.vertex_groups[g.group].name.startswith('DEF_') and ('3'+side) in hand.vertex_groups[g.group].name and d not in hand.vertex_groups[g.group].name and g.weight>.85 for g in v.groups) for v in hand.data.vertices])
                finger[d+side]={'distal_vertices':int(mask.sum()),'tip_p95_displacement_mm':round(float(np.percentile(delta[mask],95))*1000,3),'other_fingertips_max_mm':round(float(delta[othermask].max())*1000,3)}
                for i in [1,2,3]:ar.pose.bones['DEF_'+d+str(i)+side].rotation_quaternion.identity()
    return dict(visual_bones=len(ar.data.bones),mesh_facts=data,neutral_evaluated_max_delta=neutral,keys=keys,groups=vg,weight_tests=inv,sample_extreme=deform,bent_envelope=radii,single_digit_isolation=finger)
for a in ('Walter','Jesse'):
    b=actor(a,False);p=actor(a,True)
    if b['mesh_facts']!=p['mesh_facts']:raise RuntimeError('neutral topology/UV changed '+a)
    for n,ss in b['keys'].items():
        if not set(ss).issubset(p['keys'][n]):raise RuntimeError('lost shape '+n)
    expected=14 if a=='Walter' else 6
    new_act=sum(sum(k.startswith('Act') for k in v) for v in p['keys'].values());assert new_act==expected,(a,new_act)
    assert max(p['neutral_evaluated_max_delta'].values())<.000008, ('non-neutral editable source',a,p['neutral_evaluated_max_delta'])
    bp=set(n for g in b['groups'].values() for n in g)
    total[a]={'source_visual_joint_count':b['visual_bones'],'expanded_visual_joint_count':p['visual_bones'],
              'unchanged_neutral_position_topology_uv_material_indices':len(p['mesh_facts']),'complete_acting_shapes':new_act,'previous_native_shape_counts':{k:len(v)-1 for k,v in b['keys'].items()},
              'neutral_evaluated_peak_m':max(p['neutral_evaluated_max_delta'].values()),'weights':p['weight_tests'],'old_weights':b['weight_tests'],
              'original_deep_flex_envelope':b['bent_envelope'],'final_deep_flex_envelope':p['bent_envelope'],'old_extreme_edge_strain':b['sample_extreme'],'new_extreme_edge_strain':p['sample_extreme'],'finger_checks':p['single_digit_isolation']}
    print('PHASE2_AUDIT',a,total[a]['expanded_visual_joint_count'],new_act,total[a]['neutral_evaluated_peak_m'],total[a]['finger_checks'])
(D/'RigAudit.json').write_text(json.dumps(total,indent=2,ensure_ascii=False),encoding='utf8')