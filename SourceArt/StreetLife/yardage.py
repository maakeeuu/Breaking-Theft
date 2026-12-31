"""Shared cloth atlas. The same fibres and dye lots dress the shelves and the fit room."""
from mill import *
from mercantile import TONES,corners

# cotton swatches are cut from a half-metre repeat
BOLTS=[
 ('Atlantic','436179','455568','BEAD8B','indigo'),
 ('Legacy','86482C','4B261F','DBB894','denim'),
 ('Rail','1D595A','113638','9BC5AF','solid'),
 ('Cholla','555F3C','535837','C4AB77','denim'),
 ('Oatmeal','C7B78E','8E8264','E8DABE','solid'),
 ('Night','212F44','374560','B4BCCA','indigo'),
 ('Bosque','9D4435','352D29','D3AF85','tartan'),
 ('Mist','A0B1B6','40515B','E8F0E7','oxford'),
 ('Wine','6D3546','331F2D','DD9272','gingham'),
 ('Asphalt','2C2E31','17171F','9F9C99','denim'),
 ('Harvest','C69346','79482A','F6DAA6','plaid'),
 ('Paloma','D0CFBE','53695B','F2EECE','stripe'),
 ('Motel','2E6159','64372F','DCC99F','plaid'),
 ('Pilot','374F65','172D37','89A0A3','window'),
 ('Sunset','BA562C','53382D','E6CC9D','jersey'),
 ('Tierra','AD815C','422B1C','D19E71','leather')
]
def fabric(key,base,shade,chalk,style,n=512):
    u,v=np.meshgrid(arr(n),arr(n))
    rng=np.random.default_rng(515+len(key))
    noise=rng.normal(size=u.shape).astype('f')
    pitch=104 if n==512 else 213
    weave=np.cos(2*pi*pitch*u)*np.cos(2*pi*pitch*v)
    wales=np.sin(2*pi*(pitch*u+pitch*.5*v))
    twill=wales+.35*np.sin(2*pi*(pitch*.5*u-pitch*v))
    warp=rng.normal(size=(1,n)).astype('f')
    weft=rng.normal(size=(n,1)).astype('f')
    gain=.023*noise+.017*weft+.011*warp
    top=.21*weave+.145*noise+.1*(weft+warp)
    m=np.full(u.shape+(3,),rgb(base),np.float32)
    def dye(col,amount):
        t=fade(amount)[:,:,None]
        m[:]=m*(1-t)+rgb(col)*t
    def line(x,c,w,f=.002):
        d=np.abs(((x-c+.5)%1)-.5)
        return fade((w-d)/f+.5)
    def band(x,centre,width):
        return line(x,centre,width)*.94+line(x,centre+width+.018,.004)+line(x,centre-width-.018,.004)
    if style in ('indigo','denim'):
        top+=twill*.38
        gain+=twill*.052+np.cos(u*2*pi*37+np.sin(2*pi*v*3))*.014
        dye(chalk,fade((noise-1.42)*.188))
    elif style=='solid':
        gain+=weave*.024
        top+=weave*.14
    elif style=='leather':
        gain+=.038*noise+.023*np.cos(v*37+np.sin(u*115))
        top=.203*noise+.144*np.cos(v*37+np.sin(u*115))
    elif style=='jersey':
        for y in (.16,.84):
            dye(chalk,line(v,y,.0167))
            dye(shade,line(v,y+.037,.006))
        top+=np.cos(u*2*pi*73)*.19
    else:
        for i,x in enumerate((u,v)):
            if style=='oxford' and i:continue
            t=fade(.49+.38*weave)
            if style=='tartan':
                a=band(2*x,.21,.136)
                b=band(2*x,.59,.056)
                dye(shade,t*(a+.59*b))
                dye(chalk,line(2*x,.213,.008)*.78+.4*line(2*x,.775,.014))
            if style=='plaid':
                dye(shade,band(x,.26,.115)*t+.45*t*band(x,.74,.073))
                dye(chalk,(line(x,.734,.011)+line(x,.51,.006)+line(x,.554,.006))*.83)
            if style=='gingham':
                dye(shade,line(x*5,.25,.25)*.414)
                dye(chalk,line(x*5,.755,.008)*.48)
            if style=='window':
                dye(chalk,(line(x*3,.5,.006)+.53*line(x*3,.465,.006))*.57)
            if style=='oxford':
                dye(shade,line(x*22,.5,.061)*.505)
                dye(chalk,line(x*22,.76,.039)*.54)
            if style=='stripe' and not i:
                dye(shade,line(x*7,.27,.12)*.699)
                dye(chalk,line(x*7,.483,.06))
    return rgba((1+gain[:,:,None])*m),top

