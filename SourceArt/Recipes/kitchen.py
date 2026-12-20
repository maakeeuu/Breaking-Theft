"""Breakfast counter, White kitchen and CRT in the lounge.

Uses the house recipe's builder and metre coordinates. All heights are
above finished floor and only the Blender group origin adds the step.
"""


def kitchen():
    floor = .13
    def place(label, x=0, y=0, a=0):
        group(label, (x,y,floor), a)

    mat('Counter', 'bca18b', .39, 0, 'Stone', .45)
    mat('Berry', '942520', .27)
    mat('Enamel', 'f1ebdc', .34)
    mat('TealWeave', '276c67', .82, 0, 'Linen', .34)

    def handle(x,y,z,w=.14,k='Tin'):
        for side in (-1,1):
            yy = y + side*w*.44
            rod(k, (x,yy,z), (x+.038,yy,z), .009, N=8)
        rod(k, (x+.038,y-w/2,z), (x+.038,y+w/2,z), .011, N=10)

    def knob(x,y,z):
        lathe('Brass', x,y,z, [(0,.01),(.016,.008),(.023,.017),(.032,.015),(.036,.008)], 10, ry=P)

    def cupboards(y0,y1,count,bottom=.18,top=.70,front=.595):
        """Paired doors with recessed panels and facing brass pulls."""
        pitch = (y1-y0)/count
        h = top-bottom
        z = (top+bottom)/2
        for j in range(count):
            y = y0 + (j+.5)*pitch
            box('Cherry',front,y,z,.024,pitch-.008,h,.004)
            box('Mahogany',front+.012,y,z,.009,pitch-.091,h-.097)
            box('Cherry',front+.018,y,z,.009,pitch-.113,h-.119,.003)
            knob(front+.013,y+(1 if j%2==0 else -1)*(pitch*.5-.043),
                 top-.069 if top<1 else bottom+.088)

    def lower(y0,y1,count):
        y = (y0+y1)*.5
        w = y1-y0
        box('Walnut',.276,y,.058,.52,w,.116)
        box('Mahogany',.29,y,.476,.58,w,.756)
        cupboards(y0,y1,count,.118,.666)
        for j in range(count):
            yy = y0+(j+.5)*w/count
            box('Cherry',.596,yy,.757,.023,w/count-.009,.162,.005)
            knob(.612,yy,.757)
        box('Counter',.314,y,.875,.626,w,.05,.006)
        box('Counter',.026,y,.945,.048,w,.10,.003)

    def upper(y0,y1,count,bottom=1.43):
        y = (y0+y1)*.5
        w = y1-y0
        box('Mahogany',.16,y,(bottom+2.21)*.5,.32,w,2.21-bottom)
        box('Cherry',.167,y,2.216,.344,w,.032,.003)
        cupboards(y0,y1,count,bottom+.008,2.20,.327)
        if bottom < 1.6:
            box('Opal',.178,y,bottom-.008,.088,w*.77,.015)

    def plate(k,x,y,z,r,rx=0,ry=0):
        lathe(k,x,y,z,[(0,.54*r),(.008,.57*r),(.023,.96*r),(.029,r),(.033,.96*r),
                       (.026,.78*r),(.013,.59*r)],24,rx,ry)

    def mug(k,x,y,z):
        lathe(k,x,y,z,[(0,.038),(.01,.044),(.106,.046),(.11,.044),(.109,.04),
                       (.097,.04),(.012,.037)],20)
        for a in range(8):
            def point(i):
                return x+.042+.03*sin(i*pi/8),y,z+.058+.031*cos(i*pi/8)
            rod(k,point(a),point(a+1),.006,N=6)

    def basket(x,y,z,w,d,h):
        box('Cane',x,y,z+h*.5,w,d,h,.015)
        box('Walnut',x,y,z+h,w*.91,d*.91,.006,.002)
        for i in (-1,1):
            box('Cane',x+i*(w-.012)*.5,y,z+h,.015,d,.015,.004)
            box('Cane',x,y+i*(d-.012)*.5,z+h,w,.015,.015,.004)

    # Back wall, viewed through the counter opening in 4x06.
    place('Cooker',11.30,6.08,pi)
    block('Kitchen cabinets',10.97,4.16,.66,2.62,.90)
    lower(.65,1.37,2)
    upper(.65,1.37,2)
    # Open corner shelves and crockery.
    for z in (1.43,1.81,2.2):
        box('Cherry',.27,.50,z,.46,.30,.034,.006)
    for yy,k in ((.43,'Honey'),(.56,'Milk')):
        mug(k,.39,yy,1.828)
    vase('Jade',.384,.512,1.447,.76)
    # Range and freestanding oven. The door sits below the control strip.
    box('Charcoal',.31,1.78,.449,.607,.804,.89,.011)
    box('Enamel',.327,1.78,.894,.627,.804,.04,.006)
    box('Cast',.091,1.78,1.013,.13,.806,.208,.019)
    box('Burnt',.154,1.78,1.026,.017,.787,.163,.005)
    box('Charcoal',.165,1.78,1.041,.011,.235,.066)
    for yy in (1.454,1.564,1.996,2.106):
        lathe('Cast',.162,yy,1.029,[(0,.039),(.023,.034),(.035,.03)],16,ry=P)
        box('Edging',.199,yy,1.043,.003,.005,.019)
    for x,y,r in ((.238,1.6,.104),(.478,1.6,.084),(.238,1.962,.081),(.478,1.962,.108)):
        lathe('Cast',x,y,.913,[(0,r),(.007,r),(.009,r*.87)],24)
        for i in (1,.66,.33):
            lathe('Burnt',x,y,.922,[(0,r*i*.86),(.005,r*i*.83),(.006,r*i*.74),(0,r*i*.71)],24)
    box('Cast',.619,1.78,.486,.034,.793,.587,.011)
    box('Burnt',.641,1.78,.515,.015,.654,.369,.007)
    box('Charcoal',.650,1.78,.515,.008,.585,.311,.004)
    handle(.633,1.78,.762,.695,'Enamel')
    box('Cast',.618,1.78,.113,.03,.791,.132,.005)
    upper(1.374,2.186,2,1.84)
    box('Enamel',.255,1.78,1.789,.515,.81,.101,.012)
    box('Enamel',.444,1.78,1.732,.132,.81,.046,.008)
    for i in range(5):
        box('Grout',.516,1.78,1.778+i*.01,.007,.554,.004)
    box('Opal',.277,1.78,1.736,.21,.603,.015)

    # Microwave, upper storage and stacked drawers.
    lower(2.193,3.012,2)
    upper(2.193,3.012,2)
    box('Tin',.293,2.60,1.065,.423,.631,.322,.021)
    box('Charcoal',.503,2.539,1.069,.027,.46,.26,.013)
    box('Burnt',.518,2.54,1.07,.009,.39,.205,.004)
    box('Cast',.509,2.844,1.071,.017,.088,.248,.002)
    for row in range(4):
        for col in range(3):
            box('Tin',.522,2.82+col*.023,.983+.024*row,.009,.012,.012)
    for i in range(4):
        plate('Milk',.27,2.62,1.227+i*.013,.128)
    # Dishes, basket and leafy plant above upper cabinets.
    plate('Honey',.154,1.78,2.401,.176,ry=1.38)
    plate('Milk',.18,1.78,2.401,.126,ry=1.38)
    basket(.18,.97,2.232,.235,.48,.136)
    plant(.172,2.507,2.232,.75)
    vase('Clay',.161,2.93,2.232,.68,1)

    # White bottom-freezer refrigerator and magnets. Unreadable notes are plain cards.
    place('Refrigerator',11.30,2.603,pi)
    block('Refrigerator',10.91,2.603,.798,.924,1.86)
    box('Charcoal',.354,0,.058,.649,.845,.105,.015)
    box('Enamel',.343,0,.932,.68,.914,1.792,.036)
    box('Grout',.687,0,.939,.015,.895,1.75)
    for z,h in ((.312,.513),(1.205,1.252)):
        box('Enamel',.725,0,z,.089,.90,h,.03)
    for z in (.65,1.42):
        rod('Milk',(.767,-.389,z),(.815,-.389,z),.016)
    rod('Milk',(.815,-.389,.648),(.815,-.389,1.423),.017)
    handle(.771,0,.493,.64,'Milk')
    for i,(y,z,w,h,tilt,k) in enumerate([(-.18,1.33,.18,.16,-.143,'Milk'),(.203,1.31,.198,.218,.04,'Honey'),
                                         (-.148,1.04,.108,.15,.281,'Navy'),(.279,1.62,.125,.088,.14,'Milk'),
                                         (.002,1.545,.167,.111,-.113,'Edging')]):
        box(k,.772,y,z,.004,w,h,rx=tilt)
        colour = ['TealWeave','Berry','Brass','Jade','Navy'][i]
        lathe(colour,.777,y,z+h*.31,[(0,.017),(.012,.017),(.014,.014)],12,ry=P)
    for y,z,k,tilt in [(-.26,1.665,'Berry',-.31),(-.06,1.643,'Jade',.57),(.109,1.145,'Navy',.40)]:
        box(k,.779,y,z,.018,.032,.061,.003,rx=tilt)
    for y,k in ((-.17,'Jade'),(.041,'Bottle'),(.218,'Honey')):
        vase(k,.54,y,1.831,.79,1)

    # Sink under window. Local x projects into the room, local y runs to the stove.
    place('Sink',7.35,6.08,-P)
    block('Sink and dishwasher',9.107,5.75,3.126,.66,.9)
    lower(.204,.918,2)
    lower(2.49,3.946,3)
    upper(2.212,3.95,4)
    for y0,y1 in ((.918,.991),(1.749,2.49)):
        box('Counter',.314,(y0+y1)/2,.875,.626,y1-y0,.05,.004)
    for x,w in ((.074,.146),(.588,.078)):
        box('Counter',x,1.37,.875,w,.758,.05,.003)
    box('Mahogany',.287,1.37,.357,.57,.905,.667)
    box('Mahogany',.571,1.37,.76,.045,.905,.143)
    cupboards(.92,1.825,2,.119,.830)
    # Double steel bowl. Recessed basins, lips and strainers.
    for y in (1.187,1.553):
        box('Tin',.347,y,.72,.408,.365,.035,.016)
        for side in (-1,1):
            box('Tin',.347+side*.204,y,.822,.018,.37,.17,.008)
            box('Tin',.347,y+side*.177,.822,.407,.013,.17,.006)
        lathe('Cast',.341,y,.737,[(0,.044),(.003,.033)],20)
    for side in (-1,1):
        box('Tin',.347+side*.207,1.37,.905,.038,.793,.013,.005)
        box('Tin',.347,1.37+side*.373,.905,.417,.042,.013,.005)
        rod('Tin',(.087,1.37+side*.088,.9),(.087,1.37+side*.088,.963),.022)
    pts = [(.087,1.37,.901),(.087,1.37,1.076)]
    pts += [(.185-.098*cos(i*pi/12),1.37,1.076+.098*sin(i*pi/12)) for i in range(1,13)]
    for p,q in zip(pts,pts[1:]):
        rod('Tin',p,q,.014,N=8)
    # Dishwasher, draining rack with plates, mug, jar, toaster.
    box('Milk',.301,2.159,.474,.592,.636,.752,.006)
    box('Charcoal',.602,2.159,.767,.025,.638,.147,.008)
    lathe('Tin',.619,2.347,.77,[(0,.034),(.019,.032)],12,ry=P)
    box('Tin',.623,2.077,.765,.015,.183,.022)
    box('Milk',.273,2.072,.909,.398,.479,.018,.006)
    for i in range(8):
        y = 1.888+i*.052
        rod('Tin',(.11,y,.921),(.11,y,1.04),.004,N=6)
        rod('Tin',(.43,y,.921),(.43,y,1.04),.004,N=6)
        rod('Tin',(.11,y,1.04),(.43,y,1.04),.004,N=6)
        if i<5:
            plate('Enamel',.27,y+.045,1.032,.11,rx=P)
    mug('Berry',.485,2.408,.901)
    vase('Jade',.117,2.43,.901,.69,2)
    box('Enamel',.237,2.693,1.005,.231,.317,.203,.023)
    for i in (-1,1):
        box('Charcoal',.239+i*.045,2.69,1.108,.039,.249,.007)
    for yy in (2.982,3.130):
        lathe('Milk',.244,yy,.901,[(0,.065),(.165,.065),(.183,.058)],18)
        rod('Honey',(.244,yy,1.085),(.244,yy,1.106),.067)
    # Gathered valance across the window, lower pair of café curtains.
    rod('Brass',(.114,.508,2.246),(.114,2.232,2.246),.012)
    for center,span,top,drop,n in ((1.37,1.68,2.273,.233,100),(.751,.361,1.554,.523,25),(1.989,.361,1.554,.523,25)):
        verts=[]
        for i in range(n+1):
            y = center+span*(i/n-.5)
            x = .123+.026*sin(68*y)
            verts.extend([(x,y,top-drop+.013*cos(68*y)), (x,y,top)])
        geo('Woven',verts,[(i,i+2,i+3,i+1) for i in range(0,n*2,2)],smooth=True)

    # Narrow mobile island with cutting board inset and bowl of fruit.
    place('Island',9.062,3.872)
    block('Kitchen island',9.062,3.872,1.516,.698,.907)
    for i in (-1,1):
        for j in (-1,1):
            box('Edging',i*.66,j*.261,.46,.056,.056,.824,.007)
            rod('Charcoal',(i*.66,j*.261-.024,.044),(i*.66,j*.261+.024,.044),.044,N=12)
        box('Milk',0,0,.393+i*.233,1.36,.562,.051,.005)
        for a in range(3):
            x=(a-1)*.434
            box('Edging',x,.279*i,.744,.423,.04,.172,.003)
            rod('Brass',(x,.291*i,.76),(x,.334*i,.76),.018,N=10)
        rod('Oak',(i*.70,-.218,.759),(i*.70,.218,.759),.023)
        for y in (-.208,.208):
            box('Milk',i*.687,y,.756,.108,.053,.082,.008)
    box('Milk',0,0,.736,1.33,.53,.203)
    box('Pecan',0,0,.868,1.447,.659,.068,.011)
    box('Walnut',-.324,0,.905,.573,.493,.012,.005)
    lathe('Sage',.293,.034,.903,[(0,.083),(.016,.09),(.143,.201),(.149,.205),(.157,.193),(.042,.095)],32)
    for i in range(11):
        a = i*2*pi/7 if i<7 else (i-7)*P+.34
        r = .126 if i<7 else .071
        x,y,z = .293+r*cos(a),.034+r*sin(a),1.045 if i<7 else 1.117
        lathe(('Berry','Honey','Sage','Berry')[i%4],x,y,z,
              [(-.041,.019),(-.029,.035),(.009,.049),(.034,.042),(.044,.018)],12)
        rod('Walnut',(x,y,z+.04),(x+.009,y,z+.056),.003,N=5)

    # Breakfast counter and its framed pass-through, behind the stools.
    place('Counter')
    block('Breakfast bar',7.32,3.94,.608,4.28,1.13)
    box('Eggshell',7.32,3.94,.521,.401,4.28,1.042)
    box('Walnut',7.109,3.94,.059,.03,4.28,.10,.003)
    box('Counter',7.273,4.043,1.079,.605,3.868,.067,.012)
    box('Eggshell',7.32,3.94,2.549,.421,4.28,.442)
    for y,d in ((2.10,.60),(5.925,.31)):
        box('Eggshell',7.32,y,1.386,.42,d,2.77)
    box('Walnut',7.164,4.084,2.319,.308,3.372,.031)
    # Three plates shown from the hallway in S4E6. Mount against the hall return.
    for i,k in enumerate(('Jade','Honey','Clay')):
        z=1.28+.349*i
        plate('Milk',7.32,1.623,z,.14,rx=P)
        plate(k,7.32,1.598,z,.089,rx=P)
        plate('Milk',7.32,1.578,z,.058,rx=P)
    # Phone dock, buttons, handset, ceramic jug and papers.
    box('Enamel',7.16,2.654,1.151,.214,.303,.072,.021)
    for i in range(3):
        for j in range(4):
            box('Grout',7.10+.031*j,2.68+i*.028,1.192,.02,.018,.013,.002)
    box('Milk',7.155,2.578,1.222,.278,.068,.039,.016)
    for s in (-1,1):
        box('Milk',7.155+s*.105,2.578,1.205,.07,.084,.049,.015)
    lathe('Navy',7.477,2.539,1.113,[(0,.064),(.18,.064),(.211,.04),(.263,.036),(.282,.048)],18)
    for i in range(9):
        z=1.119+.018*i
        rod(('Milk','Berry','Honey')[i%3],(7.477,2.539,z),(7.477,2.539,z+.016),.065,N=18)
    plate('Jade',7.306,3.074,1.113,.151)
    for i in range(3):
        box('Enamel',7.21,3.536,1.115+.003*i,.302,.219,.003,a=.136*i)
    mug('Sage',7.136,3.839,1.113)
    basket(7.30,4.59,1.113,.186,.235,.082)
    lathe('Dusk',7.246,5.124,1.113,[(0,.108),(.076,.124),(.088,.125),(.096,.115),(.099,.018),(.112,.016)],20)
    # Two tall slat chairs with woven panels and foot rails.
    for i,y in enumerate((3.107,4.213)):
        x=6.639+i*.061
        place('Stool',x,y,i*.061-.045)
        block('High chair '+str(i+1),x,y,.54,.51,1.347)
        for s in (-1,1):
            for t in (-1,1):
                h = 1.34 if s<0 else .7
                box('Pecan',s*.203,t*.211,h*.5,.046,.048,h,.005)
            box('Pecan',0,s*.211,.226,.414,.034,.036)
            box('Pecan',s*.203,0,.261,.034,.412,.038)
        box('Pecan',0,0,.69,.474,.472,.059,.009)
        box('TealWeave',0,0,.734,.449,.449,.057,.024)
        box('Pecan',-.201,0,1.065,.047,.438,.46,.005)
        box('Pecan',-.201,0,1.321,.048,.29,.061,.007)
        box('TealWeave',-.201,0,1.06,.068,.381,.304,.007)
        for s in (-1,1):
            for j,k in enumerate(('Dusk','Berry','Milk')):
                u=s*(.166-j*.019)
                box(k,-.201,u,1.061,.070,.015,.294)
                box(k,0,u,.764,.41,.014,.003)
        for side in (-1,1):
            for sign in (-1,1):
                box('Navy',-.201,side*.039,1.06+sign*.055,.071,.026,.153,rx=.594*side*sign)

    # The striped backrest, table lamp and frame visible behind the bar in Open House.
    place('Den',4.982,5.371)
    block('Striped sofa',4.982,5.371,2.068,.92,.935)
    box('Cocoa',0,.015,.238,2.054,.819,.316,.085)
    for side in (-1,1):
        box('Cocoa',side*.934,0,.491,.223,.863,.414,.091)
        box('Sand',side*.418,-.137,.408,.831,.582,.153,.06)
        box('Cocoa',side*.417,.25,.678,.825,.292,.568,.124,rx=-.126)
    # Fitted cover follows the upholstered back, preserving the striped silhouette.
    seam = [(.060,.546),(.071,.787),(.108,.904),(.147,.958),(.201,.981),
            (.300,.982),(.386,.941),(.428,.824),(.439,.583)]
    x = -.836
    for i in range(18):
        w = 1.672/18
        verts=[(xx,y,z) for y,z in seam for xx in (x,x+w)]
        geo(('Dusk','Cotton','TealWeave','Sage','Honey','Berry')[i%6],verts,
            [(j,j+1,j+3,j+2) for j in range(0,len(verts)-2,2)],smooth=True)
        x += w
    place('SideTable',3.551,5.272)
    block('Den side table',3.551,5.272,.621,.538,.61)
    for i in (-1,1):
        for j in (-1,1):
            rod('Oak',(i*.249,j*.222,0),(i*.249,j*.222,.557),.021,.028,8)
    box('Oak',0,0,.579,.606,.54,.051,.011)
    lamp(.065,.092,.606,.941)
    box('Cast',-.108,-.163,.706,.23,.021,.185,.005,rx=-.135)
    box('Milk',-.108,-.179,.706,.194,.013,.150,rx=-.135)
    group('Envelope')


