# Saul period exterior environment. Executed by author_props.py in its
# Environment stage; original Liberty and all Interior authoring follow unchanged.
# Source layout/photo register in ExteriorReferenceMap.md. All metres; front -Y.
# No image textures from recordings, no tourism additions.
from mathutils.geometry import tessellate_polygon

# A single continuous paved pad with four NON-overlapping strips; rear service
# drive extended only enough to be usable, preserving road shoulder at y=-18.90.
GRADE=-.039
def slab(n,x0,x1,y0,y1):
    grp('Surf_Forecourt')
    box('ExtServiceGravel' if n=='RearApron' else 'Asphalt',(x0+x1)/2,(y0+y1)/2,GRADE-.05,x1-x0,y1-y0,.10)
    collider(n,(x0+x1)/2,(y0+y1)/2,GRADE-.075,x1-x0,y1-y0,.15)
slab('Apron',-20.9,20.9,-18.9,-5.50)
slab('ServiceLane-1',-20.9,-18,-5.50,9.50)
slab('ServiceLane1',18,20.9,-5.50,9.50)
slab('RearApron',-20.9,20.9,9.50,18.50)

# Commercial walk: preserve original F6 landing at (-4.88,-7.55).
# Period photographed red curb left wraps out from adjacent vacant storefront.
WALK_Z=.056
grp('Surf_ConcreteWalk')
for i in range(19):
    l=-18+36*i/19;r=-18+36*(i+1)/19
    box('Concrete',(l+r)/2,-6.6075,WALK_Z-.045,r-l-.006,2.215,.090,.004)
collider('Walk',0,-6.6075,WALK_Z-.051,36.03,2.215,.102)
# Low painted border flush against the slab, no coplanar faces. Curb cut follows
# the user-approved existing left office door, rather than older generic x=0.
CUT=(-5.63,-4.13)
grp('Park_FrontCurb')
for ii,(l,r) in enumerate([(-18,-12.1),(-12.1,CUT[0]),(CUT[1],18)]):
    # Break long visually worn curbing into real sections without overlaps.
    count=max(1,math.ceil((r-l)/1.52))
    for j in range(count):
        a=l+(r-l)*j/count;b=l+(r-l)*(j+1)/count
        mat='ExtCurbRed' if ii==0 else 'Curb'
        box(mat,(a+b)/2,-7.797,.011,b-a-.006,.167,.100,.007)
    collider('FrontCurb_'+str(ii),(l+r)/2,-7.797,.011,r-l,.167,.10)
# Full-width recessed crossing from apron to front walk.
def ramp(x0,x1,y0,y1,z0,z1):
    hh=.06
    vs=[(x,y,z) for dh in (-hh,0) for x,y,z in [(x0,y0,z0+dh),(x1,y0,z0+dh),(x1,y1,z1+dh),(x0,y1,z1+dh)]]
    geo('Concrete',vs,[(3,2,1,0),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)])
    a=math.atan2(z1-z0,y1-y0);L0=math.hypot(y1-y0,z1-z0)
    move((x0+x1)/2,(y0+y1)/2,(z0+z1)/2,a=0,rx=a)
    collider('EntryRamp',0,0,-.031,x1-x0,L0,.062);move()
grp('Park_EntryRamp')
ramp(CUT[0],CUT[1],-7.964,-7.715,GRADE,WALK_Z)
# The vacant bay in the screen shot has a projecting red-curbed walking/rock
# pocket. This wedge connects to the EXISTING pavement at its front edge.
# Reconstructed width/depth based on tenant columns, not an actual survey.
def orient2(poly):
    a=sum(poly[i][0]*poly[(i+1)%len(poly)][1]-poly[i][1]*poly[(i+1)%len(poly)][0] for i in range(len(poly)))
    return list(poly if a>0 else reversed(poly))
def insidepoly(x,y,p):
    c=False
    for (a,b),(m,n) in zip(p,p[1:]+p[:1]):
        if (b>y)!=(n>y) and x<(m-a)*(y-b)/(n-b)+a:c=not c
    return c
def inset2(poly,depth):
    poly=orient2(poly);out=[]
    for i,p in enumerate(poly):
        a=Vector(poly[i-1]);b=Vector(p);c=Vector(poly[(i+1)%len(poly)])
        e=(b-a).normalized();f=(c-b).normalized()
        n1=Vector((-e.y,e.x));n2=Vector((-f.y,f.x))
        den=1+n1.dot(n2)
        q=b+(n1+n2)*(depth/max(.13,den));out.append(tuple(q))
    return out
