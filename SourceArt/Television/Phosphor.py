"""Blender 5.3. Rebuild the three fitted, UV-mapped phosphor surfaces.
Run in a separate --background --factory-startup Blender process with --python.
Coordinates below are local to the middle of the glass, in metres.
"""
from pathlib import Path
import bpy, struct

root=Path(__file__).resolve().parents[2]
dest=root/'Albuquerque/Assets/Game/Resources/ABQ/Phosphor.bytes'
models=[]
def tube(name,width,height,depth,edge_x,edge_y):
    verts,faces,uv=[],[],[]
    # Same lattice and corner profile as the hand-built living room CRT in
    # Recipes/kitchen.py. The two thinner panels follow their bezel radius.
    for i in range(11):
        for j in range(13):
            x,z=j/6-1,i/5-1
            verts.append((x*width*.5*(1-edge_x*z*z),depth*(x*x+z*z),z*height*.5*(1-edge_y*x*x)))
            uv.append((j/12,i/10))
            if i and j:
                a=len(verts)-1
                faces.append((a-14,a-13,a,a-1))
    me=bpy.data.meshes.new(name)
    me.from_pydata(verts,[],faces)
    me.update()
    layer=me.uv_layers.new(name="Signal")
    for p in me.polygons:
        p.use_smooth=True
        for loop in p.loop_indices:
            layer.data[loop].uv=uv[me.loops[loop].vertex_index]
    surface=bpy.data.objects.new(name,me)
    bpy.context.collection.objects.link(surface)
    surface.location.x=1.2*len(models)
    me.calc_loop_triangles()
    models.append((me,uv))

tube("Lounge curved tube",.709,.517,.016,.025,.038)
tube("Living period set",.390,.330,.00045,.012,.014)
tube("Family period set",.852,.562,.0008,.010,.018)
with dest.open('wb') as f:
    f.write(b'CRT1')
    for me,uv in models:
        f.write(struct.pack('<ii',len(me.vertices),len(me.loop_triangles)*3))
        for v,(u,t) in zip(me.vertices,uv):
            x,y,z=v.co
            f.write(struct.pack('<5f',x,z,y,u,t))
        for tri in me.loop_triangles:
            a,b,c=tri.vertices
            f.write(struct.pack('<3i',a,c,b))
        print(me.name, len(me.vertices),len(me.loop_triangles),'tris')
