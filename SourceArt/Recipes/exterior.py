"""Join the street, patio and low service space to the existing house, in metres."""
shift=0
zone='Outside'
group('Siding')
mat('Lap','efdfc6',.81,0,'Plaster',1.72)
mat('RedTrim','833c2d',.54,0,'Pecan',.85)
mat('Eave','51372b',.71)
mat('GaragePanel','513c38',.53,0,'Plaster',2.2)
mat('GarageJoint','352823',.78)
mat('WindowFilm','a9ced1',.12,.04)
mat('RoofLine','55382c',.84)
for i,c in enumerate(('996e58','966a51','a27860','936550','a97858')):
    mat('Shake'+str(i),c,.86,0,'Stone',.69)

def barrier(name,x,y,w,d,h,base=0):
    block('Overhead '+name,x,y,w,d,h,base)

def apron(name,x0,x1,y0,y1,k='Concrete'):
    x,y=(x0+x1)/2,(y0+y1)/2
    box(k,x,y,-.101,x1-x0,y1-y0,.20)
    barrier(name,x,y,x1-x0,y1-y0,.2,-.20)

# The recessed entry occupies the former corner of the rectangular garage.
apron('Porch',2.95,4.66,-5.08,-2.36)
apron('West path',-5.85,-3.11,-5.08,7.12)
apron('East path',18.55,21.40,-3.24,7.12)
barrier('Plot front',7.775,-17.56,27.50,.14,4)
barrier('Plot east',21.46,-5.21,.14,24.66,4)
barrier('Plot west',-5.91,-5.21,.14,24.66,4)
# Close the two corners behind the dining room and beside the garage.
box('Eggshell',3.03,6.61,1.45,.16,.71,2.9)
barrier('Dining return',3.03,6.61,.16,.71,2.9)
box('Eggshell',4.74,-2.412,1.45,.16,.188,2.9)
box('Eggshell',10.001,-5.355,1.45,.002,4.27,2.9)

def siding(x,y,length,windows=(),a=0):
    group('Lap boards',(x,y,0),a)
    # Back of the plank lies on the wall. Split the rows at the window frame.
    for i in range(13):
        lo=i*.223
        run=0
        for start,end,bottom,top in (*windows,(length,length,0,3.2)):
            if bottom>=lo+.225 or top<lo:continue
            if start>run:
                box('Lap',(start+run)/2,-.018,lo+.1115,start-run,.026,.222,rx=-.042)
            run=end
    box('Eave',length/2,-.016,2.881,length,.057,.085)
siding(-3.13,-5.08,6.08,[(1.435,4.825,.614,2.486)])
siding(4.66,-7.50,5.34)
siding(4.66,-2.44,5.06,a=-P)
siding(3.11,-2.44,1.55)
siding(10,-3.24,8.71,[(1.77,2.97,1.38,2.52),(5.695,6.945,1.38,2.52)])
# Living-room window trim and downpipe beside the return to the front entrance.
group('Street window')
for x in (-1.773,1.773):
    box('RedTrim',x,-5.124,1.715,.156,.086,2.382,.008)
box('RedTrim',0,-5.138,.513,4.027,.124,.211,.007)
box('RedTrim',0,-5.124,2.576,3.55,.085,.131,.006)
rod('Eave',(3.144,-5.015,.038),(3.144,-5.015,2.69),.04,N=10)
rod('Eave',(3.144,-5.015,2.69),(3.561,-5.015,3.061),.04,N=10)
for z in (.64,2.375):
    box('Eave',3.14,-5.015,z,.108,.107,.041,.005)


group('Overhead door')
for x in (4.962,9.697):
    box('RedTrim',x,-7.576,1.439,.168,.104,2.878,.012)
    box('GarageJoint',x+(1 if x<7 else -1)*.091,-7.577,1.17,.029,.054,2.332)
box('RedTrim',7.33,-7.571,2.375,4.82,.13,.115,.008)
box('GarageJoint',7.33,-7.541,1.163,4.64,.04,2.326)
for i in range(4):
    z=.287+i*.576
    box('GaragePanel',7.33,-7.568,z,4.595,.028,.567,.005)
# Metal numerals on the light board to the left of the doorway.
def numeral(x,digit):
    def arc(z,radX,radZ,start,end,n):
        return [(radX*cos(start+t*(end-start)/n),z+radZ*sin(start+t*(end-start)/n)) for t in range(n+1)]
    paths={3:[arc(.024,.022,.023,2.48,-P,10)+arc(-.023,.022,.024,P,-2.48,10)],
           0:[arc(0,.021,.047,0,2*pi,18)],
           8:[arc(-.022,.022,.025,0,2*pi,14),arc(.024,.019,.023,0,2*pi,14)]}
    for path in paths[digit]:
        for u,v in zip(path,path[1:]):
            rod('Cast',(x+u[0],-7.55,1.983+u[1]),(x+v[0],-7.55,1.983+v[1]),.005,N=6)
