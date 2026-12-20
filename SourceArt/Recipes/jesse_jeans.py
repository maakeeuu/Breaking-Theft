"""JP wardrobe, Blender 5.3. Rebuild from the supplied Tripo colour sheet and fit to the shared walk skeleton."""
import bpy, bmesh, json, sys
import numpy as np
from pathlib import Path
from math import sin, cos, pi, tau, exp, sqrt, atan2
from mathutils import Vector
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version=0
scene=bpy.context.scene
root=Path(__file__).resolve().parents[2]
actor=root/'Albuquerque/Assets/Actor'
temp=root.parent/'work/jesse'
temp.mkdir(parents=True,exist_ok=True)
# Reassemble the dark twill and two levels of fading from scattered islands of the Tripo sheet.
# Repeating only the yarn and mixing the two fade masks prevents an obvious repeat on the thighs.
def fabric():
    orig=bpy.data.images.load(str(actor/'JPAtlas.png'))
    w,h=orig.size
    buf=np.empty(w*h*4,'f');orig.pixels.foreach_get(buf)
    sheet=buf.reshape(h,w,4)[::-1,:,:3]
    n=1344
    row,col=np.indices((n,n),dtype='f')
    a=col/n*tau-pi/2
    z=90+row/n*910
    rng=np.random.default_rng(411)
    def tile(x,y,dx,dy,p):
        u=(col*.54+3*np.sin(row*.022)+p)/(w/900*dx)
        v=(row*.57+4*np.sin(col*.016)+p)/(h/900*dy)
        return sheet[((y+dy*abs((v%2)-1))*h/900).astype('i'),((x+dx*abs((u%2)-1))*w/900).astype('i')]
    indigo=tile(476,216,38,19,0)*.62+tile(224,294,39,22,11)*.38
    washed=tile(406,625,27,60,78)*.57+tile(264,366,41,20,88)*.43
    indigo=np.where((indigo[:,:,0:1]>indigo[:,:,2:3])|(indigo[:,:,0:1]>.19),np.array([.065,.078,.115],dtype='f'),indigo)
    washed=np.clip(washed,.09,.43)
    def gauss(x):return np.exp(-x*x)
    wobble=.035*np.sin(z*.031)+.06*np.sin(z*.012)+.015*np.sin(col*.058)
    fade=gauss((a-wobble)/.535)*(.73*gauss((z-625)/145)+.24*gauss((z-370)/163))
    fade*=.93+.13*np.sin(24*a+np.cos(row*.014))+.078*np.sin(40*a+np.sin(row*.021))
    fade+=.065*gauss((a-3.1)/.92)*gauss((z-760)/172)
    fade+=.095*gauss((a-1.6)/.032)
    for k in range(3):fade+=.23*gauss((z-746-30*k-18*np.sin(a)) / 9)*gauss((a-.08)/.65)
    fine=rng.normal(size=z.shape).astype('f')
    fiber=np.sin(1.69*col+1.25*row+.22*fine)
    # Long, pale warp slubs on the brushed front.
    var=1+.12*fiber+.114*fine+.068*rng.normal(size=(1,n)).astype('f')
    indigo*=np.array([.76,.75,.73],dtype='f')
    color=np.maximum((indigo+(washed-indigo)*fade[:,:,None])*var[:,:,None],.007)
    color=((color+.055)/1.055)**2.4
    def save(name,data,linear):
        img=bpy.data.images.new(name,n,n,float_buffer=True)
        if linear:img.colorspace_settings.name='Non-Color'
        pixels=np.ones((n,n,4),'f');pixels[:,:,:3]=data
        img.pixels.foreach_set(pixels.ravel())
        scene.render.image_settings.file_format='PNG'
        scene.render.image_settings.color_depth='8'
        img.filepath_raw=str(actor/(name+'.png'));img.file_format='PNG'
        scene.view_settings.view_transform='Raw' if linear else 'Standard'
        img.save_render(img.filepath_raw,scene=scene)
        bpy.data.images.remove(img)
    save('JPJeans',color,False)
    dy,dx=np.gradient(fiber*.075+fine*.049)
    save('JPJeans_Normal',np.stack([.5+dx,.5+dy,1-dx**2-dy**2],axis=2),True)
