"""Breaking Theft -- Jesse Pinkman's 1920s Spanish Revival house.
Original Blender geometry. Metres; coordinate contract with exterior artist.
Floor plans + supplied interior photos constrain wall, circulation and furniture layout;
period scene evidence takes precedence for props. Unknown rooms plausibly reconstructed.
"""
import bpy,bmesh,math,random,os,sys
from math import sin,cos,pi,sqrt
from mathutils import Vector,Matrix,Euler
from pathlib import Path
src=Path(__file__).resolve().parent
repo=src.parents[1]
art=repo/'Albuquerque/Assets/Art/JesseHouse'
art.mkdir(exist_ok=True,parents=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene
sc.unit_settings.system='METRIC';sc.unit_settings.scale_length=1
bpy.context.preferences.filepaths.save_version=0
random.seed(29485)
# sRGB swatches; HDRP companion catalog provides authored PBR surface detail.
palette={'PlasterCream':('d7c4a4',.83,0),'PlasterIvory':('e2d9c7',.81,0),'WoodFloor':('805033',.55,0),'DarkBeam':('4c2b21',.65,0),'DoorOak':('77472c',.53,0),'WoodTrim':('53402d',.54,0),'BrickHearth':('a66c49',.90,0),'Mortar':('bb9c78',.92,0),'WroughtIron':('322e2b',.58,.44),'Brass':('b08a55',.42,.59),'Marble':('d4c6b7',.32,0),'TileCream':('cec3a7',.62,0),'TileGreen':('697b6d',.61,0),'Linoleum':('b7ad95',.76,0),'Carpet':('7c6f5f',.94,0),'Rug':('7a3d32',.88,0),'RugPattern':('76523b',.92,0),'SofaBrown':('7d6459',.90,0),'Cushion':('c4b299',.89,0),'ChairRose':('aa786b',.89,0),'Leather':('49342c',.68,0),'FabricWhite':('e2dacf',.91,0),'FabricBlue':('737d8b',.92,0),'WallPaper':('b9a98e',.86,0),'Paper':('e2d8c0',.87,0),'BlackPlastic':('252626',.57,0),'Mirror':('d9dddd',.35,.6),'Silver':('a5a9aa',.32,.68),'Steel':('888d8d',.44,.55),'Glass':('bfd7da',.23,.02),'Ceramic':('ddd6c9',.31,0),'Concrete':('93918b',.88,0),'PaintBlue':('536376',.74,0),'PaintGreen':('687060',.74,0),'Glow':('f3e5b7',.4,0)}
mats={}
def lin(x): return x/12.92 if x<=.04045 else ((x+.055)/1.055)**2.4
for tag,(he,rough,metal) in palette.items():
    c=[lin(int(he[i:i+2],16)/255) for i in (0,2,4)]+[1]
    m=bpy.data.materials.new('JHP_'+tag);m.diffuse_color=c;m.use_nodes=True
    p=m.node_tree.nodes.get('Principled BSDF');p.inputs['Base Color'].default_value=c;p.inputs['Roughness'].default_value=rough;p.inputs['Metallic'].default_value=metal
    if tag in ('Glow',):
        p.inputs['Emission Color'].default_value=c;p.inputs['Emission Strength'].default_value=.28
    if tag=='Glass': p.inputs['Alpha'].default_value=.23;m.diffuse_color=(*c[:3],.23);m.surface_render_method='DITHERED'
    mats[tag]=m
cols={n:bpy.data.collections.new(n) for n in ('Interior','Collision_Interior','Review')}
for c in cols.values(): sc.collection.children.link(c)
stage='Interior';name='Lot';agg={};xf=Matrix.Identity(4)
def move(x=0,y=0,z=0,a=0,rx=0,ry=0):
    global xf;xf=Matrix.Translation((x,y,z))@Euler((rx,ry,a)).to_matrix().to_4x4()
def grp(n):
    global name;name=n
def geo(mat,verts,faces,smooth=False):
    key=(stage,name)
    v,f,ms,sm=agg.setdefault(key,([],[],[],[]));base=len(v)
    v.extend(tuple(xf@Vector(p)) for p in verts);f.extend([tuple(base+i for i in p) for p in faces]);ms.extend([mat]*len(faces));sm.extend([smooth]*len(faces))
def box(mat,x,y,z,w,d,h,b=0):
    if b<=.0001:
        vs=[(x+i*w/2,y+j*d/2,z+k*h/2) for k in (-1,1) for j in (-1,1) for i in (-1,1)];geo(mat,vs,[(0,2,3,1),(4,5,7,6),(0,1,5,4),(1,3,7,5),(3,2,6,7),(2,0,4,6)]);return
    b=min(b,w*.47,d*.47,h*.47)
    # clipped edge profile with individual corner triangles, retaining broad flat faces.
    vs=[];fs=[];mp={}
    def vid(p):
        key=tuple(round(n,6) for n in p)
        if key not in mp: mp[key]=len(vs);vs.append((x+p[0],y+p[1],z+p[2]))
        return mp[key]
    hs=[w/2,d/2,h/2]
    def p(i,j,k,s,t,u,major):
        o=[0,0,0]
        for ax,sg in ((i,s),(j,t),(k,u)):o[ax]=sg*(hs[ax]-(0 if ax==major else b))
        return vid(o)
    for i in range(3):
        j,k=(i+1)%3,(i+2)%3
        for s in (-1,1):
            fs.append([p(i,j,k,s,t,u,i) for t,u in [(-1,-1),(1,-1),(1,1),(-1,1)]][::s])
        for s in (-1,1):
            for t in (-1,1): fs.append([p(i,j,k,s,t,-1,i),p(i,j,k,s,t,1,i),p(i,j,k,s,t,1,j),p(i,j,k,s,t,-1,j)])
    for s in (-1,1):
        for t in (-1,1):
            for u in (-1,1):fs.append([p(0,1,2,s,t,u,i) for i in range(3)])
    geo(mat,vs,fs)
def lathe(mat,x,y,prof,n=24,smooth=True):
    vs=[(x+rx*cos(a*2*pi/n),y+ry*sin(a*2*pi/n),z) for z,rx,ry in prof for a in range(n)]
    fs=[(r*n+j,r*n+(j+1)%n,(r+1)*n+(j+1)%n,(r+1)*n+j) for r in range(len(prof)-1) for j in range(n)]
    fs+=[tuple(reversed(range(n))),tuple((len(prof)-1)*n+j for j in range(n))];geo(mat,vs,fs,smooth)
def tube(mat,points,r,n=8,oval=1):
    if isinstance(r,(int,float)):r=[r]*len(points)
    pts=[Vector(p) for p in points];vs=[]
    for i,(p,rad) in enumerate(zip(pts,r)):
        direct=(pts[min(i+1,len(pts)-1)]-pts[max(i-1,0)]).normalized()
        aux=Vector((0,1,0)) if abs(direct.y)<.85 else Vector((1,0,0))
        v=direct.cross(aux).normalized();u=direct.cross(v).normalized()
        vs.extend(tuple(p+rad*(cos(j*2*pi/n)*v+sin(j*2*pi/n)*u*oval)) for j in range(n))
    fs=[(i*n+j,i*n+(j+1)%n,(i+1)*n+(j+1)%n,(i+1)*n+j) for i in range(len(pts)-1) for j in range(n)]
    fs.extend([tuple(reversed(range(n))),tuple((len(pts)-1)*n+j for j in range(n))]);geo(mat,vs,fs,True)
def bulb(mat,x,y,z,rx,ry,rz,n=20,nr=12):
    prof=[(z+rz*sin(t),max(.002,rx*cos(t)),max(.002,ry*cos(t))) for t in [-pi/2+pi*j/nr for j in range(nr+1)]]
    lathe(mat,x,y,prof,n)
def ring(mat,c,normal,rad,th,n=28):
    norm=Vector(normal).normalized();v=norm.cross(Vector((0,0,1)) if abs(norm.z)<.95 else Vector((0,1,0))).normalized();u=norm.cross(v).normalized();pts=[Vector(c)+rad*(v*cos(j*2*pi/n)+u*sin(j*2*pi/n)) for j in range(n+1)];tube(mat,pts,th,7)
def collider(n,x,y,z,w,d,h):
    global stage,name
    s0,n0=stage,name;stage='Collision_'+s0;name='COL_'+n;box('WroughtIron',x,y,z,w,d,h);stage,name=s0,n0
def swingbox(mat,p1,p2,th,h,z):
    x,y=p1; a,b=p2;v=Vector((a-x,b-y));nx,ny=-v.y/v.length*th/2,v.x/v.length*th/2;vs=[(u+side*nx,vv+side*ny,zz) for zz in (z-h/2,z+h/2) for u,vv in (p1,p2) for side in (-1,1)];geo(mat,vs,[(0,1,3,2),(4,6,7,5),(0,4,5,1),(2,3,7,6),(1,5,7,3),(0,2,6,4)])
def surface(mat,pts,z):geo(mat,[(x,y,z) for x,y in pts],[tuple(range(len(pts)))])
def label(txt,xyz,height,mat,maxw=None):
    font=bpy.data.curves.new(txt,'FONT');font.body=txt;font.size=height;font.align_x='CENTER';font.align_y='CENTER';font.extrude=.0006;font.resolution_u=3
    o=bpy.data.objects.new(txt,font);cols[stage].objects.link(o);o.matrix_world=xf@Matrix.Translation(xyz)@Euler((pi/2,0,0)).to_matrix().to_4x4();o.data.materials.append(mats[mat]);bpy.context.view_layer.update()
    if maxw and o.dimensions.x>maxw:o.scale*=maxw/o.dimensions.x
    deps=bpy.context.evaluated_depsgraph_get();bpy.context.view_layer.update();mesh=bpy.data.meshes.new_from_object(o.evaluated_get(deps));inv=xf.inverted()@o.matrix_world
    geo(mat,[inv@v.co for v in mesh.vertices],[tuple(p.vertices) for p in mesh.polygons]);bpy.data.objects.remove(o,do_unlink=True);bpy.data.meshes.remove(mesh)


# ---------------------------------------------------------------------------
# ARCHITECTURE COORDINATE CONTRACT
# Source measured from the user floor plans; exterior plane is shared exactly.
# First floor: (pixel_x-294)*.0338, (344-pixel_y)*.0338.
# 2nd floor: x=6.76+(pixel_x-478)*.0363, y=10.85-(pixel_y-86)*.0363.
G=.77;L=.32;U=3.80;B=-2.0;TOP=6.34;CEIL_U=6.20;TH=.16
door_specs={};lights=[];rug_rects={};stair_specs=[]
def lampmark(n,x,y,z):lights.append(('LIGHT_JESSE_'+n,(x,y,z)))
def rect(x0,x1,y0,y1,z0,z1,mat,collision=None):
    if min(x1-x0,y1-y0,z1-z0)<=1e-5:return
    box(mat,(x0+x1)/2,(y0+y1)/2,(z0+z1)/2,x1-x0,y1-y0,z1-z0)
    if collision:collider(collision,(x0+x1)/2,(y0+y1)/2,(z0+z1)/2,x1-x0,y1-y0,z1-z0)
# Structural facade has 240mm masonry measured inward from exact perimeter.
# A slab end-face on the OUTER wall plane produces coplanar exterior color bands.
# Inset rendered slab/ceiling skins 175mm into wall (65mm buried behind inner face);
# collision remains precisely the original continuous boxes. The exterior door
# threshold reaches 265mm inward, so visible flooring joins under it by 90mm.
MAIN_PERIM=[(-6.86,10.85),(6.76,10.85),(6.76,6.39),(9.26,6.39),(9.26,.10),
             (6.76,.10),(6.76,-3.48),(2.20,-3.48),(2.20,0),(-6.08,0),(-6.08,4.50),(-6.86,4.50)]
UPPER_PERIM=[(-9.35,10.85),(6.76,10.85),(6.76,4.50),(9.38,4.50),(9.38,3.54),(10.02,3.54),
              (10.02,.87),(9.38,.87),(9.38,.10),(6.76,.10),(6.76,-3.48),(2.20,-3.48),
              (2.20,4.50),(-9.35,4.50)]
def subtract_rect(r,s):
    x0,x1,y0,y1=r;a0,a1,b0,b1=s
    a=max(x0,a0);b=min(x1,a1);c=max(y0,b0);d=min(y1,b1)
    if a>=b-1e-6 or c>=d-1e-6:return [r]
    parts=[(x0,a,y0,y1),(b,x1,y0,y1),(a,b,y0,c),(a,b,d,y1)]
    return [p for p in parts if p[1]-p[0]>.0001 and p[3]-p[2]>.0001]
def interior_slab_rects(r,perimeter,inset=.175):
    if not perimeter:return [r]
    pieces=[r]
    for a,b in zip(perimeter,perimeter[1:]+perimeter[:1]):
        strip=(min(a[0],b[0])-inset,max(a[0],b[0])+inset,
               min(a[1],b[1])-inset,max(a[1],b[1])+inset)
        pieces=[q for p in pieces for q in subtract_rect(p,strip)]
    return pieces
def slab_vis(x0,x1,y0,y1,z0,z1,mat,perimeter,colname,render_rect=None):
    # Preserve the exact old support footprint. Interior-only finish may meet
    # the edge of a neighboring perimeter-trimmed upper slab.
    for a,b,c,d in interior_slab_rects(render_rect or (x0,x1,y0,y1),perimeter):
        rect(a,b,c,d,z0,z1,mat)
    collider(colname,(x0+x1)/2,(y0+y1)/2,(z0+z1)/2,x1-x0,y1-y0,z1-z0)
def floor(n,x0,x1,y0,y1,z,mat,depth=.22):
    perimeter=UPPER_PERIM if abs(z-U)<.001 else (MAIN_PERIM if abs(z-G)<.001 or abs(z-L)<.001 else None)
    # Unique finished top surface: no hidden coplanar closed finish/slab caps.
    # Every rendered piece has opaque side walls and plaster underside, one
    # uninterrupted upward-facing wood/tile/concrete skin. Collision remains
    # the exact previously tested structural + finish prism dimensions.
    pieces=interior_slab_rects((x0,x1,y0,y1),perimeter)
    for a,b,c,d in pieces:
        grp('Floor_'+n)
        vs=[(a,c,z-depth),(b,c,z-depth),(b,d,z-depth),(a,d,z-depth),
            (a,c,z),(b,c,z),(b,d,z),(a,d,z)]
        # The exposed side of the raised living landing toe is a wood riser,
        # not raw white plaster. Preserve the underside and all other floors.
        if n=='LivingLandingToe':
            geo('PlasterIvory',vs,[(3,2,1,0)])
            geo('DoorOak',vs,[(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)])
        else:geo('PlasterIvory',vs,[(3,2,1,0),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)])
        grp('Finish_'+n);surface(mat,[(a,c),(b,c),(b,d),(a,d)],z)
    collider('Floor_'+n,(x0+x1)/2,(y0+y1)/2,z-(depth+.014)/2,x1-x0,y1-y0,depth-.014)
    collider('Finish_'+n,(x0+x1)/2,(y0+y1)/2,z-.007,x1-x0,y1-y0,.014)
