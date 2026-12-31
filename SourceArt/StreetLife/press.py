"""Panel surfaces. Each vehicle is authored around the four tyre contacts."""
from coachlines import *

PAINT='Enamel0'
RUBBER='Belt'
CHROME='Chrome'
NICKEL='Alloy'
DARK='Shade'
GLASS='Laminate'
GLINT='Reflect'
RED='Lens'

def ordered(vals,epsilon=.0001):
    out=[]
    for p in sorted(vals):
        if not out or p-out[-1]>epsilon:out.append(p)
    return out

def corners(x0,x1,y0,y1,radius,segments=4):
    r=min((x1-x0)*.49,(y1-y0)*.49,radius)
    return [(x+cos(t)*r,y+sin(t)*r)
            for i,(x,y) in enumerate(((x1-r,y1-r),(x0+r,y1-r),(x0+r,y0+r),(x1-r,y0+r)))
            for t in steps(segments,.5*pi*i,.5*pi*(i+1))]

def sweep(key,g,pts,depth,width,up=Z):
    rings=[]
    for i,p in enumerate(pts):
        tangent=V(pts[min(i+1,len(pts)-1)])-V(pts[max(0,i-1)])
        u,v=basis(tangent,up)
        u*=depth*.5;v*=width*.5
        rings.append([V(p)+delta for delta in (-u-v,u-v,u+v,-u+v)])
    g.shell(key,rings)

def line(g,key,pts,width=.003,loop=False):
    if g.lod==2:return
    g.path(key,pts,width,6 if not g.lod else 4,loop)

def horizontal(g,key,mapper,us,vs,flip=False):
    g.grid(key,[[mapper(u,v)for u in us]for v in vs],flip=flip)

def nt(g,a,b,c):return (a,b,c)[g.lod]
def band(g,key,left,right,flip=False):
    g.grid(key,[left,right],flip=flip)

def cutlines(b,lod):
    ps=[*b.art[lod],b.a,b.b,*[y for y,z in b.c.belt if b.a<y<b.b]]
    for y in (b.c.front,b.c.rear):
        ps=[x for x in ps if abs(x-y)>b.hole+.016]
        for k in steps((26,14,8)[lod],0,pi):
            ps.append(y+cos(k)*b.hole)
        ps+=[y+d*(b.hole+.006)for d in (-1,1)]
        if lod==0:ps+=[y+d*(b.hole+j)for d in (-1,1)for j in (.022,.047,.085)]
    return ordered(ps)

