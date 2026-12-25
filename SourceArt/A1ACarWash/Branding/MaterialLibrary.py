"""Original A1A Car Wash procedural PBR textures and catalog. Blender's NumPy only."""
from pathlib import Path
import math,struct,zlib,json,ast
import numpy as np
rng=np.random.default_rng(95162011)
N=512
def set_res(n):
    global N,X,Y
    N=n;Y,X=np.mgrid[0:N,0:N].astype(np.float32)/N
set_res(512)
def noise(nx,ny=None):
    if ny is None:ny=nx
    field=rng.random((ny,nx),dtype=np.float32)*2-1;u=X*nx;v=Y*ny;ix=u.astype(int);iy=v.astype(int);a=u-ix;b=v-iy;a=a*a*(3-2*a);b=b*b*(3-2*b)
    return (field[iy%ny,ix%nx]*(1-a)+field[iy%ny,(ix+1)%nx]*a)*(1-b)+(field[(iy+1)%ny,ix%nx]*(1-a)+field[(iy+1)%ny,(ix+1)%nx]*a)*b
def fbm():return .45*noise(4)+.24*noise(11)+.16*noise(29)+.15*noise(87)
def smoothstep(a,b,x):
    v=np.clip((x-a)/(b-a),0,1);return v*v*(3-2*v)
def png(path,arr):
    arr=np.ascontiguousarray(np.uint8(np.clip(arr,0,255)));h,w,c=arr.shape
    d=arr.copy();d[:,1:,:]=(arr[:,1:,:]-arr[:,:-1,:]);raw=b''.join(b'\x01'+r.tobytes() for r in d)
    def ch(k,v):return struct.pack('>I',len(v))+k+v+struct.pack('>I',zlib.crc32(k+v)&0xffffffff)
    path.write_bytes(b'\x89PNG\r\n\x1a\n'+ch(b'IHDR',struct.pack('>IIBBBBB',w,h,8,2 if c==3 else 6,0,0,0))+ch(b'IDAT',zlib.compress(raw,7))+ch(b'IEND',b''))
def export(tex,kind,h,a,s,m=0,ao=None):
    a=np.asarray(a)
    if a.ndim==2:a=np.stack((a,a-.9,a-1.6),axis=2)
    png(tex/('A1T_'+kind+'_Base.png'),a)
    du=(np.roll(h,-1,1)-np.roll(h,1,1))*.5;dv=(np.roll(h,-1,0)-np.roll(h,1,0))*.5
    sl=np.stack((-du,dv,np.ones_like(du)),axis=2);sl/=np.sqrt((sl**2).sum(axis=2))[...,None]
    png(tex/('A1T_'+kind+'_Normal.png'),(sl*.5+.5)*255+.5)
    if ao is None:ao=1-np.clip(np.roll(h,1,0)+np.roll(h,-1,0)+np.roll(h,1,1)+np.roll(h,-1,1)-4*h,0,1.5)*.045
    png(tex/('A1T_'+kind+'_Mask.png'),255*np.stack((np.broadcast_to(m,h.shape),ao,np.ones_like(h),np.clip(np.broadcast_to(s,h.shape),.01,.98)),axis=2)+.5)
