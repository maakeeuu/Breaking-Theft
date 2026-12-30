"""Bake exact outlines and inferred finishes into metric cell buffers. No in-game GIS dependencies."""
import gzip, io, struct
from survey import *
import numpy as np
from scipy.ndimage import map_coordinates, gaussian_filter
from shapely.ops import nearest_points
from shapely.geometry.polygon import orient
from reveals import Elevation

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
# Two flat-ended lines meeting at an angle leave a pointed sidewalk in the
# outer lane. Close the joint at the inner end of each outgoing connector.
for adapter in cfg['adapters']:
    tar=tar.union(sh.Point(adapter[0]).buffer(radius,quad_segs=8))
tar=tar.difference(home.buffer(.05)).intersection(sh.box(-extent,-extent,extent,extent))
walk=tar.buffer(cfg['walkWidth'],quad_segs=5).difference(home).intersection(sh.box(-extent,-extent,extent,extent))
ground=sh.box(-extent,-extent,extent,extent).difference(home)
cells=defaultdict(lambda:defaultdict(lambda:defaultdict(list)))
index=[]
evidence=read(out/'SiteEvidence.json')
uppers=read(out/'UpperRoofs.json') if config.production else {}
finishes=read(root/'FinishEvidence.json') if config.production else {}
frontages=read(out/'Frontages.json') if config.production else {}
# Ground intensity is evidence for contrasting paving, never a measured garage door.
from scipy.spatial import cKDTree
returns=np.array(evidence['returns'])
samples=cKDTree(returns[:,:2])
def reflectance(p):
    dist,idx=samples.query(p,k=5)
    return float(np.mean(returns[idx,2])) if dist[0]<2.3 else 0

drives=[sh.box(*cfg['entrance'])] if 'entrance' in cfg else []
footprints=sh.union_all([sh.Polygon(b['outline']) for b in buildings])
upper_footprints=sh.union_all([sh.Polygon(uppers[b['id']]['outline'] or b['outline'])
                              for b in buildings if b['id'] in uppers])
sh.prepare(footprints)
sh.prepare(upper_footprints)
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

def unit_mesh(part):
    v=np.array(part['v'])
    # Blender (x, y, z) -> Unity (x, z, y) reverses handedness.
    faces=np.array(part['t']).reshape(-1,3)[:,::-1]
    if part['mat']!='glass':
        # Inside a recess the backing plate seals the entire opening.
        # Keep bevels, trim edges and every oblique face.
        f=v[faces]
        back=np.cross(f[:,1]-f[:,0],f[:,2]-f[:,0])
        faces=faces[~((back[:,1]<0)&(back[:,0]==0)&(back[:,2]==0))]
    return part['mat'],v,faces.ravel()

units=[{k:[unit_mesh(m) for m in sections] for k,sections in data.items()} for data in modules]

# Garage returns on the three neighbours of the protected lot. Edge numbers
# refer to the CCW exterior in BuildingRegistry, not to an inferred entrance.
GARAGE_GABLE={'203989792':3,'203989793':1,'754732313':7}

