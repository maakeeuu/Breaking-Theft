import bpy,bmesh,math,random,json,struct,gzip,sys,os
from math import sin,cos,pi,radians as rad
from mathutils import Vector,Matrix,Euler
from pathlib import Path
import numpy as np
root=Path(__file__).resolve().parents[2]
art=root/'Albuquerque/Assets/Art'
src=root/'SourceArt'
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene
random.seed(913)
r=random.uniform
P=pi/2
mats={};table={};uvscale={};grp="Envelope"; offset=Vector((0,0,0)); angle=0
def mat(k,hex,rou=.64,metal=0,tex='',scale=1,glow=0,flat=False):
 m=bpy.data.materials.new(k);m.use_nodes=True;nt=m.node_tree;p=nt.nodes.get("Principled BSDF")
 col=[(int(hex[i:i+2],16)/255)**2.2 for i in [0,2,4]]
 p.inputs['Base Color'].default_value=col+[1];m.diffuse_color=col+[1];p.inputs['Metallic'].default_value=metal;p.inputs['Roughness'].default_value=rou
 if tex:
  im=nt.nodes.new('ShaderNodeTexImage');im.image=bpy.data.images.load(str(art/(tex+'.jpg')),check_existing=True);im.location=(-655,200)
  mix=nt.nodes.new('ShaderNodeMixRGB');mix.blend_type='MULTIPLY';mix.inputs[0].default_value=1;mix.inputs[1].default_value=col+[1];mix.location=(-420,200)
  nt.links.new(im.outputs[0],mix.inputs[2]);nt.links.new(mix.outputs[0],p.inputs['Base Color'])
 if glow:p.inputs['Emission Color'].default_value=col+[1];p.inputs['Emission Strength'].default_value=glow/10
 table[k]=dict(name=k,color='#'+hex,texture=tex+'.jpg' if tex else '',smoothness=1-rou,metallic=metal,glow=glow,flat=flat)
 mats[k]=m;uvscale[k]=scale
mat('Eggshell','f4e4cc',.89,0,'Plaster',1.8);mat('Ceiling','fffafa',.78,0,'Plaster',2)
mat('Sage','94a069',.47);mat('Edging','e6d6b3',.45);mat('Brass','d1a462',.27,.85);mat('Tin','a8a397',.27,.84);mat('Walnut','82563a',.36,0,'Pecan',.9)
mat('Pecan','ffdcb4',.4,0,'Pecan',1.2);mat('Oak','bc967f',.37,0,'Pecan',1.5);mat('Cherry','b78565',.46,0,'Pecan',1.3);mat('Mahogany','9a684a',.35,0,'Pecan',.94)
mat('Charcoal','1e1a18',.76);mat('Cast','353130',.31,.6);mat('Burnt','090707');mat('Flax','fff6e8',.8,0,'Carpet',1.5)
mat('Runner','fff6e6',.81,0,'Gallup',-1);mat('Cane','e4c59b',.65,0,'Cane',.64);mat('Woven','fff4ea',.82,0,'Plaid',1.34)
mat('Shade','ffe6ba',.86,0,'Linen',1,21,True);mat('Cotton','f3cf95',.76,0,'Linen',.76);mat('Day','fff9ef',.7,0,'Sheer',2.45,174,True)
mat('Sheer','f6edce',.9,0,'Sheer',1.72,54,True);mat('Opal','ffca75',.37,0,'',1,46,True)
mat('Jade','548779',.23,.1);mat('Honey','bb6a36',.25);mat('Bottle','223e32',.15,.22);mat('Milk','e4dcc0',.26);mat('Navy','243244',.29)
mat('Clay','bc7851',.72);mat('Dusk','57332d');mat('Leaf','405330',.48);mat('Tip','728845',.42);mat('Shadow','413329')
mat('Mortar','b89883',.91,0,'Stone',.8);mat('Slate','9e9390',.64,0,'Stone',1.35);mat('Grout','453c35')
mat('Cocoa','75594b',.75,0,'Carpet',1.35);mat('Sand','ffdfa9',.84,0,'Carpet',1)
for i in range(3):mat('Print'+str(i),'fff9ed',.58,0,'Mesa'+str(i),-1)
for i,col in enumerate(['dbb7a3','e6c6bd','bee0ea','aaaba8','d3af94','ac8e7c']):mat('Brick'+str(i),col,.79,0,'Brick',.75)
zone="Lounge";shift=0
def group(s,xyz=(0,0,0),a=0):
 global offset,angle,grp
 offset=Vector(xyz);angle=a;grp=s
