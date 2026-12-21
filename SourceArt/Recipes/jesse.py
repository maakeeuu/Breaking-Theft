"""Blender 5.3. Assemble the shared bind pose, fitted hoodie, printed tee and supporting pieces.
Run with --background --factory-startup --python jesse.py. Run jesse_face, jesse_ears, jesse_hands and jesse_jeans first.
"""
from pathlib import Path
import bpy, bmesh, sys, json, math, numpy as np
from math import sin, cos, pi, tau, sqrt, exp, atan2, asin
from mathutils import Vector, Matrix
root=Path(__file__).resolve().parents[2]
src=root/'SourceArt'
assets=root/'Albuquerque/Assets'
actor=assets/'Actor'
out=root.parent/'work/jesse'
out.mkdir(parents=True,exist_ok=True)
args=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
study='--study' in args
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene
sc.render.engine='CYCLES'
sc.render.resolution_percentage=100
sc.cycles.samples=6
sc.cycles.use_denoising=True
sc.view_settings.view_transform='Standard'
sc.render.image_settings.file_format='PNG'
sc.render.image_settings.color_mode='RGBA'
bpy.context.preferences.filepaths.save_version=0
def append(file,which):
    with bpy.data.libraries.load(str(file),link=False) as (a,b):
        b.objects=[i for i in a.objects if which(i)]
    for ob in b.objects:
        if ob and ob.name not in sc.objects:sc.collection.objects.link(ob)
    return list(b.objects)
base=append(src/'Walter.blend',lambda name:name in ('WalterRig',))
rig=sc.objects['WalterRig']
rig.animation_data_clear()
for bone in rig.pose.bones:bone.matrix_basis=Matrix.Identity(4)
meta=[]
materials={}
def srgb(rgb):
    return tuple(((v/255+.055)/1.055)**2.4 for v in bytes.fromhex(rgb))+(1.,)
def mat(key,C,rough=.72,met=0,T='',flat=False):
    m=bpy.data.materials.new('JP_'+key)
    m.use_nodes=True
    g=m.node_tree;bs=g.nodes.get('Principled BSDF')
    bs.inputs['Base Color'].default_value=srgb(C)
    bs.inputs['Roughness'].default_value=rough
    bs.inputs['Metallic'].default_value=met
    if T:
        node=g.nodes.new('ShaderNodeTexImage')
        node.image=bpy.data.images.load(str(actor/(T+'.png')),check_existing=True)
        node.location=(-520,440)
        g.links.new(node.outputs['Color'],bs.inputs['Base Color'])
        if C!='ffffff':
            mul=g.nodes.new('ShaderNodeMixRGB');mul.blend_type='MULTIPLY'
            mul.inputs[0].default_value=1;mul.inputs[1].default_value=srgb(C)
            g.links.new(node.outputs['Color'],mul.inputs[2])
            g.links.new(mul.outputs[0],bs.inputs['Base Color'])
    materials[key]=m
    meta.append(dict(name=m.name,color='#'+C,texture=T+'.png' if T else '',smoothness=round(1-rough,3),metallic=met,flat=flat))
    return m
def finish(ob):
    ob.parent=rig
    ob.modifiers.clear()
    ob.modifiers.new('Bind','ARMATURE').object=rig

# Channel packing for HDRP Lit. Keep the two original scalar maps for the Blender materials.
def scalar(file):
    tex=bpy.data.images.load(str(src/file),check_existing=True)
    tex.colorspace_settings.name='Non-Color'
    return tex
rough=scalar('JPRoughness.png')
metal=scalar('JPMetallic.png')
normal=bpy.data.images.load(str(actor/'JPAtlas_Normal.png'),check_existing=True)
normal.colorspace_settings.name='Non-Color'
if not (actor/'JPAtlas_Mask.png').exists() or '--mask' in args:
    count=2048*2048
    buf=np.empty(count*4,dtype=np.float32)
    rgba=np.ones_like(buf)
    metal.pixels.foreach_get(buf);rgba[::4]=buf[::4]
    rough.pixels.foreach_get(buf);rgba[3::4]=1-buf[::4]
    mask=bpy.data.images.new('Mask',width=2048,height=2048,alpha=True)
    mask.colorspace_settings.name='Non-Color';mask.alpha_mode='CHANNEL_PACKED'
    mask.pixels.foreach_set(rgba);mask.update()
    mask.filepath_raw=str(actor/'JPAtlas_Mask.png');mask.file_format='PNG';mask.save()
    bpy.data.images.remove(mask)