def boot_trim(kit):
    u,v=np.meshgrid(arr(256),arr(512))
    grit=np.random.default_rng(744).normal(size=u.shape).astype('f')
    ht=.17*grit
    c=np.full(ht.shape+(3,),rgb('483124'),np.float32)
    metallic=np.zeros_like(ht)
    def ink(t,col,h):
        a=fade(t)
        c[:]=c*(1-a[:,:,None])+rgb(col)*a[:,:,None]
        ht[:]+=a*h
    seam=(abs(u-.5)>.433)&(np.sin(v*pi*99)>.0)
    ink(seam,'AA845F',.68)
    for i in range(6):
        y=.114+.154*i
        x=.211+.052*i/5
        ring=np.hypot(abs(u-.5)-(.5-x),2*(v-y))
        ink((.064-ring)*248,'BB8D4D',1.34)
        ink((.038-ring)*248,'130F09',-2)
        metallic[ring<.064]=.73
        if not i:continue
        for side in (-1,1):
            chord=distance(u,2*v,[(.5+side*(.5-x),2*y),(.5,2*y-.144),(.5-side*(.5-x+.01),2*y-.308)])
            ink((.044-chord)*170,'231909',-.39)
            ink((.026-chord)*330,'CCA261',1.48)
            ink((.019-chord)*330,'805633',.58)
            ink((.018-chord)*280*(np.sin(146*u+v*479)>0),'E3BE7D',.39)
            metallic[chord<.026]=0
    normal,mask=write_surface('CanyonWax',ht,.26+metallic*.46,.95,metallic,.76)
    textile(kit,'Laces',png('CanyonWax',rgba(c*(1+grit[:,:,None]*.044))),normal,mask,.76)

def yardage(kit):
    boot_trim(kit)
    dim=512
    atlas=np.empty((4*dim,4*dim,4),np.uint8)
    heights=np.empty((dim*4,dim*4),np.float32)
    for i,swatch in enumerate(BOLTS):
        image,h=fabric(*swatch,n=dim)
        l,t=i%4*dim,i//4*dim
        atlas[t:t+dim,l:l+dim]=image
        heights[t:t+dim,l:l+dim]=h
    # Hardware remains separate. These charts contain just soft goods.
    normal,mask=write_surface('Selvedge',heights,.239+heights*.04,.97,.0,.53)
    textile(kit,'Selvedge',png('Selvedge',atlas),normal,mask,.85)

