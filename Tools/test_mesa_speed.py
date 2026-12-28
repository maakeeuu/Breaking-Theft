"""Stock/damaged/tuned motors and service-brake distances against production C#."""
import unittest
try:
    from .vehicle_weight_contracts import run, GAME
except ImportError:
    from vehicle_weight_contracts import run, GAME
class MesaSpeed(unittest.TestCase):
    def test_drive_brakes_workshop(self): self.assertIn('POWER/BRAKES PASS',run('drive'))
    def test_numeric_limit_and_dials(self):
        hud=(GAME.parent/'Interface'/'CarView.cs').read_text(encoding='utf-8-sig')
        self.assertRegex(hud,r'Abs\(car\.Speed\)\s*\*\s*3\.6f')
        self.assertIn('Mathf.Abs(speed)/53.6448f',(GAME/'Mesa.cs').read_text(encoding='utf-8-sig'))
if __name__=='__main__': unittest.main()
