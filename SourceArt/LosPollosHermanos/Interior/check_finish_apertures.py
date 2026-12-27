"""Cross-asset clearance check on the exported FBXs. No write to Assets."""
import bpy, hashlib, json
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree
src=Path(__file__).resolve().parent
folder=src/'Temp'/'Finish'
art=src.parents[2]/'Albuquerque/Assets/Art/LosPollos'
def ref(path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(path),use_image_search=False)
    obs={o.name:o for o in bpy.context.scene.objects}
    def world(o,p):return o.matrix_world@p
    def pv(v):return tuple(round(float(c),6) for c in v)
    collisions={n:[pv(world(o,v.co)) for v in o.data.vertices] for n,o in obs.items() if n.startswith('COL_')}
    marks={n:pv(o.matrix_world.translation) for n,o in obs.items() if o.type=='EMPTY'}
    k=obs['Dining architecture__Wainscot'];verts=[world(k,v.co) for v in k.data.vertices]
    geo=BVHTree.FromPolygons(verts,[list(p.vertices) for p in k.data.polygons])
    return collisions,marks,geo
c0,m0,_=ref(art/'Interior.fbx')
c1,m1,s=ref(folder/'Interior.fbx')
assert c0==c1 and m0==m1,'candidate modifies contact geometry or interaction anchors'
samples=0;walls=0;openings=[]
def hole(n,axis,wall,u0,u1,z0,z1,sgn,isdoor=False):
    global samples,walls
    normal=Vector((sgn,0,0) if axis=='x' else (0,sgn,0))
    def hit(u,z):
        start=Vector((wall+sgn*.26,u,z) if axis=='x' else (u,wall+sgn*.26,z))
        return s.ray_cast(start,-normal,.45)
    # Edge-inclusive ordinary-window test; point ray only, tests no visual blockage. Integration checks independent panes.
    for fx in (.04,.15,.50,.85,.96):
        for fz in (.04,.20,.50,.80,.96):
            a=hit(u0+(u1-u0)*fx,z0+(z1-z0)*fz);assert a[0] is None,(n,fx,fz,a[0]);samples+=1
    for z in ((z1+.1,) if isdoor else (z0-.10,z1+.10)):
        a=hit((u0+u1)/2,z);assert a[0] is not None and a[1].dot(normal)>.99,(n,z,'plaster continuity',a[0]);walls+=1
    openings.append(n)
for sign,d in [(-1,'L'),(1,'R')]:
    for j,c in enumerate([-.65,.5,1.65,2.80]):hole('FLANK_'+d+str(j+1),'x',sign*7.065,c-.39,c+.39,.90,2.34,-sign)
    for j,c in enumerate(sorted((sign*2.62,sign*4.32))):hole('RECESS_'+d+str(j+1),'y',-3.30,c-.447,c+.447,.90,2.34,1)
    hole('CENTRAL_RETURN_'+d,'x',sign*1.52,-4.225-.305,-4.225+.305,.90,2.34,-sign)
    hole('PORCH_ENTRY_'+d,'x',sign*5.38,-4.74,-3.72,.115,2.235,sign,isdoor=True)
    c=sign*.85;hole('CENTRAL_'+d,'y',-4.82,c-.447,c+.447,.90,2.34,1)
result={'modelA':hashlib.sha256((art/'Interior.fbx').read_bytes()).hexdigest(),'modelB':hashlib.sha256((folder/'Interior.fbx').read_bytes()).hexdigest(),'identicalColliderCoordinates':len(c1),'identicalMarkerWorldPositions':len(m1),'distinctApertures':len(openings),'unobstructedRays':samples,'inwardWallNormalsAndCasings':walls,'openings':openings,'engine':'Blender FBX import, directed BVH ray casts on actual new interior finish mesh; not runtime bullet or dynamic simulation.'}
(folder/'FinishApertureAudit.json').write_text(json.dumps(result,indent=2),encoding='utf-8')
print('DINING_FINISH_AND_APERTURES_VALIDATED',json.dumps(result))