def cap_polygon(mat,poly,z):
    poly=orient2(poly);vs=[Vector((x,y,z)) for x,y in poly]
    faces=tessellate_polygon([vs])
    if not faces:return
    ind={tuple(v):i for i,v in enumerate(vs)}
    geo(mat,vs,[tuple(ind[tuple(v)] if not isinstance(v,int) else v for v in f) for f in faces])
def low_island(group,poly,top=.102,soil=.074,red_edges=()):
    # Closed ring border plus inset physically lower gravel. No floating curbs,
    # no overlapped horizontal fill surfaces. The selected red faces replicate
    # period fire-lane residue seen along the screen island and left return.
    pp=orient2(poly);qq=inset2(pp,.13);N=len(pp)
    assert all(insidepoly(x,y,pp) for x,y in qq), (group,qq)
    grp(group)
    for i,(a,b) in enumerate(zip(pp,pp[1:]+pp[:1])):
        j=(i+1)%N;h=top
        mat='ExtCurbRed' if i in red_edges else 'Curb'
        geo(mat,[(a[0],a[1],GRADE),(b[0],b[1],GRADE),(b[0],b[1],h),(a[0],a[1],h)],[(0,1,2,3)])
        geo(mat,[(a[0],a[1],h),(b[0],b[1],h),(qq[j][0],qq[j][1],h),(qq[i][0],qq[i][1],h)],[(0,1,2,3)])
        geo('Curb',[(qq[i][0],qq[i][1],h),(qq[j][0],qq[j][1],h),(qq[j][0],qq[j][1],soil),(qq[i][0],qq[i][1],soil)],[(0,1,2,3)])
        d=Vector(b)-Vector(a);c=(Vector(a)+Vector(b))*.5
        # Narrow curb collider follows each visible physical edge; segments
        # overlap exactly at corners only. No broad hidden island wall.
        move(c.x,c.y,0,a=math.atan2(d.y,d.x))
        collider(group+'_Curb_'+str(i),0,0,(GRADE+top)/2,d.length,.13,top-GRADE);move()
    cap_polygon('ExtGravel',qq,soil)
    return qq
LEFT_WEDGE=[(-16.9,-7.881),(-11.35,-7.881),(-11.05,-8.22),(-11.88,-8.91),(-16.55,-8.91),(-17.05,-8.53)]
left_inner=low_island('Park_LeftVacantPocket',LEFT_WEDGE,.063,.043,red_edges=(0,1,2,3,4,5))
# Irregular notched MEDIAN visible in 2x08 and the elevated wide shot:
# low concrete nose, reddish curb edge, rounded bush at left, straw tufts,
# two boulders at far right. The foreground road-facing edge is stepped.
MEDIAN=[(-10.14,-17.16),(-9.85,-16.72),(1.00,-16.72),(1.26,-18.68),(-3.25,-18.68),(-4.52,-17.90),(-9.70,-17.90)]
mid_inner=low_island('Park_Median_Screen',MEDIAN,.104,.074,red_edges=(0,1,2,3))
# Dark low shrub bed against the right restaurant storefront, not mirrored.
RESTAURANT=[(12.32,-8.15),(15.03,-8.15),(15.76,-8.48),(15.82,-9.28),(15.27,-9.55),(12.48,-9.47),(12.15,-9.01)]
rest_inner=low_island('Park_Restaurant_Island',RESTAURANT,.102,.069,red_edges=(0,1,2,3,4,5,6))
# Small support slabs fill the navigable center of each pocket. They must be
# contained entirely in the gravel outline: no collision over the drive lane.
for n,x,y,w,d,z in [('MedianSoilA',-7.4,-17.10,4.6,.53,.074),('MedianSoilB',-1.6,-17.66,3.8,1.23,.074),('RestaurantSoil',13.99,-8.82,3.0,.72,.069),
                     ('VacantSoil',-14.15,-8.39,4.3,.52,.043)]:
    collider(n,x,y,(z+GRADE)/2,w,d,z-GRADE)

# Yellowed, thin and scuffed period stall lines. No invented giant modern blue
# accessibility stencil; the user-approved entry still has a clear step-free
# walking route. Stall spacing is scaled from parked period cars/reference.
rng_ext=random.Random(741019)
def paint_rect(mat,a,b,w,z):
    a,b=Vector(a),Vector(b);d=b-a
    if d.length<.007:return
    n=Vector((-d.y,d.x)).normalized()*w/2
    pts=[a-n,b-n,b+n,a+n];surface(mat,[tuple(x) for x in pts],z)
