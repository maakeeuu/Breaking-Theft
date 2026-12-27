"""Los Pollos Hermanos: authored desert restaurant exterior, World metres; x=Unity X, y=Unity Z, z=up.
Blender 5.3: blender --background --factory-startup --python ExteriorBuild.py [-- --preview]
Printed artwork: compile and run ExteriorInk.cs (system GDI+, no downloaded image or font redistributed).
Source decisions and reference URLs: ExteriorNotes.md. No copied television pixels or audio in these assets.
"""
import bpy, sys, os, math, json, struct, zlib, random
import numpy as np
from mathutils import Vector
from math import sin,cos,pi
from pathlib import Path
src=Path(__file__).resolve().parent
repo=src.parents[2]
art=repo/'Albuquerque/Assets/Art/LosPollos'; tex=art/'Textures'; tex.mkdir(exist_ok=True,parents=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene; sc.unit_settings.system='METRIC'; sc.unit_settings.scale_length=1
def collection(s):
 c=bpy.data.collections.new(s); sc.collection.children.link(c); return c
cs={k:collection(k) for k in ('01 Exterior masonry','02 Doors and glazing','03 Roof and fixtures','04 Exterior marks and signs','05 Parking and planting','06 Collisions and pivots','07 Preview only')}
shell,windows,roof,sign,grounds,proxies,preview=list(cs.values())
rr=random.Random(4371)
def png(path,im):
 im=np.ascontiguousarray(np.clip(im,0,255).astype('uint8')); H,W,K=im.shape
 def ck(k,b): return struct.pack('>I',len(b))+k+b+struct.pack('>I',zlib.crc32(k+b)&0xffffffff)
 path.write_bytes(b'\x89PNG\r\n\x1a\n'+ck(b'IHDR',struct.pack('>2I5B',W,H,8,2 if K==3 else 6,0,0,0))+ck(b'IDAT',zlib.compress(b''.join(b'\0'+row.tobytes() for row in im),7))+ck(b'IEND',b''))
def pbr(stem,seed,amplitude,normal,rough,sz=512):
 rng=np.random.default_rng(seed);freq=np.fft.fftfreq(sz);rad=np.sqrt(freq[:,None]**2+freq[None,:]**2)
 def field(cut):
  n=rng.normal(size=(sz,sz));a=np.fft.ifft2(np.fft.fft2(n)*np.exp(-(rad/max(.001,cut))**2)).real;a-=a.mean();return a/(a.std()+1e-8)
 a,b,f=field(.015),field(.072),rng.normal(size=(sz,sz));v=.35*a+.32*b+.75*f
 pits=np.clip(.5-f*1.6,0,2.4);d=v*.013+f*.08
 base=np.clip(239+v*amplitude-(pits**2)*amplitude*.18,202,255);img=np.stack((base,base,base),-1)
 png(tex/(stem+'_Color.png'),img)
 dy=(np.roll(d,-1,0)-np.roll(d,1,0))*normal;dx=(np.roll(d,-1,1)-np.roll(d,1,1))*normal;n=np.sqrt(dx**2+dy**2+1)
 png(tex/(stem+'_Normal.png'),np.stack((127.5-127.5*dx/n,127.5+127.5*dy/n,127.5+127.5/n),-1))
 png(tex/(stem+'_Mask.png'),np.stack((np.zeros_like(v),255-pits*7,np.ones_like(v)*255,np.clip((1-rough)*255+v*6,7,210)),-1))
for row in [('LP_EXT_Stucco',9,4.8,1.35,.86),('LP_EXT_Paving',15,11.8,1.05,.86),('LP_EXT_Cast',28,6.0,.68,.78),('LP_EXT_Ballast',88,13.8,2.2,.92)]:pbr(*row)
M={};specs=[];textures={}
def lin(x):x=x/255;return x/12.92 if x<=.04045 else ((x+.055)/1.055)**2.4
def mat(key,color,rough=.60,metal=0.,grain='',alpha=1.,em=0.,file=None):
 name='LP_EXT_'+key
 # albedo maps on signs supplied as original printed artwork; real-material samples use neutral detail.
 e=dict(name=name,baseColor='#'+color,metallic=metal,smoothness=1-rough,alpha=alpha,alphaCutoff=.45,surface='glass' if alpha<1 else 'opaque',tileX=1.,tileY=1.,normalScale=1.,baseMap='',normalMap='',maskMap='',emissionIntensity=em,emissionColor='#'+color if em else '#000000')
 if grain:
  for k,suf in [('baseMap','Color'),('normalMap','Normal'),('maskMap','Mask')]: e[k]='Textures/LP_EXT_'+grain+'_'+suf+'.png'
 if file:e['baseMap']='Textures/LP_EXT_'+file+'.png'
 m=bpy.data.materials.new(name);m.use_nodes=True;m.diffuse_color=tuple(lin(int(color[i:i+2],16)) for i in [0,2,4])+(alpha,)
 n=m.node_tree.nodes;L=m.node_tree.links;p=n.get('Principled BSDF');p.inputs['Base Color'].default_value=m.diffuse_color;p.inputs['Roughness'].default_value=rough;p.inputs['Metallic'].default_value=metal;p.inputs['Alpha'].default_value=alpha
 if em: p.inputs['Emission Color'].default_value=m.diffuse_color;p.inputs['Emission Strength'].default_value=em
 if alpha<1:p.inputs['Transmission Weight'].default_value=.4;p.inputs['IOR'].default_value=1.48
 def image(k):
  q=e[k];filepath=str(art/q); assert Path(filepath).is_file(),filepath
  img=bpy.data.images.load(filepath,check_existing=True);img.colorspace_settings.name='sRGB' if k=='baseMap' else 'Non-Color'
  t=n.new('ShaderNodeTexImage');t.image=img;t.extension='REPEAT' if grain else 'EXTEND';return t.outputs['Color']
 if e['baseMap']:
  c=image('baseMap')
  if not file:
   mix=n.new('ShaderNodeMixRGB');mix.blend_type='MULTIPLY';mix.inputs[0].default_value=1.;mix.inputs[1].default_value=m.diffuse_color;L.new(c,mix.inputs[2]);c=mix.outputs['Color']
  L.new(c,p.inputs['Base Color'])
 if e['normalMap']:
  nm=n.new('ShaderNodeNormalMap');nm.inputs['Strength'].default_value=.42;L.new(image('normalMap'),nm.inputs['Color']);L.new(nm.outputs['Normal'],p.inputs['Normal'])
 M[key]=m;specs.append(e);return key
for i in [('Ochre','b39274',.87,0,'Stucco'),('ShadeStucco','ab8c73',.87,0,'Stucco'),('Coral','a83943',.70),('Band','b2414b',.57),('ShadowRed','69343b',.61),('Mullion','5e3b39',.38,.29),('Seal','2a3031',.89),('Glass','cfdfde',.12,0,'',.22),('Concrete','b8aea0',.87,0,'Cast'),('Asphalt','594f4b',.91,0,'Paving'),('Rock','a88d75',.95,0,'Ballast'),('RoofMembrane','aca59a',.91,0,'Cast'),('Galv','98978d',.54,.48),('DarkSteel','535454',.51,.59),('BrightAl','babbad',.37,.64),('DoorPull','b0a998',.35,.68),('ParkingYellow','b19a4f',.89),('ChalkWhite','d7cdb5',.89),('PavementBlue','355d7a',.69),('BinShell','b6b0a1',.66),('Bronze','665544',.63,.32),('Lamp','ecead6',.36,0,'',1,1.55),('RedTube','f54c50',.23,0,'',1,1.5),('BlueTube','4778f0',.24,0,'',1,.9),('Blind','587587',.73),('Coping','79363d',.50,.15),('Bark','75644e',.94),('Twig','675d46',.93),('Olive','646744',.90),('Sage','828266',.90),('BuffGrass','a2966e',.90),('GrassShade','7d7954',.90),('ShadowLeaf','50583d',.90),('DryLeaf','92834e',.88),('Ridge','745f56',.88),('LampBox','585955',.47,.24),('Hatch','858481',.68,.22)]:mat(*i)
for k in ('SignFace','PylonTop','PylonLower','Address','Parking'):mat('Print'+k,'ffffff',.47,file=k)
for e in specs:
 if e['name'] in ('LP_EXT_PrintSignFace','LP_EXT_PrintPylonTop','LP_EXT_PrintPylonLower'):e.update(emissionIntensity=.44,emissionColor='#ffffff')
(art/'Exterior.materials.json').write_text(json.dumps({'version':1,'materials':specs},indent=1)+'\n',encoding='utf-8')
D={}; empties={}; parents={}; omit=set()
def get(n,k='Ochre',c=shell,b=.0):
 if n not in D:D[n]=dict(v=[],f=[],m=[],uv={},col=c,b=b,orig=None)
 return D[n]
def poly(n,v,f,k,c=shell,b=0):
 a=get(n,k,c,b);off=len(a['v']);start=len(a['f']);a['v'].extend([tuple(q) for q in v]);a['f'].extend(tuple(i+off for i in fac) for fac in f);a['m'].extend([k]*len(f));return a,start
faces=[(3,2,1,0),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)]
def vertices(p,s):
 cx,cy,cz=p;dx,dy,dz=[i*.5 for i in s]
 return [(cx+i*dx,cy+j*dy,cz+k*dz) for i,j,k in [(-1,-1,-1),(1,-1,-1),(1,1,-1),(-1,1,-1),(-1,-1,1),(1,-1,1),(1,1,1),(-1,1,1)]]
