# Common rear envelope, fixed visual finishes only. Exterior supplies slab/physical support.
group('SVC_Quarry_SlipTile')
box('Floor',0,(9.35+18.13)/2,-.007,14.07,18.13-9.35,.014)
# Cove plinths stop either side of service egress; never lay a collider across a door.
for x in (-7.005,7.005):box('Glaze',x,13.74,.061,.043,8.75,.122,.009)
for a,b in [(-7.02,-4.24),(-3.16,-2.03),(1.64,7.02)]:box('Glaze',(a+b)/2,18.125,.064,b-a,.046,.128,.009)
box('Floor',-.20,19.315,-.007,3.265,2.38,.014);group('SVC_Acoustic_LayIn')
box('Ceiling',0,13.75,H+.009,14.06,8.80,.016);box('Ceiling',-.20,19.31,H+.009,3.265,2.37,.016)
# Interior cladding only where exterior author confirmed NO windows; finishes sit 5mm clear of shell inside face.
group('SVC_OfficeAndWash_InsideFinish')
box('WindowlessBlock',7.058,15.78,H/2,.006,4.55,H)
box('WindowlessBlock',4.90,18.052,H/2,4.30,.006,H)
for aa,bb in [(-7.015,-4.245),(-3.17,-1.77),(1.38,2.749)]:
 box('Primer',(aa+bb)/2,18.051,H/2,bb-aa,.006,H)
# Office internal L. Jamb face at y=13.50, opening .99 clear. No physical rim on floor.
group('SVC_StoreOffice_Partitions')
box('WindowlessBlock',2.75,15.77,H/2,.132,4.67,H,.007);coll('Office_WestWall',2.75,15.77,H/2,.132,4.67,H)
for j,(a,b) in enumerate([(2.81,4.55),(5.60,7.03)]):
 box('WindowlessBlock',(a+b)*.5,13.50,H/2,b-a,.14,H,.005);coll('Office_Front'+str(j),(a+b)*.5,13.50,H/2,b-a,.14,H)
 box('Glaze',(a+b)*.5,13.40,.065,b-a,.038,.13,.009);box('Glaze',(a+b)*.5,13.597,.065,b-a,.036,.13,.007)
box('WindowlessBlock',5.075,13.5,(2.114+H)*.5,1.05,.14,H-2.114)
coll('Office_Lintel',5.075,13.50,(2.114+H)*.5,1.05,.14,H-2.114)
for x in (4.556,5.594):
 box('MidGrey',x,13.50,1.056,.04,.176,2.112,.002)
box('MidGrey',5.075,13.50,2.103,1.076,.177,.04,.002)
# thick service panels; no collision on trims/push plates
for x in (2.665,2.832): box('Glaze',x,15.82,.066,.032,4.59,.132,.007)
group('SVC_Office_Leaf',4.582,13.50,.009)
leafw=.989
box('Primer',leafw/2,0,1.034,leafw,.042,2.068,.006)
for s in (-1,1):
 box('Lip',leafw/2,s*.023,.137,leafw-.027,.004,.218,.001)
 box('Buffed',leafw-.09,s*.028,.954,.054,.009,.176,.007)
 rod('Buffed',[(leafw-.084,s*.031,.956),(leafw-.084,s*.088,.957),(leafw-.172,s*.089,.955),(leafw-.188,s*.082,.955)],.009,10)
 for z in (.21,1.04,1.88):box('Lip',.022,s*.024,z,.041,.006,.078,.003)
coll('OfficeLeaf',leafw/2,0,1.034,leafw,.042,2.068)
mark('DOOR_SVC_OFFICE',4.582,13.50,.009);mark('TIP_SVC_OFFICE',4.582+leafw,13.5,.009)
# movable units local fronts are -Y. Steel control details and wire baskets.
def feet(w,d,top=.18):
 for x in (-w/2+.065,w/2-.065):
  for y in (-d/2+.055,d/2-.055):
   cyl('Galv',x,y,top*.60,.024,top*.8);lathe('Blacksteel',x,y,[(.008,.029,.029),(.024,.031,.031),(.047,.021,.021),(.075,.019,.019)],10)
