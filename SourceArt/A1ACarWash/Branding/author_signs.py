"""A1A original signs, editable material library, and Blender-to-Unity material-safe export."""
from pathlib import Path
import bpy,math,json
from mathutils import Vector
src=Path(__file__).resolve().parent
repo=src.parents[2]
art=repo/'Albuquerque/Assets/Art/A1ACarWash'
rec=json.loads((art/'A1AMaterialCatalog.json').read_text(encoding='utf-8-sig'))['materials']
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene
sc.unit_settings.system='METRIC';sc.unit_settings.scale_length=1
bpy.context.preferences.filepaths.save_version=0
def linear(h):x=int(h,16)/255;return x/12.92 if x<=.04045 else ((x+.055)/1.055)**2.4
def color(h):return (*[linear(h[i:i+2]) for i in [1,3,5]],1)
def loadim(p,non=False):
    im=bpy.data.images.load(str(art/p),check_existing=True);im.colorspace_settings.name='Non-Color' if non else 'sRGB'
    im.filepath='//../../Albuquerque/Assets/Art/A1ACarWash/'+p
    return im
def make(r):
    m=bpy.data.materials.new(r['name']);m.use_nodes=True;m.use_fake_user=True
    nd=m.node_tree.nodes;lk=m.node_tree.links;bs=nd.get('Principled BSDF');bs.location=(280,180)
    c=color(r['baseColor']);m.diffuse_color=(*c[:3],r['alpha'])
    bs.inputs['Base Color'].default_value=c;bs.inputs['Alpha'].default_value=r['alpha'];bs.inputs['Metallic'].default_value=r['metallic'];bs.inputs['Roughness'].default_value=1-r['smoothness']
    tc=nd.new('ShaderNodeTexCoord');tc.location=(-920,330);vector=tc.outputs['UV']
    if r['tileX']!=1 or r['tileY']!=1:
        scale=nd.new('ShaderNodeVectorMath');scale.operation='MULTIPLY';scale.inputs[1].default_value=(r['tileX'],r['tileY'],1);lk.new(vector,scale.inputs[0]);vector=scale.outputs[0]
    if r['baseMap']:
        d=nd.new('ShaderNodeTexImage');d.label='Original sRGB albedo / print';d.location=(-680,340);d.image=loadim(r['baseMap']);lk.new(vector,d.inputs['Vector'])
        mult=nd.new('ShaderNodeMixRGB');mult.blend_type='MULTIPLY';mult.inputs[0].default_value=1;mult.inputs[2].default_value=c;mult.location=(-170,330)
        lk.new(d.outputs['Color'],mult.inputs[1]);lk.new(mult.outputs['Color'],bs.inputs['Base Color'])
        if r['surface']=='cutout':lk.new(d.outputs['Alpha'],bs.inputs['Alpha'])
    if r['normalMap']:
        d=nd.new('ShaderNodeTexImage');d.location=(-680,-40);d.label='Tangent normal, linear';d.image=loadim(r['normalMap'],True);lk.new(vector,d.inputs['Vector'])
        n=nd.new('ShaderNodeNormalMap');n.location=(-150,-35);n.inputs['Strength'].default_value=r['normalScale'];lk.new(d.outputs['Color'],n.inputs['Color']);lk.new(n.outputs['Normal'],bs.inputs['Normal'])
    if r['maskMap']:
        d=nd.new('ShaderNodeTexImage');d.location=(-680,-390);d.label='HDRP: R metal, G AO, B detail, A smoothness';d.image=loadim(r['maskMap'],True);d.image.alpha_mode='CHANNEL_PACKED';lk.new(vector,d.inputs['Vector'])
        inv=nd.new('ShaderNodeMath');inv.operation='SUBTRACT';inv.inputs[0].default_value=1;inv.location=(-130,-345);lk.new(d.outputs['Alpha'],inv.inputs[1]);lk.new(inv.outputs[0],bs.inputs['Roughness'])
        sep=nd.new('ShaderNodeSeparateColor');lk.new(d.outputs['Color'],sep.inputs[0]);lk.new(sep.outputs[0],bs.inputs['Metallic'])
    if r['surface'] in ('glass','cutout'):m.surface_render_method='DITHERED'
    if r['emissionIntensity']>0:bs.inputs['Emission Color'].default_value=color(r['emissionColor']);bs.inputs['Emission Strength'].default_value=r['emissionIntensity']
    return m