def tripo(key,tint):
    m=mat(key,tint,.74,T='JPAtlas',flat=True)
    g=m.node_tree;bs=g.nodes.get('Principled BSDF')
    for idx,(tex,socket) in enumerate([(rough,'Roughness'),(metal,'Metallic'),(normal,'Normal')]):
        n=g.nodes.new('ShaderNodeTexImage');n.image=tex;n.location=(-750,80-320*idx)
        feed=n.outputs[0]
        if socket=='Normal':
            b=g.nodes.new('ShaderNodeNormalMap');b.inputs['Strength'].default_value=.65
            b.location=(-340,-480);g.links.new(feed,b.inputs['Color']);feed=b.outputs[0]
        g.links.new(feed,bs.inputs[socket])
tripo('Canvas','ffffff')
tripo('Rib','fff9ec')
tripo('Shirt','ffffff')
mat('Binding','121116',.78,flat=True)
mat('Thread','cc9f26',.88)
mat('Piping','efc83a',.75)
mat('Tape','98752a',.74)
mat('Zipper','aa9f83',.36,.74)
mat('Stop','49443d',.38,.69)
def sat(x):return min(1.,max(0.,x))
def sm(t):
    t=sat(t);return t*t*(3-2*t)
def ga(x,d):return exp(-(x/d)**2)
def sg(x,p):return math.copysign(abs(x)**p,x)
def ramp(a,b,h):return sm((h-a)/(b-a))
def profile(rows):
    a=np.asarray(rows,dtype='d')
    slopes=np.diff(a[:,1:],axis=0)/np.diff(a[:,0])[:,None]
    tang=np.vstack([slopes[0],np.where(slopes[1:]*slopes[:-1]>0,np.sign(slopes[1:])*np.minimum(abs(slopes[:-1]),abs(slopes[1:])),0),slopes[-1]])
    def f(h):
        i=max(0,min(len(rows)-2,int(a[:,0].searchsorted(h)-1)))
        dist=a[i+1,0]-a[i,0]
        t=sat((h-a[i,0])/dist)
        return a[i,1:]*(1-sm(t))+a[i+1,1:]*sm(t)+dist*t*(1-t)*((1-t)*tang[i]-t*tang[i+1])
    return f
def blend(a,b,t):return {a:1-t,b:t}
def trunk(p):
    z=p[2]
    if z<1170:return blend('WW_Hips','WW_Spine',ramp(1015,1170,z))
    return blend('WW_Spine','WW_Chest',ramp(1170,1390,z))
def hat(p):
    if p[2]<1510:return blend('WW_Chest','WW_Neck',ramp(1450,1510,p[2]))
    return blend('WW_Neck','WW_Head',ramp(1510,1630,p[2]))
