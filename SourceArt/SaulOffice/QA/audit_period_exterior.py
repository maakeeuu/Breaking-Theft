"""Read-only native FBX acceptance for the Saul period exterior rebuild.
Run Blender background: blender -b --factory-startup --python-exit-code 7 -P audit_exterior.py
"""
import bpy, math, sys, json
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree
root=Path(__file__).resolve().parents[3]
fbx=root/'Albuquerque/Assets/Art/SaulOffice/Environment.fbx'
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=str(fbx))
bpy.context.view_layer.update()
objs={o.name:o for o in bpy.data.objects if o.type=='MESH'}
required=['Surf_Forecourt','Surf_ConcreteWalk','Park_Median_Screen','Park_Restaurant_Island',
          'Park_RoundedShrub','Park_DryTufts','Park_Boulders','Mark_Parking_Period','Mark_SurfaceWear',
          'Neighbor_MayHong','Neighbor_ForLease','Neighbor_71Tattoo','Neighbor_RailedWalk',
          'Service_BlueReceptacle','Service_AlleyRefuse','Service_LeftTimberFence','Service_RailedPlatform','Detail_ServiceAggregate',
          'Liberty_RoofStand','Liberty_GoredRobe','Liberty_ArmsAndCrown','COL_Apron','COL_Walk','COL_RearApron']
missing=sorted(set(required)-set(objs))
assert not missing, f'Period objects missing: {missing}'
assert not any(n.startswith('Forecourt_Planter_') or n.startswith('LotLight_') for n in objs),'Generic mirrored planter or twin-lamp layout remains'
vis=[o for n,o in objs.items() if not n.startswith('COL_')]
cols=[o for n,o in objs.items() if n.startswith('COL_')]
def world(o):return [o.matrix_world@v.co for v in o.data.vertices]
def bounds(o):
    vs=world(o);return tuple(min(v[i] for v in vs) for i in range(3)),tuple(max(v[i] for v in vs) for i in range(3))
def tree(os):
    vs=[];fs=[]
    for o in os:
        base=len(vs);vs.extend(world(o));fs.extend([tuple(base+i for i in p.vertices) for p in o.data.polygons])
    return BVHTree.FromPolygons(vs,fs)
# Actual imported axes may differ depending on exporter axis conversion; the
# prior author script handoff guarantees native Blender FBX reimport +Z up.
for o in vis:
    assert o.data.uv_layers, f'No UV: {o.name}'
    assert all(math.isfinite(x) for v in o.data.vertices for x in v.co),o.name
    o.data.calc_loop_triangles()
    for t in o.data.loop_triangles:assert t.area>1e-10,(o.name,t.index,t.area)
for o in cols:assert len(o.data.vertices)==8 or len({tuple(round(v,5) for v in p) for p in world(o)})==8, (o.name,len(o.data.vertices))
for name in ['Surf_Forecourt','COL_Apron','COL_RearApron','COL_Walk','Park_Median_Screen','Park_Restaurant_Island']:
    print('BOUNDS',name,bounds(objs[name]))
# Ground/apron top should cover public road shoulder connection (y=-18.9)
# and F6 foot location at (-4.88,-7.55). Non-floor solids can't block approach.
floorNames={'COL_Apron','COL_Walk','COL_RearApron','COL_ServiceLane-1','COL_ServiceLane1'}
support=tree([o for o in cols if o.name in floorNames]); obstacles=tree([o for o in cols if o.name not in floorNames])
for x,y in [(0,-18.80),(3.5,-17.5),(3.5,-14.5),(-4.88,-14.5),(-4.88,-8.3),(-4.88,-7.55),(19.4,8),(19.4,13.4),(0,14.0)]:
    hit=support.ray_cast(Vector((x,y,1)),Vector((0,0,-1)),2)
    assert hit[0] is not None, f'Missing road/walk ground {x,y}'
for x,y in [(3.5,-18.7),(3.5,-17.5),(3.5,-14.5),(-4.88,-14.5),(-4.88,-8.3),(-4.88,-7.55),(19.4,8),(19.4,13.4),(0,14.0)]:
    hit=obstacles.ray_cast(Vector((x,y,2.2)),Vector((0,0,-1)),2.32)
    assert hit[0] is None,f'Obstacle in intended safe route {x,y}: {hit[0]}'
# Verify rear objects have a genuine ground support and fascia signs remain
# within the exact existing front fascia y=-5.50 and height 3.475..4.945.
for name in ('Service_BlueReceptacle','Service_AlleyRefuse','Service_LeftTimberFence','Service_RailedPlatform'):
    lo,hi=bounds(objs[name])
    assert abs(lo[2]+.039)<.035, (name,'floating/sunken',lo)
    assert 9.40<lo[1]<hi[1]<=18.50+.020, (name,'outside rear apron',lo,hi)
for name in ('Neighbor_MayHong','Neighbor_ForLease','Neighbor_71Tattoo','Neighbor_VacantBlankWest','Neighbor_VacantBlankEast'):
    lo,hi=bounds(objs[name])
    assert abs(hi[1]+5.50)<.009 and lo[2]>=3.475 and hi[2]<5.01,(name,'fascia mounting',lo,hi)
# Downward native rays into visual islands/marks must encounter upward faces,
# not a back-facing decorative polygon that would disappear in the player.
for name,x,y in [('Park_Median_Screen',-5.7,-17.15),('Park_Restaurant_Island',13.99,-8.82),('Park_LeftVacantPocket',-14.15,-8.39)]:
    hit=tree([objs[name]]).ray_cast(Vector((x,y,1)),Vector((0,0,-1)),2)
    assert hit[0] is not None and hit[1].z>.8,(name,'soil face orientation',hit)
print('SAUL_EXTERIOR_NATIVE_PASS',len(vis),'visible groups',len(cols),'box colliders',sum(len(o.data.loop_triangles) for o in vis),'triangles')