def box(n,p,s,m,c=shell,b=0): return poly(n,vertices(p,s),faces,m,c,b)
def collider(n,p,s,parent=None):
 name='COL_EXT_'+n;box(name,p,s,'Seal',proxies);assert len(D[name]['v'])==8,name
 if parent:parents[name]=parent
 return name
def marker(n,p,col=proxies,parent=None):
 o=bpy.data.objects.new(n,None);col.objects.link(o);o.location=p;o.empty_display_type='PLAIN_AXES';o.empty_display_size=.15;empties[n]=o
 if parent:parents[n]=parent
 return o
def beam(n,a,b,w,h,m,c=shell):
 a,b=Vector(a),Vector(b);d=(b-a).normalized();v=d.cross(Vector((0,0,1)) if abs(d.z)<.96 else Vector((0,1,0))).normalized();k=d.cross(v).normalized()
 pts=[tuple(e+i*w*.5*v+j*h*.5*k) for e in (a,b) for i,j in [(-1,-1),(1,-1),(1,1),(-1,1)]];poly(n,pts,faces,m,c)
def cyl(n,a,b,r,m,c=shell,nv=10,r2=None):
 a,b=Vector(a),Vector(b);d=(b-a).normalized();v=d.cross(Vector((0,0,1)) if abs(d.z)<.96 else Vector((0,1,0))).normalized();k=d.cross(v);r2=r if r2 is None else r2
 vs=[tuple(p+q*(v*cos(2*pi*i/nv)+k*sin(2*pi*i/nv))) for p,q in [(a,r),(b,r2)] for i in range(nv)]
 fs=[tuple(range(nv-1,-1,-1)),tuple(range(nv,2*nv))]+[(i,(i+1)%nv,(i+1)%nv+nv,i+nv) for i in range(nv)]
 poly(n,vs,fs,m,c)
def extrude_xy(n,points,z0,z1,m,c=shell):
 vs=[(x,y,z) for z in [z0,z1] for x,y in points];N=len(points)
 if sum(points[i][0]*points[(i+1)%N][1]-points[i][1]*points[(i+1)%N][0] for i in range(N))<0:return extrude_xy(n,list(reversed(points)),z0,z1,m,c)
 fs=[tuple(range(N-1,-1,-1)),tuple(range(N,2*N))]+[(i,(i+1)%N,(i+1)%N+N,i+N) for i in range(N)];poly(n,vs,fs,m,c)
def oriented_panel(n,ax,pos,l,r,lo,hi,k,face=-1,side=''):
 pts=[(l,pos,lo),(r,pos,lo),(r,pos,hi),(l,pos,hi)] if ax=='h' else [(pos,l,lo),(pos,r,lo),(pos,r,hi),(pos,l,hi)]
 if (ax=='h' and face>0) or (ax=='v' and face<0):pts=pts[::-1]
 a,j=poly(n,pts,[(0,1,2,3)],k,sign);a['uv'][j]=[(0,0),(1,0),(1,1),(0,1)] if ax=='h' and face<0 or ax=='v' and face>0 else [(1,1),(0,1),(0,0),(1,0)]
def pos3(axis,ac,along,h):return (along,ac,h) if axis=='h' else (ac,along,h)
def sz3(axis,s,depth,h):return (s,depth,h) if axis=='h' else (depth,s,h)
def bx(n,axis,ac,al,z,ln,dep,h,k,c=shell,b=0):return box(n,pos3(axis,ac,al,z),sz3(axis,ln,dep,h),k,c,b)
def ac_col(n,axis,ac,al,z,ln,dep,h,parent=None):return collider(n,pos3(axis,ac,al,z),sz3(axis,ln,dep,h),parent)
def colmesh(n,vs,fs):poly('COLM_EXT_'+n,vs,fs,'Seal',proxies)
def floorbox(n,x0,x1,y0,y1,z0,z1,k,c=shell,b=0):return box(n,((x0+x1)/2,(y0+y1)/2,(z0+z1)/2),(x1-x0,y1-y0,z1-z0),k,c,b)
FF=.115;X=7.245;F=-5.;R=18.24;RB=-3.48;T=.18;glo=.90;ghi=2.34;H=3.30
def solidwall(tag,axis,ac,lo,hi,h0,h1,depth,k='Ochre'):
 if hi-lo<.005 or h1-h0<.005:return
 a=(lo+hi)/2;z=(h0+h1)/2
 bx('A_EXT_'+tag.split('_')[0]+'_shell',axis,ac,a,z,hi-lo,depth,h1-h0,k,shell)
 ac_col(tag,axis,ac,a,z,hi-lo,depth,h1-h0)
def wall(tag,axis,ac,lo,hi,z0,z1,holes=(),k='Ochre',t=T):
 # Sorted truly open mesh segments, no overlapping transparent wall collider or hidden slab behind glazing.
 cur=lo
 for j,(l,r,b,top) in enumerate(sorted(holes)):
  assert lo-.003<=l<r<=hi+.003 and l>=cur-.003,(tag,l,r,cur,lo,hi)
  solidwall(tag+'_'+str(j)+'j',axis,ac,cur,l,z0,z1,t,k)
  solidwall(tag+'_'+str(j)+'k',axis,ac,l,r,z0,b,t,k);solidwall(tag+'_'+str(j)+'h',axis,ac,l,r,top,z1,t,k);cur=r
 solidwall(tag+'_fin',axis,ac,cur,hi,z0,z1,t,k)
def jambs(prefix,axis,ac,c0,w,bot,top,fac,w_trim=.041):
 for i,edge in enumerate([c0-w/2+w_trim/2,c0+w/2-w_trim/2]):
  bx(prefix+'frame',axis,ac,edge,(bot+top)/2,w_trim,.095,top-bot,'Mullion',windows,.004)
  bx(prefix+'seal',axis,ac+fac*.054,edge+(1 if i==0 else -1)*.017,(bot+top)/2,.010,.030,top-bot,'Seal',windows,.001)
 for zz in (bot+w_trim/2,top-w_trim/2):bx(prefix+'frame',axis,ac,c0,zz,w-2*w_trim,.097,w_trim,'Mullion',windows,.003)
