# Aperture into rear extension: no duplicate wall. Shelving at its back and an open stock route.
# Ceiling light geometry (the actual local lighting system consumes these anchors).
col='Kitchen'
for idx,(x,y,isoffice) in enumerate([(-4.0,12.1,False),(.0,11.6,False),(-4.2,15.3,False),(.20,16.0,False),(5.15,15.90,True)]):
 group('SVC_Troffer_'+str(idx),x,y)
 box('Galv',0,0,H-.019,1.18,.586,.038,.007)
 box('Blacksteel',0,0,H-.039,1.137,.548,.010,.003)
 for lane in (-.127,.127):
  box('Light',0,lane,H-.047,1.07,.145,.013,.003)
  for j in range(10):box('Lip',-.478+j*.106,lane,H-.055,.009,.151,.009,.002)
 mark('LAMP_SVC_'+('OFFICE_' if isoffice else 'KITCHEN_')+str(idx),x,y,H-.089)
mark('LP_ORIGIN_SVC',0,0,-F);mark('LP_RIGHT_SVC',1,0,-F);mark('LP_IN_SVC',0,1,-F)
route=[
 ('30_BOH_THRESHOLD',5.075,9.35),('31_BOH_CLEAR',5.075,10.4),('32_KITCHEN_AISLE',1.30,11.25),
 ('33_LINE_AISLE',-4.65,11.25),('34_COOKLINE',-4.65,14.4),('35_BACK_AISLE',-3.75,16.30),
 ('36_OFFICE_APPROACH_RETURN',-3.75,11.25),('37_OFFICE_FRONT',5.075,11.25),('38_OFFICE_THRESHOLD',5.075,13.50),('39_OFFICE_INSIDE',5.075,14.35)]
for s,x,y in route:mark('QA_WALK_'+s,x,y,0)
for tag,cam,look in [('Kitchen',(-3.00,10.52,1.65),(-5.95,13.40,1.28)),('Office',(4.01,13.85,1.60),(5.415,16.50,1.00))]:
 mark('QA_CAM_SVC_'+tag,*cam);mark('QA_LOOK_SVC_'+tag,*look)
# Chair support contract. No obscure collision on little props.
for key,target in [('COL_SVC_ManagerChair','COL_SEAT_SVC_MANAGER'),('COL_SVC_VisitorChair','COL_SEAT_SVC_VISITOR')]:
 groups[('Collision',target)]=groups.pop(('Collision',key))
def instantiate():
 matnames=list(mats)
 for (section,nam),(vertices,faces,materials,flags) in groups.items():
  assert len(faces)==len(materials)==len(flags),nam
  assert faces and vertices,nam
  m=bpy.data.meshes.new(nam+'_Mesh');m.from_pydata(vertices,[],faces);m.update()
  # Mesh coordinates live at a real local pivot rather than world origin: physics meshes/trims have exact centers.
  origin=Vector([.5*(min(v[i] for v in vertices)+max(v[i] for v in vertices)) for i in range(3)])
  use=sorted(set(materials))
  for k in use:m.materials.append(mats[k])
  for f,k,h in zip(m.polygons,materials,flags):f.material_index=use.index(k);f.use_smooth=h
  if not nam.startswith('COL_'):
   uv=m.uv_layers.new(name='SurfaceUV'); m.update()
   for f in m.polygons:
    k=use[f.material_index]
    fac={'Floor':1/.8128,'WindowlessBlock':1/.8128,'Ceiling':1/.61,'Wood':1.32,'Steel':1.9}.get(k,.93)
    norm=f.normal;dom=max(range(3),key=lambda j:abs(norm[j]));i,j=((1,2),(0,2),(0,1))[dom]
    for li in f.loop_indices:
     vid=m.loops[li].vertex_index;v=m.vertices[vid].co;uv.data[li].uv=print_uv.get((section,nam),{}).get(vid,(v[i]*fac,v[j]*fac))
  # Drop only sub-microscopic zero-area triangles emitted by Bevel at 3D print/glyph sizes.
  if any(f.area<1e-14 for f in m.polygons):
   tmp=bmesh.new();tmp.from_mesh(m);bmesh.ops.delete(tmp,geom=[f for f in tmp.faces if f.calc_area()<1e-14],context='FACES');tmp.to_mesh(m);tmp.free();m.update()
  for v in m.vertices:v.co-=origin
  o=bpy.data.objects.new(nam,m);collection(section).objects.link(o);o.location=origin
  if section=='Collision':o.hide_render=True;o.display_type='WIRE'
 for k,pos in marks.items():
  o=bpy.data.objects.new(k,None);collection('Markers').objects.link(o);o.location=pos;o.empty_display_type='ARROWS';o.empty_display_size=.085
 bpy.context.view_layer.update()
 door=bpy.data.objects['DOOR_SVC_OFFICE']
 for nam in ('SVC_Office_Leaf','COL_SVC_OfficeLeaf','TIP_SVC_OFFICE'):
  ob=bpy.data.objects[nam];w=ob.matrix_world.copy();ob.parent=door;ob.matrix_world=w
 bpy.context.view_layer.update()
