using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ABQ
{
    internal sealed class HealthAudio : IDisposable
    {
        const int Rate = 22050;
        readonly AudioSource lungs, effects;
        readonly AudioClip breath, bruise, sting, gauze, tablets;
        bool breathSilent;

        internal HealthAudio(GameObject host)
        {
            AudioSource Source()
            {
                var s = host.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 0;
                s.bypassReverbZones = true;
                s.ignoreListenerPause = false;
                s.ignoreListenerVolume = false;
                return s;
            }
            lungs = Source();
            effects = Source();
            lungs.loop = true;
            lungs.volume = 0;
            lungs.clip = breath = Breath();
            bruise = ImpactSound();
            sting = LastNote();
            gauze = Treatment(false);
            tablets = Treatment(true);
        }

        internal void Breathing(float intensity)
        {
            // The private loop needs no polling once its fade has reached silence.
            if (intensity<=0 && breathSilent) return;
            if (!lungs || !lungs.isActiveAndEnabled || AudioListener.pause) return;
            float strength = Mathf.Clamp01(intensity);
            float volume = Mathf.MoveTowards(lungs.volume, .135f * strength, Time.deltaTime * .26f);
            lungs.volume = volume;
            lungs.pitch = .89f + .22f * strength;
            if (volume <= 0)
            {
                if (lungs.isPlaying) lungs.Stop();
            }
            else if (!lungs.isPlaying) lungs.Play();
            breathSilent = volume<=0 && strength==0;
        }

        internal void Impact(float intensity) =>
            effects.PlayOneShot(bruise, .13f + .3f * Mathf.Clamp01(intensity));

        internal void Death()
        {
            Reset();
            effects.PlayOneShot(sting, .52f);
        }

        internal void Heal(bool pills) => effects.PlayOneShot(pills ? tablets : gauze, .19f);

        internal void Reset()
        {
            if (effects) effects.Stop();
            if (!lungs) return;
            lungs.Stop();
            lungs.volume = 0;
            breathSilent = false;
        }

        // A damped resonator with a falling pitch, from a brass snap to a low thud.
        static void Strike(float[] y, float at, float hz, float gain, float decay, float drop = 0)
        {
            int start = (int)(at * Rate);
            int end = Math.Min(y.Length, start + (int)(decay * Rate * 7));
            double phase = 0, speed = 2 * Math.PI * hz / Rate;
            double amplitude = gain, damping = Math.Exp(-1.0 / (decay * Rate));
            for (int i = start; i < end; i++)
            {
                phase += speed * (1 + drop);
                drop *= .9983f;
                y[i] += (float)(amplitude * Math.Sin(phase)) * Mathf.Min(1, (i - start) / 42f);
                amplitude *= damping;
            }
        }

        // A moving band of noise. Each breath has a brighter intake and a longer,
        // lower exhale, with a second layer for the throat.
        static void Air(float[] y, float at, float seconds, float gain, float brightness, int seed)
        {
            var random = new System.Random(seed);
            int start = (int)(at * Rate), count = (int)(seconds * Rate);
            float low = 0, high = 0, throat = 0, variation = 0;
            for (int i = 0; i < count && start + i < y.Length; i++)
            {
                float t = i / (float)count;
                float envelope = 6 * t * (1-t) * (1-t);
                float n = (float)random.NextDouble() * 2 - 1;
                high += (n - high) * brightness * (.64f + .36f * envelope);
                low += (high - low) * .145f;
                throat += (low - throat) * .042f;
                variation += (n - variation) * .003f;
                y[start + i] += gain * envelope * (1 + 3 * variation) *
                    (high - low + .7f * (low - throat));
            }
        }

        static AudioClip Breath()
        {
            var y = new float[(int)(Rate * 4.65f)];
            Air(y, .01f, .84f, .68f, .51f, 20);
            Air(y, .93f, 1.16f, 1, .28f, 21);
            Air(y, 2.21f, .77f, .74f, .46f, 22);
            Air(y, 3.09f, 1.34f, .93f, .32f, 23);
            return Bake("Labored breath", y);
        }

        static AudioClip ImpactSound()
        {
            var y = new float[Rate / 2];
            Strike(y, 0, 94, .81f, .052f, 1.15f);
            Strike(y, .016f, 59, .66f, .095f, .45f);
            Air(y, 0, .068f, .77f, .56f, 35);
            Air(y, .023f, .2f, .56f, .19f, 36);
            return Bake("Body impact", y);
        }

        static AudioClip LastNote()
        {
            var y = new float[Rate * 3];
            Strike(y, 0, 53, 1.1f, .24f, 1.4f);
            Air(y, 0, .45f, .93f, .21f, 60);
            Strike(y, .21f, 110, .54f, .59f, .15f);
            Strike(y, .22f, 164.81f, .34f, .76f);
            Strike(y, .26f, 330.9f, .13f, .46f);
            Strike(y, .61f, 103.82f, .48f, .58f, .07f);
            Strike(y, .65f, 207.1f, .12f, .64f);
            int echo = (int)(Rate * .231f);
            for (int i = echo; i < y.Length; i++) y[i] += .28f * y[i - echo];
            return Bake("Last note", y);
        }

        static AudioClip Treatment(bool pills)
        {
            var y = new float[Rate * 3 / 4];
            if (pills)
            {
                int n = 0;
                foreach (float t in new[] { .01f, .04f, .085f, .21f, .234f, .3f })
                {
                    Strike(y, t, 940 + 97 * n, .34f, .009f);
                    Strike(y, t, 485 + 43 * n, .4f, .015f);
                    Air(y, t, .025f, .68f, .94f, n++);
                }
            }
            else
            {
                Air(y, 0, .29f, .43f, .66f, 48);
                for (int i = 0; i < 13; i++) Air(y, .09f + i * .013f, .019f, .38f, .87f, i);
                Air(y, .35f, .35f, .77f, .28f, 49);
                Strike(y, .41f, 195, .26f, .04f, .43f);
            }
            return Bake(pills ? "Tablets" : "Dressing", y);
        }

        static AudioClip Bake(string name, float[] samples)
        {
            float peak = .001f;
            foreach (float s in samples) peak = Mathf.Max(peak, Mathf.Abs(s));
            for (int i = 0; i < samples.Length; i++)
                samples[i] *= (.88f / peak) * Mathf.Min(1, (samples.Length - 1 - i) / 1200f);
            var clip = AudioClip.Create(name, samples.Length, 1, Rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        public void Dispose()
        {
            Reset();
            if (lungs) Object.Destroy(lungs);
            if (effects) Object.Destroy(effects);
            foreach (var clip in new[] { breath, bruise, sting, gauze, tablets })
                if (clip) Object.Destroy(clip);
        }
    }
}
