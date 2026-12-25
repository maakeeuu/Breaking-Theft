"""Jesse Pinkman house original procedural tileable PBR library. No source photography."""
from pathlib import Path
import math,struct,zlib,json,ast
import numpy as np
rng=np.random.default_rng(3221605)
def set_res(n):
    global N,X,Y
    N=n;Y,X=np.mgrid[0:N,0:N].astype(np.float32)/N
set_res(512)
def noise(nx,ny=None):
    if ny is None:ny=nx
    field=rng.random((ny,nx),dtype=np.float32)*2-1;u=X*nx;v=Y*ny;ix=u.astype(int);iy=v.astype(int);a=u-ix;b=v-iy;a=a*a*(3-2*a);b=b*b*(3-2*b)
    return (field[iy%ny,ix%nx]*(1-a)+field[iy%ny,(ix+1)%nx]*a)*(1-b)+(field[(iy+1)%ny,ix%nx]*(1-a)+field[(iy+1)%ny,(ix+1)%nx]*a)*b
def fbm():return .47*noise(4)+.24*noise(10)+.17*noise(31)+.12*noise(89)
def sm(a,b,x):
    k=np.clip((x-a)/(b-a),0,1);return k*k*(3-2*k)
def png(path,arr):
    arr=np.ascontiguousarray(np.uint8(np.clip(arr,0,255)));h,w,c=arr.shape;d=arr.copy();d[:,1:,:]=arr[:,1:,:]-arr[:,:-1,:]
    raw=b''.join(b'\x01'+r.tobytes() for r in d)
    def ch(k,v):return struct.pack('>I',len(v))+k+v+struct.pack('>I',zlib.crc32(k+v)&0xffffffff)
    path.write_bytes(b'\x89PNG\r\n\x1a\n'+ch(b'IHDR',struct.pack('>IIBBBBB',w,h,8,2 if c==3 else 6,0,0,0))+ch(b'IDAT',zlib.compress(raw,7))+ch(b'IEND',b''))
def export(tex,kind,h,a,s,m=0,ao=None):
    a=np.asarray(a)
    if a.ndim==2:a=np.stack((a,a-.8,a-2.0),axis=2)
    png(tex/('JHT_'+kind+'_Base.png'),a)
    du=(np.roll(h,-1,1)-np.roll(h,1,1))*.5;dv=(np.roll(h,-1,0)-np.roll(h,1,0))*.5
    sl=np.stack((-du,dv,np.ones_like(du)),axis=2);sl/=np.sqrt((sl**2).sum(axis=2))[...,None]
    png(tex/('JHT_'+kind+'_Normal.png'),(sl*.5+.5)*255+.5)
    if ao is None:ao=1-np.clip(np.roll(h,1,0)+np.roll(h,-1,0)+np.roll(h,1,1)+np.roll(h,-1,1)-4*h,0,1.5)*.045
    png(tex/('JHT_'+kind+'_Mask.png'),255*np.stack((np.broadcast_to(m,h.shape),ao,np.ones_like(h),np.clip(np.broadcast_to(s,h.shape),.01,.98)),axis=2)+.5)
def hardwood(tex):
    # 2m repeat: narrow long oak boards, staggered junctions, subtle grain knots.
    set_res(1024)
    cols=13;idx=(X*cols).astype(int);local=(X*cols)%1
    offset=rng.uniform(0,1,cols)[idx];v=(Y+offset)%1;end=np.where((idx%3)==0,np.minimum(v,1-v),np.minimum(v,1-v)*1.5)
    seam=sm(.004,.016,np.minimum(local,1-local));joint=sm(.0007,.0025,end)
    grain=noise(179,9)+.55*noise(308,15);warp=1.5*noise(13,5)+.52*np.sin(2*np.pi*Y*2)
    rings=(.5+.5*np.cos(2*np.pi*X*37+warp*2.9))**7;fine=rng.normal(0,.22,(N,N))
    colvar=rng.normal(0,8,cols)[idx];macro=fbm()
    a=244+colvar+8*grain-13*rings+4.5*macro+2*fine-20*(1-seam)-14*(1-joint)
    h=.16*grain-.23*rings-.90*(1-seam)-.64*(1-joint)+.10*fine
    s=.49+.055*macro-.06*rings
    export(tex,'Hardwood',h,a,s,0,.93+.07*seam*joint)
    set_res(512)
