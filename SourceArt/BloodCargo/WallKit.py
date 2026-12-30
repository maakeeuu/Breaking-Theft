"""Blender 5.3. Workbench insert. Run in background with --python-exit-code 1.
Origin is the existing garage tabletop. Blender +Y points to the wall at .440 m.
Optional argument after -- names an output directory for the .blend and preview.
"""
from pathlib import Path
from math import sin, cos, pi
import sys
import bpy
import bmesh
from mathutils import Vector

root = Path(__file__).resolve().parents[2]
output = root / 'Albuquerque/Assets/Art/BloodCargo/WallKit'
output.mkdir(exist_ok=True, parents=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
parts = []
def material(name, color, roughness, metal=0):
    m = bpy.data.materials.new('WK_' + name)
    shader = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
    color = tuple((n / 255.)**2.2 for n in bytes.fromhex(color)) + (1,)
    shader.inputs['Base Color'].default_value = color
    shader.inputs['Metallic'].default_value = metal
    shader.inputs['Roughness'].default_value = roughness
    if name == 'Lamp':
        shader.inputs['Emission Color'].default_value = color
        shader.inputs['Emission Strength'].default_value = 4
    m.diffuse_color = color
    return m

paint = material('PanelPaint','394747',.55,.29)
edge = material('PanelEdge','596060',.55,.65)
steel = material('ToolSteel','CFD2CC',.31,.79)
iron = material('ToolDark','373D3F',.46,.65)
gold = material('Brass','CD933F',.36,.72)
kraft = material('Wood','AD8053',.78)
black = material('Rubber','171919',.74)
red = material('Red','A52B1B',.39,.12)
blue = material('Blue','2B5061',.48,.19)
orange = material('Orange','E88428',.53)
ivory = material('Label','E5D9B3',.8)
light = material('Lamp','FAFFE9',.23)

def part(bm, m, bevel=0):
    if bevel:
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, segments=2, affect='EDGES', clamp_overlap=True)
    bm.normal_update()
    mesh = bpy.data.meshes.new(m.name)
    bm.to_mesh(mesh)
    bm.free()
    mesh.materials.append(m)
    o = bpy.data.objects.new(m.name,mesh)
    scene.collection.objects.link(o)
    parts.append(o)
    return o

def box(m,p,s,b=.002):
    bm=bmesh.new()
    bmesh.ops.create_cube(bm,size=1)
    bmesh.ops.scale(bm,vec=Vector(s),verts=list(bm.verts))
    o=part(bm,m,min(b,min(s)*.36))
    o.location=p
    return o

def rod(m,a,b,r,n=12,r2=None,bevel=0):
    d=Vector(b)-Vector(a)
    bm=bmesh.new()
    bmesh.ops.create_cone(bm,cap_ends=True,segments=n,radius1=r,radius2=r if r2 is None else r2,depth=d.length)
    o=part(bm,m,bevel)
    o.location=(Vector(a)+Vector(b))*.5
    o.rotation_euler=d.to_track_quat('Z','Y').to_euler()
    return o

def disk(m,x,y,h,r,l,n=16,b=0):
    return rod(m,(x,y,h),(x,y,h+l),r,n,bevel=b)

def ring(m,x,y,z,r,w,n=24,k=6):
    bm=bmesh.new()
    rows=[]
    for i in range(n):
        a=i*2*pi/n
        row=[]
        for j in range(k):
            b=j*2*pi/k
            rr=r+w*cos(b)
            row.append(bm.verts.new((rr*cos(a),w*sin(b),rr*sin(a))))
        rows.append(row)
    for i in range(n):
        for j in range(k):
            f=bm.faces.new((rows[i-1][j-1],rows[i-1][j],rows[i][j],rows[i][j-1]))
            f.smooth=True
    o=part(bm,m)
    o.location=(x,y,z)