def handle(x,y,z,length=.21):
 rod('Buffed',[(x-length/2,y,z),(x-length/2,y-.037,z),(x-length/2+.016,y-.045,z),(x+length/2-.016,y-.045,z),(x+length/2,y-.037,z),(x+length/2,y,z)],.009,8)
def dial(x,y,z,r=.030):
 rod('Black',[(x,y,z),(x,y-.025,z)],r,14);box('Cream',x,y-.027,z+r*.39,r*.20,.003,r*.53,.001)
def basket(x,y,z,w=.235,d=.43):
 rim=rr(x,y,z,w,d,.012);rod('Buffed',rim+[rim[0]],.0048)
 base=rr(x,y,z-.16,w*.83,d*.85,.010);rod('Buffed',base+[base[0]],.004)
 for j in range(10):
  a=(j/9-.5)*(w-.018);rod('Galv',[(x+a,y-d*.478,z),(x+a*.85,y-d*.419,z-.15),(x+a*.85,y+d*.419,z-.15),(x+a,y+d*.477,z)],.0018,4)
 for j in range(13):
  b=(j/12-.5)*(d-.018);rod('Galv',[(x-w*.487,y+b,z),(x-w*.409,y+b*.85,z-.15),(x+w*.409,y+b*.85,z-.15),(x+w*.488,y+b,z)],.0017,4)
 for a in (-.053,.053):rod('Galv',[(x+a,y+d*.49,z-.05),(x+a,y+d*.53,z+.02),(x+a*.60,y+d*.65,z+.10),(x+a*.42,y+d*.84,z+.10)],.0045)
 rod('Teal',[(x,y+d*.70,z+.10),(x,y+d*.99,z+.10)],.014,9)
def fryer(id,x,y,hands=2):
 group('SVC_Vat_'+id,x,y,0,pi/2)
 w=.73;d=.86;feet(w,d)
 box('Steel',0,0,.448,w,d,.592,.018);box('Blacksteel',0,-.426,.48,w-.043,.018,.50,.006)
 box('Steel',0,-.443,.401,w-.068,.020,.383,.012);handle(-.185,-.456,.52,.138)
 box('Black',0,-.446,.676,w-.06,.032,.123,.007)
 for t in [-.21,-.055,.126]:dial(t,-.462,.689,.022)
 box('Amber',.267,-.464,.695,.031,.006,.012,.002)
 # Actual open depressed vat: rim and low surface, never a slab across the opening.
 for q in (-1,1):box('Buffed',q*(w/2-.032),0,.850,.063,d,.115,.008)
 for q in (-1,1):box('Steel',0,q*(d/2-.035),.855,w-.10,.068,.107,.008)
 bowl('Steel',0,0,.882,w-.078,d-.074,.116,.045);box('Oil',0,0,.782,w-.201,d-.184,.009,.008)
 box('Steel',0,d*.485,1.025,w,.077,.327,.015)
 rod('Buffed',[(-w*.45,d*.446,1.144),(w*.45,d*.446,1.144)],.012,8)
 for xp in (-.15,.15):basket(xp,.008,.951)
 coll('Vat_'+id,0,-.005,.53,w,.88,.97)
def drain(x,y):
 group('SVC_HeatedLanding',x,y,0,pi/2)
 w=.80;d=.82;feet(w,d)
 box('Steel',0,0,.50,w,d,.634,.016);box('Blacksteel',0,-d*.51,.484,w-.12,.015,.48,.012)
 box('Steel',0,0,.835,w+.015,d+.015,.077,.012)
 # raised well lip and the perforated, sloped rack insert
 for s in (-1,1):box('Steel',s*w*.49,0,.929,.021,d,.151,.006)
 box('Steel',0,.397,.94,w,.023,.20,.006)
 for i in range(17):
  yy=-.348+i*.041;rod('Buffed',[(-.344,yy,.904),(.344,yy,.904)],.005,6)
 for k in (-1,1):
  rod('Buffed',[(k*.341,.29,.88),(k*.341,.29,1.397),(k*.341,.25,1.457),(k*.341,.19,1.489),(k*.341,-.14,1.489)],.015)
 box('Steel',0,-.01,1.50,w,.25,.082,.022);box('Light',0,-.05,1.456,.62,.050,.009,.003)
 coll('Landing',0,0,.531,w,d,.97)
