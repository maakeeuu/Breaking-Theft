"""Blender 5.3 -b --factory-startup --python jesse_hands.py [-- --grip-only | --preview]
Build both hands in millimetres. Form the grip alongside the open pose with
identical topology, then serialize the right hand in Unity mesh coordinates.
"""
import bpy, bmesh, json, struct, sys, math, zlib
import numpy as np
from pathlib import Path
from math import sin, cos, pi, tau, exp, sqrt, radians
from mathutils import Vector as V, Matrix
from mathutils.kdtree import KDTree

root = Path(__file__).resolve().parents[2]
work = root.parent/'work/jesse'
grip_only = '--grip-only' in sys.argv
if not grip_only:work.mkdir(exist_ok=True, parents=True)
assets = root/'Albuquerque/Assets'
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version = 0
scene = bpy.context.scene
wrist = V((-255,-26,887))
grip = (Matrix.Rotation(radians(-21),3,'Z') @ Matrix.Rotation(radians(25),3,'Y')
        @ Matrix(((0,1,0),(0,0,1),(1,0,0))))
origin = V((65,-59,-11))
def hand(p):
    u = grip.transposed() @ (p-origin)
    return wrist+V((-u.x,-u.z,u.y))
def frame(p):
    d=p-wrist
    return origin+grip @ V((-d.x,d.z,-d.y))
def ga(t,s):
    return exp(-(t/s)**2)
def sg(q,k):
    return math.copysign(abs(q)**k,q)

# Pigment atlas. The palm and digits use separate crease spacing.
def skin_map():
    n=1024
    y,x=np.mgrid[0:n,0:n]/n
    x=tau*x
    v=1-y
    finger=v>.5
    t=np.where(finger,(v-.53)/.44,(v-.03)/.44)
    def fall(d,s):
        return np.exp(-(d/s)**2)
    dorsal=np.maximum(0,np.cos(x))
    crease=np.zeros_like(t)
    red=fall(1-t,.17)*finger
    for level in (.39,.71):
        fold=t-level+.013*np.cos(x*3+.4)+.003*np.sin(12*x)
        red+=fall(fold,.09)*finger
        for offset in (-.023,0,.026):
            crease+=fall(fold-offset,.006)*finger
    crease+=fall(t-.51+.12*np.sin(x),.008)*(1-finger)*np.maximum(0,-np.cos(x))
    crease+=fall(t-.65+.04*np.cos(2*x),.009)*(1-finger)*np.maximum(0,-np.cos(x))
    red+=fall(t-.92,.14)*(1-finger)
    rng=np.random.default_rng(1168)
    noise=rng.normal(size=t.shape)*3
    for i in range(13):
        noise+=np.sin(np.sin(x*(i+2))*3+(i+1)*t*5+rng.uniform(0,tau))*1.15
    a=np.stack([193+noise+6*red,133+noise-5*red,112+noise-5*red],axis=-1)
    # Fine branching veins over the metacarpals.
    u=np.sin(x)
    veins=fall(u+.24-.19*np.sin(7*t)-.035*np.cos(23*t),.046)*fall(t-.58,.37)
    veins+=fall(u-.48+.36*t+.04*np.cos(17*t),.037)*fall(t-.62,.28)
    veins+=fall(u-.26+1.73*(t-.46)+.026*np.cos(27*t),.03)*fall(t-.63,.18)
    a-=(veins*dorsal*(1-finger))[:,:,None]*np.array([10,1,1])
    a-=crease[:,:,None]*11
    a+=((1-dorsal)*4)[:,:,None]
    def chunk(tag,body):
        return struct.pack('>I',len(body))+tag+body+struct.pack('>I',zlib.crc32(tag+body))
    raw=b''.join(b'\0'+row.tobytes() for row in a.astype('uint8'))
    path=assets/'Actor/JP_Hands.png'
    path.write_bytes(b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',struct.pack('>2I5B',n,n,8,2,0,0,0))+
                     chunk(b'IDAT',zlib.compress(raw))+chunk(b'IEND',b''))
    return bpy.data.images.load(str(path))

points=[]; posed=[]; faces=[]; slots=[]; uvs=[]
def point(p,q):
    points.append(p*.001)
    posed.append(hand(q)*.001)
    return len(points)-1
