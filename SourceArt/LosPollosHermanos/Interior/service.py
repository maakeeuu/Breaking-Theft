"""Two period wedge tills with cashier-side keys and customer displays; pass shelf, service trays, fountain station."""
def register(n,x,y):
    group('Dining counter__Register_'+n);move(x,y,F)
    rrect('Keys',0,0,.976,.585,.435,.137,.026,.008);rrect('Black',0,.213,.976,.530,.009,.070,.004,.001);rrect('Steel',0,.219,.973,.148,.014,.013,.004,.002)
    # Low rear keypad end slopes away from taller customer-facing display. No modern flat-screen terminal.
    contour=[(-.187,1.044),(.184,1.044),(.184,1.086),(.045,1.157),(-.045,1.259),(-.178,1.263)]
    polyprism('Ivory',[(-.245,yy,zz) for yy,zz in contour],[(.245,yy,zz) for yy,zz in contour])
    rrect('Black',.045,-.181,1.213,.232,.014,.068,.005,.002)
    rrect('Screen',.045,-.190,1.215,.201,.006,.045,.002,.001)
    for k in range(7):
        xx=.003+k*.019;box('Keys',xx,-.193,1.216,.0022,.002,.013)
        if k%3:box('Keys',xx+.004,-.193,1.223,.01,.002,.002)
    for i in range(6):
        for j in range(4):
            xx=-.049+i*.038;yy=.03+j*.038;zz=1.168-.49*(yy-.029)
            rrect('Keys' if (i+j)%7 else 'RedCap',xx,yy,zz,.031,.029,.012,.003,.0015)
    # Printer slit, projecting folded thermal paper; drawer lock and function keys.
    rrect('Black',-.153,-.012,1.218,.108,.022,.015,.003,.0015)
    face('Paper',[(-.197,-.020,1.221),(-.111,-.020,1.221),(-.111,.007,1.237),(-.197,.007,1.237)])
    face('Paper',[(-.197,.007,1.237),(-.111,.007,1.237),(-.111,.032,1.231),(-.197,.032,1.231)])
    for k in range(5):box('Black',-.246,-.131+k*.018,1.099,.003,.009,.028)
    for i in range(3):box('Keys',-.15+i*.023,.122,1.129,.018,.024,.011)
def counter():
    group('Dining counter__Cabinetry');move(0,0,F)
    y=6.71;left=-5.85;right=3.63;w=right-left;cx=(right+left)/2
    # Lower blue facade and white tile frontage with diamond belt, segmented for long drawer/shelf openings on work side.
    rrect('Kick',cx,y,.045,w-.12,.747,.09,.009,.002)
    rrect('Ivory',cx,y-.328,.48,w,.112,.813,.008,.002)
    box('BackTile',cx,y-.388,.492,w-.027,.013,.775)
    box('RedCap',cx,y-.397,.669,w-.025,.009,.153)
    for j in range(54):
        xx=left+.099+j*(w-.2)/53
        face('BlueTile',[(xx-.081,y-.403,.669),(xx,y-.403,.599),(xx+.081,y-.403,.669),(xx,y-.403,.739)])
    rrect('RedCap',cx,y,.881,w+.033,.868,.039,.037,.006);rrect('Counter',cx,y,.908,w+.036,.871,.033,.036,.006)
    rrect('BlueWall',left+2.03,y-.455,.418,3.98,.110,.728,.023,.005)
    rrect('RedCap',left+2.03,y-.460,.79,4.028,.137,.049,.022,.006)
    for j in range(8):
        xx=left+.028+j*(w-.056)/7
        rrect('Ivory',xx,y+.019,.48,.032,.654,.81,.005,.0015)
    for zz in (.125,.493):
        rrect('Counter',cx,y+.041,zz,w-.065,.621,.038,.007,.002)
    for j in range(5):
        xx=left+1.65+j*1.50
        for k in range(3):rrect('AbsRed',xx,y+.057,.518+k*.018,.449,.295,.018,.021,.003)
    col('DIN_ServingCounter',cx,y,.464,w,.869,.927)
    # Existing photograph: two separate older tills with tills/drawers and a glass-sided warmer; cutlery and red service trays.
    register('L',-3.98,6.69);register('R',-.81,6.70)
    for xx in (-4.65,.18,2.77):standcard(xx,6.49)
    for i in range(4):
        move(1.40,6.67,F);group('Dining counter__Trays')
        tray(0,0,.932+i*.017)
    group('Dining counter__Warmer');move(2.46,6.8,F)
    rrect('Steel',0,0,.966,.715,.456,.082,.021,.004)
    for xx in (-.318,.318):
        for yy in (-.181,.181):rrect('Steel',xx,yy,1.249,.034,.037,.49,.004,.0015)
    for j in range(3):
        zz=1.031+j*.139;rrect('Black',0,0,zz,.641,.369,.021,.007,.003)
        for i in range(10):rod('Steel',[(-.274+i*.061,-.16,zz+.015),(-.274+i*.061,.16,zz+.015)],.004,6)
    rrect('Steel',0,0,1.485,.710,.449,.07,.017,.005)
    for j in range(3):
        for i in range(4):
            xx=-.203+i*.116; yy=.035 if j%2 else -.003
            profile('Food',xx,yy,[(1.063+j*.139,.044,.049),(1.073+j*.139,.051,.056),(1.095+j*.139,.048,.045),(1.112+j*.139,.028,.034)],9)
    # A thin upper cap sign and wheel/foot pad below each corner.
    contour=[(-.215,1.52),(-.129,1.697),(.115,1.697),(.214,1.52)]
    polyprism('BlueInk',[(-.338,yy,zz) for yy,zz in contour],[(.338,yy,zz) for yy,zz in contour])
    for xx in (-.285,.285):
        for yy in (-.167,.167):profile('Black',xx,yy,[(.925,.025,.025),(.943,.025,.025)],8)