for i,num in enumerate([3,0,8]):numeral(4.706+i*.068,num)
box('Milk',4.942,-7.636,1.476,.043,.018,.098,.005)
ball('Brass',4.942,-7.65,1.476,.012)
ball('Cast',7.33,-7.591,2.501,.079)
for s in (-1,1):
    p=(7.33+s*.046,-7.61,2.495)
    q=(7.33+s*.127,-7.735,2.444)
    rod('Cast',p,q,.056,.084,16)
    rod('Milk',q,(q[0]+s*.005,q[1]-.01,q[2]-.004),.072,N=16)

# Hip roofs. Model each course with a projecting lower lip and staggered joints.
def hip(x0,x1,y0,y1,base,slope):
    group('Hip roof')
    width=x1-x0
    depth=y1-y0
    run=min(width,depth)/2
    rng=random.Random(round(1000*x1+100*y0))
    shingles=[([],[]) for _ in range(5)]
    def quad(b,pts):
        v,f=b
        t=len(v)
        v.extend(pts)
        f.append((t,t+1,t+2,t+3))
    box('Eave',(x0+x1)/2,(y0+y1)/2,base-.164,width,depth,.32)
    box('RoofLine',(x0+x1)/2,(y0+y1)/2,base-.016,width+.042,depth+.042,.043)
    for x,y,c,s,length in [(x0,y0,1,0,width),(x1,y0,0,1,depth),(x1,y1,-1,0,width),(x0,y1,0,-1,depth)]:
        def pt(t,lift,z=0):return (x+t*c-lift*s,y+t*s+lift*c,base+slope*lift+z)
        v=[pt(0,0),pt(length,0),pt(length-run,run),pt(run,run)]
        geo('RoofLine',v,[(0,1,2,3) if length>2*run else (0,1,2)])
        n=math.ceil(run/.162)
        for i in range(n):
            a=run*i/n
            b=run*(i+1)/n
            start=-(i%2)*.176
            for j in range(math.ceil((length-start)/.352)):
                t=start+j*.352
                lo=max(a,t)
                hi=min(length-a,t+.348)
                if hi-lo<.005:continue
                l=max(b,min(length-b,lo))
                h=min(length-b,max(b,hi))
                batch=rng.choice(shingles)
                u,v=pt(lo,a,.016),pt(hi,a,.016)
                quad(batch,[u,v,pt(h,b,.005),pt(l,b,.005)])
                quad(batch,[pt(lo,a),pt(hi,a),v,u])
        rod('Shake1',pt(0,0,.014),pt(run,run,.014),.049,N=8)
        if length>2*run+.01 and c+s>0:
            rod('Shake2',pt(run,run,.014),pt(length-run,run,.014),.056,N=8)
    for i,(v,f) in enumerate(shingles):
        geo('Shake'+str(i),v,f)

hip(-3.68,3.57,-5.61,6.77,3.21,.364)
hip(2.46,19.22,-3.76,7.66,3.225,.249)
hip(4.08,10.57,-8.05,-.24,3.198,.395)
box('Eave',3.801,-3.75,3.04,2.27,3.26,.313)
# West masonry chimney continuing the interior hearth and roof penetrations.
box('Eggshell',-3.36,.397,2.06,.542,1.328,4.12)
box('Concrete',-3.36,.397,4.159,.591,1.38,.092)
barrier('Chimney',-3.36,.397,.542,1.328,4.12)
for x,y,b in [(-3.35,.32,4.21),(7.7,4.79,3.94),(8.42,5.25,3.87),(17.12,3,3.8),(17.9,1.93,3.66)]:
    lathe('Cast',x,y,b,[(0,.124),(.058,.118),(.074,.073),(.54,.073),(.58,.14),(.67,.023)],12)
group('Porch fittings')
box('Cast',3.144,-4.42,1.93,.11,.095,.231,.009)
lathe('Cast',3.302,-4.42,1.81,[(0,.036),(.051,.099),(.248,.119),(.335,.035)],6)
lathe('Milk',3.302,-4.42,1.866,[(0,.105),(.187,.117)],6)
# Glazed exterior door aligned with the curtained opening beside the bedroom.
for x in [11.526,12.377]:box('Sash',x,7.155,1.136,.069,.073,2.27)
box('Sash',11.951,7.155,2.256,.907,.073,.077)
box('Sash',11.951,7.168,1.104,.794,.057,2.185)
box('BronzeGlass',11.951,7.203,1.317,.616,.026,1.572)
ball('Brass',11.596,7.229,1.05,.034)
# Front door pivot (3.03,-2.89) and paired raised panels.
group('Door surround')
for y in [-3.982,-2.858]:
    box('RedTrim',3.113,y,1.144,.079,.094,2.288,.009)
