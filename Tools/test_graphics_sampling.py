"""Focused wiring and menu-fit checks; GPU behavior is covered by -abqSampling."""
import re
import unittest
from pathlib import Path
ROOT = Path(__file__).resolve().parents[1] / 'Albuquerque/Assets'

class GraphicsSamplingTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.menu = (ROOT / 'Interface/PauseMenu.cs').read_text()
        cls.settings = (ROOT / 'Interface/GraphicsSampling.cs').read_text()
        cls.walk = (ROOT / 'Game/Walk.cs').read_text()

    def test_native_aa_sets_real_hdrp_camera(self):
        for mode in ('None', 'FastApproximateAntialiasing', 'SubpixelMorphologicalAntiAliasing', 'TemporalAntialiasing'):
            self.assertIn('AA.' + mode, self.settings)
        self.assertIn('camera.antialiasing = temporalUpscaling ? AA.None', self.settings)
        self.assertNotIn('hd.antialiasing=', self.walk)

    def test_aniso_sets_actual_filtered_sampler_range(self):
        for token in ('SystemInfo.maxAnisotropyLevel', 'SystemInfo.supportsAnisotropicFilter', 'Texture.SetGlobalAnisotropicFilteringLimits(level, level)', 'Texture.SetGlobalAnisotropicFilteringLimits(-1, -1)', 'AnisotropicFiltering.Disable', 'AnisotropicFiltering.ForceEnable'):
            self.assertIn(token, self.settings)
        self.assertNotIn('QualitySettings.anisotropicFiltering=', self.walk)

    def test_menu_order_labels_and_footer(self):
        rows = [s.strip() for s in re.search(r'enum Row\s*\{([^}]+)', self.menu)[1].split(',')]
        for name in ('Antialias', 'Anisotropy'):
            self.assertLess(rows.index(name), rows.index('Play'))
            self.assertIn('case Row.' + name, self.menu)
        for key, n in [('Labels', len(rows)), ('SettingInfo', rows.index('Play'))]:
            body = re.search(r'string\[\] '+key+r'\s*=\s*\{([^}]+)', self.menu)[1]
            self.assertEqual(len(re.findall('"[^"]*"',body)), n)
        self.assertNotRegex(self.menu, r'if\(index>=10\)|i<10;i\+\+\)if\(Visible')
        self.assertIn('Mathf.Min(61f, 716f /', self.menu)

    def test_preferences_bound_to_real_menu_lifecycle(self):
        self.assertIn('GraphicsSampling.Load(Prefix, !Probe.Active, GraphicsLevel)', self.menu)
        self.assertIn('GraphicsSampling.Save(Prefix)', self.menu)
        self.assertIn('menu.ApplySamplingQuality(hd)', self.walk)
        self.assertIn('"-abqSampling"', (ROOT / 'Game/Probe.cs').read_text())

if __name__ == '__main__':
    unittest.main()