def standcard(x,y):
    group('Dining counter__FoldedOfferCards');move(x,y,F)
    # Real folded tent shape with warm paper stock, not an unexplained floating panel.
    p=[(-.056,.927),(-.016,1.124),(.045,.927)]
    for j in range(2):
        (y0,z0),(y1,z1)=p[j:j+2]
        face('SodaLabel',[(-.086,y0,z0),(.086,y0,z0),(.086,y1,z1),(-.086,y1,z1)])
    for zz,w in [(1.039,.109),(1.015,.088),(.988,.112)]:
        yy=-.056+(zz-.927)*.040/.197-.0007
        box('BlueInk',0,yy,zz,w,.002,.004)
def tray(x,y,z):
    rrect('AbsRed',x,y,z+.004,.412,.303,.010,.030,.003)
    for s in (-1,1):
        rrect('AbsRed',x,y+s*.144,z+.010,.398,.014,.019,.005,.003)
        rrect('AbsRed',x+s*.199,y,z+.010,.013,.279,.019,.005,.003)
def fountain():
    move(1.55,9.0,F);group('Dining counter__FountainStation')
    rrect('Ivory',0,0,.499,1.61,.62,.855,.017,.004);rrect('Steel',0,0,.938,1.664,.657,.044,.020,.005)
    rrect('Black',0,.025,1.224,1.14,.522,.525,.031,.009);rrect('Steel',0,-.224,1.047,1.062,.159,.119,.021,.005)
    for k in range(18):box('Black',-.465+k*.054,-.259,1.110,.022,.135,.006)
    rrect('Black',0,.206,1.507,1.110,.151,.616,.025,.006)
    rrect('RedEnamel',0,.069,1.718,1.203,.401,.224,.029,.006)
    for k in range(6):
        xx=-.458+k*.182
        rrect(['RedCap','SodaLabel','BlueInk','MenuTeal','MenuOxblood','RedCap'][k],xx,-.135,1.714,.146,.008,.115,.003,.001)
        for u in (-.026,0,.027):box('Paper',xx+u,-.140,1.715,.020,.0019,.004)
        rrect('Black',xx,-.044,1.574,.086,.092,.057,.006,.0015)
        profile('Black',xx,-.056,[(1.508,.020,.020),(1.530,.027,.027),(1.577,.029,.029)],10)
        rod('Steel',[(xx,-.020,1.548),(xx,-.015,1.486),(xx,-.064,1.417)],.009,8)
    col('DIN_FountainCabinet',0,0,.469,1.61,.62,.936)
