"""Blender 5.3. Rebuild the bald JP head from the Tripo atlas and the Season 2 studio reference. See Handoff.md."""
import bpy, json, sys, random
import numpy as np
from pathlib import Path
from mathutils import Vector
from math import pi, sin, cos, radians

out=Path(__file__).resolve().parents[2]
tmp=out.parent/'work'/'jesse'
tmp.mkdir(exist_ok=True,parents=True)
assets=out/'Albuquerque'/'Assets'/'Actor'
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
scene.render.engine='CYCLES'
scene.cycles.samples=1
scene.cycles.use_denoising=False
scene.render.resolution_percentage=100
scene.render.image_settings.color_mode='RGB'
rand=random.Random(3107)
# Cross-sections measured in mm. Columns are height above the eyes, half width,
# back plane and frontal depth at nose centre, alae, eye, canthus, zygoma,
# lateral brow, temple and tragus. Positive frontal depth points towards -Y.
landmarks=np.array([
[-235,80,68, 64,63,62,60,55,47,38,26,13,1],
[-194,61,60, 58,57,56,54,49,43,35,23,10,0],
[-157,55,58, 55,54,53,52,48,42,35,24,11,0],
[-132,52,58, 56,55,54,53,48,42,35,24,12,1],
[-121,52,59, 61,61,59,56,50,43,35,25,11,1],
[-116,52,59, 73,72,69,62,53,44,37,25,12,2],
[-112,52,60, 82,81,79,71,55,45,38,27,13,3],
[-105,52,60, 88,87,85,81,71,52,42,30,17,4],
[-98,53,61, 89,89,87,83,78,66,50,33,19,5],
[-90,54,62, 86,86,85,82,77,70,62,46,23,5],
[-82,56,63, 87,87,86,85,80,76,68,54,32,6],
[-75,60,64, 90,90,90,87,83,76,69,58,41,9],
[-67,64,66, 94,94,93,90,86,79,71,60,43,11],
[-58,66,69, 96,96,95,93,88,81,73,62,43,12],
[-47,67,73, 99,98,97,96,90,83,74,61,41,10],
[-39,68,78, 99,99,98,97,92,86,78,63,43,7],
[-26,70,85, 99,99,98,96,94,89,80,63,40,4],
[-15,72,90, 99,98,97,94,93,90,82,64,38,3],
[-7,73,93, 99,98,96,92,91,88,81,65,41,3],
[0,74,94, 99,97,94,90,89,86,80,64,41,3],
[7,75,94, 102,101,98,96,94,92,84,67,43,3],
[14,76,94, 105,104,104,104,102,99,89,68,43,3],
[24,76,93, 104,103,103,102,100,95,85,67,41,3],
[39,74,88, 101,100,100,98,94,88,78,62,39,3],
[54,71,80, 95,95,94,91,86,79,69,55,34,2],
[69,65,69, 84,84,83,80,75,68,59,45,28,2],
[81,55,56, 71,70,69,66,61,54,46,35,22,1],
[92,43,42, 52,51,50,48,45,40,34,26,16,1],
[100,29,25, 34,34,33,32,30,27,23,18,11,1],
[104,14,10, 17,17,16,15,14,13,11,8,5,1],
[105,.2,-2.8, 3.2,3.2,3.2,3.2,3.2,3.1,3.1,3.1,3.0,3]
],float)
abscissa=np.array([0,.09,.19,.29,.43,.58,.73,.86,.956,1.])
def spline(t,k,v):
    # Shape-preserving Hermite interpolant with a harmonic tangent limiter.
    i=(np.searchsorted(k,t,side='right')-1).clip(0,len(k)-2)
    slope=np.diff(v,axis=-1)/np.diff(k)
    a,b=slope[...,:-1],slope[...,1:]
    m=np.where(a*b<=0,0,(2*a*b)/np.where(a+b==0,1,a+b))
    m=np.concatenate([slope[...,:1],m,slope[...,-1:]],axis=-1)
    dt=k[i+1]-k[i]
    r=((t-k[i])/dt).clip(0,1)
    take=lambda array,index:array[...,index]
    return (take(v,i)*(1+2*r)+take(m,i)*dt*r)*(1-r)**2+(take(v,i+1)*(3-2*r)+take(m,i+1)*dt*(r-1))*r*r
def smooth(t):
    t=np.clip(t,0.,1.)
    return t*t*(3-2*t)
def field(v,scale):
    return np.exp(-np.square(v/scale))
def lipline(u):
    return -65+1.35*field(u-8,8)-2.5*field(u-25,7)
