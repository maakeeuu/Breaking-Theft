"""Original 2000s packaging, aisle cards, cooler stock and tile finishes.
Run once with py market_prints.py before running Blender's station.py.
"""
from pathlib import Path
from functools import lru_cache
from PIL import Image, ImageDraw, ImageFont
import numpy as np
import random

out = Path(__file__).resolve().parents[2]/'Albuquerque/Assets/Art/SolMesa/Textures/SM_Goods.png'
atlas = Image.new("RGB", (2048,2048))
rng = random.Random(1998)
cream, gold, dark, green, red = '#fff5db','#ffbc36','#103238','#065a5b','#b93720'

@lru_cache(None)
def font(name):
    return ImageFont.truetype('C:/Windows/Fonts/'+name+'.ttf', 124)

def text(p, word, col, family='arialbd'):
    x,y,r,b = p
    f = font(family)
    mask = Image.new('L', (int(f.getlength(word))+120,220))
    ImageDraw.Draw(mask).text((40,5),word,font=f,fill=255)
    mask = mask.crop(mask.getbbox()).resize((r-x,b-y),Image.Resampling.LANCZOS)
    card.paste(col,p,mask)

def start(w,h,c):
    global card,d
    card = Image.new('RGB',(w,h),c)
    d = ImageDraw.Draw(card)

def paste(x,y):
    # A four-pixel colour bleed limits seams along narrow distant packs.
    w,h = card.size
    atlas.paste(card.resize((w-8,h-8),Image.Resampling.LANCZOS),(x+4,y+4))
    for j in (0,w-4):
        atlas.paste(card.crop((0 if j==0 else w-4,0,4 if j==0 else w,h)), (x+j,y))
    for j in (0,h-4):
        atlas.paste(card.crop((0,0 if j==0 else h-4,w,4 if j==0 else h)), (x,y+j))

brands = [
    ('FUEGO','RED CHILE','#a91e16','#fa9026'), ('MAÍZ','BLUE CORN','#163461','#e49122'),
    ('CANYON','BBQ CURLS','#ce590b','#8b191b'), ('PIÑON','TRAIL MIX','#2f5932','#d08d37'),
    ('GOLD','OAT FLAKES','#872b13','#e79519'), ('MOO!','CHOCO PUFFS','#176e96','#733b29'),
    ('LUNA','COOKIES','#363074','#be4e4e'), ('POPS','FRUIT RINGS','#b53254','#df811d'),
    ('PEAK','COLA','#9c211c','#532126'), ('SUMMIT','WATER','#186695','#55b2be'),
    ('ZAP!','LEMON LIME','#0e723d','#a9bd22'), ('ROUTE','ORANGE','#c04513','#ef9f16'),
    ('DUSK','ROOT BEER','#4e3023','#a37036'), ('ACE','ENERGY','#202527','#47729b'),
    ('RÍO','ICED TEA','#722441','#bb7457'), ('MESA','HOUSE BLEND','#532c1d','#a06135')]