def cedar(tex):
    # 2m x 2m shake field: 11 irregular overlapping courses with roughly 10 cedar shakes/course.
    # Every course wraps; each shingle varies in width, weathering, cracks and grain independently.
    set_res(1024)
    rows=11;cols=10
    large=fbm();grain=noise(188,11)+.50*noise(507,18);fibers=noise(329,5)+.6*noise(800,18);fine=rng.normal(0,.35,(N,N))
    warped=(Y+.0022*noise(42,14)+.0008*noise(179,18))%1
    v=(warped*rows)%1
    row=(warped*rows).astype(int);u=np.zeros_like(X);tone=np.zeros_like(X);dry=np.zeros_like(X)
    edge=np.zeros_like(X);roughvar=np.zeros_like(X);split=np.zeros_like(X)
    for j in range(rows):
        offset=rng.uniform(0,1)
        widths=rng.uniform(.65,1.38,cols);widths/=widths.sum();edges=np.cumsum(np.r_[0,widths])
        mask=row==j
        xx=(X[mask]+offset+.0007*grain[mask])%1
        i=np.minimum(np.searchsorted(edges,xx,side='right')-1,cols-1)
        q=(xx-edges[i])/widths[i]
        u[mask]=q;tone[mask]=rng.normal(0,13,cols)[i];dry[mask]=rng.uniform(0,1,cols)[i]
        edge[mask]=np.minimum(xx-edges[i],edges[i+1]-xx)
        roughvar[mask]=rng.uniform(-.045,.055,cols)[i]
        fissure=rng.uniform(.15,.83,cols)[i]
        split[mask]=np.maximum(1-abs(q-fissure)/.014,0)*smoothstep(.42,.82,v[mask])*rng.uniform(.25,1.0,cols)[i]
    # Tiny crooked seams; lip grows in height downhill then drops sharply to the next course.
    # Fine wood grain and shallow cedar checking supply convincing close-up surface detail.
    seam=smoothstep(.0012,.0045,edge)
    lip=(.85+.15*u)*smoothstep(.008,.045,v)*smoothstep(1.0,.978,v)
    paint=(.18+.82*seam)*lip
    h=(1.1+4.4*v)*paint + (.58*grain+.19*fibers+.23*fine)*paint-1.45*split
    weather=np.maximum(noise(57,9)-.18,0)*np.maximum(noise(17,77)+.39,0)
    var=15*large+13.5*grain+4.4*fibers+2.7*fine+tone+(dry-.5)*8-31*split-12*weather
    lipdark=14*(1-smoothstep(.012,.065,v))+12*(1-seam)
    # Rich weathered brown; pale silver sun-bleaching on some individual shakes.
    rgb=np.stack((117+var+9*dry-lipdark,83+var*.87+15*dry-lipdark,63+var*.76+18*dry-lipdark),axis=2)
    occ=np.clip(.76+.24*paint-.055*split,.62,1)
    smooth=.17+.037*grain+roughvar-.035*split
    export(tex,'CedarShake',h,rgb,smooth,0,occ);set_res(512)