def bark(tex):
    set_res(1024)
    # Twisting granular cottonwood bark ridges, irregular deep vertical fissures, authentic wood tones.
    warp=.42*noise(9,8)+.20*np.sin(2*np.pi*Y*3)
    r=(.5+.5*np.cos(2*np.pi*(X*24+warp)))**7
    r2=(.5+.5*np.cos(2*np.pi*(X*55+warp*1.6+.12*noise(22,9))))**5
    streak=noise(158,11)+.55*noise(353,21);macro=fbm();fine=rng.normal(0,.28,(N,N))
    h=2.8*r+.98*r2+.72*streak+.22*fine
    shade=236-29*(1-r)-8*(1-r2)+12*streak+7*macro+3*fine
    export(tex,'Bark',h,shade,.13+.04*macro,0,.86+.14*r)
    set_res(512)
def grass(tex):
    set_res(1024)
    macro=fbm();mid=noise(90);q=noise(287);fine=rng.normal(0,.27,(N,N))
    blades=np.maximum(q+.15,0);dirt=np.maximum(-macro-.17,0)
    h=.27*q+.36*blades+.20*fine
    a=238+12*macro+7*mid+13*blades-12*dirt+3.1*fine
    export(tex,'Grass',h,a,.105+.022*macro)
    set_res(512)
def build_maps(tex):
    hardwood(tex);bark(tex);grass(tex)
    for kind in ('Stucco','Clay','Stone','BrickGrain','Woodgrain','Concrete','Mortar','Metal','Coat','Ceramic','Marble','Fabric','Leather','Wallpaper','Soil','GrassBlade','Leaf'):
        macro=fbm();mid=noise(58);q=noise(160);fine=rng.normal(0,.25,(N,N));m=0
        if kind=='Stucco':
            pits=np.maximum(-q-.44,0);h=.56*mid+.32*q-1.42*pits+.19*fine;a=247+6.6*macro+2.9*mid-13*pits+1.6*fine;ss=.155+.028*macro
        elif kind=='Clay':
            pits=np.maximum(-q-.57,0);h=.47*mid+.31*q-.93*pits+.22*fine
            a=242+9*macro+4.9*mid+2.2*q-13*pits+2*fine;ss=.23+.06*macro
        elif kind=='Stone':
            vein=np.maximum(.17-np.abs(noise(13,9)+.3*noise(28,19)),0)*5.5
            pits=np.maximum(-q-.48,0);h=.82*mid+.45*q-1.8*pits+.21*fine
            a=239+17*macro+6.4*mid+5*vein-12*pits+2.5*fine;ss=.16+.03*macro
        elif kind=='BrickGrain':
            pits=np.maximum(-q-.42,0);h=.61*mid+.47*q-1.7*pits+.22*fine;a=243+9.3*macro+5.4*mid-16*pits+2.5*fine;ss=.17+.036*macro
        elif kind=='Woodgrain':
            warp=1.6*np.sin(2*np.pi*Y)+.68*np.sin(2*np.pi*Y*3)+.58*noise(9,3)
            rings=(.5+.5*np.cos(2*np.pi*X*24+warp*2))**8;fil=noise(166,8)
            h=.28*fil-.42*rings;a=243+10*noise(24,2)-17*rings+8*fil+1.5*fine;ss=.40-.07*rings+.052*macro
        elif kind=='Concrete':
            pits=np.maximum(-q-.5,0);h=.57*mid+.36*q-1.66*pits+.23*fine;a=241+10*macro+4*mid-17*pits+2.1*fine;ss=.145+.031*macro
        elif kind=='Mortar':
            h=.40*q+.38*mid+.29*fine;a=241+6*macro+3*mid+3*q;ss=.115+.03*macro
        elif kind=='Metal':
            brush=noise(4,194);h=.10*brush+.10*fine;a=248+4.8*brush+2.3*macro+1.1*fine;ss=.54+.085*brush+.03*macro;m=.64
        elif kind=='Coat':
            h=.20*q+.13*mid;a=248+4.9*macro+1.8*q+.8*fine;ss=.39+.055*macro
        elif kind=='Ceramic':
            scratch=np.maximum(noise(3,154)-.59,0)*np.maximum(noise(37,7)+.33,0);h=.18*q+.12*fine-.25*scratch
            a=245+3.9*macro+2.4*q+1.7*fine-7*scratch;ss=.53+.063*macro-.09*scratch
        elif kind=='Marble':
            swirl=noise(6,5)+.2*noise(31,19);vein=np.exp(-np.abs(swirl)*10)
            h=.10*q+.09*fine;a=246+4*macro-18*vein+2*q;ss=.65+.06*macro
        elif kind=='Fabric':
            warp=np.sin(2*np.pi*(X*94+.12*np.sin(2*np.pi*Y*2)));weft=np.sin(2*np.pi*(Y*90+.12*noise(8)))
            h=.24*warp+.17*weft+.19*fine;a=244+4.5*macro+3.1*warp+1.9*weft+3.8*fine;ss=.145+.029*macro
        elif kind=='Leather':
            pores=np.maximum(-q-.34,0);h=.28*mid+.25*q-.9*pores;a=244+5.4*macro+2.3*q-11*pores+1.6*fine;ss=.33+.062*mid
        elif kind=='Wallpaper':
            motif=(.5+.5*np.cos(X*2*np.pi*5)*np.cos(Y*2*np.pi*5))**6;h=.12*motif+.11*q;a=246+3*macro-9*motif+1.2*fine;ss=.19+.027*macro
        elif kind=='Soil':
            pebbles=np.maximum(q-.15,0);h=.78*mid+.61*q+.48*pebbles+.30*fine;a=225+10*macro+6*mid+13*pebbles+4*fine;ss=.105+.027*macro
        elif kind=='GrassBlade':
            v=np.sin(2*np.pi*(X*32+.14*noise(9,8)));h=.22*v+.13*fine;a=244+4*macro+2.8*v;ss=.16+.02*macro
        else:
            vein=np.exp(-np.abs(X-.5)*95);secondary=np.exp(-np.abs((Y*7+(X-.5)*3)%1-.5)*24)
            h=.14*vein+.17*secondary+.08*q;a=242+5*macro+4*vein+2*secondary;ss=.26+.03*macro
        export(tex,kind,h,a,ss,m)