def flanks(b,g):
    c=b.c
    profiles=([0,.007,.024,.051,.086,.128,.156,.19,.236,.284,.39,.5,.61,.695,.742,.791,.838,.887,.932,.967,1],
              [0,.03,.098,.156,.25,.5,.75,.88,1],[0,.09,.26,.74,1])[g.lod]
    ps=cutlines(b,g.lod)
    for s in (-1,1):
        strips=[]
        for y in ps:
            top=b.belt(y);low=b.bottom(y)
            strips.append([b.flank(s,y,max(low,mix(top,b.floor(y),t))) for t in profiles])
        # row direction is downwards, progressing towards the nose
        g.grid(PAINT,strips,flip=s<0)
        # Recessed wheelhouses and folded lips follow the opening itself.
        for hub in (c.front,c.rear):
            arc=steps(nt(g,26,14,8),pi,0)
            arcpts=[(hub+math.cos(a)*b.hole,b.R+sin(a)*b.hole,a)for a in arc]
            arcpts=[(hub-b.hole,b.floor(hub-b.hole),pi)]+arcpts+[(hub+b.hole,b.floor(hub+b.hole),0)]
            outer=[b.flank(s,y,z) for y,z,_ in arcpts]
            inner=[V((s*(b.track-c.tyre*.76),y,z)) for y,z,_ in arcpts]
            lip=[p-X*s*.028 for p in outer]
            band(g,PAINT,outer,lip,s<0)
            band(g,DARK,lip,inner,s<0)
            g.face(DARK,inner,flip=s>0)
            if g.lod<2:
                self_colour=RUBBER if c is pickup else PAINT
                rings=[lip,outer]
                for r,offset in ((.009,.003),(.031 if b.truck else .017,.004),(.076 if b.truck else .032,.001)):
                    rings.append([b.flank(s,y+cos(a)*r,z+sin(a)*r,offset)for y,z,a in arcpts])
                g.grid(self_colour,rings,flip=s<0)
        if g.lod==2:continue
        # A hemmed, receding rocker. Lifted vehicles have deep sills and running boards.
        a=c.rear+b.hole+.024;z=c.front-b.hole-.024
        sill=steps(22,a,z)
        trim=RUBBER if c is pickup else PAINT
        rings=[[b.flank(s,y,b.floor(y)+h,offset) for y in sill]
               for h,offset in ((.134,.003),(.115,.015),(.064,.046),(.029,.067),(.012,.065),(-.012,.045),(-.017,-.008))]
        g.grid(trim,rings,flip=s>0)
        if not g.lod:
            line(g,RUBBER,rings[0],.0035)
            if b.truck:
                rail_a=a+.05 if c is suv else -.79
                points=[(s*(b.w+dx),y,c.sill-.053+dz)for dx,y,dz in ((-.09,rail_a,.015),(-.014,rail_a+.083,0),(.016,rail_a+.165,0),(.016,z-.174,0),(-.009,z-.076,0),(-.104,z,.015))]
                g.path(CHROME if c is pickup else RUBBER,points,.044,16)
                for k in (.04,.63):
                    here=mix(rail_a,z,k+.14)
                    g.block(RUBBER,(s*b.w,here,c.sill-.012),(.136,.547,.048),.018)
                    for strip in (-.039,0,.039):
                        g.rod(DARK,(s*b.w+strip,here-.225,c.sill+.012),(s*b.w+strip,here+.225,c.sill+.012),.005,6)
            elif c is coupe:
                line(g,PAINT,[b.flank(s,y,b.floor(y)+.079,.042)for y in sill],.009)
        # Belt crease above the handles, interrupted where the bed detaches.
        if c is not pickup:
            ys=steps(32,c.rear-.27,c.front+.29)
            z=lambda y:max(b.bottom(y)+.026,b.belt(y)-(.105 if b.car else .125))
            for idx in range(1,len(ys)-1):
                front=unit(min((idx-1)*.32,(len(ys)-1-idx)*.32))
                back=unit(min((idx-2)*.32,(len(ys)-idx)*.32))
                g.grid(PAINT,[[b.flank(s,y,z(y)+v,amount*off)for v,off in ((-.008,-.001),(0,.0036),(.009,-.001))]
                              for y,amount in ((ys[idx-1],back),(ys[idx],front))],flip=s>0)
        # Compact stamped door seam from belt to wheelhouse/sill.
        for i,(top,foot) in enumerate(c.doors):
            q=[]
            for t in steps(70 if not g.lod else 18):
                y=mix(top,foot,t)+(.025 if i==len(c.doors)-1 else -.012)*sin(t*pi)
                z=mix(b.belt(top),b.floor(y)+.118,t)
                if z<b.bottom(y)+.007:
                    q.append(b.flank(s,y,b.bottom(y)+.006,.007))
                    break
                q.append(b.flank(s,y,z,.0042))
            line(g,DARK,q,.0036)
        if c is pickup:
            line(g,DARK,[b.flank(s,-.845,mix(b.floor(-.845),b.belt(-.845),t),.002)for t in steps(24)],.009)
            ys=steps(14,b.a+.08,c.rear-b.hole)
            for aa,bb in ((b.a,c.rear-b.hole),(c.rear+b.hole,c.front-b.hole),(c.front+b.hole,b.b)):
                ys=steps(24,aa,bb)
                band(g,RUBBER,[b.flank(s,y,b.floor(y)+.165,.006)for y in ys],[b.flank(s,y,b.floor(y)+.004,.012)for y in ys],s>0)
        elif c is van or c is suv or c is sedan:
            for i,(back,front) in enumerate(zip(c.doors,c.doors[1:])):
                left=max(c.rear+b.hole+.016,back[1]+.016)
                right=front[1]-.016
                ys=steps(11,left,right)
                z=c.sill+(.249 if c is sedan else .324)
                rows=[[b.flank(s,y,z+h,.002+o*min(1,(y-left)/.085,(right-y)/.085))for y in ys]
                      for h,o in ((.024,0),(.017,.016),(-.005,.023),(-.019,.015),(-.026,0))]
                g.grid(PAINT,rows,flip=s>0)
                if c is not sedan:line(g,CHROME,rows[2],.004)
        if c is van:
            line(g,RUBBER,[b.flank(s,y,b.belt(y)-.058,.003)for y in steps(17,-2.27,-1.301)],.013)
            line(g,CHROME,[b.flank(s,y,b.belt(y)-.065,.017)for y in steps(17,-2.27,-1.301)],.004)
        if not g.lod:handles(b,g,s)
    # Underfloor, chassis rails and exhaust visible at street height.
    w=b.track-c.tyre*.63
    g.block(DARK,(0,0,c.sill+.074),(2*w,c.length-.47,.183),.022 if not g.lod else 0)
    if g.lod:return
    for s in (-1,1):
        g.beam(RUBBER,(s*.455,b.a,c.sill+.012),(s*.455,b.b,c.sill+.012),.105,.076)
    for yc in (c.front,c.rear):
        g.rod(DARK,(-b.track,yc,b.R),(b.track,yc,b.R),.049,12)
        for s in (-1,1):
            g.beam(NICKEL,(s*.452,yc-.126,b.R-.095),(s*b.track,yc,b.R-.045),.039,.042)
    tail=.565 if c is not pickup else .678
    g.path(NICKEL,[(0,.87,c.sill+.008),(.057,-.73,c.sill-.007),(tail,c.rear,c.sill+.098),(tail,b.a,c.sill+.068)],.035,10)
    g.rod(NICKEL,(tail,b.a+.538,c.sill+.081),(tail,b.a,c.sill+.081),.093,18)
    g.rod(CHROME,(tail,b.a+.103,c.sill+.063),(tail,-b.l+.129,c.sill+.039),.04,18)
    g.rod(DARK,(tail,-b.l+.149,c.sill+.039),(tail,-b.l+.126,c.sill+.039),.033,18)