def face(indices,slot=0,coords=None):
    faces.append(indices); slots.append(slot)
    uvs.append(coords or [(0,0)]*len(indices))
def strip(a,b,v,y,slot=0,offset=0):
    n=len(a)
    for i in range(n):
        j=(i+1)%n
        u=(offset-i/n)%1
        if u<.00001:u=1
        s=u-1/n
        face([a[i],a[j],b[j],b[i]],slot,[(u,v),(s,v),(s,y),(u,y)])

# Dorsal and radial axes of the two palms. Each finger shares its basal
# web with its neighbour. The outer contour terminates the palm loft.
web=[]; rim=[]; thumb_base=[]; palm=[]; smooth={}; thenar_relax={}
def digit(i,rest,hold,r):
    thumb=i==4
    f=V((1,-.28,0)) if thumb else V((0,-1,0))
    g=V((0,-1,.21)) if thumb else V((0,1,.04))
    def curve(path,t):
        x=min(1.,max(0.,t))*(len(path)-1)
        h=min(int(x),len(path)-2)
        u=x-h
        a,b,c,d=[V(path[min(len(path)-1,max(h+k,0))]) for k in (-1,0,1,2)]
        return b+.5*u*(c-a+u*(2*a-5*b+4*c-d+u*(3*b-a-3*c+d)))
    def axes(t):
        result=[]
        for path,radial,flip in [(rest,f,1),(hold,g,-1)]:
            p=curve(path,t)
            axis=(curve(path,t+.006)-curve(path,t-.006)).normalized()
            D=axis.cross(radial).normalized()*flip
            F=D.cross(axis)*flip
            result.append((p,D,F))
        return result
    def width(t):
        joint=ga(t-.39,.086)+ga(t-.71,.061)
        w=1.02-.21*t+.08*joint+.044*ga(t-.88,.07)
        if thumb:w+=.49*ga(t,.28)
        cap=sqrt(max(.002,1-(max(0,t-.902)/.098)**2))
        return r*w*cap
    prev=None
    for j in range(26):
        if thumb and j<4:continue
        t=(j*.04 if j<24 else [.97,.993][j-24])
        row=[]
        ax=axes(t)
        for k in range(16):
            if not j and 0<i<4 and k in [0,15,14]:
                row.append(web[-1][{0:6,15:7,14:8}[k]])
                continue
            a=(3-k)*tau/16
            ca=sg(cos(a),.92); sa=sg(sin(a),.91)
            w=width(t)
            q=[]
            for p,d,u in ax:
                di=w*ca*(1.015-.065*ga(t-.85,.13))
                si=w*sa
                if not j and not thumb:
                    si=10*sg(sin(a),.76)
                    di=12*sg(cos(a),.77)
                    if k in (6,7,8) and i<3 or k in (0,15,14) and i>0:
                        si=10*math.copysign(1,sa)
                        di=(7 if k in (6,8,14,0) else 0)*math.copysign(1,ca)
                q.append(p+di*d+si*u)
            row.append(point(*q))
        if thumb and j<10:thenar_relax.update({k:1.-.1*(j-4) for k in row})
        if j<=5: smooth.update({k:1.0-j*.16 for k in row})
        if not j or thumb and j==4:
            if thumb:thumb_base.extend(row)
            else:web.append(row)
        else:strip(prev,row,old,.53+.44*t,0,3/16)
        old=.53+.44*t;prev=row
    face(prev)
    # Convex nail plates, radiused cuticle and short unpainted tips.
    for j in range(10):
        row=[]
        t=.782+j*.0197
        w=width(t)
        for k in range(16):
            a=(3-k)*tau/16
            b=sg(sin(a),.86)*(.63-.19*ga(j,1.1)-.078*ga(j-9,1.1))
            h=w*(1.015-.065*ga(t-.85,.13))*sqrt(1-abs(b)**(2/.91))
            h+=.15+.39*max(cos(a),0)-1.9*max(-cos(a),0)
            row.append(point(*[p+h*d+w*b*u for p,d,u in axes(t)]))
        if j:strip(prev,row,j/10,(j+1)/10,2 if j==9 else 1)
        else:face(row[::-1],1)
        prev=row
    face(prev,2)

