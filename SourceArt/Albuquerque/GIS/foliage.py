"""Piermont tree details. Only measured canopy centres and existing shrub beds are used."""
from math import cos, sin, sqrt, tau

import shapely as sh


def bind(context):
    """Reuse the baker's materials, cell ownership, buffers and road masks."""
    global bake, tri, quad, cylinder
    bake = context
    tri, quad, cylinder = (bake[name] for name in ('tri','quad','cylinder'))
    bake.update(crown=crown, vegetation=vegetation)


GOLDEN = 2.39996323


def offset(point, angle, reach, rise):
    return point[0]+reach*cos(angle), point[1]+rise, point[2]+reach*sin(angle)


def spray(c, width, vertical, phase, shade, group, steps, leaves):
    """Small shaded core with outward curls of paired leaves, visible from below."""
    x,y,z = c
    bottom = offset(c,phase,.16*width,-vertical*.73)
    top = offset(c,phase+.8,.11*width,vertical*.88)
    rings = []
    for layer in (-1,1):
        row = []
        for j in range(steps):
            a = phase + tau*j/steps + layer*.13
            d = width*(.74+.12*sin(2.1*a+phase+layer))
            row.append(offset(c,a,d,vertical*(.34*layer+.16*sin(a*3+phase))))
        rings.append(row)
    lo,hi = rings
    for j in range(steps):
        tri(group,shade,bottom,lo[j-1],lo[j])
        quad(group,shade,lo[j-1],hi[j-1],hi[j],lo[j])
        tri(group,shade,top,hi[j],hi[j-1])

    # Each broadleaf twig carries a full cluster from the project's branch
    # atlas. Keep the opaque mass inside, break up the outline with overlapping
    # sprays on different planes. Narrow evergreens keep their tapered needles.
    broad = shade not in ('pine','needles','copper') and group != 'far'
    count = leaves + leaves//4 if broad else leaves
    for j in range(count):
        a = phase+GOLDEN*j
        u = 2*(j+.5)/count-1
        v = sqrt(1-u*u)
        sa,ca = sin(a),cos(a)
        def local(depth, side, up):
            radial = v*depth-u*up
            return (x+width*(ca*radial-sa*side),
                    y+vertical*(u*depth+v*up),
                    z+width*(sa*radial+ca*side))
        if broad:
            roll = .93*sin(phase+j*1.72)
            half = .265+.045*cos(phase+2*j)
            s,t = half*cos(roll),half*sin(roll)
            tip = 1.01+.095*cos(phase+4*j)
            rise = .13+.14*sin(phase+3*j)
            side = .105*cos(phase+5*j)
            pigment = 'sprigSun' if u>.08 and (shade=='olive' or j%3==0) else 'sprig'
            quad(group,pigment,local(.41,-s,-t),local(.41,s,t),
                 local(tip,side+s,rise+t),local(tip,side-s,rise-t))
            continue
        # The bases disappear into the inner volume. Lighter tips catch sky.
        length = .45+.09*cos(j*2.7+phase)
        root = local(.49,0,-.16)
        for side in (-1,1):
            shift = side*(.21+.08*sin(j+phase))
            rise = length+.13*side
            reach = 1+.08*cos(4*a+side)
            color = ('olive' if u>.08 else 'leaf') if side==1 else shade
            if shade=='pine' and j%3:color='needles'
            if u>.45 and j%4==0:color='sage'
            if shade=='copper':color='copper' if j%5 else 'olive'
            # The crease changes the normal at the centre vein of the spray.
            breadth = .19+.04*sin(a*3)
            left = local(.81,shift*.5-breadth,rise*.23+.48*breadth*side)
            right = local(.87,shift*.5+breadth,rise*.23-.48*breadth*side)
            quad(group,color,root,left,local(reach,shift,rise),right)


def crown(c,r,h,m,group,detail):
    """Low spreading shrubs. Densest sprays around the ground and outer rim."""
    x,y,z=c
    phase=x*.48+z*.29
    for j in range(detail):
        a = phase+GOLDEN*j
        t = j/(detail-1)
        tip = offset(c,a,r*.63*sqrt(1-t),h*(.32+.41*t+.044*sin(a*3)))
        start = (x,y-.1,z)
        cylinder(start,tip,.024,.009,'twig',group,4)
        shade = m if j%3==0 else ('olive' if t>.5 else 'leaf')
        spray(tip,r*(.39+.05*sin(a)),h*.31,a,shade,group,5,16)