class Cloth:
    def __init__(self):self.v=[];self.w=[];self.uv=[];self.f=[];self.m=[]
    def grid(self,n,m,point,weights,mat,uv=None,flip=False,closed=False):
        base=len(self.v)
        cols=n if closed else n+1
        for j in range(m+1):
            t=j/m
            for i in range(cols):
                u=i/n
                p=point(u,t)
                self.v.append(tuple(q*.001 for q in p))
                self.w.append(weights(p) if callable(weights) else {weights:1})
        for j in range(m):
            for i in range(n):
                idx=[(i,j),(i+1,j),(i+1,j+1),(i,j+1)]
                if flip:idx.reverse()
                self.f.append(tuple(base+(x%cols)+y*cols for x,y in idx))
                self.m.append(mat)
                for x,y in idx:
                    p=self.v[base+(x%cols)+y*cols]
                    self.uv.append(uv(x/n,y/m,p) if uv else (x/n,y/m))
    def cord(self,pts,r,material,w=trunk,sides=7):
        pts=[Vector(p) for p in pts]
        frames=[];side=None
        for i,p in enumerate(pts):
            direction=(pts[min(i+1,len(pts)-1)]-pts[max(i-1,0)]).normalized()
            if side is None:side=direction.orthogonal().normalized()
            axis=direction.cross(side).normalized()
            side=axis.cross(direction).normalized()
            frames.append((p,side,axis))
        def tube(u,t):
            k=round(t*(len(pts)-1));p,a,b=frames[k]
            return p+(a*cos(u*tau)+b*sin(u*tau))*(r[k] if type(r)==list else r)
        self.grid(sides,len(pts)-1,tube,w,material,closed=True)
    def end(self,name):
        mesh=bpy.data.meshes.new(name)
        mesh.from_pydata(self.v,[],self.f);mesh.update()
        assert len(mesh.polygons)==len(self.f)
        mats=list(dict.fromkeys(self.m))
        for k in mats:mesh.materials.append(materials[k])
        for i,p in enumerate(mesh.polygons):
            p.use_smooth=True;p.material_index=mats.index(self.m[i])
        mesh.uv_layers.new(name='Surface').data.foreach_set('uv',np.asarray(self.uv,dtype='f').ravel())
        ob=bpy.data.objects.new(name,mesh);sc.collection.objects.link(ob)
        groups={}
        for i,weights in enumerate(self.w):
            for k,v in weights.items():
                if v<1e-5:continue
                if k not in groups:groups[k]=ob.vertex_groups.new(name=k)
                groups[k].add([i],float(v),'REPLACE')
        finish(ob);return ob


# All garment patterns are in mm. Image coordinates use a top-left origin.
def pixel(x,y):return (x/2048,1-y/2048)
def cloth(u,t,p):return pixel(84+332*u,1962-176*t)
def patch(u,t,p):return pixel(1102+228*u,690-66*t)
def twill(u,t,p):return pixel(695+67*u,1214-79*t)
def plain(u,t,p):return pixel(814+108*u,1076-103*t)
tee=Cloth()
inner=profile([(898,185,151,7),(950,183,146,7),(1040,165,129,5),(1110,163,122,4),(1210,171,126,3),(1330,180,132,5),(1395,174,116,7),(1446,161,96,10),(1510,73,71,7)])
def shirt(a,z):
    w,d,dy=inner(z)
    f=ga(z-952,140)*(3*cos(z*.086+a*3)+1.4*sin(z*.134-5*a))+1.9*sin(a*16+.004*z)+1.4*sin(10*a-.012*z)
    return ((w+f)*sin(a),dy-(d+f)*cos(a),z-6*cos(a)*ga(z-908,47))
def collar(a):return 1506-27*max(cos(a),0)**2
tee.grid(68,38,lambda u,t:shirt(u*tau,906+(collar(u*tau)-906)*t),trunk,'Shirt',plain,closed=True)
# Two atlas islands: the dragon head and the quarter-turned lower body.
def printpatch(u,t,z0,z1):
    z=z0+t*(z1-z0)
    x,y,h=shirt((u-.5)*.81,z)
    return (x,y-2.7,h)
tee.grid(16,26,lambda u,t:printpatch(u,t,1195,1426),trunk,'Shirt',lambda u,t,p:pixel(1394+105*u,1128-222*t))
tee.grid(16,18,lambda u,t:printpatch(u,t,1044,1195),trunk,'Shirt',lambda u,t,p:pixel(751-137*t,1084-112*u))
for z,r in [(-7,6),(-16,1.4),(-21,.72)]:
    tee.cord([shirt(a,collar(a)+z) for a in np.linspace(0,tau,71)],r,'Binding')