def obj(k,me,pos,rot=(0,0,0)):
 o=bpy.data.objects.new(grp+'_'+k,me);sc.collection.objects.link(o);o.data.materials.append(mats[k])
 o['zone']=grp if grp in ['Wardrobe','Ensuite','Heater'] else ('Junior' if grp.startswith('Junior') else zone)
 o.matrix_world=Matrix.Translation(offset+Vector((0,shift,0)))@Matrix.Rotation(angle,4,'Z')@Matrix.Translation(Vector(pos))@Euler(rot).to_matrix().to_4x4()
 return o
def geo(k,v,f,pos=(0,0,0),rot=(0,0,0),smooth=False):
 me=bpy.data.meshes.new(k);me.from_pydata(v,[],f);me.update()
 if smooth:me.polygons.foreach_set('use_smooth',np.ones(len(f),bool))
 return obj(k,me,pos,rot)
def box(k,x,y,z,w,l,h,b=0,a=0,rx=0,ry=0):
 v=[(i*w*.5,j*l*.5,t*h*.5) for t in [-1,1] for j in [-1,1] for i in [-1,1]]
 o=geo(k,v,[(0,2,3,1),(4,5,7,6),(0,1,5,4),(1,3,7,5),(3,2,6,7),(2,0,4,6)],(x,y,z),(rx,ry,a))
 if b:
  mod=o.modifiers.new('Rounded edges','BEVEL');mod.segments=3 if b>=.014 else 2;mod.width=min(b,min(w,l,h)*.47);mod.harden_normals=True
 return o
def lathe(k,x,y,z,profile,N=24,rx=0,ry=0):
 v=[(cos(i*2*pi/N)*q,sin(i*2*pi/N)*q,t) for t,q in profile for i in range(N)]
 f=[(j*N+i,j*N+(i+1)%N,(j+1)*N+(i+1)%N,(j+1)*N+i) for j in range(len(profile)-1) for i in range(N)]
 f+=[tuple(reversed(range(N))),tuple(range(len(v)-N,len(v)))]
 return geo(k,v,f,(x,y,z),(rx,ry,0),True)
def rod(k,p,q,b=.012,R=None,N=12):
 d=Vector(q)-Vector(p);o=lathe(k,*p,[(0,b),(d.length,R if R!=None else b)],N);o.rotation_euler=(Matrix.Rotation(angle,3,'Z')@d.to_track_quat('Z','Y').to_matrix()).to_euler()
 return o
def ball(k,x,y,z,w,l=None,h=None):
 l=l or w;h=h or w
 return lathe(k,x,y,z,[(h*sin(t*pi/16),w*max(.001,cos(t*pi/16))) for t in range(-8,9)],20) if l==w else geo(k,[(w*cos(i*pi/10)*cos(t*pi/12),l*sin(i*pi/10)*cos(t*pi/12),h*sin(t*pi/12)) for t in range(-6,7) for i in range(20)],[(j*20+i,j*20+(i+1)%20,(j+1)*20+(i+1)%20,(j+1)*20+i) for j in range(12) for i in range(20)],(x,y,z),smooth=True)
def vase(k,x,y,z,s=1,t=0):
 a=[[(0,.08),(.015,.09),(.026,.078),(.09,.134),(.166,.133),(.226,.075),(.24,.062),(.253,.062),(.258,.071),(.269,.068),(.269,.049),(.225,.048)],[(0,.045),(.01,.05),(.022,.048),(.032,.068),(.092,.082),(.098,.083),(.1,.076),(.034,.058)],[(0,.04),(.012,.05),(.15,.049),(.19,.021),(.25,.02),(.26,.024),(.27,.022)]][t]
 lathe(k,x,y,z,[(z1*s,q*s) for z1,q in a],32)
