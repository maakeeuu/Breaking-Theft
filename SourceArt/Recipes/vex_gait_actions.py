"""Blender 5.3: author reviewable, keyed locomotion studies on the original WW_ rig.
Input: GaitReferenceExport CSV from production C# gait math. Output: separate
Action library, never Walter.blend. No external or third-party animation.
This flat studio uses analytic IK. Contacts on live colliders, lower-limb warping,
items/aim, stairs, etc. are intentionally applied only in Unity's runtime pose.
"""
import bpy,csv,math,sys
from pathlib import Path
from itertools import groupby
from mathutils import Vector as V,Matrix,Quaternion
source=Path(__file__).resolve().parents[2]
inputs=sys.argv[sys.argv.index('--')+1:]
table=Path(inputs[0]); output=Path(inputs[1])
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene
with bpy.data.libraries.load(str(source/'SourceArt'/'Walter.blend')) as (a,b):
    b.objects=['WalterRig']
rig=b.objects[0]; sc.collection.objects.link(rig);rig.animation_data_clear()
bpy.context.view_layer.objects.active=rig; rig.select_set(True)
rig.show_in_front=True; rig.data.display_type='OCTAHEDRAL'
sc.render.fps=60; sc.frame_start=1;bpy.context.preferences.filepaths.save_version=0
bones=rig.pose.bones
R=lambda axis,angle:Quaternion(axis,math.radians(angle))
X=(1,0,0);Y=(0,1,0);Z=(0,0,1)
names=lambda i:bones['WW_'+i]
rest=lambda i:names(i).bone.head_local.copy()
def set_basis(k,absrot,parentrots):
    p=names(k); restq=p.bone.matrix_local.to_quaternion()
    inherited=parentrots.get(p.parent.name,Quaternion()) if p.parent else Quaternion()
    rel=restq.inverted() @ inherited.inverted() @ absrot @ restq
    if rel.dot(p.rotation_quaternion)<0:rel.negate()
    p.rotation_mode='QUATERNION';p.rotation_quaternion=rel
    parentrots[p.name]=absrot
    p.keyframe_insert(data_path='rotation_quaternion',frame=frame,group=p.name)
def ik(hip,U,D,target,pole):
    off=target-hip; a=U.length;b=D.length
    length=min(a+b-.001,max(abs(a-b)+.001,off.length));axis=off.normalized()
    d=(a*a-b*b+length*length)/(2*length)
    perp=(pole-axis*pole.dot(axis)).normalized()
    joint=axis*d+perp*math.sqrt(max(0,a*a-d*d))
    return U.rotation_difference(joint), D.rotation_difference(axis*length-joint)
