"""Tileable mineral finishes. Unity HDRP mask = metal, cavity, detail, smoothness."""
from pathlib import Path
import numpy as np
from PIL import Image
out=Path(__file__).resolve().parents[2]/'Albuquerque/Assets/Art/SolMesa/Textures'
out.mkdir(parents=True,exist_ok=True)
rng=np.random.default_rng(745)
s=512
y,x=np.indices((s,s))
def field(n):
    k=np.fft.fftfreq(s)
    f=np.exp(-((k[None,:]**2+k[:,None]**2)*(s/n)**2))
    arr=np.fft.ifft2(f*np.fft.fft2(rng.normal(size=(s,s)))).real
    return arr/np.std(arr)
def save(file,arr):
    Image.fromarray(np.uint8(arr.clip(0,255))).save(out/('SM_'+file+'.png'))
def tiles(name,color,relief,smooth):
    grain=field(370)
    broad=field(5)
    patch=field(29)
    h=grain*.36+field(168)*.39+field(78)*.19+patch*.12
    stain=.86*grain+.63*field(147)+.5*patch+.56*broad
    rgb=np.broadcast_to(color,(s,s,3)).copy().astype(float)
    if name=='Brick':
        row=y//32
        a=(x+32*row)%64
        b=y%32
        edge=np.minimum(np.minimum(a,64-a),np.minimum(b,32-b))+.33*grain
        mortar=np.clip((3.2-edge)*.83,0,1)
        tint=rng.normal(size=(16,8))[row,((x+32*row)//64)%8]
        rgb+=tint[:,:,None]*[13,10,7]
        rgb+=mortar[:,:,None]*([189,169,138]-rgb)
        h+=-2.8*mortar+.4*tint
    if name=='Asphalt':
        chips=np.maximum(0,grain-1.42)
        stain+=chips*2.7
        stain-=np.maximum(.3,-patch-broad*.83)*.55
    if name=='Concrete':
        h-=np.maximum(0,grain-1.75)*2
        stain+=np.minimum(0,patch+1.15)*1.6
    rgb+=stain[:,:,None]*(8.7 if name=='Asphalt' else 6)
    save(name,rgb)
    dx,dy=[(np.roll(h,1,k)-np.roll(h,-1,k))*relief for k in (1,0)]
    normal=np.stack([dx,-dy,np.ones_like(h)],axis=2)
    normal/=np.linalg.norm(normal,axis=2)[:,:,None]
    save(name+'_N',127.5+127.5*normal)
    mask=np.stack([np.zeros_like(h),255+np.minimum(h,0)*16,np.full_like(h,255),smooth+stain*5],axis=2)
    save(name+'_Mask',mask)
tiles('Concrete',[163,156,144],.17,71)
tiles('Brick',[160,86,59],.30,49)
tiles('Asphalt',[73,70,69],.31,55)
tiles('Stucco',[223,201,163],.20,52)

# Fine baked enamel, moulded rubber and brushed steel on the forecourt.
# Keep the measured palette in sRGB and surface data in the linear mask.
for name,tint,metal,gloss in [
    ('Teal',[18,102,102],26,141),('Dark',[39,46,50],11,103),
    ('Steel',[158,162,165],186,168),('Amber',[255,174,37],14,139),
    ('Ivory',[242,231,203],10,132)]:
    dust=field(8)
    noise=field(312)
    line=field(90) if name!='Steel' else np.broadcast_to(rng.normal(size=(s,1)),(s,s))
    wear=np.maximum(0,dust-1.08)
    shade=noise*2.7+line*(5 if name=='Steel' else 1.7)-wear*11
    save(name,tint+shade[:,:,None])
    save(name+'_Mask',np.stack([noise*2+metal,255-wear*9,np.full_like(noise,255),gloss+line*7+noise*5-wear*35],axis=2))