grp('Mark_Parking_Period')
# Front row breaks at the left vacancy approach and the right shrub island.
lines=[-10.88,-8.14,-5.40,-2.66,.08,2.82,5.56,8.30,11.04,13.78,16.52]
for i,x in enumerate(lines):
    start=-12.70+rng_ext.uniform(-.10,.10);end=-8.02
    if x==13.78:end=-9.62
    # Distinct stripe segments with worn chips at selected edges. Small tonal
    # variation and older ochre than bright new white paint.
    n=11
    for j in range(n):
        ya=start+(end-start)*j/n;yb=start+(end-start)*(j+1)/n
        gap=.018 if (i+j*3)%9==0 else .002
        if (i*3+j)%17==0:gap=.12
        shift=rng_ext.uniform(-.005,.005)
        paint_rect('ExtPaintFaded' if (i+j)%4==0 else 'ExtPaintYellow',(x+shift,ya+gap*.5),(x+shift,yb-gap*.5),.072+rng_ext.uniform(-.009,.008),GRADE+.0046)
# Left vacancy hatch/diagonal marking directly visible in raised scene.
for j in range(6):
    x=-16.72+j*.79
    paint_rect('ExtPaintFaded',(x,-10.99),(x+.58,-9.36),.071,GRADE+.0046)
# A few short parking lines in the near row are visible beside the notched
# median. In this compressed site only the ends fit without touching public road.
for x in [-15.6,-12.9,3.2,6.0,8.8,11.55,14.3,17.05]:
    paint_rect('ExtPaintFaded',(x,-18.80),(x+.015,-17.76),.071,GRADE+.0046)

# Individual weathered concrete wheel stops, present in period stills.
# No stop across the active office entry or planted rectangle.
grp('Forecourt_WheelStops')
for i,x in enumerate([-9.51,-6.77,-1.29,1.45,4.19,6.93,9.67,17.7]):
    y=-8.59+rng_ext.uniform(-.045,.045)
    box('Concrete',x,y,GRADE+.074,1.66,.25,.148,.029)
    for sx in (-.57,.57):
        lathe('Iron',x+sx,y,[(GRADE+.145,.013,.013),(GRADE+.154,.014,.014)],9)
    collider('PeriodStop%02d'%i,x,y,GRADE+.074,1.64,.24,.148)

# Distinct scale and texture of old cracked parking asphalt. These branching
# ribbons reproduce pattern/scale seen in the wide shots, not copied pixels.
# Actual connected diagonal network traverses the asphalt aisles.
def stroke(mat,points,w,z):
    pts=[Vector(p) for p in points];verts=[]
    for i,p in enumerate(pts):
        l=(pts[min(i+1,len(pts)-1)]-pts[max(i-1,0)]).normalized()
        n=Vector((-l.y,l.x));r=w*(.5+.14*sin(i*1.93+len(pts)))
        verts.extend([(p.x+n.x*r,p.y+n.y*r,z),(p.x-n.x*r,p.y-n.y*r,z)])
    fs=[(2*i+1,2*i+3,2*i+2,2*i) for i in range(len(pts)-1)]
    geo(mat,verts,fs)
