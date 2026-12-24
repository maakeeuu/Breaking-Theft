using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;
using AA = UnityEngine.Rendering.HighDefinition.HDAdditionalCameraData.AntialiasingMode;

namespace ABQ
{
    // Commands share the keyboard/controller path and the exact same row rectangles as mouse input.
    public sealed partial class PauseMenu
    {
        internal void ProbeSamplingRow(bool aa, int direction)
        {
            focus = aa ? Row.Antialias : Row.Anisotropy;
            Navigate(direction, 0);
        }

        internal bool ProbeSamplingLayout()
        {
            Measure();
            float end = top + 182;
            for (int i = 0; i < (int)Row.Play; ++i)
            {
                var row = (Row)i;
                if (!Visible(row)) continue;
                var r = Slot(row);
                if (r.yMin < end - .1f || r.height < 35f || r.yMax >= top + 918) return false;
                end = r.yMax;
            }
            return true;
        }
    }

    public sealed partial class Probe
    {
        IEnumerator GraphicsSamplingOnly()
        {
            var menu = walker.menu;
            var camera = walker.view.GetComponent<HDAdditionalCameraData>();
            var initialPreset = menu.GraphicsLevel;
            // Unique scratch keys only. Never read or overwrite the player's actual profile.
            var temp = "ABQ.Test.Sampling." + Guid.NewGuid().ToString("N") + ".";
            try
            {
                menu.Upscaler.ApplyNative();
                menu.SetPaused(true);
                menu.Page(1);
                Check(menu.ProbeSamplingLayout(), "all graphic settings fit above footer");
                var modes = new[] { AA.None, AA.FastApproximateAntialiasing, AA.SubpixelMorphologicalAntiAliasing, AA.TemporalAntialiasing };
                foreach (AA mode in modes)
                {
                    menu.ProbeSamplingRow(true, 1);
                    yield return null;
                    Check(camera.antialiasing == mode, "actual HDRP camera AA = " + mode);
                }
                menu.ProbeSamplingRow(true, -1); // SMAA, intentionally not the preset default
                menu.PreviewQuality(0);
                menu.ApplySamplingQuality(camera);
                Check(camera.antialiasing == AA.SubpixelMorphologicalAntiAliasing, "explicit AA survives preset changes");
                GraphicsSampling.ApplyCamera(camera, true);
                Check(camera.antialiasing == AA.None, "temporal owner suppresses redundant camera pass");
                GraphicsSampling.ApplyCamera(camera, false);
                Check(camera.antialiasing == AA.SubpixelMorphologicalAntiAliasing, "native restores saved SMAA");

                int max = GraphicsSampling.MaxAfChoice;
                if (max >= 2)
                {
                    for (int choice = 1; choice <= max; ++choice)
                    {
                        menu.ProbeSamplingRow(false, 1);
                        yield return null;
                        var expected = choice == 1 ? AnisotropicFiltering.Disable : AnisotropicFiltering.ForceEnable;
                        Check(GraphicsSampling.EffectiveAfChoice == choice && QualitySettings.anisotropicFiltering == expected,
                            "Unity AF mode = " + expected + ", menu = " + GraphicsSampling.AfLabel);
                    }
                }
                else Check(GraphicsSampling.AfLabel == "Недоступно", "unsupported AF not offered");
                Check(GraphicsSampling.SupportedAfChoice(4) == 3 && GraphicsSampling.SupportedAfChoice(1) == 1,
                    "lower device caps exclude unavailable multipliers");
                int aa = GraphicsSampling.AaChoice, af = GraphicsSampling.AfChoice;
                GraphicsSampling.Save(temp);
                GraphicsSampling.Load(temp, false, 0);
                Check(GraphicsSampling.AaChoice == 0 && GraphicsSampling.AfChoice == 0, "missing prefs preserve preset defaults");
                GraphicsSampling.Load(temp, true, 0);
                menu.ApplySamplingQuality(camera);
                Check(GraphicsSampling.AaChoice == aa && GraphicsSampling.AfChoice == af &&
                    camera.antialiasing == AA.SubpixelMorphologicalAntiAliasing, "sampling preferences round-trip");
                yield return Snap("GraphicsSamplingSettings");
                PlayerPrefs.SetInt(temp + "antialias", 512);
                PlayerPrefs.SetInt(temp + "anisotropy", -37);
                GraphicsSampling.Load(temp, true, 0);
                Check(GraphicsSampling.AaChoice == 0 && GraphicsSampling.AfChoice == 0, "invalid preferences use preset defaults");
            }
            finally
            {
                PlayerPrefs.DeleteKey(temp + "antialias");
                PlayerPrefs.DeleteKey(temp + "anisotropy");
                GraphicsSampling.Load(temp, false, initialPreset);
                menu.PreviewQuality(initialPreset);
                menu.ApplySamplingQuality(camera);
                menu.SetPaused(false);
            }
            Debug.Log($"ABQ SAMPLING complete. Passed = {!failed}");
            Application.Quit(failed ? 1 : 0);
        }
    }
}
