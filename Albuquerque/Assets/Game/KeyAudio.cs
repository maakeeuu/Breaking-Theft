using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ABQ
{
    internal sealed class KeyAudio : IDisposable
    {
        const int Rate = 32000;
        enum Sound { Lift, Pocket, Soft, Wood, Hard, Water }
        readonly AudioClip[] clips = new AudioClip[6];
        readonly AudioSource source;
        float nextImpact;

        internal KeyAudio(GameObject host)
        {
            source = host.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1;
            source.dopplerLevel = 0;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 2.4f;
            source.maxDistance = 12f;
            for (int i = 0; i < clips.Length; i++) clips[i] = Bake((Sound)i);
        }

        internal void Lift()
        {
            nextImpact = 0;
            Play(Sound.Lift, .21f);
        }

        internal void Pocket() => Play(Sound.Pocket, .085f);

        internal void Impact(float speed, string surface)
        {
            if (speed < .42f || Time.time < nextImpact) return;
            nextImpact = Time.time + .12f;
            int split = surface?.LastIndexOf("__", StringComparison.Ordinal) ?? -1;
            if (split >= 0) surface = surface.Substring(split + 2);
            Sound sound = surface switch
            {
                "YWater" => Sound.Water,
                "Walnut" or "Cherry" or "Pecan" or "Oak" or "Cane" or "Mahogany" or
                "LnChestnut" or "LnWalnut" or "LnWalnut.001" or "LnWalnut.002" or
                "CwJoist" or "CwPost" or "YLog" => Sound.Wood,
                "Carpet" or "Runner" or "LnFern" or "Flax" or "Cotton" or "Woven" or "TealWeave" or
                "QuiltBlue" or "QuiltRose" or "GMat" or "BedLinen" or "Coverlet" or
                "Denim" or "LnAfghan" or "CwSoil" or "YSand" or "YCanvas" => Sound.Soft,
                _ => Sound.Hard
            };
            float gain = Mathf.Lerp(.065f, .34f, Mathf.InverseLerp(.42f, 5f, speed));
            Play(sound, sound == Sound.Soft ? gain * .46f : gain);
        }

        void Play(Sound sound, float gain)
        {
            if (!source || !source.isActiveAndEnabled || AudioListener.pause) return;
            source.PlayOneShot(clips[(int)sound], gain);
        }

        static AudioClip Bake(Sound sound)
        {
            var y = new float[Rate / 3];
            var noise = new System.Random(483 + (int)sound);
            void Ring(double at, double hz, double gain, double decay)
            {
                int start = (int)(at * Rate);
                int end = Math.Min(y.Length, start + (int)(6 * decay * Rate));
                double phase = 0, step = hz * 2 * Math.PI / Rate;
                double fade = Math.Exp(-1 / (decay * Rate));
                for (int i = start; i < end; i++)
                {
                    y[i] += (float)(gain * Math.Sin(phase));
                    gain *= fade;
                    phase += step;
                }
            }
            void Rustle(double at, double gain, double decay, double cutoff)
            {
                int start = (int)(at * Rate);
                int end = Math.Min(y.Length, start + (int)(6 * decay * Rate));
                double fade = Math.Exp(-1 / (decay * Rate)), low = 0, slow = 0;
                for (int i = start; i < end; i++)
                {
                    low += cutoff * (noise.NextDouble() * 2 - 1 - low);
                    slow += .06 * (low - slow);
                    y[i] += (float)((low - slow) * gain * Math.Min(1, (i - start) / 10.0));
                    gain *= fade;
                }
            }
            // Different inharmonic modes for the brass and nickel keys.
            void Tap(double at, bool brass, double gain, double damping)
            {
                Rustle(at, gain, .002, .88);
                Ring(at, brass ? 1574 : 2091, gain * .38, .026 * damping);
                Ring(at, brass ? 3485 : 4372, gain * .27, .036 * damping);
                Ring(at, brass ? 5692 : 7288, gain * .18, .018 * damping);
                Ring(at, 8654, gain * .11, .01 * damping);
            }
            switch (sound)
            {
                case Sound.Lift:
                    Tap(0, true, .39, .6);
                    Tap(.022, false, .87, .92);
                    Tap(.056, true, 1, 1);
                    Tap(.068, false, .52, .87);
                    Tap(.131, true, .31, .75);
                    break;
                case Sound.Pocket:
                    Rustle(0, .86, .041, .21);
                    Tap(.036, true, .44, .21);
                    Ring(.044, 580, .21, .009);
                    break;
                case Sound.Water:
                    Rustle(0, 1.4, .037, .54);
                    for (int i = 0; i < 10; i++)
                        Ring(.014 * i, 570 + noise.Next(1650), .25 / (1 + i), .012);
                    break;
                default:
                    bool wood = sound == Sound.Wood;
                    bool soft = sound == Sound.Soft;
                    double sustain = soft ? .23 : wood ? .62 : 1;
                    Ring(0, wood ? 372 : soft ? 198 : 741, .55, wood ? .017 : .009);
                    Rustle(0, .84, soft ? .03 : .008, soft ? .25 : .69);
                    Tap(.001, false, .76 * sustain, sustain);
                    Tap(.009, true, .96 * sustain, sustain);
                    Tap(.032, false, .47 * sustain, sustain);
                    Tap(.062, true, .24 * sustain, sustain);
                    break;
            }
            float peak = .001f;
            foreach (float sample in y) peak = Mathf.Max(peak, Mathf.Abs(sample));
            for (int i = 0; i < y.Length; i++)
                y[i] *= .88f / peak * Mathf.Clamp01((y.Length - 1 - i) / 240f);
            var clip = AudioClip.Create("Keys " + sound, y.Length, 1, Rate, false);
            clip.SetData(y, 0);
            return clip;
        }

        public void Dispose()
        {
            if (source)
            {
                source.Stop();
                Object.Destroy(source);
            }
            foreach (var clip in clips) if (clip) Object.Destroy(clip);
        }
    }
}
