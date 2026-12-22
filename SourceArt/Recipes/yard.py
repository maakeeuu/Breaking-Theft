"""Rear courtyard in metres. The pool is a cutout in the deck, not a decal."""
def yard():
    global zone
    rng=random.Random(275)
    rand=rng.uniform
    mat('YPatio','c6bdb0',.81,0,'Plaster',1.44)
    mat('YPour','b9b7b2',.80,0,'Plaster',1.39)
    mat('YPlaster','d8ba91',.84,0,'Plaster',1.60)
    mat('YQuartz','f0ede2',.52,0,'Plaster',.68)
    mat('YSeam','71675e',.87)
    mat('YWater','096574',.13,.14)
    mat('YBasin','84c2c3',.44,0,'Plaster',1.19)
    mat('YEnamel','e8e7d8',.36,.15)
    mat('YSteel','c3cdd1',.21,.66)
    mat('YMesh','423930',.51,.18,'Cane',.21)
    mat('YCanvas','f3dcad',.76,0,'Linen',.43)
    mat('YGreen','799553',.93,0,'Canopy.png',1.46,flat=True)
    mat('YBrush','727d43',.92,0,'Carpet',.37,flat=True)
    mat('YLime','879146',.86,flat=True)
    mat('YOlive','70824a',.91,0,'Canopy.png',1.55,flat=True)
    mat('YSand','cdbb9e',.87,0,'Stone',.53)
    mat('YLog','987857',.87,0,'Pecan',.63)
    mat('YVine','668555',.71,flat=True)
    mat('YPipe','276348',.35)
    mat('YMetal','40372f',.41,.4)
    mat('YRose','b46369',.55,.14)
    mat('YTile','814837',.68,0,'Stone',.70)

    def collision(name,x,y,w,d,h,base=0):
        block(name,x,y,w,d,h,base)
    def path(k,points,r,n=7):
        # Shared rings keep the bent steel tubes continuous through the curves.
        pts=list(map(Vector,points))
        v=[]; f=[]
        for i,p in enumerate(pts):
            direction=(pts[min(i+1,len(pts)-1)]-pts[max(i-1,0)]).normalized()
            if i==0: u=direction.orthogonal().normalized()
            else: u=(u-direction*direction.dot(u)).normalized()
            w=direction.cross(u)
            for j in range(n):
                t=2*pi*j/n
                v.append(tuple(p+r*(u*cos(t)+w*sin(t))))
                if i:
                    a=(i-1)*n+j; b=(i-1)*n+(j+1)%n
                    f.append((a,b,b+n,a+n))
        f.extend([tuple(reversed(range(n))),tuple(range(len(v)-n,len(v)))])
        geo(k,v,f,smooth=True)
    def loop(k,x,y,z,rx,ry,r,segments=32,height=0):
        path(k,[(x+rx*cos(t*2*pi/segments),y+ry*sin(t*2*pi/segments),z+height*sin(t*2*pi/segments)) for t in range(segments+1)],r)
    def prism(k,x0,x1,y0,y1,z0,z1):
        box(k,(x0+x1)/2,(y0+y1)/2,(z0+z1)/2,x1-x0,y1-y0,z1-z0)
    group('Pool deck')
    # Smooth shoulders at the Roman steps and diving end, joined by two straight runs.
    control=[(3.65,11.86,13.09),(3.75,11.42,13.53),(4.06,10.96,13.99),
             (4.39,10.77,14.18),(4.65,10.63,14.32),(4.94,10.13,14.82),
             (5.36,9.98,14.97),(12.48,9.98,14.97),(12.85,10.07,14.88),
             (13.05,10.36,14.59),(13.17,10.70,14.25),(13.59,10.90,14.05),
             (13.92,11.27,13.68),(14.04,11.83,13.12)]
    def interpolation(x):
        for (a,l,h),(b,ll,hh) in zip(control,control[1:]):
            if x<=b:
                t=(x-a)/(b-a)
                return l+(ll-l)*t,h+(hh-h)*t
        return control[-1][1:]
    def strip(k,inner,outer,smooth=False):
        verts=inner+outer; n=len(inner)
        geo(k,verts,[(i,i+n,i+n+1,i+1) for i in range(n-1)],smooth=smooth)
    def belt(k,inside,outside,smooth=False):
        strip(k,inside+inside[:1],outside+outside[:1],smooth)
    x0=control[0][0]; x1=control[-1][0]
    course=[]
    for a,b in zip(control,control[1:]):
        n=max(1,math.ceil((b[0]-a[0])/.245))
        for i in range(n):
            t=i/n
            course.append(tuple(a[j]+(b[j]-a[j])*t for j in range(3)))
    course.append(control[-1])
    edge=[(x,l) for x,l,h in course]+[(x,h) for x,l,h in reversed(course)]
    def ring(z,shrink=0):
        return [(x+shrink*(8.845-x)*.18,y+shrink*(12.475-y)*.4,z(x) if callable(z) else z) for x,y in edge]
    # Walkable slab and panel joints on all sides. Mesh and physics share the outline.
    prism('YPatio',-3.13,2.95,6.26,7.12,-.11,0)
    collision('Floor Terrace',-.09,6.69,6.08,.86,.12,-.12)
    for a,b in [(-5.85,x0),(x1,21.40)]:
        prism('YPatio',a,b,7.12,20.50,-.11,0)
        collision('Floor Pool apron',(a+b)/2,13.81,b-a,13.38,.12,-.12)
    line=lambda y:[(x,y,0) for x,l,h in course]
    strip('YPour',[(x,l,0) for x,l,h in course],line(7.12))
    strip('YPour',line(20.5),[(x,h,0) for x,l,h in course])
    for (a,l,h),(b,ll,hh) in zip(course,course[1:]):
        mid=(a+b)/2
        low=(l+ll)*.5; high=(h+hh)*.5
        collision('Floor Pool edge',mid,(low+7.12)/2,b-a,low-7.12,.12,-.12)
        collision('Floor Pool edge',mid,(high+20.5)/2,b-a,20.5-high,.12,-.12)
        collision('Pool rim',mid,(low+high)*.5,b-a,high-low-.03,1.92,-2.059)
    belt('YQuartz',ring(.012),ring(.001,-.105))
    belt('YQuartz',ring(.018,.034),ring(.012),True)
    belt('YQuartz',ring(.002,.047),ring(.018,.034),True)
    belt('YQuartz',ring(-.14,.047),ring(.002,.047))
    def depth(x):
        t=max(0,min(1,(x-6.12)/5.67))
        return -.95-1.10*t*t*(3-2*t)
    belt('YBasin',ring(depth,.18),ring(-.14,.047))
    geo('YBasin',ring(depth,.18),[tuple(range(len(edge)))])
    # Surface has real XY UVs for the animated normal and reflection shader.
    water=geo('YWater',ring(-.139,.04),[(i,i+1,len(edge)-2-i,len(edge)-1-i) for i in range(len(course)-1)])
    uv=water.data.uv_layers.new()
    for loop_item in water.data.loops:
        uv.data[loop_item.index].uv=edge[loop_item.vertex_index]
    # Saw cuts in the concrete end at the waterline.
    for x in (-3.81,-.19,3.54,6.59,10.86,14.15,17.41,20.53):
        spans=[(7.13,20.38)] if x<x0 or x>x1 else [(7.13,9.86),(15.09,20.38)]
        for a,b in spans:box('YSeam',x,(a+b)/2,.0007,.009,b-a,.0012)
    for a,b in [(-5.85,3.53),(14.155,21.40)]:
        for y in (10.02,14.93,18.55):box('YSeam',(a+b)/2,y,.001,b-a,.009,.001)
    for i in range(3):
        x=4.10+i*.354
        box('YQuartz',x,12.475,-.645-.113*i,.82,1.91+.51*i,.81-.235*i,.035)
    for x in (6.28,12.05):
        box('YSeam',x,10.035,-.106,.226,.025,.089)
        box('YQuartz',x,10.04,-.141,.249,.032,.018)
    # Single sloping rail at the shallow steps; two arched rails and rungs opposite.
    path('YSteel',[(3.76,13.84,.008),(3.76,13.84,.715),(3.778,13.82,.776),
                  (3.85,13.75,.826),(3.94,13.66,.814),(4.61,12.99,.393),
                  (4.68,12.92,.291),(4.69,12.91,-.782)],.032,12)
    lathe('YSteel',3.76,13.84,0,[(0,.076),(.017,.077),(.044,.045)],16)
    collision('Step handrail',3.82,13.81,.16,.18,.79)
    for x in (10.59,11.16):
        path('YSteel',[(x,15.23,0),(x,15.23,.371)]+[(x,14.98+.25*cos(i*pi/12),.371+.257*sin(i*pi/12)) for i in range(1,13)]+[(x,14.73,-1.34)],.032,12)
        lathe('YSteel',x,15.23,0,[(0,.077),(.022,.073),(.041,.042)],16)
    for z in (-.208,-.489,-.77,-1.051,-1.331):box('YEnamel',10.875,14.73,z,.575,.102,.049,.008)
    collision('Pool ladder',10.875,15.105,.65,.34,.649)
    box('YEnamel',14.64,12.475,.134,.496,.42,.268,.023)
    zone='Springboard'
    box('YEnamel',14.209,12.475,.291,1.72,.526,.086,.016)
    for y in (12.36,12.59):rod('YSteel',(14.73,y,.328),(14.73,y,.34),.025,N=10)
    zone='Backyard'
    # Covered seating by the sliding doors and stucco chimney.
    group('Terrace')
    prism('YPlaster',2.11,3.126,6.26,7.645,0,1.37)
    v=[(2.62+u*w,6.96+t*d,z) for z,w,d in [(1.37,.514,.685),(1.942,.327,.452)] for t in [-1,1] for u in [-1,1]]
    geo('YPlaster',v,[(0,1,5,4),(1,3,7,5),(2,6,7,3),(0,4,6,2)])
    prism('YPlaster',2.293,2.947,6.508,7.412,1.94,4.78)
    box('YSeam',2.62,6.96,4.788,.716,.938,.075,.011)
    lathe('YMetal',2.62,6.96,4.812,[(0,.192),(.11,.202),(.235,.191),(.236,.232),(.346,.074)],16)
    collision('Patio stack',2.618,6.95,1.014,1.37,4.77)
    box('YMetal',-.673,7.785,2.696,5.984,3.092,.109)
    for i in range(24):
        x=-3.518+i*.248
        box('YEnamel',x,7.787,2.631,.235,3.073,.052,.006)
    for y in (6.34,9.127):box('YMetal',-.67,y,2.547,6.019,.089,.129,.006)
    box('YEnamel',-.673,9.298,2.675,6.062,.104,.148,.005)
    for x in (-3.453,2.008):
        box('YMetal',x,9.128,1.274,.099,.098,2.548,.008)
        box('YMetal',x,7.8,2.554,.107,2.83,.112)
        collision('Patio upright',x,9.128,.128,.129,2.66)
    collision('Overhead terrace',-.671,7.785,6.023,3.105,.241,2.49)
    for i in range(4):
        path('YPipe',[(11.22+.147*cos(a*pi/12)+.016*sin(i*2),7.235+.028*i,.554+.347*sin(a*pi/12)) for a in range(25)],.016,6)
    path('YPipe',[(11.11,7.294,.734),(11.125,7.303,.128),(11.178,7.337,.028),(11.522,7.306,.024),(11.58,7.228,.092)],.016)
    box('YMetal',11.22,7.185,.938,.35,.152,.073,.009)
    rod('Brass',(11.03,7.10,.62),(11.03,7.28,.62),.017,N=8)
    rod('Brass',(10.98,7.212,.677),(11.08,7.212,.677),.013,N=7)
    box('YMetal',11.22,7.149,1.933,.123,.065,.201,.011)
    rod('YMetal',(11.22,7.15,1.94),(11.22,7.36,1.94),.02,N=7)
    lathe('YMetal',11.22,7.356,1.92,[(0,.077),(.035,.095),(.064,.071)],8)
    lathe('Milk',11.22,7.356,1.973,[(0,.073),(.175,.096)],8)
    lathe('YMetal',11.22,7.356,2.144,[(0,.124),(.036,.122),(.099,.032),(.152,.019)],8)
    for i in range(6):
        x,y=cos(i*pi/3),sin(i*pi/3)
        rod('YMetal',(11.22+.072*x,7.356+.072*y,1.97),(11.22+.096*x,7.356+.096*y,2.15),.009,N=5)
    # Dark outdoor mesh table and sling chairs; lighter garden set near the timber bed.
    def seat(x,y,a,bright=False):
        group('Garden chair',(x,y,0),a)
        k='YEnamel' if bright else 'YMetal'
        for s in (-1,1):
            u=.264*s
            path(k,[(u,-.262,.017),(u,-.217,.51),(u,-.158,.623),(u,-.097,.639),(u,.239,.637),(u,.287,.66),(u,.364,.984)],.016)
            path(k,[(u,.304,.017),(u,.218,.44),(u,.246,.634)],.014)
            rod(k,(u,-.223,.43),(u,.234,.43),.014,N=7)
            rod(k,(u,.195,.417),(u,.357,.993),.016,N=7)
        rod(k,(-.266,.36,.991),(.266,.36,.991),.018,N=7)
        rod(k,(-.266,-.194,.437),(.266,-.194,.437),.016,N=7)
        fabric='YCanvas' if bright else 'YMesh'
        box(fabric,0,-.013,.443,.512,.498,.079 if bright else .021,.013)
        box(fabric,0,.285,.709,.501,.065 if bright else .019,.475,.009,rx=-.263)
        if bright:
            for a,b in [(-.137,.805),(.087,.656),(.154,.879),(-.082,.555)]:
                v=.243+(b-.704)*.275
                for l in range(4):
                    c,d=cos(l*P),sin(l*P)
                    box('YRose',a+.019*c,v+.004*d,b+.019*d,.025,.009,.025,rx=-.263)
                box('YGreen',a+.029,v+.009,b+.048,.023,.012,.048,a=.41,rx=-.263)
        collision('Garden chair',x,y,.554,.611,.992)
    def table_set(x,y,r,light,count):
        group('Patio table',(x,y,0))
        k='YEnamel' if light else 'YMetal'
        lathe('YMesh' if not light else 'YEnamel',0,0,.736,[(0,r),(.028,r)],40)
        loop(k,0,0,.754,r,r,.021)
        loop(k,0,0,.255,r*.353,r*.353,.012)
        for j in range(4):
            t=j*P
            path(k,[(cos(t)*u,sin(t)*u,h) for h,u in [(.012,.8*r),(.039,.748*r),(.116,.51*r),(.285,.322*r),(.47,.246*r),(.628,.405*r),(.736,.723*r)]],.016)
        if light:
            for j in range(18):
                t=j*pi/9
                path(k,[(r*.93*cos(t+.147*cos(u*pi/6)),r*.93*sin(t+.147*cos(u*pi/6)),.689+.048*sin(u*pi/6)) for u in range(13)],.007,5)
        collision('Patio table',x,y,1.8*r,1.8*r,.775)
        for j in range(count):
            a=2*pi*j/count+.06*(j-1)
            seat(x-(r+.278)*sin(a),y+(r+.278)*cos(a),a,light)
    table_set(-1.782,8.182,.677,False,4)
    table_set(1.47,15.28,.466,True,3)
    group('Kettle grill',(17.342,14.296,0))
    lathe('YMetal',0,0,.727,[(-.255,.084),(-.203,.163),(-.15,.22),(-.08,.258),(-.013,.276),(.015,.276),(.17,.192),(.204,.135),(.212,.04)],24)
    loop('YSteel',0,0,.739,.276,.276,.009)
    path('YMetal',[(-.076,0,.919),(-.079,0,1.002),(.079,0,1.002),(.076,0,.919)],.017)
    for j in range(3):
        a=j*2*pi/3
        rod('YSteel',(.296*cos(a),.296*sin(a),.018),(.141*cos(a),.141*sin(a),.541),.014,N=8)
    collision('Grill',17.342,14.296,.618,.618,.99)
    group('Boundary')
    for s,x in [(-1,-5.77),(1,21.32)]:
        collision('Wall Garden',x,13.805,.16,13.7,2.85)
        for i in range(5):
            height=1.928+max(0,i-1)*.243
            y=8.40+i*2.7
            box('YPlaster',x,y,height/2,.165,2.72,height)
            box('YPlaster',x,y+1.328,height/2,.245,.313,height+.08,.009)
        for y in (10.91,15.987):
            # Curved metal lizards mounted to the garden walls.
            k='YRose' if y>13 else 'YVine'
            t=x-s*.125
            path(k,[(t,y+.087*sin(a*.6),1.031+a*.041) for a in range(11)],.024)
            for a in range(4):
                z=1.176+.129*(a//2); b=(a%2)*2-1
                path(k,[(t,y,z),(t,y+.145*b,z+.052),(t,y+.154*b,z+.118)],.016)
            rod(k,(t,y-.043,1.454),(t,y+.008,1.47),.043,.021,8)
        for i in range(14):
            a=i*pi/7
            path('YMetal',[(x-s*.141,13.059+(1+.92*cos(u*pi/6))*.219*cos(a)+.082*sin(u*pi/6)*sin(a),1.213+(1+.92*cos(u*pi/6))*.219*sin(a)-.082*sin(u*pi/6)*cos(a)) for u in range(13)],.009,5)
    prism('YPlaster',-5.85,21.4,20.33,20.50,0,2.75)
    collision('Wall Rear',7.775,20.411,27.25,.182,2.82)
    # Retaining timbers and inset gravel border.
    prism('YSand',-5.59,21.14,17.196,20.33,.012,.544)
    collision('Timber retaining bed',7.775,18.729,26.788,3.349,.571)
    for j in range(11):
        x=-4.411+j*2.437
        for i in range(3):
            box('YLog',x,17.164,.092+.182*i,2.428,.173,.181,.009)
        rod('YLog',(x-1.144,17.037,0),(x-1.144,17.037,.617),.11,.105,10)
    for s,x in [(-1,-5.459),(1,20.983)]:
        box('YSand',x,12.18,.032,.58,9.82,.065)
    # Lattice between the vine-covered patio and the garden wall.
    for i in range(-4,20):
        for side in (-1,1):
            a=max(0,-i*.18); b=min(.507,3.302-i*.18)
            if a>=b:continue
            base=2.375 if side==1 else 2.882
            rod('YEnamel',(-5.673,9.5+i*.18+a,base+a*side),(-5.673,9.5+i*.18+b,base+b*side),.019,N=5)
    # Retain irregular leaf silhouettes at the fence without scattering separate renderers.
    group('Foliage')
    batches={k:([],[]) for k in ('YOlive','YGreen','YBrush','YLime','YVine','YSand','YSeam','YPatio')}
    def tuft(k,c,r,facets=7,rings=4):
        v,f=batches[k]
        phase=rand(0,pi)
        start=len(v)
        for j in range(rings+1):
            t=pi*(j/rings-.5)
            for i in range(facets):
                a=phase+2*pi*i/facets+.28*(j%2)
                n=rand(.84,1.14)
                v.append((c[0]+r[0]*max(.01,cos(t))*cos(a)*n,c[1]+r[1]*max(.01,cos(t))*sin(a)*n,c[2]+r[2]*sin(t)*n))
                if j:
                    p=start+(j-1)*facets+i; q=start+(j-1)*facets+(i+1)%facets
                    f.append((p,q,q+facets,p+facets))
    def crown(x,y,z,w,d,h,n,detail=1):
        for i in range(n):
            a=rand(0,2*pi); u=rand(-1,1)
            t=math.sqrt(max(0,1-u*u))
            offset=[cos(a)*t*w,sin(a)*t*d,u*h]
            center=(x+.68*offset[0],y+.68*offset[1],z+.74*offset[2])
            k=rng.choice(['YOlive','YGreen','YGreen','YBrush'] if u<.56 else ['YBrush','YGreen','YLime'])
            radii=(.41*w,.41*d,.403*h)
            tuft('YOlive' if u<.5 else 'YGreen',center,radii,6,3)
            shoots(center,radii,max(3,int(18*detail*min(1.34,w))),
                   [batches[m] for m in ['YGreen','YBrush','YLime']],int(x*113+y*827+73*i))
        for i in range(int(105*detail)):
            a=rand(0,2*pi); u=rand(-1,.98); t=math.sqrt(max(0,1-u*u))
            base=Vector((x+.984*w*t*cos(a),y+.982*d*t*sin(a),z+h*u))
            leaf=Vector((cos(a),sin(a),rand(-.48,1.16)))*rand(.066,.196)
            tangent=Vector((-sin(a),cos(a),.33))*rand(.016,.047)
            v,f=batches[rng.choice(['YBrush','YGreen','YVine','YLime','YOlive'])]
            p=len(v)
            v.extend([tuple(base),tuple(base+leaf*.47+tangent),tuple(base+leaf),tuple(base+leaf*.37-tangent)])
            f.extend([(p,p+1,p+2),(p,p+2,p+3)])
    for i in range(8):
        x=-4.06+i*3.395; y=rand(18.87,19.65)
        h=rand(2.94,4.71)
        rod('YLog',(x,y,.54),(x+.114,y,h-.274),.14,.074,8)
        for j in range(4):
            q=rand(0,pi*2); r=rand(.51,1.127)
            b=(x+r*cos(q),y+r*sin(q),h+rand(-.47,.65))
            rod('YLog',(x,y,1.46),b,.077,.034,7)
            crown(*b,1.44,1.16,1.21,17,1.31)
    for i in range(10):
        x=-4.31+2.63*i
        crown(x,17.872,1.034,rand(.43,1.07),.522,rand(.462,.848),10,.87)
    for i in range(7):
        x=4.046+i*.955
        for j in range(3):
            rod('YLog',(x,7.44,.012),(x+rand(-.213,.213),7.44+rand(-.165,.212),1.088),.037,.018,6)
        crown(x,7.563,.958,.535,.401,.413,11,1.02)
    collision('Window shrubs',6.855,7.482,6.648,.737,1.349)
    for x in (13.103,14.265,16.91,17.935):
        crown(x,7.582,.727,.689,.456,.804,12,.82)
    collision('Bedroom shrubs',13.678,7.518,2.437,.828,1.44)
    collision('Bath shrubs',17.42,7.518,2.084,.824,1.48)
    for x in (-5.53,21.04):
        for j in range(3):
            y=9.37+j*3.51
            crown(x,y,.668,.433,.818,.699,10,.63)
            collision('Border shrub',x,y,.777,1.35,1.191)
        for y in (10.12,16.76):
            rod('YLog',(x,y,.06),(x,y,3.8),.091,.028,8)
            crown(x,y,3.985,1.477,1.88,1.386,22,1.24)
    for i in range(9):crown(-5.41,12.76+.656*i,2.29,.237,.536,.332,6,.35)
    for i in range(305):
        x=rand(-5.38,20.949); y=rand(17.33,19.07)
        tuft(rng.choice(['YSand','YPatio','YSeam']),(x,y,.554),(rand(.038,.125),rand(.028,.073),rand(.017,.061)),4,2)
    for k,(v,f) in batches.items():
        if f:geo(k,v,f,smooth=k not in ['YSand','YSeam','YPatio'])
    group('Envelope')
