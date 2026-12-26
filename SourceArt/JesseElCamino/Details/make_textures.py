"""Original procedural hand-authored texture patterns for the 1981 El Camino interior.
Reference photographs inform colors and industrial design, are never sampled/copied into maps.
Usage: py -3 -X utf8 -B make_textures.py
"""
from pathlib import Path
import math
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter

OUT=Path(__file__).parent/"Textures"; OUT.mkdir(exist_ok=True)
rng=np.random.default_rng(814902)
N=512
def periodic_noise(n, freq, seed):
    r=np.random.default_rng(seed)
    y,x=np.mgrid[0:n,0:n]/n * freq
    ix,iy=np.floor(x).astype(int),np.floor(y).astype(int)
    fx,fy=x-ix,y-iy
    sx=fx*fx*(3-2*fx); sy=fy*fy*(3-2*fy)
    field=r.random((freq,freq))
    a=field[iy%freq,ix%freq]; b=field[iy%freq,(ix+1)%freq]
    c=field[(iy+1)%freq,ix%freq]; d=field[(iy+1)%freq,(ix+1)%freq]
    return (a*(1-sx)+b*sx)*(1-sy)+(c*(1-sx)+d*sx)*sy
def rgb(x):return Image.fromarray(np.uint8(np.clip(x,0,255)),mode="RGB")
def tex(name,color,roughness,metal=0,style="vinyl"):
    n=N; y,x=np.mgrid[0:n,0:n]/n
    low=periodic_noise(n,5,11); mid=periodic_noise(n,41,102)
    grain=periodic_noise(n,173,901); speckle=rng.random((n,n))
    if style=="vinyl":
        # Low amplitude leather pore texture, slightly irregular pebble grain.
        pores=np.maximum(0,(mid*.50+grain*.50-.52))*1.6
        h=0.28*grain+0.38*mid-pores*0.5
        var=3.0*(low-.5)+3.0*(grain-.5)+1.2*(speckle-.5)
        strength=2.4
    elif style=="carpet":
        yarn=np.sin(2*math.pi*int(n/4)*x+.9*mid)*np.cos(2*math.pi*int(n/3)*y)
        h=.55*speckle+.28*yarn+.18*grain
        var=10*(mid-.5)+9*(speckle-.5)+3*yarn
        strength=2.0
    elif style=="metal":
        brush=periodic_noise(n,200,101); brush=(brush+np.roll(brush,1,axis=1)+np.roll(brush,2,axis=1))/3
        h=.13*brush+.018*mid; var=7*(brush-.5)+4*(low-.5)
        strength=.9
    elif style=="painted":
        h=.07*grain+.05*mid;var=2.5*(mid-.5)+1.4*(grain-.5)
        strength=1.0
    else: raise ValueError(style)
    col=np.array(color,dtype=float)[None,None,:]+var[:,:,None]
    rgh=np.clip(roughness+.035*(mid-.5)+.028*(grain-.5),0,1)
    write_maps(name,col,h*strength,rgh,metal)
def write_maps(name,col,h,rgh,metal):
    shape=h.shape
    rgb(col).save(OUT/(name+"_Base.png"))
    gx=(np.roll(h,-1,axis=1)-np.roll(h,1,axis=1))*.5
    gy=(np.roll(h,-1,axis=0)-np.roll(h,1,axis=0))*.5
    normals=np.dstack((-gx,gy,np.ones(shape)));normals/=np.maximum(1e-8,np.linalg.norm(normals,axis=2,keepdims=True))
    rgb((normals*.5+.5)*255).save(OUT/(name+"_Normal.png"))
    mask=np.dstack((np.full(shape,metal*255),np.full(shape,255),np.full(shape,0),255*(1-rgh)))
    Image.fromarray(np.uint8(np.clip(mask,0,255)),mode="RGBA").save(OUT/(name+"_Mask.png"))
