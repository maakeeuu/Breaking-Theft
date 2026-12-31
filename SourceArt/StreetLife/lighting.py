"""Individual end treatments, lamp buckets and stamped trim, laid out on the bumpers."""
from press import *

class End:
    # Apertures follow the curved nose. Mountings use the same local coordinates
    # as the lens instead of hovering on their own flat tangent planes.
    def __init__(self,b,g,d):
        self.b=b;self.c=b.c;self.g=g;self.d=d
        self.level=g.lod

    def point(self,x,z,o=0):return self.b.fascia(self.d,x,z,o)
    def draw(self,k,points,offset=.008,r=.004,loop=False):
        if self.level==2:return
        line(self.g,k,[self.point(x,z,offset)for x,z in points],r,loop)

    def cut(self,key,stations,offset=.009,edge=None,lift=0,depth=.009):
        # stations are normalized lateral position, lower contour, upper contour.
        g=self.g
        def strip(t):
            return [self.point(x,mix(a,z,t),offset+lift*4*t*(1-t))for x,a,z in stations]
        rows=[strip(t) for t in steps(nt(g,5,2,1) if lift else nt(g,3,2,1))]
        flip=(stations[0][0]<stations[-1][0])==(self.d==1)
        g.grid(key,rows,flip=flip)
        if edge and self.level<2:
            outline=rows[0]+[r[-1] for r in rows[1:-1]]+rows[-1][::-1]+[r[0]for r in rows[-2:0:-1]]
            if depth:
                self.g.grid(edge,[outline,[p-Y*self.d*depth for p in outline]],flip=not flip,wrap=True)
            line(g,edge,outline,depth*.72,True)

    def rail(self,key,a,b,height,thickness=.016,offset=.021,bevel=.004):
        samples=steps(max(4,int(abs(b-a)*nt(self.g,18,9,4))),a,b)
        ps=[self.point(x,height(x) if callable(height) else height,offset)for x in samples]
        if self.level or bevel==0:sweep(key,self.g,ps,.016,thickness)
        else:
            rows=[]
            for shift,dh in ((-.014,1),(-.003,1),(.001,.69),(.001,-.73),(-.004,-1),(-.013,-1)):
                rows.append([p+Y*self.d*shift+Z*dh*thickness*.5 for p in ps])
            self.g.grid(key,rows,flip=(self.d<0)==(a<b))

    def lamp(self,s,stations,reflectors,indicator):
        g=self.g
        sig='Left' if s<0 else 'Right'
        external=[(x*s,z,h)for x,z,h in stations]
        self.cut(GLINT if self.level else 'Rotor',external,.014,RUBBER,.004,.008)
        if self.level==2:return
        self.draw(CHROME,[(s*x,z+.009)for x,z,h in stations],.024,.006)
        self.draw(NICKEL,[(s*x,h-.007)for x,z,h in stations],.022,.006)
        self.cut(sig,[(s*x,z,h)for x,z,h in indicator],.029,NICKEL,.004,.003)
        if self.level:return
        for j,(u,z,r,ry)in enumerate(reflectors):
            # Concave reflector, dark aperture, polished bezel and convex bulb.
            nm=24 if j==0 else 20
            def ring(scale,delta):
                return [self.point(s*(u+a*r*scale),z+h*ry*scale,delta) for a,h in circle(nm)]
            flip=self.d*s>0
            self.g.shell(RUBBER,[ring(1.12,.016),ring(1.11,.029),ring(1.,.034)],False,flip=flip)
            self.g.shell(CHROME,[ring(1.05,.034),ring(.984,.039),ring(.921,.038)],False,flip=flip)
            self.g.shell(GLINT,[ring(.899,.038),ring(.60,.026),ring(.30,.021)],False,flip=flip)
            self.g.face('Tint' if j==0 else GLINT,ring(.49,.026),flip=flip)
            self.g.shell(CHROME,[ring(.534,.026),ring(.496,.036)],False,flip=flip)
            self.g.face(GLINT,ring(.311,.038),flip=flip)
            self.g.face('Optic',ring(.477,.041),flip=flip)
            self.draw(NICKEL,[(s*(u+r*.923*cos(a)),z+ry*.923*sin(a))for a in steps(16,pi,2*pi)],.039,.0026)
            for k in range(10):
                a=k*2*pi/10
                self.draw(NICKEL,[(s*(u+r*q*cos(a)),z+ry*q*sin(a))for q in (.55,.906)],.033,.00125)
        # Molded clear lens with amber vertical prisms at the side.
        self.cut('Optic',external,.044,CHROME,.005,.003)
        i,j=indicator[0],indicator[-1]
        for x in steps(6,.14,.82):
            u=mix(i[0],j[0],x)
            self.draw(sig,[(s*u,mix(i[q],j[q],x))for q in (1,2)],.039,.002)

    def fog(self,s,x,z,r=.047):
        cx=x*s;g=self.g
        p=self.point(cx,z,.054 if self.b.truck else .011)
        self.g.rod(RUBBER,p-Y*.012,p+Y*.02,r+.012,nt(g,18,10,6))
        self.g.rod(CHROME,p+Y*.02,p+Y*.026,r,nt(g,18,10,6))
        self.g.rod(GLINT,p+Y*.026,p+Y*.028,r*.795,nt(g,18,10,6))
        if self.level==0:
            self.g.rod('Optic',p+Y*.028,p+Y*.035,r*.7,18,r*.55)
            self.g.rod(NICKEL,p+Y*.029,p+Y*.036,r*.26,12)

    def badge(self,x,z,w,h,variant,offset=.049):
        if self.level>0:return
        # A family of original marks, small enough to read as brightwork on the street.
        p=self.point(x,z,offset)
        circle_pts=[p+V((w*u,0,h*v)) for u,v in circle(24)]
        self.g.face('Tint',circle_pts,flip=self.d>0)
        line(self.g,CHROME,circle_pts,.004,True)
        path=[[(.62,.12),(.25,.55),(-.4,.51),(-.64,0),(-.4,-.54),(.36,-.45)],
              [(-.58,-.32),(-.08,.56),(.08,.56),(.58,-.32),(-.26,-.32)],
              [(-.12,.66),(-.37,-.51),(.56,-.44)],
              [(-.55,-.33),(-.35,.41),(.31,.41),(.41,.19),(-.14,-.07),(.37,-.55)],
              [(-.4,-.54),(-.22,.49),(.35,.47),(.47,.13),(.23,-.09),(-.28,-.09)]][variant]
        line(self.g,CHROME,[p+Y*self.d*.003+X*(u*w)+Z*(v*h)for u,v in path],.0042)

    def aperture(self,left,right,bottom,top,inset=.024,colour=DARK,trim=RUBBER,offset=.012):
        span=right-left
        inset=min(inset,span*.21)
        x=steps(max(4,int(span*nt(self.g,14,7,3))),left+inset,right-inset)
        self.cut(colour,[(left,bottom+.013,top-.009)]+[(u,bottom,top) for u in x]+[(right,bottom+.013,top-.009)],offset,trim)

    def matrix(self,a,z,h,w=0,slats=4,ribs=11,material=RUBBER):
        for j in range(1,slats+1):
            t=j/(slats+1)
            k=a+w*t
            self.rail(material,-k,k,z+t*h,.011,.026)
        if not self.level:
            for x in steps(ribs,-a+.024,a-.024):
                self.draw('Rotor',[(x,z+t*h)for t in steps(6)],.018,.0037)

    def plate(self,z,offset=.035):
        if self.level==2:return
        d=self.d
        p=self.point(0,z,offset)
        g=self.g
        g.block(RUBBER,p,(.346,.028,.181),.012 if not self.level else 0)
        g.label('Seal0',p+Y*d*.015,-X*d*.3048,Z*.1524)
        if self.level:return
        line(g,NICKEL,[p+V((x,d*.016,v))for x,v in corners(-.158,.158,-.08,.08,.008,3)],.004,True)
        for s in (-1,1):
            k=p+V((.112*s,d*.016,.058))
            g.rod(CHROME,k,k+Y*d*.003,.005,8)
            g.block(DARK,p+V((.104*s,0,.1)),(.043,.024,.016),.005)