def aperture(u):
    delta=u-31.25
    a=np.maximum(0,1-np.square(delta/14.65))
    return -.7+delta*.048+4.83*a**.78, -.7+delta*.045-4.21*a**.81
bridge=np.array([[-53,0,6],[-48,1,6],[-45,7,8],[-43,10.9,10.4],[-41,14.4,11.1],[-38,16.2,11.5],[-33,16.8,11.3],[-24,14.4,10.4],[-14,10.4,10.8],[-5,6.1,10.9],[5,1.4,11.1],[12,0,12.]])
def sculpture(x,z,base):
    u=abs(x);q=u-31.25
    offset,width=spline(z,bridge[:,0],bridge[:,1:].T)
    y=base+offset*field(u,width)**1.17
    ala=z+39-.13*(u-12)
    y+=9.65*field(u-12.4,5.6)*field(ala,6.65)
    y-=3.7*field(u-10.1,3.9)*field(ala+3.1,1.68)
    y-=1.4*field(u-18.5,2.1)*field(ala+1,6)
    y+=.94*field(u-3.1,2.3)*field(z+38,5.2)
    y-=1.16*field(u-19+.54*(z+42),4.35)*field(z+58,16)
    y+=1.38*field(u-5.8,2.1)*field(z+54.5,6.1)
    t=z-lipline(u)
    envelope=smooth((28.4-u)/12)
    y+=envelope*(2.92*field(t-2.6,3.7)+3.9*field(t+4.5,4.97)-2.63*field(t,.98))
    y-=2.2*field(u-24.8,3.6)*field(t,4.2)
    y-=1.76*field(z+79,3.7)*field(u,15)
    y-=1.1*field(u,4)*field(z+99,7)
    a,b=aperture(u)
    arc=field(q,14)
    y+=5.88*field(q,12.5)*field(z,8.8)
    y+=arc*(2.12*field(z-a-1.6,1.91)-1.21*field(z-a-3.8,1.04)+1.15*field(z-b+1,1.73)-1.13*field(z-b+5.9,2.21))
    y+=1.68*field(q,18)*field(z-11-.11*q,5.2)
    y-=.67*field(u-6,2.1)*field(z-21,8.5)
    y+=1.1*field(u-9,3.9)*field(z-17,7.7)
    y+=1.11*field(u-45,21)*field(z+24,18)
    y-=1.17*field(u-48,15)*field(z+56,19)
    y+=1.23*field(u-37-.33*(z+149),6)*field(z+147,35)
    y+=2.95*field(u,12)*field(z+153,11)
    return y
# Half oval sections, denser at the front. X interpolation uses a latitude
# to keep a rounded tangent at the parietal bones.
zaxis=np.r_[np.arange(-235,-118,3),np.arange(-118,-86,1),np.arange(-86,20,.81),np.arange(20,103,2.),104,105]
angle=np.r_[np.linspace(-pi,-pi/2,36,endpoint=False),np.arcsin(np.linspace(-1,1,161,endpoint=False)),np.linspace(pi/2,pi,36,endpoint=False)]
shape=spline(zaxis,landmarks[:,0],landmarks[:,1:].T).T
fx=abs(np.sin(angle))
d=np.array([spline(fx,abscissa,row[2:]) for row in shape])
# Rounded temples near the ends of the facial plate.
d=np.where(fx>.956,shape[:,-1,None]+(shape[:,-2,None]-shape[:,-1,None])*abs(np.cos(angle))/.29335,d)
X=shape[:,0,None]*np.sin(angle)
Z=np.broadcast_to(zaxis[:,None],X.shape)
fore=abs(angle)<=pi/2
# Fair the cage before applying eyelid folds and the central nasal relief.
D=np.where(fore,d,shape[:,-1,None]+(shape[:,1,None]+shape[:,-1,None])*np.cos(angle))
for values in (D,X):
    for iteration in range(36):
        delta=((np.roll(values,1,1)+np.roll(values,-1,1)-2*values)*.23)
        vertical=(values[2:]+values[:-2]-2*values[1:-1])*.24
        delta[1:-1]+=vertical
        delta*=.68+.21*smooth((-100-Z)/15)
        delta[:1]=0;delta[-1:]=0
        values+=delta
