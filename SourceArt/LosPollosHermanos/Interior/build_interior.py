"""Blender 5.3 --background --factory-startup --threads 2 --python-exit-code 17 --python build_interior.py [-- --preview]."""
from pathlib import Path
src=Path(__file__).resolve().parent
def run(fn):
    exec(compile((src/fn).read_text(encoding='utf-8-sig'),str(src/fn),'exec'),globals())
run('geometry.py')
run('furniture.py')
run('architecture.py')
run('service.py')
def badge_material():
    n='CupBadge';SW[n]=('FFFFFF',0,.32,'',1);m=bpy.data.materials.new('LPD_CupBadge');m.use_nodes=True;nt=m.node_tree;p=nt.nodes.get('Principled BSDF');q=nt.nodes.new('ShaderNodeTexImage');q.image=bpy.data.images.load(str(ART/'Textures/LP_EXT_Badge.png'),check_existing=True);nt.links.new(q.outputs['Color'],p.inputs['Base Color']);nt.links.new(q.outputs['Alpha'],p.inputs['Alpha'])
    m.surface_render_method='DITHERED';mats[n]=m;catalog.append({'name':'LPD_CupBadge','baseColor':'#FFFFFF','baseMap':'Textures/LP_EXT_Badge.png','metallic':0,'smoothness':.3,'surface':'cutout','alpha':1.,'alphaCutoff':.4,'tileX':1,'tileY':1})
badge_material();walls();practicals();aux();park_chairs();booth_details();menu();counter();fountain();meal()
# Replace sharp inner top brace with a folded door closer and a tiny surface pivot on the jamb.
group('Dining architecture__StaffJamb');move(4.52,9.35,F)
rrect('Steel',.082,-.081,2.025,.148,.055,.038,.007,.002)
rod('Steel',[(.085,-.092,2.026),(.245,-.119,2.016),(.368,-.040,2.014)],.006,7)
# Shared rear-facing jamb screws, foot kickplate and split double-cushion heights:
# a folded arm is intentionally fixed to door frame only. Do not model free span when open.
group('Dining counter__WarmerMedallion');move(2.46,6.8,F)
v=[(-.103,-.211,1.533),(.103,-.211,1.533),(.103,-.136,1.686),(-.103,-.136,1.686)]
face('CupBadge',v,[(0,0),(1,0),(1,1),(0,1)])
# Readable mural at entrance (2013 situs photo). Apply separate mesh to the solid jamb; no photo used as texture.
group('Dining architecture__EntryMedallion');move(-7.015,-2.16,F)
w=.91;h=.91;zc=1.79
v=[(0,w/2,zc-h/2),(0,-w/2,zc-h/2),(0,-w/2,zc+h/2),(0,w/2,zc+h/2)]
# X+ normal looks into restaurant (reverse order in Y/Z).
face('CupBadge',list(reversed(v)),list(reversed([(1,0),(0,0),(0,1),(1,1)])))
# Integration datums and deliberately clear route, independent of character speed.
move(0,0,0)
for n,p in {'LP_ORIGIN_DIN':(0,0,0),'LP_RIGHT_DIN':(1,0,0),'LP_IN_DIN':(0,1,0)}.items():mark(n,*p)
walks=[('11_DINING_INNERRETURNR',5.97,-4.23),('12_DINING_TURNA',5.97,-3.15),('13_DINING_TURNB',4.11,-3.15),('14_DINING_PUBLICAISLE',4.11,.12),('15_DINING_QUEUERIGHT',4.11,5.34),('16_COUNTER',1.55,5.34),('17_COUNTER_TURN',4.63,5.32),('18_DINING_STAFFAPPROACH',5.075,8.52)]
for n,x,y in walks:mark('QA_WALK_'+n,x,y,F)
for n,pos,look in [('DiningRoom',(-5.65,-2.96,2.245),(-.89,2.51,.99)),('Counter',(0.75,3.98,1.67),(-2.31,9.18,1.82)),('WindowBooth',(3.67,-2.73,1.43),(5.94,-1.47,.84)),('Menu',(-2.72,6.00,1.78),(-2.72,9.10,2.47)),('DiningOverhead',(-5.80,-2.94,2.68),(-.98,1.95,.80))]:
    mark('QA_CAM_'+n,*pos);mark('QA_LOOK_'+n,*look)
for n,x,y in [('A',-.65,5.42),('B',1.61,5.41),('C',-3.98,5.41)]:
    mark('NPC_DIN_QUEUE_'+n,x,y,F)
mark('STORY_DIN_TableScene',-3.19,-1.77,.860)
# No unnamed duplicate walk supports, all seat proxies checked before authoring.
assert len([n for n in markers if n.startswith('SEAT_')])==20
assert len([n for n in groups if n.startswith('COL_SEAT_')])==20
assert all('FACE_'+n[5:] in markers and 'COL_'+n in groups for n in markers if n.startswith('SEAT_'))
for n,(vs,*_) in groups.items():
    if not vs or not all(all(math.isfinite(a) for a in v) for v in vs):raise RuntimeError('invalid vertices: '+n)
    if n.startswith('COL_') and len(vs)!=8:raise RuntimeError('bad box proxy '+n)
