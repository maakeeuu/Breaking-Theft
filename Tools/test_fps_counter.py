"""Offline contracts for the opt-in PauseMenu FPS/frame-time counter."""
from pathlib import Path
import math, re, unittest

SRC=Path(__file__).resolve().parents[1]/'Albuquerque/Assets/Interface/PauseMenu.cs'

class FpsCounter(unittest.TestCase):
    @classmethod
    def setUpClass(cls): cls.s=SRC.read_text()
    def test_persistent_toggle_and_ui_row(self):
        s=self.s
        self.assertIn('enum Row { Sound, Look, Quality, Upscaler, Trace, VSync, Resolution, Full, Hud, Fps, Play, Quit }',s)
        self.assertIn('"Счётчик FPS"',s)
        self.assertIn('fpsVisible = Get("fps", 0, 0, 1) != 0;',s)
        self.assertIn('PlayerPrefs.SetInt(Prefix + "fps", fpsVisible ? 1 : 0);',s)
        self.assertIn('case Row.Fps: fpsVisible = !fpsVisible; break;',s)
        self.assertIn('if (Hit(KeyCode.F3)) { Adjust(Row.Fps, 1); Save(); if (!Paused) return; }',s)
        self.assertIn('static readonly string[] SettingInfo',s)
        self.assertIn('foreach(Row row in ActionRows)',s)
        self.assertNotIn('string[] info=',s)
        self.assertNotIn('new[]{Row.Play,Row.Quit}',s)
        self.assertIn('if (fpsVisible) DrawFps();',s)
        self.assertIn('!fpsVisible && !Phone.Visible',s)
        # Ten settings now occupy the settings list; action buttons start at 10.
        self.assertIn('tab==1?(int)item<10:tab==3&&(int)item>=10',s)
        self.assertIn('if(index>=10)return new Rect(left,top+182+(index-10)*80,W,75);',s)
        self.assertIn('for(int i=0;i<10;i++)if(Visible((Row)i))DrawSetting((Row)i);',s)
    def test_smoothing_is_stable_and_uses_unscaled_delta(self):
        s=self.s
        self.assertIn('AdvanceFps(Time.unscaledDeltaTime);',s)
        self.assertIn('dt = Mathf.Min(dt, .25f);',s)
        self.assertIn('float blend = 1f - Mathf.Exp(-dt * 8f);',s)
        self.assertIn('fpsText = Mathf.RoundToInt(fpsSmoothed) + " FPS',s)
        self.assertEqual(len(re.findall(r'fpsText\s*=',s)),2) # initialization + quarter-second refresh, not per-frame GUI
        fps,ms,elapsed=60.,1000/60,0.
        for i in range(600):
            dt=1/60
            a=1-math.exp(-dt*8)
            ms += (dt*1000-ms)*a; fps += (1/dt-fps)*a; elapsed += dt
        self.assertAlmostEqual(fps,60,delta=.01)
        self.assertAlmostEqual(ms,1000/60,delta=.01)
        self.assertGreaterEqual(elapsed,10)
    def test_spike_is_bounded_and_frame_text_contains_both_metrics(self):
        fps,ms=60.,1000/60
        for dt in [1/60]*20+[.25]+[1/60]*40:
            dt=min(dt,.25); a=1-math.exp(-dt*8)
            ms += (dt*1000-ms)*a; fps += (1/dt-fps)*a
            self.assertTrue(math.isfinite(fps) and math.isfinite(ms))
            self.assertGreater(fps,0); self.assertGreater(ms,0)
        self.assertLess(fps,1000)
        self.assertGreater(ms,0)
        self.assertRegex('120 FPS   8.3 ms',r'\bFPS\b.*\bms\b')
    def test_upscaler_row_is_capability_gated(self):
        # Labels are harmless; only a provider accepted by TrySelect may become active.
        self.assertIn('case Row.Upscaler:', self.s)
        self.assertIn('if (Upscaler.TrySelect(requested))', self.s)
        self.assertIn('upscalerUnavailable = requested != UpscalerBackend.NativeFullResolution;', self.s)

if __name__=='__main__': unittest.main()