def fit_facade(poly,front,rec,base,wall,top,elevation,upper=False):
    from facade_details import Joinery, approach, bay_sizes
    from reveals import SIZES
    # Derive orientation and usable spans from each edge, treating recesses independently.
    edges=[]
    edge_ids={}
    niche={'589146196':2, '785699939':4}.get(rec['id']) if not upper else None
    for i,(a,b) in enumerate(zip(poly.exterior.coords,list(poly.exterior.coords)[1:])):
        size=math.dist(a,b)
        if size<(1.29 if i==niche else 1.38):continue
        side=(np.array(b)-a)/size
        normal=np.array([side[1],-side[0]])
        c=(np.array(a)+b)*.5
        if poly.contains(sh.Point(c+normal*.45)):continue
        facing=float(normal@front)
        edges.append((facing,c,size,side,normal))
        edge_ids[id(edges[-1])]=i
    if not edges:return
    facing=[e for e in edges if e[0]>.64]
    if not facing:facing=[max(edges,key=lambda v:v[0])]
    def draw(e,k,shift,sill,width=1.,scale=1.,style=None):
        _,c,size,side,normal=e
        pos=c+side*shift
        depth=0.
        if k.startswith('window') or k.startswith('garage') or k=='entry':
            colour='glass' if k.startswith('window') else 'wood' if k=='entry' else result['doorColour']
            depth=elevation.insert(edge_ids[id(e)],k,pos,side,normal,width,base+sill,scale,colour)
        for level,data in enumerate(units):
            if style:
                # The replacement units share the same reveals and backing
                # plane as their Blender counterparts at all three distances.
                band='mid' if level else 'near'
                if k.startswith('window'):
                    half,lo,hi,_=SIZES[k]
                    unit=Joinery(quad,pos,side,normal,base+sill+lo*scale,band)
                    unit.window(style,result['casing'],2*half*width,(hi-lo)*scale,
                                apron=style=='posts' and not upper)
                    continue
                unit=Joinery(quad,pos,side,normal,base+sill,band)
                if k.startswith('garage'):
                    unit.garage(result['doorColour'],result['casing'],style)
                    continue
                if k=='entry':
                    # Check clearance at both jambs before projecting a hood
                    # over the landing. The recess gets no outside fittings.
                    clear=size*.5-abs(shift)
                    lamp=0 if clear<.805 or niche is not None else (1 if shift>0 else -1)
                    hood=(lamp and style in ('paired','picture','vertical')
                          and min(top(*(pos+sign*side*.78)) for sign in (-1,1))>base+2.49
                          and not footprints.intersects(sh.LineString([pos+normal*.39-side*.77,
                                                                       pos+normal*.39+side*.77]).buffer(.36)))
                    unit.entry(style,result['casing'],lamp,hood)
            for mat,v,faces in data[k]:
                xz=pos+v[:,0,None]*side*width-(v[:,1,None]+depth)*normal
                xyz=np.column_stack((xz[:,0],v[:,2]*scale+base+sill,xz[:,1]))
                pts=xyz[faces]
                if k.startswith('garage') and mat in ('cream','stucco'):mat=result['doorColour']
                elif mat=='trim' or (k.startswith('window') and mat=='stucco') or (k=='entry' and mat=='cream'):
                    mat=result['trim']
                emit('near' if level==0 else 'mid',mat,pts)
        return pos
    choices=[]
    apron=frontages.get(rec['id'],{}).get('apron')
    if not upper and 100<rec['area']<560 and rec['use']!='business':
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
                matched=bool(apron and apron['edge']==edge_ids[id(e)] and sign==apron['sign'])
                choices.append((matched,score,e,sign,float(power)))
    garage=None
    if choices:
        matched,score,garage,side,strength=max(choices,key=lambda item:item[:2])
        if matched:result['apronEvidence']=apron
        result['driveReturn']=round(strength,1)
    else:
        side=1
    other=[e for e in facing if e is not garage and e[2]>1.65]
    door=None if upper else max(other,key=lambda e:e[2]) if other else garage
    if niche is not None:
        door=next((e for e in facing if edge_ids[id(e)]==niche),door)
    if door is garage and garage is not None and garage[2]<7.22:
        # Keep access on a usable return even for a short projecting garage.
        door=max((e for e in edges if e is not garage and e[2]>1.88),
                 key=lambda e:(e[0],e[2]),default=None)
    for e in edges:
        _,c,length,right,normal=e
        front_bay=e[0]>.64 and rec['area']<560 and rec['use']!='business'
        low=.26;high=length-.26
        if e is garage:
            offset=(length/2-2.85)*side
            leaf=result['garageLeaf']
            special=leaf in ('flush','twin','framed')
            pos=draw(e,'garage' if special else leaf,offset,.01,style=leaf if special else None)
            road=np.array(nearest_points(sh.Point(pos),network)[1].coords[0])
            if (road-pos)@normal<2 or math.dist(pos,road)>28:
                continue
            paved=sh.Polygon([pos-right*2.52,pos+right*2.52,road+right*2.73,road-right*2.73]).difference(footprints)
            if paved.is_valid and paved.geom_type=='Polygon' and paved.area>4:
                drives.append(paved)
                result['driveway']=points(paved.exterior)
                # Meet the apron at the sill, including where two pads share
                # a slope. Anchor both sides of the threshold to local grade.
                a,b=pos-right*2.445,pos+right*2.445
                sill=sh.Polygon([a,b,b+normal*.57,a+normal*.57])
                shell(sill,lambda x,z:min(height(x,z),base)-.11,
                      lambda x,z:max(height(x,z)+.014,base+.023-.026*float((np.array([x,z])-pos)@normal)),
                      'concrete','base')
            if side==1:high=length-5.62
            else:low=5.62
        inset=edge_ids[id(e)]==niche
        spans=[]
        if e is door and (inset or high-low>=1.30):
            shift=length*.5 if inset else low+.64 if side==-1 else high-.64
            # On long walls keep a separate run of windows on each side
            # if a potential approach is visible in the ground returns.
            if front_bay and high-low>6 and rec['profile']=='Ranch' and 'streetPhoto' not in result:
                ids=samples.query_ball_point(c,length*.5+7)
                found=approach(returns[ids],c-right*length*.5,right,normal,low,high,shift)
                if found:
                    u,evidence=found
                    p=c+right*(u-length*.5)
                    step=p+normal*1.35
                    if garage is None:
                        target=nearest_points(sh.Point(step),walk)[1]
                    else:
                        _,gc,gl,gr,gn=garage
                        bay=gc+gr*(gl/2-2.85)*side
                        road=nearest_points(sh.Point(bay),network)[1]
                        target=nearest_points(sh.Point(step),sh.LineString([bay,road]))[1]
                    trial=sh.LineString([p+normal*.015,step,target])
                    if trial.length<15.9 and not trial.buffer(.56,cap_style='flat').intersects(footprints):
                        shift=u
                        result['entryEvidence']=evidence
            pos=draw(e,'entry',shift-length/2,.035,style=result['streetLight'] if front_bay else None)
            result['entry']=pos.round(3).tolist()
            if inset:low=high
            elif 'entryEvidence' in result:
                spans.append((low,shift-.82))
                low=shift+.82
            elif side==-1:low+=1.46
            else:high-=1.46
            # Small landing at the door, then route to the walk or a driveway.
            pos=pos+normal*.01
            pad=right*min(.78,shift-.045,length-shift-.045)
            shell(sh.Polygon([pos-pad,pos+pad,pos+normal*1.03+pad,pos+normal*1.03-pad]),lambda *_:base-.16,lambda *_:base+.065,'pave','base',True)
            step=pos+normal*(5.32 if inset else 1.35)
            path=sh.LineString([pos,step])
            if garage is not None:
                # The garage edge need not be visited before the entry edge.
                _,gc,gl,gr,gn=garage
                bay=gc+gr*(gl/2-2.85)*side
                road=np.array(nearest_points(sh.Point(bay),network)[1].coords[0])
                near=nearest_points(sh.Point(step),sh.LineString([bay,road]))[1]
                link=sh.LineString([pos,step,near])
                if link.intersection(footprints).length<.02 and link.length<17:path=link
            elif rec['area']>=60:
                near=nearest_points(sh.Point(pos+normal*1.35),walk)[1]
                link=sh.LineString([pos,pos+normal*1.35,near])
                if link.intersection(footprints).length<.02 and link.length<16:path=link
            drives.append(path.buffer(.55,cap_style='flat').difference(poly))
        # Window bays fit remaining spans, with narrower lights on short returns.
        if rec['area']<45:continue
        spans.append((low,high))
        bays=((start+centre,style,tall,width,sill,scale)
              for start,end in spans if end-start>=1.60
              for centre,style,tall,width,sill,scale in
              bay_sizes(end-start,result,front_bay,upper,wall,float(right@front)))
        for centre,style,tall,width,sill,scale in bays:
            offset=centre-length*.5
            half=width*(.61 if tall else .85)
            ends=[c+right*(offset+s*half) for s in (-1,1)]
            # Do not place a light in a party wall, including the stepped row
            # at Bay Court. A setback can still have windows above a low wing.
            if any(sh.contains_xy(upper_footprints if upper else footprints,*(p+normal*.065))
                   for p in (c+right*offset,*ends)):continue
            margin=min(top(*p)-base for p in ends)-.24
            scale=min(scale,(margin-sill)/(1.6 if tall else 1.22))
            if scale<.60:continue
            draw(e,'windowTall' if tall else 'window',offset,sill,width,scale,style)
            result['windows'][int(upper)]+=1
    if garage is not None:
        result['garage']='inferred on projecting street elevation'
        if GARAGE_GABLE.get(rec['id'])==edge_ids[id(garage)]:
            _,c,length,right,normal=garage
            # The back of the Blender grille is 11 mm in front of its origin.
            draw((1,c-normal*.015,length,right,normal),'vent',0,wall+.35)

