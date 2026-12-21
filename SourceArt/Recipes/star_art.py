"""Original print and LCD artwork for the Star. Python 3, Pillow, NumPy.
The markings follow the owner's front, rear and in-hand references. No photos needed.
"""
from pathlib import Path
from math import sin, cos, pi
import sys
import numpy as np
from PIL import Image, ImageDraw, ImageFont

root=Path(__file__).resolve().parents[2]
nm=root/'Albuquerque/Assets/Interface/Resources/NM'
proof=root.parent/'work/star'
proof.mkdir(exist_ok=True,parents=True)
fonts=Path('C:/Windows/Fonts')
pearl='#f6f5f2'

def facefont(n,style='arial'):
    return ImageFont.truetype(str(fonts/(style+'.ttf')),n)

# The Bezier paths use local coordinates. Triples of control, control, end.
class Pen:
    def __init__(self,img,x,y,k,mirror=False):
        self.d=ImageDraw.Draw(img)
        self.x=x;self.y=y;self.s=k;self.u=-k if mirror else k
    def at(self,x,y):
        return round(self.x+self.u*x),round(self.y+self.s*y)
    def oval(self,x,y,a,b,c,edge=None,w=0):
        self.d.ellipse([self.at(x-a,y-b),self.at(x+a,y+b)],c,edge,max(1,round(w*self.s)))
    def path(self,p,c,w=0,fill=None):
        x,y=p[:2];points=[self.at(x,y)]
        assert (len(p)-2)%6==0
        for i in range(2,len(p),6):
            a,b,e,f,g,h=p[i:i+6]
            for j in range(1,17):
                t=j/16;r=1-t
                points.append(self.at(r**3*x+3*r*r*t*a+3*r*t*t*e+t**3*g,
                                      r**3*y+3*r*r*t*b+3*r*t*t*f+t**3*h))
            x,y=g,h
        if fill:self.d.polygon(points,fill)
        if w:
            n=max(1,round(w*self.s))
            self.d.line(points,c,n,joint='curve')
            for x,y in (points[0],points[-1]):
                r=n//2
                self.d.ellipse((x-r,y-r,x+r,y+r),c)

def kitty(im,x,y,k,pink='#ef8eb0',fur='#fffef9',line='#393137'):
    # Drawing centred at the eyes' midpoint, 250 units across without whiskers.
    p=Pen(im,x,y,k)
    def shape(points,fill,w=8):p.path(points,line,w,fill)
    shape([-72,-115,-93,-123,-111,-136,-118,-116,-124,-99,-118,-78,-115,-71,
           -128,-51,-132,-16,-124,8,-112,53,-65,73,0,73,
           68,73,115,53,124,10,131,-13,125,-52,113,-74,
           117,-98,115,-127,104,-133,95,-139,71,-127,60,-120,
           30,-126,-25,-126,-47,-114,-59,-107,-63,-110,-72,-115],fur,8.5)
    for s in (-1,1):
        p.oval(64*s,0,9,12,line)
        for a,b,c,d,h in [(109,-13,155,-15,-21),(112,9,145,15,9),(103,29,133,45,34)]:
            p.path([a*s,b,(a+11)*s,h,(c-9)*s,(d+h)/2,c*s,d],line,6.6)
    p.oval(0,20,14.4,10.6,'#ffcf37',line,4.2)
    shape([60,-81,35,-63,-9,-50,0,-94,4,-127,16,-156,38,-139,
           50,-131,59,-111,63,-94,80,-103,133,-118,128,-81,
           125,-52,115,-30,94,-49,76,-62,73,-73,60,-81],pink)
    p.oval(39,-91,12,12,pink,line,6)
    p.oval(87,-73,12,12,pink,line,6)
    p.oval(63,-83,24,24,pink,line,7.7)

