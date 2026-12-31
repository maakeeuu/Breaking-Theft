"""Blender 5.3. Detail library for the two Canyon Outfitters branches (+Y north)."""
from pathlib import Path
import sys
sys.path.insert(0,str(Path(__file__).parent))
from kiln import *
from occupant import polish
from press import corners, sweep
import bmesh

COLORS={'Hemp':'D4B580','Chalk':'E7E1CC','Ink':'192526','Teal':'215D5B','Oxide':'914735','Sand':'C39058',
        'Plum':'603442','Moss':'555E39','Navy':'26364A','Denim':'4D6471','Jade':'34847D','Tobacco':'86482E',
        'Oat':'B9A67F','Spice':'C14523','Charcoal':'282728','Cloud':'C7CEC5','Paper':'EFE8D8','Matte':'151514',
        'Teak':'6F3522','AgedGold':'B48B56','DarkSteel':'242D30','Lead':'7E8181','Nickel':'C6C9C8','Dust':'847565',
        'Reed':'626439','Agave':'4E7166','Ochre':'BD8643','Leather':'703F2E'}
TONES=('Denim','Tobacco','Teal','Moss','Oat','Navy','Oxide','Cloud','Plum','Charcoal','Hemp')
def finish(kit):
    for name,color in COLORS.items():
        metal=name in ('AgedGold','Lead','Nickel','DarkSteel')
        kit.material(name,color,.76 if metal else 0,.57 if metal else .23)
    kit.material('Window','8EBAC3',.065,.938,alpha=.167)
    kit.material('Mirror','7D939D',.972,.929)
    kit.material('Bulb','FFDF9C',.1,.37,glow=85)
    kit.material('WarmTube','FFEBCD',0,.49,glow=150)
    kit.material('RailLamp','C4E1DF',0,.32,glow=103)
    kit.material('Marquee','FAD68B',0,.32,glow=9)
    kit.material('LED','9AF6CB',.24,.5,glow=14)
    def surface(key,source,colour='FFFFFF',scale=1,bump=.56,scan=False):
        path=('Art/StreetLife/CO_' if scan else 'Art/A1ACarWash/Textures/A1T_')+source
        mat=kit.material(key,colour,0,.32,tex=path+('.jpg' if scan else '_Base.png'),
            normal=path+('_Normal.jpg' if scan else '_Normal.png'),mask=(path+'_Mask.png' if source!='Print' else ''),
            scale=scale,bump=bump)
        nt=mat.node_tree
        sample=next(n for n in nt.nodes if n.type=='TEX_IMAGE')
        bs=next(n for n in nt.nodes if n.type=='BSDF_PRINCIPLED')
        texco=nt.nodes.new('ShaderNodeTexCoord')
        mult=nt.nodes.new('ShaderNodeVectorMath')
        mult.operation='SCALE'
        mult.inputs[3].default_value=scale
        nt.links.new(texco.outputs['UV'],mult.inputs[0])
        nt.links.new(mult.outputs[0],sample.inputs[0])
        mixrgb=nt.nodes.new('ShaderNodeMixRGB')
        mixrgb.blend_type='MULTIPLY'
        mixrgb.inputs[0].default_value=1
        mixrgb.inputs[2].default_value=mat.diffuse_color
        nt.links.new(sample.outputs[0],mixrgb.inputs[1])
        nt.links.new(mixrgb.outputs[0],bs.inputs['Base Color'])
        def image(name):
            im=bpy.data.images.load(str(ASSETS/name),check_existing=True)
            im.colorspace_settings.name='Non-Color'
            tex=nt.nodes.new("ShaderNodeTexImage")
            tex.image=im
            nt.links.new(mult.outputs[0],tex.inputs['Vector'])
            return tex
        bump_image=image(kit.finishes[-1]['normal'])
        nm=nt.nodes.new('ShaderNodeNormalMap')
        nm.inputs['Strength'].default_value=bump
        nt.links.new(bump_image.outputs['Color'],nm.inputs['Color'])
        nt.links.new(nm.outputs['Normal'],bs.inputs['Normal'])
        if source!='Print':
            gloss=image(kit.finishes[-1]['mask'])
            opp=nt.nodes.new('ShaderNodeMath')
            opp.operation='SUBTRACT';opp.inputs[0].default_value=1
            nt.links.new(gloss.outputs['Alpha'],opp.inputs[1])
            nt.links.new(opp.outputs[0],bs.inputs['Roughness'])
    surface('CanyonAsphalt','Tar','7C8087',.208,.84,True)
    surface('Stripe','Tar','EEE7D6',.214,.53,True)
    surface('Limewash','Sandcast','F6F1DF',.65,.53,True)
    surface('CanyonBrick','Brick','C6B3A9',.367)
    surface('Limestone','Concrete','91877C',.425)
    surface('Cedar','Timber','DAB598',.577,.69,True)
    surface('Cabinet','Beech','DFB997',.689,.62,True)
    surface('Bench','Boards','C3AA99',.437,.68,True)
    surface('Walnut','OldPine','FAE2C3',1.123,.54,True)
    surface('Upholstery','Hide','CC9776',1.58,.81,True)
    surface('Oxblood','Hide','A95B4F',3.31,.84,True)
    surface('BuffHide','Hide','FFE2A9',2.87,.79,True)
    surface('CoalHide','Hide','473942',3.14,.86,True)
    surface('Cloth','Twill','CDCCD4',2.4,.75,True)
    surface('Drape','Twill','B39B69',2.4,.78,True)
    surface('FloorTile','Travertine','FFF6E9',.595,1.04,True)
    surface('StockPrint','Print','FFFFFF',1,.75,True)
    surface('Slate','LobbySlate','BCBCAE',.736)
    surface('Roof','Membrane','DDD8CA',.22)
    surface('Brushed','Brushed','EFEDE1',.8)
    surface('Rubber','Rubber','61594F',1.8)
    surface('Duck','Fabric','907864',1.75)
    for name in ['Window']:
        m=kit.materials[name]
        b=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
        b.inputs['Alpha'].default_value=.22

