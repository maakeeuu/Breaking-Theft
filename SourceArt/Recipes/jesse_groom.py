"""Short side part. Called in jesse.py after the newly sculpted skull has been linked."""
from mathutils.bvhtree import BVHTree
from random import Random
from functools import lru_cache
rand=Random(513)
hair=Cloth()
for key,c,r in [('Umber','241a15',.53),('Walnut','37261e',.50),('LightBrown','4c3628',.52),('Chestnut','5b402c',.48),('Shadow','1e1411',.58)]:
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
    write('JPLocks',[val*c for c in srgb('3b2b21')[:3]],False)
    dx,dy=[.36*(np.roll(f,1,i)-np.roll(f,-1,i)) for i in [1,0]]
    mag=np.sqrt(1+dx**2+dy**2)
    write('JPLocks_Normal',[.5+.5*d/mag for d in [dx,dy,1]],True)
filaments()
silk=mat('Locks','ffffff',.67,T='JPLocks',flat=True)
nodes=silk.node_tree.nodes
ns=nodes.new('ShaderNodeTexImage');ns.image=bpy.data.images.load(str(actor/'JPLocks_Normal.png'))
ns.image.colorspace_settings.name='Non-Color';ns.location=(-630,-140)
bn=nodes.new('ShaderNodeNormalMap');bn.location=(-300,-170);bn.inputs['Strength'].default_value=.82
silk.node_tree.links.new(ns.outputs[0],bn.inputs[1]);silk.node_tree.links.new(bn.outputs[0],nodes.get('Principled BSDF').inputs['Normal'])
head=next(o for o in sc.objects if o.type=='MESH' and any(m.name=='JPFace' for m in o.data.materials))
bpy.context.view_layer.update()
crown=BVHTree.FromObject(head,bpy.context.evaluated_depsgraph_get())
origin=Vector((0,-4,1685))
line=profile([(0,1746),(.27,1748),(.55,1750),(.71,1746),(.83,1736),(.91,1710),(1.04,1695),(1.14,1679),(1.24,1664),(1.31,1671),(1.45,1693),(1.61,1696),(1.81,1687),(1.96,1664),(2.12,1633),(2.29,1615),(2.65,1605),(pi,1601)])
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
    crest=ramp(1710,1780,z)*ramp(69,-49,y)
    height=5.1+2.6*ramp(1650,1750,z)+crest*(9-4.5*ga(x-38+.16*(y+64),7.3))
    height+=ga(y+67,44)*ga(x+16,49)*ramp(1720,1750,z)*6
    height+=1.3*sin(6.1*v.x+4.4*v.y)*sin(5*v.z+v.y*3)
    return p,n,height
def scalp(u,t):
    v=rootline((u*2-1)*pi)
    theta=asin(v.z)+(pi*.5-asin(v.z)-.0002)*t
    a=(u*2-1)*pi
    p,n,height=outer(Vector((sin(a)*cos(theta),-cos(a)*cos(theta),sin(theta))))
    amount=ramp(.0,.13,t)
    return p+n*(-1.5+(height-1.6)*amount)
