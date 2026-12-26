"""SOL MESA, c. 2009, original roadside service station.
Blender 5.3 --background --factory-startup --python-exit-code 1 --python station.py -- --preview
Metres, +Y into the lot, -Y towards traffic. FBX uses the game's Unity basis.
"""
import bpy, math, sys, os, random
from math import sin,cos,pi,radians
from mathutils import Vector, Matrix
from pathlib import Path
from collections import defaultdict
SRC=Path(__file__).resolve().parent
ART=SRC.parents[1]/'Albuquerque/Assets/Art/SolMesa'
ART.mkdir(exist_ok=True,parents=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene
sc.unit_settings.system='METRIC'
sc.unit_settings.scale_length=1
def collection(n):
    c=bpy.data.collections.new(n);sc.collection.children.link(c);return c
cols={}
def color(h):
    return tuple(((int(h[i:i+2],16)/255+.055)/1.055)**2.4 for i in [0,2,4])+(1,)
mats={}
def paint(n,h,rough=.6,metal=0.,grain=0):
    m=bpy.data.materials.new('SM_'+n); mats[n]=m
    m.use_nodes=True;m.diffuse_color=color(h)
    nd=m.node_tree.nodes;lk=m.node_tree.links;p=nd.get('Principled BSDF')
    p.inputs['Base Color'].default_value=color(h)
    p.inputs['Metallic'].default_value=metal
    p.inputs['Roughness'].default_value=rough
    tex=ART/'Textures'/('SM_'+n+'.png')
    image=None
    if tex.exists():
        image=nd.new('ShaderNodeTexImage');image.image=bpy.data.images.load(str(tex));image.image.pack()
        lk.new(image.outputs['Color'],p.inputs['Base Color'])
    if grain:
        nm=nd.new('ShaderNodeTexNoise');nm.inputs['Scale'].default_value=grain;nm.inputs['Detail'].default_value=2.7
        tc=nd.new('ShaderNodeTexCoord');lk.new(tc.outputs['Object'],nm.inputs['Vector'])
        b=nd.new('ShaderNodeBump');b.inputs['Strength'].default_value=.22;b.inputs['Distance'].default_value=.015
        lk.new(nm.outputs['Fac'],b.inputs['Height']);lk.new(b.outputs['Normal'],p.inputs['Normal'])
    if n=='Glass':
        p.inputs['Alpha'].default_value=.33
        p.inputs['Transmission Weight'].default_value=.35
    if n=='Light' or n in ('Logo','Price','Pump','Shop'):
        p.inputs['Emission Color'].default_value=color(h)
        if image:lk.new(image.outputs['Color'],p.inputs['Emission Color'])
        p.inputs['Emission Strength'].default_value=6 if n=='Light' else .45
for v in [('Teal','126666',.37,.22),('Ivory','f2e7cb',.44,.12),('Steel','9aa0a3',.34,.66),('Dark','272e32',.52,.08),
        ('Amber','ffae25',.4,.15),('Glass','588e98',.135),('Light','ffefc5',.25),('Brick','a05336',.81,0,45),
        ('Asphalt','595453',.91,0,57),('Concrete','b8afa0',.85,0,49),('Stucco','dfc9a1',.83,0,83),
        ('Logo','1a6059',.4),('Price','1c4241',.48),('Pump','433f3e',.4),('Poster','d88424',.49),('Shop','1a6059',.4)]:
    paint(*v)
parts=defaultdict(lambda:[[],[],[],[]])
Z=Vector((0,0,1))
U=[(0,0),(1,0),(1,1),(0,1)]
co='Apron'
def add(m,v,f,smooth=(),prints=False):
    vs,fs,ss,uv=parts[co,m];base=len(vs); vs.extend(v)
    for i,face in enumerate(f):
        fs.append(tuple(base+j for j in face));ss.append(i in smooth)
        if prints:uv.extend(U);continue
        a,b,c=[Vector(v[j]) for j in face[:3]]
        d=(b-a).cross(c-a)
        key=max(range(3),key=lambda j:abs(d[j]))
        p,q=[(1,2),(0,2),(0,1)][key]
        scale=2 if m!='Asphalt' else 5
        uv.extend([(v[j][p]/scale,v[j][q]/scale) for j in face])
def B(m,x,y,z,w,d,h):
    a=x-w/2;b=x+w/2;c=y-d/2;e=y+d/2
    v=[(u,v,t) for t in (z-h/2,z+h/2) for u,v in [(a,c),(b,c),(b,e),(a,e)]]
    add(m,v,[(3,2,1,0),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)])
