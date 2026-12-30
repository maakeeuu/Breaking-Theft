"""Piermont local survey. All distances in metres. No scale inherited from the city placeholder."""
import argparse, datetime, json, math, sys, urllib.parse, urllib.request
from pathlib import Path
from collections import defaultdict, Counter
import shapely as sh
import pyproj

root = Path(__file__).resolve().parent
import district_config as config
cfg = config.cfg
out = config.OUTPUT
out.mkdir(exist_ok=True)
geo = pyproj.Transformer.from_crs(4326,32613,always_xy=True)
inv = pyproj.Transformer.from_crs(32613,4326,always_xy=True)
anchor = cfg['anchor']
east,north = geo.transform(*anchor)
# Align the pre-existing facade (-Z) with west. Fit to parcel and Piermont centreline.
X,Z = cfg['anchorInGame']
E,N = east-Z,north+X
def grid(e,n):
    return [round(N-n,3),round(e-E,3)]
def local(lon,lat):
    return grid(*geo.transform(lon,lat))
def wgs(x,z):
    return inv.transform(E+z,N-x)
box = sh.box(*cfg['bounds'])
def save(file,content):
    file.write_text(json.dumps(content,ensure_ascii=False,separators=(',',':'),allow_nan=False)+'\n',encoding='utf-8')
def read(file):
    return json.loads(file.read_bytes())
def points(g):
    return [[round(x,3),round(z,3)] for x,z in g.coords]
def curves(g):
    return [s for s in sh.get_parts(g) if s.geom_type=='LineString' and s.length>.01]
