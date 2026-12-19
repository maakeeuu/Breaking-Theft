"""Three-seat hide sofa, club chair and hand-turned coffee-table set. Units: metres."""
from pathlib import Path
import bpy, bmesh, sys, random
from mathutils import Vector, Matrix, Euler
from math import sin,cos,tau,pi,sqrt,exp,radians,copysign
from functools import partial
from bisect import bisect_right
src=Path(__file__).resolve().parent
dst=src.parent/'Lounge.blend'
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene
sc.name='Lounge | Albuquerque'
bpy.context.preferences.filepaths.save_version=0
random.seed(386)
V=Vector
I=Matrix.Identity(4)
def transform(pos=(0,0,0),angles=(0,0,0)):
    return Matrix.Translation(pos) @ Euler([radians(a) for a in angles],'XYZ').to_matrix().to_4x4()
def col(rgb):
    return [((int(rgb[i:i+2],16)/255+.055)/1.055)**2.4 for i in [0,2,4]]+[1.]
def mat(s,rgb,rough=.52,metal=0):
    name='Ln'+s
    m=bpy.data.materials.new(name)
    m.use_nodes=True
    m.diffuse_color=col(rgb)
    m.roughness=rough
    m.metallic=metal
    nodes=m.node_tree.nodes
    link=m.node_tree.links.new
    bs=nodes.get('Principled BSDF')
    bs.inputs['Base Color'].default_value=m.diffuse_color
    bs.inputs['Roughness'].default_value=rough
    bs.inputs['Metallic'].default_value=metal
    for ending in ['','_Normal']:
        file=src.parents[1]/'Albuquerque/Assets/Art'/(name+ending+'.png')
        if not file.exists():continue
        tex=nodes.new('ShaderNodeTexImage')
        tex.image=bpy.data.images.load(str(file))
        if ending:
            tex.image.colorspace_settings.name='Non-Color'
            tex.location=(-720,-300)
            n=nodes.new('ShaderNodeNormalMap')
            n.location=(-340,-300)
            link(tex.outputs[0],n.inputs['Color'])
            n.inputs['Strength'].default_value=.82
            link(n.outputs[0],bs.inputs['Normal'])
        else:
            tex.location=(-520,300)
            link(tex.outputs[0],bs.inputs['Base Color'])
        tex.image.pack()
    return m
hide=mat('Chestnut','5c3827',.47)
piping=mat('Piping','42261b',.53)
oak=mat('Walnut','693923',.34)
gold=mat('Brass','c19353',.33,.79)
shadow=mat('Cord','271c15',.57)
quilt=mat('Afghan','91512b',.91)
sage=mat('Sage','9f9e71',.81)
chili=mat('Chili','9b3b22',.85)
fern=mat('Fern','5b6b46',.8)
book=mat('Monthly','a36337',.33)
ivory=mat('Vellum','d9c9ad',.5)
pot=mat('Raku','bd915d',.29)
celadon=mat('Celadon','576f54',.24)
rust=mat('Slip','90472b',.31)
ebony=mat('Ebonite','1d1b19',.41)
rubber=mat('Key','615d58',.62)
red=mat('Power','b13021',.42)
index=0
def collection(name):
    global group
    group=bpy.data.collections.new(name)
    sc.collection.children.link(group)
def add(name,verts,faces,m,t=I,smooth=True,uv=None):
    global index
    index+=1
    mesh=bpy.data.meshes.new(f'{name} {index:03}')
    mesh.from_pydata(verts,[],faces)
    mesh.update()
    mesh.materials.append(m)
    mesh.polygons.foreach_set('use_smooth',[smooth]*len(faces))
    layer=mesh.uv_layers.new(name='TexCoord')
    if uv:
        layer.data.foreach_set('uv',uv)
    else:
        vals=[]
        for f in mesh.polygons:
            a=max(range(3),key=lambda j:abs(f.normal[j]))
            for i in f.vertices:
                p=verts[i]
                vals.extend((p[(a+1)%3],p[(a+2)%3]))
        layer.data.foreach_set('uv',vals)
    obj=bpy.data.objects.new(mesh.name,mesh)
    group.objects.link(obj)
    obj.matrix_world=t
    return obj
