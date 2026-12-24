using UnityEngine;
using UnityEngine.Rendering.HighDefinition;
using AA = UnityEngine.Rendering.HighDefinition.HDAdditionalCameraData.AntialiasingMode;

namespace ABQ
{
    // One graphics profile for the game. The camera (rather than the pipeline asset)
    // owns post AA; filtering is a renderer-wide setting for material samplers.
    internal static class GraphicsSampling
    {
        const string AaKey = "antialias", AfKey = "anisotropy";
        static readonly string[] AaNames = { "По качеству", "Выкл.", "FXAA", "SMAA", "TAA" };
        static int aa, af, preset;
        internal static int AaChoice => aa;
        internal static int AfChoice => af;
        internal static string AaLabel => AaNames[aa];
        internal static int MaxAfChoice => SupportedAfChoice(SystemInfo.supportsAnisotropicFilter ? SystemInfo.maxAnisotropyLevel : 0);

        // Serialized choices: 0 = inherit preset, 1 = off, 2/3/4/5 = 2/4/8/16x.
        internal static int SupportedAfChoice(int maxLevel) =>
            maxLevel >= 16 ? 5 : maxLevel >= 8 ? 4 : maxLevel >= 4 ? 3 : maxLevel >= 2 ? 2 : 1;

        internal static int EffectiveAfChoice => Mathf.Min(af, MaxAfChoice);
        internal static string AfLabel => MaxAfChoice < 2 ? "Недоступно" : EffectiveAfChoice == 0 ? "По качеству" :
            EffectiveAfChoice == 1 ? "Выкл." : (1 << (EffectiveAfChoice - 1)) + "×";

        internal static void Load(string prefix, bool readPrefs, int quality)
        {
            preset = quality;
            int a = readPrefs ? PlayerPrefs.GetInt(prefix + AaKey, 0) : 0;
            int f = readPrefs ? PlayerPrefs.GetInt(prefix + AfKey, 0) : 0;
            aa = a >= 0 && a < AaNames.Length ? a : 0;
            af = f >= 0 && f <= 5 ? f : 0;
        }

        internal static void Save(string prefix)
        {
            PlayerPrefs.SetInt(prefix + AaKey, aa);
            PlayerPrefs.SetInt(prefix + AfKey, af);
        }

        internal static void StepAa(int dir) => aa = (aa + AaNames.Length + dir) % AaNames.Length;
        internal static void StepAf(int dir)
        {
            int count = MaxAfChoice + 1;
            if (count > 2) af = (EffectiveAfChoice + count + dir) % count;
        }

        internal static void ApplyQuality(int quality)
        {
            preset = quality;
            int selection = EffectiveAfChoice;
            if (MaxAfChoice < 2 || selection == 1)
            {
                QualitySettings.anisotropicFiltering = AnisotropicFiltering.Disable;
                Texture.SetGlobalAnisotropicFilteringLimits(-1, -1);
            }
            else if (selection == 0)
            {
                // Inherit exactly the original medium/high/ultra settings and import hints.
                QualitySettings.anisotropicFiltering = quality == 0 ? AnisotropicFiltering.Enable : AnisotropicFiltering.ForceEnable;
                Texture.SetGlobalAnisotropicFilteringLimits(-1, -1);
            }
            else
            {
                int level = 1 << (selection - 1);
                QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
                Texture.SetGlobalAnisotropicFilteringLimits(level, level);
            }
        }

        internal static void ApplyCamera(HDAdditionalCameraData camera, bool temporalUpscaling)
        {
            if (!camera) return;
            AA requested = aa == 1 ? AA.None : aa == 2 ? AA.FastApproximateAntialiasing :
                aa == 3 ? AA.SubpixelMorphologicalAntiAliasing : aa == 4 || preset > 0 ?
                AA.TemporalAntialiasing : AA.FastApproximateAntialiasing;
            camera.antialiasing = temporalUpscaling ? AA.None : requested;
        }
    }
}
