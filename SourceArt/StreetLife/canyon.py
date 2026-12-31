"""Canyon Outfitters. Street-facing store with functioning double entrance."""
from pathlib import Path
import sys
sys.path.insert(0,str(Path(__file__).parent))
from mercantile import *

FLOOR=.109
def parking(kit):
    g=Part()
    box(kit,g,'Parcel','CanyonAsphalt',(0,0,-.08),(39.5,35,.16))
    box(kit,g,'Walk','Limestone',(0,6.52,.05),(25.2,17,.1),.012)
    box(kit,g,'Floor','FloorTile',(0,7.77,.102),(22.55,13.43,.014))
    for x in range(-12,13,2):
        g.block('Dust',(x,-.493,.101),(.009,2.978,.002))
    for s in (-1,1):
        for i in range(5):
            x=s*(2.44+i*3.1)
            line(g,(x,-5.52,.0016),(.094,5.25))
            if i>=4:break
            xx=x+s*1.55
            pos=(xx,-3.69,.06)
            g.block('Limestone',pos,(1.83,.21,.128),.047)
            kit.box('COL_ParkingStop_Canyon',pos,(1.83,.196,.12))
            for d in (-1,1):
                g.rod('Lead',(xx+.63*d,-3.69,.118),(xx+.63*d,-3.69,.13),.017,10)
                g.block('Chalk',(xx+.63*d,-3.804,.073),(.105,.014,.052))
        line(g,(8.62*s,-8.12,.0016),(12.48,.093))
        line(g,(2.43*s,-11.305,.0016),(.105,6.31))
        for i in range(11):
            line(g,(2.02*s,-2.62-.537*i,.0016),(.81,.125),-29*s)
        # Angled driveway entrances either side of the planted strip.
        for x,w in ((-15.15,8.75),(0,11.38),(15.15,8.75)):
            if s<0:break
            box(kit,g,'Island','Limestone',(x,-15.86,.062),(w,2.28,.133),.06)
            g.block('Dust',(x,-15.86,.115),(w-.34,1.96,.041),.02)
            for i in range(3):
                xx=x+(i-1)*w*.276
                pot(g,(xx,-15.8,.129),1+.168*i,18+i)
        line(g,(8.2*s,-12.69,.002),(.146,2.04))
        for d in (-1,1):line(g,(8.2*s+.257*d,-12.69+.71*s,.0024),(.126,.806),43*s*d)
        for i in range(3):
            x=(1.87+i*4.97)*s
            g.rod('DarkSteel',(x,-1.31,.1),(x,-1.31,.941),.084,14)
            g.oval('Teal',(x,-1.31,.934),(.084,.084,.056),14,5)
            g.rod('Chalk',(x,-1.31,.779),(x,-1.31,.845),.085,14)
            g.rod('Lead',(x,-1.31,.105),(x,-1.31,.122),.128,12)
            kit.box('COL_Canyon_Bollard',(x,-1.31,.53),(.155,.155,.86))
        for j in range(3):
            x=s*(3.25+j*3.23)
            pot(g,(x,-.14,.11),1.004 if j!=1 else 1.21,j+13)
            kit.box('COL_Canyon_Planter',(x,-.14,.43),(.62,.62,.667))
    for y in (-7.15,-6.49,-5.83,-5.17,-4.51,-3.85,-3.19,-2.53):
        line(g,(0,y,.0019),(2.14,.284))
    for x in (-17.87,17.87):
        for y in range(-10,16,4):line(g,(x,y,.0018),(2.48,.11))
    for x in (-11.81,11.81):
        # Paired pole lights and bolted bases.
        for y in (-12.9,):
            g.rod('Limestone',(x,y,0),(x,y,.561),.263,12,end=.237)
            g.rod('Lead',(x,y,.548),(x,y,.618),.185,12)
            g.rod('DarkSteel',(x,y,.611),(x,y,5.62),.101,12,end=.063)
            for d in (-1,1):
                g.rod('DarkSteel',(x,y,5.34),(x+.48*d,y,5.58),.047,8)
                g.block('DarkSteel',(x+.62*d,y,5.61),(.69,.379,.122),.035)
                g.block('RailLamp',(x+.62*d,y,5.543),(.539,.328,.017),.006)
            kit.box('COL_Canyon_Lamp',(x,y,2.798),(.261,.261,5.59))
            kit.box('COL_Canyon_Pier',(x,y,.263),(.463,.463,.526))
            kit.point('PoleL' if x<0 else 'PoleR',(x,y,5.26))
    model(kit,'CanyonParcel',g)
    kit.point('StreetEntrance',(8.2,-17.5,0))
    kit.point('Parking',(7,-5.87,0))
    kit.point('Approach',(0,-3.54,.01))

