"""Audit the local OSM snapshot and normalized data without exporting raw parcel geometry."""
import argparse
import hashlib
import json
import math
from pathlib import Path

import pyproj
import shapely as sh


from district_config import OUTPUT as DATA


def read(path):
    return json.loads(path.read_bytes())


def audit(cache):
    cfg = read(DATA/'DistrictDefinition.json')
    e0, n0 = cfg['origin']
    to_grid = pyproj.Transformer.from_crs(4326, 32613, always_xy=True).transform
    to_wgs = pyproj.Transformer.from_crs(32613, 4326, always_xy=True).transform
    geod = pyproj.Geod(ellps='WGS84')
    bounds = sh.box(*cfg['bounds'])
    corners = [to_wgs(e0+z, n0-x) for x, z in bounds.exterior.coords]
    edges = [geod.inv(*a,*b)[2] for a,b in zip(corners,corners[1:])]

    osm = read(cache/'osm2.json')['elements']
    nodes = {}
    ways = {}
    for item in osm:
        if item['type']=='node':
            e,n = to_grid(item['lon'], item['lat'])
            nodes[item['id']] = (n0-n, e-e0)
        elif item['type']=='way':
            ways[str(item['id'])] = item['nodes']

    buildings = read(DATA/'BuildingRegistry.json')
    roofs = {r['id']:sh.Polygon(r['outline']) for r in buildings}
    if len(roofs)!=len(buildings) or any(not p.is_valid for p in roofs.values()):
        raise ValueError('Duplicate ID or invalid footprint')
    wall = max(math.dist(point, nodes[ref])
               for key, g in roofs.items()
               for point, ref in zip(g.exterior.coords,ways[key],strict=True))
    road_rows = read(DATA/'Roads.json')
    roads = [sh.LineString(r['line']) for r in road_rows]
    road_error = max(line.intersection(bounds).hausdorff_distance(
        sh.LineString([nodes[i] for i in ways[r['id'].split('-')[0]]]).intersection(bounds))
        for line,r in zip(roads,road_rows) if line.intersects(bounds))
    junctions = read(DATA/'Junctions.json')
    junction = max(math.dist(j['at'], nodes[int(j['id'][1:])]) for j in junctions)

    parcels = {k:sh.Polygon(v) for k,v in read(cache/'parcel-check.json').items()}
    covered, selected, fractions = 0, set(), {}
    for k,g in roofs.items():
        matches = [pid for pid,p in parcels.items() if p.covers(g.centroid)]
        if len(matches)!=1:
            raise ValueError('Ambiguous centroid for way '+k)
        selected.add(matches[0])
        lot = parcels[matches[0]]
        covered += int(lot.covers(g))
        fractions[k] = g.intersection(lot).area / g.area
    overlaps = sum(g.area for g in roofs.values())-sh.union_all(list(roofs.values())).area
    controls = {
        'cornerDistancesEllipsoidM':edges,
        'maxProjectionScaleErrorPct':max(abs(d/500-1)*100 for d in edges),
        'maxOsmVertexErrorM':wall, 'maxOsmJunctionErrorM':junction,
        'maxOsmRoadHausdorffCoreM':road_error,
        'footprints':len(roofs), 'overlapAreaM2':round(overlaps,6),
        'roadWaysCore':sum(r.intersects(bounds) for r in roads),
        'roadLengthCoreM':sum(r.intersection(bounds).length for r in roads),
        'roadLengthBufferedM':sum(r.length for r in roads),
        'junctions':len(junctions),
        'lotsCore':sum(g.intersects(bounds) for g in parcels.values()),
        'lotsWithBuffer':len(parcels), 'lotsUsed':len(selected),
        'fullyContained':covered,
        'coverageUnder98Pct':sum(x<.98 for x in fractions.values()),
        'coverageUnder80Pct':sum(x<.80 for x in fractions.values()),
        'lowestCoverageOSMWay':min(fractions,key=fractions.get),
        'lowestCoverage':min(fractions.values()),
        'rawSnapshotSHA256':{f:hashlib.sha256((cache/f).read_bytes()).hexdigest()
                            for f in ('osm.json','osm2.json','source/ept.json')},
    }
    if max(wall, junction, road_error)>.02 or abs(overlaps)>.01 or controls['maxProjectionScaleErrorPct']>.1:
        raise ValueError(controls)
    return controls


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('cache', type=Path)
    result = audit(parser.parse_args().cache)
    print(json.dumps(result, indent=2, allow_nan=False))
