"""Blender-built wearables, shop stock and handheld props. +Y is world forward."""
import sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).parent))
from kiln import *
from occupant import polish
from press import corners,sweep

def palette(kit):
    for k,color,metallic,smooth in (
        ('Indigo','243143',0,.19),('Canvas','897355',0,.22),('Russet','7F3327',0,.22),
        ('Ecru','D6C7AB',0,.25),('Olive','404F42',0,.21),('Welt','A89372',0,.27),
        ('Rubber','1B1A1B',.02,.377),('Zip','A99A7F',.64,.57),('Steel','DFDCD5',.84,.77),
        ('Lining','262221',0,.23),('Paper','D7BE8F',0,.15),('Leather','643C2A',0,.4),
        ('Shadow','101113',0,.34),('Screen','3A6564',.26,.81),('Straw','B49B68',0,.162),
        ('Suede','57493C',0,.26),('Coffee','4C2B22',0,.19)):
        kit.material(k,color,metallic,smooth)
    kit.material('Polarised','27242A',.15,.844,alpha=.83)

def baseball(g,key):
    # Low-profile six panel crown, matching dart lines, eyelets and curved peak.
    angles=circle(40)
    def ring(x,y,t):
        r=cos(t)**.74
        dip=.0043*sin(t*.71)*cos(6*math.atan2(y,x))
        return V((x*(.096*r+dip),y*(.111*r+dip)+.002*max(0,y),.109*sin(t)+.005*y*r))
    rows=[[ring(x,y,t)for x,y in angles]for t in steps(11,0,1.56)]
    g.shell(key,rows,False)
    for i in range(6):
        a=i*pi/3
        g.path('Welt' if key!='Indigo' else 'Lining',[ring(cos(a),sin(a),t)for t in steps(12,.004,1.516)],.0014,5)
        d=a+pi/6
        centre=ring(cos(d),sin(d),.568)
        normal=V((cos(d),sin(d),.41))
        g.rod('Zip',centre-normal*.002,centre+normal*.002,.0041,10)
        g.rod('Shadow',centre,centre+normal*.0022,.0023,9)
    g.oval(key,(0,0,.108),(.012,.012,.007),12,5)
    g.path('Lining',rows[0],.0034,7,True)
    def peak(t,q):
        return V((.092*t,.057+.045*(1-t*t)+q*(.042+.045*(1-t**4)),.009-.021*t*t-.024*q**1.73))
    brim=[[peak(t,q)for t in steps(26,-1,1)]for q in steps(7)]
    g.grid(key,brim)
    g.grid('Lining',[[v-Z*.004 for v in row]for row in brim],flip=True)
    g.path(key,brim[-1],.003,7)
    for s in (1,-1):g.path(key,[row[s if s==-1 else 0]for row in brim],.003,6)
    for q in (.813,.915):g.path('Welt',[peak(t,q)+Z*.0008 for t in steps(25,-.973,.973)],.00058,5)
    # Embroidered mountain with a small sunset.
    g.path('Ecru',[(-.033,.104,.042),(-.009,.095,.073),(.005,.109,.049),(.014,.098,.064),(.033,.104,.042)],.0024,6)
    g.oval('Russet',(.024,.097,.068),(.006,.003,.006),10,5)

def ranger(g):
    dirs=circle(48)
    ring=lambda a,b,h,dz=0:[V((x*a,y*b,h+dz*x**4-.007*y)) for x,y in dirs]
    g.shell('Straw',[ring(.099,.109,0),ring(.096,.108,.044),ring(.086,.098,.098),ring(.076,.085,.108),ring(.056,.067,.089)])
    brim=[ring(.091,.102,.007),ring(.123,.14,.006,.007),ring(.166,.184,-.011,.036),ring(.182,.208,-.02,.057),ring(.183,.208,-.024,.057)]
    g.shell('Straw',brim,False,flip=True)
    g.path('Welt',brim[-1],.0023,6,True)
    g.shell('Leather',[ring(.0995,.1095,.012),ring(.0985,.109,.039)],False)
    g.path('Welt',ring(.099,.109,.036),.001,5,True)
    g.block('Zip',(-.098,0,.028),(.006,.042,.024),.002)
    g.block('Leather',(-.101,0,.028),(.003,.032,.016),.001)
    for i in range(8):
        t=i/8
        g.path('Canvas',ring(.125+t*.054,.14+t*.062,.005-.023*t,.008+.044*t),.0006,4,True)