def facade_palette(rec,shape,reflect):
    from facade_details import schedule
    # 2008-09 street observations take precedence over later aerial colour.
    # An unobserved wall gets a contextual finish, never a sampled roof colour
    # presented as a measured wall colour. See FinishEvidence and the CSV.
    evidence=finishes.get(rec['id'],{})
    tone=evidence.get('roof')
    wall=evidence.get('wall','') or ''
    shade={'white':'membrane','light gray':'pewter','gray':'ash','dark gray':'shale',
           'brown':'brown','tan':'cedar','russet':'russet'}.get(tone)
    if not shade:
        power=reflect.get('median',80)
        shade='clay' if shape=='flat' else 'shale' if power<57 else 'brown' if power<98 else 'cedar'
    cover=rec.get('shingle',shade)
    # A limited family of local earth renders and light plaster. Brightness
    # of the unobserved render and joinery is a design estimate only.
    render,trim,door={
        'membrane':('sand','bronze','trim'),'pewter':('putty','trim','cream'),
        'ash':('stone','wood','wood'),'shale':('cream','bronze','bronze'),
        'cedar':('buff','cream','sand'),'russet':('cream','wood','wood'),
        'brown':('stucco','wood','sand'),'clay':('sand','trim','cream')
    }[cover]
    if shape=='flat' and cover in ('brown','cedar','ash'):render='adobe'
    accent=None
    if 'brick' in wall:
        if 'stucco' in wall:accent='masonry'
        else:render='masonry'
    if 'stone' in wall:accent='fieldstone'
    if 'wood' in wall or 'batten' in wall:
        if 'stucco' in wall or 'brick' in wall:accent='siding'
        else:render='siding'
    if rec['profile']!='Ranch':trim='trim'
    finish=rec.get('material',render)
    result.update(finish=finish,covering=cover,accent=accent,trim=trim,
                  doorColour=rec.get('garage',door),windows=[0,0],
                  wallEvidence=wall or ('historical profile' if 'material' in rec else 'Inferred'),
                  roofEvidence='historical profile' if 'shingle' in rec else tone or 'Inferred',
                  roofReturn=reflect.get('median'),bay=shape+'-'+finish+'-'+cover)
    schedule(rec,result,shape)

