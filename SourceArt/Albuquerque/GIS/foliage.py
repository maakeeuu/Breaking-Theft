"""Piermont tree details. Only measured canopy centres and existing shrub beds are used."""
from math import cos, sin, sqrt, tau

import shapely as sh


def bind(context):
    """Reuse the baker's materials, cell ownership, buffers and road masks."""
    global bake, quad, cylinder
    bake = context
    quad, cylinder = (bake[name] for name in ('quad','cylinder'))
    bake.update(crown=crown, vegetation=vegetation)


GOLDEN = 2.39996323


def offset(point, angle, reach, rise):
    return point[0]+reach*cos(angle), point[1]+rise, point[2]+reach*sin(angle)


def spray(c, width, vertical, phase, shade, group, steps, leaves):
    """Fan out stems on a dome. Both sides of a branch have cutout foliage.

    Atlas tiles are orthographic renders of folded leaf meshes. Each fan has
    its own axis, slant and azimuth. There is no solid shell or camera-facing
    billboard between the stems. Keep a common core through LOD changes.
    """
    pigment = {'pine':'boughNeedle','needles':'boughNeedle','copper':'boughRed',
               'sage':'boughSage','olive':'boughSage'}.get(shade,'bough')
    count = max(steps, (leaves*2+2)//3)
    if group == 'far':
        count=5
    for j in range(count):
        a=phase+GOLDEN*j
        # The lowest branches droop. Central stems lean into the light.
        slant=(.91, .21, -.19, .58, .34, -.4, .77, .12, .48, .65, -.13, .33)[j%12]
        slant+=.08*sin(phase*3+j)
        radial=sqrt(1-slant*slant)
        ca,sa=cos(a),sin(a)
        # Cross the planes through the twigs. A consistently shallow roll
        # makes bright, nearly horizontal sheets when looking up from a yard.
        roll=phase*.79+2.056*j+.47*sin(j+phase)
        scale=.95+.11*sin(phase*2+3.1*j)
        fan=(.68 if count<=5 else .54)*scale
        def local(along,across):
            pitch=sin(roll)*across
            out=radial*along-slant*pitch
            side=cos(roll)*across
            return (c[0]+width*(out*ca-side*sa),c[1]+vertical*(along*slant+radial*pitch),
                    c[2]+width*(out*sa+side*ca))
        # The twig root meets the bud. The trunk and forks remain true volumes.
        quad(group,pigment,local(-.14,-fan),local(-.14,fan),
             local(scale,fan),local(scale,-fan))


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


def limb(start,elbow,tip,radius,phase):
    """Sweep a continuous tube through the fork. Return the side-shoot socket."""
    # The quadratic spine passes through the side-shoot socket at t=.5.
    middle=tuple(.85*b+.075*(a+c) for a,b,c in zip(start,elbow,tip))
    ctrl=tuple(2*b-.5*(a+c) for a,b,c in zip(start,middle,tip))
    prev=None
    for t in (0.,.26,.5,.75,1.):
        q=tuple((1-t)**2*a+2*(1-t)*t*b+t*t*c for a,b,c in zip(start,ctrl,tip))
        q=offset(q,phase+1.57,.58*radius*sin(t*tau),0)
        dx,dy,dz=((1-t)*(b-a)+t*(c-b) for a,b,c in zip(start,ctrl,tip))
        length=sqrt(dx*dx+dy*dy+dz*dz)
        dx,dy,dz=dx/length,dy/length,dz/length
        # Use the same reference for every ring. Even nearly upright limbs
        # keep a continuous tangent rather than swapping coordinate axes.
        sx,sz=-sin(phase),cos(phase)
        vx,vy,vz=dy*sz,dz*sx-dx*sz,-dy*sx
        norm=sqrt(vx*vx+vy*vy+vz*vz)
        vx,vy,vz=vx/norm,vy/norm,vz/norm
        ux,uy,uz=vy*dz-vz*dy,vz*dx-vx*dz,vx*dy-vy*dx
        ring=[]
        width=radius*(.54-.425*t)
        for i in range(5):
            f=width*cos(i*tau/5)
            g=width*sin(i*tau/5)
            ring.append((q[0]+f*ux+g*vx,q[1]+f*uy+g*vy,q[2]+f*uz+g*vz))
        if prev:
            for i in range(5):
                quad('near','twig',prev[i-1],prev[i],ring[i],ring[i-1])
        prev=ring
    return middle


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
        shade='copper' if red else 'pine' if narrow>.62 else 'leaf'
        # Preserve the same branch anchors at every detail level.
        if j in (0,1,2,4,7):
            spray(tip,.47*r*scale,.19*h if j==7 else .211*h,a,shade,'far',5,4)
        cylinder(start,tip,w*.52,w*.16,'twig','mid',4)
        spray(tip,.44*r*scale,.171*h,a,shade,'mid',5,8)
        socket=limb(start,elbow,tip,w,a)
        for k in (-1,0,1):
            direction=a+k*1.47+.28*sin(a*3+k)
            reach=r*(.168+.047*cos(a+k))*scale
            bud=offset(tip,direction,reach,h*(.066*k+.022*cos(phase+j+k)))
            cylinder(socket if k else tip,bud,w*(.19 if k else .11),w*.039,'twig','near',4)
            pigment=shade if narrow>.62 or red or sin(.7*phase+2*j+k)<.52 else 'olive'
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
