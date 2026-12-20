"""Blender 5.3. Rebuild the two auricles, with atlas-backed pigmentation.
Run with --background --factory-startup --python jesse_ears.py -- --preview.
The optional preview appends the detached skull only after saving ears.blend.
"""
from pathlib import Path
import math,sys,json
import bpy,bmesh
import numpy as np
from mathutils import Vector

source=Path(__file__).resolve().parents[2]
work=source.parent/'work'/'jesse'
folder=source/'Albuquerque'/'Assets'/'Actor'
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene
sc.render.engine='CYCLES'
sc.cycles.samples=1
sc.cycles.use_denoising=False
sc.render.image_settings.color_mode='RGB'
sc.render.resolution_percentage=100

# A fitted posterior/anterior cross-section in millimetres. Y goes towards
# the occiput and Z is above the centre of the pinna. The upper helix is free,
# the lobe is semi-attached. The meatus sits anterior to the polar origin.
edge=[(-13,15),(-11,21),(-7,25.9),(-1,29.3),(6.1,30.4),(12.4,29.1),(17.4,25.5),
      (20.6,19.1),(21.2,12.5),(19.9,5.9),(17.1,-.8),(13.6,-7.2),(9.5,-13),
      (5.4,-18.2),(1.6,-24),(-2.6,-28.3),(-7.3,-30.4),(-11.8,-29.4),(-15,-25.5),
      (-15.7,-20.4),(-15.2,-14.5),(-15.8,-10.9),(-17.2,-7),(-16.9,-2.6),
      (-14.6,2.1),(-13.8,7.8)]
# Centrelines for the anterior root, antihelix, crura and fossa.
def spline(points,count,closed=False):
    arr=np.array(points,dtype=float)
    grid=np.linspace(0,len(arr) if closed else len(arr)-1,count,endpoint=not closed)
    n=grid.astype(int)
    a,b,c,d=[arr[(n+k)%len(arr) if closed else np.clip(n+k,0,len(arr)-1)] for k in (-1,0,1,2)]
    t=(grid-n)[:,None]
    return b+.5*t*((c-a)+t*(2*a-5*b+4*c-d+t*(3*b-3*c+d-a)))
M,L=132,83
p=spline(edge,M,True)
theta=np.linspace(-math.pi/2+.011,math.pi/2-.011,L)[:,None]
r=np.cos(theta)
s=np.sin(theta)
Y=-2+(p[None,:,0]+2)*r
Z=-2+(p[None,:,1]+2)*r
def ease(t):
    x=np.clip(t,0.,1.)
    return (3-2*x)*x*x
def g(t,w):return np.exp(-np.square(t/w))
def point(y,z,a,b):return g(Y-y,a)*g(Z-z,b)
def tube(coords,width):
    result=np.zeros_like(Y)+9999.
    path=spline(coords,len(coords)*4)
    for (a,b),(c,d) in zip(path,path[1:]):
        dy,dz=c-a,d-b
        t=np.clip(((Y-a)*dy+(Z-b)*dz)/(dy*dy+dz*dz),0,1)
        result=np.minimum(result,(Y-a-t*dy)**2+(Z-b-t*dz)**2)
    return np.exp(-result/(width*width))
