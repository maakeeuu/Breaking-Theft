"""Cabin in vehicle space (+X passenger side, +Y up, +Z forward).
The 2004 owner's manual, sections 3-4 and 3-32, sets the control and dial layout.
The three rotating assemblies use original car coordinates, including the pivots.
"""


def cabin():
    from math import cos, sin, pi, tau, sqrt
    vinyl, cloth, bolster, welt = 'CabVinyl', 'CabCloth', 'CabBolster', 'CabWelt'
    black, graphite, steel, leather = 'CabBlack', 'CabGraphite', 'CabSteel', 'CabLeather'
    ink, ivory, red, amber, glass = 'CabInk', 'CabIvory', 'CabRed', 'CabAmber', 'CabGlass'
    for m, colour, gloss, metal, emit in [
        (vinyl, '383b3c', .31, 0, 0), (cloth, '595b5b', .11, 0, 0),
        (bolster, '444748', .18, 0, 0), (welt, '747575', .23, 0, 0),
        (black, '161819', .23, 0, 0), (graphite, '54585a', .49, .24, 0),
        (steel, 'a2a3a2', .67, .78, 0), (leather, '272828', .39, 0, 0),
        (ink, '0c1012', .21, 0, 0), (ivory, 'ddd6be', .27, 0, 0),
        (red, 'fb361f', .43, .04, 7), (amber, 'ff874a', .30, 0, 4),
        (glass, '667177', .89, .78, 0), ('CabLatch', 'a22514', .44, 0, 0)
    ]:
        mat(m, colour, gloss, metal, emit)

    group('Cabin')

    def arc(x, y, z, r, a=0, b=tau, count=32):
        return [(x+r*cos(a+(b-a)*i/count), y+r*sin(a+(b-a)*i/count), z)
                for i in range(count + (b-a < tau-.001))]

    def stripe(m, points, width, z):
        # Printed gauge marks and numerals share one flat strip material.
        vertices, faces = [], []
        for (x,y), (u,v) in zip(points, points[1:]):
            norm = .5*width / max(.00001, sqrt((u-x)**2+(v-y)**2))
            dx, dy = (y-v)*norm, (u-x)*norm
            k = len(vertices)
            vertices.extend([(x+dx,y+dy,z),(u+dx,v+dy,z),(u-dx,v-dy,z),(x-dx,y-dy,z)])
            faces.append((k,k+1,k+2,k+3))
        mesh(m, vertices, faces)

    def digits(s, x, y, z, h, m):
        # Six-point digits also work at the sub-centimetre size of the odometer.
        pts = [(0,1),(.56,1),(.56,.5),(.56,0),(0,0),(0,.5)]
        strokes = ['0123450','13','012543','01234:52','052:13','105234','1054325',
                   '013','0123450:52','12501234']
        x -= (.78*len(s)-.22)*h*.5
        for char in s:
            for path in strokes[int(char)].split(':'):
                stripe(m,[(x+pts[int(i)][0]*h,y+(pts[int(i)][1]-.5)*h) for i in path],h*.145,z)
            x += .78*h

    def disk(m,x,y,z,r,d=.006,n=20):
        rod(m,(x,y,z+d),(x,y,z),r,n)

    def vent(x,y,z):
        disk(black,x,y,z,.052,.045,24)
        tube(graphite,arc(x,y,z,.047,count=24),.004,6,True)
        disk(ink,x,y,z-.001,.041,.002)
        for t in range(-2,3):
            off=t*.014
            w=sqrt(.040**2-off**2)
            box(vinyl,(x,y+off,z-.004),(2*w,.004,.007))
        for t in [-.016,.016]:
            box(vinyl,(x+t,y,z-.005),(.003,.073,.004))
        disk(graphite,x,y,z-.011,.010,.007,12)
        disk(black,x,y,z-.013,.006,.003,12)

    # Front dash, sculpted brow and knee panel. The broad upper shelf sweeps
    # towards the windshield at the ends. Rounded passenger airbag and glove box.
    box(vinyl,(0,.959,.979),(1.603,.283,.302),.062)
    box(black,(0,.813,.963),(1.53,.237,.207),.045)
    box(vinyl,(.433,.912,.894),(.539,.224,.183),.042)
    box(graphite,(.44,1.077,.974),(.439,.055,.207),.025)
    box(black,(.437,.804,.884),(.49,.149,.153),.016)
    box(bolster,(.437,.803,.878),(.48,.14,.15),.015)
    box(black,(.433,.849,.796),(.081,.036,.022),.009)
    box(graphite,(.433,.85,.785),(.064,.017,.007),.003)
    disk(steel,.433,.832,.783,.006,.005,10)
    for x in [-.722,.722]:
        vent(x,1.015,.82)
        box(black,(x,1.096,.978),(.088,.012,.097),.005)
        for i in range(-2,3):
            box(vinyl,(x,1.103,.978+i*.016),(.08,.003,.008))
    box(black,(0,1.102,1.061),(1.128,.01,.036),.004)
    for i in range(-8,9):
        box(vinyl,(i*.064,1.108,1.061),(.004,.003,.038))

    # Radio, clock, paired centre outlets, accessory switch row, climate knobs
    # and passenger grab handle. The centre stack steps towards the shifter.
    box(black,(0,.896,.88),(.371,.456,.183),.051)
    box(graphite,(0,.903,.865),(.334,.418,.177),.039)
    box(black,(0,.89,.837),(.264,.319,.142),.029)
    for x in [-.067,.067]:
        vent(x,1.069,.767)
    box(vinyl,(0,.952,.771),(.228,.105,.023),.007)
    box(ink,(-.034,.973,.757),(.119,.038,.007),.003)
    digits('1047',-.037,.974,.752,.014,amber)
    disk(amber,-.025,.968,.751,.0013,.002,8)
    box(amber,(-.026,.968,.751),(.002,.002,.001))
    box(ink,(0,.942,.757),(.151,.005,.006))
    for k in range(6):
        x=(k-2.5)*.032
        box(black,(x,.919,.755),(.027,.014,.011),.002)
        digits(str(k+1),x,.919,.748,.0055,ivory)
    for i in range(3):
        for j in range(2):
            box(black,(.043+.021*i,.96+.022*j,.754),(.017,.017,.013),.002)
    disk(black,-.089,.968,.744,.019,.018,16)
    disk(graphite,-.089,.968,.739,.014,.005,16)
    for x in [-.073,0,.073]:
        disk(vinyl,x,.852,.761,.034,.008,20)
        disk(ink,x,.852,.745,.025,.02,20)
        disk(graphite,x,.852,.741,.019,.005,16)
        box(ivory,(x,.864,.737),(.003,.013,.003))
        for k in range(7):
            a=pi*(.05+k*.15)
            stripe(amber,[(x+r*cos(a),.852+r*sin(a)) for r in (.028,.031)],.002,.759)
    for i in range(5):
        box(vinyl,((i-2)*.041,.785,.758),(.037,.037,.021),.004)
    stripe('CabLatch',[(-.01,.775),(0,.794),(.01,.775),(-.01,.775)],.003,.746)
    for y in [.783,1.03]:
        rod(graphite,(.17,y,.867),(.17,y,.747),.016)
    tube(vinyl,[(.17,.774,.786),(.17,.79,.734),(.17,.839,.718),
                (.17,.981,.718),(.17,1.024,.735),(.17,1.04,.786)],.018,10)
    for y in [.978,1.014,1.05]:
        box(vinyl,(-.173,y,.804),(.032,.026,.057),.004)
    disk(black,-.719,.902,.791,.028,.052)
    disk(graphite,-.719,.902,.781,.019,.011)

    # Triple cluster with the characteristic central 120 mph speedometer,
    # 7000 rpm left tach and split fuel/temperature gauge at the right.
    box(leather,(-.39,1.067,.871),(.465,.232,.13),.04)
    box(ink,(-.39,1.075,.804),(.411,.169,.022),.01)
    for x,r in [(-.505,.05),(-.39,.071),(-.275,.05)]:
        disk(black,x,1.089,.793,r+.012,.082,32)
        tube(graphite,arc(x,1.089,.792,r+.004),.003,6,True)
        disk(ink,x,1.089,.788,r,.008,36)
        tube(vinyl,arc(x,1.089,.79,r+.012,-.09,pi+.09,21),.008,6)
    for x,r,steps,major in [(-.505,.046,14,2),(-.39,.066,24,2)]:
        for i in range(steps+1):
            angle=pi*(1-i/steps)
            ux,uy=cos(angle),sin(angle)
            big=i%major==0
            hot=x<-.4 and i>=12
            stripe(red if hot else ivory, [(x+ux*a,1.089+uy*a) for a in
                   (r-(.007 if big else .0035),r)],.00175 if big else .001,.7869)
            if big:
                digits(str(i//major*(1 if x<-.4 else 10)),x+ux*(r-.015),
                       1.089+uy*(r-.015),.786,.0079 if x<-.4 else .0074,red if hot else ivory)
        disk(graphite,x,1.089,.777,.006,.006,12)
    for side in (-1,1):
        cx=-.275+side*.012
        for n in range(7):
            a=(.06+.44*n/6 if side==1 else .94-.44*n/6)*pi
            stripe(ivory,[(cx+t*cos(a),1.089+t*sin(a)) for t in (.026,.03)],.0014,.786)
        angle=pi*(.642 if side==-1 else .29)
        stripe(red,[(cx,1.089),(cx+.028*cos(angle),1.089+.028*sin(angle))],.002,.782)
        disk(graphite,cx,1.089,.78,.004,.007,10)
    box(black,(-.39,1.062,.785),(.065,.022,.005),.002)
    digits('114',-.39,1.062,.781,.009,amber)
    digits('108924',-.275,1.067,.784,.0065,amber)
    for name,x,r in [('SpeedNeedle',-.39,.06),('TachNeedle',-.505,.041)]:
        group(name)
        mesh(red,[(x-r,1.089,.78),(x,1.0858,.78),(x+.012,1.087,.78),
                  (x+.012,1.091,.78),(x,1.0922,.78)],[(0,4,1),(4,3,2,1)])

    # A shallow-dish four-spoke wheel on a tilted column. All parts move
    # together, with the column and turn-signal stalk fixed to the dashboard.
    group('Cabin')
    rod(black,(-.39,.966,.873),(-.39,1.04,.625),.059,18)
    tube(black,[(-.405,1.017,.697),(-.523,1.05,.678),(-.591,1.054,.653)],.008)
    rod(vinyl,(-.548,1.051,.669),(-.608,1.054,.647),.015)
    rod(leather,(-.337,1.015,.708),(-.214,1.043,.678),.009)
    box(black,(-.215,1.042,.677),(.046,.025,.02),.008)
    group('Steering')
    tilt=.35
    def wheel(x,y,z):
        return (-.39+x,1.043+y*cos(tilt)-z*sin(tilt),.61+y*sin(tilt)+z*cos(tilt))
    tube(leather,[wheel(*pt) for pt in arc(0,0,0,.178,count=56)],.0155,10,True)
    for sign in (-1,1):
        for i in [-1,1]:
            a=i*.485+(pi if sign==-1 else 0)
            p=wheel(.178*cos(a),.178*sin(a),0)
            ball(vinyl,p,(.0165,.0165,.0165),10)
        tube(leather,[wheel(sign*x,y,z) for x,y,z in
                      [(0,.011,.021),(.089,.008,.015),(.157,.012,.007),(.178,.019,0)]],.027,10)
        tube(leather,[wheel(sign*x,y,z) for x,y,z in
                      [(.034,-.04,.019),(.057,-.098,.013),(.074,-.159,.001)]],.018,10)
        box(black,wheel(sign*.129,.01,-.018),(.049,.05,.016),.007,(tilt,0,0))
        for i in (-1,0,1):
            box(graphite,wheel(sign*.129,.01+i*.014,-.028),(.033,.011,.006),.002,(tilt,0,0))
    box(vinyl,wheel(0,0,.015),(.194,.131,.071),.034,(tilt,0,0))
    rod(leather,wheel(0,.006,.003),wheel(0,.006,-.025),.067,32)
    tube(black,[wheel(*pt) for pt in arc(0,.006,-.025,.058)],.00125,5,True)
    rod(graphite,wheel(0,.011,-.026),wheel(0,.011,-.028),.02,24)
    # Unbranded inset in place of the production badge.
    mesh(steel,[wheel(x,y,-.029) for x,y in [(-.011,.023),(0,-.002),(.011,.023),(0,.015)]],
         [(0,3,1),(3,2,1)])

    group('Cabin')
    # Centre cooler, cup holders, floor-mounted automatic shifter and parking
    # brake pedal (the real Aztek has a foot-operated parking brake).
    box(vinyl,(0,.591,.339),(.292,.316,.817),.035)
    box(black,(0,.726,.235),(.28,.11,.627),.038)
    box(bolster,(0,.801,.076),(.278,.09,.334),.043)
    box(cloth,(0,.844,.076),(.222,.014,.254),.006)
    box(graphite,(-.057,.776,.419),(.118,.027,.261),.011)
    box(black,(-.047,.791,.418),(.031,.01,.217),.005)
    for i in range(7):
        box(amber if i==0 else black,(-.09,.791,.515-.03*i),(.015,.002,.013))
    rod(steel,(-.047,.783,.502),(-.047,.937,.454),.012)
    ball(leather,(-.047,.939,.449),(.055,.041,.039))
    rod(graphite,(-.082,.946,.448),(-.104,.946,.448),.014)
    for z in (.341,.468):
        rod(ink,(.073,.744,z),(.073,.783,z),.045,20)
        tube(graphite,[(.073+.045*cos(tau*i/20),.783,z+.045*sin(tau*i/20))
                       for i in range(20)],.003,6,True)
    for x,w,y,z in [(-.615,.062,.601,.847),(-.434,.118,.537,.842),(-.287,.048,.522,.864)]:
        rod(black,(x,.78,1.014),(x,y,z),.012)
        h=.124 if x>-.31 else .067
        box(black,(x,y,z),(w,h,.023),.007,(.31,0,0))
        for t in range(-2,3):
            box(vinyl,(x+w*.15*t,y+.004,z-.012),(.004,h*.83,.004),0,(.31,0,0))

    # Panoramic interior mirror with day/night toggle and overhead stalk.
    rod(black,(0,1.575,.455),(0,1.502,.355),.012)
    box(leather,(0,1.494,.346),(.257,.078,.04),.019,(-.063,.154,0))
    box(glass,(-.004,1.492,.325),(.244,.066,.007),.003,(-.063,.154,0))
    box(black,(0,1.453,.319),(.031,.015,.021),.004)

    def seat(x,z,front):
        # Front cushion is 188 mm above the footwell. The seated driver
        # compresses the padding and clears the low inner headliner.
        base=.615 if front else .75
        # The cushion slopes back into its rails. Bolsters and contrasting
        # piping carry across the shoulder line and around the curved headpad.
        if front:
            for side in (-1,1):
                box(black,(x+side*.17,.45,z),(.043,.044,.55),.012)
            box(vinyl,(x,.456,z+.051),(.443,.055,.419),.018)
        else:
            box(vinyl,(x,.538,z+.051),(.443,.164,.419),.037)
        box(bolster,(x,base-.077,z+.086),(.478,.148,.513),.064)
        box(cloth,(x,base-.019,z+.087),(.325,.039,.461),.016)
        ang=-.172
        box(bolster,(x,base+.231,z-.172),(.491,.622,.155),.069,(ang,0,0))
        box(cloth,(x,base+.252,z-.093),(.323,.509,.043),.02,(ang,0,0))
        for sign in (-1,1):
            xx=x+sign*.182
            box(bolster,(xx,base-.028,z+.067),(.119,.132,.468),.056)
            box(bolster,(xx,base+.237,z-.118),(.123,.531,.149),.054,(ang,0,0))
            tube(welt,[(xx,base+.027,z+.288),(xx,base+.039,z+.242),
                       (xx,base+.039,z-.004),(xx,base+.081,z-.025),
                       (xx,base+.424,z-.080),(xx-sign*.02,base+.479,z-.103)],.0024,5)
            rod(steel,(x+sign*.072,base+.51,z-.209),(x+sign*.072,base+.621,z-.209),.007,8)
        box(bolster,(x,base+.631,z-.223),(.302,.152,.145),.061,(ang,0,0))
        box(cloth,(x,base+.63,z-.156),(.218,.113,.018),.008,(ang,0,0))
        for offset in [.119,.315]:
            box(bolster,(x,base+offset,z-.024-.172*offset),(.251,.007,.006))
        box(black,(x,base-.061,z+.34),(.217,.034,.015),.006)
        if front:
            k=1 if x<0 else -1
            latch=x+.235*k
            box(black,(latch,base-.005,z+.011),(.04,.1,.049),.011)
            box('CabLatch',(latch,base+.044,z+.011),(.035,.013,.043),.004)
            box(graphite,(x-k*.242,base-.062,z-.043),(.022,.031,.118),.008)
            box(black,(x,base+.156,z-.255),(.369,.238,.027),.01,(ang,0,0))

    for x in (-.39,.39):
        seat(x,.155,True)
    for x in (-.491,.491):
        seat(x,-.87,False)
    box(bolster,(0,.599,-.791),(.532,.301,.513),.067)
    box(cloth,(0,.973,-1.05),(.535,.611,.15),.066,(-.172,0,0))
    for sign in [-1,1]:
        box(vinyl,(sign*.729,.616,-1.59),(.204,.425,.877),.072)
        box(graphite,(sign*.709,.834,-1.554),(.132,.024,.353),.01)


cabin()
