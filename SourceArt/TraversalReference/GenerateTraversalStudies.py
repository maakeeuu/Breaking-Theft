# Original editable traversal movement study, not game-extracted animation.
# Run: blender -b --python GenerateTraversalStudies.py
import bpy, math, json, os, csv
from mathutils import Vector, Matrix, Quaternion
from pathlib import Path
from statistics import mean

ROOT = Path(__file__).resolve().parent
FPS = 30
V = Vector
FWD=V((0,1,0)); UP=V((0,0,1)); X=V((1,0,0))
# Points use Blender metre coordinates: X lateral, +Y travel, Z up.
# Pose controls: p, hip_y, hip_z, torso pitch in degrees (+ forward),
# left/right wrist and ankle targets in Y,Z (metres), y coordinates relative to wall face.
# Hand target x is shoulder-width unless explicitly varied. Ankle targets x are ±.13.
LOW=[
(0.00,-.92,.93, 5, (-1.01,1.05),(-.78,1.00),(-1.04,.10),(-.71,.10)),
(.12,-.72,.87,13, (-.79,1.11),(-.42,1.04),(-.76,.10),(-.53,.20)),
(.22,-.48,.93,29, (-.05,.81),(-.15,1.22),(-.57,.14),(-.20,.46)),
(.30,-.31,1.00,66, (.055,.805),(-.11,1.33),(-.42,.34),(.03,.81)),
(.42,-.10,1.06,68, (.055,.805),(.19,1.38),(-.20,.63),(.28,.92)),
(.54,.01,.96,65, (.055,.805),(.47,1.33),(.02,.84),(.55,.65)),
(.62,.26,1.02,31, (.13,.89),(.67,1.25),(.25,.84),(.69,.38)),
(.73,.57,.97,12, (.32,1.10),(.82,1.15),(.39,.57),(.81,.13)),
(.81,.71,.88,15, (.49,1.03),(.93,1.00),(.60,.24),(.81,.10)),
(.92,.88,.92, 7, (.65,1.08),(.98,1.10),(.98,.10),(.82,.10)),
(1.0,1.02,.93, 5, (.91,1.06),(1.24,1.02),(1.13,.10),(.94,.15)),
]
HIGH=[
(0.00,-.84,.93, 4, (-.90,1.00),(-.78,1.04),(-.99,.10),(-.69,.10)),
(.10,-.62,.80,16, (-.54,1.23),(-.45,1.29),(-.68,.10),(-.55,.10)),
(.18,-.46,1.12,13, (-.13,1.77),(-.15,1.73),(-.55,.32),(-.28,.45)),
(.27,-.41,1.35, 9, (-.035,2.105),(-.035,2.105),(-.41,.63),(-.12,.91)),
(.35,-.37,1.40, 4, (-.035,2.105),(-.035,2.105),(-.37,.78),(-.105,1.13)),
(.44,-.30,1.56, 9, (-.035,2.105),(-.035,2.105),(-.23,.99),(-.105,1.30)),
(.52,-.30,1.78,17, (-.035,2.105),(-.035,2.105),(-.14,1.27),(-.105,1.49)),
(.60,-.23,1.94,36, (-.035,2.105),(-.035,2.105),(-.14,1.48),(-.20,1.79)),
(.64,-.15,2.00,44, (-.035,2.105),(.005,2.105),(-.145,1.59),(-.18,2.145)),
(.67,-.05,2.05,52, (-.035,2.105),(.16,2.105),(-.16,1.67),(.20,2.185)),
(.74,.16,2.26,43, (.10,2.14),(.32,2.12),(-.115,1.99),(.49,2.145)),
(.82,.42,2.54,25, (.37,2.30),(.52,2.42),(.22,2.18),(.49,2.145)),
(.90,.58,2.81,10, (.53,2.78),(.76,2.91),(.28,2.145),(.49,2.145)),
(1.0,.73,2.98, 3, (.60,3.04),(.92,3.07),(.56,2.145),(.87,2.145)),
]
PHASE_LOW=[(0,"Approach"),(.12,"Preparation"),(.22,"Takeoff"),(.30,"LeftHandContact"),(.42,"LeadingLegOver"),(.54,"TrailingLegOver"),(.62,"HandRelease"),(.81,"Landing"),(.92,"Recovery"),(1,"Complete")]
PHASE_HIGH=[(0,"Approach"),(.10,"Compression"),(.18,"Takeoff"),(.27,"BothHandsContact"),(.35,"Hang & load"),(.44,"PullUpBegin"),(.52,"Chest approaches lip"),(.60,"Weight transfer"),(.67,"Lead knee over"),(.74,"Lead foot support"),(.82,"TrailingLegOver"),(.90,"Recovery"),(1,"Complete")]

