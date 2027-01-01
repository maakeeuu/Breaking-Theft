"""Regional puzzle obstacles and safety hardware. Together with causeway.py."""
from causeway import *

def culverts(kit):
    g=Part();steel=Part();col=Part()
    # Socket-and-spigot pipes with chamfered rims, dark gasket, lifting eyes and
    # a real hollow bore. A collision ring follows the inside instead of sealing it.
    def pipe(c,r=.86,length=5.1):
        p=V(c)
        d=length*.5
        profile=[(-d,.902),(-d+.025,.931),(-d+.213,.931),(-d+.285,.86),
            (d-.218,.86),(d-.183,.832),(d-.156,.783),(d-.029,.783),(d,.749),
            (d,.679),(d-.045,.659),(-d+.285,.659),(-d+.25,.692),(-d+.228,.811),
            (-d+.04,.811),(-d,.848),(-d,.902)]
        profile=[(t,w*r/.86)for t,w in profile]
        lathe(g,['Cast']*(len(profile)-1),p,X,profile,42)
        shape=[(-d,r*.998),(d,r*.998),(d,.673*r/.86),(-d,.673*r/.86),(-d,r*.998)]
        lathe(col,['Cast']*4,p,X,shape,16)
        for t in (d-.136,d-.079):
            lathe(steel,['Tyre']*2,p,X,[(t-.015,.78*r/.86),(t,.804*r/.86),(t+.015,.78*r/.86)],32)
        for t in (-d*.6,d*.6):
            wire=[p+V((t+cos(a)*.075,0,r+.107*sin(a)-.018))for a in steps(9,0,pi)]
            steel.path('Tempered',wire,.011,7)
    for i in range(5):pipe((30.76+.064*sin(i),1.944*(i-2),.938))
    for i in range(4):pipe((30.81+.045*cos(i),1.944*(i-1.5),2.521))
    pipe((30.73,.02,4.075))
    for j in range(3):
        pipe((36.09,.106+1.79*(j-1),.869),.79,4.65)
    for x in (29.316,32.87,34.96,37.325):
        g.block('Sleepers',(x,0,.043),(.218,9.12 if x<34 else 4.85,.085),.011,segments=1)
        for s in (-1,1):
            y=(4.54 if x<34 else 2.463)*s
            g.block('Pine',(x,y,.235),(.28,.291,.408),.012,(s*27,0,0),1)
    # One continuous webbing loop follows the convex hull of all round sections.
    for x in (29.317,32.76):
        cross=[(-4.79,.086)]
        for cy,cz,r0,r1 in ((-3.888,.938,180,148.5),(-2.916,2.521,148.5,118),
                    (.02,4.075,118,62),(2.916,2.521,62,31.5),(3.888,.938,31.5,0)):
            cross.extend((cy+.877*cos(a),cz+.877*sin(a))for a in steps(8,radians(r0),radians(r1)))
        cross.append((4.79,.073))
        for a,b in zip(cross,cross[1:]):
            steel.beam('Yellow',(x,*a),(x,*b),.076,.016,Y)
        steel.block('Tempered',(x,-4.773,.812),(.122,.09,.241),.015)
    signage(steel,(28.06,-3.02,1.015),13,1.84,.865)
    for y in (-3.82,-2.22):
        steel.beam('Pine',(28.099,y,.003),(28.099,y,1.49),.079,.077)
        steel.block('Tyre',(28.11,y,.066),(.53,.307,.13),.04,segments=1)
    kit.box('S0_Notices',(28.09,-3.02,.985),(.155,1.891,.956))
    put(kit,'Cargo0',g,0,angle=31)
    put(kit,'Detail0',steel,0,angle=32)
    put(kit,'Collision_Cargo0',col,0,True)