def plant(x,y,z,s=1):
 lathe('Clay',x,y,z,[(0,.087*s),(.17*s,.128*s),(.176*s,.138*s),(.196*s,.138*s),(.2*s,.131*s)])
 rod('Shadow',(x,y,z+.2*s),(x,y,z+.201*s),.125*s)
 for i in range(53):
  a=i*2.39;u=Vector((cos(a),sin(a),0));v=Vector((-sin(a),cos(a),0));p=Vector((x,y,z+.2*s))
  length=r(.10,.39)*s;peak=r(.19,.48)*s;end=r(.0,.44)*s;verts=[]
  for j in range(9):
   t=j/8;mid=p+u*length*(t**.8)+Vector((0,0,peak*t-end*t*t))
   half=(.002+.046*sin(pi*t)**.86)*s
   verts.extend([mid-v*half,mid+Vector((0,0,half*.29)),mid+v*half])
  geo(random.choice(['Leaf','Leaf','Tip']),verts,[(j*3+k,j*3+k+3,j*3+k+4,j*3+k+1) for j in range(8) for k in [0,1]],smooth=True)
def artprint(x,y,z,w,h,i=0):
 box('Walnut',x,y,z,.054,w,h,.008);box('Brass',x+.028,y,z,.009,w-.05,h-.05,.003)
 box('Milk',x+.035,y,z,.01,w-.067,h-.067)
 box('Print'+str(i),x+.042,y,z,.005,w-.143,h-.143)
def lamp(x,y,z,s=1):
 for k,pr in [('Brass',[(0,.123),(.014,.122),(.033,.098),(.051,.077)]),('Jade',[(.05,.08),(.082,.097),(.19,.109),(.26,.089),(.32,.048),(.352,.049)]),('Brass',[(.35,.052),(.366,.049),(.38,.022),(.51,.021)]),('Shade',[(.42,.214),(.427,.217),(.685,.128),(.692,.123),(.692,.118),(.676,.12),(.42,.21)])]:
  lathe(k,x,y,z,[(t*s,q*s) for t,q in pr],44)
 ball('Brass',x,y,z+.712*s,.017*s)


# Sunken living room, trimmed openings and rear dining platform
box('Flax',0,-1.15,-.078,6.1,7.53,.156)
box('Runner',-.53,0,.013,1.93,2.88,.026,.008)
for i in [-1,1]:
 for j in range(95):rod('Cotton',(-1.48+j*.02,i*1.438,.013),(-1.48+j*.02+r(-.008,.008),i*r(1.47,1.50),.006),.004,N=5)
box('Ceiling',0,.6,2.97,6.12,11.3,.14)
box('Grout',0,4.35,.007,6,3.54,.21)
for q in range(28):
 x=-2.9+q*.219
 box(random.choice(['Cherry','Pecan','Oak','Oak']),x,4.34,.116,.218,3.53,.028,.002)
box('Oak',0,2.593,.073,6,.067,.145,.009)
for y in [-2.64,2.62,5.86]:
 box('Oak',0,y,2.796,6.0,.142,.222,.006);box('Oak',0,y,2.686,6,.162,.026,.005)
for side in [-1,1]:
 box('Edging',2.93*side,.55,2.837,.08,11.1,.14,.006)
 box('Edging',2.936*side,-1.15 if side<0 else -1.87,.058,.033,7.53 if side<0 else 6.06,.114,.004)
 box('Edging',2.917*side,-1.15 if side<0 else -1.87,.115,.033,7.53 if side<0 else 6.06,.018,.005)
def window(x,y,z,w,h,ang,plaid=True):
 group('Window',(x,y,z),ang)
 box('Day',-.2,0,0,.018,w+.33,h+.3)
 for i in [-1,1]:
  box('Oak',0,i*(w*.5),0,.15,.082,h+.09,.009)
  box('Oak',0,0,i*(h*.5),.154,w+.078,.078,.007)
 box('Pecan',.016,0,0,.074,.047,h)
 box('Pecan',.016,0,.11,.057,w,.039)
 box('Edging',.048,0,-h/2,.244,w+.164,.042,.005)
 if plaid is None:return
 if not plaid:
  for i in range(16):
   box('Cotton',.06,0,h*.5-.035-i*.046,.057,w-.05,.012,.003,rx=0,ry=-.5)
  for yy in [-w*.31,w*.31]:rod('Cotton',(.075,yy,h*.5),(.075,yy,h*.5-.76),.003)
  return
 top=h*.5+.108;bot=-z+.17
 rod('Brass',(.163,-w*.5-.253,top),(.163,w*.5+.253,top),.016)
 for s in [-1,1]:
  ball('Brass',.163,s*(w*.5+.265),top,.039)
  for j in range(7):
   v=s*(w*.5+.172-.101*j)
   rod('Brass',(.16,v,top-.04),(.16,v,top+.018),.012)
 for t,c,len1,freq in [(0,'Sheer',w,34),(-1,'Woven',.65,7),(1,'Woven',.65,7)]:
  v=[];N=freq*7
  for j in range(10):
   for m in range(N+1):
    f=m/N;u=j/9
    yy=(f-.5)*len1*(1.12-.12*u)+(w*.5-.12)*t+.023*sin(5*u+t)
    v.append((.087+abs(t)*.12+(.041 if t else .018)*sin(f*freq*2*pi+u*.48)+.018*sin(u*8+f*10),yy,bot+(top-bot-.012)*u+.01*sin(f*28)))
  geo(c,v,[(j*(N+1)+i,j*(N+1)+i+1,(j+1)*(N+1)+i+1,(j+1)*(N+1)+i) for i in range(N) for j in range(9)],smooth=True)
