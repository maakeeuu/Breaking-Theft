"""Good Sport Dick, Albuquerque. Blender 5.3 authoring and indexed game mesh export.
Coordinates in metres: Blender +Y is the back of the shop. Unity swaps Y/Z.
Run: blender -b --factory-startup --python store.py -- E:\Previews
"""
from pathlib import Path
import bpy, math, sys, random, json, struct, gzip, time
from collections import defaultdict
from math import sin,cos,pi,tau,sqrt
from mathutils import Vector, Matrix
root=Path(__file__).resolve().parents[3]
assets=root/'Albuquerque/Assets'
art=assets/'Art/BloodCargo/Sports'
output=Path(sys.argv[sys.argv.index('--')+1]) if '--' in sys.argv else root/'Checks/Shop'
output.mkdir(exist_ok=True,parents=True)
random.seed(461)
choice=random.choice
rng=random.uniform
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene
mats={}
settings=[]
def paint(name,c='ffffff',rough=.58,metal=0,glow=0,tex='',normal='',reuse=''):
    m=mats[name]=bpy.data.materials.new(name)
    m.use_nodes=True
    v=tuple((int(c[i:i+2],16)/255)**2.2 for i in [0,2,4])
    m.diffuse_color=(*v,1)
    bs=m.node_tree.nodes.get('Principled BSDF')
    bs.inputs['Base Color'].default_value=(*v,1)
    bs.inputs['Roughness'].default_value=rough
    bs.inputs['Metallic'].default_value=metal
    if glow:
        bs.inputs['Emission Color'].default_value=(*v,1)
        bs.inputs['Emission Strength'].default_value=2.8 if glow>12 else .3
    if name=='Glass':
        bs.inputs['Alpha'].default_value=.215
        m.surface_render_method='DITHERED'
    if reuse:tex='Art/SolMesa/Textures/SM_'+name+'.png' if name not in ('Glass','Light') else ''
    if tex:
        n=m.node_tree.nodes.new('ShaderNodeTexImage')
        n.image=bpy.data.images.load(str(assets/tex),check_existing=True)
        if c!='ffffff':
            mult=m.node_tree.nodes.new('ShaderNodeMixRGB')
            mult.blend_type='MULTIPLY'
            mult.inputs[0].default_value=1
            mult.inputs[2].default_value=(*v,1)
            m.node_tree.links.new(n.outputs[0],mult.inputs[1])
            n=mult
        m.node_tree.links.new(n.outputs[0],bs.inputs['Base Color'])
        if glow:m.node_tree.links.new(n.outputs[0],bs.inputs['Emission Color'])
    settings.append(dict(name=name,color=c,smooth=1-rough,metal=metal,glow=glow,texture=tex,normal=normal,reuse=bool(reuse)))
for s in ('Asphalt','Concrete','Brick','Stucco','Ivory','Dark','Steel'):
    paint(s,rough=.39 if s in ('Steel','Dark') else .76,metal=.55 if s in ('Steel','Dark') else 0,reuse=True)
paint('Glass','588584',.12,reuse=True)
for name,c,r,m in [('Palm','124b40',.42,.16),('Emerald','117057',.38,.05),('Fire','db4120',.39,.12),
    ('Ochre','ffb227',.44,.05),('Wine','882533',.68,0),('Blue','28517b',.61,0),('Rubber','25282c',.76,0),
    ('Clay','b66b3c',.73,0),('Olive','727947',.9,0),('Sage','759378',.86,0),('Stone','94755b',.81,0),
    ('Silver','b9c1c5',.29,.68),('Smoke','415464',.5,.1),('Chalk','fdf5db',.46,0),('Navy','162a34',.48,.05)]:
    paint(name,c,r,m)
paint('Lamp','fff3db',.31,0,85)
paint('Letter','fff1ce',.35,0,4)
paint('Print',rough=.56,glow=.62,tex='Art/BloodCargo/Sports/LeaguePrint.png')
paint('Screen',rough=.2,glow=5,tex='Art/BloodCargo/Sports/LeaguePrint.png')
paint('Maple',rough=.45,tex='Art/School/G15/Textures/Color_SCH_gym_maple_BC_001_70db4f528d_R.png',normal='Art/School/G15/Textures/Normal_SCH_gym_maple_N_001_203e93b631_R.png')
paint('Terrazzo',rough=.44,tex='Art/School/G15/Textures/Color_SCH_floor_terrazzo_BC_001_cf6fd5f6c8_R.png',normal='Art/School/G15/Textures/Normal_SCH_floor_terrazzo_N_001_a262aaf509_R.png')
parts={}
boxes=[]
lamps=[]
group='Shell'
def use(g):
    global group
    group=g
def p(x,y,z): return (x,y,z)
def unity(v): return dict(x=v[0],y=v[2],z=v[1])
def solid(x,y,z,w,d,h,kind=''):
    boxes.append(dict(pos=unity((x,y,z)),size=unity((w,d,h)),part=kind))
def lamp(x,y,z,kind=0):
    lamps.append(dict(pos=unity((x,y,z)),kind=kind))
def mesh(m,pts,faces,uv=None):
    key=group+(' Glass' if m=='Glass' else '')
    if key not in parts:parts[key]=([],[],[],[])
    v,f,c,tex=parts[key]
    n=len(v)
    v.extend(pts)
    f.extend(tuple(i+n for i in face) for face in faces)
    c.extend([m]*len(faces))
    tex.extend(uv if uv is not None else [None]*len(faces))
def box(m,x,y,z,w,d,h,rot=0,col=False,edge=0):
    a,b=w/2,d/2
    if edge:
        e=min(edge,a*.8,b*.8)
        ring=((-a+e,-b),(a-e,-b),(a,-b+e),(a,b-e),(a-e,b),(-a+e,b),(-a,b-e),(-a,-b+e))
    else:ring=((-a,-b),(a,-b),(a,b),(-a,b))
    n=len(ring)
    co,si=cos(rot),sin(rot)
    mesh(m,[(x+co*u-si*v,y+si*u+co*v,t) for t in (z-h/2,z+h/2) for u,v in ring],
        [tuple(reversed(range(n))),tuple(range(n,n*2))]+[(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)])
    if col:solid(x,y,z,w,d,h,group if group in ('Left','Right') else '')
def rod(m,a,b,r,n=10,r2=None,cap=True):
    a,b=Vector(a),Vector(b)
    v=(b-a).normalized()
    u=v.orthogonal().normalized()
    t=v.cross(u)
    arr=[u*cos(i*tau/n)+t*sin(i*tau/n) for i in range(n)]
    mesh(m,[center+k*rad for center,rad in ((a,r),(b,r if r2 is None else r2)) for k in arr],
        [(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)]+([tuple(reversed(range(n))),tuple(range(n,n*2))] if cap else []))
def post(m,x,y,z0,z1,r,n=10,r2=None):
    rod(m,(x,y,z0),(x,y,z1),r,n,r2)