def building(rec):
    from facade_details import wing_planes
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
    observations=frontages.get(rec['id'],{})
    if 'apron' in observations:
        i=observations['apron']['edge']
        delta=np.subtract(poly.exterior.coords[i+1],poly.exterior.coords[i])
        front=np.array([delta[1],-delta[0]])/np.linalg.norm(delta)
    result.update(facing=front.round(4).tolist(),roofStatus=kind)
    elevations=[height(*a) for a in poly.exterior.coords]
    base=max(elevations) if max(elevations)-min(elevations)<.22 else height(x,z)
    reflect=evidence['roofs'].get(rec['id'],{})
    u=uppers.get(rec['id'])
    upper=orient(sh.Polygon(u['outline']),1) if u and u['outline'] else None
    if u:
        # The LiDAR record uses a ridge in East/North. The upper fit already
        # supplies its transverse axis in X/Z. Its sign is reversed by 'across'.
        ridge=dict(eave=u['eave'],ridge=u['eave']+u['rise'],axis=u['axis'],offset=-u['offset'])
        shape='gable' if u['axis'] else 'flat'
    facade_palette(rec,shape,reflect)
    result.update(levels=2 if u else 1,splitRoof=upper is not None)
    if rec['id'] in patios:result['patioBase']=round(base,3)
    if upper is not None:
        # A continuous low roof over the garage and projecting wings, with a
        # separate storey fitted inside the footprint. No duplicate wall faces.
        height1=min(u['apron'],u['eave']-2.22)
        lip=base+height1
        lower=poly.exterior
        podium=Elevation(quad,panel,result['finish'])
        if not benchmark:fit_facade(poly,front,rec,base,height1,lambda *_:lip,podium)
        for i,(a,b) in enumerate(zip(lower.coords,list(lower.coords)[1:])):
            street=np.dot([b[1]-a[1],a[0]-b[0]],front)>.55*math.dist(a,b)
            veneer=result['accent'] in ('masonry','fieldstone') and street
            podium.wall(i,a,b,min(elevations)-.42,lambda *_:lip,
                        result['accent'] if veneer else result['finish'])
            panel('solid','solid',a,b,lambda *_:min(elevations)-.42,lambda *_:lip)
        apron=poly.buffer(.17,join_style='mitre')
        if 'patioBase' in result:result['patioLimit']=lip
        # The roof has its own cap and a soffit along the exterior lip.
        for a,b in zip(apron.exterior.coords,list(apron.exterior.coords)[1:]):
            panel('base',result['trim'],b,a,lambda *_:lip,lambda *_:lip+.14)
        flat(apron.difference(poly),lambda *_:lip,'base',result['trim'],True)
        flat(apron.difference(upper),lambda *_:lip+.14,'base',result['covering'])
        flat(apron,lambda *_:lip+.14,'solid','solid')
        poly=upper
    wall=max(2.58,min(7.5,ridge.get('eave',2.8)))
    y=base+wall
    rise=u['rise'] if u else max(.58,min(2.6,ridge.get('ridge',4.13)-ridge.get('eave',2.8)))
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
    # Each roof is the lower envelope of its own planes. The upper envelope
    # of the building and the surveyed cross gables gives the valley lines.
    planes=[np.array([0.,0.,y])]
    if shape!='flat':
        planes=[np.r_[sign*across*rise/rad,y+rise-sign*mid*rise/rad] for sign in (-1,1)]
    if shape=='hip':
        planes.extend(np.r_[sign*along*rise/rad,y+rise+(hip_run-sign*long)*rise/rad] for sign in (-1,1))
    caps=[planes,[np.array([0.,0.,base+2.48])]]
    for edge_id,fit in observations.get('ridges',{}).items():
        if u:continue
        i=int(edge_id)
        a,b=coords[i],coords[i+1]
        side=(b-a)/math.dist(a,b)
        normal=np.array([side[1],-side[0]])
        apex=(a+b)*.5+side*fit['shift']
        peak=base+fit['peak']-.15
        wing=[np.r_[s*fit['pitch']*side,peak-s*fit['pitch']*(apex@side)] for s in (-1,1)]
        # Terminate the short ridge at the observed depth instead of carrying
        # it across the whole lot. The closing pitch is an inferred transition.
        wing.append(np.r_[normal*.48,peak+.48*(fit['depth']-apex@normal)])
        if peak>min(np.dot(np.r_[apex,1.],p) for p in planes)+.10:
            caps.append(wing)
    if len(caps)>2:result['crossGables']=len(caps)-2
    garage_edge=GARAGE_GABLE.get(rec['id']) if not u else None
    if garage_edge is not None:
        # A floating second roof leaves the gable ends open. Intersect the
        # slopes with the main roof so walls, soffit, fascia and collider
        # share a single continuous profile, including the rear valley.
        a,b=coords[garage_edge:garage_edge+2]
        apex=(a+b)*.5
        width=math.dist(a,b)
        side=(b-a)/width
        normal=np.array([side[1],-side[0]])
        pitch=1.12/(width*.5+.24)
        peak=y+1.15  # Preserve the old ridge surface 1.30 m above the eave.
        wing=[np.r_[s*pitch*side,peak-s*pitch*(side@apex)] for s in (-1,1)]
        wing.append(np.r_[normal*.48,peak+.48*(3.25-normal@apex)])
        caps.append(wing)
    if not u and 'streetPhoto' in result:
        wings=list(wing_planes(rec,coords,planes,base))
        if wings:
            result['photoGables']=len(wings)
            caps.extend(wings)
    def top(xx,zz):
        return max(min(p[0]*xx+p[1]*zz+p[2] for p in cap) for cap in caps)
    # Cut the full outline and walls on the ridge, preserving all returns.
    roof=poly.buffer(.35 if shape!='flat' else .115,join_style='mitre',mitre_limit=2)
    if roof.geom_type!='Polygon':roof=poly
    seams=[]
    cuts=[]
    bounds=np.array(sh.box(*roof.bounds).exterior.coords)
    centre=np.mean(coords,axis=0)
    all_planes=[p for cap in caps for p in cap]
    for i,first in enumerate(all_planes):
        for second in all_planes[:i]:
            delta=first-second
            length=np.linalg.norm(delta[:2])
            if length<1.e-6:continue
            normal=delta[:2]/length
            offset=centre@normal+delta[2]/length
            if abs(offset)>np.max(abs((coords-centre)@normal))+1:continue
            # Nearly coincident cuts from rounded axes can produce slivers
            # below the triangulator's area threshold. Compare signed distances
            # over the entire roof, allowing either direction of the normal.
            dist=(bounds-centre)@normal+offset
            if any(max(abs(dist-d))<.0001 or max(abs(dist+d))<.0001 for d in cuts):
                continue
            cuts.append(dist)
            origin=centre-offset*normal
            arm=np.array([-normal[1],normal[0]])*120
            seams.append(sh.LineString([origin-arm,origin+arm]))
    def cut(g):
        import shapely.ops as ops
        pieces=[g]
        for seam in seams:
            pieces=[part for p in pieces for part in ops.split(p,seam).geoms if part.length>1.e-6]
        return pieces
    finish,covering=result['finish'],result['covering']
    result.update(height=round(wall+(0 if shape=='flat' else rise),2))
    floor=base+height1 if upper is not None else min(elevations)-.42
    level=base+(height1+.14 if upper is not None else 2.92)
    elevation=Elevation(quad,panel,finish)
    if not benchmark or rec['profile']!='Ranch':
        if upper is None:fit_facade(poly,front,rec,base,wall,top,elevation)
        if u:fit_facade(poly,front,rec,level,y-level,top,elevation,upper=True)
    for i,(a,b) in enumerate(zip(coords,coords[1:])):
        facing=np.dot([b[1]-a[1],a[0]-b[0]],front)>.55*math.dist(a,b)
        for seg in cut(sh.LineString([a,b])):
            p,q=seg.coords[0],seg.coords[-1]
            if i==garage_edge and rec['profile']=='SouthGable':
                elevation.wall(i,p,q,floor,top,'buff',finish,y+.10)
            elif facing and result.get('streetPhoto') in ('589146196','785699937','683022168'):
                # The street elevation has full-height veneer up to the
                # eaves. Horizontal separation keeps the gable infill clear.
                infill='trim' if rec['id']=='785699937' else finish
                elevation.wall(i,p,q,floor,top,infill,result['accent'],base+2.46)
            elif result['accent'] and facing and upper is None:
                # Break the surface at the material transition, with no overlays.
                veneer=result['accent'] in ('masonry','fieldstone')
                joint=level if u else base+(.81 if veneer else 2.25)
                lower,above=(result['accent'],finish) if veneer else (finish,result['accent'])
                elevation.wall(i,p,q,floor,top,above,lower,joint)
            else:
                upper_siding=upper is not None and result['accent']=='siding' and facing
                elevation.wall(i,p,q,floor,top,'siding' if upper_siding else finish)
            panel('solid','solid',p,q,lambda *_:floor,top)
    parts=cut(roof)
    if 'patioBase' in result and upper is None:
        # Minimise the clearance on the actual overhang. Both planes are
        # linear within each cut polygon, so their extrema lie at vertices.
        a,b,depth,_,_=patios[rec['id']]
        a,b=np.array(a),np.array(b)
        normal=np.array([b[1]-a[1],a[0]-b[0]])/math.dist(a,b)
        slab=sh.Polygon([a,b,b+normal*depth,a+normal*depth])
        result['patioLimit']=min(top(*p)+PATIO_PITCH*((p-a)@normal)
                                 for part in parts for p in sh.get_coordinates(part.intersection(slab)))
    for part in parts:
        flat(part,lambda *v:top(*v)+.15,'base',covering)
        flat(part,top,'base','wood',True)
        flat(part,lambda *v:top(*v)+.15,'solid','solid')
    edge=orient(roof,1).exterior
    for a,b in zip(edge.coords,list(edge.coords)[1:]):
        for s in cut(sh.LineString([a,b])):
            panel('base',result['band'],s.coords[0],s.coords[-1],top,lambda *v:top(*v)+.15)
    # High-confidence isolated elevated returns on the roof. Equipment type remains inferred.
    for cx,cz,w,d,h in reflect.get('fixtures',[]):
        if rec['profile']!='Ranch' or not poly.contains(sh.Point(cx,cz)):continue
        support=top(cx,cz)
        prism(cx,cz,w,d,support-.19,h+.33,'metal','base')
        prism(cx,cz,w+.09,d+.09,support+h+.14,.06,'trim','base')
    if not benchmark or rec['profile']!='Ranch':
        if rec['profile']=='SouthGable':
            prism(x-1,z+2,1.18,1,top(x-1,z+2),.92,'metal','base')
            for j in range(5):prism(x-1,z+1.482,1,.05,top(x-1,z+2)+.32+j*.108,.042,'bronze','base')
            for off in (2,3.8):
                cylinder((x+off,y,z),(x+off,top(x+off,z)+.48,z),.1,.1,'metal','base')

