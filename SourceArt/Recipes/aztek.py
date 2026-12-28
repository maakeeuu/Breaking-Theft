"""Rebuild the Mesa for Blender 5.3 and the existing ABQ Unity mesh importer.
Local design frame (metres): X right, Y up, Z forward. The axle plane is Y=.355.
Run with blender --background --factory-startup --python aztek.py
"""
from pathlib import Path
from math import sin, cos, pi, sqrt, atan2, radians
from collections import defaultdict
import bpy, bmesh, json, gzip, struct, numpy as np
from mathutils import Vector as V, Euler

here=Path(__file__).resolve().parent
assets=here.parents[1]/'Albuquerque/Assets/Interface/Resources/NM'
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene
sc.unit_settings.system='METRIC'
palette={}
parts=defaultdict(lambda:[[],[],[]])
current='Body'
def group(name):
    global current
    current=name

def mat(name,hex,smooth=.35,metal=0,glow=0):
    palette[name]=dict(name=name,hex=hex.strip('#'),smooth=smooth,metal=metal,glow=glow)

def mesh(name,verts,faces,smooth=False):
    a,b,c=parts[current,name]
    j=len(a)
    a.extend((x,z,y) for x,y,z in verts)
    for f in faces:
        b.append(tuple(j+i for i in reversed(f)))
        c.append(smooth)

def box(name,centre,size,radius=0,rot=(0,0,0),segments=3):
    x,y,z=[s*.5 for s in size]
    v=[(a*x,b*y,c*z) for c in (-1,1) for b in (-1,1) for a in (-1,1)]
    f=[(0,2,3,1),(4,5,7,6),(0,1,5,4),(2,6,7,3),(0,4,6,2),(1,3,7,5)]
    if radius>0:
        bm=bmesh.new()
        t=[bm.verts.new(p) for p in v]
        for face in f:bm.faces.new([t[i] for i in face])
        bm.normal_update()
        bmesh.ops.bevel(bm,geom=list(bm.edges)+list(bm.verts),offset=min(radius,.94*min(x,y,z)),segments=segments,profile=.5,affect='EDGES')
        bm.verts.index_update()
        v=[p.co.copy() for p in bm.verts]
        f=[tuple(i.index for i in face.verts) for face in bm.faces]
        bm.free()
    r=Euler(rot).to_matrix()
    mesh(name,[r@V(p)+V(centre) for p in v],f)

def grid(name,rows,normal=None,smooth=True,closed=False):
    n=len(rows[0]);f=[]
    for j in range(len(rows)-1):
        for i in range(n if closed else n-1):
            a=j*n+i;b=j*n+(i+1)%n
            f.append((a,b,b+n,a+n))
    v=sum(rows,[])
    if normal:
        weights=[]
        for a,b,c,d in f:
            weights.append((V(v[b])-V(v[a])).cross(V(v[d])-V(v[a])).dot(V(normal)))
        if sum(weights)<0:f=[face[::-1] for face in f]
    mesh(name,v,f,smooth)

def tube(name,points,radius,n=8,closed=False):
    pts=[V(p) for p in points]; m=len(pts)
    if m<2:return
    rows=[]; u=None
    for i,p in enumerate(pts):
        d=(pts[(i+1)%m if closed else min(i+1,m-1)]-pts[i-1 if closed else max(i-1,0)]).normalized()
        if u is None or abs(d.dot(u))>.97:u=d.orthogonal()
        u=(u-d*u.dot(d)).normalized();v=d.cross(u)
        rows.append([p+radius*(u*cos(2*pi*k/n)+v*sin(2*pi*k/n)) for k in range(n)])
    grid(name,rows+([rows[0]] if closed else []),closed=True)
    if not closed:mesh(name,rows[0]+rows[-1],[tuple(reversed(range(n))),tuple(range(n,2*n))])
def rod(name,p,q,radius,n=12):tube(name,[p,q],radius,n)

