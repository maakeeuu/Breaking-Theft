"""Fittings, racks and stock for Canyon Outfitters. Measurements in metres."""
from yardage import *
from mercantile import *

def shoes(g,c,key,angle=0,heel=.214):
    # Stitch lines are in the leather map. The sole and upper use different
    # profiles so the toe bends up and the heel sits flat on the shelf.
    g.group(c,(0,0,angle))
    outline=[(.04,.137),(.06,.099),(.058,.013),(.069,-.067),(.058,-.134),
             (.037,-.169),(.013,-.179),(-.031,-.171),(-.057,-.141),(-.061,-.074),
             (-.052,.011),(-.054,.102),(-.033,.132),(.003,.141)]
    def edge(z,scale):return [(x*scale,y*scale,z+.016*max(0,-y/.18)**3) for x,y in outline]
    g.shell('Rubber',[edge(.004,.95),edge(.013,1),edge(.032,.998)])
    g.shell('Sand',[edge(.032,1.003),edge(.04,.993)],False)
    shape=[[(x*w,y,d+.016*max(0,-y/.18)**3)for x,y in outline] for w,d in ((.97,.039),(.94,.069))]
    n=len(outline)
    for z,cy,dx,dy in ((.109,.007,.062,.105),(.155,.053,.06,.074),(heel,.062,.061,.071),(heel+.006,.061,.05,.058)):
        shape.append([(.003+dx*cos(a),cy+dy*sin(a),z)for a in steps(n,.88,.88-2*pi)[:-1]])
    leather={'Oxide':'Oxblood','Tobacco':'Upholstery','Ink':'CoalHide','Oat':'BuffHide'}[key]
    for row,(a,b) in enumerate(zip(shape,shape[1:])):
        for i in range(n):
            j=(i+1)%n
            if 2<=row<=3 and 4<=i<=6:continue
            g.face(leather,[a[i],a[j],b[j],b[i]],flip=True)
    inner=[(x*.92,.062+(y-.062)*.84,z-.048) for x,y,z in shape[-1]]
    g.shell('Matte',[shape[-1],inner])
    # Padded tongue. Lace crossings, eyelets and the tongue seam share a normal chart.
    tongue=[]
    for v,row in enumerate(shape[2:5]):
        tongue.append([(row[k],(.008+.984*(7-k)/3,.007+.986*v/2)) for k in range(7,3,-1)])
    patch(g,'Laces',tongue)
    g.block('Leather',(0,.134,heel-.003),(.019,.011,.068),.004)
    g.group()

