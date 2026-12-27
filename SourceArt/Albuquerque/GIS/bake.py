"""Bake exact outlines and inferred finishes into metric cell buffers. No in-game GIS dependencies."""
import gzip, io, struct
from survey import *
import numpy as np
from scipy.ndimage import map_coordinates, gaussian_filter
from shapely.ops import nearest_points
from shapely.geometry.polygon import orient

dest=(root.parents[2]/'Albuquerque/Assets/World/Piermont/Resources' if config.production else config.path.parent/'Export')
dest.mkdir(exist_ok=True,parents=True)
buildings=read(out/'BuildingRegistry.json')
roads=read(out/'Roads.json')
canopy=read(out/'Canopy.json')
modules=[read(root.parent/'Modules'/name) for name in ('modules.json','modules_lod1.json')]
benchmark='--benchmark' in sys.argv
extent=300
home=sh.box(*cfg['protectedLot']) if 'protectedLot' in cfg else sh.Polygon()
axes=[sh.LineString(r['line']) for r in roads]
# The previous city spine begins outside the site. Keep the final 16 m in the transition band.
axes.extend(sh.LineString(a) for a in cfg['adapters'])
network=sh.union_all(axes)
# Closing rounds the inside corners at crossings without covering the opposite walk.
radius=cfg['streetWidth']/2
tar=network.buffer(radius+4.2,quad_segs=8,cap_style='flat').buffer(-4.2,quad_segs=8)
tar=sh.union_all([tar,network.buffer(radius,cap_style='flat')])
tar=tar.difference(home.buffer(.05)).intersection(sh.box(-extent,-extent,extent,extent))
walk=tar.buffer(cfg['walkWidth'],quad_segs=5).difference(home).intersection(sh.box(-extent,-extent,extent,extent))
ground=sh.box(-extent,-extent,extent,extent).difference(home)
cells=defaultdict(lambda:defaultdict(lambda:defaultdict(list)))
index=[]
evidence=read(out/'SiteEvidence.json')
# Ground intensity is evidence for contrasting paving, never a measured garage door.
from scipy.spatial import cKDTree
returns=np.array(evidence['returns'])
samples=cKDTree(returns[:,:2])
def reflectance(p):
    dist,idx=samples.query(p,k=5)
    return float(np.mean(returns[idx,2])) if dist[0]<2.3 else 0

drives=[sh.box(*cfg['entrance'])] if 'entrance' in cfg else []
footprints=sh.union_all([sh.Polygon(b['outline']) for b in buildings])
def load_grade():
    t=read(out/'Terrain.json')
    z0=np.array(t['z']).reshape(t['h'],t['w'])
    z,x=np.mgrid[-extent:extent+1,-extent:extent+1]
    h=map_coordinates(gaussian_filter(z0,1.9),[(N-x-t['n'])/t['step'],(E+z-t['e'])/t['step']],order=1)
    def ease(d):
        d=np.clip(d,0,1)
        return d*d*(3-2*d)
    # Backfill a shoulder to the unfinished old world. Never slope the existing plot or pool.
    edge=ease((extent-np.maximum(abs(z),abs(x)))/50)
    near=ease(np.maximum(abs(z-2)-20,abs(x-8)-17)/29) if cfg.get('reference')=='Piermont' else 1
    return (h-cfg['altitude'])*edge*near-.05*(1-edge)
grade=load_grade()
def height(x,z):
    a=x+extent;b=z+extent
    i=min(2*extent-1,max(0,int(a)));j=min(2*extent-1,max(0,int(b)))
    u=a-i;v=b-j
    return float((1-v)*(grade[j,i]*(1-u)+grade[j,i+1]*u)+v*(grade[j+1,i]*(1-u)+grade[j+1,i+1]*u))