def clamp(x,a,b):return max(a,min(b,x))
def gauss(t):
    return exp(-t*t) if abs(t)<4 else 0
def block(name,m,t,size,r=.004,steps=(2,2,2),deform=None,uv_scale=.63,edge=3):
    half=[s*.5 for s in size]
    r=min(r,min(half)*.99)
    slices=[]
    for i,c in enumerate(half):
        n=steps[i]
        j=edge if r>.0001 else 0
        main=[(2*l/n-1)*(c-r) for l in range(n+1)]
        arcs=[-c+r*l/j for l in range(j)]
        slices.append(arcs+main+[-a for a in arcs[::-1]])
    verts=[];idx={};faces=[];uv=[]
    for axis in range(3):
        a,b=(axis+1)%3,(axis+2)%3
        for sign in (-1,1):
            order={}
            for i,ai in enumerate(slices[a]):
                for j,bj in enumerate(slices[b]):
                    xyz=[0.,0.,0.]
                    xyz[axis]=sign*half[axis]
                    xyz[a]=ai;xyz[b]=bj
                    key=tuple(xyz)
                    if key not in idx:
                        p=V(xyz)
                        if r:
                            base=V([clamp(v,-h+r,h-r) for v,h in zip(xyz,half)])
                            norm=(p-base).normalized()
                            p=base+norm*r
                        if deform:
                            p=deform(p,[v/h for v,h in zip(xyz,half)],norm)
                        idx[key]=len(verts);verts.append(tuple(p))
                    order[i,j]=idx[key]
                    if not i or not j:continue
                    corners=[(i-1,j-1),(i,j-1),(i,j),(i-1,j)]
                    if sign<0:corners.reverse()
                    faces.append([order[p] for p in corners])
                    for l,k in corners:
                        uu,vv=slices[a][l],slices[b][k]
                        if m==oak and size[a]>size[b]: uu,vv=vv,uu
                        if m==fern:
                            uv.extend((.5+uu/size[a],.5+vv/size[b]))
                        else:
                            uv.extend((uu/uv_scale+.172*index,vv/uv_scale+.413*index))
    return add(name,verts,faces,m,t,bool(r),uv)
def tube(name,m,t,path,r=.002,n=6,loop=True):
    verts=[];faces=[]
    prev=V((1,0,0))
    cnt=len(path)
    for i,pos in enumerate(path):
        ax=(V(path[(i+1)%cnt if loop else min(i+1,cnt-1)])-V(path[(i-1)%cnt if loop else max(0,i-1)])).normalized()
        if abs(prev.dot(ax))>.98:
            prev=V((0,1,0)) if abs(ax.y)<.98 else V((0,0,1))
        v=ax.cross(prev).normalized()
        u=v.cross(ax).normalized()
        prev=u
        for j in range(n):
            angle=tau*j/n
            verts.append(tuple(V(pos)+r*(u*cos(angle)+v*sin(angle))))
            if not i and not loop:continue
            k=(i-1)%cnt*n
            a=i*n
            b=(j+1)%n
            faces.append((k+j,k+b,a+b,a+j))
    return add(name,verts,faces,m,t)
def turn(name,t,profile,m,materials=None,n=48):
    verts=[];faces=[];uv=[];ids=[]
    for i,(r,h) in enumerate(profile):
        for j in range(n):
            a=tau*j/n
            verts.append((r*cos(a),r*sin(a),h))
            if i==0:continue
            k=(i-1)*n
            j1=(j+1)%n
            faces.append((k+j,k+j1,k+n+j1,k+n+j))
            uv.extend((j/n,profile[i-1][1]*2,(j+1)/n,profile[i-1][1]*2,(j+1)/n,h*2,j/n,h*2))
            if materials:ids.append(materials.get(i,0))
    faces.extend((tuple(reversed(range(n))),tuple(range(len(verts)-n,len(verts)))))
    uv.extend([a for f in faces[-2:] for i in f for a in verts[i][:2]])
    ob=add(name,verts,faces,m,t,True,uv)
    if materials:
        for alt in materials['extra']:ob.data.materials.append(alt)
        ob.data.polygons.foreach_set('material_index',ids+[0,0])
    for f in ob.data.polygons[-2:]:f.use_smooth=False
    return ob
