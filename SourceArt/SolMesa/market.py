"""Run once in station.py after the market shell. Blender X/Y are Unity X/Z.
All foreground stock, tags and fixture graphics share a single print sheet.
The floor starts 5 mm above the storefront slab. Keep the 2.76 m front
approach and cross-aisles on both sides of the shelves clear.
"""
paint('Goods','d4c8ae',.58)
co='Mercado'
def dress_market():
    rng=random.Random(44)
    front=(0,-1)
    def sign(i):return (512*(i%4),640+160*(i//4),512,160)
    def panel(i):return (256*i,960,256,160)
    def tag(i):return (1536+128*(i%4),960+80*(i//4),128,80)
    def brand(i):return (256*(i%8),320*(i//8),256,320)
    def bank(i):return (512*i,1120,512,416)
    tile,ceiling,mat,grille=[(512*i,1536,512,512) for i in range(4)]
    def art(rect,v,u0=0,u1=1,v0=0,v1=1):
        x,y,w,h=rect
        vs,fs,ss,uv=parts[co,'Goods']
        i=len(vs); vs.extend(v);fs.append((i,i+1,i+2,i+3));ss.append(False)
        for u,t in [(u0,v0),(u1,v0),(u1,v1),(u0,v1)]:
            uv.append(((x+5+u*(w-10))/2048,1-(y+5+(1-t)*(h-10))/2048))
    def card(rect,x,y,z,w,h,n=front):
        a=Vector((x,y,z));r=Vector((-n[1],n[0],0))*(w/2);b=Z*(h/2)
        art(rect,[a-r-b,a+r-b,a+r+b,a-r+b])
    def flat(rect,x,y,z,w,h,top=True):
        if not top:w=-w
        art(rect,[(x-w/2,y-h/2,z),(x+w/2,y-h/2,z),(x+w/2,y+h/2,z),(x-w/2,y+h/2,z)])
    def banner(number,x,y,z,w,n=front):
        h=w*.3125
        B('Dark',x,y,z,w+.041 if n[0]==0 else .058,w+.041 if n[0] else .058,h+.041)
        card(sign(number),x+.033*n[0],y+.033*n[1],z,w,h,n)
    # The visible front and back faces share the brand print. The narrow
    # returns sample the pack's background. Fluted bags use pinched seams.
    def pack(k,x,y,z,w,d,h,n):
        label=brand(k)
        sideways=Vector((-n[1],n[0],0))*(w/2)
        out=Vector((n[0],n[1],0))*(d/2)
        c=Vector((x,y,z))
        bag=k<4
        profile=[(0,.84,.42),(.18,.95,.94),(.8,.95,1),(1,1,.08)] if bag else [(0,1,1),(1,1,1)]
        last=None
        for t,width,depth in profile:
            p=c+Z*(h*t)+out*(t*.15 if bag else 0)
            r=sideways*width;f=out*depth
            corners=[p-r+f,p+r+f,p+r-f,p-r-f]
            if last:
                for j in range(4):
                    m=(j+1)%4
                    art(label,[last[j],last[m],corners[m],corners[j]],0,1 if j%2==0 else .06,old,t)
            last=corners;old=t
        art(label,last,0,1,.95,1)
    def can(k,x,y,z,r,h):
        for j in range(8):
            a=pi*(j-1)/4;b=a+pi/4
            def p(t):return Vector((x+r*sin(t),y-r*cos(t),z))
            u=((j+1)%4)*.25
            art(brand(k),[p(a),p(b),p(b)+Z*h,p(a)+Z*h],u,u+.25)
        C('Steel',x,y,z+h,r,.009,8)
    # Vinyl tiles below a suspended grid. Single-sided planes face the room.
    for i in range(16):
        for j in range(5):
            x=-10.875+i*1.45;y=8.09+j*1.48
            flat(tile,x,y,.105,1.45,1.48)
            flat(ceiling,x,y,3.789,1.45,1.48,False)
    flat(mat,0,8.48,.112,2.14,1.58)
    for x in [-8.7,-2.9,2.9,8.7]:
        B('Ivory',x,11.38,3.76,.73,.68,.054)
        flat(grille,x,11.38,3.73,.63,.59,False)
    for s in [-1,1]:
        B('Teal',11.545*s,11.18,2.77,.044,7.36,.40)
        B('Amber',11.542*s,11.18,3.02,.049,7.36,.073)
        B('Dark',11.552*s,11.18,.212,.04,7.36,.216)
        for y in [9.5,13.2]:
            B('Steel',s*6,y,3.734,9.74,.36,.086)
            for i in range(5):
                B('Ivory',s*6+(i-2)*1.923,y,3.665,.046,.33,.077)
        # Camera on a short arm overlooking each half of the sales floor.
        C('Steel',s*8.46,7.98,3.61,.046,.38)
        B('Ivory',s*8.46,8.05,3.34,.174,.35,.157)
        pipe('Dark',[(s*8.46,8.18,3.34),(s*8.46,8.275,3.32)],.068,10)
    # Four gondolas. Edge strips, tickets and facing stock face the customer.
    # Side and end aisles are at least 1.65 m wide between island fixtures.
    for rack,x in enumerate((-7.76,2.4,5.25,8.1)):
        y=10.82
        B('Dark',x,y,.208,.88,2.44,.20)
        B('Ivory',x,y,.955,.075,2.19,1.36)
        for s in [-1,1]:
            B('Steel',x,y+s*1.07,.954,.12,.064,1.38)
            B('Teal',x,y+s*1.115,.9,.925,.063,1.30)
            B('Amber',x,y+s*1.151,1.5,.926,.024,.044)
            for level in range(4):
                z=.298+.325*level
                B('Ivory',x,y,z,.99,2.22,.043)
                B('Teal',x+s*.486,y,z,.027,2.21,.055)
                B('Ivory',x,y+s*1.194,z,.924,.17,.044)
                B('Dark',x,y+s*1.274,z,.94,.019,.053)
                for k in range(4):
                    card(tag((k+level)%8),x+s*.504,y-.816+.548*k,z,.097,.043,(s,0))
                for k in (-1,1):
                    card(tag(level),x+k*.235,y+s*1.287,z,.10,.043,(0,s))
                for k in range(12):
                    # A couple of absent facings per bay, clustered by flavour.
                    if rng.random()<.085:continue
                    product=((rack+level+(s>0))%2)*4+(k//3+level+rack)%4
                    size=.222+.014*(product%4)
                    pack(product,x+s*rng.uniform(.31,.361),y-.966+k*.176,z+.022,.159,.155,size,(s,0))
                for k in range(5):
                    pack((rack+level+k//3)%8,x+(k-2)*.173,y+s*1.204,z+.022,.154,.104,.239,(0,s))
        # Central plinth and printed crown over each bay.
        B('Teal',x,y,1.596,.197,2.12,.11)
        B('Amber',x,y,1.658,.212,2.14,.033)
        signId=(7,4,5,4)[rack]
        for dx in [-.27,.27]:
            B('Steel',x+dx,y-1.11,1.61,.025,.037,.24)
        banner(signId,x,y-1.11,1.829,.927)
    # Rear cooler bank. Narrow door frames, gaskets, pull handles, strip
    # lights and stocked lower tiers, with real cans behind the upper panes.
    def fridge(x0,bays):
        width=bays*1.06
        x=x0+width/2
        B('Dark',x,14.24,1.367,width,.97,2.52)
        B('Ivory',x,13.739,2.445,width,.072,.301)
        B('Teal',x,13.692,2.452,width,.061,.232)
        for j in range(bays):
            x=x0+.53+1.06*j
            # Recessed display layers sit forward of the black backing.
            for row in range(3):
                card(bank((j+row)%3),x,13.742,.678+row*.635,.992,.632)
                B('Steel',x,13.672,.354+row*.635,.994,.176,.027)
            for i in range(6):
                can(8+(j+i//3)%7,x+(i-2.5)*.136,13.656,1.645,.054,.21)
            for side in (-1,1):
                B('Steel',x+.506*side,13.601,1.315,.046,.106,1.99)
                B('Light',x+.469*side,13.649,1.315,.016,.018,1.85)
            B('Glass',x,13.562,1.316,.967,.009,1.922)
            B('Dark',x-.39,13.507,1.23,.035,.038,.793)
            for z in [.86,1.59]: B('Dark',x-.39,13.547,z,.036,.082,.046)
            card(grille,x,13.741,.223,.97,.162)
        for i in range(bays//4):
            banner(i%2,x0+width*(i+.5)/(bays//4),13.644,2.524,2.04)
    fridge(.40,10);fridge(-11.104,4)
    B('Teal',-.507,14.358,1.247,1.39,.682,2.288)
    B('Dark',-.507,13.998,1.254,1.21,.062,2.281)
    B('Ivory',-.507,13.941,1.215,1.08,.065,2.217)
    card(panel(0),-.507,13.903,1.724,.423,.244)
    B('Steel',-.927,13.858,1.114,.176,.108,.035)
    B('Teal',-3.934,14.211,1.395,5.32,.964,2.572)
    for x in (-5.785,-4.55,-3.315,-2.08):
        for z in (1.149,1.946):
            card(bank(3),x,13.724,z,1.214,.771)
        B('Steel',x,13.714,.637,1.214,.066,.135)
    # Checkout: drawer, pole display, keypad, bags, gum and receipt printer.
    x,y=-3.6,9.9
    B('Dark',x,y,.213,4.04,.89,.217)
    B('Teal',x,y,.672,4.14,.922,.824)
    B('Ivory',x,y,1.106,4.224,1.007,.085)
    B('Amber',x,y-.47,.847,4.152,.031,.081)
    face('Logo',(x,9.424,.562),1.462,.365)
    for dx in (-1.71,1.71):B('Steel',x+dx,y-.472,.557,.035,.043,.48)
    R('Dark',-3.45,9.98,1.214,.53,.44,.121,.041)
    R('Ivory',-3.45,9.994,1.345,.49,.362,.151,.039)
    C('Dark',-3.45,9.996,1.498,.031,.169)
    B('Dark',-3.45,9.99,1.67,.448,.102,.295)
    card(panel(4),-3.45,9.935,1.672,.397,.233)
    card(panel(4),-3.45,10.045,1.672,.397,.233,(0,1))
    R('Steel',-3.01,9.547,1.196,.157,.211,.091,.022)
    for i in (-1,0,1):
        for j in range(4):
            B('Dark' if j else ('Teal','Amber','Dark')[i+1],-3.01+i*.041,9.485+j*.043,1.25,.031,.029,.017)
    R('Dark',-4.008,10,1.235,.285,.312,.176,.03)
    B('Ivory',-4.009,10.08,1.378,.141,.02,.137)
    for i in range(7):
        B('Dark',-4.012,10.068,1.329+i*.014,.103,.007,.003)
    # A two-tier impulse display and a stray drink left beside the register.
    for j in range(2):
        B('Dark',-5.068,9.61+j*.238,1.183+j*.128,.884,.223,.063+j*.221)
        for k in range(6):
            pack((j+k//2+5)%8,-5.41+k*.137,9.605+j*.238,1.216+j*.241,.117,.15,.167,front)
    can(9,-2.68,10.036,1.15,.048,.155)
    for i in range(5):
        B('Ivory',-1.994,10.01,1.159+i*.017,.417,.609,.017)
    for p in (-4.365,-2.835):
        C('Steel',p,y,3.219,.012,1.126,6)
    banner(2,x,y,2.522,2.25)
    # Coffee bar with two urns, a dispenser, stackable cups, lids and trays.
    B('Dark',-11,10.8,.60,.769,4.218,.99)
    B('Ivory',-11,10.8,1.107,.855,4.313,.097)
    for j in range(4):
        B('Teal',-10.61,9.228+j*1.049,.621,.038,1.02,.788)
        B('Steel',-10.582,9.228+j*1.049,.905,.025,.322,.036)
    banner(3,-11.447,10.744,2.574,2.406,(1,0))
    for y in [9.152,9.781]:
        R('Steel',-11.05,y,1.225,.59,.489,.137,.045)
        C('Dark',-11.119,y,1.457,.113,.39)
        C('Steel',-11.119,y,1.811,.182,.502,16)
        C('Dark',-11.119,y,2.076,.19,.037,16)
        C('Dark',-11.119,y,2.126,.057,.091)
        B('Dark',-10.881,y,1.606,.152,.064,.067)
        C('Dark',-10.822,y,1.584,.03,.139)
        card(panel(2),-10.934,y,1.837,.186,.126,(1,0))
    B('Steel',-11.122,12.232,1.55,.489,1.112,.787)
    B('Dark',-10.86,12.232,1.461,.069,1.077,.484)
    for j in range(5):
        y=11.834+j*.199
        card(brand(8+j),-10.875,y,1.83,.183,.21,(1,0))
        C('Dark',-10.8,y,1.688,.034,.139)
    for i in range(3):
        y=10.391+i*.223
        C('Ivory',-11.034,y,1.326,.054,.346,10)
        for j in range(8):
            C('Teal',-11.034,y,1.317+j*.025,.058,.011,10)
        C('Ivory',-10.786,y,1.19,.062,.066)
    # ATM faces west, as does the hinged bagged ice chest.
    R('Dark',11.02,9.12,1.018,.835,.911,1.813,.052)
    card(panel(1),10.596,9.12,1.739,.712,.258,(-1,0))
    B('Steel',10.591,9.12,1.328,.043,.721,.462)
    card(panel(4),10.564,9.12,1.344,.451,.325,(-1,0))
    B('Dark',10.526,9.12,1.056,.169,.647,.046)
    B('Steel',10.578,9.12,.783,.079,.362,.074)
    R('Ivory',11.02,11.62,1.028,.927,2.178,1.839,.065)
    for s in (-1,1):
        y=11.62+s*.518
        B('Steel',10.542,y,1.125,.057,1,.991)
        B('Ivory',10.504,y,1.125,.03,.934,.924)
        card(panel(3),10.481,y,1.154,.701,.472,(-1,0))
        B('Dark',10.461,y-s*.373,1.087,.071,.036,.494)
        card(grille,10.55,y,.368,.786,.234,(-1,0))

dress_market()
co='Market'
