"""Original Saul office print shop, materials, FBX and editable Blender source. Run with Blender 5.3."""
from pathlib import Path
import bpy, ast, json, os, sys, struct, zlib, math
import numpy as np
from mathutils import Vector
src=Path(__file__).resolve().parent
repo=src.parents[2]
art=repo/'Albuquerque/Assets/Art/SaulOffice';tex=art/'Textures'
tex.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene
bpy.context.preferences.filepaths.save_version=0
sc.unit_settings.system='METRIC';sc.unit_settings.scale_length=1
# Generate seamless height and grain in continuous tile space; pack tangential slopes and Unity masks.
N=512
Y,X=np.mgrid[0:N,0:N].astype(np.float32)/N
rng=np.random.default_rng(1282009)
def noise(nx,ny=None):
    if ny is None: ny=nx
    field=rng.random((ny,nx),dtype=np.float32)*2-1; u=X*nx;v=Y*ny; ix=u.astype(int);iy=v.astype(int);a=u-ix;b=v-iy
    a=a*a*(3-2*a);b=b*b*(3-2*b)
    return (field[iy%ny,ix%nx]*(1-a)+field[iy%ny,(ix+1)%nx]*a)*(1-b)+(field[(iy+1)%ny,ix%nx]*(1-a)+field[(iy+1)%ny,(ix+1)%nx]*a)*b
def fbm():return .47*noise(4)+.24*noise(10)+.17*noise(29)+.12*noise(84)
def png(path,arr):
    arr=np.ascontiguousarray(np.uint8(np.clip(arr,0,255)));h,w,c=arr.shape
    # sub filters, lossless deterministic RGB/RGBA
    delta=arr.copy();delta[:,1:,:]=(arr[:,1:,:]-arr[:,:-1,:]);raw=b''.join(b'\x01'+r.tobytes() for r in delta)
    def chk(k,v):return struct.pack('>I',len(v))+k+v+struct.pack('>I',zlib.crc32(k+v)&0xffffffff)
    path.write_bytes(b'\x89PNG\r\n\x1a\n'+chk(b'IHDR',struct.pack('>IIBBBBB',w,h,8,2 if c==3 else 6,0,0,0))+chk(b'IDAT',zlib.compress(raw,8))+chk(b'IEND',b''))
def export_surface(kind,h,a,s,m,sk):
    h=h.astype(float)
    vv=np.broadcast_to(s,h.shape)
    rgb=np.zeros((N,N,3));base=np.array(sk,float)
    for k in range(3):rgb[:,:,k]=base[k]+a
    png(tex/('ST_'+kind+'_Base.png'),rgb)
    du=(np.roll(h,-1,axis=1)-np.roll(h,1,axis=1))*.5
    # rows increase downward -> positive green (Y+) faces negative texture height differences at row+.
    dv=(np.roll(h,-1,axis=0)-np.roll(h,1,axis=0))*.5
    sl=np.stack((-du,dv,np.ones_like(du)),axis=2);sl/=np.sqrt((sl**2).sum(axis=2))[...,None]
    png(tex/('ST_'+kind+'_Normal.png'),(sl*.5+.5)*255+.5)
    occ=1-np.clip((np.roll(h,1,0)+np.roll(h,-1,0)+np.roll(h,1,1)+np.roll(h,-1,1)-4*h),0,1.3)*.035
    png(tex/('ST_'+kind+'_Mask.png'),255*np.stack((np.full_like(h,m),occ,np.ones_like(h),np.clip(vv,.02,.97)),axis=2)+.5)
