"""Visible interior architecture; datum belongs to the exterior slab, only one physical walking surface."""
def shift(n,x,y,z,w,d,h,mat,collision=True):
    box(mat,x,y,z,w,d,h)
    if collision:col('DIN_'+n,x,y,z,w,d,h)
def plane_r(m,x0,x1,y0,y1,z,up=True):
    p=[(x0,y0,z),(x1,y0,z),(x1,y1,z),(x0,y1,z)]
    face(m,p if up else p[::-1])
def menu_mat():
    key='Menu';name='LPD_Menu';SW[key]=('FFFFFF',0,.42,'',1)
    m=bpy.data.materials.new(name);m.diffuse_color=(1,1,1,1);m.use_nodes=True
    p=m.node_tree.nodes.get('Principled BSDF');q=m.node_tree.nodes.new('ShaderNodeTexImage');q.image=bpy.data.images.load(str(ART/'Textures/LPD_Menu.png'),check_existing=True);m.node_tree.links.new(q.outputs['Color'],p.inputs['Base Color'])
    m.node_tree.links.new(q.outputs['Color'],p.inputs['Emission Color']);p.inputs['Emission Strength'].default_value=.18;p.inputs['Roughness'].default_value=.58
    mats[key]=m
    catalog.append({'name':name,'baseColor':'#FFFFFF','baseMap':'Textures/LPD_Menu.png','metallic':0,'smoothness':.42,'emissionColor':'#FFFFFF','emissionIntensity':.18,'tileX':1,'tileY':1,'surface':'opaque','alpha':1})
def walls():
    # Match footprint cutouts at both recessed entrance corners.
    rects=[(-7.08,7.08,-3.39,9.35),(-7.08,-5.20,-4.91,-3.39),(-1.61,1.61,-4.91,-3.39),(5.20,7.08,-4.91,-3.39)]
    group('Dining architecture__CeramicEntranceAndDining');move(0,0,0)
    for x0,x1,y0,y1 in rects:plane_r('Ceramic',x0,x1,y0,y1,F)
    # Continuous ceiling sheet/metric tile pattern, split into the same plan. 2x4 and 2x2 lay-in panels.
    group('Dining architecture__LayInCeiling')
    for x0,x1,y0,y1 in rects:
        plane_r('WhitePanel',x0,x1,y0,y1,C,False)
        for k in range(-13,15):
            x=k*.6096
            if x0+.01<x<x1-.01:box('Ivory',x,(y0+y1)/2,C-.0025,.013,y1-y0,.005)
        for j in range(-8,14):
            y=j*1.2192
            if y0+.01<y<y1-.01:box('Ivory',(x0+x1)/2,y,C-.0026,x1-x0,.013,.005)
    # Below-sill colour band. Avoid all door apertures on vertical narrow returns.
    group('Dining architecture__Wainscot')
    for sign in (-1,1):
        for y0,y1 in [(-4.89,6.78)]:
            x=sign*7.045;span=y1-y0;yy=(y0+y1)/2
            box('Kick',x,yy,F+.045,.012,span,.09)
            box('BlueWall',x,yy,(F+.09+.755)/2,.014,span,.755-(F+.09))
            box('RedCap',x-sign*.005,yy,.804,.025,span,.097)
        for x0,x1,yy in ((sign*1.68,sign*5.18,-3.386),(sign*5.32,sign*7.045,-4.883)):
            xx=(x0+x1)/2;span=abs(x1-x0)
            box('Kick',xx,yy,F+.045,span,.016,.09);box('BlueWall',xx,yy,(F+.09+.755)/2,span,.016,.755-(F+.09))
            box('RedCap',xx,yy+.005,.804,span,.028,.097)
    for mat,z0,z1 in [('Kick',F,F+.09),('BlueWall',F+.09,.755),('RedCap',.755,.852)]:
        box(mat,0,-4.883,(z0+z1)/2,3.21,.023,z1-z0)
    # Two low-profile indoor mats on outboard entrance turns, no physical step.
    for sign in (-1,1):
        box('RubberMat',sign*6.016,-4.11,F+.004,.97,1.12,.008)
    # Dividing wall, open mitered service pass, and genuine full height staff entrance.
    move(0,0,0);group('Dining architecture__ServicePartition')
    y=9.35;th=.12;left,right=-7.045,7.045
    for n,x0,x1 in [('West',left,-4.30),('Between',-1.30,4.50),('East',5.65,right)]:
        shift('Partition'+n,(x0+x1)/2,y,(F+C)/2,x1-x0,th,C-F,'Plaster')
    shift('PassLow',-2.8,y,(F+1.09)/2,3.0,th,1.09-F,'Plaster')
    shift('PassHigh',-2.8,y,(1.94+C)/2,3.0,th,C-1.94,'Plaster')
    shift('DoorHeader',5.075,y,(2.25+C)/2,1.15,th,C-2.25,'Plaster')
    # Kitchen backsplash on customer-side wall cut by pass and door apertures; thin gold/red+blue diamond trim.
    for x0,x1,z0,z1 in [(left,-4.30,F,C-.51),(-4.30,-1.30,F,1.08),(-4.30,-1.30,1.95,C-.51),(-1.30,4.46,F,C-.51),(5.69,right,F,C-.51)]:
        box('BackTile',(x0+x1)/2,y-.067,(z0+z1)/2,x1-x0,.013,z1-z0)
    for x0,x1 in [(left,-4.34),(-1.26,4.45),(5.70,right)]:
        box('RedCap',(x0+x1)/2,y-.081,1.44,x1-x0,.009,.152)
        n=int((x1-x0)/.17)
        if n>0:
            s=(x1-x0)/n
            for j in range(n):
                xx=x0+s*(j+.5);rad=min(s*.45,.072);face('BlueTile',[(xx-rad,y-.088,1.44),(xx,y-.088,1.44-rad),(xx+rad,y-.088,1.44),(xx,y-.088,1.44+rad)])
    for xx in (-4.30,-1.30):rrect('Steel',xx,y-.006,1.514,.044,.176,.85,.006,.003)
    rrect('Steel',-2.8,y-.036,1.09,3.087,.47,.050,.016,.004);rrect('Steel',-2.8,y-.009,1.94,3.073,.176,.061,.01,.003)
    # Keep shallow worktop beneath pass; an actual mesh behind it, not a hollow backside.
    rrect('Steel',-2.80,y-.379,.907,3.22,.544,.049,.015,.006)
    rrect('Steel',-2.8,y-.127,.974,3.22,.035,.149,.007,.003)
    for i,xx in enumerate((-4.28,-1.32)):
        for j,yy in enumerate((y-.597,y-.186)):
            rod('Steel',[(xx,yy,F+.015),(xx,yy,.885)],[.024,.028],10)
    rrect('Steel',-2.80,y-.381,.316,3.13,.495,.026,.008,.003);col('DIN_Workbench',-2.80,y-.379,.611,3.22,.544,.622)
    # BOH leaf + jamb. No overlap with blue/brick pass; collider belongs to moving leaf.
    group('Dining architecture__StaffJamb')
    for xx in (4.492,5.658):rrect('Steel',xx,y,1.175,.038,.154,2.13,.007,.003)
    rrect('Steel',5.075,y,2.245,1.197,.153,.045,.009,.003)
    group('DinServiceLeaf');move(4.521,y,F)
    rrect('Ivory',.552,0,1.041,1.094,.047,2.05,.007,.004)
    for side in (-1,1):
        rrect('Steel',.901,side*.025,1.034,.111,.008,.266,.003,.001)
        rod('Steel',[(.899,side*.033,1.073),(.898,side*.073,1.073),(.779,side*.076,1.073)],.012,10)
        rrect('Steel',.552,side*.024,.151,1.040,.006,.232,.002,.001)
    for v in (.23,1.03,1.846):profile('Steel',.010,0,[(v,.013,.013),(v+.079,.013,.013)],10)
    col('DOOR_BOHENTRY_Leaf',.552,0,1.041,1.094,.047,2.05)
    mark('DOOR_BOHENTRY',0,0,0);mark('TIP_BOHENTRY',1.100,0,0)
    for item in ('DinServiceLeaf','COL_DOOR_BOHENTRY_Leaf','TIP_BOHENTRY'):parents[item]='DOOR_BOHENTRY'