PATIO_PITCH=.026

def covered_patio(house,plan):
    """Keep the original footprint and entry route. The slab joins the paving pass."""
    global key
    a,b,depth,measured,hits=plan
    a,b=np.array(a),np.array(b)
    length=math.dist(a,b)
    right=(b-a)/length
    normal=np.array([right[1],-right[0]])
    slab=sh.Polygon([a,b,b+normal*depth,a+normal*depth])
    base=house.pop('patioBase')
    limit=house.pop('patioLimit')
    if any(slab.intersection(d).area>.05 for d in drives):return
    if min(height(*p) for p in slab.exterior.coords)<base-.45:return
    key=tuple(house['cell'])
    drives.append(slab.difference(footprints))
    house['patio']=dict(depth=depth,samples=hits,confidence='Inferred')
    roof=min(base+max(2.58,min(3.2,measured)),limit-.015)
    def ceiling(x,z):
        return roof-.13-PATIO_PITCH*float((np.array([x,z])-a)@normal)
    # Seat the ledger 12 mm into the house. Survey points for the slab are
    # rounded to millimetres and must not leave a light slit at the wall.
    canopy=sh.Polygon([a-normal*.012,b-normal*.012,b+normal*depth,a+normal*depth])
    shell(canopy,ceiling,lambda x,z:ceiling(x,z)+.13,house['trim'],'base',True)
    flat(canopy,ceiling,'base','wood',True)
    # Keep every support and its simple collision at all distances. The
    # recording does not resolve post spacing, so span and pitch are inferred.
    for offset in np.linspace(.18,length-.18,1+math.ceil(length/3.65)):
        centre=a+right*offset+normal*(depth-.18)
        floor=height(*centre)-.09
        top=ceiling(*centre)+.006
        pad=sh.Polygon([centre+right*i*.079+normal*j*.079 for i,j in [(-1,-1),(1,-1),(1,1),(-1,1)]])
        for p,q in zip(pad.exterior.coords,list(pad.exterior.coords)[1:]):
            panel('solid','solid',q,p,lambda *_:floor,ceiling)
        for section in modules[0]['porchpost']:
            v=np.array(section['v'])
            xz=centre+v[:,0,None]*right-(v[:,1,None]+.09)*normal
            xyz=np.column_stack((xz[:,0],floor+v[:,2]*(top-floor)/2.4,xz[:,1]))
            emit('base',house['trim'] if section['mat']=='trim' else section['mat'],
                 xyz[np.array(section['t']).reshape(-1,3)[:,::-1].ravel()])

