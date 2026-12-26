"""Original landscape-specific procedural PBR textures, no reference photographs.
S3E2/S3E6 screen comparisons inform turf palette, deeply fissured bark,
and aged pale painted iron. Generated separately to preserve all other maps."""
from pathlib import Path
import sys
import numpy as np
src=Path(__file__).resolve().parent
sys.path.insert(0,str(src));sys.dont_write_bytecode=True
import MaterialLibrary as m
tex=src.parents[2]/'Albuquerque/Assets/Art/JesseHouse/Textures'
m.rng=np.random.default_rng(32230206)

# One authored map over the local 37 x 27 m lot. Grass UV is normalized to
# the actual parcel; macro variation does not repeat every two metres.
m.set_res(2048);X,Y=m.X,m.Y;x=-13.5+37*X;y=15-27*Y
macro=.53*m.noise(8,7)+.30*m.noise(15,13)+.17*m.noise(41,32)
mid=m.noise(117,97);fine=m.noise(421,397);grain=m.rng.random((m.N,m.N),dtype=np.float32)*2-1
patch=m.sm(-.62,-.09,-macro+.15*mid)
# Natural small brown/dry areas under trees and at foundation. Do not copy
# pixels from imagery. The open lot edge fades into the desert terrain only
# outside the visible lawn core; side/back boundary walls hide other edges.
root=np.zeros_like(X)
for tx,ty,rx,ry in ((.66,-4.78,1.10,.85),(8.39,-7.12,.6,.51),(-2.85,-10.65,.70,.70),(-6.65,-4.1,1.05,.64)):
    r=((x-tx)/rx)**2+((y-ty)/ry)**2
    root=np.maximum(root,1-m.sm(.55,1.3,r+.22*mid))
edge=np.minimum(x+13.5,23.5-x)
blend=(1-m.sm(.05,1.65,edge+.28*macro))*m.sm(5.1,3.8,y)
dry=np.clip(.06+.24*patch+.56*root+.77*blend,0,.98)
green=np.stack((85+13*macro+8*mid+7*fine+4*grain,
                106+15*macro+9*mid+9*fine+5*grain,
                58+10*macro+5*mid+5*fine+3*grain),2)
soil=np.stack((156+13*macro+9*mid+5*fine,137+11*macro+8*mid+4*fine,95+8*macro+7*mid+4*fine),2)
# Outer few centimetres approach the existing game terrain color.
soil=soil*(1-blend[...,None]*.44)+np.array([191,168,120])*blend[...,None]*.44
albedo=green*(1-dry[...,None])+soil*dry[...,None]
h=.25*mid+.32*fine+.10*grain-.32*root
m.export(tex,'ScreenTurf',h,albedo,.09+.025*(1-dry),0,.87+.11*(1-root))

# Deep irregular platy cottonwood fissures. Wrapped Voronoi of vertically
# elongated plates, with variable splits and granular relief. Unlike a
# regular wave/grain, each interlocking bark plate has independent width.
m.set_res(1024);X,Y=m.X,m.Y
nx,ny=20,5;fx=m.rng.uniform(.16,.84,(ny,nx));fy=m.rng.uniform(.13,.87,(ny,nx))
u=X*nx+.78*m.noise(10,9)+.25*m.noise(35,21);v=Y*ny+.38*m.noise(11,7)
ix=np.floor(u).astype(int);iy=np.floor(v).astype(int);best=np.full_like(X,99.);second=best.copy()
for oy in (-2,-1,0,1,2):
 for ox in (-2,-1,0,1,2):
    xx=ix+ox;yy=iy+oy;dx=u-(xx+fx[yy%ny,xx%nx]);dy=v-(yy+fy[yy%ny,xx%nx]);d=(dx*dx+dy*dy)**.5
    second=np.where(d<best,best,np.minimum(second,d));best=np.minimum(best,d)
gap=second-best;ridge=m.sm(.018,.19,gap)
secondary=1-m.sm(.024,.14,np.abs(m.noise(63,15)+.25*m.noise(120,34)))
rough=m.noise(82,53)+.55*m.noise(211,173);micro=m.rng.random((m.N,m.N),dtype=np.float32)*2-1
h=3.1*ridge-.87*secondary*ridge+.62*rough+.18*micro
shade=57+46*ridge-13*secondary+13*rough+4*micro+7*m.noise(8,5)
albedo=np.stack((shade*1.10+5,shade*.95+5,shade*.78+7),2)
m.export(tex,'ScreenCottonwood',h,albedo,.10+.035*ridge,0,.72+.26*ridge)

# Warm grey-beige period gate iron, restrained paint wear rather than chrome.
m.set_res(512);a=m.noise(10)+.42*m.noise(38);b=m.noise(160);dust=m.noise(61)
chips=m.sm(.57,.84,-dust+.35*a)*m.sm(.28,.65,b)
paint=np.stack((179+11*a+4*b,169+10*a+4*b,148+9*a+3*b),2)
rust=np.stack((91+17*a,67+11*a,49+9*a),2)
albedo=paint*(1-chips[...,None])+rust*chips[...,None]
m.export(tex,'ScreenGatePaint',.19*b-.58*chips,albedo,.30+.12*(1-chips),.10+.47*chips)
print('SCREEN LANDSCAPE MAPS ready')