def pline(w,h,r):
    pts=[]
    for i,(a,b) in enumerate([(1,1),(-1,1),(-1,-1),(1,-1)]):
        cx=a*(w-r)
        cy=b*(h-r)
        for j in range(7):
            t=pi*.5*(i+j/6)
            pts.append((cx+r*cos(t),cy+r*sin(t)))
        x,y=pts[-1]
        for j in range(1,21):
            t=j/20
            pts.append((x if i%2 else x*(1-2*t),y*(1-2*t) if i%2 else y))
    return pts
def seat_pad(t,name,dims,seed,back=False):
    a,b,c=[s*.5 for s in dims]
    phi=seed*65.04
    stress=.0042 if back else .0021
    def deform(p,uvw,n):
        x,y,z=uvw
        u,w=(z,-x) if back else (x,z)
        cap=max(0,1-u*u)*max(0,1-y*y)
        rad=(1-u*u*y*y)
        h=cap*(.026 if back else .014)
        h+=gauss((w-.65)*4)*.004*(1-y*y)
        h+=.0015*(sin(4.5*y+u*5+phi)+cos(7*u+2*y-phi))*rad
        s=y+.19*u+.05*sin(u*7+phi+y*7.53)+.02*sin(y*13+3.1*phi)
        g1=gauss((1-abs(u))*3.8)
        g2=gauss((1-abs(y))*4.3)
        h+=stress*(g1*(.77*sin(s*45-phi)+sin(s*16+phi)-.55*sin(s*79-2*phi))+g2*(sin(u*32-y*5+phi)+.45*sin(u*60-11*y+phi)))
        if back:
            h-=gauss((u+.42-.13*y+.04*sin(y*5+phi))*18)*.013*gauss((y-.1)*1.6)
            h-=gauss((u+.55+.13*y)*14)*.008*gauss((y+.32)*2)
            h-=gauss((y-.32+.04*sin(u*5+phi))*24)*.008*gauss((u-.59)*3)
            h-=gauss((y+.58-.14*u)*21)*.007*gauss((u-.73)*4)
            h-=gauss((y+.12)*2)*.025*gauss((u-.96)*4)
        else:
            h-=gauss((y+.1)*2.1)*gauss((u-.07)*1.9)*.026
            h-=gauss((y-.64+.21*u)*28)*gauss((u+.64)*3.2)*.005
        disp=(n.x if back else n.z)
        p+=n*(h*(.27+.73*abs(disp)))
        if back:
            p.z-=.016*(1-y*y)*max(u,0)**3
            p.y+=.004*sin(3*u+phi)*(1-abs(y))
            p.x+=.003*sin(4*y-phi)
        return p
    r=.058 if not back else .075
    steps=(12,32,31) if back else (26,29,6)
    block(name,hide,t,dims,r,steps,deform,edge=4)
    for side in (-1,1):
        path=[]
        if back:
            for yy,zz in pline(b+.002,c+.002,r):
                p=V([side*(a-r+.018),yy,zz])
                nn=V([0,yy-clamp(yy,-b+r,b-r),zz-clamp(zz,-c+r,c-r)]).normalized()
                path.append(deform(p,[p[0]/a,yy/b,zz/c],nn))
        else:
            for xx,yy in pline(a+.002,b+.002,r):
                p=V([xx,yy,side*(c-r+.013)])
                nn=V([xx-clamp(xx,-a+r,a-r),yy-clamp(yy,-b+r,b-r),0]).normalized()
                path.append(deform(p,[xx/a,yy/b,p[2]/c],nn))
        tube(name+' | binding',piping,t,path,.0035,6)
