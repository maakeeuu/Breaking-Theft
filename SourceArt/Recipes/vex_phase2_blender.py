"""Edit-ready WW_ Action library built from the same semantic tracks sampled by Breaking Theft.
Blender 5.3: -b --python-exit-code 1 --python this.py [-- --export DEST]. In export mode open
the authored .blend first. Real torso/arm bone F-curves and the two foot-target property curves
are sampled, so animator edits survive export. The sole controller owns final runtime contacts.
"""
import bpy,math,sys,struct,hashlib
from pathlib import Path
from mathutils import Vector as V,Quaternion as Q,Matrix as M
P=Path(__file__).resolve().parents[2];sys.path.insert(0,str(P/'SourceArt/Recipes'))
from vex_phase2_library import KINDS,CHANNELS,N
MONOS=('Hips','Spine','Chest','Neck','Head','ArmL','ElbowL','HandL','ArmR','ElbowR','HandR')
def rot(e):
 d=math.radians
 return Q((0,0,1),-d(e[1]))@Q((1,0,0),d(e[0]))@Q((0,1,0),d(e[2]))
def rigv(a):return V((-a[0],-a[2],a[1]))
def actname(j,k):return 'AN_'+('Jesse' if j else 'Walter')+'_'+k
def setbone(pb,q,ar,frame):
 rest=pb.bone.matrix_local.to_quaternion(); inherited=ar.get(pb.parent.name,Q()) if pb.parent else Q()
 local=rest.inverted()@inherited.inverted()@q@rest
 if local.dot(pb.rotation_quaternion)<0:local.negate()
 pb.rotation_mode='QUATERNION';pb.rotation_quaternion=local;ar[pb.name]=q
 pb.keyframe_insert(data_path='rotation_quaternion',frame=frame,group=pb.name)
def solve(start,upper,lower,target,pole):
 v=target-start;a=upper.length;b=lower.length;d=max(abs(a-b)+.0001,min(v.length,a+b-.0001));axis=v.normalized()
 u=(a*a-b*b+d*d)/(2*d);j=axis*u+(pole-axis*pole.dot(axis)).normalized()*math.sqrt(max(0,a*a-u*u))
 return upper.rotation_difference(j),lower.rotation_difference(axis*d-j)
