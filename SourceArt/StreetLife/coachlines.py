"""Hand plotted body stations in metres, road at Z=0, nose at +Y.

Stations are (distance along the road, outer shoulder height, shoulder-to-roof
edge height). The roof centre crown is specified separately. The five wheelbases
and overhangs are independent. None of the bodywork is read from existing meshes.
"""
from kiln import *
from dataclasses import dataclass
from bisect import bisect_right

@dataclass(frozen=True)
class Shape:
    name:str
    length:float
    width:float
    height:float
    radius:float
    tyre:float
    rim:float
    rear:float
    front:float
    sill:float
    corners:tuple
    belt:tuple
    top:tuple
    glass:tuple
    windows:tuple
    doors:tuple
    seat:tuple
    head:tuple
    colour:int

# 2006-08 F-150 SuperCab Styleside 6.5' bed, 145 in wheelbase.
pickup=Shape('Cobre',5.837,2.004,1.885,.391,.265,.216,-1.677,2.006,.334,(.196,.248),
    ((-2.73,1.295),(-1.75,1.303),(-.78,1.296),(.13,1.284),(.68,1.277),
     (.74,1.269),(.83,1.196),(.90,1.177),(1.24,1.177),(1.52,1.21),(2.21,1.183),(2.68,1.12)),
    ((-.817,0),(-.794,.303),(-.746,.481),(-.70,.511),(-.545,.529),(-.15,.539),
     (.46,.548),(.704,.533),(.831,.507),(1.06,.36),(1.454,0)),
    (-.811,-.749,.833,1.408),
    ((-.658,-.018),(.064,1.314)),
    ((-.725,-.735),(.031,.01),(1.342,1.296)),
    (-.468,.431,.877),(.765,.954),0)

# 2007 GMT900 short wheelbase full-size SUV.
suv=Shape('Alto',5.13,2.007,1.946,.397,.265,.226,-1.37,1.576,.317,(.222,.285),
    ((-2.36,1.276),(-1.69,1.265),(-.68,1.237),(.18,1.213),(.79,1.196),
     (1.25,1.183),(1.82,1.156),(2.28,1.095)),
    ((-2.339,0),(-2.307,.275),(-2.23,.52),(-2.16,.575),(-1.78,.595),(-1.11,.617),
     (-.22,.642),(.27,.621),(.449,.571),(.762,.359),(1.187,0)),
    (-2.337,-2.20,.442,1.124),
    ((-2.127,-1.288),(-1.207,-.232),(-.143,1.048)),
    ((-1.255,-1.197),(-.19,-.226),(1.069,1.018)),
    (-.455,.168,.899),(.718,.933),1)

# 2007-08 US Camry LE/XLE XV40.
sedan=Shape('Lucero',4.805,1.820,1.470,.332,.215,.203,-1.343,1.433,.198,(.308,.444),
    ((-2.105,.962),(-1.75,.978),(-1.31,.966),(-.52,.933),(.12,.913),
     (.87,.885),(1.35,.86),(1.68,.826),(1.972,.761)),
    ((-1.736,0),(-1.576,.093),(-1.296,.237),(-1.055,.338),(-.839,.405),(-.55,.452),
     (-.258,.471),(-.019,.466),(.179,.422),(.416,.321),(.769,.139),(1.033,0)),
    (-1.71,-.91,.197,.974),
    ((-1.278,-1.029),(-1.005,-.225),(-.144,.926)),
    ((-1.311,-1.068),(-.181,-.221),(.952,.915)),
    (-.414,.012,.523),(.615,.635),4)

