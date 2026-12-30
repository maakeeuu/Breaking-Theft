# Packaging and storeroom. Carton creases, formed rims and stacked nested paper cups.
def paperCup(x,y,z,scale=1):
 a=scale
 pr=[(0,.026),(.004,.0276),(.009,.027),(.147,.044),(.153,.0456),(.156,.0452),(.157,.0438),(.152,.0427),(.016,.025)]
 lathe('Paper',x,y,[(z+t*a,b*a,b*a) for t,b in pr],24)
 # one-sided ink face, slightly curved tangent frames; exact original logo applied via shared asset only if supplied.
 stamp('PaperPrint',x,y,z+.046*a,.068*a,.079*a,.0329*a,.0419*a)
def paperBag(x,y,z,s=1):
 w=.193*s;d=.105*s;h=.260*s
 corners=[(-w/2,-d/2),(w/2,-d/2),(w/2,0),(w/2,d/2),(-w/2,d/2),(-w/2,0)]
 rings=[]
 for k,t in enumerate([0,.09,.81,1]):
  layer=[]
  for j,(xx,yy) in enumerate(corners):
   fac=.71 if j in (2,5) and k>=2 else .96 if k==0 else 1
   layer.append((x+xx*fac,y+yy*.98,z+t*h+(.004*s if j%2 and k==3 else 0)))
  rings.extend(layer)
 fs=[(i*6+j,i*6+(j+1)%6,(i+1)*6+(j+1)%6,(i+1)*6+j) for i in range(3) for j in range(6)]
 mesh('Kraft',rings,fs+[tuple(range(5,-1,-1))]);stamp('KraftPrint',x,y-d*.504,z+.068*s,.119*s,.134*s)
def rack(id,x,y,ang,w=1.36,d=.49,filled=True):
 group('SVC_WireRack_'+id,x,y,0,ang)
 for xp in (-w/2+.026,w/2-.026):
  for yp in (-d/2+.027,d/2-.027):
   cyl('Galv',xp,yp,1.215,.018,2.41,12);cyl('Rubber',xp,yp,.032,.027,.059,10)
 for j,z in enumerate([.183,.685,1.182,1.68,2.16]):
  for yp in (-d/2+.014,d/2-.014):
   rod('Galv',[(-w/2,yp,z-.026),(w/2,yp,z-.026)],.006,6)
   rod('Galv',[(-w/2,yp,z+.010),(w/2,yp,z+.010)],.006,6)
  for n in range(21):
   xp=-w*.47+.94*w*n/20;rod('Lip',[(xp,-d*.48,z+.01),(xp,d*.48,z+.01)],.0035,4)
  for yp in (-d*.22,0,d*.22):rod('Galv',[(-w*.48,yp,z),(w*.48,yp,z)],.005,6)
  if filled:
   for q in range(3):
    xxx=(q-1)*w*.301;zp=z+.024
    if (q+j)%4!=1:storagecarton(xxx,.001,zp,w*.251,d*.78,.195+(.04*((q+j)%3)))
    elif j in (3,4):
     for i in range(6): paperCup(xxx,.012,zp+i*.011,.73)
    else:
     for i in range(4):box('Paper',xxx,.005,zp+.013+i*.023,w*.204,d*.696,.023,.003)
 coll('Rack_'+id,0,0,1.10,w,d,2.17)
rack('OfficeSide',3.043,16.56,pi/2,1.57,.425)
rack('Alcove',-.23,20.10,pi,2.27,.525)
# Keep paper items at order pass, not carpeting branded props all over a kitchen.
group('SVC_WrappedToGo',-2.80,9.79)
paperBag(.76,.042,1.001,.85);paperCup(.29,.11,1.003)
for i in range(5):box('Paper',.13,-.11,1.002+i*.0018,.211,.106,.0015,.001)
# Utility desk: modest laminate top, warm gray painted double pedestal, replaceable rails.
col='GusOffice'
group('SVC_Gus_ManagerDesk',5.38,15.88,0,pi)
w=1.59;d=.772
box('Wood',0,0,.739,w,d,.039,.011);box('Blacksteel',0,.312,.493,w-.067,.030,.363,.004)
for x in (-.551,.551):
 box('MidGrey',x,-.017,.362,.377,.66,.657,.015)
 for q in range(3):
  box('Teal',x,-.352,.177+q*.206,.344,.020,.178,.009);handle(x,-.366,.240+q*.206,.127)
 for yy in (-.269,.26):
  for dx in (-.126,.126):cyl('Black',x+dx,yy,.045,.018,.082,8)
coll('Desk',0,0,.374,w,d,.737)
def blotter():
 box('Teal',.12,-.037,.765,.626,.381,.007,.004)
 for j in range(4): box('Paper',.398-j*.003,.017+j*.003,.768+j*.0018,.201,.254,.0017,.00045)
 for j in range(8):box('MidGrey',.40,.105-j*.017,.775,.135 if j%3 else .101,.0013,.0007)
 box('Darkred',.56,-.11,.769,.063,.146,.008,.003)
