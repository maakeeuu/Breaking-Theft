"""Asset-only contract for Mesa's independent lower-bumper assemblies.

Does not simulate gameplay, validate a collision threshold, or claim a runtime break.
The bumper is not an entire renderer: everything up to the exact original indices
is retained, including the authored hard-normal/UV seams on the bevels.
"""
import gzip
import hashlib
import math
from pathlib import Path
import random
import struct
import unittest

ARCHIVE = Path(__file__).resolve().parents[1] / "Albuquerque/Assets/Interface/Resources/NM/Mesa.abq"
# Closed bounds for *whole* position-connected source islands (z0, z1, y0, y1);
# per (section,finish): number of islands / original triangles / split vertices.
FRONT = {
    "Body__Sill":     ((1.77,3,0,.43), (3,776,1014)),
    "Body__Trim":     ((2,3,0,.36),    (8,1504,3072)),
    "Body__Seal":     ((2,3,0,.41),    (4,560,960)),
    "Body__GlassRib": ((2,3,0,.38),    (2,512,288)),
}
REAR = {
    "Body__Sill": ((-3,-1.87,.21,.615), (3,564,1152)),
    "Body__Trim": ((-3,-2.14,.50,.620), (40,7520,15360)),
    "Body__Gap":  ((-3,-2.16,.46,.55),  (1,188,384)),
}
WANTED = set(FRONT)|set(REAR)|{"Body__Black","Door__Black","Body__Reflect","Door__Reflect",
                               "Tailgate__Plate","Tailgate__Print","Body__Steel",
                               "Body__Logo","Body__Alloy","Body__Chrome"}

# Independent baseline record of EACH selected face, including all its position,
# split-normal and UV float bits. Sorting removes only optimizer ordering, never winding.
GOLDEN = {
    ("mirror","Body__Black"): "7306b82db769da66435021e2b1f689c43f4364ead2d412a2cdc485c01c433a5a",
    ("rear","Body__Gap"): "b306199ed6a643b681e3a0dc1c07bed28a4b0ce51d1cbc745228a3de3a902e6a",
    ("front","Body__GlassRib"): "c5c59c91e12643f07265485c3f5499ad521d4fe33a663ee770a91c68831bdf1e",
    ("mirror","Body__Reflect"): "59ff6125bbf9826af53fc93ed90cb0c2a8db44f3c5eebfa5fb45083ce105e26a",
    ("front","Body__Seal"): "60c650471987acd82f0ae766b1b85e88d53c51aedfb08bd896c6d0e73a6c1670",
    ("front","Body__Sill"): "8c06d253fc6815af836d6c4bef9184b400f9b4f6eca611633524880ab465ae17",
    ("rear","Body__Sill"): "33bdd0378fc7df9637654f1e21a3dee9d9b14d49e2d851799341ec8d87443858",
    ("front","Body__Trim"): "590c203878d221c4422d1334452dd4f637380603a1e0268ccabf7e2bd5ca9ae3",
    ("rear","Body__Trim"): "537bdf95eb6f2426ba36c724f4daacd423175002caf425661543379d099fa694",
    ("mirror","Door__Black"): "e2f1d755171a8a5a0b4e74a71dd95a38be361fa6a227e4130aa9d2c95849f4e3",
    ("mirror","Door__Reflect"): "a652fdb967817ac4469b1086eb095a4c3f028e797d2cab0488cac2a03b344437",
}

# Production's inexpensive POSITION-only gate. Test it independently against the
# stricter, orientation/normal/UV-sensitive baseline above, so neither substitutes for the other.
RUNTIME = {
    ("front","Body__Sill"):0x1d9f68fa, ("front","Body__Trim"):0xc81d9eae,
    ("front","Body__Seal"):0x43cf1d2a, ("front","Body__GlassRib"):0x7c073c98,
    ("rear","Body__Sill"):0xbc0c8168, ("rear","Body__Trim"):0x3a135350,
    ("rear","Body__Gap"):0x1dee8266, ("mirror","Door__Black"):0x5eabac04,
    ("mirror","Door__Reflect"):0xa2310476, ("mirror","Body__Black"):0x04f43486,
    ("mirror","Body__Reflect"):0x9c83cfa6,
}