def stamp(body,x,y,z,size,m=ivory):
    data=bpy.data.curves.new('Print','FONT')
    data.body=body
    data.align_x='CENTER'
    data.align_y='CENTER'
    data.size=size
    data.resolution_u=3
    data.materials.append(m)
    t=bpy.data.objects.new('Print',data)
    t.location=(x,y,z)
    t.rotation_euler.x=pi/2
    scene.collection.objects.link(t)
    graph=bpy.context.evaluated_depsgraph_get()
    mesh=bpy.data.meshes.new_from_object(t.evaluated_get(graph))
    obj=bpy.data.objects.new('Mark',mesh)
    obj.matrix_world=t.matrix_world
    scene.collection.objects.link(obj)
    bpy.data.objects.remove(t,do_unlink=True)
    parts.append(obj)

# Wall is clear of the opening which ends at x = -.74. Instead of alpha
# cutouts the shallow slots sit inside the pressed ribs of the tool panel.
box(paint,(.375,.420,.706),(2.018,.036,.970),.009)
for x in (-.626,1.376):
    box(edge,(x,.405,.706),(.038,.061,.984),.006)
    for z in (.26,.68,1.152):
        rod(steel,(x,.365,z),(x,.377,z),.009,6)
for z in (.231,1.18):
    box(iron,(.375,.393,z),(2.015,.043,.038),.005)
for i in range(13):
    z=.286+i*.068
    box(edge,(.375,.400,z-.013),(1.953,.005,.006),0)
    for j in range(27):
        box(black,(-.56+.072*j,.400,z),(.028,.005,.011),0)
# The diffuser hangs forward of the panel and throws light onto the tool faces.
for x in (-.465,1.211):
    box(iron,(x,.265,1.236),(.033,.348,.03))
    rod(edge,(x,.420,1.096),(x,.109,1.231),.009)
box(edge,(.375,.135,1.228),(1.87,.184,.076),.014)
box(iron,(.375,.135,1.20),(1.852,.193,.025))
box(light,(.375,.135,1.18),(1.795,.142,.028),.009)
for x in (-.531,1.281):
    box(black,(x,.135,1.192),(.04,.177,.056),.007)
box(red,(1.162,.041,1.235),(.061,.009,.023))
# Seven satin combination spanners. Open forks, ring ends and a dropped
# forged centre channel in each handle. Sized in graduated pairs.
for i in range(7):
    x=-.526+i*.088
    scale=1-i*.064
    top=.973
    bottom=top-.336*scale
    rod(gold,(x,.402,top),(x,.329,top),.0055)
    rod(gold,(x,.329,top-.004),(x,.329,top+.018),.0055)
    ring(steel,x,.35,top-.012*scale,.019*scale,.0066*scale,16,6)
    box(steel,(x,.35,(bottom+top)/2-.005),(.023*scale,.011,(top-bottom)-.033),.004)
    box(edge,(x,.3438,(bottom+top)/2),(.012*scale,.0018,(top-bottom)*.58),.0008)
    for s in (-1,1):
        a=(x+s*.004,.35,bottom+.02*scale)
        b=(x+s*.026*scale,.35,bottom)
        c=(x+s*.020*scale,.35,bottom-.032*scale)
        rod(steel,a,b,.012*scale,8)
        rod(steel,b,c,.011*scale,8,.005*scale)
    stamp(str(22-i*2),x,.342,top-.05*scale,.012,black)
# Hanging pliers, with the two limbs crossing at a flush rivet.
for i,x in enumerate((.165,.313)):
    y=.344
    z=.847
    for s in (-1,1):
        rod(gold,(x+s*.022,.401,z+.012),(x+s*.022,.322,z+.012),.005)
        rod(steel,(x+s*.006,y,z),(x+s*.017,y,z+.04),.015)
        rod(steel,(x+s*.017,y,z+.04),(x+s*.006,y,z+.086-.025*i),.013,8,.005)
        rod(iron,(x+s*.002,y,z),(x+s*.03,y,z-.063),.011)
        rod([red,orange][i],(x+s*.026,y,z-.05),(x+s*.048,y,z-.18),.015,10,.012,.003)
    rod(steel,(x,y-.019,z),(x,y+.018,z),.022,16)
    rod(iron,(x,y-.023,z),(x,y-.018,z),.009,8)
