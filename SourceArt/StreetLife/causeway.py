"""Modular southeast road trials. +X launch axis, +Y service road, Z on top of the carriageway.
All collision surfaces, obstacle meshes, signage and distance markings originate in Blender.
"""
import sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).parent))
from kiln import *
from occupant import polish
from mill import arr,fade,rgba,write_surface,rgb
from finishes import png

# Adjacent sites in the review .blend share an origin in their exported submeshes.
SPACING=72
LIP=20
HALF=2.7
RUNS=(1.,.841,1.077,1.146)
def rise(x):return .017*x*x if x<10 else .34*(x-5)

def surface(kit,key,path,colour,scale=1,bump=.57,smooth=.32,metal=0,base='.png',normal='_Normal.png',mask='_Mask.png'):
    m=kit.material(key,colour,metal,smooth,tex=path+base,normal=path+normal if normal else '',
        mask=path+mask if mask else '',scale=scale,bump=bump,two=False)
    nt=m.node_tree
    bs=next(n for n in nt.nodes if n.type=='BSDF_PRINCIPLED')
    coord=nt.nodes.new('ShaderNodeTexCoord')
    mult=nt.nodes.new('ShaderNodeVectorMath')
    mult.operation='SCALE'
    mult.inputs[3].default_value=scale
    nt.links.new(coord.outputs['UV'],mult.inputs[0])
    image=next(n for n in nt.nodes if n.type=='TEX_IMAGE')
    nt.links.new(mult.outputs[0],image.inputs['Vector'])
    tint=nt.nodes.new('ShaderNodeMixRGB')
    tint.blend_type='MULTIPLY'
    tint.inputs[0].default_value=1
    tint.inputs[2].default_value=m.diffuse_color
    nt.links.new(image.outputs['Color'],tint.inputs[1])
    nt.links.new(tint.outputs[0],bs.inputs['Base Color'])
    def load(suffix):
        tex=nt.nodes.new("ShaderNodeTexImage")
        tex.image=bpy.data.images.load(str(ASSETS/(path+suffix)),check_existing=True)
        tex.image.colorspace_settings.name='Non-Color'
        nt.links.new(mult.outputs[0],tex.inputs['Vector'])
        return tex
    if normal:
        nm=nt.nodes.new('ShaderNodeNormalMap')
        nm.inputs['Strength'].default_value=bump
        nt.links.new(load(normal).outputs['Color'],nm.inputs['Color'])
        nt.links.new(nm.outputs['Normal'],bs.inputs['Normal'])
    if mask:
        sample=load(mask)
        inv=nt.nodes.new('ShaderNodeMath')
        inv.operation='SUBTRACT';inv.inputs[0].default_value=1
        nt.links.new(sample.outputs['Alpha'],inv.inputs[1])
        nt.links.new(inv.outputs[0],bs.inputs['Roughness'])
        separate=nt.nodes.new('ShaderNodeSeparateColor')
        nt.links.new(sample.outputs['Color'],separate.inputs[0])
        nt.links.new(separate.outputs[0],bs.inputs['Metallic'])