grp('Mark_SurfaceWear')
# Main worn car path patterns run across aisle; each path shape deliberately
# distinct, with irregular polygon-like branching and staggered expansion.
trunks=[
[(-19.9,-13.8),(-17.1,-13.2),(-15.9,-13.86),(-13.4,-13.52),(-11.6,-14.35),(-9.5,-13.92),(-7.3,-14.45),(-5.4,-14.2),(-3.9,-15.08),(-.7,-14.74),(1.2,-15.40),(4.1,-14.92),(6.0,-15.65),(8.5,-15.17),(11.3,-15.80),(13.8,-15.62),(17.2,-16.01),(20.8,-14.9)],
[(-19.9,-16.72),(-18.1,-16.24),(-16.6,-16.9),(-14.1,-16.66),(-11.25,-17.1)],
[(1.72,-17.92),(3.25,-18.45),(6.3,-17.86),(8.5,-18.21),(10.7,-17.58),(13.25,-18.12),(15.7,-17.72),(17.9,-18.22),(20.9,-18.00)],
[(-10.7,-12.2),(-9.18,-11.84),(-7.56,-12.34),(-6.12,-11.86),(-4.0,-12.37),(-1.9,-11.87),(.36,-12.17),(2.72,-11.73),(4.95,-12.1),(8.1,-11.93),(10.82,-12.48),(13.2,-12.02),(16.1,-12.36),(18.8,-11.63)],
[(-19.9,13.2),(-17.1,12.6),(-14.4,13.65),(-11.8,12.89),(-8.1,13.4),(-5.4,12.7),(-1.8,13.39),(1.9,12.9),(5.1,13.88),(8.4,12.95),(12.2,13.7),(16.5,12.9),(20.7,13.82)],
[(-19.0,17.2),(-16.8,16.74),(-13.4,17.8),(-9.5,17.05),(-6.1,17.8),(-3.4,16.9),(.25,17.5),(4.7,16.9),(9.1,17.82),(13.1,17.2),(17.1,17.85),(20.4,16.8)]]
for ti,path in enumerate(trunks):
    if ti>=4: continue # rear is gravel, not paved asphalt
    stroke('Tar',path,.024+.008*(ti%3),GRADE+.0035)
    for j in range(2,len(path)-2,3):
        x,y=path[j];s=1 if (ti+j)%2 else -1
        # Branch starts just OFF the trunk, avoids coplanar cross geometry.
        b=[(x+.035,y+s*.035),(x+.21,y+s*.43),(x-.24,y+s*.86),(x+.14,y+s*1.32)]
        if all(-20.9<xx<20.9 and ((-18.9<yy<-8.12) or 9.55<yy<18.5) and not any(insidepoly(xx,yy,q) for q in (MEDIAN,LEFT_WEDGE,RESTAURANT)) for xx,yy in b):
            stroke('Tar',b,.018,GRADE+.0036)
# Short transverse crack mesh through the individual parking bays.
for x,y,s in [(-14.6,-14.2,1.6),(-8.35,-15.8,1.3),(-4.1,-13.75,1.1),(1.15,-10.75,1.5),(5.5,-13.4,1.4),(12.6,-13.5,1.8),(19.3,-9.4,.85)]:
    path=[(x-.21,y-s*.45),(x+.18,y-s*.19),(x-.06,y),(x+.39,y+s*.32),(x+.17,y+s*.62)]
    if not any(insidepoly(a,b,q) for a,b in path for q in (MEDIAN,RESTAURANT,LEFT_WEDGE)):
        stroke('Tar',path,.027,GRADE+.0038)
for x,y,sx,sy in [(-8.55,-12.0,1.8,.72),(9.3,-10.57,.75,.45),(4.1,-15,.69,.36),(-14.3,-14.5,1.32,.68)]:
    pts=[(x+sx*(.88+rng_ext.random()*.15)*cos(j*pi/7),y+sy*(.83+rng_ext.random()*.20)*sin(j*pi/7)) for j in range(14)]
    cap_polygon('Patch',pts,GRADE+.0016)

# Individually authored stones and two botanical silhouettes: round dry
# chamisa-like shrub and dark spreading restaurant bush. No reused tree assets.
def rock(mat,x,y,z,rx,ry,h,seed):
    rr=random.Random(seed);N=11;vs=[]
    for lev,scale in [(0,.75),(.18,1),(.62,.85),(1,.23)]:
        for i in range(N):
            a=2*pi*i/N;rad=scale*rr.uniform(.84,1.1)
            vs.append((x+rx*rad*cos(a)+(.1*rx if lev>.5 else 0),y+ry*rad*sin(a),z+h*(lev+(.06*rr.random() if lev==1 else 0))))
    fs=[tuple(reversed(range(N))),tuple(3*N+i for i in range(N))]
    fs.extend((j*N+i,j*N+(i+1)%N,(j+1)*N+(i+1)%N,(j+1)*N+i) for j in range(3) for i in range(N))
    geo(mat,vs,fs)
grp('Park_Boulders')
for n,(x,y,z,rx,ry,h) in enumerate([(-9.15,-17.21,.074,.25,.19,.24),(.48,-17.33,.074,.48,.35,.64),(.33,-18.15,.074,.42,.29,.26),(-.50,-17.43,.074,.32,.24,.25),(-12.0,-8.34,.043,.31,.25,.22)]):
    rock('ExtBoulder' if n%2 else 'ExtBoulderWarm',x,y,z,rx,ry,h,900+n)
    if h>.25:collider('MedianRock'+str(n),x,y,z+h*.38,1.25*rx,1.25*ry,h*.76)