# Screwdrivers in a wall bracket. Different handles and exposed shafts.
box(edge,(-.195,.35,.486),(.784,.104,.024))
for i in range(8):
    x=-.53+i*.095
    z=.498
    disk(steel,x,.342,z-.187+i*.009,.005,.19-i*.009,8)
    disk(black,x,.342,z,.023,.019)
    disk([blue,red,orange][i%3],x,.342,z+.017,.019,.082-i*.003,12,.003)
    disk(black,x,.342,z+.058,.02,.018,12)
# Coiled extension lead with plug and retaining strap.
box(iron,(.66,.35,.997),(.092,.15,.027))
for i in range(5):
    ring(orange if i!=1 else red,.66,.366-i*.021,.826,.165+.008*sin(i*2),.0105,38,7)
box(black,(.66,.316,.981),(.046,.145,.05),.006)
p=(.553,.277,.70)
for q in [(.586,.277,.62),(.604,.275,.558),(.598,.27,.48),(.574,.268,.407)]:
    rod(orange,p,q,.010)
    p=q
rod(black,p,(.556,.268,.353),.025,10,.018)
for x in (.548,.565):
    disk(gold,x,.268,.334,.003,.022,6)
# Boxes of hardware, distinct notched fronts, paper inventory strips.
def bin_tray(x,y,z,m):
    box(m,(x,y,z+.008),(.17,.18,.016))
    box(m,(x,y+.085,z+.067),(.17,.01,.126))
    for s in (-1,1):
        box(m,(x+s*.080,y,z+.064),(.01,.18,.12))
    box(m,(x,y-.085,z+.042),(.17,.012,.067))
    box(ivory,(x,y-.092,z+.042),(.09,.002,.033),0)
    box(iron,(x,y-.094,z+.044),(.058,.002,.005),0)
    for k in range(5):
        disk(steel,x-.052+.026*k,y,z+.016,.011,.062-.006*(k%3),6)
for j in range(2):
    z=.313+j*.25
    box(edge,(1.112,.32,z-.013),(.459,.231,.026))
    for i in range(2):
        bin_tray(1.013+i*.203,.307,z,red if j==0 else blue)
def tin(x,y,z,m,high=.19):
    disk(m,x,y,z,.041,high,24,.002)
    for h in (0,high-.009):
        disk(steel,x,y,z+h,.043,.008,24)
    disk(ivory,x,y,z+high*.32,.0417,high*.35,24)
    disk(black,x,y,z+high,.036,.042,20,.003)
    disk(orange,x,y,z+.025,.042,.008,24)
    stamp('MX',x,y-.042,z+high*.49,.026,black)
box(edge,(1.112,.32,.80),(.459,.231,.026))
for i,m in enumerate((red,blue,iron,red)):
    tin(.957+i*.103,.312,.813,m,.19-.017*(i%3))
# Small inlaid work mat with a raised border and shallow channels at the rear.
box(black,(0,0,.003),(.936,.584,.006),.002)
for x in (-.46,.46):
    box(iron,(x,0,.007),(.014,.56,.005))
for j in range(5):
    box(iron,(0,.227+j*.013,.006),(.90,.005,.003),.001)
# Red toolbox under the window, steel clasp plates and a folding handle.
def toolbox(x,y,z,w):
    box(red,(x,y,z+.09),(w,.234,.18),.014)
    box(iron,(x,y,z+.131),(w+.005,.239,.018))
    box(red,(x,y,z+.173),(w+.005,.239,.071),.016)
    for s in (-1,1):
        tx=x+w*.334*s
        box(steel,(tx,y-.124,z+.135),(.048,.014,.078))
        box(iron,(tx,y-.135,z+.121),(.032,.014,.039))
        rod(steel,(tx-.022,y-.14,z+.149),(tx+.022,y-.14,z+.149),.006)
        box(iron,(x+s*.093,y,z+.221),(.024,.029,.045))
    rod(black,(x-.106,y,z+.245),(x+.106,y,z+.245),.017,12,bevel=.004)
    box(iron,(x,y-.121,z+.07),(.148,.008,.047))
    stamp('RATCHET',x,y-.126,z+.07,.027)