def lowbed(kit):
    g=Part();f=Part();col=Part()
    centre=V((34.75,0,0))
    def axle(y):
        g.rod('Dark',(33.57,y,.459),(35.93,y,.459),.105,16)
        for s in (-1,1):
            for d in (.739,1.024):
                c=centre+X*d*s+Y*y+Z*.459
                lathe(g,['Tyre']*6,c,X,[(-.139,.301),(-.134,.413),(-.105,.461),(.105,.461),
                    (.135,.408),(.138,.301),(-.139,.301)],26)
                for k in (-.062,.062):
                    lathe(f,['Dark']*2,c,X,[(k-.012,.461),(k,.469),(k+.012,.461)],28)
            hub=centre+X*1.058*s+Y*y+Z*.459
            lathe(f,['Tempered','Galvanized','Dark','Galvanized','Tempered','Dark'],hub,X*s,
                [(-.119,.32),(.109,.313),(.125,.293),(.109,.275),(.049,.223),(.077,.151),(.135,.137)],28,True)
            for x,z in circle(8):
                p=hub+X*.069*s+Y*.172*x+Z*.172*z
                f.rod('Dark',p,p+X*s*.045,.026,6)
    for y in (-4.858,-3.804,3.804,4.858):axle(y)
    for s in (-1,1):
        x=34.75+1.213*s
        i_beam(g,'Oxide',(x,-6.085,1.068),(x,6.085,1.068),.141,.249)
        for y in np.arange(-5.89,6,.45):
            f.block('Enamel' if int(math.floor(y*2.222))%2 else 'Vermilion',(x+.079*s,y,1.074),(.015,.418,.072))
        for y in (-5.069,-2.615,-.01,2.615,5.069):
            f.block('CatEye',(x+.101*s,y,1.076),(.033,.098,.067),.012,segments=1)
        for y in (-5.479,5.479):
            g.block('Tyre',(x-.342*s,y,.61),(.656,.037,.692))
    g.block('Dark',(34.75,0,.891),(1.267,11.925,.391),.044,segments=1)
    kit.box('S1_Chassis',(34.75,0,1.001),(2.55,12.178,.41))
    for i in range(4):kit.box('S1_Bogie'+str(i),(34.75,(-4.858,-3.804,3.804,4.858)[i],.46),(2.33,.936,.92))
    for i in range(38):
        g.block('Pine',(34.75,(i-18.5)*.319,1.157),(2.281,.312,.126),.005,segments=1)
    for s in (-1,1):
        g.block('Oxide',(34.75,s*6.085,1.023),(2.571,.109,.347),.019,segments=1)
        for x in (-1.045,-.838,.838,1.045):
            f.rod('RedLight',(34.75+x,s*6.133,1.015),(34.75+x,s*6.163,1.015),.079,12)
    # Boards run along the grain. Flanges and empty arbor holes stay circular.
    for j,y in enumerate((-4.248,-1.416,1.416,4.248)):
        c=centre+Y*y+Z*2.561
        axis=X
        wire=('Tyre','Oxide','Dark','Tyre')[j]
        lathe(g,[wire]*2,c,X,[(-.849,.994),(.849,.994),(.849,.367)],44,True)
        for i in range(32):
            a=(i-15.5)*.051
            lathe(f,[wire]*3,c,X,[(a-.026,.99),(a-.014,1.012),(a+.014,1.012),(a+.026,.99)],42)
        for s in (-1,1):
            p=c+X*s*.866
            first=len(g.v)
            lathe(g,['Pine']*5,p,X*s,[(-.065,.169),(-.065,1.309),(-.053,1.329),(.045,1.329),
                (.064,1.305),(.064,.169)],56)
            for idx in range(first,len(g.v)):
                pt=g.v[idx]-p
                g.uv[idx]=pt.y*.96+1.98*j,pt.z
            lathe(g,['Tempered']*3,p,X*s,[(.06,.168),(.066,.371),(.096,.371),(.096,.168)],36)
            f.rod('Dark',p,p+X*s*.057,.184,27)
            for u,v in circle(8):
                start=p+X*.09*s+Y*.286*u+Z*.286*v
                f.rod('Dark',start,start+X*s*.042,.03,6)
            for u,v in circle(12):
                start=p+X*.06*s+Y*1.172*u+Z*1.172*v
                f.rod('Tempered',start,start+X*s*.027,.021,7)
            printface(f,9,p+X*s*.068+Z*.782,Y*s*.989,Z*.364)
            for i in (-1,1):
                g.block('Sleepers',p+Z*(-1.217)+Y*i*.789,(.218,.321,.241),.015,(i*22,0,0),1)
            for x in (-.546,.566):
                a=c+X*x
                pts=[a+Z*1.028*sin(v)+Y*1.028*cos(v) for v in steps(28,0,pi)]
                pts.insert(0,a+Y*1.19-Z*1.324)
                pts.append(a-Y*1.19-Z*1.324)
                if s<0:
                    for m,n in zip(pts,pts[1:]):f.beam('Yellow',m,n,.097,.022,Y)
        col.rod('Dark',c-X*.926,c+X*.926,1.322,22)
    put(kit,'Cargo1',g,1,angle=36)
    put(kit,'Detail1',f,1,angle=27)
    put(kit,'Collision_Cargo1',col,1,True)