def window(n,axis,ac,c0,w,fac,bot=glo,top=ghi,trim=True):
 jambs('A_EXT_',axis,ac,c0,w,bot,top,fac);gw=w-.077;gh=top-bot-.077;nn='PANE_EXT_'+n
 bx(nn,axis,ac,c0,(bot+top)/2,gw,.0085,gh,'Glass',windows)
 if trim:
  out=ac+fac*(T*.50+.022);bx('A_EXT_RedCastSills',axis,out,c0,bot-.071,w+.146,.143,.162,'Coral',shell,.009)
  # Narrow peaked cast-stucco eyebrow visible from street, sloping two-sided cap in section.
  pts2=[(c0-w/2-.080,top-.012),(c0+w/2+.080,top-.012),(c0+w/2+.080,top+.128),(c0,top+.225),(c0-w/2-.080,top+.128)]
  vv=[pos3(axis,dd,p,h) for dd in [ac+fac*.081,ac+fac*.174] for p,h in pts2];N=5;fs=[tuple(range(N-1,-1,-1)),tuple(range(N,2*N))]+[(j,(j+1)%N,(j+1)%N+N,j+N) for j in range(N)]
  if (axis=='h' and fac>0) or (axis=='v' and fac<0):fs=[tuple(reversed(f)) for f in fs]
  poly('A_EXT_RedPeakedCrowns',vv,fs,'Coral',shell,.005)
def door(n,axis,ac,center,fac,solid=False,reverse=False):
 w=1.02;ht=2.12;sgn=-1 if reverse else 1;hinge=center-sgn*(w/2-.028);leafW=w-.063;hgt=ht-.041;bottom=FF+.014
 id='EXT_'+n;dn='DOOR_'+id;origin=pos3(axis,ac,hinge,bottom)
 marker(dn,origin,windows);marker('TIP_'+id,pos3(axis,ac,hinge+leafW*sgn,bottom),windows,dn)
 def part(tag,al,h,ln,dep,hgt,k,offset=0,col=False):
  zz=bottom+h;a=hinge+al*sgn;key='A_'+id+'_'+tag;bx(key,axis,ac+offset,a,zz,ln,dep,hgt,k,windows,.003);parents[key]=dn
  if col:ac_col(n+'_'+tag,axis,ac+offset,a,zz,ln,dep,hgt,dn)
  return key
 for end in (-1,1):bx('A_EXT_PortalSurround',axis,ac,center+end*(w/2+.016),FF+ht/2,.055,.145,ht,'Mullion',windows,.004)
 bx('A_EXT_PortalSurround',axis,ac,center,FF+ht+.018,w+.078,.145,.058,'Mullion',windows,.004)
 if solid:
  part('serviceSkin',leafW/2,hgt/2,leafW,.044,hgt,'Hatch',col=True)
  part('kickGuard',leafW/2,.145,leafW-.052,.009,.222,'Galv',fac*.027)
 else:
  for j,al in enumerate((.045,leafW-.050)):part('stile'+str(j),al,hgt/2,.095,.052,hgt,'Coral',col=True)
  for tag,z,h in [('kick',.16,.32),('transom',hgt-.058,.116),('mid',.923,.077)]:
   part(tag,leafW/2,z,leafW-.187,.055,h,'Coral',col=True)
  for i,(l,r) in enumerate(((.319,.884),( .961,hgt-.117))):
   key='PANE_'+id+'_'+('BOTTOM' if i==0 else 'UPPER')
   bx(key,axis,ac,hinge+sgn*leafW/2,bottom+(l+r)/2,leafW-.187,.009,r-l,'Glass',windows);parents[key]=dn
  part('crashbar',leafW/2,1.01,leafW-.16,.030,.037,'BrightAl',-fac*.063)
 # Handle pull U-frame outside, escutcheon/inset lock + kickplate.
 part('pull',leafW-.160,1.01,.026,.030,.255,'DoorPull',fac*.095)
 for j,h in enumerate((.902,1.12)):part('pullfoot'+str(j),leafW-.16,h,.033,.080,.027,'DoorPull',fac*.059)
 for j,h in enumerate((.23,1.13,1.92)):part('hinge'+str(j),.012,h,.027,.049,.10,'BrightAl',fac*.034)
 part('closer',.18,hgt-.08,.28,.055,.067,'Galv',-fac*.052)
# Main footprint and both inset porch bays. Side-facing leaves; two windows on each rear of recess and central pier.
for j,(l,r,deps,centres,kind) in enumerate([(-X,-5.20,F,[],'pierL'),(-5.20,-1.7,RB,[-4.32,-2.62],'backL'),(-1.7,1.7,F,[-.85,.85],'centre'),(1.7,5.2,RB,[2.62,4.32],'backR'),(5.2,X,F,[],'pierR')]):
 holes=[(a-.447,a+.447,glo,ghi) for a in centres]
 wall(kind,'h',deps+.09,l,r,FF,H,holes)
 for i,a in enumerate(centres):window('FRONT_'+str(j)+str(i),'h',deps+.070,a,.894,-1)
for side,tag in [(-1,'L'),(1,'R')]:
 a=5.20*side;ac=a+side*.09
 wall('porch'+tag,'v',ac,F+.18,RB+.18,FF,H,[(-4.74,-3.72,FF,FF+2.12)])
 door('ENTRY_'+tag,'v',ac,-4.23,-side,reverse=(side<0))
 a=1.70*side;ac=a-side*.09;cy=-4.225;ww=.61
 wall('return'+tag,'v',ac,F+.18,RB+.18,FF,H,[(cy-ww/2,cy+ww/2,glo,ghi)])
 window('RETURN_'+tag,'v',ac,cy,ww,side)
 # broad lower underside forms shaded alcove with fluorescent pair.
 l,r=sorted((5.20*side,1.7*side))
 floorbox('A_EXT_PorchSoffits',l,r,F+T+.001,RB+.085,2.85,2.913,'ShadeStucco')
 solidwall('porchLintel'+tag,'h',F+.09,l,r,2.85,H,.18)
 for j in range(2):
  xx=(l+r)/2+(j-.5)*1.17
  box('A_EXT_RecessFixture',(xx,-4.28,2.825),(1.11,.16,.045),'Galv',roof,.009)
  cyl('A_EXT_RecessTube',(xx-.505,-4.28,2.801),(xx+.505,-4.28,2.801),.018,'Lamp',roof,12)
 marker('LAMP_EXT_PORCH_'+tag,((l+r)/2,-4.28,2.77),roof)
 # grouped 4 narrow lights on each dining elevation. Original daylight photos show contiguous concrete sills.
 side_ac=side*(X-.09);ws=[-.65,.50,1.65,2.80];sw=.78
 holes=[(v-sw/2,v+sw/2,glo,ghi) for v in ws]
 wall('side'+tag,'v',side_ac,F+.18,R-.18,FF,H,holes)
 for i,v in enumerate(ws):window('FLANK_'+tag+str(i+1),'v',side_ac+side*.025,v,sw,side)