def cell(x,z):
    return int(x//60),int(z//60)
def emit(group,mat,v):
    cells[key][group][mat].extend(v)
def tri(group,mat,a,b,c):
    emit(group,mat,(a,b,c))
def quad(group,mat,a,b,c,d):
    emit(group,mat,(a,b,c,a,c,d))
def at(p,h):
    return p[0],h,p[1]
def flat(g,fn,group,mat,down=False):
    for poly in sh.get_parts(g):
        if poly.geom_type!='Polygon' or poly.area<.00001:continue
        for t in sh.get_parts(sh.constrained_delaunay_triangles(poly)):
            p=list(t.exterior.coords)[:3]
            if bool(t.exterior.is_ccw)!=down:p.reverse()
            tri(group,mat,*(at(v,fn(*v)) for v in p))
def panel(group,mat,a,b,base,top):
    # CCW boundary in XZ. Exterior to the right of a -> b.
    quad(group,mat,at(a,base(*a)),at(a,top(*a)),at(b,top(*b)),at(b,base(*b)))
def shell(poly,lo,hi,mat,group='base',collide=False):
    poly=orient(poly,1)
    for a,b in zip(poly.exterior.coords, list(poly.exterior.coords)[1:]):
        panel(group,mat,a,b,lo,hi)
        if collide:panel('solid','solid',a,b,lo,hi)
    flat(poly,hi,group,mat)
    if collide:flat(poly,hi,'solid','solid')
def prism(x,z,w,d,y,h,mat,group='mid',collision=False):
    shell(sh.box(x-w/2,z-d/2,x+w/2,z+d/2),lambda *_:y,lambda *_:y+h,mat,group,collision)
def cylinder(a,b,r1,r2,mat,group='mid',steps=7):
    v=np.array(b)-a;v=v/np.linalg.norm(v)
    u=np.cross(v,[0,0,1] if abs(v[2])<.85 else [1,0,0]);u/=np.linalg.norm(u)
    w=np.cross(v,u)
    def ring(i):
        t=i*math.tau/steps
        d=math.cos(t)*u+math.sin(t)*w
        return a+d*r1,b+d*r2
    for i in range(steps):
        p,q=ring(i);s,t=ring(i+1)
        quad(group,mat,p,s,t,q)

def fit_facade(poly,front,rec,base,wall):
    # Derive orientation and usable spans from each edge, treating recesses independently.
    edges=[]
    for a,b in zip(poly.exterior.coords,list(poly.exterior.coords)[1:]):
        size=math.dist(a,b)
        if size<1.38:continue
        side=(np.array(b)-a)/size
        normal=np.array([side[1],-side[0]])
        c=(np.array(a)+b)*.5
        if poly.contains(sh.Point(c+normal*.45)):continue
        facing=float(normal@front)
        edges.append((facing,c,size,side,normal))
    if not edges:return
    facing=[e for e in edges if e[0]>.64]
    if not facing:facing=[max(edges,key=lambda v:v[0])]
    def draw(e,k,shift,sill):
        _,c,size,side,normal=e
        pos=c+side*shift
        for level,data in enumerate(modules):
            for m in data[k]:
                v=np.array(m['v'])
                xz=pos+v[:,0,None]*side-v[:,1,None]*normal
                xyz=np.column_stack((xz[:,0],v[:,2]+base+sill,xz[:,1]))
                # Blender (x, y, z) -> Unity (x, z, y) reverses handedness.
                pts=xyz[np.array(m['t']).reshape(-1,3)[:,::-1].ravel()]
                mat=m['mat']
                if k.startswith('garage') and mat in ('cream','stucco','trim'):mat=rec.get('garage',mat)
                emit('near' if level==0 else 'mid',mat,pts)
        return pos
    choices=[]
    if 100<rec['area']<560:
        for e in facing:
            _,c,length,right,normal=e
            if length<5.45:continue
            for sign in (-1,1):
                if rec.get('side',sign)!=sign:continue
                pos=c+right*(length/2-2.85)*sign
                road=np.array(nearest_points(sh.Point(pos),network)[1].coords[0])
                dist=math.dist(pos,road)
                if (road-pos)@normal<dist*.66 or dist<7.3 or dist>28:continue
                path=sh.LineString([pos+normal*.1,road])
                if path.intersection(footprints).length>.01:continue
                sample=np.linspace(pos+normal*.8,road+(pos-road)*6/dist,7)
                power=np.mean([reflectance(p) for p in sample])
                # Prefer projecting bays; the intensity signal disambiguates long unbroken spans.
                score=power-3.1*dist+min(5.,length)
                choices.append((score,e,sign,float(power)))
    garage=None
    if choices:
        score,garage,side,strength=max(choices,key=lambda item:item[0])
        result['driveReturn']=round(strength,1)
    else:
        side=1
    other=[e for e in facing if e is not garage and e[2]>1.65]
    door=max(other,key=lambda e:e[2]) if other else garage
    for e in edges:
        _,c,length,right,normal=e
        low=.26;high=length-.26
        if e is garage:
            offset=(length/2-2.85)*side
            pos=draw(e,'garage' if rec['roof'].get('kind')!='flat' else 'garageRibbed',offset,.01)
            road=np.array(nearest_points(sh.Point(pos),network)[1].coords[0])
            if (road-pos)@normal<2 or math.dist(pos,road)>28:
                continue
            paved=sh.Polygon([pos-right*2.52,pos+right*2.52,road+right*2.73,road-right*2.73]).difference(footprints)
            if paved.is_valid and paved.geom_type=='Polygon' and paved.area>4:
                drives.append(paved)
                result['driveway']=points(paved.exterior)
            if side==1:high=length-5.62
            else:low=5.62
        if e is door and high-low>=1.32:
            shift=low+.64 if side==-1 else high-.64
            pos=draw(e,'entry',shift-length/2,.035)
            if side==-1:low+=1.46
            else:high-=1.46
            # Small landing at the door, then route to the walk or a driveway.
            pos=pos+normal*.01
            shell(sh.Polygon([pos-right*.78,pos+right*.78,pos+normal*1.03+right*.78,pos+normal*1.03-right*.78]),lambda *_:base-.16,lambda *_:base+.065,'pave','base',True)
            path=sh.LineString([pos,pos+normal*1.35])
            if garage is not None and result.get('driveway'):
                near=nearest_points(sh.Point(pos+normal*1.35),drives[-1])[1]
                path=sh.LineString([pos,pos+normal*1.35,near])
            drives.append(path.buffer(.55,cap_style='flat').difference(poly))
        # Window bays fit remaining spans, with narrower lights on short returns.
        span=high-low
        count=min(4,int((span+.8)/2.45))
        if span<1.78:count=0
        for j in range(count):
            tall=span/count<2.6
            draw(e,'windowTall' if tall else 'window',low+span*(j+.5)/count-length*.5,.68 if tall else .91)
    if garage is not None:
        result['garage']='inferred on projecting street elevation'
        _,c,length,right,normal=garage
        pos=c+right*(length/2-2.85)*side
        if rec['profile'] in ('NorthPine','OrlandoNW','SouthGable'):
            # Gable over the projecting bay, with fascia and a louvered vent.
            v=wall+.10
            centre=c+normal*.41
            span=length/2+.24
            ridge=base+v+1.12
            lo=at(centre-right*span,base+v)
            hi=at(centre+right*span,base+v)
            tip=at(centre,ridge)
            tri('base','buff' if rec['profile']=='SouthGable' else 'stucco',lo,tip,hi)
            for sign in (-1,1):
                a=centre+right*(span+.09)*sign
                b=centre+right*(span+.09)*sign-normal*3.25
                top=at(centre,ridge+.08)
                end=at(centre-normal*3.25,ridge+.08)
                outer=at(a,base+v+.065)
                inner=at(b,base+v+.065)
                panel('base','cream',a if sign<0 else centre,centre if sign<0 else a,
                      lambda x,z:ridge-.07-abs((np.array([x,z])-centre)@right)*1.12/span,
                      lambda x,z:ridge+.08-abs((np.array([x,z])-centre)@right)*1.12/span)
                quad('base',rec.get('shingle','brown'),*( [outer,inner,end,top] if sign<0 else [top,end,inner,outer] ))
            draw((1,centre,length,right,normal),'vent',0,v+.25)

def building(rec):
    global key,result
    poly=orient(sh.Polygon(rec['outline']),1)
    x,z=rec['at'];key=cell(x,z)
    result=dict(id=rec['id'],cell=key,profile=rec['profile'],at=[x,z])
    index.append(result)
    if rec['profile'].startswith('Walter'):return
    ridge=rec['roof']
    kind=rec.get('kind',ridge.get('kind','unknown'))
    shape=kind if kind!='unknown' else ('flat' if rec['area']>430 else 'gable')
    d=np.array(nearest_points(poly.centroid,network)[1].coords[0])-[x,z]
    front=d/max(.01,np.linalg.norm(d))
    if rec['id'] in ['754732313','683022168']:front=np.array([0,1.])
    if rec['id'] in ['203989792','203989793']:front=np.array([0,-1.])
    result.update(facing=front.round(4).tolist(),roofStatus=kind)
    elevations=[height(*a) for a in poly.exterior.coords]
    base=max(elevations) if max(elevations)-min(elevations)<.22 else height(x,z)
    wall=max(2.58,min(7.5,ridge.get('eave',2.8)))
    y=base+wall
    rise=max(.58,min(2.6,ridge.get('ridge',4.13)-ridge.get('eave',2.8)))
    axis=ridge.get('axis')
    along=np.array([-axis[1],axis[0]]) if axis else np.array([-front[1],front[0]])
    across=np.array([-along[1],along[0]])
    coords=np.array(poly.exterior.coords)
    def middle(direction):
        v=coords@direction
        return (max(v)+min(v))/2,(max(v)-min(v))/2
    mid,rad=middle(across);long,half=middle(along)
    # Apply the transverse displacement measured by the LiDAR fit. The
    # sloping end of a hip meets the ridge at length minus roof radius.
    mid+=ridge.get('offset',0)
    hip_run=max(0.,half-rad)
    def top(xx,zz):
        if shape=='flat':return y
        slope=abs(xx*across[0]+zz*across[1]-mid)/rad
        if shape=='hip':slope=max(slope,(abs(xx*along[0]+zz*along[1]-long)-hip_run)/rad)
        return y+rise*(1-slope)
    # Cut the full outline and walls on the ridge, preserving all returns.
    roof=poly.buffer(.35 if shape!='flat' else .115,join_style='mitre',mitre_limit=2)
    if roof.geom_type!='Polygon':roof=poly
    centre=across*mid+along*long
    seams=[sh.LineString([centre-along*120,centre+along*120])]
    if shape=='hip':
        for end in (-1,1):
            tip=centre+along*(end*hip_run)
            for d in (along+across,along-across):
                seams.append(sh.LineString([tip-d*120,tip+d*120]))
    def cut(g):
        import shapely.ops as ops
        pieces=[g]
        if shape!='flat':
            for seam in seams:
                pieces=[part for p in pieces for part in ops.split(p,seam).geoms if not part.is_empty]
        return pieces
    reflect=evidence['roofs'].get(rec['id'],{})
    finish=rec.get('material','sand' if shape=='flat' else ('buff' if rec['area']>260 else 'stucco'))
    covering=rec.get('shingle','clay' if shape=='flat' else 'shale' if reflect.get('median',80)<57 else 'brown' if reflect.get('median',80)<98 else 'cedar')
    result.update(roofReturn=reflect.get('median'),covering=covering,profile=rec['profile'],bay=shape+'-'+finish+'-'+covering)
    result.update(height=round(wall+(0 if shape=='flat' else rise),2),finish=finish)
    for a,b in zip(coords,coords[1:]):
        for seg in cut(sh.LineString([a,b])):
            p,q=seg.coords[0],seg.coords[-1]
            panel('base',finish,p,q,lambda *_:min(elevations)-.42,top)
            panel('solid','solid',p,q,lambda *_:min(elevations)-.42,top)
    for part in cut(roof):
        flat(part,lambda *v:top(*v)+.15,'base',covering)
        flat(part,top,'base','wood',True)
        flat(part,lambda *v:top(*v)+.15,'solid','solid')
    edge=orient(roof,1).exterior
    for a,b in zip(edge.coords,list(edge.coords)[1:]):
        for s in cut(sh.LineString([a,b])):
            panel('base','trim',s.coords[0],s.coords[-1],top,lambda *v:top(*v)+.15)
    # High-confidence isolated elevated returns on the roof. Equipment type remains inferred.
    for cx,cz,w,d,h in reflect.get('fixtures',[]):
        if rec['profile']!='Ranch' or not poly.contains(sh.Point(cx,cz)):continue
        support=top(cx,cz)
        prism(cx,cz,w,d,support-.19,h+.33,'metal','base')
        prism(cx,cz,w+.09,d+.09,support+h+.14,.06,'trim','base')
    if (not benchmark or rec['profile']!='Ranch') and rec['use']!='business':
        fit_facade(poly,front,rec,base,wall)
        if rec['profile']=='SouthGable':
            prism(x-1,z+2,1.18,1,top(x-1,z+2),.92,'metal','base')
            for j in range(5):prism(x-1,z+1.482,1,.05,top(x-1,z+2)+.32+j*.108,.042,'bronze','base')
            for off in (2,3.8):
                cylinder((x+off,y,z),(x+off,top(x+off,z)+.48,z),.1,.1,'metal','base')

def terrain():
    global key
    paved=sh.union_all(drives).intersection(ground).difference(tar)
    sidewalk=walk.difference(tar).difference(paved)
    lip=tar.buffer(.22).difference(tar).difference(paved).difference(home)
    sidewalk=sidewalk.difference(lip)
    soil=ground.difference(walk).difference(paved)
    # First half metre of an apron slopes to meet the lane. Split there to avoid
    # drawing a vertical curb all the way across driveway openings.
    apron=paved.intersection(tar.buffer(.54))
    # Splay the curb across the shoulders of the opening. Neither a vertical
    # step at the corner nor a slit between the ramp and the level walk.
    skirt=apron.buffer(.42,quad_segs=3).intersection(tar.buffer(.54)).intersection(walk).difference(tar).difference(apron)
    sidewalk=sidewalk.difference(skirt)
    lip=lip.difference(skirt)
    paved=paved.difference(apron)
    curb=tar.boundary.difference(apron.buffer(.001))
    def ramp(x,z):
        point=sh.Point(x,z)
        return height(x,z)-.095*max(0,1-tar.distance(point)/.54)*max(0,1-apron.distance(point)/.42)
    # Separate cut faces instead of overlaying coplanar pavement and yards.
    for name,g,bias in [('tar',tar,-.095),('gravel',soil,-.028),('concrete',sidewalk,0),('cream',lip,0),('pave',paved,0),('pave',apron,None),('concrete',skirt,None)]:
        sh.prepare(g)
        for i in range(-10,10):
            for j in range(-10,10):
                boundary=sh.box(i*30,j*30,i*30+30,j*30+30)
                if not g.intersects(boundary):continue
                key=cell(i*30+15,j*30+15)
                chunk=g.intersection(boundary)
                for a in range(0,30,10):
                    for b in range(0,30,10):
                        x=i*30+a;z=j*30+b
                        tile=sh.box(x,z,x+10,z+10)
                        if chunk.intersects(tile):
                            piece=sh.segmentize(chunk.intersection(tile),3.4)
                            if bias is None:
                                flat(piece,ramp,'ground',name)
                            else:
                                flat(piece,lambda x,z:height(x,z)+bias,'ground',name)
    corners=apron.buffer(.42,quad_segs=3)
    for boundary,bias,mat in [(curb.difference(corners),-.095,'concrete'),(curb.intersection(corners),-.095,'cream'),(soil.boundary,-.028,'pave')]:
        for ring in sh.get_parts(boundary):
            coords=list(sh.segmentize(ring,1.9).coords)
            for a,b in zip(coords,coords[1:]):
                key=cell(*a)
                panel('ground',mat,a,b,lambda x,z:height(x,z)+bias,ramp if mat=='cream' else height)
    # Control joints perpendicular to the street, restricted to walk surfaces.
    # Segments follow the same grade function as the surrounding concrete.
    sh.prepare(sidewalk)
    for axis in axes:
        for d in np.arange(1.1,axis.length-.2,1.52):
            mid=np.array(axis.interpolate(d).coords[0])
            along=mid-np.array(axis.interpolate(d-.1).coords[0])
            size=np.linalg.norm(along)
            if size<.01:continue
            along=along/size
            for sign in [-1,1]:
                n=np.array([-along[1],along[0]])*sign
                a,b=mid+n*(radius+.26),mid+n*(radius+cfg['walkWidth']-.04)
                if not sidewalk.contains(sh.LineString([a,b])):continue
                key=cell(*a)
                poly=sh.Polygon([a-along*.009,b-along*.009,b+along*.009,a+along*.009])
                flat(poly,lambda x,z:height(x,z)+.006,'near','joint')
    # Single matching lookup for tire grade and surface response (half-metre raster).
    z,x=np.mgrid[-extent:extent+.01:.5,-extent:extent+.01:.5]
    surface=np.where(sh.contains_xy(tar,x,z),1,np.where(sh.contains_xy(soil,x,z),0,2))
    road_grade=map_coordinates(grade,[(z+extent),(x+extent)],order=1)+np.choose(surface,[-.028,-.095,0.])
    apron_mask=sh.contains_xy(apron,x,z)
    road_grade[apron_mask]-=.095*np.clip(1-sh.distance(sh.points(x[apron_mask],z[apron_mask]),tar)/.54,0,1)
    shoulders=sh.contains_xy(skirt,x,z)
    road_grade[shoulders]=[ramp(u,v) for u,v in zip(x[shoulders],z[shoulders])]
    road_grade[(abs(z)==extent)|(abs(x)==extent)]=-.05
    return surface.astype('u1'),road_grade.astype('<f4')

import foliage
foliage.bind(globals())

def street_furniture():
    global key
    # Match the authored primary-limb bases to the actual tapered trunk in
    # WalterExterior/author_environment.py, without editing the shared FBX.
    key=cell(-.76,-10.56)
    for i in range(3,8):
        rise=1.92+i*.22
        x=np.interp(rise,[2.10,3.10,4.05],[.12,.16,.25])
        z=np.interp(rise,[2.10,3.10,4.05],[.03,.11,.22])
        width=.053-(i%3)*.008
        cylinder((x-.76,rise-.085,z-10.56),(-.70,rise-.012,-10.54),width+.014,width+.001,'twig','base',9)
    key=cell(14,-16)
    cylinder((14.095,-.08,-16.18),(14.095,6.6,-16.18),.107,.058,'metal','base',12)
    cylinder((14.095,-.08,-16.18),(14.095,6.6,-16.18),.106,.058,'solid','solid')
    for a,b in [((6.6,-16.18),(7.02,-16.56)),((7.02,-16.56),(7.26,-17.35)),((7.26,-17.35),(7.32,-18.54))]:
        cylinder((14.095,*a),(14.095,*b),.062,.062,'metal','base')
    prism(14.095,-18.58,.36,.78,7.23,.14,'metal','base')
    prism(14.095,-18.58,.26,.56,7.18,.06,'cream','base')
    # The stop facing Orlando is visible from the back in the episode.
    for x,z,angle in [(18.45,-31.2,0),(226.3,207.95,math.pi)]:
        key=cell(x,z);y=height(x,z)
        cylinder((x,y-.1,z),(x,y+2.6,z),.039,.039,'metal','base')
        cylinder((x,y-.1,z),(x,y+2.6,z),.039,.039,'solid','solid')
        for size,delta,m in [(.41,-.047,'cream'),(.382,-.055,'oxblood'),(.41,.042,'metal')]:
            center=(x,y+2.43,z+delta*math.cos(angle))
            def point(i):
                t=(i+.5)*math.pi/4
                return (x+size*math.cos(t),y+2.43+size*math.sin(t),center[2])
            for i in range(8):
                tri('base',m,center,point(i),point(i+1)) if center[2]>z else tri('base',m,center,point(i+1),point(i))
        # White raised lettering on the face.
        for j,glyph in enumerate(('111100111001111','111010010010010','111101101101111','111101111100100')):
            for i,bit in enumerate(glyph):
                if bit=='1':
                    dx=(4*j+i%3-7)*.038*math.cos(angle)
                    prism(x+dx,z-.062*math.cos(angle),.037,.005,y+2.49-.039*(i//3),.038,'cream','base')
    # Confirmed block wall and hedge along Orlando, interrupted at the corner lot gates.
    for x,segments in [(4.35,[(-57,-49),(-47,-43)]),(21.2,[(-55,-44)])]:
        key=cell(x,-48)
        for a,b in segments:
            for i in range(a,b):
                h=height(x,i)
                if x<10:
                    prism(x,i+.5,.18,1,h-.14,1.63,'sand','base',True)
                    prism(x,i+.5,.24,.99,h+1.49,.085,'cream','base')
                    if i%3==0:prism(x,i,.32,.32,h-.08,1.73,'stucco','base')
                else:
                    crown((x,h-.05,i+.4),.96,2.52,'sage','base',14)
                    crown((x,h+1.4,i+.4),.83,1.05,'leaf','base',9)
    # Framed gate on the north edge of Orlando. No fence is inferred from parcel lines.
    key=cell(4.35,-48)
    h=height(4.35,-48)-.1
    for i in range(13):
        t=i/12
        prism(4.35,-49+.1+t*1.8,.046,.039,h,1.43+.28*math.sin(math.pi*t),'bronze','base',True)
    for y in (.22,1.23):prism(4.38,-48,.052,1.92,h+y,.063,'bronze','base')
    for x,z in [(-16,-9.2),(-14.9,-8.7),(-14.1,-8.3),(-13.1,-7.9),(-10,-5.7),(-9,-5.8),(-8,-5.9),
                (25,-7.2),(26,-6.9),(1,-39),(-1,-39),(-3,-39),(-5,-38),(22.5,-8.5),(24,-8.8)]:
        key=cell(x,z)
        if footprints.distance(sh.Point(x,z))>.43 and not any(g.distance(sh.Point(x,z))<.55 for g in drives):
            crown((x,height(x,z)-.06,z),.94,1.02,'sage','base',12)
    for x,z in [(3.5,-45),(3.5,-46.5),(3.5,-48)]:
        key=cell(x,z)
        h=height(x,z)
        cylinder((x,h-.05,z),(x,h+4.9,z),.095,.035,'twig','base')
        cylinder((x,h-.05,z),(x,h+4.9,z),.095,.035,'solid','solid')
        for j in range(4):crown((x,h+.35+j*1.06,z),.87-.13*j,2.1,'pine','base',9)

def lowcover():
    global key
    aprons=sh.union_all(drives)
    sh.prepare(aprons)
    shrubs=[]
    for sample in evidence['shrubs']:
        x,z,r,h=sample
        p=sh.Point(x,z)
        if walk.distance(p)<.48 or home.distance(p)<1 or aprons.distance(p)<.5 or footprints.distance(p)<.74:continue
        shrubs.append(sample)
        key=cell(x,z)
        c=(x,height(x,z)-.062,z)
        crown(c,r,h,'sage','near',6)
        foliage.spray((x,c[1]+h*.44,z),r,.58*h,x,'leaf','mid',6,3)
    save(out/'Shrubs.json',shrubs)
    print('Low vegetation sites',len(shrubs))

def packbuf(mesh):
    buf=io.BytesIO()
    chunks=[]
    for name,vertices in sorted(mesh.items()):
        ar=np.array(vertices,dtype='<f4').reshape(-1,3,3)
        normal=np.cross(ar[:,1]-ar[:,0],ar[:,2]-ar[:,0])
        ok=(np.sum(normal**2,axis=1)>1e-13)
        if not ok.any():continue
        v=ar[ok].reshape(-1,3)
        if not np.isfinite(v).all():raise ValueError(name)
        chunks.append(struct.pack('<B',len(name))+name.encode()+struct.pack('<i',len(v))+v.tobytes())
    buf.write(struct.pack('<i',len(chunks)))
    buf.writelines(chunks)
    return buf.getvalue(),sum((len(c)-5-c[0])//36 for c in chunks)

def bake():
    # Level residential pads without deforming streets or scaling the footprint.
    for rec in buildings:
        x,z=rec['at']
        if rec['profile'].startswith('Walter'):continue
        poly=sh.Polygon(rec['outline'])
        if poly.area>700 or not sh.box(-282,-282,282,282).covers(poly):continue
        a,b,c,d=poly.bounds
        z1,x1=np.mgrid[int(b)-5:int(d)+6,int(a)-5:int(c)+6]
        pts=sh.points(x1,z1)
        w=np.clip(1-sh.distance(poly,pts)*.24,0,1)*np.clip(sh.distance(walk,pts)*.95,0,1)
        if not home.is_empty:w*=np.clip(sh.distance(home,pts)*.5,0,1)
        ids=z1+extent,x1+extent
        grade[ids]=grade[ids]*(1-w)+height(x,z)*w
    for rec in buildings:building(rec)
    print('Buildings',len(index),'driveways',sum('driveway' in r for r in index),flush=True)
    mask,y=terrain()
    if cfg.get('reference')=='Piermont':street_furniture()
    trees=vegetation()
    lowcover()
    print('Placed canopy estimates',len(trees),flush=True)
    cellindex=[]
    # Independent compressed packets. Only the active detail band is expanded by Unity.
    with (dest/(cfg['id']+'.bytes')).open('wb') as f:
        f.write(b'ABQ1'+struct.pack('<ii',extent,len(cells)))
        f.write(y.tobytes());f.write(mask.tobytes())
        for (x,z),cellmesh in sorted(cells.items()):
            f.write(struct.pack('<ii',x,z))
            sizes={}
            for group in ('ground','solid','base','far','mid','near'):
                raw,sizes[group]=packbuf(cellmesh[group])
                block=gzip.compress(raw,compresslevel=3,mtime=0)
                f.write(struct.pack('<i',len(block)));f.write(block)
            cellindex.append(dict(cell=[x,z],triangles=sizes))
    save(out/'WorldCells.json',dict(cells=cellindex,size=60,buildings=index,trees=trees))
    print('Baked',len(cells),'cells',(dest/(cfg['id']+'.bytes')).stat().st_size)
if __name__=='__main__':bake()