def hwall(n,p0,p1,z0,z1,mat='PlasterCream',th=TH):
    a=Vector(p0);b=Vector(p1);d=b-a;mid=(a+b)*.5
    move(mid.x,mid.y,0,a=math.atan2(d.y,d.x));grp('Wall_'+n)
    box(mat,0,0,(z0+z1)/2,d.length,th,z1-z0)
    collider('Wall_'+n,0,0,(z0+z1)/2,d.length,th,z1-z0)
    # Skirting is flush ON wall face, not overlapping wall's broad visible plane.
    if z1-z0>1.3 and any(abs(z0-zz)<.001 for zz in (B,L,G,U)):
        for side in (-1,1):
            box('WoodTrim',0,side*(th/2+.011),z0+.054,d.length,.022,.108,.004)
    move()
def opening_frame(n,hx,hy,z,width,height,yaw,th,stops=None):
    """Actual timber-lined aperture; each reveal and architrave end butt-joins.
    No bare plaster end faces, floating casing, duplicate coplanar jamb planes or
    unrealistic sunlight slit. Movement colliders follow the installed lining."""
    ln=.016; overlap=.004; dep=.052; casew=.064; case_d=.032
    move(hx,hy,z,a=yaw);grp('DoorFrame_'+n if stops is not None else 'OpeningTrim_'+n)
    # Liners overlap 4mm into rough masonry; their exposed faces are 16mm inward.
    for i,xx in enumerate(((ln-overlap)/2,width-(ln-overlap)/2)):
        box('WoodTrim',xx,0,(height-ln)/2,ln+overlap,th+.018,height-ln,.0018)
        collider('Frame_'+n+('_Hinge' if i==0 else '_Latch'),xx,0,(height-ln)/2,ln+overlap,th+.018,height-ln)
    box('WoodTrim',width/2,0,height-(ln-overlap)/2,width+2*overlap,th+.018,ln+overlap,.0018)
    collider('Frame_'+n+'_Head',width/2,0,height-(ln-overlap)/2,width+2*overlap,th+.018,ln+overlap)
    # Face casings start on actual wall surfaces and meet top rail at butt seam.
    for side in (-1,1):
        cy=side*(th/2+case_d*.5-.003)
        for xx in (ln-.004-casew/2,width-ln+.004+casew/2):
            box('WoodTrim',xx,cy,(height-ln+.004)/2,casew,case_d,height-ln+.004,.003)
        box('WoodTrim',width/2,cy,height-ln+.004+casew/2,width+2*(casew-ln+.004),case_d,casew,.003)
    if stops is not None:
        # Non-swing-side rebated stop extends over the apparent narrow edge gap,
        # but its nearest surface is 3mm BEHIND the closed leaf. Body can pass
        # through without clipping and the stop doesn't enter the swept volume.
        sd=-1 if stops>0 else 1;sy=sd*(dep/2+.003+.010)
        lip=.014
        for i,xx in enumerate((ln+lip/2,width-ln-lip/2)):
            box('DoorOak',xx,sy,(height-ln-lip)/2,lip,.020,height-ln-lip,.0018)
        box('DoorOak',width/2,sy,height-ln-lip/2,width-2*ln,.020,lip,.0018)
    move()
def doorleaf(did,hx,hy,z,width=1.05,height=2.10,yaw=0,opens=pi/2,th=TH):
    ln=.016;gap=.0035;bottom=.007;dep=.052;sign=1 if opens>0 else -1
    w=width-2*(ln+gap);h=height-ln-gap-bottom
    opening_frame(did,hx,hy,z,width,height,yaw,th,opens)
    # Hinge axis is at real SWING FACE, not at slab middle; 90° open leaf does
    # not cut into the hinge-side wall. The installed leaf's closed pose is
    # exactly inset between liners with a 3.5mm seam.
    raw=Matrix.Translation((hx,hy,z))@Euler((0,0,yaw)).to_matrix().to_4x4()
    pivot=raw@Vector((ln+gap,sign*dep/2,0))
    move(pivot.x,pivot.y,pivot.z,a=yaw);grp('DOOR_'+did)
    y0=-sign*dep/2
    box('DoorOak',w/2,y0,bottom+h/2,w,dep,h,.003)
    # Distinct pressed raised panel surfaces with a 4mm-and-8mm physical relief.
    for face in (-1,1):
        surface_y=y0+face*(dep/2+.004)
        for zz,hh in ((.53,.73),(1.49,.77)):
            box('WoodTrim',w/2,surface_y,zz,w-.205,.008,hh,.003)
            box('DoorOak',w/2,surface_y+face*.010,zz,w-.253,.012,hh-.040,.013)
        # One proper latch handle per side and a small actual escutcheon.
        box('Brass',w-.105,y0+face*.032,1.02,.054,.012,.095,.006)
        bulb('Brass',w-.105,y0+face*.052,1.02,.023,.020,.023,16,10)
        tube('Brass',[(w-.105,y0+face*.050,1.02),(w-.205,y0+face*.050,1.02)],.014,12)
    for zz in (.30,1.76):
        tube('Brass',[(0,0,zz-.034),(0,0,zz+.034)],.011,12)
    collider('DOOR_'+did+'_Leaf',w/2,y0,bottom+h/2,w,dep,h)
    door_specs[did]=(Matrix.Translation(pivot)@Euler((0,0,yaw)).to_matrix().to_4x4(),opens)
    move()
def wallx(n,y,x0,x1,z0,z1,opening=None,mat='PlasterCream',th=TH):
    # opening=(center,width,height,doorID or None,swing). Hinge at lower X.
    if not opening:return hwall(n,(x0,y),(x1,y),z0,z1,mat,th)
    c,w,h,did,sg=opening;a=c-w/2;b=c+w/2
    assert x0<=a<b<=x1,(n,a,b,x0,x1)
    if a-x0>.002:hwall(n+'_L',(x0,y),(a,y),z0,z1,mat,th)
    if x1-b>.002:hwall(n+'_R',(b,y),(x1,y),z0,z1,mat,th)
    hwall(n+'_Head',(a,y),(b,y),z0+h,z1,mat,th)
    if did:doorleaf(did,a,y,z0,w,h,0,sg,th)
    else:opening_frame(n,a,y,z0,w,h,0,th)
def wally(n,x,y0,y1,z0,z1,opening=None,mat='PlasterCream',th=TH):
    if not opening:return hwall(n,(x,y0),(x,y1),z0,z1,mat,th)
    c,w,h,did,sg=opening;a=c-w/2;b=c+w/2
    assert y0<=a<b<=y1,(n,a,b,y0,y1)
    if a-y0>.002:hwall(n+'_S',(x,y0),(x,a),z0,z1,mat,th)
    if y1-b>.002:hwall(n+'_N',(x,b),(x,y1),z0,z1,mat,th)
    hwall(n+'_Head',(x,a),(x,b),z0+h,z1,mat,th)
    if did:doorleaf(did,x,a,z0,w,h,pi/2,sg,th)
    else:opening_frame(n,x,a,z0,w,h,pi/2,th)
def railing(n,a,b,z0,z1,height=.88,coll=True):
    # Spanish wrought iron, handrail + slender twisted/splayed rods and curls.
    a=Vector((a[0],a[1],z0));b=Vector((b[0],b[1],z1));d=b-a
    flat=Vector((d.x,d.y,0));L0=flat.length;u=flat.normalized();v=Vector((-u.y,u.x,0))
    grp('Rail_'+n)
    tube('WroughtIron',[a+Vector((0,0,height)),b+Vector((0,0,height))],.027,10)
    count=max(1,round(L0/.15))
    for j in range(count+1):
        p=a+(j/count)*d
        tube('WroughtIron',[p+Vector((0,0,.03)),p+Vector((0,0,height-.02))],.012,8)
        if j%4==2:
            for k in (-1,1):
                pts=[p+u*(k*.052*cos(t*pi/10))+Vector((0,0,height*.55+.12*sin(t*pi/10))) for t in range(19)]
                tube('WroughtIron',pts,.0095,6)
    if coll:
        # Proper slope-aligned box; its upper face roughly follows the visual rail.
        ln=d.length;mid=(a+b)*.5+Vector((0,0,height*.50))
        # rotated full box so along local X exactly matches vector d.
        yaw=math.atan2(d.y,d.x);pitch=-math.atan2(d.z,L0)
        move(mid.x,mid.y,mid.z,a=yaw,ry=pitch)
        collider('Rail_'+n,0,0,0,ln,.082,height)
        move()
