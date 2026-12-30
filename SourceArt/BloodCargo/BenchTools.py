"""Hand props for Blood Cargo. Run with Blender 5.3 -b --factory-startup --python."""
import bpy, math, sys
import numpy as np
from pathlib import Path
from mathutils import Vector
from math import sin, cos, pi
assets=Path(__file__).resolve().parents[2]/'Albuquerque/Assets'
out=assets/'Art/BloodCargo/Tools'
resources=assets/'Resources/BloodCargo'
for folder in (out,resources):folder.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene
sc.render.engine='CYCLES'
sc.cycles.samples=48
sc.cycles.use_denoising=False
sc.render.film_transparent=True
sc.render.resolution_x=512;sc.render.resolution_y=272;sc.render.resolution_percentage=100
sc.view_settings.view_transform='AgX'
sc.world=bpy.data.worlds.new('Studio'); sc.world.color=(.58,.58,.58)
def mat(name,color,rough=.47,metal=0):
 m=bpy.data.materials.new(name);m.diffuse_color=(*color,1)
 m.use_nodes=True
 bs=m.node_tree.nodes.get('Principled BSDF')
 for k,v in [('Base Color',m.diffuse_color),('Metallic',metal),('Roughness',rough)]:bs.inputs[k].default_value=v
 return m
def grain():
 w,h=512,2048
 y,x=np.mgrid[0:h,0:w];x=x/w*2*pi;y=y/h
 rng=np.random.default_rng(625)
 s=x+.031*np.sin(10*y+3*x)+.017*np.sin(18*y+4*x)+.003*np.sin(70*y+x)
 rings=np.sin(54*s+3*np.cos(2*s+y*17))+np.sin(156*s+13*y)
 g=1+.09*rings+.038*np.sin(180*s+67*y)+rng.normal(0,.044,(h,w))-.16*np.maximum(0,np.cos(42*s+6*y))**11
 color=np.clip(g[:,:,None]*[.88,.695,.451],0,1)
 # Silk screen diamond and team mark in two inks, on opposite sides of the barrel.
 a=(x/pi*2)%2-1;b=(y-.765)*7
 d=abs(a*2.35)+abs(b*1.52)
 color[(d<1)&(d>.91)]=[.177,.095,.044]
 color[(d<.84)&(d>.77)]=[.52,.164,.079]
 color[(d<.6)&(abs(a+.077*np.sin(9*b))<.055)]=[.2,.124,.05]
 color[(abs(b-1.11)<.019)&(abs(a)<.14)]=[.14,.093,.05]
 im=bpy.data.images.new('Ash',width=w,height=h,alpha=False)
 im.pixels.foreach_set(np.dstack((color,np.ones((h,w)))).astype('f').ravel())
 im.filepath_raw=str(out/'Ash.png');im.file_format='PNG';im.save()
 return im
ash=mat('Ash',(.74,.48,.21),.34)
t=ash.node_tree.nodes.new('ShaderNodeTexImage'); t.image=grain()
ash.node_tree.links.new(t.outputs[0],ash.node_tree.nodes.get('Principled BSDF').inputs['Base Color'])
grip=mat('Grip',(.028,.026,.023),.78)
tape=mat('Seam',(.078,.066,.059),.64)
red=mat('Oxide',(.36,.039,.014),.47)
ink=mat('Ink',(.047,.031,.016),.4)
steel=mat('Nickel',(.36,.39,.395),.36,.83)
iron=mat('Forge',(.082,.083,.086),.53,.81)
brass=mat('Ferrule',(.47,.245,.044),.32,.81)
def make(name):
 global vs,fs,uv,ms,smooth,title
 vs=[];fs=[];uv=[];ms=[];smooth=[];title=name
def face(indices,tex,m,soft):
 fs.append(indices);uv.extend(tex);ms.append(m);smooth.append(soft)
def lathe(profile,m,n=40,origin=(0,0,0),axis=(0,0,1),oval=1):
 q=Vector(axis).to_track_quat('Z','Y')
 def vert(x,y,z):
  vs.append(Vector(origin)+q@Vector((x,y*oval,z)));return len(vs)-1
 prev=None
 for z,r in profile:
  row=[vert(cos(i*2*pi/n)*r,sin(i*2*pi/n)*r,z) for i in range(n)]
  v=(z+.112)/.834
  if prev:
   for i in range(n):
    j=(i+1)%n;u=i/n;w=(i+1)/n
    face([prev[i],prev[j],row[j],row[i]],[(u,last),(w,last),(w,v),(u,v)],m,True)
  else:face(row[::-1],[(.5,.4)]*n,m,False)
  last=v;prev=row
 face(prev,[(.5,.4)]*n,m,False)