def terrain():
    global key
    paved=sh.union_all(drives).intersection(ground).difference(tar)
    sidewalk=walk.difference(tar).difference(paved)
    lip=tar.buffer(.22).difference(tar).difference(paved).difference(home)
    sidewalk=sidewalk.difference(lip)
    soil=ground.difference(walk).difference(paved)
    if config.production:
        import yards
        yard_parts=yards.partition(globals(),soil)
    else:yard_parts=[('gravel',soil,-.028)]
    # First half metre of an apron slopes to meet the lane. Split there to avoid
    # drawing a vertical curb all the way across driveway openings.
    apron=paved.intersection(tar.buffer(.54))
    # Splay the curb across the shoulders of the opening. Neither a vertical
    # step at the corner nor a slit between the ramp and the level walk.
    skirt=apron.buffer(.42,quad_segs=3).intersection(tar.buffer(.54)).intersection(walk).difference(tar).difference(apron)
    sidewalk=sidewalk.difference(skirt)
    lip=lip.difference(skirt)
    paved=paved.difference(apron)
    if config.production:
        paved=yards.split_paving(globals(),paved,yard_parts)
    # Meet the neighbouring road at grade. No transverse curb across the
    # clipping plane, and taper the side returns over the last ten metres.
    curb=tar.boundary.difference(apron.buffer(.001)).difference(sh.box(-extent,-extent,extent,extent).boundary)
    def recess(x,z):
        u=max(0,min(1,(extent-max(abs(x),abs(z)))/10))
        return -.095*u*u*(3-2*u)
    def road_height(x,z):
        return height(x,z)+recess(x,z)
    def ramp(x,z):
        point=sh.Point(x,z)
        return height(x,z)-.095*max(0,1-tar.distance(point)/.54)*max(0,1-apron.distance(point)/.42)
    # Separate cut faces instead of overlaying coplanar pavement and yards.
    for name,g,bias in [('tar',tar,-.095),*yard_parts,('concrete',sidewalk,0),('cream',lip,0),('pave',paved,0),('pave',apron,None),('concrete',skirt,None)]:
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
                            if name=='tar':
                                flat(piece,road_height,'ground',name)
                            elif bias is None:
                                flat(piece,ramp,'ground',name)
                            else:
                                flat(piece,lambda x,z:height(x,z)+bias,'ground',name)
    corners=apron.buffer(.42,quad_segs=3)
    for boundary,bias,mat in [(curb.difference(corners),-.095,'concrete'),(curb.intersection(corners),-.095,'cream'),(soil.boundary,-.028,'pave')]:
        for ring in sh.get_parts(boundary):
            coords=list(sh.segmentize(ring,1.9).coords)
            for a,b in zip(coords,coords[1:]):
                key=cell(*a)
                bottom=road_height if mat!='pave' else lambda x,z:height(x,z)+bias
                panel('ground',mat,a,b,bottom,ramp if mat=='cream' else height)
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
    fade=np.clip((extent-np.maximum(np.abs(x),np.abs(z)))/10,0,1)
    road_grade=map_coordinates(grade,[(z+extent),(x+extent)],order=1)+np.choose(surface,[-.028,-.095*fade**2*(3-2*fade),0.])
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

