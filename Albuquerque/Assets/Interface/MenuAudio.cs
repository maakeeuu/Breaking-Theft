using System;
using UnityEngine;

namespace ABQ
{
    internal sealed class MenuAudio : IDisposable
    {
        const int Rate = 32000;
        readonly AudioSource source;
        readonly AudioClip[] ticks = new AudioClip[3];
        readonly AudioClip accept, back, open, close;
        int nextTick;
        float tickAfter, actionAfter, transitionAfter;
        bool disposed;

        public MenuAudio(GameObject host)
        {
            source = host.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.dopplerLevel = 0f;
            source.ignoreListenerPause = true;
            source.ignoreListenerVolume = false;
            source.bypassReverbZones = true;
            source.priority = 24;
            for (int i = 0; i < ticks.Length; i++)
            {
                var samples = Buffer(.068);
                Tap(samples, 0, 1, 978 + i * 27, 530 + i);
                ticks[i] = MakeClip("Navigation " + i, samples, .083f);
            }
            accept = Latch(true);
            back = Latch(false);
            open = Strings(true);
            close = Strings(false);
        }

        public void Tick()
        {
            if (disposed || Time.unscaledTime < tickAfter) return;
            tickAfter = Time.unscaledTime + .061f;
            Play(ticks[nextTick]);
            nextTick = (nextTick + 1) % ticks.Length;
        }

        public void Accept() => Action(accept);
        public void Back() => Action(back);
        public void Open() => Transition(open);
        public void Close() => Transition(close);

        void Action(AudioClip clip)
        {
            float now = Time.unscaledTime;
            if (disposed || now < actionAfter) return;
            tickAfter = actionAfter = now + .079f;
            Play(clip);
        }

        void Transition(AudioClip clip)
        {
            float now = Time.unscaledTime;
            if (disposed || now < transitionAfter) return;
            transitionAfter = now + .125f;
            tickAfter = actionAfter = now + .068f;
            Play(clip);
        }

        void Play(AudioClip clip)
        {
            if (source && source.isActiveAndEnabled && AudioListener.volume > 0) source.PlayOneShot(clip);
        }

        static float[] Buffer(double seconds) => new float[(int)(Rate * seconds)];

        // A rotating phasor gives each partial a separate attack and decay.
        static void Mode(float[] y, double delay, double hz, double gain, double decay, double attack)
        {
            double w = 2 * Math.PI * hz / Rate, damping = Math.Exp(-1.0 / (decay * Rate));
            double c = Math.Cos(w) * damping, s = Math.Sin(w) * damping;
            double re = gain, im = 0, a = 1.0, rise = Math.Exp(-1.0 / (attack * Rate));
            for (int n = (int)(delay * Rate); n < y.Length; n++)
            {
                y[n] += (float)(im * (1.0 - a));
                double r = re * c - im * s;
                im = im * c + re * s;
                re = r;
                a *= rise;
            }
        }

        static void Tap(float[] y, double delay, double gain, double pitch, int seed)
        {
            Mode(y, delay, pitch * .31, .62 * gain, .0057, .00042);
            Mode(y, delay, pitch, .30 * gain, .006, .00027);
            Mode(y, delay, pitch * 2.37, .118 * gain, .011, .00050);
            Mode(y, delay, pitch * 3.92, .047 * gain, .008, .00038);
            var rng = new System.Random(seed);
            double filtered = 0, low = 0;
            int start = (int)(delay * Rate);
            for (int n = start; n < Math.Min(y.Length, start + Rate / 50); n++)
            {
                double t = (double)(n - start) / Rate;
                filtered += .43 * (rng.NextDouble() * 2 - 1 - filtered);
                low += .105 * (filtered - low);
                y[n] += (float)(gain * 1.76 * (filtered - low) * (1 - Math.Exp(-7800 * t)) * Math.Exp(-460 * t));
            }
        }

        static AudioClip Latch(bool forward)
        {
            var y = Buffer(.143);
            Tap(y, 0, .88, forward ? 905 : 1028, 24);
            Tap(y, .032, .47, forward ? 1280 : 695, 36);
            Mode(y, .008, forward ? 658 : 440, .18, .026, .0022);
            return MakeClip(forward ? "Engage" : "Return", y, .115f);
        }

        static void String(float[] y, double onset, double hz, double strength)
        {
            for (int k = 1; k <= 13; k++)
            {
                double partial = hz * k * Math.Sqrt(1 + .00008 * k * k);
                double pickup = Math.Sin(.59 * k) * Math.Sin(.87 * k);
                double level = strength * pickup / Math.Pow(k, 1.15);
                Mode(y, onset, partial, level, .105 / (1 + k * .21), .0018 / Math.Sqrt(k));
            }
        }

        static AudioClip Strings(bool opening)
        {
            var y = Buffer(.443);
            Tap(y, 0, .17, opening ? 840 : 720, 612);
            String(y, .003, opening ? 110 : 164.81, .84);
            String(y, .025, opening ? 164.81 : 110, .58);
            // Subtle saturation, cabinet roll-off and one short reflection.
            double cabinet = 0;
            for (int n = 0; n < y.Length; n++)
            {
                cabinet += .38 * (Math.Tanh(y[n] * 1.86) - cabinet);
                y[n] = (float)cabinet;
            }
            int delay = (int)(Rate * .072);
            for (int n = y.Length - 1; n >= delay; n--) y[n] += y[n - delay] * .095f;
            return MakeClip(opening ? "Pause" : "Resume", y, opening ? .125f : .101f);
        }

        static AudioClip MakeClip(string title, float[] y, float level)
        {
            float max = .00001f;
            foreach (float sample in y) max = Math.Max(max, Math.Abs(sample));
            for (int n = 0; n < y.Length; n++)
            {
                float fade = Math.Min(1f, (y.Length - 1 - n) / (Rate * .012f));
                y[n] *= fade * (level / max);
            }
            AudioClip clip = AudioClip.Create(title, y.Length, 1, Rate, false);
            clip.SetData(y, 0);
            return clip;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            if (source)
            {
                source.Stop();
                UnityEngine.Object.Destroy(source);
            }
            foreach (var clip in ticks) UnityEngine.Object.Destroy(clip);
            UnityEngine.Object.Destroy(accept);
            UnityEngine.Object.Destroy(back);
            UnityEngine.Object.Destroy(open);
            UnityEngine.Object.Destroy(close);
        }
    }
}
