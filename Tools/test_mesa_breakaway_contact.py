"""Offline gate/routing checks. The opt-in player probe -abqTest -abqCar -abqBreakaway
exercises the actual colliders, detached mesh and visual result; these tests do not.
"""
from pathlib import Path
import math
import re
import unittest


GAME = Path(__file__).resolve().parents[1] / "Albuquerque/Assets/Game"
SOURCE = (GAME / "CarDynamics.cs").read_text(encoding="utf-8-sig")
IMPACT = SOURCE.split("Vector3 Impact(", 1)[1].split("void ReceiveVehicleContact(", 1)[0]
LIMIT = float(re.search(r"BreakawayClosing=([.\d]+)f", SOURCE)[1])


def rotate(v, yaw):
    x, y, z = v
    c, s = math.cos(yaw), math.sin(yaw)
    return (c*x+s*z, y, c*z-s*x)


def closing(previous, trial, normal, dt):
    return -sum((b-a)*n for a, b, n in zip(previous, trial, normal)) / dt


class BreakawayContact(unittest.TestCase):
    def test_only_real_hull_contacts_reach_one_shot_hook(self):
        clean = re.sub(r"//[^\n]*|\s+", "", SOURCE)
        self.assertIn("street.BlocksCar(model.Hulls,model.Wheelbase,model.HalfTrack,Position,rotation,point,next,outvarhitPoint,outvarhitNormal,outvarhitVehicle))"
                      "{varother=OtherVehicle(hitVehicle);varcontact=Impact(Position,rotation,point,next,hitPoint,hitNormal,h,other);", clean)
        self.assertEqual(IMPACT.count("model.TryDetachPart("), 1)
        self.assertIn("other.ReceiveVehicleContact",IMPACT)
        self.assertIn("impactCooldown>0 || normal.sqrMagnitude<.25f || Mathf.Abs(normal.y)>.68f || h<=0", IMPACT)
        self.assertIn("if(closing<=2.4f)return Vector3.zero;", IMPACT)
        self.assertIn("impactCooldown=.42f;", IMPACT)
        self.assertIn("Condition=Mathf.Max(0,Condition-.32f*strength);", IMPACT)
        self.assertLess(IMPACT.index("model.Dent("), IMPACT.index("model.TryDetachPart("))
        self.assertNotIn("Tell(", IMPACT)
        self.assertIn("if(closing>=BreakawayClosing)model.TryDetachPart(previousPoint,surfaceNormal,relativeVelocity);", clean)

    def test_release_uses_actual_contact_not_dent_clamp_or_root_speed(self):
        self.assertIn("var toLocal=Quaternion.Inverse(next);", IMPACT)
        self.assertIn("Vector3 local=toLocal*(point-to);", IMPACT)
        self.assertIn("Vector3 previousPoint=from+rotation*local;", IMPACT)
        self.assertLess(IMPACT.index("previousPoint=from"), IMPACT.index("local.x=Mathf.Clamp"))
        self.assertIn("Vector3 motion=point-previousPoint;", IMPACT)
        self.assertIn("closing=other==null?-Vector3.Dot(motion,normal)/h:", IMPACT)
        self.assertIn("relativeVelocity=other==null?motion/h:", IMPACT)
        self.assertIn("surfaceNormal=rotation*(toLocal*normal);", IMPACT)
        self.assertTrue(2.4 < LIMIT < 7.8, "hard reverse, but not a parking nudge, can release a part")

    def test_normal_speed_is_invariant_with_heading_and_tick(self):
        for hz in (30,60,120,240):
            for heading in (0, .38, 1.65, -2.91):
                # Signed obstacle normal points towards car. Tangential motion alone must
                # never release a part, regardless of high road speed. Rear is symmetric.
                for side in (-1, 1):
                    for inward, sideways, expected in ((7.6,0,True), (2.3,36,False),
                                                      (-9,0,False), (LIMIT-.05,24,False),
                                                      (LIMIT+.05,1,True), (0,49,False)):
                        p = rotate((.2,.55,2.26*side), heading)
                        n = rotate((0,0,-side), heading)
                        velocity = rotate((sideways,0,inward*side), heading)
                        end = tuple(v + d/hz for v,d in zip(p,velocity))
                        self.assertEqual(closing(p,end,n,1/hz) >= LIMIT, expected)


if __name__ == "__main__":
    unittest.main()