def seat_set(t,count):
    wd=.636 if count==1 else .641
    interior=wd*count
    total=interior+.423
    for x in (-.365,.355):
        for y in (-1,1):
            turn('Foot',t@transform((x,y*(total/2-.117),0)),[(.052,0),(.055,.007),(.057,.025),(.062,.047),(.065,.083)],oak,n=18)
    block('Deck',hide,t@transform((0,0,.17)),(.914,total-.052,.234),.047,(6,26,4))
    block('Skirt',hide,t@transform((-.415,0,.168)),(.118,total-.079,.201),.038,(4,27,5),lambda p,f,n:p+n*(.002*sin(f[1]*21+f[2]*2)+.002*sin(f[1]*49+f[2]*5)))
    tube('Skirt | seam',piping,t,[(x,y,.103) for x,y in pline(.467,total*.5-.034,.039)],.004)
    block('Frame',hide,t@transform((.378,0,.504),(0,6,0)),(.181,total-.092,.731),.071,(6,20,13))
    tube('Frame | binding',piping,t@transform((.468,0,.504),(0,6,0)),[(0,y,z) for y,z in pline(total*.5-.12,.30,.043)],.003)
    for j in range(count):
        seed=j+2*count
        y=(j-(count-1)/2)*wd
        seat_pad(t@transform((-.093,y,.365),(0,1.3,0)),'Seat',(.757,wd+.004,.194),seed)
        seat_pad(t@transform((.208,y,.688),(0,12+(j%2),(-1)**j*.51)),'Backrest',(.239,wd+.018,.574+sin(j)*.007),seed,True)
    for sign in (-1,1):
        side=t@transform((-.025,sign*(interior/2+.102),.327))
        block('Arm | body',hide,side,(.884,.198,.465),.06,(12,6,10),lambda p,uvw,n:p+n*(.002*sin(uvw[0]*9+uvw[2]*3)))
        tube('Arm | welting',piping,side,[(-.433,y,z) for y,z in pline(.077,.204,.059)],.003)
        rest=t@transform((-.028,sign*(interior/2+.103),.553),(0,-5,0))
        def rolled(p,uvw,n):
            x,y,z=uvw
            q=.004*sin(9*x+2*z)+.002*sin(17*x+2*y)+.002*sin(28*x+y*5)
            p+=n*(q+.01*(1-x*x)*(1-y*y))
            p.z+=.028*(x*x)
            return p
        block('Arm | roll',hide,rest,(.95,.275,.218),.108,(24,7,5),rolled,edge=5)
        for x in (-.406,.404):
            path=[]
            for j in range(48):
                y,z=.136*cos(tau*j/48),.108*sin(tau*j/48)
                p=V((x,y,z))
                path.append(rolled(p,(x/.475,y/.136,z/.108),V((0,y,z)).normalized()))
            tube('Arm | roll piping',piping,rest,path,.0034)
def pillow(t,name,m,size,seed):
    a,b,c=[q*.5 for q in size]
    def puff(p,f,n):
        x,y,z=f
        full=(1-y*y)*(1-z*z)
        corner=(y*z)**2
        q=.006*sin(23*z+6*y+seed)*gauss((abs(y)-1)*5)
        q+=.006*sin(26*y+7*z-seed)*gauss((abs(z)-1)*4)
        q-=.013*(gauss((z+.6+.42*y)*21)*gauss((y-.6)*3)+gauss((z-.3-.54*y)*13)*gauss((y-.8)*3))
        q+=.011*sin(3.2*y+seed)*full
        p.x=x*(.013+.09*max(0,full)**.51+q)
        p.y*=1-.09*(1-z*z)
        p.z*=1-.10*(1-y*y)
        p.z-=.017*(1-y*y)
        p.x+=.026*y*z+.016*sin(3.6*z+seed)*y
        return p
    block(name,m,t,size,.024,(4,28,21),puff,edge=3,uv_scale=.33)
    path=[puff(V((0,y,z)),[0,y/b,z/c],None) for y,z in pline(b+.001,c+.001,.021)]
    tube(name+' | hem',m,t,path,.003)
