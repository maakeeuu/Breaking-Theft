"""Source contracts for the isolated QA build and opt-in real-player probes."""
from pathlib import Path
import unittest

ASSETS = Path(__file__).resolve().parents[1] / 'Albuquerque/Assets'


class QAHarnessContracts(unittest.TestCase):
    def test_buildqa_has_separate_identity_path_and_restores_settings(self):
        src = (ASSETS/'Editor/Production.cs').read_text(encoding='utf-8-sig')
        self.assertTrue('public static void BuildQA()' in src, 'isolated BuildQA entry point missing')
        body = src.split('public static void BuildQA()',1)[1]
        for token in ('/BuildQA', '"ABQ QA"', '"Breaking Theft QA "',
                      'BuildOptions.CleanBuildCache', '-abqQaRunId',
                      'PlayerSettings.enableFrameTimingStats', 'finally',
                      'PlayerSettings.companyName=company',
                      'PlayerSettings.productName=product',
                      'PlayerSettings.enableFrameTimingStats=timing'):
            self.assertTrue(token in body, token)
        self.assertIn('Run(MainScene,"../Windows/Breaking Theft.exe")',src)

    def test_probe_uses_empty_run_directories_and_real_time(self):
        src = (ASSETS/'Game/Probe.cs').read_text(encoding='utf-8-sig')
        for token in ('-abqOutput','Guid.NewGuid()', 'Directory.EnumerateFileSystemEntries',
                      'FileMode.CreateNew','static float Step => Time.unscaledDeltaTime'):
            self.assertTrue(token in src, token)
        self.assertFalse('"../../..","work","check"' in src)

    def test_perf_route_requires_real_gpu_and_reports_only_valid_timing_samples(self):
        src = (ASSETS/'Game/Probe.cs').read_text(encoding='utf-8-sig')
        for token in ('-abqPerfFixed','-abqFrameMetrics','GraphicsDeviceType.Null',
                      'FrameTimingManager.CaptureFrameTimings','FrameTimingManager.GetLatestTimings',
                      'frameStartTimestamp','gpuFrameTime','cpuMainThreadFrameTime',
                      'RenderPipeline.SubmitRenderRequest','UI excluded','timings unavailable'):
            self.assertTrue(token in src, token)

    def test_jesse_probe_rejects_unknown_phase_and_verifies_completed_scenarios(self):
        src = (ASSETS/'Game/JesseHouseProbe.cs').read_text(encoding='utf-8-sig')
        for token in ('unknown or missing -jessePhase', 'validPhases.Contains(phase)',
                      'completedScenarios', 'requiredScenarios.All(completedScenarios.Contains)',
                      'successfulCaptures', 'WriteUniqueFrame'):
            self.assertTrue(token in src, token)

    def test_map_and_gameplay_runtime_probes_have_explicit_dispatch(self):
        src = (ASSETS/'Game/Probe.cs').read_text(encoding='utf-8-sig')
        for token in ('"-abqMap"', 'yield return MapRuntimeOnly()', '"-abqMapPerf"', 'yield return MapPerformanceOnly()',
                      '"-abqGameplayRegression"', 'yield return GameplayRegressionTest()'):
            self.assertTrue(token in src, token)

    def test_seed_is_qa_profile_only_and_hud_probe_uses_named_row(self):
        helper=ASSETS/'Interface/PauseMenu.QaProbe.cs'
        self.assertTrue(helper.is_file(), 'QA-only menu helper is absent')
        src=helper.read_text(encoding='utf-8-sig')
        for token in ('!Probe.Active','Application.companyName!="ABQ QA"',
                      'Application.productName.StartsWith("Breaking Theft QA "',
                      'choice!="FSR2"&&choice!="FSR3"', 'PlayerPrefs.SetInt(Prefix+UpscalerBootAttemptKey',
                      'while(focus!=desired','MoveFocus(1)'):
            self.assertTrue(token in src, token)
        probe=(ASSETS/'Game/Probe.cs').read_text(encoding='utf-8-sig')
        self.assertTrue('"-abqSeedRecovery"' in probe)
        self.assertTrue('ProbeNavigateTo("Hud")' in probe)

    def test_fixed_camera_benchmark_converges_to_same_qa_sky(self):
        src=(ASSETS/'Game/Probe.cs').read_text(encoding='utf-8-sig')
        body=src.split('IEnumerator FixedPerformance()',1)[1].split('static float Step',1)[0]
        for token in ('Clock.SkipTo(fixedTime)', 'walker.Sky.Advance(14*60,',
                      'RequestSkyEnvironmentUpdate()', 'skyMinutes=840'):
            self.assertTrue(token in body,token)

    def test_house_window_probe_checks_same_archived_aperture_and_real_backstop(self):
        src=(ASSETS/'Game/HouseWindowProbe.cs').read_text(encoding='utf-8-sig')
        for token in ('var apertureBounds=pane.bounds', 'box.excludeLayers=~0',
                      'apertureBounds.IntersectRay(centre,out float initialCrossing)',
                      'apertureBounds.IntersectRay(centre,out float afterCrossing)',
                      'box.Raycast(centre,out var afterContact,80)',
                      'afterCrossing<afterContact.distance', 'FarFace(centre,out float afterFar)', 'far+.04f', 'afterFar<afterContact.distance',
                      'afterSurface==fixture.name', 'PlayerFire(fixture.name)',
                      'Physics.RaycastAll', 'ABQ WINDOW FIXTURE'):
            self.assertTrue(token in src,token)

    def test_production_clean_cache_is_explicit_opt_in(self):
        src=(ASSETS/'Editor/Production.cs').read_text(encoding='utf-8-sig')
        body=src.split('public static void Build()',1)[1].split('public static void BuildQA()',1)[0]
        self.assertIn('"-abqCleanProduction"',body)
        self.assertIn('BuildOptions.CleanBuildCache',body)
        self.assertIn('Run(MainScene,"../Windows/Breaking Theft.exe")',body)

    def test_a1a_reload_probe_checks_real_second_scene_instance(self):
        src=(ASSETS/'Game/A1ACarWashProbe.cs').read_text(encoding='utf-8-sig')
        for token in ('"-a1aReload"', 'yield return A1AReloadOnly(site)',
                      'a1aReloadPhase==0', 'a1aReloadPhase=1',
                      'SceneManager.LoadSceneAsync', 'LoadSceneMode.Single',
                      'a1aReloadPhase==1', '!a1aReloadPrevious',
                      '!site.GetEntityId().Equals(a1aReloadPreviousId)',
                      'A1A CAR WASH RELOAD complete'):
            self.assertTrue(token in src,token)
