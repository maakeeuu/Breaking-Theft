"""Tyre moulds, rims, swept spokes, ventilated rotors and hub hardware."""
from press import *

def wheel(b,level=0):
    c=b.c
    g=Part(level)
    n=nt(g,52,24,14)
    w=c.tyre*.5
    R=c.radius
    r=c.rim
    spoke_count,studs,split,skew={pickup:(6,6,True,.009),suv:(5,6,False,0),sedan:(8,5,False,.006),coupe:(5,5,False,.022),van:(5,5,True,-.009)}[c]
    # wheel axis +X; the other side is reflected by turning the whole assembly.
    directions=[V((0,y,z))for y,z in circle(n)]
    def lathe(key,profile,close=False):
        rows=[[X*x+p*radius for p in directions]for x,radius in profile]
        g.shell(key,rows,False,close)
    tyre=[(-w*.86,r),(-w*.994,r*.24+R*.76),(-w*.912,R*.97),(-w*.77,R)]
    if not level:
        for i in (-1.5,-.5,.5,1.5):
            center=i*w*.346
            tyre.extend([(center-.006,R),(center-.003,R-.007),(center+.003,R-.007),(center+.006,R)])
    tyre+=[(w*.77,R),(w*.889,R*.986),(w*.96,R*.951),(w,R*.85+.15*r),
           (w*1.024,R*.45+r*.55),(w*.98,r+.019),(w*.93,r)]
    if level==2:tyre=[(-w*.9,r),(-w*.91,R),(w*.91,R),(w,r)]
    lathe('Tread',tyre,True)
    g.rod(DARK,(-w*.876,0,0),(w*.205,0,0),r,n)
    # Brake disc and dark barrel seen between spokes.
    lathe(NICKEL,[(-w*.845,r-.014),(w*.91,r-.013),(w*.956,r-.005),(w*.971,r+.006),(w*.885,r+.009),(-w*.845,r)],True)
    if level==2:
        g.rod(NICKEL,(w*.16,0,0),(w*.913,0,0),r*.975,n)
        return g
    g.rod('Rotor',(w*.18,0,0),(w*.47,0,0),r*.774,n)
    g.rod(DARK,(w*.43,0,0),(w*.51,0,0),r*.513,n)
    g.rod(NICKEL,(w*.439,0,0),(w*.716,0,0),r*.406,n)
    lathe(CHROME,[(w*.901,r-.027),(w*.959,r-.012),(w*.966,r-.003),(w*.938,r+.003)])
    if not level:
        for k in (.59,.672,.732):lathe('Rotor',[(w*.47,r*k),(w*.494,r*k+.002),(w*.47,r*k+.006)])
        for k in (.236,.668,.921):
            R1=mix(r,R,k)
            x=w*(.996 if k<.9 else .947)
            lathe('Tread',[(x,R1-.005),(x+.003,R1-.002),(x+.003,R1+.001),(x,R1+.004)])
        # Directional shoulder sipes meet the longitudinal rain channels.
        for j in range(52):
            t=2*pi*j/52
            a=V((0,cos(t),sin(t)))
            h=V((0,-sin(t),cos(t)))
            for d in (-1,1):
                def pt(t,y,r0):return a*r0+h*y+X*w*d*t
                edge=[pt(.563,-.011,R),pt(.763,.004,R+.00045),pt(.889,.006,R*.986+.0005),pt(.956,.01,R*.951)]
                band(g,DARK,edge,[v+h*.005 for v in edge],d<0)
                if d>0 and (j%13 in (0,1,2,4,5,6,7,9)):
                    # Raised mould markings on the sidewall.
                    g.face('Tread',[pt(1.039,u,mix(r,R,k))for u,k in ((-.008,.424),(.009,.424),(.009,.578),(-.008,.578))])
        lathe(CHROME,[(w*.718,r*.359),(w*.771,r*.31),(w*.766,r*.264)])
    for i in range(spoke_count):
        t=i*2*pi/spoke_count
        a=V((0,cos(t),sin(t)));h=V((0,-sin(t),cos(t)))
        for d in (-1,1) if split else (0,):
            rings=[]
            for j,(k,x,scale)in enumerate(((.282,.803,.86),(.449,.893,1.065),(.697,1.002,.86),(.87,.982,1.08),(.955,.924,1.53))):
                width=(.014 if split else .022 if c is sedan else .037 if c is suv else .029)*scale
                mid=X*w*x+a*r*k+h*(d*(k-.19)*.064+skew*sin(pi*k))
                profile=((-1,-.027),(.998,-.027),(.998,-.007),(.72,0),(-.77,0),(-1,-.006))
                if level:profile=((-1,-.026),(1,-.026),(1,0),(-1,0))
                rings.append([mid+h*(y*width)+X*z for y,z in profile])
            g.shell(NICKEL,rings)
            if not level:
                line(g,CHROME,[p[3]for p in rings],.0023)
                if c in (suv,coupe):line(g,'Rotor',[(p[3]+p[4])*.5+X*.0006 for p in rings],.0032)
    g.rod(NICKEL,(w*.717,0,0),(w*.849,0,0),.074,n)
    if not level:
        for j in range(studs):
            p=V((0,cos((j+.5)*pi*2/studs),sin((j+.5)*pi*2/studs)))*.052
            g.rod(DARK,p+X*w*.835,p+X*w*.864,.015,10)
            g.rod(CHROME,p+X*w*.864,p+X*w*.942,.011,6,.0095)
        g.rod(CHROME,(w*.845,0,0),(w*.932,0,0),.035,24,.031)
        g.rod('Rotor',(w*.932,0,0),(w*.945,0,0),.023,24)
        g.rod(RUBBER,(w*.856,.0,r-.021),(w*1.051,0,r-.028),.004,7)
    return g

def fixed_wheels(b,g):
    rim=wheel(b,g.lod)
    for s in (-1,1):
        for y in (b.c.front,b.c.rear):
            g.group((b.track*s,y,b.R),(0,0,180 if s<0 else 0))
            for k,f in zip(rim.keys,rim.f):
                g.face(k,[rim.v[j]for j in f])
    g.group()
