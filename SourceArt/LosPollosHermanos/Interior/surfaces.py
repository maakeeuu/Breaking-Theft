"""Original repeatable, tileable PBR sets. Run via Blender's bundled Python; no network/data dependencies."""
import numpy as np, struct,zlib, math
from pathlib import Path
src=Path(__file__).resolve().parent
repo=src.parents[2]
art=repo/'Albuquerque/Assets/Art/LosPollos'
tex=art/'Textures'
tex.mkdir(parents=True,exist_ok=True)
def png(path,arr):
    im=np.uint8(np.clip(arr,0,255)); h,w,channels=im.shape
    def chunk(tag,raw):return struct.pack('!I',len(raw))+tag+raw+struct.pack('!I',zlib.crc32(tag+raw)&0xffffffff)
    stream=b''.join(b'\x00'+row.tobytes() for row in im)
    path.write_bytes(b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',struct.pack('!2I5B',w,h,8,2 if channels==3 else 6,0,0,0))+chunk(b'IDAT',zlib.compress(stream,7))+chunk(b'IEND',b''))
def field(n,sx,sy,rng):
    # Periodically interpolated correlated noise: no seams and no lighting baked in color.
    ar=rng.uniform(-1,1,(sy,sx))
    xx,yy=np.meshgrid(np.arange(n)*sx/n,np.arange(n)*sy/n)
    X=xx.astype(int);Y=yy.astype(int);u=xx-X;v=yy-Y
    u*=u*(3-2*u);v*=v*(3-2*v)
    return (ar[Y%sy,X%sx]*(1-u)+ar[Y%sy,(X+1)%sx]*u)*(1-v)+(ar[(Y+1)%sy,X%sx]*(1-u)+ar[(Y+1)%sy,(X+1)%sx]*u)*v
def make(kind,n=512):
    seed=sum(i*ord(c) for i,c in enumerate(kind,11));rng=np.random.default_rng(seed)
    y,x=np.indices((n,n));u=x/n;v=y/n;noise=rng.normal(0,1,(n,n));l=field(n,9,9,rng)
    height=.1*noise;metal=0;ao=np.ones_like(u)*254
    if kind=='HoneyOak':
        w=8*field(n,4,8,rng)+3*field(n,3,17,rng)
        g=np.sin(2*np.pi*(v*29+.14*w+0.14*np.sin(2*np.pi*(2*u+.28*l)))) 
        late=np.clip((g-.66)*3.2,0,1)
        pores=(rng.random((n,n))>.979).astype(float);pores=np.maximum.reduce([np.roll(pores,i,axis=1)*(1-.18*abs(i)) for i in range(-4,5)])
        rgb=np.array([178,137,81])+(-12*late-10*pores+5*l+4*field(n,3,50,rng)+noise*1.5)[:,:,None]*[1,.9,.72]
        height=.48*late+.46*pores+.10*noise;rough=72+late*14+pores*19;tile=1.
    elif kind=='Ceramic':
        # Four tile repeats in 1.22 m with occasional indigo diamond at a grid crossing.
        xx=u*4;yy=v*4;fx=(xx+.5)%1-.5;fy=(yy+.5)%1-.5;dist=np.minimum(abs(fx),abs(fy))
        edge=np.clip((.012-dist)*70,0,1);bev=np.clip((.024-dist)*35,0,1)
        du=(u+.5)%1-.5;dv=(v+.5)%1-.5;dn=np.abs(du*4)+np.abs(dv*4);dia=dn<.215
        edge=np.where(dia,0,edge);edge=np.maximum(edge,np.clip((.012-abs(dn-.215))*80,0,1))
        ceramic=np.array([195,193,186])+5*l[:,:,None]+3.3*noise[:,:,None]
        blue=np.array([58,77,114])+3*l[:,:,None]+2*noise[:,:,None]
        body=np.where(dia[:,:,None],blue,ceramic)
        rgb=body*(1-edge[:,:,None])+np.array([104,105,101])*edge[:,:,None]
        height=-3.6*edge-1.6*bev+.09*noise;rough=98+edge*68+12*l
        ao-=edge*13;tile=1.22
    elif kind in ('Vinyl','Acoustic','Rubber','Laminate','Steel','BackTile','Stucco','OakEdge'):
        if kind=='Vinyl':
            pebble=.7*field(n,102,105,rng)+.45*field(n,151,131,rng)
            rgb=np.repeat((239+4*pebble+1.6*noise)[:,:,None],3,2);height=.65*pebble+.12*noise;rough=97+pebble*17;tile=.22
        if kind=='Acoustic':
            dots=(rng.random((n,n))>.975).astype(float)
            dots=np.maximum(dots,np.roll(dots,1,axis=0)*.62)
            rgb=np.array([212,211,202])+(-36*dots+4*l+noise*2)[:,:,None]
            height=-1.05*dots+.17*noise;rough=196+dots*14;tile=.61
        if kind=='Rubber':
            rib=.5+.5*np.cos(2*np.pi*(u*46+.055*np.sin(2*np.pi*v*4)))
            rgb=np.array([57,52,48])+(9*rib+1.9*noise)[:,:,None]
            height=1.4*rib+.14*noise;rough=176+4*noise;tile=.49
        if kind=='Laminate':
            rgb=np.array([205,195,173])+(4*l+3*noise)[:,:,None]
            height=.14*noise;rough=91+4*noise;tile=.48
        if kind=='Steel':
            brush=field(n,3,180,rng);rgb=np.array([172,169,159])+(8*brush+1.5*noise)[:,:,None]
            height=.3*brush+.09*noise;rough=103+24*brush;metal=208;tile=.49
        if kind=='BackTile':
            edge=np.minimum(abs(((u*8+.5)%1)-.5),abs(((v*8+.5)%1)-.5))
            grout=np.clip((.021-edge)*38,0,1);rgb=np.array([217,211,189])+(-44*grout+3*l+noise)[:,:,None]
            height=-2.2*grout+.05*noise;rough=71+grout*86;ao-=grout*12;tile=1.22
        if kind=='Stucco':
            grain=.72*field(n,116,94,rng)+.28*noise
            rgb=np.repeat((246+2*grain)[:,:,None],3,2);height=.62*grain;rough=181+grain*12;tile=.48
        if kind=='OakEdge':
            rgb=np.array([151,107,58])+(4*l+3*noise+3*field(n,5,45,rng))[:,:,None];height=.14*noise;rough=97+3*noise;tile=.56
    else: raise KeyError(kind)
    pre='LPD_'+kind
    png(tex/(pre+'_Color.png'),rgb)
    dx=(np.roll(height,-1,1)-np.roll(height,1,1))*.19;dy=(np.roll(height,-1,0)-np.roll(height,1,0))*.19
    norm=np.stack((-dx,dy,np.ones_like(u)),axis=-1);norm/=np.linalg.norm(norm,axis=-1)[:,:,None]
    png(tex/(pre+'_Normal.png'),127.5+127.5*norm)
    png(tex/(pre+'_Mask.png'),np.stack([np.ones_like(u)*metal,ao,np.zeros_like(u),255-rough],axis=-1))
    return tile
if __name__=='__main__':
    for s in ('HoneyOak','OakEdge','Ceramic','Vinyl','Acoustic','Rubber','Laminate','Steel','BackTile','Stucco'): make(s)
    print('10 original PBR sets generated')
