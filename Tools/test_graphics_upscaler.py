"""Static contracts for the capability-aware graphics upscaler UI/adapter."""
from pathlib import Path
import json
import unittest
ROOT=Path(__file__).resolve().parents[1]
GAME=ROOT/'Albuquerque'
ADAPTER=(GAME/'Assets/Interface/GraphicsUpscaler.cs').read_text(encoding='utf-8')
PAUSE=(GAME/'Assets/Interface/PauseMenu.cs').read_text(encoding='utf-8')
WALK=(GAME/'Assets/Game/Walk.cs').read_text(encoding='utf-8')
MANIFEST=json.loads((GAME/'Packages/manifest.json').read_text())
class GraphicsUpscaler(unittest.TestCase):
 def test_provider_is_capability_gated(self):
  self.assertIn('GraphicsUpscalerRegistry',ADAPTER); self.assertIn('provider.IsSupported(camera)',ADAPTER); self.assertIn('if (candidate.Apply(camera))',ADAPTER); self.assertNotIn('return true; // DLSS',ADAPTER)
 def test_native_fallback_is_full_resolution_and_opt_in(self):
  self.assertIn('camera.allowDynamicResolution = false;',ADAPTER); self.assertIn('hd.allowDeepLearningSuperSampling = false;',ADAPTER); self.assertIn('hd.allowFidelityFX2SuperResolution = false;',ADAPTER); self.assertIn('ScalableBufferManager.ResizeBuffers(1f, 1f)',ADAPTER); self.assertIn('ActiveBackend = UpscalerBackend.NativeFullResolution;',ADAPTER); self.assertIn('TrySelect(UpscalerBackend requested)',ADAPTER); self.assertIn('if (requested == UpscalerBackend.NativeFullResolution)',ADAPTER); self.assertIn('ApplyNative();',ADAPTER); self.assertIn('foreach (var candidate',ADAPTER); self.assertIn('FSR2',ADAPTER)
 def test_lifecycle_and_quality_reapply_are_wired(self):
  self.assertIn('internal GraphicsUpscaler Upscaler { get; } = new GraphicsUpscaler();',PAUSE); self.assertIn('Upscaler.Dispose();',PAUSE); self.assertIn('menu.Upscaler.Attach(view);',WALK); self.assertIn('menu.ApplyUpscalerPreference();',WALK); self.assertIn('menu.Upscaler.Apply();',WALK)
 def test_menu_row_persists_and_never_labels_an_unsupported_backend_active(self):
  self.assertIn('enum Row { Sound, Look, Quality, Upscaler, Trace, VSync, Resolution, Full, Hud, Fps, Play, Quit }',PAUSE); self.assertIn('static readonly string[] UpscalerNames = { "Native", "DLSS", "FSR2" };',PAUSE); self.assertIn('upscalerPreference = (UpscalerBackend)Get("upscaler"',PAUSE); self.assertIn('PlayerPrefs.SetInt(Prefix + "upscaler", (int)Upscaler.ActiveBackend);',PAUSE); self.assertIn('if (Upscaler.TrySelect(requested))',PAUSE); self.assertIn('upscalerUnavailable = requested != UpscalerBackend.NativeFullResolution;',PAUSE); self.assertIn('Here(Row item)=>tab==1?(int)item<10:tab==3&&(int)item>=10;',PAUSE); self.assertIn('if(index>=10)return new Rect(left,top+182+(index-10)*80,W,75);',PAUSE); self.assertIn('for(int i=0;i<10;i++)if(Visible((Row)i))DrawSetting((Row)i);',PAUSE)
 def test_runtime_capability_only_after_attach(self):
  self.assertNotIn('SupportsNativeDynamicResolution { get; } = SystemInfo.supportsDynamicResolution',ADAPTER)
  attach=ADAPTER.split('internal void Attach(Camera target)',1)[1].split('internal bool TrySelect',1)[0]
  self.assertIn('SupportsNativeDynamicResolution = camera != null && SystemInfo.supportsDynamicResolution;',attach)
if __name__=='__main__': unittest.main()