def lowcover(clearance=None):
    global key
    aprons=sh.union_all(drives)
    sh.prepare(aprons)
    shrubs=[]
    clipped=0
    excluded=0
    for sample in evidence['shrubs']:
        x,z,r,h=sample
        p=sh.Point(x,z)
        if walk.distance(p)<.48 or home.distance(p)<1 or aprons.distance(p)<.5 or footprints.distance(p)<.74:continue
        if clearance is not None:
            # Radius encloses all tips of the six sprays, also at mid LOD.
            # Keep the surveyed centre. Returns on the coping itself are
            # ambiguous and must not grow foliage straight through masonry.
            obstacle=clearance.geometries[clearance.nearest(p)]
            available=float(obstacle.distance(p))-.035
            if available<r*1.32:
                r=math.floor(available*100/1.32)*.01
                if r<.19:
                    excluded+=1
                    continue
                clipped+=1
        shrubs.append([x,z,round(r,2),h])
        key=cell(x,z)
        c=(x,height(x,z)-.062,z)
        crown(c,r,h,'sage','near',6)
        foliage.spray((x,c[1]+h*.44,z),r,.58*h,x,'leaf','mid',6,3)
    save(out/'Shrubs.json',shrubs)
    print('Low vegetation sites',len(shrubs))
    print('Shrub clearance',clipped,'trimmed',excluded,'ambiguous centres removed')