def stairflight(n,x0,x1,y0,y1,z0,z1,axis='Y',nsteps=18,rail=True):
    # Closed risers/treads, but ONE continuous oriented ramp collider. Slope
    # follows the tread nosings; no individual step colliders snag capsules.
    grp('Stairs_'+n)
    run=(y1-y0 if axis=='Y' else x1-x0);rise=z1-z0;dr=run/nsteps;dh=rise/nsteps
    for j in range(nsteps):
        if axis=='Y':
            rect(x0,x1,y0+j*dr,y0+(j+1)*dr,z0+j*dh-.16,z0+(j+1)*dh-.031,'DarkBeam')
            rect(x0-.004,x1+.004,y0+j*dr-.004,y0+(j+1)*dr,z0+(j+1)*dh-.031,z0+(j+1)*dh,'WoodFloor')
        else:
            rect(x0+j*dr,x0+(j+1)*dr,y0,y1,z0+j*dh-.16,z0+(j+1)*dh-.031,'DarkBeam')
            rect(x0+j*dr-.004,x0+(j+1)*dr,y0-.004,y1+.004,z0+(j+1)*dh-.031,z0+(j+1)*dh,'WoodFloor')
    # Collision ramp top begins z0 and ends z1; orient only real box,
    # narrow lower edge below treads, no extra solid box across stair aperture.
    angle=math.atan2(rise,run);ln=math.hypot(run,rise);th=.080
    mid=Vector(((x0+x1)/2,(y0+y1)/2,(z0+z1)/2))
    if axis=='Y':
        # local +X goes uphill +Y, local Z up normal.
        norm=Vector((0,-sin(angle),cos(angle)));c=mid-norm*(th/2)
        move(c.x,c.y,c.z,a=pi/2,ry=-angle)
        collider('Stair_'+n+'_Ramp',0,0,0,ln,x1-x0,th)
    else:
        norm=Vector((-sin(angle),0,cos(angle)));c=mid-norm*(th/2)
        move(c.x,c.y,c.z,a=0,ry=-angle)
        collider('Stair_'+n+'_Ramp',0,0,0,ln,y1-y0,th)
    move()
    if rail:
        if axis=='Y':
            for j,x in enumerate((x0+.025,x1-.025)):
                # Single external rail each side, player clearance remains inside stair width.
                railing(n+str(j),(x,y0),(x,y1),z0,z1,.86)
        else:
            railing(n,(x0,y1-.025),(x1,y1-.025),z0,z1,.84)
    stair_specs.append((n,(x0,x1,y0,y1,z0,z1),nsteps))

# FOUNDATION, MAIN FLOOR. Tiling/wood finishes share exact edges with no plane duplicates.
# Sunken living independent slab and raised east (landing) section.
floor('Living',-6.08,.34,0,4.50,L,'WoodFloor')
# Landing above living, leave step aperture x .34..1.10, y .22..1.48
floor('LivingLanding',.34,2.40,1.65,4.43,G,'WoodFloor')
floor('LivingLandingToe',.34,2.20,1.49,1.65,G,'WoodFloor')
floor('FrontHall',1.10,2.20,0,1.49,G,'WoodFloor')
floor('HallToe',.34,1.10,0,.22,G,'WoodFloor')
stairflight('SunkenLiving',.34,1.10,.22,1.49,L,G,'X',3,rail=False)
railing('LivingLanding',(.35,1.49),(.35,4.26),G,G,.81)
# Solid finished wooden riser beneath the railing; never leaves a visible under-platform void.
grp('LivingLandingFascia');rect(.310,.340,1.49,4.43,L,G,'DoorOak','LivingLandingFascia')
# West family slab; step gap toward south at common fireplace partition. Start steps before partition.
floor('Family',-6.86,1.08,4.50,10.85,G,'WoodFloor')
# The basement opening consumes all of the central stair rectangle.
floor('MainCentralNorth',1.08,2.40,7.91,10.85,G,'WoodFloor')
floor('MainEastHall',2.40,3.54,1.65,10.85,G,'WoodFloor')
floor('Dining',2.20,6.76,-3.48,1.65,G,'WoodFloor')
floor('Kitchen',3.54,9.26,1.65,6.39,G,'TileCream')
floor('KitchenNook',6.76,9.26,.10,1.65,G,'TileCream')
floor('BathMain',3.54,6.76,6.39,7.93,G,'TileGreen')
floor('Laundry',3.54,6.76,7.93,10.85,G,'Linoleum')
# Main first-floor void and stacked staircase; rail at east edge for safety.
stairflight('Upper',1.08,2.40,4.43,7.91,G,U,'Y',18,True)
railing('BasementOpeningEast',(2.42,4.43),(2.42,7.91),G,G,.88)
# Small bridge at north end of basement stair main landing, access from family.
# Basement floor and solid retaining perimeter; outside ground removed by integration, not broad terrain hacks.
floor('BasementRoom',2.37,6.07,-1.42,5.12,B,'Concrete',.18)
floor('BasementLanding',1.08,2.37,3.15,4.43,B,'Concrete',.18)
stairflight('Basement',1.08,2.40,4.43,7.91,B,G,'Y',17,True)
# Basement enclosure: independent shape following excavated union, no overlap at junction.
for n,p,q in [
 ('BaseWest',(2.28,-1.42),(2.28,3.15)),('BaseSouth',(2.28,-1.51),(6.16,-1.51)),
 ('BaseEast',(6.16,-1.42),(6.16,5.21)),('BaseNorth',(2.40,5.21),(6.16,5.21)),
 ('BaseStairWest',(.99,3.06),(.99,8.07)),('BaseStairEast',(2.49,5.21),(2.49,8.07)),
 ('BaseLandingSouth',(1.08,3.06),(2.28,3.06)),('BaseStairNorth',(1.08,8.07),(2.40,8.07))]:
    hwall(n,p,q,B,.50,'Concrete',.18)
# Below-grade ceiling underside is actual main slab wherever rooms overlap. For portions
# of lower stair footprint beyond finished floor, deck spans are specifically bounded.
# Main parallel room partitions. Heights meet real upper-floor underside at 3.58.
C=U-.22
# Fireplace common wall at y4.50, open west passage and east landing. Solid firebox and
# broad architectural plaster wall above, not a blocking invisible collider in passage.
wallx('FamilyLiving',4.50,-5.84,1.05,G,C,(-4.91,1.10,2.22,None,0),'PlasterCream',.20)
# Three steps climb 0.45m through west common-wall opening. Keep this away from
# fireplace facade and sofa. Stair from y3.77..4.50 exactly ends family floor.
stairflight('FamilyStep',-5.45,-4.37,3.77,4.50,L,G,'Y',3,False)
hwall('FamilyLivingPlinthWest',(-5.84,4.50),(-5.46,4.50),L,G,'PlasterCream',.20)
hwall('FamilyLivingPlinthEast',(-4.36,4.50),(1.05,4.50),L,G,'PlasterCream',.20)
# Family east wall has real passage at y8.80 alongside stair top, low main access north.
wally('FamilyHall',.97,4.60,10.61,G,C,(8.74,1.15,2.16,None,0))
# East corridor partitions/doors. All doors swing toward room.
wally('KitchenHall',3.54,1.57,6.39,G,C,(4.67,1.12,2.12,'JESSE_KITCHEN',-pi/2))
wally('MainBathHall',3.54,6.39,7.93,G,C,(7.17,1.01,2.10,'JESSE_BATH_MAIN',-pi/2))
wally('LaundryHall',3.54,7.93,10.61,G,C,(8.69,1.04,2.10,'JESSE_LAUNDRY',-pi/2))
wallx('BathLaundry',7.93,3.62,6.52,G,C,mat='PlasterIvory')
wallx('BathKitchen',6.39,3.62,6.52,G,C,mat='PlasterIvory')
wallx('DiningKitchen',1.65,3.62,6.84,G,C,mat='PlasterCream')
# Finish the butt end of the south skirting across the exposed corner.
grp('Detail_DiningKitchenSkirtingEnd');box('WoodTrim',3.529,1.559,G+.054,.182,.022,.108,.004)
wally('DiningNook',6.76,.11,1.57,G,C,mat='PlasterCream')
# Dining doorway is open to hall (no useless dead-end). Hall west border short return.
# western dining boundary is exterior architecture; avoid duplicate skin.
# Upper polygons. Split north rear slab around exact stair hole and clear atrium.
floor('UpperMaster',-9.35,1.08,4.50,10.85,U,'WoodFloor')
floor('UpperStairNorth',1.08,2.40,7.91,10.85,U,'WoodFloor')
floor('UpperEastRear',2.40,6.76,4.50,10.85,U,'WoodFloor')
# no slab at the upper stair lower end; exact stairwell opening remains.
floor('UpperTower',2.20,6.76,-3.48,4.50,U,'WoodFloor')
floor('UpperEastBedroom',6.76,9.38,.10,4.50,U,'WoodFloor')
floor('UpperBay',9.38,10.02,.87,3.54,U,'WoodFloor')
# Upper ceiling line and adjoining shoulder: terminate flush at exact top6.34.
# Roof artist provides outer roof; these flat finished ceilings are separate from it.
for n,x0,x1,y0,y1 in [('Rear',-9.35,6.76,4.50,10.85),('Tower',2.20,6.76,-3.48,4.50),
                       ('East',6.76,9.38,.10,4.50),('Bay',9.38,10.02,.87,3.54)]:
    grp('Ceiling_'+n);slab_vis(x0,x1,y0,y1,CEIL_U,CEIL_U+.10,'PlasterIvory',UPPER_PERIM,'Ceiling_'+n)
# Upper stair east/west guards. The short south toe behind stair is not a corridor.
railing('UpperVoidEast',(2.42,4.54),(2.42,7.91),U,U,.88)
railing('UpperVoidWest',(1.04,4.54),(1.04,7.91),U,U,.88)
# Master suite occupies broad west block (shown in floor plan). Doors open inward.
wally('UpperMasterHall',.73,4.74,10.61,U,TOP,(8.89,1.12,2.13,'JESSE_MASTER',pi/2))
# Deep bathroom and walk-in closet in front of master along south common wall.
wallx('MasterBathNorth',7.50,-3.16,.65,U,TOP,(-1.11,1.05,2.10,'JESSE_MASTER_BATH',-pi/2))
wally('MasterBathWest',-3.08,4.74,7.42,U,TOP)
wallx('MasterClosetNorth',7.50,-5.33,-3.16,U,TOP,(-4.18,1.00,2.10,'JESSE_MASTER_CLOSET',-pi/2))
wally('MasterClosetWest',-5.25,4.74,7.42,U,TOP)
# North closet accessible from master, open gap and shelves.
wallx('MasterRobe',9.60,-3.33,.65,U,TOP,(-.76,1.01,2.08,'JESSE_MASTER_ROBE',pi/2))
wally('MasterRobeWest',-3.25,9.68,10.61,U,TOP)
# Bedroom two north/east behind shared hall and bath.
wally('Bedroom2Hall',3.44,6.36,10.61,U,TOP,(7.49,1.06,2.12,'JESSE_BEDROOM_NORTH',-pi/2))
wallx('Bedroom2Bath',6.36,3.52,6.52,U,TOP)
# Wardrobe above hall edge; door set into short wall left from bedroom.
wallx('UpperNorthStore',9.52,1.00,3.36,U,TOP,(2.27,1.02,2.10,'JESSE_UPPER_STORE',pi/2))
wally('UpperStoreWest',1.08,9.60,10.61,U,TOP)
# Shared bath east of narrow corridor.
wally('Bath2Hall',3.44,4.50,6.36,U,TOP,(5.37,1.03,2.08,'JESSE_BATH_UPPER',-pi/2))
# Actual separating bathroom/bay-bedroom wall per upper floor plan. Join the exterior masonry behind inner finish.
wallx('UpBathBaySouth',4.50,3.52,6.60,U,TOP,mat='PlasterIvory')
# Tower corridor x2.44..3.45; center bedroom east with bay.
wally('Bedroom3Hall',3.44,.18,4.50,U,TOP,(3.29,1.07,2.12,'JESSE_BEDROOM_BAY',-pi/2))
wallx('Bedroom3South',.10,3.52,6.52,U,TOP)
# Tower south bedroom, straightforward end-of-hall door.
wallx('Bedroom4North',.10,2.44,3.52,U,TOP,(2.90,.88,2.11,'JESSE_BEDROOM_TOWER',-pi/2))
# Closets alongside central bedroom; avoid encroaching hall clearance.
wally('BayCloset',4.48,.18,2.02,U,TOP,(1.19,.96,2.08,'JESSE_BAY_CLOSET',pi/2))
wallx('BayClosetNorth',2.10,3.52,4.56,U,TOP)
grp('Detail_BayClosetSkirtingEnd');box('WoodTrim',4.571,2.111,U+.054,.022,.182,.108,.004)
# All partition end faces meet exterior inner wall boundaries. Remaining room finish details follow.
# Visible flat finish caps meet the exact .175m exterior-inset edge of
# neighboring upper-floor slabs. Keep the existing support boxes unchanged
# and the stair opening beyond z=4.43 completely clear.
grp('MainClosures');slab_vis(.94,2.20,0,4.43,C,C+.10,'PlasterCream',MAIN_PERIM,'LivingHallCeiling',render_rect=(.94,2.375,0,4.43));slab_vis(6.76,9.26,4.36,6.39,C,C+.10,'PlasterIvory',MAIN_PERIM,'KitchenRearCeiling',render_rect=(6.585,9.26,4.325,6.39))
# Family room south wall meets the upper-wing slab inset without exposing
# the 75mm gap beyond the wall face. Visual finish only; never bridge stairs.
grp('FamilyCeilingJoint')
for a,b,c,d in interior_slab_rects((-6.86,1.08,4.50,4.675),MAIN_PERIM):rect(a,b,c,d,C,C+.10,'PlasterIvory')
# VAULTED LIVING ROOM: measured inner plaster pitch and authentic timber assembly.
# Exterior roof is a distinct shell 40mm above ceiling; no duplicate roof.
def beam_between(mat,p,q,width,depth):
    d=Vector(q)-Vector(p);m=(Vector(q)+Vector(p))*.5
    R=d.to_track_quat('X','Z').to_matrix().to_4x4()
    global xf;old=xf;xf=Matrix.Translation(m)@R
    box(mat,0,0,0,d.length,width,depth,.006);xf=old
