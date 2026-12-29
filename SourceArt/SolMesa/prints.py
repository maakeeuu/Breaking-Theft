"""Print plates for the original Sol Mesa service station. Run with Pillow on Windows."""
from pathlib import Path
from PIL import Image, ImageFont, ImageDraw, ImageOps
import numpy as np
out=Path(__file__).resolve().parents[2]/'Albuquerque/Assets/Art/SolMesa/Textures'
out.mkdir(parents=True,exist_ok=True)
fonts=Path('C:/Windows/Fonts')
cream='#fff1ca'
orange='#f39221'
yellow='#ffc651'
red='#c73c22'
teal='#006969'
deep='#07343b'
ink='#121d20'
silver='#ccd4c7'
def canvas(w,h,bg):
    global im,d
    im=Image.new('RGB',(w,h),bg)
    d=ImageDraw.Draw(im)
def text(box,txt,col,face='arialbd',pad=0):
    x,y,r,b=box
    f=ImageFont.truetype(str(fonts/(face+'.ttf')),220)
    layer=Image.new('L',(int(f.getlength(txt)+160),400))
    ImageDraw.Draw(layer).text((60,15),txt,font=f,fill=255,stroke_width=pad)
    mask=layer.crop(layer.getbbox()).resize((r-x,b-y),Image.Resampling.LANCZOS)
    im.paste(col,(x,y,r,b),mask)
def save(name):
    rng=np.random.default_rng(42)
    a=np.asarray(im).astype(float)
    wear=rng.normal(0,2.4,a.shape[:2])
    a+=wear[:,:,None]
    Image.fromarray(np.uint8(a.clip(0,255))).save(out/f'SM_{name}.png')
def mark(x,y,size):
    def xy(i,j):return (x+i*size/100,y+j*size/100)
    for r,c in [(50,cream),(46,deep),(43,yellow)]:
        d.ellipse((xy(50-r,50-r),xy(50+r,50+r)),fill=c)
    for j,k,c in [(31,orange,46),(46,red,53),(53,cream,57),(57,teal,64)]:
        for line in range(round(j*size/100),round(c*size/100)):
            span=int(((size*.43)**2-(line-size*.5)**2)**.5)
            d.line((x+size//2-span,y+line,x+size//2+span,y+line),fill=k)
    d.ellipse((xy(53,21),xy(77,45)),fill=cream)
    d.polygon([xy(*p) for p in [(7,56),(27,50),(35,38),(53,38),(57,48),(66,47),(69,42),(79,42),(83,53),(93,56),(86,68),(15,68)]],fill=deep)
    d.chord((xy(7,7),xy(93,93)),20,160,fill=deep)
    d.polygon([xy(*p) for p in [(56,60),(38,70),(75,69),(21,84),(66,74),(29,73)]],fill=cream)
canvas(2048,512,teal)
d.rectangle((0,408,2048,512),fill=deep)
for j,c in [(399,orange),(427,red),(455,cream)]:
    d.polygon([(0,j),(2048,j-30),(2048,j-10),(0,j+20)],fill=c)
mark(47,12,484)
text((570,78,1960,362),'SOL MESA',deep,'arialbi',4)
text((562,64,1952,348),'SOL MESA',cream,'arialbi',4)
save('Logo')
canvas(2048,410,deep)
for x in [0,1722]:
    for j,c in [(142,orange),(186,red),(230,teal)]:d.rectangle((x,j,x+326,j+28),fill=c)
text((385,66,1658,280),'MERCADO',cream,'arialbd',3)
text((545,319,1503,361),'C O F F E E     /     D E L I     /     I C E',yellow)
save('Shop')
canvas(1024,1024,deep)
for i,(fuel,c,val) in enumerate([('REGULAR',teal,'2.45'),('PLUS','#bf541f','2.59'),('PREMIUM',red,'2.69')]):
    y=28+284*i
    d.rectangle((19,y,1005,y+262),fill=cream)
    d.rectangle((26,y+7,419,y+255),fill=c)
    text((59,y+101,379,y+165),fuel,cream,'ARIALNB')
    text((462,y+32,875,y+220),val,ink,'impact')
    text((902,y+44,958,y+111),'9',ink)
    d.rectangle((892,y+122,973,y+130),fill=ink)
    text((890,y+140,973,y+193),'10',ink)
text((113,913,912,977),'SELF SERVE   /   OPEN 24 HRS',cream,'ARIALNB')
save('Price')
canvas(1024,1280,'#1c2829')
d.rectangle((0,0,1024,150),fill=teal)
mark(21,8,134)
text((184,33,684,111),'SOL MESA',cream,'arialbi',3)
text((747,59,965,98),'PAY HERE',cream,'ARIALNB')
d.rounded_rectangle((47,185,977,588),22,fill=ink,outline='#819390',width=7)
d.rectangle((77,217,947,559),fill='#bcc295')
for i,name in enumerate(['SALE $','GALLONS']):
    y=248+i*165
    text((104,y+38,358,y+90),name,ink,'ARIALNB')
    text((458,y,906,y+114),['0.00','0.000'][i],ink,'consolab')
d.rectangle((52,630,966,940),fill='#364345')
d.rectangle((81,655,515,905),fill=ink)
d.rectangle((100,670,493,888),fill='#92aa96')
text((134,721,453,759),'WELCOME',deep,'consolab')
text((137,807,453,833),'INSERT CARD',deep,'consolab')
for j in range(4):
    for i in range(3):
        x,y=553+i*64,661+j*60
        d.rounded_rectangle((x,y,x+51,y+49),6,fill=silver)
        text((x+15,y+10,x+36,y+39),'123456789*0#'[j*3+i],ink)
d.rectangle((773,695,944,796),fill=ink)
d.rectangle((783,712,935,733),fill='#859293')
text((787,822,941,855),'CREDIT',cream,'ARIALNB')
for i,(name,code,c) in enumerate([('REGULAR','87',teal),('PLUS','89',orange),('PREMIUM','91',red)]):
    x=54+i*316
    d.rectangle((x,974,x+280,1243),fill=c)
    text((x+38,994,x+243,1038),name,cream,'ARIALNB')
    d.rectangle((x+36,1056,x+244,1226),fill=yellow,outline=ink,width=8)
    text((x+69,1081,x+210,1201),code,ink,'impact')
save('Pump')
canvas(768,1152,'#ee782a')
for i in range(16):
    angle=np.pi*i/8
    d.polygon([(398,700)]+[(398+1450*np.cos(a),700+1450*np.sin(a)) for a in [angle,angle+.19]],fill='#fbb331')
d.rectangle((0,0,768,220),fill=deep)
text((57,39,718,169),'ICE COLD',cream,'impact')
d.polygon([(264,360),(332,370),(306,301),(322,256),(288,252),(271,299)],fill=red)
d.polygon([(52,455),(474,392),(467,970),(284,1004)],fill=deep)
d.polygon([(72,485),(467,416),(445,939),(288,967)],fill=teal)
d.polygon([(37,427),(490,356),(501,424),(47,496)],fill=cream)
mark(179,555,267)
d.ellipse((374,638,754,1018),fill=red,outline=cream,width=12)
text((426,737,644,906),'99',cream,'impact')
text((657,730,708,823),'¢',cream,'arialbd')
d.rectangle((0,1026,768,1152),fill=deep)
text((76,1061,694,1116),'32 OZ   •   FOUNTAIN DRINK',cream,'ARIALNB')
save('Poster')
