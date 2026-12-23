"""Loose item screen picking against the shipped asset. No renderer/Unity input, FPS or gameplay claims."""
import math
import unittest
if __package__:
    from .test_loose_keys import triangles, query, dot, sub
else:
    from test_loose_keys import triangles, query, dot, sub


def add(a,b): return tuple(x+y for x,y in zip(a,b))
def mul(a,s): return tuple(v*s for v in a)
def length(a): return math.sqrt(dot(a,a))
def unit(a): return mul(a,1/length(a))
def blend(a,b,t): return add(a,mul(sub(b,a),t))


def turn(v, yaw):  # Unity Transform rotation about world Y
    x,y,z=v
    return (math.cos(yaw)*x+math.sin(yaw)*z,y,-math.sin(yaw)*x+math.cos(yaw)*z)


HOME=(-.412,.425,-.562)
ANGLE=math.radians(-38)
def material(v): return add(HOME,turn(v,ANGLE))


def gameplay_view(target):
    # Normal player position at the coffee-table pickup: orbit uses the same
    # raised pivot height, shoulder offset and range as Walk.LateUpdate.
    pivot=(-.41,1.535,-1.23)
    dx,dy,dz=sub(target,pivot)
    along=math.sqrt(dx*dx+dz*dz-.455**2)
    yaw=math.atan2(dx,dz)-math.atan2(.455,along)
    pitch=math.atan2(-dy,along)
    right=turn((1,0,0),yaw)
    up=turn((0,math.cos(pitch),math.sin(pitch)),yaw)
    forward=turn((0,-math.sin(pitch),math.cos(pitch)),yaw)
    eye=add(add(pivot,mul(right,.455)),mul(forward,-.86))
    return eye,right,up,forward,math.degrees(pitch)


def reticle_hit(mesh,view,height=1080,width=1920):
    eye,right,up,forward,_=view
    focal=height/(2*math.tan(math.radians(30)))
    radius=7*max(.1,min(width/1420,height/1080))
    def screen(v):
        offset=sub(v,eye); d=dot(offset,forward)
        return (focal*dot(offset,right)/d,focal*dot(offset,up)/d,d)
    best=radius**2
    contact=None
    for name,a,b,c in mesh:
        for v,w,k in [(a,b,c),(b,c,a),(c,a,b)]:
            x,y,z=screen(v); X,Y,Z=screen(w)
            dx,dy=X-x,Y-y
            denom=dx*dx+dy*dy
            t=max(0,min(1,-(x*dx+y*dy)/denom)) if denom>1e-10 else 0
            s=(x+t*dx)**2+(y+t*dy)**2
            if s>=best: continue
            u=t*z/((1-t)*Z+t*z)
            q=blend(blend(v,w,u),mul(add(add(v,w),k),1/3),.001)
            delta=sub(q,eye)
            along=dot(delta,forward)
            if not 0<along<=80 or length(sub(delta,mul(forward,along)))>.019: continue
            best,contact=s,q
    return contact


def key_before(mesh, start, point, obstacle=float('inf')):
    delta=sub(point,start)
    d=length(delta)
    part,k=query(mesh,start,unit(delta),d+.0003)
    return part if part and k<obstacle else None


class ReticlePick(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.mesh=[(n,material(a),material(b),material(c)) for n,a,b,c in triangles()]

    def test_normal_pickup_pose_thin_visible_wire(self):
        target=material((.004,.004,0))
        view=gameplay_view(target)
        eye,_,_,forward,pitch=view
        self.assertGreater(pitch,54)
        self.assertLess(pitch,75)
        # Reproduces the miss: the gameplay ray points at the air inside the ring.
        self.assertIsNone(query(self.mesh,eye,forward,80)[0])
        for h,w in ((720,1280),(1080,1920),(1440,2560),(1080,1440)):
            p=reticle_hit(self.mesh,view,h,w)
            self.assertIsNotNone(p,(w,h))
            self.assertTrue(key_before(self.mesh,eye,p))
            self.assertFalse(key_before(self.mesh,eye,p,length(sub(p,eye))-.08))
            # The near-hand segment is independently occluded. A view selection
            # never licenses interaction on the far side of the nearest scenery.
            hand=add(eye,(.16,-.25,.25))
            self.assertTrue(key_before(self.mesh,hand,p))
            self.assertFalse(key_before(self.mesh,hand,p,.05))

    def test_miss_far_outside_reticle_and_real_hole(self):
        view=gameplay_view(material((.15,.004,.12)))
        self.assertIsNone(reticle_hit(self.mesh,view))
        # Mesh geometry is not replaced by a solid disc for exact scene queries.
        self.assertIsNone(query(self.mesh,material((0,.12,0)),(0,-1,0),.13)[0])


if __name__=='__main__': unittest.main()