blotter()
def monitor(x,y,z):
 # Windowed-era bulky 4:3 pedestal display, no modern widescreen or frameless bezel.
 box('Black',x,y,z+.016,.268,.200,.025,.018);box('Blacksteel',x,y+.015,z+.097,.095,.074,.164,.015)
 box('Black',x,y,z+.275,.417,.108,.334,.022);box('Blacksteel',x,y+.064,z+.27,.35,.056,.247,.028)
 for q in range(11):box('MidGrey',x-.115+q*.023,y+.094,z+.31,.008,.003,.041,.002)
 box('Vinyl',x,y-.057,z+.28,.382,.004,.293,.007)
 box('LCD',x,y-.061,z+.281,.35,.003,.25,.002)
 box('MidGrey',x+.136,y-.065,z+.127,.017,.003,.004,.001)
 rod('Black',[(x,y+.086,z+.196),(x+.07,y+.127,z+.079),(x+.11,y+.10,z+.014),(x+.22,y+.18,z+.014)],.0038,6)
def keyboard(x,y,z):
 box('Keycap',x,y,z+.010,.347,.128,.021,.015)
 for j,count in enumerate((14,14,13,12)):
  for k in range(count):
   xx=x-.151+k*.023
   box('Black',xx,y+.044-j*.023,z+.026,.018,.016,.006,.003)
 box('Black',x-.014,y-.049,z+.024,.116,.015,.006,.002)
 # Cable and old optical mouse; no visible invented app interface.
 rod('Black',[(x+.129,y+.067,z+.014),(x+.174,y+.104,z+.004),(x+.162,y+.143,z+.005)],.0026,5)
 lathe('Black',x+.223,y+.012,[(z+.005,.022,.040),(z+.014,.023,.043),(z+.027,.019,.04),(z+.038,.012,.025)],16)
 rod('MidGrey',[(x+.224,y+.009,z+.038),(x+.224,y+.027,z+.034)],.0025,5)
def deskphone(x,y,z):
 # conventional late-1990s/2000s push-button office set; model/brand not verified.
 box('Keycap',x,y,z+.028,.194,.164,.051,.014)
 box('Black',x+.029,y+.029,z+.056,.104,.052,.009,.005);box('LCD',x+.029,y+.030,z+.061,.084,.031,.003,.002)
 for j in range(4):
  for k in range(3):
   box('Cream',x+.001+k*.026,y+.001-j*.016,z+.056,.019,.011,.007,.002)
 rod('Black',[(x-.065,y-.055,z+.078),(x-.067,y-.037,z+.099),(x-.067,y+.045,z+.104),(x-.065,y+.066,z+.081)],.0155,10)
 for yy in (-.056,.065):box('Black',x-.065,y+yy,z+.071,.059,.046,.032,.009)
 pts=[]
 for j in range(64):
  t=j/63;pts.append((x-.095-.026*sin(pi*t)+.0025*cos(16*pi*t),y+.062-.109*t+.002*sin(16*pi*t),z+.019+.005*cos(16*pi*t)))
 rod('Black',pts,.0019,4)
def mug(x,y,z):
 lathe('Whiteware',x,y,[(z+.003,.029,.028),(z+.013,.033,.032),(z+.087,.037,.036),(z+.093,.0375,.036),(z+.094,.034,.033),(z+.020,.029,.028)],22)
 rod('Whiteware',[(x+.032,y,z+.072),(x+.050,y,z+.078),(x+.059,y,z+.069),(x+.058,y,z+.043),(x+.049,y,z+.031),(x+.034,y,z+.035)],.0047,8)
 stamp('MugPrint',x,y,z+.020,.052,.061,.0339,.0371,1)
def inbox(x,y,z):
 for j in range(2):
  zz=z+j*.046
  box('Blacksteel',x,y,zz+.006,.22,.266,.009,.003)
  for sg in (-1,1):box('Blacksteel',x+sg*.105,y,zz+.027,.006,.269,.044,.002)
  box('Blacksteel',x,y+.132,zz+.027,.207,.007,.04,.003)
  for i in range(3):box('Paper',x+i*.001,y-.003+i*.001,zz+.013+i*.0022,.196,.249,.0018,.0006)
monitor(-.491,.111,.759);keyboard(-.419,-.141,.759);deskphone(.624,.09,.759);mug(.18,.21,.759);inbox(-.005,.153,.759)
# period candy-bar/flip sized phone on the desk, right of pad, not a modern smartphone
box('Black',.54,-.205,.773,.046,.081,.017,.006);box('LCD',.54,-.19,.783,.032,.026,.002)
for j in range(4):box('Keycap',.54,-.210-j*.006,.784,.033,.0027,.001)
# antique goose-neck, shade on side table like original screen still
group('SVC_SideTable_TaskLight',6.42,17.145)
box('Wood',0,0,.708,.751,.42,.040,.009)
for s in (-1,1):
 for k in (-1,1):box('Blacksteel',s*.318,k*.157,.356,.026,.026,.696,.002)