def script(im,x,y,width,color):
    # Drawn lettering shared between display, earpiece and rear cover.
    p=Pen(im,x-width*.5,y-width*.12,width/220)
    def stroke(*v):p.path(v,color,3.55)
    stroke(6,5,4,19,4,35,7,48)
    stroke(28,2,27,17,26,32,28,47)
    stroke(1,30,9,27,25,26,32,29)
    stroke(34,39,45,37,48,25,40,28,28,31,32,56,52,43,
           65,34,65,2,57,3,46,3,51,59,68,43,
           81,30,79,2,74,3,64,5,68,57,85,42)
    stroke(94,28,84,25,79,43,89,46,101,49,105,24,94,28)
    stroke(112,6,111,19,111,33,113,48)
    stroke(108,20,117,-9,143,-4,128,14,123,20,117,25,111,28,119,24,130,38,137,46)
    stroke(139,28,136,51,146,49,151,41,155,33,153,15,154,14,
           151,23,149,62,168,41,171,32,170,15,170,14,166,35,166,57,185,42)
    stroke(149,24,160,23,168,24,176,24)
    stroke(186,28,181,49,194,54,205,39,208,34,209,29,209,28,
           209,44,220,63,208,64,195,66,196,55,212,54)
    p.oval(139,19,2.25,2.25,color)

def brand(im,cx,cy,width,ink):
    # Condensed pad print with deliberate tracking between the characters.
    d=ImageDraw.Draw(im)
    title='SOMSOUNG'
    font=facefont(round(width*.18),'arialnb')
    advance=width/len(title)
    for i,letter in enumerate(title):
        d.text((cx+(i-3.5)*advance,cy),letter,ink,font,anchor='mm')

def decals():
    # Physical plate and the HUD share a 650 x 1250 elevation.
    s=2
    for side in ('Front','Back'):
        im=Image.new('RGB',(650*s,1250*s),pearl)
        d=ImageDraw.Draw(im)
        if side=='Front':
            script(im,325*s,173*s,218*s,'#685f60')
            brand(im,325*s,1047*s,193*s,'#534f53')
            kitty(im,325*s,1150*s,.199*s,'#ed85a9',line='#4d4349')
        else:
            script(im,207*s,446*s,256*s,'#554c54')
            kitty(im,192*s,781*s,1.93*s,'#ec4990',pearl,'#514b53')
            brand(im,325*s,1050*s,257*s,'#615a5f')
            d.text((325*s,1120*s),'Sanrio', '#766872',facefont(30*s,'arialbi'),anchor='mm')
            d.text((325*s,1149*s),'© 1976, 2009 SANRIO CO., LTD.', '#897982',facefont(10*s,'arial'),anchor='mm')
        im.save(nm/('Star'+side+'.png'))


from star_menu import Art, S, WHITE, DARK, PINK, GOLD, icons, menu, px, point