collection('01 • Sofa')
sf=transform((.78,0,0))
seat_set(sf,3)
pillow(sf@transform((-.034,-.691,.635),(-16,23,-23)),'Throw',chili,(.225,.49,.421),3)
pillow(sf@transform((-.122,.193,.538),(10,32,4)),'Bolster',sage,(.189,.593,.302),1)
collection('02 • Club chair')
ct=transform((-.7,1.86,0),(0,0,90))
seat_set(ct,1)
pillow(ct@transform((-.007,.049,.564),(5,30,11)),'Throw',chili,(.173,.426,.288),2)
def crochet(t):
    # A granny-square throw folded lengthwise over the sofa's rolled back.
    prof=[(.047,.682),(.047,.753),(.061,.825),(.087,.895),(.113,.950),(.157,.978),(.215,.989),(.286,.997),(.355,.990),(.393,.955),(.46,.901),(.503,.870),(.52,.825),(.519,.775),(.513,.685),(.50,.548),(.49,.454),(.48,.335)]
    def sample(k,tt):
        v=[prof[clamp(k+j,0,len(prof)-1)] for j in [-1,0,1,2]]
        return [(b+.5*tt*(c-a+tt*(2*a-5*b+4*c-d+tt*(-a+3*(b-c)+d)))) for a,b,c,d in zip(*v)]
    vs=[];faces=[];uv=[];tex=[]
    arc=[0]
    for i in range(len(prof)-1):arc.append(arc[-1]+(V(prof[i+1])-V(prof[i])).length)
    width=1.145
    n,m=88,68
    for i in range(m+1):
        f=i/m
        q=f*arc[-1]
        l=min(len(prof)-2,bisect_right(arc,q)-1)
        x,z=sample(l,(q-arc[l])/(arc[l+1]-arc[l]))
        for j in range(n+1):
            u=j/n
            a=2*u-1
            r=u+.017*sin(6.5*f+3*u)+.007*cos(18*f-5*u)
            y=width*.5*a+.22+.027*f+.041*sin(f*3.1)
            y+=.009*cos(16*f+a*3)+.006*sin(175*f)*abs(a)**26
            wave=.014*sin(tau*5*r)+.007*sin(tau*9*r+1)+.004*sin(tau*22*r-.63)
            wave+=.009*sin(tau*(2.52*r+1.43*f))+.002*cos(tau*(1.9*r-6*f))
            weld=(.5+.5*cos(tau*6*u))**34
            stitch=(.5+.5*cos(tau*6*f))**32
            wave-=.002*(weld+stitch)
            wave+=.014
            girth=.5+.5*cos(f*6)
            xx=x+wave*tanh((f-.334)*9)
            zz=z+wave*gauss((f-.33)*6.32)
            zz-=.012*gauss((y-.01)*4)*gauss((f-.33)*5)
            zz+=.019*(u-.5)+(.03*sin(5*u+.75)+.012*sin(16*u)+.005*sin(211*u))*((f-.5)*2)**8
            vs.append((xx,y,zz));tex.append((u*1.5,f*1.5))
            if i and j:
                k=i*(n+1)+j
                faces.append((k-n-2,k-1,k,k-n-1))
                for b in faces[-1]:uv.extend(tex[b])
    # ordered grid: d/dprofile x d/dwidth points outwards at the crown
    geo=add('Afghan | granny squares',vs,faces,quilt,t,True,uv)
    bm=bmesh.new();bm.from_mesh(geo.data)
    if sum(f.normal.z for f in bm.faces)<0:
        bmesh.ops.reverse_faces(bm,faces=bm.faces[:])
    bm.to_mesh(geo.data);bm.free()
    md=geo.modifiers.new('Thickness','SOLIDIFY');md.thickness=.006
    bpy.context.view_layer.objects.active=geo
    bpy.ops.object.modifier_apply(modifier=md.name)
    ring=vs[:n]+[vs[i*(n+1)+n] for i in range(m)]+vs[-1:-n-1:-1]+[vs[i*(n+1)] for i in range(m,0,-1)]
    tube('Afghan | bound edge',pot,t,ring,.005)
    for k in range(0,n+1,2):
        p=V(vs[-n-1+k])
        wobble=.006*cos(.85*k)
        tube('Afghan | fringe',sage,t,[p,p+V((.001,wobble,-.011)),p+V((.002,wobble,-.026+wobble*.4))],.0026,4,False)
