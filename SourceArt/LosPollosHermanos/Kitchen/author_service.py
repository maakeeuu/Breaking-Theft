"""Original procedural mesh kit. Blender X=Unity X, Blender Y=Unity Z, Blender Z is height; metres."""
import bpy,bmesh, math, sys, os, json, random, struct, zlib, functools
import numpy as np
from pathlib import Path
from math import sin,cos,pi
from mathutils import Vector,Matrix,Euler
src=Path(__file__).resolve().parent
repo=src.parents[2]
art=repo/'Albuquerque/Assets/Art/LosPollos'
texture_root=art/'Textures'
art.mkdir(parents=True,exist_ok=True);texture_root.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene
sc.unit_settings.system='METRIC';sc.unit_settings.scale_length=1
bpy.context.preferences.filepaths.save_version=0
rng=random.Random(3015)
F=.115; H=2.82
cols={}
def collection(n):
 if n not in cols:
  c=bpy.data.collections.new(n);sc.collection.children.link(c);cols[n]=c
 return cols[n]
# original materials, matching clean working restaurant, not an aged industrial plant.
swatches={
'Floor':('ffffff',0,.47,'Quarry'), 'WindowlessBlock':('ffffff',0,.78,'Block'), 'Ceiling':('ffffff',0,.78,'Acoustic'),
'Wood':('ffffff',0,.49,'Walnut'), 'Parchment':('d9d3ba',0,.84,None),'Primer':('c3bfaf',0,.72,None),
'Lip':('a9a9a2',.59,.48,None),'Steel':('ffffff',.84,.39,'Steel'), 'Buffed':('bcbdb9',.88,.27,None),
'Blacksteel':('47494a',.58,.42,None),'Galv':('9faaa3',.69,.55,None),'Oil':('51351c',.06,.22,None),
'Black':('282925',.03,.54,None),'Vinyl':('393b35',.025,.47,None),'Rubber':('232421',0,.83,None),
'Paper':('eee9db',0,.88,None),'Ink':('3b3e39',0,.76,None),'Whiteware':('dddccf',0,.26,None),
'Kraft':('b09268',0,.89,None),'Tape':('bfa57d',0,.54,None),'Darkred':('873d33',0,.62,None),
'Teal':('535c53',0,.67,None),'Cream':('c5c2a8',0,.56,None),'Keycap':('726f62',0,.54,None),
'LCD':('687768',.03,.42,None),'Amber':('e8aa46',0,.35,None),'Enamel':('e2dfcb',.12,.52,None),
'Light':('e7e9d8',0,.48,None),'MidGrey':('74766f',.1,.63,None),'Glaze':('9f7050',0,.54,None),
'Yellow':('b8a453',0,.66,None),'Burgundy':('803630',0,.64,None),'CardBlue':('354c6a',0,.72,None)
}
def writepng(path,rgb):
 data=np.uint8(np.clip(rgb,0,255)); n,m=data.shape[:2]; cap=data.shape[2]; ct={3:2,4:6}[cap]
 def chunk(s,d):return struct.pack('>I',len(d))+s+d+struct.pack('>I',zlib.crc32(s+d)&0xffffffff)
 raw=b''.join(b'\x00'+row.tobytes() for row in data)
 path.write_bytes(b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',struct.pack('>IIBBBBB',m,n,8,ct,0,0,0))+chunk(b'IDAT',zlib.compress(raw,8))+chunk(b'IEND',b''))
def texture_set(tag):
 n=256 if tag!='Quarry' else 512
 yy,xx=np.mgrid[0:n,0:n]; u=xx/n;v=yy/n;r=np.random.default_rng(312+len(tag))
 noise=r.normal(0,1,(n,n))
 def mix(a,b,t):return np.array(a)[None,None,:]*(1-t[:,:,None])+np.array(b)[None,None,:]*t[:,:,None]
 if tag=='Quarry':
  count=4; a=(u*count)%1;b=(v*count)%1;edge=np.minimum.reduce([a,b,1-a,1-b])
  h=np.clip((edge-.018)/.018,0,1);alt=((np.floor(u*count)+np.floor(v*count))%2)
  c=mix((153,111,85),(184,157,126),alt)+noise[:,:,None]*1.8
  c=c*h[:,:,None]+np.array([109,104,89])[None,None,:]*(1-h[:,:,None]);met=0;s=.43+.11*h;score=h*.43
 elif tag=='Block':
  ax=(u*2+np.floor(v*4)*.5)%1;ay=(v*4)%1
  d=np.minimum.reduce([ax*2,(1-ax)*2,ay,(1-ay)])
  h=np.clip((d-.016)/.036,0,1);c=mix((153,151,134),(194,191,168),h)+noise[:,:,None]*1.6;met=0;s=.21+.08*h;score=h*.27
 elif tag=='Acoustic':
  edge=np.minimum.reduce([u,1-u,v,1-v]);h=np.clip(edge/.013,0,1);grain=(noise>1.3).astype(float);c=mix((152,151,141),(218,219,203),h)-grain[:,:,None]*17+noise[:,:,None]*1.7;met=0;s=.21+0*h;score=h*.24-grain*.035
 elif tag=='Walnut':
  grain=np.sin(2*pi*(v*25+.45*np.sin(2*pi*u)+.25*np.sin(2*pi*(u*2+v))))*.3+.5
  c=mix((109,81,59),(127,97,74),grain)+noise[:,:,None];met=0;s=.49+grain*.08;score=grain*.018
 else:
  stripe=r.normal(0,1,(n,1));val=.55+.081*stripe+.025*noise+.04*np.sin(2*pi*(v*3+u));val=np.clip(val,0,1)
  c=mix((155,157,157),(184,186,184),val);met=.83;s=.5+.19*val;score=.022*val
 gx=(np.roll(score,-1,1)-np.roll(score,1,1))*.62;gy=(np.roll(score,-1,0)-np.roll(score,1,0))*.62
 normal=np.stack([-gx,-gy,np.ones_like(gx)],axis=-1);normal/=np.linalg.norm(normal,axis=-1)[:,:,None]
 d={}
 for suffix,data in [('Base',c),('Normal',(normal*.5+.5)*255),('Mask',np.stack([s*0+met,s*0+1,s*0,s],axis=-1)*255)]:
  path=texture_root/('LPK_'+tag+'_'+suffix+'.png');writepng(path,data);d[suffix]=path
 return d
tex={k:texture_set(k) for k in ('Steel','Quarry','Block','Acoustic','Walnut')}
def lin(x):return x/12.92 if x<.04045 else ((x+.055)/1.055)**2.4
mats={};catalog=[]
for k,(cc,m,r,t) in swatches.items():
 color=[lin(int(cc[i:i+2],16)/255) for i in (0,2,4)]+[1]; mat=bpy.data.materials.new('LPK_'+k);mats[k]=mat;mat.diffuse_color=color;mat.use_nodes=True
 nodes=mat.node_tree.nodes;links=mat.node_tree.links; bs=nodes.get('Principled BSDF')
 bs.inputs['Base Color'].default_value=color;bs.inputs['Roughness'].default_value=r;bs.inputs['Metallic'].default_value=m
 row=dict(name='LPK_'+k,baseColor='#'+cc,metallic=m,smoothness=1-r)
 if t:
  for typ,tag in [('Base','baseMap'),('Normal','normalMap'),('Mask','maskMap')]:
   f=tex[t][typ];row[tag]='Textures/'+f.name;im=bpy.data.images.load(str(f),check_existing=True);im.colorspace_settings.name='sRGB' if typ=='Base' else 'Non-Color';im.pack()
   node=nodes.new('ShaderNodeTexImage');node.image=im
   if typ=='Base':links.new(node.outputs['Color'],bs.inputs['Base Color'])
   elif typ=='Normal':
    nm=nodes.new('ShaderNodeNormalMap');nm.inputs['Strength'].default_value=.5;links.new(node.outputs['Color'],nm.inputs['Color']);links.new(nm.outputs['Normal'],bs.inputs['Normal'])
 if k=='Light':
  bs.inputs['Emission Color'].default_value=color;bs.inputs['Emission Strength'].default_value=.8;row.update(emissionColor='#e7e9d8',emissionIntensity=.8)
 catalog.append(row)
# Period paper cup graphic: original project art by the exterior team, in an ink-only application.
# Both print substrates share the same graphic; no program still/reference bitmap is copied.
badgeFile=texture_root/'LP_EXT_Badge.png'
if not badgeFile.exists(): raise RuntimeError('Missing project-authored exterior badge '+str(badgeFile))
im=bpy.data.images.load(str(badgeFile));w,h=im.size
buf=np.empty((h,w,4),np.float32);im.pixels.foreach_get(buf.reshape(-1))
idx=np.linspace(0,w-1,384).astype(int);idy=np.linspace(h-1,0,384).astype(int);small=buf[idy[:,None],idx[None,:],:]
enc=np.where(small[:,:,:3]<=.0031308,small[:,:,:3]*12.92,1.055*np.maximum(small[:,:,:3],0)**(1/2.4)-.055)
yy,xx=np.mgrid[:384,:384]; xu=(xx+.5)/384;yu=(yy+.5)/384
central=((xu-.5)/.318)**2+((yu-.504)/.315)**2<1.005
yellow=(enc[:,:,0]>.64)&(enc[:,:,1]>.58)&(enc[:,:,2]<.51)
inside=(xu>.12)&(xu<.88)&(yu>.045)&(yu<.97)
alpha=np.where(central,small[:,:,3],(~yellow)*inside*small[:,:,3])
for tag,substrate,rough in [('PaperPrint',[238,233,219],.87),('KraftPrint',[175,143,99],.89),('MugPrint',[221,220,207],.28)]:
 rgb=enc*255*alpha[:,:,None]+(1-alpha[:,:,None])*np.array(substrate)
 path=texture_root/('LPK_'+tag+'.png');writepng(path,rgb)
 mat=bpy.data.materials.new('LPK_'+tag);mat.use_nodes=True;mats[tag]=mat
 b=mat.node_tree.nodes.get('Principled BSDF');b.inputs['Roughness'].default_value=rough
 node=mat.node_tree.nodes.new('ShaderNodeTexImage');node.image=bpy.data.images.load(str(path));node.image.pack()
 mat.node_tree.links.new(node.outputs['Color'],b.inputs['Base Color'])
 catalog.append(dict(name='LPK_'+tag,baseColor='#ffffff',baseMap='Textures/'+path.name,metallic=0,smoothness=1-rough))

(art/'Service.materials.json').write_text(json.dumps({'materials':catalog},indent=2),encoding='utf8')
print_uv={}
groups={};col='Kitchen';name='';T=Matrix.Identity(4)
def group(n,x=0,y=0,z=0,a=0):
 global name,T
 name=n;T=Matrix.Translation((x,y,z+F))@Matrix.Rotation(a,4,'Z')
def mesh(m,vs,fs,smooth=False):
 v,p,ma,sm=groups.setdefault((col,name),([],[],[],[])); off=len(v)
 v.extend(tuple(T@Vector(i)) for i in vs);p.extend([tuple(off+j for j in f) for f in fs]);ma.extend([m]*len(fs));sm.extend([smooth]*len(fs))
@functools.lru_cache(maxsize=1024)
def boxshape(w,d,h,b):
 bm=bmesh.new();v=bmesh.ops.create_cube(bm,size=1)['verts']
 for p in v:p.co.x*=w;p.co.y*=d;p.co.z*=h
 if b>=.0027:bmesh.ops.bevel(bm,geom=list(bm.edges),offset=min(b,w*.40,d*.40,h*.40),segments=(1 if b<.012 else 2),profile=.5,affect='EDGES')
 bm.verts.ensure_lookup_table();bm.verts.index_update();out=([tuple(p.co) for p in bm.verts],[tuple(p.index for p in f.verts) for f in bm.faces]);bm.free();return out
def box(m,x,y,z,w,d,h,b=0):
 v,f=boxshape(w,d,h,b);mesh(m,[(x+i,y+j,z+k) for i,j,k in v],f)
def cyl(m,x,y,z,r,h,n=12,r2=None):
 lathe(m,x,y,[(z-h/2,r,r),(z+h/2,r if r2 is None else r2,r if r2 is None else r2)],n)
def lathe(m,x,y,rings,n=20):
 v=[(x+rx*cos(i*2*pi/n),y+ry*sin(i*2*pi/n),z) for z,rx,ry in rings for i in range(n)]
 f=[(k*n+i,k*n+(i+1)%n,(k+1)*n+(i+1)%n,(k+1)*n+i) for k in range(len(rings)-1) for i in range(n)]
 mesh(m,v,f+[tuple(range(n-1,-1,-1)),tuple(range(len(v)-n,len(v)))],True)
def rod(m,pts,r,n=7):
 pts=[Vector(p) for p in pts];vs=[]
 for i,p in enumerate(pts):
  f=(pts[min(i+1,len(pts)-1)]-pts[max(i-1,0)]).normalized();s=f.cross(Vector((0,0,1)) if abs(f.z)<.88 else Vector((0,1,0))).normalized();t=f.cross(s)
  vs.extend(tuple(p+r*(s*cos(j*2*pi/n)+t*sin(j*2*pi/n))) for j in range(n))
 faces=[(i*n+j,i*n+(j+1)%n,(i+1)*n+(j+1)%n,(i+1)*n+j) for i in range(len(pts)-1) for j in range(n)]
 mesh(m,vs,faces+[tuple(range(n-1,-1,-1)),tuple(range(len(vs)-n,len(vs)))],True)
def rr(x,y,z,w,d,r,steps=4):
 a=[]
 for cx,cy,s in [(w/2-r,d/2-r,0),(-w/2+r,d/2-r,pi/2),(-w/2+r,-d/2+r,pi),(w/2-r,-d/2+r,3*pi/2)]:
  for j in range(steps+1):
   t=s+.5*pi*j/steps;a.append((x+cx+r*cos(t),y+cy+r*sin(t),z))
 return a
def bowl(m,x,y,z,w,d,h,r=.025):
 top=rr(x,y,z,w,d,r);bottom=rr(x,y,z-h,w*.81,d*.78,r);v=top+bottom;n=len(top)
 mesh(m,v,[(i,(i+1)%n,(i+1)%n+n,n+i) for i in range(n)]+[tuple(range(n,n*2))])
 rod(m,top+[top[0]],.007,7)
def ink(text,pos,size,mat='Ink',r=(pi/2,0,0),center=True):
 cu=bpy.data.curves.new('Type','FONT');cu.body=text;cu.align_x='CENTER' if center else 'LEFT';cu.align_y='CENTER';cu.size=size;cu.resolution_u=2
 ob=bpy.data.objects.new('TempGlyph',cu);sc.collection.objects.link(ob)
 dep=bpy.context.evaluated_depsgraph_get();bpy.context.view_layer.update()
 mm=bpy.data.meshes.new_from_object(ob.evaluated_get(dep));M=Matrix.Translation(pos)@Euler(r).to_matrix().to_4x4()
 mesh(mat,[M@v.co for v in mm.vertices],[tuple(p.vertices) for p in mm.polygons])
 bpy.data.objects.remove(ob,do_unlink=True);bpy.data.meshes.remove(mm);bpy.data.curves.remove(cu)
def coll(n,x,y,z,w,d,h):
 vp=[(x+i*w/2,y+j*d/2,z+k*h/2) for k in (-1,1) for j in (-1,1) for i in (-1,1)]
 p=[(0,2,3,1),(4,5,7,6),(0,1,5,4),(1,3,7,5),(3,2,6,7),(2,0,4,6)]
 key=('Collision',('COL_SVC_'+n));assert key not in groups,n;groups[key]=([tuple(T@Vector(q)) for q in vp],p,['Black']*6,[False]*6)
marks={}
def mark(n,x,y,z):marks[n]=(x,y,z+F)

def stamp(mat, x,y,z, width,height, rb=0,rt=0, facing=-1):
 # a cylindrical patch follows the tapered cup, never a flat label floating off a curve.
 key=(col,name);offset=len(groups.get(key,[[]])[0]);nu=10 if rb>0 else 1;verts=[];uvs=[]
 for lvl,rad in enumerate([rb,rt]):
  for i in range(nu+1):
   s=i/nu;t=s-.5
   if rad>0:
    a=t*width/max((rb+rt)/2,.001)
    px=x-facing*rad*sin(a);py=y+facing*rad*cos(a)
   else:px=x-facing*t*width;py=y
   verts.append((px,py,z+lvl*height));uvs.append((s,lvl))
 mesh(mat,verts,[(i,i+1,i+nu+2,i+nu+1) for i in range(nu)])
 dd=print_uv.setdefault(key,{});dd.update({offset+i:uv for i,uv in enumerate(uvs)})

for section in ['equipment.py','office.py','finish.py']:
 exec(compile((src/section).read_text(encoding='utf8'),str(src/section),'exec'),globals())
