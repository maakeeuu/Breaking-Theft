"""White residence sleeping wing. Called from house.py before its UV pass."""

def master():
 # All fittings start at the upper floor. Keep the wall openings clear.
 mat('BathBlue','75889a',.63,0,'Plaster',1.8)
 mat('ButterTile','edda9c',.26)
 mat('LookingGlass','bac7cc',.09,.94)
 mat('BedLinen','fff4e6',.82,0,'Linen',.72)
 mat('Coverlet','b8ad8d',.85,0,'Linen',.68)
 mat('QuiltRose','db9d81',.83,0,'Linen',.68)
 mat('QuiltBlue','a3b5ba',.83,0,'Linen',.68)
 mat('LampBlue','526492',.19)
 mat('BathCurtain','f6ead5',.79,0,'Linen',.86,0,True)

 def grid(k,n,m,point,flip=False):
  verts=[point(i/n,j/m) for j in range(m+1) for i in range(n+1)]
  quads=[]
  for j in range(m):
   for i in range(n):
    v=j*(n+1)+i
    f=(v,v+1,v+n+2,v+n+1)
    quads.append(f[::-1] if flip else f)
  geo(k,verts,quads,smooth=True)

 def pleated_lamp(x,y,z,scale=1,base='LampBlue'):
  # Fluted shade, ceramic foot and spindle. Its profile is visible against the sheer.
  for k,pr in [('Brass',[(0,.086),(.014,.086),(.026,.072)]),
               (base,[(.022,.065),(.055,.054),(.16,.095),(.264,.103),(.30,.085),(.323,.041),(.34,.044)]),
               ('Brass',[(.34,.043),(.354,.019),(.658,.009),(.668,.015),(.684,.007)])]:
   lathe(k,x,y,z,[(d*scale,r*scale) for d,r in pr],18)
  def shade(u,v):
   a=2*pi*u
   r=(.218-.117*v+.008*cos(38*a))*scale
   return x+r*cos(a),y+r*sin(a),z+(.373+.278*v)*scale
  grid('Shade',76,1,shade)
  for v,r in [(0,.22),(1,.103)]:
   lathe('Cotton',x,y,z+(.373+.278*v)*scale,[(0,r*scale),(.007,r*scale)],32)

 def curtain(cx):
  rod('Cast',(cx-.44,5.855,2.423),(cx+.44,5.855,2.423),.012,N=8)
  for side in [-1,1]:
   def cloth(u,v):
    x=cx+side*.321+(u-.5)*(.204+.058*(1-v))
    y=5.855+.026*sin(8*pi*u+v*.7)+.008*sin(8*v+u*4)
    return x,y,.037+v*2.385+.008*cos(18*u)*(1-v)
   grid('Woven',24,7,cloth)
  grid('Sheer',57,5,lambda u,v:(cx+.69*(u-.5),5.958+.015*cos(18*pi*u+v),.035+v*2.38))

 def bed():
  # Recessed wood panels and two nested mouldings along the arched crown.
  box('Pecan',0,.937,.752,1.918,.078,.892,.016)
  for side in [-1,1]:
   box('Pecan',side*.927,.919,.586,.082,.104,1.132,.008)
   box('Oak',side*.449,.892,.865,.845,.024,.51,.009)
   box('Pecan',side*.449,.876,.864,.786,.024,.45,.009)
  def crest(x):
   return 1.196+.194*max(0,1-(x/.919)**2)**1.55
  for y0,y1,h,k in [(.883,.976,.219,'Pecan'),(.863,.989,.036,'Oak')]:
   verts=[]
   faces=[]
   for i in range(29):
    x=(i/14-1)*.968
    z=crest(x)
    for y,d in [(y0,-h),(y1,-h),(y1,0),(y0,0)]: verts.append((x,y,z+d))
    if not i:continue
    q=4*i
    for t in range(4):
     a,b=q+t,q+(t+1)%4
     faces.append((a-4,b-4,b,a))
   geo(k,verts,faces+[(3,2,1,0),(112,113,114,115)])
  box('Coverlet',0,-.14,.214,1.782,2.065,.338,.08)
  box('BedLinen',0,-.132,.49,1.79,2.061,.241,.079)
  for side in [-1,1]:
   box('BedLinen',side*.429,.631,.782,.847,.254,.46,.121,.035*side,-.32,.067*side)
   box('QuiltBlue',side*.45,.456,.71,.73,.257,.272,.113,-.092*side,-.36,-.063*side)
  # A continuous drape parametrised around the mattress, with a checked foot border.
  def drape(u,v,lift=0):
   a=abs(u)
   s=-1 if u<0 else 1
   tx=max(0,(a-.82)/.18)
   ty=max(0,(.184-v)/.184)
   x=s*(1.091*min(a,.82)+.072*sin(1.62*tx)+.023*tx*sin(27*v))
   y=-1.161+1.963*max(0,v-.184)-.078*sin(1.62*ty)+.022*ty*sin(29*u)
   fold=sin(u*31+1.26*cos(7*v))+.34*cos(53*v+u*9)
   z=.641+.013*fold+.007*cos(69*u-15*v)-.432*max(tx,ty)**1.28
   return x+s*tx*lift,y-ty*lift,z+lift
  grid('Coverlet',52,36,lambda u,v:drape(2*u-1,v))
  for i in range(11):
   shade=['BedLinen','QuiltBlue','Cotton','BedLinen','QuiltRose'][i%5]
   grid(shade,4,3,lambda u,v:drape(((i+u)/11)*2-1,.041+.075*v,.014))
  for band in [.03,.114,.859]:
   grid('BedLinen',54,2,lambda u,v:drape(2*u-1,band+.019*v,.019))
  for side in [-1,1]:
   x=side*1.283
   box('Pecan',x,.624,.342,.579,.512,.568,.013)
   for z in [.069,.624]:box('Pecan',x,.624,z,.614,.555,.041,.009)
   for z in [.226,.481]:
    box('Cherry',x,.354,z,.552,.04,.234,.009)
    _knob('Oak',x,.313,z,.018)
   for u in [-1,1]:
    for v in [-1,1]:
     lathe('Oak',x+u*.231,.625+v*.208,0,[(0,.035),(.036,.045),(.06,.035)],10)
   pleated_lamp(x,.665,.645,.921,'LampBlue' if side>0 else 'Honey')
  for i in range(4):box(['Shadow','Milk','Navy','Oak'][i],-1.159,.465,.661+.031*i,.128,.17,.029,.003)
  lathe('Milk',1.103,.457,.645,[(0,.035),(.095,.04),(.095,.036),(.016,.033)],16)
  rod('Milk',(1.14,.457,.722),(1.163,.457,.722),.006)
  rod('Milk',(1.163,.457,.722),(1.163,.457,.67),.006)
  rod('Milk',(1.163,.457,.67),(1.14,.457,.67),.006)
  vase('Oak',1.444,.464,.645,.56,1)

 def dresser():
  # Bowed brass handles, paired top drawer, jewellery boxes and round vase.
  box('Oak',0,0,.719,1.025,.497,1.361,.012)
  for z in [.081,.637,1.415]:box('Cherry',0,.013,z,1.081,.55,.038,.006)
  for i in range(5):
   z=.24+.258*i
   box('Cherry',0,.26,z,.902,.034,.233,.008)
   if i==3:box('Oak',0,.281,z,.023,.022,.23)
   for s in [-1,1]:
    x=s*.246
    if i==4:
     _knob('Brass',x,.299,z,.021)
     continue
    for d in [-1,1]:rod('Brass',(x+.044*d,.277,z),(x+.044*d,.304,z),.015,N=8)
    for j in range(6):
     def point(a):return x-.044*cos(a),.308+.013*sin(a),z-.03*sin(a)
     rod('Brass',point(pi*j/6),point(pi*(j+1)/6),.0045,N=6)
  for i in range(2):box(['Oak','BedLinen'][i],-.344,.055,1.465+.066*i,.241,.137,.062,.008)
  for i,k in enumerate(['Jade','Milk']):
   vase(k,-.118+i*.144,.09,1.436,.79,2)
  vase('QuiltBlue',.308,.043,1.434,.67)
  for i in range(4):
   p=(.308+.045*cos(3*i),.043+.082*sin(2*i),1.826+.048*sin(i))
   rod('Leaf',(.308,.043,1.568),p,.003,N=5)
   ball('Tip',*p,.022,.011,.028)
  box('Walnut',0,-.242,1.925,.384,.047,.296,.006)
  box('Milk',0,-.214,1.925,.315,.014,.243)
  box('Shadow',0,-.204,1.925,.254,.009,.176)
  # Laundry basket with open slats.
  box('Sage',-.885,0,.024,.525,.331,.041,.019)
  for s in [-1,1]:
   box('Sage',-.885,.171*s,.31,.565,.034,.039,.008)
   box('Sage',-.885+.268*s,0,.31,.031,.34,.039,.007)
   for i in range(12):
    box('Sage',-1.13+i*.045,.163*s,.173,.021,.017,.285,rx=-.059*s)
   for i in range(7):
    box('Sage',-.885+.26*s,-.135+i*.045,.167,.021,.023,.282)
  box('BedLinen',-.885,0,.17,.5,.296,.265,.099)

 def desk():
  box('Pecan',0,0,.753,.51,1.047,.045,.007)
  for s in [-1,1]:
   for t in [-1,1]:
    box('Oak',s*.204,t*.471,.374,.058,.063,.747,.006)
    box('Oak',.57+s*.177,.19+t*.168,.226,.037,.034,.45,.005)
   box('Cherry',.183,s*.23,.682,.071,.448,.119,.005)
   _knob('Brass',.227,s*.23,.671,.012)
   rod('Oak',(.748,.19+s*.168,.415),(.793,.19+s*.168,.935),.018)
  box('Oak',.57,.19,.433,.437,.406,.048,.012)
  box('Cotton',.57,.19,.471,.417,.388,.059,.026)
  for h in [.674,.754,.875]:box('Oak',.768+.083*(h-.61),.19,h,.032,.343,.056,.005,ry=.08)
  pleated_lamp(-.063,-.302,.776,.717,'Brass')
  for i,k in enumerate(['Navy','Burnt','Dusk','Honey']):
   box(k,-.065,.132+.041*i,.877,.168,.038,.202+.018*sin(i),.003)
  for i in range(2):
   box('Edging',-.225,(-.28,.203)[i],1.604-.16*i,.033,.215,.268,.005)
   box('BedLinen',-.202,(-.28,.203)[i],1.604-.16*i,.006,.176,.216)

 # Bedroom. The repeated trim is split around the two narrow windows.
 group('Master',(0,0,.13))
 for x in [11.99,15.31]:curtain(x)
 for y in [2.43,3.945,5.477]:box('Oak',13.655,y,2.704,4.391,.119,.129,.005)
 for x,w in [(11.561,.2),(13.65,2.605),(15.739,.2)]:box('QuiltBlue',x,6.057,1.975,w,.018,.051)
 for x in [11.48,15.826]:
  if x<12:box('QuiltBlue',x,3.949,1.975,.019,4.263,.052)
  else:
   for y,l in [(3.306,.525),(5.399,1.266)]:box('QuiltBlue',x,y,1.975,.019,l,.052)
 box('Sage',11.68,1.812,1.38,.421,.019,2.757)
 box('Sage',13.211,1.812,1.38,.24,.019,2.757)
 box('QuiltBlue',14.579,1.821,1.975,2.504,.019,.051)
 rod('Sage',(11.471,4.967,1.719),(11.517,4.967,1.719),.135,N=30)
 rod('Jade',(11.516,4.967,1.719),(11.528,4.967,1.719),.074,N=24)
 group('Master',(13.65,5.045,.13))
 bed()
 block('Master bed',13.65,4.934,1.915,2.21,1.03)
 for x in [12.367,14.933]:block('Nightstand',x,5.667,.614,.557,1.3)
 group('Master',(14.45,2.066,.13))
 dresser()
 block('Bedroom dresser',14.45,2.066,1.082,.561,1.71)
 block('Basket',13.565,2.066,.564,.386,.357)
 group('Master',(11.718,3.326,.13))
 desk()
 block('Bedroom desk',11.718,3.326,.52,1.048,1.091)
 block('Desk chair',12.306,3.516,.472,.415,.937)

 _wardrobe()
 _ensuite(grid)
 _utility()


