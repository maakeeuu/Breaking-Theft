"""Blender 5.3 -b --factory-startup --python-exit-code 1 --python Tools/rv_fixtures.py
Rebuild the Rev2 furniture and the travelling case. The metre-scale scene uses
Blender Z up, +Y toward the cab. Dimensions of machined parts below are mm.
Pass -- --source to keep the editable Blender collection outside Unity.
"""
import bpy
import sys
import gzip
import struct
import uuid
from math import sin, cos, pi, radians
from pathlib import Path
from mathutils import Vector
from collections import defaultdict
import numpy as np

sys.dont_write_bytecode = True
tools = Path(__file__).resolve().parent
sys.path.insert(0, str(tools))
import rv_case
from rv_export import png
from rv_case import TOP, RIGHT, LEFT, BACK, FRONT, pad, spindle, emit, frame, pin, mould, tag
assets = tools.parent / 'Albuquerque/Assets/Game/Resources/Rv'
palette = 'Steel Dark Wood Enamel Alloy Rubber Ivory Orange Glass Amber Cyan Glow Print Shell Brass Paper Ink Red'.split()


def pipe(mat, radius, points, sides=8, closed=False):
    """Sweep a circular section along a centreline. Retain the previous radial axis at bends."""
    path = list(map(Vector, points))
    vertices, faces = [], []
    axis = None
    for i, p in enumerate(path):
        a = path[i-1] if i or closed else p
        b = path[(i+1) % len(path)] if closed or i+1 < len(path) else p
        normal = (b-a).normalized()
        axis = normal.orthogonal().normalized() if axis is None else (axis-normal*axis.dot(normal)).normalized()
        other = normal.cross(axis)
        for j in range(sides):
            ang = 2*pi*j/sides
            vertices.append(p + radius*(cos(ang)*axis+sin(ang)*other))
            if i or closed:
                k, l = i*sides+j, i*sides+(j+1)%sides
                faces.append(((k-sides)% (len(path)*sides),(l-sides)% (len(path)*sides),l,k))
    if not closed:
        faces.extend([tuple(reversed(range(sides))), tuple(range(len(vertices)-sides, len(vertices)))])
    emit("Bent tube", mat, vertices, faces)


def ring(mat, side, at, radius, wire, n=32):
    pts = [frame(side, at[0]+radius*cos(i*2*pi/n),at[1]+radius*sin(i*2*pi/n),at[2]) for i in range(n)]
    pipe(mat, wire, pts, 6, True)


def disc(mat, side, at, r, h, n=24):
    spindle("Turned collar", mat, side, at, [(0,r),(.8*h,r),(h,.94*r)],n)


def lettering(side, at, body, size, mat='Ink'):
    data=bpy.data.curves.new(body,'FONT')
    data.body=body
    data.size=size*.001
    data.align_x='CENTER'
    data.align_y='CENTER'
    data.resolution_u=2
    data.materials.append(bpy.data.materials.get(mat) or bpy.data.materials.new(mat))
    ob=bpy.data.objects.new(body,data)
    bpy.context.collection.objects.link(ob)
    from mathutils import Matrix
    basis=Matrix([frame(side,1,0,0),frame(side,0,1,0),frame(side,0,0,1)]).transposed()
    ob.matrix_world=basis.to_4x4()
    ob.location=Vector(frame(side,*at))*.001
    return ob