for i,(h,length,rad) in enumerate([(83,80,9.45),(87,87,9.62),(84,82,9.22),(77,68,8.35)]):
    y=30-20*i
    p=wrist+V((-4+1.4*i,-y,-h))
    rest=[p+V((bend*(1+.115*i),(.7*i-1)*j*.59,-length*z)) for j,(bend,z) in enumerate(
            [(0,0),(1,.19),(4,.39),(9,.58),(16,.76),(24,.89),(32,.96)])]
    v=10-19.75*i
    # The little finger supports the lower left corner, the others curl
    # around the straight side of the Star's wider touchscreen housing.
    corner=3 if i==3 else 0
    hold=[(x,v-fall,z) for x,z,fall in [
          (5-i,23-i,0),(-11,21-i,.3),(-25,18-i*.5,1.2),(-36+corner,11,2),
          (-36.5+corner,0,3),(-35+corner,-12.1,4),(-20+(2 if i==1 else -3 if i==3 else 0),-15,6)]]
    digit(i,rest,hold,rad)
digit(4,[wrist+V(v) for v in [(4,-22,-33),(9,-32,-44),(14,-42,-55),
      (18,-47,-68),(20,-49,-81),(21,-49,-93),(24,-47,-103)]],
      [(49,-29,7),(45,-21,1),(41,-14,-6),(34,-14,-15),
       (25,-16,-18),(16,-20,-17),(8,-25,-16)],11.7)

rim=web[0][:7]+sum((row[1:7] for row in web[1:]),[])+web[3][7:9]
rim+=web[3][9:15]+sum((row[9:15] for row in web[2::-1]),[])+[web[0][15]]
assert len(rim)==52 and len(set(rim))==52
for j in range(17):
    t=j/16
    row=[]
    for k,i in enumerate(rim):
        a=(12.5-k)*tau/52
        d=sg(cos(a),.74);u=sg(sin(a),.87)
        b=max(0,(t-.46)/.54)**2
        w=30+12*sin(t*pi*.77)
        radius=19+1.1*sin(t*pi)-4*t
        thenar=ga(t-.55,.26)*ga(u-.68,.39)
        radius+=thenar*6 if d<0 else 0
        radius+=max(0,d)*.78*ga(t-.76,.3)*cos(u*4*pi)
        tendons=sum(ga(u-c*(.32+.68*t),.103) for c in (-.74,-.24,.24,.74))
        radius+=max(0,d)*tendons*ga(t-.70,.26)*1.6
        axial=-18+100*t
        p=wrist+V((-d*radius-3*t,-u*w,-axial))
        q=frame(p)
        if j>4:
            z=(j-4)/12
            a0=frame(posed[palm[4][k]]*1000)
            a1=frame(posed[i]*1000)
            q=a0.lerp(a1,z*z*(3-2*z))
            q+=(1-z)*z*((1-z)*V((-61,33,45))+z*V((75,0,9)))
            q.z+=max(0,8-q.z)*min(1,max(0,(44-q.x)/20))
            q.y+=7*u*sin(pi*z)
        if j==16:row.append(i)
        else:row.append(point(p.lerp(points[i]*1000,b),q))
    palm.append(row)
    if j:strip(prev,row,old,.03+.44*t,0,12/52)
    else:face(row[::-1])
    old=.03+.44*t;prev=row

# Join the thumb onto a 4x4 patch of the thenar mound, matching the
# 16 boundary vertices in both poses before relaxing the junction.
def node(y,x):
    return palm[y][x]
inside={node(y,x) for y in range(7,10) for x in range(44,47)}
keep=[i for i,f in enumerate(faces) if inside.isdisjoint(f)]
faces=[faces[i] for i in keep]; slots=[slots[i] for i in keep]; uvs=[uvs[i] for i in keep]
base=[node(6,43+x) for x in range(4)]+[node(6+x,47) for x in range(4)]
base+=[node(10,47-x) for x in range(4)]+[node(10-x,43) for x in range(4)]
def score(ids):
    return sum((p[i]-p[j]).length_squared for p in (points,posed) for i,j in zip(ids,thumb_base))