def face(m,p,w,h,normal=(0,-1,0)):
    x,y,z=normal;t=Vector((-y,x,0))*(w/2);v=Z*(h/2);a=Vector(p)
    add(m,[a-t-v,a+t-v,a+t+v,a-t+v],[(0,1,2,3)],prints=True)
def R(m,x,y,z,w,d,h,r=.08,n=4):
    # Radiused plan, with flat deck and smooth corner returns
    a=[]
    for i,(dx,dy) in enumerate([(1,1),(-1,1),(-1,-1),(1,-1)]):
        for j in range(n+1):
            t=(i+j/n)*pi/2
            a.append((x+dx*(w*.5-r)+r*cos(t),y+dy*(d*.5-r)+r*sin(t)))
    l=len(a);v=[(u,v,z+t) for t in (-h/2,h/2) for u,v in a]
    f=[tuple(reversed(range(l))),tuple(range(l,2*l))]
    for j in range(l):
        k=(j+1)%l;f.append((j,k,k+l,j+l))
    add(m,v,f,range(2,len(f)))
def pipe(m,pts,r,n=10):
    pts=list(map(Vector,pts));v=[];s=None
    for i,p in enumerate(pts):
        d=(pts[min(len(pts)-1,i+1)]-pts[max(i-1,0)]).normalized()
        if s is None:s=d.cross(Z if abs(d.z)<.96 else Vector((1,0,0))).normalized()
        else:s=(s-d*s.dot(d)).normalized()
        b=d.cross(s)
        for j in range(n):
            t=2*pi*j/n;v.append(p+(s*cos(t)+b*sin(t))*r)
    f=[tuple(reversed(range(n))),tuple(range(len(v)-n,len(v)))]
    for i in range(len(pts)-1):
        for j in range(n):
            a=n*i+j;b=n*i+(j+1)%n;f.append((a,b,b+n,a+n))
    add(m,v,f,range(2,len(f)))
def C(m,x,y,z,r,h,n=12):
    pipe(m,[(x,y,z-h/2),(x,y,z+h/2)],r,n)
def hose(m,pts,r,n=8):
    # Centred tangents at each control point
    p=list(map(Vector,pts));p=[p[0]]+p+[p[-1]];v=[]
    for a,b,c,d in zip(p,p[1:],p[2:],p[3:]):
        for i in range(4):
            t=i/4;v.append(.5*(2*b+(c-a)*t+(2*a-5*b+4*c-d)*t*t+(-a+3*b-3*c+d)*t**3))
    pipe(m,v+[p[-1]],r,n)

# Roadside forecourt. All drivable areas finish at grade.
B('Asphalt',0,0,-.071,42,34,.142)
B('Concrete',0,-4,-.01,18.3,12.4,.034)
for k in [-8.9,-6.2,-2.1,2.1,6.2,8.9]:B('Dark',k,-4,.009,.018,12.38,.004)
for k in [-9.9,-6.2,-3.95,-.2,1.9]:B('Dark',0,k,.009,18.28,.018,.004)
for s in [-1,1]:
    for j in range(5):
        x=s*(2.15+2.72*j)
        B('Ivory',x,3.8,.019,.092,4.52,.008)
    for x in [9.85,18.3]:
        B('Amber',s*x,-3.85,.012,.09,9.2,.008)
    for j in range(4): B('Ivory',s*10.15,-7.3+j*2.35,.012,.094,1.04,.008)
    for y in [-7.3,-.7]:
        B('Dark',s*4,y,.013,1.99,1.74,.016)
        B('Steel',s*4,y,.023,1.93,1.68,.016)
    for j in range(3):
        x=s*(11.5+j*1.5)
        C('Steel',x,-9,.003,.43,.01,24);C('Dark',x,-9,.011,.383,.01,24)
        C('Steel',x,-9,.019,.346,.01,24)
        for k in (-1,1):B('Dark',x+k*.22,-9,.028,.039,.135,.014)