def wallpaper():
    a=Art(480,800)
    y,x=np.ogrid[0:800*S,0:480*S]
    glow=np.exp(-((x/S-230)**2+(y/S-367)**2)/76500)
    tint=np.clip(glow+.058*np.cos((x-y)*.014/S),0,1)
    a.image.paste(Image.fromarray(np.stack([246+9*tint,146+74*tint,182+53*tint],axis=2).astype('uint8')))
    white='#fff8ff'
    # Symmetric filigree: crown, stems and scrolling leaves.
    for mirror in (False,True):
        p=Pen(a.image,240*S,0,S,mirror)
        def curl(*points,w=4.8):p.path(points,white,w)
        def leaf(*points):p.path(points,white,1,white)
        curl(0,141,3,179,41,194,71,179,92,168,91,134,74,140,68,143,69,150,76,151)
        curl(0,145,4,125,27,118,26,135,25,146,11,145,15,137)
        curl(48,180,69,188,119,189,102,165)
        leaf(43,182,68,180,63,151,47,158,37,162,43,173,51,172,46,175,42,176,35,177)
        curl(90,183,100,202,122,213,122,192,122,185,112,184,113,193)
        curl(75,359,206,370,175,220,90,221,42,221,22,268,53,272,73,276,75,247,60,254)
        curl(167,284,190,258,199,223,174,225,171,210,191,211,197,222,w=4)
        curl(192,244,218,263,189,330,172,310,160,296,181,292,178,301)
        curl(196,286,211,275,216,305,201,313,192,318,212,324,213,314)
        leaf(169,287,145,306,122,290,124,269,126,252,151,250,151,261,151,267,145,269,141,265,131,274,146,292,169,287)
        leaf(53,231,65,215,94,208,99,235,101,252,84,255,86,241,87,233,74,226,53,231)
        curl(125,381,187,361,197,397,181,406,168,413,165,397,173,397)
        curl(128,405,180,419,189,397,190,428,190,447,159,438,174,425)
        curl(130,426,205,472,159,581,81,581,15,581,18,520,48,533,64,541,45,556,44,545)
        curl(161,503,142,540,114,476,97,509,91,524,117,522,107,514)
        curl(104,572,135,537,112,518,93,538,85,553,110,555,102,547)
        leaf(170,473,151,456,131,488,128,463,127,448,148,446,144,458,157,460,164,463,170,473)
        leaf(76,580,80,560,51,546,63,540,74,535,86,550,76,580)
        curl(12,594,8,563,48,555,58,592,73,637,10,634,37,662)
        curl(55,614,76,633,92,598,73,598,66,599,68,605,73,606)
        curl(0,652,28,642,26,609,10,613,4,614,4,622,12,622)
        leaf(51,593,39,599,31,590,36,583,42,576,54,582,51,593)
    widget_paper=a.image.copy()
    kitty(a.image,*point(240,390),1.04*S,'#f49ab8',line='#523c48')
    script(a.image,*point(240,505),167*S,'#5e3a4d')
    return a.image,widget_paper

def label(a,x,y,txt,size,c=WHITE):
    font=facefont(px(size),'arialnb')
    for offset,ink in [(2,'#280f20'),(0,c)]:
        a.d.text(point(x,y+offset),txt,ink,font,anchor='mm')

def strips(in_menu):
    top=Art(480,44)
    top.rect(0,0,480,44,0,('#592041','#2c1124') if in_menu else ('#f8aac3','#f69cba'))
    top.rect(376,3,100,37,4,'#291724','#472939')
    label(top,426,20,'17:04',32,'#f9fc7e')
    top.rect(311,6,56,30,4,'#f0fcff','#5b696b',2)
    top.rect(306,14,7,14,2,'#fff8ff','#63555d')
    for i in range(4):top.rect(317+12*i,10,9,22,1,('#bbe9ff','#3097d2','#166ca4'))
    top.poly([(273,16),(282,16),(295,5),(295,37),(282,26),(273,26)],('#fffe92','#ffe645'),'#805341',1.8)
    for i in range(4):top.rect(12+i*9,28-i*6,7,9+i*6,1,('#f8ffff','#64befc'),'#443b57',1.3)
    bottom=Art(480,104)
    for i,txt in enumerate(('Выбор','Домой','Назад') if in_menu else ('Клавиатура','Контакты','Меню')):
        x=i*160
        bottom.rect(x,0,160,104,0,('#703751','#482134','#36192b','#4a2639'),'#85546b',1.3)
        bottom.line([(x+2,1),(x+158,1)],'#e493b7',1)
        label(bottom,x+80,23,txt,29)
    if in_menu:
        bottom.line([(64,68),(77,81),(98,55)],WHITE,7)
        bottom.poly([(219,68),(240,51),(261,68),(255,68),(255,87),(244,87),(244,74),(236,74),(236,87),(225,87),(225,68)],WHITE)
        bottom.arc(392,56,25,27,270,465,WHITE,6)
        bottom.poly([(381,60),(398,48),(398,72)],WHITE)
    else:
        for i in range(4):
            u,v=i%2*20,i//2*20
            bottom.rect(61+u,51+v,18,18,1,WHITE)
            bottom.d.text(point(70+u,60+v),str(1+i),'#3f2a42',facefont(px(18),'arialnb'),anchor='mm')
            bottom.rect(382+u,51+v,17,17,4,('#ffffff','#ffdee8'))
        bottom.rect(224,51,33,38,5,WHITE)
        for v in [58,68,78]:bottom.rect(219,v,9,3,1,'#c7c7c7')
        bottom.line([(238,59),(234,61),(234,65),(242,78),(246,79),(250,76)],DARK,5)
    return top,bottom