materials={r['name']:make(r) for r in rec}
brand=bpy.data.collections.new('01 | A1A original signage game export');sc.collection.children.link(brand)
def mesh(n,vs,fs,ms,uv=None):
    me=bpy.data.meshes.new(n);me.from_pydata(vs,[],fs);me.materials.append(materials[ms]);me.update()
    ob=bpy.data.objects.new(n,me);brand.objects.link(ob)
    l=me.uv_layers.new(name='UVMap')
    for f in me.polygons:
        for i in f.loop_indices:
            vid=me.loops[i].vertex_index;v=vs[vid]
            mx=max(range(3),key=lambda j:abs(f.normal[j]))
            t=(v[1],v[2]) if mx==0 else ((v[0],v[2]) if mx==1 else (v[0],v[1]))
            l.data[i].uv=uv[vid] if uv else t
    if n.startswith('COL_'):ob.display_type='WIRE';ob.hide_render=True
    return ob
up=Vector((0,0,1))
def axes(normal):
    n=Vector(normal).normalized();right=up.cross(n).normalized()
    return right,n
def quad(n,center,width,height,normal,mat,uv=None):
    r,norm=axes(normal);c=Vector(center)
    vs=[tuple(c+r*s*width*.5+up*t*height*.5) for s,t in [(-1,-1),(1,-1),(1,1),(-1,1)]]
    o=mesh(n,vs,[(0,1,2,3)],mat,uv or [(0,0),(1,0),(1,1),(0,1)])
    assert o.data.polygons[0].normal.dot(norm)>.999
    return o
def box(n,center,width,depth,height,normal,mat):
    r,norm=axes(normal);c=Vector(center)
    vs=[tuple(c+r*s*width*.5+up*t*height*.5+norm*depth*.5*d) for d in (1,-1) for s,t in [(-1,-1),(1,-1),(1,1),(-1,1)]]
    return mesh(n,vs,[(0,1,2,3),(7,6,5,4),(0,4,5,1),(1,5,6,2),(2,6,7,3),(3,7,4,0)],mat)
def disk(n,center,diameter,depth,normal,mat,face_mat,back_face=False):
    r,norm=axes(normal);c=Vector(center);N=64;radius=diameter*.5
    rim=[r*math.cos(j*math.tau/N)+up*math.sin(j*math.tau/N) for j in range(N)]
    vs=[tuple(c+v*radius+norm*d*depth*.5) for d in (1,-1) for v in rim]
    mesh(n+' | case',vs,[tuple(range(N)),tuple(reversed(range(N,N*2)))]+[(i,i+N,(i+1)%N+N,(i+1)%N) for i in range(N)],mat)
    for direction in ([1,-1] if back_face else [1]):
        nr=norm*direction;rr=r*direction
        verts=[tuple(c+(rr*math.cos(j*math.tau/N)+up*math.sin(j*math.tau/N))*radius+nr*(depth*.5+.002)) for j in range(N)]
        uv=[(.5+.5*math.cos(j*math.tau/N),.5+.5*math.sin(j*math.tau/N)) for j in range(N)]
        mesh(n+' | face '+('front' if direction==1 else 'back'),verts,[tuple(range(N))],face_mat,uv)
# Original individual roof plaques, no letters on the end glazing. Both long sides have correct reading order.
letters='CARWASH';xs=[-21,-15,-9,0,6,12,18]
for side in (-1,1):
    norm=(0,side,0)
    for i,letter in enumerate(letters):
        x=xs[i] if side==-1 else xs[-1-i]
        tag=('South' if side==-1 else 'North')+'_'+str(i+1)+'_'+letter
        y=5.60*side;z=9.83
        box('RoofPlaque_'+tag,(x,y,z),1.06,.105,1.04,norm,'A1B_WhiteEnamel')
        u0=(i*256+3)/2048;u1=((i+1)*256-3)/2048
        quad('RoofLetter_'+tag,(x,y+side*.0545,z),1.055,1.035,norm,'A1B_RoofLetters',[(u0,.012),(u1,.012),(u1,.988),(u0,.988)])
        for k,dx in enumerate((-.32,.32)):
            box('RoofMount_'+tag+str(k),(x+dx,y,9.284),.074,.136,.17,norm,'A1B_SilverTrim')