D+=smooth((1.56-abs(angle))/.38)*(sculpture(X,Z,D)-D)
A=np.broadcast_to(angle,D.shape)
# Lay the sternocleidomastoids from the mastoids to two sternoclavicular
# attachments, with a shallower groove alongside and the thyroid between.
a=abs(A)
tendon=a-(.28+.0128*(Z+180))
running=field(Z+142,59)
neck=(4.1*field(tendon,.21)-2.4*field(tendon-.24,.23)-1.9*field(tendon+.21,.21))*running
neck+=2.36*field(a-.16,.18)*field(Z+149,19)-2.9*field(a,.16)*field(Z+186,13)
neck-=2.34*field(a-1.43,.69)*field(Z+121,32)
neck+=5.9*field(a-1.68,.64)*field(Z+207,20)
neck-=1.57*field(a-1.34,.66)*field(Z+88,17)
neck+=1.27*field(a-1.63,.43)*field(Z+66,23)
X+=neck*np.sin(A)
D+=neck*np.cos(A)
D+=2.27*field(a-.34,.41)*field(Z+98,14)
D-=1.5*field(a,.57)*field(Z+129,11)
# Mandibular edge separates the lower cheek from the neck under the ear.
jawline=-113+45*smooth((a-.08)/1.58)
slope=Z-jawline
chin=field(a,.54)
jawside=field(a-1.10,.44)
ridge=(2.94*jawside+1.93*field(a-.57,.3))*field(slope-5,16)
dip=(3.2*jawside+2.7*field(a-.5,.33))*field(slope+12,15)
X+=(ridge-dip)*np.sin(A)
D+=(ridge-dip)*np.cos(A)-2.3*chin*field(Z+132,17)
# Round the transition from the angle of the jaw into the mental protuberance.
X+=np.sign(X)*1.25*field(a-.57,.28)*field(Z+103,10)
D+=1.14*field(a-.48,.26)*field(Z+102,11)
D+=2.43*chin*field(Z+99,13)+2.35*field(a,.46)*field(Z+69,11)
D-=3.4*field(a,.5)*field(Z-13,11)
D+=1.3*field(a-.58,.19)*field(Z+25,14)
D-=1.75*field(a-.72,.234)*field(Z+55,16)
D+=2.2*field(a,.48)*field(Z+46,6)
D+=1.85*field(X,10.5)*field(Z+33,7.3)*smooth((1.1-a)/.5)
D-=2.49*field(abs(X)-12,5.5)*field(Z+41,5)*smooth((1.1-a)/.5)
D+=1.4*field(abs(X)-5,10)*field(Z+54,6)*smooth((1.1-a)/.5)
D+=(.81*np.sin(X*.098)*field(Z+47,42)+.72*field(X-11,6)*field(Z+43,7))*smooth((1.38-a)/.45)
D+=.81*field(X+35,12)*field(Z-8,5)
X-=X*(.023*field(Z+49,33)+.025*field(Z-1,24)+.067*field(Z+70,26))
def depth(x,z):
    row=np.interp(z,zaxis,np.arange(len(zaxis)))
    j=min(len(zaxis)-2,int(row))
    def y(i):return np.interp(x,X[i,36:198],D[i,36:198])
    return float(y(j)+(row-j)*(y(j+1)-y(j)))

catalog=[]
def material(s,c,rough=.62):
    name='JPFace'+s
    m=bpy.data.materials.new(name=name)
    m.use_nodes=True
    v=tuple((u/255)**2.2 for u in bytes.fromhex(c))+(1.,)
    m.diffuse_color=v
    n=m.node_tree.nodes.get('Principled BSDF')
    n.inputs['Base Color'].default_value=v
    n.inputs['Roughness'].default_value=rough
    catalog.append(dict(name=name,color='#'+c,smoothness=1-rough,metallic=0,texture=''))
    return m
def mesh(name,verts,faces,materials,indices=None):
    data=bpy.data.meshes.new(name)
    data.from_pydata(verts,[],faces)
    data.update()
    for m in materials:data.materials.append(m)
    if indices is not None:data.polygons.foreach_set('material_index',np.array(indices,'i'))
    data.polygons.foreach_set('use_smooth',np.ones(len(faces),bool))
    obj=bpy.data.objects.new(name,data)
    scene.collection.objects.link(obj)
    return obj
points=np.dstack([X,-D,Z+1685]).reshape((-1,3))*.001
rows,cols=X.shape
q=np.arange((rows-1)*cols).reshape((rows-1,cols))
right=np.roll(q,-1,axis=1)
faces=np.dstack([q,right,right+cols,q+cols]).reshape((-1,4)).tolist()
faces.extend([list(range(cols-1,-1,-1)),list(range(len(points)-cols,len(points)))])
baker=material('Reflectance','ffffff')
catalog.clear()
skull=mesh('JP • Face',points,faces,[baker])
data=skull.data
bpy.context.view_layer.objects.active=skull
skull.select_set(True)
ids=np.empty(len(data.loops),'i')
data.loops.foreach_get('vertex_index',ids)
def coords(s,u,v,seam=False):
    arr=np.stack(np.broadcast_arrays(u,v),axis=-1).reshape((-1,2))[ids]
    if seam:
        sides=arr[:q.size*4].reshape((rows-1,cols,4,2))
        sides[:,-1,1:3,0]=1.
        arr[q.size*4:]=.0001
    layer=data.uv_layers.new(name=s)
    layer.data.foreach_set('uv',arr.astype('f').ravel())
