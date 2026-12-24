"""Asset/adapter guardrails for the real in-player FSR probe (not a GPU test)."""
from pathlib import Path
import re
import unittest
ROOT = Path(__file__).resolve().parents[1]
ASSETS = ROOT / 'Albuquerque/Assets'
MENU = (ASSETS/'Interface/PauseMenu.cs').read_text()
ADAPTER = (ASSETS/'Interface/GraphicsUpscaler.cs').read_text()
ASSET = (ASSETS/'HDRPDefaultResources/Sandia.asset').read_text()
class GraphicsUpscalerTests(unittest.TestCase):
    def test_quality_scale_fits_asset(self):
        floor = float(re.search(r'^      minPercentage: ([\d.]+)', ASSET, re.M)[1])
        self.assertLessEqual(floor, 65)
        self.assertIn('maxPercentage: 100', ASSET)
        self.assertIn('forceResolution: 0', ASSET)
    def test_menu_skips_unavailable_without_changing_live_selection(self):
        self.assertIn('Upscaler.Step(dir)', MENU)
        self.assertIn('PlayerPrefs.SetInt(Prefix + "upscaler"', MENU)
    def test_temporal_and_spatial_renderers_are_distinguished(self):
        self.assertIn('HDDynamicResolutionPlatformCapabilities.FSR2Detected', ADAPTER)
        self.assertIn('EdgeAdaptiveScalingUpres', ADAPTER)
        self.assertIn('GraphicsSampling.ApplyCamera(hd, OwnsAntialiasing)', ADAPTER)
    def test_renderer_measurement_exists(self):
        probe = (ASSETS/'Game/FsrScalingProbe.cs').read_text()
        self.assertIn('actualWidth', probe)
        self.assertIn('actualHeight', probe)
        self.assertIn('cameraCanRenderFSR2', probe)
        self.assertIn('WaitForEndOfFrame', probe)
if __name__ == '__main__': unittest.main()