run('interior_finish.py');finish_skin()
objects=make_objects()
# Actors and ceiling/floor/window geometry are not duplicated by this module.
review=collection('Review only - not exported')
def cam(n,pos,point,lens):
    d=bpy.data.cameras.new(n);d.lens=lens;d.clip_start=.04;d.clip_end=160;o=bpy.data.objects.new(n,d);review.objects.link(o);o.location=pos;o.rotation_euler=(Vector(point)-o.location).to_track_quat('-Z','Y').to_euler();return o
def light(n,pos,aim,power,sz,c):
    d=bpy.data.lights.new(n,'AREA');d.energy=power;d.size=sz;d.color=c;o=bpy.data.objects.new(n,d);review.objects.link(o);o.location=pos;o.rotation_euler=(Vector(aim)-o.location).to_track_quat('-Z','Y').to_euler()
# Preview lights only, never exported to production. Runtime fixtures use the shared baker with LAMP_ empties.
for k,(x,y) in enumerate([(-4,-2),(2,-2),(-2,3),(4,3),(-3,7),(3,7)]):light('Review bay '+str(k),(x,y,2.82),(x,y,0),56,2.1,(1,.94,.83))
light('Soft bounced window',(6.85,-.35,2.04),(-2,1,1.2),185,3.5,(.85,.89,1))
light('Front daylight',(-2.4,-5.4,2.15),(-1,4,1.0),270,3.1,(1,.98,.89))
cams=[cam('Archive dining overview',(-5.89,-3.04,2.77),(-.43,2.57,.96),22),cam('Approach to menus',(.93,4.52,1.67),(-2.73,8.59,1.86),26),cam('Windsor and booth detail',(.51,-2.09,1.32),(-3.43,-.80,.84),27),cam('Window banquette', (3.85,-2.48,1.37),(5.95,-.66,.86),26)]
sc.world=bpy.data.worlds.new('Review day');sc.world.use_nodes=True;sc.world.node_tree.nodes.get('Background').inputs[0].default_value=(.51,.60,.69,1);sc.world.node_tree.nodes.get('Background').inputs[1].default_value=.27
sc.camera=cams[0];sc.render.engine='CYCLES';sc.cycles.samples=6;sc.cycles.use_denoising=True;sc.render.resolution_x=850;sc.render.resolution_y=480;sc.render.resolution_percentage=100
sc.view_settings.view_transform='AgX';sc.view_settings.look='AgX - Medium High Contrast'
# Left/right material accent shapes: keep names stable for rebakes and save editable objects, not a joined mass.
(ART/'Interior.materials.json').write_text(json.dumps({'version':1,'materials':catalog},indent=2),encoding='utf-8')
bpy.ops.object.select_all(action='DESELECT')
for ob in objects.values():ob.select_set(True)
tmp=OUT.with_suffix('.partial.fbx')
bpy.ops.export_scene.fbx(filepath=str(tmp),use_selection=True,object_types={'MESH','EMPTY'},use_mesh_modifiers=True,axis_forward='-Z',axis_up='Y',use_space_transform=True,bake_space_transform=False,apply_scale_options='FBX_SCALE_UNITS',add_leaf_bones=False,bake_anim=False,path_mode='STRIP',mesh_smooth_type='FACE',use_triangles=True,use_custom_props=False)
os.replace(tmp,OUT)
bpy.ops.object.select_all(action='DESELECT')
# Pack artist-authored local images for portability of .blend; they are sampled inputs, never programme stills.
bpy.ops.file.pack_all()
bpy.ops.wm.save_as_mainfile(filepath=str(src/'CustomerDining.blend'),compress=True)
tri=sum(sum(len(p.vertices)-2 for p in o.data.polygons) for n,o in objects.items() if o.type=='MESH' and not n.startswith('COL_'))
report={'renderMeshObjects':sum(o.type=='MESH' and not n.startswith('COL_') for n,o in objects.items()),'triangleCount':tri,'boxProxies':sum(n.startswith('COL_') for n in objects),'seatPairs':20,'doorLeaves':1,'periodMenus':7,'practicalMarkers':sum(n.startswith('LAMP_') for n in objects),'walkPathFeet':[(n,x,F,y) for n,x,y in walks],'blenderBuild':bpy.app.version_string}
(src/'NativeAudit.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
print('DINING_AUTHORED',report)
if '--preview' in sys.argv:
    pr=src/'Preview';pr.mkdir(exist_ok=True)
    for i,c in enumerate(cams):
        sc.camera=c;sc.render.filepath=str(pr/('Dining%02d.png'%i));bpy.ops.render.render(write_still=True)
print('COMPLETE original dining assets')