coords('Surface',np.arange(cols)/cols,(Z+235)/340,True)
def coefficient(name,t):
    a=data.attributes.new(name,'FLOAT','POINT')
    a.data.foreach_set('value',np.clip(t,0.,1.).astype('f').ravel())
    n=make('Attribute')
    n.attribute_name=name
    return n.outputs['Fac']
tree=baker.node_tree
def make(t):return tree.nodes.new('ShaderNode'+t)
def wire(pin,source):
    if isinstance(source,(tuple,int,float)):pin.default_value=source
    else:tree.links.new(source,pin)
def blend(a,b,t,op='MIX'):
    n=make('MixRGB');n.blend_type=op
    wire(n.inputs[0],t);wire(n.inputs[1],a);wire(n.inputs[2],b)
    return n.outputs[0]
atlas=bpy.data.images.load(str(assets/'JPAtlas.png'))
def chip(name,x,y):
    coords(name,x/2048,1-y/2048)
    uv=make('UVMap');uv.uv_map=name
    tex=make('TexImage');tex.image=atlas
    wire(tex.inputs[0],uv.outputs[0])
    return tex.outputs[0]
u=abs(X);angleabs=abs(A)
face=smooth((1.45-angleabs)/.46)
base=chip('Nape',1146+28*np.sin(.07*X+.09*D),255+4*np.sin(.097*Z+.08*D))
base=blend(base,(1.,.839,.72,1.),.86,'MULTIPLY')
# Separate UV islands in the atlas. Cheek and eyelid rotate 180 degrees,
# mouth rotates a quarter turn, and the jaw wraps behind the ear.
dx=u-31.25
ex=647.2-dx*1.04+.42*Z+9*field(u,17)*field(Z+38,12)
ey=128+.42*dx+1.15*Z
cheek=chip('Orbit',ex,ey)
safe=smooth((ex-607)/13)*smooth((684-ex)/8)*smooth((150-ey)/8)*smooth((ey-84)/12)
safe*=smooth((Z+53)/10)*smooth((17-Z)/10)*smooth((53-u)/12)
safe*=1-smooth((22-u)/9)*smooth((Z+14)/8)
# Do not leave a second iris on the stationary skin beneath the moving lids.
safe*=1-smooth((18-abs(dx))/4)*smooth((10-abs(Z+.62))/3.5)
pigment=blend(base,cheek,coefficient('OrbitMix',safe*face*(.24+.74*field(Z,12))))
jaw=chip('Jaw',1925+.23*u+.13*D,111+.22*(Z+80)+.016*u+.09*D)
beard=smooth((-Z-92+.012*u**2)/19)*smooth((Z+120-.006*u*u)/21)
beard*=smooth((1.96-angleabs)/.54)
beard=np.maximum(beard,field(Z+83,3.8)*field(u,10)*face)
pigment=blend(pigment,jaw,coefficient('JawMix',.29*beard))
t=Z-lipline(u)
lips=chip('Vermilion',1981+u*.49+.89*t,1249+.73*u-.24*t)
pigment=blend(pigment,lips,coefficient('LipMix',face*smooth((26-u)/8)*smooth((9-abs(t))/4)))
dark=.81*field(Z-10.6-.096*dx,3.8)*field(dx,21)
dark+=.38*field(Z-5,10)*field(dx,18.3)
dark+=.74*field(Z+42-.11*(u-12),2.1)*field(u-10.9,4.7)
dark+=.23*field(Z+39,8)*field(u-18,3)
dark+=.39*field(t,.99)*smooth((26-u)/8)
dark+=.26*field(Z+57+.19*u,5.6)*smooth((25-u)/8)
dark+=.31*field(u-25,3)*field(Z+67,4)
dark+=.08*field(u-21+.44*(Z+47),4)*field(Z+55,13)
dark+=.11*field(Z-16,9)*field(u-6,9)+.14*field(Z+7,2.2)*field(dx,14)
dark+=.16*field(Z+45,4)*field(u,14)+.13*field(u-12,5)*field(Z+30,10)
pigment=blend(pigment,(.031,.016,.009,1.),coefficient('Form',dark*face+.13*beard+.08*field(tendon-.24,.32)*running+.077*field(angleabs-1.05,.52)*field(Z+82,18)))
# Calibrated second projection. Keep the studio photo off the neck and temples.
reference=tmp/'studio.webp'
if not reference.exists():
    raise FileNotFoundError(f'Provide the 405 x 540 Season 2 gallery image at {reference} (see Handoff.md).')
