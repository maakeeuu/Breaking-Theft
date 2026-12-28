"""Fit driveway bays and short transverse ridges to independent street-side samples.

Run once with the 2011 NAIP RGB+NIR crop and the local 2010 3DEP cache.
The game only uses metre coordinates, fit residuals and sample counts.
"""
import sys
from pathlib import Path

import numpy as np
from scipy.ndimage import map_coordinates
from scipy.spatial import cKDTree
import shapely as sh
from shapely.geometry.polygon import orient
from shapely.ops import nearest_points
from survey import N, E, wgs, read, save, out, cfg


def cross_gable(c, tangent, normal, width, cloud, heights):
    """A low peak across the street-facing bay plus points on both slopes."""
    if not 4.3 < width < 10.8:
        return
    along = (cloud-c) @ tangent
    back = (c-cloud) @ normal
    inside = (abs(along) < width*.49) & (back > .15) & (back < 4.95)
    if inside.sum() < 15:
        return
    u, v, h = along[inside], back[inside], heights[inside]
    best = None
    # A single sloping roof or an AC unit must not qualify as a gable.
    linear = np.stack((np.ones(len(h)), u, v), axis=1)
    error = np.median(abs(h-linear@np.linalg.lstsq(linear, h, rcond=None)[0]))
    for centre in np.linspace(-width*.135,width*.135,9):
        x = abs(u-centre)
        if min(sum(u < centre-1),sum(u > centre+1),sum(x < 1)) < 3:
            continue
        slope, peak = np.polyfit(x,h,1)
        residual = abs(h-peak-slope*x)
        med = np.median(residual)
        inliers = residual < .23
        if not (-.52 < slope < -.155 and 3.13 < peak < 4.82
                and peak+slope*(width*.5+abs(centre)) > 2.31
                and med < min(.17,.65*error) and inliers.mean() >= .75):
            continue
        if np.ptp(v[inliers]) < 2.7 or (best and med >= best[0]):
            continue
        best = (med, dict(shift=round(float(centre),3), pitch=round(float(-slope),3),
                          peak=round(float(peak),3), depth=round(float(max(v[inliers])),2),
                          samples=int(inliers.sum()), residual=round(float(med),3)))
    return best and best[1]


def survey(cache, crop):
    import tifffile
    with tifffile.TiffFile(crop) as f:
        page = f.pages[0]
        if page.geotiff_tags["GeographicTypeGeoKey"] != 4326:
            raise ValueError("A WGS84 crop is required")
        dx, dz, _ = page.tags[33550].value
        lon0, lat0 = page.tags[33922].value[3:5]
        rgba = page.asarray().astype(float)
    pts = np.load(cache/'points.npy')
    cloud = np.column_stack((N-pts[:,1],pts[:,0]-E))
    t = read(out/'Terrain.json')
    dem = np.array(t['z']).reshape(t['h'],t['w'])
    h = pts[:,2]-map_coordinates(dem,[(N-cloud[:,0]-t['n'])/t['step'],
                                      (E+cloud[:,1]-t['e'])/t['step']],order=1)
    index = cKDTree(cloud)
    streets = sh.union_all([sh.LineString(r['line']) for r in read(out/'Roads.json')])
    buildings = read(out/'BuildingRegistry.json')
    blocks = sh.union_all([sh.Polygon(r['outline']) for r in buildings])
    sh.prepare(blocks)
    home = sh.box(*cfg['protectedLot'])
    data = {}
    for rec in buildings:
        if rec['profile'] != 'Ranch' or not 100 < rec['area'] < 560 or rec['use']=='business':
            continue
        poly = orient(sh.Polygon(rec['outline']),1)
        ids = np.asarray(index.query_ball_point(rec['at'],42),int)
        roof = ids[(h[ids]>2.0)&(h[ids]<5.05)&(pts[ids,6]==1)]
        roof = roof[sh.contains_xy(poly,*cloud[roof].T)]
        result, choices = {}, []
        for i,(a,b) in enumerate(zip(poly.exterior.coords,list(poly.exterior.coords)[1:])):
            length = np.linalg.norm(np.subtract(b,a))
            if length < 4.3:
                continue
            c = np.add(a,b)*.5
            side = np.subtract(b,a)/length
            normal = np.array([side[1],-side[0]])
            road = np.array(nearest_points(sh.Point(c),streets)[1].coords[0])
            if (road-c)@normal < np.linalg.norm(road-c)*.72:
                continue
            ridge = cross_gable(c,side,normal,length,cloud[roof],h[roof])
            if ridge:
                result.setdefault('ridges',{})[str(i)] = ridge
            if length < 5.45:
                continue
            for sign in (-1,1):
                start = c+side*(length*.5-2.85)*sign
                end = np.array(nearest_points(sh.Point(start),streets)[1].coords[0])
                direction = end-start
                dist = np.linalg.norm(direction)
                if not 10.8 < dist < 28 or direction@normal < .9*dist:
                    continue
                path = sh.LineString([start+normal*.3,end])
                if path.intersects(blocks) or path.distance(home)<2.78:
                    continue
                delta = cloud[ids]-start
                v = delta@normal/(direction@normal)
                u = (delta-v[:,None]*direction)@side
                strip = (v*dist > 1.1) & ((1-v)*dist > 7.1)
                centre = strip & (abs(u)<2.17)
                # Class 1 also contains pavement. Exclude first returns above
                # the DEM instead of treating every unclassified hit as a tree.
                hits = ids[centre & (abs(h[ids])<.19) & (pts[ids,6]==1)]
                if len(hits)<11 or np.ptp(v[centre])*dist<2.1:
                    continue
                lon,lat = wgs(*cloud[hits].T)
                rows = ((lat0-lat)/dz).astype(int)
                cols = ((lon-lon0)/dx).astype(int)
                r,g,b,nir,valid = rgba[rows,cols].T
                # Drive concrete has low chroma and no strong NIR growth signal.
                neutral = (abs(r-b)<21)&(r>89)&(nir<r*1.08)&(valid>0)
                reflect = pts[hits,4]
                score = (neutral.mean()*.5+np.mean(reflect>108)*.3+
                         np.clip(1.-np.std(reflect)/55,0,1)*.2)
                score *= 1.-np.mean(h[ids[centre]]>.38)
                choices.append((float(score), i, sign, len(hits), int(neutral.sum())))
        choices.sort(reverse=True)
        if choices:
            score, edge, sign, total, neutral = choices[0]
            coords = list(poly.exterior.coords)
            # Two placements in the same projecting bay can differ by only
            # centimetres. Compare with the next distinct driveway corridor.
            span = np.linalg.norm(np.subtract(coords[edge+1],coords[edge]))
            other = [v[0] for v in choices[1:] if v[1]!=edge or span>7.7]
            margin = score-max(other,default=0)
            if score >= .57 and neutral>=7 and margin >= .135:
                result['apron'] = dict(edge=edge,sign=sign,hits=total,neutral=neutral,
                                        score=round(score,3),margin=round(margin,3))
        if result:
            data[rec['id']]=result
    save(out/'Frontages.json',data)
    print('Sites',len(data),'driveways',sum('apron' in t for t in data.values()),
          'cross ridges',sum(len(t.get('ridges',{})) for t in data.values()))


if __name__ == '__main__':
    survey(Path(sys.argv[1]), Path(sys.argv[2]))