def home(a,page):
    tab=Art(480,800)
    for i in range(3):
        tab.rect(202+30*i,666,14,14,1,'#ffffff' if i==page else '#ca7296','#603952',2)
    tab.rect(-41,472,76,161,22,('#4b3341','#261923','#603c50'),'#b06a83',2)
    tab.poly([(11,540),(23,552),(11,564)],WHITE)
    if page==0:
        tab.rect(-22,90,96,525,20,('#554155','#231324','#412d3d'),'#a05478',2)
        for n,index in enumerate([4,1,5,0,6,11]):
            icon=icons()[index].image.resize(point(77,68),Image.Resampling.LANCZOS)
            tab.image.alpha_composite(icon,point(-2,109+83*n))
        tab.rect(72,479,34,91,11,('#704056','#281624'))
        tab.poly([(96,515),(84,526),(96,537)],WHITE)
        for i,txt in enumerate(['17','04']):
            x=136+153*i
            tab.rect(x,151,135,125,11,('#843459','#360f28','#621f47'),'#ffdee6',2)
            label(tab,x+68,210,txt,106)
            tab.line([(x+1,213),(x+134,213)],'#632046',2)
        for y in (197,232):tab.disc(280,y,6,WHITE)
        tab.rect(135,284,291,54,9,('#9e3b68','#491331'))
        label(tab,280,309,'Вторник, 9 июня',33)
    if page==2:
        tab.disc(251,352,153,('#ffb748','#ed456e','#6e264a','#361631','#a3436f'),'#fff5df',3)
        for i in range(14):
            s,c=sin(i*pi/7),cos(i*pi/7)
            tab.line([(251+55*c,215+55*s),(251+75*c,215+75*s)],'#fff084',7)
        tab.disc(251,215,49,GOLD,'#fffad1',4)
        label(tab,251,326,'29 °C',85)
        label(tab,251,397,'Альбукерке',41)
        label(tab,251,454,'Ясно',28)
        tab.arc(116,210,270,275,32,151,'#f396ce',2)
    result=a[0 if page==1 else 1].copy()
    if page==0:
        kitty(result,*point(279,493),.86*S,line='#523c48')
        script(result,*point(279,600),151*S,'#5e3a4d')
    if page==2:
        script(result,*point(251,560),178*S,'#5e3a4d')
    result.alpha_composite(tab.image)
    return result.convert('RGB').resize((480,800),Image.Resampling.LANCZOS)

def atlas():
    result=Image.new('RGB',(1920,3200))
    paper=wallpaper()
    for inside in (False,True):
        top,bottom=[part.image.convert('RGB').resize((480,h),Image.Resampling.LANCZOS) for part,h in zip(strips(inside),(44,104))]
        for idx in (range(1,13) if inside else (0,13,14)):
            screen=menu(idx-1) if inside else home(paper,{0:1,13:0,14:2}[idx])
            screen.paste(top);screen.paste(bottom,(0,696))
            if idx in [0,1,12,13,14]:screen.save(proof/f'lcd{idx}.png')
            result.paste(screen,(480*(idx%4),800*(idx//4)))
    result.save(nm/'StarLcd.png')

if __name__=='__main__':
    decals()
    if '--decals' not in sys.argv:atlas()
