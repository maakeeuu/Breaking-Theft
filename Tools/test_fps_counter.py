"""Offline contracts for the opt-in frame-time counter and expandable settings rows."""
from pathlib import Path
import math
import re
import unittest

SRC=Path(__file__).resolve().parents[1]/'Albuquerque/Assets/Interface/PauseMenu.cs'

class FpsCounter(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.s=SRC.read_text(encoding='utf-8')

    def test_persistent_toggle_and_dynamic_ui_rows(self):
        s=self.s
        rows=[r.strip() for r in re.search(r'enum Row\s*\{([^}]+)\}',s)[1].split(',')]
        self.assertIn('Fps',rows)
        self.assertLess(rows.index('Fps'),rows.index('Play'))
        self.assertIn('"Счётчик FPS"',s)
        self.assertIn('fpsVisible = Get("fps", 0, 0, 1) != 0;',s)
        self.assertIn('PlayerPrefs.SetInt(Prefix + "fps", fpsVisible ? 1 : 0);',s)
        self.assertIn('case Row.Fps: fpsVisible = !fpsVisible; break;',s)
        self.assertIn('if (Hit(KeyCode.F3)) { Adjust(Row.Fps, 1); Save(); if (!Paused) return; }',s)
        self.assertIn('static readonly string[] SettingInfo',s)
        self.assertIn('foreach(Row row in ActionRows)',s)
        self.assertIn('if (fpsVisible) DrawFps();',s)
        self.assertIn('!fpsVisible && !Phone.Visible',s)
        self.assertIn('tab==1?(int)item<(int)Row.Play:tab==3&&(int)item>=(int)Row.Play',s)
        self.assertIn('index>=(int)Row.Play',s)
        self.assertIn('for(int i=0;i<(int)Row.Play;i++)if(Visible((Row)i))DrawSetting((Row)i);',s)

    def test_counter_counts_frames_over_elapsed_time_without_clipping_hitches(self):
        s=self.s
        self.assertIn('AdvanceFps(Time.unscaledDeltaTime);',s)
        self.assertNotIn('dt = Mathf.Min(dt, .25f);',s)
        self.assertNotIn('fpsSmoothed',s)
        self.assertNotIn('frameMsSmoothed',s)
        self.assertIn('fpsSampleCount++;',s)
        self.assertIn('float fps = fpsSampleCount / fpsSampleTime;',s)
        self.assertIn('float ms = 1000f * fpsSampleTime / fpsSampleCount;',s)
        self.assertIn('fpsText = Mathf.RoundToInt(fps) + " FPS',s)
        self.assertEqual(len(re.findall(r'fpsText\s*=',s)),2)

        def sample(durations):
            elapsed=sum(durations)
            return len(durations)/elapsed,1000*elapsed/len(durations)

        fps,ms=sample([.005,.025]*20)
        self.assertAlmostEqual(fps,1000/15)
        self.assertAlmostEqual(ms,15)
        # One long frame must contribute its full elapsed time.
        fps,ms=sample([1/60]*10+[1.0])
        self.assertAlmostEqual(fps,11/(10/60+1))
        self.assertGreater(ms,100)
        self.assertAlmostEqual(fps*ms,1000)

    def test_experimental_highfps_preserves_preference_without_global_quality_mutation(self):
        s=self.s
        self.assertIn('highFps = Get("highfps", 0, 0, 1) != 0;',s)
        self.assertIn('PlayerPrefs.SetInt(Prefix + "highfps", highFps ? 1 : 0);',s)
        self.assertIn('bool Disabled(Row row) => row == Row.HighFps',s)
        self.assertIn('case Row.HighFps: return "Не применяется";',s)
        self.assertNotIn('QualitySettings.shadowDistance =',s)
        self.assertNotIn('QualitySettings.lodBias =',s)

    def test_upscaler_row_displays_effective_and_pending_separately(self):
        s=self.s
        self.assertIn('case Row.Upscaler:',s)
        self.assertIn('Upscaler.TrySelect(requested, startup: true)',s)
        self.assertIn('Upscaler.RequiresRestart(upscalerPreference)',s)
        self.assertIn('после перезапуска',s)

    def test_saved_custom_size_is_preserved_if_it_fits_the_current_display(self):
        s=self.s
        modes=s.split('void BuildModes()',1)[1].split('void ApplyDisplay()',1)[0]
        self.assertIn('Add(saved);',modes)
        self.assertLess(modes.index('Add(saved);'),modes.index('modes.Sort('))
        self.assertIn('p.x <= native.x && p.y <= native.y',modes)
        saved=(1920,1440)
        native=(2560,1440)
        modes_from_driver=[(1280,720),(1920,1080),native]
        self.assertNotIn(saved,modes_from_driver)
        self.assertTrue(saved[0] <= native[0] and saved[1] <= native[1])

    def test_new_fullscreen_profile_uses_monitor_without_erasing_saved_size(self):
        s=self.s
        self.assertIn('Vector2Int start = !Probe.Active && !Application.isEditor && full ? native : current;',s)
        self.assertIn('Get("x", start.x, 1, 16384)',s)
        self.assertIn('Get("y", start.y, 1, 16384)',s)
        self.assertNotIn('BuildModes(useHigh ? 1080 : 0)',s)

if __name__=='__main__':
    unittest.main()
