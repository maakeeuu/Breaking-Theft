using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace ABQ
{
    internal sealed class GraphicsUpscaler : IDisposable
    {
        static readonly string[] Names = { "Native", "DLSS", "FSR 2", "FSR 3", "FSR 4", "FSR 1" };
        const float QualityPercent = 100f / 1.5f;
        Camera camera;
        HDAdditionalCameraData hd;
        HDRenderPipelineAsset asset;
        List<string> priorities;
        string[] original;
        readonly Dictionary<string, bool> frameworkSupport = new Dictionary<string, bool>();
        const BindingFlags HdrpFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        static readonly FieldInfo DlssFlag = typeof(HDAdditionalCameraData).GetField("cameraCanRenderDLSS", HdrpFlags);
        static readonly FieldInfo Fsr2Flag = typeof(HDAdditionalCameraData).GetField("cameraCanRenderFSR2", HdrpFlags);
        static readonly FieldInfo FrameworkFlag = typeof(HDAdditionalCameraData).GetField("cameraCanRenderIUpscaler", HdrpFlags);
        static readonly FieldInfo FrameworkManager = typeof(HDRenderPipeline).GetField("upscaling", HdrpFlags);
        static readonly PropertyInfo DrsRequest = typeof(HDCamera).GetProperty("DynResRequest", HdrpFlags);
        // Debounce safe live selections; it is not a GPU synchronization barrier.
        const float SwitchDebounceSeconds = .25f;
        float lastSwitchTime = float.NegativeInfinity;
        internal UpscalerBackend ActiveBackend { get; private set; }
        internal bool ProtectedTransitions => SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D12 &&
            (SystemInfo.graphicsDeviceVendorID == 0x10DE ||
             (SystemInfo.graphicsDeviceVendor ?? "").IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) >= 0);
        internal bool RequiresRestart(UpscalerBackend requested) =>
            UpscalerPolicy.RequiresRestart(ProtectedTransitions, ActiveBackend, requested);
        internal bool CanSwitchNow => Time.unscaledTime - lastSwitchTime >= SwitchDebounceSeconds;
        internal bool HasReducedInput
        {
            get
            {
                if (!camera || ActiveBackend == UpscalerBackend.NativeFullResolution || !MatchesExpectedHdrpSelection()) return false;
                var rendered = HDCamera.GetOrCreate(camera);
                return rendered.actualWidth > 0 && rendered.actualHeight > 0 &&
                       rendered.actualWidth < camera.pixelWidth * .9f && rendered.actualHeight < camera.pixelHeight * .9f;
            }
        }
        internal bool OwnsAntialiasing => ActiveBackend != UpscalerBackend.NativeFullResolution && ActiveBackend != UpscalerBackend.FSR1;
        internal static string Name(UpscalerBackend choice) => Names[(int)choice];
        internal string StatusText
        {
            get
            {
                if (!camera) return "Native";
                var rendered = HDCamera.GetOrCreate(camera);
                if (ActiveBackend == UpscalerBackend.NativeFullResolution)
                    return rendered.actualWidth == camera.pixelWidth && rendered.actualHeight == camera.pixelHeight
                        ? "Native • 100%" : "Native • запрошен";
                if (!MatchesExpectedHdrpSelection())
                    return Name(ActiveBackend) + " • запрошен";
                // Actual internal width, not the requested percentage (hardware alignment can vary).
                return Name(ActiveBackend) + (camera.pixelWidth > 0 && rendered.actualWidth > 0
                    ? " • " + Mathf.RoundToInt(rendered.actualWidth * 100f / camera.pixelWidth) + "%" : "");
            }
        }

        // HDRP selection is observable even when native SDK execution is not.
        // Fail closed on missing internals: do not certify a guarded startup by scale alone.
        bool MatchesExpectedHdrpSelection()
        {
            if (!camera || !hd) return false;
            try
            {
                if (ActiveBackend == UpscalerBackend.DLSS) return DlssFlag?.GetValue(hd) is true;
                if (ActiveBackend == UpscalerBackend.FSR2) return Fsr2Flag?.GetValue(hd) is true;
                if (ActiveBackend == UpscalerBackend.FSR3 || ActiveBackend == UpscalerBackend.FSR4)
                {
                    if (!(FrameworkFlag?.GetValue(hd) is true)) return false;
                    var pipeline = RenderPipelineManager.currentPipeline as HDRenderPipeline;
                    var manager = pipeline == null ? null : FrameworkManager?.GetValue(pipeline) as Upscaling;
                    return manager?.activeUpscaler?.upscalerId == Id(ActiveBackend);
                }
                if (ActiveBackend == UpscalerBackend.FSR1)
                {
                    var state = DrsRequest?.GetValue(HDCamera.GetOrCreate(camera));
                    if (state == null) return false;
                    return state.GetType().GetField("enabled", HdrpFlags)?.GetValue(state) is true &&
                           state.GetType().GetField("filter", HdrpFlags)?.GetValue(state) is DynamicResUpscaleFilter filter &&
                           filter == DynamicResUpscaleFilter.EdgeAdaptiveScalingUpres;
                }
                return false;
            }
            catch (Exception)
            {
                return false;
            }
        }

        static string Id(UpscalerBackend b) => b == UpscalerBackend.FSR4 ? "amd.fsr4" :
            b == UpscalerBackend.FSR3 ? "amd.fsr3" : b == UpscalerBackend.FSR2 ? "FSR2" :
            b == UpscalerBackend.DLSS ? "DLSS" : null;

        internal void Attach(Camera target)
        {
            Dispose();
            camera = target;
            hd = camera ? camera.GetComponent<HDAdditionalCameraData>() : null;
            BindAsset();
            ApplyNative();
        }

        void BindAsset()
        {
            var next = GraphicsSettings.currentRenderPipeline as HDRenderPipelineAsset;
            if (next == asset && priorities != null) return;
            RestorePriorities();
            asset = next;
            priorities = asset ? asset.currentPlatformRenderPipelineSettings.dynamicResolutionSettings.advancedUpscalerNames : null;
            original = priorities?.ToArray();
            frameworkSupport.Clear();
        }

        void RestorePriorities()
        {
            if (priorities == null || original == null) return;
            priorities.Clear();
            priorities.AddRange(original);
        }

        bool Supports(UpscalerBackend requested, bool verifyFramework = true)
        {
            if (!camera || !hd) return false;
            if (requested == UpscalerBackend.NativeFullResolution) return true;
            // FSR4 is an RDNA4-only provider. Avoid instantiating the AMD
            // provider on NVIDIA hardware during a settings switch.
            if (requested == UpscalerBackend.FSR4 && SystemInfo.graphicsDeviceVendorID != 0x1002 &&
                (string.IsNullOrEmpty(SystemInfo.graphicsDeviceVendor) ||
                 SystemInfo.graphicsDeviceVendor.IndexOf("AMD", StringComparison.OrdinalIgnoreCase) < 0))
            {
                Debug.LogWarning("ABQ FSR4 unavailable: AMD GPU required; keeping the current upscaler.");
                return false;
            }
            if (!asset || priorities == null || !asset.currentPlatformRenderPipelineSettings.dynamicResolutionSettings.enabled)
                return false;
            if (!SystemInfo.supportsComputeShaders) return false;

            // FSR1 is the real HDRP EASU/RCAS filter, not bilinear scaling labelled "FSR".
            if (requested == UpscalerBackend.FSR1) return true;
            string id = Id(requested);
            if (id == null || Array.IndexOf(original, id) < 0) return false;
            if (requested == UpscalerBackend.DLSS) return HDDynamicResolutionPlatformCapabilities.DLSSDetected;
            if (requested == UpscalerBackend.FSR2) return HDDynamicResolutionPlatformCapabilities.FSR2Detected;
            if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D12) return false;

            // Checking that AMDUnityPlugin.dll exists does not prove that FSR3/4 runs on this GPU.
            // Query the actual registered Unity provider, the same native-device check HDRP uses.
            if (frameworkSupport.TryGetValue(id, out bool supported)) return supported;
            if (!UpscalerRegistry.s_RegisteredUpscalers.TryGetValue(id, out var registration)) return false;
            if (!verifyFramework) return true;
            try
            {
                var implementation = (IUpscaler)Activator.CreateInstance(registration.UpscalerType);
                supported = implementation.isSupportedOnDevice;
            }
            catch (Exception ex)
            {
                supported = false;
                Debug.LogWarning($"ABQ {id} unavailable: {ex.Message}");
            }
            frameworkSupport[id] = supported;
            return supported;
        }

        internal bool TrySelect(UpscalerBackend requested, bool startup = false)
        {
            if (requested == ActiveBackend) return true;
            if (!startup && RequiresRestart(requested)) return false;
            if (startup && ActiveBackend != UpscalerBackend.NativeFullResolution) return false;
            if (!startup && !CanSwitchNow) return false;
            BindAsset();
            if (!Supports(requested)) return false;
            try
            {
                if (requested == UpscalerBackend.NativeFullResolution)
                {
                    ApplyNative();
                    lastSwitchTime = Time.unscaledTime;
                    Debug.Log("ABQ upscaler active backend=Native provider=none");
                    return true;
                }

                if (ActiveBackend != UpscalerBackend.NativeFullResolution) ApplyNative();

                // HDRP 17.7 evaluates this priority list every frame; just setting camera toggles cannot
                // select an IUpscaler. Limit the in-memory list to the selected, supported provider.
                // Preserve the serialized build-time inclusion list; restore it on Native/dispose.
                priorities.Clear();
                string id = Id(requested);
                if (id != null) priorities.Add(id);
                hd.allowDeepLearningSuperSampling = requested == UpscalerBackend.DLSS;
                hd.allowFidelityFX2SuperResolution = requested == UpscalerBackend.FSR2;
                hd.deepLearningSuperSamplingUseOptimalSettings = true;
                hd.fidelityFX2SuperResolutionUseCustomQualitySettings = true;
                hd.fidelityFX2SuperResolutionUseOptimalSettings = true;
                hd.fidelityFX2SuperResolutionQuality = 0; // AMD Quality, 1.5x per axis
                hd.allowDynamicResolution = camera.allowDynamicResolution = true;
                DynamicResolutionHandler.SetUpscaleFilter(camera, requested == UpscalerBackend.FSR1
                    ? DynamicResUpscaleFilter.EdgeAdaptiveScalingUpres
                    : asset.currentPlatformRenderPipelineSettings.dynamicResolutionSettings.upsampleFilter);
                DynamicResolutionHandler.SetDynamicResScaler(QualityScale, DynamicResScalePolicyType.ReturnsPercentage);
                ActiveBackend = requested;
                GraphicsSampling.ApplyCamera(hd, OwnsAntialiasing);
                lastSwitchTime = Time.unscaledTime;
                Debug.Log($"ABQ upscaler active backend={ActiveBackend} provider={id}");
                return true;
            }
            catch (Exception ex)
            {
                // Never leave a half-switched provider in HDRP.  Native is the
                // safe baseline; the next user action may select a provider
                // again after the debounce interval.
                Debug.LogWarning($"ABQ upscaler switch to {requested} failed; restoring Native: {ex.Message}");
                try { ApplyNative(); } catch (Exception restore) { Debug.LogWarning($"ABQ upscaler restore failed: {restore.Message}"); }
                return false;
            }
        }

        static float QualityScale() => QualityPercent;
        static float NativeScale() => 100f;

        internal UpscalerBackend NextSupported(UpscalerBackend from, int dir)
        {
            BindAsset();
            // The restart-only FSR3 choice is checked by the registered provider at boot;
            // do not instantiate another native provider to browse the settings row.
            return UpscalerPolicy.Next(from, dir, requested =>
                Supports(requested, !UpscalerPolicy.NeedsBootGuard(ProtectedTransitions, requested)));
        }

        internal void Apply()
        {
            if (!TrySelect(ActiveBackend)) ApplyNative();
        }

        internal void ApplyNative()
        {
            RestorePriorities();
            ActiveBackend = UpscalerBackend.NativeFullResolution;
            if (!camera) return;
            camera.allowDynamicResolution = false;
            if (hd)
            {
                hd.allowDynamicResolution = false;
                hd.allowDeepLearningSuperSampling = false;
                hd.allowFidelityFX2SuperResolution = false;
            }
            if (asset) DynamicResolutionHandler.SetUpscaleFilter(camera, asset.currentPlatformRenderPipelineSettings.dynamicResolutionSettings.upsampleFilter);
            DynamicResolutionHandler.SetDynamicResScaler(NativeScale, DynamicResScalePolicyType.ReturnsPercentage);
            if (ScalableBufferManager.widthScaleFactor != 1f || ScalableBufferManager.heightScaleFactor != 1f)
                ScalableBufferManager.ResizeBuffers(1f, 1f);
            GraphicsSampling.ApplyCamera(hd, OwnsAntialiasing);
        }

        public void Dispose()
        {
            ApplyNative();
            camera = null;
            hd = null;
            asset = null;
            priorities = null;
            original = null;
            frameworkSupport.Clear();
        }
    }
}