def build_maps(tex):
    cedar(tex)
    # 1 metre brick tile, half-running bond, worn joint detail.
    row=(Y*12).astype(int);u=(X*4+(row%2)*.5)%1;v=(Y*12)%1
    dx=np.minimum(u,1-u)/4;dy=np.minimum(v,1-v)/12
    mortar=smoothstep(.004,.009,np.minimum(dx,dy));grain=noise(83)+.55*noise(191);macro=fbm();fine=rng.normal(0,.26,(N,N))
    cell=rng.normal(0,5,(12,4));ci=((X*4+(row%2)*.5).astype(int))%4
    h=4.2*mortar+.8*grain*mortar+.26*fine
    a=222+19*mortar+cell[row,ci]*mortar+7*macro+3.5*grain
    export(tex,'Brick',h,a,.19+.035*grain,0,.91+.09*mortar)
    for kind in ('Concrete','Asphalt','WetConcrete','Coat','Brushed','Plaster','Rubber','Fabric','Woodgrain','Ceramic','Membrane'):
        macro=fbm();mid=noise(53);q=noise(161);fine=rng.normal(0,.25,(N,N))
        if kind=='Concrete':
            pits=np.maximum(-q-.44,0);h=.64*mid+.32*q-1.8*pits+.25*fine;a=240+9*macro+3.1*mid+2*fine-15*pits;ss=.145+.035*macro;m=0
        elif kind=='Asphalt':
            chips=np.maximum(q+.15,0);pits=np.maximum(-q-.2,0);h=.85*q+.73*chips-1.27*pits+.25*fine;a=219+13*macro+10*mid+22*chips-17*pits+7*fine;ss=.085+.043*chips;m=0
        elif kind=='WetConcrete':
            # Independent sheen patches follow broad shallow depressions; don't paint neon puddles.
            low= .75*noise(6)+.25*noise(15);wet=smoothstep(-.23,.23,low);pits=np.maximum(-q-.5,0)
            h=.32*mid+.18*q-.6*pits+.2*fine;a=245-38*wet+5*macro+2.6*mid+2*fine-14*pits;ss=.38+.46*wet+.025*macro;m=0
        elif kind=='Coat':
            h=.16*q+.16*mid;a=247+4.9*macro+1.7*q+.8*fine;ss=.39+.065*macro;m=0
        elif kind=='Brushed':
            brushes=noise(3,230);h=.10*brushes+.09*fine;a=246+5.7*brushes+2.4*macro+1.3*fine;ss=.56+.09*brushes+.035*macro;m=.72
        elif kind=='Plaster':
            pits=np.maximum(-q-.43,0);h=.53*mid+.35*q+.17*fine-1.5*pits;a=245+6.6*macro+3*mid+1.9*fine-15*pits;ss=.16+.03*macro;m=0
        elif kind=='Rubber':
            h=.3*q+.2*mid+.2*fine;a=237+6*macro+2.5*mid+2*fine;ss=.24+.055*macro;m=0
        elif kind=='Fabric':
            warp=np.sin(2*np.pi*(X*91+.13*np.sin(2*np.pi*Y*2)));weft=np.sin(2*np.pi*(Y*86+.13*noise(8)))
            h=.27*warp+.18*weft+.19*fine;a=244+4.7*macro+3.6*warp+1.9*weft+3.6*fine;ss=.17+.03*macro;m=0
        elif kind=='Woodgrain':
            wav=1.6*np.sin(2*np.pi*Y)+.68*np.sin(2*np.pi*Y*3)+.55*noise(9,3);rings=(.5+.5*np.cos(2*np.pi*X*22+wav*1.9))**8;fil=noise(155,9)
            h=.15*fil-.25*rings;a=243+9.9*noise(24,2)-16*rings+8*fil+1.1*fine;ss=.42-.06*rings+.045*macro;m=0
        elif kind=='Ceramic':
            scratch=np.maximum(noise(3,166)-.59,0)*np.maximum(noise(34,7)+.3,0)
            h=.19*q+.13*fine-.32*scratch;a=245+3.9*macro+2.4*q+2.1*fine-9*scratch;ss=.60+.064*macro-.11*scratch;m=0
        else:
            h=.38*q+.18*mid+.18*fine;a=239+7.8*macro+5.5*q+2.1*fine;ss=.16+.025*mid;m=0
        export(tex,kind,h,a,ss,m)
def rec(n,c,rough=.7,metal=0,t=None,normal=.7,tile=1,surface='opaque',alpha=1.,img='',glow='',e=0):
    return {'name':n,'baseColor':'#'+c,'metallic':metal,'smoothness':round(1-rough,3),'normalScale':normal,'tileX':tile,'tileY':tile,'baseMap':('Textures/'+img if img else ('Textures/A1T_'+t+'_Base.png' if t else '')),'normalMap':('Textures/A1T_'+t+'_Normal.png' if t else ''),'maskMap':('Textures/A1T_'+t+'_Mask.png' if t else ''),'surface':surface,'alpha':alpha,'alphaCutoff':.32,'emissionColor':('#'+glow if glow else '#000000'),'emissionIntensity':e}
def architecture_records():
    return [
      rec('CW_Shingle','ffffff',.84,0,'CedarShake',.88,.5),
      rec('CW_RedBrown','744839',.69,0,'Coat',.5),
      rec('CW_Brick','995e46',.81,0,'Brick',.85),
      rec('CW_Concrete','b8ae98',.86,0,'Concrete',.66),
      rec('CW_Glass','a4c4c5',.13,.02,surface='glass',alpha=.22),
      rec('CW_GlassFrost','83a9b5',.29,.04,surface='glass',alpha=.78),
      rec('CW_GlassOpaqueGrey','d0d0cc',.60,.03,surface='glass',alpha=.98),
      rec('CW_GlassSkyBlue','a8c4d6',.18,.03,surface='glass',alpha=.93),
      rec('CW_Frame','b2b4ad',.43,.67,'Brushed',.42),
      rec('CW_Seal','333533',.78,0,'Rubber',.32),
      rec('CW_Stucco','dad1bc',.83,0,'Plaster',.72),
      rec('CW_InteriorWall','e4ddcb',.81,0,'Plaster',.56),
      rec('CW_RoofMembrane','807d74',.83,0,'Membrane',.72),
      rec('CW_Flashing','b1b2ac',.43,.7,'Brushed',.5),
      rec('CW_Metal','8e9594',.43,.72,'Brushed',.5),
      rec('CW_Gutter','686a64',.55,.62,'Brushed',.4),
      rec('CW_Tile','cbbf9e',.40,0,'Ceramic',.35),
      rec('CW_WhiteEnamel','e5e4d7',.56,0,'Coat',.35),
    ]