# 2006-08 US Civic FG coupe, 2650 mm wheelbase.
coupe=Shape('Río',4.440,1.750,1.359,.316,.205,.211,-1.286,1.364,.164,(.311,.392),
    ((-1.92,.927),(-1.42,.938),(-.83,.913),(-.15,.858),(.51,.81),(1.21,.768),(1.57,.711),(1.83,.65)),
    ((-1.772,0),(-1.482,.108),(-1.032,.267),(-.661,.372),(-.346,.425),(-.09,.429),
     (.171,.385),(.565,.270),(.893,.151),(1.254,0)),
    (-1.716,-.907,.202,1.182),
    ((-1.304,-.552),(-.457,1.036)),
    ((-.496,-.57),(1.066,.946)),
    (-.398,-.042,.456),(.571,.566),8)

# 2008 North American Dodge Grand Caravan SXT, sliding rear doors.
van=Shape('Paseo',5.144,1.998,1.75,.343,.225,.203,-1.56,1.518,.223,(.197,.358),
    ((-2.385,1.048),(-1.83,1.033),(-.94,1.011),(-.053,.989),(.726,.969),(1.305,.934),(1.83,.905),(2.218,.836)),
    ((-2.374,0),(-2.306,.44),(-2.223,.574),(-2.14,.596),(-1.68,.618),(-1.211,.634),
     (-.589,.643),(-.169,.646),(.114,.591),(.46,.456),(.87,.244),(1.304,0)),
    (-2.364,-2.228,.18,1.235),
    ((-2.157,-1.358),(-1.28,-.189),(-.09,1.164)),
    ((-1.324,-1.23),(-.142,-.175),(1.181,1.088)),
    (-.47,.125,.724),(.759,.713),2)
models=(pickup,suv,sedan,coupe,van)

class Curve:
    """Shape-preserving cubic through chosen stations, no overshoot at extremities."""
    def __init__(self,pairs):
        self.x,self.y=zip(*pairs)
        dy=[(v-u)/(b-a)for a,b,u,v in zip(self.x,self.x[1:],self.y,self.y[1:])]
        self.m=[dy[0]]+[2*a*b/(a+b) if a*b>0 else 0 for a,b in zip(dy,dy[1:])]+[dy[-1]]

    def __call__(self,x):
        j=min(len(self.x)-2,max(0,bisect_right(self.x,x)-1))
        d=self.x[j+1]-self.x[j]
        t=unit((x-self.x[j])/d)
        return mix(self.y[j],self.y[j+1],t*t*(3-2*t))+d*t*(1-t)*((1-t)*self.m[j]-t*self.m[j+1])