# Rear Jambs and attached plenum/alcove: extension is observed, service exit configuration estimated.
bL,bR=-1.925,1.525;rearHoles=[(-4.21,-3.19,FF,FF+2.12),(bL+.18,bR-.18,FF,2.78)]
wall('rear','h',R-.09,-X,X,FF,H,rearHoles)
door('STAFF','h',R-.09,-3.70,1,solid=True,reverse=True)
for sx in (bL+.09,bR-.09):wall('annex'+('L' if sx<0 else 'R'),'v',sx,R,20.57,FF,3.14)
wall('annexCap','h',20.48,bL+.18,bR-.18,FF,3.14)
floorbox('A_EXT_AnnexRoof',bL,bR,R-.1,20.57,3.05,3.14,'RoofMembrane',roof); collider('annex_roof',((bL+bR)/2,(R+20.57)/2,3.09),(bR-bL,20.57-R,.10))
floorbox('A_EXT_MainDeck',-X+.17,X-.17,F+.18,R-.18,3.22,H,'RoofMembrane',roof)
collider('main_roof',(0,(F+R)/2,3.26),(2*X,R-F,.080))
floorbox('A_EXT_MainSlab',-X,X,F,R,-.072,.105,'Concrete',shell);floorbox('A_EXT_AnnexSlab',bL,bR,R,20.57,-.070,.108,'Concrete',shell)
collider('floor',(0,(-6.75+18.55)/2,(FF-.072)/2),(16.80,18.55+6.75,FF+.072))
collider('annex_floor',((bL+bR)/2,(18.55+20.57)/2,(FF-.072)/2),(bR-bL,20.57-18.55,FF+.072))
# Walk apron + recessed front floors. Dark, hairline construction joints, no stacked planes.
for si,(l,r) in enumerate([(-X,-5.2),(-5.2,-1.70),(-1.70,1.70),(1.70,5.2),(5.2,X)]):
 topEnd=RB if si in (1,3) else F
 floorbox('G_EXT_CastWalk',l,r,-6.75,topEnd,-.059,FF,'Concrete',grounds,.004)
for tag,l,r in [('left',-8.40,-X),('right',X,8.40)]:floorbox('G_EXT_CastWalk',l,r,F,R+.31,-.059,FF,'Concrete',grounds,.004)
for l,r in [(-X,bL),(bR,X)]:floorbox('G_EXT_CastWalk',l,r,R,R+.31,-.059,FF,'Concrete',grounds)
for side in [-1,1]:
 # Round the approach corners. Main collision corners tangent envelope; support not outside walk edges.
 pts=[(side*X,F)]+[(side*(X+1.155*cos(t*pi/20)),F-1.75*sin(t*pi/20)) for t in range(11)]
 extrude_xy('G_EXT_RoundedCorners',pts,-.059,FF,'Concrete',grounds)
for x in [-5.2,-1.7,1.7,5.2]:
 box('G_EXT_ConcreteJoints',(x,(-6.75+F)/2,FF+.0004),(.008,-F+6.75 if False else 1.75,.0008),'Ridge',grounds)
for side in [-1,1]:
 for j in range(8):
  y=F+j*2.9+.3;box('G_EXT_ConcreteJoints',(side*(X+.57),y,FF+.0004),(1.12,.008,.0008),'Ridge',grounds)
# Central accessible tapered ramp (flat top continuous with main walk).
rp=[(-.88,-9.32,-.041),(.88,-9.32,-.041),(1.08,-6.75,FF),(-1.08,-6.75,FF)]
vs=rp+[(x,y,-.089) for x,y,z in rp];fs=[(0,1,2,3),(7,6,5,4),(1,0,4,5),(2,1,5,6),(3,2,6,7),(0,3,7,4)]
poly('G_EXT_Ramp',vs,fs,'Concrete',grounds);colmesh('approach_ramp',vs,fs)
floorbox('G_EXT_Asphalt',-23,23,-17,27.8,-.091,-.043,'Asphalt',grounds)
# Red-banded stepped adobe parapet is not a roof sign pasted to a generic box.
parBase=4.78;parHigh=5.47
fxIntervals=[(-X,-5.32,parHigh),(-5.32,-1.75,parBase),(-1.75,1.75,parHigh),(1.75,5.32,parBase),(5.32,X,parHigh)]
def parapet(n,ax,ac,l,r,h,sgn):
 bx('A_EXT_ParapetWalls',ax,ac,(l+r)/2,(H+h)/2,r-l,.205,h-H,'Ochre',roof)
 ac_col('par'+n,ax,ac,(l+r)/2,(H+h)/2,r-l,.205,h-H)
 bx('A_EXT_CapRiser',ax,ac,(l+r)/2,h-.088,r-l,.251,.210,'Coral',roof,.007)
 bx('A_EXT_CapFold',ax,ac,(l+r)/2,h+.019,r-l,.310,.043,'Coping',roof,.005)
 bx('A_EXT_CapShadow',ax,ac+sgn*.132,(l+r)/2,h-.014,r-l,.019,.019,'ShadowRed',roof)
def runs(ax,ac,iv,sgn,id):
 for j,(l,r,h) in enumerate(iv):parapet(id+str(j),ax,ac,l,r,h,sgn)
 for j in range(len(iv)-1):
  x=iv[j][1];h1,h2=iv[j][2],iv[j+1][2]
  if h1==h2:continue
  # Edge finish runs vertically down stepped crenel, revealing short burgundy shadow trough.
  bx('A_EXT_CapDrops',ax,ac+(sgn*.109),x,(h1+h2)/2,.155,.040,abs(h1-h2),'Coral',roof)
runs('h',F+.103,fxIntervals,-1,'front');runs('h',R-.103,[(-X,X,4.45)],1,'rear')
for side in [-1,1]:
 runs('v',side*(X-.103),[(F+.207,F+1.42,parHigh),(F+1.42,4.66,parBase),(4.66,12.38,5.04),(12.38,R-.207,4.45)],side,'side'+str(side))
for axis,pos,l,r,signn in [('h',F+.084,-X,X,-1),('v',X-.087,F+.049,R-.049,1),('v',-X+.087,F+.049,R-.049,-1),('h',R-.087,-X,X,1)]:
 bx('A_EXT_BeltCourse',axis,pos,(l+r)/2,3.64,r-l,.252,.263,'Band',roof,.008)
 bx('A_EXT_BeltShadow',axis,pos+signn*.115,(l+r)/2,3.505,r-l,.040,.026,'ShadowRed',roof)
# Roof equipment plausible silhouette of rectangular boxes & vent tops in S4E8; grille/fan internals inferred.
for i,(x,y,w,d,h) in enumerate([(-3.55,1.15,1.14,1.55,.97),(1.1,5.7,1.16,1.6,.94),(2.05,11.6,1.5,2.0,1.02),(-1.6,14.3,1.58,2.0,.90)]):
 base=H+.10;top=base+h
 box('R_EXT_EquipmentCurb',(x,y,H+.065),(w+.11,d+.11,.13),'DarkSteel',roof,.011)
 box('R_EXT_RoofEquipment',(x,y,(base+top)/2),(w,d,h),'Galv',roof,.017)
 box('R_EXT_EquipmentCap',(x,y,top+.018),(w+.066,d+.07,.056),'BrightAl',roof,.009)
 # Widthwise grille infill & bent sheet blade louvers
 for ax,surf,offset,ln in [('h',y-d/2,-1,w*.84),('v',x+w/2,1,d*.78)]:
  al=x if ax=='h' else y
  bx('R_EXT_ReturnGrille',ax,surf+offset*.006,al,base+h*.57,ln,.012,h*.56,'DarkSteel',roof)
  for j in range(9):bx('R_EXT_Louvres',ax,surf+offset*.015,al,base+h*(.33+j*.059),ln-.026,.030,.016,'Galv',roof)
 cx=x+w*.11;cy=y+d*.13;rz=top+.052
 cyl('R_EXT_FanGuardBase',(cx,cy,rz),(cx,cy,rz+.018),w*.28,'DarkSteel',roof,20)
 for Rn in [.083,.143,.210,.273]:
  arc=[(cx+Rn*cos(2*pi*k/20),cy+Rn*sin(2*pi*k/20),rz+.030) for k in range(20)]
  for a,b in zip(arc,arc[1:]+arc[:1]):beam('R_EXT_FanGuard',a,b,.010,.008,'Galv',roof)
 for j in range(6):
  theta=j*pi/3;beam('R_EXT_FanGuard',(cx,cy,rz+.032),(cx+w*.275*cos(theta),cy+w*.275*sin(theta),rz+.032),.010,.007,'Galv',roof)
 collider('rtu'+str(i),(x,y,(H+top)/2),(w,d,top-H))