def mill(kit):
    n=1024
    x,y=np.meshgrid(arr(n),arr(n))
    rng=np.random.default_rng(411)
    grit=rng.normal(size=x.shape).astype('f')
    def weather(rng):
        # Periodic low frequency dirt, short grind marks, steel oxidised under chipped paint.
        f=np.zeros_like(x)
        for k in (3,5,8,11,13,16,29,53,79,115,137):
            f+=np.sin(2*pi*(rng.integers(1,k+1)*x+rng.integers(-k,k+1)*y)+rng.uniform(-1,1))*k**-.325
        return f
    cloud=weather(rng)
    stain=weather(rng)
    rust=fade((cloud+.44*stain+.266*grit-2.46)*2.1)
    scar=fade((abs(((y*12+x*3+stain*.013)%1)-.5)-.494)*135)*fade(cloud+.75)
    mottled=.861+.061*grit+.071*stain-.163*scar
    corroded=(.77+.142*grit+.103*cloud)[:,:,None]*rgb('884126')
    for key in ('Paint','Deck'):
        plate=key=='Deck'
        color=rgb('777F81' if plate else 'EEEADC')*mottled[:,:,None]
        h=-rust*1.52+.134*grit-.71*scar+cloud*.3
        metal=.69 if plate else .08
        polish=.409+.038*grit-.14*rust+.038*cloud
        if plate:
            dx=(x*24)%1-.5;dy=(y*24)%1-.5
            alt=((np.floor(x*24)+np.floor(y*24))%2)*2-1
            r=np.sqrt((dx+alt*dy)**2*25+(dy-alt*dx)**2*1.97)
            stud=fade((1-r)*2.47)
            h+=stud*4
            polish+=stud*.174
            color*=1+.34*stud[:,:,None]
        color+=(corroded-color)*rust[:,:,None]
        png('Course'+key,rgba(color))
        write_surface('Course'+key,h,polish,.98-.21*rust-.11*scar,metal*(1-rust),.554)
    # Approach and landing use worn paint and a transferable tar aggregate scan.
    a='Art/StreetLife/'
    b='Art/A1ACarWash/Textures/A1T_'
    for k,color in [('Runway','717379'),('Faded','FFEDCE'),('Amber','FFAF24'),('Mark','242128')]:
        surface(kit,k,a+'CO_Tar',color,.197,.54,base='.jpg',normal='_Normal.jpg')
    for k,c in [('Dark','34353B'),('Tempered','878E8F'),('Enamel','E9DEBD'),('Yellow','FFAA21'),
                ('Vermilion','CD4121'),('Green','216963'),('Oxide','9A4431'),('Coral','D07743'),('Midnight','22232A')]:
        surface(kit,k,a+'CoursePaint',c,.801,.71)
    surface(kit,'Grip',a+'CourseDeck','ECE7DE',.665,.73)
    surface(kit,'Galvanized',b+'Brushed','A8AFAD',1.22,.54,base='_Base.png')
    surface(kit,'Cast',b+'Concrete','AA9F8C',.46,.75,base='_Base.png')
    surface(kit,'Tyre',b+'Rubber','584F47',1.197,.74,base='_Base.png')
    surface(kit,'Pine',a+'CO_Timber','E2BD96',.49,.77,base='.jpg',normal='_Normal.jpg')
    surface(kit,'Sleepers',a+'CO_OldPine','916A55',.53,.84,base='.jpg',normal='_Normal.jpg')
    surface(kit,'WorkPrint',a+'CourseInk','F6F1E7',1,normal='',mask='')
    u,v=x[:512,:512]*2,y[:512,:512]*2
    r=np.minimum(np.abs((u*6+v*6)%1-.5),np.abs((u*6-v*6)%1-.5))
    wire=rgba((.65+fade(.084-r)*4.7+grit[:512,:512]*.079)[:,:,None]*rgb('373C40'))
    wire[:,:,3]=(255*fade((.061-r)*53)).astype(np.uint8)
    m=kit.material('Safety grille','FFFFFF',.721,.33,tex=png('CourseNet_Cutout',wire),clip=.48)
    t=next(n for n in m.node_tree.nodes if n.type=='TEX_IMAGE')
    bs=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
    m.node_tree.links.new(t.outputs['Alpha'],bs.inputs['Alpha'])
    kit.material('CatEye','FFB53E',.05,.48,glow=3.7)
    kit.material('Reverse','E9DEC9',.04,.47,glow=1.6)
    kit.material('RedLight','D12B12',.04,.51,glow=4.2)

