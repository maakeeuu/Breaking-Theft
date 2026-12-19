"""Steam-bent rocking chair with woven cane back. Reuses tools and dark timber of Lounge."""
from pathlib import Path
src=Path(__file__).parent
common=(src/'furniture.py').read_text(encoding="utf-8-sig")
exec(common[:common.index('def seat_pad(')])
dst=dst.with_name('Rocker.blend')
sc.name='Bentwood rocker'
T=transform((-1.6,-1.85,0),(0,0,-143.130102))
R=mat('Cane','bc8849',.64)
Q=mat('Reed','966032',.63)
def follow(pts,j=6):
    pts=[V(a) for a in pts]
    out=[]
    for i in range(len(pts)-1):
        a,b,c,d=[pts[clamp(i+k,0,len(pts)-1)] for k in [-1,0,1,2]]
        for x in range(j):
            t=x/j
            out.append((2*b+t*(-a+c+t*(2*a-5*b+4*c-d+t*(-a+3*(b-c)+d))))*.5)
    return out+[pts[-1]]
def rail(name,pts,wd=.016,h=.016,n=12,orient=(0,1,0),m=oak,t=T):
    pts=[V(p) for p in pts]
    track=[0]
    for i in range(1,len(pts)):track.append(track[-1]+(pts[i]-pts[i-1]).length)
    vs=[];faces=[];uv=[]
    for i,p in enumerate(pts):
        d=(pts[min(i+1,len(pts)-1)]-pts[max(i-1,0)]).normalized()
        v=d.cross(V(orient)).normalized()
        u=v.cross(d).normalized()
        for j in range(n):
            angle=tau*j/n
            a=cos(angle);b=sin(angle)
            a=copysign(abs(a)**.72,a);b=copysign(abs(b)**.72,b)
            vs.append(tuple(p+u*(wd*a)+v*(h*b)))
            if i:
                k=(i-1)*n
                l=(j+1)%n
                faces.append((k+j,k+l,k+n+l,k+n+j))
                u0=j*wd*tau/(n*.9);u1=(j+1)*wd*tau/(n*.9)
                v0=track[i-1]/.9;v1=track[i]/.9
                uv.extend([u0,v0,u1,v0,u1,v1,u0,v1])
    faces.extend((tuple(reversed(range(n))),tuple(range(len(vs)-n,len(vs)))))
    for f in faces[-2:]:
        for i in f:uv.extend(vs[i][:2])
    ob=add(name,vs,faces,m,t,True,uv)
    for p in ob.data.polygons[-2:]:p.use_smooth=False
    return ob
def button(x,y,z,sz=1):
    t=T@transform((x,y,z),(-90 if y>0 else 90,0,0))
    turn('Joint',t,[(.013*sz,0),(.014*sz,.003),(.012*sz,.008),(.008*sz,.010),(.004*sz,.011)],oak,n=12)
    turn('Peg',t,[(.0048*sz,.010),(.0045*sz,.012),(.0038*sz,.013)],gold,n=12)
collection('01 • Steam-bent runners')
for s in [-1,1]:
    y=s*.237
    pts=[]
    for j in range(49):
        x=.516-.928*j/48
        pts.append((x,y,.019+.39*x*x))
    for j in range(1,63):
        a=-pi/2-j/62*9.88
        r=.098-j/62*.084
        pts.append((-.412+r*cos(a),y,.183+r*sin(a)))
    rail('Rocker | scroll',pts,.015,.0185)
    rail('Front leg',follow([(-.332,y,.064),(-.318,y,.149),(-.291,y,.277),(-.28,y,.37)]),.018,.021)
    rail('Back leg',follow([(.301,y,.058),(.239,y,.117),(.185,y,.19),(.151,y,.266),(.145,y,.322)]),.016,.021)
    button(-.332,y+s*.017,.064)
    button(.296,y+s*.017,.057)
    button(.49,y+s*.015,.115)
    rail('Side stay',[(-.287,y,.267),(.16,y,.242)],.008,.009)
for x,z in [(-.307,.207),(.188,.19),(.456,.102)]:
    rail('Stretcher',[(x,-.238,z),(x,.238,z)],.011,.011,12,(0,0,1))
    for s in [-1,1]:button(x,s*.251,z,.74)
