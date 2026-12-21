"""Short textured crop. Called in jesse.py after the newly sculpted skull has been linked."""
from mathutils.bvhtree import BVHTree
from random import Random
from functools import lru_cache
rand=Random(513)
hair=Cloth()
for key,c,r in [('Umber','2f251e',.8),('Walnut','4e4133',.78),('LightBrown','695746',.69),('Chestnut','8b7255',.72),('Shadow','1e1411',.58)]:
    mat(key,c,r,flat=True)
# Longitudinal microstructure. Use bands of varying period to break up
# the anisotropic highlight within each larger, independently combed lock.
def filaments():
    n=512
    y,x=np.mgrid[0:n,0:n]/n
    s=x+.012*np.sin(tau*(y+x*3))+.004*np.cos(tau*(x*9-y*2))
    rng=np.random.default_rng(535)
    f=np.zeros_like(x)
    for i in range(94):
        f+=np.sin(tau*(rng.integers(10,110)*s+rng.uniform()+rng.uniform(.08,.38)*np.sin(y*tau+rng.uniform(0,tau))))
    f/=7.1
    val=np.clip(.75+.33*f+.22*np.cos(tau*s*12)+.07*rng.normal(size=x.shape),.14,2.1)
    def write(file,channels,normal):
        im=bpy.data.images.new(file,width=n,height=n,alpha=False,float_buffer=True)
        if normal:im.colorspace_settings.name='Non-Color'
        im.pixels.foreach_set(np.dstack([*channels,np.ones_like(x)]).astype('f').ravel())
        im.update();im.filepath_raw=str(actor/(file+'.png'));im.file_format='PNG'
        im.save();bpy.data.images.remove(im)
    write('JPLocks',[val*c for c in srgb('3d342d')[:3]],False)
    dx,dy=[.36*(np.roll(f,1,i)-np.roll(f,-1,i)) for i in [1,0]]
    mag=np.sqrt(1+dx**2+dy**2)
    write('JPLocks_Normal',[.5+.5*d/mag for d in [dx,dy,1]],True)