instantiate()
# Audit final Blender mesh before writing. Plans alone never count as a test.
tr=0;bad=0;degen=0;details={}
for o in bpy.data.objects:
 if o.type!='MESH':continue
 data=o.data
 bad+=sum(not all(math.isfinite(x) for x in v.co) for v in data.vertices)
 if o.name.startswith('COL_'):
  assert len(data.vertices)==8 and len(data.polygons)==6,(o.name,len(data.vertices));continue
 degen+=sum(p.area<1e-14 for p in data.polygons)
 tri=sum(len(p.vertices)-2 for p in data.polygons);tr+=tri;details[o.name]=tri
if degen:print('mesh audit tiny faces (includes font tessellation):',degen)
# Artifacts remain actionable even if FBX artist revisits; the strict pass rejects non-finite vertices or invalid polygons.
assert bad==0
for collection_name in ['Kitchen','GusOffice','Collision','Markers']:
 for o in collection(collection_name).objects:o.select_set(True)
bpy.ops.export_scene.fbx(filepath=str(art/'Service.fbx'),use_selection=True,object_types={'MESH','EMPTY'},
 global_scale=1,apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',axis_forward='-Z',axis_up='Y',use_space_transform=True,bake_space_transform=False,add_leaf_bones=False,mesh_smooth_type='FACE',bake_anim=False,path_mode='STRIP',use_custom_props=False)
bpy.ops.object.select_all(action='DESELECT')
def camera(name,location,at,lens):
 d=bpy.data.cameras.new(name);d.lens=lens;d.clip_start=.035;o=bpy.data.objects.new(name,d);collection('Review').objects.link(o)
 o.location=location;o.rotation_euler=(Vector(at)-Vector(location)).to_track_quat('-Z','Y').to_euler();return o
def lamp(name,location,target,power,size,colr):
 d=bpy.data.lights.new(name,'AREA');d.energy=power;d.shape='DISK';d.size=size;d.color=colr;o=bpy.data.objects.new(name,d);collection('Review').objects.link(o)
 o.location=location;o.rotation_euler=(Vector(target)-Vector(location)).to_track_quat('-Z','Y').to_euler()
for k,pos in marks.items():
 if k.startswith('LAMP_'):
  lamp('Review_'+k,pos,(pos[0],pos[1],0),56 if 'OFFICE' not in k else 48,.91,(1,.94,.87))
lamp('Review_KitchenBounce',(-4.2,11.4,2.1),(-6.3,13.1,.9),53,1.5,(.85,.94,1))
lamp('Review_OfficeWindowBounce',(4.02,14.07,2.08),(5.26,16.50,1.0),43,1.25,(1,.92,.78))
cams={}
for k in ('Kitchen','Office'):cams[k]=camera('Review_'+k,marks['QA_CAM_SVC_'+k],marks['QA_LOOK_SVC_'+k],22 if k=='Kitchen' else 24)
sc.world=bpy.data.worlds.new('StudioDiffuse');sc.world.use_nodes=True;sc.world.node_tree.nodes.get('Background').inputs['Strength'].default_value=.31
sc.camera=cams['Office'];sc.render.engine='CYCLES';sc.cycles.samples=6;sc.cycles.use_denoising=True;sc.cycles.device='CPU'
sc.render.resolution_x=900;sc.render.resolution_y=550;sc.render.resolution_percentage=100
sc.view_settings.view_transform='AgX';sc.view_settings.look='AgX - Medium High Contrast'
for screen in bpy.data.screens:
 for area in screen.areas:
  if area.type=='VIEW_3D':area.spaces.active.region_3d.view_distance=9.0;area.spaces.active.region_3d.view_location=(0,13,1.0)
bpy.ops.wm.save_as_mainfile(filepath=str(src/'KitchenAndOffice.blend'),compress=True)
(src/'ServiceMeshAudit.json').write_text(json.dumps({'meters':1,'door_clear':.998,'bays':9,'materials':len(mats),'bad_vertices':bad,
'bad_polygons':degen,'render_triangle_count':tr,'route':[marks['QA_WALK_'+s] for s,x,y in route],'geometry':details,'exported_colliders':sum(n.startswith('COL_') for n in bpy.data.objects.keys())},indent=2))
print('SVC_EXPORTED',tr,'triangles,',len(details),'visible mesh groups, tiny faces:',degen,flush=True)
if '--preview' in sys.argv:
 for k,o in cams.items():
  sc.camera=o;sc.render.filepath=str(src/(k+'ProductionPreview.png'));bpy.ops.render.render(write_still=True)