def rangeGriddle(x,y):
 group('SVC_FlatTop_SheetPan',x,y,0,pi/2);w=1.05;d=.81;feet(w,d,.255)
 box('Steel',0,0,.488,w,d,.495,.018);box('Blacksteel',0,0,.812,w,d,.095,.009);box('Steel',0,-.386,.719,w,.091,.143,.012)
 for xp in (-.36,-.10,.16,.38):dial(xp,-.444,.718)
 for s in (-1,1):box('Steel',s*(w*.5-.008),.024,.943,.016,.79,.217,.006)
 box('Steel',0,.403,.963,w,.025,.257,.008)
 box('Black',0,-.14,.323,w*.69,.51,.037,.005);handle(.32,-.427,.58,.164)
 coll('Griddle',0,0,.565,w,d+.03,.87)
def bench(id,x,y,a,w=1.65,d=.70):
 group('SVC_Bench_'+id,x,y,0,a)
 box('Steel',0,0,.916,w,d,.058,.014)
 for xp in (-w*.5+.065,w*.5-.065):
  for yp in (-d*.5+.06,d*.5-.06):
   cyl('Galv',xp,yp,.52,.019,.77);cyl('Rubber',xp,yp,.093,.037,.075,10);cyl('Blacksteel',xp,yp,.055,.030,.052,10)
 box('Galv',0,0,.263,w-.08,d-.08,.037,.010)
 coll('Bench_'+id,0,0,.50,w-.025,d-.018,.90)
def pan(x,y,z,w,d,h):
 # nested gastronorm pan lips, rounded rectangular and hollow
 bowl('Buffed',x,y,z+h,w,d,h-.006,.028)
 rim=rr(x,y,z+h+.003,w+.014,d+.014,.031);rod('Lip',rim+[rim[0]],.004,6)
def pot(x,y,z,r=.12,h=.19):
 lathe('Steel',x,y,[(z+.009,r*.84,r*.84),(z+.026,r*.94,r*.94),(z+h,r,r),(z+h+.008,r+.006,r+.006),(z+h-.004,r-.007,r-.007),(z+.034,r*.88,r*.88)],22)
 for a in (-1,1):rod('Blacksteel',[(x+a*r*.88,y-.038,z+h*.71),(x+a*(r+.048),y-.036,z+h*.75),(x+a*(r+.048),y+.036,z+h*.75),(x+a*r*.88,y+.038,z+h*.71)],.007,6)
def vent():
 group('SVC_TypeI_HoodAndBaffles',-6.46,13.50,0,pi/2)
 w=5.92;d=1.03
 # folded-back hood cross section, not tiled strip across whole ceiling
 cx=[(-.64,1.985),(-.64,2.154),(-.18,2.585),(.49,2.585),(.49,2.31),(-.28,2.017)]
 vs=[(q*w/2,yy,zz) for q in (-1,1) for yy,zz in cx];n=len(cx)
 mesh('Steel',vs,[tuple(reversed(range(n))),tuple(range(n,2*n))]+[(j,(j+1)%n,n+(j+1)%n,n+j) for j in range(n)])
 for xp in [-2.4,-1.2,0,1.2,2.4]:
  box('Blacksteel',xp,.075,2.11,1.151,.48,.031,.007)
  for k in range(14):box('Lip',xp-.515+k*.079,.071,2.085,.024,.467,.026,.008)
  box('Light',xp,-.43,2.005,.378,.037,.017,.007)
 for xp in (-1.89,1.69):box('Galv',xp,.258,2.69,.67,.40,.25,.012)
 group('SVC_SteelBacksplash',-6.973,13.51,0)
 for j in range(5):box('Steel',0,-2.36+j*1.18,1.508,.020,1.169,1.652,.001)
