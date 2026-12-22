"""Front walk, xeriscaped yard and street. Distances are local to the exterior."""
def front():
    rng=random.Random(3108)
    r=rng.uniform
    pick=rng.choice
    mat('FtGravel','e2e8de',.94,0,'Carpet',.47)
    mat('FtCement','dce5f4',.89,0,'Plaster',1.8)
    mat('FtPave','c6d0dc',.88,0,'Plaster',1.52)
    mat('FtTar','696b72',.94,0,'Carpet',.89)
    mat('FtBark','82766a',.91,0,'Stone',.38)
    mat('FtTwig','655648',.88)
    mat('FtNeedle','788656',.88,0,'Canopy.png',1.64,flat=True)
    mat('FtShade','849557',.88,0,'Canopy.png',1.65,flat=True)
    mat('FtSun','abb975',.86,0,'Canopy.png',1.58,flat=True)
    mat('FtRoof','715e52',.91,0,'Stone',1.25)
    mat('FtTrim','874536',.78)
    for k,c in enumerate(('354126','4c5c30','717e42','87934c','5a6d38')):
        mat('FtLeaf'+str(k),c,.86,flat=True)
    for k,c in enumerate(('7a6757','b6a48c','ab9581','c4b598','665b50')):
        mat('FtRock'+str(k),c,.94)

    def rect(k,x0,x1,y0,y1,z=0,b=.005):
        box(k,(x0+x1)/2,(y0+y1)/2,z-.08,x1-x0,y1-y0,.16,b)

    group('Front drive')
    for label,x0,x1,y0,y1 in [('front',-5.85,4.66,-17.5,-5.08),
                              ('drive',4.66,10,-17.5,-7.5),
                              ('east',10,21.4,-17.5,-3.24)]:
        block('Floor '+label,(x0+x1)/2,(y0+y1)/2,x1-x0,y1-y0,.2,-.2)
    rect('FtGravel',-5.85,2.95,-15.65,-5.08,-.013,0)
    rect('FtGravel',2.95,4.66,-15.65,-9.22,-.013,0)
    rect('FtGravel',10,21.4,-15.65,-3.24,-.013,0)
    # Poured driveway split down the centre, two pours on each side.
    rect('Grout',4.66,10,-15.65,-7.5,-.025,0)
    rect('Grout',2.95,4.66,-9.22,-5.08,-.025,0)
    for a,b in [(4.66,7.33),(7.33,10)]:
        for c,d in [(-15.65,-11.57),(-11.57,-7.5)]:
            rect('FtCement',a+.006,b-.006,c+.006,d-.006)
    for c,d in [(-9.22,-7.5),(-7.5,-5.08)]:
        rect('FtPave',2.95,4.655,c+.005,d-.005)

    # Saw cuts in the public walk and lowered driveway apron.
    rect('Grout',-55,60,-17.5,-15.65,-.04,0)
    for i in range(-39,38):
        x=4.66+i*1.335
        rect('FtCement' if 0<=i<4 else 'FtPave',x+.005,x+1.33,-17.28,-15.65)
    for a,b in [(-55,4.09),(10.57,60)]:
        rect('FtCement',a,b,-17.5,-17.285,0,.018)
    geo('FtCement',[(4.09,-17.5,-.08),(10.57,-17.5,-.08),(10,-17.28,0),(4.66,-17.28,0),
                     (4.09,-17.28,0),(10.57,-17.28,0)],
                    [(0,1,2,3),(0,3,4),(1,5,2)])
    rect('FtPave',-55,60,-17.92,-17.5,-.085)
    rect('FtTar',-55,60,-28,-17.92,-.095,0)
    rect('FtPave',-55,60,-29.65,-28,-.022,0)
    rect('FtGravel',-65,65,-80,-29.65,-.05,0)
    for i in range(22):
        x,y=r(-18,34),r(-27,-18.95)
        v=[]; f=[]
        for j in range(9):
            x+=r(.13,.5); y+=r(-.095,.095); w=r(.007,.03)
            v.extend([(x,y-w,-.091),(x,y+w,-.091)])
            if j:f.append((j*2-2,j*2,j*2+1,j*2-1))
        geo('Charcoal',v,f)
    box('Cast',3.31,-16.3,.001,.49,.33,.007)
    for i in range(14):box('FtTrim',3.09+i*.034,-16.3,.007,.023,.31,.009)
    for y in (-10.02,-11.57,-13.12,-14.67):
        lathe('Charcoal',4.41,y,-.02,[(0,.023),(.25,.023),(.27,.066),(.29,.067)],12)
        lathe('Milk',4.41,y,.27,[(0,.046),(.078,.062)],12)
        lathe('Cast',4.41,y,.345,[(0,.105),(.012,.105),(.048,.035),(.059,.026)],16)

    # Stones, crown lobes and leaves are batched per surface.
    batches={}
    def append(k,v,f,smooth=False):
        verts,faces=batches.setdefault((k,smooth),([],[]))
        start=len(verts)
        verts.extend(v)
        faces.extend(tuple(start+i for i in face) for face in f)
    def flush():
        for (k,smooth),(v,f) in batches.items():geo(k,v,f,smooth=smooth)
        batches.clear()
    def pebble(x,y,size):
        a=r(0,2*pi); w=r(.55,1.08)*size
        v=[(x+r(-.3,.3)*size,y+r(-.3,.3)*size,size*r(.37,.73)-.013)]
        for i in range(5):
            t=a+2*pi*i/5
            v.append((x+cos(t)*size,y+sin(t)*w,-.018))
        append('FtRock'+str(rng.randrange(5)),v,[(0,i+1,(i+1)%5+1) for i in range(5)])
    group('Front gravel')
    for x0,x1,y0,y1,n in [(-5.85,2.95,-15.65,-5.08,1550),(2.95,4.66,-15.65,-9.22,255),
                            (10,21.4,-15.65,-3.24,1730)]:
        for i in range(n):
            size=r(.018,.064)
            pebble(r(x0+size,x1-size),r(y0+size,y1-size),size)
    tx,ty=-.76,-10.56
    for i in range(29):
        a=i*2*pi/29
        pebble(tx+.88*cos(a),ty+.88*sin(a),r(.114,.162))
    flush()

    def axis(t):return Vector((cos(t),sin(t),0))
    up=Vector((0,0,1))
    def limb(points,radii,n=9):
        # A continuous bent trunk with shallow vertical furrows and a flared foot.
        pts=list(map(Vector,points))
        v=[]; f=[]
        furrows=[r(.86,1.13) for i in range(n)]
        for i,p in enumerate(pts):
            d=(pts[min(i+1,len(pts)-1)]-pts[max(i-1,0)]).normalized()
            u=(u-d*u.dot(d)).normalized() if i else d.orthogonal().normalized()
            w=d.cross(u)
            for j in range(n):
                t=2*pi*j/n
                v.append(p+(u*cos(t)+w*sin(t))*radii[i]*furrows[j])
                if i:
                    a=(i-1)*n+j; b=(i-1)*n+(j+1)%n
                    f.append((a,b,b+n,a+n))
        f.append(tuple(range(len(v)-n,len(v))))
        append('FtBark' if radii[0]>.065 else 'FtTwig',v,f,True)
    def spray(p,w,d,h,shade=1,leaves=46):
        # Irregular inner leaf mass and individual sprays along its contour.
        p=Vector(p)
        n=7
        v=[p-up*h]; f=[]
        def hull(t,s):
            return Vector((w*cos(t)*cos(s),d*sin(t)*cos(s),h*sin(s)))
        for j in range(3):
            for i in range(n):
                v.append(p+hull(i*2*pi/n+j*.33,(j-1)*.71)*r(.78,1.18))
                a=1+j*n+i; b=1+j*n+(i+1)%n
                if not j:f.append((0,b,a))
                if j<2:f.append((a,b,b+n,a+n))
                else:f.append((a,b,n*3+1))
        v.append(p+up*h)
        append(('FtNeedle','FtShade','FtShade')[shade],[p+.78*(q-p) for q in v],f,True)
        pigments=(1,2,3) if shade else (0,1,2)
        palette=[batches.setdefault(('FtLeaf'+str(idx),False),([],[])) for idx in pigments]
        shoots(p,(w*.81,d*.81,h*.81),max(3,min(84,int(leaves*w*1.1))),palette,int(p.x*9171+p.y*738+p.z*1705))
        for i in range(leaves):
            t=r(0,2*pi); s=r(-1.16,1.35)
            c=p+hull(t,s)*r(.72,.97)
            size=r(.08,.2)*min(w+.22,1.12)
            tip=axis(t+r(-1.2,1.2))*size+up*size*r(-.86,.92)
            across=tip.cross(up)*r(.22,.57)+up*r(-.42,.42)*size
            mid=c+tip*.39
            color=pick((0,1,4)) if not shade else pick((1,2,2,3,4) if s>.12 else (0,1,2,4))
            append('FtLeaf'+str(color),[c,mid+across,c+tip,mid-across],[(0,1,2,3)])

    def shrub(x,y,w,d,h,shade=1):
        block('Overhead front shrubs',x,y,w*1.46,d*1.48,h*.91,0)
        spray((x,y,h*.44),w,d,h*.54,shade,94)
        for i in range(8):
            a=i*pi/4
            spray((x+w*cos(a)*.58,y+d*sin(a)*.6,h*r(.34,.62)),
                  w*r(.4,.6),d*.48,h*r(.3,.47),shade if i%4 else min(2,shade+1),31)
    group('Front trees')
    foot=Vector((tx,ty,0))
    fork=foot+Vector((.12,.03,1.88))
    limb([foot-.06*up,foot+.18*up,foot+Vector((-.058,.04,.97)),fork,fork+up*.4],
         [.378,.27,.189,.205,.135],17)
    for i in range(9):
        a=i*2.39
        limb([foot+up*.33,foot+axis(a)*.29+up*.042,foot+axis(a)*r(.53,.82)-up*.039],
             [.099,.078,.016],7)
        elbow=fork+axis(a)*r(.44,1.07)+up*r(.72,1.47)
        crown=elbow+axis(a+.23)*r(.42,1.28)+up*r(.82,1.72)
        limb([fork-up*.13,elbow,crown,crown+up*.83],[.131,.093,.052,.018])
        for j in range(4):
            t=a+(j-1.6)*1.12
            stem=elbow if not j else crown
            bend=stem+axis(t)*r(.47,.98)+up*r(.16,.68)
            end=bend+axis(t+.27)*r(.33,.86)+up*r(.26,.64)
            limb([stem,bend,end],[.048,.033,.011],6)
            for s in (-1,1):
                bud=end+axis(t+s)*.46+up*r(-.12,.45)
                limb([bend,bud],[.022,.008],5)
                spray(bud,r(.65,1.23),r(.65,1.08),r(.59,1.04),2 if bud.z>5.3 else 1,84)
    block('Overhead yard tree',tx,ty,.57,.53,2.78,0)
    flush()

    group('Front planting')
    for params in [(-4.93,-10.08,.93,.87,1.64,0),(-2.48,-5.9,.68,.59,1.38),
                   (1.97,-5.73,.69,.49,.86),(10.79,-7.47,.72,.74,1.54),
                   (11.57,-5.65,1.12,.99,2.61,0),(13.25,-4.58,1.16,.93,2.42),
                   (15.02,-5.27,1.39,1.18,2.78,0),(17.16,-5.32,1.03,1.09,2.35),
                   (18.71,-4.76,.94,.92,1.65),(15.58,-7.37,1.23,.86,1.49)]:
        shrub(*params)
    for i in range(18):
        spray((10.18+r(-.08,.13),-7.5+r(-.12,.18),1.25+.089*i),
              r(.17,.34),r(.17,.28),.29,1,24)
    flush()

    group('Street backdrop')
    rect('FtGravel',-55,-5.85,-15.65,27,-.036,0)
    rect('FtGravel',21.4,60,-15.65,27,-.036,0)
    def neighbour(x,y):
        # Only the visible front elevation extends beyond the property.
        box('Eggshell',x,y+4,1.36,14.4,8,2.77)
        for side in (-1,1):
            box('FtRoof',x,y+4+side*2.15,3.257,15,4.43,.17,rx=-side*.238)
            box('FtTrim',x,y+4+side*4.29,2.71,14.97,.13,.21)
        rect('FtPave',x-6.64,x-1.42,-15.65,y)
        box('FtPave',x-4,y-.06,1.13,4.78,.13,2.26)
        for j in range(1,5):box('Grout',x-4,y-.128,.45*j,4.78,.012,.019)
        box('FtTrim',x+.31,y-.08,1.06,1.09,.18,2.14)
        box('FtCement',x+.31,y-.54,.06,1.94,1.1,.12)
        box('Edging',x+3.83,y-.08,1.53,3.67,.17,1.36)
        for dx in (-.86,.86):
            box('Grout',x+3.83+dx,y-.18,1.53,1.62,.06,1.16)
        box('FtTrim',x+3.83,y-.54,.24,4.18,1.14,.49)
        box('Edging',x+3.83,y-.54,.49,4.26,1.22,.09)
        for i in range(6):spray((x+2.21+i*.64,y-.54,.61),.57,.5,.46,1,14)
    neighbour(-15.27,-5.83)
    neighbour(30.58,-5.17)

    # Uneven boughs of the tall conifer at the west boundary.
    p=Vector((-6.18,-8.44,0))
    limb([p,p+up*.48,p+up*4.2,p+up*8.46],[.34,.24,.14,.037],11)
    for i in range(37):
        a=i*2.4; z=1.98+i*.176
        length=r(.68,1.16)*(8.95-z)*.42
        base=p+up*z
        tip=base+axis(a)*length+up*r(-.34,.39)
        limb([base,tip],[.08,.019],6)
        for t in (.53,.94):
            span=.28+length*.26
            spray(base.lerp(tip,t),span,span,.54+length*.117,0,45)
    for x,y,z in [(-27,-3,6),(-20,6,8),(-12,7,6),(-8,8,7),
                  (24,6,7),(30,9,7),(38,4,8),(45,5,7)]:
        limb([(x,y,0),(x,y,z)],[.31,.11])
        for i in range(11):
            a=i*2.4
            spray((x+cos(a)*2.12,y+sin(a)*2.12,z+r(-1.22,1.48)),1.94,1.81,1.95,pick((0,1,1)),23)
    flush()
    group('Front drive')
    # Sheared hedge with the clipped face parallel to the entrance walk.
    group('Porch hedge')
    box('FtShade',3.311,-4.578,.696,.396,.927,1.094,.027)
    box('FtTrim',3.507,-4.578,.042,.062,.987,.084,.005)
    block('Overhead porch hedge',3.311,-4.578,.402,.927,1.24,0)
    for i in range(13):
        for j in range(6):
            spray((3.49,-4.982+i*.068,.249+j*.182),.076,.105,.122,1,7)
        for j in range(4):
            spray((3.156+j*.098,-4.982+i*.068,1.237),.074,.095,.044,2,6)
    for i in range(5):
        for j in range(6):
            spray((3.158+i*.073,-5.041,.249+j*.182),.089,.046,.138,1,7)
    flush()