grp('Living_Vault')
for y0,y1,z0,z1 in ((.0,2.25,3.52,4.52),(2.25,4.50,4.52,3.52)):
    vs=[(-6.08,y0,z0),(.94,y0,z0),(.94,y1,z1),(-6.08,y1,z1)]
    verts=vs+[(x,y,z+.035) for x,y,z in vs]
    geo('PlasterCream',verts,[(3,2,1,0),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)])
grp('Living_TimberRafters')
for x in [-5.82,-5.16,-4.50,-3.84,-3.18,-2.52,-1.86,-1.20,-.54,.12,.78]:
    beam_between('DarkBeam',(x,.05,3.43),(x,2.25,4.43),.126,.145)
    beam_between('DarkBeam',(x,2.25,4.43),(x,4.45,3.43),.126,.145)
beam_between('DarkBeam',(-5.96,2.25,4.36),(.94,2.25,4.36),.17,.23)
# Three massive carved timber frames on real bearing walls and across width.
for i,x in enumerate((-5.54,-3.66,.61)):
    grp('Living_Frame_%d'%i)
    box('DarkBeam',x,2.25,3.43,.235,4.10,.27,.013)
    for y in (.16,4.34):
        box('DarkBeam',x,y,1.76,.20,.20,2.88,.008)
        # Visible stepped mortise/bracket at head, carved downstand silhouette.
        for j in range(5):
            dy=(1 if y<2.2 else -1)*(.09+j*.073)
            box('DarkBeam',x,y+dy,3.24+j*.043,.22,.21,.091,.005)
    # Anchor exposed wooden frames; small posts have their precise blockers.
    for j,y in enumerate((.16,4.34)):collider('LivingFrame_%d_%d'%(i,j),x,y,1.76,.20,.20,2.88)
# End partition around high east landing; its upper plaster face seals gable.
grp('Living_GableEast')
geo('PlasterCream',[(.96,0,3.52),(.96,4.50,3.52),(.96,2.25,4.52),
                   (1.07,0,3.52),(1.07,4.50,3.52),(1.07,2.25,4.52)],
    [(0,2,1),(3,4,5),(0,1,4,3),(1,2,5,4),(2,0,3,5)])
# Living west picture-window surround, curtain rod spanning the rectangular sash only.
def curtain_pair(n,x,y,z,width,height,rot=0):
    # Local -Y faces into room. Real closed 4mm fabric skin has two physically
    # distinct sides with opposite normals and closed hems, never duplicated
    # open surfaces which may flip the same normal on FBX export.
    move(x,y,z,a=rot);grp('Curtain_'+n)
    tube('WroughtIron',[(-width/2-.16,0,0),(width/2+.16,0,0)],.017,12)
    for sx in (-1,1):
        a=sx*(width/2+.10)
        tube('WroughtIron',[(a,0,0),(a,.070,0)],.013,10)
        box('WroughtIron',a,.070,0,.056,.021,.072,.008)
    for side in (-1,1):
        cx=side*(width*.39);w=width*.22;verts=[];faces=[]
        NX=29;NZ=12
        for i in range(NX):
            p=-w/2+i*w/(NX-1)
            for j in range(NZ):
                t=j/(NZ-1)
                verts.append((cx+p*(1+.11*t),-.055+.034*sin(i*pi/2.5)+.011*sin(t*4*pi+i),-.030-height*t))
        for i in range(NX-1):
            for j in range(NZ-1):
                a=i*NZ+j;faces.append((a,a+1,a+NZ+1,a+NZ))
        count=len(verts);vs=verts+[(a,b+.004,c) for a,b,c in verts]
        f=faces+[tuple(count+i for i in reversed(p)) for p in faces]
        # Wound perimeter, stitched edge connects actual front to back.
        border=[i*NZ for i in range(NX)]+[(NX-1)*NZ+j for j in range(1,NZ)]+[i*NZ+(NZ-1) for i in range(NX-2,-1,-1)]+[j for j in range(NZ-2,0,-1)]
        for a,b in zip(border,border[1:]+border[:1]):f.append((a,b,b+count,a+count))
        geo('FabricWhite',vs,f,True)
        for k in range(4):ring('Brass',(cx-w/2+(k+.5)*w/4,0,-.013),(1,0,0),.029,.005,14)
    move()
curtain_pair('LivingArch',-5.79,2.10,2.63,1.99,1.73,pi/2)
curtain_pair('LivingFront',-2.33,.29,2.62,1.83,1.80,pi)
# Two-sided fireplace. Thick brick voussoir and actual mortar joints. Opening is black
# behind grate and recessed between real jambs, not a decal or flat silhouette.
def hearth(n,x,y,z,rot):
    move(x,y,z,a=rot);grp('Fireplace_'+n)
    dep=.24;outer=1.12;spring=.81;arch=.53;crown=1.61
    # Masonry cheeks and voussoir mortar: real arch opening, not a solid
    # rectangular cream panel with painted black square behind it.
    for sign in (-1,1):box('Mortar',sign*(outer+arch)/2,0,spring/2,outer-arch,dep,spring)
    theta=sorted({j*pi/28 for j in range(29)}|{math.atan2(crown-spring,outer),pi-math.atan2(crown-spring,outer)})
    def out(a):
        r=min(outer/max(1e-8,abs(cos(a))),(crown-spring)/max(1e-8,sin(a)))
        return r*cos(a),spring+r*sin(a)
    for a,b in zip(theta[:-1],theta[1:]):
        p=[(arch*cos(a),spring+arch*sin(a)),out(a),out(b),(arch*cos(b),spring+arch*sin(b))]
        vs=[(xx,yy,zz) for yy in (-dep/2,dep/2) for xx,zz in p]
        geo('Mortar',vs,[(3,2,1,0),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)])
    # Actual shadowed back of chamber, arched and 300mm behind its brick face.
    p=[(-arch,.104),(arch,.104)]+[(arch*cos(j*pi/32),spring+arch*sin(j*pi/32)) for j in range(33)]
    vs=[(xx,yy,zz) for yy in (.091,.115) for xx,zz in p];cnt=len(p)
    geo('BlackPlastic',vs,[tuple(reversed(range(cnt))),tuple(range(cnt,cnt*2))]+[(i,(i+1)%cnt,(i+1)%cnt+cnt,i+cnt) for i in range(cnt)])
    box('BrickHearth',0,-.20,.055,2.42,.61,.110,.018)
    # Handmade visible brick courses and keystone ring.
    for row in range(6):
        zz=.13+row*.118
        for sign in (-1,1):
            xa=sign*.82
            for j in range(3):
                xx=xa+(j-1)*.177+(.037 if row%2 else -.037)
                if .54<abs(xx)<1.12:box('BrickHearth',xx,-.153,zz,.164,.084,.107,.005)
    for j in range(15):
        t0=j*pi/15+.012;t1=(j+1)*pi/15-.012;r0=.53;r1=.76
        poly=[(r0*cos(t0),spring+r0*sin(t0)),(r1*cos(t0),spring+r1*sin(t0)),(r1*cos(t1),spring+r1*sin(t1)),(r0*cos(t1),spring+r0*sin(t1))]
        vs=[(a,b,c) for b in (-.195,-.105) for a,c in poly]
        geo('BrickHearth',vs,[(3,2,1,0),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)])
    box('DarkBeam',0,-.075,crown+.075,2.42,.43,.15,.014)
    # Solid top-to-bottom fitted wrought iron guard, mounting brackets in brick.
    gy=-.223;rr=.557
    top=[(rr*cos(j*pi/30),gy,spring+rr*sin(j*pi/30)) for j in range(31)]
    frame=[(-rr,gy,.136),(rr,gy,.136),(rr,gy,spring)]+top[1:]+[(-rr,gy,.136)]
    tube('WroughtIron',frame,.021,12)
    for i in range(9):
        xx=-.48+i*.12;h=spring+sqrt(max(0,rr*rr-xx*xx))-.024
        tube('WroughtIron',[(xx,gy,.145),(xx,gy,h)],.011,9)
    for i in (-1,1):
        pts=[(i*.16+.12*cos(t*pi/14),gy-.007,.59+.14*sin(t*pi/14)) for t in range(29)]
        tube('WroughtIron',pts,.009,9)
        box('WroughtIron',i*.54,-.205,.122,.11,.09,.024,.004)
        for zz in (.31,.76):box('WroughtIron',i*.556,-.199,zz,.044,.045,.080,.004)
    for i in range(3):
        tube('DarkBeam',[(-.32+i*.08,.015,.17+i*.055),(.32-i*.11,-.14,.20+i*.065)],.065,10)
    collider('Hearth_'+n,0,-.18,.13,2.40,.60,.25)
    collider('Fireplace_'+n,0,.015,.88,2.27,.28,1.76)
    move()
hearth('Living',-2.30,4.28,L,0)
hearth('Family',-2.30,4.72,G,pi)

# FURNITURE LIBRARY, modeled original 2008-2011 objects, real scale; grouping is
# by room and function so the baker can cull and inspect individual major props.
def sofa(n,x,y,z,w=2.35,d=.89,rot=0,mat='SofaBrown'):
    move(x,y,z,a=rot);grp(n)
    # Low heavy padded sofa: separate sprung base, cushions, rolled arms, seams.
    for sx in (-1,1):
        for sy in (-1,1):
            box('DarkBeam',sx*(w/2-.16),sy*(d/2-.14),.08,.12,.12,.16,.012)
    box(mat,0,0,.25,w,d,.29,.085)
    box(mat,0,-d*.33,.62,w,.22,.69,.085)
    for s in (-1,1):box(mat,s*(w/2-.14),.05,.48,.28,d*.88,.45,.105)
    k=3 if w>1.8 else (2 if w>1.2 else 1);cw=(w-.60)/k
    for i in range(k):
        xx=-w/2+.30+(i+.5)*cw
        box(mat,xx,.055,.435,cw-.014,d*.66,.17,.061)
        box(mat,xx,-.205,.74,cw-.014,.20,.45,.082)
    for xx in (-w*.32,w*.31):
        a=.49 if w>1.7 else .28
        # skewed throw pillow in aged neutral/dark accent
        box('Cushion' if xx<0 else 'Rug',xx,-.085,.76,a,.18,a,.064)
    collider(n,0,0,.48,w,d,.96);move()
def table(n,x,y,z,w,d,height=.52,rot=0,mat='DoorOak',shelf=False):
    move(x,y,z,a=rot);grp(n)
    box(mat,0,0,height-.032,w,d,.064,.019)
    for sx in (-1,1):
        for sy in (-1,1):
            px=sx*(w/2-.10);py=sy*(d/2-.10)
            lathe('WoodTrim',px,py,[(.008,.035,.035),(.09,.046,.046),(height-.095,.029,.029),(height-.055,.039,.039)],12)
    if shelf:box(mat,0,0,.16,w-.13,d-.12,.04,.011)
    collider(n,0,0,height*.5,w,d,height);move()
def chair(n,x,y,z,rot=0,mat='WoodTrim',dining=True):
    move(x,y,z,a=rot);grp(n)
    for sx in (-1,1):
        for sy in (-1,1):tube(mat,[(sx*.21,sy*.20,.015),(sx*.18,sy*.17,.44)],.023,8)
    box(mat,0,0,.465,.50,.48,.075,.016)
    box('Cushion' if dining else mat,0,.02,.512,.444,.42,.065,.022)
    for sx in (-1,1):tube(mat,[(sx*.205,-.18,.45),(sx*.205,-.237,.99)],.025,9)
    box(mat,0,-.226,.954,.46,.075,.10,.018)
    for i in range(3):
        tube(mat,[(-.13+i*.13,-.221,.58),(-.13+i*.13,-.233,.916)],.018,8)
    collider(n,0,0,.50,.51,.51,1.0);move()
