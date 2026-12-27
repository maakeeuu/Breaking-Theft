"""Original reference-specific furniture. Local +Y is the facing direction of a seat."""
def shaker(px,py,pepper=False,z=.751):
    ma='Pepper' if pepper else 'Cotton'
    profile(ma,px,py,[(z,.024,.024),(z+.006,.029,.029),(z+.080,.026,.026),(z+.104,.018,.018)],10)
    profile('Steel',px,py,[(z+.101,.021,.021),(z+.109,.023,.023),(z+.124,.020,.020),(z+.127,.012,.012)],14)
    for sx,sy in ((0,0),(.008,0),(-.004,.006),(-.004,-.006)):
        profile('Black',px+sx,py+sy,[(z+.126,.0014,.0014),(z+.1277,.0014,.0014)],5)
def table(n,x,y,a=0,w=.80,d=.80,cond=True):
    group('Dining furniture__Table_'+n);move(x,y,F,a)
    # Light ash melamine top with rounded bullnose lip, putty-coloured span pedestal, inset feet.
    rrect('OakEdge',0,0,.718,w,d,.039,.037,.007);rrect('Oak',0,0,.737,w-.009,d-.009,.018,.031,.004)
    rrect('Ivory',0,0,.071,.11,min(.57,d*.69),.078,.021,.010);rrect('Ivory',0,0,.077,min(.61,w*.74),.11,.081,.017,.007)
    for xx,yy in ((-.225,0),(.225,0),(0,-.224),(0,.224)):profile('Black',xx,yy,[(.003,.027,.027),(.046,.025,.025)],10)
    rrect('Ivory',0,0,.384,.078,.099,.621,.009,.005);rrect('Kick',0,0,.683,.30,.29,.033,.016,.004)
    col('DIN_TableTop_'+n,0,0,.725,w,d,.048);col('DIN_TablePost_'+n,0,0,.365,.105,.106,.70)
    if cond:shaker(.07,d*.34,False,.746);shaker(-.006,d*.34,True,.746)
def spindle(n,x,y,a=0):
    group('Dining furniture__Windsor_'+n);move(x,y,F,a)
    # Scoop follows a shallow elliptical saddle; rear is narrower than front.
    slices=[(-.213,.154),(-.199,.181),(-.165,.201),(-.105,.206),(-.015,.207),(.09,.214),(.151,.215),(.192,.201),(.204,.180)]
    top=[];bot=[]
    for yy,ww in slices:
        for i in range(7):
            k=(i-3)/3;dip=(1-k*k)*.012*max(0,1-((yy+.025)/.23)**2)
            top.append((k*ww,yy,.461-dip+.003*abs(k)))
            bot.append((k*ww*.993,yy*.994,.422))
    v=top+bot;L=len(top);fa=[]
    for j in range(len(slices)-1):
        for i in range(6):
            o=j*7+i;fa.append((o,o+1,o+8,o+7));fa.append((L+o+7,L+o+8,L+o+1,L+o))
    edge=[*range(7),*[j*7+6 for j in range(1,len(slices))],*[len(top)-1-i for i in range(1,7)],*[j*7 for j in reversed(range(1,len(slices)-1))]]
    fa+= [(edge[(i+1)%len(edge)],edge[i],L+edge[i],L+edge[(i+1)%len(edge)]) for i in range(len(edge))]
    mesh('Oak',v,fa,True)
    # Splayed, gently turned legs and H-stretcher; a curved continuous back hoop rather than rectangular bars.
    for sx in (-1,1):
        for sy in (-1,1):
            rod('OakEdge',[(sx*.181,sy*.195,.007),(sx*.177,sy*.190,.034),(sx*.169,sy*.173,.126),(sx*.142,sy*.145,.29),(sx*.136,sy*.140,.415),(sx*.133,sy*.137,.441)],[.010,.012,.015,.017,.018,.018],9)
        rod('OakEdge',[(sx*.165,-.169,.177),(sx*.155,0,.157),(sx*.165,.169,.177)],[.011,.013,.011],8)
    rod('OakEdge',[(-.159,0,.157),(0,0,.154),(.159,0,.157)],[.011,.012,.011],8)
    pts=[(-.181,-.145,.446),(-.188,-.161,.574),(-.197,-.178,.690)]
    for j in range(17):
        t=pi-j*pi/16;pts.append((.201*cos(t),-.198-.035*sin(t),.714+.216*sin(t)))
    pts.extend([(.197,-.178,.690),(.188,-.161,.574),(.181,-.145,.446)])
    rod('Oak',pts,.017,10)
    for k in range(-2,3):
        xx=k*.063;h=.714+.197*math.sqrt(max(0,1-(xx/.204)**2))
        rod('OakEdge',[(xx*.87,-.157,.444),(xx*.96,-.177,.59),(xx*1.03,-.208,h-.045),(xx*1.04,-.22,h)],[.009,.011,.010,.008],8)
    col('SEAT_'+n,0,0,.225,.407,.387,.45);col('DIN_Back_'+n,0,-.183,.683,.388,.058,.452)
    mark('SEAT_'+n,0,-.008,.45);mark('FACE_'+n,0,.312,.45)