# Sparse gravel scatter is real low-profile unique geometry; low cost.
for idx,(p,z) in enumerate([(mid_inner,.074),(rest_inner,.069),(left_inner,.043)]):
    xs=[a for a,b in p];ys=[b for a,b in p];rr=random.Random(880+idx)
    grp('Detail_PeriodGravel_'+str(idx))
    for j in range(125):
        x=rr.uniform(min(xs),max(xs));y=rr.uniform(min(ys),max(ys));r=rr.uniform(.021,.071)
        if insidepoly(x,y,p) and all(insidepoly(x+dx,y+dy,p) for dx,dy in [(r,0),(-r,0),(0,r),(0,-r)]):
            rock('ExtBoulderWarm' if j%3 else 'ExtBoulder',x,y,z,r,r*rr.uniform(.64,1.2),r*.48,11000+idx*500+j)

def leafblade(mat,root,tip,width):
    a,b=Vector(root),Vector(tip);d=b-a
    if d.length<.005:return
    v=d.cross(Vector((.17,.23,1))).normalized()*width
    m=a+(b-a)*.53;normal=d.cross(v).normalized()*.0024;rm=m+normal
    # Thin closed lenticular leaf: front and rear are actual geometry.
    geo(mat,[a,m+v,b,m-v,rm,m-normal],[(0,1,4),(1,2,4),(2,3,4),(3,0,4),(0,5,1),(1,5,2),(2,5,3),(3,5,0)])
def shrub_round(x,y,z,rx,ry,h,seed):
    rr=random.Random(seed)
    # Distinct many thin woody stems grow from a compact supported core.
    for j in range(76):
        a=j*2.399963;u=rr.uniform(.24,1);rad=sqrt(u)
        zz=h*(.32+.68*sqrt(max(0,1-u)))*rr.uniform(.90,1.06)
        t=Vector((x+rx*rad*cos(a),y+ry*rad*sin(a),z+zz))
        r=Vector((x+rr.uniform(-.035,.035),y+rr.uniform(-.035,.035),z))
        mid=r+(t-r)*.48+Vector((0,0,.06))
        tube('Woodline',[r,mid,t],[.011,.006,.003],5)
        for k in range(5):
            n=(mid+(t-mid)*(k+.5)/5);a2=a+rr.uniform(-1.5,1.5);l=rr.uniform(.08,.15)
            end=n+Vector((l*cos(a2),l*sin(a2),rr.uniform(.035,.10)))
            tube('Woodline',[n,end],[.004,.0018],5)
            for m in range(7):
                s=n+(end-n)*(m+.25)/7;aa=a2+(1 if m%2 else -1)*rr.uniform(.6,1.45)
                ll=rr.uniform(.051,.092)
                leafblade('ExtOliveLeaf' if rr.random()<.78 else 'ExtDryLeaf',s,s+Vector((ll*cos(aa),ll*sin(aa),rr.uniform(-.015,.031))),rr.uniform(.018,.031))
grp('Park_RoundedShrub')
shrub_round(-8.95,-17.29,.074,.66,.57,.97,1199)
def drytuft(x,y,z,rx,ry,h,seed):
    rr=random.Random(seed)
    for j in range(43):
        a=j*2.4;rad=rr.uniform(.15,1);length=h*rr.uniform(.55,1.10)
        base=Vector((x+rr.uniform(-.05,.05),y+rr.uniform(-.05,.05),z))
        mid=base+Vector((rx*cos(a)*rad*.48,ry*sin(a)*rad*.48,length*.64))
        tip=base+Vector((rx*cos(a)*rad,ry*sin(a)*rad,length))
        w=Vector((-sin(a),cos(a),0))*rr.uniform(.009,.027)
        front=[base-w,base+w,mid+w*.55,tip,mid-w*.55]
        n=(front[1]-front[0]).cross(front[2]-front[0]).normalized()*.002
        geo('ExtDryLeaf' if j%3 else 'ExtGrassStraw',front+[p+n for p in front],[(4,3,2,1,0),(5,6,7,8,9)]+[(k,(k+1)%5,(k+1)%5+5,k+5) for k in range(5)])
grp('Park_DryTufts')
for args in [(-6.55,-17.25,.074,.37,.31,.55,811),(-9.63,-17.15,.074,.20,.16,.28,812),(-16.1,-8.36,.043,.25,.23,.38,813),(-11.97,-8.38,.043,.17,.15,.23,814)]:
    drytuft(*args)
