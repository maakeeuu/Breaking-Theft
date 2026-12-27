"""Parametric restaurant modeling tools. Coordinates in architectural metres; Z up, +Y inward."""
import math, json, os, sys
from pathlib import Path
from math import sin,cos,pi
import bpy
from mathutils import Vector, Matrix, Euler
S=Path(__file__).resolve().parent
repo=S.parents[2]
ART=repo/'Albuquerque/Assets/Art/LosPollos'
OUT=ART/'Interior.fbx'
F=.115
C=2.935
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene
sc.unit_settings.system='METRIC';sc.unit_settings.scale_length=1
bpy.context.preferences.filepaths.save_version=0
# hue swatches for unlit original materials; normal & mask all linear, color map sRGB.
SW={'Oak':('FFFFFF',0,.64,'HoneyOak',1.0),'OakEdge':('FFFFFF',0,.59,'OakEdge',.56),'Ceramic':('FFFFFF',0,.60,'Ceramic',1.22),'VinylBlue':('395880',0,.6,'Vinyl',.22),'VinylRed':('A23538',0,.61,'Vinyl',.22),'Plaster':('E2D9C1',0,.21,'Stucco',.48),'BlueWall':('536FA2',0,.32,'Stucco',.48),'RedCap':('A74040',0,.42,'',1),'Kick':('686861',0,.3,'',1),'Ivory':('D6CDB8',0,.46,'',1),'Black':('373733',.04,.47,'',1),'RedEnamel':('A92D38',.20,.54,'',1),'Steel':('FFFFFF',.81,.58,'Steel',.49),'GlassMetal':('BABFC0',.78,.65,'',1),'Frost':('E8E6CB',0,.42,'',1),'WarmLamp':('FFF1BF',0,.47,'',1),'WhitePanel':('FFFFFF',0,.2,'Acoustic',.61),'BackTile':('FFFFFF',0,.67,'BackTile',1.22),'Cotton':('E6DFD2',0,.29,'',1),'BlueInk':('2D4876',0,.5,'',1),'SodaDark':('3F2B20',0,.56,'',1),'Paper':('EFE8CD',0,.28,'',1),'Counter':('FFFFFF',0,.60,'Laminate',.48),'RubberMat':('FFFFFF',0,.28,'Rubber',.49),'Chrome':('A4A6A1',.84,.77,'',1),'Tan':('BD8F49',0,.4,'',1),'Seed':('8E713D',0,.18,'',1),'Food':('C79847',0,.26,'',1),'Pepper':('59554A',0,.33,'',1),'Leaf':('4D6841',0,.30,'',1),'Leaf2':('65774A',0,.3,'',1),'AbsRed':('AF3D36',0,.39,'',1),'SodaLabel':('E0B868',0,.42,'',1),'Keys':('898577',0,.41,'',1),'Screen':('394B43',0,.61,'',1),'MenuInk':('EEE4BA',0,.38,'',1),'BlueTile':('34527A',0,.61,'',1),'MenuBlack':('343431',0,.39,'',1),'MenuGold':('D9AA52',0,.42,'',1),'MenuOxblood':('8C4940',0,.39,'',1),'MenuTeal':('2F615A',0,.43,'',1),'MenuIndigo':('443C66',0,.4,'',1)}
def linear(c): c=int(c,16)/255;return c/12.92 if c<=.04045 else ((c+.055)/1.055)**2.4
def lcol(h):return [linear(h[k:k+2]) for k in (0,2,4)]+[1]
def matname(n):return 'LPD_'+n
mats={};catalog=[]
for n,(h,metal,smooth,t,ts) in SW.items():
    m=bpy.data.materials.new(matname(n));c=lcol(h);m.diffuse_color=c;m.use_nodes=True;nt=m.node_tree;p=nt.nodes.get('Principled BSDF');p.inputs['Base Color'].default_value=c;p.inputs['Metallic'].default_value=metal;p.inputs['Roughness'].default_value=1-smooth
    e={'name':m.name,'baseColor':'#'+h,'metallic':metal,'smoothness':smooth,'alpha':1,'surface':'opaque','tileX':1,'tileY':1,'normalScale':.7,'emissionColor':'#000000','emissionIntensity':0}
    if t:
        for slot,suffix in [('baseMap','Color'),('normalMap','Normal'),('maskMap','Mask')]:e[slot]='Textures/LPD_'+t+'_'+suffix+'.png'
        q=nt.nodes.new('ShaderNodeTexImage');q.image=bpy.data.images.load(str(ART/e['baseMap']),check_existing=True);q.image.colorspace_settings.name='sRGB'
        if h=='FFFFFF':nt.links.new(q.outputs['Color'],p.inputs['Base Color'])
        else:
            mix=nt.nodes.new('ShaderNodeMixRGB');mix.blend_type='MULTIPLY';mix.inputs[0].default_value=1;mix.inputs[2].default_value=c;nt.links.new(q.outputs['Color'],mix.inputs[1]);nt.links.new(mix.outputs[0],p.inputs['Base Color'])
        nm=nt.nodes.new('ShaderNodeTexImage');nm.image=bpy.data.images.load(str(ART/e['normalMap']),check_existing=True);nm.image.colorspace_settings.name='Non-Color';no=nt.nodes.new('ShaderNodeNormalMap');no.inputs['Strength'].default_value=.65;nt.links.new(nm.outputs['Color'],no.inputs['Color']);nt.links.new(no.outputs['Normal'],p.inputs['Normal'])
    if n in ('Frost','WarmLamp'):
        e['emissionColor']='#'+h;e['emissionIntensity']=2.4 if n=='Frost' else 1.65;p.inputs['Emission Color'].default_value=c;p.inputs['Emission Strength'].default_value=e['emissionIntensity']
    catalog.append(e);mats[n]=m