def nose(b,g):
    f=End(b,g,1)
    c=b.c
    def both(optics,lamps,indicator):
        for s in (-1,1):f.lamp(s,optics,lamps,indicator)
    def intake(low,high,left,right):
        f.cut(DARK,[(x,low,high)for x in steps(nt(g,24,12,6),-left,left)],.01,RUBBER)
        for s in (-1,1):f.cut(DARK,[(s*left,low,high),(s*right,low+.008,high-.018)],.011,RUBBER)
    if c is sedan:
        both([(.431,.548,.566),(.489,.544,.631),(.567,.541,.698),(.648,.548,.709),(.743,.559,.714),(.805,.578,.718),
              (.884,.598,.724),(.928,.621,.729),(.968,.679,.735),(.98,.724,.735)],
             [(.714,.637,.082,.062),(.555,.607,.069,.042),(.827,.654,.044,.036)],
             [(.842,.622,.708),(.894,.642,.715),(.945,.692,.719),(.959,.713,.722)])
        front=[(u,.543+.026*(u/.449)**6,.729-.024*math.exp(-(u/.213)**2))for u in steps(22,-.36,.36)]
        f.cut(DARK,[(-.463,.699,.732),(-.412,.619,.73)]+front+[(.412,.619,.73),(.463,.699,.732)],.015,CHROME)
        if g.lod<2:
            for j in range(4):
                width=.338+j*.031
                f.rail(CHROME,-width,width,lambda x:.565+j*.042+.015*x*x-.003*cos(8*x),.015,.035)
            f.cut(PAINT,[(x,.645+.071*unit(abs(x)/.221),.748)for x in steps(10,-.22,.22)],.036)
        f.badge(0,.68,.069,.045,2,.056)
        intake(.257,.376,.515,.558)
        if g.lod<2:
            f.matrix(.483,.263,.102,.016,2,12)
            for s in (-1,1):
                f.cut(DARK,[(s*x,a,h)for x,a,h in ((.61,.269,.273),(.67,.27,.325),(.737,.276,.361),(.813,.286,.37),(.847,.293,.349))],.012,RUBBER)
                f.fog(s,.76,.322,.036)
                f.draw(CHROME,[(s*x,.265+x*x*.035)for x in steps(8,.63,.835)],.02,.005)
    elif c is coupe:
        both([(.346,.494,.501),(.388,.489,.552),(.433,.486,.608),(.516,.487,.606),(.659,.491,.609),(.764,.502,.622),
              (.854,.544,.632),(.911,.584,.637),(.942,.62,.637)],
             [(.643,.55,.084,.049),(.494,.542,.062,.044),(.755,.572,.045,.032)],
             [(.777,.545,.61),(.847,.561,.619),(.914,.602,.626)])
        f.cut(DARK,[(-.427,.61,.618),(-.353,.508,.614)]+[(x,.501,.613)for x in steps(12,-.315,.315)]+[(.353,.508,.614),(.427,.61,.618)],.014,RUBBER)
        if g.lod<2:
            f.rail(CHROME,-.422,.422,.608,.023,.027)
            f.matrix(.327,.518,.081,.037,2,9)
            f.badge(0,.559,.051,.041,3,.038)
        intake(.211,.332,.474,.532)
        if g.lod<2:
            f.matrix(.445,.218,.105,.05,3,7)
            for s in (-1,1):
                f.cut(RUBBER,[(s*u,l,h)for u,l,h in ((.542,.337,.345),(.64,.255,.339),(.719,.239,.338),(.799,.241,.342),(.819,.268,.319))],.013,DARK)
                for z in (.264,.289,.312):f.rail('Rotor',s*.654,s*.784,z,.006,.02)
                f.fog(s,.735,.289,.032)
    elif c is pickup:
        both([(.551,.792,.831),(.587,.742,1.017),(.62,.722,1.063),(.78,.718,1.059),(.868,.724,1.048),(.91,.735,1.024),(.947,.772,.984),(.956,.83,.953)],
             [(.742,.945,.113,.09),(.628,.916,.044,.06),(.704,.789,.076,.031),(.802,.794,.072,.036)],
             [(.852,.739,1.035),(.906,.745,1.01),(.941,.771,.983),(.947,.826,.947)])
        grille=[(-.598,1.003,1.076),(-.535,.766,1.089)]+[(x,.719+.05*x*x,1.092)for x in steps(20,-.471,.471)]+[(.535,.766,1.089),(.598,1.003,1.076)]
        f.cut(DARK,grille,.015,CHROME,0,.024)
        if g.lod<2:
            f.matrix(.463,.749,.306,.078,8,24)
            for s in (-1,1):
                f.rail(CHROME,s*.601,s*.896,.846,.022,.038)
                f.draw('Rotor',[(s*.597,.735),(s*.738,.853),(s*.855,.873)],.037,.006)
                f.draw(CHROME,[(s*.332,.732),(s*.368,.844),(s*.396,1.057)],.045,.019)
            f.rail(CHROME,-.571,.571,1.066,.034,.039)
            f.rail('Rotor',-.377,.377,.904,.122,.043)
            f.badge(0,.904,.126,.055,0,.063)
            f.rail(RUBBER,-.9,.9,.638,.054,.04)
        f.aperture(-.356,.356,.413,.531,.014,DARK,RUBBER,.048)
        if g.lod<2:
            for s in (-1,1):
                x=.564
                p=f.point(s*x,.497,.046)
                g.rod(RUBBER,p-Y*.012,p+Y*.018,.082,28)
                f.fog(s,x,.497,.058)
                f.draw(CHROME,[(s*.219,.467),(s*.219,.425),(s*.312,.422),(s*.316,.468)],.08,.015)
    elif c is suv:
        both([(.559,.737,1.044),(.619,.73,1.057),(.733,.731,1.058),(.849,.733,1.053),(.92,.739,1.046),(.954,.751,1.018)],
             [(.683,.949,.102,.083),(.83,.944,.069,.072),(.719,.785,.121,.037)],
             [(.874,.753,1.042),(.911,.751,1.038),(.946,.761,1.006)])
        f.cut(DARK,[(-.566,.88,1.063),(-.531,.755,1.071)]+[(x,.712,1.074)for x in steps(19,-.503,.503)]+[(.531,.755,1.071),(.566,.88,1.063)],.014,CHROME,0,.015)
        if g.lod<2:
            f.matrix(.478,.734,.316,.044,8,21)
            for s in (-1,1):f.rail(CHROME,s*.579,s*.903,.85,.014,.042)
        f.rail(PAINT,-.536,.536,.921,.107,.041)
        f.rail(CHROME,-.537,.537,.973,.016,.045)
        f.rail(CHROME,-.537,.537,.867,.014,.045)
        f.badge(0,.92,.091,.054,1,.054)
        f.aperture(-.342,.342,.402,.536,.016,DARK,RUBBER,.051)
        if g.lod<2:
            for s in (-1,1):
                f.cut(RUBBER,[(s*.503,.502,.548),(s*.572,.423,.542),(s*.724,.422,.537),(s*.798,.449,.525)],.044,PAINT)
                f.fog(s,.687,.479,.054)
                f.rail(PAINT,s*.364,s*.457,.476,.089,.046)
            f.rail('Rotor',-.408,.408,.377,.043,.045)
    else:
        both([(.481,.618,.675),(.529,.57,.772),(.587,.558,.801),(.734,.562,.803),(.854,.57,.816),(.919,.584,.818),(.947,.653,.796)],
             [(.668,.689,.111,.094),(.548,.662,.042,.058)],
             [(.796,.65,.786),(.879,.641,.804),(.928,.67,.794),(.931,.701,.777)])
        f.cut(DARK,[(-.485,.691,.813),(-.436,.566,.818)]+[(u,.553,.819)for u in steps(16,-.401,.401)]+[(.436,.566,.818),(.485,.691,.813)],.019,CHROME,0,.015)
        if g.lod<2:
            f.matrix(.397,.564,.237,.048,6,16)
            for s in (-1,1):
                f.rail(CHROME,s*.764,s*.927,.635,.019,.044)
                f.rail(GLINT,s*.76,s*.884,.607,.015,.039)
        f.rail(CHROME,-.458,.458,.696,.033,.044)
        f.cut(CHROME,[(-.038,.557,.821),(0,.557,.821),(.038,.557,.821)],.044)
        f.badge(0,.689,.042,.043,4,.059)
        intake(.292,.438,.455,.493)
        if g.lod<2:
            f.matrix(.431,.299,.123,.021,3,8)
            for s in (-1,1):
                f.aperture(*sorted([s*.612,s*.815]),.309,.441,.019)
                f.fog(s,.723,.371,.05)