for x,y in [(-2.2,12.1),(.41,14.9),(-.59,15.51)]:
 cyl('R_EXT_RoofFlash',(x,y,H),(x,y,H+.055),.20,'Seal',roof,16,.14)
 cyl('R_EXT_RoofFlues',(x,y,H+.055),(x,y,H+.58),.068,'Galv',roof,12)
 cyl('R_EXT_RoofCap',(x,y,H+.59),(x,y,H+.67),.116,'Galv',roof,12,.045)
for i,(x,y) in enumerate([(-6.15,-4.54),(0,-4.53),(6.06,-4.52)]):
 bottom=H;tip=6.26
 box('R_EXT_FloodBase',(x,y,H+.038),(.25,.23,.076),'Galv',roof,.009)
 cyl('R_EXT_FloodStand',(x,y,H+.04),(x,y,tip-.10),.026,'Galv',roof,12)
 beam('R_EXT_FloodKnuckle',(x,y,tip-.12),(x,y-.11,tip-.03),.057,.05,'DarkSteel',roof)
 box('R_EXT_FloodHousing',(x,y-.14,tip),(.315,.161,.206),'LampBox',roof,.015)
 box('R_EXT_FloodLens',(x,y-.228,tip-.016),(.254,.018,.138),'Lamp',roof,.005)
# Original two-chicken printed lightbox with separate frame, back, return, screws & legible art.
def lightbox(tag,axis,ac,al,cz,w,h,depth,key,face=-1,two=False,frame='Coral'):
 bx('S_EXT_'+tag+'Return',axis,ac,al,cz,w,depth,h,frame,sign,.015)
 for sn in ([face,-face] if two else [face]):
  f=ac+sn*(depth/2+.0015);oriented_panel('S_EXT_'+tag+'Ink'+str(sn),axis,f,al-w/2+.033,al+w/2-.033,cz-h/2+.030,cz+h/2-.030,'Print'+key,sn)
  for y in [cz-h/2+.014,cz+h/2-.014]:bx('S_EXT_'+tag+'Lip',axis,f+sn*.002,al,y,w,.038,.029,'Coping',sign,.003)
  for j,v in enumerate((al-w/2+.014,al+w/2-.014)):bx('S_EXT_'+tag+'Lip',axis,f+sn*.002,v,cz,.027,.037,h,'Coping',sign,.003)
lightbox('Facade','h',F-.103,0,4.14,6.12,1.005,.20,'SignFace')
# Independently lit oval (not an oversized blue billboard); sits just inside pane.
def neon():
 cx=.85;z=1.61;py=F+.140
 poly('S_EXT_OpenBacking',[(cx+.304*cos(i*2*pi/40),py+.01,z+.125*sin(i*2*pi/40)) for i in range(40)], [tuple(range(39,-1,-1))],'Seal',sign)
 for i in range(40):
  a,b=i*pi/20,(i+1)*pi/20;beam('S_EXT_OpenBlueTube',(cx+.290*cos(a),py,z+.111*sin(a)),(cx+.290*cos(b),py,z+.111*sin(b)),.007,.007,'BlueTube',sign)
 chars={'O':[(.83,.81),(.69,1),(.2,1),(0,.80),(0,.14),(.16,0),(.68,0),(.84,.24),(.83,.81)],'P':[(0,0),(0,1),(.58,1),(.83,.82),(.77,.58),(.61,.46),(0,.46)],'E':[(.82,1),(0,1),(0,0),(.83,0),None,(0,.51),(.64,.51)],'N':[(0,0),(0,1),(.80,0),(.80,1)]}
 for j,ch in enumerate('OPEN'):
  prev=None
  for xy in chars[ch]:
   if xy==None:prev=None;continue
   xx,zz=xy;pt=(cx-.205+j*.105+(xx+zz*.14)*.087,py-.006,z-.057+zz*.119)
   if prev:beam('S_EXT_OpenLetterTube',prev,pt,.008,.008,'RedTube',sign)
   prev=pt
neon()
# Roadside pylon sits on gravel edge, perpendicular to street traffic, as in S2E11 Mandala.
px,py=-17.1,-13.1
floorbox('S_EXT_PylonFoot',px-.45,px+.45,py-.41,py+.41,-.04,.082,'Concrete',sign,.016)
box('S_EXT_PylonColumn',(px,py,2.065),(.52,.63,4.05),'Coral',sign,.011)
collider('pylonStem',(px,py,2.12),(.54,.65,4.24))
for sn in [-1,1]:oriented_panel('S_EXT_Address'+str(sn),'v',px+sn*.266,py-.248,py+.248,3.16,3.38,'PrintAddress',sn)
lightbox('RoadTop','v',px,py,4.46,3.26,1.89,.36,'PylonTop',1,True)
lightbox('RoadLower','v',px,py,2.62,3.39,1.29,.34,'PylonLower',1,True)
for zz,wh,hh in [(4.46,3.26,1.89),(2.62,3.39,1.29)]:collider('pyloncase'+str(int(zz)),(px,py,zz),(.36,wh,hh))
# Parking markings are not a physical height change. Central pedestrian path and two banks of vehicles parallel to the façade (BB 4x08).
for x in [-.91,.91]:box('G_EXT_WeatheredPaint',(x,-12.1,-.0398),(.076,8.2,.0014),'ParkingYellow',grounds)
for side in [-1,1]:
 for j in range(4):
  y=-7.65-2.61*j
  box('G_EXT_WeatheredPaint',(side*4.06,y,-.0398),(6.20,.073,.0014),'ParkingYellow',grounds)
 for j in range(3):
  y=-8.96-2.61*j
  # bevel-cast concrete stops, hollow pin dimples, toe break. Long axis along the pedestrian lane
  x=side*1.56;hw=.123;hl=.92;z0=-.041;z1=.083
  contour=[(x-hw+.035,y-hl),(x+hw-.035,y-hl),(x+hw,y-hl+.07),(x+hw,y+hl-.07),(x+hw-.035,y+hl),(x-hw+.035,y+hl),(x-hw,y+hl-.07),(x-hw,y-hl+.07)]
  upper=[(x+(a-x)*.67,y+(b-y)*.96) for a,b in contour];N=8
  pts=[(a,b,z0) for a,b in contour]+[(a,b,z1) for a,b in upper]
  fs=[tuple(range(N-1,-1,-1)),tuple(range(N,2*N))]+[(j,(j+1)%N,(j+1)%N+N,j+N) for j in range(N)]
  poly('G_EXT_PrecastWheelStops',pts,fs,'Concrete',grounds,.007);colmesh('stop'+str(side)+'_'+str(j),pts,fs)
  for dy in [-.52,.52]:cyl('G_EXT_WheelStopPins',(x,y+dy,z1+.001),(x,y+dy,z1+.004),.015,'DarkSteel',grounds,8)
 # Access hatch in the no-parking area in front of the porch
 for j in range(5):
  x=side*(1.70+j*.94);beam('G_EXT_HatchedAccess',(x,-7.60,-.0385),(x+side*.66,-6.79,-.0385),.066,.001,'ParkingYellow',grounds)
 for x,y in [(side*1.28,-7.42)]:
  cyl('G_EXT_AccessPost',(x,y,-.041),(x,y,1.97),.022,'Galv',grounds,10)
  box('G_EXT_AccessPlate',(x,y,1.74),(.27,.025,.350),'Galv',grounds,.006)
  oriented_panel('G_EXT_AccessGraphic'+str(side),'h',y-.014,x-.127,x+.127,1.576,1.902,'PrintParking',-1)
  collider('accessSign'+str(side),(x,y,1.05),(.049,.049,2.1))
