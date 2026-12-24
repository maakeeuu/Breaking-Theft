"""Reference-matched, original storefront graphics; exact pane IDs and closed door pose."""
import math
def create_marquee(mesh,slab,box):
    x0,x1=-2.90,3.30
    z0,z1=4.13,5.19
    w,h=x1-x0,z1-z0
    px=[(0,410),(2048,410),(2048,105),(386,105),(247,0),(112,151),(64,131)]
    outline=[(x0+w*x/2048,z0+h*(1-y/410)) for x,y in px]
    fr,back=-5.665,-5.535
    case=slab('Marquee | folded aluminum box',outline,fr,back,'SGB_Cabinet')
    mesh('Marquee | hand-lettered enamel',[(x,fr-.002,z) for x,z in outline],[tuple(range(len(outline)))],'SGB_Enamel',[(x/2048,1-y/410) for x,y in px])
    def bar(n,a,b,y,width,depth,ms):
        dx=b[0]-a[0];dz=b[1]-a[1];s=math.hypot(dx,dz);ax=-dz*width/(s*2);az=dx*width/(s*2)
        return slab(n,[(a[0]-ax,a[1]-az),(b[0]-ax,b[1]-az),(b[0]+ax,b[1]+az),(a[0]+ax,a[1]+az)],y,y+depth,ms)
    for i in range(len(outline)):
        bar('Marquee | folded rim '+str(i+1),outline[i],outline[(i+1)%len(outline)],fr-.009,.014,.021,'SGB_Rim')
    body_top=z0+h*(1-105/410)
    for i,x in enumerate((-1.60,-.20,1.25,2.70)):
        box('Marquee | galvanized bracket %02d'%i,x-.027,x+.027,back-.006,-5.492,z0+.05,body_top-.05,'SGB_Back')
        for j,z in enumerate((z0+.025,body_top-.037)):
            r=.0085;hexp=[(x+r*math.cos(jj*math.tau/6),z+r*math.sin(jj*math.tau/6)) for jj in range(6)]
            slab('Marquee | dime hex %d %d'%(i,j),hexp,fr-.014,fr-.008,'SGB_Fastener')
        # Small cast metal spotlight housing on the mounting arm beneath the enamel; Unity adds local light separately.
        box('Marquee | sign lamp mounting arm %02d'%i,x-.018,x+.018,-5.85,-5.64,4.145,4.168,'SGB_Back')
        box('Marquee | sign lamp housing %02d'%i,x-.048,x+.048,-5.895,-5.815,4.147,4.205,'SGB_Back')
        box('Marquee | sign lamp lens %02d'%i,x-.030,x+.030,-5.853,-5.819,4.204,4.209,'ABQ_Downlight')
    return case

def face(mesh,name,x0,x1,y,z0,z1,mat,uv=None):
    return mesh(name,[(x0,y,z0),(x1,y,z0),(x1,y,z1),(x0,y,z1)],[(0,1,2,3)],mat,uv or [(0,0),(1,0),(1,1),(0,1)])

def create_storefront_prints(mesh):
    # Pane positions match architecture: R01 is the narrow blue sidelite; next five are equal.
    l,r=-3.584,4.76
    w=(r-l)/5
    x0,x1=-1.87,3.045
    z0,z1=1.115,2.45
    y=-5.511
    prints=[]
    # Tiny neon OPEN belongs only to R02. All other graphics share continuous UVs.
    op=face(mesh,'PRINT_SAUL_R02_LOW',-3.18,-2.36,y,1.58,2.06,'SGB_OpenPrint')
    prints.append(op)
    for i in range(5):
        number=i+2
        a=max(x0,l+w*i+.035);b=min(x1,l+w*(i+1)-.035)
        if b<=a:continue
        u0,u1=(a-x0)/(x1-x0),(b-x0)/(x1-x0)
        ob=face(mesh,'PRINT_SAUL_R%02d_LOW'%number,a,b,y,z0,z1,'SGB_WindowPrint',[(u0,0),(u1,0),(u1,1),(u0,1)])
        prints.append(ob)
    # This lettering is authored at the CLOSED leaf world position. Unity bake reparents it under hinge.
    prints.append(face(mesh,'PRINT_SAUL_ENTRY_LEAF',-5.3935,-4.3865,-5.512,1.01,2.017,'SGB_DoorPrint'))
    for ob in prints:
        assert ob.data.polygons[0].normal.y < -.999
        ob['pane_owner']=ob.name.replace('PRINT_','PANE_',1)
    assert [o.name for o in prints]==['PRINT_SAUL_R02_LOW','PRINT_SAUL_R03_LOW','PRINT_SAUL_R04_LOW','PRINT_SAUL_R05_LOW','PRINT_SAUL_ENTRY_LEAF']
    return prints

def create_bail_panel(mesh,box):
    # The independent solid board is set BEHIND the adjacent EAST pane, beyond the hero green brick pier.
    box('Blue display panel backing',6.39,7.73,-5.481,-5.453,.439,2.321,'SGB_Back')
    face(mesh,'Window | blue BAIL BONDS',6.39,7.73,-5.482,.44,2.32,'SGB_BluePanels')
