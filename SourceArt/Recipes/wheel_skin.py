"""Inventory wheel masks at twice display density. Python with Pillow and NumPy."""
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw

root=Path(__file__).resolve().parents[2]
atlas=Image.new("RGBA",(2048,2048))
# Faint alignment marks in the gap between each pair of cards.
s=2
d=ImageDraw.Draw(atlas)
def seg(coords,color,width=1):
    d.line([(round(x*s+880),round(y*s+880)) for x,y in coords],fill=color,width=round(width*s))
centres=[(0,-294),(230,-198),(305,0),(230,198),(0,294),(-230,198),(-305,0),(-230,-198)]
for i,p in enumerate(centres):
    q=centres[(i+1)%8]
    a,b=np.array(p),np.array(q)
    for k,color in [(0.986,(0,0,0,80)),(1,(255,255,255,52))]:
        seg([k*(a*.69+b*.31),k*(a*.31+b*.69)],color,1)
    for j in range(7):
        t=.5+.023*(j-3)
        v=(1-t)*a+t*b
        seg([v*.955,v*(.98 if j==3 else .967)],(252,255,250,104),1.25)
    for size,ink in [(26,(0,0,0,65)),(22,(255,255,255,95))]:
        seg([a*(.665-size*.001),a*.66],ink,1)
# Left/right key tabs. The angled edge remains sharp at 1080p.
for i in [0,1]:
    x=1760
    y=128*i
    d.polygon([(x+(18 if i else 0),y),(x+279,y),(x+279-(0 if i else 18),y+97),(x,y+97)],'white')
# Textured, subtly reflective panels and radial glow in four 400 x 268 cells.
u,v=np.meshgrid(np.linspace(-1,1,400),np.linspace(0,1,268))
grain=np.random.default_rng(59).normal(size=u.shape)
def card(which):
    blank=which==0
    selected=which==2
    shade=35+25*(1-v)+grain*3
    if selected: shade=167+73*(1-v)-18*u+grain*6
    alpha=70+9*(1-v) if blank else 231-56*v if selected else 157-22*v
    rgb=np.stack([shade-3,shade, shade+(-6 if selected else 4),alpha],axis=-1)
    if not blank:
        spec=np.exp(-((u+.58+v*1.35)**2)/.27)*22
        rgb[:,:,:3]+=spec[:,:,None]
    im=Image.fromarray(np.uint8(rgb.clip(0,255)))
    dr=ImageDraw.Draw(im)
    dr.rectangle((0,0,399,267),outline=(5,8,12,128),width=3)
    dr.line((2,2,397,2),fill=(255,255,255,60),width=2)
    if blank:
        dr.line((187,134,212,134),fill=(255,255,255,70),width=3)
    atlas.paste(im,(which*400,1760))
for i in range(3):card(i)
glow=(np.exp(-u**2*2.7-v**2*9)*213+np.exp(-u**2*1.4-v**2*380)*105)
halo=Image.fromarray(np.uint8(np.stack([u*0+255]*3+[glow],axis=2).clip(0,255)))
atlas.paste(halo,(1200,1760))
# Soft elliptical shadow under an item. Mirrored by the caller when necessary.
shadow=np.exp(-u**2*4.5-((v-.5)*7)**2)*244
atlas.paste(Image.fromarray(np.uint8(np.stack([u*0]*3+[shadow],axis=2))),(1600,1760))
atlas.save(root/'Albuquerque/Assets/Interface/Resources/NM/WheelSkin.png',optimize=True)