def handles(b,g,s):
    c=b.c
    for i,(a,_)in enumerate(c.doors[:-1]):
        if i==0 and c is pickup:continue
        y=a+(.145 if i or c is not van else .952)
        z=b.belt(y)-(.151 if b.car else .158)
        p=b.flank(s,y,z,.004)
        if c is pickup:
            g.block(DARK,p,(.031,.176,.108),.015)
            g.block(RUBBER,p+X*s*.019+Z*.022,(.03,.155,.05),.012)
        else:
            g.oval(RUBBER,p-X*s*.005,(.013,.079,.031),16,6)
            key=CHROME if c in (suv,sedan) else PAINT
            rings=[]
            for t in steps(12,-1,1):
                o=b.flank(s,y+t*.092,z-.008*t,.010+.025*(1-t**4))
                rings.append([o+Z*(u*.012)+X*(v*.013) for u,v in circle(8)])
            g.shell(key,rings)
            g.rod(RUBBER,p+X*s*.017-Y*.068,p+X*s*.043-Y*.068,.006,10)
        if c is pickup:
            p=b.flank(s,1.596,1.015,.007)
            g.block(CHROME,p,(.012,.20,.052),.005)
            g.block(DARK,p+X*s*.006,(.006,.169,.029))
            for j in range(4):g.beam(CHROME,p+V((s*.012,-.056+j*.038,-.012)),p+V((s*.012,-.046+j*.038,.012)),.023,.008)
    if s!=(-1 if c is not coupe else 1):return
    y=c.rear-(.48 if b.truck else .335 if c is coupe else .426)
    z=b.belt(y)-.199
    shape=corners(-.083,.083,-.079,.079,.025 if b.truck else .074,6)
    line(g,DARK,[b.flank(s,y+j,z+k,.002)for j,k in shape],.0028,True)

