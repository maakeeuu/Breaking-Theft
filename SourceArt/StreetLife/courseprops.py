"""Course furniture with separable, reusable bases for street impacts."""
from causeway import *

def foot(g,w=.73,r=.061):
    # Cast tyre base with bevel and stacked collar.
    for h,size in ((.049,w),(.096,w*.878)):
        g.block('Tyre',(0,0,h),(size*.81,size,.088),.037,segments=2)
    g.rod('Dark',(0,0,.123),(0,0,.155),r*1.73,15)

def workzone(kit):
    g=Part()
    lathe(g,['Tyre','Dark','Tyre','Vermilion','Vermilion','Enamel','Vermilion','Enamel',
        'Vermilion','Enamel','Vermilion','Vermilion','Vermilion','Vermilion'],(0,0,0),Z,
        [(0,.325),(.026,.354),(.078,.352),(.098,.345),(.134,.295),(.268,.289),(.409,.282),
        (.532,.273),(.667,.256),(.792,.253),(.906,.247),(.968,.244),(.997,.223),(1,.187),(1.044,.182)],22,True)
    g.path('Vermilion',[(0,-.116,1.016),(0,-.105,1.124),(0,-.076,1.137),(0,.075,1.137),(0,.109,1.121),(0,.112,1.01)],.019,7)
    put(kit,'Drum',g,hidden=True,angle=31)
    kit.box('Prop_Drum',(0,0,.524),(.532,.532,1.041))
    for k in ('Vermilion','Green'):
        g=Part()
        g.block('Tyre',(0,0,.04),(.378,.378,.08),.031)
        lathe(g,[k,k,'Enamel',k,'Enamel',k,k,k],(0,0,0),Z,[(.063,.166),(.097,.154),(.302,.112),(.452,.086),
                (.52,.073),(.654,.049),(.738,.034),(.745,.028),(.721,.015)],20)
        put(kit,'Cone'+k,g,hidden=True,angle=28)
        kit.box('Prop_Cone'+k,(0,0,.313),(.271,.271,.623))
    # Distance and gate number boards. Night reflectors are tiny lenses, not spot lights.
    for i in range(16):
        g=Part()
        foot(g,.645)
        g.beam('Tempered',(0,0,.142),(0,0,1.298),.062,.062)
        g.block('Galvanized',(0,0,1.039),(.047,.708,.708),.013,segments=1)
        for s in (-1,1):
            printface(g,16+i,(s*.026,0,1.039),Y*s*.681,Z*.681)
            g.rod('Reverse',(s*.025,0,1.345),(s*.037,0,1.345),.016,10)
            g.rod('Dark',(s*.025,0,.731),(s*.037,0,.731),.016,10)
        label='Number'+str(i+1) if i<8 else 'Distance'+str(25*(i-7))
        put(kit,label,g,hidden=True,angle=37)
        kit.box('Prop_'+label,(0,0,.659),(.307,.51,1.329))
    for i in range(8):
        g=Part()
        for side in (-1,1):
            y=1.144*side
            g.block('Tyre',(0,y,.07),(.776,.512,.167),.044)
            i_beam(g,'Tempered',(0,y,.118),(0,y,2.184),.124,.118)
            g.beam('Galvanized',(.287,y,.085),(.061,y,1.152),.038,.052)
            for h in (.28,.713,1.153):
                g.rod('Galvanized',(-.075,y,h),(-.093,y,h),.028,6)
            g.rod('Dark',(0,y,2.131),(0,y,2.227),.126,12)
            g.rod('CatEye',(0,y,2.226),(0,y,2.388),.092,16,end=.076)
        for h in (.447,1.048):
            g.block('Enamel',(0,0,h),(.084,3.126,.264),.01,segments=1)
            for k in range(9):
                dy=-1.477+k*.331
                g.face('Vermilion',[(-.045,dy+.301,h-.127),(-.045,dy+.125,h-.127),
                                     (-.045,dy,h+.127),(-.045,dy+.176,h+.127)])
        signage(g,(-.087,0,1.729),i,3.081,.779)
        put(kit,'Board'+str(i),g,hidden=True,angle=30)
        kit.box('Prop_Board'+str(i),(0,0,1.15),(.206,3.146,1.977))
    g=Part()
    # Radar enclosure. Hood over the lens, stainless bands, two conduit runs.
    g.block('Cast',(0,0,.146),(.884,.799,.304),.061)
    g.block('Tempered',(0,0,.324),(.401,.371,.078),.019)
    g.rod('Galvanized',(0,0,.367),(0,0,2.634),.117,12,end=.086)
    g.block('Yellow',(-.139,0,2.41),(.637,.627,.957),.068)
    g.block('Dark',(-.481,0,2.41),(.081,.526,.807),.026)
    for i in range(2):
        z=2.241+i*.384
        g.rod('Tempered',(-.519,0,z),(-.579,0,z),.154,24)
        g.rod('Midnight',(-.576,0,z),(-.596,0,z),.125,24)
        g.rod('Green' if i else 'Reverse',(-.596,0,z),(-.599,0,z),.091,24)
    g.block('Dark',(-.546,0,2.876),(.435,.687,.048),.016)
    for x in (-.166,.16):
        for y in (-.135,.135):g.rod('Dark',(x,y,.353),(x,y,.4),.027,6)
    for y in (-.04,.04):
        g.path('Midnight',[(.113,y,.384),(.121,y,1.446),(.13,y,1.69),(.036,y,1.962)],.014,8)
    for z in (.663,1.126,1.619):
        g.rod('Dark',(0,0,z),(0,0,z+.05),.128,12)
    put(kit,'Radar',g,hidden=True,angle=29)
    kit.box('Prop_Radar',(0,0,1.429),(.465,.427,2.864))
    # Portable traffic bollards and boards can be knocked away individually.
    for i,x in enumerate((-213,-143,-74,-22,-9.6,-2.962,6.42,14.4)):
        for k in (-1,1):
            kit.point('Both_Drum_'+str(i)+'_'+str(k),(x,k*(5.913 if i<4 else 4.322),0))
    for i in range(1,9):
        kit.point('Both_Distance'+str(i*25)+'_'+str(i),(20+25*i,-8.512,0))
    for j in range(4):
        kit.point('Only'+str(j)+'_Board'+str(j)+'_Entrance',(-230,-5.074,0))
        kit.point('Only'+str(j)+'_Board'+str(j)+'_Deck',(-9.45,7.193,0))
    # Use linked meshes for the review scene. Exported prop meshes are local
    # and shared by all courses, including the two handling pads.
    for i in range(4):
        for p in kit.points:
            if not (p['key'].startswith('Both_') or p['key'].startswith('Only'+str(i)+'_')):continue
            key=p['key'].split('_')[1]
            x,z,y=p['c']
            ob=bpy.data.objects.new(key+' station',bpy.data.objects[key].data)
            kit.scene.collection.objects.link(ob)
            ob.location=(x,y+i*SPACING,z)
        if i:
            ob=bpy.data.objects.new('Return lane',bpy.data.objects['Apron'].data)
            kit.scene.collection.objects.link(ob)
            ob.location=(0,i*SPACING,0)