def structure(kit):
    g=Part()
    for s in (-1,1):
        x=s*11.31
        box(kit,g,'Side','CanyonBrick',(x,7.805,2.273),(.324,13.722,4.35))
        g.block('Limewash',(x-.177*s,7.81,2.16),(.034,13.512,4.113))
        g.block('Slate',(x-.226*s,7.82,.219),(.091,13.425,.224),.011)
        box(kit,g,'Pier','CanyonBrick',(s*10.99,1.19,2.387),(1.01,.59,4.57))
        for z,w,d in ((.218,1.09,.131),(3.96,1.073,.115),(4.59,1.1,.139)):
            g.block('Limestone',(s*10.99,1.174,z),(w,.664,d),.017)
        # Four display windows and supporting mullions.
        for i in range(2):
            half=4.46
            x=s*(3.674+half*i)
            g.block('CanyonBrick',(x,1.176,.382),(half,.258,.546))
            g.block('Limestone',(x,1.156,.681),(half,.38,.081),.011)
            g.block('Window',(x,1.176,2.26),(half,.016,3.101))
            kit.box('COL_Canyon_Display',(x,1.172,2.09),(half,.156,3.956))
            for z in (.735,3.176,3.251,3.75):
                g.block('DarkSteel',(x,1.17,z),(half,.137,.056),.007)
            for t in (0,1,2,3):
                xx=x+(t/3-.5)*half
                g.block('DarkSteel',(xx,1.174,2.24),(.078,.158,3.096),.007)
                g.block('Nickel',(xx,1.088,2.229),(.016,.008,2.966))
        g.block('DarkSteel',(s*1.427,1.082,1.995),(.152,.247,3.796),.013)
    box(kit,g,'Back','CanyonBrick',(0,14.438,2.271),(22.78,.355,4.344))
    g.block('Limewash',(0,14.214,2.16),(22.403,.093,4.082))
    g.block('Slate',(0,14.13,.221),(22.37,.099,.251))
    box(kit,g,'Lintel','Limewash',(0,1.159,4.173),(22.923,.42,.811))
    g.block('DarkSteel',(0,1.085,3.056),(2.89,.216,.147))
    g.block('Teal',(0,1.105,3.438),(2.91,.158,.622))
    kit.box('COL_Canyon_Transom',(0,1.11,3.438),(2.91,.158,.777))
    word(g,'6900','Chalk',(0,1.007,3.42),.823,.312,'ARIALNB',.012,1.18)
    g.block('Rubber',(0,1.056,.118),(2.877,.319,.025),.012)
    for t in range(11):g.block('Nickel',(0,.929+t*.025,.131),(2.84,.009,.006))
    box(kit,g,'Roof','Roof',(0,7.765,4.225),(23.058,13.88,.283))
    for z,w,h in ((4.468,.181,.261),(4.643,.221,.102)):
        for s in (-1,1):
            g.block('Lead',(s*11.379,7.738,z),(w,13.785,h))
            g.block('Lead',(0,7.738+s*6.802,z),(22.87,w,h))
    for s in (-1,1):
        for i in range(4):
            xx=s*(2.06+2.106*i)
            g.block('Slate',(xx,4.56,4.48),(1.798,1.176,.111),.046,(0,0,0))
            for t in range(5):
                g.block('Lead',(xx+(t-2)*.34,4.56,4.539),(.02,1.189,.014))
        x=s*5.41
        g.block('Lead',(x,10.38,4.811),(2.38,1.75,.889),.062)
        g.block('DarkSteel',(x,10.38,5.275),(2.442,1.849,.073),.023)
        for i in (-1,1):
            g.rod('Matte',(x+i*.576,10.38,5.313),(x+i*.576,10.38,5.329),.49,26)
            for f in (0,.125,.25,.375):
                g.path('Lead',[(x+i*.576+(.48-f)*u,10.38+(.48-f)*v,5.342) for u,v in circle(21)],.006,5,True)
            for j in range(6):
                g.block('Lead',(x+i*.576,10.38,5.345),(.979,.016,.006),0,(0,0,30*j))
        for i in range(9):g.block('Matte',(x,9.5,4.571+i*.056),(1.95,.016,.028))
        g.path('Nickel',[(x,11,4.7),(x,12,4.7),(x,12.19,4.65),(x,12.19,4.217)],.078,9)
    model(kit,'CanyonBuilding',g)
    kit.point('DoorTrigger',(0,1.07,.113))
    for s,key in ((-1,'Left'),(1,'Right')):
        g=Part()
        x=.689*s
        g.block('Window',(x,.966,1.548),(1.301,.014,2.747))
        for side in (-1,1):g.block('DarkSteel',(x+.666*side,.966,1.556),(.061,.08,2.831),.008)
        for z,h in ((.241,.204),(1.276,.116),(2.906,.153)):
            g.block('DarkSteel',(x,.964,z),(1.396,.081,h),.006)
        g.block('Nickel',(x,.916,1.28),(1.3,.018,.063),.008)
        for t in range(9):g.rod('Chalk',(x-.553+t*.138,.951,1.455),(x-.553+t*.138,.958,1.455),.024,9)
        g.block('Teal',(x,.936,1.821),(.569,.016,.246),.006)
        word(g,'OPEN' if s<0 else 'DAILY','Marquee',(x,.916,1.819),.448,.117,'ARIALNB',.002,1.213)
        model(kit,'Canyon'+key,g)
        kit.box('COL_Canyon_Door'+key,(x,.96,1.56),(1.387,.088,2.84))

