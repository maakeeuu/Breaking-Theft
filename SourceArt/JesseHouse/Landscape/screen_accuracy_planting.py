"""S3E2/S3E6 exterior vegetation pass; executed in author_landscape namespace.
No external mesh/image is used. Each major plant has a separate authored shape
and named rooted location. Rear-yard geometry remains the earlier conservative
reconstruction, because available scene frames do not establish its details.
"""
# Preserve the previous rear tree, rear plants and random stream. Replace only
# front vegetation whose silhouette/placement is visible in the period frames.
front_shrubs={'FrontLowRose','TowerRose','FrontRight','WestEvergreen','GateFig','WindowLeft'}
front_beds={'FrontTree','WestPorch','Tower','GardenGate','EastTree','WestWindow'}
front_trees={'MainCottonwood','StreetTree'}
for key in list(geo_data):
    n=key[1]
    if n=='Lawn_Grass_Tufts' or any(n==prefix+x for x in front_shrubs for prefix in ('ShrubStems_','ShrubLeaves_','RosePetals_','RoseCenters_')) or any(n==prefix+x for x in front_beds for prefix in ('Bed_','BedEdge_')) or any(n==prefix+x for x in front_trees for prefix in ('TreeTrunk_','TreeRoots_','TreeBoughs_','TreeTwigs_','TreeCanopy_','TreeNearLeaves_','COL_TreeTrunk_')):
        del geo_data[key]
previous_rng=rng;rng=random.Random(3230206)
stage='04_Planting_and_Ivy'

# Planting beds are irregular natural soil boundaries, not matching circular
# decorative stone necklaces. A few uneven rocks reflect the photographed bed.
def organic_bed(name,x,y,rx,ry,stones=0):
    vv=[(x,y,z_g(x,y)+.015)];angles=[]
    n=29
    for i in range(n):
        a=i*math.tau/n;r=1+rng.uniform(-.13,.13)+.07*sin(3*a+.3)
        X=x+rx*r*cos(a);Y=y+ry*r*sin(a)
        if not ground_allowed(X,Y):X=x+.88*(X-x);Y=y+.88*(Y-y)
        vv.append((X,Y,z_g(X,Y)+.010));angles.append(a)
    geom('ScreenBed_'+name,'JHL_Soil',vv,[(0,i+1,(i+1)%n+1) for i in range(n)])
    positions=rng.sample(range(n),min(stones,n)) if stones else []
    for i in positions:
        X,Y,Z=vv[i+1]
        if ground_allowed(X,Y) and not near_path(X,Y,.14):
            rock('ScreenBedStone_'+name,rng.choice(['JHL_RubbleA','JHL_RubbleB','JHL_RubbleC']),(X,Y,Z+.018),rng.uniform(.09,.20),rng.uniform(.07,.145),rng.uniform(.045,.09))
organic_bed('EntryShrub',-6.64,-4.13,1.30,.78,15)
organic_bed('MainCottonwood',.66,-4.78,1.15,.72,8)
organic_bed('FrontPier',-3.66,-3.69,.55,.42,6)
organic_bed('TowerFoundation',4.72,-4.05,1.14,.36,9)
organic_bed('GateShrub',7.23,-3.99,.69,.34,4)
organic_bed('WestWindow',-6.76,2.14,.59,.91,8)
organic_bed('EastTreeRoot',8.39,-7.12,.34,.30,0)

# Actual connected stems -> boughs -> twigs -> alpha-leaf sprigs. Cluster
# bases are at branch tips, not unsupported leaf cards dispersed through air.
def rnd_dir(a,lo=-.22,hi=.95):
    return Vector((cos(a),sin(a),rng.uniform(lo,hi))).normalized()