def spreading_bush(x,y,z,rx,ry,h,seed):
    rr=random.Random(seed)
    for j in range(40):
        a=rr.uniform(0,2*pi);u=rr.uniform(.08,1);r=sqrt(u)
        base=Vector((x+rr.uniform(-.04,.04),y+rr.uniform(-.04,.04),z))
        tip=Vector((x+rx*r*cos(a),y+ry*r*sin(a),z+h*(.37+.63*(1-u))));mid=base+(tip-base)*.57+Vector((0,0,.05))
        tube('Woodline',[base,mid,tip],[.009,.005,.0025],5)
        for k in range(4):
            q=mid+(tip-mid)*(k+.25)/4
            aa=a+rr.uniform(-1.6,1.6);ll=rr.uniform(.075,.145)
            end=q+Vector((ll*cos(aa),ll*sin(aa),rr.uniform(-.015,.06)))
            tube('Woodline',[q,end],[.004,.0016],5)
            for m in range(5):
                s=q+(end-q)*(m+.35)/5;ang=aa+(-1 if m%2 else 1)*rr.uniform(.4,1.5)
                ll=rr.uniform(.055,.105)
                leafblade('ExtGreenLeaf' if rr.random()<.65 else 'ExtGreenHighlight',s,s+Vector((ll*cos(ang),ll*sin(ang),rr.uniform(-.02,.04))),rr.uniform(.016,.029))
grp('Park_RestaurantShrubs')
for x,y,rx,ry,h,seed in [(12.98,-8.74,.56,.45,.48,519),(13.86,-8.81,.68,.44,.53,812),(14.83,-8.78,.65,.42,.56,191),(15.24,-8.82,.38,.32,.42,213)]:
    spreading_bush(x,y,.069,rx,ry,h,seed)

# Screen shows slender short metal marker posts rather than symmetrical modern
# parking lamps. Preserve lighting context with no speculative new lights.
grp('Park_MarkerPosts')
for i,(x,y,h) in enumerate([(-9.77,-18.06,.69),(-7.05,-17.52,.72),(-3.98,-17.95,.58)]):
    z=.074 if insidepoly(x,y,MEDIAN) else GRADE
    tube('Iron',[(x,y,z),(x+.012,y,z+h*.65)],.018,10)
    tube('ExtSignIvory',[(x+.012,y,z+h*.65),(x+.015,y,z+h*.96)],.018,10)
    tube('Iron',[(x+.015,y,z+h*.96),(x+.015,y,z+h)],.018,10)
# Period steel ramp rails along the neighboring commercial fronts. The
# office/door corridor is untouched and both current exterior passages clear.
grp('Neighbor_RailedWalk')
for tag,l,r in [('VacantWest',-16.85,-10.37),('VacantEast',-8.94,-6.42),('RestaurantWest',9.24,13.42),('RestaurantEast',14.92,17.82)]:
    y=-6.93
    for z in (.47,.91):
        tube('ExtRailMetal',[(l,y,z),(r,y,z)],.023,12)
        collider('PeriodRail_'+tag+str(int(z*100)),(l+r)/2,y,z,r-l,.047,.047)
    steps=max(1,math.ceil((r-l)/1.37))
    for j in range(steps+1):
        x=l+(r-l)*j/steps
        box('Steel',x,y,WALK_Z+.017,.096,.088,.034,.004)
        tube('ExtRailMetal',[(x,y,WALK_Z+.025),(x,y,.932)],.024,12)
        collider('PeriodRailPost_'+tag+str(j),x,y,(WALK_Z+.932)/2,.049,.049,.932-WALK_Z)