for z,r in [(906,3),(917,1.1),(921,.75)]:tee.cord([shirt(a,z) for a in np.linspace(0,tau,74)],r,'Binding')
tee.end('JP_Tee')
coat=Cloth()
body=profile([(817,201,158,5,71),(864,203,159,5,69),(881,216,169,6,66),(919,219,168,6,64),(1030,202,150,4,62),(1110,191,145,5,61),(1200,181,143,6,65),(1300,183,152,5,67),(1370,195,150,4,68),(1410,202,139,8,70),(1450,189,119,8,76),(1480,152,99,10,78),(1510,95,84,8,75)])
def front(s,u,z,offset=0):
    w,d,dy,gap=body(z)
    a0=asin((gap+s*2.7*sin(z*.021)+1.9*sin(z*.04))/w)
    a=a0+(pi-a0)*u
    hem=ramp(861,891,z);side=sin(a)
    fold=(3.8*sin(16*a+.008*z)+1.9*sin(25*a-.007*z)+2.8*sin(10*a+.007*z))
    b=ga(z-910,115)*(4.7*cos(18*a-.003*z)+5.7*sin(a*11+s*z*.011)+3.6*sin(.139*z+5*a)*ga(z-886,30))
    c=ga(z-1285,139)*ga(a-1.11,.58)*(5.6*cos(a*14+.033*z)+3.7*sin(a*19-.042*z))
    f=(hem*(fold+b+c)*ramp(0,.085,u)+1.8*sin(5*a+z*.007)+offset)
    x=(w+f)*sin(a)-1.5*ramp(.971,1,u);y=dy-(d+f)*sg(cos(a),.85)
    y-=ga(u,.14)*(7+6*ga(z-1395,73))
    h=z-5*cos(a)*ga(z-819,96)+2.8*sin(5*a+.014*z)*hem
    return (s*x,y,h)
seq=lambda n:np.linspace(0,1,n+1)
for s in (-1,1):
    def panel(u,t):return front(s,u,868+(1510-868)*t)
    coat.grid(54,73,panel,trunk,'Canvas',cloth,flip=s<0)
    coat.grid(54,7,lambda u,t:front(s,u,817+t*51,1.6*sin(pi*t)),trunk,'Rib',patch,flip=s<0)
    for z,r,k in [(819,1.3,'Piping'),(867,1.8,'Piping'),(872,.83,'Thread'),(878,.82,'Piping')]:
        coat.cord([front(s,u,z,1.1) for u in seq(65)],r,k,sides=5)
    # Welt pocket, open slant edge with a stitched facing.
    def pocket(u,v,b=0):
        pos=u*(.362-.216*v**1.67)+.008
        z=884+v*(221-5*u)
        depth=3+sin(pi*u)*(5+2*cos(17*u+v*1.6))+2.7*ga(1-u,.08)
        return front(s,pos,z,depth+b)
    coat.grid(24,25,pocket,trunk,'Canvas',twill,flip=s<0)
    for u,r,col in [(1,3.8,'Piping'),(.953,.91,'Thread'),(.922,.89,'Piping')]:
        coat.cord([pocket(u,v,1.4) for v in seq(32)],r,col)
    for v in (1,.979):
        coat.cord([pocket(u,v,1.1) for u in seq(21)],1,'Thread' if v<1 else 'Piping')
    # Woven zipper tape and alternating teeth.
    def zipline(h,dx,dy):
        x,y,z=front(s,0,h)
        return (x+s*dx,y+dy,z)
    coat.grid(4,70,lambda u,t:zipline(818+654*t,14*u-6,-1.7*sin(pi*u)-1),trunk,'Tape',flip=s<0)
    for x,r,col in [(7,1.15,'Piping'),(11,.94,'Thread'),(-6,1.7,'Zipper'),(-3,1.1,'Stop')]:
        coat.cord([zipline(819+654*t,x,-3.3) for t in seq(68)],r,col,sides=5)
    for z in range(822,1464,6):
        coat.cord([zipline(z+2*s,x,-4.8) for x in (-7.7,-2.1)],1.25,'Zipper',sides=4)
    if s<0:
        X,Y,Z=zipline(820,-3,-5)
        for dx in [-5,5]:coat.cord([(X+dx,Y-4,Z-j) for j in [0,14,30,39]],2.2,'Zipper')
        for z in [0,17,32,39]:coat.cord([(X-6,Y-4,Z-z),(X+6,Y-4,Z-z)],2.3,'Zipper')
        coat.cord([(X,Y,Z+8),(X,Y,Z-6)],6.5,'Zipper',sides=11)
    coat.cord([front(s,.426,t*559+873,1.1) for t in seq(37)],1.4,'Thread')
coat.end('JP_Zipfront')