def case(n,x,y,z,w,d,h,rot=0,mat='DoorOak',shelves=0,handles=True):
    # Cabinet/wardrobe, front faces local +Y. Cases are not block-solid artwork.
    move(x,y,z,a=rot);grp(n)
    box(mat,0,-d*.42,h/2,w,d*.16,h,.008)
    for k in (-1,1):box(mat,k*(w/2-.033),0,h/2,.065,d,h,.008)
    for k in (0,1):box(mat,0,0,.035+k*(h-.07),w-.13,d,.07,.009)
    if shelves:
        for i in range(shelves):
            zz=(i+1)*h/(shelves+1);box(mat,0,.009,zz,w-.13,d-.06,.04,.005)
    else:
        for k in (-1,1):
            xx=k*w*.245;box(mat,xx,d/2+.014,h/2,w*.49-.015,.028,h-.082,.014)
            if handles:
                tube('Brass',[(xx+k*-.115,d/2+.033,h*.63),(xx+k*-.115,d/2+.058,h*.63)],.012,8)
                tube('Brass',[(xx+k*-.115,d/2+.058,h*.60),(xx+k*-.115,d/2+.058,h*.69)],.011,8)
    collider(n,0,0,h/2,w,d+.03,h);move()
def rug(n,x,y,z,w,d,rot=0):
    move(x,y,z,a=rot);grp('Rug_'+n)
    # top face single nonoverlapping plate, UV mapped full authored carpet motif.
    # underside surface intentionally dark, 6mm actual thickness.
    box('RugPattern',0,0,.004,w,d,.008)
    # geometry UV of rotated rectangular plane uses recorded local transform
    rug_rects['Rug_'+n]=(xf.inverted().copy(),w,d)
    move()
def framed(n,x,y,z,w,h,rot=0,art='Paper'):
    move(x,y,z,a=rot);grp(n)
    box('WoodTrim',0,0,0,w,.030,h,.005)
    box('FabricWhite',0,-.019,0,w-.06,.008,h-.06,.002)
    box(art,0,-.025,0,w-.14,.004,h-.14,.002)
    # quiet original abstract landscape/period paper print using geometry.
    box('PaintBlue',0,-.028,.055,w*.60,.002,h*.35)
    box('PaintGreen',0,-.030,-.060,w*.64,.002,h*.23)
    move()
def books(n,x,y,z,count=6,rot=0,width=.12):
    move(x,y,z,a=rot);grp(n)
    for i in range(count):
        wi=width*(.72+(i%3)*.10);hi=.22+(i%4)*.041;xx=(i-(count-1)/2)*width
        mat=['Rug','PaintGreen','DarkBeam','PaintBlue','Leather'][i%5]
        box(mat,xx,0,hi/2,wi,.16,hi,.005)
        box('Paper',xx,.002,hi/2,wi-.025,.145,hi-.025,.004)
        box(mat,xx,-.082,hi/2,wi,.012,hi,.002)
    move()
def standinglamp(n,x,y,z,h=1.55):
    grp(n)
    lathe('Brass',x,y,[(z,.15,.15),(z+.026,.15,.15),(z+.045,.10,.10)],22)
    tube('Brass',[(x,y,z+.04),(x,y,z+h-.24)],.013,10)
    lathe('FabricWhite',x,y,[(z+h-.25,.23,.23),(z+h,.14,.14)],26)
    bulb('Glow',x,y,z+h-.17,.057,.057,.072,14,9)
    collider(n,x,y,z+.025,.30,.30,.05)
def ceilinglight(n,x,y,z,top,kind='Warm'):
    if abs(top-TOP)<.001:top=CEIL_U;z=min(z,top-.24)
    grp('Fixture_'+n)
    tube('WroughtIron',[(x,y,top),(x,y,z+.10)],.014,10)
    lathe('Brass',x,y,[(top-.03,.09,.09),(top,.09,.09)],18)
    lathe('FabricWhite',x,y,[(z-.13,.34,.34),(z+.08,.225,.225)],24)
    bulb('Glow',x,y,z-.025,.10,.10,.075,14,9)
    lampmark(n,x,y,z-.15)
def light_chandelier(x,y,z,ceiling):
    grp('Living_Chandelier')
    for j in range(7):
        a=j*2*pi/7;sx=x+.31*cos(a);sy=y+.31*sin(a)
        pts=[(x,y,z+.04),(x+.18*cos(a),y+.18*sin(a),z-.16),(sx,sy,z-.10),(sx,sy,z+.13)]
        tube('WroughtIron',pts,.016,10);lathe('Brass',sx,sy,[(z+.12,.047,.047),(z+.15,.036,.036)],13)
        tube('FabricWhite',[(sx,sy,z+.15),(sx,sy,z+.26)],.021,12)
        bulb('Glow',sx,sy,z+.275,.025,.025,.045,12,8)
    tube('WroughtIron',[(x,y,z),(x,y,ceiling)],.022,10)
    lathe('Brass',x,y,[(z-.11,.036,.036),(z,.078,.078),(z+.12,.055,.055)],19)
    lampmark('LIVING',x,y,z-.03)

# Living room: show-era darker upholstery and modest period clutter; original
# architecture and exposed beams match supplied photos, no listing piano.
rug('Living',-2.64,2.30,L,3.04,2.64)
sofa('LivingSofa',-2.77,1.38,L,2.36,.88,0)
sofa('LivingArmchair',-1.10,3.20,L,1.03,.82,pi/2,'ChairRose')
table('LivingCoffeeTable',-2.69,2.58,L,1.35,.67,.47,0,'DarkBeam',True)
grp('Detail_LivingTable')
for i in range(3):
    box('Paper',-2.95+i*.038,2.58,L+.489+i*.012,.26,.18,.012,.002)
    box('PaintBlue',-2.95+i*.038,2.58,L+.495+i*.012,.26,.18,.006,.001)
lathe('Ceramic',-2.18,2.52,[(L+.47,.049,.049),(L+.51,.060,.060),(L+.61,.059,.059)],16)
table('LivingSideTable',-4.18,1.35,L,.51,.53,.60)
standinglamp('LivingLamp',-.48,4.04,L,1.62)
framed('LivingFrameWest',-5.80,.70,2.10,.42,.52,pi/2,'Paper')
framed('LivingFrameFront',-3.65,.255,2.14,.42,.50,pi,'WallPaper')
framed('LivingFrameNearHearth',-.67,4.30,2.42,.39,.45,0,'Paper')
# S3 small CRT/early flat panel, no modern thin bezel.
case('LivingMediaShelf',-.14,3.93,L,.52,.52,.68,pi/2,'DarkBeam',2)
move(-.12,3.92,L+.68,a=pi/2);grp('LivingPeriodTV')
box('BlackPlastic',0,0,.27,.49,.35,.47,.043)
box('BlackPlastic',0,.181,.28,.45,.018,.39,.018)
box('PaintBlue',0,.194,.28,.40,.008,.34,.017)
move()
light_chandelier(-2.51,2.25,3.18,4.29)
# Family room (rear) open passage around seating + southwest French doors.
rug('Family',-2.73,7.40,G,3.50,2.64,pi/2)
sofa('FamilySofa',-3.04,6.03,G,2.55,.94,0,'Leather')
sofa('FamilyChair',-4.67,7.57,G,1.09,.90,-pi/2,'SofaBrown')
table('FamilyCoffee',-2.94,7.32,G,1.36,.75,.49,0,'DarkBeam',True)
case('FamilyMedia',-2.80,9.87,G,1.65,.48,.55,pi,'WoodTrim',2)
move(-2.80,9.86,G+.55,a=pi);grp('FamilyPeriodElectronics')
box('BlackPlastic',0,0,.38,.96,.29,.70,.06)
box('PaintBlue',0,.154,.37,.87,.014,.58,.035)
box('BlackPlastic',0,0,.035,.52,.28,.08,.019)
# VCR/game console, period cassette bays.
box('Silver',-.37,.02,-.20,.30,.25,.055,.006)
box('BlackPlastic',.18,.02,-.20,.32,.26,.07,.008);move()
standinglamp('FamilyReadingLamp',-4.63,5.63,G,1.57)
case('FamilyBookshelf',.70,6.05,G,.81,.32,1.90,pi/2,'DoorOak',4)
for j in range(4):books('Detail_FamilyBooks',.70,6.05,G+.08+j*.38,5,pi/2,.10)
table('FamilySideTable',-4.69,8.48,G,.55,.55,.57)
ceilinglight('FAMILY',-3.16,8.05,3.16,C)
# Narrow hall: unobstructed center x~2.99.
ceilinglight('HALL_NORTH',2.93,9.78,3.27,C)
ceilinglight('HALL_SOUTH',2.92,2.78,3.28,C)
# KITCHEN: year-appropriate stained timber Shaker units, stainless sinks/stove,
# warm mottled counters and an open island. Facing directions explicitly modeled.
def kbase(n,x,y,z,w,d=.62,rot=0,appliance=None):
    move(x,y,z,a=rot);grp(n)
    h=.90
    box('WoodTrim',0,0,.055,w-.06,d-.07,.11)
    box('DoorOak',0,0,.49,w,d,h-.12,.009)
    box('Marble',0,.015,h+.019,w+.014,d+.052,.038,.007)
    for i in range(max(1,round(w/.54))):
        k=max(1,round(w/.54));cw=w/k;xx=-w/2+(i+.5)*cw
        box('WoodTrim',xx,d/2+.011,.49,cw-.022,.022,.67,.006)
        box('DoorOak',xx,d/2+.027,.49,cw-.072,.010,.59,.006)
        tube('Brass',[(xx+.13,d/2+.039,.69),(xx+.13,d/2+.070,.69)],.010,8)
        tube('Brass',[(xx+.13,d/2+.070,.63),(xx+.13,d/2+.070,.76)],.009,8)
    collider(n,0,0,.468,w+.015,d+.052,.936)
    move()
def khigh(n,x,y,z,w,h=.77,rot=0):
    # bottom z+1.40, front +Y, fixed to wall.
    case(n,x,y,z+1.41,w,.33,h,rot,'DoorOak')
def sinkunit(n,x,y,z,rot=0):
    # Single open stainless bowl and counter with genuine basin opening.
    move(x,y,z,a=rot);grp(n)
    # Solid lower case plus an actual four-sided upper frame, leaving the
    # stainless bowl unobstructed. Retain the same exterior and collider.
    box('DoorOak',0,0,.36,.91,.61,.72,.010)
    for k in (-1,1):
        box('DoorOak',k*.3775,0,.81,.155,.61,.18,.005)
        box('DoorOak',0,k*.255,.81,.60,.10,.18,.005)
    for k in (-1,1):
        box('WoodTrim',k*.222,.316,.48,.43,.023,.70,.007)
        box('DoorOak',k*.222,.332,.48,.35,.009,.63,.006)
        tube('Brass',[(k*.10,.348,.68),(k*.10,.375,.68)],.011,8)
    # top composed of four separate broad surfaces.
    for k in (-1,1):box('Marble',k*.369,0,.920,.17,.67,.04,.008)
    for k in (-1,1):box('Marble',0,k*.265,.920,.57,.14,.04,.007)
    # concave rectangular bowl floor + side walls as formed metal
    box('Steel',0,0,.755,.55,.37,.025,.014)
    for k in (-1,1):
        box('Steel',k*.277,0,.836,.024,.39,.17,.008)
        box('Steel',0,k*.185,.836,.55,.024,.17,.008)
    box('Silver',0,0,.927,.59,.40,.015,.007) if False else None
    tube('Silver',[(0,-.246,.94),(0,-.246,1.10),(0,-.19,1.20),(0,-.08,1.20),(0,.03,1.10)],.015,12)
    for xx in (-.12,.12):bulb('Silver',xx,-.26,.98,.032,.030,.023,12,8)
    collider(n,0,0,.468,.93,.67,.936);move()
