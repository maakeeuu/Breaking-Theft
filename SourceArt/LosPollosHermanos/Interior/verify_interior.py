"""Blender background audit: reimport shipped FBX, dimensional round-trip, gameplay clearance, optional combined native renders; never edits a production asset."""
import bpy, json, math, sys, hashlib
from pathlib import Path
from mathutils import Vector
src=Path(__file__).resolve().parent
art=src.parents[2]/'Albuquerque/Assets/Art/LosPollos'
pr=src/'Preview'
def origin(o):return o.matrix_world.translation.copy()
def ident(v):return tuple(round(float(c),6) for c in v)
def hull(ps):
    a=sorted(set(ps))
    def cross(o,a,b):return (a[0]-o[0])*(b[1]-o[1])-(a[1]-o[1])*(b[0]-o[0])
    def half(s):
        h=[]
        for p in s:
            while len(h)>1 and cross(h[-2],h[-1],p)<=1.e-10:h.pop()
            h.append(p)
        return h
    return half(a)[:-1]+half(a[::-1])[:-1]
def dist(a,b,p):
    x,y=b[0]-a[0],b[1]-a[1];t=max(0,min(1,((p[0]-a[0])*x+(p[1]-a[1])*y)/(x*x+y*y)))
    return math.hypot(p[0]-a[0]-x*t,p[1]-a[1]-y*t)
def sdist(h,p):
    e=list(zip(h,h[1:]+h[:1]));d=min(dist(a,b,p) for a,b in e)
    return -d if all((b[0]-a[0])*(p[1]-a[1])-(b[1]-a[1])*(p[0]-a[0])>=0 for a,b in e) else d
def sh(p):return hashlib.sha256(p.read_bytes()).hexdigest()
bpy.ops.wm.open_mainfile(filepath=str(src/'CustomerDining.blend'))
expected={o.name:origin(o) for o in bpy.data.objects if o.type=='EMPTY'}
bpy.ops.wm.read_factory_settings(use_empty=True)
imp=art/'Interior.fbx'
bpy.ops.import_scene.fbx(filepath=str(imp),use_image_search=False)
by={o.name:o for o in bpy.context.scene.objects}
base=origin(by['LP_ORIGIN_DIN']);right=(origin(by['LP_RIGHT_DIN'])-base);inner=(origin(by['LP_IN_DIN'])-base);up=right.cross(inner)
assert abs(right.length-1)+abs(inner.length-1)+abs(up.length-1)<1e-4
def frame(v):
    v-=base
    return Vector((v.dot(right),v.dot(inner),v.dot(up)))
max_err=max((frame(origin(by[n]))-v).length for n,v in expected.items())
assert max_err<0.0005,(max_err,[(n,ident(frame(origin(by[n]))),ident(v)) for n,v in expected.items() if (frame(origin(by[n]))-v).length>.0005][:4])
proxy={};deg=[];tri_ct=0;worst=100;uv=0
for n,o in by.items():
    if o.type!='MESH':continue
    M=o.matrix_world;v=[frame(M@w.co) for w in o.data.vertices]
    assert all(all(math.isfinite(a) for a in v0) for v0 in v),n
    if n.startswith('COL_'):
        u=set(ident(p) for p in v);assert len(u)==8,(n,len(u));z=[p[2] for p in u];proxy[n]=(hull([(p[0],p[1]) for p in u]),min(z),max(z));continue
    assert o.data.uv_layers.active is not None,n
    o.data.calc_loop_triangles()
    for tr in o.data.loop_triangles:
        a,b,c=(v[i] for i in tr.vertices);area=.5*(b-a).cross(c-a).length;worst=min(worst,area);tri_ct+=1
        if area<1e-10:deg.append([n,tr.index,area])
    uv+=len(o.data.uv_layers.active.data)
def walk(zlo,zhi,p):
    return min((sdist(h,p),n) for n,(h,low,high) in proxy.items() if high>=zlo and low<=zhi)