# Sleeves. Stacked folds with alternating compression axes above the cuffs.
sleeve=profile([(872,255,-26,39,47),(918,254,-18,42,49),(929,254,-15,49,59),(954,253,-9,57,65),(1000,251,0,57,66),(1095,247,20,61,73),(1170,239,34,67,81),(1225,226,28,63,78),(1320,209,14,68,82),(1388,197,6,71,86),(1423,188,5,72,83),(1451,176,7,67,74),(1472,154,8,57,64),(1490,127,11,45,46),(1502,106,13,16,19)])
for s in [-1,1]:
    suit=Cloth()
    letter='L' if s>0 else 'R'
    def arm(p):
        z=p[2]
        if z>1300:return blend('WW_Arm'+letter,'WW_Chest',ramp(1381,1493,z-0.31*(abs(p[0])-206)))
        if z<964:return blend('WW_Hand'+letter,'WW_Elbow'+letter,ramp(857,948,z))
        return blend('WW_Elbow'+letter,'WW_Arm'+letter,ramp(1090,1263,z))
    def sleevepoint(a,z,b=0):
        x,y,w,d=sleeve(z)
        cuff=ramp(915,938,z)
        radial=1.3*sin(7*a+.011*z)+.92*sin(9*a-.037*z)
        for k,(h,m,r,spread) in enumerate([(940,11,11,12),(975,16,14,-16),(1013,13,12,23),(1051,10,13,-21),(1101,10,19,24),(1156,8,21,-24),(1243,5,16,33)]):
            q=z-h-spread*cos(a+2.03*k+.27*s)-6*sin(2*a+k+s)-3*s
            radial+=m*1.17*(.77+.22*sin(2*a+k*3+s))*(ga(q,r)-.75*ga(q-1.11*r,r*.59))
        radial+=ga(z-1334,126)*(3.1*cos(4*a+z*.007)+2.4*sin(7*a+.011*z))
        f=b+radial*cuff+.85*cos(28*a)*(1-cuff)
        return (s*(x+(w+f)*sin(a)),y-(d+f)*cos(a),z+3*cos(a)*cuff+1.5*sin(2*a+z*.025))
    def cuff(u,t):return sleevepoint(u*tau,872+47*t,1.3*sin(t*pi))
    def upper(u,t):return sleevepoint(u*tau,919+t*583)
    suit.grid(56,8,cuff,arm,'Rib',patch,flip=s<0,closed=True)
    suit.grid(46,102,upper,arm,'Canvas',cloth,flip=s<0,closed=True)
    for z,b,r,col in [(873,0,2,'Piping'),(879,0,.79,'Thread'),(917,.3,1.1,'Piping'),(923,.7,1,'Thread'),(1362,0,1.6,'Piping'),(1357,0,.85,'Thread')]:
        suit.cord([sleevepoint(a,z+(18*sin(a) if z>1300 else 0),b) for a in np.linspace(0,tau,54)],r,col,arm,sides=5)
    suit.cord([sleevepoint(4.0+.11*sin(t*4),921+t*405,1.22) for t in seq(65)],1,'Thread',arm,sides=5)
    suit.end('JP_Sleeve'+letter)
# One cloth shell. Section through the lining, folded opening, back pouch
# and underside. Both ends collapse into the top stops of the zipper.
hood=Cloth()
section=profile([
 (0,69,1473,73,1491),(1,74,1498,79,1527),(2,81,1519,88,1558),
 (3,90,1533,94,1569),(4,95,1535,102,1572),(5,100,1533,109,1570),
 (6,106,1528,118,1564),(7,111,1520,127,1553),(8,115,1513,131,1544),
 (9,114,1509,131,1537),(10,111,1506,129,1534),(11,114,1505,134,1535),
 (12,128,1508,149,1540),(13,138,1506,160,1541),(14,144,1501,171,1538),
 (15,150,1495,180,1531),(16,151,1488,187,1520),(17,149,1479,191,1502),
 (18,139,1470,186,1479),(19,127,1464,175,1450),(20,119,1463,162,1419),
 (21,109,1463,151,1396),(22,98,1465,140,1387),(23,94,1468,129,1388),
 (24,87,1471,120,1395),(25,79,1471,110,1424),(26,74,1472,96,1457),
 (27,69,1473,73,1491)])
