"""Breakfast table • porcelain, Windsor chairs and leaded glass."""
from pathlib import Path
src=Path(__file__).parent
common=(src/'furniture.py').read_text(encoding="utf-8-sig")
exec(common[:common.index('def seat_pad(')])
dst=dst.with_name('Dining.blend')
sc.name='Dining | White house'
T=transform((0,4.25,.13))
tools=(src/'rocker.py').read_text(encoding='utf-8-sig')
exec(tools[tools.index('def follow('):tools.index('def button(')])
china=mat('China','eee3cd',.27)
flatware=mat('Sterling','d2cdbd',.25,.92)
lead=mat('Lead','5e4430',.34,.66)
coffee=mat('Coffee','2f1908',.22)
glow=mat('Glow','ffd08c',.26)
brass=gold
bs=glow.node_tree.nodes.get('Principled BSDF')
bs.inputs['Emission Color'].default_value=col('ffba58')
bs.inputs['Emission Strength'].default_value=3.0
apple=mat('Fruit','9e2516',.4)
orange=mat('Citrus','cf701b',.62)
collection('01 • Pedestal')
turn('Spindle',T,[(.087,.043),(.099,.05),(.104,.066),(.104,.088),(.115,.103),(.109,.13),(.082,.14),(.081,.158),(.084,.166),(.077,.176),(.064,.207),(.056,.25),(.057,.282),(.061,.32),(.069,.347),(.073,.383),(.097,.428),(.103,.449),(.104,.467),(.093,.5),(.082,.512),(.058,.524),(.056,.537),(.079,.544),(.082,.555),(.071,.561),(.071,.583),(.102,.595),(.129,.641),(.156,.679),(.221,.703)],oak,n=48)
for j in range(4):
    t=T@transform(angles=(0,0,j*90))
    p=[(.05,0,.165),(.15,0,.156),(.263,0,.11),(.368,0,.079),(.437,0,.074),(.476,0,.059),(.483,0,.046)]
    rail('Claw',follow(p),.044,.034,t=t)
    turn('Foot',t@transform((.481,0,0)),[(.038,0),(.04,.012),(.039,.032),(.037,.045),(.032,.065)],oak,n=20)
    turn('Ferrule',t@transform((.481,0,0)),[(.039,.006),(.041,.011),(.04,.017)],gold,n=20)
turn('Table | apron',T,[(.58,.623),(.585,.634),(.582,.638),(.58,.691),(.599,.694),(.606,.703)],oak,n=72)
turn('Table | rim',T,[(.671,.697),(.698,.701),(.703,.708),(.701,.717),(.711,.719),(.72,.728),(.72,.744),(.714,.754),(.682,.757)],oak,n=96)
# top cap on turned pieces uses explicit planar UV
for r in [.657,.662]:
    tube('Ring | inlay',piping,T,[(r*cos(tau*j/96),r*sin(tau*j/96),.757) for j in range(96)],.0013)
for j,a in enumerate((45,135,225,315)):
    collection('0'+str(j+2)+' • Windsor')
    t=T@transform(angles=(0,0,a))@transform((.909 if j==1 else .882,0,0),(0,0,[4,-7,0,-1][j]))
    block('Seat',oak,t@transform((0,0,.427)),(.428,.446,.049),.022,(3,3,2),edge=4)
    for x in [-1,1]:
        for y in [-1,1]:
            f=t@transform((x*.191,y*.19,.0),(5*y,-4*x,0))
            turn('Leg',f,[(.014,0),(.016,.006),(.016,.021),(.013,.029),(.013,.057),(.015,.092),(.019,.121),(.019,.126),(.018,.138),(.018,.206),(.021,.219),(.019,.229),(.016,.241),(.014,.271),(.015,.292),(.019,.32),(.024,.331),(.024,.353),(.018,.379),(.02,.408),(.024,.42)],oak,n=14)
        rail('Stretcher',[(x*.18,-.18,.167),(x*.18,.18,.167)],.011,.011,10,(0,0,1),t=t)
    for y in [-1,1]:
        rail('H brace',[(-.177,y*.176,.149),(.177,y*.176,.149)],.012,.012,t=t)
    curve=[]
    for i in range(17):
        z=.431+i/16*.32
        curve.append((.169+.135*(z-.44),-.188,z))
    for i in range(1,33):
        a0=pi*i/32
        z=.751+.188*sin(a0)
        curve.append((.169+.135*(z-.44)+.019*sin(a0),-.188*cos(a0),z))
    for i in range(1,17):
        z=.751-i/16*.32
        curve.append((.169+.135*(z-.44),.188,z))
    rail('Bow',curve,.015,.016,12,(1,0,0),t=t)
    for i in range(-3,4):
        y=i*.045
        k=sqrt(1-(y/.188)**2)
        h=.751+.188*k
        q=.169+.135*(h-.44)+.019*k
        base=(.179,y,.443)
        d=V((q,y,h))-V(base)
        length=d.length
        f=t@transform(base)@d.to_track_quat('Z','Y').to_matrix().to_4x4()
        turn('Spindle',f,[(.009,.0),(.01,.014),(.009,length*.18),(.007,length*.53),(.008,length*.69),(.013,length*.74),(.012,length*.81),(.009,length*.86),(.008,length)],oak,n=10)
    # Place setting aligned with chair
    collection('0'+str(j+6)+' • Place setting')
    f=T@transform((0,0,.758),(0,0,a))@transform((.441,0,0))
    block('Mat',fern,f@transform((0,0,.001)),(.34,.463,.002),.0008,(1,1,1),edge=1)
    turn('Porcelain',f,[(.065,.003),(.067,.009),(.094,.011),(.122,.023),(.131,.025),(.132,.029),(.129,.031),(.123,.031),(.121,.03),(.114,.028),(.092,.014),(.08,.013)],china,{'extra':[celadon,gold],6:1,8:2,9:1},44)
    block('Napkin',ivory,f@transform((0,-.161,.005)),(.214,.071,.005),.002,(1,1,1),edge=1)
    for side in [-1,1]:
        ft=f@transform((0,.162*side,.010 if side<0 else .004))
        block('Handle',flatware,ft@transform((.037,0,.002)),(.127,.012,.005),.002,(1,1,1),edge=2)
        if side==-1:
            block('Fork',flatware,ft@transform((-.036,0,.005),(0,14,0)),(.03,.022,.003),.001,(1,1,1),edge=1)
            for k in range(4):
                block('Tine',flatware,ft@transform((-.069,.0058*(k-1.5),.01),(0,5,0)),(.047,.003,.002),.0008,(1,1,1),edge=1)
        else:
            block('Blade',flatware,ft@transform((-.068,-.002,.002)),(.101,.016,.003),.001,(1,1,1),edge=2)
    if j in [0,2,3]:
        mt=f@transform((-.119,.18,.003),(0,0,j*33))
        cup=[(.033,0),(.038,.005),(.042,.013),(.045,.089),(.044,.094),(.04,.094),(.039,.09),(.037,.012),(.03,.011)]
        turn('Mug',mt,cup,china,{'extra':[rust,celadon],2:1,4:2,5:2},32)
        tube('Mug | handle',china,mt,[(.041+.029*sin(pi*k/18),0,.05+.027*cos(pi*k/18)) for k in range(19)],.005,8,False)
        if j==2:turn('Coffee',mt,[(.038,.065),(.039,.068)],coffee,n=32)
