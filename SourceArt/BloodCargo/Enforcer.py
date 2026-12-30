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
next(n for n in cloth.node_tree.nodes if n.type=='BSDF_PRINCIPLED').inputs['Coat Weight'].default_value=0
noise=cloth.node_tree.nodes.new('ShaderNodeTexNoise'); noise.inputs['Scale'].default_value=92; noise.inputs['Detail'].default_value=3.1; noise.inputs['Roughness'].default_value=.72
bump=cloth.node_tree.nodes.new('ShaderNodeBump'); bump.inputs['Strength'].default_value=.105; bump.inputs['Distance'].default_value=.018
cloth.node_tree.links.new(noise.outputs['Fac'],bump.inputs['Height']); cloth.node_tree.links.new(bump.outputs['Normal'],next(n for n in cloth.node_tree.nodes if n.type=='BSDF_PRINCIPLED').inputs['Normal'])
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
# Groom in final, scaled mesh metres. Rays wrap around the jaw, rather than
# continuing past the chin onto the neck. Each patch has a close undercoat
# to keep a readable silhouette once individual hairs become sub-pixel.
head='WW_Head'
def groom(sample,cols,rows,count,length,grain,fade=.10):
 def surface(u,v):
  angle,z=sample(u,v)
  a=angle*pi/180
  d=V((sin(a),-cos(a),0))
  p,n,_,_=face.ray_cast(V((0,-.061,z))+.244*d,-d,.19)
  if p is None or n.dot(d)<.15:return None
  return p,d
 vs=[];fs=[];grid={}
 reverse=sample(1,0)[0]<sample(0,0)[0]
 for j in range(rows+1):
  for i in range(cols+1):
   u=i/cols;v=j/rows
   res=surface(u,v*(1-fade*.48)+U(-.31,.31)/rows)
   if not res:continue
   p,d=res
   edge=min(i,cols-i,j,rows-j)
   grid[i,j]=len(vs)
   vs.append(p+d*(U(.0001,.00052) if edge==0 else U(.0008,.00105)))
   ids=[grid.get(idx) for idx in ((i-1,j-1),(i,j-1),(i,j),(i-1,j))]
   if None not in ids:
    fs.append(tuple(ids[::-1] if reverse else ids))
 detail.add(vs,fs,coal,head)
 for _ in range(count):
  u=U(0,1);v=U(0,1+fade)
  res=surface(u,v)
  if not res:continue
  p,d=res
  tangent=V((-d.y,d.x,0))
  bias=grain(u,v)+U(-.29,.29)
  size=length*U(.48,1.08)
  side=(tangent+V((0,0,bias))).normalized()*U(.00016,.00046)
  end=(tangent*bias+V((0,0,-1))).normalized()*size
  # The curve from below the lower lip to the chin is convex. Follow it
  # along the entire lock to avoid clipping on the protruding chin.
  tip=p+end
  contact=face.ray_cast(tip+d*.012,-d,.022)[0]
  if contact and (tip-contact).dot(d)<0:tip=contact
  q=p.lerp(tip,.5)+d*U(.0018,.0029)
  tip+=d*U(.0024,.0039)
  p+=d*.00038
  detail.add([p-side,p+side,q+side*.8,q-side*.8,tip],[(3,2,1,0),(4,2,3)],
             bronze if rng.random()<.25 else coal,head)

def beard(u,v):
 a=(145+6*ramp(v,.50,.92))*(u-.5);k=abs(a)
 low=1.598+.024*ramp(k,0,65)+.012*ramp(k,58,75)
 high=1.625-.003*ramp(k,4,10)+.022*ramp(k,8,24)+.026*ramp(k,24,66)+.046*ramp(k,57,72)+.00046*sin(a*.55)
 return a,low+v*(high-low)
groom(beard,100,16,3100,.0063,lambda u,v:(.5-u)*.74,.095)

def soul(u,v):
 return (u-.5)*(4.1+4*v),1.621+.0105*v-.0026*(2*u-1)**2
groom(soul,12,6,188,.0039,lambda u,v:.6*(.5-u),.15)

for side in (-1,1):
 # Stay clear of lip corners (x=+/-0.027 m). Blend the trimmed edges
 # back into the wider jawline with outward-directed fibres.
 def join(u,v):
  angle=12+4.7*ramp(v,0,.62)+u*(10-7*ramp(v,0,.94))
  return side*angle,1.622+.038*v-.0045*u*u
 groom(join,8,12,210,.0041,lambda u,v:side*(.4-.35*v),.07)
 # Highest point of upper lip is 1.662 m. The outer taper drops only
 # as the lip recedes. Leave a small notch below the philtrum.
 def moustache(u,v):
  low=1.666-.009*u*u+.0017*bell(u,0,.113)
  high=1.672-.0017*bell(u,0,.084)+.001*sin(u*pi)-.009*u*u-.006*ramp(u,.81,1)
  return side*(.36+17.9*u+.72*(1-v)),low+v*(high-low)
 groom(moustache,22,6,270,.0035,lambda u,v:side*(.46+.76*sin(pi*u)))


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
# The Henley bulges toward the camera below the neckline. Set the pendant
# ahead of the highest cloth point across the whole medallion diameter.
contact=[hit(tee,x,c.z+z,.005) for x in (-.014,0,.014) for z in (-.016,0,.016)]
c.y=min(c.y,*(p.y for p in contact if p is not None))
detail.tube([chain[len(chain)//2],c+up*.017],.0016,brass,chest)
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
# The bound Henley already contains the placket, hem, pocket and their
# individually modelled needle stitches. Preserve their original weights.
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