def drape(u,t,lift=0):
    a=2.58*(u*2-1);s=1 if a>0 else -1
    w,z,back,h=section(t*27)
    rear=ramp(-.16,1,cos(a))
    toward=ramp(1.39,2.58,abs(a))
    crease=ga(t*27-10,3.8)
    width=w*(1-.18*toward)+24*rear*ga(t*27-19,4)
    X=width*sin(a)
    Y=(back*rear+w*(1-rear))*cos(a)*(1+.17*toward)
    Z=z+(h-z)*rear
    Z+=3.8*sin(3*a+.4)+4*sin(a*5-2*t)+7*ga(a+.36,.47)*crease
    Z-=9*ga(a,.31)*ga(t*27-22,3)
    X+=sin(a)*(4.7*sin(a*6+t*7)*crease+lift)
    Y+=cos(a)*(3.1*cos(7*a-4*t)+lift)
    # Front corners fall flat against the garment. Pin all layers under
    # the placket, blending each fold into its individual attachment.
    edge=ramp(1.72,2.585,abs(a))**1.25
    f=t*27
    endX=s*(74-9*ga(f-4,5)+13*ga(f-16,4))
    endY=-102-16*ga(f-4,6)-12*ga(f-15,4)
    endZ=1419+15*ga(f-4,4)+4*ga(f-14,4)
    return ((1-edge)*X+edge*endX,(1-edge)*Y+edge*endY,(1-edge)*Z+edge*endZ)
hood.grid(92,54,drape,trunk,'Canvas',cloth)
for f,r,col in [(3.3,1.3,'Piping'),(3.75,.72,'Thread'),(5.5,.84,'Piping')]:
    hood.cord([drape(u,f/27,1.3) for u in seq(104)],r,col,sides=6)
hood.cord([drape(.5,t/27,1.1) for t in np.linspace(4,23,48)],1.08,'Piping')
for s in [-1,1]:
    bx,by,bz=drape(.5+s*.41,7/27)
    def drawstring(t):
        k=ramp(0,.39,t)
        return (bx*(1-k)+s*(92+4*sin(t*pi)+t*3)*k,by+3-(by+158)*ramp(0,.39,t)**.52-7*t,bz-(bz-1248+s*5)*t)
    hood.cord([drawstring(t) for t in seq(24)],3.7,'Piping',sides=9)
    for t,col,r in [(0,'Stop',6.6),(.01,'Zipper',5.9),(.937,'Stop',5),(.943,'Zipper',4.8),(1,'Stop',4.72)]:
        hood.cord([drawstring(t),drawstring(t+(.055 if t==.943 else .009))],r,col,sides=10)
hood.end('JP_Hood')


for part in ['face','ears','hands','jeans']:
    if study and not (out/(part+'.blend')).is_file(): continue
    for ob in append(out/(part+'.blend'),lambda name:True):
        if ob.type!='MESH':
            bpy.data.objects.remove(ob,do_unlink=True)
            continue
        if part=='ears':
            ob.vertex_groups.new(name='WW_Head').add(list(range(len(ob.data.vertices))),1.,'REPLACE')
        if part=='face':
            for key in ['WW_Head','WW_Chest','WW_Neck']:
                group=ob.vertex_groups.new(name=key)
                for v in ob.data.vertices:
                    weight=hat(v.co*1000).get(key,0)
                    if weight>0:group.add([v.index],weight,'REPLACE')
        finish(ob)
    meta+=json.loads((out/(part+'.json')).read_text(encoding="utf-8-sig"))['materials']
if (out/'face.blend').exists():
    exec((src/'Recipes/jesse_groom.py').read_text(encoding="utf-8-sig"),globals())
# Move the face and groom together; blend into the neckline above the ribbed collar.
for ob in sc.objects:
    if ob.type=='MESH' and (ob.name.startswith('JP •') or ob.name=='JP_SweptHair'):
        for vertex in ob.data.vertices:
            vertex.co.z-=.026*ramp(1.462,1.562,vertex.co.z)
        if ob.data.shape_keys:
            # Blender stores absolute coordinates for every pose, including Basis.
            for pose in ob.data.shape_keys.key_blocks:
                for point in pose.data:
                    point.co.z-=.026*ramp(1.462,1.562,point.co.z)
            assert all(abs(v.co.z-p.co.z)<1e-5 for v,p in zip(ob.data.vertices,ob.data.shape_keys.key_blocks[0].data))
        ob.data.update()