def caps(b,g):
    # Lip of the hood or deck and sampled rolled fascia share their boundary.
    n=nt(g,28,16,8)
    us=[sin(a)for a in steps(n*2,-pi/2,pi/2)]
    for d in (-1,1):
        y=b.cut(d)
        low=b.floor(y)
        c=b.c
        ts=([0,.035,.075,.11,.162,.227,.28,.339,.395,.466,.506,.578,.63,.694,.74,.812,.878,.941,.974,1],
            [0,.08,.2,.29,.45,.58,.69,.79,.92,1],[0,.1,.412,.67,1])[g.lod]
        mapping=lambda u,t:b.fascia(d,u,mix(low,b.belt(y),t))
        horizontal(g,PAINT,mapping,us,ts,d>0)
        rim=[mapping(u,1) for u in us]
        base=[b.deck(y,u,d>0)for u in us]
        if c is pickup and d<0:base=[V((v.x,v.y,b.belt(y)))for v in base]
        mid=[mix(x,z,.80)+Z*.011*(1-u*u)for x,z,u in zip(base,rim,us)]
        g.grid(PAINT,[base,mid,rim],flip=d<0)
        band(g,DARK,[mapping(u,0)for u in us],[mapping(u,0)-d*Y*.226-X*.093*u for u in us],d<0)
        if g.lod==2:continue
        line(g,DARK,[v+Z*.001+d*Y*.0012 for v in mid if abs(v.x)<b.w*.89],.003)
        front=d>0
        z=(.658 if b.truck else .497 if c is van else .443 if c is not coupe else .393) if d>0 else (.616 if b.truck else .531)
        points=[b.fascia(d,u,z+.019*u*u,.003)for u in us]
        line(g,RUBBER,points,.0025)
        for s in (-1,1):
            if g.lod:continue
            end=c.front if d>0 else c.rear
            side=[b.flank(s,t,z+.019+.021*abs(t-y),.004)for t in steps(14,y,end+d*b.hole)if b.bottom(t)<z]
            line(g,RUBBER,side,.0028)
        if d>0:
            lip=[mapping(u,.048)+Y*.002 for u in us]
            lower=[mapping(u,.01)-Y*.024-Z*(.025*(1-u*u)) for u in us]
            band(g,RUBBER,lip,lower)
        if b.truck:
            # formed metal strip on the step bumper
            z=(.585 if d>0 else .533)
            g.grid(CHROME if c is pickup else PAINT,
                   [[b.fascia(d,u,z+h,delta) for u in us]for h,delta in ((.029,.004),(.006,.026),(-.105,.038),(-.122,.013),(-.143,.004))],
                   flip=d<0)