collection('10 • Fruit')
turn('Bowl',T@transform((0,0,.758)),[(.072,0),(.076,.007),(.072,.014),(.099,.021),(.122,.032),(.144,.055),(.165,.102),(.161,.105),(.155,.104),(.143,.082),(.121,.049),(.102,.034),(.065,.024)],celadon,{'extra':[gold,china],2:1,7:1,8:2,9:2,10:2,11:2,12:2},48)
for i in range(10):
    a=tau*i/(6 if i<6 else 4)+.43
    r=.094 if i<6 else .067
    z=.833 if i<6 else .893
    t=T@transform((r*cos(a),r*sin(a),z),(10*i,6*i,17*i))
    turn('Fruit',t,[(.009,-.038),(.018,-.04),(.027,-.036),(.038,-.023),(.041,-.006),(.04,.014),(.035,.027),(.027,.035),(.021,.037),(.008,.031)],orange if i%3==0 else apple,n=16)
    turn('Stem',t,[(.002,.029),(.0015,.047)],shadow,n=6)
collection('11 • Hanging lamp')
t=T@transform((0,0,1.55))
turn('Canopy',t,[(.014,1.13),(.02,1.15),(.087,1.19),(.107,1.199),(.11,1.22)],lead,n=32)
turn('Chain | flex',t,[(.005,.308),(.005,1.151)],shadow,n=10)
for j in range(23):
    q=t@transform((0,0,.336+.036*j),(0,0,90*(j%2)))
    tube('Chain | link',lead,q,[(.013*cos(tau*i/16),0,.022*sin(tau*i/16)) for i in range(16)],.0025,5)
turn('Cap',t,[(.081,.278),(.085,.294),(.078,.3),(.039,.314),(.026,.315),(.023,.327),(.014,.337)],lead)
# Fluted stained glass with cast metal cames around each piece
N=12
def seg(i,u,j):
    a=tau*(i+u)/N
    r=[.309,.309,.307,.292,.23,.157,.075][j]
    z=[.018,.027,.093,.132,.211,.265,.29][j]
    z-=sin(pi*u)*[.022,.022,-.033,0,0,0,0][j]
    return (r*cos(a),r*sin(a),z)
for i in range(N):
    for j in range(6):
        vs=[];fs=[]
        for k in range(9):
            vs.extend([seg(i,k/8,j),seg(i,k/8,j+1)])
            l=k*2
            if k:fs.extend([(l-2,l,l+1,l-1),(l-1,l+1,l,l-2)])
        add('Amber',vs,fs,glow if j!=0 else lead,t,False)
    for j in [0,2,3,4,6]:
        tube('Leaded arch',lead,t,[seg(i,k/8,j) for k in range(9)],.0034,6,False)
    tube('Rib',lead,t,[seg(i,0,j) for j in range(7)],.0035,6,False)
turn('Diffuser',t,[(.295,.10),(.296,.104)],glow,n=48)
for ob in sc.objects:ob.select_set(False)
for m in list(bpy.data.materials):
    if not m.users:bpy.data.materials.remove(m)
bpy.context.view_layer.update()
print('mesh count',len(sc.objects),'triangles',sum(sum(len(f.vertices)-2 for f in ob.data.polygons) for ob in sc.objects))
bpy.ops.wm.save_as_mainfile(filepath=str(dst),compress=True)
if '--preview' in sys.argv:
    preview=common[common.index("    collection('Preview')"):common.index("    expose('front'")]
    exec("if True:\n"+preview.replace('(0,0,-.025)','(0,0,.105)').replace('(.1,','(.1,'))
    sc.render.resolution_x=1024
    sc.render.resolution_y=904
    sc.cycles.samples=6
    light((2,6,3),260,2,(1.,.86,.68))
    expose('dining',(1.2,.7,1.7),(0,4.25,1.05),43)