def ball(name,centre,r,n=16):
    x,y,z=centre;rx,ry,rz=r;rows=[]
    for j in range(n//2+1):
        a=(j/(n//2)-.5)*(pi-.0001)
        rows.append([(x+rx*cos(a)*sin(i*2*pi/n),y+ry*sin(a),z+rz*cos(a)*cos(i*2*pi/n)) for i in range(n)])
    grid(name,rows,closed=True)

def seq(a,b,n):return [a+(b-a)*i/n for i in range(n+1)]
def interp(k,pairs):
    if k<=pairs[0][0]:return pairs[0][1]
    for (a,x),(b,y) in zip(pairs,pairs[1:]):
        if k<=b:return x+(y-x)*(k-a)/(b-a)
    return pairs[-1][1]
def chamfer(points,t=.11):
    out=[]
    for i,v in enumerate(points):
        b=V(v);a=b.lerp(V(points[i-1]),t);c=b.lerp(V(points[(i+1)%len(points)]),t)
        out.extend([a,a*.25+b*.5+c*.25,c])
    return out
def skin(name,pts,normal,rounding=.11):
    v=chamfer(pts,rounding) if rounding else [V(p) for p in pts]
    a=sum(v,V((0,0,0)))/len(v);n=len(v)
    faces=[]
    for j,b in enumerate(v):
        k=(j+1)%n
        faces.append((n,j,k) if (b-a).cross(v[k]-a).dot(V(normal))>0 else (n,k,j))
    mesh(name,v+[a],faces,True)
    return v

mat('Pearl','aab18b',.58,.13);mat('Edge','929879',.57,.14);mat('Pale','c6c8a9',.64,.18)
mat('Sill','292a2b',.36);mat('Seal','17181a',.28);mat('Gap','0f1113',.24)
mat('Trim','38393a',.49,.18);mat('Black','181b20',.71,.33)
mat('Alloy','c4c6c5',.66,.68);mat('Chrome','e4e6e5',.86,.94)
mat('Steel','434446',.48,.61);mat('WheelBlack','222325',.42,.3)
mat('Rubber','202123',.22);mat('Tread','191a1b',.26)
mat('Windshield','33454e',.70);mat('DarkGlass','11202c',.48);mat('RearGlass','151a23',.42,.09)
mat('Reflect','687888',.94,.85)
mat('Oak','49423d',.25)
mat('Beam','cedce2',.86,.42);mat('Red','a30816',.38,.05);mat('Stop','af0616',.4,.05)
mat('SignalL','e7811e',.69,.2);mat('SignalR','e7811e',.69,.2);mat('Reverse','c3c6b8',.8,.34)
mat('Plate','eab83b',.44,.05);mat('Print','782024',.41)
mat('Logo','8d2530',.78,.28);mat('GlassRib','647581',.8,.6)

def belt(z):return interp(z,[(-2.20,1.108),(-1.36,1.16),(-.32,1.126),(.94,1.092),(1.4,1.025),(1.94,.917),(2.2,.834)])
def width(z):return interp(z,[(-2.2,.806),(-2.13,.862),(-1.9,.907),(-1.52,.916),(-.4,.91),(.84,.9),(1.58,.911),(1.9,.889),(2.09,.852),(2.2,.79)])
def flank(y,z):
    return width(z)+interp(y,[(.18,-.086),(.28,-.022),(.52,.002),(.8,.011),(.90,.010),(1.035,-.003),(1.105,-.027),(1.16,-.05),(1.54,-.174),(1.63,-.223)])
def arch(z):
    d=abs(abs(z)-1.375)
    return interp(d,[(0,.777),(.15,.769),(.256,.733),(.316,.687),(.356,.618),(.387,.50),(.405,.35),(.443,.235)])
def hood(z):return interp(z,[(1.045,1.128),(1.26,1.098),(1.61,1.04),(1.89,.978),(2.13,.916),(2.24,.878)])

# Continuous pressed flanks with squared, flared arches. The door cut-out
# is real and the front left leaf carries its own seals, mirror and pillar.
group('Body')
box('Sill',(0,.301,-.035),(1.55,.208,3.98),.061)
box('Oak',(0,.411,-.455),(1.704,.032,2.944),.014)
box('Sill',(0,.561,-1.778),(1.64,.344,.716),.062)
box('Seal',(0,.60,1.505),(1.471,.566,.859),.065)
for s in (-1,1):
    for axle in (-1.375,1.375):
        zz=[axle+k*i for k in (-1,1) for i in (0,.075,.15,.207,.256,.29,.316,.338,.356,.375,.387,.397,.405,.424,.443)]
        zz=sorted(set(zz))
        rows=[]
        for z in zz:
            h=arch(z)
            rows.append([(s*(flank(h,z)+a),h+b,z) for a,b in [(-.274,-.018),(-.028,-.008),(-.006,0),(.016,.004),(.024,.012),(.021,.036),(.012,.065),(0,.109)]])
        grid('Pearl',[r[2:] for r in rows],(s,0,0))
        grid('Seal',[r[:3] for r in rows],(0,-1,0))
        grid('Gap',[[(s*.685,.225,z),(s*.685,arch(z)+.014,z)] for z in zz],(s,0,0))
    def side(y,z,off=0):return (s*(flank(y,z)+off),y,z)
    for a,b,door in [(-2.17,-1.026,False),(-1.026,-.148,False),(-.148,.926,True),(.926,2.169,False)]:
        group('Door' if door and s<0 else 'Body')
        zs=sorted(set(seq(a+.002,b-.002,18)+[z for z in zz+[-q for q in zz] if a+.002<z<b-.002]))
        rows=[]
        for z in zs:
            lo=arch(z);hi=belt(z)
            rows.append([side(y,z) for y in seq(lo,hi,13)]+[side(hi+.008,z,-.022),side(hi+.008,z,-.046)])
        grid('Pearl',rows,(s,0,0))
        if a<-.99 and b>-.16 or door:
            for z in (a+.002,b-.002):
                tube('Seal',[side(y,z,.001) for y in seq(arch(z),belt(z),12)],.0037,6)
            run=seq(max(a+.013,-.979),b-.014,16)
            grid('Edge',[[side(.52+i+.025*(.9-z),z,d) for i,d in [(-.015,.001),(-.003,.014),(.017,.015),(.023,.002)]] for z in run],(s,0,0))
            z=a+.205
            ball('Edge',side(.941,z),(.011,.045,.112))
            box('Pearl',side(.945,z,.021),(.048,.041,.156),.018)
            box('Pale',side(.958,z,.043),(.006,.009,.121),.003)
            if door:
                rod('Chrome',side(.88,z,.006),side(.88,z,.016),.016,16)
                box('Gap',side(.88,z,.018),(.004,.016,.004))
                box('Trim',(s*.851,.727,.392),(.059,.716,1.042),.028)
                box('Seal',(s*.805,.80,.33),(.085,.069,.635),.029)
                box('Steel',(s*.81,.984,.505),(.028,.031,.18),.013)
            else:box('Trim',(s*.837,.91,-.612),(.083,.403,.781),.034)
    group('Body')
    box('Sill',(s*.859,.226,.01),(.091,.077,1.839),.027)
    box('Pearl',(s*.854,.305,.38),(.071,.098,1.09),.02)
    # A and C pillars, rear side light and black window surrounds.
    def window(points,tint):
        pts=[side(y,z,.001) for z,y in points]
        v=skin(tint,pts,(s,0,0),.145)
        tube('Seal',v,.018,8,True)
    def pillar(points):skin('Pearl',[side(y,z) for z,y in points],(s,0,0),.015)
    pillar([(.898,1.096),(1.137,1.058),(.451,1.578),(.324,1.60)])
    pillar([(-.96,1.14),(-1.127,1.147),(-1.036,1.579),(-.811,1.602)])
    pillar([(-1.093,1.148),(-2.168,1.105),(-1.902,1.325),(-1.74,1.391),(-1.45,1.202)])
    pillar([(-.955,1.604),(-1.081,1.53),(-1.754,1.311),(-1.928,1.311),(-1.473,1.54)])
    pillar([(-.96,1.143),(-1.603,1.141),(-1.484,1.203),(-1.032,1.217)])
    pillar([(-1.456,1.175),(-1.81,1.132),(-1.924,1.299),(-1.745,1.37)])
    pillar([(-.81,1.525),(-1.256,1.473),(-1.762,1.30),(-1.4,1.556),(-.923,1.622)])
    window([(-1.09,1.174),(-1.494,1.188),(-1.728,1.329),(-1.068,1.533)],'RearGlass')
    window([(-.189,1.14),(-.946,1.166),(-.899,1.542),(-.243,1.566)],'DarkGlass')
    tube('Pearl',[side(1.139,-.967),side(1.453,-.951),side(1.582,-.886)],.053,10)
    tube('Black',[side(1.125,-.172),side(1.59,-.222)],.053,10)
    tube('Pearl',[side(y,z) for z,y in [(-.985,1.14),(-1.04,1.436),(-.969,1.578)]],.05,10)
    tube('Pearl',[side(y,z) for z,y in [(1.097,1.095),(.64,1.457),(.444,1.567),(.29,1.606),(-.42,1.627),(-1.075,1.594),(-1.411,1.531),(-1.886,1.322)]],.049,12)
    tube('Pearl',[side(y,z) for z,y in [(-2.151,1.126),(-1.553,1.172),(-1.002,1.171),(-.991,1.519)]],.036,10)
    group('Door' if s<0 else 'Body')
    window([(-.133,1.139),(.906,1.111),(.621,1.374),(.333,1.552),(-.189,1.565)],'Windshield')
    tube('Black',[side(1.139,-.132),side(1.565,-.181)],.019,8)
    tube('Seal',[side(1.107,.883),side(1.289,.739),side(1.53,.39),side(1.574,.29),side(1.58,-.16)],.016,8)
    skin('Seal',[side(1.109,.934),side(1.117,.661),side(1.273,.702)],(s,0,0),.08)
    rod('Black',(s*.825,1.16,.779),(s*1.019,1.19,.744),.038)
    ball('Black',(s*1.015,1.211,.722),(.141,.084,.093),24)
    ball('Reflect',(s*1.023,1.211,.673),(.115,.065,.044))
    group('Body')
    if s<0:
        rod('Seal',side(.967,-1.332),side(.967,-1.332,.012),.112,32)
        rod('Black',side(.967,-1.332,.012),side(.967,-1.332,.018),.087,32)
        box('Trim',side(.967,-1.332,.021),(.012,.025,.115),.004)

# Compound curved hood with creased outer shoulders, greenhouse and split hatch.
def cross(z,h,w,crown=.034,bow=0):
    return [(u*w,h-crown*(.32*u*u+.68*u**6),z+bow*(1-u*u)) for u in seq(-1,1,24)]
profile=[(1.038,1.128,.858,.043),(1.30,1.093,.878,.060),(1.59,1.044,.883,.072),(1.88,.979,.859,.067),(2.049,.937,.836,.068),(2.144,.896,.81,.083),(2.163,.873,.799,.087)]
grid('Pearl',[cross(z,y,w,d,.112*(z-1.038)) for z,y,w,d in profile],(0,1,0))
for s in (-1,1):
    tube('Edge',[(s*w*.758,y-.012,z+.046*(z-1.038)) for z,y,w,d in profile],.005)
    grid('Pearl',[[(s*w,y-d,z), (s*flank(belt(z),z),belt(z),z)] for z,y,w,d in profile],(s,.3,0))
    tube('Seal',[(s*w*.984,y-.91*d,z) for z,y,w,d in profile[:5]],.0042,6)
    tube('Pearl',[(s*.844,1.069,1.12),(s*.823,1.164,.984),(s*.764,1.412,.685),(s*.694,1.577,.431)],.041,12)
glass=[cross(z,y,w,.031,.072) for z,y,w in [(1.072,1.112,.829),(.924,1.246,.802),(.677,1.444,.754),(.466,1.584,.69),(.39,1.614,.661)]]
grid('Windshield',glass,(0,1,1))
for side in (0,-1):tube('Seal',[row[side] for row in glass],.023,8)
tube('Black',glass[0],.022)
tube('Seal',glass[-1],.018)
for x in (-.415,.321):
    rod('Seal',(x-.187,1.127,1.134),(x+.188,1.161,1.098),.009)
    rod('Black',(x-.293,1.169,1.09),(x+.304,1.175,1.091),.012)
roof=[(.47,1.613,.697),(.34,1.651,.707),(.112,1.681,.697),(-.32,1.693,.704),(-.916,1.677,.705),(-1.156,1.646,.71),(-1.34,1.602,.731)]
grid('Pearl',[cross(z,y,w,.055) for z,y,w in roof],(0,1,0))
grid('Trim',[cross(z,y-.038,w,.058) for z,y,w in roof],(0,-1,0))
for s in (-1,1):
    for a in range(2):
        rail=[(s*(.576+.025*a),y+.001+.029*a,z) for z,y,w in roof[1:-1]]
        tube('Trim' if a==0 else 'Black',rail,.021 if a==0 else .015,10)
    for z,y,w in roof[1:-1:2]:box('Black',(s*.59,y+.008,z),(.071,.061,.118),.019)
    grid('Pearl',[[(s*w,y-.055,z), (s*flank(y-.069,z),y-.07,z)] for z,y,w in roof],(s,1,0))
# Top hatch glass slopes down into a full width blade spoiler.
group('Liftglass')
grid('RearGlass',[cross(-1.321,1.602,.695,.058),cross(-1.58,1.525,.735,.056),cross(-1.88,1.407,.783,.047),cross(-2.056,1.344,.785,.04)],(0,1,-1))
for z,y,w,d in [(-1.321,1.602,.695,.058),(-2.056,1.344,.785,.04)]:
    tube('Seal',cross(z,y,w,d),.019,8)
for s in (-1,1):
    group('Liftglass')
    tube('Pearl',[(s*.701,1.563,-1.288),(s*.746,1.486,-1.576),(s*.794,1.363,-1.904),(s*.781,1.325,-2.085)],.035,10)
    tube('Seal',[(s*.66,1.54,-1.321),(s*.697,1.454,-1.576),(s*.754,1.355,-1.904),(s*.756,1.306,-2.06)],.019,8)
    tube('Seal',[(s*.654,1.311,-2.09),(s*.66,1.186,-2.132),(s*.648,1.007,-2.192)],.021,8)
    box('Black',(s*.448,1.57,-1.351),(.108,.038,.12),.012,(-.23,0,0))
    rod('Black',(s*.396,1.577,-1.32),(s*.495,1.577,-1.32),.026,10)
    group('Body')
    grid('Pearl',[[(s*.852,1.132,-1.735),(s*.816,1.347,-1.842)],[(s*.824,1.12,-2.178),(s*.766,1.31,-2.094)]],(s,0,0))
group('Liftglass')
box('Pearl',(0,1.33,-2.065),(1.593,.051,.172),.02,(.104,0,0))
box('Stop',(0,1.315,-2.154),(.534,.019,.014),.006)
grid('RearGlass',[cross(-2.084,1.313,.654,.008,-.029),cross(-2.132,1.189,.678,.004,-.034),cross(-2.19,1.003,.665,.006,-.03)],(0,0,-1))
box('Seal',(0,1.009,-2.219),(1.385,.033,.031),.012)
rod('Black',(-.243,1.055,-2.221),(.275,1.055,-2.221),.013)
box('Black',(0,1.039,-2.231),(.165,.033,.021),.009)
group('Tailgate')
box('Pearl',(0,.762,-2.11),(1.321,.482,.181),.033)
box('Seal',(0,.797,-2.017),(1.268,.372,.03),.014)
for i in range(-9,10):
    box('Black',(i*.061,.807,-1.999),(.026,.27,.012),.005,segments=1)
for s in (-1,1):
    box('Steel',(s*.517,.654,-2.012),(.087,.095,.03),.014,segments=1)
    rod('Steel',(s*.472,.647,-2.00),(s*.561,.647,-2.00),.019,12)
    box('Black',(s*.648,.91,-2.10),(.036,.054,.072),.01,segments=1)
box('Edge',(0,.703,-2.206),(.541,.201,.029),.014)
box('Seal',(0,.799,-2.216),(.353,.028,.019),.008)
rod('Black',(0,.908,-2.193),(0,.908,-2.21),.014)
group('Body')
box('Sill',(0,.363,-2.139),(1.782,.295,.347),.074)
box('Gap',(0,.506,-2.214),(1.303,.086,.084),.024)
box('Trim',(0,.561,-2.203),(1.489,.117,.086),.023)
for k in range(-19,20):
    box('Trim',(k*.033,.514,-2.274),(.021,.015,.066),.003)
for s in (-1,1):
    box('Pearl',(s*.774,.821,-2.092),(.227,.371,.21),.042)
    tube('Seal',[(s*.671,y,-2.204) for y in (.525,.99)],.003)
    box('Sill',(s*.795,.432,-2.079),(.208,.365,.391),.075)
    # Triangular tail clusters, fluted reflectors and circular reversing lenses.
    tri=[(.622,.996,-2.223),(.897,.999,-2.209),(.837,1.221,-2.173),(.765,1.321,-2.113),(.628,1.322,-2.136)]
    outline=skin('Stop',[(s*x,y,z) for x,y,z in tri],(0,0,-1),.124)
    tube('Seal',outline,.014,8,True)
    skin('Red',[(s*.895,1.003,-2.204),(s*.924,1.067,-1.884),(s*.83,1.289,-1.958),(s*.76,1.318,-2.12)],(s,0,0),.15)
    for y in seq(1.103,1.25,8):
        rod('Red',(s*.645,y,-2.215+(y-1)*.306),(s*(.887-.33*(y-1)),y,-2.165+(y-1)*.193),.005,6)
    ball('SignalL' if s<0 else 'SignalR',(s*.736,1.216,-2.178),(.071,.028,.018))
    ball('Reverse',(s*.693,1.067,-2.219),(.052,.031,.016))
    rod('Steel',(s*.59,.214,-2.073),(s*.59,.187,-2.215),.041,16)
    rod('Gap',(s*.59,.187,-2.216),(s*.59,.186,-2.219),.036,16)

# Distinctive two-level nose. The grille has actual slats, scalloped outer corners
# and individual reflector bowls beneath the smoked eyebrow lenses.
def nose(x,y,d=0):return (x,y,2.273-.196*(x/.9)**2+.105*(.72-y)+d)
def front_panel(m,pts,d,t=.11):
    return skin(m,[nose(x,y,d) for x,y in pts],(0,0,1),t)
grid('Pearl',[[nose(x,y,-.008) for x in seq(-w,w,38)] for y,w in [(.326,.834),(.426,.899),(.56,.898),(.704,.873),(.788,.824),(.826,.794),(.873,.76)]],(0,0,1))
grid('Sill',[[nose(x,y,d) for x in seq(-w,w,40)] for y,w,d in [(.168,.61,-.097),(.19,.727,-.06),(.212,.812,-.035),(.269,.884,-.021),(.342,.895,.001),(.424,.886,.003)]],(0,0,1))
tube('Seal',[nose(x,.834-.026*(x/.79)**2,.007) for x in seq(-.791,.791,30)],.008)
for s in (-1,1):
    grid('Pearl',[[nose(s*w,y,-.005), (s*flank(y,z),y,z),(s*flank(y,z-.15),y,z-.15)] for w,y,z in [(.895,.34,2.00),(.895,.426,2.04),(.897,.55,2.041),(.89,.66,2.044),(.838,.79,2.072),(.79,.871,2.091)]],(s,0,1))
    box('Sill',(s*.778,.28,1.978),(.234,.185,.387),.071)
    def fp(m,pts,d,t=.11):return front_panel(m,[(s*x,y) for x,y in pts],d,t)
    g=fp('Gap',[(.054,.482),(.319,.495),(.479,.70),(.042,.70)],.013,.115)
    tube('Pale',g,.015,8,True)
    for y in seq(.512,.68,11):
        tube('Trim',[nose(s*x,y,.019) for x in seq(.066,.295+.718*(y-.494),8)],.0048,6)
    for x in seq(.084,.425,17):
        rod('Black',nose(s*x,.512+max(0,(x-.311)*1.32),.019),nose(s*x,.682,.019),.003,5)
    pts=[(.404,.526),(.8,.546),(.861,.743),(.519,.721)]
    g=fp('Black',pts,.017,.19)
    tube('Steel',g,.012,8,True)
    fp('GlassRib',[(.441,.554),(.783,.563),(.834,.721),(.523,.709)],.032,.19)
    for x,r in [(.567,.055),(.715,.074)]:
        cx,cy,cz=nose(s*x,.633,.041)
        ball('Chrome',(cx,cy,cz),(r,.065,.028))
        ball('Beam',(cx,cy,cz+.019),(r*.724,.048,.022))
        tube('Alloy',[(cx+r*cos(t),cy+.064*sin(t),cz+.024) for t in seq(0,2*pi,24)[:-1]],.005,6,True)
    for x in seq(.525,.804,13):rod('GlassRib',nose(s*x,.58,.055),nose(s*x,.694,.055),.0019,5)
    skin('Pearl',[nose(s*.805,.51,.025),nose(s*.897,.385,.012),nose(s*.893,.653,.03),nose(s*.819,.78,.02)],(s,0,1),.015)
    # Turn signal at the top corner, wrapping up the side of the hood.
    ind='SignalL' if s<0 else 'SignalR'
    v=skin('Steel',[(s*x,y,z) for x,y,z in [(.596,.771,2.219),(.83,.768,2.153),(.88,.923,1.977),(.744,.921,1.999)]],(0,1,1),.09)
    tube('Edge',v,.014,8,True)
    skin(ind,[(s*x,y,z) for x,y,z in [(.645,.792,2.227),(.826,.782,2.165),(.874,.914,1.992),(.784,.916,2.017)]],(0,1,1),.12)
    rod('Seal',nose(s*.649,.309,-.026),nose(s*.649,.309,.021),.099,24)
    ball('GlassRib',nose(s*.649,.309,.026),(.067,.064,.021))
    for x in (.094,.239,.39,.501):
        box('Trim',nose(s*x,.286,.012),(.021,.145,.02),.006,(-.196,0,0))
    box('Seal',nose(s*.269,.347,.005),(.26,.021,.023),.008)
# Fictional marque and New Mexico style registration.
badge=front_panel('Logo',[(-.045,.817),(.045,.817),(0,.726)],.036,.05)
tube('Chrome',badge,.006,8,True)
tube('Alloy',[nose(-.018,.794,.044),nose(0,.771,.044),nose(.018,.794,.044)],.004)
group('Tailgate')
box('Black',(0,.687,-2.235),(.329,.18,.028),.009)
box('Plate',(0,.687,-2.252),(.305,.152,.009),.004)
font={'7':['111','001','001','010','010'],'3':['111','001','111','001','111'],'N':['101','111','111','111','101'],'K':['101','110','100','110','101'],'9':['111','101','111','001','111'],'6':['111','100','111','101','111'],'-':['000','000','111','000','000']}
for j,ch in enumerate('73N-K96'):
    for i,line in enumerate(font[ch]):
        for k,b in enumerate(line):
            if b=='1':box('Print',((j-3)*.038+(k-1)*.009,.688+(.014*(2-i)),-2.258),(.0095,.014,.003))
for x in (-.105,.105):rod('Steel',(x,.745,-2.257),(x,.745,-2.261),.006,8)
box('Print',(0,.631,-2.258),(.153,.004,.002))
box('Plate',(-.563,.841,-2.211),(.11,.048,.009),.004)
box('Print',(-.563,.84,-2.217),(.074,.006,.003))

# Left-handed local wheel, copied to right-hand side by a half turn in the game.
def wheel(spare):
    group('Spare' if spare else 'Wheel')
    def spin(name,profile,n=56):
        grid(name,[[(x,r*cos(a),r*sin(a)) for a in seq(0,2*pi,n)[:-1]] for x,r in profile],closed=True)
    spin('Rubber',[(.095,.197),(.114,.23),(.123,.27),(.123,.313),(.110,.341),(.085,.352),(-.082,.352),(-.105,.341),(-.116,.321),(-.123,.279),(-.11,.231),(-.096,.197),(.095,.197)])
    for radius in (.244,.249,.306,.313):
        spin('Tread',[(-.121,radius-.003),(-.124,radius),(-.121,radius+.003)])
    for i in range(52):
        a=i*2*pi/52
        for sign in (-1,1):
            box('Tread',(sign*.046,.351*cos(a),.351*sin(a)),(.083,.007,.029),0,(a,.15*sign,0))
    rod('WheelBlack',(-.069,0,0),(.079,0,0),.207,48)
    metal='WheelBlack' if spare else 'Alloy'
    spin(metal,[(-.082,.207),(-.109,.222),(-.121,.219),(-.12,.204),(-.103,.187),(-.083,.177),(-.072,.162)])
    rod('Steel',(-.073,0,0),(-.071,0,0),.155,32)
    if spare:
        spin('WheelBlack',[(-.085,.18),(-.094,.147),(-.111,.108),(-.103,.064)])
        for a in seq(0,2*pi,14)[:-1]:
            rod('Gap',(-.105,.145*cos(a),.145*sin(a)),(-.094,.145*cos(a),.145*sin(a)),.021,12)
    else:
        for i in range(5):
            a=i*2*pi/5
            for b in (-1,1):
                c=a+b*.084
                box(metal,(-.098,.131*cos(c),.131*sin(c)),(.038,.148,.043),.011,(c,0,-.045))
    rod(metal,(-.114,0,0),(-.066,0,0),.089,28)
    rod('WheelBlack' if spare else 'Logo',(-.119,0,0),(-.112,0,0),.033,16)
    for a in seq(0,2*pi,5)[:-1]:
        rod('Steel',(-.123,.061*cos(a),.061*sin(a)),(-.11,.061*cos(a),.061*sin(a)),.013,6)
wheel(False)
wheel(True)
exec(compile((here/'aztek_cabin.py').read_text(encoding='utf-8-sig'),'aztek_cabin.py','exec'))

# Moulded cargo tray, scuff strips, tie-down loops and the rear jambs.
group('Cabin')
box('CabBolster',(0,.732,-1.578),(1.284,.049,.854),.021)
box('CabBlack',(0,.759,-1.58),(1.221,.009,.796),.004)
for i in range(-13,14):
    box('CabVinyl',(i*.044,.765,-1.59),(.025,.008,.712))
box('CabGraphite',(0,.744,-1.984),(1.233,.057,.063),.013)
for i in range(-17,18):
    box('CabBlack',(i*.034,.773,-1.984),(.021,.004,.046))
for s in (-1,1):
    x=s*.581
    for z in (-1.285,-1.914):
        rod('CabGraphite',(x,.762,z),(x,.774,z),.027,12)
        tube('CabSteel',[(x-.016,.775,z),(x-.016,.79,z),(x+.016,.79,z),(x+.016,.775,z)],.0035,6)
    box('CabVinyl',(s*.709,.967,-1.652),(.116,.378,.829),.052)
    for j in range(6):
        box('CabBlack',(s*.646,.886+.029*j,-1.611),(.012,.011,.198))
    tube('CabBlack',[(s*.632,.731,-2.009),(s*.643,.824,-2.02),(s*.643,1.02,-2.042),
        (s*.654,1.231,-2.012),(s*.674,1.296,-1.913),(s*.691,1.419,-1.60),(s*.655,1.52,-1.327)],.032,8)
    box('CabGraphite',(s*.689,1.185,-1.876),(.089,.188,.31),.028,(.22,0,0))
    box('CabSteel',(s*.649,1.177,-1.83),(.012,.049,.107),.005,segments=1)
    box('CabIvory',(s*.641,1.177,-1.83),(.008,.037,.087),.003,segments=1)
group('LiftSupport')
rod('Black',(0,0,0),(0,0,.255),.013,10)
rod('Steel',(0,0,.24),(0,0,.264),.016,10)
group('LiftRod')
rod('Alloy',(0,0,0),(0,0,.27),.007,8)

# Permanent road markings, poles and wires remain separate from the moving car.
group('Course')
mat('Post','674835',.16)
mat('Wire','292627',.24)
mat('RoadPaint','bda872',.18)
for i in range(-7,9):
    box('RoadPaint',(i*6+1.35,-.091,-22.7),(2.7,.002,.083))
for x in range(-60,67,21):
    z=-30.83
    rod('Post',(x,-.07,z),(x,7.36,z),.126,10)
    box('Post',(x,6.83,z),(.122,.153,2.46))
    rod('Wire',(x,6.07,z),(x,6.82,z+.93),.017,5)
    rod('Wire',(x,6.07,z),(x,6.82,z-.93),.017,5)
    for off,y in [(-1.06,7.04),(-.39,7.04),(.43,7.04),(1.06,7.04),(0,5.51)]:
        rod('Wire',(x,y-.19,z+off),(x,y,z+off),.048,8)
        if x<65:tube('Wire',[(x+21*t,y-1.6*t*(1-t),z+off) for t in seq(0,1,13)],.013,5)
# Create real, editable Blender meshes grouped by moving subassembly. Unity
# consumes the exact triangle corners, with split normals preserved at creases.
materials={}
for tag,m in palette.items():
    material=bpy.data.materials.new(tag)
    rgb=tuple((u/255)**2.2 for u in bytes.fromhex(m['hex']))
    material.diffuse_color=rgb+(1,)
    material.roughness=1-m['smooth']
    material.metallic=m['metal']
    material.use_nodes=True
    shader=material.node_tree.nodes.get('Principled BSDF')
    shader.inputs['Base Color'].default_value=rgb+(1,)
    shader.inputs['Roughness'].default_value=material.roughness
    shader.inputs['Metallic'].default_value=material.metallic
    if tag in ('Windshield','DarkGlass'):
        shader.inputs['Alpha'].default_value=.32 if tag=='Windshield' else .67
        material.diffuse_color=rgb+(.36,)
    materials[tag]=material

pivots={'Door':(-.865,0,.926),'Steering':(-.39,1.043,.61),'TachNeedle':(-.505,1.089,.78),'SpeedNeedle':(-.39,1.089,.78),
        'Liftglass':(0,1.583,-1.32),'Tailgate':(0,.638,-2.148)}
empties={}
def pivot(tag,pos):
    ob=bpy.data.objects.new(tag,None)
    sc.collection.objects.link(ob)
    ob.location=(pos[0],pos[2],pos[1])
    ob.empty_display_size=.14
    empties[tag]=ob
    return ob

chunks=[]; tris=0
for (tag,surface),(vs,fs,smooth) in sorted(parts.items()):
    key=tag+'__'+surface
    p=pivots.get(tag,(0,0,0)); offset=V((p[0],p[2],p[1]))
    me=bpy.data.meshes.new(key);me.from_pydata([V(v)-offset for v in vs],[],fs)
    for f,flag in zip(me.polygons,smooth):f.use_smooth=flag
    me.validate();me.update()
    me.materials.append(materials[surface])
    ob=bpy.data.objects.new(key,me)
    sc.collection.objects.link(ob)
    ob.parent=empties.get(tag) or pivot(tag,p)
    me.calc_loop_triangles()
    data=[]
    for tri in me.loop_triangles:
        # Y/Z exchange is a reflection: reverse winding to match exported corner normals.
        for i in reversed(tri.loops):
            x,z,y=me.vertices[me.loops[i].vertex_index].co
            nx,nz,ny=me.corner_normals[i].vector
            data.append((x,y,z,nx,ny,nz,x+z,y))
    verts,ind=np.unique(np.asarray(data,dtype='<f4').round(6),axis=0,return_inverse=True)
    chunks.append((key.encode(),verts,ind.astype('<i4')))
    tris+=ind.size//3
for tag in ('LiftSupport','LiftRod'):
    for s in (-1,1):
        joint=empties[tag]
        if s>0:
            joint=pivot('Right '+tag,(0,0,0))
            for ob in empties[tag].children:
                dup=ob.copy();sc.collection.objects.link(dup);dup.parent=joint
        a=V((s*.649,-1.908,1.15))
        b=V((s*.684,-1.76,1.416))
        if tag=='LiftRod':a,b=b,a
        joint.location=a
        joint.rotation_euler=(b-a).to_track_quat('Y','Z').to_euler()
        if tag=='LiftRod':joint.scale.y=((b-a).length-.24)/.27
for tag,z in [('Wheel',1.375),('Spare',-1.375)]:
    empties[tag].location=(-.794,z,.355)
    parent=pivot('Right '+tag,(.794,.355,z))
    parent.rotation_euler.z=pi
    for ob in empties['Wheel'].children:
        dup=ob.copy();sc.collection.objects.link(dup);dup.parent=parent
empties['Course'].hide_set(True)
for ob in empties['Course'].children:ob.hide_set(True)
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(here.parent/'Mesa.blend'),compress=True)
with gzip.GzipFile(str(assets/'Mesa.abq'),'wb',compresslevel=8,mtime=0) as f:
    f.write(struct.pack('<i',len(chunks)))
    for key,v,i in chunks:
        f.write(struct.pack('<i',len(key))+key+struct.pack('<ii',len(v),i.size))
        f.write(v.tobytes());f.write(i.tobytes())
(assets/'MesaFinish.json').write_text(json.dumps({'finishes':list(palette.values())},indent=2)+'\n',encoding='utf8')
print('MESA',len(chunks),'batches',tris,'source triangles')