def wall(x,y,w,rot,win=0,z=1.5,h=1.9,plaid=True):
 group('Walls',(x,y,0),rot)
 if not win:box('Eggshell',-.09,0,1.45,.18,w,2.91);return
 for i in [-1,1]:box('Eggshell',-.09,(win+w)*.25*i,1.45,.18,(w-win)*.5,2.91)
 top=z+h*.5;bot=z-h*.5
 box('Eggshell',-.09,0,bot*.5,.18,win,bot);box('Eggshell',-.09,0,(top+2.9)*.5,.18,win,2.9-top)
 window(x,y,z,win,h,rot,plaid)
wall(0,-4.9,6.16,P,3.39,1.55,1.87)
wall(0,6.08,6.16,-P,3.35,1.41,2.25)
wall(-2.95,4.33,3.5,0,1.85)
wall(-2.95,-3.73,2.35,0)
wall(-2.95,-1.93,1.25,0,.765,1.53,1.68,False)
wall(-2.95,1.94,1.28,0,.765,1.53,1.68,False)
wall(-2.95,0,2.61,0)

# recessed panel entry doors, panelling and hallway arch
def door(x,y,z):
 group('Door',(x,y,z),pi)
 box('Walnut',.033,0,1.108,.06,1.1,2.216,.006)
 box('Oak',.072,0,1.075,.07,.948,2.14,.005)
 for s in [-1,1]:
  box('Edging',.091,s*.547,1.128,.112,.09,2.256,.006)
  for zz,h in [(.53,.71),(1.525,.96)]:
   box('Cherry',.12,.215*s,zz,.03,.35,h,.009)
   box('Oak',.143,.215*s,zz,.024,.283,h-.08,.008)
 box('Edging',.091,0,2.223,.116,1.17,.094,.007)
 for z in [.93,1.082]:
  rod('Brass',(.11,-.398,z),(.15,-.398,z),.04)
 ball('Brass',.184,-.398,.93,.037)
door(2.95,-3.42,0)
group('Paneling')
for j in range(23):box(random.choice(['Mahogany','Cherry','Cherry']),2.934,-1.875+j*.13,1.3,.05,.128,2.6,.0015)
box('Walnut',2.92,-.405,2.596,.09,3.09,.064,.006)
for y in [-1.97,1.10]:box('Edging',2.888,y,1.36,.138,.096,2.72,.005)
# The asymmetrical brick hearth
group('Fireplace')
box('Mortar',-2.807,0,.575,.276,2.82,1.05)
box('Mortar',-2.804,.61,1.965,.276,1.596,1.986)
for j in range(34):
 z=.099+j*.084+.042
 lo=-1.42 if j<12 else -.187
 a=lo
 while a<1.38:
  end=min(1.42,a+(.14 if a==lo and j%2 else r(.271,.316)))
  if end-a>.025:box('Brick'+str(random.randrange(6)),-2.678,(a+end)*.5,z,.179+r(-.012,.013),end-a-.011,.074+r(-.004,.003),.005)
  a=end
box('Slate',-2.568,0,.065,.793,3.02,.135,.022)
box('Slate',-2.548,-.786,1.125,.39,1.29,.072,.008)
box('Charcoal',-2.551,.55,.548,.123,1.146,.834,.009)
box('Burnt',-2.482,.55,.519,.03,1.044,.667)
for side in [-1,1]:
 box('Slate',-2.532,.55+.586*side,.583,.176,.088,.899,.009)
 box('Cast',-2.451,.55+.514*side,.505,.043,.028,.708,.004)