def containers(kit):
    g=Part();f=Part()
    stack=[(30.87,.06,.02,'Oxide'),(33.58,-.12,.02,'Green'),
           (36.21,.09,.02,'Enamel'),(39.15,0,.02,'Midnight'),
           (39.14,0,2.629,'Vermilion'),(43.551,-.322,.02,'Green'),(43.525,-.316,2.629,'Oxide')]
    for j,(x,y,z,tone) in enumerate(stack):
        g.group((x,y,z));f.group((x,y,z))
        # ISO frame w/ lifting slots, sill pockets, folded flanks and locking rods.
        for s in (-1,1):
            for h in (.101,2.504):
                g.block(tone,(s*1.164,0,h),(.116,12.137,.176),.009,segments=1)
                g.block(tone,(0,s*6.02,h),(2.21,.117,.176),.007,segments=1)
            for k in (-1,1):
                g.block(tone,(s*1.139,k*6.012,1.306),(.156,.156,2.408),.009,segments=1)
                for h in (.09,2.521):
                    f.block('Tempered',(s*1.149,k*6.012,h),(.17,.18,.179),.012,segments=1)
                    f.oval('Dark',(s*1.235,k*6.014,h),(.005,.05,.034),12,4)
                f.block('Midnight',(s*1.224,k*1.07,.091),(.015,.334,.094))
            for a in range(37):
                n=-5.944+a*.3213
                section=[(s*r,n+q)for r,q in ((1.142,0),(1.142,.103),(1.207,.142),(1.207,.285),(1.142,.3213))]
                g.grid(tone,[[(u,v,h)for u,v in section]for h in (.171,2.445)],flip=s<0)
            for k in (0,1):
                xo=1.214*s
                yo=-2.54 if k==0 else 4.818
                p=V((xo,yo,1.645 if k==0 else 1.889))
                label=(8 if j%2==0 else 13) if k==0 else 12
                printface(f,label,p,Y*s*(3.46 if k==0 else 1.441),Z*(1.249 if k==0 else .645))
        for s in (-1,1):
            g.block(tone,(s*.527,-5.988,1.309),(1.043,.094,2.202),.02,segments=1)
            for k in range(5):
                f.block(tone,(s*.528,-6.046,.427+.43*k),(.894,.049,.199),.014,segments=1)
            for r in (.19,.841):
                f.rod('Galvanized',(s*r,-6.094,.14),(s*r,-6.094,2.515),.028,9)
                for h in (.172,.399,1.304,2.208,2.467):
                    f.block('Tempered',(s*r,-6.101,h),(.131,.072,.062))
                f.rod('Galvanized',(s*r,-6.14,.91),(s*(r+.173),-6.144,.91),.018,8)
            for h in (.375,.989,1.614,2.157):
                f.block('Tempered',(s*1.013,-6.091,h),(.201,.045,.089))
            printface(f,12 if s<0 else 8,(s*.523,-6.086,1.942),X*.539,Z*.267)
        g.block(tone,(0,0,2.488),(2.237,11.964,.074))
        for y1 in range(41):
            f.block(tone,(0,(y1-20)*.2845,2.531),(2.108,.163,.047))
        g.block(tone,(0,5.992,1.31),(2.199,.128,2.369))
        kit.box('S2_Freight'+str(j),(x,y,z+1.301),(2.467,12.23,2.601))
    put(kit,'Cargo2',g,2,angle=31)
    put(kit,'Detail2',f,2,angle=29)

