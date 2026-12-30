"""Wear layer for the yard. R is linear HDRP detail albedo, GBA are neutral."""
from pathlib import Path
import numpy as np
from PIL import Image,ImageDraw,ImageFilter
import random,math
from math import sin,cos,pi
out=Path(__file__).resolve().parents[3]/'Albuquerque/Assets/Art/BloodCargo/Salvage'
N=4096
rng=random.Random(632);U=rng.uniform
def xy(p):return (round((.5+p[0]/210)*N),round((.5-p[1]/170)*N))
def noise(n):
 return np.array(Image.fromarray(np.random.default_rng(n).normal(0,1,(n,n)).astype('f')).resize((N,N),Image.Resampling.BICUBIC))
wear=Image.new("L",(N,N),128)
d=ImageDraw.Draw(wear)
for i in range(310):
 px=U(-98,98);py=U(-81,81);w=U(.12,2.1)
 for j in range(11):
  x=px+U(-.84,.84)*w;y=py+U(-.691,.691)*w;r=U(.11,.59)*w
  d.ellipse((xy((x-r,y+r*.81)),xy((x+r,y-r*.81))),rng.randint(57,114))
def passover(path):
 axle=U(.717,1.14);tread=U(.19,.317)
 for k in (-1,1):
  a=[]
  for j,(x,y) in enumerate(path):
   x0,y0=path[max(0,j-1)];x1,y1=path[min(len(path)-1,j+1)]
   t=math.atan2(y1-y0,x1-x0)+pi*.5
   a.append(xy((x+cos(t)*k*axle,y+sin(t)*k*axle)))
  v=rng.randint(71,106)
  d.line(a,v,width=round(tread*N/181),joint='curve')
  d.line(a,v+14,width=1)
for x in [0,-15,14,40,-43,73,-80]:
 for j in range(3):
  b=x+U(-1.5,1.5);l=U(-1,1);a=U(.096,.124);t=U(-pi,pi)
  passover([(b+l*cos(t+y*a),y) for y in range(-85 if x==0 else -66, -22 if x==0 else 67)])
for y in [-54,-26,11,45,65]:
 for j in range(4):
  b=y+U(-1.52,1.52);l=U(-1,1);a=U(.067,.181);t=U(-pi,pi)
  passover([(x,b+l*cos(t+x*a)) for x in range(-88,89)])
for x,y in [(0,-63),(0,-41),(0,-39),(0,-34),(0,-52),(0,-76),(1,-32),(13,6),(15,22),(49,47),(-45,46),(-43,-31),(-21,9),(-81,-44),(79,-42)]:
 for j in range(3):
  k=rng.choice([-1,1]);r=U(7,13);offset=U(-2,2);length=rng.randint(11,37)
  passover([(x+offset+k*r*(1-cos(i*.063)),y+r*sin(i*.063)) for i in range(length)])
# Crawler shoes left in the dust around the excavator.
for y in (-2.022,2.022):
 for i in range(109):
  a=i*.347;angle=.592-a*.037
  x=23-27*(sin(.592)-sin(angle))+cos(angle+pi*.5)*y
  z=18+27*(cos(.592)-cos(angle))+sin(angle+pi*.5)*y
  d.line([xy((x-cos(angle+pi*.5)*.57,z-sin(angle+pi*.5)*.57)),xy((x+cos(angle+pi*.5)*.57,z+sin(angle+pi*.5)*.57))],rng.randint(89,111),width=4)
field=np.array(wear.filter(ImageFilter.GaussianBlur(1.25)),dtype=np.float32)*.63+np.array(wear.filter(ImageFilter.GaussianBlur(8.8)),dtype=np.float32)*.37
for n,w in [(16,5.6),(59,5.2),(179,3.8),(925,3.8),(3450,2.6)]:field+=noise(n)*w
neutral=Image.new('L',(N,N),128)
Image.merge('RGBA',(Image.fromarray(np.clip(field,0,255).astype('uint8')),neutral,neutral,neutral)).save(out/'YardWear_Mask.png',compress_level=4)