def sample(keys,p):
    if p<=0:return keys[0][1:]
    if p>=1:return keys[-1][1:]
    i=next(i for i in range(len(keys)-1) if p<=keys[i+1][0])
    a,b=keys[i],keys[i+1]; u=(p-a[0])/(b[0]-a[0])
    # non-copying, smooth zero acceleration at authored anchor values using
    # a gently eased interpolation; repeated fixed contacts stay exactly pinned.
    u=u*u*(3-2*u)
    return tuple(tuple(x+(y-x)*u for x,y in zip(va,vb)) if isinstance(va,tuple) else va+(vb-va)*u for va,vb in zip(a[1:],b[1:]))

def solve_limb(base, target, upper, lower, pole):
    d=target-base
    dist=d.length
    if dist<1e-8:d=UP.copy();dist=1e-8
    axis=d/dist
    effective=max(abs(upper-lower)+.004,min(dist,upper+lower-.004))
    endpoint=base+axis*effective
    bend=pole-axis*pole.dot(axis)
    if bend.length<.0001:bend=X-axis*X.dot(axis)
    if bend.length<.0001:bend=UP-axis*UP.dot(axis)
    bend.normalize()
    along=(upper*upper-lower*lower+effective*effective)/(2*effective)
    offset=math.sqrt(max(0,upper*upper-along*along))
    joint=base+axis*along+bend*offset
    return joint,endpoint,(endpoint-target).length

def material(name,col,metal=0):
    m=bpy.data.materials.new(name);m.diffuse_color=(*col,1)
    m.use_nodes=True;p=m.node_tree.nodes.get('Principled BSDF')
    if p:p.inputs['Base Color'].default_value=(*col,1);p.inputs['Metallic'].default_value=metal;p.inputs['Roughness'].default_value=.55
    return m

def select_scene(sc):
    bpy.context.window.scene=sc

def cube(name,loc,dimensions,mat):
    bpy.ops.mesh.primitive_cube_add(size=1,location=loc)
    ob=bpy.context.object;ob.name=name;ob.dimensions=dimensions
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    ob.data.materials.append(mat)
    bevel=ob.modifiers.new('Rounded edge','BEVEL');bevel.width=.018;bevel.segments=2
    ob.modifiers.new('Weighted normals','WEIGHTED_NORMAL')
    return ob

def segment_basis(a,b):
    # Local Y follows the segment, using a defined global lateral reference
    # so joint roll is stable and all scales remain exactly one.
    y=(b-a).normalized(); z= X.cross(y)
    if z.length<.01:z=UP.cross(y)
    z.normalize();x=y.cross(z).normalized()
    m=Matrix((x,y,z)).transposed().to_4x4();m.translation=a
    return m

def rest_spec(scale):
    # No imported skeleton or animation. Original proxy bones based on generic
    # adult anthropometry; dimensions chosen by author, not scans of the actors.
    H=.93*scale; q={
    'Pelvis':(V((0,0,H)),V((0,0,H+.12*scale)),None),
    'Spine':(V((0,0,H+.12*scale)),V((0,0,H+.30*scale)),'Pelvis'),
    'Chest':(V((0,0,H+.30*scale)),V((0,0,H+.49*scale)),'Spine'),
    'Neck':(V((0,0,H+.49*scale)),V((0,0,H+.61*scale)),'Chest'),
    'Head':(V((0,0,H+.61*scale)),V((0,0,H+.81*scale)),'Neck')}
    for side,sgn in [('L',-1),('R',1)]:
        sh=V((sgn*.205*scale,0,H+.49*scale)); hip=V((sgn*.122*scale,0,H))
        elbow=sh+V((sgn*.32*scale,0,0));wrist=elbow+V((sgn*.285*scale,0,0))
        knee=hip+V((0,0,-.44*scale));ankle=knee+V((0,0,-.43*scale))
        q['Clavicle.'+side]=(V((0,0,H+.49*scale)),sh,'Chest')
        q['UpperArm.'+side]=(sh,elbow,'Clavicle.'+side)
        q['Forearm.'+side]=(elbow,wrist,'UpperArm.'+side)
        q['Hand.'+side]=(wrist,wrist+V((sgn*.12*scale,0,0)),'Forearm.'+side)
        q['Hip.'+side]=(V((0,0,H)),hip,'Pelvis')
        q['Thigh.'+side]=(hip,knee,'Hip.'+side)
        q['Shin.'+side]=(knee,ankle,'Thigh.'+side)
        q['Foot.'+side]=(ankle,ankle+V((0,.18*scale,0)),'Shin.'+side)
    return q