for x in [-12.7,12.7]:
    B('Dark',x,.5,.005,.54,1.71,.016)
    for j in range(13):B('Steel',x,-.3+.133*j,.018,.52,.057,.024)


# Monument sign with steel uprights and a two-sided illuminated cabinet.
co='Pylon'
x,y=-16,-12
R('Concrete',x,y,.11,4.12,.96,.22,.21)
for dx in [-1.34,1.34]:
    B('Teal',x+dx,y,2.1,.42,.49,4.12)
    B('Steel',x+dx,y,.33,.53,.6,.22)
B('Ivory',x,y,4.77,3.8,.53,3.87)
B('Dark',x,y,4.77,3.65,.58,3.69)
B('Teal',x,y,7.28,3.8,.61,1.17)
B('Amber',x,y,7.93,3.85,.64,.15)
B('Teal',x,y,2.68,3.8,.56,.34)
for s in [-1,1]:
    face('Price',(x,y+s*.295,4.77),3.57,3.57,(0,s,0))
    face('Logo',(x,y+s*.311,7.28),3.68,.92,(0,s,0))
    B('Amber',x,y+s*.29,2.67,3.72,.05,.077)
# Headwall and wraparound ribbon. No central posts in the drive lane.
co='Canopy'
for m,z,w,d,h,r in [('Steel',4.72,18.55,12.58,.18,.49),('Ivory',4.865,18.75,12.78,.13,.55),
                     ('Teal',5.36,18.79,12.82,.88,.57),('Amber',5.856,18.84,12.87,.123,.594),
                     ('Ivory',5.955,18.72,12.75,.081,.54),('Dark',5.99,18.43,12.49,.044,.48)]:
    R(m,0,-4,z,w,d,h,r,9)
for s in [-1,1]:
    for j in [0,1]:
        B('Ivory',0,-4+s*6.455,5.08+.076*j,17.64,.025,.03)
        B('Ivory',s*9.448,-4,5.08+.076*j,.025,11.61,.03)
    B('Dark',0,-4+s*6.49,5.4,4.76,.17,1.31)
    B('Ivory',0,-4+s*6.58,5.4,4.64,.08,1.214)
    face('Logo',(0,-4+s*6.63,5.4),4.54,1.135,(0,s,0))
    B('Ivory',s*9.47,-4,5.415,.1,3.66,.974)
    face('Logo',(s*9.53,-4,5.415),3.54,.885,(s,0,0))
    for j in range(5):
        for side in [-1,1]:B('Steel',side*(3.25+j*1.25),-4+s*6.419,5.363,.022,.012,.856)
B('Ivory',0,-4,4.615,17.82,11.85,.09)
for i in range(-13,14):B('Steel',i*.66,-4,4.565,.023,11.81,.02)
for xx in [-6,-2,2,6]:
    for yy in [-8.35,-4,.35]:
        R('Steel',xx,yy,4.504,.87,.87,.107,.081)
        R('Dark',xx,yy,4.444,.716,.716,.052,.056)
        R('Light',xx,yy,4.408,.576,.576,.027,.043)
for x in [-4,4]:
    B('Steel',x,-4,4.43,.95,11.54,.265)
    for yy in [-5.51,-2.49]:
        B('Teal',x,yy,2.29,.474,.53,4.23)
        B('Steel',x,yy,.65,.56,.59,.98)
        for side in [-1,1]:
            B('Ivory',x+side*.238,yy,2.56,.028,.314,2.94)
            B('Amber',x+side*.259,yy,2.99,.022,.39,.147)
        B('Teal',x,yy,4.18,.647,.76,.287)
        B('Ivory',x,yy,4.024,.644,.743,.072)
        C('Steel',x-.172,yy+.311,2.25,.04,4.25,8)
    for side in [-1,1]:
        B('Dark',x,-4+side*.164,2.3,1.163,.098,1.69)
        face('Poster',(x,-4+side*.218,2.30),1.04,1.56,(0,side,0))
    for k in [-.5,.5]:C('Steel',x+k,-4,1.56,.034,2.86,8)

