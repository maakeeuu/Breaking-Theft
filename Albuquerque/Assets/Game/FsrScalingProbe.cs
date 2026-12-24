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
    }

    public sealed partial class Probe
    {
        // HDRP 17.7 does not publish per-camera executed-provider telemetry.
        // Read HDRP's own per-frame selection for QA only; gameplay never relies on reflection.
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

        IEnumerator FsrScalingOnly()
        {
            var menu = walker.menu;
            var camera = walker.view;
            var rendered = HDCamera.GetOrCreate(camera);
            var expected = new[] { "Native", "DLSS", "FSR2", "amd.fsr3", "amd.fsr4", "EdgeAdaptiveScalingUpres" };
            var seen = new HashSet<UpscalerBackend>();
            bool scaled = false;
            menu.SetPaused(false);
            menu.Upscaler.ApplyNative();
            for (int step = 0; step < 7; step++)
            {
                // User menu path. Frames must actually render; a menu string/DRS request is not evidence.
                if (step > 0) menu.ProbeStepUpscaler();
                for (int k = 0; k < 16; k++) yield return null;
                yield return new WaitForEndOfFrame();
                var choice = menu.Upscaler.ActiveBackend;
                string executed = ActualUpscaler(camera);
                int iw = rendered.actualWidth, ih = rendered.actualHeight;
                int ow = camera.pixelWidth, oh = camera.pixelHeight;
                Debug.Log($"ABQ FSR sample: {SystemInfo.graphicsDeviceType} requested={choice} actual={executed} input={iw}x{ih} output={ow}x{oh}");
                Check(executed == expected[(int)choice], "HDRP executed requested filter: " + executed);
                if (choice == UpscalerBackend.NativeFullResolution)
                {
                    Check(iw == ow && ih == oh, "Native restores one-to-one pixels");
                    if (step != 0) break;
                }
                else
                {
                    Check(seen.Add(choice), "no repeated/stuck menu option");
                    Check(iw > 0 && ih > 0 && iw < ow * .9f && ih < oh * .9f, "actual reduced camera input and unchanged output");
                    if (choice != UpscalerBackend.DLSS) scaled = true;
                    SaveFrame("FsrProbe" + choice);
                }
            }
            Check(menu.Upscaler.ActiveBackend == UpscalerBackend.NativeFullResolution && scaled, "FSR reachable and returns to Native");
            if (HDDynamicResolutionPlatformCapabilities.FSR2Detected) Check(seen.Contains(UpscalerBackend.FSR2), "detected temporal FSR2 actually rendered");
            Debug.Log($"ABQ FSR complete. Passed = {!failed}");
            Application.Quit(failed ? 1 : 0);
        }
    }
}
