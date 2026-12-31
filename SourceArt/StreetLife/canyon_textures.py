"""Production PBR packing for Canyon. Run outside Blender with Python 3, numpy and Pillow.
Unit map sources come from the Poly Haven CC0 API; the retail print atlas is authored here.
"""
import json,sys,io,random,math,shutil
import urllib.request
from pathlib import Path
from PIL import Image,ImageDraw,ImageFont
import numpy as np

ART=Path(__file__).resolve().parents[2]/'Albuquerque/Assets/Art/StreetLife'
ART.mkdir(exist_ok=True,parents=True)
CACHE=Path(sys.argv[1]) if len(sys.argv)>1 else Path.home()/'.cache'/'canyon'
CACHE.mkdir(exist_ok=True,parents=True)
SHEETS=[
 ('Tar','asphalt_04','2k',.252),
 ('Travertine','tiled_floor_001','2k',.36),
 ('Timber','walnut_veneer','1k',.31),
 ('Beech','american_walnut_veneer','1k',.23),
 ('Hide','brown_leather','1k',.32),
 ('Boards','wood_floor_worn','1k',.25),
 ('Twill','denim_fabric_04','1k',.19),
 ('Sandcast','ceiling_interior','1k',.162),
 ('OldPine','wood_table_worn','1k',.29)]
def request(url):
    if not url.startswith(('https://api.polyhaven.com/','https://dl.polyhaven.org/file/ph-assets/Textures/')):raise ValueError(url)
    req=urllib.request.Request(url,headers={'User-Agent':'BreakingTheft-art-tools/1.0'})
    with urllib.request.urlopen(req,timeout=40) as data:return data.read()

def surface(name,item,size,gloss):
    info=CACHE/(item+'.json')
    if not info.exists():info.write_bytes(request('https://api.polyhaven.com/files/'+item))
    files=json.loads(info.read_bytes())
    for slot in ('Diffuse','nor_gl','Rough'):
        data=files[slot][size]['jpg']
        path=CACHE/((item if slot=='Diffuse' and size=='1k' else item+'_'+slot+'_'+size)+'.jpg')
        if not path.exists():path.write_bytes(request(data['url']))
        if path.stat().st_size!=data['size']:raise RuntimeError('Incomplete surface '+path.name)
        if slot=='Diffuse':shutil.copyfile(path,ART/('CO_'+name+'.jpg'))
        elif slot=='nor_gl':shutil.copyfile(path,ART/('CO_'+name+'_Normal.jpg'))
        else:
            values=np.array(Image.open(path).convert('L'),dtype='f')/255
            packed=np.zeros(values.shape+(4,),np.uint8)
            packed[:,:,1]=255
            # R non-metal, G unoccluded, B detail channel unused, A HDRP smoothness.
            packed[:,:,3]=np.clip((gloss+(np.mean(values)-values)*.89)*255,12,216)
            Image.fromarray(packed).save(ART/('CO_'+name+'_Mask.png'))