bpy.ops.outliner.orphans_purge(do_recursive=True)
bpy.context.view_layer.update()
for ob in sc.objects:
    if ob.type=='MESH':
        ob.data.calc_loop_triangles()
        print('part',ob.name,len(ob.data.loop_triangles),[m.name for m in ob.data.materials],flush=True)
        for v in ob.data.vertices:
            assert .998<sum(g.weight for g in v.groups if ob.vertex_groups[g.group].name in rig.data.bones)<1.002,(ob.name,v.index)
print('triangles',sum(len(ob.data.loop_triangles) for ob in sc.objects if ob.type=='MESH'),flush=True)
# Build matching poses on the head and the fine brow & stubble strands.
# Evaluate in the final rest frame (eye line at 1659 mm) to keep both meshes
# attached despite differing tessellation. Keep the eyelid seams fixed.
def expressions(ob):
    data=ob.data
    coords=np.empty(len(data.vertices)*3,'f')
    data.vertices.foreach_get('co',coords)
    coords=coords.reshape(-1,3)
    x,y,z=coords.T*1000
    z=z-1659
    u=abs(x)
    def g(a,w):return np.exp(-np.square(a/w))
    def fade(v):
        v=np.clip(v,0,1)
        return v*v*(3-2*v)
    front=fade((-y-35)/37)
    arch=g(u-23,19)*g(z-13-.084*(u-22),7.8)*fade((z-6)/5)
    glabella=g(x,12)*g(z-15,12)
    cheek=g(u-42,18)*g(z+23,14)*fade((-z-7)/6)
    mouth=g(u,27)*g(z+65,12)
    corner=g(u-22,9)*g(z+66,8)
    chin=g(x,31)*g(z+94,22)
    nostril=g(u-13,6)*g(z+39,6)
    sign=np.sign(x)
    def pose(name,dx,dy,dz):
        key=ob.shape_key_add(name=name,from_mix=False)
        key.value=0.
        delta=np.column_stack([dx,dy,dz])*(front[:,None]*.001)
        key.data.foreach_set('co',(coords+delta).astype('f').ravel())
    ob.shape_key_add(name='Basis',from_mix=False)
    pose('JPFocus',sign*(-1.45*arch+.47*corner-.37*cheek),
         -.51*arch-.45*glabella-.58*cheek+.38*mouth,
         (-1.52+.009*x)*arch-.56*glabella+.81*cheek+.38*mouth-.64*corner)
    lower=fade((-z-62)/8)
    pose('JPBreath',sign*(.39*nostril-.32*mouth),-.37*nostril+.48*chin+.31*mouth,
         -.91*chin-.68*mouth*lower+.14*nostril+.24*arch)

if not study:
    assert all(m.name in {s['name'] for s in meta} for ob in sc.objects if ob.type=='MESH' for m in ob.data.materials)
    (actor/'JesseMaterials.json').write_text(json.dumps({'materials':meta},indent=2))
    # Keep authored geometry in the .blend. Apply reduction only to the FBX.
    # The grip requires the complete hand mesh in its original vertex order.
    # Each facial hair has only two or three rings. Quadric collapse can move
    # a ring several millimetres off the skin and create broad black facets.
    expressions(sc.objects['JP • Expression'])
    ratios={'JP • Face':.31,'JP • Ear R':.34,'JP • Ear L':.34,'JPJeans':.58,'JP_SweptHair':.64,
            'JP_Zipfront':.52,'JP_Tee':.57,'JP_Hood':.57,'JP_SleeveR':.58,'JP_SleeveL':.58}
    # Decimate cannot run on shape keys. Apply it on disposable copies first,
    # author the poses there for export, then restore the full source meshes.
    original={}
    for ob in sc.objects:
        if ob.name not in ratios:continue
        if ob.name=='JP • Face':
            original[ob]=ob.data
            ob.data=ob.data.copy()
        mod=ob.modifiers.new('Game mesh','DECIMATE');mod.ratio=ratios[ob.name]
        ob.modifiers.move(len(ob.modifiers)-1,0)
        if ob in original:
            with bpy.context.temp_override(object=ob,active_object=ob):
                bpy.ops.object.modifier_apply(modifier=mod.name)
            expressions(ob)
    bpy.context.view_layer.update()
    deps=bpy.context.evaluated_depsgraph_get()
    print('FBX triangles',sum(len(ob.evaluated_get(deps).data.loop_triangles) for ob in sc.objects if ob.type=='MESH'),flush=True)
    bpy.ops.object.select_all(action='SELECT')
    bpy.ops.export_scene.fbx(filepath=str(actor/'Jesse.fbx'),use_selection=True,apply_scale_options='FBX_SCALE_ALL',mesh_smooth_type='OFF',axis_forward='-Z',axis_up='Y',use_tspace=False,add_leaf_bones=False,bake_anim=False,path_mode='RELATIVE',object_types={'ARMATURE','MESH'})
    for ob in sc.objects:
        if ob in original:
            game=ob.data
            ob.data=original[ob]
            bpy.data.meshes.remove(game)
            expressions(ob)
        elif ob.name in ratios:ob.modifiers.remove(ob.modifiers['Game mesh'])
    for img in bpy.data.images:
        if img.source=='FILE' and img.filepath:
            path=Path(bpy.path.abspath(img.filepath))
            if not path.exists():path=actor/path.name
            assert path.exists(),path
            img.filepath=str(path)
    for img in bpy.data.images:
        if img.source=='FILE' and img.filepath:
            img.filepath=bpy.path.relpath(img.filepath,start=str(src))
    bpy.ops.object.select_all(action='DESELECT')
    bpy.ops.wm.save_as_mainfile(filepath=str(src/'Jesse.blend'),compress=True,relative_remap=False)
    for img in bpy.data.images:
        if img.source=='FILE' and img.filepath:
            assert Path(bpy.path.abspath(img.filepath)).is_file(),img.filepath
