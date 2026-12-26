using System;
using UnityEngine;
using Random = System.Random;

namespace ABQ
{
    // Shared PCM reports. Only runtime fallback clips are owned by this instance.
    internal sealed class RevolverAudio : IDisposable
    {
        const int Rate = 48000;
        readonly AudioSource action, handling;
        readonly AudioClip[] shots = new AudioClip[6];
        readonly AudioClip[] fallback = new AudioClip[3];
        readonly AudioClip empty, reload, fallbackReload;
        int next;
        bool disposed;

        public RevolverAudio(GameObject host)
        {
            action = Source(host);
            handling = Source(host);
            for (int i = 0; i < shots.Length; i++)
            {
                string room = i < 3 ? "out" : "in";
                shots[i] = Resources.Load<AudioClip>($"LCR/{room}_{i%3}");
                if (!shots[i]) shots[i] = fallback[i%3] ??= Report(i%3);
            }
            empty = Mechanics(false);
            reload = Resources.Load<AudioClip>("LCR/reload");
            if (!reload) reload = fallbackReload = Mechanics(true);
        }

        static AudioSource Source(GameObject host)
        {
            var s = host.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = s.dopplerLevel = 0;
            s.ignoreListenerPause = s.ignoreListenerVolume = false;
            s.bypassReverbZones = true;
            s.priority = 28;
            return s;
        }

        public void Shot(bool indoors)
        {
            if (disposed || !action || !action.isActiveAndEnabled) return;
            action.PlayOneShot(shots[next + (indoors ? 3 : 0)]);
            Wildlife.BirdManager.ReportNoise(action.transform.position);
            next = (next + 1) % 3;
        }

        public void Click()
        {
            if (!disposed && action && action.isActiveAndEnabled) action.PlayOneShot(empty);
        }

        public void Reload()
        {
            if (disposed || !handling || !handling.isActiveAndEnabled) return;
            handling.Stop();
            handling.clip = reload;
            handling.Play();
        }

        public void CancelReload()
        {
            if (!disposed && handling) handling.Stop();
        }

        // A damped resonator with a slight downward bend on low transients.
        static void Ring(float[] y, double at, double hz, double gain, double decay, double bend = 0)
        {
            int start = (int)(at * Rate);
            int end = Math.Min(y.Length, start + (int)(decay * Rate * 7));
            double phase = 0, speed = hz * 2 * Math.PI / Rate;
            double damp = Math.Exp(-1 / (Rate * decay));
            double drift = Math.Exp(-1 / (Rate * .009));
            for (int i = start; i < end; i++)
            {
                phase += speed * (1 + bend);
                y[i] += (float)(gain * Math.Sin(phase));
                gain *= damp;
                bend *= drift;
            }
        }

        // Difference of two low passes, with a separate attack and decay for each band.
        static void Burst(float[] y, Random rng, double at, double level, double decay,
                          double low, double high, double attack)
        {
            int start = (int)(at * Rate);
            int end = Math.Min(y.Length, start + (int)(decay * Rate * 7));
            double damp = Math.Exp(-1 / (Rate * decay)), rise = Math.Exp(-1 / (Rate * attack));
            double lp = 0, hp = 0, onset = 1;
            for (int i = start; i < end; i++)
            {
                lp += high * (rng.NextDouble() * 2 - 1 - lp);
                hp += low * (lp - hp);
                y[i] += (float)((lp - hp) * level * (1 - onset));
                level *= damp;
                onset *= rise;
            }
        }

        static AudioClip Report(int take)
        {
            var rng = new Random(531 + take);
            var y = new float[(int)(Rate * .78)];
            // Layer the pressure pulse, crack and lower, slower turbulent body.
            Ring(y, .0003, 83 + 3 * take, .90, .021, 1.8);
            Ring(y, .0014, 57 + 2 * take, .52, .042, .74);
            Burst(y, rng, 0, 3.2, .009, .15, .81, .00015);
            Burst(y, rng, .001, 3.7, .028, .038, .34, .00076);
            Burst(y, rng, .003, 5.1, .049, .009, .081, .0022);
            Burst(y, rng, .021, 1.8, .083, .015, .18, .008);
            for (int i = 0; i < Rate / 4; i++) y[i] = (float)Math.Tanh(1.3 * y[i]);
            return Finish("LCR report " + take, y, .54f, .197f);
        }