def knit_cap(g):
    def hoop(h,r):return [V((x*.096*r,y*.109*r,h))for x,y in circle(36)]
    rings=[hoop(z,r) for z,r in ((-.014,1),(.029,1.029),(.073,.989),(.11,.891),(.136,.654),(.148,.354),(.15,.077))]
    g.shell('Indigo',rings,False)
    g.shell('Indigo',[hoop(-.016,1.018),hoop(-.008,1.067),hoop(.044,1.054),hoop(.048,1.033)],False)
    for x,y in circle(64):
        g.rod('Lining',(x*.102,y*.116,-.011),(x*.101,y*.114,.043),.001,5)
    g.block('Leather',(-.025,.112,.014),(.045,.005,.033),.002,(0,0,14))
    g.rod('Ecru',(-.029,.113,.012),(-.029,.117,.012),.009,10)

def shades(g,sport):
    key='Rubber' if sport else 'Zip'
    for s in (-1,1):
        ps=corners(-.031,.031,-.023,.022,.011 if sport else .02,6)
        ring=[V((s*(.035+x),.003-.295*x,z-.005*(x/.031)**2+.09*x))for x,z in ps]
        g.path(key,ring,.003 if sport else .0018,7,True)
        g.face('Polarised',ring,flip=s>0)
        g.path(key,[(.063*s,-.005,.014),(.076*s,-.018,.012),(.084*s,-.116,.011),(.084*s,-.135,-.013)],.0037,7)
        g.rod('Steel',(.067*s,-.009,.014),(.071*s,-.012,.013),.0028,8)
    for h in (.007,.016):g.path(key,[(-.013,.009,h),(0,.014,h+.003),(.013,.009,h)],.002,6)

def pack(g,small=False):
    def bag(y,w,h,d):
        return [V((x,y,z+d))for x,z in corners(-w,w,-h,h,.052,5)]
    rings=[bag(-.025,.124,.18,0),bag(-.054,.151,.208,0),bag(-.14,.159,.219,.006),
           bag(-.19,.148,.207,.005),bag(-.218,.108,.18,.006)]
    g.shell('Olive',rings)
    for r in rings[1:4]:g.path('Lining',r,.005,7,True)
    for s in (-1,1):
        # Two fitted harnesses. The padded section follows the shoulder,
        # while the thinner webbing bends under the upper arm to the bag.
        spec=[(.077,-.054,.151),(.089,-.014,.186),(.105,.029,.207),(.106,.07,.208),
              (.106,.116,.199),(.108,.162,.169),(.112,.203,.118),(.118,.23,.065),
              (.132,.24,.004),(.147,.229,-.057),(.163,.201,-.107),(.182,.128,-.142),
              (.179,.058,-.155),(.13,-.049,-.176)]
        if small:
            spec=[(.077,-.054,.151),(.088,-.011,.188),(.102,.026,.212),(.101,.064,.209),
                (.1,.108,.188),(.104,.147,.152),(.112,.187,.109),(.111,.222,.063),
                (.125,.236,.009),(.134,.222,-.04),(.159,.196,-.085),(.177,.145,-.12),
                (.178,.063,-.149),(.13,-.053,-.177)]
        shoulder=[V((x*s,y,z))for x,y,z in spec]
        sweep('Lining',g,shoulder,.011,.033,X)
        sweep('Olive',g,shoulder[:10],.018,.046,X)
        for side in (-1,1):
            g.path('Canvas',[p+X*.02*side for p in shoulder[:10]],.0022,6)
            g.path('Canvas',[p+X*.013*side for p in shoulder[9:]],.0012,5)
        p=shoulder[8]+Y*.009
        g.block('Rubber',p,(.047,.013,.047),.004,(0,-7*s,0))
        g.block('Olive',p+Y*.006,(.032,.006,.029),.002,(0,-7*s,0))
        g.rod('Zip',p+V((-.018,.011,.002)),p+V((.018,.011,.002)),.0023,6)
        g.block('Leather',(.139*s,-.112,-.049),(.067,.119,.182),.032)
        g.rod('Rubber',(.139*s,-.128,.058),(.139*s,-.128,.081),.026,12)
        g.rod('Zip',(.129*s,-.159,.146),(.124*s,-.167,.106),.003,7)
    g.block('Canvas',(0,-.224,-.062),(.242,.056,.199),.026,segments=4)
    line=bag(-.251,.108,.088,-.062)
    g.path('Leather',line,.0033,6,True)
    g.rod('Lining',(-.107,-.252,-.015),(.108,-.252,-.015),.0031,6)
    g.block('Zip',(-.06,-.255,-.021),(.009,.007,.024),.003)
    g.path('Lining',[(-.061,-.106,.201),(-.042,-.106,.245),(.043,-.106,.245),(.060,-.106,.201)],.009,8)
    g.block('Leather',(0,-.222,.106),(.074,.006,.071),.002,(0,45,0))