box('Slate',-2.53,.55,.978,.181,1.25,.102,.008)
for j in range(6):
 y=.187+j*.143
 rod('Walnut',(-2.485,y,.192),(-2.307,y+.065,.235),.067,.049)
 rod('Cast',(-2.301,y,.159),(-2.299,y,.318),.009)
box('Cast',-2.298,.565,.217,.024,.977,.037)
vase('Honey',-2.506,-1.135,1.16,.94)
vase('Bottle',-2.475,-.313,1.16,.71,2)
box('Walnut',-2.49,-.69,1.195,.172,.41,.068,.014)
box('Oak',-2.51,-.69,1.289,.123,.285,.186,.018)
for x,rad1,k in [(-2.51,.153,'Walnut'),(-2.433,.136,'Brass'),(-2.425,.115,'Milk')]:
 rod(k,(x,-.69,1.36),(x+.012,-.69,1.36),rad1,N=48)
for j in range(12):
 a=j*pi/6
 ball('Charcoal',-2.407,-.69+.099*sin(a),1.36+.099*cos(a),.005)
for a,t in [(1.26,.072),(4.87,.097)]:rod('Cast',(-2.4,-.69,1.36),(-2.4,-.69+t*sin(a),1.36+t*cos(a)),.005)
artprint(-2.914,-.799,1.937,.866,.655,2)
# Southwestern wall hanging
for j in range(17):
 a=j*2*pi/17;rod('Brass',(-2.545,.612,1.944),(-2.545,.612+sin(a)*.341,1.944+cos(a)*.341),.033,.007)
for k,x,q in [('Clay',-2.555,.203),('Honey',-2.527,.173)]:rod(k,(x,.612,1.944),(x+.033,.612,1.944),q,N=44)
# Folded green diamond screens
for s in [-1,1]:
 for j in range(2):
  group('Trellis',(-2.343+.11*(j%2),s*(1.807+j*.49),0),s*(.33 if j else -.33))
  for i in [-1,1]:
   box('Sage',0,i*.254,1.025,.053,.043,2.016,.005)
   box('Sage',0,0,1.079+i*.93,.053,.51,.054,.005)
  for sign in [-1,1]:
   for k in range(-2,16):
    z=k*.141+.09
    a=max(-.24,.17-z);b=min(.24,1.987-z)
    if a>=b:continue
    box('Sage',sign*.009,sign*(a+b)/2,z+(a+b)/2,.016,(b-a)*1.414,.027,.001,rx=sign*pi/4)
# Lamps & end tables
for y in [1.894,-3.92]:
 group('SideTable',(-1.89,y,0))
 for s in [-1,1]:
  for t in [-1,1]:rod('Oak',(s*.24,t*.23,.013),(s*.24,t*.23,.593),.014,.028)
 box('Oak',0,0,.207,.476,.467,.023,.005)
 box('Pecan',0,0,.608,.575,.556,.045,.009)
 lamp(-.052,0,.632,1.07);vase('Milk',.17,.134,.634,.62,1)

# Three-door hutch with muntins, serving dishes and greenery
def cabinet(x,y,z,ang=pi,wide=1.94):
 group('Hutch',(x,y,z),ang);w=wide
 box('Walnut',-.202,0,1.029,.056,w,1.968,.006)
 box('Oak',.006,0,.358,.492,w,.643,.009)
 for s in [-1,1]:
  box('Pecan',.008,s*(w/2-.022),1.35,.438,.046,1.355,.005)
 for j in range(5):box('Pecan',0,0,.696+.327*j,.493,w,.032,.005)
 for z1,h,b in [(2.026,.061,.55),(2.071,.029,.584),(.057,.092,.567),(.695,.052,.575)]:
  box('Oak',0,0,z1,b,w+.09,h,.009)
 for j in range(3):
  yy=(j-1)*w/3
  box('Pecan',.253,yy,.371,.038,w/3-.013,.529,.005)
  box('Oak',.268,yy,.371,.034,w/3-.101,.445,.012)
  ball('Brass',.305,yy+w/6-.093,.534,.017)
  for t in [-1,1]:
   box('Pecan',.248,yy+t*(w/6-.02),1.344,.042,.034,1.303,.003)
   box('Oak',.242,yy+t*w/18,1.344,.019,.016,1.303,.001)
  for t in range(5):box('Pecan',.237,yy,.697+t*.326,.037,w/3,.022,.002)
  for t in range(4):
   bot=.717+.327*t
   if (j+t)%3==0:
    for s in range(2):
     for b in range(3+s):
      lathe('Milk',.058,yy+(s-.5)*.24,bot+.021*b,[(0,.063),(.012,.091),(.019,.104),(.023,.107),(.024,.099),(.016,.076)])
   elif (j+t)%3==1:
    for s in range(3):vase(['Jade','Milk','Honey','Navy'][t],.04,yy+(s-1)*.172,bot,r(.67,.94),2)
   else:
    vase(['Navy','Jade','Milk','Bottle'][t],0,yy,bot,.95)
    for s in [-1,1]:vase('Milk',.087,yy+s*.18,bot,.76,1)
 plant(0,.026,2.088,1.14);plant(-.04,-.35,2.088,.7);plant(.01,.327,2.088,.68)