def printface(g,i,centre,right,up):
    w,h=(1024,256) if i<8 else (512,256) if i<16 else (256,256)
    x=(i%(2048//w))*w
    y=(0 if i<8 else 1024 if i<16 else 1536)+((i%8 if i<16 else i-16)//(2048//w))*h
    p=V(centre);u=V(right)*.5;v=V(up)*.5
    g.face('WorkPrint',[p-u-v,p+u-v,p+u+v,p-u+v],
        [((x+3+a*(w-6))/2048,1-(y+3+b*(h-6))/2048)for a,b in [(0,1),(1,1),(1,0),(0,0)]])

def put(kit,name,g,index=0,hidden=False,angle=0):
    ob=kit.put(name,g,(0,index*SPACING,0),hidden=hidden)
    if angle:polish(ob.data,angle)
    return ob

def signage(g,centre,i,w,h,look=-X,frame='Dark'):
    c=V(centre)
    right=Z.cross(V(look)).normalized()
    g.beam(frame,c-right*(w*.5+.031),c+right*(w*.5+.031),.055,h+.067)
    printface(g,i,c+look*.031,right*w,Z*h)

def cylinder(g,key,c,axis,r1,r2,z0,z1,n=36):
    c=V(c);axis=V(axis)
    g.rod(key,c+axis*z0,c+axis*z1,r1,n,end=r2)

def lathe(g,colors,centre,axis,profile,n=36,ends=False):
    u,v=basis(axis)
    ring=[u*x+v*y for x,y in circle(n)]
    rows=[[V(centre)+V(axis)*t+p*r for p in ring]for t,r in profile]
    if ends:g.face(colors[0],rows[0],flip=True)
    for a,b,key in zip(rows,rows[1:],colors):g.grid(key,[a,b],wrap=True)
    if ends:g.face(colors[-1],rows[-1])

def i_beam(g,key,a,b,w,h,up=Z):
    a=V(a);b=V(b)
    normal=basis(b-a,up)[1]
    g.beam(key,a,b,w*.152,h*.86,up)
    for sign in (-1,1):
        lift=normal*h*.448*sign
        g.beam(key,a+lift,b+lift,w,h*.104,up)

def rectangle(g,k,x0,x1,y0,y1,z):
    g.face(k,[(x0,y0,z),(x1,y0,z),(x1,y1,z),(x0,y1,z)])

def taper(g,k,x0,x1,x2,x3,y0,y1,z):
    g.face(k,[(x0,y0,z),(x1,y0,z),(x2,y1,z),(x3,y1,z)])

def apron(kit):
    g=Part()
    # Longitudinal lanes end in two broad turnarounds. The eastern collector
    # joins the west edge. Remote sites have northbound exits at each end.
    rectangle(g,'Runway',-278,263,-6.8,6.8,0)
    rectangle(g,'Runway',-278,263,9.3,17.7,0)
    for x0,x1 in ((-278,-224),(188,263),(-14,57)):
        rectangle(g,'Runway',x0,x1,6.8,9.3,0)
    rectangle(g,'Runway',16,242,-10.7,-6.8,0)
    for y in (-6.14,6.14):
        rectangle(g,'Faded',-229,-18,y-.071,y+.071,.008)
    for y in (9.94,17.04):
        rectangle(g,'Faded',-225,188,y-.061,y+.061,.008)
    for x in range(-218,173,27):
        # Service lane arrows run west.
        taper(g,'Faded',x+2.7,x+3.4,x+.64,x,12.64,13.50,.006)
        taper(g,'Faded',x,x+.64,x+3.4,x+2.7,13.50,14.36,.006)
    for x in range(-211,-18,14):
        for s in (-1,1):
            a=s*2.35
            rectangle(g,'Faded',x,x+5.25,a-.065,a+.065,.009)
    for x in (-225,-223.93,-222.86):
        rectangle(g,'Amber',x,x+.37,-5.56,5.56,.009)
    for x in (-217,-164,-112,-56,-35,-17,-10,-4):
        for s in (-1,1):
            a,b=(x+1.89,x) if s>0 else (x,x+1.89)
            taper(g,'Amber' if x>-20 else 'Faded',a,a+1.02,b+1.02,b,min(0,s*1.89),max(0,s*1.89),.007)
    # Eight 25 m lines downstream of the lip, with a second legible scale on
    # the verge. Drivers have a wide corridor beyond the targets.
    for i in range(1,9):
        x=LIP+25*i
        for sign in (-1,1):
            y=sign*5.31
            rectangle(g,'Amber' if i%2==0 else 'Faded',x-.09,x+.09,y-1.11,y+1.11,.009)
        for k in range(1,5):
            for sign in (-1,1):
                y=sign*6
                rectangle(g,'Faded',x+k*5-.045,x+k*5+.045,y-.34,y+.34,.009)
    # Uneven, faded braking and launch scuffs in the aggregate.
    rnd=random.Random(631)
    for i in range(22):
        x=rnd.uniform(-22,-7) if i<9 else rnd.uniform(65,157)
        y=rnd.uniform(-2.56,2.4)
        width=rnd.uniform(.061,.144)
        dx=rnd.uniform(4.5,26) if i>8 else -x-.36
        for off in (-.77,.77):
            wind=rnd.uniform(-.041,.041)
            strip=[]
            for t in steps(16):
                p=V((x+dx*t,y+off+wind*t*t*dx,.004))
                d=Y*width*sqrt(max(.001,sin(t*pi)))
                strip.append((p-d,p+d))
            g.grid('Mark',strip,flip=True)
    put(kit,'Apron',g)
    g=Part()
    for x in (-251,222):
        rectangle(g,'Runway',x-17,x+17,17.7,26.8,0)
        taper(g,'Runway',x-27,x-17,x-17,x-17.02,17.70,26.8,0)
        taper(g,'Runway',x+17,x+27,x+17.02,x+17,17.70,26.8,0)
        rectangle(g,'Faded',x-15,x-1,24.3,24.69,.008)
        rectangle(g,'Amber',x-.066,x+.066,18.05,24.6,.008)
    put(kit,'Links',g)
    # Physical slab stays 10 mm above the surrounding surveyed desert.
    for i,(x0,x1,y0,y1) in enumerate([(-278,263,-6.8,6.8),(-278,263,9.3,17.7),(-278,-224,6.8,9.3),
                (188,263,6.8,9.3),(-14,57,6.8,9.3),(16,242,-10.7,-6.8)]):
        kit.box('Pad'+str(i),((x0+x1)*.5,(y0+y1)*.5,-.137),(x1-x0,y1-y0,.274))
    for k,x in enumerate((-251,222)):
        kit.box('Link'+str(k),(x,22.25,-.137),(34,9.1,.274))

def deck(kit,index,grade):
    g=Part();c=Part();steel=Part()
    top=lambda x:rise(x)*grade
    short=('Yellow','Dark','Green','Oxide')[index]
    upper=lambda x,y,dh=0:V((x,y,top(x)+dh))
    # Every rollover and wheel probe uses these exact 0.5 m spans.
    for i in range(40):
        a,b=i*.5,(i+1)*.5
        def tile(m,key,x0,x1,y0,y1,z=0):
            def p(x,y):return (x,y,mix(top(a),top(b),(x-a)*2)+z)
            m.face(key,[p(x0,y0),p(x1,y0),p(x1,y1),p(x0,y1)],
                [(x0,y0),(x1,y0),(x1,y1),(x0,y1)])
        tile(c,'Dark',a,b,-HALF,HALF)
        tile(g,'Grip',a,b,-2.36,2.36)
        if i%4==3:
            tile(g,'Dark',b-.022,b,-2.37,2.37,.005)
            for s in (-1,1):
                for y in (1.71,2.192,.38):
                    shaft=upper(b-.063,s*y,-.013)
                    steel.rod('Galvanized',shaft,shaft+Z*.025,.024,6)
        for s in (-1,1):
            lo,hi=sorted([s*2.36,s*HALF])
            tile(g,'Yellow' if (i//2)%2==0 else 'Dark',a,b,lo,hi)
            lo,hi=sorted([s*2.276,s*2.312])
            tile(g,'Enamel',a,b,lo,hi,.004)
            if i>=4:
                side=[upper(a,s*HALF),upper(b,s*HALF),V((b,s*HALF,-.01)),V((a,s*HALF,-.01))]
                c.face('Dark',side,flip=s<0)
                offset=.082
                plate=[upper(a,s*HALF),upper(b,s*HALF),upper(b,s*HALF,-offset),upper(a,s*HALF,-offset)]
                g.face('Yellow' if (i//2)%2==0 else 'Dark',plate,flip=s<0)
            if i>=7 and s>0:
                g.face('Dark',[upper(a,-HALF,-.082),upper(b,-HALF,-.082),upper(b,HALF,-.082),upper(a,HALF,-.082)],flip=True)
        if i in (4,10,16,22,28,34):
            for s in (-1,1):
                for j in range(4):
                    y0=j*.365;y1=(j+1)*.365
                    xs=[a+1.77-y0,a+2.09-y0,a+2.09-y1,a+1.77-y1]
                    ys=[y0,y0,y1,y1]
                    def along(x,y):
                        start=math.floor(x*2)*.5
                        return (x,y,mix(top(start),top(start+.5),(x-start)*2)+.0023)
                    g.face('Yellow',[along(x,s*y) for x,y in zip(xs,ys)],flip=s<0)
    end=LIP
    c.face('Dark',[(end,-HALF,-.01),(end,HALF,-.01),upper(end,HALF),upper(end,-HALF)])
    # Boxed steel fascia and rolled floor truss. Side panels stop below the
    # ramp surface; they never make an invisible lip in the drivable lane.
    for sign in (-1,1):
        for k in range(16):
            a=4+k;b=a+1
            g.beam(short,upper(a,sign*2.56,-.161),upper(b,sign*2.56,-.161),.21,.192)
        for x in range(4,20,2):
            y=sign*2.381
            panel=[(x,y,.046),(x+2,y,.046),(x+2,y,top(x+2)-.154),(x,y,max(.048,top(x)-.154))]
            g.face('Safety grille',panel,[(p[0],p[2]) for p in panel],flip=sign>0)
        for x in range(6,21,2):
            h=top(x)-.249
            y=sign*2.53
            if h<.26:continue
            base=V((x-.133,y,.036))
            g.block('Dark',base,(.51,.49,.092),.016,segments=1)
            i_beam(g,short,base,base+Z*(h-.034),.192,.22)
            if x<20:
                g.beam('Dark',base,base+X*2,.184,.128)
                g.beam(short,base+X*.079,V((x+1.88,y,top(x+2)-.246)),.099,.114)
                g.beam('Tempered',base+Y*sign*.066+X*1.89,V((x-.067,y+sign*.066,h)),.065,.113)
            depth=min(.214,h*.33)
            for dy in (-.163,.163):
                for dx in (-.148,.148):
                    p=base+V((dx,dy,.043))
                    steel.rod('Galvanized',p,p+Z*.031,.027,6)
            steel.block('Tempered',(x-.132,y+sign*.115,h-depth*.5),(.27,.022,depth),.005,segments=1)
            for dx in (-.069,.069):
                u=V((x-.132+dx,y+sign*.12,h-.088))
                steel.rod('Galvanized',u,u+Y*sign*.022,.028,6)
            if x%4==0:
                g.block('Reverse',upper(x-.127,y+sign*.123,-.168),(.29,.027,.063),.008,(0,-16,0),1)
    for x in range(6,21,2):
        a=upper(x-.136,-2.504,-.184);b=upper(x-.136,2.504,-.184)
        i_beam(g,'Dark',a,b,.163,.167)
    for s in (-1,1):
        a=V((19.87,s*2.53,.129))
        g.beam('Tempered',a,upper(19.87,0,-.224),.148,.129)
        g.beam('Dark',a,V((19.87,0,.129)),.197,.153)
    # Formed sheet back, bottom flange, anchor plates and retroreflectors.
    z=top(20)
    g.block('Dark',(19.925,0,z-.135),(.15,5.4,.267))
    g.face('Safety grille',[(19.71,-2.49,.082),(19.71,2.49,.082),(19.71,2.49,z-.174),(19.71,-2.49,z-.174)])
    for s in (-1,1):
        g.block('CatEye',(20.004,2.164*s,z-.121),(.019,.528,.081))
    signage(steel,(19.975,0,z-.813),11,2.66,.541,X)
    for y in (-1,1):
        steel.block('Dark',(19.927,y,z-.538),(.062,.069,.844))
    put(kit,'Deck'+str(index),g,index,angle=28)
    put(kit,'Rivets'+str(index),steel,index,angle=27)
    put(kit,'Collision_Deck'+str(index),c,index,True)
    kit.point('Lip'+str(index),(20,0,z))

def build():
    kit=Kit('Course')
    mill(kit)
    apron(kit)
    for i,ratio in enumerate(RUNS):
        deck(kit,i,ratio)
    from workyard import obstacles
    obstacles(kit)
    from courseprops import workzone
    workzone(kit)
    kit.save(file_arg())

if __name__=='__main__':build()