def build_proxy(name,scale,body_col,mat_arm,mat_contact):
    spec=rest_spec(scale)
    ar=bpy.data.armatures.new(name+' Skeleton');rig=bpy.data.objects.new(name,ar)
    bpy.context.scene.collection.objects.link(rig);rig.show_in_front=True
    bpy.context.view_layer.objects.active=rig;rig.select_set(True);bpy.ops.object.mode_set(mode='EDIT')
    for n,(a,b,par) in spec.items():
        bn=ar.edit_bones.new(n);bn.head=a;bn.tail=b
        if par:bn.parent=ar.edit_bones[par]
        # All joints have real offsets (the clavicles and hip connectors are explicit).
        bn.use_connect=False
    bpy.ops.object.mode_set(mode='OBJECT');ar.display_type='OCTAHEDRAL'
    for n,(a,b,par) in spec.items():
        ln=(b-a).length;mid=(a+b)*.5
        if n.startswith('Hip.') or n.startswith('Clavicle.'):continue
        sizes={
            'Pelvis':(.19,.13,ln*.65),'Spine':(.145,.105,ln*.75),'Chest':(.235,.115,ln*.84),
            'Neck':(.073,.073,ln*.72),'Head':(.106,.105,ln*.67),
            'UpperArm':(.065,.065,ln*.59),'Forearm':(.051,.051,ln*.58),
            'Hand':(.056,.026,ln*.55),'Thigh':(.10,.091,ln*.58),
            'Shin':(.065,.058,ln*.59),'Foot':(.061,.045,ln*.67)
        }
        typ=n.split('.')[0];r1,r2,rz=sizes[typ]
        bpy.ops.mesh.primitive_uv_sphere_add(segments=16,ring_count=10,location=mid)
        ob=bpy.context.object;ob.name=name+' / '+n;ob.rotation_euler=V((0,0,1)).rotation_difference((b-a).normalized()).to_euler()
        ob.scale=(r1*scale,r2*scale,rz)
        bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
        for pol in ob.data.polygons:pol.use_smooth=True
        ob.data.materials.append(mat_contact if typ in ('Hand','Foot') else mat_arm if typ in ('UpperArm','Forearm','Thigh','Shin') else body_col)
        vg=ob.vertex_groups.new(name=n);vg.add(list(range(len(ob.data.vertices))),1,'REPLACE')
        mod=ob.modifiers.new('Fixed-length skeletal proxy','ARMATURE');mod.object=rig
        # Hide control mesh from selection unless explicitly unlocked.
        ob.hide_select=True
    return rig,spec