def tv():
    """Cabinet and 4:3 curved tube in the corner opposite the couch, S5E3."""
    group('Television',(-2.362,-3.263,0),.737)
    block('Television',-2.362,-3.263,1.048,1.12,1.41)
    box('Walnut',0,0,.264,.549,.994,.486,.009)
    box('Oak',0,0,.514,.571,1.016,.052,.008)
    for side in (-1,1):
        box('Mahogany',.278,side*.241,.255,.029,.463,.38,.006)
        box('Walnut',.296,side*.241,.255,.018,.416,.326,.005)
    box('Charcoal',-.012,0,.899,.496,.924,.718,.034)
    box('Burnt',.222,0,.913,.081,.773,.584,.038)
    for side in (-1,1):
        box('Cast',.237,side*.424,.902,.045,.067,.629,.011)
        for j in range(8):
            box('Charcoal',.263,side*.424,.712+.044*j,.009,.044,.023)
    mat('CRT', '21272a', .145, .14)
    v=[]; f=[]
    for i in range(11):
        for j in range(13):
            y,z=j/6-1,i/5-1
            v.append((.296-.016*(y*y+z*z),y*.355*(1-.025*z*z),.915+z*.259*(1-.038*y*y)))
            if i and j:
                a=len(v)-1
                f.append((a-14,a-13,a,a-1))
    geo('CRT',v,f,smooth=True)
    group('Envelope')
