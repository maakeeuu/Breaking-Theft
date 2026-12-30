# Executed by ExteriorBuild.py in authoring scope, after all architecture and before mesh compilation.
# Clipping the rounded slab footprint matches the actual visible corner and removes phantom curb contacts.
del D['COL_EXT_floor']
outline=[(-X,-6.75),(X,-6.75)]
for i in range(1,11):
 a=(10-i)*pi/20;outline.append((X+1.155*cos(a),F-1.75*sin(a)))
# Local staff exit: 2.4m clear landing, 1.56m deep from rear wall. Joined to the original slab
# so neither the opened leaf nor a pedestrian motor meets a raised asphalt/slab lip at the doorway.
outline += [(8.4,18.55),(-2.50,18.55),(-2.50,19.80),(-2.90,19.80),(-4.50,19.80),(-4.90,19.80),(-4.90,18.55),(-8.4,18.55),(-8.4,F)]
for i in range(1,10):
 a=i*pi/20;outline.append((-X-1.155*cos(a),F-1.75*sin(a)))
# Single watertight static mesh for the original floor, landing and shallow egress ramp.
# The ramp's header shares slab vertices; never create a second vertical collider face at the ramp transition.
N=len(outline); edge=outline.index((-2.90,19.80)); assert outline[edge+1]==(-4.50,19.80)
vv=[(x,y,z) for z in [-.072,FF] for x,y in outline]
# The bottom contour includes the foot of the ramp, although the upper floor contour does not.
vv += [(-2.90,21.80,-.072),(-4.50,21.80,-.072),(-2.90,21.80,-.041),(-4.50,21.80,-.041)]
loR,loL,hiR,hiL=range(2*N,2*N+4);a,b=edge,edge+1
bottom=list(range(N));bottom[a+1:a+1]=[loR,loL]
ff=[tuple(reversed(bottom)),tuple(range(N,2*N))] + [(j,(j+1)%N,(j+1)%N+N,j+N) for j in range(N) if j!=edge]
ff += [(a+N,hiR,hiL,b+N),(a,loR,hiR,a+N),(loR,loL,hiL,hiR),(loL,b,b+N,hiL)]
poly('COLM_EXT_floor',vv,ff,'Seal',proxies)
floorbox('G_EXT_CastWalk',-4.90,-2.50,18.55,19.80,-.059,FF,'Concrete',grounds)
rp=[(-4.50,19.80,FF),(-2.90,19.80,FF),(-2.90,21.80,-.041),(-4.50,21.80,-.041)]
rv=rp+[(x,y,-.089) for x,y,z in rp];rf=[(0,1,2,3),(7,6,5,4),(1,0,4,5),(2,1,5,6),(3,2,6,7),(0,3,7,4)]
poly('G_EXT_StaffEgressRamp',rv,rf,'Concrete',grounds)
empties['QA_EXT_REAR'].location.z=FF
# Partial Venetian blinds allow daylight and views in both directions. The original shows blue slats and blinds
# lowered to different extents across the facade, not uniformly opaque panels. No collider on a blind.
for i,(c0,yy,count) in enumerate([(-4.32,RB,6),(-2.62,RB,9),(-.85,F,12),(.85,F,15),(2.62,RB,5),(4.32,RB,10)]):
 by=yy+.202;wide=.801;box('A_EXT_BlindHeadrails',(c0,by,ghi+.024),(wide+.035,.049,.043),'Mullion',windows,.004)
 for j in range(count):
  h=ghi-.045-.047*j;q=.017;tilt=.011
  vs=[(c0-wide/2,by-q,h-tilt),(c0+wide/2,by-q,h-tilt),(c0+wide/2,by+q,h+tilt),(c0-wide/2,by+q,h+tilt)]
  poly('A_EXT_EnamelBlindSlats',vs,[(0,1,2,3),(3,2,1,0)],'Blind',windows)
 for dx in [-.29,.29]:
  cyl('A_EXT_BlindCords',(c0+dx,by,ghi-.047*count-.028),(c0+dx,by,ghi),.0025,'Bronze',windows,5)
# Independent routing identifiers. Route instructions are keyed to F6, not teleport-only disconnected samples.
for i,(xx,yy) in enumerate([(0,-11.),(0,-9.6),(0,-8.6),(0,-7.24),(0,-6.52),(1.6,-6.25),(3.10,-6.15),(3.88,-5.43),(4.04,-4.23),(4.57,-4.23)]):
 marker('QA_WALK_'+str(i+1).zfill(2)+'_EXT',(xx,yy, FF if yy>=-6.75 else (0 if yy<=-9.32 else -.041+(yy+9.32)*(FF+.041)/2.57)))
# Period photo S3/S4: high, slim lights on the 3 parapet crests, directed toward the front of the building.
# Lamp housings above are behind parapet, with their heads aimed downward, not game spotlights aimed through masonry.
# Porch/parking light anchors are sufficient. Sign box is mildly emissive via mapped print, never white wash.
