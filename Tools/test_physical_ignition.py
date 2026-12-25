"""Guard the input wiring and the runtime acceptance scenario. These are not a Unity playtest."""
from pathlib import Path
import unittest

A=Path(__file__).resolve().parents[1]/"Albuquerque"/"Assets"
def src(p): return (A/p).read_text()

class PhysicalIgnition(unittest.TestCase):
    def test_one_ring_and_current_owner(self):
        keys=src("Game/HouseKeys.cs")
        self.assertIn("state == State.Ignition",keys)
        self.assertIn("model.SetParent(cabin,false)",keys)
        self.assertIn("model.SetParent(null,true)",keys)
        self.assertEqual(keys.count('Resources.Load<GameObject>("NM/HouseKeys")'),1)
        self.assertIn("ownerIsJesse = cast.IsJesse",keys.split("internal bool RemoveFromIgnition()",1)[1].split("internal void Toggle",1)[0])
    def test_drive_waits_until_crank_completes(self):
        car=src("Game/Car.cs"); dyn=src("Game/CarDynamics.cs")
        start=dyn.split("void Power(bool on)",1)[1].split("void Dynamics",1)[0]
        self.assertNotIn("Running=on",start)
        self.assertIn("!walk.Keys.InIgnition",start)
        self.assertIn("audio.CancelStart()",start)
        self.assertIn("if(spinUp==0)Running=true",dyn)
        self.assertIn("if(!Running)input.y=0",dyn)
        self.assertNotIn("if(input.y!=0 && !Running)Power(true);",car)
        self.assertIn("OwnsActor && (keys || (!locked && HasIgnitionKey))",car)
    def test_crank_clock_uses_full_frame_not_bounded_drive_substep(self):
        walk=src("Game/Walk.cs"); car=src("Game/Car.cs"); dyn=src("Game/CarDynamics.cs")
        self.assertIn("float elapsed=Time.deltaTime;",walk)
        self.assertIn("Car.Advance(elapsed,elapsed)",walk)
        self.assertIn("AdvanceIgnition(elapsed)",car)
        self.assertIn("spinUp=Mathf.Max(0,spinUp-elapsed)",dyn)
        step=dyn.split("void Integrate(",1)[1]
        self.assertNotIn("spinUp=Mathf.Max(0,spinUp-h)",step)
        self.assertIn("Mathf.CeilToInt(elapsed/.05f)",walk)
        self.assertIn("Mathf.CeilToInt(dt*120)",dyn)
    def test_runtime_acceptance_on_both_heroes(self):
        probe=src("Game/CarProbe.cs")
        self.assertIn('"-abqIgnition"',probe)
        for token in ('cast.SwitchTo(true)','cast.SwitchTo(false)','KeyCode.F','car.Cranking','ring.parent','no key, no throttle','locked with ring in pocket'):
            self.assertIn(token,probe)
        self.assertNotIn("car.Power(",probe)