if '--cached' not in sys.argv:fabric()
specs=[];slots=[]
def material(name,color,smooth=.32,texture=''):
    name='JPJeans'+name
    m=bpy.data.materials.new(name)
    m.use_nodes=True
    g=m.node_tree;p=g.nodes.get('Principled BSDF')
    p.inputs['Roughness'].default_value=1-smooth
    p.inputs['Base Color'].default_value=tuple((int(color[j:j+2],16)/255)**2.2 for j in (0,2,4))+(1,)
    if texture:
        for i,suffix in enumerate(('', '_Normal')):
            node=g.nodes.new('ShaderNodeTexImage');node.location=(-790,250-410*i)
            node.image=bpy.data.images.load(str(actor/(texture+suffix+'.png')),check_existing=True)
            outlet=node.outputs[0]
            if i:
                node.image.colorspace_settings.name='Non-Color'
                norm=g.nodes.new('ShaderNodeNormalMap');norm.location=(-395,-270)
                g.links.new(outlet,norm.inputs['Color']);outlet=norm.outputs[0]
            g.links.new(outlet,p.inputs['Normal' if i else 'Base Color'])
    specs.append(dict(name=name,color='#'+color,texture=texture+'.png' if texture else '',smoothness=smooth,metallic=0))
    slots.append(m)
    return len(slots)-1
cloth=material('Stonewashed','ffffff',.29,'JPJeans')
stitch=material('Flax','504a40',.18)
ridge=material('Piping','191b25',.27)
black=material('Calfskin','141315',.47)
white=material('Panels','eeeefa',.39)
sole=material('Foam','eae6e2',.29)
bottom=material('Tread','ffffff',.31,'JPAtlas')
vertices=[];weights=[];faces=[];codes=[];coords=[]
def ramp(x):
    t=min(1,max(0,x))
    return t*t*(3-2*t)
def ga(x):return exp(-x*x)
def patch(nx,ny,get,mat,flip=False,uv=lambda u,v:(u,v)):
    start=len(vertices)
    for j in range(ny+1):
        for i in range(nx+1):
            u,v=i/nx,j/ny
            pt,bind=get(u,v)
            vertices.append(tuple(.001*x for x in pt));weights.append(bind)
            coords.append(uv(u,v))
            if i*j:
                a=len(vertices)-1;b=a-nx-1
                faces.append((b-1,a-1,a,b) if flip else (b-1,b,a,a-1))
                codes.append(mat(u,v) if callable(mat) else mat)
def welt(curve,r,m,segments,sub=5):
    path=[curve(i/segments) for i in range(segments+1)]
    points=[Vector(x[0]) for x in path];frames=[]
    up=Vector((.4,.4,1))
    for j in range(len(points)):
        direction=(points[min(j+1,segments)]-points[max(0,j-1)]).normalized()
        side=direction.cross(up).normalized()
        up=side.cross(direction).normalized()
        frames.append((up,side))
    def sample(u,v):
        j=round(v*segments)
        x,y=frames[j]
        return points[j]+r*(x*cos(u*tau)+y*sin(u*tau)),path[j][1]
    patch(sub,segments,sample,m)