def greenhouse(b,g):
    c=b.c
    start=c.top[0][0];end=c.top[-1][0]
    a,r,f,z=c.glass
    patterns=[]
    spans=[(start,a,PAINT),(a,r,GLASS),(r,f,PAINT),(f,z,GLASS),(z,end,PAINT)]
    glass=GLASS if g.lod<2 else 'Tint'
    for i,(l,h)in enumerate(c.windows):
        patterns.append((l,h,glass,i))
    ys=ordered([*[y for y in b.art[g.lod]if start<y<end],*[y for y,z0 in c.top],a,r,f,z,
        *[s for window in c.windows for s in window]])
    for i,(l,h)in enumerate(c.windows):
        for v in (.009,.024,.044,.069) if g.lod==0 else (.033,):
            ys.extend((l+v,h-v))
    ys=ordered(ys)
    us=[sin(a)for a in steps(nt(g,32,18,8),-pi/2,pi/2)]
    for l,h,key in spans:
        if h<=l+.0001:continue
        samples=[y for y in ys if l-.00001<=y<=h+.00001]
        if key==GLASS:key=glass
        if key==PAINT:
            horizontal(g,key,lambda u,y:b.roof(y,u),us,samples)
        else:
            split=.923 if b.car else .91 if c is pickup else .928
            inner=sorted([-split]+[u for u in us if abs(u)<split]+[split])
            outside=[split]+[u for u in us if u>split]
            banding=.012 if b.car else .018
            for s in (-1,1):
                horizontal(g,PAINT,lambda u,y:b.roof(y,u),[s*u for u in outside],samples,s<0)
                if g.lod!=2:
                    line(g,DARK,[b.roof(y,split*s,.002)for y in samples],.022)
                    line(g,RUBBER,[b.roof(y,(split-.023)*s,.003)for y in samples],.008)
            horizontal(g,key,lambda u,y:b.roof(y,u),inner,samples)
            for y in (l,h):
                line(g,DARK,[b.roof(y,u,.003)for u in inner],banding)
            if l==a and b.car and not g.lod:
                for t in steps(11,.11,.88):
                    points=[b.roof(mix(l,h,t),u,.00045)for u in steps(14,-split+.04,split-.04)]
                    line(g,'Demist',points,.00068)
            if l==f and not g.lod:
                for side in (-1,1):
                    end_wiper=side*.473-.367
                    arm=[b.roof(mix(l,h,t),u*side,.025) for u,t in ((.35,.973),(.31,.941),(.144,.904))]
                    # Two blades parked below the driver's sight line, following the curved screen.
                    blade=[b.roof(mix(l,h,.911-.018*cos(t*pi)),side*.42+t*.363,.018)for t in steps(12,-1,1)]
                    sweep(RUBBER,g,blade,.018,.013)
                    p=b.roof(mix(l,h,.969),side*.42+.236,.017)
                    g.rod(RUBBER,p,blade[6],.009,8)
                    g.rod(DARK,p-Z*.01,p+Z*.013,.019,10)
    # Quarter panels, window recesses, black B-pillars and glass seals are real strips.
    for s in (-1,1):
        def patch(k,yl,t0,t1,shift=0):
            count=nt(g,5,3,1) if type(t0)!=float else 2
            rs=[]
            for t in steps(count):
                row=[]
                for y in yl:
                    x0=t0(y) if callable(t0) else t0
                    x1=t1(y) if callable(t1) else t1
                    row.append(b.pillar(s,y,mix(x0,x1,t),shift))
                rs.append(row)
            g.grid(k,rs,flip=s<0)
        def between(left,right):return [y for y in ys if left-.00001<=y<=right+.00001]
        previous=start
        for l,h,k,i in patterns:
            if l>previous:
                section=between(previous,l)
                centre=i!=0
                patch(RUBBER if centre else PAINT,section,0.,1.)
                if centre:
                    patch(PAINT,section,.91,1.,.001)
                    if g.lod==0 and h-l>.5:
                        mid=(previous+l)*.5
                        line(g,DARK,[b.pillar(s,mid,u,.003) for u in steps(11)],.003)
            previous=h
            p=between(l,h)
            def window(y,upper):
                distance=min(y-l,h-y)
                round_h=.049 if upper else .029
                dr=round_h*(1-sqrt(max(0,1-unit(1-distance/round_h)**2)))
                gap=(.052 if upper else .025)+dr
                if b.car and i==0:gap+=(.042 if upper else .033)*unit(1-(y-l)/.24)**2
                if i==len(c.windows)-1:gap+=(.045 if upper else .025)*unit(1-(h-y)/.183)**2
                return min(.48,gap/max(.001,b.rise(y)))
            bot=lambda y:window(y,False)
            top=lambda y:1-window(y,True)
            patch(PAINT,p,0.,bot)
            patch(PAINT,p,top,1.)
            key='ShadeGlass' if c in (van,suv,pickup) and i!=len(c.windows)-1 and not g.lod else k
            patch(key,p,bot,top)
            if g.lod==2:continue
            base=[b.pillar(s,y,bot(y),.002)for y in p]
            rim=[b.pillar(s,y,top(y),.002)for y in p]
            seal=base+[b.pillar(s,h,t,.002)for t in steps(6,bot(h),top(h))]+rim[::-1]+[b.pillar(s,l,t,.002)for t in steps(6,top(l),bot(l))]
            line(g,RUBBER,seal,.014,True)
            if c in (sedan,coupe,suv)and not g.lod:
                line(g,CHROME,[v+X*s*.011-Z*.005 for v in base],.0055)
                if c is sedan:line(g,CHROME,[v+X*s*.009+Z*.009 for v in rim],.0042)
            if g.lod:continue
            if (i==0 and c is not sedan)or i==len(c.windows)-1:
                pillar=steps(8,bot(l),top(l))
                line(g,RUBBER,[b.pillar(s,l,t,.001)for t in pillar],.018)
        patch(PAINT,between(previous,end),0.,1.)
        if g.lod==0:
            line(g,RUBBER,[b.pillar(s,y,0,.001) for y in between(c.windows[0][0],c.windows[-1][1])],.004)
            drain=[b.roof(y,.899*s,.002) for y in between(r,f)]
            line(g,RUBBER,drain,.0085)
            if b.slab:
                front=f-.237;rear=r+.114
                rail=[b.roof(y,.839*s,.046)for y in steps(22,rear,front)]
                sweep(RUBBER,g,rail,.064,.043)
                for frac in (0,.51,1.):
                    p=b.roof(mix(rear,front,frac),.839*s)
                    g.block(RUBBER,p+Z*.034,(.087,.186,.089),.03)
                if s==1:
                    for frac in (.181,.829):
                        y=mix(rear,front,frac)
                        sweep(RUBBER,g,[b.roof(y,u,.076)for u in steps(18,-.842,.842)],.069,.026)
        if g.lod<2:mirror(b,g,s)
    if g.lod==0:
        if b.car or c is pickup:
            light=b.roof(a+.078,0,-.076) if b.car else b.roof(r+.023,0,-.003)-Y*.04
            g.block(PAINT if c is pickup else RUBBER,light,(.328,.078,.073),.028)
            g.block(RED,light-Y*.037,(.283,.017,.041),.008)
        else:
            spoiler=[b.roof(r+.023,u,.024) for u in steps(20,-.919,.919)]
            sweep(PAINT,g,spoiler,.189,.054)
            g.block(RED,spoiler[10]-Y*.089,(.363,.022,.035),.01)
            p=b.roof(mix(a,r,.087),-.014,.005)
            g.rod(RUBBER,p,p-Y*.061,.042,12)
            g.rod(RUBBER,p-Y*.061,p-Y*.067+X*.418+Z*.069,.013,8)
            g.rod(RUBBER,p-Y*.065+X*.169+Z*.041,p-Y*.069+X*.693+Z*.093,.012,8)
        if c is suv or c is pickup:
            p=b.deck(b.b-.561,-.924,True)
            g.rod(RUBBER,p,p+Z*.066,.017,10,.012)
            g.rod(NICKEL,p+Z*.053,p+V((0,-.035,.804)),.004,8,.0023)
        if c is coupe or c is sedan:
            p=b.roof(r+.143,0,.002)
            g.oval(PAINT,p,(.036,.075,.033),12,6)
            g.rod(RUBBER,p,p-Y*.144+Z*.117,.007,8,.004)