def fridge(n,x,y,z,rot=0):
    move(x,y,z,a=rot);grp(n)
    box('Ceramic',0,0,.90,.83,.72,1.79,.035)
    box('Ceramic',0,.374,.54,.79,.07,1.02,.024)
    box('Ceramic',0,.374,1.422,.79,.07,.70,.026)
    for zz,hh in ((.67,.42),(1.43,.30)):
        tube('Silver',[(-.30,.42,zz-hh/2),(-.30,.47,zz-hh/2+.03),(-.30,.47,zz+hh/2-.03),(-.30,.42,zz+hh/2)],.016,10)
    box('BlackPlastic',0,.32,.067,.75,.05,.083,.012)
    for i in range(3):box('Paper',.15-i*.12,.415,.90+i*.14,.12,.005,.14,.003)
    collider(n,0,0,.90,.83,.80,1.80);move()
# East perimeter kitchen counter faces west. Keep rear exterior door (north),
# window and independent glazing visible; no upper cabinet directly over glazing.
kbase('KitchenEastSouth',8.66,2.50,G,1.04,.64,pi/2)
sinkunit('KitchenSink',8.66,3.54,G,pi/2)
kbase('KitchenEastNorth',8.66,4.57,G,1.04,.64,pi/2)
kbase('KitchenEastFar',8.66,5.63,G,.99,.64,pi/2)
khigh('KitchenHighSouth',8.855,3.02,G,.88,.71,pi/2)
khigh('KitchenHighNorth',8.855,5.70,G,.90,.71,pi/2)
# West back wall units on the south side of the door to hallway.
kbase('KitchenSouthWest',4.04,2.10,G,.88,.62,-pi/2)
kbase('KitchenSouthWest2',4.04,3.00,G,.88,.62,-pi/2)
khigh('KitchenHighWest',3.81,2.54,G,1.52,.68,-pi/2)
fridge('KitchenFridge',5.56,5.96,G,pi)
# Island center follows supplied plan; legs, drawers, vented gas range and controls.
move(6.34,4.02,G);grp('KitchenIsland')
box('WoodTrim',0,0,.06,1.43,.77,.12)
box('DoorOak',0,0,.49,1.56,.86,.83,.016)
box('Marble',0,0,.935,1.75,1.01,.07,.012)
for x in (-.42,.42):
    box('WoodTrim',x,-.44,.50,.72,.027,.69,.01)
    box('DoorOak',x,-.459,.50,.64,.012,.59,.01)
    tube('Brass',[(x-.13,-.472,.72),(x+.13,-.472,.72)],.012,8)
box('BlackPlastic',0,0,.986,.82,.59,.035,.01)
for xx in (-.24,.24):
    for yy in (-.16,.16):
        ring('Silver',(xx,yy,1.012),(0,0,1),.115,.012,21)
        lathe('BlackPlastic',xx,yy,[(1.00,.073,.073),(1.023,.073,.073)],20)
        for a in range(4):
            q=a*pi/2;tube('WroughtIron',[(xx+.055*cos(q),yy+.055*sin(q),1.033),(xx+.14*cos(q),yy+.14*sin(q),1.033)],.013,8)
for i in range(4):lathe('BlackPlastic',-.18+i*.12,-.36,[(1.00,.029,.029),(1.026,.028,.028)],12)
collider('KitchenIsland',0,0,.503,1.75,1.01,1.006);move()
# Small kitchen devices: corded period toaster, kettle, coffee brewer.
move(8.66,5.12,G+.94,a=pi/2);grp('KitchenAppliances')
box('Silver',0,0,.12,.30,.22,.24,.028)
for i in (-1,1):box('BlackPlastic',i*.053,0,.248,.055,.16,.012,.005)
move(4.05,2.31,G+.94,a=-pi/2)
box('BlackPlastic',0,0,.15,.25,.28,.30,.024)
lathe('Glass',0,.07,[(.06,.08,.08),(.20,.095,.095),(.21,.08,.08)],19)
tube('BlackPlastic',[(.085,.06,.08),(.13,.06,.13),(.092,.06,.20)],.016,9)
move()
# Ceramic crock with utensils; jars grounded on island.
grp('Detail_KitchenWorktop')
lathe('Ceramic',6.98,4.24,[(G+.971,.067,.067),(G+1.12,.078,.078)],20)
for i in range(3):tube('WoodTrim',[(6.95+i*.03,4.24,G+1.02),(6.92+i*.058,4.22,G+1.31)],.009,8)
ceilinglight('KITCHEN',6.32,4.02,3.16,C)
# Breakfast nook in southeast projection. Maintains passable routes near cabinets.
# Preserve both seats and their spacing while leaving an actual .61m west
# aisle for the .482m walking capsule.
table('NookTable',7.96,1.07,G,1.02,.66,.76)
chair('NookChairN',7.96,1.74,G,pi)
chair('NookChairE',8.72,.99,G,pi/2)
ceilinglight('NOOK',7.8,1.22,3.16,C)
# Dining room table/chairs, modest dark oak and warm domestic runner.
table('DiningTable',4.59,-1.23,G,1.72,.94,.77,pi/2,'DoorOak')
for i,yy in enumerate((-1.77,-.69)):
    chair('DiningChairW'+str(i),3.83,yy,G,-pi/2)
    chair('DiningChairE'+str(i),5.35,yy,G,pi/2)
chair('DiningChairS',4.59,-2.39,G,0)
chair('DiningChairN',4.59,-.07,G,pi)
case('DiningHutch',6.29,.56,G,1.10,.36,1.36,pi/2,'DarkBeam',3)
grp('Detail_DiningCenter')
lathe('Ceramic',4.59,-1.23,[(G+.78,.095,.095),(G+.84,.126,.126),(G+.99,.049,.049),(G+1.02,.061,.061)],20)
for j in range(4):
    tube('WoodTrim',[(4.59,-1.23,G+.95),(4.59+.09*cos(j*1.57),-1.23+.09*sin(j*1.57),G+1.19)],.008,6)
ceilinglight('DINING',4.59,-1.23,3.18,C)
# Bathroom utilities are ceramic fixtures with distinct actual tank/bowl/rim etc.
def revolve_shell(mat,cx,cy,prof,n=56,close=False):
    """Profile rings with no lathe end-cap disk; model inner bowl and outer
    body as one surface with intentional shallow drain opening."""
    vs=[(cx+rx*cos(i*2*pi/n),cy+ry*sin(i*2*pi/n),z) for z,rx,ry in prof for i in range(n)]
    m=len(prof);fs=[(j*n+i,j*n+(i+1)%n,(j+1)*n+(i+1)%n,(j+1)*n+i) for j in range(m-1) for i in range(n)]
    if close:fs.extend([((m-1)*n+i,(m-1)*n+(i+1)%n,(i+1)%n,i) for i in range(n)])
    geo(mat,vs,fs,True)
def rect_ring_counter(xw,yd,center_y,zbot,ztop,hrx,hry):
    # Exact rectangular boundary, with curved interior hole and complete outer/
    # inner thickness. Counter cannot generate a flat disk across sink opening.
    angles=sorted({i*2*pi/64 for i in range(64)}|{(math.atan2(yy-center_y,xx)+2*pi)%(2*pi) for xx in (-xw/2,xw/2) for yy in (-yd/2,yd/2)})
    outer=[];inner=[]
    for a in angles:
        dx=cos(a);dy=sin(a)
        tx=(xw/2)/max(abs(dx),1e-9);ty=((yd/2-center_y) if dy>0 else (yd/2+center_y))/max(abs(dy),1e-9)
        t=min(tx,ty);outer.append((t*dx,center_y+t*dy));inner.append((hrx*dx,center_y+hry*dy))
    m=len(angles);vs=[(x,y,z) for z in (zbot,ztop) for loop in (outer,inner) for x,y in loop]
    fs=[]
    for i in range(m):
        j=(i+1)%m
        fs.extend([(2*m+i,2*m+j,3*m+j,3*m+i),(i,m+i,m+j,j),(i,j,2*m+j,2*m+i),(m+i,3*m+i,3*m+j,m+j)])
    geo('Marble',vs,fs)
def toilet(n,x,y,z,rot=0,compact=1.0):
    global xf
    move(x,y,z,a=rot);xf=xf@Matrix.Diagonal((1,compact,1,1));grp(n)
    # True hollow porcelain body, neck, deep basin and smooth elliptical rim.
    pr=[(.003,.128,.145),(.06,.142,.156),(.18,.148,.165),(.26,.177,.218),
        (.35,.210,.252),(.405,.213,.258),(.433,.205,.251),(.442,.193,.237),
        (.435,.179,.221),(.397,.165,.200),(.344,.137,.164),(.282,.092,.116),
        (.221,.052,.069),(.205,.032,.045),(.200,.032,.045)]
    revolve_shell('Ceramic',0,.100,pr,56,True)
    # Seat ring follows actual ellipse and is closed, no malformed torus seams.
    seat=[(.441,.207,.251),(.457,.208,.252),(.469,.199,.242),(.467,.181,.223),
          (.451,.172,.214),(.441,.175,.217)]
    revolve_shell('Ceramic',0,.100,seat,56,True)
    # Small water well deep in bowl, not a full-height blue plane.
    lathe('PaintBlue',0,.10,[(.216,.042,.054),(.220,.056,.073)],36)
    box('Ceramic',0,-.190,.61,.386,.208,.46,.034)
    box('Ceramic',0,-.190,.862,.401,.224,.042,.016)
    tube('Silver',[(.193,-.17,.77),(.235,-.17,.77)],.012,10)
    # Back supply pipe connects concealed sanitary fitting toward wall.
    tube('Silver',[(0,-.274,.13),(0,-.302,.13)],.013,12)
    collider(n,0,.030,.435,.43,.66,.87);move()
def vanity(n,x,y,z,w=.74,rot=0,compact=1.0):
    global xf
    move(x,y,z,a=rot);xf=xf@Matrix.Diagonal((1,compact,1,1));grp(n)
    # Case + four distinct actual frame doors at front. Open counter ring and
    # honest smooth ceramic bowl with low drain; no filled or distorted disk.
    box('DoorOak',0,0,.402,w,.49,.804,.012)
    for k in (-1,1):box('WoodTrim',k*w*.245,.253,.38,w*.47,.019,.66,.007)
    for k in (-1,1):tube('Brass',[(k*.10,.272,.58),(k*.10,.30,.58),(k*.10,.30,.70)],.010,9)
    rect_ring_counter(w+.035,.53,.025,.805,.860,.143,.104)
    prof=[(.853,.176,.124),(.874,.220,.153),(.913,.255,.184),(.944,.257,.187),
          (.950,.244,.178),(.944,.225,.161),(.917,.200,.142),(.887,.147,.106),
          (.868,.079,.061),(.865,.025,.025),(.858,.023,.023)]
    revolve_shell('Ceramic',0,.025,prof,56,True)
    ring('Silver',(0,.025,.867),(0,0,1),.023,.004,26)
    lathe('BlackPlastic',0,.025,[(.854,.016,.016),(.857,.016,.016)],24)
    tube('Silver',[(0,-.169,.858),(0,-.169,.993),(0,-.115,1.034),(0,-.041,1.034),(0,.008,.975)],.013,14)
    for xx in (-.103,.103):
        lathe('Silver',xx,-.17,[(.860,.028,.028),(.884,.028,.028)],18)
        tube('Silver',[(xx,-.17,.887),(xx+(.044 if xx>0 else -.044),-.17,.887)],.010,9)
    # Real mounted framed polished mirror, backed against wall; actual face
    # points toward operator, not floating above basin in free space.
    box('WoodTrim',0,-.276,1.47,w-.045,.034,.70,.008)
    box('Mirror',0,-.253,1.47,w-.09,.012,.644,.004)
    for xx in (-w*.27,w*.27):box('Steel',xx,-.295,1.72,.045,.018,.052,.004)
    collider(n,0,0,.475,w+.04,.54,.950);move()
def rr_loop(rx,ry,r,n=10):
    pts=[];r=min(r,rx*.9,ry*.9)
    for sx,sy,start in ((1,1,0),(-1,1,pi/2),(-1,-1,pi),(1,-1,3*pi/2)):
        cx=sx*(rx-r);cy=sy*(ry-r)
        for i in range(n):
            a=start+pi/2*i/(n-1);pts.append((cx+r*cos(a),cy+r*sin(a)))
    return pts