box('RedTrim',3.113,-3.42,2.239,.079,1.21,.094,.009)
zone='EntryLeaf'
box('Walnut',3.03,-3.42,1.094,.068,1.042,2.181,.005)
for side in [-1,1]:
    for v in [-1,1]:
        for z,h in ((.533,.693),(1.528,.919)):
            box('Cherry',3.03+.04*side,-3.42+.224*v,z,.027,.369,h,.008)
            box('Oak',3.03+.055*side,-3.42+.224*v,z,.018,.307,h-.066,.007)
    for z in [.93,1.08]:
        rod('Brass',(3.03,-3.833,z),(3.03+.088*side,-3.833,z),.038)
    ball('Brass',3.03+.112*side,-3.833,.93,.032)
# Patio slider with a fixed left pane and a clear, flush sill.
zone='Outside'
for side in [-1,1]:
    box('Eggshell',side*2.35,6.17,1.45,1.35,.18,2.9)
    barrier('Patio wall',side*2.35,6.17,1.35,.18,2.9)
    box('Walnut',side*1.665,6.17,1.279,.094,.214,2.297)
box('Eggshell',0,6.17,2.659,3.35,.18,.482)
barrier('Patio lintel',0,6.17,3.35,.2,.53,2.37)
box('Sash',0,6.17,2.375,3.35,.189,.092)
box('Oak',0,6.165,.062,3.35,.209,.144)
barrier('Patio step',0,6.165,3.35,.208,.13)
barrier('Fixed patio glass',-.833,6.195,1.664,.052,2.35)
for sign in (-1,1):
    zone='Slider' if sign==1 else 'Outside'
    x=.811*sign
    y=6.17-sign*.044
    for side in (-1,1):
        box('Sash',x+side*.799,y,1.235,.048,.045,2.184)
        box('Sash',x,y,1.233+side*1.066,1.607,.045,.052)
    box('WindowFilm',x,y,1.235,1.552,.01,2.087)
    if sign==1:
        for dy in (-.08,.08):
            rod('Cast',(1.576,y+dy,.94),(1.576,y+dy,1.171),.014)
            for z in (.94,1.171):rod('Cast',(1.576,y,z),(1.576,y+dy,z),.013)
# Hinged crawlspace cover opens toward the back wall.
zone='Hatch'
box('Walnut',17.57,2,.111,.794,.794,.043,.003)
for i in range(5):
    box('Oak',17.263+i*.153,2,.136,.151,.754,.01)
for y in (1.636,2.364):box('Pecan',17.57,y,.142,.775,.043,.014)
for x in (17.272,17.868):box('Cast',x,2.386,.153,.064,.029,.013)
box('Brass',17.57,1.719,.145,.108,.081,.009)
rod('Cast',(17.521,1.719,.165),(17.619,1.719,.165),.009)
# Clusters of small leaves around the shaded core, with varied lengths,
# normals and drooping tips. Batch them by pigment before export.
def shoots(center,radii,amount,palettes,seed):
    prng=random.Random(seed)
    jitter=prng.uniform
    x,y,z=center
    w,d,h=radii
    size=min(1.,max(.32,(w+d+h)/2))
    for j in range(amount):
        t=j*2.39996+jitter(-.33,.33)
        u=(j+.5)/amount*2-1
        radius=math.sqrt(max(0.,1-u*u))
        root=Vector((x+w*cos(t)*radius,y+d*sin(t)*radius,z+h*u))
        stem=Vector((cos(t),sin(t),u+jitter(-.66,.35)))*size*jitter(.087,.25)
        for i in range(5):
            phi=t+(-1 if i%2 else 1)*jitter(.6,1.48)
            base=root+stem*(.25*i)
            v,f=palettes[prng.choice([0,0,1,1,2] if u<.26 else [0,1,1,2,2])]
            s=jitter(.053,.151)*size
            drop=jitter(-.71,.56)
            tip=Vector((s*cos(phi),s*sin(phi),drop*s))
            edge=Vector((-sin(phi),cos(phi),jitter(-1,1)))*s*jitter(.24,.45)
            mid=base+tip*.46
            a=len(v)
            v.extend((base,mid+edge,base+tip,mid-edge))
            f.append((a,a+1,a+2,a+3))

zone='Crawl'
crawl()
zone='Backyard'
group('Yard')
yard()
zone='Street'
group('Front')
front()
zone='Lounge'
group('Envelope')