portrait=bpy.data.images.load(str(reference))
assert tuple(portrait.size)==(405,540)
xp=189.55+1.406*X+.61*np.sin(.052*Z)-1.9*field(Z+65,13)+.58*field(X,10)
yp=np.interp(Z,[-235,-122,-111,-100,-82,-65,-46,-40,-10,0,10,35,65,84,105],
            [510,420,405,392,369,346,319,308,265,250,235,195,150,119,76])
yp+=.006*X+.44*field(X-32,14)+.002*X**2*field(Z+106,21)
# Match the photo brows, moustache and outer beard to the actual fiber roots.
yp+=3.8*field(Z-12.5,5)*field(dx,21)-2.4*field(Z+54+.25*u,6.6)*field(u,28)
xp-=.103*X*field(Z+76,24)*field(u-45,17)
coords('StudioUV',xp/405,1-yp/540)
uv=make('UVMap');uv.uv_map='StudioUV'
shot=make('TexImage');shot.image=portrait;shot.interpolation='Cubic'
wire(shot.inputs[0],uv.outputs[0])
tint=blend(shot.outputs[0],(1.13,1.016,.972,1),1.,'MULTIPLY')
mask=smooth((1.31-angleabs)/.44)*smooth((80-Z)/21)*smooth((slope+23)/26)*smooth((98-abs(xp-189.5))/18)
# Compensate for broad studio highlights baked into the reference.
shade=.73+.52*field(X+6,47)*field(Z-28,35)-.24*field(Z+94,22)
shade+=.15*field(X+23,23)*field(Z+18,18)
light=blend((1.49,1.48,1.46,1),(.82,.83,.85,1),coefficient('Gain',shade*.84))
tint=blend(tint,light,.93,'MULTIPLY')
# Never project the photographed iris onto the raised lid or into the canthi.
upper,lower=aperture(u)
window=smooth((16.2-abs(dx))/4)*smooth((upper+3.3-Z)/2.4)*smooth((Z-lower+2.6)/2.)
mask*=1-window
mask*=.87+.09*field(Z+27,37)-.24*field(Z+92,25)
mask*=1-.47*field(u-23,12)*field(Z+56,7)-.27*field(u-41,15)*field(Z+70,14)
pigment=blend(pigment,tint,coefficient('StudioMix',mask))

# Coherent anatomical masks. Distances are in millimetres on the base cage.
rim=field(dx,14)*field(Z-lower+.8,1.52)*face
lid=field(dx,18)*field(Z+2,9)*face
ala=field(Z+35,15)*field(u,17)*face
lip=face*smooth((26-u)/8)*smooth((8.5-abs(t+.9))/3.2)
flush=field(u-42,20)*field(Z+25,20)*face
moustache=field(Z+56+.21*u,3.83)*smooth((25-u)/6)*face
chinshade=beard+.83*moustache+.25*field(Z+64,9)*field(u-24,4)*face
chinshade+=.39*field(slope-21,13)*field(angleabs-.73,.43)
pigment=blend(pigment,(.19,.115,.084,1.),coefficient('Whiskers',.54*moustache))
edge=field(t,.65)*smooth((26-u)/5)*face
edge+=.62*field(u-11,4.1)*field(Z+41-.12*(u-12),.99)*face
pigment=blend(pigment,(.027,.007,.006,1.),coefficient('Mucosa',edge*.56))
pigment=blend(pigment,(1.13,.91,.87,1.),coefficient('Flush',.69*flush+.69*ala+.65*rim),'MULTIPLY')
pigment=blend(pigment,(.87,.947,1.036,1.),coefficient('Stubble',chinshade),'MULTIPLY')
pigment=blend(pigment,(1.00,.966,.999,1.),coefficient('LipTone',.72*lip),'MULTIPLY')
# Vary the width of the folds as they run away from the lower eyelid.
folds=.50*field(Z-lower+5.3+.04*dx,.82)*field(dx+1.9,13)
folds+=.31*field(Z-lower+8.8+.16*dx,.71)*field(dx-3,11)
folds+=.36*field(Z+2+.28*(u-47),.83)*field(u-50,6)
folds+=.28*field(Z+3.1+.52*(u-47),.69)*field(u-50,5)
folds+=.14*field(Z-36+.0017*X*X+.32*np.sin(X*.38),1.26)*field(X+9,33)
folds+=.12*field(Z-29+.0023*X*X+.27*np.sin(X*.42),1.21)*field(X-4,38)
folds+=.56*field(u-6.4+.1*(Z-16),.88)*field(Z-18,6)
folds+=.29*field(u-19+.54*(Z+42),1.14)*field(Z+52,14)
folds=coefficient('Creases',folds*face)
pigment=blend(pigment,(.74,.65,.59,1.),folds,'MULTIPLY')

