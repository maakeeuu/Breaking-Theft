using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ABQ
{
    internal sealed class CarAudio : IDisposable
    {
        const int Rate = 24000;
        readonly AudioSource motor, cruise, intake, road, tyres, horn, effects, starter;
        readonly AudioClip opening, shutting, locking, unlocking, start, relayOn, relayOff;
        readonly List<AudioClip> generated = new();
        float revs = 780, throttle, cabin;
        bool relay, disposed;
        bool loopsSilent = true;

        internal CarAudio(GameObject host,bool elCamino=false)
        {
            AudioSource Source(AudioClip loop = null)
            {
                var s = host.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.ignoreListenerPause = s.ignoreListenerVolume = false;
                s.bypassReverbZones = true;
                s.spatialBlend = 1;
                s.dopplerLevel = 0;
                s.rolloffMode = AudioRolloffMode.Linear;
                s.minDistance = 5;
                s.maxDistance = 28;
                if (loop)
                {
                    s.clip = loop;
                    s.loop = true;
                    s.volume = 0;
                }
                return s;
            }
            // Sound-generated loops are the primary car layers. The procedural
            // clips remain as a safe fallback when a fresh checkout has not yet
            // imported the Resources assets.
            motor = Source(elCamino ? Own(Engine(1080, 8)) : Loop("Vehicle/engine_idle", () => Engine(1200)));
            cruise = elCamino ? null : Source(Loop("Vehicle/engine_cruise", () => Engine(2200)));
            intake = Source(elCamino ? Own(Engine(3000, 8)) : Loop("Vehicle/engine_high", () => Engine(3300)));
            road = Source(elCamino ? Own(Roll(false)) : Loop("Vehicle/road_exterior", () => Roll(false)));
            tyres = Source(Own(Roll(true)));
            var pair = new Wave(1);
            foreach (int hz in new[] { 405, 508 })
            {
                pair.Tone(0, 1, hz, .35);
                pair.Tone(0, 1, 2*hz, .18);
                pair.Tone(0, 1, 3*hz, .07);
            }
            horn = Source(Own(pair.Clip("Twin horn", true)));
            effects = Source();
            starter = Source();
            opening = Own(Latch(false, false));
            shutting = Own(Latch(true, false));
            locking = Own(Latch(true, true));
            unlocking = Own(Latch(false, true));
            relayOn = Own(Switch(1));
            relayOff = Own(Switch(.79));
            start = Own(Ignition());
        }

        AudioClip Own(AudioClip clip)
        {
            if (clip) generated.Add(clip);
            return clip;
        }

        AudioClip Loop(string resourcePath, Func<AudioClip> fallback)
        {
            var imported = Resources.Load<AudioClip>(resourcePath);
            return imported ? imported : Own(fallback());
        }

        void Play(AudioClip clip, float gain)
        {
            if (!disposed && effects && effects.isActiveAndEnabled && !AudioListener.pause)
                effects.PlayOneShot(clip, gain);
        }

        internal void Door(bool open) => Play(open ? opening : shutting, open ? .27f : .45f);
        internal void Lock(bool locked) => Play(locked ? locking : unlocking, .29f);
        internal void Click() => Play((relay = !relay) ? relayOn : relayOff, .114f);
        internal void StartEngine()
        {
            revs = 760;
            throttle = 0;
            if (!disposed && starter && starter.isActiveAndEnabled && !AudioListener.pause)
                starter.PlayOneShot(start, .36f);
        }

        internal void CancelStart()
        {
            if (!disposed && starter) starter.Stop(); // Leave door/lock sounds on effects alone.
        }

        internal void Horn(bool held)
        {
            if (disposed || !horn) return;
            if (!held) { if (horn.isPlaying || AudioListener.pause) horn.Stop(); return; }
            if (AudioListener.pause || !horn.isActiveAndEnabled || horn.isPlaying) return;
            horn.volume = .29f - .12f*cabin;
            horn.Play();
        }

        static bool Mix(AudioSource s, float volume, float pitch, float dt)
        {
            s.volume = Mathf.MoveTowards(s.volume, volume, dt*2.35f);
            float level = s.volume;
            if (level <= .0001f)
            {
                if (s.isPlaying) s.Stop();
                return level == 0f;
            }
            s.pitch = pitch;
            if (!s.isPlaying) s.Play();
            return false;
        }

        // Mesa uses three imported layers. El Camino uses two V8 loops.
        // Road sound continues if the engine is switched off while coasting.
        internal void Drive(float rpm, float load, float speed, float skid, bool running, bool inside, float dt)
        {
            if (disposed || !motor || !motor.isActiveAndEnabled || AudioListener.pause || dt <= 0) return;
            revs = Mathf.Lerp(revs, Mathf.Clamp(rpm, 640, 5800), 1 - Mathf.Exp(-17*dt));
            throttle = Mathf.Lerp(throttle, Mathf.Clamp01(load), 1 - Mathf.Exp(-11*dt));
            cabin = Mathf.MoveTowards(cabin, inside ? 1 : 0, dt*5);
            // Keep the filters warm while parked, but don't touch stopped AudioSources.
            // A shutdown/coast still runs the original mixer until every fade reaches zero.
            if (loopsSilent && !running && speed == 0f) return;
            float low = 1 - Mathf.InverseLerp(900, 1900, revs);
            float mid = Mathf.InverseLerp(1350, 2200, revs) * (1 - Mathf.InverseLerp(2650, 3550, revs));
            float high = cruise ? Mathf.InverseLerp(2650, 4200, revs) : Mathf.InverseLerp(1550, 2830, revs);
            float gain = running ? .155f + .175f*throttle + .065f*high : 0;
            float ride = Mathf.Clamp01(speed/24);
            // Non-short-circuit &: each layer advances even when another is playing.
            loopsSilent = cruise
                ? Mix(motor, gain*low*(1-.14f*cabin), Mathf.Clamp(revs/780, .82f, 1.18f), dt)
                        & Mix(cruise, gain*mid*(1-.22f*cabin), Mathf.Clamp(revs/2200, .84f, 1.16f), dt)
                        & Mix(intake, gain*high*(1-.38f*cabin), Mathf.Clamp(revs/4200, .82f, 1.12f), dt)
                : Mix(motor, gain*Mathf.Sqrt(1-high)*(1-.14f*cabin), revs/1080, dt)
                & Mix(intake, gain*Mathf.Sqrt(high)*(1-.38f*cabin), revs/3000, dt);
            loopsSilent &= Mix(road, (.16f-.06f*cabin)*Mathf.Sqrt(ride), .71f+.62f*ride, dt)
                        & Mix(tyres, (.32f-.12f*cabin)*Mathf.Clamp01(skid)*Mathf.Clamp01(speed/2), .82f+.36f*ride, dt);
        }

        // The pulse train wraps at a complete four-stroke cycle. Each cylinder
        // has a different impulse and the two banks have different resonances.
        static AudioClip Engine(int rpm,int cylinders=6)
        {
            var w = new Wave(2);
            double[] cylinder=cylinders==8?new[]{1.0,.79,.96,.83,.88,.72,.92,.81}:new[]{1.0,.84,.93,.76,.9,.81};
            double fire = cylinders==8?rpm/15.0:rpm/20.0;
            int pulses=cylinders==8?(int)Math.Round(fire*2):rpm/10;
            for (int i = 0; i < pulses; i++)
            {
                double at = i/fire + .0007*w.Noise();
                double amp = cylinder[i%cylinders]*(1+.082*w.Noise());
                double bank = (i&1)==0 ? 1 : 1.07;
                w.Tone(at, .084, fire*bank, .42*amp, 39);
                w.Tone(at, .052, 121*bank, .34*amp, 66);
                w.Tone(at+.001, .026, 284*bank, .19*amp, 114);
                w.Tone(at+.002, .018, 497*bank, .085*amp, 204);
                w.Burst(at, .031, .57*amp, rpm > 2000 ? .27 : .14);
                w.Burst(at+.006, .004, .074*amp, .8);
            }
            return w.Clip((cylinders == 8 ? "V8 " : "V6 fallback ") + rpm, true);
        }

        static AudioClip Roll(bool slip)
        {
            var w = new Wave(3);
            for (int i = 0; i < 75; i++)
            {
                double t = i*.04;
                w.Burst(t, .21, .85, slip ? .76 : .12);
                if (slip)
                {
                    double hz = 704 + 78*Math.Sin(4*Math.PI*t) + 32*w.Noise();
                    w.Tone(t, .10, hz, .50, 29);
                    w.Tone(t, .10, 1.91*hz, .215, 43);
                }
                else w.Tone(t, .14, 88+18*w.Noise(), .18, 30);
            }
            return w.Clip(slip ? "Tyre scrub" : "Asphalt", true);
        }

        static AudioClip Ignition()
        {
            var w = new Wave(.98);
            w.Burst(0,.05,.79,.64);
            for (int i = 0; i < 6; i++)
            {
                double t = .042+i*.06;
                w.Tone(t,.12,281+21*i,.17,23);
                w.Burst(t,.103,.58,.41);
            }
            w.Tone(.356,.54,68,.64,7);
            w.Tone(.373,.43,148,.31,12);
            w.Burst(.345,.34,.92,.17);
            return w.Clip("Starter");
        }

        static AudioClip Latch(bool close, bool lockOnly)
        {
            var w = new Wave(.57);
            double at = close ? .113 : .012;
            w.Burst(at,.033,.96,.78);
            w.Tone(at,.072,524,.44,66);
            w.Tone(at+.023,.093,208,.42,49);
            if (lockOnly)
            {
                w.Tone(.014,.092,close ? 390 : 448,.21,10);
                w.Burst(.027,.109,.42,.46);
                if (!close) w.Burst(.139,.041,.86,.72);
            }
            else
            {
                w.Burst(close ? 0 : .048,.234,.59,.22);
                w.Tone(at+.007,.35,74,close ? .94 : .31,19);
                w.Tone(at+.011,.18,131,.51,32);
                w.Burst(at+.032,.058,.42,.43);
            }
            return w.Clip(lockOnly ? "Lock actuator" : "Driver door");
        }

        static AudioClip Switch(double tuning)
        {
            var w = new Wave(.069);
            w.Burst(0,.012,.88,.85);
            w.Tone(0,.045,1267*tuning,.39,122);
            w.Tone(.003,.051,704*tuning,.43,102);
            return w.Clip("Indicator relay");
        }

        // All synthesis is done at creation. Wrap the tails of resonances into
        // the beginning of each loop to avoid a periodic silence or click.
        sealed class Wave
        {
            readonly float[] samples;
            readonly System.Random random = new(391);
            internal Wave(double duration) => samples = new float[(int)(Rate*duration)];
            internal double Noise() => 2*random.NextDouble()-1;

            internal void Tone(double at, double length, double hz, double gain, double decay=0)
            {
                double angle = 2*Math.PI*hz/Rate;
                double damping = Math.Exp(-decay/Rate);
                double c = Math.Cos(angle)*damping, s = Math.Sin(angle)*damping;
                double x = gain, y = 0;
                int first = (int)(at*Rate)+samples.Length, n = (int)(length*Rate);
                for (int i = 0; i < n; i++)
                {
                    double edge = decay==0 ? 1 : Math.Min(1, Math.Min(i/14.0,(n-1-i)/53.0));
                    samples[(first+i)%samples.Length] += (float)(y*edge);
                    double next = x*c-y*s;
                    y = x*s+y*c;
                    x = next;
                }
            }

            internal void Burst(double at, double length, double gain, double cutoff)
            {
                int first = (int)(at*Rate)+samples.Length, n = (int)(length*Rate);
                double low = 0, bass = 0;
                for (int i = 0; i < n; i++)
                {
                    low += (Noise()-low)*cutoff;
                    bass += (low-bass)*.027;
                    double t = i/(double)n;
                    samples[(first+i)%samples.Length] += (float)(gain*(low-bass)*Math.Min(1,t*18)*(1-t)*(1-t));
                }
            }

            internal AudioClip Clip(string name, bool loop=false)
            {
                float peak = .001f;
                foreach (float f in samples) peak = Mathf.Max(peak, Mathf.Abs(f));
                for (int i=0;i<samples.Length;i++)
                    samples[i] *= .83f/peak * (loop ? 1 : Mathf.Min(1,(samples.Length-1-i)/120f));
                var clip = AudioClip.Create(name,samples.Length,1,Rate,false);
                clip.SetData(samples,0);
                return clip;
            }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            foreach (var s in new[] { motor, cruise, intake, road, tyres, horn, effects, starter })
            {
                if (!s) continue;
                s.Stop();
                Object.Destroy(s);
            }
            foreach (var clip in generated)
                if (clip) Object.Destroy(clip);
            generated.Clear();
        }
    }
}