candidates=[seq[i:]+seq[:i] for seq in [base,base[::-1]] for i in range(16)]
base=min(candidates,key=score)
strip(base,thumb_base,.53,.53+.44*.16,0,3/16)
smooth.update({i:1. for i in thumb_base+base})
for j,row in enumerate(palm):
    for k,i in enumerate(row):
        smooth[i]=max(ga(j-16,3.8),ga(j-8,3)*ga(k-45,4))
        thenar_relax[i]=min(1,2*ga(j-8,3)*ga(k-45,5))
neighbours={i:set() for i in smooth.keys()|thenar_relax.keys()}
for poly in faces:
    for a,b in zip(poly,poly[1:]+poly[:1]):
        if a in neighbours:neighbours[a].add(b)
        if b in neighbours:neighbours[b].add(a)
def relax(p,weights,steps,strength):
    for _ in range(steps):
        updates={i:p[i].lerp(sum((p[j] for j in adj),V())/len(adj),strength*weights[i])
                 for i,adj in neighbours.items() if adj and i in weights}
        for i,q in updates.items():p[i]=q
for p in (points,posed):relax(p,smooth,8,.48)
# Smooth the opposed thumb into the palm without moving any bind vertices.
relax(posed,thenar_relax,24,.5)
# Settle the pads on a 53 x 104 x 11.9 mm case with 8 mm corners.
# Use the nearest point of the rounded outline for the little finger.
for i,xyz in enumerate(posed):
    p=frame(xyz*1000)
    radial=V((p.x-min(18.5,max(-18.5,p.x)),p.y-min(44,max(-44,p.y)),0))
    side=radial.length-8
    flat=abs(p.z)-5.95
    normal=radial.normalized()*max(0,side+1)
    normal.z=math.copysign(max(0,flat+1),p.z)
    gap=normal.length-1
    if gap<8:
        # Leave room for edges spanning the transition from glass to rim.
        clearance=.14+1.32*ga(side-flat,2.7)
        p+=normal.normalized()*(clearance-gap)*ga(max(0,gap),3.8)
        posed[i]=hand(p)*.001
order=[i for i in range(len(points)) if i not in inside]
remap={v:i for i,v in enumerate(order)}
points=[points[i] for i in order];posed=[posed[i] for i in order]
faces=[[remap[v] for v in f] for f in faces]

# Mirror after resolving webbing. The second side never enters the grip file.
count=len(points)
points.extend([V((-p.x,p.y,p.z)) for p in points])
faces.extend([[count+i for i in reversed(poly)] for poly in faces])
slots+=slots
uvs.extend([list(reversed(c)) for c in uvs])
mesh=bpy.data.meshes.new('JP_Hands')
mesh.from_pydata(points,[],faces)
mesh.update()
ob=bpy.data.objects.new('JP_Hands',mesh)
scene.collection.objects.link(ob)
bpy.context.view_layer.objects.active=ob
ob.select_set(True)
meta=[]
def material(name,color,smooth,img=None):
    ma=bpy.data.materials.new(name)
    ma.use_nodes=True
    p=ma.node_tree.nodes.get('Principled BSDF')
    p.inputs['Roughness'].default_value=1-smooth
    p.inputs['Base Color'].default_value=tuple(((v/255.+.055)/1.055)**2.4 for v in bytes.fromhex(color))+(1.,)
    if img:
        node=ma.node_tree.nodes.new('ShaderNodeTexImage');node.image=img
        ma.node_tree.links.new(node.outputs['Color'],p.inputs['Base Color'])
    mesh.materials.append(ma)
    meta.append(dict(name=name,color='#'+color,smoothness=smooth,metallic=0,texture=img.name if img else ''))
material('JP_Hands','ffffff',.43,None if grip_only else skin_map())
material('JP_Nails','c39181',.59)
material('JP_NailEdge','d3b3a3',.52)
uv=mesh.uv_layers.new(name='UVMap')
for poly,slot,coord in zip(mesh.polygons,slots,uvs):
    poly.material_index=slot
    poly.use_smooth=True
    for loop,c in zip(poly.loop_indices,coord):uv.data[loop].uv=c
bm=bmesh.new()
bm.from_mesh(mesh)
bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
assert all(e.is_manifold for e in bm.edges)
bm.to_mesh(mesh)
bm.free()
mesh.update()
for i,side in enumerate('RL'):
    ob.vertex_groups.new(name='WW_Hand'+side).add(list(range(count*i,count*(i+1))),1,'REPLACE')