def rec(n,c,rough=.7,metal=0,t=None,normal=.7,tile=1,surface='opaque',alpha=1.,img='',glow='',e=0):
    return {'name':n,'baseColor':'#'+c,'metallic':metal,'smoothness':round(1-rough,3),'normalScale':normal,'tileX':tile,'tileY':tile,'baseMap':('Textures/'+img if img else ('Textures/JHT_'+t+'_Base.png' if t else '')),'normalMap':('Textures/JHT_'+t+'_Normal.png' if t else ''),'maskMap':('Textures/JHT_'+t+'_Mask.png' if t else ''),'surface':surface,'alpha':alpha,'alphaCutoff':.32,'emissionColor':('#'+glow if glow else '#000000'),'emissionIntensity':e}
def architecture_records():
    return[
      rec('JH_Stucco','e3dac6',.84,0,'Stucco',.84),
      rec('JH_RoofTile','a36a51',.77,0,'Clay',.66),
      rec('JH_Stone','ad8677',.84,0,'Stone',.78),
      rec('JH_Brick','87513d',.83,0,'BrickGrain',.75),
      rec('JH_Trim','e6dcc3',.61,0,'Coat',.39),
      rec('JH_Wood','6b4934',.60,0,'Woodgrain',.6),
      rec('JH_Glass','c6d9d9',.12,.02,surface='glass',alpha=.15),
      rec('JH_Metal','383531',.44,.55,'Metal',.35),
      rec('JH_InteriorWall','e6d3b5',.84,0,'Stucco',.61),
      rec('JH_Tile','bc815a',.51,0,'Ceramic',.48),
      rec('JH_Plaster','deceb3',.84,0,'Stucco',.64),
      rec('JH_Hardwood','a67348',.43,0,'Hardwood',.49,.5),
      rec('JH_RoofMortar','886d55',.88,0,'Mortar',.65),
      rec('JH_Seal','38322d',.82,0,'Leather',.28),
      rec('JH_Concrete','b8afa0',.85,0,'Concrete',.67),
      rec('JH_GarageDoor','6b4432',.59,0,'Woodgrain',.56),
      rec('JH_Lead','6d685e',.50,.57,'Metal',.4),
      rec('JH_Diamond','514131',.72,0,'Coat',.3),
    ]
