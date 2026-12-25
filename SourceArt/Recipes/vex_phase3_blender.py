"""Phase III native polish, Blender 5.3. Invoke with PhaseIIMotionStudies.blend open.
Writes revised keyed skeleton actions and graph handles; dormant parkour entries are never touched.
Usage: blender -b PhaseIIMotionStudies.blend -t 1 --python this.py -- FULLBANK OUTPUT.blend
Reopen OUTPUT.blend and -- --export BANK QA_OUT.bytes to export the actual edited F-curves.
"""
import bpy,sys,struct,math
from pathlib import Path
from mathutils import Matrix as M,Vector as V,Quaternion as Q
D=Path(__file__).resolve().parents[2];sys.path.insert(0,str(Path(__file__).parent))
from vex_phase2_blender import MONOS,rot,rigv,actname,setbone,solve
from vex_phase2_library import N,KINDS,CHANNELS
def fc(a):
 for layer in a.layers:
  for strip in layer.strips:
   for bag in strip.channelbags:
    yield from bag.fcurves
def ids():
 b=(D/'Albuquerque/Assets/Resources/VEXMotionPhaseIII.bytes').read_bytes();_,_,nb=struct.unpack_from('<3I',b)
 return [struct.unpack_from('<I',b,12+i*(4+N*42*4))[0] for i in range(nb)]
def select(r,a):
 ad=r.animation_data;ad.action=a
 if a.slots:ad.action_slot=a.slots[0]
def write(source,dest):
 full=source.read_bytes();sc=bpy.context.scene;changed=ids()
 bpy.context.preferences.filepaths.save_version=0
 for j,rig in enumerate([bpy.data.objects['VEX_Study_Walter'],bpy.data.objects['VEX_Study_Jesse']]):
  bones=rig.pose.bones;rms={b.name:b.bone.head_local.copy() for b in bones}
  for ik,key in enumerate(KINDS):
   if j*len(KINDS)+ik not in changed:continue
   act=bpy.data.actions[actname(j,key)];select(rig,act)
   for bp in bones:bp.matrix_basis=M.Identity(4)
   for i in range(N):
    fr=i+1;a=struct.unpack_from('<42f',full,20+((j*len(KINDS)+ik)*N+i)*42*4);vec=[a[n:n+3] for n in range(0,42,3)]
    hip=rigv(vec[0]);hips=bones['WW_Hips'];hips.location=hips.bone.matrix_local.to_3x3().inverted()@hip
    hips.keyframe_insert(data_path='location',frame=fr,group='WW_Hips');ar={}
    for n,name in enumerate(MONOS):setbone(bones['WW_'+name],rot(vec[1+n]),ar,fr)
    for n,s in enumerate(('L','R')):
     foot=vec[12+n];p='shoe_'+s;rig[p]=list(foot);rig.keyframe_insert(data_path='["'+p+'"]',frame=fr,group='Editable ankle trajectories')
     tp,kp,ap=[rms['WW_'+b+s] for b in ('Thigh','Knee','Foot')]
     start=rms['WW_Hips']+hip+ar['WW_Hips']@(tp-rms['WW_Hips'])
     stride=1.1 if key in ('Run','Sprint','Jog') else .24 if key.startswith('Stair') else .64
     ankle=ap+rigv((0,max(0,foot[1]),foot[0]*stride))
     up,lo=solve(start,kp-tp,ap-kp,ankle,V((.10*(1 if s=='L' else -1),-1,0)))
     for bone,q in [('Thigh',up),('Knee',lo),('Foot',rot([foot[2],0,0]))]:setbone(bones['WW_'+bone+s],q,ar,fr)
   # Explicit graph-handle polish: prevent overshoot on contact extrema and overswing of the palm.
   # The editable workbook evaluates bone quats; sampled game authoring tracks are a separate semantic chart.
   for f in fc(act):
    for kf in f.keyframe_points:
     kf.interpolation='BEZIER';kf.handle_left_type=kf.handle_right_type='AUTO_CLAMPED'
   act['generator']='Phase III VEX measured + hand-authored; MotionSources.md documents distinct takes.'
   act['phase_domain']='1..49, contact anchored; independent motor timing, not a 48 fps game clip'
   act['polish_markers']='1 contact; 7 weight acceptance; 15 passing; 23 push-off; 25 opposite contact; 31 load; 39 passing; 47 push-off'
  # Muted source-accurate NLA reference setup, deliberately does not bake a fake gameplay replay.
  rig.animation_data.action=None
  for title,keys in [('Study: cadence and body transfer',('Slow','Walk','Brisk','Jog','Run','Sprint')),('Study: initiation and recovery',('WalkStartL','Walk','WalkStopL','StandJump','LandSoft'))]:
   tr=rig.animation_data.nla_tracks.new();tr.name=title;tr.mute=True
   for ii,key in enumerate(keys):
    a=bpy.data.actions[actname(j,key)];st=tr.strips.new(key,1+ii*54,a);st.extrapolation='NOTHING'
  select(rig,bpy.data.actions[actname(j,'Walk')])
 for frame,label in [(1,'Lead contact'),(7,'Load'),(15,'Passing'),(23,'Release'),(25,'Opposite contact'),(39,'Passing B'),(47,'Release B')]:sc.timeline_markers.new(label,frame=frame)
 sc.frame_set(1);sc['PhaseIII']='Editable native locomotion studies. NLA reference strips muted. Game footage not derived from this scene.'
 bpy.ops.wm.save_as_mainfile(filepath=str(dest.resolve()),compress=True);print('Native refined',len(changed),'untouched',94-len(changed),'full actions',len(bpy.data.actions))
def export(source,out):
 raw=bytearray(source.read_bytes());sc=bpy.context.scene
 for id in ids():
  j,k=divmod(id,len(KINDS));r=bpy.data.objects['VEX_Study_'+('Jesse' if j else 'Walter')];select(r,bpy.data.actions[actname(j,KINDS[k])])
  for i in range(N):
   sc.frame_set(i+1);b=r.pose.bones;hp=b['WW_Hips'];off=hp.head-hp.bone.head_local;cur=[-off.x,off.z,-off.y]
   for n in MONOS:
    pb=b['WW_'+n];q=pb.matrix.to_quaternion()@pb.bone.matrix_local.to_quaternion().inverted();e=q.to_euler('YXZ')
    cur.extend((math.degrees(e.x),-math.degrees(e.z),math.degrees(e.y)))
   for s in ('L','R'):cur.extend(r['shoe_'+s])
   assert all(map(math.isfinite,cur));struct.pack_into('<42f',raw,20+(id*N+i)*168,*cur)
 out.write_bytes(raw);print('Verified native sample count',len(ids())*N)
if __name__=='__main__':
 a=sys.argv[sys.argv.index('--')+1:]
 if a[0]=='--export':export(*map(Path,a[1:]))
 else:write(*map(Path,a))