clips=[]
with table.open(encoding='utf-8-sig',newline='') as f:
    for label,rows in groupby(csv.DictReader(f),lambda r:r['clip']):
        rows=list(rows)
        act=bpy.data.actions.new('VEX | '+label)
        act.use_fake_user=True
        act['source']='GroundLocomotion.GaitSample + original analytic WW_ rig study'
        act['gait']=label
        rig.animation_data_create();rig.animation_data.action=act
        for p in bones:p.matrix_basis=Matrix.Identity(4)
        for row in rows:
            vals={k:float(v) for k,v in row.items() if k!='clip'}
            frame=int(vals['frame'])+1
            if (frame-1)%2 and frame!=len(rows):continue
            u=vals['phase'];w=vals['weight'];run=vals['run'];sprint=vals['sprint']
            wave=math.cos(2*math.pi*u); sway=math.sin(2*math.pi*u)
            pitch=6.6*run+5.8*sprint+(8 if label=='Quiet' else 0)
            duty=vals['duty']
            pulse=lambda p:math.sin(math.pi*p/duty)**2 if p<duty else 0
            compress=max(pulse(u),pulse((u+.5)%1))
            dip=((.005+.043*wave*wave)*w)*(1-run)+(.012+(.048+.007*sprint)*compress)*run
            if label=='Quiet':dip+=.155
            hip_shift=V((.022*sway*w,0,-dip))
            targets={}
            origin=rest('Hips')
            for i,side in [('L','left'),('R','right')]:
                upper=rest('Thigh'+i); knee=rest('Knee'+i); ankle=rest('Foot'+i)
                along=vals[side+'Travel'];lift=vals[side+'Lift']
                s=1 if upper.x>0 else -1
                lateral=along*vals['dirX'];target=V((s*.093-lateral,-along*vals['dirZ'],ankle.z+lift))
                if vals['pivot']:target.y=-vals['pivot']*s*along*.62
                targets[i]=ankle.lerp(target,w)
                d=upper+hip_shift-targets[i];length=(knee-upper).length+(ankle-knee).length-.002
                foot_phase=(u+(0 if i=='L' else .5))%1
                if run and duty<foot_phase<1:
                    t=(foot_phase-duty)/(1-duty)
                    smooth=lambda v:(lambda z:z*z*(3-2*z))(min(1,max(0,v)))
                    reach=math.sqrt(max(0,(length-.007)**2-d.x*d.x-d.y*d.y))
                    extra=min(.15,max(0,d.z-reach))*smooth(t/.11)*smooth((1-t)/.125)*run*w
                    targets[i].z+=extra;d.z-=extra
                drop=max(0,d.z-math.sqrt(max(0,length**2-d.x**2-d.y**2)))
                hip_shift.z-=drop
            # The root track is a review guide only: Unity's CharacterController
            # is the sole root authority; this animation is not layered on it.
            rig.rotation_mode='XYZ'
            theta=(math.radians(90 if label=='PivotLeft90' else -180)*vals['frame']/(len(rows)-1)) if vals['pivot'] else 0
            rig.rotation_euler=(0,0,theta)
            rig.location=(-vals['dirX']*vals['rootZ'],-vals['dirZ']*vals['rootZ'],0)
            rig.keyframe_insert(data_path='rotation_euler',frame=frame,group='Preview root (not runtime motion)')
            rig.keyframe_insert(data_path='location',frame=frame,group='Preview root (not runtime motion)')
            absrots={};base=names('Hips')
            base.location=base.bone.matrix_local.to_3x3().inverted() @ hip_shift
            base.keyframe_insert(data_path='location',frame=frame,group=base.name)
            hipyaw=wave*w*(5.3+2.7*run+2.8*sprint)
            for name,q in [('Hips',R(Z,hipyaw)@R(X,pitch)),('Spine',R(Z,.17*hipyaw)@R(X,pitch)),
                ('Chest',R(Z,-hipyaw)@R(X,pitch)),('Neck',R(X,pitch*.45)),('Head',R(X,pitch*.18))]:
                set_basis(name,q,absrots)
            for i,sgn in [('L',1),('R',-1)]:
                upper=rest('Thigh'+i); knee=rest('Knee'+i); ankle=rest('Foot'+i)
                a,b=ik(upper+hip_shift,knee-upper,ankle-knee,targets[i],V((sgn*.12,-1,0)))
                set_basis('Thigh'+i,a,absrots);set_basis('Knee'+i,b,absrots);set_basis('Foot'+i,Quaternion(),absrots)
                arm=sgn*wave*w*(15+17*run+9*sprint)
                for name,angle in [('Arm',arm),('Elbow',arm-25*run-11*sprint),('Hand',arm-25*run-11*sprint)]:
                    set_basis(name+i,R(X,-angle),absrots)
        clips.append((act,len(rows)))
for area in bpy.context.screen.areas:
    if area.type=='VIEW_3D':
        area.spaces.active.region_3d.view_distance=3.0
        area.spaces.active.region_3d.view_location=(0,0,.9)
rig.animation_data.action=clips[0][0];sc.frame_end=clips[0][1];sc.frame_set(1)
bpy.ops.wm.save_as_mainfile(filepath=str(output),compress=True)
print('VEX authored gait studies:',[(a.name,n) for a,n in clips])
