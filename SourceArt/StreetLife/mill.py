"""Blender sewing tools: UV charts for the crown, woven surfaces and small trim.
The visor joins the cap along two shared edge loops. No overlay faces for embroidery.
"""
from kiln import *
from finishes import png

def rgb(code):return np.array(list(bytes.fromhex(code)),dtype=np.float32)
def fade(x):return np.clip(x,0.,1.)
def arr(n):return (np.arange(n,dtype='f')+.5)/n
def rgba(image):
    data=np.full(image.shape[:2]+(4,),255,np.uint8)
    data[:,:,:3]=np.clip(image,0,255)
    return data
def write_surface(file,height,polish,ao=1,metal=0,strength=.44):
    a,b=np.gradient(height)
    detail=np.stack((-b*strength,-a*strength,np.ones_like(a)),axis=2)
    detail*=1./np.linalg.norm(detail,axis=2,keepdims=True)
    mask=np.full(height.shape+(4,),255,np.uint8)
    mask[:,:,0]=np.clip(metal*255,0,255)
    mask[:,:,1]=np.clip(ao*255,0,255)
    mask[:,:,2]=0
    mask[:,:,3]=np.clip(polish*255,0,255)
    return png(file+'_Normal',rgba(127.5+127.5*detail)),png(file+'_Mask',mask)

def textile(kit,key,image,normal,mask,bump=1):
    m=kit.material(key,'FFFFFF',0,.23,tex=image,normal=normal,mask=mask,bump=bump)
    nt=m.node_tree
    bs=next(v for v in nt.nodes if v.type=='BSDF_PRINCIPLED')
    tex=nt.nodes.new("ShaderNodeTexImage")
    tex.image=bpy.data.images.load(str(ASSETS/normal),check_existing=True)
    tex.image.colorspace_settings.name='Non-Color'
    nm=nt.nodes.new('ShaderNodeNormalMap')
    nm.inputs['Strength'].default_value=bump
    nt.links.new(tex.outputs['Color'],nm.inputs['Color'])
    nt.links.new(nm.outputs['Normal'],bs.inputs['Normal'])

def distance(x,y,points):
    nearest=np.full(x.shape,1e3,np.float32)
    for (a,b),(c,d) in zip(points,points[1:]):
        dx,dy=c-a,d-b
        t=fade(((x-a)*dx+(y-b)*dy)/(dx*dx+dy*dy))
        nearest=np.minimum(nearest,(x-a-dx*t)**2+(y-b-dy*t)**2)
    return np.sqrt(nearest)