def branding_records():
    return [
      rec('A1B_BlueSteel','285278',.56,.04,'Coat',.35,tile=.5),
      rec('A1B_SilverTrim','afb4b1',.46,.65,'Brushed',.36,tile=.5),
      rec('A1B_WhiteEnamel','efeee1',.55,0,'Coat',.34),
      rec('A1B_RoofLetters','ffffff',.53,0,img='A1S_RoofLetters.png'),
      rec('A1B_PylonFace','ffffff',.45,0,img='A1S_Pylon.png'),
      rec('A1B_CanopyFace','ffffff',.55,0,img='A1S_Canopy.png'),
      rec('A1B_RoundLogo','ffffff',.52,0,img='A1S_RoundLogo.png'),
      rec('A1B_Price','ffffff',.59,0,img='A1S_Price.png')
    ]
def props_records(palette):
    table={'Asphalt':'Asphalt','Patch':'Asphalt','Tar':'Rubber','Concrete':'Concrete','Curb':'Concrete','Stripe':'Coat','ADA':'Coat',
           'Iron':'Coat','Steel':'Brushed','CanopyBlue':'Coat','Cabinet':'Coat','Utility':'Coat','Copper':'Brushed','Dust':'Concrete',
           'WetConcrete':'WetConcrete','WetPatch':'WetConcrete','Rubber':'Rubber','HoseBlack':'Rubber',
           'EquipmentBlue':'Coat','EquipmentGreen':'Coat','BrushBlue':'Fabric','BrushRed':'Fabric','BrushIvory':'Fabric',
           'IvoryPlaster':'Plaster','WoodPanel':'Woodgrain','CeramicCream':'Ceramic','CeramicTan':'Ceramic','LeatherBlack':'Rubber',
           'Paper':None,'SodaRed':'Coat','Glass':None,'Glow':None,'ShelterCanvas':'Fabric','DryStraw':None,'VergeGravel':'Asphalt'}
    result=[]
    for tag,swatch in palette.items():
        c,rough,metal=swatch
        mat=table.get(tag)
        # Match closely related tags from the actual prop palette, without forcing a wrong tint.
        if mat is None:
            low=tag.lower()
            for word,kind in [('asphalt','Asphalt'),('concrete','Concrete'),('wet','WetConcrete'),('brush','Fabric'),('tile','Ceramic'),('ceramic','Ceramic'),('steel','Brushed'),('galvan','Brushed'),('rubber','Rubber'),('hose','Rubber'),('plaster','Plaster'),('wood','Woodgrain'),('blue','Coat'),('green','Coat'),('red','Coat'),('paint','Coat')]:
                if word in low:mat=kind;break
        glass='glass' in tag.lower();glow='glow' in tag.lower() or 'fixture' in tag.lower() or 'lamp' in tag.lower()
        result.append(rec('A1P_'+tag,c.lstrip('#'),rough,metal,mat,.48,1.,surface='glass' if glass else 'opaque',alpha=.23 if glass else 1.,glow=c.lstrip('#') if glow else '',e=3 if glow else 0))
    return result
def load_palette(src):
    # Read only literal palette definitions from the sibling artist's published local script; no execution.
    for p in (src.parent).glob('*.py'):
        try:
            tree=ast.parse(p.read_text(encoding='utf-8-sig'))
        except:continue
        for node in tree.body:
            if isinstance(node,ast.Assign) and any(isinstance(v,ast.Name) and v.id=='palette' for v in node.targets):
                try:
                    d=ast.literal_eval(node.value)
                    if isinstance(d,dict) and {'Asphalt','WetConcrete'}&d.keys() and all(isinstance(v,tuple) and len(v)==3 for v in d.values()):
                        print('Props palette',p.name,len(d));return d
                except:pass
    return {}