def rinse(x,y):
 group('SVC_TripleCompartment_Sink',x,y)
 w=2.65;d=.765;feet(w,d,.839)
 for sign in (-1,1):box('Steel',0,sign*(d/2-.027),.898,w,.053,.064,.008)
 box('Steel',0,.383,1.052,w,.025,.35,.006)
 for xp in (-.81,0,.81):
  bowl('Buffed',xp,0,.925,.748,.685,.256,.048)
  box('Blacksteel',xp,0,.681,.083,.086,.009,.012)
 for aa in [-1.23,-.407,.407,1.23]:box('Steel',aa,0,.908,.063,d-.04,.042,.006)
 for xp in (-.405,.403):
  rod('Buffed',[(xp,.338,1.047),(xp,.302,1.16),(xp,.268,1.216),(xp,.17,1.244),(xp,.05,1.244),(xp,.015,1.217),(xp,.01,1.17)],.012,10)
  for sign in (-1,1):
   rod('Buffed',[(xp+sign*.09,.357,1.052),(xp+sign*.09,.291,1.052)],.019,8)
   rod('Blacksteel',[(xp+sign*.09,.29,1.052),(xp+sign*.128,.27,1.094)],.006,6)
 coll('Sink',0,0,.48,w,d,.92)
def fridge(x,y):
 group('SVC_ReachInChiller',x,y)
 w=1.49;d=.83;feet(w,d,.156)
 box('Steel',0,0,1.084,w,d,1.914,.033)
 for xp in (-.365,.365):
  box('Black',xp,-.425,.962,.710,.033,1.53,.014);box('Steel',xp,-.451,.966,.692,.028,1.507,.017)
  xx=xp+(.267 if xp<0 else -.267)
  rod('Blacksteel',[(xx,-.472,1.088),(xx,-.505,1.063),(xx,-.514,.877),(xx,-.502,.857),(xx,-.472,.853)],.017,10)
 for xp in (-.36,.32):
  box('Blacksteel',xp,-.42,1.852,.57,.018,.197,.014)
  for j in range(6):box('Lip',xp,-.433,1.777+j*.027,.528,.018,.007,.002)
 box('Black',.58,-.432,1.976,.116,.012,.049,.004);box('LCD',.581,-.439,1.974,.078,.004,.018)
 coll('Refrigerator',0,-.008,1.043,w,d+.08,2.03)
def storagecarton(x,y,z,w=.39,d=.31,h=.26,pack=0):
 box('Kraft',x,y,z+h/2,w,d,h,.009)
 box('Tape',x,y,z+h+.0008,.044,d-.019,.002)
 box('Tape',x,y-d/2-.001,z+h*.86,.044,.002,h*.25)
 box('Parchment',x+w*.19,y-d*.5-.002,z+h*.49,w*.32,.002,h*.23,.001)
 # quiet labels with markings, no fictitious period product codes
 for k in range(4):box('Ink',x+w*.19,y-d*.5-.0034,z+h*(.439+k*.031),w*(.20-.025*(k%2)),.001,.0017)
for ident,yy in [('A',11.58),('B',12.35)]:fryer(ident,-6.49,yy)
drain(-6.48,13.165);rangeGriddle(-6.48,14.154)
bench('HotPrep',-6.51,15.581,pi/2,1.62,.78)
pan(-.34,.04,.946,.56,.47,.12);pot(.39,.12,.945)
vent();rinse(-5.65,17.69);fridge(1.77,17.58)
bench('CentrePrep',-.41,13.65,0,1.86,.81)
box('Parchment',-.28,.022,.962,.84,.496,.035,.01);pan(.50,.055,.947,.43,.42,.094)
for xx in [-.56,.045]:pot(xx,.04,.282,.112,.166)
# two-sided pass-shelf positioned behind the dining service opening -4.30..-1.30
group('SVC_OrderPassAndGantry',-2.80,9.79)
box('Steel',0,0,.971,2.76,.635,.066,.012)
for q in (-1,1):
 for t in (-1,1):cyl('Lip',q*1.267,t*.253,.493,.024,.905)
for q in (-1,1): rod('Buffed',[(q*1.23,-.18,.997),(q*1.23,-.18,1.474),(q*1.23,-.11,1.543),(q*1.23,.193,1.543)],.016,8)
box('Steel',0,.025,1.564,2.57,.428,.059,.012);box('Light',0,-.064,1.528,2.18,.033,.011,.002)
for i in range(4):box('Darkred',-.74,.018,1.013+i*.015,.455,.338,.013,.022)
coll('PassTable',0,0,.50,2.74,.63,.94)
mark('SFX_HOOD',-6.11,13.35,2.02);mark('SFX_FRIDGE',1.68,17.72,1.83)