from math import tanh
collection('03 • Afghan')
crochet(sf)
collection('04 • Coffee table')
tb=transform((-.57,0,0))
for i in [-1,1]:
    for j in [-1,1]:
        t=tb@transform((i*.278,j*.647,0))
        block('Knee',oak,t@transform((0,0,.346)),(.071,.071,.089),.004)
        turn('Spindle',t,[(.023,0),(.027,.01),(.03,.022),(.028,.028),(.024,.031),(.021,.036),(.022,.058),(.028,.083),(.028,.092),(.024,.096),(.024,.101),(.019,.106),(.018,.138),(.021,.179),(.025,.205),(.032,.237),(.034,.252),(.033,.265),(.029,.271),(.023,.274),(.021,.278),(.026,.281),(.027,.284),(.028,.296),(.032,.3),(.032,.306)],oak,n=24)
        turn('Brass cuff',t,[(.026,.092),(.028,.094),(.028,.097),(.024,.10)],gold,n=24)
    block('Side apron',oak,tb@transform((.278*i,0,.353)),(.035,1.261,.076),.005)
    block('End apron',oak,tb@transform((0,.647*i,.353)),(.527,.035,.076),.005)
    block('Apron | moulding',oak,tb@transform((.294*i,0,.319)),(.011,1.251,.013),.004)
    block('End | moulding',oak,tb@transform((0,.66*i,.319)),(.523,.014,.013),.004)
    # Raised border with mitred bead
block('Top | lower fillet',oak,tb@transform((0,0,.387)),(.658,1.398,.023),.008)
block('Top | ovolo edge',oak,tb@transform((0,0,.404)),(.68,1.42,.032),.010,edge=4)
tube('Top | inset strip',shadow,tb,[(x,y,.42) for x,y in pline(.301,.671,.014)],.0018)
tube('Top | inlay',gold,tb,[(x,y,.42) for x,y in pline(.297,.667,.012)],.0012)
block('Runner',fern,tb@transform((0,0,.422)),(.496,1.23,.004),.0017)
for side in [-1,1]:
    for j in range(-25,26):
        dy=.01*(1.6+cos(j*7.6)*.5)
        tube('Runner | fringe',sage,tb,[(j*.0098,side*.611,.422),(j*.0098+.001,side*(.615+dy),.4215)],.0016,4,False)
collection('05 • Keepsakes')
def vase(t,sz,m,alt):
    profile=[(.032,0),(.04,.001),(.038,.004),(.048,.011),(.062,.025),(.074,.05),(.077,.071),(.076,.085),(.074,.095),(.069,.107),(.063,.116),(.057,.122),(.048,.128),(.038,.133),(.028,.139),(.025,.148),(.026,.154),(.034,.16),(.034,.165),(.03,.167),(.023,.167),(.022,.159),(.021,.147),(.023,.14),(.032,.128),(.056,.116),(.066,.096),(.069,.076),(.067,.051),(.057,.035),(.028,.019)]
    mod=[(r*sz,h*sz) for r,h in profile]
    return turn('Glazed ceramic',t,mod,m,{'extra':[alt,gold],6:1,7:1,8:2,9:1,11:1,17:1,18:1,19:2},36)
vase(tb@transform((.042,.403,.424)),1.02,celadon,pot)
vase(tb@transform((.021,-.384,.424)),.918,pot,rust)
turn('Bowl',tb@transform((-.013,.012,.424)),[(.052,0),(.06,.001),(.06,.007),(.057,.012),(.073,.017),(.105,.026),(.132,.043),(.145,.055),(.148,.061),(.147,.066),(.144,.067),(.141,.065),(.139,.061),(.123,.045),(.10,.033),(.063,.021),(.02,.018)],rust,{'extra':[celadon,gold],3:1,6:1,7:1,9:2,11:2,12:1,13:1,14:1,15:1,16:1},56)
for i in range(9):
    a=1.8*tau*i
    x=.071*cos(a) if i<5 else .036*cos(a)
    y=.068*sin(a) if i<5 else .039*sin(a)
    z=.476 if i<5 else .497
    turn('River pebble',tb@transform((x,y,z),(14+6*sin(8*a),18*sin(a),i*19)),[(.01,-.021),(.018,-.015),(.023,-.01),(.026,0),(.022,.009),(.017,.014),(.008,.017)],random.choice([pot,shadow,celadon,gold]),n=10)
collection('06 • Sunday')
for i in range(2):
    a=8 if not i else -7
    t=tb@transform((-.076,.408,.424+i*.007),(0,0,a))
    block('Monthly | pages',ivory,t@transform((0,0,.003)),(.21,.272,.006),.0015,(1,1,1),edge=2)
    block('Monthly | spine',rust,t@transform((-.105,0,.0035)),(.003,.272,.006),.001,(1,1,1),edge=1)
    add('Monthly | cover',[(-.106,-.137,.0063),(.106,-.137,.0063),(.106,.137,.0063),(-.106,.137,.0063)],[(0,1,2,3)],book,t,False,[0,0,1,0,1,1,0,1])