def tail(b,g):
    f=End(b,g,-1)
    c=b.c
    def mark(s,pts,colour=RED,o=.019,edge=RUBBER,depth=.009):
        lens=colour==RED and not g.lod
        f.cut('Marker' if lens else colour,[(s*x,a,z) for x,a,z in pts],o,edge,.003,depth)
        if lens:
            mid=(pts[0][0]+pts[-1][0])*.5
            lit=[(s*mix(mid,x,.886),mix(a,z,.106),mix(a,z,.881))for x,a,z in pts]
            f.cut(RED,lit,o+.007,None,.004)
            for h in (.24,.47,.70):
                f.draw('Marker',[(x,mix(a,z,h))for x,a,z in lit],o+.012,.00145)
    def side_light(s,y0,y1,zmid,rise,stop):
        ys=steps(9,y0,y1)
        def curve(y):
            t=unit((y-y0)/(y1-y0))
            return mix(zmid,stop,t),rise*(1-t**4)
        ps=[[b.flank(s,y,curve(y)[0]+q*curve(y)[1],.008)for y in ys]for q in steps(4,-1,1)]
        g.grid('Marker' if not g.lod else RED,ps,flip=s<0)
        if g.lod:return
        line(g,RUBBER,ps[0]+ps[-1][::-1],.004,True)
        line(g,'Optic',ps[3],.005)
    def lid(s,x,top,bot):
        if g.lod==2:return
        ps=[(s*(x-.059*t**3),mix(top,bot+.024,t))for t in steps(18)]
        ps+=[(s*(x-.059-.037*t),bot+.024*(1-t)**3)for t in steps(5)]
        ps+=[(s*u,bot) for u in steps(8,x-.096,0)]
        f.draw(DARK,ps,.005,.0035)
    for s in (-1,1):
        turn='Left' if s<0 else 'Right'
        if c is sedan:
            mark(s,[(.514,.708,.771),(.577,.672,.861),(.635,.681,.869),(.741,.702,.878),(.867,.726,.883),(.933,.765,.884),(1,.795,.885)])
            mark(s,[(.549,.797,.813),(.609,.789,.837),(.693,.79,.841),(.782,.794,.847),(.891,.807,.852),(.932,.817,.845)],NICKEL,.033,CHROME,.003)
            mark(s,[(.796,.801,.845),(.881,.81,.848),(.927,.822,.844)],turn,.038,None)
            mark(s,[(.376,.776,.798),(.454,.744,.836),(.522,.731,.848)],RED,.014,RUBBER,.004)
            if not g.lod:
                side_light(s,b.a,b.a+.235,.838,.044,.853)
                for k in range(3):f.draw('Optic',[(s*u,.713+.052*(u-.65)+.014*k)for u in steps(11,.613,.792)],.031,.003)
            lid(s,.562,.958,.564)
        elif c is coupe:
            mark(s,[(.371,.805,.843),(.423,.697,.854),(.526,.645,.852),(.696,.675,.858),(.812,.704,.862),(.921,.749,.863),(1,.77,.863)])
            mark(s,[(.421,.797,.832),(.504,.738,.829),(.628,.754,.835),(.788,.786,.838),(.83,.815,.837)],CHROME,.031,None)
            mark(s,[(.749,.794,.83),(.864,.812,.84),(.918,.836,.844)],turn,.036,None)
            if not g.lod:side_light(s,b.a,b.a+.157,.812,.043,.838)
            lid(s,.358,.904,.569)
        elif c is pickup:
            mark(s,[(.825,.758,1.203),(.84,.72,1.229),(.924,.725,1.225),(.98,.744,1.215),(.999,.758,1.201)])
            mark(s,[(.839,.843,.947),(.863,.835,.95),(.941,.836,.951),(.981,.876,.947)],NICKEL,.032,CHROME,.005)
            mark(s,[(.837,1.094,1.17),(.925,1.095,1.17),(.977,1.097,1.165)],turn,.029,None)
            if not g.lod:
                side_light(s,b.a,b.a+.148,.979,.212,1.033)
                for h in (.766,.801,.984,1.024,1.066,1.194):
                    f.draw('Optic',[(s*u,h)for u in steps(10,.849,.973)],.031,.004)
            lid(s,.807,1.274,.691)
        elif c is suv:
            mark(s,[(.768,.722,1.206),(.79,.682,1.229),(.886,.688,1.222),(.971,.696,1.214),(.997,.712,1.209)])
            mark(s,[(.795,.91,.995),(.878,.911,1.003),(.967,.919,1)],NICKEL,.031,CHROME,.004)
            mark(s,[(.803,.942,.994),(.888,.944,.997),(.952,.945,.985)],turn,.037,None)
            if not g.lod:
                side_light(s,b.a,b.a+.085,.951,.249,1)
                for h in (.756,.87,1.037,1.159):f.draw('Optic',[(s*u,h)for u in steps(9,.812,.958)],.031,.004)
            lid(s,.747,1.271,.584)
        else:
            mark(s,[(.771,.603,1.004),(.807,.562,1.022),(.873,.566,1.019),(.964,.588,1.01),(.997,.605,.993)])
            mark(s,[(.787,.608,.697),(.871,.61,.702),(.962,.631,.707)],NICKEL,.037,CHROME,.004)
            mark(s,[(.798,.89,.967),(.877,.895,.959),(.965,.899,.964)],turn,.029,None)
            if not g.lod:side_light(s,b.a,b.a+.104,.795,.196,.793)
            lid(s,.745,1.038,.491)
        if g.lod==2:continue
        if c is not pickup:
            z=.416 if b.truck else .334
            mark(s,[(.683,z-.014,z+.017),(.807,z-.015,z+.019),(.878,z-.009,z+.012)],'Marker',.045 if b.truck else .011,RUBBER,.003)
    if g.lod==2:return
    if c is pickup:
        p=f.point(0,1.198,.011)
        g.block(RUBBER,p,(.286,.051,.096),.015)
        g.block(DARK,p-Y*.029-Z*.012,(.224,.01,.042),.004)
        g.block('Rotor',p-Y*.032+Z*.013,(.195,.021,.036),.01)
        f.badge(0,.962,.097,.045,0,.026)
        f.rail(RUBBER,-.947,.947,.615,.054,.044)
        f.plate(.486,.069)
    else:
        z=.755 if c is sedan else .749 if c is coupe else .905 if c is suv else .682
        f.aperture(-.241,.241,z-.113,z+.113,.039,'Recess',RUBBER)
        f.rail(CHROME if c is not coupe else PAINT,-.302,.302,z+.121,.028,.03)
        f.badge(0,z+.164,.061,.036,models.index(c),.034)
        f.plate(z,.043)
        if b.slab:
            f.rail(CHROME,-.72,.72,.687 if c is suv else .536,.037,.021)
            f.rail(RUBBER,-.825,.825,.573 if c is suv else .464,.028,.036)
            f.draw(RUBBER,[(x,b.belt(b.a)-.034)for x in steps(20,-.749,.749)],.005,.005)
    if not g.lod:
        # Bright stamped lettering on the trailing panel, not a projected decal.
        h=1.09 if c is pickup else .738 if c is suv else .654 if c is van else .608
        stamp(f,-.652 if c is pickup else -.638 if b.slab else -.465,h,c.name.upper().replace('Í','I'))
        stamp(f,.497 if b.slab or c is pickup else .37,h,['V8','LT','LE','LX','SXT'][models.index(c)])

def stamp(end,x,z,text):
    alphabet={
        'P':'062431361606','A':'002646403313','B':'0600364553361342413000','C':'463606012040',
        'E':'46060040400333','I':'2620','L':'060040','O':'0116364541301001',
        'R':'0006364533031340','T':'06462620','U':'060110304146','V':'062046',
        'S':'460605033342403000','X':'0640 0046','8':'0110364541301001163643330301','G':'46360600404323'}
    for idx,letter in enumerate(text):
        for stroke in alphabet.get(letter,'').split():
            pts=[(x+idx*.028+.004*int(stroke[j]),z+.004*int(stroke[j+1])) for j in range(0,len(stroke),2)]
            end.draw(CHROME,pts,.007,.0021)