def practicals():
    # Red dome pendants staggered as their cords intersect the ceiling grid above booth/table centre-lines.
    for i,(x,y) in enumerate([(-3.17,-1.75),(1.63,-2.14),(-3.84,2.65),(-.95,2.67),(2.24,2.96),(6.39,-1.56),(6.39,.97),(6.39,3.54)]):pendant(str(i+1).zfill(2),x,y)
    for j,(x,y) in enumerate([(-1.32,-1.07),(3.55,.46),(-4.64,4.88)]):fan(str(j+1),x,y)
    move(0,0,0)
    for i,(xx,yy) in enumerate([(-5.79,-2.44),(-2.135,-3.66),(2.135,-.605),(5.181,-2.44),(-5.181,1.825),(-.915,1.825),(4.57,2.43),(-4.57,5.48),(0,5.48),(4.57,5.48),(-4.57,7.92),(.60,7.92),(4.57,7.92)]):
        group('Practical fixtures__LayIn_'+str(i))
        rrect('Steel',xx,yy,C-.012,.587,1.183,.025,.008,.003)
        rrect('Frost',xx,yy,C-.027,.54,1.14,.013,.012,.002)
        # Thin prismatic panel/extruded frame, not dangling tubes.
        for dx in (-.263,.263):box('Ivory',xx+dx,yy,C-.034,.009,1.139,.0045)
        mark('LAMP_DIN_Troffer_'+str(i+1).zfill(2),xx,yy,C-.061)
    for xx,yy in [(-3.35,-.61),(.91,3.66),(2.74,7.32)]:
        group('Practical fixtures__SupplyAndReturnGrills')
        rrect('Ivory',xx,yy,C-.014,.48,.47,.026,.018,.004);rrect('Kick',xx,yy,C-.031,.411,.399,.010,.008,.003)
        for i in range(-5,6):box('Ivory',xx+i*.034,yy,C-.039,.014,.390,.016)
def aux():
    # Wall outlet faces under high chair and by corner table (cold ivory plate; two molded apertures).
    move(0,0,0);group('Dining architecture__FastenersAndOutlets')
    for side,yy in [(1,-2.58),(1,3.67),(-1,.98),(-1,5.03)]:
        xx=side*7.025;box('Ivory',xx,yy,.393,.012,.074,.115)
        for zz in (.372,.413):
            for d in (-.007,.007):box('Black',xx-side*.007,yy+d,zz,.005,.003,.009)
        for zz in (.347,.440):box('Steel',xx-side*.008,yy,zz,.005,.005,.004)