def frontage(kit):
    g=Part()
    # Standing-seam awnings, rounded valance with a contrasting welting.
    for s in (-1,1):
        cx=5.948*s
        for j in range(24):
            x0=cx-4.542+(9.084/24)*j
            x1=x0+9.084/24
            cloth='Teal' if j%4 else 'Ink'
            def fold(x,t):
                return V((x,.971-1.536*t,3.911-.81*t+.056*sin(t*pi)))
            rows=[[fold(x0,t),fold(x1,t)]for t in steps(4)]
            g.grid(cloth,rows)
            g.path('Teal',[row[0]+Z*.012 for row in rows],.0116,6)
            g.block('Ink',((x0+x1)/2,-.567,3.051),(x1-x0,.031,.13))
            g.rod('AgedGold',(x0,-.586,3.014),(x1,-.586,3.014),.012,6)
        for t in range(5):
            x=cx-4.41+t*2.205
            g.rod('DarkSteel',(x,1.076,3.872),(x,-.562,3.076),.038,10)
            g.rod('DarkSteel',(x,1.078,3.065),(x,-.548,3.076),.024,8)
            g.rod('Lead',(x,.725,3.069),(x,-.056,3.308),.016,6)
            if t==2:kit.point('DisplayLamp'+str(s),(x,2.053,3.317))
        for t in (-1,1):
            x=cx+2.214*t
            g.block('DarkSteel',(x,.356,3.076),(1.41,.138,.093),.013)
            g.block('WarmTube',(x,.356,3.027),(1.34,.101,.017),.006)
        g.block('Cedar',(s*3.6,.664,4.384),(.224,.478,2.24),.036)
    g.block('CanyonBrick',(0,.73,3.574),(3.36,.511,1.136))
    for s in (-1,1):
        g.block('Cedar',(s*1.615,.764,1.907),(.273,.424,3.676),.041)
        g.block('Limestone',(s*1.615,.754,.427),(.401,.546,.674),.02)
        g.block('AgedGold',(s*1.615,.743,.806),(.438,.57,.079),.016)
        g.block('AgedGold',(s*1.615,.744,2.911),(.384,.55,.114),.016)
        kit.box('COL_Canyon_EntrancePier',(s*1.615,.758,1.965),(.379,.521,3.77))
    # Marked storefront, matching number plate and canopy over the automatic doors.
    g.block('Teal',(0,.056,3.432),(3.649,1.753,.226),.039)
    g.block('AgedGold',(0,.052,3.532),(3.727,1.794,.057),.008)
    for x in (-1.158,1.158):
        g.rod('Bulb',(x,.117,3.321),(x,.117,3.314),.136,15)
        g.rod('AgedGold',(x,-.589,3.555),(x,.72,4.453),.023,8)
    word(g,'6900','Chalk',(0,-.84,3.437),.567,.134,'ARIALNB',.015,1.2)
    sign(kit,g,(0,.24,4.702))
    for x in (-4.2,-2.14,0,2.14,4.2):
        g.path('DarkSteel',[(x,.47,5.118),(x,.456,5.57),(x,.353,5.676),(x,-.522,5.676),(x,-.641,5.601),(x,-.641,5.491)],.028,9)
        g.rod('DarkSteel',(x,-.657,5.569),(x,-.589,5.318),.079,14,end=.227)
        g.rod('Bulb',(x,-.581,5.317),(x,-.579,5.313),.207,15)
    for s in (-1,1):
        for i in range(8):
            x=s*(2.218+i*.473)
            g.block('AgedGold',(x,1.04,2.617),(.245,.014,.017))
        word(g,'DENIM' if s<0 else 'BOOTS','Chalk',(s*8.112,1.055,2.627),2.139,.286,'georgiab',.018,1.27)
        word(g,'WORKWEAR' if s<0 else 'LEATHER','Chalk',(s*8.112,1.055,2.221),1.589,.173,'ARIALNB',.013,1.26)
    model(kit,'CanyonCanopy',g)
    # Freestanding road blade, with an opening for the western driveway.
    g=Part()
    for x in (-1.32,1.32):
        g.block('Cedar',(x,-15.86,2.496),(.226,.264,4.914),.019)
        g.block('CanyonBrick',(x,-15.86,.55),(.609,.642,.934),.046)
        g.block('Limestone',(x,-15.86,1.066),(.664,.696,.119),.031)
        kit.box('COL_Canyon_Sign',(x,-15.86,2.527),(.322,.322,5.011))
    g.block('AgedGold',(0,-15.88,3.63),(3.995,.36,2.04),.071)
    g.block('Teal',(0,-15.897,3.64),(3.869,.411,1.91),.046)
    for side in (-1,1):
        g.group((0,-15.897,0),(0,0,180 if side==1 else 0))
        word(g,'CANYON','Marquee',(0,-.235,3.937),3.161,.603,'georgiab',.028)
        word(g,'OUTFITTERS','Chalk',(0,-.235,3.364),2.682,.32,'ARIALNB',.026,1.22)
        word(g,'DENIM    /    BOOTS','Hemp',(0,-.235,2.971),1.884,.147,'arialbd',.023)
        stamp(g,0,-.25,4.762,.849)
    model(kit,'CanyonPylon',g)
    kit.point('SignLamp',(0,-16.29,4.293))

def main():
    kit=Kit('Canyon')
    finish(kit)
    parking(kit)
    structure(kit)
    frontage(kit)
    from stockroom import dress
    dress(kit)
    kit.save(file_arg())

if __name__=='__main__':main()