def mirror(b,g,s):
    c=b.c
    y=c.windows[-1][1]-(.204 if b.car else .178)
    t=.085/max(.165,b.rise(y))
    bracket=[b.pillar(s,y-.079,.094,.007), b.pillar(s,y+.163,.186,.008),b.pillar(s,y+.082,.691,.014),b.pillar(s,y-.033,.632,.013)]
    g.face(RUBBER,bracket,flip=s<0)
    anchor=b.pillar(s,y,t,.012)
    q=anchor+V((s*(.212 if b.truck else .168),-.039,.006))
    g.rod(RUBBER,anchor-X*s*.046,q-Z*.041,.033,9,.044)
    h=.09 if b.truck else .064
    w=.117 if b.truck else .103
    pts=corners(-w,w,-h,h,h*.64,4 if not g.lod else 2)
    def edge(y,scale):
        return [q+V((s*x*scale,y-.153*x,z*scale+.039*x))for x,z in pts]
    g.shell(RUBBER if c is pickup else PAINT,[edge(-.048,1),edge(-.013,1.02),edge(.02,.974),edge(.061,.778),edge(.095,.36)],flip=s>0)
    g.shell(RUBBER,[edge(-.045,1.02),edge(-.061,1),edge(-.062,.902)],False,flip=s<0)
    g.face(CHROME,edge(-.058,.906),flip=s<0)
    if not g.lod and c in (sedan,van):
        line(g,'Left' if s<0 else 'Right',[q+V((x*s,.072-.36*abs(x),-.023))for x in steps(7,.021,.097)],.005)