tree=KDTree(count)
for i,p in enumerate(points[:count]):tree.insert(p,i)
tree.balance()
gap=min(tree.find_n(p,2)[1][2] for p in points[:count])
assert gap>.000002, gap
print(f'JP_Hands: {count} grip vertices, min rest gap {gap*1000:.5f} mm, {len(faces)} faces')
def unity(p):return (-p.x,p.y,p.z)
for i,q in enumerate(posed):mesh.vertices[i].co=q
mesh.update()
bpy.context.view_layer.update()
path=assets/'Editor/JesseGrip.bytes'
with path.open('wb') as stream:
    for i,p in enumerate(points[:count]):
        v=mesh.vertices[i]
        stream.write(struct.pack('<9f',*unity(p),*unity(v.co),*unity(v.normal)))
for i,p in enumerate(points[:count]):mesh.vertices[i].co=p
mesh.update()
if not grip_only:
    (work/'hands.json').write_text(json.dumps({'materials':meta},indent=2),encoding='utf-8')
    bpy.ops.wm.save_as_mainfile(filepath=str(work/'hands.blend'))

if '--preview' in sys.argv:
    scene.render.engine='CYCLES'
    scene.cycles.samples=3
    scene.cycles.use_denoising=True
    scene.render.resolution_percentage=100
    scene.render.resolution_x=720
    scene.render.resolution_y=720
    scene.view_settings.view_transform='Standard'
    scene.world=bpy.data.worlds.new('Studio')
    scene.world.color=(.4,.4,.4)
    bpy.ops.object.camera_add()
    cam=scene.camera=bpy.context.object
    cam.data.type='ORTHO'
    cam.data.clip_start=.001
    def photo(name,look,target,span):
        target=V(target)
        cam.location=target+.5*V(look).normalized()
        cam.rotation_euler=(target-cam.location).to_track_quat('-Z','Y').to_euler()
        cam.data.ortho_scale=span
        scene.render.filepath=str(work/(name+'.png'))
        bpy.ops.render.render(write_still=True)
    for p,watt in [((-1,-.7,1),2.3),((1,.6,-.3),1)]:
        bpy.ops.object.light_add(type='SUN')
        light=bpy.context.object
        light.rotation_euler=(-V(p)).to_track_quat('-Z','Y').to_euler()
        light.data.energy=watt
        light.data.angle=.3
    for i in range(count,len(mesh.vertices)):mesh.vertices[i].co.y+=.62
    photo('hands_rest',(-1,-.23,-.13),(-.25,-.026,.812),.212)
    photo('hands_palm',(1,-.18,.08),(-.25,-.026,.812),.212)
    for i,q in enumerate(posed):
        p=frame(q*1000)
        mesh.vertices[i].co=V((p.x,p.z,p.y))*.001
    mesh.update()
    # Rounded Star proxy in preview coordinates (X, depth, height).
    contour=[]
    for i,(x,y) in enumerate(((18.5,44),(-18.5,44),(-18.5,-44),(18.5,-44))):
        for j in range(13):
            a=(i+j/12)*pi/2
            contour.append((x+8*cos(a),y+8*sin(a)))
    n=len(contour)
    verts=[V((x,z,y))*.001 for z in (-5.95,5.95) for x,y in contour]
    shell=[[i,n+i,n+(i+1)%n,(i+1)%n] for i in range(n)]
    shell.extend([list(range(n)),list(range(2*n-1,n-1,-1))])
    model=bpy.data.meshes.new('Star')
    model.from_pydata(verts,[],shell)
    phone=bpy.data.objects.new('Star',model)
    scene.collection.objects.link(phone)
    bevel=phone.modifiers.new('Edges','BEVEL')
    bevel.width=.001;bevel.segments=4
    case=bpy.data.materials.new('Phone')
    case.diffuse_color=(.94,.37,.53,1)
    phone.data.materials.append(case)
    photo('hands_phone',(.25,-1,.3),(.019,0,-.013),.171)
    photo('hands_back',(-.4,1,.4),(.019,0,-.013),.171)
    photo('hands_side',(.18,-.2,1),(.019,0,-.013),.171)