# Adjacent untextured FtTrim sections share one HDRP material in the player.
# Keep their labels in ABQ1 for independent window and geometry checks.
PAINT = frozenset(('trim','joint','slateTrim','oxblood','shadow','glass','metal','bronze'))

def packbuf(mesh):
    buf=io.BytesIO()
    chunks=[]
    for name in sorted(mesh,key=lambda k:(k in PAINT,k)):
        vertices=mesh[name]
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
    global patios
    patios=read(out/'CoveredPatios.json') if config.production else {}
    # Apply all pads against the same source terrain. A later neighbour's
    # shoulder must never pull down the garage or the doorway of an earlier lot.
    original=grade.copy()
    nearest=np.full_like(grade,np.inf)
    target=original.copy()
    blend=np.zeros_like(grade)
    for rec in buildings:
        x,z=rec['at']
        if rec['profile'].startswith('Walter'):continue
        poly=sh.Polygon(rec['outline'])
        if not sh.box(-282,-282,282,282).covers(poly):continue
        a,b,c,d=poly.bounds
        shoulder=10 if poly.area>700 else 4
        border=shoulder+3
        z1,x1=np.mgrid[int(b)-border:int(d)+border+1,int(a)-border:int(c)+border+1]
        pts=sh.points(x1,z1)
        dist=sh.distance(poly,pts)
        w=np.clip(1-(dist-1.42)/shoulder,0,1)*np.clip(sh.distance(walk,pts)*.95,0,1)
        if not home.is_empty:w*=np.clip(sh.distance(home,pts)*.5,0,1)
        ids=z1+extent,x1+extent
        closer=(dist<nearest[ids])&(w>0)
        nearest[ids]=np.where(closer,dist,nearest[ids])
        target[ids]=np.where(closer,height(x,z),target[ids])
        blend[ids]=np.where(closer,w,blend[ids])
    grade[:]=original+(target-original)*blend
    for rec in buildings:building(rec)
    for house in index:
        if house['id'] in patios:covered_patio(house,patios[house['id']])
    print('Covered patios',sum('patio' in r for r in index),flush=True)
    print('Buildings',len(index),'driveways',sum('driveway' in r for r in index),flush=True)
    print('Surveyed driveways',sum('apronEvidence' in r for r in index),
          'cross gables',sum(r.get('crossGables',0) for r in index),flush=True)
    if config.production:
        import enclosures, yards
        yards.pads(globals())
        clearance=enclosures.wall_clearance(globals())
        yards.gardens(globals())
    mask,y=terrain()
    if cfg.get('reference')=='Piermont':street_furniture()
    trees=vegetation()
    lowcover(clearance if config.production else None)
    if config.production:
        yards.build(globals())
        enclosures.build(globals())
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