def panels(b,g):
    for d in (-1,1):
        if d<0 and b.c is pickup:
            cargo(b,g)
            continue
        front=d>0
        lo,hi=(b.c.top[-1][0],b.b) if front else (b.a,b.c.top[0][0])
        ys=ordered([lo,hi]+[y for y in b.art[g.lod] if lo<y<hi]+[y for y,h in b.c.belt if lo<y<hi])
        us=[sin(a)for a in steps(nt(g,56,32,16),-pi/2,pi/2)]
        horizontal(g,PAINT,lambda u,y:b.deck(y,u,front),us,ys)
        if g.lod==2:continue
        if front or b.car:
            for s in (-1,1):
                def join(y):return (.90-(.121 if b.car else .052)*unit((y-lo)/(hi-lo))) if front else (.703+.198*unit((y-lo)/(hi-lo)))
                ps=[b.deck(y,s*join(y),front)+Z*.002 for y in ys]
                u=s*join(b.cut(d))
                corner=mix(b.deck(b.cut(d),u,front),b.fascia(d,u,b.belt(b.cut(d))),.80)+Z*(.011*(1-u*u)+.002)
                if front:ps.append(corner)
                else:ps.insert(0,corner)
                line(g,DARK,ps,.0034)
                if g.lod==0:line(g,PAINT,[v-X*s*.007+Z*.001 for v in ps],.0035)
            if front:
                line(g,RUBBER,[b.deck(lo+.037,u,True)+Z*.002 for u in us if abs(u)<.921],.004)
                if not g.lod:
                    for s in (-1,1):g.oval(RUBBER,b.deck(lo+.136,.371*s,True),(.016,.023,.009),10,5)

def cargo(b,g):
    # Open Styleside box. Stamped steel wheel tubs intrude into the ribbed bed.
    a=b.a;z=-.817
    inner=.797
    floor=.817
    h=b.belt(a)
    for s in (-1,1):
        ps=steps(nt(g,26,12,4),a,z)
        rows=[[b.flank(s,y,b.belt(y)) for y in ps],
              [V((s*(inner+.058),y,b.belt(y)+.008))for y in ps],
              [V((s*inner,y,b.belt(y)-.005))for y in ps],
              [V((s*inner,y,floor))for y in ps]]
        g.grid(PAINT,rows,flip=s<0)
        if g.lod:continue
        sweep(RUBBER,g,[p+Z*.008 for p in rows[1]],.103,.017)
        for y in (a+.16,-1.84,z-.147):
            g.block(DARK,(s*(inner+.044),y,b.belt(y)+.017),(.054,.104,.012),.005)
            g.rod(NICKEL,(s*.763,y,1.18),(s*.802,y,1.18),.022,10)
        ys=steps(18,-1,1)
        g.grid(PAINT,[[V((s*x,b.c.rear+t*.523,floor+lift*max(0,1-t*t)**.54))for t in ys]
                      for x,lift in ((.598,0),(.601,.115),(.615,.183),(.647,.205),(.701,.213),(.802,.215))],flip=s>0)
        for y in (a+.175,z-.169):
            g.block(PAINT,(s*inner,y,1.047),(.089,.092,.454),.037)
    g.block(PAINT,(0,(a+z)*.5,floor-.033),(inner*2,z-a,.066),.024)
    for y in (z-.061,a+.041):
        g.block(PAINT,(0,y,(h+floor)*.5),(1.72,.1,h-floor+.013),.032)
        if not g.lod:
            for x in steps(8,-.716,.716):
                g.block(PAINT,(x,y+.048*(1 if y<-2 else -1),1.045),(.092,.027,.311),.011)
    if g.lod:return
    g.block(RUBBER,(0,a+.024,h+.009),(1.699,.112,.026),.009)
    for x in steps(14,-.718,.718):
        g.block(PAINT,(x,(a+z)*.5,floor),( .049,z-a-.25,.031),.014)
    line(g,DARK,[V((x,z-.011,h+.011)) for x in steps(12,-.891,.891)],.01)
    g.block(PAINT,(0,z-.01,1.05),(1.82,.095,.493),.046)