hair.grid(100,30,scalp,'WW_Head','Umber',closed=True)
# Frame each lock along the tangent of the scalp. Substrands follow the
# same path, with a different phase, taper and lift at the tips.
def comb(a,via,end,width,bulk,offset=0,length=13,count=6):
    start=rootline(a)
    start=(start+Vector((0,.026,.067))*rand.uniform(-.31,.91)).normalized()
    b=Vector(via).normalized()
    c=Vector(end).normalized()
    knots=[]
    drift=rand.uniform(-1,1)
    for t in map(float,seq(length)):
        v=(start*(1-t)**2+2*t*(1-t)*b+c*t*t).normalized()
        p,n,h=outer(v)
        falloff=ramp(0,.15,t)
        arch=sin(pi*t)**.73
        h=falloff*(h+offset+bulk*(.22+.78*arch))-1.3-5.8*ramp(.69,1,t)
        knots.append((p+n*h,n))
    frames=[]
    for j,(p,n) in enumerate(knots):
        t=j/length
        axis=(knots[min(j+1,length)][0]-knots[max(j-1,0)][0]).normalized()
        lateral=axis.cross(n).normalized()
        if frames and frames[-1][1].dot(lateral)<0:lateral.negate()
        m=lateral.cross(axis).normalized()
        if m.dot(n)<0:m.negate()
        width_here=width*(.155+.83*sin(pi*t)**.54)*(1-.97*ramp(.64,1,t))
        frames.append((p+lateral*drift*sin(t*7),lateral,m,width_here))
    def ribbon(u,t):
        p,L,N,w=frames[round(t*length)]
        phase=u*tau
        return p+L*(w*cos(phase))+N*(w*.34*sin(phase))
    def strandUV(u,t,p):return (u*(width/8)+drift,t)
    hair.grid(8,length,ribbon,'WW_Head','Locks',strandUV,closed=True)
    for i in range(count):
        strand=rand.uniform(.09,.31)
        factor=rand.uniform(-1.03,1.03)
        bias=rand.uniform(-1.25,1.1)
        seed=rand.uniform(0,tau)
        fly=rand.random()<.092
        key=rand.choices(['Umber','Walnut','LightBrown','Chestnut','Shadow'],[.25,.25,.27,.11,.12])[0]
        def filament(u,t):
            p,L,N,w=frames[round(t*length)]
            d=factor+.052*sin(11*t+seed)
            h=w*.34*sqrt(max(0,1-d*d))+bias*.6
            h+=.29*sin(9*t+seed)+(.96+3.46*fly)*sin(t*pi)
            return p+L*(d*w+(2*u-1)*strand*(1-t**3)+.48*sin(t*8+seed))+N*h
        hair.grid(1,length,filament,'WW_Head',key)
# Offset part, frontal sweep, compressed temples, growth down the nape.
for j in range(20):
    k=j/19
    a=-.91+1.36*k+rand.uniform(-.021,.021)
    comb(a,(-1.13+1.21*k+rand.uniform(-.096,.096),-.88,1.26),(-.98+1.04*k,.68+.58*k,.14+.61*k),rand.uniform(5.2,8.7),rand.uniform(2.4,6.6),.5,19,12)
for j in range(10):
    k=j/9
    comb(.485+.51*k,(.37+k*.62,-.69,1.35-1.02*k),(.56+.42*k,.69,1.02-1.14*k),rand.uniform(4.5,7.1),2.6,0,17,10)
for s in (-1,1):
    for j in range(13):
        k=j/12
        comb(s*(.55+.45*k),(s*(.55+.55*k),-.52,1.5-1.1*k),(s*(.32+.54*k),.68,.74-.7*k),rand.uniform(4.5,8),1.45,-1.3,15,4)
    for j in range(22):
        k=j/21
        a=s*(.88+.54*k+rand.uniform(-.034,.024))
        comb(a,(s*1.15,-.59+k*.37,.71-.63*k),(s*.8,.92,.19-.45*k),rand.uniform(2.5,5.3),2.1,-.15,13,6)
    for j in range(30):
        k=j/29;a=s*(1.46+1.68*k)
        comb(a,(s*(1.05-.97*k),.96,.21+.51*k),(s*(.53-.6*k),.18,1),rand.uniform(3.9,6.4),1.7,-.49,14,7)
# Secondary strands drawn obliquely across the joins at the parietal ridge.
for s in [-1,1]:
    for j in range(13):
        k=j/12
        comb(s*(.87+.82*k),(s*(1.03+.23*k),.02-.51*(1-k),.83-.56*k),(s*.32,.94,.42-.55*k),rand.uniform(2.25,4.1),1.2,-.44,15,4)
for j in range(17):
    k=j/16
    comb(-.76+1.16*k,(-1.06+1.08*k,-1.03,1.25),(-.78+.78*k,.68,.26+.36*k),rand.uniform(1.82,3.54),rand.uniform(3.2,6.1),2.04,18,4)
# Fine staggered growth at the boundary, tucked into the longer locks.
for j in range(620):
    a=rand.uniform(-pi,pi)
    v=rootline(a)
    to=Vector((-.5 if a<.45 else .47,.56,.87 if abs(a)<1.17 else .32))
    depth=rand.uniform(.12,.39)
    width=rand.uniform(.088,.21)
    start=rand.uniform(-.058,.026)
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