def tickets():
    # 4 x 4, every printed face has a 16 px bleed. Materials never store
    # a real product code, scan target or off-site payment link.
    image=Image.new('RGB',(2048,2048),'#C09058')
    d=ImageDraw.Draw(image)
    rng=random.Random(18)
    black='#262522';white='#F4ECDB';ox='#943622';gold='#EDB35B';teal='#143E43'
    def font(n,size):return ImageFont.truetype('C:/Windows/Fonts/'+n+'.ttf',int(size))
    def mark(i,base):
        x=(i%4)*512;y=(i//4)*512
        d.rectangle((x,y,x+511,y+511),fill=base)
        def line(xx,yy,s,sz=60,c=black,face='arialbd',w=420):
            f=font(face,sz)
            while d.textlength(s,font=f)>w and sz>6:
                sz-=1;f=font(face,sz)
            d.text((x+xx,y+yy),s,anchor='mm',fill=c,font=f)
        def rect(l,t,r,b,col):d.rectangle((x+l,y+t,x+r,y+b),fill=col)
        def rule(h,w=420,col=black):rect(256-w//2,h,256+w//2,h+4,col)
        return line,rect,rule,x,y
    for i,base in enumerate((teal,ox,'#C89459','#413732')):
        line,rect,rule,x,y=mark(i,base)
        color=white if i!=2 else black
        rule(53,425,color);rule(455,425,color)
        line(256,108,'ESTABLISHED   1976',31,color,'ARIALNB')
        d.ellipse((x+219,y+131,x+285,y+201),fill=gold)
        d.polygon([(x+136,y+211),(x+179,y+173),(x+210,y+190),(x+243,y+167),(x+291,y+201),(x+339,y+183),(x+376,y+211)],fill=color)
        line(256,267,'CANYON',99,color,'georgiab')
        line(256,344,'O U T F I T T E R S',52,color,'ARIALNB')
        line(256,406,'ALBUQUERQUE   •   NM',28,color,'arialbd')
    for i in range(4,8):
        line,rect,rule,x,y=mark(i,'#E7DCCA')
        hue=ox if i%2 else teal
        rect(27,32,485,136,hue)
        line(256,84,'CANYON    /    WORK',57,white,'ARIALNB')
        line(106,202,['10','8½','11','9'][i-4],109,black,'impact',114)
        line(311,185,'NO. 48'+str(731+13*i),46,black,'arialbd',244)
        line(311,238,['TOBACCO','SAND','TRAIL BROWN','BLACK'][i-4],37,black,'ARIALNB',255)
        rule(267)
        line(250,300,'MEN  •  REGULAR   /   USA',41,black,'ARIALNB')
        for k in range(97):
            if rng.randrange(3):rect(65+4*k,348,65+4*k+rng.choice((1,2,3)),424,black)
        line(256,450,'8  24160  2380'+str(i)+'  0',23,black,'arial')
    for i in range(8,12):
        line,rect,rule,x,y=mark(i,['#B49470','#92694A','#BC996D','#816B54'][i-8])
        rect(91,92,426,436,'#F1EAD9')
        rect(100,101,417,427,'#EEEADB')
        line(256,134,'C A N Y O N',32,teal,'georgiab',305)
        rule(161,290)
        line(256,191,['RANCH BOOT','COTTON OXFORD','DENIM / 501','UTILITY'][i-8],33,black,'ARIALNB',291)
        line(258,237,'LOT  20-08  /  '+str(117+i*5),27,black,'arial',303)
        line(157,286,'US',23)
        line(273,293,['9½','L','32','M'][i-8],74)
        for k in range(72):
            if rng.randrange(3):rect(121+k*4,349,121+k*4+rng.choice((1,2,2)),401,black)
    for i in range(12,16):
        line,rect,rule,x,y=mark(i,(ox,teal,white,black)[i-12])
        primary=black if i==14 else white
        secondary=ox if i==14 else gold
        line(256,72,'C A N Y O N',33,primary,'georgiab')
        rule(112,385,secondary)
        line(256,163,['SHORT SLEEVE','WESTERN','DENIM','WORK BOOTS'][i-12],57,primary,'ARIALNB',429)
        line(255,268,['$12','$24','$18','$19'][i-12],150,secondary,'impact')
        line(256,378,['100%  COTTON','WASHED  PLAID','STRAIGHT  FIT','OIL  TANNED'][i-12],39,primary,'ARIALNB')
        rule(423,385,secondary)
        line(256,448,'WHILE SUPPLIES LAST',19,primary,'arialbd')
    dye=np.array(image,dtype='f')
    rnd=np.random.default_rng(9522)
    pulp=rnd.normal(size=(2048,2048)).astype('f')
    v,u=np.meshgrid(np.arange(2048,dtype='f'),np.arange(2048,dtype='f'),indexing='ij')
    fuzz=.024*pulp+.018*np.sin(u*.512+v*.211)+.016*rnd.normal(size=(2048,1))
    dye*=1+fuzz[:,:,None]
    Image.fromarray(np.clip(dye,0,255).astype('uint8')).save(ART/'CO_Print.jpg',quality=92,subsampling=0)
    off=pulp*.097+fuzz
    normal=np.zeros(dye.shape,np.uint8)
    normal[:,:,0]=np.clip(127.5-np.gradient(off,axis=1)*79,0,255)
    normal[:,:,1]=np.clip(127.5+np.gradient(off,axis=0)*79,0,255)
    normal[:,:,2]=254
    Image.fromarray(normal).resize((1024,1024),Image.Resampling.LANCZOS).save(ART/'CO_Print_Normal.jpg',quality=93,subsampling=0)

if __name__=='__main__':
    for s in SHEETS:surface(*s)
    tickets()