def sewing(kit):
    n=1024
    rng=np.random.default_rng(11641)
    u,v=np.meshgrid(arr(n),arr(n))
    # Crown coordinates are physical distances at the brim in mm.
    # Silhouette tapes, running stitches, pinholes and an embroidered crest
    # are part of the same PBR sample as the twill.
    x=(u-.5)/.96*664
    y=(v-.028)/.373*166
    crown=v<.43
    plain=(v>.432)&(v<.689)
    duty=lambda x:fade((np.abs((x+.5)%1-.5)-.123)*10)
    warp=np.sin(2*pi*(u*214+v*116))*np.cos(2*pi*v*216)
    grain=rng.normal(0,1,size=(n,n)).astype('f')
    fleck=(np.sin(2*pi*(v*166-u*92+np.sin(49*u+2*v)*.04))+.37*warp)*.63+.59*grain
    emboss=warp*.155+fleck*.296
    panels=((x/664*6)%1-.5)*110.66
    groove=crown*fade((1.83-np.abs(panels))/.96)
    seam=crown*np.exp(-((np.abs(panels)-3.36)/.72)**2)*duty(y*.34)
    trim=crown*np.maximum(np.exp(-((y-4.9)/.71)**2),np.exp(-((y-9.2)/.71)**2))*duty(x*.26)
    # Closely spaced rows follow the peak, including side turns.
    t=((u%.5)-.25)/.44
    q=(v-.45)/.208
    edge=np.minimum((.5-np.abs(t))*174,(1-q)*83)
    bill=plain*fade((q+.016)*70)
    for i in range(4):
        h=5.1+3.68*i
        trim+=bill*np.exp(-((edge-h)/.705)**2)*duty((174*t+83*q)/3.98)
    topstitch=np.maximum(trim,seam)
    seam_fold=np.exp(-(panels/5.5)**2)*crown
    edge_fold=np.exp(-(edge/3.5)**2)*bill
    # Eyelets between seams.
    r=np.sqrt(((x/664*6+.5)%1-.5)**2*95**2+(y-90)**2)
    hole=fade(2.94-r)*crown
    eye=fade(1.7-np.abs(r-3.63))*crown
    # The patch wraps with the crown curvature. Everything here has zero
    # effect on silhouettes, draw calls or the distance from the forehead.
    xx=x*(1-.00122*y)
    yy=(y-55)*.871
    a=distance(xx,yy,[(-33,-9),(-22,6),(-16,0),(-6,18),(6,2),(11,11),(31,-9)])
    b=distance(xx,yy,[(-26,-13),(26,-13)])
    c=distance(xx,yy,[(-18,-18),(16,-18)])
    crest=fade(2.47-np.minimum(a,np.minimum(b,c)))*crown
    sun=fade(5.78-np.hypot(xx-21,yy-12))*crown
    pin=np.clip(crest+sun,0,1)
    weave=.245*np.sin(y*3.411+x*1.173)
    emboss+=pin*(2.43+weave)+topstitch*1.75+eye*1.64-groove*1.34-hole*.83-edge_fold*.59
    shine=fade(.217+.022*grain+.056*topstitch+.127*pin+.21*eye-.086*hole)
    ao=fade(.983-groove*.165-hole*.68-.15*seam_fold-.11*edge_fold)
    # Lower part of the atlas is shared with the knit cap. Rib and leather
    # tab have their own normals, with the underside of the peak in shadow.
    knit=v>.697
    ribs=(np.cos((u-.02)*2*pi*68/.96)*.5+.5)**2
    knitlogo=knit*fade((.043-np.abs(u-.5))*800)*fade((.021-np.abs(v-.735))*780)
    gleam=fade(6.7-np.hypot((u-.5)*529,(v-.735)*595))*knit
    emboss+=knit*(ribs*1.98+.53*np.cos(2*pi*(v*163+u*51)))+knitlogo*2+gleam
    normal,mask=write_surface('Headwear',emboss,shine,ao,eye*.31,.58)
    for key,cloth,thread,badge in (
        ('Midnight','293748','6D7784','D6BC84'),('CanyonRed','883B2F','CE8F66','F3D5A2'),
        ('Joshua','506048','A49F75','F0E7CA')):
        tint=rgb(cloth)
        gain=(1+fleck*.077+np.sin(x*.056+y*.163)*.019-.25*groove-.065*edge_fold-.11*seam_fold-.058*(1-q)*bill)*ao
        gain*=1-.36*((u>.5)&plain)
        gain*=1+knit*(.186*ribs-.079)
        col=gain[:,:,None]*tint
        def paint(mask,color,factor=1):
            alpha=fade(mask)[:,:,None]
            col[:]=col*(1-alpha)+rgb(color)*alpha*factor
        paint(topstitch,thread)
        paint(crest,badge,(1+.31*weave)[:,:,None])
        paint(sun,'EB9652')
        paint(eye,thread,(.693+.158*warp)[:,:,None])
        paint(hole,'171C1A')
        paint(knitlogo,'794634')
        paint(gleam,badge)
        textile(kit,key,png(key,rgba(col)),normal,mask,.77)

def patch(g,key,rows,flip=False):
    for low,high in zip(rows,rows[1:]):
        for i in range(len(low)-1):
            poly=(low[i],low[i+1],high[i+1],high[i])
            g.face(key,[p for p,uv in poly],[uv for p,uv in poly],flip=flip)

