"""Source integration checks for the temporary F6 development teleport."""
from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[1] / "Albuquerque" / "Assets"

class DevelopmentTeleportTests(unittest.TestCase):
    def test_existing_pause_menu_consumes_hotkey_before_game_modal_input(self):
        main = (ROOT / "Interface" / "PauseMenu.cs").read_text(encoding="utf-8-sig")
        self.assertIn("AdvanceDevelopmentTeleport(probeKey)", main)
        self.assertIn("DrawDevelopmentTeleport()", main)
        self.assertLess(main.index("AdvanceDevelopmentTeleport(probeKey)"), main.index("Wheel.HandleKeys()"))

    def test_locations_and_guarded_landing_use_existing_world(self):
        menu = (ROOT / "Interface" / "DevelopmentTeleportMenu.cs").read_text(encoding="utf-8-sig")
        walk = (ROOT / "Game" / "Walk.cs").read_text(encoding="utf-8-sig")
        for site in ("Saul Goodman office site", "A1A Car Wash site", "Jesse Pinkman house site", "Los Pollos Hermanos site"):
            self.assertIn(site, menu)
        self.assertIn("KeyCode.F6", menu)
        self.assertIn("Car.Occupied", walk)
        self.assertIn("Physics.CheckCapsule", walk)
        self.assertIn("TryDevelopmentTeleport", walk)
        self.assertIn("DevelopmentTeleportClosedThisFrame", walk)

    def test_real_player_probe_checks_every_destination(self):
        probe = (ROOT / "Game" / "Probe.cs").read_text(encoding="utf-8-sig")
        self.assertIn('"-abqTeleport"', probe)
        test = (ROOT / "Game" / "DevelopmentTeleportProbe.cs").read_text(encoding="utf-8-sig")
        self.assertIn("KeyCode.F6", test)
        self.assertIn("KeyCode.Return", test)
        self.assertIn("body.isGrounded", test)

if __name__ == "__main__":
    unittest.main()