def line(m,points,r,n=6):
    for a,b in zip(points,points[1:]):rod(m,a,b,r,n,cap=False)
def ball(m,x,y,z,r,lat=6,lon=10,sy=1,sz=1):
    v=[(x+r*cos(a)*sin(b),y+r*sy*sin(a)*sin(b),z-r*sz*cos(b)) for b in (j*pi/lat for j in range(1,lat)) for a in (i*tau/lon for i in range(lon))]
    h=len(v)
    v.extend(((x,y,z-r*sz),(x,y,z+r*sz)))
    f=[(j*lon+i,j*lon+(i+1)%lon,(j+1)*lon+(i+1)%lon,(j+1)*lon+i) for j in range(lat-2) for i in range(lon)]
    for i in range(lon):f.extend([(h,(i+1)%lon,i),(h+1,h-lon+i,h-lon+(i+1)%lon)])
    mesh(m,v,f)
def graphic(id,x,y,z,w,h,ang=0,surface='Print'):
    # left-to-right when viewed from the face normal
    xx,yy=cos(ang)*w/2,sin(ang)*w/2
    if id>=20:idx=7;u=(id-20)%4/4;v=(id-20)//4/2;du,dv=.25,.5
    elif id>=10:idx=6;u=(id-10)%2/2;v=(id-10)//2/4;du,dv=.5,.25
    else:idx=id;u=v=0;du=dv=1
    u0=(idx%2+u)/2+.002;u1=u0+du/2-.004
    v1=1-(idx//2+v)/4-.002;v0=v1-dv/4+.004
    mesh(surface,[(x-xx,y-yy,z-h/2),(x+xx,y+yy,z-h/2),(x+xx,y+yy,z+h/2),(x-xx,y-yy,z+h/2)],[(0,1,2,3)],[[(u0,v0),(u1,v0),(u1,v1),(u0,v1)]])
fonts={}
def text(s,x,y,z,w,h,m='Letter',depth=.04,font='impact',slant=.08):
    if font not in fonts:fonts[font]=bpy.data.fonts.load('C:/Windows/Fonts/'+font+'.ttf')
    c=bpy.data.curves.new('Type','FONT')
    c.font=fonts[font]
    c.body=s;c.extrude=depth/2;c.resolution_u=4;c.shear=slant
    o=bpy.data.objects.new('Letter',c)
    sc.collection.objects.link(o)
    g=bpy.context.evaluated_depsgraph_get()
    ob=o.evaluated_get(g)
    geo=ob.to_mesh()
    lo=[min(t.co[i] for t in geo.vertices) for i in range(2)]
    hi=[max(t.co[i] for t in geo.vertices) for i in range(2)]
    mesh(m,[(x+w*((a.co.x-lo[0])/(hi[0]-lo[0])-.5),y-a.co.z,z+h*((a.co.y-lo[1])/(hi[1]-lo[1])-.5)) for a in geo.vertices],[tuple(f.vertices) for f in geo.polygons])
    ob.to_mesh_clear()
    bpy.data.objects.remove(o,do_unlink=True)

# Cast plinth, shell, saw-cut blocks and ribbed roof edge.
use('Shell')
box('Terrazzo',0,12,.06,46,24,.12,col=True)
box('Stucco',0,23.83,3.54,46,.34,7.08,col=True)
box('Dark',0,12,6.54,46,24,.21,col=True)
box('Stucco',0,.12,5.49,46,.31,3.05,col=True)
for s in [-1,1]:
    box('Stucco',s*22.82,12,3.5,.36,24,7,col=True)
    box('Brick',s*20,.12,2,6,.34,4,col=True)
    box('Brick',s*22.83,12,.69,.4,24,1.22)
    box('Palm',s*22.82,12,6.64,.52,24.25,.84)
    box('Dark',s*22.82,12,7.15,.62,24.4,.15)
    for y in (5,11,17,23.6):
        box('Concrete',s*22.81,y,3.35,.61,.41,6.27)
    box('Brick',s*10.15,0,.4,13.7,.45,.72,col=True)
    box('Concrete',s*10.15,0,.77,13.7,.54,.11)
    box('Glass',s*10.1,.035,2.4,13.8,.025,3.2)
    solid(s*10.1,.035,2.4,13.8,.16,3.2)
    box('Glass',s*2.52,.04,1.56,1.66,.025,2.86)
    solid(s*2.52,.04,1.58,1.66,.16,2.94)
    for x in (3.4,10.2,17,22.58):
        box('Brick',s*x,0,3.32,.81,.94,6.64,col=True,edge=.035)
        box('Concrete',s*x,0,.38,.98,1.08,.82,edge=.07)
        box('Concrete',s*x,0,4,.92,1.05,.21,edge=.05)
        box('Concrete',s*x,0,6.2,.92,1.05,.26)
    for x in [1.71,3.4,5.1,6.8,8.5,10.2,11.9,13.6,15.3,17]:
        box('Dark',s*x,.015,2.05,.089,.147,3.95)
    for z in (.85,2.98,3.93):
        box('Dark',s*10.3,0,z,13.86,.163,.095)
    box('Fire',s*10.3,-.033,1.37,13.85,.012,.059)
box('Palm',0,-.17,6.57,46.6,.72,1.02)
box('Dark',0,-.17,7.1,46.85,.87,.13)
box('Palm',0,23.85,6.7,46.5,.59,.78)
box('Brick',0,23.85,.66,46,.45,1.32)
box('Glass',0,0,3.48,6.8,.03,.96)
box('Dark',0,0,3.02,6.82,.38,.24,col=True)
box('Dark',0,0,3.96,6.82,.38,.18)
for x in (-1.71,0,1.71):box('Dark',x,0,3.48,.078,.147,.96)
# entrance sliding leaves in a separate track
for s in (-1,1):
    use('Left' if s==-1 else 'Right')
    x=s*.86
    box('Glass',x,-.115,1.53,1.71,.021,2.76)
    solid(x,-.115,1.52,1.71,.102,2.8,group)
    for z,h in ((.21,.16),(1.24,.088),(2.84,.098)):box('Dark',x,-.117,z,1.71,.091,h)
    for q in (-.81,.81):box('Dark',x+q,-.12,1.53,.081,.093,2.78)
    graphic(16,x,-.138,1.82,.61,.148)
    for i in range(-2,3):
        rod('Ochre',(x+i*.19,-.17,1.24),(x+i*.19,-.18,1.24),.03,8)
use('Shell')
box('Palm',0,-.42,6.58,17.1,.66,4.76,col=True)
box('Emerald',0,-.76,6.61,16.9,.13,4.18)
box('Dark',0,-.36,8.99,17.4,.92,.16)
box('Ochre',0,-.8,8.58,16.94,.081,.092)
for s in (-1,1):
    box('Brick',s*8.46,-.32,6.58,.53,1,4.88)
    box('Concrete',s*8.46,-.32,9.05,.72,1.2,.23,edge=.04)
    box('Fire',s*15.83,-.18,5.59,14.4,.26,.24)
    box('Ochre',s*15.83,-.18,5.37,14.4,.27,.11)
    box('Palm',s*15.83,-.18,4.74,14.4,.27,1.12)
    text('OUTDOOR   +   TRAINING' if s<0 else 'DIAMOND   +   FIELD',s*15.83,-.347,4.75,10.2,.56,'Letter',.058,'ARIALNB',0)
# cast channel letters and baseball crest
for m,off in (('Navy',.07),('Letter',0)):
    text('GOOD SPORT DICK',1.64,-.97+off,6.94-off,12.01,1.94,m,.118)
text('A L B U Q U E R Q U E     /     E S T .   1 9 7 6',1.78,-.874,5.43,10.7,.34,'Letter',.07,'arialbd',0)
rod('Navy',(-6.19,-.85,6.69),(-6.19,-1.02,6.69),1.69,48)
rod('Ochre',(-6.19,-1.02,6.69),(-6.19,-1.068,6.69),1.612,48)
rod('Letter',(-6.19,-1.068,6.69),(-6.19,-1.112,6.69),1.483,48)
for s in (-1,1):
    def stitch(t):
        return Vector((-6.19+s*(2.28-1.82*cos(t)),-1.127,6.69+1.82*sin(t)))
    line('Fire',[stitch(i*.045) for i in range(-15,16)],.035)
    for j in range(-6,7):
        a=stitch(j*.107);d=Vector((.12,0,-.058*s))
        rod('Fire',a-d,a+d,.035,6)
box('Palm',0,-1.85,4.17,18.42,4.17,.29,col=True)
box('Dark',0,-3.93,4.27,18.62,.26,.15)
box('Fire',0,-3.97,4.08,18.52,.24,.21)
box('Ochre',0,-3.99,3.935,18.55,.18,.069)
for s in (-1,1):
    box('Brick',s*8.47,-3.37,2,.61,.62,4.05,col=True,edge=.036)
    box('Concrete',s*8.47,-3.37,.54,.78,.79,.96,edge=.045)
    box('Concrete',s*8.47,-3.37,3.67,.75,.75,.19)
    for x in (10.4,12.1,13.8,15.5):
        box('Palm',s*x,-.75,3.86,1.7,1.94,.135)
        box('Fire',s*x,-1.68,3.725,1.7,.11,.21)
    for x in (11,14,16.5):
        rod('Dark',(s*x,-.35,3.07),(s*x,-1.62,3.8),.05)
    for x in (1.45,5.8):
        post('Lamp',s*x,-2.62,3.98,4.038,.171,16)
    lamp(s*4,-2.3,3.69,1)
    # Backlit curbside sports posters
    box('Dark',s*19.86,-.112,2.39,4.16,.19,2.21)
    graphic(2 if s==-1 else 1,s*19.86,-.212,2.39,4,2)
use('Facade')
for i in range(-54,55):
    box('Emerald',i*.42,-.541,6.57,.034,.045,.93)
for x in (-7,-3.5,0,3.5,7):
    box('Silver',x,-2,4.01,.021,3.72,.045)
for s in (-1,1):
    for y in (1.1,21.8):
        post('Steel',s*23.09,y,.32,6.73,.087)
        for z in (1.05,3.97,6.1):post('Dark',s*23.09,y,z,z+.09,.098)
        rod('Steel',(s*23.09,y,.32),(s*23.47,y,.21),.09)
for x in [-16,13]:
    box('Steel',x,24.026,2.4,6.36,.157,4.85)
    for j in range(24):box('Dark',x,24.124,j*.19+.16,6.33,.04,.019)
    box('Dark',x,24.47,4.97,6.99,1.6,.133)
    for s in (-1,1):
        post('Ochre',x+s*3.47,24.85,.03,1.24,.124)
        solid(x+s*3.47,24.85,.62,.25,.25,1.23)
        post('Rubber',x+s*3.47,24.85,1.02,1.15,.125)
for x in [-15,0,15]:
    box('Steel',x,14,7.15,5,3.63,1.05,col=True,edge=.19)
    for i in range(9):box('Rubber',x,12.154,6.78+i*.093,4.75,.063,.042)
    for dx in (-1,1):
        post('Dark',x+dx,14,7.63,7.79,.88,16)
        for j in range(-4,5):
            box('Silver',x+dx+j*.17,14,7.796,.04,2*sqrt(.77-(j*.17)**2),.032)

# Exposed trusses, galvanised air ducts and suspended fixtures.
use('Inside')
for y in [4.5,10,15.5,21]:
    for z in [5.45,6.31]:
        box('Navy',0,y,z,45.21,.17,.13)
        box('Steel',0,y,z-.076,45.21,.23,.04)
    for i in range(-18,18):
        rod('Steel',(i*1.25,y,6.23 if i%2 else 5.54),((i+1)*1.25,y,5.54 if i%2 else 6.23),.056,4)
for x in [-12,12]:
    rod('Steel',(x,1.1,5.0),(x,23.5,5.0),.37,16)
    for i in range(11):
        y=1.6+i*2
        rod('Silver',(x,y,5),(x,y+.054,5),.39,16)
        if i%2==0:
            box('Dark',x,y,4.646,.55,.92,.16)
            for k in range(6):box('Silver',x,y-.35+k*.14,4.564,.48,.06,.02)
for y in [3.2,8.5,14.3,19.5]:
    for x in range(-20,21,5):
        box('Steel',x,y,4.91,3.54,.46,.113,edge=.04)
        for dx in [-1.4,1.4]:post('Dark',x+dx,y,4.93,6.44,.015,5)
        for dy in [-.135,0,.135]:box('Lamp',x,y+dy,4.848,3.42,.09,.024)
for y in (4.4,12,19.5):
    for x in (-17.5,-8.7,0,8.7,17.5):lamp(x,y,4.55)
for s in (-1,1):
    for z,h,m in [(.22,.2,'Rubber'),(3.49,.14,'Fire'),(3.63,.068,'Ochre'),(4.32,1.33,'Palm')]:
        box(m,s*22.61,12,z,.13,23.45,h)
    for y in [4,11.8,19.6]:
        box('Brick',s*22.55,y,3.05,.43,.6,6,col=True)
    for i in range(3):
        graphic(([10,14,11] if s<0 else [13,12,17])[i],s*22.494,6.3+i*6.86,4.24,4.46,1.04,-s*pi/2)
    box('Palm',s*2.35,12,.123,.18,22,.006)
    box('Ochre',s*2.477,12,.123,.063,22,.006)
    box('Maple',s*12.23,14.86,.123,17.33,9.24,.006)
box('Palm',0,23.6,4.29,45.2,.15,1.31)
box('Fire',0,23.598,3.52,45.22,.15,.18)
for x,id in [(-17,14),(-8.5,11),(0,10),(8.5,17),(17,12)]:graphic(id,x,23.512,4.31,4.7,1.07)
for x,id in [(-6,0),(6,2)]:
    box('Navy',x,.39,3.35,3.73,.12,1.78)
    graphic(id,x,.46,3.35,3.54,1.63,pi)
box('Rubber',0,1.57,.127,3.87,2.38,.014,edge=.067)
for x in (-1.84,1.84):
    # Anti-theft sensors flank the entrance mat
    box('Dark',x,1.34,.235,.215,.78,.23,col=True,edge=.034)
    for y in (1,1.68):post('Ivory',x,y,.35,1.61,.043,8)
    box('Ivory',x,1.34,1.64,.086,.74,.15,edge=.035)
    box('Emerald',x,1.34,1.721,.081,.63,.033)
    box('Glass',x,1.34,1,.047,.654,1.17,col=True)
def suspended(id,x,y,z,w,h,m='Palm'):
    box(m,x,y,z,w+.14,.12,h+.14,edge=.04)
    for dx in (-w*.38,w*.38):
        post('Dark',x+dx,y,z+h*.5,5.66,.015,6)
    graphic(id,x,y-.065,z,w,h)
    graphic(id,x,y+.065,z,w,h,pi)
def bay(x,y,w,d,h,levels,metal='Steel',body='Ivory'):
    box('Rubber',x,y,.238,w-.08,d-.06,.232,edge=.04)
    box(body,x,y,h*.5+.15,w-.05,.11,h-.22)
    solid(x,y,h*.5+.065,w,d,h-.11)
    for i in (-1,1):
        box(metal,x+i*(w*.5-.056),y,h*.5+.082,.104,.18,h-.14)
        box(metal,x+i*(w*.5-.056),y,.292,.11,d,.13,edge=.032)
    for z in levels:
        box(body,x,y,z,w,d,.065,edge=.037)
        for s in (-1,1):box(metal,x,y+s*d*.5,z-.015,w,.026,.057)
    box(metal,x,y,h,w,.21,.08)
def pack(x,y,z,w,d,h,style,face=-1):
    tone=['Fire','Navy','Palm','Wine','Ochre','Blue','Olive','Clay'][style%8]
    box(tone,x,y,z,w,d,h,edge=.012)
    box('Chalk',x,y,z+h*.38,w+.009,d+.009,.014)
    graphic(20+style%8,x,y+face*(d/2+.002),z-.015,w*.86,h*.68,0 if face<0 else pi)
def kit(x,y,z,w,num,sgn=-1):
    for i in range(num):
        pack(x-w/2+w*(i+.5)/num,y,z+.158,w/num-.026,.347,.25,(i+round(z*4))%8,sgn)
def bat(x,y,start,base,grip,scale=1):
    for low,high,r,r2,m in [(0,.029,.028,.028,grip),(.029,.319,.014,.014,grip),(.319,.347,.016,.017,'Ochre'),(.347,.65,.017,.035,base),(.65,.864,.035,.035,base),(.864,.875,.035,.03,base)]:
        post(m,x,y,start+low*scale,start+high*scale,r,10,r2)
    post('Fire',x,y,start+.709*scale,start+.733*scale,.0355,10)
    post('Navy',x,y,start+.757*scale,start+.766*scale,.0356,10)
def baseball(x,y,z):
    ball('Chalk',x,y,z,.052,6,10)
    for s in (-1,1):
        line('Fire',[(x+s*(.019+.013*abs(i/2)),y-.045*sqrt(1-.8*(i/2)**2),z+i*.017) for i in range(-2,3)],.0024,4)
def hoopball(x,y,z,r=.126,m='Fire'):
    ball(m,x,y,z,r,7,12)
    if m=='Lamp':return
    for a in range(2):
        line('Rubber',[(x+r*1.003*cos(i*tau/12),y+r*sin(i*tau/12)*a,z+r*sin(i*tau/12)*(1-a)) for i in range(13)],.004,4)
    for s in (-1,1):
        line('Rubber',[(x+s*r*(.39+.22*(i/4)**2),y-r*.92*sqrt(1-.97*(i/4)**2),z+r*.8*i/4) for i in range(-4,5)],.004,4)
# Feature wall and real timber plinth. Selected bat is supplied by the game as a removable prop.
use('Diamond')
suspended(1,10,15.1,3.48,4.08,1.79,'Navy')
bay(10,15.05,6,1.41,2.41,[.37,2.31],'Palm','Maple')
box('Navy',10,14.831,1.36,2.61,.264,1.91,edge=.067)
box('Emerald',10,14.683,1.35,2.47,.05,1.79)
graphic(0,10,14.649,1.786,1.44,.719)
box('Maple',10,14.356,.654,2.59,.67,.462,col=True,edge=.065)
box('Palm',10,14.353,.895,2.61,.699,.061,edge=.045)
box('Fire',10,14.009,.72,2.08,.044,.18,edge=.02)
text('SELECT  SERIES    /    33 IN.',10,13.979,.725,1.75,.103,'Letter',.011,'ARIALNB',0)
graphic(5,10.87,14.25,1.145,.542,.26)
box('Dark',10.87,14.267,1.145,.57,.03,.29)
for dx in [-.24,.24]:
    box('Steel',10+dx,14.216,1.012,.045,.099,.18)
    line('Silver',[(10+dx,14.246,1.19),(10+dx,14.234,1.118),(10+dx,14.184,1.095),(10+dx,14.13,1.117),(10+dx,14.123,1.163)],.008)
box('Lamp',10,14.43,2.248,2.58,.053,.034)
for s in (-1,1):
    x=10+s*2.115
    for h in (.475,1.116,1.376,2.017):
        box('Steel',x,14.657,h,1.482,.325,.061)
    for row in (0,1):
        for i in range(8):
            bat(x-.609+i*.174,14.584,.41+.902*row,choice(['Maple','Chalk','Silver','Clay']),choice(['Rubber','Blue','Wine']))
    for j in range(2):
        box('Dark',10+s*(1.71+j*.689),14.471,1.127,.194,.035,.112)
        graphic(5,10+s*(1.71+j*.689),14.45,1.127,.187,.089)
for z in [.53,1.048,1.566]:
    box('Maple',10,15.396,z,5.9,.681,.055)
    kit(10,15.434,z,5.83,12,1)
for x in [5.054,14.946]:
    bay(x,15.05,2.29,1.23,1.68,[.36,.97,1.6],'Palm')
    for s in [-1,1]:
        for y in [15.05+s*.327]:
            kit(x,y,.36,2.18,5,s)
            kit(x,y,.97,2.18,5,s)
    for i in range(8):
        baseball(x-.814+i*.232,14.735,1.686)
        box('Dark',x-.814+i*.232,14.735,1.631,.114,.117,.038)
    box('Steel',x,15.05,1.906,2.23,.118,.582)
    graphic(17,x,14.98,1.908,2.1,.5)
# till, conveyor and customer facing reader
use('Till')
suspended(3,5.52,3.688,3.18,3.31,1.4,'Fire')
for x in (5.5,10.25):
    box('Rubber',x,3.687,.235,3.453,1.273,.23,edge=.112)
    box('Palm',x,3.687,.685,3.58,1.348,.707,col=True,edge=.106)
    box('Fire',x,3.687,1.035,3.596,1.37,.074,edge=.11)
    box('Maple',x,3.687,1.1,3.634,1.429,.088,edge=.112)
    graphic(0,x,4.369,.672,1.17,.54,pi)
    graphic(0,x,3.008,.672,1.17,.54)
    box('Rubber',x+.937,3.689,1.154,1.319,1.144,.024,edge=.064)
    for d in (-1,1):box('Silver',x+.936,3.688+d*.578,1.192,1.365,.037,.086,edge=.015)
    for i in range(4):box('Dark',x+.462+i*.273,3.688,1.167,.013,1.12,.007)
    post('Dark',x,4.113,1.151,1.599,.058)
    box('Dark',x,4.19,1.66,.747,.134,.49,edge=.041)
    graphic(4,x,4.269,1.66,.671,.372,pi,'Screen')
    box('Dark',x,4.318,1.228,.31,.217,.138,edge=.035)
    box('Emerald',x,4.301,1.302,.269,.128,.018,edge=.019)
    box('Rubber',x-.552,4.067,1.255,.373,.336,.213,edge=.044)
    box('Ivory',x-.552,4.067,1.365,.224,.108,.042)
    for i in range(4):
        pack(x-1.534+i*.21,4.173,1.288,.191,.188,.281,i+1,1)
    post('Steel',x-1.456,3.39,1.145,2.284,.026,8)
    box('Navy',x-1.456,3.39,2.284,.361,.182,.346,edge=.036)
    text('1' if x==5.5 else '2',x-1.456,3.283,2.286,.167,.265,'Letter',.026)
    box('Lamp',x-1.456,3.39,2.469,.323,.162,.051)

# Apparel and training floor. Stitched jersey silhouettes and shaped running shoes on slatwall.
tones=['Blue','Wine','Palm','Navy','Fire','Smoke','Emerald']
def jersey(x,y,z,col,sz=1,face=1):
    ring=[(-.227,.007),(.227,.007),(.207,.323),(.322,.27),(.407,.448),(.233,.602),(.097,.662),(.075,.6),(0,.566),(-.075,.6),(-.097,.662),(-.233,.602),(-.407,.448),(-.322,.27),(-.207,.323)]
    n=len(ring)
    mesh(col,[(x+dx*sz,y+dy,z+dz*sz) for dy in [-.034,.034] for dx,dz in ring],
        [tuple(range(n)),tuple(reversed(range(n,n*2)))]+[(i,i+n,(i+1)%n+n,(i+1)%n) for i in range(n)])
    for s in [-1,1]:
        rod('Ivory',(x+.316*sz*s,y-.036,z+.276*sz),(x+.398*sz*s,y-.036,z+.45*sz),.02*sz,5)
    line('Chalk',[(x+u*sz,y-.04,z+v*sz) for u,v in ring[6:11]],.013,5)
    line('Silver',[(x-.208*sz,y,z+.608*sz),(x,y,z+.714*sz),(x,y,z+.793*sz),(x,y-.046,z+.812*sz),(x,y-.084,z+.778*sz)],.009,5)
    graphic(20+tones.index(col),x,y-.041,z+.371*sz,.219*sz,.174*sz)
    if face:graphic(20+tones.index(col),x,y+.041,z+.371*sz,.219*sz,.174*sz,pi)
def shoe(x,y,z,col):
    # heel to toe raised tapered knit upper, thick contrasting sole and side panel
    rail=[(-.162,.046,.138),(-.115,.064,.156),(-.072,.066,.136),(-.026,.061,.161),(.036,.054,.107),(.11,.061,.091),(.166,.035,.068)]
    for m,h,k in [('Chalk',0,0), (col,.032,1)]:
        pts=[]
        for a,b,c in rail:
            top=c if k else .032
            lift=max(0,a-.104)*.3
            pts.extend((x+a,y+v,z+u+lift) for v,u in ((-b,h),(b,h),(b*.94,(top+h)/2),(b*.7,top),(-b*.7,top),(-b*.94,(top+h)/2)))
        mesh(m,pts,[tuple(reversed(range(6))),tuple(range(36,42))]+[(i*6+j,i*6+(j+1)%6,i*6+(j+1)%6+6,i*6+j+6) for i in range(6) for j in range(6)])
    line('Ochre',[(x-.098,y-.066,z+.083),(x-.043,y-.067,z+.049),(x+.101,y-.063,z+.079)],.009,5)
    for i in range(3):
        rod('Ivory',(x-.023+i*.023,y-.034,z+.159-i*.017),(x-.023+i*.023,y+.034,z+.159-i*.017),.005,5)
    ball('Rubber',x-.086,y,z+.138,.043,4,8,.764,.273)
def shoe_wall(x,y):
    bay(x,y,5.05,1,2.961,[.308,.968,1.628,2.288],'Navy','Maple')
    for tier in range(4):
        for j in range(7):
            a=x-2.139+j*.713
            u=.338+tier*.66
            pack(a,y-.275,u+.129,.534,.366,.25,(tier+j)%8)
            shoe(a,y-.275,u+.259,tones[(tier+j)%7])
def ballstand(x,y):
    bay(x,y,3.98,1.126,1.58,[.316,.744,1.172],'Navy')
    for tier in range(3):
        h=.35+tier*.428
        for s in [-1,1]:
            rod('Steel',(x-1.955,y+s*.456,h+.117),(x+1.955,y+s*.456,h+.117),.014,8)
            for i in range(11):
                a=x-1.69+i*.337
                if s<0:hoopball(a,y-.304,h+.131,.14,['Clay','Fire','Ochre'][tier])
                else:ball('Clay',a,y+.307,h+.121,.118,5,8,1.44,.946)
def rack(x,y):
    bay(x,y,5.05,1.09,2.2,[.395,1.123,2.105],'Navy','Maple')
    for i in range(6):
        a=x-2.022+.812*i
        for s in [-1,1]:
            jersey(a,y+s*.345,1.25,tones[(i+(3 if s<0 else 0))%7],.974)
            h=.452
            for q in range(4):
                box(tones[(i+q)%7],a,y+.306*s,h,.54,.381,.084,edge=.057)
                box('Ivory',a-.196,y+.306*s,h,.051,.387,.085,edge=.013)
                h+=.084
    for s in (-1,1):
        rod('Silver',(x-2.526,y+.348*s,2.006),(x+2.526,y+.348*s,2.006),.022)
def bench(x,y):
    for dx in [-1.17,1.17]:
        box('Navy',x+dx,y,.328,.13,.69,.416,edge=.039)
        box('Silver',x+dx,y,.15,.25,.73,.067,edge=.063)
    for j in range(5):box('Maple',x,y-.28+j*.14,.574,3.21,.121,.112,edge=.041)
    solid(x,y,.352,3.1,.69,.473)
use('Gear')
for x in [-18.45,-12.96]:
    shoe_wall(x,23.007)
    bench(x,20.268)
    rack(x,15.09)
    rack(x,9.418)
    for y in (4.414,):
        ballstand(x,y)
for x,id in [(-18.45,14),(-12.96,11),(-6.19,10)]:suspended(id,x,12,3.74,4.23,1.057,'Navy')
for x in (-7.15,-1.69):
    rack(x,23.054)
for x in (-6.493,):
    for y in [6,12.888,18.384]:
        bay(x,y,4.477,1.242,1.56,[.284,.698,1.115,1.53],'Steel','Ivory')
        for s in [-1,1]:
            for z in [.284,.698,1.115]:kit(x,y+s*.322,z,4.328,9,s)
for x in [4.354,9.56]:
    shoe_wall(x,23.114)
    bench(x,20.173)
for x in [5.373,11.38]:
    bay(x,9.42,3.872,1.24,1.42,[.347,.855,1.368],'Palm')
    for s in (-1,1):
        for h in (.347,.855):kit(x,9.42+.311*s,h,3.711,8,s)
    for i in range(7):
        a=x-1.498+i*.501
        h=1.417
        # billed caps with button crown
        ball(tones[i],a,9.38,h+.044,.131,5,10,1.16,.662)
        ball(tones[i],a,9.237,h,.105,4,8,1.17,.094)
        post('Chalk',a,9.38,h+.124,h+.138,.009,6)
        graphic(22,a,9.232,h+.055,.057,.044)
for x in (16.934,):
    ballstand(x,4.197)
    ballstand(x,9.42)
suspended(12,18.6,19.013,3.983,4.356,.982)
for x in [14.5,17.503,20.51]:
    post('Dark',x,22.94,.127,3.33,.092)
    box('Navy',x,21.788,3.284,.185,2.449,.168)
    rod('Steel',(x,22.94,2.345),(x,21.487,3.258),.052)
    post('Rubber',x,20.833,.633,2.489,.298,16)
    for j in [1.01,2.11]:post('Fire',x,20.833,j,j+.102,.304,16)
    for s in (-1,1):rod('Silver',(x+s*.201,20.833,2.48),(x,20.833,3.244),.018)
    graphic(21,x,20.527,1.639,.367,.356)
    solid(x,20.833,1.57,.571,.579,1.989)
    solid(x,22.94,1.69,.2,.2,3.24)
for y in (14.773,17.251):
    bay(19.533,y,3.618,.982,1.37,[.329,.753,1.177],'Navy','Steel')
    for k in range(3):
        for i in range(6):
            a=18.107+i*.568
            for s in (-1,1):
                b=y+.232*s
                h=.475+k*.424
                rod('Silver',(a-.152,b,h),(a+.152,b,h),.025,6)
                for side in (-1,1):
                    end=a+side*.173
                    rod('Rubber',(end-.058,b,h),(end+.058,b,h),.112,8)
                    rod('Blue' if k else 'Fire',(end-.017,b,h),(end+.017,b,h),.118,8)
# Perimeter graphics, battens and freestanding window merchandising.
for s in [-1,1]:
    for y in (7.5,15.9):
        box('Navy',s*22.484,y,2.024,.193,6.261,2.513)
        graphic(2 if s<0 else 1,s*22.37,y,2.024,6.107,2.38,-s*pi/2)
    for x in (6.824,13.55):
        box('Maple',s*x,1.003,.39,4.056,1.197,.56,edge=.121,col=True)
        for i in range(4):
            a=x-1.5+i
            box('Dark',s*a,1.01,.964,.695,.584,.59,edge=.064)
            jersey(s*a,.892,1.392,tones[(i+(2 if s>0 else 0))%7],1.22)
            post('Silver',s*a,1.015,1.246,2.32,.022)
            rod('Silver',(s*a,.838,2.316),(s*a,1.041,2.316),.019)
            graphic(20+i,s*a,.703,.941,.452,.398)

# Forecourt shopping lanes. Two-way driveway down center, aligned with the road shoulder.
use('Lot')
box('Asphalt',0,0,-.071,77.82,63.89,.217,edge=.511)
solid(0,0,-.07,77.82,63.89,.215)
box('Concrete',0,-2.16,.041,50.066,4.315,.158,col=True,edge=.211)
for i in range(-10,11):
    if i:box('Stone',i*2.421,-2.164,.121,.014,4.198,.003)
for y in [-1.4,-2.842]:
    box('Stone',0,y,.121,49.74,.013,.003)
for s in (-1,1):
    for i in range(9):
        x=s*(4.717+i*3.07)
        for y in [-7.638,-21.014]:
            box('Chalk',x,y,.039,.096,5.903,.005)
            if i<8:
                xx=x+s*1.535
                box('Concrete',xx,y+2.199,.136,1.926,.22,.187,edge=.047)
                for t in [-.619,.619]:box('Ochre',xx+t,y+2.199,.232,.332,.215,.008)
    for i in range(10):
        box('Chalk',s*(4.89+i*3.25),-17.923,.039,2.911,.091,.005)
    for j in range(9):
        box('Ochre',s*3.842,-5.489-j*2.984,.039,.115,1.65,.005)
    for j in range(9):
        box('Ochre',s*6.267,-5.431-j*.556,.039,2.476,.094,.005,-s*.631)
    for i in range(2):
        x=s*(9.311+i*3.07)
        box('Blue',x,-8.514,.039,1.661,1.612,.006,edge=.112)
        post('Chalk',x,-7.97,.043,.046,.138,12)
        box('Chalk',x,-8.336,.044,.118,.433,.007)
        box('Chalk',x+.288,-8.526,.044,.67,.113,.007)
        box('Chalk',x+.57,-8.711,.044,.113,.46,.007,.32)
        for j in range(10):
            t=.41*pi+j*pi*.15
            box('Chalk',x+.397*cos(t),-8.696+.397*sin(t),.044,.096,.212,.007,t)
    for x in (2.43,4.11,7.131,9.801,16.76,22.823):
        post('Ochre',s*x,-3.882,.12,1.024,.095,12)
        ball('Ochre',s*x,-3.882,1.024,.095,4,12,1,.707)
        post('Rubber',s*x,-3.882,.837,.913,.097,12)
        post('Steel',s*x,-3.882,.12,.263,.114,12)
        solid(s*x,-3.882,.594,.187,.187,.951)
    box('Concrete',s*21.181,-29.365,.143,34.853,4.414,.257,edge=1.135)
    box('Stone',s*21.181,-29.365,.213,34.521,4.07,.148,edge=.997)
    solid(s*21.181,-29.365,.16,34.51,4.12,.262)
    box('Concrete',s*37.011,1.4,.136,3.994,59.648,.268,edge=.735)
    box('Stone',s*37.011,1.4,.217,3.62,59.367,.139,edge=.715)
    solid(s*37.011,1.4,.16,3.755,59.33,.262)
    for x,y in [(s*32.812,-13.6),(s*23,-28.9)]:
        post('Concrete',x,y,.038,1,.384,12,.326)
        post('Dark',x,y,.99,7.432,.123,10,.072)
        solid(x,y,3.7,.309,.309,7.366)
        for t in [-1,1]:
            rod('Dark',(x,y,7.287),(x+t*.834,y,7.622),.066)
            box('Dark',x+t*.945,y,7.656,.815,.513,.216,edge=.09)
            box('Lamp',x+t*.945,y,7.543,.727,.422,.034,edge=.09)
        lamp(x,y,7.111,2)
for i in range(6):
    box('Chalk',0,-5.31-i*.811,.04,5.31,.375,.006)
# Roadside pylon on an integrated service island. Metallic rails and dimmer strips.
x,y=-11.457,-29.346
box('Brick',x,y,.794,7.244,1.89,1.133,col=True,edge=.217)
box('Concrete',x,y,1.353,7.442,2.03,.185,edge=.205)
for s in [-1,1]:
    box('Palm',x+s*2.198,y,3.471,.631,.763,4.32,col=True,edge=.057)
    box('Dark',x+s*2.198,y,1.887,.731,.813,.91,edge=.066)
box('Palm',x,y,6.878,8.469,1.328,4.269,edge=.176,col=True)
box('Ochre',x,y,9.054,8.567,1.313,.156,edge=.163)
box('Fire',x,y,4.531,7.417,1.211,.395,edge=.142)
box('Dark',x,y,3.251,7.224,1.151,1.769,edge=.133)
for s in [-1,1]:
    graphic(0,x,y+s*.682,6.878,8,4,0 if s<0 else pi,'Screen')
    graphic(16,x,y+s*.589,3.25,6.639,1.543,0 if s<0 else pi,'Screen')
use('Streetscape')
def yucca(x,y,z,r):
    for i in range(23):
        a,b=i*2.4,r*(.37+.66*i/22)
        front=Vector((cos(a),sin(a),0))
        side=Vector((-sin(a),cos(a),0))
        base=Vector((x,y,z))
        mid=base+front*(b*.46)+Vector((0,0,r*(.45-.26*i/22)))
        tip=base+front*b+Vector((0,0,r*(1.217-.947*i/22)))
        bend=mid+Vector((0,0,.074*r))
        v=[base-side*.031,base+side*.031,mid+side*.095*r,bend,mid-side*.095*r,tip]
        f=[(0,1,3),(1,2,3),(0,3,4),(3,2,5),(4,3,5)]
        mesh(choice(['Olive','Sage','Sage','Palm']),v,f+[tuple(reversed(g)) for g in f])
def cactus(x,y,z,r):
    post('Olive',x,y,z,z+2.821*r,.233*r,10,.179*r)
    ball('Olive',x,y,z+2.821*r,.18*r,4,10)
    for s in (-1,1):
        a=z+(.94 if s<0 else 1.41)*r
        line('Olive',[(x,y,a),(x+s*.571*r,y,a+.196*r),(x+s*.67*r,y,a+.424*r),(x+s*.67*r,y,a+1.141*r)],.137*r,9)
        ball('Olive',x+s*.67*r,y,a+1.141*r,.137*r,4,9)
    for i in range(10):
        t=i*tau/10
        rod('Sage',(x+.22*r*cos(t),y+.22*r*sin(t),z),(x+.173*r*cos(t),y+.173*r*sin(t),z+2.819*r),.015*r,4)
for s in (-1,1):
    for q in range(16):
        x=s*(5.913+1.99*q)
        if s>0 or abs(x+11.5)>4.4:
            if q%5==1:cactus(x,-29.436,.283,rng(.69,1.271))
            else:yucca(x,rng(-30.304,-28.406),.283,rng(.426,1.131))
    for j in range(21):
        a=s*rng(36.255,37.776);b=-26.286+2.633*j
        if j%7==6:cactus(a,b,.284,rng(.767,1.361))
        else:yucca(a,b,.286,rng(.371,1.098))
    for j in range(65):
        ball('Clay' if j%3 else 'Stone',s*rng(5.4,37.697),rng(-30.97,-27.65),.313,rng(.075,.35),3,5,rng(.615,1.38),rng(.44,.996))
    for q in [4.862,21.262]:
        x=s*q
        post('Clay',x,-1.47,.12,.687,.339,12,.477)
        post('Stone',x,-1.47,.687,.722,.465,12)
        post('Ochre',x,-1.47,.591,.646,.482,12)
        yucca(x,-1.47,.722,.684)
        solid(x,-1.47,.428,.787,.797,.615)
    for q in [6.367,17.274]:
        x=s*q
        post('Dark',x,-2.024,.123,1.053,.312,16)
        post('Steel',x,-2.024,.976,1.103,.348,16)
        post('Rubber',x,-2.024,1.103,1.111,.226,16)
        for i in range(14):post('Palm',x+.308*cos(i*tau/14),-2.024+.308*sin(i*tau/14),.211,.914,.026,5)
        solid(x,-2.024,.615,.616,.617,.986)
    x=s*13.689
    for i in range(5):box('Maple',x,-2.135+i*.131,.552,3.671,.118,.085,edge=.021)
    for i in range(4):box('Maple',x,-1.529,.727+i*.137,3.671,.095,.113,edge=.024)
    for d in (-1,1):
        line('Dark',[(x+d*1.458,-2.097,.12),(x+d*1.458,-2.097,.522),(x+d*1.458,-1.592,.522),(x+d*1.458,-1.592,1.134)],.047)
    solid(x,-1.823,.598,3.574,.6,.95)
# Nested trolleys in two return bays.
for x in (-19.02,19.02):
    for s in (-1,1):
        line('Silver',[(x+s*.568,-3.685,.12),(x+s*.568,-3.685,1.154),(x+s*.568,-.785,1.154),(x+s*.568,-.785,.12)],.046)
        rod('Dark',(x+s*.568,-3.685,.579),(x+s*.568,-.785,.579),.042)
    solid(x,-2.243,.596,1.219,2.977,1.089)
    for k in range(5):
        y=-1.426-k*.361
        for s in (-1,1):
            t=x+s*.281
            line('Silver',[(t,y+.408,.268),(t,y-.39,.268),(t,y-.503,1.076)],.024)
            for u in (-1,1):
                rod('Rubber',(t-.037,y+u*.359,.212),(t+.037,y+u*.359,.212),.093,8)
            for i in range(5):
                rod('Silver',(t,y-.401,.557+i*.087),(t,y+.423,.557+i*.087),.008,4)
            for i in range(7):
                rod('Silver',(t,y-.417+i*.14,.545),(t,y-.417+i*.14,.931),.008,4)
        for j in range(5):
            rod('Silver',(x-.282,y+.422,.557+j*.087),(x+.282,y+.422,.557+j*.087),.008,4)
        rod('Fire',(x-.328,y-.504,1.076),(x+.328,y-.504,1.076),.033)
        box('Palm',x,y,.524,.574,.844,.041,edge=.025)
        box('Palm',x,y-.411,.807,.57,.047,.232,edge=.021)
        graphic(0,x,y-.439,.802,.446,.213)

import numpy as np
from array import array
def finish(key,state,stream):
    pts,faces,colors,tex=state
    mesh=bpy.data.meshes.new(key)
    mesh.from_pydata(pts,[],faces)
    mesh.update()
    names=list(dict.fromkeys(colors))
    for name in names:mesh.materials.append(mats[name])
    mid={name:i for i,name in enumerate(names)}
    mi=np.fromiter((mid[n] for n in colors),dtype=np.int32,count=len(colors))
    mesh.polygons.foreach_set('material_index',mi)
    n=len(mesh.loops)
    vi=np.empty(n,np.int32);mesh.loops.foreach_get('vertex_index',vi)
    pos=np.empty(len(mesh.vertices)*3,np.float32);mesh.vertices.foreach_get('co',pos)
    pos=pos.reshape(-1,3)[vi]
    normal=np.empty(3*len(mesh.polygons),np.float32);mesh.polygons.foreach_get('normal',normal)
    normal=normal.reshape(-1,3)
    cnt=np.array([len(f) for f in faces])
    axis=np.repeat(abs(normal).argmax(axis=1),cnt)
    size=np.array([{'Asphalt':5.5,'Maple':1.4,'Brick':3,'Concrete':3.5,'Stucco':3,'Terrazzo':4}.get(n,2) for n in names],np.float32)
    uv=np.column_stack([np.where(axis==0,pos[:,1],pos[:,0]),np.where(axis==2,pos[:,1],pos[:,2])])/np.repeat(size[mi],cnt)[:,None]
    start=0
    for a,b in zip(tex,cnt):
        if a is not None:uv[start:start+b]=a
        start+=b
    uvs=mesh.uv_layers.new(name='Surface')
    uvs.data.foreach_set('uv',np.asarray(uv.ravel(),dtype=np.float32))
    mesh.update()
    obj=bpy.data.objects.new(key,mesh)
    sc.collection.objects.link(obj)
    mesh.calc_loop_triangles()
    loops=np.empty(len(mesh.loop_triangles)*3,np.int32)
    mesh.loop_triangles.foreach_get('loops',loops)
    loops=loops.reshape(-1,3)[:,[0,2,1]]
    poly=np.empty(len(mesh.loop_triangles),np.int32)
    mesh.loop_triangles.foreach_get('polygon_index',poly)
    triMat=mi[poly]
    # Unity uses left-handed X,Y-up,Z. Pack loop positions and UVs. Normals are
    # rebuilt at bake time on intentionally split edges and flat polygon caps.
    stream.write(struct.pack('<i',n))
    stream.write(np.column_stack([pos[:,[0,2,1]],uv]).astype('<f4').tobytes())
    for i,name in enumerate(names):
        ids=loops[triMat==i]
        stream.write(struct.pack('<i',ids.size))
        stream.write(ids.astype('<i4').tobytes())
    print(key,n,'vertices',len(loops),'triangles',flush=True)
    return dict(name=key,materials=names)
items=[]
with gzip.GzipFile(filename=str(Path(__file__).with_name('Retail.mesh.gz')),mode='wb',compresslevel=5,mtime=0) as stream:
    for key in list(parts):
        items.append(finish(key,parts.pop(key),stream))
Path(__file__).with_name('Retail.json').write_text(json.dumps(dict(items=items,colliders=boxes,lights=lamps,materials=settings),separators=(',',':')),encoding='utf-8')
def light(style,pos,power,color,aim=None,size=1):
    a=bpy.data.lights.new(style,style);a.energy=power;a.color=color
    l=bpy.data.objects.new(style,a);sc.collection.objects.link(l)
    l.location=pos
    if aim is not None:l.rotation_euler=(Vector(aim)-Vector(pos)).to_track_quat('-Z','Y').to_euler()
    if style=='AREA':a.size=size
    if style=='SUN':a.angle=.102
light('SUN',(-24,-31,47),3.7,(1,.892,.728),(0,0,0))
for row in lamps:
    p=row['pos'];x,y,z=p['x'],p['z'],p['y']
    if row['kind']==0:light('AREA',(x,y,z),1100,(1,.927,.824),(x,y,.089),5.5)
    elif row['kind']==1:light('AREA',(x,y,z),244,(1,.91,.86),(x,y,.2),2)
sc.world=bpy.data.worlds.new('New Mexico')
sc.world.use_nodes=True
bg=sc.world.node_tree.nodes.get('Background')
bg.inputs[0].default_value=(.51,.689,.937,1)
bg.inputs[1].default_value=.642
cam=bpy.data.objects.new('Preview',bpy.data.cameras.new('35mm'))
sc.collection.objects.link(cam);sc.camera=cam
sc.render.engine='CYCLES'
sc.cycles.samples=6
sc.cycles.use_denoising=True
sc.cycles.max_bounces=4
sc.render.resolution_x=1920;sc.render.resolution_y=1080;sc.render.resolution_percentage=100
sc.render.threads_mode='FIXED';sc.render.threads=6
sc.render.image_settings.file_format='PNG'
sc.view_settings.view_transform='AgX'
sc.view_settings.look='AgX - Medium High Contrast'
sc.render.image_settings.color_mode='RGB'
sc.render.image_settings.compression=8
shots=[('Approach',(15.7,-30.37,3.54),(0,-.8,3.89),28),
       ('Baseball',(8.7,10.81,1.63),(10,14.61,1.521),22),
       ('Register',(3.53,6.42,1.623),(5.5,3.69,1.59),23),
       ('Floor',(-1.252,2.214,1.914),(3.523,13.883,1.832),19),
       ('Arrival',(-24.57,-39.886,5.138),(0,0,4.496),28),
       ('Entry',(-4.52,-10.851,1.697),(0,-.312,2.856),21),
       ('Overhead',(9.332,-37.72,48.758),(0,-2.962,0),27)]
bpy.ops.wm.save_as_mainfile(filepath=str(output/'Retail.blend'),compress=True)
for name,a,b,f in shots:
    if len(sys.argv)>sys.argv.index('--')+2 and name not in sys.argv[sys.argv.index('--')+2:]:continue
    cam.location=a;cam.rotation_euler=(Vector(b)-Vector(a)).to_track_quat('-Z','Y').to_euler()
    cam.data.lens=f
    sc.render.filepath=str(output/(name+'.png'))
    bpy.ops.render.render(write_still=True)
