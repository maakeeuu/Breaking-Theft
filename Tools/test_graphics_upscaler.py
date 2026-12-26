"""Offline upscaler contracts plus an executable test of the production transition policy."""
import os
from pathlib import Path
import re
import shutil
import subprocess
import tempfile
import unittest

ROOT = Path(__file__).resolve().parents[1]
ASSETS = ROOT / 'Albuquerque/Assets'
MENU = (ASSETS/'Interface/PauseMenu.cs').read_text(encoding='utf-8')
ADAPTER = (ASSETS/'Interface/GraphicsUpscaler.cs').read_text(encoding='utf-8')
ASSET = (ASSETS/'HDRPDefaultResources/Sandia.asset').read_text(encoding='utf-8')
PROBE = (ASSETS/'Game/FsrScalingProbe.cs').read_text(encoding='utf-8')
POLICY = ASSETS/'Interface/UpscalerPolicy.cs'

class GraphicsUpscalerTests(unittest.TestCase):
    def test_quality_scale_fits_asset(self):
        floor = float(re.search(r'^      minPercentage: ([\d.]+)', ASSET, re.M)[1])
        self.assertLessEqual(floor, 65)
        self.assertIn('maxPercentage: 100', ASSET)
        self.assertIn('forceResolution: 0', ASSET)
        self.assertRegex(ASSET, r'(?m)^      DLSSPerfQualitySetting: 2$')

    def test_desired_preference_is_not_overwritten_by_effective_fallback(self):
        self.assertIn('PlayerPrefs.SetInt(Prefix + "upscaler", (int)upscalerPreference);', MENU)
        self.assertNotIn('upscalerPreference = Upscaler.ActiveBackend;', MENU)
        self.assertIn('Upscaler.NextSupported(upscalerPreference, dir)', MENU)
        self.assertIn('Upscaler.RequiresRestart(requested)', MENU)

    def test_affected_live_transition_guard_precedes_provider_mutation(self):
        body = ADAPTER.split('internal bool TrySelect(', 1)[1]
        self.assertIn('bool startup = false', body)
        self.assertIn('if (!startup && RequiresRestart(requested)) return false;', body)
        self.assertLess(body.index('if (!startup && RequiresRestart(requested))'), body.index('BindAsset();'))

    def test_guarded_startup_is_persistent_but_not_in_probes(self):
        self.assertIn('UpscalerPolicy.NeedsBootGuard', MENU)
        self.assertIn('UpscalerPolicy.RecoverFromBootAttempt', MENU)
        self.assertIn('!Probe.Active', MENU)
        self.assertIn('upscalerBootAttempt', MENU)
        self.assertIn('ConfirmUpscalerBoot', MENU)

    def test_boot_guard_and_status_require_expected_hdrp_selection(self):
        reduced = ADAPTER.split('internal bool HasReducedInput', 1)[1].split('internal bool OwnsAntialiasing', 1)[0]
        self.assertIn('MatchesExpectedHdrpSelection()', reduced)
        status = ADAPTER.split('internal string StatusText', 1)[1].split('static string Id', 1)[0]
        self.assertIn('MatchesExpectedHdrpSelection()', status)
        self.assertIn('cameraCanRenderFSR2', ADAPTER)
        self.assertIn('cameraCanRenderIUpscaler', ADAPTER)
        self.assertIn('activeUpscaler?.upscalerId', ADAPTER)

    def test_fsr4_vendor_guard_recognizes_the_amd_pci_vendor(self):
        self.assertIn('SystemInfo.graphicsDeviceVendorID != 0x1002', ADAPTER)

    def test_temporal_and_spatial_renderers_are_distinguished(self):
        self.assertIn('HDDynamicResolutionPlatformCapabilities.FSR2Detected', ADAPTER)
        self.assertIn('EdgeAdaptiveScalingUpres', ADAPTER)
        self.assertIn('GraphicsSampling.ApplyCamera(hd, OwnsAntialiasing)', ADAPTER)

    def test_renderer_measurement_and_reachability(self):
        self.assertIn('actualWidth', PROBE)
        self.assertIn('actualHeight', PROBE)
        self.assertIn('cameraCanRenderFSR2', PROBE)
        self.assertIn('WaitForEndOfFrame', PROBE)
        self.assertIn('WaitForSecondsRealtime', PROBE)
        self.assertIn('seen.Contains(UpscalerBackend.DLSS)', PROBE)
        self.assertIn('Upscaler.RequiresRestart', PROBE)

    def test_upsampling_frames_exclude_hud_without_resizing_native_context(self):
        capture=PROBE.split('IEnumerator CaptureUpscalerFrame(',1)
        self.assertEqual(len(capture),2)
        body=capture[1].split('IEnumerator FsrScalingOnly()',1)[0]
        self.assertIn('CapturingHead = true;',body)
        self.assertIn('yield return new WaitForEndOfFrame();',body)
        self.assertIn('SaveFrame(name);',body)
        self.assertIn('finally { CapturingHead = previous; }',body)
        self.assertNotIn('SubmitRenderRequest',body)
        self.assertIn('yield return CaptureUpscalerFrame("FsrStartup" + startup);',PROBE)
        self.assertIn('yield return CaptureUpscalerFrame("FsrProbe" + choice);',PROBE)

    def test_invalid_startup_probe_argument_fails_instead_of_running_normal_cycle(self):
        self.assertIn('invalid -abqFsrStartup argument', PROBE)
        self.assertIn('Application.Quit(1);', PROBE)

    def test_policy_executes_all_transition_pairs_and_pending_choices(self):
        self.assertTrue(POLICY.is_file(), 'Production policy must be independent of Unity to exercise transitions offline')
        dotnet = shutil.which('dotnet')
        if not dotnet:
            self.skipTest('No .NET SDK; run the in-player provider probes as well')
        version = subprocess.run([dotnet, '--version'], check=True, capture_output=True, text=True).stdout.strip()
        major = int(version.split('.')[0])
        if major < 6:
            self.skipTest('The offline C# harness requires .NET 6+')
        harness = r'''
using System;
using ABQ;

static class PolicyTest
{
    static void Check(bool ok, string description)
    {
        if (!ok) throw new Exception(description);
    }

    static bool Temporal(UpscalerBackend b) =>
        b == UpscalerBackend.FSR2 || b == UpscalerBackend.FSR3 || b == UpscalerBackend.FSR4;

    static int Main()
    {
        foreach (UpscalerBackend active in Enum.GetValues(typeof(UpscalerBackend)))
        foreach (UpscalerBackend requested in Enum.GetValues(typeof(UpscalerBackend)))
        {
            bool expected = active != requested && (Temporal(active) || Temporal(requested));
            Check(UpscalerPolicy.RequiresRestart(true, active, requested) == expected, $"NVIDIA/DX12 {active}->{requested}");
            Check(!UpscalerPolicy.RequiresRestart(false, active, requested), $"unaffected {active}->{requested}");
        }

        foreach (UpscalerBackend requested in Enum.GetValues(typeof(UpscalerBackend)))
        {
            Check(UpscalerPolicy.NeedsBootGuard(true, requested) == Temporal(requested), $"guard {requested}");
            Check(!UpscalerPolicy.NeedsBootGuard(false, requested), $"unaffected guard {requested}");
            Check(UpscalerPolicy.RecoverFromBootAttempt(true, requested, (int)requested) == Temporal(requested), $"matching boot marker {requested}");
            Check(!UpscalerPolicy.RecoverFromBootAttempt(true, requested, -1), $"clean boot {requested}");
            Check(!UpscalerPolicy.RecoverFromBootAttempt(false, requested, (int)requested), $"unaffected recovery {requested}");
        }

        bool Supported(UpscalerBackend b) => b != UpscalerBackend.FSR4;
        var chosen = UpscalerPolicy.Next(UpscalerBackend.NativeFullResolution, 1, Supported);
        Check(chosen == UpscalerBackend.DLSS, "native -> DLSS");
        chosen = UpscalerPolicy.Next(chosen, 1, Supported);
        Check(chosen == UpscalerBackend.FSR3, "skip unavailable FSR4");
        chosen = UpscalerPolicy.Next(chosen, 1, Supported);
        Check(chosen == UpscalerBackend.FSR2, "step from queued desire, not from active DLSS");
        chosen = UpscalerPolicy.Next(chosen, 1, Supported);
        Check(chosen == UpscalerBackend.FSR1, "spatial FSR remains live when the active provider is DLSS");
        Check(UpscalerPolicy.Next(chosen, 1, Supported) == UpscalerBackend.NativeFullResolution, "cycle back to native");
        Check(UpscalerPolicy.Next(UpscalerBackend.NativeFullResolution, -1, Supported) == UpscalerBackend.FSR1, "reverse cycle");
        Console.WriteLine("upscaler policy PASS");
        return 0;
    }
}
'''
        with tempfile.TemporaryDirectory(prefix='abq-upscaler-policy-') as tmp:
            directory = Path(tmp)
            (directory/'Policy.cs').write_text(POLICY.read_text(encoding='utf-8'), encoding='utf-8')
            (directory/'Program.cs').write_text(harness, encoding='utf-8')
            (directory/'Policy.csproj').write_text(
                '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup>'
                f'<TargetFramework>net{major}.0</TargetFramework><OutputType>Exe</OutputType>'
                '<RestoreIgnoreFailedSources>true</RestoreIgnoreFailedSources>'
                '</PropertyGroup></Project>', encoding='utf-8')
            result = subprocess.run(
                [dotnet, 'run', '--project', str(directory/'Policy.csproj'), '--configuration', 'Release'],
                cwd=tmp, capture_output=True, text=True, timeout=90,
                env={**os.environ, 'DOTNET_CLI_TELEMETRY_OPTOUT':'1', 'DOTNET_NOLOGO':'1'})
            self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
            self.assertIn('upscaler policy PASS', result.stdout)

if __name__ == '__main__':
    unittest.main()
