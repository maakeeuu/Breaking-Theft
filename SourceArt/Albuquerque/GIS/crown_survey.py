"""Fit an eight-direction canopy envelope to NM_Albuquerque_2010 returns."""
import sys
from pathlib import Path
import numpy as np
import shapely as sh
from scipy.ndimage import map_coordinates
from scipy.spatial import cKDTree
from survey import N,E,read,save,out

def survey(cache):
    pts=np.load(cache/'points.npy')
    x,z=N-pts[:,1],pts[:,0]-E
    dem=read(out/'Terrain.json')
    land=np.array(dem['z']).reshape(dem['h'],dem['w'])
    h=pts[:,2]-map_coordinates(land,[(N-x-dem['n'])/dem['step'],(E+z-dem['e'])/dem['step']],order=1)
    crowns=read(out/'Canopy.json')
    origins=np.array([r['at'] for r in crowns])
    buildings=sh.union_all([sh.Polygon(b['outline']) for b in read(out/'BuildingRegistry.json')]).buffer(.45)
    sh.prepare(buildings)
    usable=(h>1.3)&(pts[:,5]==1)&(pts[:,3]==1)&~sh.contains_xy(buildings,x,z)
    xy=np.column_stack((x[usable],z[usable]))
    height=h[usable]
    distance,owner=cKDTree(origins).query(xy)
    fits={}
    for i,crown in enumerate(crowns):
        radius=crown['r']
        high=crown['h']
        mask=(owner==i)&(distance<1.32*radius)&(height>.30*high)&(height<high*1.14)
        if mask.sum()<18:continue
        x,z=(xy[mask]-origins[i]).T
        d=distance[mask]/radius
        y=height[mask]/high
        theta=np.arctan2(z,x)
        sectors=[]
        for angle in np.linspace(0,2*np.pi,8,endpoint=False):
            part=np.cos(theta-angle)>.75
            if part.sum()<4:
                sectors.append(None)
                continue
            sectors.append([round(float(np.quantile(d[part],.90)),3),
                            round(float(np.quantile(y[part],.80)),3)])
        if sectors.count(None)<=3:
            fits[crown['id']]=dict(sectors=sectors,samples=int(mask.sum()))
    save(out/'CrownShapes.json',fits)
    print('Measured crown shapes',len(fits))

if __name__=='__main__':
    survey(Path(sys.argv[1]))