for side in [-1,1]:
 # Side and rear service lane remains unobstructed. Avoid false painted drive-thru wording or invented order machines.
 y=-3.3;x=side*11.4;direction=1 if side>0 else -1
 pts=[(x-.145,y-.70*direction),(x+.145,y-.70*direction),(x+.145,y+.14*direction),(x+.37,y+.14*direction),(x,y+.77*direction),(x-.37,y+.14*direction),(x-.145,y+.14*direction)]
 extrude_xy('G_EXT_DriveArrows',pts,-.040,-.0388,'ChalkWhite',grounds)
# Newspaper holders at outer front corners and concrete waste receptacle between central windows, as seen in BB.
def news(tag,x,y,body):
 box('G_EXT_'+tag+'Base',(x,y,.185),(.43,.39,.14),body,grounds,.019)
 box('G_EXT_'+tag+'Stand',(x,y,.394),(.37,.33,.33),body,grounds,.015)
 box('G_EXT_'+tag+'Case',(x,y,.776),(.49,.40,.48),body,grounds,.014)
 box('G_EXT_'+tag+'Top',(x,y,.998),(.514,.415,.065),body,grounds,.012)
 box('G_EXT_'+tag+'Frame',(x,y-.208,.79),(.40,.027,.325),'DarkSteel',grounds,.005)
 box('G_EXT_'+tag+'Front',(x,y-.225,.807),(.337,.009,.221),'ChalkWhite',grounds)
 for j in range(6):
  width=.20 if j%2==0 else .13
  box('G_EXT_'+tag+'Print',(x-.125+width/2,y-.231,.864-j*.021),(width,.002,.006),'Galv',grounds)
 box('G_EXT_'+tag+'Crown',(x,y-.224,.916),(.34,.012,.029),'Band',grounds)
 box('G_EXT_'+tag+'Handle',(x+.135,y-.241,.69),(.076,.03,.013),'DarkSteel',grounds,.003)
 collider(tag,(x,y,.562),(.49,.421,.894))
news('NewsBlue',-6.12,-5.30,'PavementBlue');news('NewsCream',6.43,-5.31,'ChalkWhite')
# Bin with a sloped rain hood, recessed side mouth and seams. No inaccessible double wall under the entrance.
x=.01;y=-5.32
box('G_EXT_DumpShell',(x,y,.54),(.48,.43,.83),'BinShell',grounds,.026)
box('G_EXT_DumpRim',(x,y,.965),(.51,.46,.085),'Concrete',grounds,.014)
bx('G_EXT_DumpMouth','h',y-.223,x,.907,.382,.014,.134,'Seal',grounds,.009)
vis=[(x-.255,y-.24,.987),(x+.255,y-.24,.987),(x+.255,y+.19,1.16),(x-.255,y+.19,1.16)]
vv=vis+[(a,b,c-.027) for a,b,c in vis];poly('G_EXT_DumpLid',vv,fs if False else faces,'BinShell',grounds,.006)
collider('bin',(x,y,.62),(.505,.47,1.00))
# Isolated xeric plantings; raised curb patch and soil, bevels and rounded plan in X/Y.
def oval(tag,cx,cy,rx,ry,z):
 n=32;outer=[(cx+rx*cos(i*2*pi/n),cy+ry*sin(i*2*pi/n)) for i in range(n)]
 inner=[(cx+(rx-.115)*cos(i*2*pi/n),cy+(ry-.115)*sin(i*2*pi/n)) for i in range(n)]
 pts=[(a,b,zv) for path,zv in [(outer,-.042),(outer,z),(inner,z),(inner,z-.045)] for a,b in path]
 ff=[(k*n+i,k*n+(i+1)%n,(k+1)*n+(i+1)%n,(k+1)*n+i) for k in range(3) for i in range(n)]
 poly('G_EXT_IslandCurbs',pts,ff,'Concrete',grounds);extrude_xy('G_EXT_GravelBeds',inner,-.042,z-.04,'Rock',grounds)
def shrub(n,x,y,z,rx,ry,h):
 # A pruned desert shrub: irregular budded hemispherical silhouette with articulated raised leaf clusters.
 la=8;lo=16;rows=[];ph=rr.uniform(0,pi)
 vs=[(x,y,z)]
 for k in range(1,la+1):
  lat=-pi*.31+(k-1)/(la-1)*(pi*.77)
  for j in range(lo):
   ang=2*pi*j/lo+(.08 if k%2 else 0);rough=1+rr.uniform(-.135,.135);xx=x+rx*cos(lat)*cos(ang)*rough;yy=y+ry*cos(lat)*sin(ang)*rough;zz=z+h*(.37+.65*sin(lat))+.025*rr.random();vs.append((xx,yy,zz))
 top=len(vs);vs.append((x,y,z+h))
 for j in range(lo):
  poly(n,[vs[0],vs[1+(j+1)%lo],vs[1+j]],[(0,1,2)],'ShadowLeaf',grounds)
 for t in range(la-1):
  for j in range(lo):
   ids=[1+t*lo+j,1+t*lo+(j+1)%lo,1+(t+1)*lo+(j+1)%lo,1+(t+1)*lo+j];pts=[vs[z] for z in ids];poly(n,pts,[(0,1,2),(0,2,3)],rr.choice(['Olive','Olive','ShadowLeaf','Sage']),grounds)
 for j in range(lo):poly(n,[vs[1+(la-1)*lo+j],vs[1+(la-1)*lo+(j+1)%lo],vs[top]],[(0,1,2)],'Olive',grounds)
 for j in range(118):
  az=rr.random()*2*pi;el=rr.uniform(-.48,1.5);co=Vector((x+rx*cos(el)*cos(az),y+ry*cos(el)*sin(az),z+h*(.38+.65*sin(el))));normal=Vector((cos(el)*cos(az),cos(el)*sin(az),sin(el))).normalized()
  t=normal.cross(Vector((0,0,1)) if abs(normal.z)<.9 else Vector((0,1,0))).normalized();k=normal.cross(t);l=rr.uniform(.021,.055);q=rr.choice(['Sage','Sage','Olive','BuffGrass'])
  poly(n,[co-t*l,co+k*l*.38+normal*.013,co+t*l,co-k*l*.34],[(0,1,2),(0,2,3)],q,grounds)
def bunch(x,y,z,sz=1):
 for j in range(68):
  a=rr.uniform(0,2*pi);r=rr.uniform(0,.105)*sz;h=rr.uniform(.15,.55)*sz;stretch=rr.uniform(.12,.49)*sz
  u=Vector((cos(a),sin(a),0));side=Vector((-sin(a),cos(a),0))*rr.uniform(.007,.018)*sz;p=Vector((x+u.x*r,y+u.y*r,z))
  mid=p+u*stretch*.31+Vector((0,0,h*.72));tip=p+u*stretch+Vector((0,0,h));vs=[p-side,p+side,mid+side*.62,tip,mid-side*.62,mid+u*.009];fsb=[(0,1,5),(1,2,5),(2,3,5),(3,4,5),(4,0,5)]
  poly('G_EXT_DryBunchgrass',vs,fsb+list(tuple(reversed(f)) for f in fsb),rr.choice(['BuffGrass','GrassShade','Sage','DryLeaf']),grounds)
