"""Blender 5.3 -b --factory-startup --python SourceArt/TableHands.py [-- --preview path.png]
Grip morph targets in millimetres. Origin on the shaft, +Y toward its head, +Z away from player.
"""
import bpy
import sys
import struct
from math import sin, cos, pi, exp, atan2, sqrt
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from pathlib import Path

if not bpy.app.background:
    raise RuntimeError("Run as a background Blender process")
root = Path(__file__).resolve().parents[1]
output = root / "Albuquerque/Assets/Interface/Resources/NM/TableHands.bytes"
radii = (9, 22, 40, 60)
tau = 2*pi


def clamp(a):
    return min(max(a, 0), 1)


def gauss(a):
    return exp(-a*a)


def curve(points, t):
    x=clamp(t)*(len(points)-1)
    i=min(int(x),len(points)-2)
    u=x-i
    a,b,c,d=points[max(i-1,0)],points[i],points[i+1],points[min(i+2,len(points)-1)]
    return (b*2 + (c-a + ((2*a-5*b+4*c-d) + (3*(b-c)+d-a)*u)*u)*u)*.5


class Grip:
    def __init__(self,shaft,curl):
        self.vertices=[]
        self.faces=[]
        self.r=shaft
        self.open=1-curl
        self.palm()
        for i in range(4):
            self.digit(i)
        self.thumb()

    def tube(self,intervals,sides,point):
        root=len(self.vertices)
        for k in range(intervals+1):
            t=k/intervals
            for i in range(sides):
                self.vertices.append(point(t,tau*i/sides))
                if not k: continue
                a=root+(k-1)*sides+i
                b=root+(k-1)*sides+(i+1)%sides
                self.faces.append((a,b,b+sides,a+sides))
        self.faces.append(tuple(reversed(range(root,root+sides))))
        last=root+intervals*sides
        self.faces.append(tuple(range(last,last+sides)))

    def palm(self):
        # A flared gauntlet narrows at the wrist, then broadens around the metacarpals.
        profile=[(-114,36,29,37),(-111,35,29.5,37),(-103,34,27,34),
                 (-91,32,25,32),(-79,29,22,31),(-70,27,21,30.5),(-58,24,21,33),
                 (-45,21,22,36),(-31,18,21,39),(-18,17,19,41),(-7,16,17,42),
                 (3,15,16,42),(11,12,15,41),(17,11,12,38),(20,10,7,31),(21,10,.5,20)]
        profile=[Vector(p) for p in profile]
        def point(t,a):
            z,x,d,w=curve(profile,t)
            # Round the small finger side over the knuckles instead of a straight cut.
            y=sin(a)*w-3*clamp((-z-32)/55)
            z-=clamp((z+23)/40)*(max(0,-y-10)*.32+max(0,y-23)*.17)
            knuckles=clamp((z+55)/64)
            ridges=0
            for j in range(4):
                tendon=(30-20*j)*(.58+.42*knuckles)
                ridges+=gauss((y-tendon)/(3+3*knuckles))*knuckles
            # The cuff has a rolled bead and diagonal compression folds.
            u=z+3*sin(a*2)+1.4*cos(a*3+z*.14)
            folds=(sin(u*.52)+.45*sin(u*1.07))*gauss((z+76)/22)*1.5
            folds+=2.2*gauss((z+110)/1.8)
            folds+=.35*sin(.54*u+a*2)*gauss((z+36)/13)
            thenar=gauss((z+37)/23)*gauss((y-21)/15)
            x+=cos(a)*(d+folds+4*thenar+max(0,cos(a))*ridges*(1.9+gauss((z-8)/8)))
            y+=sin(a)*folds+6*gauss((z+42)/17)*gauss((a-1.96)/.57)
            # Keep all glove points outside the grasped shaft.
            return self.contact(Vector((x+self.r,y,z)))
        self.tube(82,52,point)

    def contact(self,v):
        d=sqrt(v.x*v.x+v.z*v.z)
        if 0<d<self.r+.4:
            ratio=(self.r+.4)/d
            v.x*=ratio
            v.z*=ratio
        return v

    def finger_surface(self,path,thickness,thumb=False):
        def point(t,a):
            p=path(t)
            tangent=(path(min(t+.002,1))-path(max(t-.002,0))).normalized()
            across=Vector((0,1,0)).cross(tangent).normalized()
            width=tangent.cross(across)
            # Bulge behind joints and bunch the glove where the finger folds inwards.
            knuckle=gauss((t-.45)/.055)+.68*gauss((t-.737)/.052)
            cut=t+.008*sin(3*a+5*t)+.014*cos(a)
            crease=0
            for c in (.393,.435,.716,.755):
                crease+=.35*gauss((cut-c+.018)/.011)-.51*gauss((cut-c)/.011)
            d=thickness*(1-.18*t+.073*knuckle)+1.4*crease
            if thumb:
                d+=5.5*gauss((t-.22)/.23)
                d-=.96*gauss((t-.855)/.09)*gauss((a-pi/2)/.67)
            taper=clamp((t-.855)/.145)
            d*=sqrt(max(.004,1-taper*taper))
            return self.contact(p+across*(cos(a)*d*1.05)+width*(sin(a)*d*.96))
        self.tube(55,20,point)

    def digit(self,i):
        r=self.r
        length=(83,88,82,70)[i]
        girth=(10.9,11.1,10.6,9.5)[i]
        y=(30,10,-10,-29)[i]
        base_z=(7,8,7,2)[i]
        def path(t):
            start=atan2(base_z,r+13)
            reach=min(length/(r+11),3.19)
            u=t*(1-self.open*.58)
            a=start+reach*u
            # Distinct bends at each joint, with softer flats on the phalanges.
            rr=r+10.9-2*t+2.3*gauss(t/.15)
            rr+=1.55*(gauss((t-.45)/.09)+gauss((t-.73)/.095))
            # Opening the hand unfolds the distal phalanges away from the cylinder.
            x=rr*cos(a)+self.open*t*11
            z=rr*sin(a)+length*(t-u)
            h=y+(y*.33*self.open-y*.075-2.1)*t+1.18*sin(pi*t)
            return Vector((x,h,z))
        self.finger_surface(path,girth)

    def thumb(self):
        r=self.r
        # The opposing thumb crosses the near face, with its pad above the index tip.
        p=[Vector(x) for x in [
            (r+23,9,-45),(r+15,19,-45),
            (r+1,31,-43-(r-9)*.39),
            (r*.6-8,37,-38-(r-9)*.63),
            (r*.22-17,37,-33-(r-9)*.8),
            (r*.10-28,32,-28-(r-9)*.82),
            (r*.04-37,25,-17-(r-9)*.91)]]
        def path(t):
            x,y,z=curve(p,t)
            return Vector((x+self.open*t*27,y+self.open*t*12,z-self.open*t*35))
        self.finger_surface(path,13.2,True)

    def object(self):
        mesh=bpy.data.meshes.new("Work glove")
        mesh.from_pydata(self.vertices,[],self.faces)
        mesh.update()
        for p in mesh.polygons:p.use_smooth=True
        ob=bpy.data.objects.new(mesh.name,mesh)
        bpy.context.scene.collection.objects.link(ob)
        return ob


