"""Cabin furniture, shaped bolsters, gauges and controls seen through the glazing."""
from press import *

def front_seat(g,p,wide,trim,lod,low=False):
    # Horizontal sections run from the seat pan to the shoulder. The centres of
    # the outer two rows project forward to support a seated shoulder.
    w=.258 if wide else .241
    profile=[(-.112,.94,-.111,.079),(.027,1,-.116,.081),(.168,.978,-.162,.078),(.382,.943,-.201,.071),
             (.457,.884,-.206,.061),(.493,.786,-.206,.055),(.505,.65,-.207,.042)]
    if lod:profile=[profile[k]for k in (0,2,4,6)]
    if low:profile=[(h*.82,x,y,z)for h,x,y,z in profile]
    def row(h,x,y,z):
        ps=[(-.92,-.91),(-.725,-1.05),(.725,-1.05),(.92,-.91),(1,-.55),(1,.65),(.93,1.15),(.751,1.49),
            (.63,1.321),(.54,.882),(.376,.722),(-.376,.722),(-.54,.882),(-.63,1.321),(-.751,1.49),(-.93,1.15),(-1,.65),(-1,-.55)]
        if lod:ps=ps[::2]
        return [p+V((w*u*x,y+z*v,h))for u,v in ps]
    rings=[row(*kv)for kv in profile]
    g.shell(trim,rings)
    if not lod:
        g.grid('Fabric',[[p+Y*.0025 for p in r[9:13]]for r in rings[1:-1]])
        for i in (7,9,12,14):line(g,'Cabin',[r[i]+Y*.002 for r in rings[1:]],.0033)
        for k in range(1,5):
            a=mix(rings[2][9],rings[3][9],k*.184)
            b=mix(rings[2][12],rings[3][12],k*.184)
            line(g,'Cabin',[a,(a+b)*.5-Y*.012,b],.0018)
        g.block(trim,p+V((0,.15,-.088)),(w*2,.478,.139),.056,segments=3)
        for d in (-1,1):
            g.oval(trim,p+V((d*.181,.135,-.017)),(.054,.225,.054),12,7)
    anchor=p+V((0,-.214,profile[-1][0]))
    for d in (-1,1):g.rod(NICKEL,anchor+X*(d*.068)-Z*.016,anchor+X*(d*.068)+Z*.085,.009,6)
    neck=anchor+V((0,-.001,.145))
    if lod:
        g.block(trim,neck,(.248,.137,.166),.055,segments=1)
    else:
        # Rounded head restraint with a seam in the panel return.
        shape=corners(-.135,.135,-.094,.091,.058,4)
        loops=[[neck+V((x*scale,y-.077*h,h*scale))for x,h in shape]
               for y,scale in ((-.086,.47),(-.074,.796),(-.049,.976),(.014,1),(.055,.949),(.081,.748))]
        g.shell(trim,loops,flip=True)
        line(g,'Cabin',loops[3],.0025,True)

def steering(g,p,wide,c):
    hub=p+V((0,.395,.262))
    u=X;v=V((0,.269,.963)).normalized()
    n=u.cross(v)
    r=.179 if wide else .169
    rim=[hub+(u*x+v*y)*r for x,y in circle(38)]
    g.path(RUBBER,rim,.018,10,True)
    g.rod(RUBBER,hub,hub-n*.222,.052,16,.061)
    g.block(RUBBER,hub,(.161,.076,.129),.036,(-15,0,0),3)
    g.rod(CHROME,hub+n*.036,hub+n*.043,.023,16)
    g.rod('Rotor',hub+n*.043,hub+n*.045,.019,16)
    for x,z in ((1,.13),(-1,.13),(-.261,-.95),(.261,-.95)):
        start=hub+u*x*.038+v*z*.034
        end=hub+u*x*r+v*z*r
        g.beam(RUBBER,start,end,.046,.039,n)
        g.beam(NICKEL,start+n*.022,end+n*.013,.023,.009,n)
    for d in (1,-1):
        a=hub+X*d*.054-n*.084
        b=a+X*.171*d+Z*.064
        g.rod(RUBBER,a,b,.008,7)
        g.rod(DARK,b-X*d*.047,b,.014,9,.017)
        for j in range(3):g.block(DARK,hub+n*.028+X*d*(.083+j*.014)+Z*.014,(.012,.013,.017),.003)
    # Binnacle, tachometer, speedometer and fuel dial.
    dash=p+V((0,.576,.322))
    for j in (-1,0,1):
        q=dash+X*.107*j-Y*.037
        r=.064 if not j else .041
        g.rod(RUBBER,q-Y*.001,q+Y*.05,r+.007,20)
        g.rod(NICKEL,q-Y*.006,q,r,24)
        g.rod(DARK,q-Y*.009,q-Y*.005,r*.921,24)
        g.rod('Marker',q-Y*.013,q-Y*.013+r*V((-.731,0,.389)),.0025,6)
        for k in range(11):
            a=pi*(k*.13-.15)
            d=V((cos(a),0,sin(a)))
            g.rod(NICKEL,q-Y*.011+d*r*.724,q-Y*.011+d*r*.87,.0014,4)