def cup(g):
    def ring(w,z):return [V((w*x,w*y,z))for x,y in circle(24)]
    g.shell('Ecru',[ring(.028,-.075),ring(.031,-.071),ring(.041,.062),ring(.041,.07)])
    g.shell('Canvas',[ring(.034,-.042),ring(.04,.023)],False)
    for i in (-.042,.024):g.path('Welt',ring(.034 if i<0 else .04,i),.0014,6,True)
    g.shell('Coffee',[ring(.042,.061),ring(.045,.061),ring(.044,.072),ring(.038,.073),ring(.034,.083),ring(.027,.084),ring(.024,.078)])
    g.oval('Shadow',(0,.028,.083),(.009,.003,.002),10,4)
    g.oval('Russet',(0,.037,-.008),(.023,.002,.023),14,6)

def tote(g):
    shape=[(-.159,.05),(-.163,-.001),(-.162,-.058),(.163,-.058),(.164,-.006),(.161,.052)]
    low=[V((x,y,-.374))for x,y in shape]
    top=[V((x*(.948 if abs(y)<.01 else 1),.84*y,.013*cos(47*y+21*x)-.095))for x,y in shape]
    g.shell('Paper',[low,[p+Z*.019 for p in low],[mix(p,q,.38)+V((.004,.003,.007))for p,q in zip(low,top)],top],False)
    g.face('Paper',low,flip=True)
    g.path('Welt',top,.003,6,True)
    for s in (-1,1):
        g.path('Leather',[(x,s*y,z) for x,y,z in ((-.076,.046,-.131),(-.069,.043,-.061),(-.049,.011,-.004),(0,.005,.009),(.049,.011,-.004),(.069,.043,-.061),(.076,.046,-.131))],.005,7)
        g.block('Russet',(0,.059*s,-.249),(.321,.003,.046))
        g.rod('Welt',(-.143,.058*s,-.281),(.148,.058*s,-.281),.0025,6)

def mobile(g):
    g.block('Rubber',(0,0,0),(.053,.019,.106),.008,segments=3)
    g.block('Steel',(0,.009,.01),(.048,.003,.075),.0012)
    g.block('Screen',(0,.011,.021),(.043,.002,.043))
    for k in range(3):
        for j in range(3):
            g.block('Rubber',((k-1)*.014,.011,-.012-j*.011),(.011,.005,.007),.002)
    g.rod('Lining',(-.014,.012,.046),(.014,.012,.046),.002,6)
    g.rod('Indigo',(0,-.01,.028),(0,-.014,.028),.008,12)