# Dated A1A roadside pylon, east lot edge in the photographed composition; both sign faces original.
px,py=37.,-16.1
for i,y in enumerate((py-1.65,py+1.65)):
    box('Pylon | upright '+str(i+1),(px,y,2.71),.35,.35,5.18,(-1,0,0),'A1B_BlueSteel')
    box('Pylon | pad '+str(i+1),(px,y,.06),.58,.57,.12,(-1,0,0),'CW_Concrete')
    box('COL_BrandPylon_Post%02d'%(i+1),(px,y,2.71),.35,.35,5.18,(-1,0,0),'A1B_BlueSteel')
    box('COL_BrandPylon_Base%02d'%(i+1),(px,y,.06),.58,.57,.12,(-1,0,0),'CW_Concrete')
    for s in (-1,1):
        for t in (-1,1):
            box('Pylon | foundation anchor %d %d %d'%(i,s,t),(px+s*.22,y+t*.22,.132),.039,.039,.037,(-1,0,0),'A1B_SilverTrim')
box('Pylon | folded cabinet',(px,py,6.36),4.70,.31,2.14,(-1,0,0),'A1B_BlueSteel')
for side in (-1,1):
    quad('Pylon | A1A CAR WASH '+str(side),(px+side*.158,py,6.36),4.63,2.065,(side,0,0),'A1B_PylonFace')
# Period $7.99 round promotional plaque is separate from the main panel, on a discreet cross-strap.
box('Pylon | price cross-strap',(px,py,4.64),3.37,.035,.09,(-1,0,0),'A1B_BlueSteel')
disk('Pylon | period price plate',(px,py,4.64),1.20,.10,(-1,0,0),'A1B_BlueSteel','A1B_Price',True)
# Existing blue welcome canopy and the two authentically round branded discs (not stretched decals).
quad('Canopy | welcome to A1A CARWASH',(28.,-14.110,3.63),5.55,.36,(0,-1,0),'A1B_CanopyFace')
disk('Interior | cashier A1A round badge',(-12.160,-2.95,2.11),1.40,.030,(-1,0,0),'A1B_BlueSteel','A1B_RoundLogo')
disk('Interior | wash exit A1A badge',(24.235,.40,2.15),.86,.030,(-1,0,0),'A1B_BlueSteel','A1B_RoundLogo')
# Exactly the owner-authorized named separate sign meshes and four independent collider proxies.
for ob in brand.objects:
    if ob.name.startswith('COL_'):assert len(ob.data.vertices)==8
    for v in ob.data.vertices:
        assert -38.1<=v.co.x<=38.1 and -19.1<=v.co.y<=19.1 and v.co.z>=-.05,(ob.name,tuple(v.co))
    ob['source']='Original A1A period lettering, hand-modeled support and deterministic PBR maps. See reference register.'
for ob in brand.objects:
    ob.select_set(True)
bpy.context.view_layer.objects.active=next(o for o in brand.objects if o.name.startswith('Pylon | folded'))
bpy.ops.export_scene.fbx(filepath=str(art/'A1ABranding.fbx'),use_selection=True,object_types={'MESH'},apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',axis_forward='-Z',axis_up='Y',use_space_transform=True,bake_space_transform=False,add_leaf_bones=False,bake_anim=False,path_mode='STRIP',embed_textures=False)
# Proof-only studio world: no lights or cameras in FBX.
world=bpy.data.worlds.new('New Mexico render studio');sc.world=world;world.use_nodes=True;world.node_tree.nodes['Background'].inputs[0].default_value=(.51,.64,.79,1);world.node_tree.nodes['Background'].inputs[1].default_value=.55
sc.render.engine='CYCLES';sc.cycles.samples=6;sc.cycles.use_denoising=True;sc.render.threads_mode='FIXED';sc.render.threads=2
sc.view_settings.view_transform='AgX';sc.render.resolution_x=1200;sc.render.resolution_y=720;sc.render.resolution_percentage=100
bpy.ops.wm.save_as_mainfile(filepath=str(src.parent/'A1ABranding.blend'),compress=True,relative_remap=False)
print('A1A_BRANDING_DONE',len(brand.objects),'materials',len(materials),'collider boxes',len([o for o in brand.objects if o.name.startswith('COL_')]))