for kind in ['Stucco','Coat','Brushed','Concrete','Roof','Asphalt','Velour','Veneer','Leather','Vinyl','Carpet']:
    macro=fbm();mid=noise(64);fine=rng.normal(0,.27,(N,N));q=noise(150)
    if kind=='Stucco':
        pits=np.maximum(-q-.41,0);h=.86*mid+.32*q+.23*fine-1.6*pits;a=6*macro+2.7*mid+2*fine-17*pits;ss=.18+.035*macro;m=0;base=(245,244,241)
    elif kind=='Coat':
        orange=noise(128);h=.18*orange+.15*mid;a=4.5*macro+2*orange+.8*fine;ss=.34+.055*macro;m=0;base=(248,247,246)
    elif kind=='Brushed':
        brushes=noise(3,194);h=.12*brushes+.09*fine;a=2.2*macro+5.4*brushes+1.6*fine;ss=.57+.085*brushes+.045*macro;m=.72;base=(247,247,247)
    elif kind=='Concrete':
        aggregate=np.maximum(.23-q,0);pore=np.maximum(-mid-.59,0)
        h=.64*mid+.40*q-2.4*pore+.35*fine;a=12*macro+3.1*mid+4*aggregate-27*pore+2*fine;ss=.13+.028*macro;m=0;base=(239,238,235)
    elif kind=='Roof':
        grit=noise(188);h=.36*grit+.18*fine+.12*mid;a=8*macro+6*grit+2.1*fine;ss=.17+.028*mid;m=0;base=(241,239,237)
    elif kind=='Asphalt':
        chips=np.maximum(q+.13,0);pits=np.maximum(-q-.18,0);h=.8*q+.77*chips-1.4*pits+.32*fine
        a=11*macro+8*mid+20*chips-15*pits+7*fine;ss=.084+.04*chips;m=0;base=(233,232,231)
    elif kind=='Velour':
        warp=np.sin(2*np.pi*(X*86+.13*np.sin(2*np.pi*Y*2)));weft=np.sin(2*np.pi*(Y*83+.12*noise(8)))
        h=.24*warp+.17*weft+.19*fine; a=4*macro+2.8*warp+1.8*weft+4*fine;ss=.15+.025*macro;m=0;base=(245,245,245)
    elif kind=='Veneer':
        wav=1.3*np.sin(2*np.pi*Y)+.68*np.sin(2*np.pi*Y*3)+.65*noise(9,3)
        rings=(.5+.5*np.cos(2*np.pi*X*21+wav*2))**8;fil=noise(144,8)
        h=.13*fil-.25*rings;a=10*noise(24,2)-16*rings+8*fil+1.4*fine;ss=.41-.07*rings+.045*macro;m=0;base=(246,243,235)
    elif kind=='Leather':
        pores=np.maximum(-q-.35,0);h=.28*mid+.25*q-.9*pores;a=5*macro+2.3*q-11*pores+1.7*fine;ss=.34+.065*mid;m=0;base=(245,244,242)
    elif kind=='Vinyl':
        weave=(np.sin(X*2*np.pi*105)+np.sin(Y*2*np.pi*98))*.5;h=.12*weave+.145*mid;a=4.5*macro+1.45*weave+1.7*fine;ss=.38+.055*macro;m=0;base=(248,248,247)
    else:
        tuft=noise(138,102);stitch=(np.sin(2*np.pi*X*97+.7*noise(2,59))**6);h=.47*tuft+.25*stitch+.34*fine
        a=6*macro+4.8*tuft+3.7*stitch+3.7*fine;ss=.075+.021*mid;m=0;base=(240,241,242)
    export_surface(kind,h,a,ss,m,base)
cat=[]
def matrec(n,c,rough=.7,metal=0,t=None,normal=.7,surface='opaque',alpha=1.,artname='',glow=''):
    r={'name':n,'baseColor':'#'+c,'metallic':metal,'smoothness':round(1-rough,3),'normalScale':normal,'tileX':1.,'tileY':1.,'baseMap':('Textures/'+artname if artname else ('Textures/ST_'+t+'_Base.png' if t else '')),'normalMap':('Textures/ST_'+t+'_Normal.png' if t else ''),'maskMap':('Textures/ST_'+t+'_Mask.png' if t else ''),'surface':surface,'alpha':alpha,'alphaCutoff':.32,'emissionColor':('#'+glow if glow else '#000000'),'emissionIntensity':(.2 if glow else 0.)};cat.append(r)
mats_ext={'Stucco':('e6ddc9',.82,0,'Stucco'),'Fascia':('99a18d',.69,0,'Coat'),'Flashing':('a6a8a0',.46,.67,'Brushed'),'RibbedMetal':('b2b3ad',.48,.65,'Brushed'),'DarkFrame':('484946',.58,.22,'Coat'),'Slab':('c3b9a4',.87,0,'Concrete'),'Roof':('787771',.84,0,'Roof'),'Equipment':('a39f90',.68,.17,'Coat'),'Seal':('3c3b37',.79,0,None),'Clay':('9f5451',.76,0,'Stucco'),'WarmMetal':('bb9e68',.44,.72,'Brushed'),'Fastener':('aeb3ac',.42,.74,'Brushed')}
for k,v in mats_ext.items():matrec('ABQ_'+k,*v)
matrec('ABQ_Glass','c3d1c9',.1,.02,surface='glass',alpha=.15)
# Read just the artist-published palette literal, not executing sibling recipes.
props=src.parent/'author_props.py';pal={}
if props.exists():
    for node in ast.parse(props.read_text(encoding='utf-8-sig')).body:
        if isinstance(node,ast.Assign) and any(isinstance(v,ast.Name) and v.id=='palette' for v in node.targets):pal=ast.literal_eval(node.value);break