cols={};groups={};markers={};parents={};X=Matrix.Identity(4);G='Interior';UVS={}
def collection(name):
    if name not in cols: cols[name]=bpy.data.collections.new(name);sc.collection.children.link(cols[name])
    return cols[name]
def move(x=0,y=0,z=F,a=0):
    global X;X=Matrix.Translation((x,y,z))@Matrix.Rotation(a,4,'Z')
def group(n):
    global G;G=n
def mesh(m,v,f,smooth=False,uv=None):
    a=groups.setdefault(G,[[],[],[],[],[]]);ofs=len(a[0]);a[0].extend(tuple(X@Vector(p)) for p in v);a[1].extend([tuple(i+ofs for i in face) for face in f]);a[2].extend([m]*len(f));a[3].extend((smooth if isinstance(smooth,list) else [smooth]*len(f)));a[4].extend([None]*len(f) if uv is None else uv)
def mark(n,x,y,z):
    markers[n]=tuple(X@Vector((x,y,z)))
def box(m,x,y,z,w,d,h):
    v=[(x+i*w/2,y+j*d/2,z+k*h/2) for k in (-1,1) for j in (-1,1) for i in (-1,1)];faces=[(0,2,3,1),(4,5,7,6),(0,1,5,4),(1,3,7,5),(3,2,6,7),(2,0,4,6)];mesh(m,v,faces)
def rrect(m,x,y,z,w,d,h,r=.025,b=.005,rot=False):
    # Three radiused edge profiles plus caps. No chamfered rectangle segments at touching corners.
    rad=min(w*.475,d*.475,max(.001,r));b=min(max(0,b),h*.40,w*.18,d*.18)
    mode=(3 if r>.019 else 2);v=[];faces=[];rows=[(z-h/2,b),(z-h/2+b,0),(z+h/2-b,0),(z+h/2,b)] if b>.0001 else [(z-h/2,0),(z+h/2,0)]
    for zz,rr in rows:
        wr=w/2-rr;dr=d/2-rr;rad1=max(.0004,rad-rr)
        for i,(cx,cy) in enumerate([(wr-rad1,dr-rad1),(-wr+rad1,dr-rad1),(-wr+rad1,-dr+rad1),(wr-rad1,-dr+rad1)]):
            for j in range(mode+1):
                a=pi*.5*(i+j/mode);v.append((x+cx+rad1*cos(a),y+cy+rad1*sin(a),zz))
    N=4*(mode+1)
    for k in range(len(rows)-1):
        for j in range(N): faces.append((k*N+j,k*N+(j+1)%N,(k+1)*N+(j+1)%N,(k+1)*N+j))
    faces.extend((tuple(reversed(range(N))),tuple((len(rows)-1)*N+j for j in range(N))))
    mesh(m,v,faces)