def bathtub(n,x,y,z,rot=0,length=1.60):
    move(x,y,z,a=rot);grp(n)
    # One molded rounded-rectangle bathtub shell: joined exterior, rim, inner
    # sloped sides and true basin floor. No overlapping side-wall boxes.
    prof=[(.006,length/2-.044,.326,.065),(.085,length/2-.025,.341,.074),
          (.48,length/2-.003,.358,.082),(.553,length/2,.365,.084),
          (.568,length/2-.016,.351,.078),(.555,length/2-.076,.288,.065),
          (.483,length/2-.091,.270,.067),(.198,length/2-.172,.221,.111),
          (.153,length/2-.190,.205,.110)]
    vs=[(xx,yy,zz) for zz,rx,ry,r in prof for xx,yy in rr_loop(rx,ry,r,10)]
    m=len(rr_loop(.8,.36,.08,10));fs=[]
    for j in range(len(prof)-1):
        for i in range(m):fs.append((j*m+i,j*m+(i+1)%m,(j+1)*m+(i+1)%m,(j+1)*m+i))
    fs.append(tuple(reversed(range(m))));fs.append(tuple(range((len(prof)-1)*m,len(prof)*m)))
    geo('Ceramic',vs,fs,True)
    lathe('Silver',length*.32,0,[(.155,.026,.026),(.163,.029,.029)],22)
    lathe('BlackPlastic',length*.32,0,[(.163,.015,.015),(.168,.015,.015)],18)
    tube('Silver',[(length*.38,-.16,.565),(length*.38,-.16,.672),(length*.30,-.10,.672)],.014,12)
    for i in (-1,1):bulb('Silver',length*.38,.10*i,.594,.031,.026,.026,14,9)
    collider(n,0,0,.291,length,.73,.582);move()
# Main small guest bath (plan 9'5 x4'2), fixtures along far east edge, passage clear at x4.1.
toilet('MainBathWC',6.22,6.83,G,pi/2)
vanity('MainBathVanity',5.22,7.56,G,.78,pi)
ceilinglight('MAIN_BATH',5.05,7.22,3.23,C)
# Utility/laundry: older white front-loader, shelving, towels and folded boxes.
def washer(n,x,y,z,rot=0):
    move(x,y,z,a=rot);grp(n)
    box('Ceramic',0,0,.445,.64,.64,.89,.027)
    box('Silver',0,.327,.75,.59,.029,.15,.009)
    for i in range(3):bulb('BlackPlastic',-.19+i*.17,.351,.752,.025,.019,.025,12,8)
    tube('DarkBeam',[(0,.324,.41),(0,.349,.41)],.237,24)
    ring('Silver',(0,.363,.41),(0,1,0),.223,.028,28)
    tube('Glass',[(0,.360,.41),(0,.373,.41)],.185,25)
    collider(n,0,0,.445,.64,.70,.89);move()
washer('LaundryWasher',5.48,10.15,G,pi)
washer('LaundryDryer',6.16,10.15,G,pi)
sinkunit('LaundrySink',4.48,10.17,G,pi)
case('LaundryShelf',6.20,8.52,G,.64,.41,1.72,pi/2,'WoodTrim',3)
grp('Detail_LaundryTowels')
for i in range(3):box('FabricWhite',6.20,8.52,G+.47+i*.055,.28,.35,.052,.009)
ceilinglight('LAUNDRY',5.18,9.20,3.24,C)
# ---------------------------------------------------------------------------
# UPPER LEVEL: four bedrooms as the supplied floor plan, closets and two baths.
def bed(n,x,y,z,w=1.54,d=2.04,rot=0,cloth='FabricWhite',head='DoorOak'):
    # Headboard local -Y; foot and access +Y. Mattress/bed frame/linens real volumes.
    move(x,y,z,a=rot);grp(n)
    for sx in (-1,1):
        for sy in (-1,1):
            box(head,sx*(w/2-.11),sy*(d/2-.12),.10,.10,.10,.20,.014)
    box(head,0,0,.24,w+.08,d+.08,.28,.013)
    box('FabricWhite',0,0,.48,w,d,.23,.069)
    box(cloth,0,.22,.621,w+.032,d*.68,.075,.028)
    # Draped cover at foot and sides, slightly wrinkled folded edges.
    for sx in (-1,1):
        box(cloth,sx*(w*.5+.006),.23,.51,.025,d*.65,.22,.015)
    box(cloth,0,d*.49,.48,w+.03,.045,.28,.02)
    box(head,0,-d/2-.045,.67,w+.13,.10,1.18,.020)
    for sx in (-1,1):
        box('FabricWhite',sx*w*.24,-d*.32,.66,w*.43,.46,.12,.067)
    collider(n,0,0,.60,w+.13,d+.13,1.2);move()
def dresser(n,x,y,z,w=.92,rot=0,h=.81):
    move(x,y,z,a=rot);grp(n)
    box('DoorOak',0,0,h/2,w,.47,h,.012)
    for j in range(3):
        box('WoodTrim',0,.246,.14+j*(h-.10)/3,w-.038,.02,(h-.105)/3,.005)
        box('DoorOak',0,.260,.14+j*(h-.10)/3,w-.085,.012,(h-.15)/3,.007)
        tube('Brass',[(-.095,.275,.14+j*(h-.10)/3),(.095,.275,.14+j*(h-.10)/3)],.012,10)
    collider(n,0,0,h/2,w,.51,h);move()
# Master bedroom in large west wing (post purchase, sparse personal props with
# family-era fixtures retained, period stereo/TV; no unsupported exact set claim).
bed('MasterBed',-7.25,8.81,U,1.66,2.12,pi,'FabricBlue')
table('MasterNightWest',-8.37,9.53,U,.51,.50,.58)
table('MasterNightEast',-6.12,9.53,U,.51,.50,.58)
dresser('MasterDresser',-7.30,5.02,U,1.40,0,.86)
table('MasterDesk',-5.83,5.05,U,.98,.56,.77,0,'DarkBeam')
chair('MasterDeskChair',-5.83,5.68,U,pi)
move(-5.83,5.05,U+.77);grp('Detail_MasterElectronics')
box('BlackPlastic',0,-.12,.21,.41,.22,.36,.027)
box('PaintBlue',0,.001,.21,.34,.014,.28,.012)
box('BlackPlastic',0,.166,.024,.31,.14,.035,.008)
move()
standinglamp('MasterLamp',-8.63,7.58,U,1.52)
case('MasterBooks',-5.68,10.40,U,.88,.36,1.68,pi,'DarkBeam',3)
for j in range(3):books('Detail_MasterBooks',-5.68,10.40,U+.20+j*.42,4,pi,.095)
ceilinglight('MASTER',-6.32,7.40,6.00,TOP)
# Master suite bathroom, double basin and full long tub in south end.
bathtub('MasterTub',-1.91,5.12,U,0,1.71)
vanity('MasterVanity',.38,6.40,U,.92,pi/2)
toilet('MasterWC',.35,5.22,U,pi/2)
ceilinglight('MASTER_BATH',-1.30,6.62,6.03,TOP)
# Three reachable closets; hangers/boxed clothing, no bogus extra doors inside.
def closet(n,x,y,z,w=1.30,rot=0):
    move(x,y,z,a=rot);grp(n)
    box('WoodTrim',0,-.17,1.79,w,.36,.035,.004)
    tube('Silver',[(-w/2+.02,-.04,1.65),(w/2-.02,-.04,1.65)],.014,10)
    for i in range(max(3,int(w/.19))):
        xx=-w/2+.14+i*(w-.24)/max(1,int(w/.19));zz=1.56
        tube('WoodTrim',[(xx,-.04,1.66),(xx-.11,-.04,zz),(xx+.11,-.04,zz),(xx,-.04,1.66)],.008,6)
        mat=['FabricBlue','SofaBrown','FabricWhite','PaintGreen'][i%4]
        box(mat,xx,.0,1.23,.16,.085,.60,.028)
    for side in (-1,1):
        cx=side*(w/2-.065)
        tube('Silver',[(cx,-.04,1.65),(cx,-.25,1.65)],.013,10)
        tube('Silver',[(cx,-.29,1.54),(cx,-.09,1.77)],.011,9)
        box('Steel',cx,-.29,1.64,.045,.018,.25,.004)
    k=max(2,min(5,int(w/.26)))
    for i in range(k):
        bw=(w-.08)/k-.018;xx=-w/2+.04+(i+.5)*(w-.08)/k
        box('Paper',xx,-.13,1.903,bw,.29,.19,.007)
    collider(n,0,-.15,.92,w,.28,1.84);move()
# Blank west partition, rear brackets flush to x=-5.17; no window or
# inward doorway sweep obstruction.
closet('MasterWalkinClothes',-4.871,5.55,U,1.40,-pi/2)
closet('MasterNorthClothes',-2.94,10.15,U,.76,-pi/2)
closet('UpperNorthStoreContents',1.37,10.14,U,.73,-pi/2)
ceilinglight('MASTER_CLOSET',-4.18,6.27,6.13,TOP)
ceilinglight('MASTER_ROBE',-1.04,10.18,6.13,TOP)
ceilinglight('UPPER_STORE',2.27,10.17,6.13,TOP)
# Bedroom two: old family furniture, patterned quilt.
bed('NorthBedroomBed',4.65,9.67,U,1.36,1.99,-pi/2,'Cushion')
table('NorthBedroomNight',3.83,8.66,U,.49,.49,.55)
dresser('NorthBedroomDresser',6.27,9.79,U,.77,pi/2,.82)
table('NorthBedroomDesk',5.78,6.82,U,.78,.53,.76)
chair('NorthBedroomChair',5.78,7.42,U,pi)
ceilinglight('BEDROOM_NORTH',5.06,8.84,6.02,TOP)
# Shared upstairs bath, tub against outside east wall, no partition intruding route.
bathtub('UpBathTub',6.15,5.43,U,pi/2,1.59)
toilet('UpBathWC',5.28,6.00,U,pi,.92)
vanity('UpBathVanity',5.12,4.81,U,.75,0,.8)
ceilinglight('BATH_UPPER',5.19,5.38,6.02,TOP)
# Eastern bedroom with distinctive shallow bay. Modest desk and stereo.
bed('BayBedroomBed',7.78,2.99,U,1.39,2.00,pi,'SofaBrown')
table('BayNightWest',6.78,3.53,U,.48,.48,.54)
dresser('BayDresser',8.92,.56,U,1.0,0,.85)
table('BayDesk',8.91,1.47,U,.88,.55,.77,pi/2)
chair('BayDeskChair',8.31,1.47,U,-pi/2)
closet('BayWardrobe',3.99,1.81,U,.78,pi)
ceilinglight('BEDROOM_BAY',7.29,2.22,6.01,TOP)
# South upper tower bedroom, fourth distinct bedroom with free centerline.
bed('TowerBedroomBed',5.38,-2.04,U,1.33,1.99,0,'PaintBlue')
table('TowerNight',4.40,-2.70,U,.48,.45,.55)
dresser('TowerDresser',2.70,-2.82,U,.68,-pi/2,.78)
case('TowerBookcase',6.35,-.52,U,.61,.31,1.63,pi/2,'DoorOak',4)
table('TowerDesk',4.30,-.57,U,1.08,.53,.76,pi)
chair('TowerChair',4.30,-1.12,U,0)
ceilinglight('BEDROOM_TOWER',4.68,-1.63,6.01,TOP)
ceilinglight('UPPER_HALL_N',2.93,8.63,6.11,TOP)
ceilinglight('UPPER_HALL_S',2.94,1.55,6.11,TOP)
# ---------------------------------------------------------------------------
# BASEMENT: faithful footprint below kitchen/dining; utility-era water heater
# and concrete walls, spare mechanical/storage items. No invented mini-game.
grp('BasementUtilities')
# Heater body stands adjacent to east service wall; feed/vent lines turn EAST
# into wall-mounted pipe collars (rather than unsupported pipes toward aisle).
hx,hy=5.58,4.40
lathe('Ceramic',hx,hy,[(B,.36,.36),(B+.035,.40,.40),(B+.09,.406,.406),(B+1.57,.406,.406),(B+1.69,.363,.363),(B+1.73,.315,.315)],42)
lathe('Steel',hx,hy,[(B+1.73,.082,.082),(B+1.77,.082,.082)],24)
tube('Silver',[(hx,hy,B+1.74),(hx,hy,B+2.21),(6.067,hy,B+2.21)],.044,16)
for k,yy in enumerate((hy-.13,hy+.13)):
    tube('Brass',[(hx,yy,B+1.72),(hx,yy,B+2.00+k*.042),(6.067,yy,B+2.00+k*.042)],.019,12)
    ring('Silver',(6.051,yy,B+2.00+k*.042),(1,0,0),.044,.009,18)
    box('Steel',6.048,yy,B+2.00+k*.042,.034,.09,.092,.008)
    ring('Brass',(hx,yy,B+1.92),(0,0,1),.039,.009,18)
