"""Use Blender 5.3 with the project's packed SourceArt/NpcCharacters/Male/NPCMale.blend.
Run in a private background process. Exports an independent character without
changing the source file, its controllers, materials, or either playable hero.
"""
from pathlib import Path
import math, json, random, sys
from math import sin, cos, pi, exp, sqrt
from mathutils import Vector as V
from mathutils.bvhtree import BVHTree
import bpy
root=Path(__file__).resolve().parents[2]
folder=root/'Albuquerque/Assets/Art/BloodCargo'
folder.mkdir(exist_ok=True,parents=True)
rng=random.Random(13730)
U=rng.uniform
rig=bpy.data.objects['NPCMale_Rig']
assert rig.type=='ARMATURE' and len(rig.data.bones)==17
scene=bpy.context.scene
objects=[o for o in scene.objects if o.name.startswith('NPM_') and o.type=='MESH' and not o.hide_render]
for o in scene.objects:
 if o!=rig and o not in objects and not o.name.startswith('Studio_'): o.hide_render=True
bpy.ops.object.select_all(action='DESELECT')
rig.hide_set(False)
for c in bpy.data.collections:c.hide_select=c.hide_viewport=False
rig.hide_select=False
rig.hide_viewport=False
bpy.context.view_layer.objects.active=rig
rig.select_set(True)
# Local neutral sculpt in metres. Only the larger actor's own bind skeleton moves.
H=1.038
def ramp(z,a,b):
 k=max(0,min(1,(z-a)/(b-a)))
 return k*k*(3-2*k)
def bell(x,c,w):return exp(-((x-c)/w)**2)
def sculpt(p,arm=False):
 x,y,z=p
 ax=abs(x); sign=1 if x>=0 else -1
 waist=ramp(z,.38,.91)*(1-ramp(z,1.08,1.36))
 chest=ramp(z,.94,1.30)*(1-ramp(z,1.43,1.56))
 neck=bell(z,1.503,.049)
 jaw=bell(z,1.567,.055)
 face=ramp(z,1.53,1.63)
 # Broad trapezius, thicker neck and a low, square mandible. All points
 # sharing the neck seam, eyelids and hairline pass through the same map.
 sx=1+.088*waist+.194*chest+.163*neck+.115*jaw+.018*face
 sy=1+.132*waist+.218*chest+.150*neck+.043*jaw
 tx=x*sx
 ty=(y+.017)*sy-.017
 tz=z+.008*chest*bell(ax,.108,.083)+.012*neck*bell(ax,.125,.061)
 if z>1.53:
  brow=bell(z,1.684,.011)*bell(ax,.033,.026)
  ty-=.004*brow
  tz-=.0041*brow*(1.15-ax*9)
  tx+=sign*.0029*bell(z,1.621,.016)*bell(ax,.013,.008)*ramp(-y,.134,.172)
  ty-=.0027*bell(z,1.551,.022)*bell(ax,0,.043)*ramp(-y,.095,.154)
  ty-=.0024*bell(z,1.64,.024)*bell(ax,.049,.015)*ramp(-y,.095,.129)
 # Lateral movement and thickness vary along each arm. Do not bend the
 # fingers or detach nails while widening the forearms and upper arms.
 t=1 if arm else ramp(ax,.158,.21)*ramp(z,.692,.76)*(1-ramp(z,1.41,1.487))
 if t>0:
  centre=.255-.020*ramp(z,.88,1.16)-.067*ramp(z,1.166,1.432)
  cy=-.029+.066*ramp(z,.896,1.162)-.038*ramp(z,1.17,1.44)
  mass=.072+.235*bell(z,1.066,.099)+.272*bell(z,1.288,.097)+.146*bell(z,1.416,.081)
  # shoulders transition through the same transform as the garment body
  shift=.048+.007*bell(z,1.26,.15)-.015*ramp(z,1.31,1.45)
  tx+=(x+sign*shift+(x-sign*centre)*mass-tx)*t
  ty+=(y+(y-cy)*mass-ty)*t
 if z<.88 and not arm:
  tx+=sign*.006*ramp(ax,0,.086)*(1-ramp(z,.33,.79))
  ty*=1+.044*bell(z,.48,.21)
 return V((tx,ty,tz))*H
bpy.ops.object.mode_set(mode='EDIT')
changes={}
for b in rig.data.edit_bones:
 arm=b.name.startswith(('WW_Hand','WW_Elbow'))
 a=sculpt(b.head,arm)
 end=sculpt(b.tail,arm)
 changes[b.name]=(a,end,b.roll)