# Object space keeps follicles circular along the jaw despite UV stretching.
position=make('TexCoord').outputs['Object']
def math_node(op,x,y):
    m=make('Math')
    m.operation=op
    wire(m.inputs[0],x);wire(m.inputs[1],y)
    return m.outputs[0]
def organic(f,detail=2.,vector=position):
    n=make('TexNoise')
    wire(n.inputs['Vector'],vector)
    wire(n.inputs['Scale'],f)
    wire(n.inputs['Detail'],detail)
    return n.outputs[0]
def follicles(f,width):
    n=make('TexVoronoi')
    wire(n.inputs['Vector'],position)
    wire(n.inputs['Scale'],f)
    m=make('MapRange')
    m.interpolation_type='SMOOTHSTEP'
    wire(m.inputs[0],n.outputs['Distance'])
    wire(m.inputs['From Max'],width)
    wire(m.inputs['To Min'],1.)
    wire(m.inputs['To Max'],0.)
    return m.outputs[0]
# Soft pigmentation at the roots follows the same measured hairline as the groom.
rootangle=abs(np.arctan2(X,D-4))
hairline=np.interp(rootangle,[0,.27,.55,.71,.83,.91,1.04,1.14,1.24,1.31,1.45,1.61,1.81,1.96,2.12,2.29,2.65,pi],
                  [1755,1756,1756,1746,1736,1710,1695,1679,1673,1686,1702,1703,1695,1668,1649,1625,1618,1614])
theta=np.arctan2(X,D-4)
hairline+=1.4*np.sin(8*theta)+.84*np.sin(21*theta)+.38*np.sin(41*theta)+2*np.sin(theta)
growth=smooth((Z+1685-hairline+7.5)/13)
pigment=blend(pigment,(.033,.022,.016,1.),coefficient('Roots',growth*.96))

# Discrete pore openings on a finer grain, shallower on lids and lips.
oil=(.79*field(X,38)*field(Z-27,24)+.89*field(u,10)*field(Z+15,23))*face+.89*ala
oil+=.53*flush+.46*field(X,21)*field(Z+97,13)*face
amplitude=(.58+.21*oil+.17*flush-.30*lid-.41*lip)*(1-.32*growth)
pores=math_node('MULTIPLY',follicles(1150,.38),coefficient('PoreDepth',amplitude))
grain=organic(1900,1.)
mottle=organic(141)
fine=organic(528)
specks=math_node('MULTIPLY',follicles(590,.22),coefficient('BeardRoots',chinshade))
stretch=make('VectorMath')
stretch.operation='MULTIPLY'
wire(stretch.inputs[0],position);wire(stretch.inputs[1],(1.,.23,.25))
ridges=organic(988,1.,stretch.outputs[0])
grooves=math_node('MULTIPLY',math_node('SUBTRACT',ridges,.5),coefficient('LipGrooves',lip))
pigment=blend(pigment,blend((.81,.75,.73,1.),(1.18,1.22,1.24,1.),mottle),.36,'MULTIPLY')
pigment=blend(pigment,blend((.73,.69,.66,1.),(1.26,1.29,1.30,1.),fine),.48,'MULTIPLY')
# A few irregular, muted lentigines along the bridge and outer cheeks.
freckles=follicles(131,.134)
freckles=math_node('MULTIPLY',freckles,organic(278))
freckles=math_node('MULTIPLY',freckles,coefficient('Sun',.19*oil+.56*flush+.08*face))
pigment=blend(pigment,(.50,.36,.25,1.),freckles,'MULTIPLY')
pigment=blend(pigment,(.85,.78,.72,1.),pores,'MULTIPLY')
pigment=blend(pigment,(.50,.48,.46,1.),specks,'MULTIPLY')
# Very fine lip furrows and grey-beige hair follicles break up the low-res projection.
pigment=blend(pigment,(.62,.49,.42,1.),grooves,'MULTIPLY')
pigment=blend(pigment,(.91,.929,.937,1.),.86,'MULTIPLY')
height=math_node('ADD',math_node('MULTIPLY',grain,.28),math_node('MULTIPLY',fine,.35))
height=math_node('ADD',height,math_node('MULTIPLY',grooves,1.65))
height=math_node('SUBTRACT',height,math_node('MULTIPLY',folds,3.8))
height=math_node('SUBTRACT',height,math_node('MULTIPLY',pores,.61))
height=math_node('SUBTRACT',height,math_node('MULTIPLY',specks,.29))
# Oil film and hydrated lip highlights stay independent of pigmentation.
film=.38+.121*np.minimum(1,oil)+.14*lip+.068*lid+.057*rim-.057*chinshade-.047*growth
film=coefficient('SurfaceFilm',np.clip(film,.30,.525))
for noise,weight in [(grain,.067),(mottle,.125),(fine,.091)]:
    film=math_node('ADD',film,math_node('MULTIPLY',math_node('SUBTRACT',noise,.5),weight))