oval('front',-17.15,-12.7,3.8,2.3,.09);oval('flank',18.50,-13.4,3.16,2.0,.085)
for x,y,s in [(-18.5,-13.1,.85),(-16.1,-11.6,.59),(17.10,-13.7,.73),(19.10,-12.8,.52)]:shrub('G_EXT_TrimmedShrubs',x,y,.075,s,s*.83,s*.98)
for x,y,s in [(-15.13,-13.25,.84),(-17.18,-11.47,.74),(17.7,-14.5,.9),(20.36,-13.97,.94),(18.46,-12.17,.71)]:bunch(x,y,.066,s)
# Original pole light and clipped drought tree on a separate corner of the parcel.
x=15.12;y=-14.24
cyl('G_EXT_PoleBase',(x,y,-.04),(x,y,.58),.295,'Concrete',grounds,16,.255)
cyl('G_EXT_PoleMast',(x,y,.55),(x,y,4.90),.063,'DarkSteel',grounds,12,.046)
box('G_EXT_PoleHeader',(x-.21,y,4.88),(.53,.225,.18),'DarkSteel',grounds,.018)
box('G_EXT_PoleLens',(x-.24,y,4.782),(.39,.17,.025),'Lamp',grounds,.006);marker('LAMP_EXT_PARKING',(x-.25,y,4.75),grounds)
collider('lightBase',(x,y,.26),(.51,.50,.61));collider('lightMast',(x,y,2.74),(.101,.101,4.38))
def tree(x,y,z):
 r=random.Random(855);base=Vector((x,y,z));top=base+Vector((.12,.06,1.82));cyl('G_EXT_TreeTrunk',base,top,.122,'Bark',grounds,9,.084);collider('tree',(x+.05,y+.03,.92),(.21,.21,1.72))
 for j in range(10):
  a=(j+r.random()*.42)*2*pi/10;v=Vector((cos(a),sin(a),0));start=top-Vector((0,0,r.uniform(.15,.90)));elbow=start+v*r.uniform(.29,.72)+Vector((0,0,r.uniform(.55,.93)));tip=elbow+v*r.uniform(.23,.72)+Vector((0,0,r.uniform(.44,1.15)))
  cyl('G_EXT_TreeBranch',start,elbow,.058,'Bark',grounds,7,.035);cyl('G_EXT_TreeBranch',elbow,tip,.036,'Twig',grounds,6,.010)
  for i in range(6):
   t=elbow.lerp(tip,r.random());p=t+Vector((r.uniform(-.53,.53),r.uniform(-.53,.53),r.uniform(.12,.50)));cyl('G_EXT_TreeTwig',t,p,.013,'Twig',grounds,5,.004)
   for k in range(30):
    ang=r.uniform(0,2*pi);h=r.uniform(-.88,.97);rrr=r.uniform(.09,.47);w=(1-h*h)**.5;leaf=p+Vector((cos(ang)*w,sin(ang)*w,h))*rrr;ll=r.uniform(.032,.077);f=Vector((cos(ang),sin(ang),r.uniform(-.2,.6))).normalized();w1=f.cross(Vector((0,0,1))).normalized()
    vs=[leaf-f*ll,leaf+w1*ll*.53+Vector((0,0,.012)),leaf+f*ll,leaf-w1*ll*.49];poly('G_EXT_TreeLeaves',vs,[(0,1,2),(0,2,3),(2,1,0),(3,2,0)],r.choice(['Olive','DryLeaf','ShadowLeaf','Sage']),grounds)
tree(19.2,-13.66,.08)
# Low desert boundary wall west/east of circulation, no synthetic service- or security-route details.
for n,axis,ac,l,r in [('left','v',-22.80,-6.5,26.9),('rear','h',27.64,-22.90,22.90),('right','v',22.80,6.20,27.56)]:
 ln=r-l;cnt=max(1,round(ln/3.67))
 for j in range(cnt):
  u=l+ln*j/cnt;v=l+ln*(j+1)/cnt;bx('G_EXT_ParcelWall',axis,ac,(u+v)/2,.63,v-u-.011,.155,1.36,'Ochre',grounds,.009)
  bx('G_EXT_ParcelCap',axis,ac,(u+v)/2,1.325,v-u-.009,.205,.046,'ShadeStucco',grounds,.005)
 ac_col('bound'+n,axis,ac,(l+r)/2,.63,ln,.16,1.38)
# Small period-style service appurtenances (proportions inferred), not fictitious doors.
for i,yy in enumerate([8.43,12.67,16.18]):
 x=X+.032;box('R_EXT_WallPack',(x,yy,2.94),(.112,.204,.174),'LampBox',roof,.014);box('R_EXT_PackLens',(x+.062,yy,2.899),(.056,.178,.081),'Lamp',roof,.009)
for i,(x,w,h) in enumerate([(4.3,.32,.49),(4.78,.41,.62)]):
 box('R_EXT_RearElectrical',(x,R+.055,1.26),(w,.122,h),'Hatch',roof,.016)
 cyl('R_EXT_WeatherConduit',(x-.06,R+.069,.22),(x-.06,R+.069,1.10),.018,'Galv',roof,8)
 cyl('R_EXT_MeterFace',(x,R+.121,1.28),(x,R+.141,1.28),.076,'Seal',roof,12)
for side in [-1,1]:
 x=side*(X+.045)
 for y in [12.4,16.8]:
  box('R_EXT_Scupper',(x,y,3.82),(.215,.262,.128),'Galv',roof,.009)
  box('R_EXT_RainLeader',(x+side*.025,y,2.02),(.10,.125,3.58),'Bronze',roof,.010)
  for h in [.58,2.13,3.60]:box('R_EXT_LeaderClamp',(x+side*.025,y,h),(.113,.145,.022),'DarkSteel',roof)
for tag,p in [('ORIGIN',(0,0,0)),('RIGHT',(1,0,0)),('IN',(0,1,0))]:marker('LP_'+tag+'_EXT',p)
for i,(x,y) in enumerate([(11.4,-22.1),(11.4,-12),(11.4,0),(11.4,16),(10,21),(6,24),(0,25),(-6,24),(-10,21),(-11.4,16),(-11.4,5),(-11.4,-13)]):marker('QA_DRIVE_'+str(i).zfill(2)+'_EXT',(x,y,-.04))
for name,p in [('QA_EXT_FRONT_VIEW',(0,-15.58,1.61)),('QA_EXT_RAMP',(0,-8.63,.02)),('QA_EXT_ENTRY_L_OUT',(-4.42,-4.23,FF)),('QA_EXT_ENTRY_L_IN',(-6.07,-4.23,FF)),('QA_EXT_ENTRY_R_OUT',(4.42,-4.23,FF)),('QA_EXT_ENTRY_R_IN',(6.07,-4.23,FF)),('QA_EXT_REAR',(-3.7,19.5,0))]:marker(name,p)
exec(compile((src/'ExteriorDetail.py').read_text(encoding='utf-8'),str(src/'ExteriorDetail.py'),'exec'))
# Freeze editable material-set meshes with metre-based, unmirrored planar mapping; graphic faces receive UV0..1.
# Blender's -Z/Y FBX convention; independent anchor markers permit exact axis correction in editor.
objs={**empties}; metrics=[]
for n,a in D.items():
 mesh=bpy.data.meshes.new(n+'_mesh');mesh.from_pydata(a['v'],[],a['f']);mesh.update()
 ob=bpy.data.objects.new(n,mesh);a['col'].objects.link(ob);objs[n]=ob;used=list(dict.fromkeys(a['m']));slots={s:i for i,s in enumerate(used)}
 for m in used:mesh.materials.append(M[m])
 uv=mesh.uv_layers.new(name='SurfaceUV')
 for f,material in zip(mesh.polygons,a['m']):
  f.material_index=slots[material];mx=max(range(3),key=lambda j:abs(f.normal[j]));rate=.54 if material in ('Ochre','ShadeStucco','Concrete','RoofMembrane') else .32 if material in ('Asphalt','Rock') else 1.
  for j,idx in enumerate(f.loop_indices):
   if f.index in a['uv']:u,v=a['uv'][f.index][j]
   else:
    vx,vy,vz=mesh.vertices[mesh.loops[idx].vertex_index].co
    u,v=((vy,vz) if mx==0 else (vx,vz) if mx==1 else (vx,vy));u*=rate;v*=rate
   uv.data[idx].uv=(u,v)
 if n.startswith(('COL_','COLM_')):ob.hide_render=True;ob.display_type='WIRE'
 elif a['b'] and not n.startswith('PANE_'):
  be=ob.modifiers.new('Rolled and cast edges','BEVEL');be.width=a['b'];be.segments=2 if a['b']>=.009 else 1;be.limit_method='ANGLE';be.angle_limit=.55;be.harden_normals=True
  wn=ob.modifiers.new('Area-weighted normals','WEIGHTED_NORMAL');wn.keep_sharp=True
