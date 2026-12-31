"""Split the actual Sol Mesa island hardware and window prints for the game.

Blender 5.3 --background --factory-startup --disable-autoexec --python-exit-code 1
           --python SourceArt/SolMesa/station_damage.py

Read only the seven original objects that contain separable pieces. Preserve bevels,
weighted normals and the physical sign textures. No edit to Station.blend or its FBX.
"""
import bpy
from collections import defaultdict
from pathlib import Path
from mathutils import Vector
import gzip, io, struct

source = Path(__file__).resolve().parent
target = source.parents[1] / "Albuquerque/Assets/Game/Resources/ABQ/SolMesaDamage.bytes"
names = ["SM_Islands_"+k for k in ("Amber", "Steel", "Dark", "Teal")]
names += ["SM_Market_"+k for k in ("Teal", "Poster", "Glass")]
bpy.ops.wm.read_factory_settings(use_empty=True)
with bpy.data.libraries.load(str(source/"Station.blend"), link=False) as (src, dst):
    assert set(names).issubset(src.objects)
    dst.objects = names
for part in dst.objects:
    bpy.context.collection.objects.link(part)
bpy.context.view_layer.update()
deps = bpy.context.evaluated_depsgraph_get()
models = defaultdict(lambda: defaultdict(list))
instances = defaultdict(lambda: defaultdict(int))

def groups(mesh):
    """Keep connected components intact even where a bevel meets the island."""
    roots = list(range(len(mesh.vertices)))
    def find(i):
        while roots[i] != i:
            roots[i] = roots[roots[i]]
            i = roots[i]
        return i
    for edge in mesh.edges:
        a,b = edge.vertices
        roots[find(a)] = find(b)
    shells = defaultdict(list)
    for tri in mesh.loop_triangles:
        shells[find(tri.vertices[0])].append(tri)
    for shell in shells.values():
        coords = [mesh.vertices[v].co for t in shell for v in t.vertices]
        middle = tuple((min(d)+max(d))*.5 for d in zip(*coords))
        yield middle,shell

def separate(name,x,y,z):
    if name=="SM_Market_Poster":
        if y>7:
            return "smWindowPrint",(round(x,3),7.152,1.88)
        return "smMachinePrints",(0,0,0)
    if name=="SM_Market_Teal":
        if abs(z-2.875)<.001 and abs(y-7.157)<.001:
            return "smTint",(round(x,3),7.157,2.875)
        return "smMarketTrim",(0,0,0)
    if name=="SM_Islands_Amber" and z<.12:
        return "smApronStripe",(0,0,0)
    if abs(y+4)>3:
        return "smBollard",(round(x,3),round(y,3),.139)
    return "smCan",(4 if x>0 else -4,-3.4 if y>-4 else -4.6,.139)

for ob in dst.objects:
    assert ob.matrix_world.is_identity
    mesh = ob.evaluated_get(deps).data
    mesh.calc_loop_triangles()
    if ob.name=="SM_Market_Glass":
        centres=sorted(tuple(round(v,3) for v in c) for c,_ in groups(mesh))
        assert centres==[(x,7.28,1.995) if x else (0,7.27,2.978)
                         for x in (-9.195,-4.085,0,4.085,9.195)],centres
        continue
    uv = mesh.uv_layers.active.data
    for centre,shell in groups(mesh):
        key,origin = separate(ob.name,*centre)
        copies=instances[key]
        copies[origin]+=len(shell)
        if origin!=next(iter(copies)):
            continue
        out=models[key][ob.name]
        for tri in shell:
            for corner in (0,2,1):
                loop=tri.loops[corner]
                x,y,z=mesh.vertices[tri.vertices[corner]].co-Vector(origin)
                nx,ny,nz=mesh.corner_normals[loop].vector
                out.append((x,z,y,nx,nz,ny,*uv[loop].uv))

expected={"smBollard":8,"smCan":4,"smApronStripe":1,"smWindowPrint":2,
          "smMachinePrints":1,"smTint":12,"smMarketTrim":1}
assert set(instances)==set(expected)
stream=io.BytesIO()
def count(v):stream.write(struct.pack("<i",v))
def text(v):
    b=v.encode("ascii")
    assert len(b)<128
    stream.write(bytes([len(b)])+b)
stream.write(b"SM01")
count(len(models))
for key,mats in models.items():
    copies=instances[key]
    assert len(copies)==expected[key] and len(set(copies.values()))==1,(key,copies)
    print(key,len(copies),"instances",next(iter(copies.values())),"triangles")
    text(key);count(len(mats))
    for material,rows in mats.items():
        text(material);count(len(rows))
        for row in rows:
            stream.write(struct.pack("<8f",*row))
target.write_bytes(gzip.compress(stream.getvalue(),compresslevel=9,mtime=0))
