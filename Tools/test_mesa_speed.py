"""Offline bounded longitudinal reference test. Real player route: -abqTest -abqCar -abqTopSpeed."""
import math
import re
import unittest
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]
SOURCE = (ROOT / "Albuquerque/Assets/Game/CarDynamics.cs").read_text(encoding="utf-8-sig")


def constant(name):
    match = re.search(r"\b" + name + r"\s*=\s*([.\d]+)f", SOURCE)
    return float(match[1])


LIMIT, CITY, DRAG, TAPER = map(constant, ("ForwardLimit", "UrbanRange", "HighwayDrag", "HighGearTaper"))


def forces(v, old=False):
    city = v if old else min(v, CITY)
    highway = v - city
    resistance = .34 + .043*city + .00143*city*city + DRAG*highway*(v+city)
    drive = min(4.32, 64/(city+6+TAPER*highway))
    return resistance, drive


def run(seconds, tick, *, condition=1, old=False):
    """Integrate flat ground from engine-on rest at full pedal; include gas rise and shift cuts."""
    v = gas = wait = elapsed = distance = peak = 0.
    gear, ratios = 1, (0, 2.92, 1.57, 1., .71)
    first, first_km = None, None
    for _ in range(round(seconds/tick)):
        wait = max(0., wait-tick)
        gas = min(1., gas + 3.2*tick)
        resistance, drive = forces(v, old)
        drive *= (.48 + .52*condition) * (.43 if wait>0 else 1)
        v += gas*drive*tick
        if old:
            v = min(v,46.)
        v = max(0., v-resistance*tick)
        if not old:
            v = min(v,LIMIT)
        rpm = v*83.5*ratios[gear]
        if wait<=0:
            previous=gear
            if rpm>2650+(4900-2650)*gas and gear<4:
                gear+=1
            elif gear>1 and rpm<1150+(2010-1150)*gas:
                gear-=1
            if gear!=previous:
                wait=.24
        distance += v*tick
        elapsed += tick
        peak=max(peak,v)
        if first is None and v>=LIMIT-1e-6:
            first, first_km = elapsed, distance/1000
    return v, peak, first, first_km


class MesaSpeed(unittest.TestCase):
    def test_numeric_limit_and_dials(self):
        self.assertAlmostEqual(LIMIT*3.6,180)
        hud=(ROOT/"Albuquerque/Assets/Interface/CarView.cs").read_text(encoding="utf-8-sig")
        self.assertRegex(hud,r"Abs\(car\.Speed\)\s*\*\s*3\.6f")
        needles=(ROOT/"Albuquerque/Assets/Game/Mesa.cs").read_text(encoding="utf-8-sig")
        self.assertIn("Mathf.Abs(speed)/53.6448f",needles)  # authored 120 mph dial, not 180 km/h
        self.assertGreater(53.6448,LIMIT)

    def test_city_unchanged_and_forces_taper(self):
        last=None
        for i in range(501):
            v=i/10
            resistance, drive=forces(v)
            if v<=12:
                self.assertEqual((resistance,drive),forces(v,old=True))
            if last:
                self.assertGreaterEqual(resistance,last[0])
                self.assertLessEqual(drive,last[1])
            self.assertGreater(drive-resistance,0)
            last=resistance,drive

    def test_reaches_and_holds_across_bounded_steps(self):
        for h in (1/120,1/144,1/240):
            final,peak,first,km=run(95,h)
            self.assertEqual(final,LIMIT)
            self.assertEqual(peak,LIMIT)
            self.assertTrue(20<first<90)
            self.assertTrue(.5<km<4)
        self.assertLess(run(200,1/120,old=True)[0],25)

    def test_damage_is_not_bypassed(self):
        v,peak,first,_=run(120,1/120,condition=0)
        self.assertIsNone(first)
        self.assertTrue(20<v<=peak<48)
        self.assertGreater(run(12,1/120)[0],run(12,1/120,condition=.4)[0])


if __name__=="__main__":
    unittest.main()