cabinet(2.643,0,0)
cabinet(-2.218,5.485,.13,-.768,1.23)
group('West')
artprint(-2.898,-3.66,1.683,1.01,.81,0)
group('East',(2.91,-2.433,0),pi)
artprint(0,0,1.632,.514,.607,1)
group('Console',(2.91,-2.383,0),pi)
box('Milk',.062,.137,1.12,.044,.094,.146,.006)
box('Edging',.094,.137,1.134,.028,.024,.044,.004,ry=-.32)
group('Entry',(2.91,-4.393,0),pi)
artprint(0,0,1.525,.615,.83,2)
plant(.372,0,0,1.46)
group('PorchSofa',(0,-4.293,0))
for i in [-1,1]:
 box('Cocoa',1.012*i,0,.426,.211,.905,.525,.086)
 for j in [-1,1]:box('Walnut',i*.945,.36*j,.1,.089,.092,.186,.012)
box('Cocoa',0,0,.24,2.015,.879,.264,.098)
for j in range(3):
 x=(j-1)*.603
 box('Sand',x,.067,.407,.599,.724,.191,.093)
 box('Cocoa',x,-.306,.642,.605,.298,.69,.129,rx=.116)
for s in [-1,1]:box('Woven',.684*s,-.067,.687,.406,.202,.45,.096,s*.319,rx=.25,ry=.245*s)
group('South')
artprint(-2.898,2.791,1.624,.393,.481,2)
# Keep one coordinate system for joinery, room batches and collision.
for script in ('kitchen','master','kids','garage','wing'):
 path=src/'Recipes'/(script+'.py')
 exec(compile(path.read_text(encoding='utf-8-sig'),str(path),'exec'))
# Bake planar UVs in local space, respecting grain direction
for o in list(sc.objects):
 me=o.data;k=me.materials[0].name
 if not table[k]['texture']:continue
 u=me.uv_layers.new();sc1=uvscale[k];off=r(-1,1)
 for f in me.polygons:
  axis=max(range(3),key=lambda j: abs(f.normal[j]))
  for li in f.loop_indices:
   x,y,z=me.vertices[me.loops[li].vertex_index].co
   a,b=[(y,z),(x,z),(x,y)][axis]
   if k=='Runner':val=(.5+x/1.93,.5+y/2.88)
   elif k.startswith('Print'):val=(.5+y/max(v.co.y for v in me.vertices)*.5,.5+z/max(v.co.z for v in me.vertices)*.5)
   else:val=(a/sc1+.5+off,b/sc1+.5)
   u.data[li].uv=val
# Generate a readable scene for Blender as well as a compact Unity import
for nm in ['Lounge','Rocker','Dining']:
 file=src/(nm+'.blend')
 if not file.exists():raise FileNotFoundError(file)
 with bpy.data.libraries.load(str(file),link=False) as (a,b):b.objects=a.objects
 for o in b.objects:
  if o and o.type in ['MESH','EMPTY','CURVE']:sc.collection.objects.link(o)
 for m in bpy.data.materials:
  if m.name in table or not m.name.startswith('Ln'):continue
  name=m.name.split('.')[0];p=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
  clr=''.join('%02x'%round(255*min(1,x**(1/2.2))) for x in p.inputs['Base Color'].default_value[:3])
  texture=next((n.image.name.split('.png')[0]+'.png' for n in m.node_tree.nodes if n.type=='TEX_IMAGE' and n.image and 'Normal' not in n.image.name),'')
  if (art/(name+'.png')).exists():texture=name+'.png'
  if texture:clr='ffffff'
  table[m.name]=dict(name=m.name,color='#'+clr,texture=texture,metallic=p.inputs['Metallic'].default_value,smoothness=1-p.inputs['Roughness'].default_value,glow=38 if 'Glow' in name else 0,flat='Glow' in name)