        static AudioClip Mechanics(bool loading)
        {
            var rng = new Random(107);
            var y = new float[loading ? Rate * 215 / 100 : Rate / 4];
            void Tap(double t, double pitch, double level, double sustain = .011)
            {
                Burst(y, rng, t, level * 1.4, .0034, .17, .81, .0001);
                Ring(y, t, pitch * .42, level * .41, .005);
                Ring(y, t, pitch, level * .30, sustain);
                Ring(y, t, pitch * 2.37, level * .18, sustain * .71);
                Ring(y, t, pitch * 3.26, level * .09, sustain * .46);
            }
            if (!loading)
            {
                Tap(0, 1431, .45);
                Tap(.023, 861, 1);
                Tap(.029, 2158, .33);
                return Finish("LCR empty", y, .21f, .12f);
            }

            Burst(y, rng, 0, .45, .076, .038, .20, .018);
            Tap(.07, 1310, .66);
            Tap(.18, 716, 1);
            Tap(.196, 1790, .46);
            Burst(y, rng, .34, .86, .062, .08, .35, .031);
            Tap(.48, 1018, .68);
            for (int j = 0; j < 5; j++)
            {
                double t = .52 + .047 * j + .015 * rng.NextDouble();
                double pitch = 2830 + rng.NextDouble() * 960;
                Tap(t, pitch, .32, .044);
                Tap(t + .074, pitch * .93, .12, .028);
                double seat = 1.03 + j * .154 + rng.NextDouble() * .024;
                Burst(y, rng, seat - .062, .47, .034, .13, .52, .018);
                Tap(seat, pitch * .68, .47, .019);
                Tap(seat + .013, 923, .30);
            }
            Burst(y, rng, 1.78, .68, .082, .026, .18, .025);
            Tap(1.94, 636, 1.25, .016);
            Ring(y, 1.94, 159, .68, .021, .32);
            Tap(1.963, 1277, .57);
            return Finish("LCR reload", y, .29f, .13f);
        }

        static AudioClip Finish(string title, float[] y, float level, float room)
        {
            // Staggered room returns, progressively darker with each bounce.
            var delay = new int[] { 331, 589, 883, 1361, 2029 };
            var memory = new float[delay.Length];
            float peak = .00001f, dc = 0;
            for (int n = 0; n < y.Length; n++)
            {
                float wet = 0;
                for (int j = 0; j < delay.Length; j++)
                {
                    if (n < delay[j]) continue;
                    memory[j] += (.51f - .074f * j) * (y[n - delay[j]] - memory[j]);
                    wet += memory[j] * (j % 2 == 0 ? 1f : -.86f);
                }
                float x = y[n] + wet * room;
                dc += .004f * (x - dc);
                y[n] = (x - dc) * Math.Min(1f, (y.Length - n - 1) / 720f);
                peak = Math.Max(peak, Math.Abs(y[n]));
            }
            for (int i = 0; i < y.Length; i++) y[i] *= level / peak;
            var clip = AudioClip.Create(title, y.Length, 1, Rate, false);
            clip.SetData(y, 0);
            return clip;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            foreach (var s in new[] { action, handling })
            {
                if (!s) continue;
                s.Stop();
                UnityEngine.Object.Destroy(s);
            }
            foreach (var clip in fallback) if (clip) UnityEngine.Object.Destroy(clip);
            UnityEngine.Object.Destroy(empty);
            if (fallbackReload) UnityEngine.Object.Destroy(fallbackReload);
        }
    }
}