def rail(kit):
    g=Part();f=Part();col=Part()
    for j,cx in enumerate((33.83,41.08,53.79)):
        base=V((cx,0,0))
        for a in (g,f,col):a.group(base)
        # Standard gauge rail. Ties embedded in the pad and contact deck.
        for k in range(32):
            y=(k-16)*.651
            g.block('Sleepers',(0,y,.034),(2.674,.25,.13))
            for s in (-1,1):f.block('Tempered',(s*.749,y,.098),(.258,.183,.027))
        for s in (-1,1):
            i_beam(g,'Tempered',(s*.749,-10.51,.188),(s*.749,10.129,.188),.115,.155)
        for s in (-1,1):
            y=6.126*s
            for k in (-.81,.81):
                at=y+k
                g.rod('Dark',(-1.156,at,.699),(1.156,at,.699),.124,11)
                for sign in (-1,1):
                    p=V((sign*.776,at,.699))
                    lathe(g,['Dark','Tempered','Galvanized','Tempered','Dark','Dark','Dark'],
                        p,X*sign,[(-.126,.21),(-.097,.48),(-.062,.479),(-.041,.438),(.098,.438),
                        (.104,.369),(.071,.327),(.065,.17)],26,True)
                    f.rod('Dark',(.925*sign,at,.698),(1.217*sign,at,.698),.146,14)
            for side in (-1,1):
                x=side*1.064
                g.beam('Dark',(x,y-1.153,.647),(x,y+1.153,.647),.186,.152)
                f.beam('Tempered',(x,y-1.01,.724),(x,y-.414,1.136),.155,.144)
                f.beam('Tempered',(x,y+1.01,.724),(x,y+.414,1.136),.155,.144)
                f.beam('Dark',(x,y-.467,1.112),(x,y+.467,1.112),.187,.201)
                for offset in (-.226,0,.226):
                    f.path('Tempered',[(x+.085*sin(t),y+offset+.085*cos(t),.724+t*.013)
                        for t in steps(39,0,7*pi)],.021,5)
            kit.box('S3_Truck'+str(j)+str(s),(cx,y,.835),(2.33,2.604,1.021))
            g.block('Midnight',(0,8.48*s,1.268),(.275,.45,.198))
            g.block('Dark',(0,8.742*s,1.268),(.46,.22,.257),.056,segments=1)
        for h in (-1.132,1.132):i_beam(g,'Dark',(h,-8.258,1.365),(h,8.258,1.365),.21,.272)
        g.block('Dark',(0,0,1.513),(2.562,16.76,.116))
        kit.box('S3_Chassis'+str(j),(cx,0,1.384),(2.576,16.78,.397))
        tone=('Midnight','Enamel','Green')[j]
        saddle=V((0,0,3.012))
        curve=[(-7.846,.045),(-7.781,.514),(-7.668,.903),(-7.474,1.228),(-7.278,1.378),
               (-7.035,1.452),(-6.645,1.474)]
        lathe(g,[tone]*13,saddle,Y,curve+[(-t,a)for t,a in reversed(curve)],54,True)
        col.rod('Dark',saddle-Y*7.47,saddle+Y*7.47,1.469,22)
        for marker in (-6.752,-2.53,-1.16,1.16,3.696,6.752):
            lathe(f,[tone,'Dark',tone],saddle+Y*marker,Y,
                  [(-.037,1.468),(-.026,1.488),(.026,1.488),(.037,1.468)],52)
        # Filling platform, valve assemblies, ladder, handrails and protection cage.
        g.block('Dark',(0,0,4.505),(1.739,2.286,.081))
        kit.box('S3_Hatch'+str(j),(cx,0,4.933),(1.8,2.35,.914))
        for y in (-.559,.396):
            lathe(f,['Dark','Tempered','Dark','Dark','Tempered'],(0,y,4.542),Z,
                  [(0,.376),(.039,.378),(.04,.31),(.244,.312),(.264,.357),(.32,.357)],27,True)
            f.rod('Tempered',(0,y,4.803),(0,y,5.043),.038,10)
            f.path('Vermilion',[(.155*u,y+.155*v,5.032) for u,v in circle(21)],.024,6,True)
        for s in (-1,1):
            p=V((s*1.486,-3.872,3.063))
            printface(f,14,p,Y*s*2.08,Z*.731)
            printface(f,15,(s*1.486,4.837,2.976),Y*s*1.58,Z*.689)
            for a in (-6.2,-4,-1.69,1.69,4.01,6.2):
                f.block('Yellow',(s*1.224,a,1.38),(.023,.663,.095))
            for y in (-1.08,-.347,.416,1.08):
                f.rod('Tempered',(s*.786,y,4.532),(s*.786,y,5.45),.026,7)
            for h in (4.997,5.442):
                f.rod('Galvanized',(s*.786,-1.08,h),(s*.786,1.08,h),.028,8)
                f.rod('Galvanized',(-.786,s*1.08,h),(.786,s*1.08,h),.028,8)
            for side in (-1,1):
                f.path('Tempered',[(s*1.507,side*.262,.694),(s*1.541,side*.262,3.855),
                        (s*1.366,side*.262,4.19),(s*.823,side*.262,4.512)],.029,7)
            for h in range(12):
                x=s*(1.534 if h<11 else 1.389)
                f.rod('Galvanized',(x,-.251,.755+h*.302),(x,.251,.755+h*.302),.022,7)
    put(kit,'Cargo3',g,3,angle=31)
    put(kit,'Detail3',f,3,angle=28)
    put(kit,'Collision_Cargo3',col,3,True)

