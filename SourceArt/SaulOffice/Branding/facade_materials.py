"""Original procedural sage-painted brick and polished vinyl tile details; no reference pixels."""
import numpy as np, struct,zlib
N=512
Y,X=np.mgrid[0:N,0:N].astype(np.float32)/N
rng=np.random.default_rng(744106)
def noise(nx,ny=None):
    if ny is None:ny=nx
    field=rng.random((ny,nx),dtype=np.float32)*2-1;u=X*nx;v=Y*ny;ix=u.astype(int);iy=v.astype(int);a=u-ix;b=v-iy;a=a*a*(3-2*a);b=b*b*(3-2*b)
    return (field[iy%ny,ix%nx]*(1-a)+field[iy%ny,(ix+1)%nx]*a)*(1-b)+(field[(iy+1)%ny,ix%nx]*(1-a)+field[(iy+1)%ny,(ix+1)%nx]*a)*b
def png(path,arr):
    arr=np.ascontiguousarray(np.uint8(np.clip(arr,0,255)));h,w,c=arr.shape
    d=arr.copy();d[:,1:,:]=arr[:,1:,:]-arr[:,:-1,:];raw=b''.join(b'\x01'+r.tobytes() for r in d)
    def ch(k,v):return struct.pack('>I',len(v))+k+v+struct.pack('>I',zlib.crc32(k+v)&0xffffffff)
    path.write_bytes(b'\x89PNG\r\n\x1a\n'+ch(b'IHDR',struct.pack('>IIBBBBB',w,h,8,2 if c==3 else 6,0,0,0))+ch(b'IDAT',zlib.compress(raw,7))+ch(b'IEND',b''))
def write(tex,kind,h,a,s,ao):
    rgb=np.stack([a,a-.8,a-2.0],axis=2);png(tex/('ST_'+kind+'_Base.png'),rgb)
    du=(np.roll(h,-1,1)-np.roll(h,1,1))*.5;dv=(np.roll(h,-1,0)-np.roll(h,1,0))*.5
    sl=np.stack((-du,dv,np.ones_like(du)),axis=2);sl/=np.sqrt((sl**2).sum(axis=2))[...,None]
    png(tex/('ST_'+kind+'_Normal.png'),(sl*.5+.5)*255+.5)
    png(tex/('ST_'+kind+'_Mask.png'),255*np.stack((np.zeros_like(h),ao,np.ones_like(h),s),axis=2)+.5)
def build_maps(tex):
    # Half-running bond; 4 bricks x 12 courses per metre. Offset and mortar repeat exactly.
    row=(Y*12).astype(int);u=(X*4+(row%2)*.5)%1;v=(Y*12)%1
    dx=np.minimum(u,1-u)/4;dy=np.minimum(v,1-v)/12
    mortar=np.clip((np.minimum(dx,dy)-.0037)/.0055,0,1);mortar=mortar*mortar*(3-2*mortar)
    bricks=rng.normal(0,3.8,(12,4));col=((X*4+(row%2)*.5).astype(int))%4
    grain=noise(64)+.55*noise(140);fine=rng.normal(0,.27,(N,N));large=noise(6)
    height=5.0*mortar+.85*grain*mortar+.28*fine;albedo=219+21*mortar+bricks[row,col]*mortar+4*large+3*grain+1.6*fine
    smooth=.18+.035*grain+.07*mortar;ao=.89+.11*mortar
    write(tex,'SageBrick',height,albedo,smooth,ao)
    # Subtle polished mottling and fine scuffs: distinct checker colours come from independent materials.
    n=noise(8)+.35*noise(42);grit=noise(121);fine=rng.normal(0,.25,(N,N))
    scratches=np.maximum(noise(3,155)-.58,0)*np.maximum(noise(32,7)+.4,0)
    height=.23*grit+.18*fine-.34*scratches
    albedo=245+3.1*n+2.7*grit-9*scratches+2.6*fine
    smooth=np.clip(.61+.077*n-.11*scratches,.38,.80)
    write(tex,'Tile',height,albedo,smooth,np.ones_like(height))
def records():
    def row(name,c,rough=.7,metal=0,t=None,normal=.7,surface='opaque',alpha=1.,img='',glow='',e=0):
        return {'name':name,'baseColor':'#'+c,'metallic':metal,'smoothness':round(1-rough,3),'normalScale':normal,'tileX':1.,'tileY':1.,'baseMap':('Textures/'+img if img else ('Textures/ST_'+t+'_Base.png' if t else '')),'normalMap':('Textures/ST_'+t+'_Normal.png' if t else ''),'maskMap':('Textures/ST_'+t+'_Mask.png' if t else ''),'surface':surface,'alpha':alpha,'alphaCutoff':.32,'emissionColor':('#'+glow if glow else '#000000'),'emissionIntensity':e}
    return [
      row('ABQ_SageBrick','82947a',.74,0,'SageBrick',.9),
      row('ABQ_Soffit','a19b8b',.78,0,'Stucco',1.0),
      row('ABQ_Downlight','f4ecd8',.36,0,glow='fff0d6',e=6.0),
      row('ABQ_KickRed','a62d2d',.54,0,'Coat',.5),
      row('ABQ_GlassBlue','314856',.19,.02,surface='glass',alpha=.78),
      row('SGP_TileBlack','373634',.37,0,'Tile',.38),
      row('SGP_TileCream','c9c0a5',.38,0,'Tile',.38),
      row('SGP_OfficePlaster','a99f89',.83,0,'Stucco',.65),
      row('SGB_OpenPrint','ffffff',.54,0,surface='cutout',img='SG_WindowOpen.png',glow='FFFFFF',e=1.4),
      row('SGB_DoorPrint','ffffff',.54,0,surface='cutout',img='SG_WindowDoorLettering.png')
    ]
def merge_records(cat):
    for r in records():
        cat[:]=[x for x in cat if x['name']!=r['name']]
        cat.append(r)