for n,(p,q,r) in changes.items():
 bone=rig.data.edit_bones[n]
 bone.head=p;bone.tail=q;bone.roll=r
bpy.ops.object.mode_set(mode='OBJECT')
bpy.ops.object.select_all(action='DESELECT')
for ob in objects:
 assert ob.matrix_world.is_identity,ob.name
 ob.hide_viewport=ob.hide_select=False
 ob.hide_set(False)
 # Bake construction channels once, retaining the actual eyelid and grip shapes.
 sk=ob.data.shape_keys
 if sk and sk.animation_data:sk.animation_data_clear()
 if sk:
  for key in list(sk.key_blocks)[1:]:
   if key.name not in ['NPC_Blink','NPC_Grip']:ob.shape_key_remove(key)
 if ob.data.shape_keys and len(ob.data.shape_keys.key_blocks)==1:ob.shape_key_clear()
 sk=ob.data.shape_keys
 for points in ([key.data for key in sk.key_blocks] if sk else [ob.data.vertices]):
  for v in points:
   arm=ob.name.startswith('NPM_01_Body') and abs(v.co.x)>.17 and v.co.z<1.37
   v.co=sculpt(v.co,arm)
 if sk:
  for v,m in zip(ob.data.vertices,sk.key_blocks[0].data):v.co=m.co
 ob.data.update()
bpy.context.view_layer.update()
def tree(name):
 m=bpy.data.objects[name].data
 return BVHTree.FromPolygons([v.co for v in m.vertices],[p.vertices[:] for p in m.polygons])
face=tree('NPM_02_Head')
body=tree('NPM_01_Body')
tee=tree('NPM_06_Garment_Henley')
def hit(bvh,x,z,off=.001):
 p,n,i,d=bvh.ray_cast(V((x,-.55,z)),V((0,1,0)),.72)
 return p+V((0,-off,0)) if p is not None else None