def model(kit,name,g,smooth=38):
    ob=kit.put(name,g)
    if smooth:polish(ob.data,smooth)
    return ob

def box(kit,g,name,tile,c,size,fillet=0,yaw=0):
    g.block(tile,c,size,fillet,(0,0,yaw),2)
    if name:kit.box('COL_Canyon_'+name,c,size,yaw)

fonts={}
text_store={}
def word(g,label,key,c,width,height,font='impact',depth=.008,spacing=1.04,angle=0):
    if font not in fonts:
        p=Path('C:/Windows/Fonts')/(font+'.ttf')
        if not p.is_file():p=Path('C:/Windows/Fonts/arialbd.ttf')
        fonts[font]=bpy.data.fonts.load(str(p))
    fk=(label,font,depth,spacing)
    if fk not in text_store:
        cv=bpy.data.curves.new('type '+label,'FONT')
        cv.body=label;cv.font=fonts[font];cv.align_x='CENTER';cv.align_y='CENTER'
        cv.resolution_u=4;cv.space_character=spacing;cv.extrude=.013 if depth else 0
        ob=bpy.data.objects.new('type',cv)
        bpy.context.scene.collection.objects.link(ob)
        deps=bpy.context.evaluated_depsgraph_get()
        me=bpy.data.meshes.new_from_object(ob.evaluated_get(deps))
        bpy.data.objects.remove(ob,do_unlink=True)
        bpy.data.curves.remove(cv)
        vs=np.asarray([v.co[:] for v in me.vertices])
        centre=V((vs.max(axis=0)+vs.min(axis=0))*.5)
        extent=vs.max(axis=0)-vs.min(axis=0)
        text_store[fk]=(me,centre,extent)
    me,pivot,extent=text_store[fk]
    M=Matrix.Translation(c)@mat((90,0,angle)).to_4x4()
    M=M@Matrix.Diagonal((width/extent[0],height/extent[1],depth/extent[2] if depth else 1,1))@Matrix.Translation(-pivot)
    for p in me.polygons:
        g.face(key,[M@me.vertices[i].co for i in p.vertices])

def stamp(g,x,y,h,s):
    # Old two-colour pin, New Mexico sun and a notched ridge.
    g.rod('AgedGold',(x,y+.018,h),(x,y-.011,h),.56*s,40)
    g.rod('Teal',(x,y-.011,h),(x,y-.028,h),.519*s,40)
    g.rod('Marquee',(x+.093*s,y-.03,h+.126*s),(x+.093*s,y-.04,h+.126*s),.16*s,24)
    g.face('Chalk',[(x+q*s,y-.046,h+z*s) for q,z in
         ((-.439,-.164),(-.327,-.006),(-.24,-.058),(-.075,.202),(.024,.068),(.087,.091),(.31,-.057),(.39,-.017),(.454,-.164))])
    for i in range(3):
        w=(.269-i*.055)*s
        g.rod('Marquee',(x-w,y-.052,h-(.23+.065*i)*s),(x+w,y-.052,h-(.23+.065*i)*s),.012*s,6)

def line(g,c,size,angle=0,key='Stripe'):
    g.block(key,c,(*size,.0024),0,(0,0,angle))

def sign(kit,g,c,scale=1):
    x,y,z=c
    g.block('DarkSteel',c,(10.6*scale,.22*scale,1.52*scale),.054)
    g.block('Teal',(x,y-.117*scale,z),(10.42*scale,.036*scale,1.39*scale),.012)
    for d in (-1,1):
        g.block('AgedGold',(x,y-.142*scale,z+d*.643*scale),(10.29*scale,.017,.024*scale))
        g.block('Chalk',(x+d*5.132*scale,y-.142*scale,z),(.026*scale,.017,1.28*scale))
    stamp(g,x-4.412*scale,y-.146*scale,z,scale)
    word(g,'CANYON','Marquee',(x-1.42*scale,y-.195*scale,z),4.09*scale,.877*scale,'georgiab',.084*scale,1.025)
    word(g,'OUTFITTERS','Chalk',(x+2.96*scale,y-.184*scale,z),3.893*scale,.725*scale,'ARIALNB',.07*scale,1.18)