def chart(dye,u,v):
    i=TONES.index(dye) if isinstance(dye,str)else dye
    return ((i%4+.013+.974*unit(u))*.25,(i//4+.013+.974*unit(v))*.25)

def weave(g,cells,stock,flat=False):
    # Reuse the dress form's local axes independent of hanger rotation.
    for j in range(cells,len(g.f)):
        if g.keys[j]!='Selvedge':continue
        samples=g.f[j]
        coords=[g.v[k]-g.offset for k in samples]
        if g.rotation is not None:coords=[g.rotation.transposed()@p for p in coords]
        for k,p in zip(samples,coords):
            g.uv[k]=chart(stock,.5+p.x*1.35+p.y*.163,
                          .5+p.y*2.15+p.z*.96 if flat else .892+p.z*.985-p.y*.334)

def rack_top(g,c,dye=0,yaw=0,kind=1,show_hook=True):
    # Folded shoulders, asymmetric rumple, tapered cuffs, raised neck binding.
    g.group(c,(0,0,yaw))
    if show_hook:
        hook=[(.051*cos(t),0,.033+.051*sin(t)) for t in steps(8,-.4,pi+1.43)]+[(0,0,-.076)]
        g.path('Nickel',hook,.005,5)
        g.path('Cedar',[(x,0,z)for x,z in [(-.238,-.172),(-.113,-.107),(0,-.076),(.113,-.107),(.238,-.172),(-.238,-.172)]],.011,5)
    start=len(g.f)
    def ring(r,d,z,k):
        return [V((x*r,y*d*(1+.155*sin(x*11+k))+.006*sin(8*k+6*x),z+.017*k*cos(x*9+k)))for x,y in circle(16)]
    body=[ring(*q)for q in (
        (.237,.04,-.77,1),(.239,.044,-.738,.94),(.213,.043,-.489,.64),(.222,.043,-.326,.41),
        (.234,.037,-.174,.2),(.183,.034,-.142,.1),(.102,.034,-.098,.03),(.084,.036,-.104,0))]
    g.shell('Selvedge',body,False)
    for s in (-1,1):
        cuff=kind==1
        g.shell('Selvedge',[[V((s*(r+x*w),y*d+a,z+.007*x))for x,y in circle(8)]for r,w,z,a,d in
          ((.19,.041,-.16,.0,.026),(.216,.056,-.216,.0,.051),(.241,.052,-.323,.002,.048),
           (.239,.049,-.369 if cuff else -.498,-.008,.044),(.237,.046,-.39 if cuff else -.72,-.021,.038))],False)
        if kind==2:
            g.face('Selvedge',[(0,-.054,-.181),(.13*s,-.068,-.214),(.094*s,-.032,-.085),(.036*s,-.039,-.103)])
    g.shell('Selvedge',[ring(.094,.042,-.13,.061),ring(.09,.044,-.088,0)],False)
    weave(g,start,dye)
    g.group()

def folded(g,center,dye,yaw=0,thick=.071):
    g.group(center,(0,0,yaw))
    start=len(g.f)
    def fold(w,d,z):
        return [V((x+.005*sin(21*y),y+.005*cos(46*x),z+.004*cos(31*x+7*y))) for x,y in corners(-w,w,-d,d,.047,2)]
    g.shell('Selvedge',[fold(.179,.133,0),fold(.193,.143,.012),fold(.19,.141,thick-.019),fold(.176,.13,thick)])
    g.shell('Selvedge',[fold(.169,.136,thick-.025),fold(.179,.145,thick-.014),fold(.166,.129,thick+.003)],False)
    weave(g,start,dye,True)
    g.group()

def print_shop(kit):
    # Three-colour silkscreen for the sales floor. The contour lines, ink
    # breakup, mesa shadows and painted sun are one UV-mapped print.
    x,y=np.meshgrid(arr(1024),arr(512))
    rand=np.random.default_rng(85531)
    sky=np.full(x.shape+(3,),rgb('D5A361'),np.float32)
    def paint(test,colour):sky[test]=rgb(colour)
    paint(y>.22,'E8C882')
    paint(y>.704,'D1BA80')
    paint(y>.735,'739994')
    paint(y>.802,'36625E')
    paint(np.hypot((x-.683)*2,y-.656)<.204,'F8E3A0')
    def land(pts,col,jitter=.005):
        top=np.interp(x,np.linspace(0,1,len(pts)),pts)
        paint(y<top+jitter*(np.sin(x*833)+.74*np.sin(x*318)+np.cos(x*1327)),col)
    land([.54,.56,.58,.64,.59,.65,.59,.54,.48,.5,.477,.533,.59,.562,.488,.467,.421,.501,.529,.527,.517,.457,.49],'B86D43')
    land([.396,.474,.49,.617,.591,.514,.422,.39,.42,.33,.406,.36,.33,.28,.39,.425,.487,.493,.503,.447,.39,.368,.38],'A14B2C')
    land([.39,.38,.43,.509,.532,.369,.31,.334,.296,.26,.29,.26,.273,.346,.331,.348,.372,.46,.39,.303,.236],'633F30')
    land([.193,.237,.251,.26,.174,.159,.191,.184,.236,.234,.215,.169,.152,.158,.18,.16,.17,.203,.196,.183,.163],'355754',.002)
    paint((y<.113+.043*np.cos(7*x)),'213D3A')
    ink=1+.031*rand.normal(0,1,x.shape)+.024*np.cos(y*1425)
    kit.material('Print','FFFFFF',0,.245,tex=png('SandiaPrint',rgba(ink[:,:,None]*sky)))