def groom(g,style):
    """Author around the neutral jaw, keeping both mouth corners and the lips free."""
    from mathutils.bvhtree import BVHTree
    with bpy.data.libraries.load(str(PROJECT/'SourceArt/NpcCharacters/Male/NPCMale.blend'),link=False) as (info,dest):
        dest.objects=['NPM_02_Head']
    face=dest.objects[0].data
    morphs=face.shape_keys.key_blocks
    coords=[v.co.lerp(morphs['NPC_Jaw'].data[v.index].co,.54).copy()+
            (morphs['NPC_Cheek'].data[v.index].co-v.co)*.48 for v in face.vertices]
    tree=BVHTree.FromPolygons(coords,[tuple(f.vertices) for f in face.polygons])
    rnd=random.Random(1377)
    def trace(angle,h):
        d=V((sin(angle),-cos(angle),0))
        p=V((0,-.045,h))
        hit,n,_,_=tree.ray_cast(p+d*.24,-d,.225)
        if hit is None:return
        if n.dot(d)<0:n.negate()
        return V((hit.x,-hit.y,hit.z-1.6)),V((n.x,-n.y,n.z))
    for sign in (-1,1):
        limit=1.28 if style==0 else .307
        def lock(u,v):
            angle=limit*u
            start=1.534+.038*(angle/1.28)**1.43
            top=1.563+.039*unit((angle-.13)/.37)+.013*unit((angle-.5)/.5)+.063*unit((angle-1)/.28)**2
            if style: top=1.562-.009*u*u
            h=mix(start,top,v)
            p,n=trace(angle*sign,h) or trace(angle*sign,h+.007)
            growth=(.006+.011*(1-u)**2)*(.51+.49*(1-v)) if not style else .01
            p+=n*(growth*(.65+.35*sin(pi*v))+.0012)
            p.z-=growth*(1-v)*.49
            return p,n
        rows=[[lock(u,v)[0]for u in steps(41)]for v in steps(13)]
        g.grid('Whiskers',rows,flip=sign==1)
        for i in range(1250 if not style else 326):
            u,v=rnd.random(),rnd.random()
            p,n=lock(u,v)
            tangent=V((sign*cos(limit*u),-sin(limit*u),0))*.00067
            tip=p+V((rnd.uniform(-.002,.002),rnd.uniform(-.001,.001),-rnd.uniform(.003,.011)))+n*.001
            g.face(rnd.choice(('Whiskers','Taupe','Shadow','Whiskers')), (p-tangent+n*.0006,p+tangent+n*.0006,tip))
        if style:continue
        def lip(u,v):
            h=1.599+.008*v-.008*u**2
            p,n=trace((.018+u*.204)*sign,h)
            return p+n*(.0028+.0022*(1-v))
        g.grid('Whiskers',[[lip(u,v)for u in steps(13)]for v in steps(4)])
        for i in range(136):
            p=lip(rnd.random(),rnd.random())+Y*.0005
            g.face(rnd.choice(('Whiskers','Taupe','Shadow')),(p-X*.00052,p+X*.00052,p+V((sign*.001,.0008,-.003))))

def build():
    kit=Kit('Streetwear')
    palette(kit)
    kit.material('Whiskers','312520',0,.17)
    kit.material('Taupe','59443A',0,.19)
    for i,(name,make) in enumerate((
        ('Slate',lambda g:baseball(g,'Indigo')),('Clay',lambda g:baseball(g,'Russet')),
        ('Sage',lambda g:baseball(g,'Olive')),('Brim',ranger),('Knit',knit_cap),
        ('Sport',lambda g:shades(g,True)),('Aviator',lambda g:shades(g,False)),
        ('Rucksack',pack),('ToGo',cup),('Kraft',tote),('Flip',mobile),('RucksackS',lambda g: pack(g,True)),
        ('Trim',lambda g:groom(g,0)),('Chin',lambda g:groom(g,1)))):
        g=Part()
        make(g)
        ob=kit.put(name,g,((i%4)*.861,(i//4)*.717,.408))
        polish(ob.data,41)
    kit.save(file_arg())

if __name__=='__main__':build()