def tool_chest():
    x,y,z=-822,516,1918
    for s in (-1,1):
        for t in (-1,1):
            pad('Foot','Rubber',TOP,(x+138*s,y+t*237,z+5),(49,60,10),10,3)
    # Folded sheet-metal tray, rolled bead, shoulder and pitched roof.
    at=(x,y,z)
    mould('Lower tray','Enamel',[(10,323,553,22),(15,342,570,21),(26,349,576,16),
          (141,357,584,19),(150,362,588,21)],5,TOP,at)
    for h,w,d in [(18,351,579),(143,364,591),(161,370,596)]:
        pad('Rolled rim','Steel',TOP,(x,y,z+h),(w,d,8),22,3,4)
    pad('Seal','Rubber',TOP,(x,y,z+152),(362,589,11),19,3)
    mould('Pressed roof','Enamel',[(163,368,594,23),(179,367,593,24),(193,359,589,26),
          (204,346,586,28),(249,221,566,33),(255,202,562,30),(257,180,554,26)],6,TOP,at)
    for t in (-1,1):
        for u in (-58,58):
            pad('Roof pressing','Enamel',TOP,(x+u,y+t*188,z+257),(22,137,6),10,2,4)
        # Riveted over-centre toggle fastener with two wire bails.
        q=y+t*182
        pad('Toggle bed','Rubber',RIGHT,(q,z+138,x+182),(69,97,8),10,3)
        pad('Toggle mount','Steel',RIGHT,(q,z+123,x+187),(58,67,6),6,2)
        pad('Keeper','Alloy',RIGHT,(q,z+178,x+190),(61,20,13),5,2)
        for u in (-20,20):
            pin(RIGHT,(q+u,z+100,x+190))
            pipe('Alloy',3,[(x+206,q+u,z+130),(x+206,q+u,z+170),(x+196,q+u,z+185)])
        disc('Steel',FRONT,(x+200,z+140,-q-27),6,54,12)
        pad('Toggle lever','Brass',RIGHT,(q,z+119,x+205),(34,58,8),6,3)
        pad('Lever tab','Alloy',RIGHT,(q,z+92,x+211),(43,12,10),4,2)
        for h in (47,73):
            pad('Stamped rib','Enamel',RIGHT,(q,z+h,x+177),(149,11,7),5,2)
        # Fixed strap ends, pivot shafts and folding bow.
        pad('Handle shoe','Steel',TOP,(x,y+t*110,z+259),(88,44,7),10,2)
        for u in (-31,31):
            pin(TOP,(x+u,y+t*110,z+263))
        disc('Dark',RIGHT,(y+t*110,z+270,x-26),11,52,16)
    pipe('Alloy',7,[(x,y+v,z+h) for v,h in [(-110,270),(-109,310),(-105,321),(-95,328),(-84,330),
         (84,330),(95,328),(105,321),(109,310),(110,270)]],12)
    spindle('Grip','Rubber',FRONT,(x,z+330,-y),[(-83,12),(-79,15),(-69,15),(-64,13),(64,13),(69,15),(79,15),(83,12)],20)
    for i in range(-5,6):
        ring('Dark',FRONT,(x,z+330,i*11-y),13,1.3,16)
    # End panel faces the door. Raised pressing, folded grip and brass badge.
    for t in (-1,1):
        face=BACK if t>0 else FRONT
        a,b=-x*t,(y*t+290)
        pad('End pressing','Dark',face,(a,z+86,b),(236,91,5),23,2,5)
        pad('End inset','Enamel',face,(a,z+86,b+3),(223,80,5),19,2,5)
        for u in (-77,77):
            pad('Folded tab','Steel',face,(a+u,z+93,b+11),(34,49,12),5,2)
            pin(face,(a+u,z+107,b+17))
        pipe('Alloy',6,[frame(face,a+v,z+h,b+d) for v,h,d in
                 [(-77,89,16),(-77,65,21),(-68,54,24),(68,54,24),(77,65,21),(77,89,16)]])
        pad('Grip','Rubber',face,(a,z+54,b+24),(111,19,17),8,4)
    pad('Brass plate','Brass',RIGHT,(y,z+88,x+179),(189,57,6),7,2)
    pad('Nameplate','Dark',RIGHT,(y,z+88,x+183),(173,45,3),4,1)
    lettering(RIGHT,(y,z+91,x+185),'MESA   TOOLS',22,'Ivory')
    for s in (-1,1):
        pin(RIGHT,(y+s*77,z+88,x+185))


