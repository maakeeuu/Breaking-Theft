"""Offline contracts for Walk's frame-local and pure-orbit caches; no timing claims."""
import math
import random
from pathlib import Path
import unittest

WALK=(Path(__file__).resolve().parents[1]/"Albuquerque/Assets/Game/Walk.cs").read_text()


def geometry(key):
    elevation,yaw,shoulder,r=key
    a,b=math.radians(elevation),math.radians(yaw)
    # Quaternion.Euler(elevation,yaw,0) * (shoulder,0,-r)
    v=(math.cos(b)*shoulder-math.sin(b)*r*math.cos(a),r*math.sin(a),
       -math.sin(b)*shoulder-math.cos(b)*r*math.cos(a))
    length=math.hypot(*v)
    return length,tuple(x/length for x in v)


def update(shape,pivot,hit,previous,dt):
    reach,direction=shape
    if hit is not None:
        reach=max(.048,hit-.034)
    boom=min(reach,previous+dt*3.3)  # equivalent min(reach,MoveTowards(previous,reach,...))
    return boom,tuple(p+q*boom for p,q in zip(pivot,direction)),boom < .45


class WalkFrameCache(unittest.TestCase):
    def test_pure_inputs_live_obstruction_and_placement(self):
        cache=WALK.split("void PrepareOrbit(",1)[1].split("void LateUpdate()",1)[0]
        self.assertIn("new Vector4(elevation,horizontal,shoulder,range)",cache)
        self.assertIn("key.Equals(orbitInputs)",cache)
        self.assertNotIn("Physics.",cache)
        frame=WALK.split("void LateUpdate()",1)[1].split("public void SetOrbit",1)[0]
        operations=("PrepareOrbit(elevation,yaw,", "Physics.SphereCast(pivot,.133f,orbitDirection,",
                    "boom=Mathf.Min(reach,", "pivot+orbitDirection*boom,orbitRotation",
                    "int mask=boom<.45f", "if(view.cullingMask!=mask)view.cullingMask=mask;")
        indices=[frame.index(op) for op in operations]
        self.assertEqual(indices,sorted(indices))

    def test_ground_state_is_scoped_to_same_move(self):
        body=WALK.split("void Update()",1)[1].split("void PrepareOrbit(",1)[0]
        before,after=body.split("var flags=body.Move(",1)
        self.assertEqual(before.count("body.isGrounded"),1)
        self.assertIn("bool grounded=body.isGrounded;",before)
        self.assertNotIn("grounded",after)

    def test_dynamic_walls_and_returns_at_identical_angles(self):
        rng=random.Random(4927)
        last_key=None
        cached_boom=live_boom=1.86
        key=[9.,-28.,.38,1.86]
        distinct=0
        for frame in range(5000):
            if frame%87==0:
                index=(frame//87)%4
                key[index]+=rng.uniform(-.003,.003) # Tiny changes must invalidate too.
            if frame%173==0:
                cached_boom=live_boom=.92 # SetOrbit or camera-mode handoff.
            pivot=tuple(rng.uniform(-15,15) for _ in range(3))
            hit=None if frame%7>=4 else rng.uniform(.048,1.15)
            dt=rng.choice([1/30,1/60,1/144])
            actual=tuple(key)
            if actual!=last_key:
                sample=geometry(actual)
                last_key=actual
                distinct+=1
            cached=update(sample,pivot,hit,cached_boom,dt)
            live=update(geometry(actual),pivot,hit,live_boom,dt)
            self.assertEqual(cached,live)
            cached_boom,live_boom=cached[0],live[0]
        self.assertEqual(distinct,58)


if __name__=="__main__":
    unittest.main()