osm='https://api.openstreetmap.org/api/0.6/map.json?bbox='+','.join(map(str,cfg['osmEnvelope']))
parcel='https://services.arcgis.com/CWv1abTnC3urn4bV/arcgis/rest/services/berncoparcels_forIDO/FeatureServer/0/query?'+urllib.parse.urlencode(dict(f='geojson',geometry=','.join(map(str,cfg['parcelEnvelope'])),geometryType='esriGeometryEnvelope',inSR=4326,outSR=4326,spatialRel='esriSpatialRelIntersects',outFields='OBJECTID,TAXYR',returnGeometry='true'))
def normalize(cache):
    cache.mkdir(exist_ok=True,parents=True)
    for name,url in [('osm2.json',osm),('parcels.geojson',parcel)]:
        path=cache/name
        if not path.exists():
            path.write_bytes(urllib.request.urlopen(url,timeout=60).read())
    items=read(cache/'osm2.json')['elements']
    nodes={a['id']:local(a['lon'],a['lat']) for a in items if a['type']=='node'}
    parcels={}
    for feature in read(cache/'parcels.geojson')['features']:
        for index,g in enumerate(sh.get_parts(sh.geometry.shape(feature['geometry']))):
            poly=sh.Polygon([local(*p) for p in g.exterior.coords])
            if poly.intersects(box.buffer(18)):
                parcels[str(feature['id'])+'-'+str(index)]=poly
    # Parcels are for validation only. Keep the City's dataset separate from ODbL outputs.
    save(cache/'parcel-check.json',{k:points(g.exterior) for k,g in parcels.items()})
    roofs=read(cache/'roofs.json')
    manual=read(config.path.parent/'ManualOverrides.json')
    buildings=[]; roads=[]; infra=[]; links=defaultdict(list)
    for a in items:
        tags=a.get('tags',{})
        i=str(a['id'])
        kind=tags.get('highway')
        if a['type']=='node':
            if kind in ('stop','give_way','street_lamp','traffic_signals','bus_stop') and box.covers(sh.Point(nodes[a['id']])):
                infra.append(dict(id='n'+i,type=kind,at=nodes[a['id']],source='OSM',confidence='Unverified'))
            continue
        if a['type']!='way': continue
        p=[nodes[j] for j in a['nodes']]
        g=sh.LineString(p)
        if not g.intersects(box.buffer(30)):continue
        if 'building' in tags and g.is_ring:
            poly=sh.Polygon(p)
            c=poly.centroid
            if not box.covers(c): continue
            assert poly.is_valid and poly.area>0, i
            r=roofs.get(i,{})
            record=dict(id=i,source='OSM',version=a['version'],date=a['timestamp'][:10],
                at=points(c)[0],lonLat=wgs(c.x,c.y),outline=p,area=round(poly.area,2),
                use=tags['building'],levels=tags.get('building:levels'),roof=r,
                confidence='Estimated' if r.get('points',0)>20 else 'Unverified',
                appearance='Inferred',reference='HistoricalResearch.md' if i in manual else 'USGS2010',
                history=cfg['epoch'][:4]+' unverified',visualCheck='pending',profile='Ranch',lod='cell',interaction='shell')
            record.update(manual.get(i,{}))
            if record['profile'].startswith('Walter'):record.update(interaction='existing',lod='existing')
            buildings.append(record)
        if kind in ('residential','tertiary','secondary','unclassified','living_street'):
            for j in a['nodes']:
                if box.covers(sh.Point(nodes[j])):links[j].append(i)
            for k,segment in enumerate(curves(g.intersection(box.buffer(24,join_style='mitre')))):
                roads.append(dict(id=i+'-'+str(k),name=tags.get('name',''),line=points(segment),type=kind,
                    width=cfg['streetWidth'],confidence='Estimated',date=a['timestamp'][:10]))
        elif kind in ('footway','service') or 'barrier' in tags or tags.get('leisure')=='swimming_pool':
            for k,s in enumerate(curves(g.intersection(box))):
                infra.append(dict(id='w'+i+'-'+str(k),type=tags.get('footway',tags.get('service',tags.get('barrier',kind or 'pool'))),
                    line=points(s),source='OSM',confidence='Unverified',date=a['timestamp'][:10]))
    graph=[dict(id='n'+str(j),at=nodes[j],roads=sorted(set(ids))) for j,ids in links.items() if len(set(ids))>1]
    terrain=read(cache/'terrain.json')
    trees=[dict(id='c%d_%d'%(round(t['e']*10),round(t['n']*10)),at=grid(t['e'],t['n']),h=t['h'],r=t['r'],confidence='Estimated')
        for t in read(cache/'trees.json') if box.covers(sh.Point(grid(t['e'],t['n'])))]
    for name,data in [('BuildingRegistry',buildings),('Roads',roads),('Junctions',graph),('InfrastructureRegistry',infra),('Canopy',trees),('Terrain',terrain)]:
        save(out/(name+'.json'),data)
    corners=[wgs(*p) for p in box.exterior.coords]
    north_dir=local(*pyproj.Geod(ellps='WGS84').fwd(*anchor,0,100)[:2])
    a,b,c,d=box.bounds
    definition=dict(id=cfg['id'],epoch=cfg['epoch'],crs=32613,inputCrs=4326,bounds=box.bounds,area=box.area,
        geoEnvelope=sh.MultiPoint(corners).bounds,projectedBounds=[E+b,N-c,E+d,N-a],
        origin=[E,N],centre=wgs(*box.centroid.coords[0]),anchor=anchor,anchorInGame=[X,Z],trueNorthXZ=[(north_dir[0]-X)/100,(north_dir[1]-Z)/100],
        altitude='NAVD88 GEOID09',scale=1,axis='X=-grid north, Z=grid east',osm=osm,lidar='NM_Albuquerque_2010',
        acquired=datetime.date.fromtimestamp((cache/'osm2.json').stat().st_mtime).isoformat())
    save(out/'DistrictDefinition.json',definition)
    checks={}
    for b in buildings:
        poly=sh.Polygon(b['outline'])
        overlaps=[(k,g) for k,g in parcels.items() if g.covers(poly.centroid)]
        checks[b['id']]=[(k,round(poly.intersection(g).area/poly.area,3)) for k,g in overlaps]
    save(cache/'parcel-links.json',checks)
    errors=[math.dist(p,local(*wgs(*p))) for p in nodes.values()]
    geod=pyproj.Geod(ellps='WGS84')
    scale=[geod.inv(*wgs(*a),*wgs(*b))[2]/500 for a,b in zip(list(box.exterior.coords),list(box.exterior.coords)[1:])]
    assert max(errors)<.002 and max(abs(d-1) for d in scale)<.001
    print('Coordinate check',definition,'roundtrip',max(errors),'geodesic scales',scale)
    print('buildings, parcels, junctions, roads length, canopy',len(buildings),len(parcels),len(graph),round(sum(sh.LineString(r['line']).intersection(box).length for r in roads),2),len(trees))
    if cfg.get('reference')=='Piermont':
        walter=sh.Polygon(next(b['outline'] for b in buildings if b['id']=='192924027'))
        road=sh.LineString(next(r['line'] for r in roads if r['id'].startswith('14418345-')))
        assert walter.covers(sh.Point(X,Z)) and 14<road.distance(walter)<17 and len(checks['192924027'])==1
        print('Walter bounds, road distance, parcel',walter.bounds,road.distance(walter),checks['192924027'])
    print('coverage',Counter(len(v) for v in checks.values()),'crossing parcels',sum(v[0][1]<.98 for v in checks.values() if v))
    print('road types',Counter(r['type'] for r in roads),'infrastructure',Counter(i['type'] for i in infra))
if __name__=='__main__':
    normalize(Path(sys.argv[1]))