tile_groups={'Asphalt':'Asphalt Patch','Concrete':'Concrete Curb Dust Terra','Brushed':'Steel Brass Gold','Coat':'Cabinet Cream Millwork','Stucco':'Parchment','Veneer':'Walnut Veneer Woodline Woodlight','Vinyl':'ClothRed ClothIvory Liberty Seam Fold Tablet','Velour':'Moss','Leather':'Leather Oxblood','Carpet':'Carpet LobbyFloor'}
tmap={k:v for v,ks in tile_groups.items() for k in ks.split()}
for k,(c,rough,metal) in pal.items():
    matrec('SGP_'+k,c,rough,metal,tmap.get(k),.5,surface='glass' if k=='Glass' else 'opaque',alpha=.23 if k=='Glass' else 1.,glow=c if k in ('Glow','Lamp') else '')
matrec('SGB_Cabinet','703534',.61,0,'Coat')
matrec('SGB_Rim','bab7a3',.48,.67,'Brushed')
matrec('SGB_Back','666962',.70,0,'Coat')
matrec('SGB_Fastener','9d9e91',.52,.68,'Brushed')
matrec('SGB_Enamel','ffffff',.43,0,artname='SG_BetterCall_Enamel.png')
matrec('SGB_WindowPrint','ffffff',.54,0,surface='cutout',artname='SG_WindowLettering.png')
matrec('SGB_BluePanels','ffffff',.61,0,artname='SG_BailBonds.png')
matrec('SGB_Parchment','ffffff',.88,0,artname='SG_Constitution_Mural.png')
# Game-local luminous surfaces: porthole diffusers and banker lamp only.
for row in cat:
    if row['name']=='SGP_Glow':row['emissionIntensity']=8.
    if row['name']=='SGP_Lamp':row['emissionIntensity']=3.
(art/'SaulMaterialCatalog.json').write_text(json.dumps({'version':1,'materials':cat},indent=1)+'\n',encoding='utf-8')
def linear(x):x=int(x,16)/255;return x/12.92 if x<=.04045 else ((x+.055)/1.055)**2.4
def color(h):return (*[linear(h[i:i+2]) for i in [1,3,5]],1)
def loadim(p,non=False):
    im=bpy.data.images.load(str(art/p),check_existing=True)
    im.colorspace_settings.name='Non-Color' if non else 'sRGB'
    try:im.filepath='//'+os.path.relpath(str(art/p),str(src.parent)).replace('\\','/')
    except:pass
    return im
# Save actual linked materials for direct Blender lookdev as well as deterministic Unity map assignment.
def make_material(r):
    m=bpy.data.materials.new(r['name']);m.use_nodes=True;m.use_fake_user=True
    nd=m.node_tree.nodes; lk=m.node_tree.links; bs=nd.get('Principled BSDF');bs.location=(280,180);c=color(r['baseColor']);m.diffuse_color=(*c[:3],r['alpha'])
    bs.inputs['Base Color'].default_value=c;bs.inputs['Alpha'].default_value=r['alpha'];bs.inputs['Metallic'].default_value=r['metallic'];bs.inputs['Roughness'].default_value=1-r['smoothness']
    if r['baseMap']:
        d=nd.new('ShaderNodeTexImage');d.label='sRGB albedo / print';d.location=(-680,340);d.image=loadim(r['baseMap'])
        mult=nd.new('ShaderNodeMixRGB');mult.blend_type='MULTIPLY';mult.inputs[0].default_value=1;mult.inputs[2].default_value=c;mult.location=(-170,330)
        lk.new(d.outputs['Color'],mult.inputs[1]);lk.new(mult.outputs['Color'],bs.inputs['Base Color'])
        if r['surface']=='cutout':lk.new(d.outputs['Alpha'],bs.inputs['Alpha'])
    if r['normalMap']:
        d=nd.new('ShaderNodeTexImage');d.location=(-680,-40);d.label='Tangent normal, linear';d.image=loadim(r['normalMap'],True)
        n=nd.new('ShaderNodeNormalMap');n.location=(-150,-35);n.inputs['Strength'].default_value=r['normalScale'];lk.new(d.outputs['Color'],n.inputs['Color']);lk.new(n.outputs['Normal'],bs.inputs['Normal'])
    if r['maskMap']:
        d=nd.new('ShaderNodeTexImage');d.location=(-680,-390);d.label='HDRP: R metal, G AO, B detail, A smoothness';d.image=loadim(r['maskMap'],True)
        d.image.alpha_mode='CHANNEL_PACKED';inv=nd.new('ShaderNodeMath');inv.operation='SUBTRACT';inv.inputs[0].default_value=1;inv.location=(-130,-345);lk.new(d.outputs['Alpha'],inv.inputs[1]);lk.new(inv.outputs[0],bs.inputs['Roughness'])
    if r['surface'] in ('glass','cutout'):m.surface_render_method='DITHERED'
    if r['emissionIntensity']>0:bs.inputs['Emission Color'].default_value=color(r['emissionColor']);bs.inputs['Emission Strength'].default_value=r['emissionIntensity']
    return m