for i,(name,flavour,col,accent) in enumerate(brands):
    start(256,320,col)
    for k in range(24):
        a=k*2*np.pi/24
        d.polygon([(128,171)]+[(128+260*np.cos(t),171+260*np.sin(t)) for t in (a,a+.055)],fill=accent)
    d.polygon([(0,38),(256,12),(256,47),(0,84)],fill=gold)
    text((66,37,190,53),'SOL  •  MESA',dark,'arialbd')
    if i<4:
        for j in (0,1,2):
            x=49+j*71
            d.polygon([(x-44,269),(x-28,190),(x+53,230)], fill=gold,outline=cream,width=4)
            for k in range(9):
                u=x+rng.randrange(-23,13)
                v=rng.randrange(223,246)
                d.ellipse((u,v,u+4,v+3),fill='#b1641f')
    elif i<8:
        d.ellipse((19,189,237,270),fill=cream)
        for k in range(28):
            x,y=rng.randint(59,184),rng.randint(204,230)
            d.ellipse((x,y,x+22,y+23),fill=(gold,'#a35728',accent)[k%3],outline='#743620',width=3)
    else:
        d.ellipse((80,179,176,277),fill=gold,outline=cream,width=4)
        d.polygon([(82,242),(108,217),(122,224),(144,207),(174,242),(128,262)],fill=col)
    d.polygon([(4,92),(245,59),(252,137),(8,165)],fill=col)
    family = ['impact','georgiaz','arialbi','cambriab'][i%4]
    text((22,97,240,153),name,dark,family)
    text((18,92,236,148),name,cream,family)
    d.rounded_rectangle((24,157,232,193),radius=15,fill=dark)
    text((44,165,212,185),flavour,cream,'ARIALNB')
    text((43,283,213,298),'NET WT  8 OZ  (227 g)' if i<8 else '12 FL OZ  /  355 mL',cream)
    for j in range(0,256,7): d.line((j,306,j,320),fill=accent,width=3)
    paste(i%8*256,i//8*320)

for i,title in enumerate(('COLD DRINKS','AGUA  •  ICE','PAY HERE','HOT COFFEE','SNACKS','PANTRY','AUTO CARE','CANDY')):
    start(512,160,green if i%2==0 else '#94371e')
    for j,c in enumerate((cream,gold,red)):
        d.rectangle((0,126+8*j,512,134+8*j),fill=c)
    d.polygon([(23,33),(87,33),(62,104),(1,104)],fill=dark)
    d.ellipse((25,40,68,85),fill=gold)
    d.polygon([(14,82),(41,60),(50,72),(67,59),(80,82)],fill=cream)
    text((99,41,477,98),title,cream,'ARIALNB')
    paste(i%4*512,640+i//4*160)
for i,(heading,line) in enumerate([('STAFF','ONLY'),('ATM','24 HRS'),('FRESH','99¢'),('ICE','7 LB'),('CHECKOUT','TOTAL   $ 0.00'),('OPEN','24 HOURS')]):
    start(256,160,dark if i==4 else ('#265477' if i in (1,3) else red if i==2 else green))
    d.rectangle((8,8,247,151),outline=cream,width=5)
    text((31,27,225,86),heading,cream,'impact')
    text((34,101,222,132),line,gold,'ARIALNB')
    paste(256*i,960)
for i,cost in enumerate(('99¢','$1.49','$2.99','$1.29','$3.99','2 / $3','$1.89','$2.49')):
    start(128,80,cream if i%3 else gold)
    text((10,12,117,24),'S O L   M E S A',red)
    text((17,30,110,67),cost,dark,'impact')
    paste(1536+128*(i%4),960+i//4*80)

# Perspective-correct printed rear tiers behind dimensional stock.
for i in range(4):
    start(512,416,'#1c3031')
    for row in range(3):
        y = 8+row*134
        for j in range(10):
            if rng.random()<.05:continue
            k = (j//4+i*2+row)%8
            x = 6+50*j
            if i==3:
                d.rectangle((x,y+9,x+47,y+111),fill=cream)
                d.polygon([(x,y+8),(x+47,y+8),(x+47,y+38),(x+24,y+64),(x,y+38)],fill=brands[k][2])
                d.rectangle((x+7,y+76,x+39,y+86),fill=brands[k][2])
            else:
                d.rounded_rectangle((x+12,y,x+32,y+35),radius=5,fill=brands[k+8][3])
                d.rounded_rectangle((x+2,y+22,x+43,y+110),radius=10,fill='#555f63')
                art=atlas.crop((k*256+5,328,k*256+251,631))
                card.paste(art.resize((42,63),Image.Resampling.LANCZOS),(x+2,y+39))
        d.rectangle((0,y+113,511,y+122),fill='#bfbdad')
        for x in range(40,510,134): d.rectangle((x,y+115,x+36,y+125),fill=gold)
    paste(i*512,1120)

grain=np.random.default_rng(413)
for i in (0,1):
    base=np.array([199,184,158] if i==0 else [225,222,206])
    noise=grain.normal(0,8 if i==0 else 5,(512,512))
    noise[grain.random((512,512))<.035]-=48
    card=Image.fromarray(np.uint8(np.clip(base+noise[:,:,None],0,255)))
    d=ImageDraw.Draw(card)
    for j in range(4,514,126):
        for k in range(4,514,126):
            if j>=508 or k>=508:continue
            d.rectangle((j,k,j+125,k+125),outline='#a59c89',width=2)
            d.line((j+2,k+2,j+2,k+123,j+123,k+123),fill='#ede2cc',width=2)
            if i==0:
                for x,y in ((j,k),(j+125,k+125),(j+125,k),(j,k+125)):
                    d.polygon([(x-14,y),(x,y-14),(x+14,y),(x,y+14)],fill='#675f54')
    paste(512*i,1536)
start(512,512,'#322f2c')
for j in range(0,512,7):d.line((0,j,512,j),fill='#52473d',width=3)
d.rectangle((13,13,499,499),outline='#b8a382',width=7)
d.ellipse((147,51,365,273),fill=gold)
d.polygon([(146,216),(218,154),(246,177),(286,121),(366,216)],fill=green)
text((44,295,468,376),'SOL MESA',cream,'arialbi')
text((113,396,398,433),'BIENVENIDOS',gold)
paste(1024,1536)
start(512,512,'#3f4240')
for j in range(12,510,18):
    d.rectangle((0,j,512,j+10),fill='#1d2224')
    d.line((0,j,512,j),fill='#aeaea4',width=2)
for j in range(0,521,103):
    d.rectangle((j,0,j+6,512),fill='#888d90')
paste(1536,1536)
atlas.save(out)