co='Islands'
for x in [-4,4]:
    R('Concrete',x,-4,.075,1.6,9.4,.136,.749,9)
    R('Amber',x,-4,.113,1.616,9.416,.052,.752,9)
    for end in [-1,1]:
        y=-4+end*4.035
        for dx in [-.491,.491]:
            C('Steel',x+dx,y,.201,.133,.123)
            C('Amber',x+dx,y,.637,.091,1.012)
            C('Dark',x+dx,y,.975,.094,.084)
            C('Steel',x+dx,y,1.135,.088,.034)
    for s in [-1,1]:
        y=-4+s*.6
        R('Teal',x,y,.546,.854,.64,.835,.09)
        R('Dark',x,y,.992,.886,.671,.123,.09)
        for k in [-1,1]:
            B('Dark',x+k*.431,y,.832,.01,.46,.172)
            B('Steel',x+k*.441,y,.929,.038,.485,.057)
# Dispensers. Lower cabinets, fluted head, holsters, hose swivels, shields, keypad, paper roll and nozzle.
co='Pumps'
for x in [-4,4]:
    for y in [-6.8,-1.2]:
        R('Dark',x,y,.227,.907,1.32,.169,.074)
        R('Teal',x,y,.666,.812,1.262,.785,.071)
        R('Steel',x,y,1.049,.896,1.35,.098,.056)
        R('Ivory',x,y,1.614,.911,1.295,1.13,.061)
        R('Teal',x,y,2.293,.945,1.353,.256,.068)
        R('Amber',x,y,2.422,.977,1.383,.059,.069)
        R('Dark',x,y,2.473,.961,1.367,.058,.081)
        for s in [-1,1]:
            B('Ivory',x+s*.412,y,.647,.031,1.105,.592)
            B('Teal',x+s*.436,y,.647,.021,1.045,.526)
            face('Logo',(x+s*.453,y,.701),1.017,.254,(s,0,0))
            B('Amber',x+s*.46,y,.488,.018,1.014,.042)
            p=y+s*.175
            B('Dark',x+s*.47,p,1.639,.092,.818,1.029)
            face('Pump',(x+s*.522,p,1.648),.774,.9675,(s,0,0))
            B('Steel',x+s*.523,p,2.136,.23,.883,.041)
            B('Light',x+s*.559,p,2.107,.046,.64,.021)
            q=y-s*.415
            B('Steel',x+s*.478,q,1.696,.083,.281,.819)
            B('Dark',x+s*.539,q,1.669,.074,.206,.624)
            B('Dark',x+s*.532,q,1.215,.065,.23,.12)
            B('Steel',x+s*.568,q,1.23,.035,.178,.025)
            for k in [-1,0,1]:
                B(['Amber','Teal','Ivory'][k+1],x+s*.539,p+k*.221,1.199,.05,.174,.059)
            def point(u,v,z):return (x+s*u,y+s*v,z)
            # Each handle and loop can be lifted independently at runtime.
            index=(4 if x>0 else 0)+(2 if y>-4 else 0)+(1 if s>0 else 0)
            co='Grip'+str(index)
            pipe('Steel',[point(.545,-.414,1.88),point(.633,-.414,1.799),point(.682,-.414,1.691)],.033)
            pipe('Amber',[point(.64,-.414,1.812),point(.682,-.414,1.703),point(.684,-.414,1.647)],.065)
            pipe('Dark',[point(.682,-.414,1.68),point(.752,-.414,1.437)],.039)
            pipe('Steel',[point(.66,-.414,1.7),point(.59,-.414,1.512),point(.718,-.414,1.47)],.019,7)
            pipe('Steel',[point(.752,-.414,1.46),point(.76,-.414,1.349)],.042)
            pipe('Dark',[point(.605,-.414,1.835),point(.643,-.414,1.797)],.046)
            pipe('Steel',[point(.674,-.414,1.649),point(.647,-.414,1.539)],.011,7)
            for k in range(3):
                u=.691+k*.014; z=1.646-k*.049
                pipe('Dark',[point(u,-.414,z),point(u+.006,-.414,z-.018)],.042)
            co='Loop'+str(index)
            hose('Dark',[point(.76,-.414,1.38),point(.765,-.477,.85),point(.708,-.602,.45),point(.48,-.756,.316),
                         point(.19,-.826,.50),point(.09,-.871,1.424),point(.155,-.805,2.115),point(.18,-.71,2.249)],.0265)
            co='Pumps'
            pipe('Steel',[point(.18,-.729,2.249),point(.18,-.638,2.249)],.049)
            B('Steel',x,y+s*.667,1.546,.664,.034,.774)
            for k in range(6):B('Dark',x,y+s*.692,1.283+k*.068,.51,.025,.029)
            B('Amber',x,y+s*.695,1.86,.367,.028,.068)