def booth(n,x,y,a=0):
    group('Dining furniture__Banquette_'+n);move(x,y,F,a)
    # Section from Mandala image: vertically stacked red/blue/red horizontal bolsters, blue cushion, shaped lacquered end caps.
    width=1.19
    for xx in (-.484,.484):
        for yy in (-.163,.147):rrect('Ivory',xx,yy,.202,.058,.070,.395,.009,.004)
    rrect('Kick',0,-.02,.377,1.10,.408,.075,.026,.006)
    rrect('VinylBlue',0,.001,.439,1.133,.463,.112,.053,.025)
    rrect('OakEdge',0,-.223,.696,1.153,.070,.584,.018,.009)
    # Soft roll profile explicitly slants forward as it descends; length follows bench width.
    for j,mat in enumerate(('VinylRed','VinylBlue','VinylRed')):
        zz=.535+.138*j; yy=-.168-.018*j
        p=[(-.575,.076,.065),(-.561,.083,.073),(-.531,.086,.074),(.531,.086,.074),(.561,.083,.073),(.575,.076,.065)];vs=[]
        for xx,ry,rz in p:
            for i in range(16):
                q=2*pi*i/16;sign=lambda t: 1 if t>=0 else -1
                vs.append((xx,yy+ry*sign(cos(q))*abs(cos(q))**.60,zz+rz*sign(sin(q))*abs(sin(q))**.60))
        fs=[(j*16+i,j*16+(i+1)%16,(j+1)*16+(i+1)%16,(j+1)*16+i) for j in range(len(p)-1) for i in range(16)]
        mesh(mat,vs,fs+[tuple(reversed(range(16))),tuple(range((len(p)-1)*16,len(p)*16))],[True]*len(fs)+[False,False])
        rod(mat, [(-.548,yy+.050,zz-.060),(.548,yy+.050,zz-.060)],.0037,6)
    rrect('Oak',0,-.224,.915,1.207,.109,.045,.02,.008)
    # Open L-shaped return panel: no solid blockage beneath the seat.
    yz=[(-.277,.372),(.198,.372),(.244,.388),(.251,.418),(.24,.455),(.211,.469),(-.112,.469),(-.139,.485),(-.153,.514),(-.168,.864),(-.180,.911),(-.198,.927),(-.238,.932),(-.266,.911),(-.277,.876)]
    for side in (-1,1):
        xx=side*.586;t=.030
        polyprism('Oak',[(xx-t/2,yy,zz) for yy,zz in yz],[(xx+t/2,yy,zz) for yy,zz in yz])
    col('SEAT_'+n,0,.004,.245,width,.449,.49)
    col('DIN_Back_'+n,0,-.21,.694,width,.105,.463)
    mark('SEAT_'+n,0,0,.492);mark('FACE_'+n,0,.32,.492)
def privacy(n,x,y,L,a,ht=1.24):
    group('Dining architecture__Divider_'+n);move(x,y,F,a)
    rrect('Kick',0,0,.066,L,.143,.132,.007,.002)
    rrect('BlueWall',0,0,(ht+.13)/2,L,.139,ht-.13,.008,.0015)
    rrect('RedCap',0,0,ht+.014,L+.036,.176,.031,.018,.004);col('DIN_Divider_'+n,0,0,ht/2,L,.147,ht+.03)
