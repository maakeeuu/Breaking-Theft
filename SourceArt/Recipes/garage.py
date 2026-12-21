"""White garage and laundry bay, based on the lighting and layout of 2x12."""


def garage():
    mat('GWash', 'f3f0e2', .27)
    mat('GKraft', 'bc9674', .87, 0, 'Plaster', .38)
    mat('GCorrugated', 'b68757', .87, 0, 'Plaster', .3)
    mat('GSoap', '93c22b', .32)
    mat('GDetergent', '6196ba', .25)
    mat('GTrack', '98968f', .46, .54)
    mat('GMat', 'ae4b28', .89, 0, 'Carpet', .54)
    group('Laundry')
    for x,y in ((4.56,-.49),(5.91,-.62),(7.12,-.62)):
        lathe('Edging',x,y,2.875,[(0,.089),(.006,.093),(.024,.093)],16)
        lathe('Opal',x,y,2.873,[(0,.066),(.004,.069)],16)

    # Separate batch for the hinged leaf. The frame stays in the shell.
    global zone
    zone='GarageLeaf'
    group('Garage door',(4.56,.20,0))
    box('Edging',0,0,1.211,1.019,.045,2.134,.003)
    for x in (-.226,.226):
        for z,h in ((.625,.689),(1.428,.678),(2.006,.296)):
            box('Oak',x,0,z,.369,.048,h)
            box('Edging',x,0,z,.329,.066,h-.047,.008)
    rod('Brass',(.432,-.074,1.11),(.432,.074,1.11),.014,N=8)
    for y in (-.061,.061):
        lathe('Brass',.432,y,1.11,[(-.023,.018),(0,.032),(.023,.018)],10,rx=P)
    zone='Garage'
    group('Laundry')
    box('GMat',4.55,-.683,.009,.893,.486,.018,.006)
    box('Dusk',4.55,-.683,.018,.829,.426,.004)

    # Kraft-faced insulation with creases recessed between the timber studs.
    jitter=random.Random(44)
    x0=5.173
    pitch=(9.802-x0)/9
    for i in range(10):
        x=x0+i*pitch
        box('Pecan',x,.029,1.45,.048,.184,2.9)
        if i==9:
            break
        c=x+pitch*.5
        for z in (.12,1.259,2.846):
            box('Oak',c,.036,z,pitch-.045,.153,.049)
        v=[]; f=[]
        for j in range(21):
            for k in range(7):
                t=k/6
                h=j/20
                dx,dz=(jitter.uniform(-.026,.026),jitter.uniform(-.048,.048)) if j and j<20 and k and k<6 else (0,0)
                bow=sin(pi*t)**.54
                y=.057-bow*(.067+jitter.uniform(-.017,.041)+.014*sin(21*h+i))
                v.append((x+.014+t*(pitch-.028)+dx,y,h*2.9+dz))
                a=len(v)-1
                if k and j:
                    f.append((a-8,a-7,a,a-1))
        geo('GKraft',v,f)
    block('Laundry wall',7.482,.032,4.665,.18,2.90)

    # The left washer has a lid. The dryer has a recessed, front-facing door.
    block('Washer and dryer',5.943,-.497,1.532,.803,1.118)
    for i,x in enumerate((5.56,6.323)):
        box('Cast',x,-.477,.049,.696,.703,.087)
        box('GWash',x,-.477,.469,.749,.763,.854,.017)
        box('GWash',x,-.477,.921,.753,.769,.049,.012)
        box('GWash',x,-.17,1.022,.738,.132,.18,.019,rx=-.25)
        box('Milk',x,-.247,1.027,.722,.021,.15,.008,rx=-.25)
        if i:
            box('Edging',x,-.86,.555,.585,.027,.577,.012)
            box('GWash',x,-.874,.555,.553,.027,.547,.011)
            box('GTrack',x,-.895,.786,.179,.023,.034,.007)
        else:
            box('GTrack',x,-.55,.946,.594,.491,.007,.003)
            box('GWash',x,-.55,.949,.581,.477,.015,.006)
            box('GTrack',x,-.754,.957,.164,.035,.01,.004)
        for j,dx in enumerate((-.263,-.166,-.077,.183)):
            r=.036 if j==3 else .026
            lathe('GTrack',x+dx,-.255,1.026,[(0,r),(.028,r),(.043,r*.71)],12,rx=P-.25)
            box('Charcoal',x+dx,-.297,1.049,.004,.006,r*.58,rx=-.25)

    def soap(x,y,z,k,s=1):
        lathe(k,x,y,z,[(t*s,r*s) for t,r in ((0,.074),(.015,.081),(.182,.077),(.229,.054),(.242,.032),(.255,.031))],12)
        lathe('Milk',x,y,z+.254*s,[(0,.036*s),(.049*s,.035*s)],12)
        lathe('GWash',x,y,z+.047*s,[(0,.081*s),(.099*s,.079*s)],12)
        for p,q in (((.066,.071),(.113,.108)),((.113,.108),(.113,.177)),((.113,.177),(.054,.217))):
            rod(k,(x+p[0]*s,y,z+p[1]*s),(x+q[0]*s,y,z+q[1]*s),.012*s,N=6)
    box('Walnut',7.192,-.436,.418,.916,.697,.826)
    box('Oak',7.192,-.436,.842,.933,.718,.039,.005)
    block('Laundry supplies',7.192,-.436,.942,.718,.862)
    soap(6.896,-.53,.862,'GSoap',1.033)
    soap(7.135,-.534,.862,'GDetergent',.96)
    soap(7.467,-.322,.862,'GMat',1.2)

    # The left rack and vacuum are in silhouette from the car side.
    group('Garage rack',(1.71,-1.69,0))
    def carton(x,y,z,w,d,h,open_top=False):
        if open_top:
            box('Shadow',x,y,z+.012,w,d,.024)
            for s in (-1,1):
                box('GCorrugated',x+s*(w/2-.006),y,z+h*.5,.014,d,h)
                box('GCorrugated',x,y+s*(d/2-.006),z+h*.5,w,.012,h)
                swing=.84+s*.33
                box('GCorrugated',x+s*(w/2+.088*sin(swing)),y,z+h+.088*cos(swing),
                    .009,d-.015,.176,ry=s*swing)
                box('GKraft',x,y+s*(d/2-.069),z+h+.035,w-.018,.155,.009,rx=-s*.46)
        else:
            box('GCorrugated',x,y,z+h*.5,w,d,h)
            box('GKraft',x,y,z+h,w,.048,.004)
            box('GKraft',x+w*.5,y,z+h-.042,.004,.048,.085)
            box('Milk',x+w*.5+.002,y+.078,z+.096,.004,.084,.056)
    block('Garage rack',5.101,-5.157,.544,2.393,2.207)
    for x in (3.156,3.635):
        for y in (-2.309,-3.461,-4.625):
            box('Cast',x,y,1.108,.039,.037,2.216)
    for z in (.115,.551,1.001,1.449,1.872,2.196):
        box('Pecan',3.39,-3.467,z,.502,2.385,.033)
        box('GTrack',3.639,-3.467,z-.019,.023,2.385,.043)
    for z,ys in ((.132,(-2.586,-3.124,-3.800,-4.33)),(.568,(-3.78,-4.26)),(1.018,(-2.647,-4.243)),
                 (1.466,(-3.15,-3.765)),(1.889,(-2.647,-4.219))):
        for y in ys:
            carton(3.393,y,z,.407,.465,jitter.uniform(.208,.282))
    for z,y,k in ((.568,-2.62,'Navy'),(.568,-3.09,'Grout'),(1.018,-3.143,'Bottle'),
                  (1.018,-3.724,'Cast'),(1.466,-2.58,'Dusk'),(1.466,-4.33,'Shadow'),
                  (1.889,-3.13,'Grout'),(1.889,-3.751,'Navy')):
        box(k,3.375,y,z+.114,.394,.43,.228,.018)
        box('GTrack',3.375,y,z+.229,.408,.442,.034,.007)
        box('GTrack',3.574,y,z+.151,.018,.116,.031)
    carton(3.393,-2.988,2.214,.395,.464,.297)
    carton(3.393,-3.775,2.214,.414,.556,.281)
    group('Garage tools')
    # Hand tools hang by the upright vacuum.
    box('Oak',3.164,-1.67,1.853,.084,1.019,.103)
    for i in range(3):
        y=-1.349-i*.309
        box('GTrack',3.228,y,1.865,.068,.074,.04)
        rod('Pecan',(3.247,y,1.876),(3.247,y-.051,1.482+i*.053),.019,.023,8)
        box('Cast',3.249,y,1.892,.073,.189,.057,.006)
    block('Vacuum',3.448,-1.426,.575,.44,1.51)
    box('Charcoal',3.437,-1.415,.077,.507,.388,.133,.037)
    box('Cast',3.586,-1.415,.10,.176,.381,.102,.025)
    box('Charcoal',3.385,-1.419,.568,.263,.311,.957,.099,ry=-.053)
    rod('Cast',(3.369,-1.419,.901),(3.314,-1.419,1.439),.03,N=10)
    rod('Charcoal',(3.314,-1.419,1.439),(3.263,-1.419,1.516),.033,N=10)
    points=[(3.415,-1.638,.355)]
    for i in range(15):
        a=i*pi/14
        points.append((3.414-.026*sin(a),-1.42-.218*cos(a),1.128+.259*sin(a)))
    points.append((3.415,-1.202,.367))
    for p,q in zip(points,points[1:]):
        rod('Burnt',p,q,.032,N=8)
    for i in (-1,1):
        rod('GTrack',(3.415,-1.42+i*.218,.373),(3.415,-1.42+i*.218,.419),.039,N=8)

    # Stored cartons at the edges of the parking bay leave the walk to the hall clear.
    group('Garage storage')
    for i,(x,y) in enumerate(((5.236,-7.161),(5.971,-7.313),(8.995,-3.755),(9.238,-3.097))):
        carton(x,y,0,.62,.503,.451, i%2==0)
        if i%2:
            carton(x-.047,y-.016,.452,.466,.421,.311,True)
        block('Stored cartons '+str(i+1),x,y,.734,.523,.602 if i%2==0 else .89)

    # The single wide opening faces the driveway, as seen from across the street
    # in 5x09. Panel joints and runners are a simplified interior construction.
    group('Garage door',(.86,-2.445,0))
    block('Garage door',7.33,-8.137,5.166,.177,2.308)
    box('Cast',6.47,-5.756,1.142,5.048,.043,2.284)
    for i in range(4):
        z=.295+.563*i
        box('Walnut',6.47,-5.702,z,5.011,.086,.557,.006)
        for side in (-1,1):
            box('Oak',6.47,-5.648,z+side*.248,5.008,.022,.057)
        for j in range(5):
            x=4.023+1.2235*j
            box('Oak',x,-5.649,z,.076,.021,.449)
            if i:
                box('GTrack',x,-5.626,z-.281,.049,.015,.147)
                rod('Cast',(x-.045,-5.612,z-.281),(x+.045,-5.612,z-.281),.014,N=8)
    for x in (3.937,9.003):
        box('GTrack',x,-5.644,1.08,.051,.081,2.16)
        pts=[(x,-5.374-.27*cos(i*pi/16),2.16+.27*sin(i*pi/16)) for i in range(9)]
        for p,q in zip(pts,pts[1:]):
            rod('GTrack',p,q,.032,N=8)
        box('GTrack',x,-4.192,2.43,.053,2.387,.068)
        box('GTrack',x,-3.15,2.679,.042,.044,.442)
    group('Envelope')