def cap(g,key):
    # 72 divisions. The lower front strip becomes the bill instead of
    # layering an unrelated secondary surface over the front band.
    n=72;span=13;start=n//2-span;stop=n//2+span
    def crown(i,t):
        a=(i/n-.5)*2*pi
        x,y=sin(a),cos(a)
        r=max(0,cos(t))**.807
        seam=.0016*cos(6*a)*sin(2*t)
        p=V((x*(.096*r+seam),y*(.111*r+seam)+.0015*max(0,y),
             .1095*sin(t)+(.002*y+.0025*y*y-.0035*x*x)*r))
        return p,(.02+i/n*.96,.028+.373*t/(pi*.5))
    rows=[[crown(i,t) for i in range(n+1)] for t in (0,.044,.094,.174,.314,.457,.61,.763,.918,1.076,1.236,1.39,1.508,1.56)]
    patch(g,key,rows[1:],True)
    patch(g,key,[row[:start+1]for row in rows[:2]],True)
    patch(g,key,[row[stop:]for row in rows[:2]],True)
    for i in range(n):
        pp=[(p,(.25+p.x*.82,.652+p.y*.11))for p,uv in (rows[0][i],rows[0][i+1])]
        g.face(key,[V((0,0,.006))]+[p for p,uv in pp],[(.25,.65)]+[uv for p,uv in pp])
    def bill(i,q,up):
        # The first edge uses the exact crown vertices on each side.
        base=rows[up][i][0]
        u=(i-start)/(stop-start);x=u*2-1
        e=abs(x)**5
        end=V((.097*x,.192-.033*x*x-.022*e,-.016-.028*x*x+.00465*up+.0025*e))
        p=(1-q)*base+q*end
        p.x+=.004*x*sin(pi*q)
        p.x-=.0128*x*e*q**6
        p.z+=.0028*sin(pi*q)*(1-.59*x*x)
        return p,(.03+.44*u+.5*(1-up),.45+.208*q)
    upper=[[bill(i,q,1) for i in range(start,stop+1)]for q in steps(8)]
    lower=[[bill(i,q,0) for i in range(start,stop+1)]for q in steps(8)]
    patch(g,key,upper)
    patch(g,key,lower,True)
    for top,bottom,reverse in [(upper[-1],lower[-1],True),
         ([row[0]for row in upper],[row[0]for row in lower],True),
         ([row[-1]for row in upper],[row[-1]for row in lower],False)]:
        def edge(row,v):return [(p,(.03+.44*j/(len(row)-1),v)) for j,(p,uv) in enumerate(row)]
        patch(g,key,[edge(bottom,.664),edge(top,.679)],reverse)
    # The button is part of the silhouette, sampled from plain twill.
    def button(z,r):
        return [(V((sin(a)*r,cos(a)*r,z)),(.217+sin(a)*.008,.091+cos(a)*.008))for a in steps(n,-pi,pi)]
    base=[(p,(.217+p.x,.091+p.y))for p,uv in rows[-1]]
    stud=[base,button(.1101,.0076),button(.112,.0094),button(.114,.0065)]
    patch(g,key,stud,True)
    g.face(key,[p for p,uv in stud[-1][:-1]],[uv for p,uv in stud[-1][:-1]],True)

def warmer(g,key):
    def hoop(h,r,v):
        return [(V((x*.096*r,y*.109*r,h)),(.02+i/48*.96,v))
             for i,(x,y) in enumerate([(sin(a),cos(a))for a in steps(48,-pi,pi)])]
    profile=[(-.008,.995,.708),(-.016,1.034,.711),(-.012,1.061,.716),(.003,1.069,.724),(.037,1.057,.758),
             (.047,1.038,.763),(.047,.999,.767),(.053,.996,.773),(.081,.97,.831),(.112,.875,.874),
             (.132,.691,.922),(.146,.393,.949),(.151,.073,.976)]
    rows=[hoop(*q)for q in profile]
    patch(g,key,rows,True)
    g.face(key,[p for p,t in rows[-1][:-1]],[t for p,t in rows[-1][:-1]],True)