collection('02 • Frame')
seat=T@transform((-.066,0,.346),(0,6,0))
for s in [-1,1]:
    y=.237*s
    rail('Arm rest',follow([(-.299,y,.57),(-.31,y,.605),(-.285,y,.631),(-.20,y,.636),(-.043,y,.622),(.097,y,.614),(.188,y,.62),(.276,y,.657)]),.019,.014)
    rail('Arm stay',follow([(-.248,y,.36),(-.222,y,.398),(-.181,y,.455),(-.171,y,.508),(-.179,y,.565),(-.192,y,.622)]),.014,.016)
    button(-.244,y+s*.016,.365)
    button(.258,y+s*.014,.647)
    button(.145,y+s*.017,.33)
    rail('Seat rail',[(-.325,y,.372),(-.275,y,.369),(.122,y,.328),(.184,y,.323)],.019,.024)
    rail('Seat front cap',[(-.330,y,.373),(-.324,y,.372)],.017,.02)
    rail('Side brace',[(-.241,y,.356),(-.241,0,.356),(-.241,-y,.356)],.011,.014,12,(1,0,0)) if s>0 else None
for x,z in [(-.307,.37),(.158,.322)]:
    rail('Seat crossrail',[(x,-.239,z),(x,.239,z)],.016,.022,14,(1,0,0))
def upholster(p,f,n):
    x,y,z=f
    p.z+=.015*(1-x*x)*(1-y*y)*z+.003*sin(y*13+1.6*x)*(x*x)*z
    return p
block('Seat | woven',sage,seat@transform((0,0,.026)),(.47,.441,.047),.021,(18,15,4),upholster,uv_scale=.35)
tube('Seat | braid',R,seat,[(x,y,.032) for x,y in pline(.235,.221,.042)],.003)
collection('03 • Canework')
def back(y,z,d=0):
    return (.146+.393*(z-.33)+.025*sin((z-.33)*3.6)+.02*(1-(y/.235)**2)+d,y,z)
edge=[]
for j in range(17):
    z=.33+j/16*.566
    edge.append(back(-.235,z))
for i in range(1,41):
    a=pi*i/40
    edge.append(back(-.235*cos(a),.896+.153*sin(a)))
for j in range(1,17):
    z=.896-j/16*.566
    edge.append(back(.235,z))
rail('Back | arch',edge,.019,.019,14,(1,0,-.39))
def low(y):return .438+.024*(y/.235)**2
def high(y):return .896+.153*sqrt(max(0,1-(y/.235)**2))
rail('Back | bottom rail',[back(j/20*.235,low(j/20*.235)) for j in range(-20,21)],.018,.016,14,(1,0,-.39))
for s in [-1,1]:
    for z in [.455,.648]:
        px,py,pz=back(s*.235,z)
        button(px,py+s*.016,pz,.9)
def lacing():
    # Interleaved bundles run diagonally across the warp. Each reed is a closed strip.
    for layer in range(4):
        verts=[];faces=[];uv=[]
        for i in range(-65,66):
            a=[0,pi/2,pi/4,-pi/4][layer]
            b=.012*i
            def coords(t,d=0):
                return t*cos(a)-(b+d)*sin(a),.74+t*sin(a)+(b+d)*cos(a)
            def inside(t):
                y,z=coords(t)
                return abs(y)<.228 and low(y)+.002<z<high(y)-.005
            hits=[t/100 for t in range(-55,56) if inside(t/100)]
            if not hits:continue
            u0=hits[0]-.009
            u1=hits[-1]+.009
            n=max(1,int((u1-u0)*19))
            r=.0038 if layer<2 else .0021
            base=len(verts)
            for k in range(n+1):
                t=u0+(u1-u0)*k/n
                for j,(d,e) in enumerate([(-r,-.00072),(r,-.00072),(r,.00072),(-r,.00072)]):
                    y,z=coords(t,d)
                    verts.append(back(y,z,(layer-1.5)*.00145+e))
                    if k:
                        ix=base+(k-1)*4
                        jj=(j+1)%4
                        faces.append((ix+j,ix+jj,ix+jj+4,ix+j+4))
                        uv.extend((0,0,1,0,1,1,0,1))
        ob=add('Reed',verts,faces,R if layer in [0,2] else Q,T,False,uv)
        bm=bmesh.new();bm.from_mesh(ob.data)
        if layer==0 or True:
            # right handed basis t,d,x
            pass
        bm.free()
lacing()
for ob in sc.objects:ob.select_set(False)
for m in list(bpy.data.materials):
    if not m.users:bpy.data.materials.remove(m)
bpy.context.view_layer.update()
print('mesh count',len(sc.objects),'triangles',sum(sum(len(f.vertices)-2 for f in ob.data.polygons) for ob in sc.objects))
bpy.ops.wm.save_as_mainfile(filepath=str(dst),compress=True)
if '--preview' in sys.argv:
    preview=common[common.index("    collection('Preview')"):common.index("    expose('front'")]
    exec("if True:\n"+preview)
    sc.render.resolution_x=832
    sc.render.resolution_y=832
    sc.cycles.samples=6
    expose('rocker',(-1.85,.21,1.08),(-1.6,-1.85,.512),53)