def pattern(s):
    suffix='R' if s<0 else 'L'
    def bind(z,inner):
        hip=ramp((z-750+inner*85)/180)
        hip+=inner*(1-hip)*ramp((z-648)/81)
        knee=ramp((600-z)/185)
        foot=ramp((212-z)/130)
        return {'WW_Hips':hip,'WW_Thigh'+suffix:(1-hip)*(1-knee),'WW_Knee'+suffix:knee*(1-foot),'WW_Foot'+suffix:foot}
    def leg(a,z,offset=0):
        c=cos(a);x=sin(a)
        hip=ramp((z-729)/124)
        join=ramp((z-585)/144)
        high=ramp((z-865)/135)
        ankle=ramp((345-z)/255)
        knee=ramp((z-93)/398)
        # Angled cross creases at the cuffs with separate ridges on left and right.
        fold=0;lift=0
        for base,slope,width,depth in [(134,-13,9,10),(172,23,11,14),(235,-31,13,16),(301,37,18,11),(397,-38,15,4)]:
            f=(z-base-s*slope*x-8*s-13*cos(3*a+base)-7*sin(a*5+base*s))/width
            fold+=depth*(1.12*ga(f-.92)-.95*ga(f+.12)+.24*ga(f+1.4))
            lift-=width*.47*ga(f-.46)
        fold+=ga((z-476)/209)*(17*ga((x+.005*(z-457)-.035)/.31)-12*ga((x+.005*(z-457)-.34)/.22))*c*c
        if s>0:
            fold-=8*ga((z+37*x+6*cos(6*a)-365)/10)*ga((a+.46)/.6)
            fold+=7*ga((x-.46-.003*(z-410))/.23)*ga((z-547)/130)
        else:
            fold-=7*ga((z-23*x-540)/15)*ga((a-.59)/.53)
            fold+=6*ga((z-29*x-458)/26)*ga((a-.89)/.58)
        fold+=ga((z-331)/118)*(6.6*sin(a*3+z*.035+s*1.3)+3.6*sin(a*4-z*.04))
        fold+=ga((z-146)/42)*7*cos(a*4-s+z*.074)
        fold+=ga((z-489)/258)*(.96+2.6*x*x)*(sin(a*5+z*.016+s)+.65*cos(9*a-z*.028+2*s))
        fold+=ga((z-580)/174)*ga((a-1.53)/.22)*(2.6*sin(z*.077+11*c+sin(z*.042+s))+2.1*sin(z*.166+1+5*c))
        fold+=ga((z-784)/53)*sin(z*.19-3*x)*3.2*max(c,0)
        fold+=2*ga((a-1.57)/.05)
        # The front/back centre edges converge at the fork. Both sides are welded after drafting.
        width=97+3*ankle-28*ankle**3+7*ga((z-232)/100)-6*high
        outer=width+149-39*knee-15*hip
        inside=(149-39*knee-width)*(1-join)
        part=(x+1)*.5
        lateral=inside+(outer-inside)*(part+(sqrt(max(0,part))-part)*hip)
        edge=join*(1-hip)*(.94*(1-part)**4)
        lateral+=fold*x*ramp(lateral/32)
        depth=88+13*ga((z-260)/273)+7*ga((z-645)/201)+29*hip-9*high
        central=sqrt(max(0,1-part))
        front=(depth+fold)*(c*(1-hip)+central*hip*(1 if c>0 else -1))
        front+=knee*19*(1-hip)+3*ankle+edge*36*(1 if c>0 else -1)*ramp(abs(c)*3)
        height=z+lift+ankle**3*(48*max(0,c)**1.8-39+8*sin(3*a+1.9*s)-s*x*6)+hip*5*x
        lateral+=ankle**3*(6+9*c+4*cos(2*a))
        front+=ankle**3*(10+13*c)
        return (s*(lateral+offset*x),-front-offset*c,height),bind(z,(1-part)**3)
    def zmap(v):
        return 88+516*v+400*v**3
    patch(52,106,lambda u,v:leg(u*tau-pi/2,zmap(v)),cloth,s<0,lambda u,v:(u,(zmap(v)-88)/916))
    # Hem, inseam and raised, double stitched outseam.
    for h in (88,105):
        welt(lambda u:leg(u*tau-pi/2,h,.5),1.6 if h==88 else .66,ridge if h==88 else stitch,70)
    for a in (pi/2-.055,pi/2,pi/2+.055):
        welt(lambda u:leg(a,zmap(u),.68),1.6 if a==pi/2 else .61,ridge if a==pi/2 else stitch,106)
    welt(lambda u:leg(-pi/2,88+641*u,.05),1.31,ridge,78)
    if s>0:
        for shift in (0,.043):
            def lip(u,v):
                a=-pi/2+u*(.435+shift)*sin(min(1,v*3)*pi/2)
                offset=2+2.6*ga((u-.17)/.21)+1.4*ga((u-.84)/.14)+.9*sin(v*39+u*5)
                return leg(a,810+194*v,offset)
            if shift==0:
                patch(10,26,lip,cloth,False,lambda u,v:(.22+u*.049,.84+v*.148))
            def fly(v):
                angle=.408*min(1,sin(min(1,v*3)*pi/2))+shift
                return leg(-pi/2+angle,810+194*v-5*shift,2.7)
            welt(fly,.75,stitch,37)
        welt(lambda u:leg(-pi/2,755+248*u,2.7),2,ridge,36)
    # Separate skate shoe last. Coordinates in millimetres, toe points along -Y.
    foot={'WW_Foot'+suffix:1}
    def pos(x,y,z):
        return (s*(149.26+.992*x+.127*y),.127*x-.992*y,z),foot
    def widest(y):
        return (52+10*ga((y-124)/58)-3*ga((y-45)/36))*sqrt(max(.00001,1-((y-64)/150)**6))
    def floor(x,y):
        # The controller blends contact between 29 and 204 mm in front of the ankle
        # and a heel at -81 mm. Include toe-out, so the inner edge also clears the floor.
        forward=.992*y-.127*x
        return max(0,(forward-29)*17.1/175,(-forward-81)*.27)
    def outline(a):
        y=64+150*cos(a)
        x=widest(y)*(1 if sin(a)>0 else -1) if abs(sin(a))>.0001 else 0
        return x,y
    rings=[(.948,0),(.988,1),(1,3),(1,6),(.98,7),(.995,8),(.998,17),(.985,18),(.99,22),(.97,23),(.941,24)]
    def midsole(u,v):
        x,y=outline(u*tau)
        shrink,z=rings[round(v*10)]
        return pos(x*shrink,64+(y-64)*shrink,z+floor(x*shrink,64+(y-64)*shrink))
    patch(68,10,midsole,lambda u,v:black if v<.45 else sole,s<0)
    def base(u,v):
        y=64+150*cos(v*pi)
        x,y=(u*2-1)*widest(y)*.948,64+(y-64)*.948
        return x,y,floor(x,y)
    def bottomuv(u,v):
        x,y,_=base(u,v)
        return (137+.745*(y-64))/2048,1-(485+.59*x)/2048
    patch(8,34,lambda u,v:pos(*base(u,v)),bottom,s>0,bottomuv)
    def top(a,y,lift=0):
        width=widest(y)*.985
        z=24+floor(width*sin(a),64+(y-64)*.951)
        arch=(32+84*ga((y+5)/85)+8*ga((y-149)/43))*sqrt(max(0,1-((y-64)/150)**8))
        return pos((width+lift)*sin(a),64+(y-64)*.951,z+(arch*(1-.139*ramp(y/134))+lift)*max(0,cos(a))**.61)
    patch(26,42,lambda u,v:top(pi*(u-.5),64-150*cos(v*pi)),black,s>0)
    # Punched white toe box, stitched rand, tongue and eyestays.
    def toe(u,v,add=1):
        a=(u-.5)*1.92
        return top(a,120+6*cos(a*3)+v*(67+7*cos(a*2)),add)
    patch(22,12,toe,white,s>0)
    welt(lambda t:toe(t,1,1.8),.9,black,24)
    welt(lambda t:toe(t,1.027,1),.43,ridge,24)
    welt(lambda t:midsole(t, .7),.7,sole,68)
    for i in (-1,1):
        welt(lambda t:toe((i+1)*.5,t,1.8),.97,black,18)
        patch(7,15,lambda u,v:top(i*(.86+.46*u),-10+110*v+25*u,1.1),white,s*i>0)
        welt(lambda v:top(i*1.27,19+102*v,1.5),.69,sole,20)
        patch(8,16,lambda u,v:top(i*(.405+.49*u),40+85*v+9*u,2.4),black,s*i>0)
        welt(lambda v:top(i*.86,47+85*v,3.2),.73,ridge,17)
    for y in (144,152,160):
        for j in range(7):
            a=(j-3)*.153
            patch(3,3,lambda u,v:top(a+.04*(u-.5),y+1.9*(v-.5)+j%2,1.21),black,s>0)
    for y in (75,87,99,111,123):
        for i in (-1,1):
            def lace(u,v):
                a=(u-.5)*1.17
                return top(a,y+8.15*(v-.5)+i*a*9,6.6+i*1.52+1.33*sin(pi*v))
            patch(16,3,lace,white,s>0)
            welt(lambda t:lace(t,.97),.97,sole,16)
            welt(lambda t:lace(t,.03),.97,sole,16)