# Soft cartilage under the free rim. The outer trough is shallower at the lobe.
front=ease(s/.46)
helix_mask=ease((Z+24)/17)*(1-ease((-Y-8)/5)*ease((13-Z)/10))
helix=g(r-.907,.119)*helix_mask
scapha=g(r-.70,.117)*helix_mask
stem=tube([(-.8,-13.2),(3.1,-10),(5.5,-6),(7.7,-.6),(8.7,4.7),(8.3,9.3)],3.1)
superior=tube([(8.4,8.5),(6,12.5),(5.5,16),(5.7,19.5)],2.43)
inferior=tube([(8.4,8.8),(4.1,10.6),(-1.1,11.4),(-5.3,10.6)],2.72)
crux=tube([(-12.2,15),(-11.6,10),(-9,6.6),(-5.3,4.9),(-2.2,3.3)],2.12)
triangular=point(.15,15.3,4.7,3.8)
concha=point(-1.5,-2.6,8.1,8.7)
canal=point(-6.7,-5.5,4.,3.55)
bowl=point(-1.6,6.95,6.2,3.45)
tragus=point(-11.34,-3.01,3.45,5.2)
anti=point(-3.1,-13.7,5.1,4.2)
notch=point(-8.66,-10.52,3.1,3.91)
lobe=point(-8.1,-22.3,7.2,6.6)
# Thickness varies over the cartilage. Smooth maximum at the three-way fork
# keeps the upper and lower branches joined without a protruding knot.
fork=np.maximum.reduce((stem,superior*.93,inferior*.89))
fork=.79*fork+.21*(stem+superior+inferior)
model=4.52*helix-2.71*scapha+3.45*fork+2.96*crux-2.73*triangular
model+=-4.1*concha-2.85*canal-2.1*bowl+4.12*tragus+1.6*anti-2.71*notch+1.65*lobe
X=75.63+.306*Y+.096*Z+6.85*s+front*model
X+=1.36*point(4,22,18,14)-.98*ease((-Y-8)/7)
X+=ease(-s/.46)*(2.2*concha-1.6*fork-.6*helix-3*point(-6,-1,9,23))
# Rounding over the scapha and lobe; close the root behind the temple.
X+=.65*point(-9,-25,7,6)-.8*point(-13,-16,3,7)
X+=1.65*point(-5,-1,8,11)*front
X-=.74*point(-1,-14,8,5.2)*front
X+=.84*point(4,3,5.5,9)*front
X-=1.01*point(-11,14,6,6)
X-=1.03*point(1.,16.,3.7,4.8)*front
X+=1.17*point(5,14,4.2,5.4)*front
Y=Y+front*(-.34*tragus+.52*anti-.53*helix)
Z=Z+front*(-.51*helix+.49*crux)
for _ in range(5):
    for a in [X,Y,Z]:
        a[1:-1]+=.14*(np.roll(a,1,axis=1)[1:-1]+np.roll(a,-1,axis=1)[1:-1]+a[:-2]+a[2:]-4*a[1:-1])
# Paint local red and occlusion components as shader inputs, then bake each
# surface to a shared UV map. The two sides are mirrored instances.
shadow=front*(.41*scapha+.32*triangular+.6*concha+.54*canal+.42*bowl+.34*notch)
shadow+=.11*ease(-s/.21)+.085*ease((-Y-8)/7)
redness=np.minimum(1,.27+.54*helix+.3*lobe+.44*concha+.17*fork)
verts=np.stack([X,Y-6,Z+1669],axis=2).reshape(-1,3)*.001
quads=[]
for i in range(L-1):
    for j in range(M):
        a,b=i*M+j,i*M+(j+1)%M
        quads.append([a,b,b+M,a+M])