co='Market'
B('Concrete',0,10.72,.05,25.5,9.92,.1)
B('Amber',0,5.79,.108,25.4,.067,.027)
B('Brick',0,14.965,2.1,23.98,.42,4.21)
for s in [-1,1]:
    B('Stucco',s*11.794,11.2,2.24,.42,8,4.4)
    B('Brick',s*11.832,11.2,.527,.45,8.02,.872)
    B('Concrete',s*11.85,11.2,1.022,.49,8.05,.112)
    for y in [7.6,11.2,14.78]:B('Stucco',s*11.92,y,2.592,.32,.475,3.073)
    B('Brick',s*6.625,7.36,.42,10.68,.37,.62)
    B('Concrete',s*6.625,7.35,.76,10.71,.441,.125)
    for x in [1.525,6.65,11.757]:
        B('Stucco',s*x,7.257,2.06,.53,.548,4.02)
        B('Brick',s*x,7.226,.55,.603,.635,.935)
        B('Concrete',s*x,7.217,1.048,.672,.708,.111)
        B('Brick',s*x,7.203,3.427,.667,.683,.194)
        B('Teal',s*x,7.208,3.57,.79,.77,.13)
    for x in [4.085,9.195]:
        B('Glass',s*x,7.28,1.995,4.611,.022,2.385)
        for t in [-2.268,-.766,.766,2.268]:
            B('Dark',s*x+t,7.218,2.015,.082,.141,2.405)
        for z in [.867,2.634,3.142]:
            B('Dark',s*x,7.214,z,4.615,.138,.093)
        for t in [-1.57,0,1.57]:
            B('Teal',s*x+t,7.157,2.875,1.402,.016,.334)
        if x>8:face('Poster',(s*x,7.152,1.88),.906,1.359)
    # Pitched sheet metal awnings.
    x=s*6.851
    add('Teal',[(x-5.342,6.124,3.04),(x+5.342,6.124,3.04),(x+5.342,7.383,3.57),(x-5.342,7.383,3.57)],[(0,1,2,3)])
    for i in range(22):
        dx=x-5.27+i*.501
        pipe('Steel',[(dx,6.125,3.044),(dx,7.3,3.54)],.016,6)
    B('Teal',x,6.124,2.97,10.64,.114,.189)
    B('Amber',x,6.068,2.87,10.641,.055,.048)
    for dx in [1.62,6.66,11.686]:
        pipe('Dark',[(s*dx,7.126,2.409),(s*dx,6.138,2.994)],.039)
    for y in [9.5,13.2]:
        B('Light',s*6,y,3.673,9.66,.25,.081)
    for x in [4.4,8.8]:
        B('Dark',x*s,7.074,3.886,.711,.253,.3)
        B('Light',x*s,6.929,3.836,.626,.063,.149)
    B('Steel',s*11.226,15.256,2.069,.16,.173,4.144)
