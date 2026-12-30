"""Retail print sheet. Run with CPython 3, Pillow & numpy before store.py."""
from PIL import Image,ImageDraw,ImageFont
from pathlib import Path
import math, numpy as np
root=Path(__file__).resolve().parents[3]
art=root/'Albuquerque/Assets/Art/BloodCargo/Sports'
art.mkdir(exist_ok=True,parents=True)
W,H=1024,512
sheet=Image.new("RGB",(W*2,H*4))
white='#f9efd6'
yellow='#ffbd40'
ink='#112930'
orange='#ce3817'
teal='#146353'
def canvas(c):
    global im,d
    im=Image.new("RGB",(W,H),c)
    d=ImageDraw.Draw(im)
def stamp(n):
    sheet.paste(im,(n%2*W,n//2*H))
def label(txt,x,y,w,h,fill=white,font='impact'):
    f=ImageFont.truetype('C:/Windows/Fonts/'+font+'.ttf',230)
    m=Image.new("L",(5000,350))
    ImageDraw.Draw(m).text((1,1),txt,font=f,anchor='lt',fill=255)
    m=m.crop(m.getbbox()).resize((w,h),Image.Resampling.LANCZOS)
    im.paste(fill,(x,y,x+w,y+h),m)
def lines(y,c):
    for j in range(3): d.rectangle((0,y+j*17,W,y+j*17+10),c)
def ball(cx,cy,r):
    d.ellipse((cx-r,cy-r,cx+r,cy+r),fill=white,outline=ink,width=6)
    for s in (-1,1):
        for i in range(-9,10):
            a=i*.102
            x=cx+s*r*(1.46-math.cos(a))
            y=cy+r*math.sin(a)
            d.line((x,y,x+s*r*math.sin(a+.1)*.12,y+r*math.cos(a+.1)*.12),ink,2)
            v=s*r*.047*math.cos(a)
            u=r*.047*math.sin(a)
            d.line((x-v,y+u,x+v,y-u),orange,5)
canvas(teal)
for k,c in enumerate((orange,yellow,ink)):
    d.polygon([(0,395-k*36),(1024,40-k*36),(1024,512),(0,512)],fill=c)
label('GOOD SPORT',35,54,596,172)
label('DICK',36,246,430,200,yellow)
ball(810,245,185)
label('ALBUQUERQUE   /   NEW MEXICO',618,456,375,26,white,'arialbd')
stamp(0)
canvas(ink)
lines(335,teal)
label('BASEBALL',36,65,674,195)
label('BATS    /    BALLS    /    FIELD GEAR',45,273,610,33,yellow,'arialbd')
ball(857,181,137)
label('DIAMOND COLLECTION      +      PRO SHOP      +      505',42,407,930,56,white,'ARIALNB')
stamp(1)
canvas('#e3d6af')
for i in range(18):
    a=math.pi*2*i/18
    d.polygon([(715,260)]+[(715+1300*math.cos(a+v),260+1300*math.sin(a+v)) for v in (0,.18)],'#d6c39a')
d.ellipse((508,42,926,460),orange)
for p in [(718,42,718,460),(508,251,926,251)]:
    d.line(p,ink,14)
for x in [282,895]:
    d.ellipse((x,30,x+255,472),outline=ink,width=13)
d.ellipse((508,42,926,460),outline=ink,width=12)
label('HIT THE',24,53,385,132,ink)
label('COURT.',24,195,420,188,ink)
label('NEW SEASON    /    25% OFF',28,423,425,42,orange,'arialbd')
stamp(2)
canvas(orange)
lines(380,yellow)
label('CHECKOUT',33,40,955,246)
label('PAY HERE    /    CARD OR CASH',40,307,938,49,white,'arialbd')
stamp(3)
canvas(ink)
d.rectangle((0,0,1023,99),teal)
label('GSD  /  SELF CHECKOUT',31,21,603,52)
label('01',909,21,80,54,yellow)
label('ASH BAT    -    33 IN.',41,160,526,50,white,'ARIALNB')
label('$25.00',734,160,250,51,white,'ARIALNB')
d.line((40,258,984,258),white,3)
label('TOTAL',39,299,211,55)
label('$25.00',666,297,318,64,yellow)
d.rectangle((25,405,995,489),teal)
label('TAP CARD TO PAY',301,424,426,45,white,'arialbd')
stamp(4)
canvas(white)
d.rectangle((0,0,1023,104),orange)
label('HARDWOOD   /   33"',30,20,788,64)
label('$25.00',28,164,535,255,ink)
label('GSD',693,150,279,109,teal)
for i in range(0,304,6):
    d.rectangle((680+i,320,680+i+(i%21)//5,434),ink)
label('0  502938  81237',682,442,307,26,ink,'arialbd')
stamp(5)
canvas(teal)
for j in range(4):
    for k in range(2):
        x=k*512
        y=j*128
        c=[ink,teal,orange,ink,teal,ink,orange,ink][j*2+k]
        txt=['RUNNING','TEAMWEAR','BOXING','TRAINING','FOOTWEAR','BALLS','OPEN 24H','BASEBALL'][j*2+k]
        d.rectangle((x,y,x+511,y+127),c)
        d.polygon([(x,y),(x+50,y),(x,y+128)],yellow)
        label(txt,x+65,y+21,414,86)
stamp(6)
canvas(white)
for i,c in enumerate((orange,ink,teal,'#ab251c','#e58b19','#2c4c76','#506e35','#773325')):
    x=i%4*256
    y=i//4*256
    d.rectangle((x,y,x+255,y+255),c)
    for q in range(3): d.polygon([(x+20+q*72,y+12),(x+77+q*72,y+12),(x+55+q*72,y+53),(x+q*72,y+53)],yellow)
    label(['FLUX','LIFT','GSD','ACE','505','FLEX','VTR','VOLT'][i],x+16,y+78,222,107)
    label('PRO   //   SERIES',x+16,y+212,222,25,white,'ARIALNB')
stamp(7)
a=np.array(sheet).astype(np.int16)
a=np.clip(a+np.random.default_rng(413).normal(0,1.8,a.shape[:2])[:,:,None],0,255).astype('uint8')
Image.fromarray(a).save(art/'LeaguePrint.png')