quads.extend([list(range(M)),list(range(M*(L-1),M*L))])
geo=bpy.data.meshes.new('Auricle R')
geo.from_pydata(verts,[],quads)
geo.update()
b=bmesh.new()
b.from_mesh(geo)
bmesh.ops.recalc_face_normals(b,faces=list(b.faces))
if b.calc_volume(signed=True)<0:bmesh.ops.reverse_faces(b,faces=list(b.faces))
assert all(e.is_manifold for e in b.edges)
print('volume',b.calc_volume(signed=True),'triangles',sum(len(f.verts)-2 for f in b.faces))
b.to_mesh(geo);b.free()
geo.polygons.foreach_set('use_smooth',np.ones(len(quads),bool))
auricle=bpy.data.objects.new('JP • Ear R',geo)
sc.collection.objects.link(auricle)
bpy.context.view_layer.objects.active=auricle
auricle.select_set(True)
indices=np.empty(len(geo.loops),'i')
geo.loops.foreach_get('vertex_index',indices)
def uv(name,x,y):
    a=geo.uv_layers.new(name=name)
    values=np.stack([x,y],axis=-1).reshape(-1,2)[indices]
    if name=='Surface':
        # The adjacent projections share geometry along the helix, not UVs.
        first=(L//2)*M*4
        values[:first,0]+=.5
        values[-2*M:-M,0]+=.5
    a.data.foreach_set('uv',values.astype('f').ravel())
uv('Surface',(Y+20)/88,(Z+33)/66)
uv('Tripo',(1209-.41*Y-.121*Z)/2048,1-(313+.405*Z-.085*Y)/2048)
geo.uv_layers.active_index=0;geo.uv_layers[0].active_render=True
m=bpy.data.materials.new('EarBake');m.use_nodes=True
geo.materials.append(m)
tree=m.node_tree
def node(k):return tree.nodes.new('ShaderNode'+k)
def plug(pin,value):
    if isinstance(value,(int,float,tuple)):pin.default_value=value
    else:tree.links.new(value,pin)
def factor(name,values):
    a=geo.attributes.new(name,'FLOAT','POINT')
    a.data.foreach_set('value',values.astype('f').ravel())
    attr=node('Attribute');attr.attribute_name=name
    return attr.outputs['Fac']
def mix(a,b,v,op='MIX'):
    n=node('MixRGB');n.blend_type=op
    for socket,value in zip(n.inputs,(v,a,b)):plug(socket,value)
    return n.outputs[0]
tc=node('UVMap');tc.uv_map='Tripo'
photo=node('TexImage');photo.image=bpy.data.images.load(str(folder/'JPAtlas.png'))
plug(photo.inputs[0],tc.outputs['UV'])
noise=node('TexNoise');noise.inputs['Scale'].default_value=66
coarse=node('TexNoise');coarse.inputs['Scale'].default_value=11
coarse.inputs['Detail'].default_value=3.
pigment=mix((.424,.262,.212,1),(.433,.192,.161,1),factor('Capillary',redness))
pigment=mix(pigment,photo.outputs[0],.19)
pigment=mix(pigment,(.062,.025,.018,1),factor('Recess',np.clip(shadow,0,.985)))
pigment=mix(pigment,mix((.76,.67,.61,1),(1.22,1.29,1.31,1),noise.outputs[0]),.53,'MULTIPLY')
pigment=mix(pigment,mix((.71,.68,.72,1),(1.24,1.22,1.18,1),coarse.outputs[0]),.41,'MULTIPLY')
emit=node('Emission');plug(emit.inputs[0],pigment)
output=tree.nodes['Material Output'].inputs['Surface']
plug(output,emit.outputs[0])
def bake(name,mode):
    image=bpy.data.images.new(name,1024,768,alpha=False)
    if mode=='NORMAL':image.colorspace_settings.name='Non-Color'
    target=node('TexImage');target.image=image
    tree.nodes.active=target
    bpy.ops.object.bake(type=mode,margin=10)
    image.filepath_raw=str(folder/(name+'.png'))
    image.save();image.pack()
    return image
color=bake('JPEar','EMIT')
nb=node('Bump')
plug(nb.inputs['Height'],noise.outputs[0]);nb.inputs['Distance'].default_value=.00028;nb.inputs['Strength'].default_value=.39
bs=tree.nodes['Principled BSDF']
plug(bs.inputs['Normal'],nb.outputs[0]);plug(output,bs.outputs[0])
normal=bake('JPEar_Normal','NORMAL')
geo.uv_layers.remove(geo.uv_layers['Tripo'])
for name in ['Recess','Capillary']:geo.attributes.remove(geo.attributes[name])
skin=bpy.data.materials.new('JPEar');skin.use_nodes=True
geo.materials[0]=skin
bpy.data.materials.remove(m,do_unlink=True)
tree=skin.node_tree
base=node('TexImage');base.image=color
bump=node('TexImage');bump.image=normal
bs=tree.nodes['Principled BSDF']
bs.inputs['Roughness'].default_value=.61
plug(bs.inputs['Base Color'],base.outputs[0])
decode=node('NormalMap');plug(decode.inputs['Color'],bump.outputs[0]);plug(bs.inputs['Normal'],decode.outputs[0])
other=geo.copy();other.name='Auricle L'
for v in other.vertices:
    v.co.x*=-1
other.flip_normals()
other.update()
for check in [other,geo]:
    bm=bmesh.new();bm.from_mesh(check)
    assert bm.calc_volume(signed=True)>0.0
    assert all(e.is_contiguous for e in bm.edges)
    bm.free()
mirror=bpy.data.objects.new('JP • Ear L',other)
sc.collection.objects.link(mirror)
bpy.ops.outliner.orphans_purge(do_recursive=True)
bpy.context.preferences.filepaths.save_version=0
(work/'ears.json').write_text(json.dumps({'materials':[dict(name='JPEar',color='#ffffff',texture='JPEar.png',smoothness=.39,metallic=0)]},indent=2))
bpy.ops.wm.save_as_mainfile(filepath=str(work/'ears.blend'),compress=True)
if '--preview' in sys.argv:
    with bpy.data.libraries.load(str(work/'face.blend'),link=False) as (data,scene):
        scene.objects=[n for n in data.objects if n=='JP • Face']
    for obj in scene.objects:sc.collection.objects.link(obj)
    if scene.objects:
        # Measure the free superior edge against the skull via ray casts in
        # object space. Mirrors share the landmark dimensions.
        cast=scene.objects[0].ray_cast
        superior_edge=verts[(Z.ravel()>23.) & (Y.ravel()>0) & (np.broadcast_to(theta,X.shape).ravel()>.25)]
        gap=[]
        for x,y,z in superior_edge:
            hit,p,n,i=cast((.13,y,z),(-1,0,0))
            if hit:gap.append((x-p.x)*1000)
        if gap:
            print('Minimum visible superior helix clearance in mm',min(gap))
            assert min(gap)>0
    bpy.ops.object.camera_add()
    cam=bpy.context.object;sc.camera=cam;cam.data.lens=107
    sc.world=bpy.data.worlds.new('Soft grey');sc.world.color=(.055,.055,.055)
    sc.render.resolution_x=510;sc.render.resolution_y=554;sc.cycles.samples=8;sc.cycles.use_denoising=True
    sc.view_settings.look='AgX - Medium High Contrast'
    for name,degrees,distance in [('detail',92,.31),('oblique',44,.51),('rear',149,.54),('scale',0,.86),('opposite',-92,.41)]:
        a=math.radians(degrees)
        center=Vector((.077 if degrees>0 else -.077,-.006,1.669)) if degrees else Vector((0,-.013,1.666))
        direction=Vector((math.sin(a),-math.cos(a),0))
        lateral=Vector((math.cos(a),math.sin(a),0))
        def place(obj,u,v,w):
            obj.location=center+lateral*u+direction*v+Vector((0,0,w))
            obj.rotation_euler=(center-obj.location).to_track_quat('-Z','Y').to_euler()
        place(cam,0,distance,.011)
        lights=[]
        for x,y,z,p in [(-.42,.51,.47,13),(.36,.43,.09,4),(.38,-.15,.42,14)]:
            bpy.ops.object.light_add(type='AREA')
            light=bpy.context.object
            light.data.size=.49;light.data.energy=p
            place(light,x,y,z)
            lights.append(light)
        sc.render.filepath=str(work/('ear_'+name+'.png'))
        bpy.ops.render.render(write_still=True)
        for obj in lights:bpy.data.objects.remove(obj,do_unlink=True)