B('Stucco',0,7.35,3.863,24,.365,1.387)
B('Stucco',0,11.2,4.088,24,8,.443)
B('Teal',0,11.2,4.427,24.27,8.194,.127)
B('Ivory',0,11.2,4.576,24.397,8.278,.206)
B('Teal',0,11.2,4.706,24.524,8.365,.068)
B('Dark',0,11.2,4.75,23.478,7.659,.043)
for x in [-7.8,6.2]:
    B('Steel',x,12.875,5.127,2.132,1.81,.722)
    for i in range(6):B('Dark',x,11.957,4.892+i*.093,1.949,.03,.046)
    for k in [-.5,.5]:
        cx=x+k
        C('Dark',cx,12.83,5.51,.459,.093,24)
        for radius in [.185,.322,.44]:
            pipe('Steel',[(cx+radius*cos(a*pi/16),12.83+radius*sin(a*pi/16),5.622) for a in range(33)],.009,6)
        for j in range(4):
            t=pi*j/4
            pipe('Steel',[(cx+.456*v*cos(t),12.83+.456*v*sin(t),5.628) for v in [-1,1]],.009,6)
        co='Fan'+str((2 if x>0 else 0)+(1 if k>0 else 0))
        C('Steel',cx,12.83,5.581,.091,.064,14)
        for j in range(5):
            a=2*pi*j/5
            v=[(cx+r*cos(t+a),12.83+r*sin(t+a),z) for r,t,z in
               [(.069,-.46,5.57),(.355,-.16,5.57),(.41,.013,5.576),(.372,.415,5.596),(.105,.4,5.59)]]
            add('Steel',v,[(0,1,2,3,4)])
        co='Market'
# Street-level heat rejection unit for the refrigerated cases.
B('Concrete',12.46,10.82,.13,.98,2.4,.24)
B('Ivory',12.452,10.82,.937,.773,2.25,1.37)
B('Steel',12.47,10.82,1.647,.833,2.29,.073)
for j in range(2):
    cy=10.297+j*1.046
    pipe('Dark',[(12.824,cy,.972),(12.861,cy,.972)],.482,28)
    for radius in [.165,.258,.356,.475]:
        pipe('Steel',[(12.954,cy+radius*cos(a*pi/16),.972+radius*sin(a*pi/16)) for a in range(33)],.009,6)
    for k in range(4):
        t=pi*k/4
        pipe('Steel',[(12.962,cy+.49*v*cos(t),.972+.49*v*sin(t)) for v in [-1,1]],.009,6)
    co='Fan'+str(4+j)
    pipe('Steel',[(12.87,cy,.972),(12.935,cy,.972)],.088,12)
    for k in range(5):
        a=2*pi*k/5
        v=[(u,cy+r*cos(t+a),.972+r*sin(t+a)) for r,t,u in
           [(.068,-.46,12.88),(.371,-.16,12.88),(.433,.013,12.89),(.38,.435,12.91),(.105,.4,12.91)]]
        add('Steel',v,[(0,1,2,3,4)])
    co='Market'
for j in range(2):
    pipe('Dark',[(12.431+j*.109,11.92,.59),(12.431+j*.109,12.23,.59),(12.431+j*.109,12.32,.66),(12.431+j*.109,12.32,1.92),(11.94,12.32,1.92)],.03)
# Double doors, stepped false front, cantilever canopy.
B('Glass',0,7.27,2.978,2.595,.028,.398)
B('Dark',0,7.255,2.747,2.705,.196,.136)
B('Steel',0,7.568,2.713,5.225,.266,.191)
B('Dark',0,7.584,2.611,5.12,.071,.036)
B('Dark',0,7.06,2.635,.313,.145,.105)
B('Amber',0,6.98,2.645,.078,.018,.036)
for s in [-1,1]:
    B('Dark',s*1.25,7.26,1.457,.093,.162,2.716)
    co='SlideL' if s<0 else 'SlideR'
    B('Glass',s*.626,7.608,1.373,1.193,.018,2.365)
    for x in [.034,1.222]:B('Dark',s*x,7.608,1.358,.066,.071,2.494)
    for z in [.217,1.037,2.555]:B('Dark',s*.626,7.608,z,1.24,.074,.105)
    B('Steel',s*.626,7.608,.171,1.241,.077,.102)
    B('Teal',s*.626,7.608,1.383,1.14,.026,.13)
    B('Amber',s*.626,7.608,1.293,1.14,.028,.033)
    for t in range(3):
        q=s*(.43+.164*t)
        for k in [-1,1]:
            pipe('Ivory',[(q,7.608+.019*k,1.344),(q+.057*s,7.608+.019*k,1.383),(q,7.608+.019*k,1.42)],.009,6)
