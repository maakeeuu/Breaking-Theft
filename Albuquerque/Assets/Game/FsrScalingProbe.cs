using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace ABQ
{
    public sealed partial class PauseMenu
    {
        internal void ProbeStepUpscaler() => Adjust(Row.Upscaler, 1);
        internal UpscalerBackend ProbeRequestedUpscaler => upscalerPreference;

        internal static bool TryProbeStartupUpscaler(out UpscalerBackend requested)
        {
            requested = UpscalerBackend.NativeFullResolution;
            if (!Probe.Active) return false;
            var args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, "-abqFsrScaling") < 0) return false;
            int index = Array.IndexOf(args, "-abqFsrStartup");
            return index >= 0 && index + 1 < args.Length &&
                   Enum.TryParse(args[index + 1], true, out requested) &&
                   Enum.IsDefined(typeof(UpscalerBackend), requested);
        }
    }

    public sealed partial class Probe
    {
        // QA inspects HDRP's per-camera selection, not the native SDK dispatch itself.
        static string ActualUpscaler(Camera camera)
        {
            const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            var data = camera.GetComponent<HDAdditionalCameraData>();
            bool Used(string flag) => typeof(HDAdditionalCameraData).GetField(flag, Flags)?.GetValue(data) is true;
            if (Used("cameraCanRenderDLSS")) return "DLSS";
            if (Used("cameraCanRenderFSR2")) return "FSR2";
            if (Used("cameraCanRenderSTP")) return "STP";
            if (Used("cameraCanRenderIUpscaler"))
            {
                var pipeline = RenderPipelineManager.currentPipeline as HDRenderPipeline;
                var manager = typeof(HDRenderPipeline).GetField("upscaling", Flags)?.GetValue(pipeline) as Upscaling;
                return manager?.activeUpscaler?.upscalerId ?? "UNKNOWN";
            }
            var state = typeof(HDCamera).GetProperty("DynResRequest", Flags)?.GetValue(HDCamera.GetOrCreate(camera));
            if (state == null) return "UNKNOWN";
            if (!(state.GetType().GetField("enabled", Flags)?.GetValue(state) is true)) return "Native";
            return state.GetType().GetField("filter", Flags)?.GetValue(state)?.ToString() ?? "UNKNOWN";
        }

        static readonly string[] ExpectedUpscaler = { "Native", "DLSS", "FSR2", "amd.fsr3", "amd.fsr4", "EdgeAdaptiveScalingUpres" };

        IEnumerator WaitUpscalerFrames()
        {
            yield return new WaitForSecondsRealtime(.35f);
            for (int k = 0; k < 16; k++) yield return null;
            yield return new WaitForEndOfFrame();
        }

        void CheckUpscalerFrame(PauseMenu menu, Camera camera)
        {
            var rendered = HDCamera.GetOrCreate(camera);
            var active = menu.Upscaler.ActiveBackend;
            string selected = ActualUpscaler(camera);
            int iw = rendered.actualWidth, ih = rendered.actualHeight;
            int ow = camera.pixelWidth, oh = camera.pixelHeight;
            Debug.Log($"ABQ FSR sample: {SystemInfo.graphicsDeviceType} requested={menu.ProbeRequestedUpscaler} active={active} hdrp={selected} input={iw}x{ih} output={ow}x{oh}");
            Check(selected == ExpectedUpscaler[(int)active], "HDRP selected filter: " + selected);
            if (active == UpscalerBackend.NativeFullResolution)
                Check(iw == ow && ih == oh, "Native restores one-to-one pixels");
            else
                Check(iw > 0 && ih > 0 && iw < ow * .9f && ih < oh * .9f,
                    "actual reduced camera input and unchanged output");
        }

        IEnumerator CaptureUpscalerFrame(string name)
        {
            // Capture the presented game camera, without a HUD that could mask a black scene.
            bool previous = CapturingHead;
            CapturingHead = true;
            try
            {
                yield return null;
                yield return new WaitForEndOfFrame();
                SaveFrame(name);
            }
            finally { CapturingHead = previous; }
        }

        IEnumerator FsrScalingOnly()
        {
            var menu = walker.menu;
            var camera = walker.view;
            menu.SetPaused(false);

            // Exercise a native temporal FSR startup in its own player process.
            // No persistent profile is written by Probe.Active.
            bool validStartup = PauseMenu.TryProbeStartupUpscaler(out var startup);
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-abqFsrStartup") >= 0 && !validStartup)
            {
                Check(false, "invalid -abqFsrStartup argument");
                Application.Quit(1);
                yield break;
            }
            if (validStartup)
            {
                yield return WaitUpscalerFrames();
                Check(menu.Upscaler.ActiveBackend == startup, "startup provider active: " + startup);
                CheckUpscalerFrame(menu, camera);
                yield return CaptureUpscalerFrame("FsrStartup" + startup);
                if (menu.Upscaler.RequiresRestart(UpscalerBackend.NativeFullResolution))
                {
                    var before = menu.Upscaler.ActiveBackend;
                    menu.ProbeStepUpscaler();
                    yield return WaitUpscalerFrames();
                    Check(menu.ProbeRequestedUpscaler != before &&
                        menu.Upscaler.RequiresRestart(menu.ProbeRequestedUpscaler) &&
                        menu.Upscaler.ActiveBackend == before, "leaving startup FSR queues restart without a live switch");
                    CheckUpscalerFrame(menu, camera);
                }
                Debug.Log($"ABQ FSR startup complete. Passed = {!failed}");
                Application.Quit(failed ? 1 : 0);
                yield break;
            }

            var seen = new HashSet<UpscalerBackend>();
            var deferred = new HashSet<UpscalerBackend>();
            menu.Upscaler.ApplyNative();
            for (int step = 0; step < 7; step++)
            {
                var before = menu.Upscaler.ActiveBackend;
                if (step > 0) menu.ProbeStepUpscaler();
                yield return WaitUpscalerFrames();
                var choice = menu.ProbeRequestedUpscaler;
                bool pending = menu.Upscaler.RequiresRestart(choice);
                CheckUpscalerFrame(menu, camera);
                if (pending)
                {
                    Check(deferred.Add(choice) && menu.Upscaler.ActiveBackend == before,
                        "restart-only choice keeps the live provider: " + choice);
                    continue;
                }

                Check(menu.Upscaler.ActiveBackend == choice, "non-deferred choice applied");
                if (choice == UpscalerBackend.NativeFullResolution)
                {
                    if (step != 0) break;
                }
                else
                {
                    Check(seen.Add(choice), "no repeated/stuck menu option");
                    yield return CaptureUpscalerFrame("FsrProbe" + choice);
                }
            }

            Check(menu.Upscaler.ActiveBackend == UpscalerBackend.NativeFullResolution &&
                seen.Contains(UpscalerBackend.FSR1), "spatial FSR reachable and returns to Native");
            if (HDDynamicResolutionPlatformCapabilities.DLSSDetected)
                Check(seen.Contains(UpscalerBackend.DLSS), "detected DLSS actually selected and scaled");
            if (HDDynamicResolutionPlatformCapabilities.FSR2Detected)
                Check(menu.Upscaler.ProtectedTransitions ? deferred.Contains(UpscalerBackend.FSR2) :
                    seen.Contains(UpscalerBackend.FSR2), "detected temporal FSR2 offered safely");
            Debug.Log($"ABQ FSR complete. Passed = {!failed}");
            Application.Quit(failed ? 1 : 0);
        }
    }
}
