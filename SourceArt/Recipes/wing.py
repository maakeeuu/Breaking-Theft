"""Room envelope in metres. Shift the new wing to align the hall with the existing hearth."""
blocks=[]
def block(name,x,y,width,depth,height,baseY=None):
    if baseY is None:baseY=0 if zone in ['Garage','Lounge'] else .13
    prefix='' if name.startswith(('Window ','Wall ','Floor ','Overhead ')) else 'Detail '
    blocks.append(dict(name=prefix+name,x=round(x,4),z=round(y+shift,4),w=round(width,4),
                       d=round(depth,4),h=round(height,4),baseY=round(baseY,4)))

def slab(name,k,x0,x1,y0,y1,level=.13):
    x,y=(x0+x1)/2,(y0+y1)/2
    box(k,x,y,level-.10,x1-x0,y1-y0,.2)
    block('Floor '+name,x,y,x1-x0,y1-y0,.2,level-.2)

def partition(name,along_x,c,start,end,holes=(),k='Eggshell',trim=True):
    # All openings are intervals on the wall axis. No collision proxies across doors.
    def piece(a,b,z0,z1,material=k,thick=.16):
        if b<=a:return
        x,y,w,d=((a+b)/2,c,b-a,thick) if along_x else (c,(a+b)/2,thick,b-a)
        box(material,x,y,(z0+z1)/2,w,d,z1-z0)
        if z0==0 and z1==2.9:
            block('Wall '+name,x,y,w,d,2.9,0)
            if trim:piece(a,b,.13,.224,'Edging',.194)
    cursor=start
    for a,b,*win in holes:
        assert cursor<=a<b<=end,(name,cursor,a,b,end)
        piece(cursor,a,0,2.9)
        cursor=b
        if win:
            low,high,ang,blinds=win
            piece(a,b,0,low)
            piece(a,b,high,2.9)
            block('Window '+name,(a+b)/2,c,b-a,.16,2.9,0)
            window((a+b)/2,c+sin(ang)*.08,(low+high)/2,b-a,high-low,ang,blinds)
            group('Joinery')
        else:
            top=2.46 if b-a>1.3 else 2.29
            piece(a,b,top,2.9)
            x,y,w,d=((a+b)/2,c,b-a,.18) if along_x else (c,(a+b)/2,.18,b-a)
            block('Overhead '+name,x,y,w,d,2.91-top,top-.01)
            for x in (a-.025,b+.025):piece(x-.035,x+.035,.13,top,'Oak',.214)
            piece(a-.06,b+.06,top-.009,top+.066,'Oak',.214)
    piece(cursor,end,0,2.9)

mat('Peach','f4ceb5',.84,0,'Plaster',1.8)
mat('Mist','bbc5ae',.84,0,'Plaster',1.8)
mat('Concrete','b8aba0',.86,0,'Stone',1.8)
mat('HallLight','fff4d2',.48,0,'',1,59,True)
zone='Dining'
block('Overhead ceiling',7.75,1,21.9,12.4,.15,2.90)
for y in (-2.64,2.62,5.86):block('Overhead beam',0,y,5.91,.16,.23,2.67)
block('Floor Dining',-.04,4.335,5.98,3.49,.20,-.07)

block('Wall West dining',-3.04,4.38,.18,3.76,2.9,0)
block('Dining table',0,4.25,1.31,1.31,.79)
for xx in [-.67,.67]:
    for yy in [-.67,.67]:block('Dining chair',xx,4.25+yy,.61,.61,.98)
block('Dining hutch',-2.218,5.485,1.27,1.07,2.15)
zone='Shell'
group('Joinery')
shift=.88
# Hall and entry thresholds share the dining elevation. The garage stays one step below.
slab('Corridor','Flax',2.95,15.93,.12,1.80)
# Leave a real opening through every layer of the service-room floor.
slab('Utility left','Oak',15.93,17.17,.12,1.80)
slab('Utility right','Oak',17.97,18.55,.12,1.80)
slab('Utility sill','Oak',17.17,17.97,.12,.72)
slab('Utility edge','Oak',17.17,17.97,1.52,1.80)
slab('Garage','Concrete',3.11,9.92,-3.24,.12,0)
slab('Garage bay','Concrete',4.74,9.92,-8.30,-3.24,0)
slab('Nursery','Flax',9.92,14.05,-3.96,.12)
slab('Junior','Flax',14.05,18.55,-3.96,.12)
slab('Den','Walnut',2.95,7.39,1.80,6.08)
slab('Kitchen','Milk',7.39,11.38,1.64,6.08)
box('Milk',9.385,3.86,.132,3.99,4.44,.004)
slab('Bedroom','Flax',11.38,15.93,1.80,6.08)
slab('Closet','Flax',15.93,18.55,1.80,3.24)
slab('Bath','Milk',15.93,18.55,3.24,6.08)
for x0,x1,y0 in [(3.06,9.92,-5.87),(9.92,18.65,-4.04)]:
    box('Ceiling',(x0+x1)/2,(6.16+y0)/2,2.97,x1-x0,6.16-y0,.14)
for i in range(6):
    box('Pecan' if i%3==0 else 'Oak',16.032+i*.206,.96,.131,.205,1.38,.006)