routes=[(n,v) for n,v in sorted(expected.items()) if n.startswith('QA_WALK_')]
res=[]
for idx,((na,pa),(nb,pb)) in enumerate(zip(routes,routes[1:])):
    step=max(1,math.ceil((pb-pa).length/.015))
    # Vertical column from feet to crown is more conservative than rounded controller caps.
    # Includes table surfaces as well as seats; here the moving BOH leaf sits beyond marker 18.
    nearest=min((walk(.117,1.92,(a.x,a.y))[0],j,walk(.117,1.92,(a.x,a.y))[1]) for j in range(step+1) for a in [pa.lerp(pb,j/step)])
    res.append(dict(segment=na+' to '+nb,samples=step+1,nearestSolid=nearest[2],axisDistance_m=round(nearest[0],6),clearAfterRadius030_m=round(nearest[0]-.30,6)))
seats=[n for n in expected if n.startswith('SEAT_')]
seaterr=max(abs((expected['FACE_'+n[5:]]-expected[n]).length-.35) for n in seats)
materialsrc=json.loads((art/'Interior.materials.json').read_text(encoding='utf-8-sig'))['materials']
absent=[v[k] for v in materialsrc for k in ('baseMap','normalMap','maskMap') if v.get(k) and not (art/v[k]).is_file()]
assert not absent,absent
ins=[m.name for m in bpy.data.materials if m.name.startswith('LPD_')]
defined={m['name'] for m in materialsrc}
unknown=[m for m in ins if m not in defined];assert not unknown,unknown
# Parent validation occurs after an FBX roundtrip, not only in the source.
assert by['DinServiceLeaf'].parent==by['DOOR_BOHENTRY']
assert by['COL_DOOR_BOHENTRY_Leaf'].parent==by['DOOR_BOHENTRY']
assert by['TIP_BOHENTRY'].parent==by['DOOR_BOHENTRY']
report=dict(fbxSha256=sh(imp),sourceBlendSha256=sh(src/'CustomerDining.blend'),blender=bpy.app.version_string,registrationAnchors=[ident(right),ident(inner),ident(up)],roundTripMarkers=len(expected),markerWorstError_m=max_err,visibleTriangles=tri_ct,minimumTriArea_m2=worst,smallFacesAtAreaUnder1Em10=len(deg),tinyDetails=deg[:5],UVLoopCoords=uv,seatMarkerFacingColliderSets=len(seats),proxyCount=len(proxy),doorRegistered=True,materials=len(materialsrc),missingInputs=absent,clearanceLimitations='Dining-module solids only. Eight walk stops surveyed in 1.5 cm increments. Exterior leaf, parking, full controller, accessibility, and actual frame timing require Unity.',walkRouteTest=res)
(src/'RoundTripAudit.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
print('DINING_ROUND_TRIP',json.dumps(report),flush=True)
if '--composite' not in sys.argv:sys.exit(0)
bpy.ops.wm.open_mainfile(filepath=str(src/'CustomerDining.blend'))
sc=bpy.context.scene
for name,p in [('Exterior',src.parent/'Exterior'/'LosPollosExterior.blend'),('BOH',src.parent/'Kitchen'/'KitchenAndOffice.blend')]:
    with bpy.data.libraries.load(str(p),link=False) as (ins,outs):
        outs.objects=[n for n in ins.objects if not n.startswith(('PREVIEW','REVIEW','Review','QA_','COL_', 'COLM_'))]
    col=bpy.data.collections.new('Combined review '+name);sc.collection.children.link(col)
    for o in outs.objects:
        if o and o.type in ('MESH','EMPTY') and not o.hide_render:col.objects.link(o)
sc.render.resolution_x=832;sc.render.resolution_y=472;sc.render.resolution_percentage=100;sc.cycles.samples=6
sun=bpy.data.lights.new('Composite daylight','SUN');sun.energy=2.1;sun.angle=.04;s=bpy.data.objects.new('Composite sunlight',sun);sc.collection.objects.link(s);s.rotation_euler=Vector((.47,.66,-.91)).to_track_quat('-Z','Y').to_euler()
for idx,c in enumerate(('Archive dining overview','Approach to menus','Window banquette')):
    sc.camera=bpy.data.objects[c];sc.render.filepath=str(pr/('Combined%02d.png'%idx));bpy.ops.render.render(write_still=True)
print('COMPLETE rendering in-memory combined architectural sources; no FBX changes.',flush=True)