def aim(o,p):o.rotation_euler=(Vector(p)-o.location).to_track_quat('-Z','Y').to_euler()
sc.world=bpy.data.worlds.new("Graphite");sc.world.color=(.045,.047,.05)
sc.cycles.samples=6 if study else 15
sc.view_settings.view_transform='Khronos PBR Neutral';sc.view_settings.exposure=-.89
for pos,en,col,size in [((-1.5,-1.9,2.95),166,(1,.91,.8),1.24),((1.58,-1.74,2.07),93,(.79,.88,1),1.25),((.5,1.4,2.6),166,(1,.97,.94),1.2),((-1.3,1.4,1.9),79,(.87,.88,1),1.3),((.14,-1.84,.4),41,(1,.97,.92),1.6)]:
    d=bpy.data.lights.new('Softbox','AREA');d.energy=en;d.color=col;d.shape='DISK';d.size=size
    l=bpy.data.objects.new('Window',d);sc.collection.objects.link(l);l.location=pos;aim(l,(0,0,1.26))
cam=bpy.data.objects.new('Camera',bpy.data.cameras.new('Studio'));sc.collection.objects.link(cam);sc.camera=cam
cam.data.type='ORTHO'
def render(name,a,z,scale,nx,ny,pitch=.07,portrait=False):
    sc.render.resolution_x=nx;sc.render.resolution_y=ny
    cam.location=(3*sin(a),-3*cos(a),z+pitch);cam.data.ortho_scale=scale
    aim(cam,(0,0,z));sc.render.film_transparent=portrait
    sc.render.filepath=str((assets/'Interface/Resources/NM' if portrait else out)/(name+'.png'))
    bpy.ops.render.render(write_still=True)
if "--collar" in args:
    for key,ang in [("front",.01),("quarter",.82),("rear",3.42)]:render("hood_"+key,ang,1.478,.53,620,382,.66)
if not study:render('JessePortrait',-.10,1.634,.37,512,512,.092,True)
if '--hair' in args or not study:
    for name,a in [('bust',-.39),('side',1.38),('facial',0),('nape',-2.58)]:render(name,a,1.611,.414,824,788,.09)
if '--hair' not in args:
    for name,a in [('fit',0),('back',3.14),('profile',1.36)]:render(name,a,1.204,.86,530,676)
    for s,k in [(-1,'R'),(1,'L')]:
        bone=rig.pose.bones['WW_Arm'+k]
        q=bone.bone.matrix_local.to_3x3()
        bone.rotation_mode='QUATERNION'
        bone.rotation_quaternion=(q.inverted() @ Matrix.Rotation(-s*.258,3,'Y') @ q).to_quaternion()
    render('full',0,.91,1.94,734,1296)
    render('turn',.63,.91,1.94,734,1296)