def stockwall(kit,side):
    g=Part()
    # Freestanding clinched steel uprights. Keep shelves flush to the wall.
    x=side*10.699
    for i in range(5):
        y=2.21+i*2.176
        for sign in (-1,1):
            yy=y+sign*1.011
            g.block('DarkSteel',(x+side*.33,yy,1.527),(.091,.059,2.788),.006)
            g.rod('AgedGold',(x-side*.29,yy,.12),(x-side*.29,yy,2.92),.027,8)
            g.block('DarkSteel',(x,yy,2.867),(.74,.055,.063),.008)
        for z in (.25,.772,1.294,1.816,2.338):
            g.block('Cedar',(x,y,z),(.724,2.028,.05),.01)
            g.block('AgedGold',(x-side*.361,y,z),(.008,2.023,.022))
            for s in (-1,1):g.block('DarkSteel',(x,y+.947*s,z-.055),(.68,.061,.07))
            g.block('Paper',(x-side*.374,y-.61,z),(.013,.146,.069))
            decal(g,4+(i+side)%4,(x-side*.381,y-.61,z),(0,-side*.142,0),(0,0,.064))
        kit.box('COL_Canyon_Shelf',(x,y,1.521),(.824,2.12,2.815))
    model(kit,'Interior_Shelves'+str(side),g)
    g=Part()
    rng=random.Random(301+side)
    for i in range(5):
        y=2.21+i*2.176
        for row,z in enumerate((.277,.799,1.321,1.843,2.365)):
            count=3 if row==4 else 4
            for j in range(count):
                yy=y+((j+.5)/count-.5)*1.964
                if row==4:
                    if j!=1:
                        g.block('Cedar',(x,yy,z+.128),(.527,.49,.254),.009)
                        for s in (-1,1):
                            g.block('DarkSteel',(x-side*.261,yy+.209*s,z+.125),(.022,.031,.256))
                    else:
                        word(g,('DENIM','WORK','BOOTS','TRAIL','BASICS')[i],'Teal',(x-side*.266,yy,z+.115),.539,.131,'ARIALNB',.012,1.067,-90*side)
                    continue
                if side==1 and i in (0,1,2):
                    if row==0 or (row==3 and j%2==1):
                        for stack in range(2 if row==0 else 1):
                            zz=z+.068+stack*.149
                            shoebox(g,(x+rng.uniform(-.041,.039),yy,zz-.068),j+row,-90+rng.uniform(-4,4))
                    else:
                        for k in (-1,1):shoes(g,(x+.041*k,yy+k*.097,z),('Oxide','Tobacco','Ink','Oat')[(j+i+row)%4],-89+rng.uniform(-12,10),.163+.036*row)
                else:
                    for m in range(rng.randint(2,5)):
                        folded(g,(x+rng.uniform(-.011,.011),yy,z+m*.074),(i*4+row+j+(m//4)+29+side)%16,
                               (-90 if side>0 else 90)+rng.uniform(-4,4))
    model(kit,'Interior_Stock'+str(side),g,33)

def dress_rails(kit):
    g=Part()
    for i,(x,y) in enumerate([(-6.48,4.27),(-6.48,7.23),(6.48,4.27),(6.48,7.23)]):
        bar(kit,g,'Rail'+str(i),x,y,3.994)
        for k in range(26):
            if (k*11+i*7)%23==4:continue
            dye=(k//4+i*4)%16
            rack_top(g,(x-1.752+k*.14,y,1.421),dye,72+4.6*sin(k*2.87),1 if i%2 else 2)
        g.block('Ink',(x,y-.126,1.698),(.813,.04,.29),.014)
        g.rod('AgedGold',(x,y,1.488),(x,y-.126,1.577),.016,10)
        word(g,['SHIRTS','WORK','TRAIL','LAYERS'][i],'Chalk',(x,y-.153,1.695),.617,.146,'ARIALNB',.005,1.121)
        if i in (0,3):price_banner(g,(x+(-1.07 if i==3 else .96),y-.24,2.786),1 if i==0 else 0)
    for s in (-1,1):
        for j in range(4):
            x=s*(2.646+2.139*j)
            y=1.858
            g.block('Cedar',(x,y,.534),(1.682,.802,.84),.038)
            g.block('Hemp',(x,y,.947),(1.701,.821,.037),.013)
            kit.box('COL_Canyon_WindowTable',(x,y,.542),(1.68,.798,.855))
            for k in range(3):
                xx=x+(k-1)*.477
                if k==1:
                    # High neck display form. Rest of the jersey drapes from it.
                    g.rod('DarkSteel',(xx,y,.965),(xx,y,2.089),.019,9)
                    g.rod('AgedGold',(xx,y,.961),(xx,y,.989),.17,12)
                    g.oval('Oat',(xx,y,2.109),(.071,.032,.141),12,5)
                    rack_top(g,(xx,y,2.177),(j*3+12+s)%16,0,1+j%2,False)
                else:
                    if j==3:shoes(g,(xx,y,.964),'Tobacco',k*14-17,.29)
                    else:
                        for t in range(3):folded(g,(xx,y,.965+t*.071),(15+s*k+j)%16,k*8-6)
    model(kit,'Interior_Hanging',g)
    # Centre island with a clear two metre central aisle.
    g=Part()
    for j in (-1,1):
        x=j*2.76
        y=6.125
        kit.box('COL_Canyon_Island',(x,y,.589),(1.288,3.011,.944))
        for z in (.236,.863):
            g.block('Bench',(x,y,z),(1.308,3.03,.094),.017)
            g.block('AgedGold',(x,y-1.521,z-.021),(1.294,.014,.026),.004)
            for dx in (-.641,.641):
                g.block('DarkSteel',(x+dx,y,z-.041),(.025,3.022,.052),.005)
        for dx in (-.579,.579):
            for dy in (-1.409,1.409):
                g.block('DarkSteel',(x+dx,y+dy,.475),(.076,.076,.731),.009)
                g.block('AgedGold',(x+dx,y+dy,.15),(.087,.087,.081),.011)
        rng=random.Random(301+j)
        for k in range(7):
            yy=y-1.185+k*.393
            for s in (-1,1):
                cloth=(k//2+5*s+7*j+23)%16
                if k==0 and s==-j:
                    card(g,(x+.289*s,yy,.914),0 if j>0 else 2,-20*j,1.11)
                else:
                    levels=rng.randint(2,5)
                    for h in range(levels):
                        pos=(x+.313*s+rng.uniform(-.019,.022),yy+rng.uniform(-.018,.016),.917+h*.065)
                        folded(g,pos,(cloth+h//3)%16,90+6.5*sin(k*13+h),.063)
                    if k%2:decal(g,4+cloth%4,V(pos)+V((0,-.039,.068)),(.066,.015,0),(-.012,.045,0))
                if k%2==0:
                    top=1 if (k+j*s)%3 else 2
                    for stack in range(top):
                        shoebox(g,(x+.312*s+rng.uniform(-.041,.037),yy,.289+stack*.186),cloth,j*2.2+stack*2,True)
    model(kit,'Interior_Tables',g)

def register(kit):
    g=Part()
    x,y=-5.82,10.36
    kit.box('COL_Canyon_CashStand',(x,y,.679),(4.516,1.047,1.13))
    g.block('Cabinet',(x,y,.615),(4.42,.97,1),.027)
    g.block('Slate',(x,y,.168),(4.483,1.021,.096),.015)
    for i in range(25):
        g.block('Teak',(x-2.117+.1764*i,y-.49,.651),(.014,.028,.858))
    g.block('Walnut',(x,y,1.137),(4.58,1.056,.087),.019)
    g.block('Teal',(x,y-.526,.684),(1.962,.047,.622),.016)
    word(g,'CANYON','Marquee',(x,y-.568,.707),1.532,.313,'georgiab',.028)
    g.block('Ink',(x,y,1.238),(.772,.526,.094),.022)
    g.block('Brushed',(x,y-.26,1.24),(.646,.028,.062),.004)
    g.block('Matte',(x,y-.272,1.247),(.296,.016,.011))
    # CRT point-of-sale terminal, till, articulated display and card reader.
    g.block('Cloud',(x,y,1.492),(.515,.409,.436),.049,(-9,0,0),4)
    g.block('Ink',(x,y+.205,1.477),(.445,.041,.33),.018,(-9,0,0))
    for j in range(11):g.block('Dust',(x-.165+.03*j,y-.207,1.593),(.012,.036,.093),.004,(-9,0,0))
    g.rod('DarkSteel',(x-.521,y-.144,1.16),(x-.521,y-.144,1.686),.031,9)
    g.block('Ink',(x-.521,y-.144,1.691),(.432,.108,.151),.021)
    word(g,'0.00','LED',(x-.421,y-.201,1.693),.167,.061,'ARIALNB',.003)
    rx=x+.516
    g.block('Matte',(rx,y-.322,1.251),(.139,.201,.102),.016,(27,0,0))
    g.block('Jade',(rx,y-.294,1.325),(.099,.067,.006),0,(27,0,0))
    for i in range(4):
        for j in range(3):
            g.block('Paper' if i!=3 else ['Oxide','Hemp','Jade'][j],(rx+(j-1)*.03,y-.337-.019*i,1.307-.0098*i),(.021,.014,.006),.002,(27,0,0))
    g.block('Cloud',(x+.838,y+.089,1.314),(.251,.314,.273),.039)
    g.block('Charcoal',(x+.838,y+.089,1.452),(.197,.019,.012))
    g.block('Chalk',(x+.838,y+.107,1.495),(.127,.003,.098),0,(-20,0,0))
    for i in range(2):
        px=x-1.579+i*.319
        for j in range(3-i):
            folded(g,(px,y,1.185+j*.076),4+i*3,90)
    pot(g,(x+1.732,y,1.183),.42,38)
    card(g,(x+1.276,y-.242,1.185),3,14,.91)
    shoebox(g,(x-1.534,y-.247,1.19),2,-9)
    g.block('Teal',(x,14.078,2.514),(6.737,.124,1.77),.036)
    stamp(g,x,13.967,2.723,1.03)
    word(g,'CANYON OUTFITTERS','Marquee',(x,13.965,2.022),4.821,.311,'georgiab',.021)
    for i in range(10):
        xx=x-2.84+.636*i
        g.block('Cabinet',(xx,13.743,.775),(.613,.734,1.324),.011)
        g.rod('AgedGold',(xx,13.364,1.201),(xx,13.34,1.201),.023,8)
        if i%3==0:
            for j in range(2):folded(g,(xx,13.732,1.443+j*.074),i+j,0)
    kit.box('COL_Canyon_Cabinets',(x,13.747,.775),(6.395,.747,1.324))
    kit.point('Clerk',(x+1.091,11.488,.111),180)
    kit.point('Checkout',(x,9.189,.109))
    model(kit,'Interior_Register',g)

def fitting(kit):
    g=Part()
    # Full depth alcoves with curved curtains. The centre bay faces south.
    for i,x in enumerate((2.06,5.21,8.36)):
        for y in (11.62,13.87):
            g.block('DarkSteel',(x,y,1.51),(.065,.064,2.822),.008)
        box(kit,g,'Partitions','Cedar',(x,12.746,1.503),(.094,2.33,2.733),.018)
        g.rod('AgedGold',(x-.071,12.56,2.016),(x-.149,12.56,2.016),.021,10)
        g.oval('AgedGold',(x-.15,12.56,2.03),(.024,.026,.042),8,4)
        g.block('AgedGold',(x,11.551,1.588),(.144,.04,2.701),.011)
    for i,x in enumerate((3.635,6.785)):
        g.rod('AgedGold',(x-1.583,11.598,2.755),(x+1.583,11.598,2.755),.029,12)
        for side in (-1,1):
            # Real folds change silhouette. Use a single cloth chart over them.
            grid=[]
            width=.394 if i==0 else .282
            for t in steps(16):
                row=[]
                for u in steps(32):
                    xx=x+side*(1.498-width*u*(.85+.22*t+.094*sin(4*t)))
                    yy=11.6+.068*cos(8*pi*u+.72*t)*(.843+.3*t)+sin(2.77*t)*u*.064
                    zz=2.706-2.472*t+.017*sin(11*u+4*t)
                    row.append(((xx,yy,zz),(.61*u,2.47*(1-t))))
                grid.append(row)
            patch(g,'Cloth' if i==0 else 'Drape',grid,side<0)
            for k in range(5):g.path('AgedGold',[(x+side*(1.487-k*width*.21),11.6+.048*cos(a),2.73+.05*sin(a))for a in steps(9,0,2*pi)],.005,5)
            kit.box('COL_Canyon_Curtain',(x+side*1.382,11.584,1.42),(.324,.169,2.552))
        g.block('Cloth',(x,12.766,.119),(2.899,2.419,.017),.008)
        for d in (-1,1):
            g.block('Cedar',(x+d*1.337,14.01,1.386),(.199,.127,2.534),.011)
            g.block('WarmTube',(x+d*1.093,13.98,1.69),(.036,.054,1.689),.017)
        g.block('Slate',(x,14.031,1.646),(2.17,.071,2.792))
        # The inset panel catches the real key lights behind the visitor.
        g.block('Bench',(x,13.973,1.615),(1.868,.044,2.363),.021)
        word(g,'CANYON','AgedGold',(x,13.94,2.448),1.121,.186,'georgiab',.015)
        g.block('Cedar',(x,13.668,.341),(2.081,.506,.47),.031)
        g.block('Upholstery',(x,13.646,.603),(2.063,.537,.109),.041)
        kit.box('COL_Canyon_Seat',(x,13.662,.383),(2.091,.548,.539))
        kit.point('Bay'+str(i),(x,12.575,.133),180)
        kit.point('Camera'+str(i),(x,9.3,1.17))
        kit.point('Key'+str(i),(x,11.064,2.78))
        kit.point('Down'+str(i),(x,12.632,3.32))
    for k in range(6):
        x=1.986+k*1.311
        g.block('Limewash',(x,11.573,3.277),(1.313,.24,.698))
    word(g,'FITTING ROOMS','Ink',(5.26,11.436,3.234),3.372,.274,'ARIALNB',.015,1.239)
    kit.box('COL_Canyon_Fascia',(5.27,11.56,3.28),(7.844,.24,.701))
    kit.point('Fitting',(5.21,10.579,.11))
    model(kit,'Interior_Fitting',g,51)

def ceiling(kit):
    g=Part()
    for i,x in enumerate((-5.7,5.7)):
        for j,y in enumerate((4.634,10.138)):
            kit.point('Fill'+str(i)+str(j),(x,y,2.71))
    for n,(x,y) in enumerate(((-5.75,11.38),(5.07,8.936))):
        g.rod('DarkSteel',(x-1.727,y,3.717),(x+1.727,y,3.717),.021,8)
        for dx in (-1.408,0,1.408):
            g.rod('DarkSteel',(x+dx,y,3.692),(x+dx,y,4.104),.016,8)
            g.rod('Brushed',(x+dx,y-.067,3.763),(x+dx,y+.162,3.688),.081,12)
            g.rod('Bulb',(x+dx,y+.162,3.688),(x+dx,y+.167,3.686),.071,12)
        kit.point('Wash'+str(n),(x,y+.239,3.643))
    for x in range(-10,11,2):
        g.block('Cedar',(x,7.77,3.981),(.124,13.287,.193),.011)
        for y in (2.41,7.31,13.741):g.block('DarkSteel',(x,y,3.973),(.151,.178,.227),.009)
    for x in (-7.791,0,7.791):
        g.rod('Brushed',(x,1.462,3.658),(x,13.984,3.658),.147,16)
        for y in range(2,14,2):
            g.rod('DarkSteel',(x,y,3.658),(x,y+.04,3.658),.16,16)
            g.rod('DarkSteel',(x,y,3.709),(x,y,3.965),.022,8)
    for i,x in enumerate((-8.812,-4.254,0,4.254,8.812)):
        g.rod('Ink',(x,1.892,3.448),(x,13.68,3.448),.033,8)
        for j,y in enumerate((3.35,6.726,10.006,12.58)):
            g.rod('DarkSteel',(x,y,3.181),(x,y,4.071),.019,8)
            g.rod('Ink',(x,y,3.167),(x,y,3.298),.194,15,end=.078)
            g.rod('Bulb',(x,y,3.147),(x,y,3.168),.17,15)
            if i%2==1 and j<3:kit.point('Pendant'+str(i)+str(j),(x,y,3.006))
            if i in (0,4) and j in (0,2):kit.point('Shelf'+str(i)+str(j),(x,y,3.038))
            if i==2 and j<3:kit.point('Aisle'+str(j),(x,y,3.034))
    g.block('Rubber',(0,2.679,.12),(2.863,1.723,.018),.008)
    for x in (-1.296,1.296):g.block('AgedGold',(x,2.681,.136),(.012,1.508,.008))
    for k in range(3):
        g.block('DarkSteel',(-10.662,7.33+1.38*k,2.966),(.148,1.151,.487))
    model(kit,'Interior_Rafters',g)

def tailoring(kit):
    print_shop(kit)
    g=Part()
    # Faded silkscreen, enamel wayfinding and a padded waiting bench.
    g.block('DarkSteel',(-.327,14.064,2.053),(3.672,.096,1.904),.019)
    g.block('Hemp',(-.327,14.009,2.053),(3.567,.016,1.813))
    g.label('Print',(-.327,13.994,2.053),(3.442,0,0),(0,0,1.723))
    g.block('Cedar',(-.277,13.344,.325),(2.108,.642,.359),.027)
    for j in range(3):
        g.block('Upholstery',(-.974+.7*j,13.349,.561),(.676,.647,.161),.06)
        g.block('Upholstery',(-.974+.7*j,13.668,.797),(.677,.123,.619),.049,(-9,0,0))
    for d in (-1,1):
        x=-.284+1.092*d
        g.block('Teak',(x,13.358,.462),(.097,.679,.653),.025)
    kit.box('COL_Canyon_Bench',(-.274,13.342,.427),(2.276,.653,.651))
    pot(g,(1.273,13.39,.109),1.3,24)
    kit.box('COL_Canyon_Agave',(1.273,13.392,.496),(.771,.768,.778))
    g.block('Teal',(-.327,14.053,3.368),(2.114,.061,.423),.019)
    word(g,'ALBUQUERQUE','Chalk',(-.327,14.005,3.371),1.867,.182,'ARIALNB',.012,1.117)
    model(kit,'Interior_Sandia',g)
    for s in (-1,1):
        # Broad skylight from the front glazing for Cycles preview.
        d=bpy.data.lights.new('Window bounce','AREA')
        d.shape='RECTANGLE';d.size=8.6;d.size_y=2.2;d.energy=382
        d.color=(.75,.864,1)
        panel=bpy.data.objects.new('Window bounce',d)
        kit.scene.collection.objects.link(panel)
        panel.location=(s*5.7,1.293,2.34)
        panel.rotation_euler.x=1.48
    for lamp in kit.points:
        key=lamp['key']
        if not key.startswith(('Pendant','Key','Down','Aisle','DisplayLamp','Shelf','Wash')):continue
        d=bpy.data.lights.new(key,'AREA')
        d.energy=41
        d.color=(1,.816,.666)
        d.size=.824
        d.spread=radians(141)
        lamp_ob=bpy.data.objects.new(key,d)
        kit.scene.collection.objects.link(lamp_ob)
        x,y,z=lamp['c']
        lamp_ob.location=(x,z,y)
        target=V((x,z,0))
        if key.startswith('Pendant'):
            d.energy=81 if key[-1]=='2' else 72
            target=V((x*.747 if key[-1]!='2' else x*1.14,z+.817,1))
        if key.startswith('Shelf'):
            d.energy=73;d.size=1.214
            target=V((x*1.194,z+.685,1.24))
        if key.startswith('Aisle'):
            d.energy=(23,21,59)[int(key[-1])]
            target=V((x,z+(3.786 if key[-1]=='2' else .1),1.713))
        if key.startswith('Wash'):
            d.energy=63 if key[-1]=='0' else 38
            d.color=(1,.91,.797);d.shape='RECTANGLE';d.size=3.68;d.size_y=.294
            target=V((x,z+2.49,2.1 if key[-1]=='0' else 3.04))
        if key.startswith('Key'):
            d.energy=43;d.color=(1,.89,.73);target=V((x,z+1.582,1.18))
        if key.startswith('Down'):d.energy=16
        if key.startswith('DisplayLamp'):
            d.energy=27;d.color=(.846,.926,1);d.size=1.54
        lamp_ob.rotation_euler=(target-lamp_ob.location).to_track_quat('-Z','Y').to_euler()

def dress(kit):
    yardage(kit)
    for side in (-1,1):stockwall(kit,side)
    dress_rails(kit)
    fitting(kit)
    register(kit)
    ceiling(kit)
    tailoring(kit)