def scale():
    # Mechanical bench scale with a flared base, arched enamel dial and dished pan.
    x,y,z=-824,-69,1918
    for t in (-1,1):
        for s in (-1,1):
            disc('Rubber',TOP,(x+97*s,y+98*t,z),18,13,12)
    mould('Scale base','Ivory',[(12,240,244,56),(14,263,266,52),(24,269,270,53),
          (37,266,262,54),(53,239,235,61),(59,209,211,65)],5,TOP,(x,y,z))
    pad('Base trim','Steel',TOP,(x,y,z+23),(272,273,6),54,2,5)
    mould('Scale pedestal','Enamel',[(55,167,174,48),(70,153,161,42),
          (142,111,125,34),(203,102,113,36),(222,89,95,34)],6,TOP,(x-26,y,z))
    dial=(y,z+155,x+41)
    spindle('Enamel dial housing','Enamel',RIGHT,dial,[(0,79),(4,95),(20,105),(46,111),(74,111),(84,106)],48)
    disc('Rubber',RIGHT,(y,z+155,x+121),105,6,48)
    disc('Paper',RIGHT,(y,z+155,x+127),98,3,56)
    ring('Alloy',RIGHT,(y,z+155,x+129),103,6,56)
    ring('Ink',RIGHT,(y,z+155,x+130.6),69,1,48)
    for i in range(-30,31):
        a=radians(i*4.5)
        def tick(r,d):
            return (x+d,y+r*sin(a),z+155+r*cos(a))
        pipe('Ink',1.45 if i%5==0 else .7,[tick(72 if i%5==0 else 81,131),tick(91,131)],5)
        if i%5==0:
            lettering(RIGHT,(y+59*sin(a),z+155+59*cos(a),x+131),str((i+30)//5),16)
    lettering(RIGHT,(y,z+125,x+131),'BALANCE',13)
    pipe('Red',2.2,[(x+134,y+16,z+171),(x+134,y-57,z+98)],8)
    disc('Brass',RIGHT,(y,z+155,x+133),10,6)
    disc('Dark',RIGHT,(y,z+155,x+139),5,2)
    disc('Steel',TOP,(x-29,y,z+218),31,56)
    spindle('Pan','Steel',TOP,(x-29,y,z+270),[(0,38),(11,71),(15,109),(20,134),(46,156),
             (50,157),(53,154),(51,151),(25,132),(20,107),(16,63)],48)
    ring('Alloy',TOP,(x-29,y,z+319),155,3,48)


def instrument():
    x,y,z=-838,-1800,1941
    for t in (-1,1):
        for s in (-1,1):
            disc('Rubber',TOP,(x+s*118,y+t*129,z),17,14,12)
    mould('Cradle','Enamel',[(12,298,315,51),(18,325,342,48),(26,335,352,56),
          (69,323,344,52),(84,309,328,47),(97,270,296,52)],6,TOP,(x,y,z))
    pad('Surround','Steel',TOP,(x,y,z+27),(337,354,7),57,3,6)
    pad('Fascia','Dark',RIGHT,(y,z+56,x+162),(249,53,8),13,3,4)
    for v in (-88,88):
        disc('Alloy',RIGHT,(y+v,z+56,x+166),21,5)
        disc('Rubber',RIGHT,(y+v,z+56,x+171),17,19)
        disc('Enamel',RIGHT,(y+v,z+56,x+190),14,3)
        pad('Index','Ivory',RIGHT,(y+v,z+64,x+194),(2,10,1),.7,.3)
    for u in (-42,-25):
        disc('Steel',RIGHT,(y+u,z+56,x+165),6,5,12)
        disc('Orange' if u==-25 else 'Cyan',RIGHT,(y+u,z+56,x+170),4,2,12)
    for i in range(7):
        pad('Vent','Rubber',RIGHT,(y+4+i*8,z+56,x+167),(4,28,3),1.9,1)
    for i in range(11):
        pad('Vent','Dark',BACK,(-x-81+i*16,z+53,y+173),(8,31,5),3,1)
    disc('Dark',TOP,(x,y,z+94),134,22,44)
    disc('Steel',TOP,(x,y,z+115),122,10,44)
    for r in (113,121):
        ring('Alloy',TOP,(x,y,z+124),r,1.7,40)
    # Hollow glass, a rolled lip, printed graduations and rounded meniscus.
    f=z+125
    spindle('Conical glass','Glass',TOP,(x,y,f),[(0,83),(2,100),(9,109),(22,113),(38,111),
          (213,47),(240,35),(306,35),(309,41),(317,41),(320,37),(318,31),
          (240,31),(210,43),(35,107),(21,108),(12,102),(7,85)],40)
    spindle('Tint','Cyan',TOP,(x,y,f),[(8,82),(13,100),(22,106),(35,105),(90,85),(89,73)],36)
    ring('Glass',TOP,(x,y,f+315),37,5,36)
    for i in range(8):
        h=47+i*16
        r=111-(h-38)*64/175
        pipe('Paper',1.25,[(x+r*cos(a*.07),y+r*sin(a*.07),f+h) for a in range(-3,4 if i%2==0 else 1)],5)
    for q,r,h in [(-1430,65,182),(-1203,53,143)]:
        xx=x+81
        spindle('Measure','Glass',TOP,(xx,q,z),[(0,r-7),(3,r),(h-7,r),(h,r+5),
            (h+3,r+2),(h-3,r-3),(8,r-3),(5,r-8)],30)
        ring('Glass',TOP,(xx,q,z+h),r+1,3)
        for i in range(6):
            pipe('Paper',1,[(xx+(r+1)*cos(a*.1),q+(r+1)*sin(a*.1),z+33+i*16)
                    for a in range(-3,4 if i%2==0 else 1)],5)
    # Retaining stand and a slack power lead.
    disc('Dark',TOP,(-1022,-1566,z),41,14)
    disc('Alloy',TOP,(-1022,-1566,z+13),9,525,14)
    disc('Dark',TOP,(-1022,-1566,f+275),22,45,18)
    disc('Brass',RIGHT,(-1566,f+297,-1011),13,30,12)
    pipe('Steel',7,[(-1022,-1566,f+295),(-886,-1736,f+295),(-859,-1770,f+295)])
    ring('Dark',TOP,(x,y,f+295),40,6)
    pipe('Rubber',5,[(-978,y,z+46),(-1034,-1825,z+40),(-1058,-1920,z+24),
        (-1064,-2100,1952),(-1063,-2210,1983),(-1083,-2260,2037)])


def furniture():
    # Keep the original cabinet footprints. Leave an opening for the recessed sink.
    pad('Toe kick','Rubber',TOP,(-868,-1210,1081),(490,4234,136),21,5)
    pad('Carcass','Wood',TOP,(-888,-1210,1441),(494,4264,659),11,3)
    pad('Edge band','Wood',RIGHT,(-1210,1802,-662),(4267,111,34),7,3)
    pad('Shadow gap','Rubber',RIGHT,(-1210,1490,-643),(4260,733,9),9,2)
    for i in range(8):
        y=-3079+534*i
        count=4 if i in (1,5) else 1
        for j in range(count):
            h=720/count
            m='Wood' if i in (0,3,7) else 'Enamel'
            v=1130+(j+.5)*h
            pad('Front','Dark',RIGHT,(y,v,-628),(526,h-6,29),11,3)
            pad('Moulding',m,RIGHT,(y,v,-612),(518,h-12,16),9,3)
            pad('Inset',m,RIGHT,(y,v,-603),(469,h-52,6),12,2)
            v+=h*.255 if count==1 else 12
            for t in (-1,1):
                disc('Dark',RIGHT,(y+t*80,v,-602),14,6,12)
                disc('Brass',RIGHT,(y+t*80,v,-598),10,10,12)
            pipe('Alloy',7,[(-594,y-80,v),(-571,y-80,v),(-564,y-76,v),(-561,y-69,v),
                            (-561,y+69,v),(-564,y+76,v),(-571,y+80,v),(-594,y+80,v)])
    for a,b in [(-3370,-3102),(-2588,950)]:
        pad('Counter','Steel',TOP,(-847,(a+b)/2,1889),(598,b-a,58),9,4)
    for x,w in [(-1083,126),(-595,94)]:
        pad('Sink surround','Steel',TOP,(x,-2845,1889),(w,516,58),5,2)
    pad('Edge','Alloy',RIGHT,(-1210,1896,-548),(4320,37,8),8,3)
    pad('Splashback','Steel',RIGHT,(-1210,1983,-1107),(4320,175,25),11,4)
    pad('Mat','Rubber',TOP,(-818,-1620,1926),(474,1290,16),25,3,5)
    pad('Mat liner','Shell',TOP,(-818,-1620,1937),(460,1277,8),18,2,4)
    for v in (-1150,-1035):
        pad('Mat groove','Dark',TOP,(-950,v,1941),(149,4,1),2,.35)
    pad('Wire outlet','Ivory',RIGHT,(-2260,2020,-1091),(91,92,17),9,3)
    disc('Dark',RIGHT,(-2260,2037,-1083),22,14)
    # Back and right cupboards.
    pad('Back cabinet','Wood',TOP,(0,-4223,1468),(2200,472,890),16,4)
    pad('Worktop','Steel',TOP,(0,-4212,1952),(2210,520,61),16,6)
    pad('Cupboard','Dark',TOP,(925,-3230,1458),(430,1440,860),14,5)
    pad('Side worktop','Wood',TOP,(920,-3220,1924),(492,1460,72),15,4)
    for side,w in [(BACK,-3980),(LEFT,-698)]:
        for i in range(3):
            u=(i-1)*695 if side==BACK else 2755+i*464
            width=685 if side==BACK else 457
            pad('Door frame','Enamel',side,(u,1500,w),(width,797,32),15,4)
            pad('Field','Enamel',side,(u,1500,w+16),(width-84,702,9),17,3)
            p=u+width*.32
            pipe('Alloy',8,[frame(side,p,v,w+d) for v,d in [(1540,19),(1540,48),(1553,58),(1702,58),(1715,48),(1715,19)]])
    pad('Rubber runner','Rubber',TOP,(71,-1425,1020),(786,3550,13),54,4)
    for i in range(60):
        pad('Tread','Dark',TOP,(71,282-i*57,1027),(728,10,6),4,2,1)
    for y in (-3390,-1610,1220):
        x=-454 if y==-1610 else 80
        pad('Strip','Steel',TOP,(x,y,2968),(271,1154,52),17,5)
        for t in (-1,1):
            disc('Glow',FRONT,(x+52*t,2935,-y-518),16,1036,12)
            for s in (-1,1):
                pad('Socket','Ivory',TOP,(x+52*t,y+525*s,2944),(50,50,53),9,3)


def basin():
    # The profile folds inward at the rolled rim and closes on the drain.
    x,y=-831,-2845
    mould('Pressed bowl','Steel',[(1770,279,416,46),(1915,415,551,39),(1923,416,553,39),
        (1928,412,550,40),(1930,352,483,40),(1924,336,466,39),(1915,328,456,38),
        (1811,289,418,45),(1793,267,397,54),(1782,227,357,59)],7,TOP,(x,y,0))
    disc('Rubber',TOP,(x,y,1782),39,3)
    ring('Alloy',TOP,(x,y,1786),37,4)
    for i in (-1,0,1):
        pad('Strainer','Steel',TOP,(x+i*14,y,1787),(5,62,3),2,1)
    x=-1065
    disc('Steel',TOP,(x,y,1918),28,61)
    pipe('Alloy',13,[(x,y,1977)]+[(x+101-101*cos(i*pi/18),y,2132+101*sin(i*pi/18)) for i in range(19)]+[(x+202,y,2102)],12)
    disc('Steel',TOP,(x+202,y,2092),18,28)
    for t in (-1,1):
        disc('Alloy',TOP,(x,y+97*t,1918),26,44,16)
        pad('Lever','Ivory',TOP,(x+14,y+t*97,1970),(78,29,19),11,4)
        disc('Red' if t==1 else 'Cyan',TOP,(x,y+97*t,1979),7,2,12)


def stock():
    pad('Shelf','Wood',TOP,(-979,-950,2515),(254,2830,41),16,4)
    for y in (-2230,-891,329):
        pipe('Dark',10,[(-1119,y,2767),(-1119,y,2522),(-887,y,2522),(-877,y,2532),(-877,y,2596)])
    pipe('Steel',7,[(-877,-2333,2590),(-877,440,2590)])
    pad('Under shelf lamp','Steel',TOP,(-955,-1375,2484),(95,1320,21),8,3)
    pad('Diffuser','Glow',TOP,(-950,-1375,2472),(76,1305,7),7,2)
    def jar(x,y,z,r,h,i):
        m=['Amber','Ivory','Glass','Amber','Enamel'][i%5]
        spindle('Bottle',m,TOP,(x,y,z),[(0,r*.86),(3,r*.96),(9,r),(h*.63,r),
            (h*.71,r*.94),(h*.84,r*.54),(h*.89,r*.48),(h*.94,r*.48)],20)
        spindle('Ridged lid',['Dark','Orange','Ivory'][i%3],TOP,(x,y,z),
                [(h*.90,r*.51),(h*.93,r*.55),(h,r*.55),(h+2,r*.49)],16)
        ring('Brass' if i%2 else 'Steel',TOP,(x,y,z+h*.936),r*.55,1.7,16)
        if i%4==2:return
        # The printed stock label follows the glass curvature.
        angle=(0 if x<0 else pi)+.24*sin(i*7)
        def transfer(mat,base,span,extent,offset=0):
            v=[]
            for j in range(19):
                a=angle+offset+extent*(j/9-1)
                rr=r+(.75 if mat=='Paper' else 1.15)
                v.extend([(x+rr*cos(a),y+rr*sin(a),z+h*t) for t in (base,base+span)])
            emit('Transfer',mat,v,[(j,j+2,j+3,j+1) for j in range(0,36,2)])
        transfer('Paper',.16,.41,1.12)
        ink=['Red','Dark','Enamel'][i%3]
        transfer(ink,.52,.025,1.04)
        transfer(ink,.196,.011,1.04)
        transfer('Ink',.35,.006,.98)
        for k in range(15):
            transfer('Ink',.235,.082,.022 if k%3==0 else .009,.15+k*.049)
        for title,base,size in [('RIO  GLASS',.433,r*.27),('A%02d'%(i+4),.28,r*.23)]:
            label=lettering(RIGHT,(0,0,0),title,size)
            label['wrap']=(x,y,z+h*base,r+1.6,angle)
    for i,v in enumerate([299,135,-46,-226,-405,-692,-851,-1067,-1226,-1477,-1645,-1921,-2116]):
        jar(-1002+11*sin(i),v,2536,44+(i*7)%21,163+(i*53)%110,i)
    for i in range(6):
        jar(890+37*cos(i),-2672-i*210,1960,61+6*(i%3),220+(i*67)%118,i+2)
    # Louvered housing, round extractor guards and sheet-metal archive bins.
    pad('Hood','Steel',BACK,(0,2652,-4370),(1336,505,179),46,13,5)
    pad('Intake','Dark',BACK,(0,2652,-4279),(1260,437,12),34,4)
    for u in (-379,379):
        disc('Rubber',BACK,(u,2652,-4270),190,9,40)
        for i in range(4):
            ring('Steel',BACK,(u,2652,-4251),55+i*43,4,40)
        for i in range(8):
            a=i*pi/4
            pipe('Alloy',3,[(u, -4247,2652),(u+192*cos(a),-4247,2652+192*sin(a))],6)
        disc('Steel',BACK,(u,2652,-4257),45,17)
    for i in range(11):
        pad('Louver','Steel',BACK,(0,2491+i*31,-4260),(284,12,43),5,2,1)
    for i,x in enumerate((-561,0,561)):
        z=1983
        m=('Enamel','Ivory','Dark')[i]
        mould('Storage bin',m,[(0,410,269,36),(9,436,288,39),(212,476,332,42),
                (225,476,332,42)],4,TOP,(x,-4164,z))
        pad('Bin lip','Rubber',TOP,(x,-4164,z+226),(489,346,15),35,4,4)
        pad('Clip lid',m,TOP,(x,-4164,z+243),(491,350,31),36,6,4)
        for s in (-1,1):
            pad('Buckle','Steel',BACK,(x+s*169,z+210,-3990),(34,70,19),5,2)
        pad('Ticket holder','Alloy',BACK,(x,z+138,-4001),(170,77,12),6,2)
        pad('Ticket','Paper',BACK,(x,z+138,-3994),(151,64,3),3,1)
        lettering(BACK,(x,z+138,-3991),('SPARES','LINENS','TOOLS')[i],27)


def powder_coat():
    # One tile of stipple, dull patches and fine scratches, independent of the RV body UVs.
    rng=np.random.default_rng(184)
    n=512
    def noise(cells):
        grid=rng.standard_normal((cells,cells))
        q=np.arange(n)*cells/n
        i=q.astype(int)
        j=(i+1)%cells
        u=q-i
        u=u*u*(3-2*u)
        a=grid[:,i]*(1-u)+grid[:,j]*u
        return a[i,:]*(1-u[:,None])+a[j,:]*u[:,None]
    grain=rng.standard_normal((n,n))
    dirt=.4*noise(4)+.24*noise(16)+.14*noise(32)+.12*noise(128)
    marks=np.zeros((n,n))
    for _ in range(115):
        t=np.linspace(-1,1,128)
        a=rng.uniform(-pi,pi)
        d=t*rng.uniform(3,43)
        x=(rng.integers(n)+cos(a)*d).astype(int)%n
        y=(rng.integers(n)+sin(a)*d+t*t*rng.uniform(-2,2)).astype(int)%n
        marks[y,x]=np.maximum(marks[y,x],(1-t*t)*rng.uniform(.24,1))
    v=.858+.044*dirt+.023*grain-.103*marks
    height=(noise(166)*.039+grain*.022-marks*.17)
    slope=[np.roll(height,1,axis=i)-np.roll(height,-1,axis=i) for i in [1,0]]
    normal=np.stack([*slope,np.ones_like(v)],axis=2)
    normal/=np.linalg.norm(normal,axis=2,keepdims=True)
    png('Workshop_Coat_c',np.stack([v,v*.994,v*.98],axis=2),'c')
    png('Workshop_Coat_n',.5+.5*normal,'n')
    png('Workshop_Coat_m',np.stack([.21+.53*marks, .98+.024*dirt, np.zeros_like(v),
            .50+.078*dirt-.036*grain+.21*marks],axis=2),'m')


def wrap_print():
    # Bind curved type to the stock bottles in the editable scene as well as in game.
    graph=bpy.context.evaluated_depsgraph_get()
    for src in [o for o in bpy.context.scene.objects if 'wrap' in o]:
        x,y,z,r,angle=src['wrap']
        mesh=bpy.data.meshes.new_from_object(src.evaluated_get(graph))
        for vertex in mesh.vertices:
            u,v,_=vertex.co
            a=angle+1000*u/r
            vertex.co=((x+r*cos(a))*.001,(y+r*sin(a))*.001,z*.001+v)
        mesh.update()
        baked=bpy.data.objects.new(src.name,mesh)
        src.users_collection[0].objects.link(baked)
        bpy.data.objects.remove(src,do_unlink=True)
    bpy.context.view_layer.update()


def export(name, objects):
    # RV02 is the same packed vertex format as the supplied coach. Bake UVs
    # at a constant world scale and preserve the atlas coordinates on decals.
    groups=defaultdict(list)
    dg=bpy.context.evaluated_depsgraph_get()
    for src in objects:
        obj=src.evaluated_get(dg)
        mesh=obj.to_mesh()
        if not mesh or not mesh.polygons:
            raise ValueError(src.name)
        material=mesh.materials[0].name
        mat=palette.index(material)
        matrix=np.array(obj.matrix_world)[[0,2,1],:]
        xyz=np.array([v.co[:] for v in mesh.vertices])@matrix[:,:3].T+matrix[:,3]
        loops=np.array([e.vertex_index for e in mesh.loops])
        normals=np.array([n.vector[:] for n in mesh.corner_normals])@np.linalg.inv(matrix[:,:3])
        normals/=np.maximum(1e-10,np.linalg.norm(normals,axis=1,keepdims=True))
        corners=xyz[loops]
        if material=='Print':
            uv=np.array([t.uv[:] for t in mesh.uv_layers.active.data])
        else:
            uv=np.empty((len(loops),2))
            for poly in mesh.polygons:
                direction=np.argmax(np.abs(np.array(poly.normal[:])@np.linalg.inv(matrix[:,:3])))
                idx=slice(poly.loop_start,poly.loop_start+poly.loop_total)
                uv[idx]=corners[idx][:,[(2,1),(0,2),(0,1)][direction]]*(1.15 if material=='Wood' else 2.4)
        indices=np.array([t.loops[:] for t in mesh.loop_triangles])
        if np.linalg.det(matrix[:,:3])<0:indices=indices[:,[0,2,1]]
        points=np.column_stack([corners,normals,uv]).astype('<f4')
        groups[mat].append(points[indices.ravel()])
        obj.to_mesh_clear()
    vertices,indices,slots=[],[],[]
    offset=0
    for m,sub in sorted(groups.items()):
        arr=np.concatenate(sub)
        assert np.isfinite(arr).all()
        _,first,inv=np.unique(arr.view('V32').ravel(),return_index=True,return_inverse=True)
        order=np.argsort(first)
        verts=arr[first[order]]
        faces=np.argsort(order)[inv].reshape(-1,3)
        p,q,r=verts[faces,:3].transpose(1,0,2)
        faces=faces[np.linalg.norm(np.cross(q-p,r-p),axis=1)>1.e-10]
        vertices.append(verts)
        indices.append((faces+offset).astype('<u4'))
        slots.append((m,faces.size))
        offset+=len(verts)
    v=np.concatenate(vertices)
    f=np.concatenate(indices)
    assert f.max()<len(v) and sum(s[1] for s in slots)==f.size
    path=assets/(name+'.bytes')
    with gzip.GzipFile(filename=path,mode='wb',mtime=0,compresslevel=5) as stream:
        stream.write(struct.pack('<4siii3fiii',b'RV02',1,0,0,0,0,0,len(v),f.size,len(slots)))
        stream.write(v.tobytes())
        stream.write(f.tobytes())
        for m,n in slots:stream.write(struct.pack('<ii',m,n))
    guid=uuid.uuid5(uuid.NAMESPACE_URL,'abq/coach/rev2/'+path.name).hex
    Path(str(path)+'.meta').write_text(f'fileFormatVersion: 2\nguid: {guid}\n',newline='\n')
    print(name,len(v),'vertices',len(f),'triangles',len(slots),'finishes',v[:,:3].min(0),v[:,:3].max(0))


def build():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for name,part in [('TransitCase',rv_case.build),('Tool chest',tool_chest),('Balance',scale),
                      ('Instruments',instrument),('Cabinets',furniture),('Basin',basin),('Storage',stock)]:
        group=bpy.data.collections.new(name)
        bpy.context.scene.collection.children.link(group)
        bpy.context.view_layer.active_layer_collection=bpy.context.view_layer.layer_collection.children[name]
        part()
    bpy.context.view_layer.update()
    case=bpy.data.collections['TransitCase']
    wrap_print()
    powder_coat()
    export('TransitCase',case.objects)
    export('Workshop',[o for o in bpy.context.scene.objects if o.name not in case.objects])
    if '--source' in sys.argv:
        case.hide_render=case.hide_viewport=True
        for key,color in zip(palette,['979D9C','272E32','65432E','397071','CBCCC8','1D2225','DCD7C0',
                                     'CD7738','ACDBE3','643217','409AA7','FFFDED','D5AC68','414A50','E6A548',
                                     'FAEFCA','15191B','BD2C14']):
            m=bpy.data.materials.get(key)
            if not m:continue
            m.diffuse_color=tuple((a/255)**2.2 for a in bytes.fromhex(color))+(0.23 if key=='Glass' else 1,)
            m.metallic=.67 if key in ['Steel','Alloy','Brass'] else .1
            m.roughness=.21 if key in ['Glass','Alloy'] else .44
        for area in bpy.context.screen.areas:
            if area.type=='VIEW_3D':
                area.spaces.active.shading.color_type='MATERIAL'
                area.spaces.active.region_3d.view_distance=5.5
                area.spaces.active.region_3d.view_location=(0,-1.2,2)
        path=tools.parents[1]/'work/RvWorkshop.blend'
        path.parent.mkdir(parents=True,exist_ok=True)
        bpy.ops.wm.save_as_mainfile(filepath=str(path),compress=True)


if __name__=='__main__':
    build()