co='Market'
B('Ivory',0,6.684,3.047,5.742,1.744,.29)
B('Teal',0,5.794,3.03,5.838,.132,.276)
B('Amber',0,5.704,2.901,5.876,.105,.065)
B('Stucco',0,7.17,4.222,6.047,.756,2.054)
B('Teal',0,7.17,5.316,6.226,.877,.167)
B('Amber',0,7.17,5.408,6.268,.913,.053)
B('Dark',0,6.744,4.188,5.582,.144,1.243)
face('Shop',(0,6.658,4.188),5.429,1.086)
for s in [-1,1]:
    for j in [0,1,2]:
        B('Brick',s*(2.319-.086*j),6.789,5.572+.162*j,.253,.294,.31)
    B('Dark',s*10.854,6.745,.939,1.114,.736,1.687)
    B('Ivory',s*10.854,6.367,.911,1.045,.049,1.509)
    face('Poster',(s*10.854,6.337,.93),.929,1.3935)

# Seven-segment pump IDs on both valances.
co='Pumps'
for idx,(x,y) in enumerate([(-4,-6.8),(-4,-1.2),(4,-6.8),(4,-1.2)]):
    for s in [-1,1]:
        for seg in [[1,2],[0,1,6,4,3],[0,1,6,2,3],[1,2,5,6]][idx]:
            dx,dz=[(0,1),(.5,.5),(.5,-.5),(0,-1),(-.5,-.5),(-.5,.5),(0,0)][seg]
            B('Ivory',x+s*.477,y+s*dx*.087,2.293+dz*.087,.018,.079 if dx==0 else .024,.022 if dx==0 else .077)

exec(compile((SRC/'market.py').read_text(encoding='utf8'),'market.py','exec'))
output=[]
for (section,mat),(verts,faces,smooth,uv) in parts.items():
    if section not in cols:cols[section]=collection('COL_'+section)
    name='SM_'+section+'_'+mat
    mesh=bpy.data.meshes.new(name);mesh.from_pydata(verts,[],faces);mesh.update()
    assert not mesh.validate(), name
    ob=bpy.data.objects.new(name,mesh);cols[section].objects.link(ob)
    mesh.materials.append(mats[mat]);output.append(ob)
    layer=mesh.uv_layers.new(name='UVMap')
    layer.data.foreach_set('uv',[j for pair in uv for j in pair])
    mesh.polygons.foreach_set('use_smooth',smooth)
    if mat in {'Steel','Dark','Teal','Ivory','Amber','Concrete','Stucco','Brick'}:
        bevel=ob.modifiers.new('Machined edges','BEVEL');bevel.width=.006 if mat in ('Steel','Dark','Amber') else .015
        bevel.segments=1;bevel.angle_limit=radians(55);bevel.harden_normals=True
        ob.modifiers.new('Face weighting','WEIGHTED_NORMAL')
    ob.select_set(True)
bpy.context.view_layer.update()
for ob in output:ob.rotation_euler.z=pi
bpy.context.view_layer.update()
out=SRC/'Station.tmp.fbx'
if '--no-export' not in sys.argv:
    bpy.ops.export_scene.fbx(filepath=str(out),use_selection=True,object_types={'MESH'},use_mesh_modifiers=True,axis_forward='-Z',axis_up='Y',use_space_transform=True,bake_space_transform=False,apply_scale_options='FBX_SCALE_ALL',add_leaf_bones=False,bake_anim=False,path_mode='STRIP',mesh_smooth_type='FACE',use_triangles=True)
    os.replace(out,ART/'Station.fbx')
for ob in output:ob.rotation_euler.z=0
bpy.context.view_layer.update()
deps=bpy.context.evaluated_depsgraph_get()
print('SOL MESA meshes',len(output),'tris',sum(len(o.evaluated_get(deps).data.loop_triangles) for o in output))
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(SRC/'Station.blend'))


if '--preview' in sys.argv:
    exec(compile((SRC/'studio.py').read_text(encoding='utf8'),'studio.py','exec'))