def _knob(k,x,y,z,r):
 # These round drawer pulls are only 24–42 mm across.
 lathe(k,x,y,z,[(r*sin(a*pi/8),r*max(.001,cos(a*pi/8))) for a in range(-4,5)],12)


def _wardrobe():
 # Only the mirrored sliding fronts are visible in the bedroom reference.
 group('Wardrobe',(17.44,2.094,.13))
 box('Oak',0,0,1.112,2.066,.557,2.221,.008)
 for i in [-1,1]:
  y=.306+i*.021
  box('Tin',i*.508,y,1.113,1.041,.042,2.142)
  box('LookingGlass',i*.508,y+.029,1.113,.989,.01,2.078)
  box('Cast',i*.979,y+.039,1.09,.012,.018,.151,.004)
  box('Edging',0,.319,1.111+i*1.092,2.112,.116,.046,.005)
 block('Mirror wardrobe',17.44,2.114,2.078,.621,2.227)


def _ensuite(grid):
 # Bathroom looking toward the bath. White louvred door on the bedroom side.
 group('Ensuite',(0,0,.13))
 box('BathBlue',18.529,4.7,1.375,.027,2.76,2.75)
 box('BathBlue',17.274,3.339,1.375,2.529,.034,2.75)
 box('BathBlue',17.274,6.058,1.375,2.529,.026,2.75)
 for y,w in [(3.451,.262),(5.407,1.341)]:box('BathBlue',16.024,y,1.367,.024,w,2.734)
 box('BathBlue',16.024,4.162,2.556,.024,1.158,.37)
 # Transom and cream tile field with the navy course. Grid lines are narrow strips.
 box('Oak',17.805,6.014,2.362,1.231,.088,.414,.008)
 box('Sheer',17.805,5.964,2.362,1.138,.018,.339)
 box('Oak',17.805,5.944,2.362,.046,.053,.355)
 for x,y,w,ang in [(17.276,6.023,2.508,0),(18.501,5.467,1.195,-pi/2)]:
  group('Ensuite',(x,y,.13),ang)
  box('ButterTile',0,0,1.015,w,.032,2.03)
  box('Navy',0,-.018,1.828,w,.016,.123)
  box('Navy',0,-.017,2.038,w,.039,.022,.004)
  for i in range(1,16):box('Edging',0,-.018,i*.126,w,.01,.003)
  n=round(w/.126)
  for i in range(1,n):box('Edging',w*(i/n-.5),-.02,1.015,.003,.009,2.03)
 group('Ensuite',(0,0,.13))
 # Shower base, spout and hanging curtain with irregular folds and sparse motifs.
 box('Milk',17.709,5.624,.223,1.55,.733,.44,.067)
 for s in [-1,1]:
  box('Milk',17.709,5.624+s*.334,.463,1.545,.096,.075,.025)
  box('Milk',17.709+s*.725,5.624,.463,.102,.639,.075,.025)
 rod('Tin',(16.99,5.244,2.144),(18.481,5.244,2.144),.011,N=12)
 rod('Tin',(18.461,5.581,2.011),(18.259,5.581,1.951),.014)
 rod('Tin',(18.259,5.581,1.951),(18.202,5.581,1.891),.022,.055)
 def panel(u,v):
  x=17.015+u*1.403+.014*sin(4*v+2*u)
  y=5.174+.034*cos(24*pi*u+.8*v)+.024*sin(4*pi*u+5*v)
  z=.112+.011*cos(26*u)+v*1.98
  return x,y,z
 grid('BathCurtain',84,8,panel)
 for i in range(12):
  x,y,z=panel((i+.5)/12,1)
  rod('Tin',(x,y,z-.022),(x,5.244,2.16),.006,N=6)
 for i in range(6):
  for j in range(6):
   u=(i+.48+.13*sin(4*j))/6
   v=(j+.397+.26*(i%2))/6
   verts=[];faces=[]
   for leaf in range(5):
    a=leaf*2*pi/5+i*.61
    for d,t in [(.052,0),(.034,.018),(0,0),(.034,-.018)]:
     x,y,z=panel(u+(cos(a)*d-sin(a)*t)/1.4,v+(sin(a)*d+cos(a)*t)/1.98)
     verts.append((x,y-.016,z))
    faces.append(tuple(range(4*leaf,4*leaf+4)))
   geo(['Coverlet','QuiltBlue','Cotton'][(i+2*j)%3],verts,faces)
 block('Bath',17.698,5.604,1.571,.889,2.147)
 # Tank-top wire basket, reading material and double towel rail.
 group('Ensuite',(16.484,5.717,.13))
 lathe('Milk',0,-.087,0,[(0,.167),(.036,.166),(.072,.131),(.177,.118),(.242,.166),(.343,.206),(.397,.196)],26)
 box('Milk',0,.139,.54,.456,.212,.575,.047)
 box('Milk',0,.14,.825,.474,.229,.054,.023)
 ball('Milk',0,-.134,.417,.214,.262,.041)
 rod('Tin',(-.18,.018,.773),(-.095,.018,.773),.013)
 box('Cast',0,.133,.863,.333,.175,.022,.012)
 for s in [-1,1]:
  rod('Cast',(.164*s,.054,.87),(.164*s,.054,.947),.005,N=7)
  rod('Cast',(.164*s,.054,.947),(.164*s,.201,.947),.005,N=7)
  rod('Cast',(.164*s,.201,.947),(.164*s,.201,.87),.005,N=7)
 for i,(k,z,h) in enumerate([('Dusk',.878,.017),('Milk',.895,.019),('Bottle',.915,.028)]):
  box(k,0,.132,z,.27-i*.014,.141,h,.003)
 for s in [-1,1]:
  rod('Cast',(.279*s,.213,1.18),(.279*s,.213,1.701),.01)
  for h in [1.199,1.41,1.608]:
   rod('Cast',(.279*s,.215,h),(.279*s,.041,h),.008)
 for i,h in enumerate([1.199,1.41,1.608]):
  rod('Cast',(-.281,.039,h),(.281,.039,h),.009)
  rod(['Navy','BedLinen','BedLinen'][i],(-.241,.127,h+.085),(.241,.127,h+.085),.082,N=16)
 rod('Tin',(-.447,-.283,.714),(-.336,-.283,.714),.014)
 rod('BedLinen',(-.39,-.341,.714),(-.39,-.226,.714),.059)
 block('Toilet',16.48,5.672,.48,.714,.93)
 # Two sinks and recessed vanity doors opposite the WC.
 group('Ensuite',(17.397,3.64,.13))
 box('Milk',0,0,.454,2.207,.533,.823,.013)
 box('Slate',0,.013,.886,2.249,.606,.062,.017)
 box('Slate',0,-.251,.953,2.235,.051,.108,.007)
 box('Navy',0,.754,.014,1.491,.528,.021,.01)
 for i in range(6):
  x=(i-2.5)*.361
  box('Edging',x,.263,.343,.349,.036,.557,.006)
  box('Milk',x,.288,.343,.283,.026,.461,.005)
  box('Edging',x,.271,.743,.347,.029,.181,.004)
  box('Tin',x,.301,.741,.123,.032,.017,.004)
  _knob('Brass',x+.12*(-1)**i,.316,.553,.013)
 for s in [-1,1]:
  x=s*.467
  box('Edging',x,-.251,1.557,.854,.079,1.068,.007)
  box('LookingGlass',x,-.205,1.557,.782,.028,.989)
  box('Tin',s*.998,-.239,1.582,.069,.082,.294,.018)
  lathe('Shade',s*.998,-.196,1.415,[(0,.046),(.329,.046)],12)
  # Oval porcelain lip covering the cutout in the vanity top.
  n=30
  loop=[(cos(2*pi*i/n),sin(2*pi*i/n)) for i in range(n)]
  verts=[(x+.24*u*w,.066+.164*v*w,h) for w,h in [(1,.91),(.981,.939),(.893,.945),(.817,.921)] for u,v in loop]
  faces=[(a*n+i,a*n+(i+1)%n,(a+1)*n+(i+1)%n,(a+1)*n+i) for i in range(n) for a in range(3)]
  faces.append(tuple(range(3*n,4*n)))
  geo('Milk',verts,faces,smooth=True)
  rod('Tin',(x,.063,.919),(x,.063,.925),.019)
  rod('Tin',(x,-.14,.908),(x,-.14,1.058),.017)
  rod('Tin',(x,-.14,1.054),(x,.023,1.034),.017)
  for t in [-1,1]:lathe('Tin',x+t*.099,-.142,.914,[(0,.027),(.04,.017),(.048,.024)],10)
  for i,k in enumerate(['Milk','Honey','Jade']):
   xx=s*(.805+.069*i)
   lathe(k,xx,.01,.917,[(0,.029),(.102,.029),(.119,.015),(.138,.015)],10)
   rod('Milk',(xx,.01,1.04),(xx,.01,1.063),.017,N=10)
 block('Washbasins',17.397,3.654,2.245,.603,.919)