def straw(kit):
    # The crown, outer fold and leather sweatband use their own strips on
    # one chart. Angle is continuous at the back seam. No stitch geometry.
    n=1024
    rng=np.random.default_rng(9071)
    u,v=np.meshgrid(arr(n),arr(n))
    edge=fade((v-.769)*1700)
    leather=fade((v-.824)*488)
    pitch=.39*np.sin(2*pi*u*9)+.2*np.sin(2*pi*u*21)+.53*np.sin(2*pi*u*4)
    t=v*95+.11*pitch
    x=u*224+.12*np.sin(2*pi*t)+.18*np.sin(2*pi*u*6)
    fiber=np.sin(2*pi*x+np.pi*t)*np.sin(2*pi*t)
    crossing=.5+.5*np.cos(2*pi*(x*.5+np.floor(t)*.5))
    ridge=np.maximum(.0,np.cos(2*pi*t))
    grain=rng.normal(size=u.shape).astype('f')
    straw=.87+.074*fiber+.054*crossing+.051*ridge+.036*grain+.039*pitch
    shade=fade(1-.24*np.exp(-((v-.385)/.04)**2)-.14*np.exp(-((v-.428)/.051)**2))
    straw*=shade*(1-.094*edge)
    base=straw[:,:,None]*rgb('CAA374')
    h=1.09*fiber+.98*crossing+.6*ridge+.08*grain
    lines=fade((.003-abs(np.abs(v-.911)-.052))*520)*fade(1.09+np.cos(2*pi*u*172))
    stamp=fade((.006-abs(np.abs(v-.911)-.063))*456)
    diamond=fade((.095-abs(np.abs((u*22)%1-.5)+np.abs(v-.911)*11-.38))*13)
    lid=rgb('59372B')*(.85+.053*grain-.187*stamp+.38*diamond)[:,:,None]
    lid+=rgb('B88046')*lines[:,:,None]*.61
    base+=leather[:,:,None]*(lid-base)
    h+=leather*(.23*grain-.83*stamp+1.24*lines-.45*diamond-h)
    normal,mask=write_surface('Cerrillos',h,.23+.084*leather+.028*grain,shade,0,.62)
    textile(kit,'Mesa straw',png('Cerrillos',rgba(base)),normal,mask,.85)

def fedora(g):
    n=88
    # Perimeter in the same orientation as the six-panel crown.
    def row(x,y,z,cv,sweep=0,turn=0):
        points=[]
        for i,a in enumerate(steps(n,-pi,pi)):
            h,k=sin(a),cos(a)
            rise=sweep*h**4-.007*k+.0011*sin(3*a+1.3)+.0007*cos(5*a)
            # Front indentations and a shallow crease in the crown top.
            pinch=1-turn*math.exp(-((abs(a)-.656)/.427)**2)
            points.append((V((x*h*pinch,y*k*pinch,z+rise)),(i/n,cv)))
        return points
    key='Mesa straw'
    crown=[row(*spec) for spec in [
        (.098,.112,.002,.023),(.097,.111,.014,.049),(.095,.111,.042,.131,0,.025),
        (.094,.108,.073,.214,0,.118),(.089,.101,.092,.267,0,.198),
        (.082,.095,.102,.308,0,.186),(.071,.088,.106,.335,0,.122),
        (.061,.078,.099,.355,0,.054),(.049,.073,.081,.376),
        (.019,.058,.078,.394),(.003,.012,.077,.398)]]
    patch(g,key,crown,True)
    g.face(key,[p for p,t in crown[-1][:-1]],[t for p,t in crown[-1][:-1]],True)
    brim=[row(*spec)for spec in [
        (.092,.104,.007,.416),(.109,.122,.0075,.481,.0003),
        (.124,.14,.006,.531,.007),(.149,.162,-.002,.61,.019),
        (.166,.184,-.011,.687,.036),(.18,.206,-.02,.739,.057),
        (.181,.207,-.019,.748,.057),(.183,.208,-.02,.759,.057),
        (.1835,.208,-.023,.774,.057),(.182,.207,-.025,.793,.057),
        (.179,.205,-.024,.803,.057)]]
    patch(g,key,brim)
    band=[row(*spec)for spec in [(.098,.112,.01,.834),(.1,.113,.012,.846),(.099,.113,.014,.852),
        (.0975,.113,.037,.97),(.097,.113,.039,.978),(.096,.111,.04,.983)]]
    patch(g,key,band,True)
    for h in (.014,.036):
        g.rod('Zip',(-.103,-.022,h),(-.103,.022,h),.0019,8)
    for y in (-.022,.022):
        g.rod('Zip',(-.103,y,.014),(-.103,y,.036),.0019,8)
    g.rod('Zip',(-.104,-.022,.026),(-.104,.001,.025),.0013,6)
    g.oval('Zip',(-.103,.038,.024),(.003,.004,.004),10,5)