film=math_node('SUBTRACT',film,math_node('MULTIPLY',pores,.105))
em=make('Emission')
wire(em.inputs[0],pigment)
surfaceout=tree.nodes['Material Output'].inputs[0]
wire(surfaceout,em.outputs[0])
data.uv_layers.active_index=0
data.uv_layers[0].active_render=True
def texture(suffix,mode,mask=False):
    image=bpy.data.images.new('JPFace'+suffix,2048,1536,alpha=mask)
    if mode=='NORMAL' or mask:image.colorspace_settings.name='Non-Color'
    image.filepath_raw=str(assets/(image.name+'.png'))
    target=make('TexImage')
    target.image=image
    tree.nodes.active=target
    bpy.ops.object.bake(type=mode,margin=5)
    if mask:
        # HDRP Lit mask channels: metallic, AO, detail, smoothness.
        rgba=np.empty((image.size[0]*image.size[1],4),'f')
        image.pixels.foreach_get(rgba.ravel())
        rgba[:,3]=np.clip(rgba[:,0],.28,.54)
        rgba[:,:3]=[0.,1.,1.]
        image.alpha_mode='CHANNEL_PACKED'
        image.pixels.foreach_set(rgba.ravel())
        image.update()
    image.save();image.pack()
    return image
color=texture('','EMIT')
wire(em.inputs[0],film)
packed=texture('_Mask','EMIT',mask=True)
normal=make('Bump')
normal.inputs['Distance'].default_value=.000225
normal.inputs['Strength'].default_value=.56
wire(normal.inputs['Height'],height)
p=tree.nodes['Principled BSDF']
wire(p.inputs['Normal'],normal.outputs[0])
wire(surfaceout,p.outputs[0])
bump=texture('_Normal','NORMAL')
for name in ['JawMix','LipMix','OrbitMix','Form','Gain','StudioMix','Roots','Flush','Stubble','Whiskers',
             'Mucosa','LipTone','Creases','PoreDepth','BeardRoots','LipGrooves','Sun','SurfaceFilm']:
    data.attributes.remove(data.attributes[name])
for name in ['Jaw','Vermilion','Orbit','Nape','StudioUV']:data.uv_layers.remove(data.uv_layers[name])
skin=material('','ffffff',.56)
catalog[-1]['texture']='JPFace.png'
data.materials[0]=skin
bpy.data.materials.remove(baker,do_unlink=True)
bpy.data.images.remove(portrait)
tree=skin.node_tree
p=tree.nodes['Principled BSDF']
tx=make('TexImage');tx.image=color
wire(p.inputs[0],tx.outputs[0])
tx=make('TexImage');tx.image=packed
wire(p.inputs['Roughness'],math_node('SUBTRACT',1.,tx.outputs['Alpha']))
p.inputs['Subsurface Weight'].default_value=.075
p.inputs['Subsurface Scale'].default_value=.00135
tx=make('TexImage');tx.image=bump
nm=make('NormalMap')
wire(nm.inputs['Color'],tx.outputs[0]);wire(p.inputs['Normal'],nm.outputs[0])

# Layered ocular surfaces, lashes and stubble. The pinnae are separate assets.
exec((out/'SourceArt/Recipes/jesse_eyes.py').read_text(encoding='utf-8-sig'),globals())
palette=[material('Brow','34241e',.72),material('Copper','49332a',.75)]
vtx=[];polys=[];pids=[]
def vertex(x,d,z):
    vtx.append((x*.001,-d*.001,(1685+z)*.001))
def panel(poly,mat):
    polys.append(tuple(poly));pids.append(mat)
def fiber(path,size,m):
    route=[Vector(p) for p in path]
    for j,p in enumerate(route):
        t=(route[min(j+1,len(route)-1)]-route[max(0,j-1)]).normalized()
        if not j:axis=t.orthogonal()
        axis=t.cross(axis.cross(t)).normalized()
        second=t.cross(axis)
        start=len(vtx)
        for k in range(3):
            p1=p+float(size[j])*(axis*cos(k*2*pi/3)+second*sin(k*2*pi/3))
            vertex(*p1)
        if j:
            for k in range(3):
                i=start+k;w=start+(k+1)%3
                panel([i-3,w-3,w,i],m)