for n,par in parents.items():
 o=objs[n];p=objs[par];old=o.location.copy()
 # Meshes and markers record authoring-frame/world points; preserve their world transform under the pivot.
 o.parent=p;o.location=old-p.location
bpy.context.view_layer.update()
for o in bpy.context.selected_objects:o.select_set(False)
for o in objs.values():o.select_set(True)
bpy.context.view_layer.objects.active=objs['A_EXT_ParapetWalls']
bpy.ops.export_scene.fbx(filepath=str(art/'Exterior.fbx'),use_selection=True,object_types={'EMPTY','MESH'},use_mesh_modifiers=True,axis_forward='-Z',axis_up='Y',use_space_transform=True,bake_space_transform=False,apply_scale_options='FBX_SCALE_ALL',add_leaf_bones=False,bake_anim=False,path_mode='RELATIVE',mesh_smooth_type='FACE',use_triangles=True)
# Source-only day-lit previews: cameras/lights are never shipped. The floor/horizon is separate, never a gameplay collider.
for o in objs.values():o.select_set(False)
sc.world=bpy.data.worlds.new('New Mexico dry sky');sc.world.use_nodes=True;sc.world.node_tree.nodes.get('Background').inputs[0].default_value=(.53,.62,.77,1);sc.world.node_tree.nodes.get('Background').inputs[1].default_value=.55
S=bpy.data.lights.new('High desert sunlight','SUN');S.energy=3.0;S.angle=math.radians(1.6);S.color=(1,.94,.85)
sun=bpy.data.objects.new('PREVIEW_Sun',S);preview.objects.link(sun);sun.rotation_euler=Vector((.47,.66,-.91)).to_track_quat('-Z','Y').to_euler()
me=bpy.data.meshes.new('Neutral surroundings (preview only)');me.from_pydata([(-1000,-1000,-.099),(1000,-1000,-.099),(1000,1000,-.099),(-1000,1000,-.099)],[],[(0,1,2,3)])
p=bpy.data.objects.new('PREVIEW_Surround',me);preview.objects.link(p);me.materials.append(M['Rock']);p.hide_set(True)
def camera(n,eye,target,lens):
 d=bpy.data.cameras.new(n);o=bpy.data.objects.new(n,d);preview.objects.link(o);o.location=eye;o.rotation_euler=(Vector(target)-o.location).to_track_quat('-Z','Y').to_euler();d.lens=lens;d.clip_end=1600;return o
cams=[camera('S3E5_elevation',(-.40,-28.6,2.1),(0,-4,2.6),45),camera('Lot_and_both_recesses',(13,-27.9,5.4),(-.74,-.4,1.71),43),camera('Service_end',(20,37,8),(-1,11,2.1),39),camera('Sign_and_roof_profile',(-7,-16,3.8),(0,-4.5,3.8),52)]
sc.camera=cams[0];sc.render.engine='CYCLES';sc.cycles.samples=6;sc.cycles.use_denoising=True;sc.cycles.device='CPU';sc.render.threads_mode='FIXED';sc.render.threads=3
sc.render.resolution_x=1024;sc.render.resolution_y=608;sc.render.resolution_percentage=100;sc.render.image_settings.file_format='PNG';sc.render.film_transparent=False
for scr in bpy.data.screens:
 for ar in scr.areas:
  if ar.type=='VIEW_3D':ar.spaces.active.region_3d.view_distance=29;ar.spaces.active.region_3d.view_location=(0,2.2,2.2);ar.spaces.active.region_3d.view_rotation=cams[0].rotation_euler.to_quaternion();ar.spaces.active.shading.color_type='MATERIAL'
bpy.context.preferences.filepaths.save_version=0
# Keep textures external and project-relative. FBX uses original asset refs; .blend resolves ../ paths after moves.
for img in bpy.data.images:
 if img.filepath and img.source=='FILE':img.filepath=os.path.relpath(bpy.path.abspath(img.filepath),src).replace(os.sep,'/');img.filepath='//'+img.filepath
bpy.ops.wm.save_as_mainfile(filepath=str(src/'LosPollosExterior.blend'),compress=True,relative_remap=False)
dg=bpy.context.evaluated_depsgraph_get();tri=0;bad=0;deg=0; uvbad=0;arr=[]
for o in objs.values():
 if o.type!='MESH' or o.name.startswith(('COL_','COLM_')):continue
 ev=o.evaluated_get(dg);mesh=ev.to_mesh();mesh.calc_loop_triangles();tt=len(mesh.loop_triangles);tri+=tt;uvbad+=int(not bool(mesh.uv_layers));bad+=sum(1 for v in mesh.vertices if any(not math.isfinite(q) for q in v.co))
 deg+=sum(1 for t in mesh.loop_triangles if t.area < 1e-10)
 if o.name.startswith('PANE_'):
  assert tt>=12;arr.append(o.name)
 ev.to_mesh_clear()
for id in ['EXT_ENTRY_L','EXT_ENTRY_R','EXT_STAFF']:
 d=empties['DOOR_'+id];tip=empties['TIP_'+id];assert tip.parent==d and .93<(tip.matrix_world.translation-d.matrix_world.translation).length<1.01
assert len(arr)==20 and bad==0 and uvbad==0,(arr,bad,uvbad)
report=dict(screenEra='Breaking Bad S2 Mandala / S3 green-light-era restaurant',facadeMeters=14.49,depthMeters=23.24,rearExtensionMeters=[3.45,2.33],frontRecesses=2,sideFacingGlazedEntranceDoors=2,rearServiceDoor=1,breakablePanes=sorted(arr),visibleTriangles=tri,degenerateTriAtTolerance1e10=deg,visibleMeshes=len(D)-len([n for n in D if n.startswith(('COL_','COLM_'))]),proxies=len([n for n in D if n.startswith(('COL_','COLM_'))]),floorTop=.115,unmodifiedWorldAnchor=True,pbrMaterialCount=len(specs),allUVsPresent=uvbad==0,finitePoints=bad==0)
(src/'ExteriorValidation.json').write_text(json.dumps(report,indent=2)+'\n',encoding='utf-8')
print('LOS_POLLOS_EXTERIOR_VALIDATED',json.dumps(report),flush=True)
if '--preview' in sys.argv:
 out=src/'Previews';out.mkdir(exist_ok=True)
 for cam in cams[:2]:
  sc.camera=cam;sc.render.filepath=str(out/(cam.name+'.png'));bpy.ops.render.render(write_still=True)
