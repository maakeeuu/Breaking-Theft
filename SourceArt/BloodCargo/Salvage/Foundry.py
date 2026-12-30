"""Author the South Valley trim atlas. Python 3 + numpy and Pillow.
Sun-baked vehicle paint over cut steel. Warm gravel #A68A69, iron #53423B,
charcoal #332F31, oxide #7F4229, chalk #DBD3BF, signal orange #DA5A1D.
Long hard-light shadows are supplied by the existing Albuquerque sky.
"""
from pathlib import Path
import numpy as np
from PIL import Image,ImageDraw,ImageFont
root=Path(__file__).resolve().parents[3]
out=root/'Albuquerque/Assets/Art/BloodCargo/Salvage'
out.mkdir(parents=True,exist_ok=True)
rng=np.random.default_rng(9071)
T=512
colours='ad3021 305784 ddd7c6 517476 5d6561 9d845a 302d32 733735 b3b4af 3a6c85 686158 b9b7ac 51443c 2b292a 333033 26343a 716052 dc5f21 d8a13f ab1f16 ddd7ba 7c4128 9d5a39 966e46 96806a 66663c a6995c 221f1c d69a33 f3deb1 f3cc4a dfcba6'.split()
y,x=np.mgrid[0:T,0:T].astype(np.float32)/T
def n(u,v=None):
 return np.asarray(Image.fromarray(rng.normal(0,1,(v or u,u)).astype('f')).resize((T,T),Image.Resampling.BICUBIC))
def clip(v):return np.clip(v,0,1)
def mix(a,b,x):return a+(b-a)*x[:,:,None]
def label(i,a):
 img=Image.new("RGB",(512,512),a)
 d=ImageDraw.Draw(img)
 def line(text,top,h,col,thick=True):
  font=ImageFont.truetype('C:/Windows/Fonts/'+('impact.ttf' if thick else 'arialbd.ttf'),150)
  l,t,r,b=font.getbbox(text)
  stamp=Image.new('L',(r-l+3,b-t+4))
  ImageDraw.Draw(stamp).text((-l,-t),text,font=font,fill=255)
  img.paste(col,(34,top,478,top+h),stamp.resize((444,h),Image.Resampling.LANCZOS))
 if i==28:
  for j in range(-10,10):d.polygon([(j*120-236,0),(j*120-176,0),(j*120+60,T),(j*120,T)],(35,32,28))
 if i==29:
  d.rectangle((15,18,497,494),outline='#212f30',width=11)
  d.rectangle((34,44,478,232),fill='#273739')
  line('SOUTH VALLEY',59,158,'#f3debc')
  line('AUTO SALVAGE',248,161,'#a33923')
  line('USED PARTS    /    RECICLAJE    /    555-0173',429,40,'#283331',False)
 if i==30:
  d.rounded_rectangle((13,13,499,499),radius=33,outline='#792923',width=8)
  line('LAND OF ENCHANTMENT',35,57,'#963220',False)
  line('KJT  87P',125,246,'#712c1e')
  line('NEW MEXICO',399,73,'#963220',False)
 if i==31:
  d.rectangle((18,20,494,492),outline='#312e29',width=7)
  d.rectangle((31,35,481,184),fill='#a53322')
  line('DANGER',47,124,'#eedfbe')
  line('KEEP OUT',202,124,'#292827')
  line('EMPLOYEES ONLY',346,67,'#292827')
  line('NO TRESPASSING',432,32,'#332f2c',False)
 return np.asarray(img,dtype=np.float32)
base=Image.new("RGB",(4096,2048)); mask=Image.new("RGBA",base.size); normal=Image.new("RGB",base.size)
for i,c in enumerate(colours):
 swatch=tuple(bytes.fromhex(c))
 a=label(i,swatch)
 large=n(4)*.52+n(11)*.41+n(28)*.2
 pits=n(52)*.44+n(130)*.22
 grain=n(512)
 streak=n(115,6)*.44+n(32,3)*.51+n(300,14)*.09
 crack=Image.new("L",(T,T)); pen=ImageDraw.Draw(crack)
 for j in range(78):
  p=rng.integers(10,T-10,2); size=rng.uniform(2,89)
  pen.line([tuple(p),tuple(p+(size,rng.uniform(-7,7)))],fill=int(rng.uniform(75,255)),width=int(rng.choice([1,1,1,2])))
 scratches=np.array(crack).astype('f')/255
 e=np.minimum(np.minimum(x,1-x),np.minimum(y,1-y))
 edge=clip((.096-e)*11)
 wear=large+.43*pits+.19*grain+.21*streak+edge*.72+.34*y**4
 aged=i in (*range(10),17,18,28,29,30,31)
 rusty=i in (10,12,21,22)
 bright=i in (11,15,19,20)
 old=.7 if i in (0,1,3,5,8,17,28) else .97
 if i>=29:old=1.38
 if rusty:old=.57 if i in (10,12) else -.52
 chip=clip((wear-old)*5) if aged or rusty else np.zeros_like(y)
 scale=1+large*.09+pits*.08+grain*.046+streak*.073
 if aged:scale-=.135*y**3+.07*edge
 if i in (14,16):scale+=n(100,300)*.027
 if i==23: scale+=n(3,256)*.13+n(4,44)*.12
 if i in (24,25,26):scale+=pits*.29+grain*.08+large*.16
 a=a*scale[:,:,None]
 oxidation=np.stack((125+large*21,66+pits*31,39+pits*14),axis=-1)*(1+grain[:,:,None]*.148)
 if i in (10,12):oxidation*=.77
 a=mix(a,oxidation,chip)
 if aged or rusty:
  a=mix(a,np.array([211,201,180]),clip((wear-old+.076)*11)*(1-chip)*.38+scratches*.51)
  a=mix(a,np.array([179,143,104]),clip(y**6*.23+grain*.025))
 if i in (19,20):
  a*=((.85+.11*np.sin(x*171)+.09*np.sin(y*125))*(1-.38*edge))[:,:,None]
 metallic=.65 if i in (10,11,12) else .15 if aged else .02
 smooth=.56 if bright else .36 if aged else .26 if rusty else .18
 height=(.12*pits+.066*grain+.021*streak)-chip*.88-.29*scratches
 if i>=24 and i<27:height+=pits*.56
 if i==23:height+=n(5,128)*.19
 if bright:height*=.14
 vy,vx=np.gradient(height)
 vec=np.stack([-vx,vy,np.ones_like(vx)],axis=-1)
 vec/=np.linalg.norm(vec,axis=-1,keepdims=True)
 m=np.stack([metallic*(1-chip*.79),clip(.95+height*.09),np.zeros_like(x),clip(smooth+large*.045+grain*.018-chip*.16)],axis=-1)
 for target,data in [(base,a),(mask,m*255),(normal,127.5+127.5*vec)]:
  target.paste(Image.fromarray(np.clip(data,0,255).astype('uint8')),((i%8)*T,i//8*T))
base.save(out/'SalvagePaint.jpg',quality=94,subsampling=0)
normal.save(out/'SalvagePaint_Normal.png',compress_level=4)
mask.save(out/'SalvagePaint_Mask.png',compress_level=4)