def build():
 bank=P/'Albuquerque/Assets/Resources/VEXMotionPhaseII.bytes'
 data=bank.read_bytes();hdr=struct.unpack_from('<5i',data);assert hdr==(0x32584556,2,2,len(KINDS),N)
 bpy.ops.wm.read_factory_settings(use_empty=True);sc=bpy.context.scene
 with bpy.data.libraries.load(str(P/'SourceArt/Walter.blend'),link=False) as (a,b):b.objects=['WalterRig']
 rig=b.objects[0];sc.collection.objects.link(rig);rig.animation_data_clear();rig.name='VEX_Study_Walter';rig.show_in_front=True;rig.data.display_type='OCTAHEDRAL'
 jrig=rig.copy();jrig.data=rig.data.copy();sc.collection.objects.link(jrig);jrig.name='VEX_Study_Jesse';jrig.location.x+=1.35
 sc.render.fps=48; bframes=49 # semantic phase ruler 1..49, slowed for authoring as needed
 sc.frame_start=1;sc.frame_end=bframes;bpy.context.preferences.filepaths.save_version=0
 for j,rig in enumerate([rig,jrig]):
  bones=rig.pose.bones
  rms={b.name:b.bone.head_local.copy() for b in bones}
  for k,key in enumerate(KINDS):
   act=bpy.data.actions.new(actname(j,key));act.use_fake_user=True
   act['generator']='CMU 02_01/02_03 retargeted + original VEX character studies. Source and license in MotionStudies.md.'
   act['kind']=key;act['actor']='Jesse' if j else 'Walter';act['loop']=k<18
   rig.animation_data_create();rig.animation_data.action=act
   for bp in bones:bp.matrix_basis=M.Identity(4)
   for i in range(N):
    fr=i+1;idx=((j*len(KINDS)+k)*N+i)*len(CHANNELS)*3*4+20
    a=struct.unpack_from('<42f',data,idx);vec=[a[n:n+3] for n in range(0,42,3)]
    hip=rigv(vec[0]);hips=bones['WW_Hips'];hips.location=hips.bone.matrix_local.to_3x3().inverted()@hip
    hips.keyframe_insert(data_path='location',frame=fr,group='WW_Hips');ar={}
    for n,name in enumerate(MONOS):setbone(bones['WW_'+name],rot(vec[1+n]),ar,fr)
    for n,s in enumerate(('L','R')):
     foot=vec[12+n]
     prop='shoe_'+s
     rig[prop]=list(foot);rig.keyframe_insert(data_path='["'+prop+'"]',frame=fr,group='Editable ankle trajectories')
     tp,kp,ap=[rms['WW_'+b+s] for b in ('Thigh','Knee','Foot')]
     start=rms['WW_Hips']+hip+ar['WW_Hips']@(tp-rms['WW_Hips'])
     stride=1.1 if key in ('Run','Sprint','Jog') else .24 if key.startswith('Stair') else .64
     ankle=ap+rigv((0,max(0,foot[1]),foot[0]*stride))
     up,lo=solve(start,kp-tp,ap-kp,ankle,V((.10*(1 if s=='L' else -1),-1,0)))
     for bone,q in [('Thigh',up),('Knee',lo),('Foot',rot([foot[2],0,0]))]:setbone(bones['WW_'+bone+s],q,ar,fr)
  rig.animation_data.action=bpy.data.actions[actname(j,'Walk')]
  # Expose asset browser previews/catalog metadata without adding a fake scene performance.
  for k in KINDS:bpy.data.actions[actname(j,k)].asset_mark()
 sc.frame_set(1);sc['semantic_phase']='frames 1..49 = 0..1; Author in-place. Game controller is sole root authority.'
 for area in bpy.context.screen.areas:
  if area.type=='VIEW_3D':area.spaces.active.region_3d.view_distance=3.0;area.spaces.active.region_3d.view_location=(.65,0,.91)
 out=P/'SourceArt/CharacterAnimationPhaseII/PhaseIIMotionStudies.blend';out.parent.mkdir(exist_ok=True,parents=True)
 bpy.ops.wm.save_as_mainfile(filepath=str(out),compress=True);print('NATIVE_ACTIONS',len(bpy.data.actions),'bytes',out.stat().st_size)
def export(out):
 sc=bpy.context.scene; tracks=[]
 for j in range(2):
  r=bpy.data.objects['VEX_Study_'+('Jesse' if j else 'Walter')]
  for k in KINDS:
   act=bpy.data.actions[actname(j,k)];r.animation_data.action=act
   if len(act.slots):r.animation_data.action_slot=act.slots[0]
   for i in range(N):
    sc.frame_set(i+1);b=r.pose.bones; hp=b['WW_Hips'];off=hp.head-hp.bone.head_local
    cur=[-off.x,off.z,-off.y]
    for n in MONOS:
     pb=b['WW_'+n];q=pb.matrix.to_quaternion()@pb.bone.matrix_local.to_quaternion().inverted()
     e=q.to_euler('YXZ');cur.extend((math.degrees(e.x),-math.degrees(e.z),math.degrees(e.y)))
    for s in ('L','R'):cur.extend(r['shoe_'+s])
    assert len(cur)==42 and all(math.isfinite(x) for x in cur);tracks.extend(cur)
 out.write_bytes(struct.pack('<5i',0x32584556,2,2,len(KINDS),N)+struct.pack('<%df'%len(tracks),*tracks))
 print('Reevaluated native F-curves',out,len(tracks),'SHA256',hashlib.sha256(out.read_bytes()).hexdigest())
if __name__=='__main__':
 args=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
 if args and args[0]=='--export':export(Path(args[1]))
 else:build()