def landscape_records():
    return[
      rec('JHL_Grass','ffffff',.90,0,'ScreenTurf',.56),
      rec('JHL_GrassBlade','667c43',.85,0,'GrassBlade',.33),
      rec('JHL_GrassBladeLight','929457',.87,0,'GrassBlade',.32),
      rec('JHL_Soil','8a765a',.90,0,'Soil',.86),
      rec('JHL_Path','b3a797',.85,0,'Concrete',.68),
      rec('JHL_Driveway','aaa79c',.85,0,'Concrete',.64),
      rec('JHL_Bark','ffffff',.90,0,'ScreenCottonwood',.91),
      rec('JHL_LeafCluster','d5dfc2',.78,0,surface='cutout',img='JHS_LeafAtlas.png'),
      rec('JHL_IvyLeaf','51743a',.74,0,'Leaf',.31),
      rec('JHL_IvyLight','6a8a43',.70,0,'Leaf',.3),
      rec('JHL_IvyDark','3f622f',.78,0,'Leaf',.32),
      rec('JHL_ShrubLeaf','4c6938',.79,0,'Leaf',.29),
      rec('JHL_RosePetal','b14542',.68,0,'Fabric',.20),
      rec('JHL_FlowerCenter','ccac55',.78,0),
      rec('JHL_RubbleA','aa8972',.86,0,'Stone',.68),
      rec('JHL_RubbleB','937f72',.85,0,'Stone',.67),
      rec('JHL_RubbleC','b59583',.85,0,'Stone',.67),
      rec('JHL_GateMetal','ffffff',.67,.10,'ScreenGatePaint',.30),
      rec('JHL_WallStucco','ccc1ac',.85,0,'Stucco',.78),
      rec('JHL_ConiferLeaf','344b2e',.85,0,'Leaf',.25)
    ]
def props_records(pal):
    table={'PlasterCream':'Stucco','PlasterIvory':'Stucco','WoodFloor':'Hardwood','DarkBeam':'Woodgrain','DoorOak':'Woodgrain','WoodTrim':'Woodgrain','BrickHearth':'BrickGrain','Mortar':'Mortar','WroughtIron':'Metal','Brass':'Metal','Marble':'Marble','TileCream':'Ceramic','TileGreen':'Ceramic','Linoleum':'Coat','Carpet':'Fabric','Rug':'Fabric','SofaBrown':'Fabric','Cushion':'Fabric','ChairRose':'Fabric','Leather':'Leather','FabricWhite':'Fabric','FabricBlue':'Fabric','WallPaper':'Wallpaper','BlackPlastic':'Coat','Silver':'Metal','Steel':'Metal','Ceramic':'Ceramic','Concrete':'Concrete','PaintBlue':'Coat','PaintGreen':'Coat'}
    out=[]
    for name,val in pal.items():
        c,rough,metal=val
        glass='glass' in name.lower();glow='glow' in name.lower()
        out.append(rec('JHP_'+name,c.lstrip('#'),rough,metal,table.get(name),.49,1.,surface='glass' if glass else 'opaque',alpha=.16 if glass else 1.,glow=c.lstrip('#') if glow else '',e=3 if glow else 0))
    rug=rec('JHP_RugPattern','ffffff',.82,0,img='JHS_OrientalRug.png')
    rug['normalMap']='Textures/JHT_Fabric_Normal.png';rug['maskMap']='Textures/JHT_Fabric_Mask.png';rug['normalScale']=.5
    out=[r for r in out if r['name']!='JHP_RugPattern'];out.append(rug)
    return out
def load_palette(src):
    for p in src.parent.glob('*.py'):
        try:tree=ast.parse(p.read_text(encoding='utf-8-sig'))
        except:continue
        for node in tree.body:
            if isinstance(node,ast.Assign) and any(isinstance(v,ast.Name) and v.id=='palette' for v in node.targets):
                try:
                    d=ast.literal_eval(node.value)
                    if isinstance(d,dict) and {'PlasterCream','WoodFloor','DarkBeam'}<=d.keys() and all(isinstance(v,tuple) and len(v)==3 for v in d.values()):
                        print('Props palette',p.name,len(d));return d
                except:pass
    return {}