def occlusion():
    # Short probe rays sample creases in neutral space. Long-range shading comes from the game.
    model=Grip(27,.75).object()
    mesh=model.data
    tree=BVHTree.FromPolygons([v.co for v in mesh.vertices],[p.vertices[:] for p in mesh.polygons])
    samples=[]
    for i in range(24):
        x=(i+.5)/24
        samples.append(Vector((sqrt(x)*cos(i*2.4),sqrt(x)*sin(i*2.4),sqrt(1-x))))
    for v in mesh.vertices:
        normal=v.normal
        rotation=normal.to_track_quat('Z','Y')
        origin=v.co+.15*normal
        shade=0
        for sample in samples:
            hit=tree.ray_cast(origin,rotation@sample,19)[3]
            if hit is not None: shade+=1-hit/19
        yield round(255-96*shade/len(samples))
    bpy.data.objects.remove(model,do_unlink=True)


def export():
    variants=[Grip(r,c) for c in (0,1) for r in radii]
    model=variants[0].object()
    mesh=model.data
    mesh.calc_loop_triangles()
    lighting=bytes(occlusion())
    with output.open("wb") as stream:
        stream.write(struct.pack("<ii",len(mesh.vertices),len(mesh.loop_triangles)*3))
        for tri in mesh.loop_triangles:
            stream.write(struct.pack("<HHH",*tri.vertices))
        # Fixed topology, coordinates quantized to 0.01 mm for compact storage.
        for hand in variants:
            for v in hand.vertices:
                stream.write(struct.pack("<hhh",*(round(x*100) for x in v)))
        stream.write(lighting)
    print("GLOVE",len(mesh.vertices),len(mesh.loop_triangles),output.stat().st_size)
    bpy.data.objects.remove(model,do_unlink=True)


def preview(file):
    scene=bpy.context.scene
    scene.render.engine="CYCLES"
    scene.cycles.samples=6
    scene.cycles.use_denoising=True
    scene.render.resolution_x=1920
    scene.render.resolution_y=1080
    scene.render.resolution_percentage=100
    scene.world.color=(.2,.2,.2)
    scene.world.use_nodes=False
    scene.render.filepath=file
    def paint(obj,col):
        m=bpy.data.materials.new("Swatch")
        m.use_nodes=True
        m.node_tree.nodes.get('Principled BSDF').inputs['Base Color'].default_value=col+(1,)
        obj.data.materials.append(m)
    for i,r in enumerate((10,26,56)):
        offset=(i-1)*218
        hand=Grip(r,1).object()
        hand.location.x=offset-r*.4
        paint(hand,(.82,.46,.057))
        bpy.ops.mesh.primitive_cylinder_add(vertices=64,radius=r,depth=166,location=hand.location)
        shaft=bpy.context.object
        shaft.rotation_euler.x=pi*.5
        paint(shaft,(.06,.1,.13))
    bpy.ops.object.camera_add(location=(0,450,-470))
    cam=bpy.context.object
    cam.rotation_euler=(Vector((0,0,-13))-cam.location).to_track_quat('-Z','Y').to_euler()
    cam.data.type='ORTHO'
    cam.data.ortho_scale=680
    scene.camera=cam
    bpy.ops.object.light_add(type='AREA',location=(-270,350,-370))
    light=bpy.context.object
    light.data.energy=4500000
    light.data.size=240
    light.rotation_euler=(-light.location).to_track_quat('-Z','Y').to_euler()
    bpy.ops.render.render(write_still=True)


bpy.ops.object.select_all(action="SELECT")
bpy.ops.object.delete()
export()
if '--preview' in sys.argv:
    preview(sys.argv[sys.argv.index('--preview')+1])
