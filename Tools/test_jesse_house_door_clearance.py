"""Jesse-house geometry regressions discovered by the player's polish review.

All coordinates are serialized prefab-local Unity transforms; no editor/player
launch. This tests moving solid boxes at the *closed* pose and the near-plane
normal to each independent pane. It cannot replace live hinge sweeps, mesh
collision/visual coplanarity or the player playthrough.
"""
from functools import lru_cache
import math
import re
import unittest
from pathlib import Path

ROOT=Path(__file__).resolve().parents[1]
ASSETS=ROOT/"Albuquerque/Assets"
PREFAB=ASSETS/"Resources/Landmarks/JesseHouse.prefab"
GAME=ASSETS/"Game"


def field(src,key):
    return re.search(rf"^  {key}: (.*)$",src,re.M).group(1)


def ref(src,key):
    return int(re.fullmatch(r"\{fileID: (-?\d+)\}",field(src,key)).group(1))


def vec(src,key):
    return tuple(float(x) for x in re.findall(r"\w+: ([^, }]+)",field(src,key)))


def guid(name):
    return re.search(r"guid: (\w+)",(GAME/(name+".cs.meta")).read_text()).group(1)


def add(a,b):
    return tuple(x+y for x,y in zip(a,b))


def sub(a,b):
    return tuple(x-y for x,y in zip(a,b))


def mul(a,x):
    return tuple(v*x for v in a)


def dot(a,b):
    return sum(x*y for x,y in zip(a,b))


def cross(a,b):
    return (a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0])


def qmul(a,b):
    x,y,z,w=a
    X,Y,Z,W=b
    return (w*X+x*W+y*Z-z*Y,w*Y-x*Z+y*W+z*X,
            w*Z+x*Y-y*X+z*W,w*W-x*X-y*Y-z*Z)


def inv(q):
    return (-q[0],-q[1],-q[2],q[3])


def rot(q,v):
    return qmul(qmul(q,(*v,0)),inv(q))[:3]


class Geometry:
    def __init__(self):
        text=PREFAB.read_text(encoding="utf-8-sig")
        self.data={int(i):(int(t),s) for t,i,s in
                   re.findall(r"^--- !u!(\d+) &(-?\d+)\r?\n(.*?)(?=^--- !u!|\Z)",text,re.M|re.S)}
        self.names={i:field(s,"m_Name") for i,(t,s) in self.data.items() if t==1}
        self.transforms={ref(s,"m_GameObject"):i for i,(t,s) in self.data.items() if t==4}
        hinge,garage,pane=(guid(n) for n in ("SaulOfficeDoor","JesseGarageDoor","JesseHousePane"))
        self.doors=[(field(s,"doorId"),self.transforms[ref(s,"m_GameObject")])
                    for k,s in self.data.values() if k==114 and (hinge in s or garage in s)]
        self.door_motion={self.transforms[ref(s,"m_GameObject")]:
                          (float(field(s,"openAngle")),(1,0,0) if garage in s else (0,1,0))
                          for k,s in self.data.values() if k==114 and (hinge in s or garage in s)}
        self.panes=[s for k,s in self.data.values() if k==114 and pane in s]
        self.physical=[]
        self.queries=[]
        self.mesh_physical=[]
        for i,(k,s) in self.data.items():
            if k not in (64,65) or field(s,"m_Enabled")!="1" or field(s,"m_IsTrigger")!="0":
                continue
            obj=ref(s,"m_GameObject")
            t=self.transforms[obj]
            layer=field(self.body(obj),"m_Layer")
            if k==65:
                b=(i,t,vec(s,"m_Center"),mul(vec(s,"m_Size"),.5),self.names[obj])
                (self.queries if layer=="30" else self.physical).append(b)
            elif layer!="30":
                self.mesh_physical.append((i,t))

    def body(self,i):
        return self.data[i][1]

    @lru_cache(None)
    def pose(self,t):
        if not t:
            return ((0.,0.,0.),(0.,0.,0.,1.))
        s=self.body(t)
        pp,pq=self.pose(ref(s,"m_Father"))
        # Baked colliders must have unit transforms; avoid silently reporting
        # incorrect metre clearances if a future author scales a rig.
        if any(abs(x-1)>1e-4 for x in vec(s,"m_LocalScale")):
            raise ValueError(f"nonunit baked collision transform {ref(s,'m_GameObject')}")
        q=vec(s,"m_LocalRotation")
        q=mul(q,1/math.sqrt(dot(q,q)))
        return add(pp,rot(pq,vec(s,"m_LocalPosition"))),qmul(pq,q)

    @lru_cache(None)
    def ancestors(self,t):
        f=ref(self.body(t),"m_Father")
        return (t,)+self.ancestors(f) if f else (t,)

    def world(self,t,p):
        c,q=self.pose(t)
        return add(c,rot(q,p))

    def local(self,t,p):
        c,q=self.pose(t)
        return rot(inv(q),sub(p,c))

    def obb(self,box):
        i,t,c,e,name=box
        q=self.pose(t)[1]
        return self.world(t,c),[rot(q,u) for u in ((1,0,0),(0,1,0),(0,0,1))],e,name

    def ray_box(self,origin,direction,box,length):
        i,t,c,e,name=box
        p=sub(self.local(t,origin),c)
        r=rot(inv(self.pose(t)[1]),direction)
        lo=0.
        hi=length
        for x,d,b in zip(p,r,e):
            if abs(d)<1e-8:
                if abs(x)>b:return None
            else:
                v,w=sorted(((-b-x)/d,(b-x)/d))
                lo=max(lo,v);hi=min(hi,w)
                if lo>hi:return None
        return lo