def pot(g,c,size=1,seed=5):
    rnd=random.Random(seed)
    z=c[2]
    def ring(r,d):return [V(c)+V((r*x,r*y,d))*size for x,y in circle(24)]
    g.shell('Oxide',[ring(.236,0),ring(.244,.029),ring(.32,.43),ring(.351,.434),ring(.356,.51),ring(.313,.516),ring(.304,.451)])
    g.shell('Limestone',[ring(.288,.279),ring(.296,.31)],False)
    g.face('Dust',ring(.305,.474))
    for k in range(31):
        a=k*2.40063
        h=rnd.uniform(.33,.56)+k*.011
        extent=rnd.uniform(.31,.53)*(1-k*.024)
        normal=V((cos(a),sin(a),0))
        side=V((-sin(a),cos(a),0))
        def leaf(u,v):
            width=(.014+.067*sin(pi*u)**.58)*(1-u**6)
            return V(c)+(normal*(.045+extent*u**1.4)+Z*(.456+h*u-.61*extent*u*u)+side*(width*v)+Z*width*.38*abs(v))*size
        rows=[[leaf(t,v) for v in (-1,0,1)]for t in steps(6)]
        g.grid('Agave' if k%4 else 'Reed',rows)
        if k%2:g.path('Moss',[r[1]+Z*.001 for r in rows],.0021*size,4)

def bar(kit,g,name,x,y,width,key='DarkSteel'):
    g.rod(key,(x-width*.5,y,1.48),(x+width*.5,y,1.48),.021,12)
    for d in (-1,1):
        xx=x+d*(width*.5-.061)
        g.rod(key,(xx,y,.104),(xx,y,1.497),.025,10)
        g.rod('Nickel',(xx,y-.33,.104),(xx,y+.33,.104),.022,10)
        for t in (-1,1):g.oval('Rubber',(xx,y+t*.29,.086),(.05,.037,.074),8,4)
        g.rod('AgedGold',(xx-.041,y,1.5),(xx+.041,y,1.5),.03,9)
    kit.box('COL_Canyon_'+name,(x,y,.84),(width,.69,1.468))

def decal(g,i,c,right,up):
    centre,r,h=V(c),V(right)*.5,V(up)*.5
    def uv(a,b):return ((i%4+.036+a*.928)/4,1-(i//4+.036+(1-b)*.928)/4)
    g.face('StockPrint',[centre-r-h,centre+r-h,centre+r+h,centre-r+h],[uv(0,0),uv(1,0),uv(1,1),uv(0,1)])

def shoebox(g,c,dye=1,angle=0,large=False):
    # A folded lip over a kraft box, separate sizing and printed lid charts.
    g.group(c,(0,0,angle))
    w,d,h=(.461,.281,.18) if large else (.385,.25,.135)
    g.block('Dust',(0,0,h*.48),(w,d,h*.96),.004,segments=1)
    g.block('Hemp',(0,0,h-.015),(w+.014,d+.013,.044),.006,segments=1)
    for s in (-1,1):
        g.block('Charcoal',(0,s*(d*.5+.002),h-.042),(w,.003,.004))
        decal(g,8+dye%4,(0,s*(d*.5+.002),h*.35),(-s*w*.979,0,0),(0,0,h*.632))
        g.block('Teal' if dye%2 else 'Teak',(0,s*(d*.5+.007),h-.014),(w,.002,.031))
        decal(g,4+dye%4,(s*(w*.5+.001),0,h*.345),(0,s*d*.661,0),(0,0,h*.633))
        g.rod('Ink',(s*(w*.5-.004),0,h-.027),(s*(w*.5+.0081),0,h-.027),.014,9)
    decal(g,dye%4,(0,0,h+.0075),(w,0,0),(0,d,0))
    g.group()

def card(g,c,i,angle=0,scale=1):
    g.group(c,(0,0,angle))
    w=.238*scale;h=.293*scale
    g.block('DarkSteel',(0,0,.006),(w+.013,.138,.011),.004,segments=1)
    g.block('DarkSteel',(0,0,.012+h*.5),(w+.013,.014,h+.017),.006,segments=1)
    decal(g,12+i%4,(0,-.0079,.012+h*.5),(w,0,0),(0,0,h))
    g.group()

def price_banner(g,c,slot=1):
    g.block('AgedGold',c,(1.276,.053,1.606),.012)
    decal(g,12+slot%4,(c[0],c[1]-.028,c[2]),(1.217,0,0),(0,0,1.55))
    for k in (-1,1):
        g.rod('Lead',(c[0]+k*.515,c[1],c[2]+.79),(c[0]+k*.515,c[1],4.067),.003,5)