def membership_tag(verts,faces):
    def fold(items):
        v=2166136261
        for bit in items:v=((v^bit)*16777619)&0xffffffff
        return v
    def bits(f):return 0 if f==0 else struct.unpack("<I",struct.pack("<f",f))[0]
    tags=[fold(bits(x) for x in v[:3]) for v in verts]
    return sum(fold(sorted(tags[i] for i in tri)) for tri in faces)&0xffffffff

def checksum(verts,faces):
    corners=[struct.pack("<8f",*v) for v in verts]
    records=[]
    for f in faces:
        a,b,c=(corners[i] for i in f)
        records.append(min(a+b+c,b+c+a,c+a+b))
    return hashlib.sha256(b"".join(sorted(records))).hexdigest()


def read_archive():
    result={}
    with gzip.open(ARCHIVE,"rb") as f:
        def count(): return struct.unpack("<I",f.read(4))[0]
        for _ in range(count()):
            name=f.read(count()).decode(); nv,ni=count(),count()
            if name not in WANTED:
                f.seek(nv*32+4*ni,1);continue
            result[name]=(list(struct.iter_unpack("<8f",f.read(nv*32))),
                          list(struct.iter_unpack("<3I",f.read(ni*4))))
    return result

def islands(verts,faces):
    # Weld for classification ONLY. Never weld or recompute any output geometry.
    parent=list(range(len(verts))); by_position={}
    for i,rec in enumerate(verts):
        p=rec[:3]; parent[i]=by_position.setdefault(p,i)
    def root(i):
        while parent[i]!=i:parent[i]=parent[parent[i]];i=parent[i]
        return i
    for a,b,c in faces:
        a,b,c=root(a),root(b),root(c);parent[b]=a;parent[c]=a
    joined={}
    for j,f in enumerate(faces):joined.setdefault(root(f[0]),[]).append(j)
    result=[]
    for group in joined.values():
        idx={i for j in group for i in faces[j]}
        low=tuple(min(verts[i][a] for i in idx) for a in range(3))
        high=tuple(max(verts[i][a] for i in idx) for a in range(3))
        result.append((group,idx,low,high))
    return result

def selected(parts,zone):
    z0,z1,y0,y1=zone
    return [(g,ids) for g,ids,lo,hi in parts if z0<=lo[2] and hi[2]<=z1 and y0<=lo[1] and hi[1]<=y1]

def stats(groups):
    return len(groups), sum(len(g) for g,_ in groups), len(set().union(*(ids for _,ids in groups)))