def penetration(a,b):
    """Minimum separating displacement for intersecting oriented boxes."""
    ac,ua,ea,_=a
    bc,ub,eb,_=b
    delta=sub(bc,ac)
    if dot(delta,delta)>(math.sqrt(dot(ea,ea))+math.sqrt(dot(eb,eb)))**2:
        return 0.
    depth=math.inf
    for axis in ua+ub+[cross(u,v) for u in ua for v in ub]:
        l=math.sqrt(max(0,dot(axis,axis)))
        if l<1e-6:continue
        axis=mul(axis,1/l)
        ra=sum(e*abs(dot(u,axis)) for u,e in zip(ua,ea))
        rb=sum(e*abs(dot(u,axis)) for u,e in zip(ub,eb))
        overlap=ra+rb-abs(dot(delta,axis))
        if overlap<=0.:return 0.
        depth=min(depth,overlap)
    return depth


class JessePolishGeometry(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.g=Geometry()

    def test_closed_leaf_collision_not_embedded_in_perpendicular_wall(self):
        g=self.g
        self.assertEqual(len(g.doors),24)
        self.assertEqual(len({t for _,t in g.doors}),24)
        b=[(p,g.obb(p)) for p in g.physical]
        issues=[]
        for did,t in g.doors:
            self.assertFalse(any(t in g.ancestors(mt) for _,mt in g.mesh_physical),
                             f"{did}: update clearance audit for new moving mesh collider")
            own=[(p,box) for p,box in b if t in g.ancestors(p[1])]
            other=[(p,box) for p,box in b if t not in g.ancestors(p[1])]
            self.assertTrue(own,did)
            for x,a in own:
                for y,c in other:
                    d=penetration(a,c)
                    if d>.002:
                        issues.append((did,round(d*1000,1),x[-1],y[-1]))
        self.assertEqual(issues,[],"foreign solid intersection depth (mm)")

    def test_swing_has_no_deep_furniture_or_wall_penetration(self):
        # The independent player route observes every moving door. A sampled
        # rigid sweep also catches a closed-clear leaf passing THROUGH a
        # wardrobe or wall when opened. Small hinge-pocket contacts (up to
        # 40 mm) are treated separately by visual review, not confused with
        # the 186/236 mm furniture intersections identified in the old bake.
        g=self.g
        b=[(p,g.obb(p)) for p in g.physical]
        issues=[]
        for did,t in g.doors:
            origin,q=g.pose(t)
            angle,axis=g.door_motion[t]
            own=[(p,box) for p,box in b if t in g.ancestors(p[1])]
            radius=max(math.sqrt(dot(sub(box[0],origin),sub(box[0],origin)))
                       +math.sqrt(dot(box[2],box[2])) for _,box in own)
            other=[(p,box) for p,box in b if t not in g.ancestors(p[1])
                   and math.sqrt(dot(sub(box[0],origin),sub(box[0],origin)))<=radius+math.sqrt(dot(box[2],box[2]))]
            worst={}
            steps=max(1,math.ceil(abs(angle)/5))
            for k in range(1,steps+1):
                deg=angle*k/steps
                half=math.radians(deg)*.5
                delta=qmul(qmul(q,(*mul(axis,math.sin(half)),math.cos(half))),inv(q))
                for p,box in own:
                    pos,axes,e,n=box
                    moved=(add(origin,rot(delta,sub(pos,origin))),[rot(delta,u) for u in axes],e,n)
                    for x,foreign in other:
                        d=penetration(moved,foreign)
                        if d>.040:
                            key=(p[-1],x[-1])
                            if key not in worst or d>worst[key][0]:
                                worst[key]=(d,deg)
            issues.extend((did,round(d*1000,1),round(deg,1),own_name,other_name)
                          for (own_name,other_name),(d,deg) in sorted(worst.items()))
        self.assertEqual(issues,[],"foreign solid intersection depth (mm) during 5-degree sampled open sweep")

    def test_moving_box_has_exact_query_child(self):
        g=self.g
        seen=set()
        for did,t in g.doors:
            for i,pt,centre,ext,name in g.physical:
                if t not in g.ancestors(pt):continue
                matches=[q for q in g.queries if ref(g.body(q[1]),"m_Father")==pt]
                self.assertEqual(len(matches),1,f"{did}: {name} has no independent moving query")
                qi,qt,qc,qe,qn=matches[0]
                self.assertNotIn(qi,seen)
                seen.add(qi)
                self.assertEqual(qc,centre)
                self.assertEqual(qe,ext)
                self.assertEqual(vec(g.body(qt),"m_LocalPosition"),(0,0,0))
                self.assertEqual(vec(g.body(qt),"m_LocalRotation"),(0,0,0,1))
                self.assertEqual(vec(g.body(qt),"m_LocalScale"),(1,1,1))
                self.assertRegex(g.body(qi),r"  m_ExcludeLayers:\n    serializedVersion: 2\n    m_Bits: 4294967295")

    def test_near_pane_centres_are_clear_from_both_sides_of_all_windows(self):
        g=self.g
        self.assertEqual(len(g.panes),169)
        issues=[]
        for s in g.panes:
            qi=ref(s,"query")
            obj=ref(g.body(qi),"m_GameObject")
            name=g.names[obj]
            t=g.transforms[obj]
            centre=g.world(t,vec(s,"centreLocal"))
            normal=rot(g.pose(t)[1],vec(s,"normalLocal"))
            self.assertAlmostEqual(dot(normal,normal),1.,places=4)
            for sign in (-1,1):
                # An 8 cm local normal probe deliberately tests the reveal,
                # not distant furniture or global sightlines. No different
                # query box should cover the middle of an actual glass section.
                origin=add(centre,mul(normal,sign*.08))
                direction=mul(normal,-sign)
                candidates=[(v,q[-1]) for q in g.queries if q[0]!=qi
                            and (v:=g.ray_box(origin,direction,q,.08)) is not None]
                if candidates:
                    distance,other=min(candidates)
                    issues.append((name,sign,round(distance*1000,1),other))
        self.assertEqual(issues,[],"other shot boxes occlude an intact pane's near-normal")


if __name__=="__main__":
    unittest.main()