filaments()
silk=mat('Locks','ffffff',.79,T='JPLocks',flat=True)
nodes=silk.node_tree.nodes
ns=nodes.new('ShaderNodeTexImage');ns.image=bpy.data.images.load(str(actor/'JPLocks_Normal.png'))
ns.image.colorspace_settings.name='Non-Color';ns.location=(-630,-140)
bn=nodes.new('ShaderNodeNormalMap');bn.location=(-300,-170);bn.inputs['Strength'].default_value=.82
silk.node_tree.links.new(ns.outputs[0],bn.inputs[1]);silk.node_tree.links.new(bn.outputs[0],nodes.get('Principled BSDF').inputs['Normal'])
# Eight staggered clusters. Each ribbon has individually curved filaments with
# tapered roots and tips. HDRP and Cycles both cut away the gaps between hairs.
def fibre_atlas():
    n=1024
    rng=np.random.default_rng(5148)
    y,x=np.mgrid[0:n,0:n//8]
    t=y/(n-1)
    coverage=np.zeros((n,n));value=np.full((n,n),.6)
    for k in range(8):
        area=np.s_[:,128*k:128*k+128]
        for i in range(32):
            start=rng.uniform(3,125)
            end=(start-64)*rng.uniform(.42,1.04)+rng.uniform(41,88)
            top=rng.uniform(.57,1.025)
            bend=rng.uniform(-13,13)
            freq=rng.uniform(3.2,8.5)
            path=start*(1-t)+end*t+(bend*np.sin(t*pi)+2.7*np.sin(t*freq+start))
            width=rng.uniform(.86,1.96)*np.minimum(.99,np.maximum(0,(top-t)*3.65))*np.minimum(1,t*9+.22)
            root_delay=rng.uniform(-.11,.26)+.08*abs(start-64)/64
            width*=np.clip((t-root_delay)*6,0,1)
            val=np.clip(width-abs(path-x)+.42,0,1)*np.clip((top-t)*89,0,1)*np.clip((t-root_delay)*36,0,1)
            col=rng.uniform(.34,2.36)*(.32+1.15*np.sqrt(t))*(.9+.08*np.sin(t*27+start))
            value[area]=np.where(val>.3,col,value[area])
            coverage[area]=np.maximum(val,coverage[area])
        coverage[area]*=np.clip(np.minimum(x,127-x)*.26,0,1)
    tex=bpy.data.images.new('JPGroom',width=n,height=n,alpha=True,float_buffer=True)
    tex.alpha_mode='STRAIGHT'
    tex.pixels.foreach_set(np.dstack([*[value*c*coverage for c in srgb('3c332b')[:3]],coverage]).astype('f').ravel())
    tex.update();tex.filepath_raw=str(actor/'JPGroom.png');tex.file_format='PNG';tex.save()
    bpy.data.images.remove(tex)
if not (actor/'JPGroom.png').exists() or '--fibres' in args:fibre_atlas()
cards=mat('Fibres','ffffff',.87,T='JPGroom',flat=True)
tree=cards.node_tree
cut=tree.nodes.new('ShaderNodeMath');cut.operation='GREATER_THAN';cut.inputs[1].default_value=.31
tree.links.new(next(n for n in tree.nodes if n.type=='TEX_IMAGE').outputs['Alpha'],cut.inputs[0])
tree.links.new(cut.outputs[0],tree.nodes.get('Principled BSDF').inputs['Alpha'])
sc.cycles.transparent_max_bounces=24
head=next(o for o in sc.objects if o.type=='MESH' and any(m.name=='JPFace' for m in o.data.materials))
bpy.context.view_layer.update()
crown=BVHTree.FromObject(head,bpy.context.evaluated_depsgraph_get())
origin=Vector((0,-4,1685))
line=profile([(0,1755),(.27,1756),(.55,1756),(.71,1750),(.83,1736),(.91,1710),(1.04,1695),(1.14,1679),(1.24,1673),(1.31,1686),(1.45,1702),(1.61,1703),(1.81,1695),(1.96,1668),(2.12,1649),(2.29,1625),(2.65,1618),(pi,1614)])
def bare(v):
    pos,_,_,_=crown.ray_cast(origin*.001,v.normalized(),.25)
    assert pos is not None, v
    return pos*1000
@lru_cache(None)
def rootline(a):
    a=atan2(sin(a),cos(a))
    h=line(abs(a))[0]+1.4*sin(8*a)+.84*sin(21*a)+.38*sin(41*a)+2*sin(a)
    lo,hi=-1.24,1.4
    for _ in range(12):
        t=(lo+hi)*.5
        p=bare(Vector((sin(a)*cos(t),-cos(a)*cos(t),sin(t))))
        if p.z<h:lo=t
        else:hi=t
    return (p-origin).normalized()
def outer(v,lift=0):
    v=v.normalized()
    p=bare(v)
    n=Vector((v.x*1.24,v.y,v.z*.94)).normalized()
    x,y,z=p
    crest=ramp(1725,1780,z)*ramp(78,-51,y)
    height=3.45+.84*ramp(1650,1750,z)+crest*(7-1.6*ga(x-38+.16*(y+64),7.3))
    height+=ga(y+67,44)*ga(x+16,49)*ramp(1720,1750,z)*4.7
    height+=.85*sin(6.1*v.x+4.4*v.y)*sin(5*v.z+v.y*3)
    return p,n,height
def scalp(u,t):
    v=rootline((u*2-1)*pi)
    theta=asin(v.z)+(pi*.5-asin(v.z)-.0002)*t
    a=(u*2-1)*pi
    p,n,height=outer(Vector((sin(a)*cos(theta),-cos(a)*cos(theta),sin(theta))))
    amount=ramp(0,.068+.115*ramp(1.38,.75,abs(a)),t)
    return p+n*(-1.45+(height-.32)*amount)
hair.grid(120,36,scalp,'WW_Head','Locks',lambda u,t,p:(u*12+.46*t,t*2),closed=True)
# A compact undercoat follows the skull. Tapered ribbons grow in local groups
# over it instead of forming a few long ridges over the whole cranium.
def comb(a,t,primary=False):
    v=rootline(a)
    alpha=asin(v.z)
    angle=alpha+(pi*.5-alpha)*t
    direction=Vector((sin(a)*cos(angle),-cos(a)*cos(angle),sin(angle)))
    p,n,h=outer(direction)
    x,y,z=p
    high=ramp(1722,1776,z)
    front=ramp(65,-45,y)
    sweep=high*front
    # Short growth on the sides turns back around the ear and into the nape.
    # Near the temples the upper locks flow gradually into the lifted fringe.
    ridge=ramp(1734,1777,z)*ramp(52,-32,y)
    cheek=ramp(-10,-50,y)*ramp(1762,1714,z)
    part=ramp(25,49,x+.14*(y+57))
    roll=.5*sin(x*.195+y*.093)+.5*sin(y*.244-.081*x+.13*z)
    tuft=.5*sin(.254*x+.057*y)+.5*sin(.48*x-.119*y+.098*z)
    target=Vector((.22*sin(a)*high+.155*roll, .43+.47*high, -.98+.59*high))
    target=target.lerp(Vector((0,.63,.24)),cheek)
    target=target.lerp(Vector((-1.12+1.94*part+.42*roll,.19+.52*tuft,.79+.47*tuft)),ridge)
    noise=.10+.094*sweep
    target+=Vector(tuple(rand.gauss(0,noise) for i in range(3)))
    along=(target-n*n.dot(target)).normalized()
    side=along.cross(n).normalized()
    length=rand.uniform(13,23)+high*rand.uniform(5,12)+sweep*rand.uniform(4,11)
    length*=.68+.32*ramp(1638,1698,z)
    bend=length*rand.uniform(-.114,.114)
    lift=rand.uniform(-.72,.92)+high*(.65+1.6*tuft)
    rootfade=ramp(-.02,.16,t)
    width=rand.uniform(1.86,3.53) if primary else rand.uniform(.85,2.2)
    length*=1 if primary else .86
    base=(rootfade*.53-.06)*h
    peak=h+lift+1.79+high*rand.uniform(.55,2.7)
    tip=peak+rand.uniform(-.88,1.15)+sweep*(rand.uniform(.68,5.9)+8.4*tuft)
    flip=rand.uniform(-.4,.4)
    phase=rand.uniform(0,tau)
    frames=[]
    for i in range(7):
        u=i/6
        g=p+along*(length*u)+side*(bend*u*u+.48*sin(u*pi))
        q,N,H=outer(g-origin)
        depth=base+(peak-base)*ramp(0,.65,u)+(tip-peak)*u*u
        d=depth+(H-h)*u*.71
        if y>20 and q.z<1632:d=min(d,4.35-7.6*ramp(1632,1612,q.z))
        # Tuck the hair into the brow and clear the rim of the ear.
        if y<32:d*=.39+.61*ramp(1674,1711,z)
        if q.z>1632:d-=max(0,d+2.2)*ramp(1704,1698,q.z)*ramp(26,21,abs(q.y))
        w=width*(.66+.35*sin(u*pi))*(1-.43*u**2.5)
        frames.append((q+N*d,side,N,w,flip+.31*sin(u*3+phase)))
    def panel(u,t):
        q,B,N,w,tw=frames[round(6*t)]
        return q+(B+N*tw)*w*(2*u-1)+N*(sin(pi*u)*w*.19)
    island=rand.randrange(8)
    def reveal(u,t,p):return ((island+.004+.992*u)/8,t*.99)
    if primary:hair.grid(2,6,panel,'WW_Head','Fibres',reveal)
    for k in range(2):
        fiber=rand.uniform(.054,.103)
        key=rand.choices(['Umber','Walnut','LightBrown','Chestnut','Shadow'],[.27,.26,.25,.082,.14])[0]
        offset=rand.uniform(-1.25,1.25)
        fly=rand.uniform(.11,1.44)+rand.random()**9*4.6
        curl=rand.uniform(-2.6,2.6)
        def filament(u,t):
            q,B,N,w,tw=frames[round(6*t)]
            d=offset*w+curl*t*t
            return q+B*(d+fiber*(2*u-1)*(1-.94*t*t))+N*(.22*w+d*tw+fly*sin(1.94*t))
        hair.grid(1,6,filament,'WW_Head',key)
for j in range(2030):
    a=rand.uniform(-pi,pi)
    t=1-(1-rand.uniform(.004,.997))**.78
    comb(a,t,j<1850)
# Denser, closely clipped guide groups at the back. A jittered grid avoids
# bald patches where the skull has the largest surface area.
for j in range(28):
    for k in range(15):
        a=pi+((j+rand.random())/28-.5)*2.65
        comb(atan2(sin(a),cos(a)),(k+rand.random())*.58/15,True)
for j in range(510):
    a=rand.uniform(-1.23,1.2)
    comb(a,rand.uniform(-.018,.64),j<480)
# Loose locks along the crest. Each forms a small fan above the shorter layers.
for j in range(19):
    x=-53+5.5*j+rand.uniform(-3,3)
    y=rand.uniform(-57,-18)
    guide=Vector((x,y,87))
    rise=rand.uniform(12,21)
    spread=rand.uniform(-18,1) if x<33 else rand.uniform(6,19)
    lean=rand.uniform(-12,10)
    for k in range(8):
        v=guide+Vector((rand.gauss(0,3.8),rand.gauss(0,4.1),0))
        p,n,h=outer(v)
        w=rand.uniform(1.7,3.1)
        tilt=rand.uniform(-.55,.55)
        axis=Vector((spread+rand.gauss(0,3),lean+rand.gauss(0,4),rise+rand.gauss(0,2)))
        side=Vector((axis.z,0,-axis.x)).normalized()+Vector((0,tilt,0))
        root=p+n*(h-4.1)
        tip=p+n*(h+2.3)+axis
        def spike(u,t):
            return root.lerp(tip,t)+n*(4.1*sin(t*pi))+side*(2*u-1)*w*(1-.83*t)
        # Loose individual ends extend beyond the alpha clumps. Use an
        # independent seed to keep the guide distribution stable.
        fly=Random(513+j*8+k)
        for strand_index in range(3):
            offset=Vector((fly.uniform(-3,3),fly.uniform(-2.2,2.2),fly.uniform(-1,6.53)))
            curl=side*fly.uniform(-2.8,2.8)
            radius=fly.uniform(.071,.139)
            shade=fly.choice(['Shadow','Umber','Walnut','LightBrown','Chestnut'])
            def free_end(u,t):
                return spike(.5,t)+offset*t+curl*sin(3.9*t)+side*(2*u-1)*radius*(1-.83*t*t)
            hair.grid(1,5,free_end,'WW_Head',shade)
        island=rand.randrange(8)
        hair.grid(1,5,spike,'WW_Head','Fibres',lambda u,t,p:((island+.004+.992*u)/8,t*.99))
for j in range(455):
    comb(rand.uniform(-pi,pi),rand.uniform(-.04,.12),False)
# A staggered run of short cards at the forehead fades the undercoat into
# the first locks. They follow the surface for the first 8-12 mm.
for j in range(171):
    a=rand.uniform(-1.16,1.14);v=rootline(a)
    outwards=.32 if a>.54 else -.88
    to=Vector((outwards+rand.uniform(-.24,.23),.45,.72))
    phase=rand.uniform(-.021,.038)
    length=rand.uniform(.2,.52)
    width=rand.uniform(.92,2.1)
    island=rand.randrange(8)
    tilt=rand.uniform(-.16,.16)
    frames=[]
    for t in map(float,seq(6)):
        q,n,h=outer((v+to*(phase+t*length)).normalized())
        growth=ramp(.0,.86,t)
        lift=-.92+(h+4.4)*growth
        direction=n.cross(to).normalized()
        frames.append((q+n*lift,direction+n*tilt))
    def fringe(u,t):
        q,axis=frames[round(6*t)]
        return q+axis*width*(2*u-1)*(.08+.92*sin(t*pi*.8)**.88)
    hair.grid(1,6,fringe,'WW_Head','Fibres',lambda u,t,p:((island+.004+.992*u)/8,t*.99))
# Independent vellus hairs soften the outline of the cropped temple and brow.
for j in range(780):
    a=rand.uniform(-1.19,1.19)
    v=rootline(a)
    direction=Vector(((-.66 if a<.55 else .28)+rand.uniform(-.28,.29),.48,.93))
    length=rand.uniform(.11,.29)
    start=rand.uniform(-.066,.022)
    strand=rand.uniform(.044,.109)
    frames=[]
    for t in map(float,seq(4)):
        p,n,h=outer((v+direction*(start+length*t)).normalized())
        frames.append((p+n*(-.13+(h*.83+1.3)*t**1.62),n.cross(direction).normalized()))
    def fineoutline(u,t):
        p,L=frames[round(4*t)]
        return p+L*(2*u-1)*strand*(1-.82*t)
    hair.grid(1,4,fineoutline,'WW_Head',rand.choice(['Shadow','Umber','Walnut','LightBrown']))
# Fine staggered growth at the boundary, tucked into the longer locks.
for j in range(620):
    a=rand.uniform(-pi,pi)
    v=rootline(a)
    if 1.22<abs(a)<1.9:continue
    to=Vector((-.5 if a<.45 else .47,.56,.87 if abs(a)<1.17 else .82))
    depth=rand.uniform(.12,.39)
    width=rand.uniform(.053,.13)
    start=rand.uniform(-.026,.018)
    track=[]
    for t in map(float,seq(5)):
        d=(v+to*(start+depth*t)).normalized()
        p,n,h=outer(d)
        track.append((p+n*(-.48+(h+2.7)*ramp(0,.64,t)),n.cross(to).normalized()))
    def fine(u,t):
        p,x=track[round(t*5)]
        return p+x*((2*u-1)*width*(1-.82*t))
    hair.grid(1,5,fine,'WW_Head',rand.choice(['Shadow','Umber','Walnut']))
hair.end('JP_SweptHair')