def meal():
    # One freshly served setup and one cup, not artificial litter on every table.
    group('Dining details__ServiceTrayAndCup');move(-2.01,6.61,F)
    tray(0,0,.927)
    # Custom folded paper liner: 9 edges, ends upturned as seen in the still.
    p=[(-.130,-.073,.946),(-.077,-.122,.950),(.010,-.105,.967),(.104,-.098,.962),(.159,-.037,.994),(.135,.070,.967),(.052,.105,.953),(-.021,.096,.982),(-.104,.094,.971)]
    mesh('Paper',[(.015,.005,.951)]+p,[(0,j+1,(j+1)%len(p)+1) for j in range(len(p))])
    # Thin red basket rim and basket apertures; chicken portions use irregular cross-sections, not yellow spheres.
    def oval(k,z,rx,ry):t=k*pi/12;return (rx*cos(t)+.032,ry*sin(t)+.017,z)
    rod('AbsRed',[oval(k,.984,.113,.081) for k in range(25)],.005,6)
    for k in range(0,24,2):rod('AbsRed',[oval(k,.951,.088,.061),oval(k+1,.983,.113,.081)],.003,6)
    for xx,yy,ang,rad in [(-.015,.035,.43,.042),(.060,.037,2.43,.037),(.095,-.017,.65,.031)]:
        vv=[];fa=[];N=10
        for l,(zz,rr) in enumerate([(0,.60),(.017,.99),(.038,1.05),(.051,.64),(.056,.25)]):
            for j in range(N):
                t=j*2*pi/N+ang;u=rad*rr*(1+.14*sin(j*3+l))
                vv.append((xx+u*cos(t)*1.17,yy+u*sin(t)*.77,.951+zz+.004*sin(j*2.7+l)))
        for l in range(4):
            for j in range(N):fa.append((l*N+j,l*N+(j+1)%N,(l+1)*N+(j+1)%N,(l+1)*N+j))
        mesh('Food',vv,fa+[tuple(reversed(range(N))),tuple(4*N+j for j in range(N))])
    cup(-.141,-.017,.944);group('Dining details__SingleCup');move(-3.64,-1.77,F);cup(-.211,.299,.746)
def cup(x,y,z):
    profile('Paper',x,y,[(z,.034,.034),(z+.006,.036,.036),(z+.145,.046,.046),(z+.151,.047,.047)],24)
    profile('Cotton',x,y,[(z+.149,.049,.049),(z+.154,.05,.05),(z+.158,.046,.046),(z+.162,.041,.041)],24)
    rod('Cotton',[(x+.010,y+.004,z+.161),(x+.018,y+.011,z+.232)],.0024,7)
    if 'CupBadge' in mats: 
        # Front partial wrap of period logo; no floating rectangular card.
        N=12;pts=[];fa=[];uv=[]
        for zz,r in ((z+.039,.039),(z+.117,.045)):
            for j in range(N+1):
                a=-pi/2+(j/N-.5)*1.79;pts.append((x+(r+.00065)*cos(a),y+(r+.00065)*sin(a),zz))
        for j in range(N):
            fa.append((j,j+1,j+N+2,j+N+1));uv.append([(j/N,0),((j+1)/N,0),((j+1)/N,1),(j/N,1)])
        mesh('CupBadge',pts,fa,True,uv)
def menu():
    # Reference shows seven tightly abutted menu panels, each with a dark bezel and gold inset,
    # above the back-wall pass in clear view of queue.
    group('Dining counter__IlluminatedMenu');move(0,0,0);menu_mat()
    wc=.753;H=.806;y=9.18;ctr=-2.73
    rrect('Black',ctr,y+.006,2.481,7*wc+.095,.171,H+.083,.016,.005)
    for j in range(7):
        x=ctr+(j-3)*wc
        rrect('MenuBlack',x,y-.085,2.483,wc-.005,.058,H+.02,.011,.003)
        v=[(x-wc*.478,y-.116,2.483-H*.488),(x+wc*.478,y-.116,2.483-H*.488),(x+wc*.478,y-.116,2.483+H*.488),(x-wc*.478,y-.116,2.483+H*.488)]
        face('Menu',v,[(j/7+.00032,.002),((j+1)/7-.00032,.002),((j+1)/7-.00032,.998),(j/7+.00032,.998)])
    mark('LAMP_DIN_MenuWash',ctr,y-.16,2.274)
