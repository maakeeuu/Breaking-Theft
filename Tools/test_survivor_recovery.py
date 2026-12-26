"""Focused guards for alive-driver recovery. Run the real -abqCrashRecovery Player probe too."""
from pathlib import Path
import unittest

GAME = Path(__file__).resolve().parents[1] / "Albuquerque/Assets/Game"


class SurvivorRecovery(unittest.TestCase):
    def test_support_uses_actual_capsule_endpoints_and_center(self):
        src=(GAME/"DriverFall.cs").read_text()
        support=src.split("bool RestingSupport(",1)[1].split("void ShiftFromHood(",1)[0]
        self.assertIn("capsule.height*.5f-capsule.radius",support)
        self.assertIn("for(int sample=-1;sample<=1;sample++)",support)
        self.assertIn("bool supported=BodyImpactMath.EnoughRoadSupport(coreCount,roadCount)",support)
        # Production moved the same rule into the shared Vex contact solver.
        rule=(GAME/"BodyImpactMath.cs").read_text()
        self.assertIn("EnoughRoadSupport(int loadBearingCoreParts,int loadBearingParts)=>loadBearingCoreParts>0 || loadBearingParts>=2",rule)
        self.assertIn("surface.normal.y",support)
        self.assertIn("capsule.ClosestPoint(surface.point)",support)

    def test_settle_ignores_single_peripheral_jitter_not_moving_torso(self):
        src=(GAME/"DriverFall.cs").read_text()
        self.assertIn("massLinear",src)
        self.assertIn("massAngular",src)
        self.assertIn("coreQuiet",src)
        self.assertIn("support && calm",src)
        self.assertIn("if(hoodOnly){ShiftFromHood();return false;}",src)
        self.assertNotIn("BeginRecovery(floor.point",src)

    def test_critical_hp_stays_alive_and_controls_recover(self):
        health=(GAME/"VitalSigns.cs").read_text()
        self.assertIn("Dead => Current.Hp<=0",health)
        probe=(GAME/"VehicleEjectionProbe.cs").read_text()
        self.assertIn("-abqCrashRecovery",probe)
        self.assertIn("health.Hp==8 && !health.Dead",probe)
        self.assertIn("tumble.RecoveryRoadSupport",probe)
        self.assertIn("body.enabled && body.isGrounded",probe)


if __name__ == "__main__":
    unittest.main()