def _utility():
 # Closed hatch. Retain the continuous collision floor through this narrow closet.
 group('Heater',(0,0,.13))
 box('Walnut',17.675,1.174,.006,.773,.765,.011)
 box('Pecan',17.675,1.174,.013,.719,.711,.011)
 box('Brass',17.386,1.174,.022,.056,.063,.009)
 box('Walnut',17.38,1.174,.028,.011,.04,.004)
 for y in [.94,1.409]:box('Cast',18.035,y,.024,.046,.056,.008)
 # Wall heater with service lines, flue and lower control plate.
 box('Milk',18.35,.972,1.5,.265,.584,.938,.018)
 box('Edging',18.21,1.135,1.306,.019,.172,.197,.003)
 box('Tin',18.204,.976,1.124,.024,.507,.089,.004)
 rod('Milk',(18.201,.937,1.124),(18.169,.937,1.124),.029)
 rod('Tin',(18.341,.963,1.966),(18.341,.963,2.755),.083,N=18)
 for y in [.782,.838,1.03,1.126]:
  rod('Tin',(18.33,y,1.027),(18.33,y,.467),.013,N=8)
  rod('Tin',(18.33,y,.467),(18.54,y,.467),.013,N=8)
  rod('Brass',(18.33,y,.827),(18.33,y,.874),.023,N=8)
 box('Navy',18.135,.541,.087,.503,.413,.163,.021)
 box('Oak',18.136,.535,.316,.442,.378,.304,.004)
 box('Shadow',18.136,.535,.472,.442,.014,.006)
 block('Water heater',18.227,.796,.61,1.028,2.05)
 box('Tin',16.833,.362,1.709,.36,.134,.457,.009)
 box('Cast',16.833,.435,1.709,.29,.021,.378,.003)
 box('Tin',16.833,.449,1.709,.278,.017,.367,.003)
 # Brushes and looped cables hang from a short rail.
 box('Oak',16.686,1.598,1.706,.915,.067,.067,.004)
 for i,k in enumerate(['Pecan','Pecan','Cotton','Tin']):
  x=16.376+i*.188
  rod('Tin',(x,1.568,1.707),(x,1.46,1.707),.011)
  rod(k,(x,1.468,.274),(x,1.463,1.74),.016,N=10)
  box('Oak',x,1.468,.248,.159,.076,.043,.009)
  box('Coverlet',x,1.468,.174,.151,.065,.119,.009)
 for i in range(3):
  def cable(a):
   return 16.41+i*.261+.111*cos(a),1.522+.017*cos(3*a),1.423+.298*sin(a)
  for j in range(18):rod('Dusk',cable(j*pi/9),cable((j+1)*pi/9),.005,N=5)
 block('Brushes',16.684,1.533,.902,.197,1.764)