material={r['name']:make_material(r) for r in cat}
brand=bpy.data.collections.new('01 | Period storefront & game mural');sc.collection.children.link(brand)
def mesh(n,vs,fs,ms,uv=None):
    me=bpy.data.meshes.new(n);me.from_pydata(vs,[],fs);me.materials.append(material[ms]);me.update()
    ob=bpy.data.objects.new(n,me);brand.objects.link(ob)
    l=me.uv_layers.new(name='UVMap')
    for f in me.polygons:
        for i in f.loop_indices:
            vid=me.loops[i].vertex_index;v=vs[vid];l.data[i].uv=uv[vid] if uv else (v[0]*.5,(v[2] if abs(f.normal.y)>.6 else v[1])*.5)
    return ob
def slab(n,sh,yf,yb,ms):
    vs=[(x,yf,z) for x,z in sh]+[(x,yb,z) for x,z in sh];l=len(sh)
    return mesh(n,vs,[tuple(range(l)),tuple(reversed(range(l,l*2)))]+[(i,i+l,(i+1)%l+l,(i+1)%l) for i in range(l)],ms)
def box(n,x0,x1,y0,y1,z0,z1,ms):return slab(n,[(x0,z0),(x1,z0),(x1,z1),(x0,z1)],y0,y1,ms)
def face(n,x0,x1,y,z0,z1,ms):
    return mesh(n,[(x0,y,z0),(x1,y,z0),(x1,y,z1),(x0,y,z1)],[(0,1,2,3)],ms,[(0,0),(1,0),(1,1),(0,1)])
# Cabinet extends above the sage band. The acute left corner follows the actual cut silhouette.
x0,x1=-2.79,5.83;z0,z1=4.145,5.79;l=x1-x0;h=z1-z0;cut=.76
outline=[(x0,z0),(x1,z0),(x1,z1),(x0+cut,z1)]
case=slab('Marquee | folded aluminum box',outline,-5.796,-5.568,'SGB_Cabinet')
def panel(n,poly,y,ms,coords):return mesh(n,[(x,y,z) for x,z in poly],[tuple(range(len(poly)))],ms,coords)
panel('Marquee | hand-lettered enamel',outline,-5.798,'SGB_Enamel',[((x-x0)/l,(z-z0)/h) for x,z in outline])
# Inset aluminum reveal around cabinet, width=17mm; compound corners and brown-riveted fold.
def bar(n,p0,p1,y,w,d,ms):
    dx=p1[0]-p0[0];dz=p1[1]-p0[1];s=math.hypot(dx,dz);ax=-dz*w/(s*2);az=dx*w/(s*2)
    return slab(n,[(p0[0]-ax,p0[1]-az),(p1[0]-ax,p1[1]-az),(p1[0]+ax,p1[1]+az),(p0[0]+ax,p0[1]+az)],y,y+d,ms)
for i in range(4):bar('Marquee | folded rim '+str(i+1),outline[i],outline[(i+1)%4],-5.809,.022,.035,'SGB_Rim')
for i,x in enumerate((-1.57,.79,3.33,5.33)):
    box('Marquee | galvanized bracket %02d'%i,x-.043,x+.043,-5.62,-5.49,4.14,5.48,'SGB_Back')
    # Hexagonal fastening heads only on the narrow lower face.
    for j,z in enumerate((4.184,5.747)):
        r=.014;hexp=[(x+r*math.cos(jj*math.tau/6),z+r*math.sin(jj*math.tau/6)) for jj in range(6)]
        slab('Marquee | dime hex %d %d'%(i,j),hexp,-5.815,-5.800,'SGB_Fastener')