for S in [-1,1]:
    for j in range(168):
        x=rand.uniform(11,50)
        z=9.14+.15*(x-13)-.024*max(x-34,0)**2+rand.gauss(0,1.20)
        dx=rand.uniform(2.5,4.8);dz=rand.uniform(1.3,1.9)-.075*(x-18)
        fiber([(S*(x+t*dx),depth(x+t*dx,z+t*dz)+.26+.32*sin(t*pi),z+t*dz) for t in (0.,.5,1.)],[.082,.106,.017],rand.choice([0,0,1]))
    for j in range(2480):
        t=rand.random()
        if t<.151:
            x=rand.uniform(.04,26.8)
            z=rand.uniform(-58.0-.17*x,-50.1-.33*x)+rand.gauss(0,1.02)
            dx=rand.uniform(-.25,1.37)+.047*x
        elif t<.54:
            x=rand.uniform(0,36);z=rand.uniform(-111+.004*x*x,-91+.005*x*x);dx=rand.uniform(-.88,.13)
        elif t<.57:
            x=abs(rand.gauss(0,5));z=rand.uniform(-85,-79);dx=rand.uniform(-.56,.19)
        else:
            x=rand.uniform(22,67.1);z=rand.uniform(-115+.006*x*x,-86+.011*x*x+rand.uniform(-5,5))
            dx=rand.uniform(-1.32,-.41)
        if x>np.interp(z,zaxis,shape[:,0])-4:continue
        dz=rand.uniform(-2.46,-1.08) if t<.151 else rand.uniform(-2.11,-.89)
        if abs(depth(x,z)-depth(x+dx,z+dz))>4.5:continue
        if t<.151:
            fiber([(S*(x+w*dx),depth(x+w*dx,z+w*dz)+h,z+w*dz) for w,h in [(0,.02),(.45,.58),(1.,.79)]],
                  [.048,.052,.013],rand.choice([0,1,1]))
        else:
            fiber([(S*x,depth(x,z)+.03,z),(S*(x+dx),depth(x+dx,z+dz)+.61,z+dz)],[rand.uniform(.044,.075),.018],rand.choice([0,1,1]))
features=mesh('JP • Expression',vtx,polys,palette,pids)
features.data.uv_layers.new(name='Surface')
import bmesh
bm=bmesh.new();bm.from_mesh(features.data)
bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(features.data);bm.free()

bpy.ops.outliner.orphans_purge(do_recursive=True)
bpy.context.preferences.filepaths.save_version=0
(tmp/'face.json').write_text(json.dumps({'materials':catalog},indent=2))
bpy.ops.wm.save_as_mainfile(filepath=str(tmp/'face.blend'),compress=True)
if '--preview' in sys.argv:
    scene.world=bpy.data.worlds.new('Studio')
    scene.world.color=(.075,.075,.075)
    scene.render.resolution_x=538;scene.render.resolution_y=588
    scene.cycles.samples=6
    scene.cycles.use_denoising=True
    scene.view_settings.look='AgX - Medium High Contrast'
    bpy.ops.object.camera_add()
    cam=bpy.context.object
    scene.camera=cam
    cam.data.lens=107
    target=Vector((0,-.013,1.665))
    for angle,s in [(0,'portrait'),(85,'profile'),(-43,'threequarter'),(181,'neck')]:
        a=radians(angle)
        normal=Vector((sin(a),-cos(a),0))
        side=Vector((cos(a),sin(a),0))
        def place(obj,x,d,z):
            obj.location=target+side*x+normal*d+Vector((0,0,z))
            obj.rotation_euler=(target-obj.location).to_track_quat('-Z','Y').to_euler()
        place(cam,0,.91,.022)
        lights=[]
        for x,d,z,power,size,col in [(-.45,.54,.49,14,.62,(1,.89,.76)),(.41,.44,.20,6,.45,(.82,.91,1)),(.39,-.25,.33,15,.43,(1,.83,.68)),(-.33,-.12,.03,4,.37,(.64,.77,1))]:
            bpy.ops.object.light_add(type='AREA')
            light=bpy.context.object
            light.data.energy=power
            light.data.size=size
            light.data.color=col
            place(light,x,d,z)
            lights.append(light)
        scene.render.filepath=str(tmp/('face_'+s+'.png'))
        bpy.ops.render.render(write_still=True)
        for light in lights:bpy.data.objects.remove(light,do_unlink=True)