tex("RedVinyl",(151,46,53),.52,style="vinyl")
tex("DashVinyl",(77,34,35),.63,style="vinyl")
tex("BlackVinyl",(31,29,30),.56,style="vinyl")
tex("RedCarpet",(84,22,27),.88,style="carpet")
tex("BeltWeave",(35,33,33),.82,style="carpet")
tex("WheelCharcoal",(47,46,45),.48,.67,style="painted")
tex("Aluminum",(202,198,187),.31,.76,style="metal")
# Directional radial tire surface: complete cross-section. UV U circles wheel;
# V .34-.66 = road contact, .74-.92 = outboard sidewall. Embossing drawn directly.
N=1024
v,u=np.mgrid[0:N,0:N]/N; v=1-v
mid=periodic_noise(N,34,101); finer=periodic_noise(N,210,441); low=periodic_noise(N,5,99)
tread=(v>.31)&(v<.69)
longitudinal=np.zeros_like(v,dtype=bool)
for line in [.395,.498,.602]: longitudinal |= (np.abs(v-line)<.009)
shoulder=np.abs((u*58+np.where(v>.5,v,-v)*5.5)%1-.5)<.065
sipe=np.abs((u*58+np.where(v>.5,v,-v)*2.8+.50)%1-.5)<.022
bands=(longitudinal|shoulder|sipe)&tread
edge=(np.maximum(abs(v-.5)-.12,0)*5).clip(0,1)
h=.10*finer+.035*mid
h[tread]+=.18; h[bands]-=.20
h+=.025*np.sin(2*np.pi*v*90)*((v>.72)&(v<.94))
fontdir=Path("C:/Windows/Fonts")
def font(sz,bold=False):
    for nm in (["arialbd.ttf","arial.ttf"] if bold else ["arial.ttf","calibri.ttf"]):
        p=fontdir/nm
        if p.exists():return ImageFont.truetype(str(p),sz)
    return ImageFont.load_default(size=sz)
emb=Image.new("L",(N,N)); dr=ImageDraw.Draw(emb)
# Embossed generic tire designation, not manufacturer identity.
for x0,textv in [(14,"STEEL BELTED   RADIAL"),(510,"ALL SEASON   15 IN")]:
    dr.text((x0,int(N*(1-.82))),textv,font=font(17,True),fill=234)
    dr.text((x0,int(N*(1-.24))),textv,font=font(17,True),fill=234)
emb=np.asarray(emb,dtype=float)/255
h+=emb*.12
shade=35+6*(low-.5)+4*(mid-.5)+4*(finer-.5)+edge*3
shade[bands]-=10
col=np.dstack((shade+1,shade,shade-1))+emb[:,:,None]*3
write_maps("RoadTire",col,h*1.65,np.clip(.83+.05*(mid-.5)+bands*.05,0,1),0)
# Authored dashboard artwork. Real photo-guided asymmetrical OEM cluster: speed,
# fuel, volts, oil pressure, coolant and analog clock. Not photo projection.
W,H=2048,1024
img=Image.new("RGB",(W,H),(22,21,20));d=ImageDraw.Draw(img)
d.rounded_rectangle((14,14,W-14,H-14),radius=52,outline=(75,72,65),width=10,fill=(17,17,17))
cream=(211,205,186); amber=(179,116,48); dim=(105,104,97); dark=(23,24,23)
def txt(center,s,sz,col=cream,bold=False):
    d.text(center,s,font=font(int(sz),bold),fill=col,anchor="mm")
def dial(cx,cy,r,vals,angles,label,ticks=4,orange=False):
    d.ellipse((cx-r,cy-r,cx+r,cy+r),fill=(27,28,27),outline=(57,55,50),width=max(4,int(r*.035)))
    d.ellipse((cx-r*.94,cy-r*.94,cx+r*.94,cy+r*.94),outline=(35,35,32),width=5)
    deg0,deg1=angles; num=max(len(vals)-1,1)*ticks
    for i in range(num+1):
        a=math.radians(deg0+(deg1-deg0)*i/num); main=i%ticks==0
        rr=r*(.83 if main else .87); off=r*.94
        d.line((cx+rr*math.cos(a),cy+rr*math.sin(a),cx+off*math.cos(a),cy+off*math.sin(a)),fill=cream if main else dim,width=max(2,int(r*(.02 if main else .009))))
    for i,s in enumerate(vals):
        a=math.radians(deg0+(deg1-deg0)*i/max(len(vals)-1,1))
        txt((cx+r*.71*math.cos(a),cy+r*.71*math.sin(a)),str(s),r*(.16 if len(vals)>4 else .18),amber if orange else cream,True)
    txt((cx,cy+r*.39),label,r*.125,cream)
# mph large L, four middle auxiliary dials, analog clock large R.
dial(410,484,337,[5,15,25,35,45,55,65,75,85],(140,400),"MPH",3)
for i,s in enumerate([20,40,60,80,100,120,140]):
    a=math.radians(155+244*i/6);txt((410+165*math.cos(a),484+165*math.sin(a)),str(s),33,(160,105,47))
