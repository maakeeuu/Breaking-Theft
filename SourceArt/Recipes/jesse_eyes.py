"""Eye surfaces for jesse_face.py. Millimetres in the head's rest frame."""
def build_eyes():
    # The ocular UV spans 32 x 16 mm. Pigment is continuous across the
    # limbus and pupil so neither the silhouettes nor the highlights float.
    W,H=1024,512
    y,x=np.mgrid[0:H,0:W]
    x=(x+.5)/32-16
    y=(y+.5)/32-8
    r=np.hypot(x,y)
    phi=np.arctan2(y,x)
    rng=np.random.default_rng(9456)
    grain=rng.normal(size=r.shape)
    streaks=np.zeros_like(r)
    for count in (23,42,87,135,237,381):
        ray=phi*count+.46*np.sin(19*phi+r*1.6)+r*rng.uniform(-1.9,1.9)
        streaks+=np.sin(ray+rng.uniform(-pi,pi))*(.46+.54*np.cos(phi*11+r*1.7))
    pupil=2.28+.023*np.sin(19*phi)
    collar=3.09+.18*np.sin(phi*17)+.13*np.cos(phi*28)
    light=(1-.36*smooth((y-.13)/3.7))*(.91+.14*field(y+3,1.6))
    iris=np.array([88.,112.,123.])+((9.7*streaks+3.1*grain-34*field(r-collar,.21)
          +12*field(r-collar-.28,.22)-20*field(r-5.06,.53))[:,:,None])
    iris+=field(r-2.95,.49)[:,:,None]*np.array([15.,5.,-14.])
    def mix(a,b,t):
        return a+(b-a)*t[:,:,None]
    iris=mix(iris,np.array([37.,48.,53.]),smooth((r-4.92)/.75))
    iris=mix(iris,np.array([9.,10.,13.]),smooth((pupil+.1-r)/.17))
    sclera=np.array([155.,143.,138.])+grain[:,:,None]*2.1
    # Low-contrast capillaries and pink canthi, under the lid shadow.
    vessels=np.zeros_like(r)
    for i in range(17):
        line=rng.uniform(-6,6)+rng.normal(0,.27)*(abs(x)-12)+.19*np.sin(x*rng.uniform(.8,2)+i)
        vessels+=field(y-line,.047)*smooth((abs(x)-rng.uniform(6,10))/4)
    sclera+=np.array([-18.,-52.,-46.])*smooth((abs(x)-7)/7)[:,:,None]
    sclera-=np.array([3.,14.,12.])*vessels[:,:,None]
    rgb=mix(iris,sclera,smooth((r-5.58)/.57))*light[:,:,None]
    rgb*=1-.22*smooth((np.abs(x)-8)/7)[:,:,None]
    img=bpy.data.images.new("JP_Cornea",width=W,height=H,alpha=False)
    buf=np.ones((H,W,4),dtype='f')
    buf[:,:,:3]=np.clip(rgb/255.,0,1)**1.17
    img.pixels.foreach_set(buf.ravel())
    img.filepath_raw=str(assets/'JPEyes.png')
    img.file_format='PNG'
    img.save()
    cornea=material('Iris','ffffff',.24)
    catalog[-1]['texture']='JPEyes.png'
    nt=cornea.node_tree
    tex=nt.nodes.new('ShaderNodeTexImage');tex.image=img
    nt.links.new(tex.outputs[0],nt.nodes['Principled BSDF'].inputs['Base Color'])
    wet=material('Cherry','a57065',.38)
    lash=material('Lid','39251e',.69)
    glint=material('Catchlight','f5eddf',.16)
    mats=[cornea,skin,wet,lash,glint]
    positions=[];uvw=[];faces=[];slots=[]
    keys={name:[] for name in ('JPBlink','JPLookLeft','JPLookRight')}
    def mm(x,d,z):return (x*.001,-d*.001,(1685+z)*.001)
    def vertex(p,uv=(0.,0.),blink=None,left=None,right=None):
        positions.append(mm(*p));uvw.append(uv)
        for k,pos in zip(keys,(blink,left,right)):
            keys[k].append(mm(*(p if pos is None else pos)))
    def panel(n,m,mat,flip=False):
        start=len(positions)-n*m
        for i in range(n-1):
            for j in range(m-1):
                a=start+i*m+j
                f=(a,a+m,a+m+1,a+1)
                faces.append(f[::-1] if flip else f);slots.append(mat)
    def uv_skin(x,z):
        j=min(len(zaxis)-2,int(np.interp(z,zaxis,np.arange(len(zaxis)))))
        column=np.interp(x,X[j,36:198],np.arange(36,198))
        return (column/cols,(z+235)/340)
    lashes=random.Random(826)
    for S in (-1,1):
        def bounds(u):
            a,b=aperture(u+31.25)
            shape=max(0,1-(u/14.65)**2)
            return a-.28*shape-.18*S*shape, b-.27*shape
        def eye(u,z):
            x=S*(31.25+u)
            return (x,depth(x,z)+.43+.94*field(u,9)*field(z,4.2),z)
        def gaze(u,t,shift):
            # The tear ducts are fixed. Only the central cornea slides.
            u+=S*shift*smooth((14.6-abs(u))/8.5)
            a,b=bounds(u)
            return eye(u,b+t*(a-b))
        for u in np.linspace(-14.6,14.6,65):
            for t in np.linspace(0,1,21):
                p=gaze(u,t,0)
                vertex(p,((u+.58)/32+.5,(p[2]-.26)/16+.5),
                       left=gaze(u,t,1.48),right=gaze(u,t,-1.48))
        panel(65,21,0,S<0)
        # Fleshy tear duct with a tapered edge at the medial canthus.
        for t in np.linspace(.015,.99,14):
            u=-14.58+3.68*t
            top,bottom=bounds(u)
            for s in np.linspace(-1,1,7):
                z=bottom+(top-bottom)*(.44+.39*s*(1-t*t))
                x,d,z=eye(u,z)
                vertex((x,d+.05+.215*(1-s*s)*sin(pi*t),z))
        panel(14,7,2,S<0)
        # A tiny secondary reflection stays fixed on the cornea as the iris moves.
        for center,h,w in [(-.58-1.58*S,1.63,.43),(-.58-.7*S,1.69,.13)]:
            for a in np.linspace(-.99,.99,9):
                for b in (-1,1):
                    x,d,z=eye(center+a*w,h+b*w*.82*(1-a*a)**.5)
                    vertex((x,d+.071,z))
            panel(9,2,4,S<0)
        # Upper lid travels most of the distance. The moving edges overlap
        # slightly in the closed pose to keep light out at grazing angles.
        for upper in (True,False):
            sign=1 if upper else -1
            def margin(u,closed):
                hi,lo=bounds(u)
                return lo+(.18-.027*sign)*(hi-lo) if closed else (hi if upper else lo)
            def lid(u,t,closed):
                z0=margin(u,False)
                edge=margin(u,closed)
                reach=(3.05 if upper else 2.26)*(.55+.45*field(u,14))
                z=edge*(1-t)+(z0+sign*reach)*t
                x,d,_=eye(u,z)
                # Retain a rolled edge at the lashes, then bury the fixed
                # border under the surface of the brow or cheek.
                transition=smooth((t-(.67 if closed else .1))/(.33 if closed else .9))
                d+=(.27+.25*sin(t*pi))*(1-transition)
                d+=transition*(depth(x,z)-.35-d)
                return x,d,z
            for u in np.linspace(-14.63,14.63,57):
                for t in np.linspace(0,1,10):
                    p=lid(u,t,False)
                    uv=uv_skin(p[0],margin(u,False)+sign*(.75+2.35*t))
                    vertex(p,uv,blink=lid(u,t,True))
            panel(57,10,1,S*sign<0)
            for u in np.linspace(-14.6,14.6,57):
                for angle in np.linspace(-pi/2,pi/2,6):
                    def rim(closed):
                        x,d,z=lid(u,0,closed)
                        rad=(.112+.117*field(u,11))*(1 if upper else .61)
                        return x,d+rad*cos(angle),z+rad*sin(angle)
                    vertex(rim(False),blink=rim(True))
            panel(57,6,3 if upper else 2,S<0)
            for i in range(72 if upper else 31):
                u=lashes.uniform(-11.5,14.3)
                length=lashes.uniform(1.6,3.8)*(1 if upper else .51)
                tilt=lashes.uniform(.19,.62)
                for t in (0.,.48,1.):
                    for step in (-1,1):
                        def tip(closed):
                            x,d,z=lid(u,0,closed)
                            angle=(-.47 if closed and upper else .12)*t
                            return (x+S*length*tilt*t+step*(.089-.079*t),
                                    d+.09+length*t*(.82 if closed else .88),
                                    z+length*(angle+sign*.26*t*t))
                        vertex(tip(False),blink=tip(True))
                panel(3,2,3)
    ob=mesh('JP • Eyes',positions,faces,mats,slots)
    surf=ob.data.uv_layers.new(name='Surface')
    uv=np.array(uvw,dtype='f')[np.array(faces).ravel()]
    surf.data.foreach_set('uv',uv.ravel())
    ob.shape_key_add(name='Basis',from_mix=False)
    for name,points in keys.items():
        key=ob.shape_key_add(name=name,from_mix=False)
        key.value=0.
        key.data.foreach_set('co',np.array(points,dtype='f').ravel())
    return ob
eyes=build_eyes()