def make_mat(name,rgb,metal=0,rough=.52):
 mat=bpy.data.materials.new(name); mat.use_nodes=True
 sh=next(n for n in mat.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
 sh.inputs['Base Color'].default_value=(*rgb,1)
 sh.inputs['Metallic'].default_value=metal
 sh.inputs['Roughness'].default_value=rough
 return mat
brass=make_mat('BC_Brass',(.63,.327,.088),.96,.28)
onyx=make_mat('BC_Onyx',(.014,.019,.016),.71,.26)
ink=make_mat('BC_Ink',(.025,.037,.034),0,.64)
coal=make_mat('BC_Beard',(.014,.009,.006),0,.72)
bronze=make_mat('BC_Bristle',(.041,.025,.018),0,.69)
# The authored brow mesh is a separate fibre atlas. Keep it dark on the
# finished character even when the studio source is viewed with a white card.
browmat=make_mat('BC_Brow',(.018,.010,.007),0,.78)
cloth=make_mat('BC_Cloth',(.12,.028,.018),0,.86)
cloth.node_tree.nodes.get('Principled BSDF').inputs['Coat Weight'].default_value=.06
cloth.node_tree.nodes.get('Principled BSDF').inputs['Coat Weight'].default_value=0
noise=cloth.node_tree.nodes.new('ShaderNodeTexNoise'); noise.inputs['Scale'].default_value=92; noise.inputs['Detail'].default_value=3.1; noise.inputs['Roughness'].default_value=.72
bump=cloth.node_tree.nodes.new('ShaderNodeBump'); bump.inputs['Strength'].default_value=.105; bump.inputs['Distance'].default_value=.018
cloth.node_tree.links.new(noise.outputs['Fac'],bump.inputs['Height']); cloth.node_tree.links.new(bump.outputs['Normal'],cloth.node_tree.nodes.get('Principled BSDF').inputs['Normal'])
class Detail:
 def __init__(self):self.verts=[];self.faces=[];self.mat=[];self.bones=[]
 def add(self,vs,fs,m,bone):
  n=len(self.verts)
  self.verts.extend(vs);self.bones.extend([bone]*len(vs))
  for f in fs:self.faces.append(tuple(i+n for i in f));self.mat.append(m)
 def tube(self,path,r,m,bone,sides=6,cycle=False):
  if len(path)<2:return
  vs=[];fs=[]
  axis=V((0,1,0))
  for i,p in enumerate(path):
   d=(path[(i+1)%len(path) if cycle else min(i+1,len(path)-1)]-path[i-1 if cycle else max(0,i-1)]).normalized()
   if abs(d.dot(axis))>.96:axis=V((1,0,0))
   if abs(d.dot(axis))>.96:axis=V((0,0,1))
   v=d.cross(axis).normalized()
   axis=v.cross(d).normalized()
   for j in range(sides):
    a=j*2*pi/sides
    vs.append(p+(axis*cos(a)+v*sin(a))*r)
    if i or cycle:
     x=i*sides+j;y=i*sides+(j+1)%sides
     fs.append(((x-sides)%(len(path)*sides),(y-sides)%(len(path)*sides),y,x))
  self.add(vs,fs,m,bone)
 def turn(self,center,u,v,r,m,bone,num=16,sides=5):
  self.tube([center+u*cos(a*2*pi/num)+v*sin(a*2*pi/num) for a in range(num)],r,m,bone,sides,True)
 def finish(self,name):
  me=bpy.data.meshes.new(name); me.from_pydata(self.verts,[],self.faces);me.update()
  obj=bpy.data.objects.new(name,me);scene.collection.objects.link(obj)
  mats=list(dict.fromkeys(self.mat))
  for m in mats:me.materials.append(m)
  for poly,m in zip(me.polygons,self.mat):poly.material_index=mats.index(m);poly.use_smooth=True
  me.uv_layers.new(name='UVMap')
  for bone in set(self.bones):
   obj.vertex_groups.new(name=bone).add([i for i,b in enumerate(self.bones) if b==bone],1,'REPLACE')
  mod=obj.modifiers.new('Bind','ARMATURE');mod.object=rig;obj.parent=rig
  objects.append(obj)
detail=Detail()
# A short boxed beard, broken moustache and soul patch. Each strand is
# rooted at the sculpted skin, with length and grain controlled in cheek space.
head='WW_Head'
def hair(x,z,bias,length,width,grey=False):
 p=hit(face,x,z,-.00015)
 if p is None or p.y>-.073:return
 d=V((bias+U(-.24,.24),U(-.67,-.29),-1)).normalized()*length
 side=V((width,0,width*(bias+U(-.07,.07))))
 q=p+d*.58
 detail.add([p-side,p+side,q+side*.78,q-side*.78,p+d],[(0,1,2,3),(3,2,4)],bronze if grey or rng.random()<.17 else coal,head)
for _ in range(9200):
 x=U(-.075,.075); ax=abs(x);z=U(1.532,1.644);s=1 if x>0 else -1
 # Grain changes at the jaw and in the grooves next to the mouth.
 lip=1.589-.007*(ax/.027)**2
 if ax<.031 and lip+.022<z<1.606-.016*(ax/.031)**2 and (ax>.003 or rng.random()<.24):
  hair(x,z*H,s*.58,U(.0024,.0061),U(.00016,.00043))
 elif ax<.013 and 1.552<z<1.57-.010*ax/.013:
  hair(x,z*H,s*.17,U(.003,.007),U(.00018,.00053))
 elif .023<ax<.035 and 1.556<z<1.59-.009*ax/.033 and abs(ax-(.026+(1.588-z)*.112))<.0035:
  hair(x,z*H,s*.08,U(.003,.007),U(.00021,.00063))
 elif z<1.555+.036*(ax/.078)**2+.048*ramp(ax,.059,.079) and (z<1.553 or ax>.031):
  hair(x,z*H,-s*.28,U(.0032,.0094)*(.76 if ax>.045 else 1.2),U(.00021,.00063))
 elif ax>.036 and z<1.601+.027*ramp(ax,.039,.079) and rng.random()<.18:
  hair(x,z*H,-s*.36,U(.0014,.003),.00024)
# Warm, narrow curb chain. Follow each fold at the neckline; the centre
# medallion and bail are separate from the cotton to catch the back light.
chest='WW_Chest'
chain=[]
for i in range(97):
 t=(i-48)/48
 x=t*.095
 z=(1.295+.212*abs(t)**1.62)*H
 p=hit(tee,x,z,.004)
 if p is None: p=hit(body,x,z,.004)
 if p is not None:chain.append(p)
detail.tube(chain,.0019,brass,chest,6)
for i in range(1,len(chain)-1):
 p=chain[i];along=(chain[i+1]-chain[i-1]).normalized()
 cross=along.cross(V((0,-1,0))).normalized()
 detail.turn(p,along*.004,cross*(.002 if i%2 else .003)+V((0,-.0017 if i%2 else .0003,0)),.00091,brass,chest,8,4)
fwd=V((0,-1,0));right=V((1,0,0));up=V((0,0,1))
c=chain[len(chain)//2]-up*.022+fwd*.003
detail.turn(c+up*.017,right*.004,up*.006,.0016,brass,chest)
detail.turn(c,right*.013,up*.014,.003,brass,chest,24)
detail.turn(c,right*.010,up*.011,.0033,onyx,chest,24)
detail.tube([c-.009*up+.002*fwd,c+.009*up+.002*fwd],.0025,brass,chest)
detail.tube([c-.006*right+.003*up+.002*fwd,c+.006*right+.003*up+.002*fwd],.002,brass,chest)
# Titanium watch, winding crown and contrasting minute markers.
arm='WW_ElbowL'
c=sculpt(V((.253,-.014,.939)),True)
b=V((.991,0,.128)).normalized()
for i in range(5):detail.turn(c+up*(i-2)*.0053,b*.035,fwd*.045,.0037,onyx if i in (0,4) else brass,arm,22,6)
c+=fwd*.045
for i in range(5):detail.turn(c+fwd*(.0012*i),right*.021,up*.021,.003,brass if i>=3 else onyx,arm,22,6)
detail.add([c+fwd*.005+right*.021*cos(i*pi/12)+up*.021*sin(i*pi/12) for i in range(24)],[tuple(range(24))],onyx,arm)
for i in range(12):
 w=right*cos(i*pi/6)+up*sin(i*pi/6)
 detail.tube([c+w*.0145+fwd*.006,c+w*.018+fwd*.006],.00085,brass,arm)
detail.tube([c+fwd*.006+up*.013,c+fwd*.006,c+fwd*.006+right*.009-up*.003],.001,brass,arm)
# Engraved compass and desert linework following the forearm, ink coverage
# sits just under a millimetre off the skin at rest.
def tattoo(path,r=.00095):
 pts=[]
 for phi,z in path:
  p=sculpt(V((-.24,.013,z)),True)
  d=V((-cos(phi),-sin(phi),0))
  v=body.ray_cast(p+d*.152,-d,.149)[0]
  if v is not None:pts.append(v+d*.00066)
 detail.tube(pts,r,ink,'WW_ElbowR',4)
for z in [1.124,1.132,1.142]:
 tattoo([(i*.11,z+.006*sin(i*.43)) for i in range(-18,24)],.002 if z==1.132 else .001)
for h in [.036,.044]:
 tattoo([(.53+h/.052*cos(i*pi/24),1.054+h*sin(i*pi/24)) for i in range(49)],.00125)
for i in range(16):
 a=i*pi/8
 tattoo([(.53+h/.052*cos(a+k),1.054+h*sin(a+k)) for h,k in [(.038,0),(.016,-.19),(.005,0),(.016,.19),(.038,0)]],.0014)
for i in range(5):
 tattoo([(.53+.08*k+.15*sin(k*.52+i),.963+i*.008+.006*cos(k*.73+i)) for k in range(-9,10)])
# Facial hair pass. The source brow atlas can read as pale under a bright HDRP
# key, so add physically dark, raised fibre rows that follow the skin surface.
def face_path(points, radius, material, bone=head):
 pts=[]
 for x,z in points:
  p=hit(face,x,z,-.00075)
  if p is not None: pts.append(p+V((0,-.00075,0)))
 if len(pts)>1: detail.tube(pts,radius,material,bone,6)
for side in (-1,1):
 # Two short rows create an irregular, trimmed moustache with a centre break.
 for row in range(2):
  pts=[]
  for i in range(11):
   t=i/10
   x=side*(.006+.056*t)
   z=1.675-row*.004 + .006*sin(t*pi) - .004*t
   pts.append((x,z))
  face_path(pts,.00125 if row==0 else .0009,coal)
# Compact soul patch and cheek transitions connect to the existing chin fibres.
face_path([(0,1.624),(0,1.616),(0,1.608),(0,1.600)],.00145,coal)
for side in (-1,1):
 face_path([(side*(.035+.010*i),1.622-.007*i) for i in range(5)],.00085,bronze)
# Dark eyebrow relief. It sits on the authored brow surface with a slight arch.
for side in (-1,1):
 face_path([(side*(.015+.052*i/10),1.754+.009*sin(pi*i/10)-.002*i/10) for i in range(11)],.00155,coal)
# Garment top-stitching is geometry, not a painted oval. It follows the front cloth
# BVH and is bound to the chest so seams remain stable during animation.
def cloth_path(points, radius=.00075):
 pts=[]
 for x,z in points:
  p=hit(tee,x,z,.0012)
  if p is not None: pts.append(p+V((0,-.0012,0)))
 if len(pts)>1: detail.tube(pts,radius,bronze,chest,4)
# Twin placket seams, pocket edge and shoulder/cuff accents.
for side in (-1,1):
 cloth_path([(side*(.020+.006*j/8),1.165+.030*j) for j in range(9)],.00065)
cloth_path([(x,1.395+.006*sin((x+.08)*20)) for x in [(-.12+.24*j/16) for j in range(17)]],.0007)
cloth_path([(side*(.100+.095*j/10),1.355+.004*sin(pi*j/10)) for j in range(11)],.00065)
for side in (-1,1):
 cloth_path([(side*(.205+.035*j/8),1.055+.004*sin(pi*j/8)) for j in range(9)],.0007)
detail.finish('BC_Engraving')
# A single atlas for small trim uses the original project's calibrated
# material responses. No second copy of the large civilian skin or cloth maps.
tiles={x['name']:x for x in json.loads((root/'SourceArt/NpcCharacters/Male/DetailPalette.json').read_text('utf-8-sig'))['tiles']}
atlas=bpy.data.materials.new('NPM_Details')
for ob in objects:
 me=ob.data
 uv=me.uv_layers.active or me.uv_layers.new(name='UVMap')
 uv.name='UVMap'
 for f in me.polygons:
  mat=me.materials[f.material_index]
  if mat.name not in tiles or mat.name=='NPM_Brow':continue
  t=tiles[mat.name]
  for i in f.loop_indices:uv.data[i].uv=((t['x']+.5)/5,(t['yFromBottom']+.5)/5)
 for i,m in enumerate(list(me.materials)):
  if m.name in tiles:me.materials[i]=atlas
# Keep brow modules out of the shared detail atlas. They need a dark opaque
# response of their own so the hairline never inherits white padding.
for ob in objects:
 if ob.name.startswith('NPM_05_Brow'):
  for i in range(len(ob.data.materials)): ob.data.materials[i]=browmat
# Bind and consolidate by region. Blink and grip stay in their own modules.
for region,ids in [('Face',['02','03','05']),('Hair',['04']),('Arms',['01']),('Shirt',['06']),('Jeans',['07']),('Shoes',['08'])]:
 group=[o for o in objects if o.name.startswith('NPM_') and o.name[4:6] in ids]
 bpy.ops.object.select_all(action='DESELECT')
 for o in group:o.select_set(True)
 bpy.context.view_layer.objects.active=group[0]
 if len(group)>1:bpy.ops.object.join()
 ob=bpy.context.object
 ob.name='BC_'+region;ob.data.name='Foreman_'+region
 # Remove duplicate material slots after joining.
 me=ob.data
 lut=list(dict.fromkeys(me.materials))
 face_ids=[lut.index(me.materials[f.material_index]) for f in me.polygons]
 me.materials.clear()
 for m in lut:me.materials.append(m)
 for f,i in zip(me.polygons,face_ids):f.material_index=i
 objects=[o for o in objects if o not in group]+[ob]
# Replace the source atlas material on brows with the authored dark response.
for ob in objects:
 for slot in ob.data.materials:
  if slot and slot.name=='NPM_Brow':
   ob.data.materials[ob.data.materials[:].index(slot)]=browmat
  if slot and slot.name=='NPM_Henley':
   ob.data.materials[ob.data.materials[:].index(slot)]=cloth
print('BC HERO', [(o.name,len(o.data.vertices),[m.name for m in o.data.materials]) for o in objects])
bpy.ops.object.select_all(action='DESELECT')
for ob in objects:
 ob.select_set(True)
 assert all(len(v.groups)>0 for v in ob.data.vertices),ob.name
rig.name='CustodianRig'
rig.select_set(True)
bpy.context.view_layer.objects.active=rig
bpy.ops.export_scene.fbx(filepath=str(folder/'Custodian.fbx'),use_selection=True,
 object_types={'ARMATURE','MESH'},apply_scale_options='FBX_SCALE_ALL',mesh_smooth_type='FACE',
 add_leaf_bones=False,use_mesh_modifiers=False,use_armature_deform_only=True,bake_anim=False,
 use_custom_props=False,axis_forward='-Z',axis_up='Y',path_mode='STRIP')
if '--working-copy' in sys.argv:
 tmp=Path(sys.argv[sys.argv.index('--working-copy')+1])
 bpy.ops.wm.save_as_mainfile(filepath=str(tmp),compress=True,copy=True)