txt((410,512),"km/h",29,amber)
d.rounded_rectangle((300,629,520,676),6,fill=(6,7,6),outline=dim,width=2)
txt((410,654),"024761",38,cream,True)
txt((410,838),"P  R  N  D  2  1",43,cream)
dial(875,299,150,["E","1/2","F"],(205,336),"FUEL",4)
dial(1194,299,150,["8","13","18"],(205,336),"VOLTS",4)
dial(875,654,150,[0,25,50,75,100],(140,400),"PSI",3)
dial(1194,654,150,[130,190,230,260,280],(140,400),"TEMP °F",3)
dial(1643,484,331,[str(i) for i in [9,10,11,12,1,2,3,4,5,6,7,8]],(180,510),"CLOCK",5)
# Tiny fixed gauge pointers, clock. Large speed and tach use actual 3D needles.
for cx,cy,r,angle,col in [(875,299,150,-95,amber),(1194,299,150,205,(167,58,42)),(875,654,150,200,cream),(1194,654,150,235,cream),(1643,484,331,315,cream),(1643,484,331,122,(170,47,38))]:
    a=math.radians(angle);length=.63*r
    d.line((cx,cy,cx+math.cos(a)*length,cy+math.sin(a)*length),fill=col,width=int(r*.036))
    d.ellipse((cx-r*.035,cy-r*.035,cx+r*.035,cy+r*.035),fill=cream)
img.save(OUT/"Cluster_Base.png")
# Aftermarket white tach face. Readable without copying its actual product graphic.
S=1024
im=Image.new("RGB",(S,S),(197,196,185));d=ImageDraw.Draw(im)
d.ellipse((17,17,S-17,S-17),fill=(208,205,191),outline=(62,62,59),width=7)
for i in range(101):
    a=math.radians(50+260*i/100);big=(i%10==0)
    rr=435 if big else 465;R=494
    color=(143,42,38) if i>=75 else (40,41,40)
    d.line((512+rr*math.cos(a),512+rr*math.sin(a),512+R*math.cos(a),512+R*math.sin(a)),fill=color,width=8 if big else 3)
for i in range(11):
    a=math.radians(50+260*i/10)
    txt((512+376*math.cos(a),512+376*math.sin(a)),str(i),84,(37,39,39),True)
txt((512,386),"RPM",100,(46,47,47),True);txt((512,467),"x 1000",52,(46,47,47));txt((512,650),"SPORT",68,(75,74,68),True);txt((512,718),"ANALOG",34,(72,70,65))
im.save(OUT/"Tach_Base.png")
# HVAC and radio face: a custom readable early 2000s aftermarket deck in the 1981 dash.
im=Image.new("RGB",(1024,512),(22,22,23));d=ImageDraw.Draw(im)
d.rounded_rectangle((12,8,1012,240),16,fill=(31,31,31),outline=(93,79,73),width=8)
for x0,label in [(55,"OFF"),(182,"MAX"),(295,"NORM"),(432,"BI-LEV"),(590,"VENT"),(730,"HEAT"),(866,"DEF")]:
    txt((x0,42),label,27,(181,176,162))
for yy in (78,158):
    d.rectangle((120,yy,944,yy+22),fill=(9,9,10),outline=(86,83,78),width=2)
    d.rounded_rectangle((265,yy-5,311,yy+27),5,fill=(169,165,155))
txt((550,127),"CLIMATE CONTROL",37,(191,184,171),True)
d.rounded_rectangle((12,270,1012,504),20,outline=(186,180,167),width=18,fill=(49,49,49))
d.rounded_rectangle((161,308,868,329),5,fill=(4,4,6))
d.rounded_rectangle((260,352,762,418),10,fill=(16,18,28),outline=(97,94,90),width=4)
txt((511,386),"FM  93.7",46,(139,147,160))
for xx in (113,894):
    d.ellipse((xx-58,358,xx+58,474),fill=(24,25,25),outline=(159,157,150),width=6)
    d.ellipse((xx-36,380,xx+36,452),fill=(58,58,56),outline=(90,90,88),width=2)
for i in range(8):
    x=233+i*71
    d.rounded_rectangle((x,439,x+53,484),5,fill=(61,61,59),outline=(107,102,97),width=2)
    txt((x+26,461),str(i+1),22,(168,166,155))
im.save(OUT/"Controls_Base.png")
print("JEC authored PBR maps:", len(list(OUT.glob("*.png"))))


# Hand-drawn emblem/deck badges specific to the photographed picture-car details.
im=Image.new("RGB",(1024,512),(22,22,22));d=ImageDraw.Draw(im)
d.ellipse((14,14,498,498),fill=(27,26,25),outline=(111,91,51),width=10)
d.ellipse((35,35,477,477),outline=(77,66,46),width=5)
txt((256,209),"GT",198,(220,183,94),True)
txt((256,346),"GRANT",60,(193,157,83),True)
d.rounded_rectangle((534,132,1002,380),20,outline=(196,188,173),width=12,fill=(107,31,34))
txt((768,254),"B&M",130,(222,217,199),True)
im.save(OUT/"Badges_Base.png")