def ring(z,r,width,m,n=40):
 lathe([(z,r-.0005),(z+.00036,r),(z+width-.00036,r),(z+width,r-.0005)],m,n)
def save():
 me=bpy.data.meshes.new(title);me.from_pydata(vs,[],fs);me.update()
 materials=list(dict.fromkeys(ms))
 for m in materials:me.materials.append(m)
 for i,f in enumerate(me.polygons):f.material_index=materials.index(ms[i]);f.use_smooth=smooth[i]
 u=me.uv_layers.new();u.data.foreach_set('uv',np.asarray(uv,dtype='f').ravel())
 o=bpy.data.objects.new(title,me);sc.collection.objects.link(o)
 bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o
 bpy.ops.export_scene.fbx(filepath=str(out/(title+'.fbx')),use_selection=True,apply_scale_options='FBX_SCALE_ALL',axis_forward='-Z',axis_up='Y',bake_space_transform=True,bake_anim=False,add_leaf_bones=False,path_mode='STRIP')
 return o
def bat(modified):
 make('ClubIron' if modified else 'Club')
 lathe([(-.112,.018),(-.111,.021),(-.108,.024),(-.102,.025),(-.098,.023),(-.094,.018),(-.091,.014),(-.083,.0125),(.122,.0127),(.178,.013),(.24,.0145),(.292,.0167),(.37,.021),(.46,.0276),(.524,.0314),(.59,.0334),(.67,.0337),(.711,.0333),(.717,.032),(.721,.029),(.722,.025),(.722,.022),(.718,.019),(.714,.014),(.712,.006)],ash)
 lathe([(-.09,.013),(-.085,.0142),(.119,.0143),(.124,.0136)],grip,32)
 for z in range(18):ring(-.084+z*.0114,.01455,.0015,tape,28)
 ring(.124,.0139,.010,red);ring(.134,.01365,.002,ink)
 ring(.56,.0332,.003,ink);ring(.567,.0335,.006,red)
 ring(.69,.0339,.002,ink)
 if modified:
  for i,(z,a) in enumerate([(.5,-.35),(.536,2.52),(.578,4.27),(.604,.34),(.625,2.27),(.655,5.63),(.68,3.54)]):
   ax=(cos(a),sin(a),.12*sin(i*8))
   lathe([(.023,.0026),(.034,.0028),(.061,.00235),(.070+.004*sin(i),.00019)],steel,9,(0,0,z),ax)
   lathe([(-.035,.004),(-.034,.0055),(-.027,.004)],iron,10,(0,0,z),ax)
  ring(.472,.0296,.008,ink)
 o=save()
 o.rotation_euler[1]=1.23;o.location=-o.rotation_euler.to_matrix().col[2]*.305
 sc.render.filepath=str(resources/(title+'.png'));bpy.ops.render.render(write_still=True)
 o.hide_render=True
camdata=bpy.data.cameras.new('Icon');cam=bpy.data.objects.new('Icon',camdata);sc.collection.objects.link(cam);sc.camera=cam
camdata.type='ORTHO';camdata.ortho_scale=.88
cam.location=(0,-1.7,.1);cam.rotation_euler=(-cam.location).to_track_quat('-Z','Y').to_euler()
for pos,power in [((0,-.8,1.3),48),((-.4,.5,.5),16)]:
 light=bpy.data.lights.new('Bounce','AREA');light.energy=power;light.shape='RECTANGLE';light.size=1.6;light.size_y=.34
 o=bpy.data.objects.new('Softbox',light);sc.collection.objects.link(o);o.location=pos;o.rotation_euler=(-o.location).to_track_quat('-Z','Y').to_euler()
bat(False);bat(True)
make('Mallet')
lathe([(-.085,.014),(-.083,.017),(-.071,.017),(-.063,.014),(.05,.014),(.103,.012),(.17,.0105),(.222,.014),(.242,.013)],ash,32,oval=.76)
lathe([(-.08,.017),(-.061,.015),(.06,.015),(.065,.014)],grip,24,oval=.81)
ring(.068,.0145,.006,red)
lathe([(.18,.012),(.20,.016),(.218,.017)],brass,24,oval=.83)
lathe([(-.059,.014),(-.058,.016),(-.045,.016),(-.033,.013),(-.023,.019),(.023,.019),(.04,.012),(.058,.008)],iron,12,(0,0,.225),(1,0,0),1.08)
lathe([(-.064,.014),(-.063,.0165),(-.056,.0165)],steel,24,(0,0,.225),(1,0,0))
save()
