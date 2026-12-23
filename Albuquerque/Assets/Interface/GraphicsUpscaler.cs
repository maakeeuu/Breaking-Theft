using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace ABQ
{
    internal enum UpscalerBackend : byte
    {
        NativeFullResolution,
        DLSS,
        FSR2
    }

    internal interface IGraphicsUpscalerProvider
    {
        UpscalerBackend Backend { get; }
        bool IsSupported(Camera camera);
        bool Apply(Camera camera);
        void Disable(Camera camera);
    }

    static class UpscalerAssetContract
    {
        internal static bool Has(string upscalerName)
        {
            var asset = GraphicsSettings.currentRenderPipeline as HDRenderPipelineAsset;
            if (asset == null) return false;
            var settings = asset.currentPlatformRenderPipelineSettings.dynamicResolutionSettings;
            return settings.enabled && settings.advancedUpscalerNames != null &&
                   settings.advancedUpscalerNames.Contains(upscalerName);
        }

        internal static bool SupportsFsr2Platform()
        {
            if (!SystemInfo.supportsComputeShaders) return false;
            var type = SystemInfo.graphicsDeviceType;
            return type == GraphicsDeviceType.Direct3D11 ||
                   type == GraphicsDeviceType.Direct3D12 ||
                   type == GraphicsDeviceType.Vulkan;
        }
    }

    internal static class GraphicsUpscalerRegistry
    {
        static readonly List<IGraphicsUpscalerProvider> providers = new List<IGraphicsUpscalerProvider>();
        internal static IReadOnlyList<IGraphicsUpscalerProvider> Providers => providers;

        static GraphicsUpscalerRegistry()
        {
#if ENABLE_NVIDIA
            Register(new NvidiaDlssProvider());
#endif
#if ENABLE_AMD
            Register(new AmdFsr2Provider());
#endif
        }

        internal static void Register(IGraphicsUpscalerProvider provider)
        {
            if (provider == null || provider.Backend == UpscalerBackend.NativeFullResolution || providers.Exists(p => p.Backend == provider.Backend)) return;
            providers.Add(provider);
        }

#if ENABLE_NVIDIA
        sealed class NvidiaDlssProvider : IGraphicsUpscalerProvider
        {
            public UpscalerBackend Backend => UpscalerBackend.DLSS;

            public bool IsSupported(Camera camera)
            {
                if (camera == null || !UpscalerAssetContract.Has("DLSS") ||
                    !SystemInfo.graphicsDeviceVendor.ToLowerInvariant().Contains("nvidia")) return false;
                if (!UnityEngine.NVIDIA.NVUnityPlugin.IsLoaded()) return false;
                var device = UnityEngine.NVIDIA.GraphicsDevice.CreateGraphicsDevice();
                return device != null && device.IsFeatureAvailable(UnityEngine.NVIDIA.GraphicsDeviceFeature.DLSS);
            }

            public bool Apply(Camera camera)
            {
                if (!IsSupported(camera)) return false;
                var hd = camera.GetComponent<HDAdditionalCameraData>();
                if (hd == null) return false;
                camera.allowDynamicResolution = true;
                hd.allowDynamicResolution = true;
                hd.allowDeepLearningSuperSampling = true;
                hd.deepLearningSuperSamplingUseOptimalSettings = true;
                hd.allowFidelityFX2SuperResolution = false;
                Debug.Log("ABQ upscaler: DLSS enabled through HDRP dynamic resolution.");
                return true;
            }

            public void Disable(Camera camera)
            {
                var hd = camera ? camera.GetComponent<HDAdditionalCameraData>() : null;
                if (camera) camera.allowDynamicResolution = false;
                if (hd != null) hd.allowDeepLearningSuperSampling = false;
            }
        }
#endif

#if ENABLE_AMD
        sealed class AmdFsr2Provider : IGraphicsUpscalerProvider
        {
            public UpscalerBackend Backend => UpscalerBackend.FSR2;

            public bool IsSupported(Camera camera)
            {
                if (camera == null || !UpscalerAssetContract.Has("FSR2") ||
                    !UpscalerAssetContract.SupportsFsr2Platform()) return false;
                if (!UnityEngine.AMD.AMDUnityPlugin.IsLoaded()) return false;
                return UnityEngine.AMD.GraphicsDevice.CreateGraphicsDevice() != null;
            }

            public bool Apply(Camera camera)
            {
                if (!IsSupported(camera)) return false;
                var hd = camera.GetComponent<HDAdditionalCameraData>();
                if (hd == null) return false;
                camera.allowDynamicResolution = true;
                hd.allowDynamicResolution = true;
                hd.allowDeepLearningSuperSampling = false;
                hd.allowFidelityFX2SuperResolution = true;
                hd.fidelityFX2SuperResolutionUseOptimalSettings = true;
                Debug.Log("ABQ upscaler: FSR2 enabled through HDRP dynamic resolution.");
                return true;
            }

            public void Disable(Camera camera)
            {
                var hd = camera ? camera.GetComponent<HDAdditionalCameraData>() : null;
                if (camera) camera.allowDynamicResolution = false;
                if (hd != null) hd.allowFidelityFX2SuperResolution = false;
            }
        }
#endif
    }

    internal sealed class GraphicsUpscaler : IDisposable
    {
        Camera camera;
        HDAdditionalCameraData hd;
        IGraphicsUpscalerProvider provider;
        internal UpscalerBackend ActiveBackend { get; private set; } = UpscalerBackend.NativeFullResolution;
        internal bool SupportsNativeDynamicResolution { get; private set; }

        internal bool OptionalBackendAvailable
        {
            get
            {
                if (camera == null) return false;
                foreach (var candidate in GraphicsUpscalerRegistry.Providers)
                    if (candidate.IsSupported(camera)) return true;
                return false;
            }
        }

        internal string StatusText
        {
            get
            {
                if (ActiveBackend == UpscalerBackend.DLSS) return "DLSS";
                if (ActiveBackend == UpscalerBackend.FSR2) return "FSR2";
                return SupportsNativeDynamicResolution ? "Native • 100% (DRS available)" : "Native • 100%";
            }
        }

        internal void Attach(Camera target)
        {
            camera = target;
            // SystemInfo is only safe after Unity has deserialized the component.
            SupportsNativeDynamicResolution = camera != null && SystemInfo.supportsDynamicResolution;
            hd = camera ? camera.GetComponent<HDAdditionalCameraData>() : null;
            ApplyNative();
        }

        internal bool TrySelect(UpscalerBackend requested)
        {
            if (camera == null) return false;
            if (requested == UpscalerBackend.NativeFullResolution)
            {
                ApplyNative();
                return true;
            }
            ApplyNative();
            try
            {
                foreach (var candidate in GraphicsUpscalerRegistry.Providers)
                {
                    if (candidate.Backend != requested || !candidate.IsSupported(camera)) continue;
                    if (candidate.Apply(camera))
                    {
                        provider = candidate;
                        ActiveBackend = requested;
                        return true;
                    }
                }
            }
            catch (Exception error)
            {
                Debug.LogWarning($"ABQ upscaler {requested} unavailable: {error.Message}");
            }
            return false;
        }

        internal void Apply()
        {
            if (camera == null) return;
            if (provider != null && provider.IsSupported(camera) && provider.Apply(camera)) return;
            ApplyNative();
        }

        internal void ApplyNative()
        {
            if (provider != null && camera != null) provider.Disable(camera);
            provider = null;
            ActiveBackend = UpscalerBackend.NativeFullResolution;
            if (camera == null) return;
            camera.allowDynamicResolution = false;
            if (hd != null)
            {
                hd.allowDynamicResolution = false;
                hd.allowDeepLearningSuperSampling = false;
                hd.allowFidelityFX2SuperResolution = false;
            }
            if (ScalableBufferManager.widthScaleFactor != 1f || ScalableBufferManager.heightScaleFactor != 1f)
                ScalableBufferManager.ResizeBuffers(1f, 1f);
        }

        public void Dispose()
        {
            ApplyNative();
            camera = null;
            hd = null;
        }
    }
}