def dense_shrub(name,x,y,h,rx,ry,count,flower=False,typ='rounded',min_y=None,max_y=None):
    c=Vector((x,y,z_g(x,y)-.015));tips=[]
    def valid(p,pad=0):
        return (min_y is None or p.y-pad>=min_y) and (max_y is None or p.y+pad<=max_y)
    for j in range(count):
        a=j*2.399963+rng.uniform(-.22,.22);rad=rng.uniform(.53,.96)
        zz=rng.uniform(.53,.91)
        if typ=='low_spread':zz=rng.uniform(.36,.78)
        top=c+Vector((rx*cos(a)*rad,ry*sin(a)*rad,h*zz))
        knee=c.lerp(top,.51)+Vector((.025*cos(a),.02*sin(a),h*.15))
        base_r=.045 if h>2 else .025
        if not valid(top,.03):continue
        tube('ScreenShrubWood_'+name,'JHL_Bark',[c,knee,top],[base_r,base_r*.60,.012],7,.07)
        secondary=5 if h>1.5 else 3
        for k in range(secondary):
            aa=a+rng.uniform(-1.6,1.6);scale=rng.uniform(.14,.37)
            b=top.lerp(knee,rng.uniform(.0,.45))
            end=b+Vector((rx*cos(aa)*scale,ry*sin(aa)*scale,h*rng.uniform(.035,.22)))
            if not valid(end,.12):continue
            tube('ScreenShrubWood_'+name,'JHL_Bark',[b,b.lerp(end,.48),end],[base_r*.31,.012,.004],6,.04)
            for i in range(5 if h>1.4 else 4):
                d=rnd_dir(aa+rng.uniform(-2.2,2.2),-.45,.85)
                ln=rng.uniform(.20,.39) if h>1.4 else rng.uniform(.12,.25)
                p=end.copy();rng.uniform(.025,.12)
                if not valid(p,.33*ln) or not valid(p+d*ln,.28*ln):continue
                rng.random() # retain independent subsequent plant layout stream
                cluster('ScreenShrubCanopy_'+name,p,d,ln,ln*rng.uniform(.68,.95),rng.randrange(4))
                if i%2==0:
                    leaf('Detail_ScreenShrubNear_'+name,p+d*ln*.60,Vector((rng.uniform(-1,1),rng.uniform(-1,1),rng.uniform(.3,1))),rng.uniform(.055,.105),rng.uniform(.04,.07),'JHL_ShrubLeaf',rng.uniform(0,math.tau))
                tips.append(p+d*ln*.66)
    if flower:
        for p in tips[::max(3,len(tips)//20)]:
            for j in range(5):
                a=j*math.tau/5
                leaf('ScreenRose_'+name,p+Vector((.026*cos(a),.026*sin(a),.016)),Vector((0,.1,1)),.047,.042,'JHL_RosePetal',a)
            rock('ScreenRoseCentre_'+name,'JHL_FlowerCenter',(p.x,p.y,p.z+.022),.015,.015,.008)

# Round clipped broadleaf by the left entrance arch, specifically visible in
# S3E2 00:07:08 and S3E6 00:30:37. Other named clusters from the same scene.
dense_shrub('EntryBroadleaf',-6.64,-4.13,2.98,1.29,.89,32,False,max_y=-3.18)
dense_shrub('EntryRoseLow',-6.01,-4.52,.64,.77,.48,10,True,max_y=-3.16)
dense_shrub('MainTreeFoundation',1.50,-3.92,.94,.75,.49,12,False,max_y=-3.13)
dense_shrub('TowerRoseFoundation',4.49,-4.02,.76,.98,.40,11,True,max_y=-3.51)
dense_shrub('GateOutsideLow',7.24,-3.98,.60,.59,.33,9,False,max_y=-3.63)
dense_shrub('WestArchedWindowRose',-6.77,2.14,.80,.52,.86,13,True)
# Photographed shrub behind the west section of courtyard wall. Its stem is
# inside the court and crown peeks over the wall, not blocking the iron gate.
dense_shrub('CourtyardRounded',7.93,-2.61,2.56,.86,.61,25,False,min_y=-3.55)

# Small upright conifer seen rising immediately right of the courtyard gate.
# Visual analog only; reference does not establish exact species. Cedar-like
# fine sprays rather than the broadleaf atlas used by the cottonwoods.
cx,cy=11.15,-1.46;cz=z_g(cx,cy)-.02;cc=Vector((cx,cy,cz));H=4.60
tr=[cc+Vector((.015*sin(i*.7),.018*cos(i*.6),H*i/10)) for i in range(11)]
tube('ScreenConiferStem','JHL_Bark',tr,[.12*(1-i/11)**.9+.008 for i in range(11)],12,.075)
col('ScreenConiferStem',(cx,cy,cz+1.10),.19,.18,2.20)
for i in range(11):
    f=.33+i*.057;z=cz+H*f;root=Vector((cx,cy,z));radius=.72*(1-(f-.33)*1.32)
    for j in range(5):
        a=j*math.tau/5+i*2.39996+rng.uniform(-.24,.24)
        end=root+Vector((radius*cos(a),radius*sin(a),rng.uniform(.02,.23)))
        if end.x>11.90:continue
        middle=root.lerp(end,.56)+Vector((0,0,.07));tube('ScreenConiferWood','JHL_Bark',[root,middle,end],[.027,.014,.003],6,.035)
        for k in range(5):
            p=middle.lerp(end,k/5);b=a+rng.uniform(-.8,.8)
            d=rnd_dir(b,.10,1.1);q=p+d*rng.uniform(.12,.27)
            if q.x>11.90:continue
            tube('ScreenConiferWood','JHL_Bark',[p,q],[.006,.002],5,0.)
            for v in range(5):
                t=p.lerp(q,v/6);ang=b+(-1 if v%2 else 1)*rng.uniform(.48,1.05);ln=rng.uniform(.07,.14)
                delta=Vector((cos(ang)*ln,sin(ang)*ln,.045));w=Vector((-sin(ang)*.014,cos(ang)*.014,.005))
                vv=[tuple(t-w),tuple(t+w),tuple(t+delta),tuple(t+delta*.45+Vector((0,0,.016)))]
                geom('ScreenConiferSprays','JHL_ConiferLeaf',vv,[(0,1,3),(1,2,3),(2,0,3)],[(0,0),(1,0),(.5,1),(.5,.4)])

# Strengthen the evidenced window-side vines by adding attached trails and
# denser leaves exactly along the masonry border, without veiling the panes.
for side,Y in enumerate((1.03,3.15)):
    for k in range(3):
        pts=[(-6.255,Y+(k-1)*.075,.23),(-6.26,Y+(k-1)*.075,1.08),(-6.25,Y+(k-1)*.055,1.90),(-6.25,Y+(k-1)*.040,2.50)]
        ivy_path('ScreenWindowTrail%d%d'%(side,k),pts,(-1,0,0),85,.065)
for k in range(2):
    pts=[(-6.255,2.10+(1.04+k*.035)*cos(i*pi/20),2.55+(1.04+k*.035)*sin(i*pi/20)) for i in range(21)]
    ivy_path('ScreenWindowArch%d'%k,pts,(-1,0,0),120,.064)

# The S3E2 father scene shows terracotta flower pots on the porch between
# arches; no temporary sale sign or vehicle is baked into the world.
def porch_pot(name,x,y,rad,h,flower_mat,plant_h):
    floor=.32;N=24;profile=[(.01,rad*.62),(.055,rad*.67),(h-.025,rad),(h,rad*1.04),(h,rad*.87),(h-.045,rad*.80),(.10,rad*.52)]
    verts=[]
    for z,r in profile:
        for j in range(N):
            a=j*math.tau/N;verts.append((x+r*cos(a),y+r*sin(a),floor+z))
    faces=[]
    for k in range(len(profile)-1):
        for j in range(N):faces.append((k*N+j,k*N+(j+1)%N,(k+1)*N+(j+1)%N,(k+1)*N+j))
    faces.extend((tuple(reversed(range(N))),tuple((len(profile)-1)*N+j for j in range(N))))
    geom('ScreenPot_'+name,'JH_RoofTile',verts,faces, smooth=True)
    r=rad*.81;z=floor+h-.055
    gv=[(x,y,z)]+[(x+r*cos(j*math.tau/N),y+r*sin(j*math.tau/N),z) for j in range(N)]
    geom('ScreenPotSoil_'+name,'JHL_Soil',gv,[(0,j+1,(j+1)%N+1) for j in range(N)])
    c=Vector((x,y,z));col('ScreenPorchPot_'+name,(x,y,floor+h*.50),rad*1.65,rad*1.65,h)
    for i in range(19):
        a=i*2.39996;rngrad=rng.uniform(.04,rad*.92);tip=c+Vector((rngrad*cos(a),rngrad*sin(a),plant_h*rng.uniform(.58,1.0)))
        tube('ScreenPotStems_'+name,'JHL_Bark',[c,c.lerp(tip,.55),tip],[.007,.005,.003],5,.035)
        for k in range(3):
            ang=a+k*2.1;mid=c.lerp(tip,.38+k*.18)+Vector((.045*cos(ang),.045*sin(ang),.015));leaf('ScreenPotLeaves_'+name,mid,rnd_dir(ang,.2,1),.115,.063,'JHL_IvyLeaf',ang)
        for j in range(5):
            ang=j*math.tau/5;leaf('ScreenPotFlowers_'+name,tip+Vector((.027*cos(ang),.027*sin(ang),.013)),(0,0,1),.047,.039,flower_mat,ang)
porch_pot('YellowMums',-3.63,-2.48,.19,.33,'JHL_FlowerCenter',.25)
porch_pot('TerracottaBloom',-1.10,-2.47,.16,.31,'JHL_RosePetal',.31)
porch_pot('RedBloom',1.81,-2.43,.17,.34,'JHL_RosePetal',.29)

# Three individually authored period deciduous trunks, with the original
# existing safety-pruned back-yard tree left untouched. Geometry is tapered
# and irregular rather than identical radial-fan trees.
stage='03_Trees_and_Lawn'
def bark_tube(name,points,radii,sides=28,detail=3):
    pts=[];rr=[]
    for i in range(len(points)-1):
        p0=points[max(0,i-1)];p1=points[i];p2=points[i+1];p3=points[min(len(points)-1,i+2)]
        for k in range(detail):
            t=k/detail;v=.5*((2*p1)+(-p0+p2)*t+(2*p0-5*p1+4*p2-p3)*t*t+(-p0+3*p1-3*p2+p3)*t*t*t)
            pts.append(v);rr.append(radii[i]*(1-t)+radii[i+1]*t)
    pts.append(points[-1]);rr.append(radii[-1]);offset=rng.uniform(0,math.tau);jitter=[rng.uniform(-.085,.085) for _ in range(sides)]
    vs=[];uv=[];d=0.;last_a=None
    for i,p in enumerate(pts):
        if i:d+=(p-pts[i-1]).length
        tangent=(pts[min(i+1,len(pts)-1)]-pts[max(i-1,0)]).normalized()
        a=tangent.cross(Vector((1,0,0)))
        if a.length<.16:a=tangent.cross(Vector((0,1,0)))
        a.normalize()
        if last_a is not None and a.dot(last_a)<0:a=-a
        last_a=a;b=tangent.cross(a).normalized()
        for j in range(sides+1):
            th=offset+math.tau*(j%sides)/sides
            rad=rr[i]*(1+jitter[j%sides]+.057*sin(5*th+.16*i)+.038*sin(11*th+.29*i)+.032*sin(.61*i+th*2))
            vs.append(tuple(p+rad*(a*cos(th)+b*sin(th))));uv.append((j/sides*math.tau*max(.025,rr[i])*.5,d*.5))
    fs=[];S=sides+1
    for i in range(len(pts)-1):
        for j in range(sides):fs.append((i*S+j,i*S+j+1,(i+1)*S+j+1,(i+1)*S+j))
    fs.extend((tuple(reversed(range(sides))),tuple((len(pts)-1)*S+j for j in range(sides))))
    return geom(name,'JHL_Bark',vs,fs,uv,True)

def leaf_clear(p,margin=.15):
    x,y,z=p
    if not(-13.50+margin<=x<=23.50-margin and -12.06+margin<=y<=15.0-margin and z+margin<=13.92):return False
    if y>-3.50-margin and -6.39-margin<x<2.38+margin and z<4.88+margin:return False
    if y>-3.57-margin and 2.03-margin<x<7.03+margin and z<7.86+margin:return False
    if y>-3.48-margin and 11.74-margin<x<18.56+margin and z<4.10+margin:return False
    return True

def plant_tree(tag,x,y,z,stem,arms,crown,base,card=.72,root_y_limit=None):
    c=Vector((x,y,z));tr=[c+Vector(v[:3]) for v in stem];rads=[v[3] for v in stem]
    bark_tube('TreeTrunk_'+tag,tr,rads,34 if base>.4 else 28,3)
    # Genuine asymmetric buttress root geometry, all ends planted.
    for j in range(9):
        a=j*math.tau/9+rng.uniform(-.19,.19);r=base*rng.uniform(1.45,2.0)
        end=c+Vector((r*cos(a),r*sin(a),.012))
        if root_y_limit and not(root_y_limit[0]<=end.y<=root_y_limit[1]):continue
        end.z=(.012 if root_y_limit else z_g(end.x,end.y))-.018
        b=c+Vector((cos(a)*r*.48,sin(a)*r*.48,.105))
        bark_tube('TreeRoots_'+tag,[c+Vector((0,0,.28)),b,end],[base*.36,base*.18,.020],12,2)
    # A single inscribed physical box through the lower straight trunk, not a
    # canopy-sized blocker. Walk around through the original or bypass route.
    col('TreeTrunk_'+tag,(x,y,z+1.13),base*1.65,base*1.64,2.40,.08)
    leaf_tips=[]
    for arm_i,(root_idx,coords) in enumerate(arms):
        pp=[tr[root_idx]]+[c+Vector(v[:3]) for v in coords];r=[rads[root_idx]*.71]+[v[3] for v in coords]
        bark_tube('TreeBoughs_'+tag,pp,r,20 if base>.4 else 16,2)
        az=math.atan2(pp[-1].y-x,pp[-1].x-x)
        for j in range(1,len(pp)):
            for q in range(4):
                root=pp[j-1].lerp(pp[j],rng.uniform(.48,.97));a=az+rng.uniform(-1.55,1.55)
                ln=crown*rng.uniform(.16,.29);d=rnd_dir(a,.15,1.25);tip=root+d*ln
                if not all(leaf_clear(root.lerp(tip,t),.12) for t in (0,.5,1)):continue
                mid=root.lerp(tip,.50)+Vector((0,0,ln*.12));rr=max(.014,r[min(j,len(r)-1)]*.35)
                tube('Detail_TreeTwigs_'+tag,'JHL_Bark',[root,mid,tip],[rr,rr*.48,.006],8,.045)
                for k in range(5):
                    b=a+rng.uniform(-1.6,1.6);d2=rnd_dir(b,-.10,.85);bt=mid.lerp(tip,rng.uniform(.45,1.0))
                    leaf_tip=bt+d2*rng.uniform(.28,.65)
                    if not leaf_clear(leaf_tip,.22):continue
                    tube('Detail_TreeTwigs_'+tag,'JHL_Bark',[bt,leaf_tip],[.012,.003],6,.018)
                    leaf_tips.append((leaf_tip,d2))
    # The upper crown attaches to the actual tapered trunk near its varying
    # terminal fork, not a free-standing foliage sphere.
    for j in range(21):
        a=j*2.39996+rng.uniform(-.2,.2);root=tr[-2].lerp(tr[-1],rng.uniform(.05,.70));d=rnd_dir(a,.15,.8);tip=root+d*crown*rng.uniform(.18,.37)
        if not leaf_clear(tip,.30):continue
        tube('Detail_TreeTwigs_'+tag,'JHL_Bark',[root,root.lerp(tip,.56),tip],[.039,.021,.005],7,.035)
        leaf_tips.append((tip,d))
    for tip,d0 in leaf_tips:
        for k in range(8 if base>.4 else 7):
            a=rng.uniform(0,math.tau);d=rnd_dir(a,-.52,.73);ln=card*rng.uniform(.60,1.27)
            p=tip.copy();rng.uniform(.025,.15)
            if not leaf_clear(p,ln*.42) or not leaf_clear(p+d*ln,ln*.40):continue
            rng.random() # retain independent subsequent branch layout stream
            cluster('TreeCanopy_'+tag,p,d,ln,ln*rng.uniform(.62,.85),rng.randrange(4))
            if k%4==0:
                leaf('Detail_TreeNearLeaves_'+tag,p+d*ln*.6,Vector((rng.uniform(-1,1),rng.uniform(-1,1),rng.uniform(.3,1))),rng.uniform(.085,.14),rng.uniform(.07,.10),'JHL_IvyLeaf',rng.uniform(0,math.tau))
    print('SCREEN_TREE',tag,'leaf stem terminals',len(leaf_tips))

# Hero trunk: S3E2 shows broad single deeply fissured lower trunk and tall
# offset forks above eaves, crown hanging over the right arch. The local base
# aligns with that arch as in the earlier architectural reconstruction.
main_stem=[(0,0,-.045,.56),(-.07,.04,.68,.49),(-.14,.10,2.05,.43),(-.17,.19,3.70,.39),(-.08,.24,5.00,.35),(.21,.33,6.42,.27),(.51,.29,7.88,.21),(.68,.45,9.43,.15),(.90,.38,10.96,.07),(1.05,.31,12.10,.018)]
main_arms=[(4,[(-.95,-.30,6.40,.23),(-2.12,-.63,7.52,.16),(-3.64,-.74,9.20,.06),(-4.42,-.45,10.27,.018)]),(5,[(-.64,1.07,7.70,.19),(-1.46,2.12,9.02,.13),(-2.40,3.22,10.64,.018)]),(4,[(.78,-1.14,6.41,.21),(1.84,-2.33,7.26,.14),(3.38,-3.10,8.48,.04),(4.34,-3.18,9.53,.014)]),(5,[(1.45,.37,7.86,.19),(2.65,.91,9.11,.12),(3.48,2.04,10.08,.03),(4.05,2.74,11.02,.014)]),(6,[(-.24,-1.10,8.45,.14),(-1.12,-2.17,9.75,.10),(-1.77,-3.42,10.88,.020)]),(6,[(1.12,-.60,9.35,.10),(2.14,-1.22,10.57,.055),(2.80,-1.80,11.42,.014)]),(7,[(-.45,.15,10.25,.10),(-1.34,.66,11.23,.055),(-2.36,1.11,12.14,.014)])]
plant_tree('MainCottonwood',.66,-4.78,z_g(.66,-4.78),main_stem,main_arms,4.35,.56,.78)
# Curb tree distinctly bent inland, seen from reverse entry in S3E2 and from
# across the road in S3E6. Root in the new soil cutout, canopy sweeps inland.
curb_stem=[(0,0,-.035,.39),(-.04,.10,.65,.34),(.02,.35,1.95,.31),(.28,.75,3.18,.27),(.53,1.38,4.22,.25),(1.01,2.20,5.16,.19),(1.54,2.75,6.04,.13),(1.91,3.03,7.48,.070),(2.40,3.34,8.94,.014)]
curb_arms=[(4,[(-.65,2.28,5.75,.13),(-1.46,3.40,6.51,.075),(-2.72,4.06,7.62,.016)]),(5,[(2.13,1.87,6.09,.12),(3.38,2.37,7.27,.064),(4.06,3.16,8.34,.013)]),(4,[(.18,.56,5.89,.12),(-.30,.14,7.23,.065),(-.98,.65,8.79,.015)]),(6,[(.63,3.70,7.31,.10),(.16,4.68,8.10,.057),(-.46,5.04,9.33,.012)]),(7,[(3.05,4.05,8.50,.048),(3.70,4.74,9.24,.013)])]
plant_tree('CurbLeaningTree',PIT_X,PIT_Y,.012,curb_stem,curb_arms,3.73,.39,.66,(-11.89,-10.65))
# Smaller tree toward garage/forecourt. Lighter and more open irregular crown
# than the huge central tree; not a repeated copy of its branching graph.
east_stem=[(0,0,-.04,.28),(-.035,.02,.56,.24),(.08,.14,1.65,.20),(.29,.30,2.80,.16),(.38,.47,4.12,.105),(.30,.58,5.63,.068),(.48,.68,7.33,.014)]
east_arms=[(3,[(-.59,.24,4.1,.11),(-1.25,.42,5.27,.065),(-2.10,.76,6.72,.013)]),(3,[(.98,-.53,4.06,.105),(1.93,-.93,5.18,.050),(2.46,-1.12,6.19,.012)]),(4,[(.22,1.44,5.14,.075),(-.12,2.27,6.34,.038),(-.20,2.70,7.24,.011)]),(4,[(1.44,.95,5.57,.065),(2.25,1.40,6.71,.036),(2.66,1.72,7.45,.011)]),(5,[(-.52,-.65,6.64,.047),(-1.04,-1.42,7.47,.011)])]
plant_tree('StreetTree',8.39,-7.12,z_g(8.39,-7.12),east_stem,east_arms,2.49,.28,.53)

# Low grass blades: subdued, short, no giant cone tufts or plants on paths.
# The unique lawn map provides continuous small turf variation underneath.
for i in range(3350):
    x=rng.uniform(XMIN+.18,XMAX-.18);y=rng.uniform(YMIN+1.40,YMAX-.17)
    if not ground_allowed(x,y) or near_path(x,y,.045) or point_in([(p[0],p[1]) for p in bypass],x,y):continue
    if (x-.66)**2+(y+4.78)**2<1.10 or (x-8.39)**2+(y+7.12)**2<.24 or ((x+6.64)/1.20)**2+((y+4.13)/.8)**2<1:continue
    if min(x-XMIN,XMAX-x)<1.22 and rng.random()<.70:continue
    z=z_g(x,y);a=rng.uniform(0,math.tau);height=rng.uniform(.019,.052)
    for j in range(3):
        a+=2.399963;dx=cos(a);dy=sin(a);w=rng.uniform(.004,.008)
        lean=rng.uniform(.008,.028)
        geom('Detail_Lawn_Grass_Tufts','JHL_GrassBlade' if j else rng.choice(['JHL_GrassBlade','JHL_GrassBladeLight']),[(x-dy*w,y+dx*w,z-.003),(x+dy*w,y-dx*w,z-.003),(x+dx*lean,y+dy*lean,z+height*rng.uniform(.70,1.08))],[(0,1,2)],[(0,0),(1,0),(.5,1)])
# Scattered small fallen cottonwood leaves seen on S3E6 lawns; not clutter.
for j in range(66):
    cx,cy=rng.choice(((.66,-4.78),(-2.85,-10.1)))
    x=cx+rng.uniform(-2.5,2.5);y=cy+rng.uniform(-2.3,2.3)
    if not(XMIN+.05<x<XMAX-.05 and YMIN+.05<y<YMAX-.05) or not ground_allowed(x,y) or near_path(x,y,.08) or point_in([(q[0],q[1]) for q in bypass],x,y):continue
    leaf('Detail_ScreenFallenLeaves',(x,y,z_g(x,y)+.004),(0,0,1),rng.uniform(.035,.065),rng.uniform(.021,.042),'JHL_GrassBladeLight',rng.uniform(0,math.tau))
rng=previous_rng
