"""Read only measured return positions and relative intensities. No image sampling."""
import numpy as np
from scipy.ndimage import map_coordinates
from scipy.spatial import cKDTree
from survey import *
pts=np.load(Path(sys.argv[1])/'points.npy')
x,z=N-pts[:,1],pts[:,0]-E
west,south,east,north=box.bounds
mask=(x>=west-16)&(x<=east+16)&(z>=south-16)&(z<=north+16)
pts=pts[mask]; x,z=x[mask],z[mask]
cloud=np.column_stack((x,z))
terrain=read(out/'Terrain.json')
dem=np.array(terrain['z']).reshape(terrain['h'],terrain['w'])
h=pts[:,2]-map_coordinates(dem,[(N-x-terrain['n'])/2,(E+z-terrain['e'])/2],order=1)
ground=pts[:,3]==2
# Median per two-metre square for driveway scoring. Only the intensity channel.
tiles=defaultdict(list)
for xx,zz,k in zip(x[ground],z[ground],pts[ground,4]):
    tiles[int(xx//2)*2+1,int(zz//2)*2+1].append(k)
returns=[[xx,zz,int(np.median(v))] for (xx,zz),v in sorted(tiles.items())]
buildings=read(out/'BuildingRegistry.json')
study={}
index=cKDTree(cloud)
for rec in buildings:
    poly=sh.Polygon(rec['outline']).buffer(-1.35)
    near=np.array(index.query_ball_point(rec['at'],math.sqrt(rec['area'])*1.6),int)
    inside=sh.contains_xy(poly,x[near],z[near])&(h[near]>2)&(pts[near,5]==1)
    ids=near[inside]
    if len(ids)<25:continue
    report=dict(median=int(np.median(pts[ids,4])),fixtures=[])
    # Require a cluster projecting above the local roof. Trees often give multiple returns.
    high=ids[(h[ids]>np.percentile(h[ids],90)+.38)&(pts[ids,6]==1)]
    if 3<=len(high)<=14:
        dims=np.ptp(cloud[high],axis=0)
        if max(dims)<2.05 and min(dims)>.29 and np.ptp(h[high])<.64:
            cx,cz=np.mean(cloud[high],axis=0)
            report['fixtures'].append([round(float(v),2) for v in [cx,cz,*np.clip(dims+.27,.6,1.52),np.clip(np.mean(h[high])-np.percentile(h[ids],90),.43,1.25)]])
    study[rec['id']]=report
# A low irregular cluster may be vegetation. Do not turn isolated objects into shrubs.
low=(h>.38)&(h<2.5)&(pts[:,5]==1)&(pts[:,3]==1)
candidates=np.flatnonzero(low)
shrubs=[]
for i in candidates:
    a,b=cloud[i]
    if not box.covers(sh.Point(a,b)):continue
    ids=index.query_ball_point(cloud[i],1.6)
    if np.sum(low[ids])<3 or np.max(h[ids])>2.65 or np.std(h[ids][low[ids]])<.21:continue
    g=cloud[ids][low[ids]]
    w=np.ptp(g,axis=0)
    if min(w)<.38:continue
    cx,cz=np.mean(g,axis=0)
    if any((cx-u)**2+(cz-v)**2<3.6 for u,v,_,_ in shrubs):continue
    shrubs.append([round(float(v),2) for v in (cx,cz,np.clip(np.mean(w)*.62,.45,1.29),np.percentile(h[ids],91))])
save(out/'SiteEvidence.json',dict(returns=returns,roofs=study,shrubs=shrubs))
print('Intensity cells, roofs, fixtures, shrubs',len(returns),len(study),sum(bool(r['fixtures']) for r in study.values()),len(shrubs))