for path in (art).glob('Ln*.png'):
 import shutil
 if not (art/path.name).exists():shutil.copy(path,art/path.name)
bpy.context.view_layer.update()
dg=bpy.context.evaluated_depsgraph_get()
from collections import defaultdict
batches=defaultdict(list)
def data(seq,attr,size,dtype=np.float32):
 a=np.empty((len(seq),size),dtype);seq.foreach_get(attr,a.ravel());return a
for ob in list(sc.objects):
 if ob.type not in ['MESH','CURVE'] or ob.hide_render:continue
 o=ob.evaluated_get(dg);me=o.to_mesh()
 if not me.materials or not len(me.polygons):o.to_mesh_clear();continue
 me.calc_loop_triangles();V=data(me.vertices,'co',3);N=data(me.corner_normals,'vector',3);I=data(me.loops,'vertex_index',1,np.int32).ravel()
 U=data(me.uv_layers.active.data,'uv',2) if me.uv_layers.active else np.zeros((len(I),2))
 A=np.array(o.matrix_world,dtype='f');V=V@A[:3,:3].T+A[:3,3];N=N@np.linalg.inv(A[:3,:3]);N/=np.maximum(np.linalg.norm(N,axis=1,keepdims=True),.00001)
 F=data(me.loop_triangles,'loops',3,np.int32);M=data(me.loop_triangles,'material_index',1,np.int32).ravel()
 if np.linalg.det(A[:3,:3])>0:F=F[:,[0,2,1]]
 array=np.column_stack([V[I][:,[0,2,1]],N[:,[0,2,1]],U]).astype('<f4')
 for id in np.unique(M):
  k=me.materials[id].name
  if k not in table:raise KeyError(k)
  room=ob.get('zone','Lounge')
  batches[k if room=='Lounge' else room+'__'+k].append(array[F[M==id].ravel()])
 o.to_mesh_clear()
with gzip.GzipFile(art/'WhiteHouse.abq','wb',compresslevel=5,mtime=0) as f:
 def num(x):f.write(struct.pack('<i',x))
 num(len(batches))
 for k,arrays in batches.items():
  b=k.encode();num(len(b));f.write(b)
  a=np.concatenate(arrays);q,indices=np.unique(a.round(5),axis=0,return_inverse=True)
  num(len(q));num(len(a));f.write(q.astype('<f4').tobytes());f.write(indices.astype('<i4').tobytes())
print('EXPORT',len(sc.objects),len(batches),sum(len(a) for batch in batches.values() for a in batch)//3,flush=True)
(art/'House.json').write_text(json.dumps({'materials':list(table.values()),'blocks':blocks},indent=1))
sc.world=bpy.data.worlds.new("Sky");sc.world.color=(.35,.4,.52)
for name,loc,power,col,kind in [('Porch',(0,-4.3,2.36),126,(1,.85,.66),'POINT'),('Window',(-2.16,1.65,2.12),121,(1,.81,.56),'POINT'),('Diner',(0,4.25,1.67),104,(1,.68,.38),'POINT'),('Bounce',(1.45,-1.85,2.47),63,(1,.851,.668),'POINT')]:
 l=bpy.data.lights.new(name,kind);l.energy=power;l.color=col;l.shadow_soft_size=.42;o=bpy.data.objects.new(name,l);sc.collection.objects.link(o);o.location=loc
cam=bpy.data.objects.new('Interior',bpy.data.cameras.new('Interior'));sc.collection.objects.link(cam);sc.camera=cam;cam.data.lens=25
cam.location=(1.87,-3.625,1.632);cam.rotation_euler=(Vector((-.515,.76,1.123))-cam.location).to_track_quat('-Z','Y').to_euler()
sc.render.engine='CYCLES';sc.cycles.samples=16;sc.render.resolution_x=1440;sc.render.resolution_y=810
bpy.context.preferences.filepaths.save_version=0
for im in bpy.data.images:
 if im.filepath and not im.packed_file:im.filepath="//"+os.path.relpath(bpy.path.abspath(im.filepath),src).replace(chr(92),"/")
bpy.ops.wm.save_as_mainfile(filepath=str(src/'WhiteResidence.blend'),compress=True,relative_remap=False)
