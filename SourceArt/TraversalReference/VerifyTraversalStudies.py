# Blender-side check of the actual saved action, not just the generator math.
import bpy, json, csv, math
from pathlib import Path
from mathutils import Vector
ROOT=Path(__file__).resolve().parent
result=[]
for scene in bpy.data.scenes:
    bpy.context.window.scene=scene
    rig=next(o for o in scene.objects if o.type=='ARMATURE')
    rows=list(csv.DictReader((ROOT/(scene.name+'.csv')).open(encoding='utf-8')))
    h=2.05 if 'HighMount' in scene.name else .72
    depth=1.42 if 'HighMount' in scene.name else .24
    max_pose=0.;max_len=0.;max_contact=0.;penetrating=[];segment_count=0;bad_quat=0;prev={}
    for row in rows:
        frame=int(row['frame']);scene.frame_set(frame)
        bpy.context.view_layer.update()
        frame_bones=[]
        for pb in rig.pose.bones:
            head=rig.matrix_world@pb.head;tail=rig.matrix_world@pb.tail
            max_len=max(max_len,abs((tail-head).length-pb.bone.length))
            if pb.name+'.x' in row:
                expect=Vector(tuple(float(row[pb.name+'.'+a]) for a in ('x','y','z')))
                max_pose=max(max_pose,(head-expect).length)
            if pb.name in ('Hand.L','Hand.R'):
                flag='left_pin' if pb.name.endswith('L') else 'right_pin'
                if int(row[flag]):
                    sg=-1 if pb.name.endswith('L') else 1
                    target=Vector((sg*.205,-.035 if h>1 else .055,2.105 if h>1 else .805))
                    max_contact=max(max_contact,(head-target).length)
            q=pb.rotation_quaternion
            if pb.name in prev and q.dot(prev[pb.name])<-.01:bad_quat+=1
            prev[pb.name]=q.copy()
            if pb.name.startswith(('Hip.','Clavicle.','Hand.','Foot.')):continue
            # Deliberately only a centreline screening for the original study:
            # not mesh skin/cloth/physics collision QA and not a Unity result.
            for j in range(1,10):
                at=head.lerp(tail,j/10)
                if (abs(at.x)<.865 and .012<at.y<depth-.012 and .02<at.z<h-.012):
                    frame_bones.append(pb.name);segment_count+=1;break
        if frame_bones:penetrating.append({'frame':frame,'bones':frame_bones})
    r={'scene':scene.name,'verified_frames':len(rows),'max_saved_pose_head_error_m':max_pose,
       'max_saved_fixed_length_error_m':max_len,'max_saved_pin_error_m':max_contact,'antipodal_quaternion_transitions':bad_quat,
       'obstacle_centerline_intersection_frames':len(penetrating),'obstacle_centerline_intersection_segments':segment_count,
       'example_intersection_frames':penetrating[:12],
       'action':rig.animation_data.action.name if rig.animation_data and rig.animation_data.action else None,
       'timeline_markers':[m.name for m in scene.timeline_markers]}
    result.append(r)
print('BLENDER_RELOAD_VALIDATION',json.dumps(result,indent=2),flush=True)
(ROOT/'SavedStudyValidation.json').write_text(json.dumps(result,indent=2),encoding='utf-8')