for i in range(20):
    box(random.choice(['Cherry','Pecan','Oak','Oak']),3.062+i*.222,3.94,.131,.221,4.28,.006)
for i in range(1,8):box('Edging',15.94+.326*i,4.66,.131,.005,2.84,.002)
for i in range(1,9):box('Edging',17.24,3.24+.32*i,.131,2.62,.005,.002)
partition('Entry',False,3.03,-5.96,6.08,[(-4.86,-3.74),(.28,1.64),(2.12,4.67)],trim=False)
# The garage return, master and utility closet are offset from the old lounge.
partition('Hall south',True,.20,3.11,18.55,[(4.04,5.08),(11.465,12.505),(16.71,17.75)])
partition('Hall north',True,1.72,3.11,18.55,[(4,6.95),(7.63,10.43),(11.95,13)])
partition('Garage',True,-8.30,4.66,9.84,trim=False)
partition('Garage side',False,4.74,-8.22,-3.32,trim=False)
partition('Porch',True,-3.24,3.11,4.82,trim=False)
box('Ceiling',7.33,-7.10,2.97,5.34,2.46,.14)
partition('Garage return',False,9.92,-8.38,.12,trim=False)
partition('Nursery',True,-4.04,10,13.97,[(11.77,12.97,1.38,2.52,P,None)],'Peach')
partition('Junior',True,-4.04,14.13,18.55,[(15.695,16.945,1.38,2.52,P,None)],'Mist')
partition('Junior interior',False,14.05,-4.12,.12,k='Mist')
partition('Rear',False,18.63,-4.12,6.24)
partition('Den',True,6.16,2.95,11.46,[(3.775,6.225,.75,2.36,-P,False),(7.97,9.47,1.155,2.36,-P,None)])
partition('Headboard',True,6.16,11.46,18.55,[(11.69,12.29,.51,2.46,-P,None),(15.01,15.61,.51,2.46,-P,None)])
partition('Bedroom',False,11.38,1.8,6.08)
partition('Service',False,15.93,.28,6.08,[(.44,1.48),(2.05,2.95),(3.65,4.65)])
partition('Washroom',True,3.24,16.01,18.55)
# Inside paint only. The opposite corridor face stays eggshell.
for x0,x1,door,k in [(10,13.97,11.985,'Peach'),(14.13,18.55,17.23,'Mist')]:
    for a,b in [(x0,door-.52),(door+.52,x1)]:
        box(k,(a+b)/2,.116,1.51,b-a,.01,2.77)
    box(k,door,.116,2.60,1.04,.01,.61)
for x,k in [(10.003,'Peach'),(13.967,'Peach'),(18.547,'Mist')]:
    box(k,x,-1.92,1.51,.01,4.08,2.77)
zone='Hall'
group('Gallery',(0,.28,0),P)
for i,x in enumerate((6.28,7.135,7.99)):artprint(.029,-x,1.685,.456,.704,i)
group('Gallery',(0,1.64,0),-P)
for i,x in enumerate((13.58,14.24)):artprint(.029,x,1.683,.381,.531,2-i)
group('Landing')
for x in (5.36,9.84,14.32):
    lathe('Brass',x,.96,2.868,[(0,.149),(.008,.165),(.03,.171)])
    ball('HallLight',x,.96,2.866,.148,.148,.084)
box('Edging',12.15,.96,2.89,1.185,.74,.018)
box('Ceiling',12.15,.96,2.875,1.121,.682,.018)
box('Oak',3.025,.96,.135,.156,1.34,.011,.003)
box('Oak',3.025,3.395,.135,.156,2.53,.011,.003)
box('Oak',4.56,.196,.134,1.03,.168,.012,.003)
box('Oak',4.56,.105,.065,1.03,.031,.13,.004)
# Keep the six-panel utility door separate from the hall.
zone='UtilityLeaf'
group('Utility door',(15.93,.96,0))
box('Edging',0,0,1.215,.045,.995,2.106,.004)
for y in (-.222,.222):
    for z,h in ((.615,.704),(1.432,.695),(2.005,.308)):
        for side in (-1,1):
            box('Pecan',side*.023,y,z,.009,.376,h,.004)
            box('Edging',side*.028,y,z,.015,.326,h-.05,.006)
rod('Brass',(-.088,.376,1.09),(.088,.376,1.09),.014,N=8)
for x in (-.09,.09):ball('Brass',x,.376,1.09,.033)
zone='Hall'
group('Landing')
# Recessed ceiling grille between the fixtures.
box('Edging',8.05,.96,2.88,.655,.657,.034)
for i in range(18):box('Shadow',7.78+.032*i,.96,2.86,.015,.54,.008)
zone='Kitchen'
block('Overhead bar',7.32,3.94,.45,4.28,.49,2.41)
for y,d in ((2.10,.60),(5.925,.31)):block('Overhead bar return',7.32,y,.43,d,1.66,1.24)
block('Overhead cupboards',11.099,4.236,.404,2.43,.97,1.50)
block('Overhead sink cupboards',10.43,5.89,1.75,.38,.97,1.50)
kitchen()
shift=0
zone='Lounge'
tv()
shift=.88
zone='Bedroom'
master()
zone='Nursery'
kids()
zone='Garage'
group('Garage')
garage()
shift=0
zone='Lounge'