class Lines:
    def __init__(self,c):
        self.c=c
        self.w=c.width/2
        self.l=c.length/2
        self.a=-self.l+c.corners[0]
        self.b=self.l-c.corners[1]
        self.belt=Curve(c.belt)
        self.rise=Curve(c.top)
        self.truck=c in (pickup,suv)
        self.car=c in (sedan,coupe)
        self.slab=c in (van,suv)
        self.R=c.radius
        self.rocker=c.sill
        self.track=self.w-c.tyre*.5-(.017 if self.car else .026)
        self.hole=self.R+(.039 if self.car else .084 if self.truck else .049)
        self.tuck=.167 if self.car else .121 if self.truck else .107
        self.width=Curve(((-self.l,-.074),(self.a,-.025 if self.car else -.01),(c.rear,-.007),(-.38,-.023 if c is pickup else -.011),
                          (c.front,-.007),(self.b,-.031 if self.car else -.014),(self.l,-.066)))
        self.height=max(self.belt(y)+self.rise(y) for y in steps(240,self.a,self.b))
        self.crown=c.height-self.height
        self.outer=.059 if self.car else .049
        self.windows=c.windows
        self.art=tuple(steps(n,self.a,self.b) for n in (82,39,16))
        self.seam=self.belt(0)-(.108 if self.car else .125)

    def cut(self,d):return self.b if d>0 else self.a

    def floor(self,y):
        return self.rocker+.039*unit(abs(y)/(self.l*.88))**5

    def arch(self,y):
        return min(abs(y-self.c.front),abs(y-self.c.rear))

    def bottom(self,y):
        q=self.arch(y)
        if q>=self.hole:return self.floor(y)
        return self.R+self.hole*sqrt(max(0.,1-(q/self.hole)**2))

    def side(self,y,z,offset=0):
        # Door skins are mildly convex below a tight shoulder break. The deep
        # lower return rolls under the sill. The crease follows the belt line.
        top=self.belt(y)
        h=top-self.floor(y)
        t=unit((top-z)/h)
        x=self.w+self.width(y)
        x-=self.outer*max(0.,1-sqrt(t*6))**2
        x-=.017*(t*2-1)**2*(1-t)
        x-=.092*t**9+.025*t*t
        x+=.006*math.exp(-((t-.155)/.044)**2)
        x-=.008*math.exp(-((t-.784)/.071)**2)
        q=self.arch(y)
        dr=math.hypot(q,max(z-self.R,0))-self.hole
        x+=(.039 if self.truck else .022)*unit(1-dr/(.119 if self.truck else .086))**1.25
        if self.truck and self.c is pickup:x-=.009*unit(1-abs(y+.84)/.03)
        return x+offset

    def flank(self,s,y,z,offset=0):
        return V((s*self.side(y,z,offset),y,z))

    def pillar(self,s,y,t,offset=0):
        start=self.belt(y)
        dz=self.rise(y)*t
        x=self.side(y,start)-self.tuck*(dz/.60)**1.37+.005*sin(pi*t)
        return V((s*(x+offset),y,start+dz))

    def roof(self,y,u,offset=0):
        end=self.pillar(1,y,1)
        left,right,lead,foot=self.c.glass
        wrap=unit((y-lead)/(foot-lead))
        # Steeper backlight on the trucks. Centre of a windshield bows in plan.
        bend=0.
        if y>lead:bend=.087*sin(pi*wrap)
        if y<right:bend=(-.007 if not self.car else -.056)*sin(pi*unit((right-y)/(right-left)))
        crown=self.crown+(.005 if self.car else .01)*sin(pi*unit(self.rise(y)/.56))
        if self.slab and y<right:crown*=.32+.68*unit((y-left)/(right-left))
        roll=(1-u*u)*.8+(1-u**8)*.2
        return V((u*end.x,y+bend*(1-u*u),end.z+roll*crown+offset))

    def deck(self,y,u,front):
        key=self.c.top[-1 if front else 0][0]
        span=self.cut(1 if front else -1)-key
        t=unit((y-key)/span) if abs(span)>.005 else 0
        z=self.belt(y)
        w=self.side(y,z)
        p=abs(u)
        crown=self.crown*(1-.28*t)
        if not front and self.slab:crown*=.32
        z+=crown*(1-.80*u*u-.20*u**8)
        if front:
            # Hood pins and shoulder ridge. Both die out before the windscreen.
            ridge=.62+t*(.16 if self.truck else .11)
            z+=((.032 if self.truck else .013)*math.exp(-((p-ridge)/.095)**2)
                -(.012 if self.truck else .007)*math.exp(-((p-ridge+.125)/.065)**2))*unit(t*7)*(1-p**16)
        elif self.car:z+=.021*unit((t-.71)/.29)**2*(1-p**6)
        return V((w*u,y,z))

    def fascia(self,d,u,z,offset=0):
        # Parametric end cap wrapping round into the fender. Positive offset is
        # normal to the surface, even on an indicator at the very outside edge.
        y=self.cut(d)
        p=abs(u)
        t=unit((z-self.floor(y))/(self.belt(y)-self.floor(y)))
        q=self.c.corners[1 if d>0 else 0]
        upper=unit((t-.488)/.512)
        under=unit((.46-t)/.46)
        recess=(.078 if self.car else .063)*upper**1.9+.105*under**2
        if self.truck:recess+=.033*unit((.22-t)/.22)
        w=self.side(y,z)
        turn=sqrt(max(0,1-p**4))
        convex=(1-.31*p*p) if self.car else (1-.08*p*p)
        k=(q-recess)*convex*turn
        return V((w*u+offset*u**5,y+d*(k+offset*turn),z))