def pendant(n,x,y,zceil=C):
    group('Practical fixtures__Pendant_'+n);move(x,y,0)
    zh=2.14 # underside; original dome cord is dainty (~0.6m)
    profile('RedEnamel',0,0,[(zceil-.03,.041,.041),(zceil-.013,.054,.054),(zceil,.055,.055)],18)
    rod('Ivory',[(0,0,zh+.17),(0,0,zceil-.025)],.0029,7)
    profile('RedEnamel',0,0,[(zh,.218,.218),(zh+.009,.224,.224),(zh+.037,.208,.208),(zh+.060,.176,.176),(zh+.085,.125,.125),(zh+.092,.071,.071),(zh+.119,.040,.040),(zh+.180,.035,.035)],36)
    profile('WarmLamp',0,0,[(zh-.002,.208,.208),(zh+.003,.215,.215)],32)
    mark('LAMP_DIN_Pendant_'+n,0,0,zh-.032)
def fan(n,x,y):
    group('Practical fixtures__Fan_'+n);move(x,y,0);base=C
    profile('Ivory',0,0,[(base-.065,.049,.049),(base-.045,.105,.105),(base-.012,.116,.116)],22)
    rod('Steel',[(0,0,base-.175),(0,0,base-.045)],.015,10)
    profile('Tan',0,0,[(base-.265,.069,.069),(base-.253,.123,.123),(base-.226,.143,.143),(base-.174,.134,.134),(base-.159,.076,.076)],24)
    for j in range(5):
        a=j*2*pi/5+.3
        def rot(v):return (v[0]*cos(a)-v[1]*sin(a),v[0]*sin(a)+v[1]*cos(a),v[2])
        xy=[(.105,-.027),(.171,-.051),(.232,-.078),(.527,-.090),(.569,-.066),(.570,.010),(.538,.041),(.217,.058),(.158,.021),(.106,.017)]
        p=[rot((xx,yy,base-.245+yy*.10)) for xx,yy in xy]
        polyprism('OakEdge',p,[(px,py,pz+.014) for px,py,pz in p])
        rod('Tan',[rot((.104,0,base-.238)),rot((.217,0,base-.235))],.012,8)
    rod('Steel',[(.061,0,base-.246),(.066,0,base-.391)],.0025,6)
def park_chairs():
    # Nominal x and y. First two tables are deliberately joined under the near overhead shot.
    for n,x,y,angle,w,d in [('01',-3.63,-1.77,0,.86,1.00),('02',-2.775,-1.77,0,.86,1.00),('03',1.64,-2.16,.0,.80,1.00),('04',-3.38,.21,0,.81,.94),('05',2.24,2.96,0,.89,.98)]:
        table(n,x,y,angle,w,d,cond=n not in ('02','04'))
        for i,di in enumerate((-1,1)):
            off=((int(n)+i)%3-1)*.040
            spindle('DIN'+n+str(i),x+off,y+di*(d/2+.24), (pi if di>0 else 0)+off*.95)
    # Two opposed pairs in the central bay; the doorway to the left runs along x=-5.87,
    # customer path central x=.10 or east x=4.0, unrestricted at counter.
    for tag,cx,cy,angle in [('A',-3.87,2.68,pi/2),('B',-.95,2.68,pi/2),('C',6.39,-1.56,0),('D',6.39,.97,0),('E',6.39,3.54,0)]:
        table('B'+tag,cx,cy,angle,1.13,.68,True)
        for j,di in enumerate((-1,1)):
            shift=.705*di
            booth('DINB'+tag+str(j),cx-shift*sin(angle),cy+shift*cos(angle),angle+(pi if di>0 else 0))
    privacy('Bridge',-2.35,3.37,5.30,0,1.24)
    privacy('ReturnWest',-5.01,2.73,1.39,pi/2,1.24)
    privacy('ReturnEast',.31,2.75,1.36,pi/2,1.24)
    # The right-hand blue screen alongside a window booth is intentionally short, not a continuous wall.
    privacy('EndBooth',6.39,4.52,1.36,0,1.04)