def pose_world(keys,p,spec,scale,hero):
    hy,hz,pitch,lhand,rhand,lank,rank=sample(keys,p)
    # Jesse's deliberately small, authored asymmetry is confined to the free
    # limb/hip roll. Contact anchors remain identical to Walter.
    weight = 1 if hero=='Walter' else .82
    roll = math.sin(p*math.pi)*(.024 if hero=='Walter' else .048)
    hip=V((roll,hy,hz+(scale-1)*.88))
    rad=math.radians(pitch*(1.04 if hero=='Walter' else .96))
    spine=V((0,math.sin(rad*.72),math.cos(rad*.72)))
    torso=V((0,math.sin(rad),math.cos(rad)))
    neck=V((0,math.sin(rad*.58),math.cos(rad*.58)))
    world={}
    def seg(n,a,b):world[n]=(a,b);return b
    a=seg('Pelvis',hip,hip+spine*.12*scale)
    a=seg('Spine',a,a+spine*.18*scale)
    chest=seg('Chest',a,a+torso*.19*scale)
    neckend=seg('Neck',chest,chest+neck*.12*scale)
    seg('Head',neckend,neckend+UP*.20*scale)
    errors={}
    for side,sgn,wrist_yz,ankle_yz in [('L',-1,lhand,lank),('R',1,rhand,rank)]:
        # Lateral shoulder and hip offsets remain fixed length. Subtle tilt of
        # shoulder line gives weight transfer without stretching the rig.
        shoulder_axis=V((sgn,0,sgn*roll*.78)).normalized()
        shoulder=chest+shoulder_axis*.205*scale
        seg('Clavicle.'+side,chest,shoulder)
        wrist_target=V((sgn*.205,wrist_yz[0],wrist_yz[1]))

        # High-edge grip reaches with the wrist outside the wall and hand pad
        # over the lip; a rearward elbow pole prevents crossing the front face.
        if keys is HIGH and .18<=p<=.60:
            arm_pole=V((sgn*.35,-.96,-.12))
        elif keys is HIGH and .60<p<=.76:
            arm_pole=V((sgn*.52,-.30,.65))
        else:
            arm_pole=V((sgn*.78,-.20,-.52))
        elbow,wrist,err=solve_limb(shoulder,wrist_target,.32*scale,.285*scale,arm_pole)
        seg('UpperArm.'+side,shoulder,elbow);seg('Forearm.'+side,elbow,wrist)
        # During grip the hand axis lies in the obstacle's top tangent.
        seg('Hand.'+side,wrist,wrist+FWD*.12*scale)
        legbase=hip+V((sgn*.122*scale,0,0));seg('Hip.'+side,hip,legbase)
        ankle_target=V((sgn*.125,ankle_yz[0],ankle_yz[1]))

        # Braced feet at the near vertical face must bend knees out from the
        # wall, not into it. During turn-over bias the knee upward and lateral.
        is_high=keys is HIGH
        brace=is_high and p>=.22 and ankle_target.z<2.10 and ankle_target.y<0
        if brace:
            transition=max(0,min(1,(ankle_target.z-2.03)/.11))
            transition=transition*transition*(3-2*transition)
            pole=V((sgn*.55,-.89,.16)).lerp(V((sgn*.35,.05,.97)),transition)
        elif (is_high and .60<=p<=.86) or (not is_high and .30<=p<=.67):
            pole=V((sgn*.35,.05,.97))
        else:
            pole=V((sgn*.20,.95,.02))
        knee,ankle,er2=solve_limb(legbase,ankle_target,.44*scale,.43*scale,pole)
        seg('Thigh.'+side,legbase,knee);seg('Shin.'+side,knee,ankle)
        # Neutral forward foot tangent; no scale change in the airborne pose.
        seg('Foot.'+side,ankle,ankle+(UP if brace else FWD)*.18*scale)
        errors[side+'Hand']=err;errors[side+'Foot']=er2
    return world,errors

def key_pose(rig,spec,world,frame):
    matrices={}
    for n,(a,b) in world.items():
        M=segment_basis(a,b);matrices[n]=M
        pb=rig.pose.bones[n];rest=pb.bone.matrix_local
        if pb.parent:
            # Convert from the author world target to editable parent-relative
            # FK local transforms. Every world-space segment is fixed length.
            local=rest.inverted() @ pb.parent.bone.matrix_local @ matrices[pb.parent.name].inverted() @ M
        else: local=rest.inverted()@M
        pb.matrix_basis=local
        pb.rotation_mode='QUATERNION'
        pb.keyframe_insert('location',frame=frame,group=n)
        pb.keyframe_insert('rotation_quaternion',frame=frame,group=n)
        # scale is deliberately not animated.
    return matrices