# Set the vase on top of the magazine stack
for ob in sc.objects:
    if 'Glazed' in ob.name and ob.location.y>0:
        ob.location.z+=.014
        ob.location.x-=.056
        ob.location.y-=.04
rc=tb@transform((.167,-.254,.431),(0,0,-14))
block('Remote',ebony,rc@transform((0,0,.004)),(.05,.178,.021),.009,(2,4,2))
block('Remote | lip',rubber,rc@transform((0,0,.004)),(.0504,.176,.002),.0008,(2,3,1),edge=1)
turn('Remote | nav',rc@transform((0,.027,.014)),[(.019,0),(.019,.003),(.017,.004),(.011,.004),(.011,.002)],rubber,n=24)
turn('Remote | select',rc@transform((0,.027,.015)),[(.009,0),(.009,.003),(.008,.004)],ebony,n=20)
for i in range(6):
    for j in [-1,0,1]:
        h=-.068+.014*i if i<4 else .06+.013*(i-4)
        block('Remote | key',red if (i,j)==(5,-1) else rubber,rc@transform((j*.0135,h,.015)),(.01,.0075,.005),.002,(1,1,1),edge=1)
for j in [-1,1]:
    block('Remote | volume',ivory,rc@transform((j*.012,-.007,.015)),(.014,.007,.004),.0018,(1,1,1),edge=1)
for ob in sc.objects:ob.select_set(False)
bpy.context.view_layer.objects.active=None
bpy.context.view_layer.update()
for c in bpy.data.collections:
    print(c.name,len(c.objects),sum(sum(len(f.vertices)-2 for f in ob.data.polygons) for ob in c.objects))
print('mesh count',len(sc.objects),'triangles',sum(sum(len(f.vertices)-2 for f in ob.data.polygons) for ob in sc.objects))
bpy.ops.wm.save_as_mainfile(filepath=str(dst),compress=True)
if '--preview' in sys.argv:
    collection('Preview')
    floor=mat('Floor','a78f78',.98)
    block('Ground',floor,transform((0,0,-.025)),(16,16,.049),0)
    sc.world=bpy.data.worlds.new('Studio')
    sc.world.color=(.24,.22,.21)
    def light(loc,p,sz,tint):
        d=bpy.data.lights.new('Softbox','AREA')
        d.energy=p
        d.shape='DISK'
        d.size=sz
        d.color=tint
        ob=bpy.data.objects.new('Softbox',d)
        group.objects.link(ob)
        ob.location=loc
        ob.rotation_euler=(V((0,0,.5))-ob.location).to_track_quat('-Z','Y').to_euler()
    light((-.4,3.8,3.2),250,2.1,(1.,.84,.69))
    light((-3,-2.,2.8),175,2.7,(.88,.9,1.))
    light((3,.1,3.3),220,2.,(1.,.87,.73))
    cam=bpy.data.objects.new('Proof',bpy.data.cameras.new('Proof'))
    group.objects.link(cam)
    sc.camera=cam
    sc.render.engine='CYCLES'
    sc.cycles.samples=5
    sc.cycles.use_denoising=True
    sc.cycles.max_bounces=3
    sc.render.resolution_x=1280
    sc.render.resolution_y=832
    sc.render.resolution_percentage=100
    sc.view_settings.view_transform='AgX'
    sc.view_settings.look='AgX - Medium High Contrast'
    def expose(name,pos,target,lens):
        cam.location=pos
        cam.rotation_euler=(V(target)-cam.location).to_track_quat('-Z','Y').to_euler()
        cam.data.lens=lens
        sc.render.filepath=str(src/(name+'.png'))
        bpy.ops.render.render(write_still=True)
    expose('front',(-3.33,-2.14,1.98),(.1,.45,.5),36)
    expose('rear',(3.39,-1.34,1.82),(.78,.15,.57),39)
    if '--close' in sys.argv:expose('details',(-1.83,-.25,1.38),(-.5,0,.49),48)


