"""Blender 5.3. Rebuild the street fleet, or proof selected models without exporting."""
import sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).parent))
from rolling import *
from lighting import nose,tail
from upholstery import cabin
from finishes import Finishes
from occupant import polish,seated

def finishes(kit):
    for i,col in enumerate(('922824','183749','D5D0C2','36514B','9C9890','9B7F58','16171D','61212F','BDC9D1','453B34','757A7C','293349')):
        kit.material('Enamel'+str(i),col,.46,.814)
    kit.material('Belt','1D2023',.065,.375)
    kit.material('Chrome','E2E2DE',.94,.88)
    kit.material('Alloy','ACACA9',.61,.626)
    kit.material('Rotor','595757',.72,.544)
    kit.material('Tread','242325',.01,.248)
    kit.material('Shade','0C0D10',.015,.198)
    kit.material('Cabin','61594F',.015,.26)
    kit.material('Fabric','796F65',.01,.212)
    kit.material('Wood','503122',.18,.679)
    kit.material('Demist','513721',.35,.476)
    kit.material('Laminate','24373B',.24,.926,alpha=.324)
    kit.material('ShadeGlass','151D25',.25,.931,alpha=.674)
    kit.material('Tint','162531',.28,.884)
    kit.material('Optic','ACBCC8',.36,.942,alpha=.215)
    kit.material('Reflect','E1E3DF',.57,.832)
    kit.material('ReflectLit','FFE0BC',.15,.66,glow=920)
    kit.material('Lens','AF1113',.24,.804)
    kit.material('Marker','7A1318',.22,.671)
    kit.material('Recess','35353A',.28,.434)
    kit.material('Running','C6140B',.09,.71,glow=5.8)
    kit.material('Stop','F71006',.12,.71,glow=47)
    kit.material('Left','DA6B10',.14,.794)
    kit.material('Right','DA6B10',.14,.794)
    kit.material('Turn','FF790C',.09,.78,glow=108)
    for k in range(8):kit.material('Seal'+str(k),'FFFFFF',.06,.37,tex='Art/StreetLife/Plate'+str(k)+'.png')
    kit.material('Skin','FFFFFF',0,.27,tex='Art/NpcCharacters/Male/Textures/NPM_Skin_Base.png')
    kit.material('Shirt','FFFFFF',0,.18,tex='Art/NpcCharacters/Male/Textures/NPM_Henley_Base.png')
    kit.material('Linen','899184',0,.24)
    kit.material('Iris','FFFFFF',0,.41,tex='Art/NpcCharacters/Male/Textures/NPM_Eye_Base.png')

def links(b,kit):
    c=b.c
    for axle,y in [('Rear',c.rear),('Front',c.front)]:kit.point(c.name+axle,(b.track,y,c.radius))
    kit.point(c.name+'Seat',c.seat)
    kit.point(c.name+'Head',(c.head[0],b.l+.019,c.head[1]))
    belt=b.belt(0)-.027
    kit.box(c.name,(0,0,(belt+c.sill)*.5),(c.width-.072,c.length-.049,belt-c.sill))
    a,r,f,z=c.glass
    lo=mix(a,r,.27);hi=mix(z,f,.36)
    kit.box(c.name,(0,(lo+hi)*.5,(c.height+belt)*.5-.026),
            (c.width-(.342 if b.car else .267),hi-lo,c.height-belt-.046))

def model(b,kit,x,lod):
    g=Part(lod)
    flanks(b,g)
    caps(b,g)
    panels(b,g)
    greenhouse(b,g)
    nose(b,g)
    tail(b,g)
    cabin(b,g)
    if lod:fixed_wheels(b,g)
    c=b.c
    body=kit.put(c.name+str(lod),g,(x,0,0),hidden=lod>0)
    polish(body.data,39)
    if lod:
        # Collapse interior edges first. Keep lamp islands and window borders
        # attached to the same corners as the high-resolution parts.
        modifier=body.modifiers.new('Distance simplification','DECIMATE')
        modifier.ratio=.58 if lod==1 else .61
        modifier.use_collapse_triangulate=True
        body.hide_set(False)
        bpy.context.view_layer.objects.active=body
        bpy.ops.object.modifier_apply(modifier=modifier.name)
        body.hide_set(True)
    body['base_metres']=c.front-c.rear
    body['design_length_metres']=c.length
    if not lod:
        for i,m in enumerate(body.data.materials):
            if m.name==PAINT:body.material_slots[i].link='OBJECT';body.material_slots[i].material=kit.materials['Enamel'+str(c.colour)]
        rim=kit.put(c.name+'Wheel0',wheel(b),(x+b.track,c.rear,c.radius))
        polish(rim.data,34)
        for s,y in ((-1,c.rear),(-1,c.front),(1,c.front)):
            ob=bpy.data.objects.new(c.name+' wheel',rim.data)
            ob.location=(x+b.track*s,y,c.radius)
            if s<0:ob.rotation_euler.z=pi
            kit.scene.collection.objects.link(ob)
    print(c.name,lod,'panels',len(g.f),flush=True)

def build():
    args=sys.argv[sys.argv.index('--')+2:]
    proof=bool(args)
    kit=Kit('Fleet')
    finishes(kit)
    occupant=seated(kit) if not proof or 'driver'in args else None
    for i,c in enumerate(m for m in models if not proof or m.name in args or 'all'in args):
        b=Lines(c)
        links(b,kit)
        x=i*4.75
        for lod in range(1 if proof else 3):model(b,kit,x,lod)
        if occupant:
            o=bpy.data.objects.new(c.name+' driver',occupant.data)
            o.location=V(c.seat)+X*x
            kit.scene.collection.objects.link(o)
    if proof:bpy.ops.wm.save_as_mainfile(filepath=str(file_arg()),compress=True,relative_remap=False)
    else:
        kit.finish_atlas=Finishes(kit)
        kit.save(file_arg())

if __name__=='__main__':build()