def booth_details():
    # High chair storage: wood rails, oblique rear supports, safety strap, footrest.
    group('Dining details__WoodHighChair');move(.79,2.54,F,-pi*.43)
    for sx in (-1,1):
        rod('OakEdge',[(sx*.222,-.248,.009),(sx*.173,-.156,.551),(sx*.154,-.148,.854)],.019,8)
        rod('OakEdge',[(sx*.225,.244,.009),(sx*.165,.146,.538),(sx*.162,.120,.743)],.019,8)
        rod('Oak',[(sx*.161,-.145,.760),(sx*.162,.120,.743)],.020,8)
    rrect('Oak',0,-.014,.546,.349,.329,.037,.025,.004);rrect('Oak',0,-.143,.791,.327,.047,.121,.016,.003)
    rrect('OakEdge',0,.187,.246,.373,.102,.030,.014,.003)
    rod('Black',[(-.152,.113,.734),(0,.146,.682),(.152,.113,.734)],.009,6);col('DIN_HighChair',0,0,.412,.434,.453,.824)
    # Glass-fronted, red enamel mechanical capsule dispenser near the partition, as in overhead shot.
    group('Dining details__ConfectionVend');move(1.16,3.63,F)
    rrect('Black',0,0,.055,.492,.383,.082,.041,.007);rrect('AbsRed',0,0,.390,.455,.352,.594,.021,.006)
    rrect('Steel',0,0,.706,.469,.358,.048,.019,.004)
    for sx in (-1,1):
        for sy in (-1,1):rrect('Steel',sx*.204,sy*.153,.878,.021,.022,.309,.003,.001)
    rrect('Steel',0,0,1.047,.461,.355,.043,.018,.004);rrect('AbsRed',0,0,1.064,.414,.309,.016,.013,.003)
    rrect('Steel',0,-.181,.592,.091,.028,.106,.007,.001);rod('Black',[(-.030,-.202,.593),(.030,-.202,.593)],.007,7)
    # Subtle clear acrylic represented by an authored transparent sheet material, no duplicated white fill.
    for j in range(18):
        xx=-.154+(j%5)*.074+.014*sin(j);yy=-.103+((j//5)%3)*.089;zz=.742+.023*((j*7)%4)
        profile(['Tan','AbsRed','Ivory','VinylBlue'][j%4],xx,yy,[(zz,.012,.011),(zz+.008,.026,.024),(zz+.031,.027,.023),(zz+.047,.009,.009)],9)
    col('DIN_Vend',0,0,.528,.479,.377,1.056)
    # Small corner plant on tall divider: only same spot as the still, restrained foliage density.
    group('Dining details__PartitionPlant');move(.29,3.36,F)
    profile('RedCap',0,0,[(1.275,.057,.057),(1.409,.119,.119),(1.430,.123,.123)],16)
    for j in range(19):
        t=j*2.39996;rr=.10+.11*(sin(j*3.1)*.5+.5);lo=1.43;hi=1.51+.16*(.5+.5*cos(j*2.2))
        p=(cos(t)*rr,sin(t)*rr,hi);base=(.017*sin(j),.02*cos(j),lo);middle=(p[0]*.63,p[1]*.63,hi+.050)
        rod('Leaf2',[base,middle,p],[.004,.003,.0015],5)
        normal=(-sin(t)*.036,cos(t)*.036);x,y,z=p
        v=[middle,(x*.85+normal[0],y*.85+normal[1],z+.02),(x*1.29,y*1.29,z-.06),(x*.85-normal[0],y*.85-normal[1],z+.02),(x*.92,y*.92,z+.037)]
        mesh('Leaf' if j%3 else 'Leaf2',v+[(v[4][0],v[4][1],v[4][2]-.004)],[(0,1,4),(1,2,4),(2,3,4),(3,0,4),(5,1,0),(5,2,1),(5,3,2),(5,0,3)])

