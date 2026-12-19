from PIL import Image,ImageDraw,ImageFilter
import numpy as np, random, math
from scipy.ndimage import gaussian_filter
from pathlib import Path
out=Path(__file__).resolve().parents[1]/'Albuquerque/Assets/Art'
random.seed(624); r=np.random.default_rng(16)
n=1024
Y,X=np.mgrid[:n,:n].astype('f')/n
def noise(w,h=None):
 t=r.normal(size=(h or w,w)).astype('f')
 return np.array(Image.fromarray(t).resize((n,n),Image.Resampling.BICUBIC))
def save(name,c,h=None,strength=1):
 a=np.uint8(np.clip(c,0,255))
 Image.fromarray(a).save(out/(name+'.jpg'),quality=94,subsampling=0)
 if h is None:return
 dx,dy=(np.roll(h,1,k)-np.roll(h,-1,k) for k in (1,0))
 v=np.dstack((dx,-dy,np.ones_like(h)/strength))
 Image.fromarray(np.uint8(127.5+127*v/np.linalg.norm(v,axis=2,keepdims=True))).save(out/(name+'_Normal.jpg'),quality=94,subsampling=0)
def tone(col,a):return np.array(col,dtype='f')*(1+a[:,:,None])
a=noise(1024)*.045+noise(60)*.015+noise(180)*.024+noise(5)*.021
save('Plaster',tone([222,206,171],a),a,1.3)
a=noise(512)*.094+noise(1024)*.075+noise(10)*.04+noise(66)*.026
save('Carpet',tone([175,144,116],a),a,1.6)
a=noise(4)*.089+noise(64)*.07+noise(172)*.069+noise(1024)*.13+noise(490)*.105
save('Brick',tone([172,118,91],a),a,.96)
phase=X+.013*noise(4,2)+.002*noise(19,5)+.004*noise(8,3)
g=.083*noise(72,4)+.034*noise(768,8)+.068*noise(265,16)+.07*noise(640,56)
g+=.049*np.sin(phase*403)+.039*np.sin(phase*726)+.041*noise(1024)+.066*noise(8,2)-.078*(np.sin(phase*280)>.85)
save('Pecan',tone([174,111,65],g),g,.49)
a=noise(6)*.08+noise(258)*.035+noise(23)*.055+noise(1024)*.065
save('Stone',tone([166,146,119],a),a,.92)
fabric=noise(1024)*.055+.045*np.sin(2000*X)+.04*np.sin(1940*Y)
def lines(t):
 return .62*((t%1)<.34)+.45*(abs(t%1-.56)<.064)+.18*(abs(t%1-.8)<.03)
save('Plaid',tone([200,146,73],fabric-(lines(X*4)+lines(Y*4))*.57),fabric,.74)
save('Linen',tone([249,226,180],fabric+noise(400,4)*.044),fabric,1)
a=noise(1024)*.05
weave=(np.cos(X*201)*np.cos(Y*201))**2
save('Cane',tone([217,158,78],a-.6*weave),a-weave,.8)
im=Image.new('RGB',(1024,1024),'#945036');d=ImageDraw.Draw(im)
def dia(x,y,s,c):
 d.polygon([(x-s,y),(x,y-s),(x+s,y),(x,y+s)],c)
for i,c in zip([12,23,66,79,105,114],['#6d4032','#cd9e65','#6e382e','#dfc492','#503f31','#a1714c']):
 d.rectangle((i,i,1023-i,1023-i),c)
for i in range(50,1024,84):
 for a,b in [(i,46),(i,978),(46,i),(978,i)]:
  dia(a,b,24,'#7d3b2b');dia(a,b,10,'#4e4c3b')
for i in range(0,4):
 for j in range(0,5):
  x=215+i*198;y=192+j*160
  for s,c in zip([90,72,48,30,12],['#513e32','#c38e58','#dcb887','#814032','#dfbd88'] if (i+j)%2 else ['#804332','#d2a56d','#4c5645','#bb8253','#e1b979']):dia(x,y,s,c)
a=noise(480)*.073+noise(35)*.044+fabric*.85+noise(75,300)*.088
save('Gallup',np.array(im)*(1+a[:,:,None]),a,.95)
# Late light on foliage behind translucent curtains
b=noise(3)*.07+noise(7)*.084+noise(18)*.048+noise(50)*.045
b-=np.clip(noise(5)*.5+noise(35)*.15+noise(85)*.12+Y*.8-.42,0,.62)
save('Sheer',tone([249,239,207],b+.058*np.cos(X*118)+fabric*.3))
# Small landscape paintings
for z in range(3):
 im=Image.new('RGB',(1024,720),'#e3bf86');d=ImageDraw.Draw(im)
 for j in range(430):
  t=j/430; d.line((0,j,1024,j),tuple(int(a*(1-t)+v*t) for a,v in zip([78,126,133],[249,208,156])))
 d.ellipse((680,180,789,289),'#f8e2a8')
 for j,col in enumerate(['#867a86','#9c7060','#944a2d','#ba7649','#654434','#343a2a']):
  a=np.interp(np.arange(1024),np.linspace(0,1023,16),r.normal(size=16))*33+np.interp(np.arange(1024),np.linspace(0,1023,174),r.normal(size=174))*3
  pts=[(x,int(332+j*59+a[x])) for x in range(1024)]
  d.polygon(pts+[(1024,720),(0,720)],col)
 for i in range(13):
  x=random.randint(0,1024);y=random.randint(530,720)
  for j in range(15):d.line((x,y,x+random.randint(-47,47),y-random.randint(7,70)),random.choice(['#383026','#403728','#5c552e']),4)
 save('Mesa'+str(z),np.array(im)*(1+noise(510)[:720,:,None]*.087))