# Reference-exact neighboring fascia sign names and subtitles, handmade
# extruded type, no extracted pixels. Mounted on the real existing parapet.
FONT_SERIF=bpy.data.fonts.load(r'C:\Windows\Fonts\times.ttf')
FONT_BOLD=bpy.data.fonts.load(r'C:\Windows\Fonts\timesbd.ttf')
def text_on_sign(txt,x,y,z,h,mat,maxw,font):
    cr=bpy.data.curves.new('PeriodSignType','FONT')
    cr.body=txt;cr.font=font;cr.size=h;cr.align_x='CENTER';cr.align_y='CENTER';cr.extrude=.0009;cr.resolution_u=4
    o=bpy.data.objects.new('PeriodSignType',cr);cols[stage].objects.link(o)
    o.matrix_world=Matrix.Translation((x,y,z))@Euler((pi/2,0,0)).to_matrix().to_4x4()
    o.data.materials.append(mats[mat]);bpy.context.view_layer.update()
    if o.dimensions.x>maxw:o.scale*=maxw/o.dimensions.x
    bpy.context.view_layer.update()
    deps=bpy.context.evaluated_depsgraph_get();mesh=bpy.data.meshes.new_from_object(o.evaluated_get(deps))
    geo(mat,[o.matrix_world@v.co for v in mesh.vertices],[tuple(p.vertices) for p in mesh.polygons])
    bpy.data.objects.remove(o,do_unlink=True);bpy.data.meshes.remove(mesh)
def signboard(n,x,z,w,h,body='ExtSignIvory'):
    grp(n)
    # Body backside touches front fascia (y approx -5.50); lettering and
    # face on a proud surface. Four supported recessed fasteners.
    box('ExtRailMetal',x,-5.544,z,w+.055,.087,h+.055,.006)
    box(body,x,-5.596,z,w,.040,h,.002)
    for a,b in [(-1,-1),(-1,1),(1,-1),(1,1)]:
        bx=x+a*(w*.5-.045);bz=z+b*(h*.5-.040)
        tube('Iron',[(bx,-5.616,bz),(bx,-5.624,bz)],.012,8)
    return -5.622
Y=signboard('Neighbor_MayHong',12.15,4.62,3.58,.63)
text_on_sign('May',11.35,Y,4.735,.58,'ExtSignRed',1.44,FONT_SERIF)
text_on_sign('Hong',12.94,Y,4.735,.58,'ExtSignRed',1.50,FONT_SERIF)
text_on_sign('Vietnamese Restaurant',12.15,Y,4.43,.265,'ExtSignRed',3.31,FONT_SERIF)
# Tiny ornamental plant crest between words, shape inferred from visible dark
# botanical emblem; not a copied raster logo.
for a in (-2,-1,0,1,2):
    cx=12.10+a*.033
    tube('ExtSignGreen',[(12.10,Y-.002,4.62),(cx,Y-.002,4.79+abs(a)*-.025)],.010,6)
    leafblade('ExtSignGreen',(cx,Y-.006,4.73),(cx+a*.025,Y-.007,4.78),.016)
Y=signboard('Neighbor_ForLease',-12.31,4.64,3.65,.53)
text_on_sign('FOR LEASE',-12.31,Y,4.66,.48,'ExtSignRed',3.12,FONT_BOLD)
signboard('Neighbor_VacantBlankWest',-16.85,4.62,.86,.61)
signboard('Neighbor_VacantBlankEast',-7.31,4.63,1.55,.59)
Y=signboard('Neighbor_71Tattoo',17.02,4.64,1.78,.62)
text_on_sign('71',17.02,Y,4.77,.41,'ExtSignGreen',1.18,FONT_BOLD)
text_on_sign('TATTOO',17.02,Y,4.46,.32,'ExtSignRed',1.55,FONT_BOLD)
move()

# S4E01 Box Cutter confirms granular service yard; existing architecture has
# mounted rear electrical panels/conduit and doors. No duplicate meter bank.
# Distinct bins at screen-left/backwall, low timber fence and railed access
# platform on screen-right. Bounds confined to existing expanded apron.
grp('Service_TrackWear')
for xx in (5.8,8.0,14.5,16.7):
    points=[(xx+.16*sin(j*.47),10.18+j*.59) for j in range(14)]
    stroke('ExtServiceTrack',points,.32,GRADE+.0015)
grp('Detail_ServiceAggregate')
rr=random.Random(968118)
for j in range(700):
    x=rr.uniform(-20.75,20.75);y=rr.uniform(9.90,18.42)
    rad=rr.uniform(.022,.055)
    rock('ExtBoulderWarm' if j%4 else 'ExtBoulder',x,y,GRADE,rad,rad*.81,rad*.35,100000+j)
# Blue rectangular commercial wheeled bin alongside wall, visual screening and
# slope profile distinct from dark lidded refuse container at alley edge.
grp('Service_BlueReceptacle')
x,y=7.13,10.15
box('ExtBinBlue',x,y,GRADE+.55,1.26,.79,.96,.045)
for fx in [-.42,.42]:
    for fy in [-.25,.25]:
        tube('Rubber',[(x+fx-.05,y+fy,GRADE+.092),(x+fx+.05,y+fy,GRADE+.092)],.090,16)
