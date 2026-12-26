"""Offline geometry/dynamics fixtures (stdlib). Does not run Unity or launch a game."""
import gzip
import math
import struct
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
ASSET = ROOT / "Albuquerque/Assets/Art/HouseKeys.abq"
CS = (ROOT / "Albuquerque/Assets/Game/HouseKeys.cs").read_text()
R = .023


def sub(a, b):
    return tuple(x-y for x, y in zip(a, b))


def dot(a, b):
    return sum(x*y for x, y in zip(a, b))


def cross(a, b):
    x, y, z = a
    X, Y, Z = b
    return (y*Z-z*Y, z*X-x*Z, x*Y-y*X)


def triangles():
    result = []
    with gzip.open(ASSET, "rb") as f:
        def integer():
            return struct.unpack("<i", f.read(4))[0]
        for _ in range(integer()):
            name = f.read(integer()).decode()
            nv, ni = integer(), integer()
            verts = [struct.unpack("<8f", f.read(32))[:3] for _ in range(nv)]
            indices = struct.unpack(f"<{ni}i", f.read(ni*4))
            for i in range(0, ni, 3):
                result.append((name, *(verts[j] for j in indices[i:i+3])))
    return result


def query(meshes, p, d, limit):
    winner = None
    for name, a, b, c in meshes:
        e, f = sub(b, a), sub(c, a)
        h = cross(d, f)
        det = dot(e, h)
        if abs(det) < 1e-10:
            continue
        t = sub(p, a)
        u = dot(t, h)/det
        q = cross(t, e)
        v = dot(d, q)/det
        distance = dot(f, q)/det
        if u >= 0 and v >= 0 and u+v <= 1 and 0 <= distance <= limit:
            limit, winner = distance, name
    return winner, limit


def rollout(dt, floor=0, previous_vx=0):
    # Struck, unowned ring on a flat sandbox support. Both the original
    # substep ceiling and the stricter final struck rest speed are significant.
    x, center, vx, vy = 0., floor+R+.001, 2.7+previous_vx*.35, 1.35
    length = math.hypot(vx, vy)
    if length > 4:
        vx, vy = vx*4/length, vy*4/length
    max_speed, top = math.hypot(vx, vy), center
    hits, rolls, start_roll = 0, 0, None
    for frame in range(math.ceil(4/dt)):
        left = dt
        while left > 1e-9:
            h = min(.012, left)
            left -= h
            vy -= 9.81*h
            end = center+vy*h
            if end-R > floor or vy >= 0:
                x, center = x+vx*h, end
            else:
                hits += 1
                frac = min(1., max(0., (center-R-floor)/(center-end)))
                x += vx*h*frac
                center = floor+R+.001
                if -vy < .7:
                    if start_roll is None:
                        start_roll = x
                    rolls += 1
                    vx, vy = max(0, vx-.075), 0.
                else:
                    vx, vy = vx*.51, -vy*.24
                if vx*vx+vy*vy < .035:
                    return x, top-floor, hits, rolls, x-start_roll, max_speed
            top = max(top, center)
    raise AssertionError("ring never settled")


class LooseKeys(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.mesh = triangles()

    def test_real_asset_hits_and_open_ring(self):
        names = {m[0] for m in self.mesh}
        self.assertEqual(names, {"KeyBrass", "KeyNickel", "KeyTag", "KeyEnamel"})
        for x, z in [(-.019,.043), (.03,.043), (.033,-.006)]:
            hit, distance = query(self.mesh, (x, .12, z), (0,-1,0), .13)
            self.assertIsNotNone(hit, (x,z))
            self.assertLess(distance,.12)
            self.assertIsNone(query(self.mesh, (x,.12,z), (0,-1,0), distance-.00001)[0])
            self.assertIsNotNone(query(self.mesh, (x,-.12,z), (0,1,0), .13)[0])
        self.assertIsNone(query(self.mesh, (0,.12,0), (0,-1,0), .13)[0])
        self.assertIsNone(query(self.mesh, (.09,.12,.09), (0,-1,0), .13)[0])

    def test_reference_pop_roll_and_settle(self):
        for hz in (20, 30, 60, 120, 144):
            x, peak, hits, rolls, roll_distance, initial_speed = rollout(1/hz)
            self.assertGreater(x, .45)
            self.assertLess(x, 2.5)
            self.assertGreater(peak, .075)
            self.assertGreaterEqual(hits, 3)
            self.assertGreater(rolls, 2)
            self.assertGreater(roll_distance, .035)
            self.assertLessEqual(initial_speed, 4.)
            self.assertAlmostEqual(x, rollout(1/hz, floor=-9)[0], delta=.04)

    def test_repeated_hits_stay_bounded(self):
        for vx in (2, 8, 40):
            self.assertLessEqual(rollout(.016, previous_vx=vx)[-1], 4.000001)

    def test_runtime_state_and_collision_contract(self):
        self.assertIn('!Busy && (state == State.Resting || state == State.Flying)', CS)
        self.assertIn('if (!CanBeStruck || !(maxDistance>0)) return false;', CS)
        self.assertIn('if (!CanBeStruck || !(direction.sqrMagnitude>1e-8f)) return false;', CS)
        self.assertIn('if (distance<0 || distance>nearest) continue;', CS)
        self.assertIn('if (part.RayHit(ray, ref distance))', CS)
        self.assertEqual(CS.count('Object.Instantiate('), 1)
        self.assertNotIn('AddComponent<Rigidbody>', CS)
        self.assertIn('4f);', CS.split('velocity = Vector3.ClampMagnitude',1)[1][:150])
        self.assertIn('650f);', CS.split('spin = Vector3.ClampMagnitude',1)[1][:175])
        self.assertIn('Street.TryOpenGround(end,out float floorY)', CS)
        self.assertIn('fraction*travel.magnitude < hit.distance', CS)
        self.assertIn('StableSurface(hit.collider)', CS)
        self.assertIn('walk.Weapon.FixedSurface(surface)', CS)
        self.assertIn('surface.EndsWith("YWater"', CS)
        self.assertIn('Rest(contact,flat)', CS)
        self.assertIn('roll', CS.lower())

if __name__ == "__main__":
    unittest.main()