lathe('Darkred',0,0,[(.73,.100,.083),(.739,.103,.086),(.752,.071,.061),(.765,.027,.025)],22)
rod('Lip',[(0,0,.761),(0,0,.89),(0,-.013,.928),(0,-.04,.961),(0,-.071,.966)],.007,8)
lathe('Enamel',0,-.079,[(.935,.091,.058),(.944,.091,.060),(.981,.061,.041),(.993,.037,.026)],20)
coll('SideTable',0,0,.361,.745,.412,.713)
# Bookcase behind manager; oak laminate, folders & reference binders with blank period labels.
group('SVC_Manager_FileShelf',5.265,17.845,0,0)
w=1.55
for s in (-1,1):box('Wood',s*(w*.5-.016),0,.973,.032,.371,1.945,.005)
box('Wood',0,.169,1.008,w-.05,.023,1.873,.002)
for z in [.07,.485,.907,1.33,1.775,1.939]:box('Wood',0,0,z,w,.377,.026,.003)
for lev,zz in enumerate([.083,.498,.920,1.343]):
 for j in range(8 if lev<3 else 6):
  bx=-.66+j*(.142 if lev<3 else .154)
  mat=('Burgundy','Burgundy','CardBlue','Teal','Cream')[(lev+j//2)%5];wh=.058+(j%3)*.008;ht=.242+.018*((j+lev)%5)
  box(mat,bx,-.013,zz+ht*.5,wh,.230+.012*(j%2),ht,.003)
  box('Paper',bx,-.137-(j%2)*.006,zz+ht*.57,wh*.62,.004,.069,.0005)
  box('Ink',bx,-.140-(j%2)*.006,zz+ht*.59,wh*.45,.001,.002)
  box('MidGrey',bx,-.14-(j%2)*.006,zz+.038,.016,.002,.013,.002)
coll('FileShelf',0,0,.986,w,.375,1.945)
def officechair():
 group('SVC_Gus_TaskChair',5.38,16.75,0,0)
 for i in range(5):
  a=i*2*pi/5-pi/2;X,Y=cos(a),sin(a);rod('Blacksteel',[(0,0,.171),(.12*X,.12*Y,.15),(.252*X,.252*Y,.102)],.016,7)
  rod('Rubber',[(.254*X-.018,.254*Y,.072),(.254*X+.018,.254*Y,.072)],.037,10)
 cyl('Blacksteel',0,0,.267,.032,.219,16);cyl('Lip',0,0,.344,.019,.123,14)
 box('Vinyl',0,0,.433,.464,.438,.083,.036)
 box('Blacksteel',0,.172,.661,.121,.043,.387,.010)
 # Cast foam pad, trapezoid shoulders and lower lumbar bulge, with a lightly inset stitched seam.
 rrings=[(.504,.174,.034,.154),(.534,.201,.048,.161),(.64,.220,.054,.190),(.78,.223,.048,.211),(.915,.210,.044,.232),(.967,.185,.033,.243),(.979,.144,.024,.242)]
 vs=[];n=24
 for level,rx,ry,cy in rrings:
  for i in range(n):
   a=2*pi*i/n;cx=cos(a);sy=sin(a)
   vs.append((rx*math.copysign(abs(cx)**.55,cx), cy+ry*math.copysign(abs(sy)**.64,sy),level))
 faces=[(j*n+i,j*n+(i+1)%n,(j+1)*n+(i+1)%n,(j+1)*n+i) for j in range(len(rrings)-1) for i in range(n)]
 mesh('Vinyl',vs,faces+[tuple(reversed(range(n))),tuple(range(len(vs)-n,len(vs)))],True)
 for s in (-1,1):rod('Black',[(s*rx*.84,cy-ry*.68,level) for level,rx,ry,cy in rrings[1:-1]],.0019,5)
 for sg in (-1,1):
  rod('Blacksteel',[(sg*.186,.104,.462),(sg*.230,.108,.527),(sg*.239,.070,.655),(sg*.239,-.091,.655)],.010,8)
  box('Vinyl',sg*.239,-.009,.665,.050,.208,.030,.009)
 coll('ManagerChair',0,0,.249,.448,.415,.453)
officechair();mark('SEAT_SVC_MANAGER',5.38,16.75,.475);mark('FACE_SVC_MANAGER',5.38,16.45,.475)
# guest, movable by real people, stays a static chair in this scene.
group('SVC_VisitorChair',4.895,15.03,0,pi+.20)
box('Vinyl',0,0,.434,.425,.385,.054,.021)
for s in (-1,1):
 rod('Blacksteel',[(s*.185,-.15,.011),(s*.175,-.123,.421),(s*.175,.144,.430),(s*.187,.171,.806)],.013,8)
 rod('Blacksteel',[(s*.176,.124,.419),(s*.190,.163,.010)],.013,8)
box('Vinyl',0,.171,.700,.415,.051,.188,.021)
coll('VisitorChair',0,0,.228,.420,.378,.452)
mark('SEAT_SVC_VISITOR',4.895,15.03,.461);mark('FACE_SVC_VISITOR',4.8354,15.324,.461)