class MesaDetachableArchive(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.mesh=read_archive()
        cls.parts={n:islands(*m) for n,m in cls.mesh.items()}

    def test_original_oriented_geometry_for_all_four_accessories(self):
        for (end,name),gold in GOLDEN.items():
            verts,faces=self.mesh[name];parts=self.parts[name]
            if end=="mirror":
                x0,y0,z0=(-.865,0,.926) if name.startswith('Door__') else (0,0,0)
                hit=[(g,ids) for g,ids,lo,hi in parts if name.endswith('Reflect') or
                     lo[1]+y0>1.10 and hi[1]+y0<1.32 and lo[2]+z0>.60 and hi[2]+z0<.84 and
                     abs(.5*(lo[0]+hi[0])+x0)>.91]
            else:
                hit=selected(parts,(FRONT if end=='front' else REAR)[name][0])
            selected_faces={j for g,_ in hit for j in g};detached=[f for j,f in enumerate(faces) if j in selected_faces]
            retained=[f for j,f in enumerate(faces) if j not in selected_faces]
            self.assertTrue(set(i for f in detached for i in f).isdisjoint(i for f in retained for i in f))
            self.assertEqual(membership_tag(verts,detached),RUNTIME[end,name],(end,name))
            self.assertEqual(checksum(verts,detached),gold,(end,name))
            self.assertEqual(checksum(verts,faces),checksum(verts,retained+detached),(end,name))

    def test_exact_bumper_geometry_and_disjoint_native_indices(self):
        for name in set(FRONT)|set(REAR):
            verts,faces=self.mesh[name];used_faces=set();used_verts=set()
            for end in (FRONT,REAR):
                if name not in end: continue
                zone,expected=end[name];groups=selected(self.parts[name],zone)
                self.assertEqual(stats(groups),expected,(name,zone))
                for g,ids in groups:
                    self.assertTrue(used_faces.isdisjoint(g));self.assertTrue(used_verts.isdisjoint(ids))
                    used_faces.update(g);used_verts.update(ids)
            kept=[f for j,f in enumerate(faces) if j not in used_faces]
            self.assertTrue(kept,name)
            self.assertTrue(used_verts.isdisjoint(i for f in kept for i in f),name)
            self.assertEqual(len(faces),len(kept)+len(used_faces))
            if name=="Body__Sill":
                self.assertEqual(len(self.parts[name]),10)
                self.assertEqual(len(kept),752)    # four permanent, uncut original islands
            # *Exact* source position/normals/order survive. Include the fog lens's
            # eight pre-existing zero-area pole faces with distinct indices.
            zero=0
            for j in used_faces:
                f=faces[j];a,b,c=[verts[i] for i in f]
                self.assertEqual(len(set(f)),3)
                e=[b[i]-a[i] for i in range(3)];d=[c[i]-a[i] for i in range(3)]
                n=tuple(e[(i+1)%3]*d[(i+2)%3]-e[(i+2)%3]*d[(i+1)%3] for i in range(3))
                length=math.sqrt(sum(t*t for t in n))
                if length<1.e-10:zero+=1;continue
                for corner in (a,b,c):
                    self.assertGreater(sum(n[i]*corner[i+3] for i in range(3))/length,.70)
            self.assertEqual(zero,8 if name=="Body__GlassRib" else 0)

    def test_position_membership_is_independent_of_mesh_optimizer_order(self):
        rng=random.Random(467)
        for name in set(FRONT)|set(REAR):
            verts,faces=self.mesh[name]
            order=list(range(len(verts)));rng.shuffle(order)
            new_verts=[None]*len(order)
            for i,j in enumerate(order):new_verts[j]=verts[i]
            face_order=list(range(len(faces)));rng.shuffle(face_order)
            remapped=[tuple(order[i] for i in faces[j]) for j in face_order]
            parts=islands(new_verts,remapped)
            for end in (FRONT,REAR):
                if name not in end:continue
                zone,_=end[name]
                expected={j for g,_ in selected(self.parts[name],zone) for j in g}
                restored={face_order[j] for g,_ in selected(parts,zone) for j in g}
                self.assertEqual(restored,expected)
        # Counterexample from the ACTUAL asset: a plain vertex/triangle bounding-box
        # filter silently eats permanent structural triangles at both ends.
        verts,faces=self.mesh['Body__Sill']
        for end,extra in ((FRONT,78),(REAR,96)):
            (z0,z1,y0,y1),(_,n,_)=end['Body__Sill']
            naive=sum(all(z0<=verts[i][2]<=z1 and y0<=verts[i][1]<=y1 for i in f) for f in faces)
            self.assertEqual(naive-n,extra)

    def test_small_separable_details_have_their_own_identity(self):
        for key in ("Body__Reflect","Door__Reflect"):
            g=self.parts[key];self.assertEqual(len(g),1)
            self.assertEqual((len(g[0][0]),len(g[0][1])),(256,144))
        for section in ('Body','Door'):
            # Driver-side vertices are measured relative to the authored movable hinge.
            x0,y0,z0=(-.865,0,.926) if section=='Door' else (0,0,0)
            shell=self.parts[section+'__Black']
            result=[(g,ids) for g,ids,lo,hi in shell if lo[1]+y0>1.10 and hi[1]+y0<1.32
                    and lo[2]+z0>.60 and hi[2]+z0<.84 and abs(.5*(lo[0]+hi[0])+x0)>.91]
            self.assertEqual(stats(result),(2,620,360))
        # Main rear registration is not the smaller rear-left decal of the same finish.
        labels=self.parts['Tailgate__Plate']
        self.assertEqual(len(labels),2)
        self.assertEqual([len(g) for g,idx,lo,hi in labels if lo[0]>-.16 and hi[0]<.16],[188])
        # Front badge is not another registration plate. Keep chrome and chevron present.
        for key,count in (('Body__Logo',9),('Body__Chrome',144),('Body__Alloy',44)):
            self.assertEqual([len(g) for g,idx,lo,hi in self.parts[key] if
                              lo[0]>-.051 and hi[0]<.051 and lo[1]>.721 and hi[1]<.824 and lo[2]>2.29],[count])
