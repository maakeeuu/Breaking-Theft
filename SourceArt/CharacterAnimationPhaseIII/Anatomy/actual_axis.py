import bpy,json,sys,math,pathlib
from mathutils import Vector
r=pathlib.Path(r"C:\Users\Walter\Breaking-Theft-Vex\Source\SourceArt\CharacterAnimationPhaseII\Rig")
out={}
for actor in ('Walter','Jesse'):
    bpy.ops.wm.open_mainfile(filepath=str(r/(actor+'-PhaseII.blend')))
    arm=next(o for o in bpy.data.objects if o.type=='ARMATURE')
    rig=arm.data
    d={};out[actor]=dict(count=len(rig.bones),objectScale=list(arm.scale),det=arm.matrix_world.to_3x3().determinant(),chain=d)
    for side in 'LR':
        for names in (('Thigh','Knee','Foot'),('Arm','Elbow','Hand')):
            bones=[rig.bones['WW_'+n+side] for n in names]
            p=[b.head_local for b in bones]
            u=p[1]-p[0];v=p[2]-p[1]
            axis=(u+v).normalized(); plane=(u-axis*u.dot(axis)).normalized()
            d[names[0]+side]=dict(points=[tuple(round(v,5) for v in x) for x in p],flexDeg=round(math.degrees(u.angle(v)),4),pole=list(plane),localRollBasis=[list(row) for row in bones[1].matrix_local.to_3x3()],parent=bones[1].parent.name)
f=pathlib.Path(__file__).parent/'native-axis-audit.json';f.write_text(json.dumps(out,indent=2));print(json.dumps({a:[(n,c['points'],c['flexDeg']) for n,c in v['chain'].items()] for a,v in out.items()}))