for fx in [-.47,.47]:
    box('ExtBinBlue',x+fx,y-.423,GRADE+.52,.16,.075,.75,.012)
box('ExtBinBlue',x,y,GRADE+1.065,1.35,.86,.10,.018)
for fx in [-.43,.43]:
    tube('Iron',[(x+fx,y-.21,GRADE+1.10),(x+fx,y+.18,GRADE+1.10)],.023,8)
collider('ServiceBlueReceptacle',x,y,GRADE+.55,1.31,.84,1.10)
grp('Service_AlleyRefuse')
x,y=17.36,13.76
box('ExtRefuse',x,y,GRADE+.60,.89,.75,1.04,.031)
box('Rubber',x,y,GRADE+1.17,.98,.85,.11,.015)
for sx in [-.36,.36]:
    for sy in [-.26,.26]:
        tube('Rubber',[(x+sx-.041,y+sy,GRADE+.093),(x+sx+.041,y+sy,GRADE+.093)],.09,12)
for sx in [-.24,.24]:
    tube('Iron',[(x+sx,y+.17,GRADE+1.21),(x+sx,y+.31,GRADE+1.21)],.024,8)
collider('ServiceAlleyRefuse',x,y,GRADE+.60,.94,.81,1.20)
# Low weathered boundary fence on the far left of filmed rear shot. Keep the
# 2.9m side road open and fence strictly behind the building.
grp('Service_LeftTimberFence')
x=20.58;ya=12.02;yb=18.45
for j in range(5):
    y=ya+(yb-ya)*j/4
    box('ExtFenceWood',x,y,GRADE+.54,.135,.13,1.08,.009)
for zz in (.28,.72):
    box('ExtFenceWood',x,((ya+yb)/2),GRADE+zz,.073,yb-ya,.13,.009)
for j in range(53):
    y=ya+.06+(yb-ya-.12)*j/52
    box('ExtFenceWood' if j%3 else 'Woodline',x-.065,y,GRADE+.46,.056,.117,.92+.024*sin(j*.73),.004)
collider('ServiceTimberFence',x-.035,(ya+yb)/2,GRADE+.49,.18,yb-ya,1.02)
# Small independent service deck placed adjacent to (not across) the existing
# western rear entry, with stairs descending to clear rear apron. Grounded
# concrete deck/steps and actual slim rail components, not floating mesh.
grp('Service_RailedPlatform')
px0,px1=-16.28,-14.16;py0,py1=9.50,10.65;deck=.39
box('Concrete',(px0+px1)/2,(py0+py1)/2,(GRADE+deck)/2,px1-px0,py1-py0,deck-GRADE,.009)
collider('ServiceDeck',(px0+px1)/2,(py0+py1)/2,(GRADE+deck)/2,px1-px0,py1-py0,deck-GRADE)
for j in range(3):
    a=px1+j*.29;b=a+.29;top=deck-(j+1)*(deck-GRADE)/4
    box('Concrete',(a+b)/2,(py0+py1)/2,(GRADE+top)/2,b-a,py1-py0,top-GRADE,.008)
    collider('ServiceDeckStep'+str(j),(a+b)/2,(py0+py1)/2,(GRADE+top)/2,b-a,py1-py0,top-GRADE)
for y in (py1-.06,):
    for zz in (.47,.91):
        tube('Iron',[(px0+.065,y,deck+zz),(px1-.04,y,deck+zz),(px1+.78,y,GRADE+zz+.107)],.025,10)
    for x,z in [(px0+.065,deck),(-15.27,deck),(px1-.04,deck),(px1+.78,GRADE+.107)]:
        tube('Iron',[(x,y,z),(x,y,z+.94)],.026,10)
        collider('ServiceDeckRailPost'+str(round(x*100)),x,y,z+.47,.056,.056,.94)
    collider('ServiceDeckRailLong',(px0+px1)/2,y,deck+.91,px1-px0-.12,.056,.056)
for zz in (.47,.91):
    tube('Iron',[(px0+.065,py0+.03,deck+zz),(px0+.065,py1-.06,deck+zz)],.025,10)
    collider('ServiceDeckRailReturn'+str(round(zz*100)),px0+.065,(py0+py1)/2,deck+zz,.056,py1-py0-.10,.056)
move()