def place_camera(sc,name,loc,target,ortho):
    data=bpy.data.cameras.new(name);obj=bpy.data.objects.new(name,data);sc.collection.objects.link(obj)
    obj.location=loc;obj.rotation_euler=(V(target)-obj.location).to_track_quat('-Z','Y').to_euler()
    data.type='ORTHO';data.ortho_scale=ortho;sc.camera=obj

def light(sc,name,loc,power,size,target):
    da=bpy.data.lights.new(name,'AREA');obj=bpy.data.objects.new(name,da);sc.collection.objects.link(obj)
    obj.location=loc;obj.rotation_euler=(V(target)-obj.location).to_track_quat('-Z','Y').to_euler();da.energy=power;da.shape='DISK';da.size=size

def scene_study(hero,is_high):
    name=hero+'_'+('HighMount' if is_high else 'LowVault')
    sc=bpy.data.scenes.new(name);select_scene(sc)
    sc.frame_start=1;sc.render.fps=FPS
    duration=(2.88 if hero=='Walter' else 2.45) if is_high else (.98 if hero=='Walter' else .82)
    last=round(duration*FPS)+1;sc.frame_end=last
    floor_mat=material(name+' Floor',(.13,.15,.17))
    wall_mat=material(name+' Obstacle',(.30,.34,.38)); trim=material(name+' Marked lip',(.10,.58,.64),.25)
    body=material(name+' body',(.44,.55,.69) if hero=='Walter' else (.55,.32,.28))
    arm=material(name+' limbs',(.77,.74,.66));contact=material(name+' contacts',(.97,.55,.14))
    cube(name+' floor',(0,.2,-.07),(6.0,5.6,.14),floor_mat)
    h=2.05 if is_high else .72;dep=1.42 if is_high else .24
    cube(name+' obstacle',(0,dep*.5,h*.5),(1.75,dep,h),wall_mat)
    cube(name+' near edge',(0,.012,h+.009),(1.75,.024,.018),trim)
    cube(name+' far edge',(0,dep-.012,h+.009),(1.75,.024,.018),trim)
    # Each grip marker is visible and static, clearly distinguishing the
    # designed surface contact from the animated articulated proxy.
    for sgn in [-1,1]:
        bpy.ops.mesh.primitive_uv_sphere_add(segments=12,ring_count=8,radius=.026,location=(sgn*.205,.025 if is_high else .115,h+.024))
        bpy.context.object.name=name+' authored hand-contact reference';bpy.context.object.data.materials.append(trim)
    # Rig-specific stylistic proportions (the editable control proxy is not a
    # replica or exact retarget of the game's character skeleton).
    scale=1 if hero=='Walter' else 1.025
    rig,spec=build_proxy(name,scale,body,arm,contact)
    rig['study']='Original generic adult movement proxy, NOT runtime mocap or imported GTA assets'
    rig['hero_feel']='cautious heavier transfer' if hero=='Walter' else 'more energetic controlled transfer'
    keys=HIGH if is_high else LOW; phases=PHASE_HIGH if is_high else PHASE_LOW
    allrows=[];prev_quat={}
    for f in range(1,last+1):
        p=(f-1)/(last-1);world,err=pose_world(keys,p,spec,scale,hero)
        key_pose(rig,spec,world,f)
        # Correct antipodal quaternion discontinuity (q and -q equivalent).
        for pb in rig.pose.bones:
            q=pb.rotation_quaternion.copy()
            if pb.name in prev_quat and q.dot(prev_quat[pb.name])<0:
                q.negate();pb.rotation_quaternion=q;pb.keyframe_insert('rotation_quaternion',frame=f,group=pb.name)
            prev_quat[pb.name]=q
        row={'frame':f,'normalized':p,'time_s':(f-1)/FPS}
        for n in ('Pelvis','Chest','Hand.L','Hand.R','Foot.L','Foot.R','Forearm.L','Forearm.R','Thigh.L','Thigh.R'):
            pos=world[n][0];row.update({n+'.x':pos.x,n+'.y':pos.y,n+'.z':pos.z})
        for k,v in err.items():row[k+'_requested_target_error_m']=v
        # Anchor residual (only recorded in intervals when grip is explicitly pinned).
        pinL=(.27<=p<=.60) if is_high else (.30<=p<=.54)
        pinR=(.27<=p<=.60) if is_high else False
        row['left_pin']=int(pinL);row['right_pin']=int(pinR)
        row['left_pin_error_m']=(world['Hand.L'][0]-V((-.205,-.035 if is_high else .055,2.105 if is_high else .805))).length if pinL else ''
        row['right_pin_error_m']=(world['Hand.R'][0]-V((.205,-.035,2.105))).length if pinR else ''
        # Segment length validation, not collision/skin test.
        row['limb_length_error_m']=max(abs((b-a).length-(spec[n][1]-spec[n][0]).length) for n,(a,b) in world.items())
        allrows.append(row)
    if rig.animation_data and rig.animation_data.action:rig.animation_data.action.name=name+' | original authored FK curve study'
    for p,label in phases:sc.timeline_markers.new(label,frame=round(p*(last-1))+1)
    with (ROOT/(name+'.csv')).open('w',newline='',encoding='utf-8') as file:
        w=csv.DictWriter(file,fieldnames=list(allrows[0]));w.writeheader();w.writerows(allrows)
    # Matte studio setup for visual judgment. Keep render fast.
    w=bpy.data.worlds.new(name+' World');w.color=(.10,.10,.10);sc.world=w
    sc.render.engine='BLENDER_EEVEE';sc.render.resolution_x=720;sc.render.resolution_y=480;sc.render.resolution_percentage=100
    sc.render.image_settings.file_format='PNG';sc.render.film_transparent=False
    sc.view_settings.view_transform='AgX'
    place_camera(sc,name+' side three-quarter',(-5.4,-2.6,3.3 if is_high else 2.15),(0,.1,1.92 if is_high else .95),6.2 if is_high else 3.2)
    light(sc,name+' Key',(-3,-4,6),500,4,(0,0,1.2))
    light(sc,name+' Fill',(3,-1,4),300,3,(0,0,1.2))
    light(sc,name+' Rim',(0,3,5),450,3,(0,.6,1.6))
    sc.frame_set(round((.43 if is_high else .45)*(last-1))+1)
    pinerrors=[float(r['left_pin_error_m']) for r in allrows if r['left_pin']]+[float(r['right_pin_error_m']) for r in allrows if r['right_pin']]
    stats={'scene':name,'frames':last,'duration_s':duration,'obstacle_height_m':h,'fixed_length_max_error_m':max(r['limb_length_error_m'] for r in allrows),'pinned_wrist_max_error_m':max(pinerrors) if pinerrors else None,'pinned_wrist_mean_error_m':mean(pinerrors) if pinerrors else None,'free_requested_target_max_error_m':max(r[k] for r in allrows for k in ('LHand_requested_target_error_m','RHand_requested_target_error_m','LFoot_requested_target_error_m','RFoot_requested_target_error_m'))}
    print('STUDY',json.dumps(stats),flush=True)
    return sc,stats

