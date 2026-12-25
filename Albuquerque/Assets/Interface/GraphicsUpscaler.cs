using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace ABQ
{
    // Values 0..2 are already stored in existing profiles.
    internal enum UpscalerBackend : byte { NativeFullResolution, DLSS, FSR2, FSR3, FSR4, FSR1 }

    internal sealed class GraphicsUpscaler : IDisposable
    {
        static readonly UpscalerBackend[] Order = { UpscalerBackend.NativeFullResolution, UpscalerBackend.DLSS,
            UpscalerBackend.FSR4, UpscalerBackend.FSR3, UpscalerBackend.FSR2, UpscalerBackend.FSR1 };
        static readonly string[] Names = { "Native", "DLSS", "FSR 2", "FSR 3", "FSR 4", "FSR 1" };
        const float QualityPercent = 100f / 1.5f;
        Camera camera;
        HDAdditionalCameraData hd;
        HDRenderPipelineAsset asset;
        List<string> priorities;
        string[] original;
        readonly Dictionary<string, bool> frameworkSupport = new Dictionary<string, bool>();
        // HDRP reads the provider priority list from the render thread.  Do not
        // rewrite it repeatedly while the settings row is being held/rapidly
        // clicked: native providers can still be releasing their previous
        // resources and a second mutation in the same frame has caused player
        // crashes on some drivers.  A short unscaled debounce keeps switching
        // deterministic without changing quality or resolution.
        const float SwitchDebounceSeconds = .25f;
        float lastSwitchTime = float.NegativeInfinity;
        internal UpscalerBackend ActiveBackend { get; private set; }
        internal bool OwnsAntialiasing => ActiveBackend != UpscalerBackend.NativeFullResolution && ActiveBackend != UpscalerBackend.FSR1;
        internal static string Name(UpscalerBackend choice) => Names[(int)choice];
        internal string StatusText
        {
            get
            {
                if (!camera || ActiveBackend == UpscalerBackend.NativeFullResolution) return "Native • 100%";
                // Actual internal width, not the requested percentage (hardware alignment can vary).
                var rendered = HDCamera.GetOrCreate(camera);
                return Name(ActiveBackend) + (camera.pixelWidth > 0 && rendered.actualWidth > 0
                    ? " • " + Mathf.RoundToInt(rendered.actualWidth * 100f / camera.pixelWidth) + "%" : "");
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

        bool Supports(UpscalerBackend requested)
        {
            if (!camera || !hd) return false;
            if (requested == UpscalerBackend.NativeFullResolution) return true;
            // FSR4 is an RDNA4-only provider. Avoid instantiating the AMD
            // provider on NVIDIA hardware during a settings switch.
            if (requested == UpscalerBackend.FSR4 &&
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

        internal bool TrySelect(UpscalerBackend requested)
        {
            if (requested == ActiveBackend) return true;
            if (Time.unscaledTime - lastSwitchTime < SwitchDebounceSeconds) return false;
            BindAsset();
            if (!Supports(requested)) return false; // never discard a working choice on an unavailable one
            try
            {
                // Clear the previous provider before mutating HDRP's shared
                // priority list. This prevents a DLSS/FSR teardown race on
                // the render thread during rapid settings changes.
                var previous = ActiveBackend;
                if (previous != UpscalerBackend.NativeFullResolution) ApplyNative();
                if (requested == UpscalerBackend.NativeFullResolution)
                {
                    ApplyNative();
                    lastSwitchTime = Time.unscaledTime;
                    Debug.Log("ABQ upscaler active backend=Native provider=none");
                    return true;
                }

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

        internal void Step(int dir)
        {
            int from = Array.IndexOf(Order, ActiveBackend);
            for (int n = 1; n <= Order.Length; n++)
            {
                int i = (from + (dir < 0 ? -n : n) + Order.Length) % Order.Length;
                if (TrySelect(Order[i])) return;
            }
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