toolbox(-.946,.135,0,.512)
toolbox(.63,0,-.76,.665)
# Small divided tray and loose hardware well away from the contact patch.
box(iron,(-.63,-.134,.009),(.25,.189,.018),.005)
for i in range(3):
    box(edge,(-.746+.116*i,-.133,.028),(.009,.186,.041))
for y in (-.222,-.046):
    box(edge,(-.63,y,.028),(.25,.008,.041))
for i in range(12):
    x=-.713+(i%3)*.028
    y=-.18+(i//3)*.032
    disk(steel,x,y,.018,.014,.014,6)
    disk(black,x,y,.032,.006,.001,8)
for i in range(6):
    x=-.602+i*.012
    rod(steel,(x,-.19,.024),(x+.009,-.071,.024),.005,8)
    rod(gold,(x,-.20,.024),(x,-.19,.024),.009,6)
# Low-profile bench vice. Parallel jaws, lead screw, captive sliding bar.
x=.91
disk(iron,x,0,0,.152,.025,24,.004)
disk(blue,x,0,.025,.13,.048,24,.007)
for i in range(4):
    a=pi*.5*i+.74
    disk(steel,x+.136*cos(a),.136*sin(a),.025,.012,.014,6)
box(blue,(x,.036,.115),(.17,.24,.093),.02)
box(iron,(x,-.045,.115),(.119,.27,.055),.006)
for y in (-.136,.032):
    box(blue,(x,y,.156),(.18,.072,.118),.018)
    box(steel,(x,y,.214),(.19,.072,.034),.004)
    for dx in (-.066,.066):
        rod(iron,(x+dx,y-.04,.213),(x+dx,y-.035,.213),.006,8)
rod(steel,(x,-.207,.11),(x,-.159,.11),.029,16)
rod(steel,(x-.112,-.191,.046),(x+.19,-.191,.219),.009)
for dx,z in [(-.112,.046),(.19,.219)]:
    rod(iron,(x+dx,-.191,z),(x+dx+.017,-.191,z+.011),.016)
# Folded seam, return flaps, tape, parcel labels. Same volumes as house colliders.
def carton(cx,cy,h,w,d,l):
    box(kraft,(cx,cy,h+l/2),(w,d,l-.004),.005)
    for s in (-1,1):
        box(kraft,(cx+s*w*.251,cy,h+l-.001),(w*.493,d,.005),.001)
        box(iron,(cx+s*w*.38,cy-d*.502,h+l*.76),(.048,.004,.014))
    box(gold,(cx,cy,h+l+.002),(w*.13,d+.004,.002),0)
    box(gold,(cx,cy-d*.5-.002,h+l*.878),(w*.13,.004,l*.248))
    box(ivory,(cx-w*.21,cy-d*.5-.002,h+l*.41),(w*.365,.004,l*.23))
    for j in range(15):
        box(black,(cx-w*(.33-j*.016),cy-d*.5-.004,h+l*.39),(.002+(j%3)*.001,.002,.033),0)
    stamp('NM  87105',cx-w*.21,cy-d*.5-.005,h+l*.475,.013,black)
carton(-1.73,.18,-.94,.40,.41,.42)
carton(-1.332,.18,-.94,.275,.41,.42)
for i in range(2):
    carton(-.795+.44*i,0,-.76,.413,.38,.32-i*.07)
# Fill existing cabinet facing across the desk. Shelf elevations use the
# 1.81 m case and its authored 40 mm shelves, measured from floor level.
for i in (0,1,2,3,4):
    z=-.94+(.07 if i==0 else i*.362+.02)
    if i in (0,3):
        for j in range(3):
            y=-1.349+.232*j
            box(blue if j==1 else iron,(1.28,y,z+.105),(.235,.194,.21),.022)
            box(ivory,(1.159,y,z+.093),(.011,.142,.094))
            box(red,(1.151,y,z+.087),(.007,.144,.028))
            disk(red,1.224,y,z+.21,.043,.039,14,.004)
            box(black,(1.333,y,z+.233),(.097,.05,.058),.008)
    elif i==2:
        for j in range(7):
            tin(1.233,-1.415+.101*j,z,[blue,red,edge][j%3],.19+(j%3)*.018)
    else:
        for j in range(2):
            carton(1.28,-1.285+j*.348,z,.301,.311,.24)

# Coalesce the stationary dressing into one mesh with shared material slots.
bpy.ops.object.select_all(action='DESELECT')
for o in parts:
    o.select_set(True)
bpy.context.view_layer.objects.active=parts[0]
bpy.ops.object.join()
obj=bpy.context.object
obj.name='Garage tools'
bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
mesh=obj.data
mesh.name='Bench insert'
assert not mesh.validate(), 'Invalid geometry in garage kit'
uv=mesh.uv_layers.new(name='Surface')
for f in mesh.polygons:
    axis=max(range(3),key=lambda j:abs(f.normal[j]))
    a,b=((1,2),(0,2),(0,1))[axis]
    for i in f.loop_indices:
        p=mesh.vertices[mesh.loops[i].vertex_index].co
        uv.data[i].uv=(p[a]*1.3,p[b]*1.3)
mesh.calc_loop_triangles()
print('WallKit',len(mesh.loop_triangles),'tris',len(mesh.materials),'slots')
bpy.ops.export_scene.fbx(filepath=str(output/'WallKit.fbx'),use_selection=True,
    apply_scale_options='FBX_SCALE_ALL',axis_forward='-Z',axis_up='Y',
    bake_anim=False,add_leaf_bones=False,path_mode='STRIP')

if '--' in sys.argv:
    qa=Path(sys.argv[sys.argv.index('--')+1])
    qa.mkdir(exist_ok=True,parents=True)
    # Review against the measured tabletop. The presentation geometry is not exported.
    box(iron,(0,0,-.032),(2.49,.62,.064))
    box(iron,(0,0,-.78),(2.36,.5,.04))
    box(ivory,(0,.47,.338),(4.1,.06,2.64))
    box(edge,(0,0,-.96),(4,6,.04))
    world=bpy.data.worlds.new('Studio')
    scene.world=world
    world.color=(.28,.26,.23)
    camera=bpy.data.cameras.new('Preview')
    cam=bpy.data.objects.new('Preview',camera)
    scene.collection.objects.link(cam)
    cam.location=(-1.12,-4.55,1.58)
    cam.rotation_euler=(Vector((.04,.04,.325))-cam.location).to_track_quat('-Z','Y').to_euler()
    camera.lens=48
    scene.camera=cam
    for p,power,size in [((-1.4,-1.6,2.15),85,1.6),((.375,.113,1.16),19,.8)]:
        lamp=bpy.data.lights.new('Softbox','AREA')
        lamp.energy=power
        lamp.size=size
        o=bpy.data.objects.new('Softbox',lamp)
        scene.collection.objects.link(o)
        o.location=p
        o.rotation_euler=(Vector((0,.25,.44))-o.location).to_track_quat('-Z','Y').to_euler()
    scene.render.engine='CYCLES'
    scene.cycles.samples=6
    scene.render.resolution_x=1120
    scene.render.resolution_y=740
    scene.render.resolution_percentage=100
    scene.render.filepath=str(qa/'Garage.png')
    bpy.ops.wm.save_as_mainfile(filepath=str(qa/'Garage.blend'),compress=True)
    bpy.ops.render.render(write_still=True)