def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    original=bpy.context.scene
    studies=[]; stats=[]
    for hero in ('Walter','Jesse'):
        for high in (False,True):
            sc,st=scene_study(hero,high);studies.append(sc);stats.append(st)
    select_scene(studies[0])
    bpy.data.scenes.remove(original)
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/'TraversalMovementStudies.blend'),compress=True)
    (ROOT/'StudyMetrics.json').write_text(json.dumps(stats,indent=2),encoding='utf-8')
    # Render one side three-quarter frame sequence per representative Walter
    # move and two key frames for each Jesse counterpart. These are authored
    # pose studies, not footage from actual Unity or GTA playback.
    renderdir=ROOT/'Previews';renderdir.mkdir(exist_ok=True)
    for sc in studies:
        select_scene(sc)
        high='HighMount' in sc.name
        ps=([.10,.27,.44,.60,.74,.90] if high else [.12,.30,.42,.62,.81]) if 'Walter' in sc.name else ([.35,.74] if high else [.42,.81])
        for p in ps:
            f=round(p*(sc.frame_end-1))+1;sc.frame_set(f)
            sc.render.filepath=str(renderdir/(sc.name+'_%03d.png'%f))
            print('RENDER',sc.name,f,flush=True)
            bpy.ops.render.render(write_still=True)
    print('DONE ORIGINAL STUDIES',flush=True)
if __name__=='__main__':main()