def cabin(b,g):
    c=b.c
    p=V(c.seat)
    seat_h=p.z
    trim='Cabin' if c in (sedan,suv,van) else 'Belt'
    if g.lod==2:return
    g.block(DARK,(0,p.y-.378,c.sill+.064),(b.w*1.786,2.638,.092),.03)
    a,r,f,z=c.glass
    dash_y=p.y+.59
    dash_h=min(seat_h+.356,b.belt(dash_y)-.013)
    # The base of the screen and upper dash share the cowl width.
    sections=steps(nt(g,24,12,5),-1,1)
    def surface(u,dy,dz):
        return V((u*(b.w-.09),dash_y+dy-.039*u*u,dash_h+dz-.027*u*u))
    faces=[[surface(u,j,k)for u in sections]for j,k in ((-.03,-.25),(-.055,-.113),(-.03,-.026),(.008,-.002),(.062,.011),(z-dash_y,-.009),(z-dash_y,-.256))]
    g.grid(RUBBER,faces)
    g.face(RUBBER,[f[0]for f in faces]);g.face(RUBBER,[f[-1]for f in faces])
    g.block(trim,(0,dash_y-.03,dash_h-.151),(.376,.14,.322),.054)
    g.block(DARK,(0,dash_y-.105,dash_h-.118),(.271,.041,.134),.018)
    g.oval(RUBBER,(p.x,dash_y+.079,dash_h-.008),(.232,.194,.083),20,8)
    for sign in (-1,1):
        front_seat(g,V((-sign*p.x,p.y,seat_h)),b.truck,trim,g.lod)
        if c is not pickup:
            row_y=p.y-(.849 if b.car else .959)
            q=V((sign*.393,row_y,seat_h-.029))
            front_seat(g,q,False,trim,1,True)
            if b.slab:front_seat(g,q-Y*.745,False,trim,1,True)
        if b.car and sign>0:
            g.block(trim,(0,a+.272,b.belt(a)-.093),(b.w*1.681,.64,.121),.051)
        if g.lod:continue
        # Molded door panels with a padded inset, speaker and pull.
        for j,((back,_),(front,_))in enumerate(zip(c.doors,c.doors[1:])):
            ys=steps(14,back+.034,front-.062)
            profiles=[(-.037,-.031),(-.054,-.074),(-.117,-.092),(-.214,-.089),(-.251,-.138),(-.283,-.132),(-.383,-.088)]
            ps=[[b.flank(sign,y,b.belt(y)+h,dx) for y in ys]for h,dx in profiles]
            g.grid(trim,ps,flip=sign<0)
            line(g,'Wood' if c in (suv,sedan) else 'Rotor',ps[2],.013)
            c0=ps[2][-4]-X*sign*.013-Z*.053
            g.rod(NICKEL,c0,c0-Y*.122,.012,8)
            g.rod(RUBBER,c0-Z*.083,c0-Z*.086-Y*.196,.027,10)
    if c is pickup:
        g.block(trim,(0,-.474,seat_h+.104),(1.651,.169,.539),.063)
        for x in (-.454,.454):g.block(trim,(x,-.486,seat_h+.494),(.256,.146,.204),.05)
    if g.lod:return
    steering(g,p,b.truck,c)
    # Top of centre console, stack, mats, selector and rear view mirror.
    line(g,NICKEL,[surface(u,-.051,-.072)for u in sections],.007)
    for u in (-.87,-.105,.105,.87):
        q=surface(u,-.043,-.063)
        g.block(NICKEL,q,(.126,.034,.075),.012)
        for j in range(5):g.beam(DARK,q+V((-.054,-.022,j*.012-.024)),q+V((.054,-.022,j*.012-.024)),.011,.008)
    for x in (-.083,0,.083):
        q=V((x,dash_y-.128,dash_h-.218))
        g.rod(CHROME,q,q+Y*.033,.028,12)
        g.rod('Rotor',q-Y*.007,q,.024,12)
    g.block(RUBBER,(0,p.y+.262,p.z-.043),(.251,.693,.237),.036)
    g.block(trim,(0,p.y+.038,p.z+.079),(.241,.337,.139),.034)
    g.block(NICKEL,(0,p.y+.382,p.z+.062),(.157,.258,.055),.026)
    g.rod(CHROME,(0,p.y+.364,p.z+.083),(0,p.y+.355,p.z+.215),.013,10)
    g.oval(RUBBER,(0,p.y+.355,p.z+.209),(.03,.046,.04),12,7)
    mirror=b.roof(mix(f,z,.216),0,-.109)
    g.rod(RUBBER,b.roof(mix(f,z,.20),0,-.009),mirror,.011,9)
    g.block(RUBBER,mirror,(.249,.041,.076),.019)
    g.block(CHROME,mirror-Y*.022,(.232,.008,.063),.004)
    for s in (-1,1):
        q=b.roof(f-.124,s*.498,-.089)
        g.block('Fabric',q,(.309,.119,.022),.01,(0,s*9,0))
    # Shoulder belt starts below the pillar and conforms to the seated torso.
    y0=c.windows[-1][0]-.042
    h=min(p.z+.541,b.pillar(-1,y0,.847).z)
    ps=[V((-b.w+.201,y0,h)),p+V((-.161,-.026,.524)),p+V((-.129,.141,.466)),p+V((.093,.165,.149)),p+V((.176,.031,.018))]
    band(g,RUBBER,[v+X*.022 for v in ps],[v-X*.022 for v in ps])
