"""Recreate original plate artwork and seamless vinyl micro-normal. Requires Pillow & numpy."""
from PIL import Image,ImageDraw,ImageFont
import numpy as np
from pathlib import Path
p=Path(__file__).parent/"Textures";p.mkdir(exist_ok=True)
W,H=768,384
a=np.zeros((H,W,3),np.uint8);rng=np.random.default_rng(42)
for y in range(H):
 t=y/(H-1);c=np.array([229,206,143])*(1-t)+np.array([198,118,69])*t
 a[y,:,:]=np.clip(c+rng.normal(0,1.3,(W,1)),0,255)
im=Image.fromarray(a,'RGB');d=ImageDraw.Draw(im)
d.rounded_rectangle((10,10,W-11,H-11),24,outline=(101,54,38),width=7)
d.rounded_rectangle((19,19,W-20,H-20),18,outline=(239,214,171),width=3)
def font(fn,size):return ImageFont.truetype(str(Path(r"C:\Windows\Fonts")/fn),size)
def centered(t,y,f,fill):
 b=d.textbbox((0,0),t,font=f);d.text(((W-b[2]+b[0])/2,y),t,font=f,fill=fill)
ink=(130,56,41)
centered("KFM975",88,font("arialbd.ttf",167),ink)
centered("Land of Enchantment",254,font("arial.ttf",29),ink)
centered("NEW MEXICO USA",294,font("arialbd.ttf",32),(245,214,143))
cx,cy=69,60;d.ellipse((cx-13,cy-13,cx+13,cy+13),outline=ink,width=4)
for dx,dy in [(1,0),(-1,0),(0,1),(0,-1)]:
 for i in [-6,-2,2,6]:
  d.line((cx+dx*14-dy*i,cy+dy*14+dx*i,cx+dx*26-dy*i,cy+dy*26+dx*i),fill=ink,width=3)
d.rounded_rectangle((W-120,H-96,W-25,H-25),6,fill=(229,225,199),outline=(93,79,66),width=2)
d.text((W-111,H-87),"1 MAY",font=font("arialbd.ttf",17),fill=(43,42,38))
d.text((W-111,H-65),"NM 09",font=font("arial.ttf",15),fill=(43,42,38))
for x in [87,W-87]:
 d.ellipse((x-8,20,x+8,36),fill=(65,61,55));d.ellipse((x-4,24,x+4,32),fill=(150,148,142))
im.save(p/'Plate.png')
rng=np.random.default_rng(1981);n=512;noise=rng.normal(0,1,(n,n));h=noise*.20
for k in (1,2,3):h+=.16*(np.roll(noise,k,axis=0)+np.roll(noise,-k,axis=0)+np.roll(noise,k,axis=1)+np.roll(noise,-k,axis=1))/(4*k)
h=np.tanh(h*1.6);dx=(np.roll(h,-1,1)-np.roll(h,1,1))*.18;dy=(np.roll(h,-1,0)-np.roll(h,1,0))*.18
nr=np.stack([-dx,-dy,np.ones_like(h)],axis=-1);nr/=np.linalg.norm(nr,axis=-1,keepdims=True)
Image.fromarray(np.uint8(np.clip((nr*.5+.5)*255,0,255)),'RGB').save(p/'VinylNormal.png')
print("JEC textures ready")