def obstacles(kit):
    culverts(kit)
    lowbed(kit)
    containers(kit)
    rail(kit)
    long_views(kit)
    for i,far in enumerate((38.415,36.025,44.795,55.375)):
        kit.point('Clear'+str(i),(far,0,0))

def long_views(kit):
    # Retain the pipe mouths, two-part wheel silhouettes, stepped container
    # stack and curved ends of tankers beyond the detail range.
    g=Part()
    for x,y,z,r,w in ([(30.76,1.944*(i-2),.938,.86,5.1)for i in range(5)]+
            [(30.81,1.944*(i-1.5),2.521,.86,5.1)for i in range(4)]+
            [(30.73,.02,4.075,.86,5.1)]+[(36.09,.106+1.79*(i-1),.869,.79,4.65)for i in range(3)]):
        lathe(g,['Cast','Cast','Midnight','Cast'],(x,y,z),X,
            [(-w*.5,r),(w*.5,r),(w*.5,r*.798),(-w*.5,r*.798),(-w*.5,r)],12)
    put(kit,'Far0',g,0,True,40)
    g=Part()
    g.block('Oxide',(34.75,0,1.038),(2.55,12.178,.38))
    for y in (-4.858,-3.804,3.804,4.858):g.rod('Dark',(33.582,y,.46),(35.918,y,.46),.46,12)
    for y in (-4.248,-1.416,1.416,4.248):
        lathe(g,['Pine','Pine','Pine','Midnight','Pine','Pine','Pine'],(34.75,y,2.561),X,
            [(-.93,.182),(-.93,1.33),(-.81,1.33),(-.81,1.013),(.81,1.013),(.81,1.33),(.93,1.33),(.93,.182)],15,True)
    put(kit,'Far1',g,1,True,33)
    g=Part()
    for j,(x,y,z,tone) in enumerate([(30.87,.06,.02,'Oxide'),(33.58,-.12,.02,'Green'),
           (36.21,.09,.02,'Enamel'),(39.15,0,.02,'Midnight'),
           (39.14,0,2.629,'Vermilion'),(43.551,-.322,.02,'Green'),(43.525,-.316,2.629,'Oxide')]):
        g.block(tone,(x,y,z+1.303),(2.442,12.156,2.603),.057,segments=1)
        if j in (0,4,5,6):
            for side in (-1,1):
                printface(g,8 if j%2==0 else 13,(x+side*1.231,y-2.54,z+1.645),Y*side*3.46,Z*1.249)
    put(kit,'Far2',g,2,True,32)
    g=Part()
    for k,x in enumerate((33.83,41.08,53.79)):
        g.group((x,0,0))
        g.block('Midnight',(0,0,1.34),(2.56,16.76,.36))
        for y in (-6.126,6.126):
            for j in (-.81,.81):g.rod('Dark',(-1.164,y+j,.722),(1.164,y+j,.722),.459,10)
        lathe(g,[('Midnight','Enamel','Green')[k]]*7,(0,0,3.012),Y,
              [(-7.846,.056),(-7.663,.901),(-7.292,1.367),(-6.645,1.474),
               (6.645,1.474),(7.292,1.367),(7.663,.901),(7.846,.056)],15,True)
        g.block('Dark',(0,0,4.583),(1.789,2.291,.167))
        for s in (-1,1):
            g.block('Tempered',(.798*s,0,5.41),(.091,2.16,.093))
            for y in (-1.077,1.077):g.rod('Tempered',(.798*s,y,4.54),(.798*s,y,5.41),.042,5)
    put(kit,'Far3',g,3,True,37)