for k in [-1,1]:pattern(k)

mesh=bpy.data.meshes.new('JPJeans')
mesh.from_pydata(vertices,[],faces)
mesh.update()
ob=bpy.data.objects.new('JPJeans',mesh)
scene.collection.objects.link(ob)
for m in slots:mesh.materials.append(m)
mesh.polygons.foreach_set('material_index',np.array(codes,dtype='i'))
layer=mesh.uv_layers.new(name='JPPattern')
layer.data.foreach_set('uv',np.asarray(coords,dtype='f')[np.asarray(faces)].ravel())
groups={}
for i,d in enumerate(weights):
    for bone,weight in d.items():
        if weight<1e-6:continue
        if bone not in groups:groups[bone]=ob.vertex_groups.new(name=bone)
        groups[bone].add([i],weight,'REPLACE')
bm=bmesh.new();bm.from_mesh(mesh)
bmesh.ops.remove_doubles(bm,verts=bm.verts[:],dist=.000002)
bm.to_mesh(mesh);bm.free()
mesh.update()
for p in mesh.polygons:p.use_smooth=True
for v in mesh.vertices:
    assert .999<sum(g.weight for g in v.groups)<1.001
mesh.calc_loop_triangles()
print('JPJeans',len(mesh.vertices),len(mesh.loop_triangles),'tris',list(groups))
(temp/'jeans.json').write_text(json.dumps({'materials':specs},indent=2))
bpy.ops.wm.save_as_mainfile(filepath=str(temp/'jeans.blend'),compress=True)
if '--preview' in sys.argv:
    scene.world=bpy.data.worlds.new('Studio');scene.world.color=(.10,.10,.10)
    scene.render.engine='CYCLES';scene.cycles.samples=4;scene.view_settings.view_transform='AgX';scene.view_settings.look='AgX - Medium High Contrast'
    def aim(obj,pos,target):
        obj.location=pos;obj.rotation_euler=(Vector(target)-obj.location).to_track_quat('-Z','Y').to_euler()
    for pos,en,col,size in [((1.7,-1.7,1.88),155,(1,.96,.85),1.22),((-1,-.8,1.5),61,(.77,.9,1),1.7),((.95,1.43,2),182,(1,.97,.92),1.2)]:
        d=bpy.data.lights.new('Softbox','AREA');d.energy=en;d.color=col;d.shape='DISK';d.size=size
        l=bpy.data.objects.new('Light',d);scene.collection.objects.link(l);aim(l,pos,(0,0,.5))
    camera=bpy.data.cameras.new('View');camera.type='ORTHO'
    scene.camera=bpy.data.objects.new('View',camera);scene.collection.objects.link(scene.camera)
    scene.render.resolution_percentage=100
    for nm,loc,z,ortho,w,h in [('front',(0,-3,.82),.492,1.09,518,945),('shoes',(.52,-1.2,.43),.135,.66,840,515),('back',(-.4,3,.75),.515,1.12,525,930),('profile',(2,-.25,.25),.35,.8,520,790)]:
        camera.ortho_scale=ortho
        aim(scene.camera,loc,(0,-.025,z));scene.render.resolution_x=w;scene.render.resolution_y=h
        scene.render.filepath=str(temp/f'jeans_{nm}.png')
        bpy.ops.render.render(write_still=True)
