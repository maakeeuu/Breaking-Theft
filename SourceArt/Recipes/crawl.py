"""Underfloor space. Geometry uses the same world coordinates as the hatch."""
def crawl():
    group('Crawl')
    rng=random.Random(411134)
    mat('CwSoil','c39670',.96,0,'Stone',.54)
    mat('CwClods','936849',.95,0,'Plaster',.42)
    mat('CwWall','877663',.91,0,'Stone',1.31)
    mat('CwJoist','a77a57',.81,0,'Pecan',.87)
    mat('CwPost','835e44',.83,0,'Pecan',1.32)
    mat('CwIron','69615b',.52,.46,'Plaster',.37)
    mat('CwSilk','c9bfb1',.84,0,'',1,0,True)
    mat('CwVent','fff6e2',.81,0,'',1,87,True)
    lo,hi=10.12,18.50
    front,back=-2.90,6.90
    soil=-1.38
    cx,cy=17.57,2
    west,east=cx-.40,cx+.40
    south,north=cy-.40,cy+.40

    def stop(label,x,y,w,d,h,bottom):
        block('Overhead crawl '+label,x,y,w,d,h,bottom)

    # Dry soil. Leave the collision plane level to avoid shaking the camera.
    stop('soil',(lo+hi)/2,cy,hi-lo,back-front,.19,soil-.19)
    def grade(x,y):
        return soil+.005*sin(4.65*x+2.35*y)+.0045*cos(9.2*y-2.37*x)
    nx,ny=43,51
    v=[]
    for j in range(ny+1):
        for i in range(nx+1):
            x=lo+(hi-lo)*i/nx+(rng.uniform(-.046,.046) if 0<i<nx else 0)
            y=front+(back-front)*j/ny+(rng.uniform(-.046,.046) if 0<j<ny else 0)
            v.append((x,y,grade(x,y)+rng.uniform(-.008,.008)))
    faces=[(q,q+1,q+nx+2,q+nx+1) for j in range(ny) for q in range((nx+1)*j,(nx+1)*j+nx)]
    geo('CwSoil',v,faces,smooth=True)

    # Small irregular clusters are a single mesh, not individual rigid bodies.
    for k in ('CwClods','CwSoil'):
        verts=[]; tris=[]
        for i in range(52):
            x0,y0=rng.uniform(lo+.16,hi-.16),rng.uniform(front+.16,back-.16)
            for _ in range(rng.randint(2,5)):
                x=x0+rng.uniform(-.11,.11)
                y=y0+rng.uniform(-.11,.11)
                z=grade(x,y)
                s=rng.uniform(.012,.036)
                a=rng.uniform(0,pi)
                base=len(verts)
                for j in range(5):
                    t=a+j*2*pi/5
                    verts.append((x+s*cos(t),y+.77*s*sin(t),z-.012))
                verts.append((x+.18*s,y-.12*s,z+s*rng.uniform(.29,.64)))
                for j in range(5):tris.append((base+j,base+(j+1)%5,base+5))
        geo(k,verts,tris)

    # Two grilles from S04E11, frame 134. One is seen side-on through the joists.
    def boundary(x,y,length,angle,vent=None):
        group('Crawl wall',(x,y,0),angle)
        def panel(a,b,z0,z1):
            box('CwWall',(a+b)/2,.056,(z0+z1)/2,b-a,.112,z1-z0)
        if not vent:
            panel(-length/2,length/2,soil-.04,-.08)
            return
        offset,w,h=vent
        bottom,top=-.70-h/2,-.70+h/2
        panel(-length/2,offset-w/2,soil-.04,-.08)
        panel(offset+w/2,length/2,soil-.04,-.08)
        panel(offset-w/2,offset+w/2,soil-.04,bottom)
        panel(offset-w/2,offset+w/2,top,-.08)
        box('CwVent',offset,.087,-.70,w+.012,.006,h+.012)
        for side in (-1,1):
            box('CwIron',offset+w*.5*side,.019,-.70,.037,.089,h+.038,.003)
            box('CwIron',offset,.019,-.70+side*h*.5,w,.089,.037,.003)
        if w>.50:
            for j in range(-2,3):
                box('CwIron',offset+j*w/6,.017,-.70,.014,.021,h,.002)
        else:
            box('CwIron',offset,.025,-.70,.021,.036,h)
            for j in range(-3,4):
                box('CwIron',offset,.032,-.70+j*.029,w,.054,.009,rx=.27)
    mid=(lo+hi)/2
    boundary(mid,front,hi-lo,pi)
    boundary(lo,cy,back-front,P)
    boundary(mid,back,hi-lo,0,(cx-mid,.675,.347))
    boundary(hi,cy,back-front,-P,(cy-3.88,.476,.249))
    group('Crawl')
    for y in (front,back):stop('foundation',mid,y,hi-lo,.11,1.36,soil-.05)
    for x in (lo,hi):stop('foundation',x,cy,.11,back-front,1.36,soil-.05)

    # The four overhead collision volumes leave an actual 80 cm square opening.
    def soffit(x0,x1,y0,y1):
        x,y=(x0+x1)/2,(y0+y1)/2
        box('CwPost',x,y,-.101,x1-x0,y1-y0,.042)
        stop('ceiling',x,y,x1-x0,y1-y0,.18,-.260)
    soffit(lo,west,front,back)
    soffit(east,hi,front,back)
    soffit(west,east,front,south)
    soffit(west,east,north,back)
    for x in (west-.037,east+.037):
        box('CwJoist',x,cy,-.178,.074,.948,.154,.002)
    for y in (south-.037,north+.037):
        box('CwJoist',cx,y,-.178,.80,.074,.154,.002)
        for dx in (-.356,.356):
            for z in (-.145,-.214):
                rod('CwIron',(cx+dx,y-.039,z),(cx+dx,y+.039,z),.005,N=7)


    # A shallow lintel carries joists on each side of the opening. The clear
    # height at the lowest beam is 1.12 m all the way along the walking route.
    for j in range(-10,11):
        y=cy+.46*j
        if abs(j)<=1:
            a,b=lo,west-.074
            box('CwJoist',(a+b)/2,y,-.156,b-a,.071,.082,.002)
            box('CwJoist',(east+.074+hi)/2,y,-.156,hi-east-.074,.071,.082,.002)
        else:
            box('CwJoist',mid,y,-.156,hi-lo,.071,.082,.002)
    columns=(11.82,14.23,16.40,18.20)
    rows=(-1.61,.76,3.24,5.61)
    for x in columns:
        box('CwPost',x,cy,-.226,.145,back-front,.063,.003)
        for y in rows:
            box('CwPost',x,y,-.81,.131,.139,1.138,.004)
            box('CwJoist',x,y,-.294,.158,.185,.079,.003)
            box('CwWall',x,y,soil+.048,.244,.234,.119,.008)
            stop('post',x,y,.228,.226,1.13,soil)

    # Old pipe runs alongside the hatch, with wider sleeve joints and hangers.
    for x,radius in ((16.71,.026),(13.95,.018)):
        z=-.228
        rod('CwIron',(x,front,z),(x,back,z),radius,N=12)
        for j in (-8,-4,-1,3,7):
            y=cy+.46*j
            box('CwIron',x,y,-.171,.016,.029,.094)
            rod('CwIron',(x,y-.033,z),(x,y+.033,z),radius+.006,N=12)
            for s in (-1,1):
                rod('CwIron',(x,y+.027*s,z),(x,y+.042*s,z),radius+.009,N=12)

    # Fine slack strands are visible on the rim and the corners of the structure.
    verts=[]; ribbons=[]
    def thread(a,b,sag):
        a,b=Vector(a),Vector(b)
        direction=(b-a).normalized()
        cross=direction.orthogonal().normalized()
        width=rng.uniform(.0007,.00155)
        base=len(verts)
        for j in range(7):
            t=j/6
            point=a.lerp(b,t)
            point.z-=4*t*(1-t)*sag
            point.x+=.004*sin(2*pi*t)
            verts.extend([tuple(point-cross*width),tuple(point+cross*width)])
            if j:
                q=base+2*j
                ribbons.append((q-2,q-1,q+1,q))
    for x in columns:
        for y in rows:
            sign=rng.choice((-1,1))
            end=(x+.051,y+sign*rng.uniform(.26,.64),-.255)
            for n in range(3):
                thread((x+.05,y,-.33-rng.uniform(.03,.41)),end,.034*n)
            thread(end,(end[0]+.018,end[1]-.042,-.45-rng.random()*.38),.012)
    for x in (west,east):
        for y in (south,north):
            thread((x,y,-.157),(x,y+rng.uniform(-.135,.135),-.342),.018)
            thread((x,y,-.201),(x+.018,y+.12,-.257),.086)
    geo('CwSilk',verts,ribbons)
    group('Envelope')