box('Steel',6.048,hy,B+2.21,.038,.14,.14,.009)
# Safety/inspection plate faces central aisle (-X), physically attached to tank.
move(hx-.406,hy,B+.89,a=-pi/2);grp('BasementHeaterPlate')
box('Steel',0,0,0,.24,.014,.16,.008);box('Paper',0,-.010,0,.215,.005,.134,.003);move()
collider('BasementWaterHeater',hx,hy,B+.865,.812,.812,1.73)
# User identified utility appliance as washer; true period front-loader facing
# west/room, rear back against the east masonry, no inaccessible vent side.
washer('BasementUtilityCabinet',5.72,2.63,B,pi/2)
case('BasementShelves',5.56,-1.18,B,1.00,.47,1.78,0,'WoodTrim',3)
grp('Detail_BasementStorage')
for i,(xx,yy) in enumerate(((3.06,-.83),(3.61,-.87),(3.16,-.29))):
    box('Paper',xx,yy,B+.19,.41,.38,.38,.008)
    box('WoodTrim',xx,yy,B+.386,.075,.38,.006)
    collider('BasementBox'+str(i),xx,yy,B+.19,.41,.38,.38)
# Generic long ceiling pipes against perimeter, nowhere in central pathways.
for x in (2.59,5.89):
    tube('Steel',[(x,-1.42,.42),(x,5.12,.42)],.032,12);box('Steel',x,-1.407,.42,.12,.028,.12,.008);box('Steel',x,5.107,.42,.12,.028,.12,.008)
    for yy in (-1.,1.4,3.8):
        tube('Silver',[(x,yy,.42),(x,yy,.55)],.009,7)
# Basement overhead simple utility lamp suspended from main slab underside.
ceilinglight('BASEMENT',4.04,1.74,.21,.55)
# GARAGE separate two-car floor: door bays and broad path clear. Workshop at rear.
floor('Garage',12.0,18.3,-3.2,3.76,-.04,'Concrete',.15)
table('GarageWorkBench',16.43,3.08,-.04,2.49,.62,.94,pi,'WoodTrim',True)
case('GarageStorage',17.72,1.97,-.04,.90,.45,1.81,pi/2,'WoodTrim',4)
grp('Detail_GarageTools')
for i in range(4):box('Steel',15.65+i*.43,3.07,.945,.30,.19,.035,.009)
# Tall shelves and boxes are pushed back, away from car doors and side entrance.
for i in range(2):
    box('Paper',14.70+i*.46,3.26,.17,.40,.41,.42,.009)
    collider('GarageBox'+str(i),14.70+i*.46,3.26,.17,.40,.41,.42)
# Actual garage ceiling structure supplied by architecture. Lamp z2.48 attached with short brackets.
ceilinglight('GARAGE',15.18,1.57,2.38,2.64)
# ---------------------------------------------------------------------------
# Reconstruct all meshes from compact grouped topology, preserving material names,
# proper outward normals and repeatable UVs. Doors keep authored hinge/pane IDs.
def instantiate():
    for (co,nam),(verts,faces,ms,sm) in agg.items():
        mesh=bpy.data.meshes.new(nam);mesh.from_pydata(verts,[],faces);mesh.update()
        names=list(dict.fromkeys(ms))
        for m in names:mesh.materials.append(mats[m])
        idx={m:i for i,m in enumerate(names)}
        for p,m,smooth in zip(mesh.polygons,ms,sm):p.material_index=idx[m];p.use_smooth=smooth
        bm=bmesh.new();bm.from_mesh(mesh)
        try:
            bmesh.ops.remove_doubles(bm,verts=bm.verts[:],dist=.000002)
            # Purge degenerate edges/faces before normals so disconnected door
            # relief or skirting doesn't introduce invalid triangles.
            bad=[f for f in bm.faces if f.calc_area()<1e-12]
            if bad:bmesh.ops.delete(bm,geom=bad,context='FACES_ONLY')
            # Open floor skin/body topology deliberately has no hidden
            # coplanar caps. Recalc on open disconnected n-gons can randomly
            # flip them; keep explicit outward winding and enforce +Z tops.
            if nam.startswith('Finish_'):
                bm.normal_update()
                wrong=[f for f in bm.faces if f.normal.z<0]
                if wrong:bmesh.ops.reverse_faces(bm,faces=wrong)
            elif nam.startswith('Floor_'):bm.normal_update()
            else:bmesh.ops.recalc_face_normals(bm,faces=bm.faces[:])
            bm.to_mesh(mesh)
        finally:bm.free()
        mesh.update();uv=mesh.uv_layers.new(name='Surface_metres_div2')
        for face in mesh.polygons:
            dominant=max(range(3),key=lambda j:abs(face.normal[j]));a,b=((1,2),(0,2),(0,1))[dominant]
            for li in face.loop_indices:
                p=mesh.vertices[mesh.loops[li].vertex_index].co
                if nam in rug_rects:
                    inv,w,d=rug_rects[nam];q=inv@p;uv.data[li].uv=(q.x/w+.5,q.y/d+.5)
                else:uv.data[li].uv=(p[a]*.5,p[b]*.5)
        ob=bpy.data.objects.new(nam,mesh);cols[co].objects.link(ob)
        if nam.startswith('COL_'):ob.hide_render=True;ob.display_type='WIRE'
        else:ob['description']='Jesse house original Blender geometry; metre-scale plan/period reference; separate authored collision.'
    for did,(mat,open_yaw) in door_specs.items():
        leaf=bpy.data.objects['DOOR_'+did];co=bpy.data.objects['COL_DOOR_'+did+'_Leaf']
        inv=mat.inverted()
        for v in leaf.data.vertices:v.co=inv@v.co
        leaf.matrix_world=mat
        for v in co.data.vertices:v.co=inv@v.co
        co.parent=leaf;co.matrix_parent_inverse=Matrix.Identity(4);co.matrix_basis=Matrix.Identity(4)
        for key in ('HINGE_','SWING_'):
            ob=bpy.data.objects.new(key+did,None);cols['Interior'].objects.link(ob);ob.parent=leaf
            ob.matrix_parent_inverse=Matrix.Identity(4);ob.rotation_euler=(0,0,0 if key=='HINGE_' else open_yaw)
            ob.empty_display_type='ARROWS';ob.empty_display_size=.14
    for nam,p in lights:
        ob=bpy.data.objects.new(nam,None);cols['Interior'].objects.link(ob);ob.location=p;ob.empty_display_type='ARROWS';ob.empty_display_size=.14
    bpy.context.view_layer.update()
instantiate()
def camera(n,loc,target,lens):
    dat=bpy.data.cameras.new(n);dat.lens=lens;o=bpy.data.objects.new(n,dat);cols['Review'].objects.link(o);o.location=loc
    o.rotation_euler=(Vector(target)-o.location).to_track_quat('-Z','Y').to_euler();return o
def lamp(n,pos,watts,col,size,aim):
    d=bpy.data.lights.new(n,'AREA');d.energy=watts;d.shape='DISK';d.size=size;d.color=col
    o=bpy.data.objects.new(n,d);cols['Review'].objects.link(o);o.location=pos;o.rotation_euler=(Vector(aim)-o.location).to_track_quat('-Z','Y').to_euler();return o
cams=[
('living_from_landing',camera('Living from stair landing',(1.18,2.42,2.32),(-3.90,2.25,1.85),22)),
('living_from_west',camera('Living from front window',(-5.44,2.22,1.91),(-.22,3.21,2.06),21)),
('family',camera('Family period interior',(-5.61,8.94,2.37),(-2.01,6.21,1.48),24)),
('kitchen',camera('Kitchen period interior',(4.67,5.32,2.32),(7.63,3.31,1.55),22)),
('master',camera('Master bedroom',(-3.64,8.57,5.35),(-7.35,8.86,4.61),24)),
('basement',camera('Basement utility', (2.65,3.48,-.41),(5.16,.65,-1.15),23)),
('dining',camera('Dining', (3.02,1.22,2.37),(5.28,-1.34,1.72),22)),
('garage',camera('Garage', (15.15,-1.52,1.52),(16.66,3.05,.91),23))]
# Review light rigs deliberately not exported. Actual baked lights use authored markers.
for name,p in lights:
    power=105 if 'LIVING' in name else (80 if any(k in name for k in ('KITCHEN','FAMILY','DINING','MASTER','BEDROOM','GARAGE')) else 45)
    lamp(name+' review',(p[0],p[1],p[2]-.04),power,(1,.89,.73),.52,(p[0],p[1],p[2]-1.5))
lamp('Arched window daylight',(-5.68,2.1,2.22),225,(.76,.86,1),1.25,(-2.48,2.15,1.4))
lamp('Living front daylight',(-2.35,.27,2.10),115,(.84,.92,1),1.06,(-2.80,2.0,1.2))
lamp('Rear family daylight',(-5.9,8.30,2.33),140,(.82,.91,1),1.35,(-3,7.7,1.3))
lamp('Master daylight',(-8.98,7.6,5.45),155,(.83,.91,1),1.35,(-6.3,8.5,4.7))
sc.world=bpy.data.worlds.new('New Mexico exterior review');sc.world.use_nodes=True
sc.world.node_tree.nodes.get('Background').inputs[0].default_value=(.53,.61,.72,1)
sc.world.node_tree.nodes.get('Background').inputs[1].default_value=.36
sc.camera=cams[0][1];sc.render.engine='CYCLES';sc.cycles.samples=6;sc.cycles.use_denoising=True
sc.render.resolution_x=850;sc.render.resolution_y=550;sc.render.resolution_percentage=100
sc.view_settings.view_transform='AgX';sc.view_settings.look='AgX - Medium High Contrast'
bpy.ops.object.select_all(action='DESELECT')
for o in list(cols['Interior'].objects)+list(cols['Collision_Interior'].objects):o.select_set(True)
bpy.ops.export_scene.fbx(filepath=str(art/'Interior.fbx'),use_selection=True,object_types={'MESH','EMPTY'},
    use_mesh_modifiers=True,global_scale=1,apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',
    axis_forward='-Z',axis_up='Y',use_space_transform=True,bake_space_transform=False,add_leaf_bones=False,
    mesh_smooth_type='FACE',bake_anim=False,path_mode='AUTO',use_custom_props=False)
bpy.ops.object.select_all(action='DESELECT')
bpy.ops.wm.save_as_mainfile(filepath=str(src/'Interior.blend'),compress=True)
for co in ('Interior','Collision_Interior'):
    obs=list(cols[co].objects);tris=sum(sum(len(p.vertices)-2 for p in o.data.polygons) for o in obs if o.type=='MESH')
    print(co,'objects',len(obs),'triangles',tris)
print('JESSE_INTERIOR_DOORS',','.join(sorted(door_specs)))
print('JESSE_INTERIOR_STAIRS',stair_specs)
print('JESSE_INTERIOR_MATERIALS',','.join(sorted('JHP_'+m for m in palette)))
if os.getenv('JESSE_INTERIOR_PREVIEW')=='1':
    dest=Path(os.environ['JESSE_INTERIOR_PREVIEW_DIR']);dest.mkdir(exist_ok=True,parents=True)
    before=set(bpy.data.objects);shell=art/'Architecture.fbx'
    if shell.exists():
        bpy.ops.import_scene.fbx(filepath=str(shell))
        for o in set(bpy.data.objects)-before:
            if o.name.startswith(('COL_','MCOL_')):o.hide_render=True
    for key,cam in cams:
        if os.getenv('JESSE_PREVIEW_ALL')!='1' and key not in ('living_from_landing','living_from_west','kitchen','master'):continue
        sc.camera=cam;sc.render.filepath=str(dest/(key+'.png'));bpy.ops.render.render(write_still=True)
print('JESSE_INTERIOR_COMPLETE')