face('Window | reverse painted lawyer and scales',-5.65,-.87,-5.5549,1.02,2.38,'SGB_WindowPrint')
box('Blue display panel backing',4.32,5.66,-5.543,-5.535,.439,2.321,'SGB_Back')
face('Window | blue BAIL BONDS',4.32,5.66,-5.546,.44,2.32,'SGB_BluePanels')
# Centre wall inside face: Y=8.92-0.0375=8.8825. Keep the print 25 mm in front.
# Retain the UV position of the approved lettering, trim below the dado rail, and leave the columns/portholes ahead.
mural=face('Private study | constitutional text mural',-2.925,2.925,8.8575,1.09,3.325,'SGB_Parchment')
for loop in mural.data.uv_layers.active.data:
    if loop.uv.y<.001:loop.uv.y=(1.09-.875)/(3.325-.875)
# Combine the small construction geometry by material to reduce draw calls without merging lettering across rooms.
for tag in ('SGB_Rim','SGB_Back','SGB_Fastener'):
    objs=[o for o in brand.objects if o.type=='MESH' and o.data.materials[0].name==tag]
    if len(objs)>1:
        bpy.ops.object.select_all(action='DESELECT')
        for o in objs:o.select_set(True)
        bpy.context.view_layer.objects.active=objs[0];bpy.ops.object.join();bpy.context.object.name='Trim '+tag
for ob in brand.objects: ob['authorship']='Original modeled cabinet and vectored storefront hand-lettering; see PrintShop.cs'
# Save only the printable material/signage assets to FBX; camera/world remain in editable .blend.
bpy.ops.object.select_all(action='DESELECT')
for ob in brand.objects:ob.select_set(True)
bpy.context.view_layer.objects.active=case
bpy.ops.export_scene.fbx(filepath=str(art/'SaulBranding.fbx'),use_selection=True,object_types={'MESH'},apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',axis_forward='-Z',axis_up='Y',use_space_transform=True,bake_space_transform=False,add_leaf_bones=False,bake_anim=False,path_mode='STRIP',embed_textures=False)
# Studio view uses original cabinet/prints and camera-ready curved physical material swatches, not included in FBX.
rig=bpy.data.collections.new('02 | Proof set, excluded from game');sc.collection.children.link(rig)
def torig(o):
    for c in list(o.users_collection):c.objects.unlink(o)
    rig.objects.link(o)
def tile_quad(n,loc,scale,tag):
    bpy.ops.mesh.primitive_cube_add(size=1,location=loc);o=bpy.context.object;o.name=n;o.dimensions=scale;bpy.ops.object.transform_apply(location=False,rotation=False,scale=True);o.data.materials.append(material[tag]);torig(o);return o
tile_quad('Proof wall only', (1.55,-5.37,3.1),(11.8,.12,6.35),'ABQ_Fascia')
for i,tag in enumerate(('ABQ_Stucco','ABQ_RibbedMetal','ABQ_Roof','SGP_Walnut','SGP_Carpet','SGP_Liberty','SGP_Asphalt')):
    if tag not in material:continue
    tile_quad('PBR swatch '+tag,(-1.59+i*.99,-5.91,3.10),(.82,.115,.50),tag)
bpy.ops.object.camera_add(location=(1.61,-18.3,5.58));cam=bpy.context.object;torig(cam);cam.rotation_euler=(Vector((1.44,-5.65,4.49))-cam.location).to_track_quat('-Z','Y').to_euler();cam.data.type='ORTHO';cam.data.ortho_scale=9.63;sc.camera=cam
for n,loc,en,size in [('Warm key',(-4.2,-11.2,11),1100,7),('Sky fill',(7,-9,7),620,8)]:
    bpy.ops.object.light_add(type='AREA',location=loc);o=bpy.context.object;torig(o);o.name=n;o.data.energy=en;o.data.shape='DISK';o.data.size=size;o.rotation_euler=(Vector((1,-5.6,4))-o.location).to_track_quat('-Z','Y').to_euler()
world=bpy.data.worlds.new('New Mexico proof softbox');sc.world=world;world.use_nodes=True;world.node_tree.nodes['Background'].inputs[0].default_value=(.42,.45,.52,1);world.node_tree.nodes['Background'].inputs[1].default_value=.55
sc.render.engine='CYCLES';sc.cycles.samples=6;sc.cycles.use_denoising=True;sc.render.threads_mode='FIXED';sc.render.threads=2
sc.view_settings.view_transform='AgX';sc.render.resolution_x=1100;sc.render.resolution_y=492;sc.render.resolution_percentage=100
sc.render.image_settings.file_format='PNG';sc.render.filepath=str(src/'SignageProof.png')
bpy.ops.wm.save_as_mainfile(filepath=str(src.parent/'SaulBranding.blend'),compress=True,relative_remap=False)
bpy.ops.render.render(write_still=True)
print('SAUL_BRANDING_DONE',len(cat),len(list(tex.glob('*.png'))))