def trunk(base,h,w,phase):
    # A shallow flared root collar flows into the upright section. Its
    # narrowest dimension at walking height matches the solid trunk.
    end=offset(base,phase,0,h*.66)
    shoulder = offset(base,phase,0,.24+1.35*w)
    radius = w*(1-.64*(shoulder[1]-base[1])/(h*.66))
    cylinder(shoulder,end,radius,w*.36,'twig','base',9)
    cylinder(base,end,w,w*.36,'solid','solid',9)
    def flare(j):
        a=tau*(j%9)/9
        return (offset(base,-a,w*(1.56+.39*sin(phase+4*a)),0),
                offset(shoulder,-a,radius,0))
    for j in range(9):
        a,b = flare(j)
        c,d = flare(j+1)
        quad('base','twig',a,c,d,b)


def tree(t, shape):
    x,z=t['at']
    h=t['h']
    r=t['r']
    phase=x*.48+z*.29
    base=(x,bake['height'](x,z)-.13,z)
    w=.045+h*.012
    trunk(base,h,w,phase)
    # A narrow, tall return has a tapered silhouette. Species is not inferred.
    narrow=max(0,min(1,(.44-r/h)*6))
    # The small reddish tree on the NW corner is visible in the period view D1.
    red=abs(x-3.12)<.1 and abs(z+35.934)<.1
    for j in range(8):
        s=j/7
        a=phase+j*GOLDEN+.19*sin(phase+j)
        # Reserve the outer 40% of the measured radius for side shoots and leaves.
        span=r*sqrt(1-s)*(.55+.045*cos(3*a))*(1-.44*narrow*s)
        sector=shape[round(8*a/tau)%8] if shape else None
        scale=1.
        height=.475+.335*s+.053*sin(phase+2*j)*(1-s)
        if sector:
            extent,level=sector
            scale=min(1.09,max(.68,extent))
            span*=scale
            height=max(.43,min(.81,height+(.36*(level-.78))*(1-s)))
        start=offset(base,a,0,h*(.235+.31*s))
        elbow=offset(base,a+.23,span*.58+w,h*(.34+.31*s+.045*sin(a)))
        tip=offset(base,a,span,h*height)
        shade='copper' if red else 'pine' if narrow>.62 or j<2 else 'leaf'
        # Preserve the same branch anchors at every detail level.
        if j in (0,1,2,4,7):
            spray(tip,.52*r*scale,.226*h,a,shade,'far',5,4)
        cylinder(start,tip,w*.52,w*.16,'twig','mid',4)
        spray(tip,.44*r*scale,.171*h,a,shade,'mid',5,8)
        cylinder(start,elbow,w*.59,w*.38,'twig','near',6)
        cylinder(elbow,tip,w*.39,w*.122,'twig','near',5)
        for k in (-1,0,1):
            direction=a+k*1.47+.28*sin(a*3+k)
            reach=r*(.168+.047*cos(a+k))*scale
            bud=offset(tip,direction,reach,h*(.066*k+.022*cos(phase+j+k)))
            cylinder(elbow if k else tip,bud,w*.23,w*.041,'twig','near',4)
            pigment=shade if k<1 or narrow>.62 or red else 'olive'
            spray(bud,r*(.257+.032*cos(phase+j+k))*scale,h*.119,direction,
                  pigment,'near',6,18)


def vegetation():
    ids=[]
    shapes=bake['read'](bake['out']/'CrownShapes.json') if bake['config'].production else {}
    aprons=sh.union_all(bake['drives'])
    for t in bake['canopy']:
        p=sh.Point(t['at'])
        clearance=max(.30,.13+.012*t['h'])
        if (bake['home'].distance(p)<.7 or bake['footprints'].distance(p)<.58 or
            bake['walk'].distance(p)<.42 or aprons.distance(p)<clearance):
            continue
        bake['key']=bake['cell'](*t['at'])
        ids.append(t['id'])
        tree(t,shapes.get(t['id'],{}).get('sectors'))
    print('Fitted tree crowns',sum(i in shapes for i in ids))
    return ids
