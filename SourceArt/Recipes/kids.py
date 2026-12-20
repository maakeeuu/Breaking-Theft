"""Furniture and fittings for the two bedrooms off the south corridor."""

def kids():
 mat('NurseryGreen','84b857',.82,0,'Plaster',1.8)
 mat('NurseryPink','edacb8',.85,0,'Linen',.72)
 mat('NurseryMint','c2dac3',.86,0,'Linen',.74)
 mat('Duckling','ebc64a',.72)
 mat('Denim','536184',.85,0,'Linen',.86)
 mat('JuniorPlaid','c7b9d1',.84,0,'Plaid',.85)
 mat('JuniorDrape','7784a3',.83,0,'Plaid',.68,0,True)

 def fabric(k,n,point):
  # Parametric folds. Front normal points into the room (+Y).
  v=[point(i/n,j/4) for j in range(5) for i in range(n+1)]
  geo(k,v,[(a,a+n+1,a+n+2,a+1) for j in range(4) for i in range(n)
           for a in [j*(n+1)+i]],smooth=True)

 def closet(x,y,a,w,opening):
  # A pair of folding leaves on either side of the recess.
  group('LouveredDoors',(x,y,0),a)
  box('Shadow',0,.012,1.18,w,.022,2.1)
  box('Edging',0,.064,2.25,w+.104,.116,.068,.005)
  for sign in (-1,1):
   group('LouveredDoors',(x,y,0),a)
   box('Edging',sign*(w/2+.028),.064,1.18,.056,.116,2.14,.005)
   u=sign*w/2
   v=.058
   for leaf in range(2):
    tilt=sign*(1 if leaf else -1)*(opening if sign==-1 else .018)
    span=w/4
    cx=u-sign*.5*span*cos(tilt)
    cy=v-sign*.5*span*sin(tilt)
    group('LouveredDoors',(x+cx*cos(a)-cy*sin(a),y+cx*sin(a)+cy*cos(a),0),a+tilt)
    box('Milk',0,0,1.18,span-.005,.035,2.06,.004)
    for z in (.68,1.67):
     for i in range(22):
      box('Edging',0,.026,z+(i-10.5)*.041,span-.086,.014,.04,rx=.36)
    if leaf:rod('Brass',(-sign*span*.34,.02,1.17),(-sign*span*.34,.061,1.17),.014,.024,10)
    u-=sign*span*cos(tilt)
    v-=sign*span*sin(tilt)

 # Holly's room. The chair rail carries the narrow train border.
 for x,y,a,w in [(11.985,-3.96,0,3.97),(10,-1.92,-P,4.08),(13.97,-1.92,P,4.08),
                 (10.70,.12,pi,1.40),(13.27,.12,pi,1.40)]:
  group('NurseryBorder',(x,y,0),a)
  box('NurseryGreen',0,.006,.678,w,.012,1.096)
  box('Edging',0,.012,1.278,w,.014,.122)
  box('NurseryPink',0,.02,1.222,w,.006,.013)
  count=round(w/.33)
  for j in range(count):
   u=w*((j+.5)/count-.5)
   k=('Clay','Jade','Sage')[j%3]
   box(k,u,.021,1.261,.136,.005,.033)
   box(k,u-.044,.021,1.29,.047,.005,.035)
   box('Duckling',u+.035,.021,1.291,.032,.005,.034)
   for t in (-.044,.044):
    rod('Oak',(u+t,.02,1.243),(u+t,.025,1.243),.014,N=7)
 group('NurseryGrille')
 box('Milk',10.038,-2.14,.528,.054,.913,.524,.014)
 box('Cast',10.067,-2.14,.528,.012,.82,.427)
 for i in range(14):box('Tin',10.078,-2.14,.335+i*.03,.016,.807,.024,ry=.41)
 for t in (-.13,.13):box('Milk',10.087,-2.14+t,.528,.013,.012,.434)
 box('Walnut',10.024,-1.09,.42,.019,.082,.14,.006)
 for z in (.393,.447):rod('Edging',(10.033,-1.09,z),(10.04,-1.09,z),.018,N=8)

 group('NurseryCurtains',(12.37,-3.96,0))
 rod('Walnut',(-.74,.117,2.597),(.74,.117,2.597),.018)
 for z,h,d,n in [(1.365,1.24,.115,16),(2.32,.30,.18,25)]:
  def drape(u,v):
   return ((u-.5)*1.37,d+.035*cos(n*2*pi*u),z+h*v+.06*(1-v)**3*abs(cos(5*pi*u)))
  fabric('Sheer',100,drape)
  fabric('Sheer',100,lambda u,v:(drape(u,0)[0],drape(u,0)[1]+.006,drape(u,0)[2]+.051*v))

 group('NurseryCrib',(10.95,-3.38,0))
 block('Nursery crib',10.95,-3.38,1.48,.81,1.15)
 box('Edging',0,0,.49,1.42,.755,.072,.018)
 box('NurseryMint',0,0,.592,1.37,.736,.153,.055)
 box('NurseryPink',-.056,0,.705,1.25,.737,.101,.046)
 for s in (-1,1):
  box('Milk',0,s*.381,1.037,1.42,.041,.067,.012)
  box('Milk',0,s*.381,.46,1.42,.04,.055,.006)
  for i in range(14):box('Milk',-.637+i*.098,s*.381,.749,.025,.024,.551,.003)
  x=s*.712
  for q in (-1,1):box('Milk',x,q*.381,.652,.057,.058,1.044,.012)
  def rail(t,z):return (x,.39*t,z+.094*(1-t*t))
  for z in (.34,1.17):
   for i in range(10):rod('Milk',rail(i*.2-1,z),rail(i*.2-.8,z),.036,N=10)
  for i in range(1,8):
   _,y,z=rail(i*.25-1,.34)
   box('Milk',x,y,z+.415,.031,.034,.825,.004)
 # Pink cloth hanging between the rails.
 fabric('NurseryPink',40,lambda u,v:((u-.5)*1.06,.345+.015*cos(16*pi*u),.695+v*.292))

 group('NurseryChest',(13.417,-3.601,0))
 block('Nursery chest',13.417,-3.601,.963,.593,1.02)
 box('Edging',0,0,.654,.928,.535,.958,.017)
 box('Milk',0,0,1.144,.962,.58,.047,.011)
 box('Milk',0,0,.169,.941,.564,.078,.008)
 for j in range(4):
  z=.32+j*.226
  box('Milk',0,.28,z,.875,.044,.214,.007)
  for x in (-.232,.232):rod('Pecan',(x,.3,z),(x,.341,z),.011,.023,12)
 box('Cane',.283,.01,1.224,.335,.268,.116,.036)
 box('NurseryPink',.283,.01,1.294,.317,.245,.046,.017)
 lathe('Milk',-.198,-.05,1.168,[(0,.079),(.015,.083),(.034,.064),(.055,.025),(.237,.017),(.247,.034)])
 lathe('Shade',-.198,-.05,1.168,[(.219,.14),(.235,.138),(.449,.085),(.46,.081)],24)
 for j in range(3):
  rod('Pecan',(.03,j*.057+.043,1.17),(.03,j*.057+.043,1.33+j*.045),.011,N=8)
  box(('Jade','Clay','Duckling')[j],.03,j*.057+.043,1.292+j*.035,.064,.05,.052,.005)
 box('Pecan',.03,.099,1.19,.114,.218,.044,.006)

 # Folded low chairs below the window.
 group('NurseryFoldingSeats')
 for x,k in [(12.027,'Duckling'),(12.389,'Denim')]:
  for s in (-1,1):
   rod(k,(x+s*.161,-3.435,.135),(x+s*.161,-3.749,.779),.011,N=8)
   rod(k,(x+s*.161,-3.84,.135),(x+s*.161,-3.55,.362),.011,N=8)
  box(k,x,-3.692,.663,.327,.045,.211,.02,rx=.45)
  box(k,x,-3.555,.376,.313,.068,.332,.022,rx=.45)
 block('Folded seats',12.208,-3.644,.71,.418,.649)
 closet(13.97,-1.97,P,1.91,.54)
 block('Nursery closet',13.814,-1.97,.31,1.95,2.16)

 def bear(x,y,z,s,k):
  # All toys face along local +Y.
  def plush(material,u,v,t,w,d,h):
   lathe(material,x+s*u,y+s*v,z+s*t,[(s*h*sin(i*pi/8),s*w*max(.001,cos(i*pi/8))) for i in range(-4,5)],10)
  plush(k,0,0,.144,.111,.093,.141)
  plush(k,0,0,.307,.106,.096,.095)
  plush('Sand',0,.076,.294,.053,.041,.039)
  plush('Charcoal',0,.126,.301,.014,.013,.012)
  for q in (-1,1):
   plush(k,q*.08,0,.389,.038,.03,.039)
   plush('Charcoal',q*.039,.098,.337,.009,.009,.012)
   plush(k,q*.114,.033,.15,.043,.043,.079)
   plush(k,q*.076,.067,.05,.055,.055,.049)

 group('NurseryChair',(13.21,-.641,.13),1.25)
 block('Nursery chair',13.21,-.641,.765,.753,1.08)
 for s in (-1,1):
  for q in (-1,1):rod('Mahogany',(s*.267,q*.266,0),(s*.232,q*.225,.404),.026,.035,10)
  rod('Mahogany',(s*.301,-.275,.329),(s*.301,-.372,1.001),.025,N=10)
  rod('Mahogany',(s*.301,.252,.32),(s*.301,.252,.602),.024,N=10)
  box('Mahogany',s*.301,-.013,.598,.055,.627,.054,.021)
 box('Mahogany',0,0,.351,.602,.578,.07,.023)
 box('Sand',0,0,.431,.575,.572,.119,.052)
 box('Sand',0,-.249,.724,.561,.148,.561,.068,rx=.146)
 bear(-.119,-.002,.486,.9,'Flax')
 for j in range(3):box('NurseryPink',.087,.188,.512+j*.042,.319,.195,.046,.019)
 ball('Duckling',.122,-.033,.556,.085,.084,.093)
 ball('Duckling',.122,-.01,.687,.066)
 ball('Honey',.122,.05,.675,.051,.041,.019)
 for q in (-1,1):rod('Charcoal',(.122+q*.029,.042,.704),(.122+q*.029,.054,.704),.009,N=8)
 group('NurseryPlush',(13.524,-2.591,.13),P)
 bear(0,0,0,1.56,'Sand')
 group('NurseryBouncer',(12.992,-2.206,.13),.79)
 block('Baby bouncer',12.992,-2.206,.72,.72,.68)
 for q in (-1,1):
  rod('Milk',(q*.212,-.33,.012),(q*.212,.318,.012),.013,N=8)
  rod('Milk',(q*.212,.318,.012),(q*.212,-.301,.402),.013,N=8)
  box('NurseryMint',q*.208,0,.268,.087,.729,.102,.039,rx=-.55)
 box('NurseryMint',0,0,.236,.441,.734,.087,.037,rx=-.55)
 box('NurseryPink',0,-.069,.339,.296,.385,.096,.038,rx=-.55)
 def arch(t):return (.237*cos(t),.056,.245+.431*sin(t))
 for i in range(14):rod('JuniorDrape',arch(i*pi/14),arch((i+1)*pi/14),.012,N=7)
 for i,k in enumerate(['NurseryPink','Duckling','Jade']):
  p=arch((i+1)*pi/4)
  rod('Milk',p,(p[0],p[1],p[2]-.083),.003,N=5)
  rod(k,(p[0],p[1]-.016,p[2]-.11),(p[0],p[1]+.016,p[2]-.11),.037,N=5)

 # Walter Jr. Airplane wallpaper band along the bed wall.
 group('JuniorBorder',(18.55,-1.92,0),P)
 box('Edging',0,.014,2.223,4.075,.023,.174)
 for z in (2.144,2.302):box('Denim',0,.026,z,4.075,.008,.009)
 for i in range(12):
  u=-1.876+i*.341
  k=('Navy','Clay','Duckling')[i%3]
  box(k,u,.03,2.218,.17,.008,.027,ry=-.14)
  box(k,u,.031,2.218,.031,.009,.117,ry=-.42)
  box(k,u-.073,.03,2.226,.022,.008,.051,ry=-.33)
 group('JuniorTrim')
 for y in (.094,-3.935):box('Walnut',16.34,y,2.868,4.407,.049,.061,.006)
 for x in (14.154,18.525):box('Walnut',x,-1.92,2.868,.048,3.985,.061,.006)
 for x in (16.486,17.987):
  box('Walnut',x,.105,1.334,.087,.027,.145,.004)
  box('Brass',x,.083,1.334,.016,.023,.039,.003,rx=.22)
 closet(15.391,.12,pi,2.207,.638)
 block('Junior closet',15.391,-.105,2.25,.449,2.143)
 group('JuniorWindow',(16.32,-3.96,0))
 rod('Walnut',(-.941,.191,2.612),(.941,.191,2.612),.019)
 for i in range(24):box('Mahogany',0,.106,1.395+.048*i,1.304,.058,.014,rx=.441)
 for s in (-1,1):
  box('Walnut',s*.341,.141,1.954,.019,.008,1.151)
  fabric('JuniorDrape',38,lambda u,v:(s*.642+(u-.5)*(.531-.047*v),.208+.044*cos(14*pi*u+.318*v),.335+2.297*v+.021*cos(5*pi*u)*(1-v)))

 group('JuniorBed',(17.823,-2.743,.13))
 block('Junior bed',17.823,-2.743,1.258,2.053,.609)
 for s in (-1,1):
  for t in (-1,1):box('Walnut',s*.49,t*.901,.084,.081,.081,.168,.006)
 box('Walnut',0,0,.214,1.139,1.991,.132,.029)
 box('Flax',0,0,.349,1.154,1.997,.248,.076)
 box('JuniorPlaid',0,0,.465,1.211,2.034,.137,.064)
 for s in (-1,1):
  box('JuniorPlaid',s*.597,0,.322,.053,2.02,.34,.023)
 box('JuniorPlaid',0,1.003,.322,1.213,.054,.342,.023)
 box('Denim',.021,.142,.573,1.225,1.656,.109,.047,a=-.043)
 box('Denim',-.016,-.542,.632,1.208,.327,.102,.046,a=-.056)
 box('Denim',-.576,.157,.496,.066,1.512,.204,.031,a=-.043)
 box('JuniorPlaid',.072,-.781,.643,.944,.431,.194,.091,a=.017,rx=.181)

 group('JuniorRecliner',(18.04,-.843,.13),P)
 block('Junior recliner',18.04,-.843,.92,.905,1.031)
 box('Charcoal',0,0,.107,.628,.688,.214,.052)
 box('Denim',0,0,.251,.782,.78,.268,.069)
 box('Denim',0,.091,.421,.609,.652,.175,.086)
 box('Denim',0,-.308,.654,.798,.231,.811,.108,rx=.154)
 box('Denim',0,-.16,.692,.634,.193,.631,.089,rx=.161)
 for q in (-1,1):box('Denim',q*.361,.033,.441,.168,.771,.387,.079)
 box('Denim',0,.397,.247,.743,.103,.293,.051)

 group('JuniorDesk',(14.588,-2.705,.13),-P)
 block('Junior desk',14.588,-2.705,.786,1.684,.769)
 box('Walnut',0,0,.724,1.663,.767,.061,.014)
 box('Cherry',0,0,.758,1.659,.757,.013,.004)
 for s in (-1,1):
  for t in (-1,1):
   box('Cast',s*.746,0,.359,.04,.046,.953,rx=t*.766)
  rod('Tin',(s*.776,0,.354),(s*.717,0,.354),.029,N=10)
 box('Cast',0,-.301,.622,1.479,.044,.054)
 # Thick bezel 4:3 display, pedestal, rear vents and status LED.
 box('Milk',0,-.121,.787,.279,.254,.044,.017)
 box('Milk',0,-.165,.903,.102,.068,.205,.013)
 box('Edging',0,-.18,1.094,.399,.121,.294,.038)
 box('Milk',0,-.108,1.094,.513,.085,.407,.024)
 box('Cast',0,-.061,1.104,.455,.014,.339,.006)
 box('Navy',0,-.052,1.104,.438,.005,.327)
 for i in range(4):box('Shadow',0,-.152,1.248+i*.011,.337,.006,.004)
 for i in range(5):box('Edging',.081+i*.023,-.059,.917,.013,.011,.008)
 box('Jade',.206,-.059,.917,.009,.01,.006)
 box('Milk',0,.207,.788,.473,.167,.041,.011,rx=-.046)
 for i in range(5):
  for j in range(15):
   if i==4 and 4<=j<=9:continue
   box('Edging',(j-7)*.029,.15+i*.028,.817-i*.0013,.026,.024,.013)
 box('Edging',-.015,.262,.812,.171,.024,.013)
 # Headphones lying flat next to the keyboard.
 def band(t):return (.473+.107*cos(t),.149-.123*sin(t),.796)
 for i in range(14):rod('Charcoal',band(i*pi/14),band((i+1)*pi/14),.012,N=8)
 for x in (.366,.58):
  box('Charcoal',x,.174,.806,.059,.112,.081,.027)
  box('Tin',x,.174,.847,.047,.077,.023,.011)
 group('JuniorStool',(15.279,-2.661,.13))
 block('Junior stool',15.279,-2.661,.445,.445,.478)
 lathe('Cast',0,0,0,[(0,.188),(.027,.188),(.061,.07),(.071,.027),(.407,.026)],18)
 lathe('Denim',0,0,.399,[(0,.188),(.014,.215),(.062,.216),(.081,.182)],22)
 group('Envelope')