def rod(m,pts,r=.02,n=8):
    pts=[Vector(p) for p in pts];r=r if isinstance(r,(list,tuple)) else [r]*len(pts);v=[];fa=[]
    for j,(p,rr) in enumerate(zip(pts,r)):
        a=(pts[min(j+1,len(pts)-1)]-pts[max(0,j-1)]).normalized();v1=a.cross(Vector((0,0,1)) if abs(a.z)<.87 else Vector((0,1,0))).normalized();v2=a.cross(v1).normalized()
        for k in range(n):v.append(tuple(p+rr*(cos(2*pi*k/n)*v1+sin(2*pi*k/n)*v2)))
    for j in range(len(pts)-1):
        for k in range(n):fa.append((j*n+k,j*n+(k+1)%n,(j+1)*n+(k+1)%n,(j+1)*n+k))
    mesh(m,v,fa+[tuple(reversed(range(n))),tuple((len(pts)-1)*n+k for k in range(n))],[True]*len(fa)+[False,False])
def profile(m,x,y,p,n=24):
    v=[(x+rx*cos(k*2*pi/n),y+ry*sin(k*2*pi/n),z) for z,rx,ry in p for k in range(n)]
    fa=[(j*n+k,j*n+(k+1)%n,(j+1)*n+(k+1)%n,(j+1)*n+k) for j in range(len(p)-1) for k in range(n)]
    mesh(m,v,fa+[tuple(reversed(range(n))),tuple((len(p)-1)*n+k for k in range(n))],[True]*len(fa)+[False,False])
def col(n,x,y,z,w,d,h):
    old=G;group('COL_'+n);box('Black',x,y,z,w,d,h);group(old)
def polyprism(m,p1,p2,rev=False):
    # planar contours in 3D matched and closed; point sets CCW looking from p2 toward p1.
    v=p1+p2;n=len(p1);fa=[(j,(j+1)%n,(j+1)%n+n,j+n) for j in range(n)]+[tuple(reversed(range(n))),tuple(range(n,2*n))];mesh(m,v,fa)
def face(m,vs,uv=None):
    mesh(m,vs,[tuple(range(len(vs)))],False,[uv] if uv else None)
def make_objects():
    objects={}
    for n,(v,fa,ma,sm,uvst) in groups.items():
        me=bpy.data.meshes.new(n);me.from_pydata(v,[],fa);me.update()
        if me.validate():raise RuntimeError('invalid mesh '+n)
        used=list(dict.fromkeys(ma))
        for m in used: me.materials.append(mats[m])
        ms={m:i for i,m in enumerate(used)};me.polygons.foreach_set('material_index',[ms[m] for m in ma]);me.polygons.foreach_set('use_smooth',sm)
        uv=[];u=me.uv_layers.new(name='SurfaceUV')
        for face,mat,custom in zip(me.polygons,ma,uvst):
            if custom:uv.extend(c for pair in custom for c in pair);continue
            aa=max(range(3),key=lambda q: abs(face.normal[q]));a,b=((1,2),(0,2),(0,1))[aa];tile=SW[mat][4]
            for li in face.loop_indices:
                p=v[me.loops[li].vertex_index];uv.extend([p[a]/tile,p[b]/tile])
        u.data.foreach_set('uv',uv)
        ob=bpy.data.objects.new(n,me)
        collection('Physics proxies' if n.startswith('COL_') else n.split('__')[0]).objects.link(ob);objects[n]=ob
        if n.startswith('COL_'):ob.hide_render=True;ob.display_type='WIRE'
    for n,p in markers.items():
        o=bpy.data.objects.new(n,None);o.empty_display_size=.06;o.location=p;objects[n]=o;collection('Integration markers').objects.link(o)
    bpy.context.view_layer.update()
    for n,par in parents.items():
        o=objects[n];T=o.matrix_world.copy();o.parent=objects[par];o.matrix_world=T
    return objects

