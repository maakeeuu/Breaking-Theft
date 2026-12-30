using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ABQ
{
    // One bank per car. All samples belong to Resources and can outlive a car.
    internal sealed class CarAudio : IDisposable
    {
        readonly AudioSource motor, cruise, intake, road, gravel, wind, tyres, horn, effects, starter, bodySlide;
        readonly AudioClip opening, shutting, locking, start, relayOn, relayOff, shift, land, crash;
        readonly bool v8;
        readonly AudioLowPassFilter cabinFilter, windFilter;
        readonly GameObject windRoot;
        VehicleWind.Mix windMix=VehicleWind.Evaluate(0,0,false);
        float revs = 760, throttle, cabin, dirt, shiftCut, rubTime, rubSpeed;
        int previousGear;
        bool relay, disposed, loopsSilent = true;

        static AudioClip Clip(string name)
        {
            var clip = Resources.Load<AudioClip>("Vehicle/" + name);
            if (!clip) Debug.LogError("Missing vehicle audio " + name);
            return clip;
        }

        internal CarAudio(GameObject host, bool elCamino = false)
        {
            v8 = elCamino;
            AudioSource Source(string loop = null, GameObject target = null)
            {
                var s = (target?target:host).AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.bypassReverbZones = true;
                s.spatialBlend = 1;
                s.dopplerLevel = 0;
                s.rolloffMode = AudioRolloffMode.Linear;
                s.minDistance = 5;
                s.maxDistance = 38;
                if (loop != null)
                {
                    s.clip = Clip(loop);
                    s.loop = true;
                    s.volume = 0;
                }
                return s;
            }

            motor = Source(v8 ? "el_idle" : "engine_idle");
            cruise = Source(v8 ? "el_cruise" : "engine_cruise");
            intake = Source(v8 ? "el_high" : "engine_high");
            road = Source("road_exterior");
            gravel = Source("loose");
            // Put the wind filter on its own emitter; do not filter the motor or gearbox.
            windRoot = new GameObject("Vehicle Aerodynamic Wind");
            windRoot.transform.SetParent(host.transform,false);
            wind = Source("wind", windRoot);
            windFilter = windRoot.AddComponent<AudioLowPassFilter>();
            windFilter.lowpassResonanceQ = 1;
            windFilter.cutoffFrequency = windMix.Cutoff;
            tyres = Source("scrub");
            bodySlide = Source("body_slide");
            horn = Source(v8 ? "el_horn" : "horn");
            effects = Source();
            starter = Source();
            opening = Clip("open");
            shutting = Clip("close");
            locking = Clip("lock");
            relayOn = Clip("relay_on");
            relayOff = Clip("relay_off");
            start = Clip(v8 ? "el_start" : "start");
            shift = Clip("selector");
            land = Clip("land");
            crash = Clip("crash");
            cabinFilter = host.AddComponent<AudioLowPassFilter>();
            cabinFilter.lowpassResonanceQ = 1;
            cabinFilter.cutoffFrequency = 21500;
            cabinFilter.enabled = false;
        }

        void Play(AudioClip clip, float gain, float pitch = 1)
        {
            if (disposed || !clip || !effects || !effects.isActiveAndEnabled || AudioListener.pause) return;
            effects.pitch = pitch;
            effects.PlayOneShot(clip, gain);
        }

        internal void Door(bool open) => Play(open ? opening : shutting, open ? .27f : .45f, v8 ? .91f : 1f);
        internal void Lock(bool locked) => Play(locking, .31f, locked ? .93f : 1.12f);
        internal void Click() => Play((relay = !relay) ? relayOn : relayOff, .094f);
        internal void Impact(float closing) => Play(crash, Mathf.Lerp(.14f,.78f,Mathf.InverseLerp(2,17,closing)));
        internal void Land(float speed)
        {
            if (speed > 1.2f) Play(land, Mathf.Lerp(.12f,.67f,Mathf.InverseLerp(1.2f,13,speed)), v8 ? 1.04f : .93f);
        }

        internal void StartEngine()
        {
            revs = 760;
            throttle = shiftCut = 0;
            previousGear = 0;
            if (!disposed && start && starter && starter.isActiveAndEnabled && !AudioListener.pause)
                starter.PlayOneShot(start, v8 ? .48f : .32f);
        }

        internal void CancelStart()
        {
            if (!disposed && starter) starter.Stop();
        }

        internal void Horn(bool held)
        {
            if (disposed || !horn || !horn.clip) return;
            if (!held) { if (horn.isPlaying || AudioListener.pause) horn.Stop(); return; }
            if (AudioListener.pause || !horn.isActiveAndEnabled) return;
            horn.volume = .34f - .15f*cabin;
            if (!horn.isPlaying) horn.Play();
        }

        static bool Mix(AudioSource s, float volume, float pitch, float dt)
        {
            if (!s.clip) return true;
            if (volume < .0005f) volume = 0;
            s.volume = Mathf.MoveTowards(s.volume, volume, dt*3.1f);
            if (s.volume <= .0001f)
            {
                if (s.isPlaying) s.Stop();
                return true;
            }
            s.pitch = pitch;
            if (!s.isPlaying) s.Play();
            return false;
        }

        internal void Scrape(float along)
        {
            if(along<1.5f)return;
            rubSpeed=along;
            rubTime=.155f;
        }

        internal static float ScrubLevel(float speed,in WheelContact wheels)=>
            Mathf.InverseLerp(.08f,.96f,wheels.Skid)*Mathf.Clamp01(Mathf.Max(speed,wheels.Spin)/3);

        internal void Drive(float rpm, float load, float speed, in WheelContact wheels, bool running,
            bool inside, float dt, int gear, bool airborne)
        {
            if (disposed || !motor || !motor.isActiveAndEnabled || AudioListener.pause || dt <= 0) return;
            if (cabin != (inside ? 1 : 0))
            {
                cabin = Mathf.MoveTowards(cabin, inside ? 1 : 0, dt*5);
                cabinFilter.enabled = cabin > 0;
                cabinFilter.cutoffFrequency = Mathf.Lerp(21500, 2600, cabin);
            }
            if (loopsSilent && !running && speed == 0 && rubTime<=0) return;
            if (running && previousGear != 0 && gear != previousGear && !airborne)
            {
                shiftCut = .17f;
                Play(shift, gear < 0 || previousGear < 0 ? .19f : .083f, gear > previousGear ? .94f : 1.1f);
            }
            previousGear = running ? gear : 0;
            shiftCut = Mathf.Max(0, shiftCut-dt);
            revs = Mathf.Lerp(revs, Mathf.Clamp(rpm, 690, 5800), 1 - Mathf.Exp(-17*dt));
            throttle = Mathf.Lerp(throttle, Mathf.Clamp01(load), 1 - Mathf.Exp(-11*dt));
            dirt = Mathf.MoveTowards(dirt, wheels.LooseShare, dt*6);

            // Non-overlapping crossfade windows. Squared weights always sum to one.
            float a = Mathf.InverseLerp(1000, 1850, revs);
            float b = Mathf.InverseLerp(2700, 3800, revs);
            float gain = running ? (.19f + .205f*throttle + .048f*b)*(1-.18f*cabin)*(1-2*shiftCut) : 0;
            float midPitch = Mathf.Clamp(revs / (v8 ? 2350 : 2440), .61f, 1.46f);
            // The dominant V8 partial is 175 Hz in the top take, 146 Hz in
            // cruise. Keep their pitches aligned across the overlap.
            float topPitch = v8 ? Mathf.Clamp(revs/2820, .69f, 2.1f)
                                : Mathf.Clamp(revs/4100, .69f, 1.43f);
            float ride = Mathf.Clamp01(speed/30);
            float roll = wheels.Down==0 ? 0 : Mathf.Sqrt(ride)*(1-.36f*cabin);
            float scrub = ScrubLevel(speed,wheels);
            float grind = Mathf.InverseLerp(1.5f,14,rubSpeed)*Mathf.Clamp01(rubTime/.055f);
            rubTime = Mathf.Max(0,rubTime-dt);
            windMix=VehicleWind.Smooth(windMix,VehicleWind.Evaluate(speed,cabin,false),dt);
            windFilter.cutoffFrequency=windMix.Cutoff;
            // Every voice must advance, including a fade to silence after a shutdown.
            loopsSilent = Mix(motor, gain*Mathf.Sqrt(1-a), Mathf.Clamp(revs/830,.82f,1.63f), dt)
                        & Mix(cruise, gain*Mathf.Sqrt(a-b), midPitch, dt)
                        & Mix(intake, gain*Mathf.Sqrt(b), topPitch, dt)
                        & Mix(road, .148f*roll*Mathf.Sqrt(1-dirt), .77f+.51f*ride, dt)
                        & Mix(gravel, (.31f*roll+.17f*scrub)*Mathf.Sqrt(dirt), .76f+.55f*ride, dt)
                        & Mix(wind, windMix.Gain, windMix.Pitch, dt)
                        & Mix(tyres, (.285f-.10f*cabin)*scrub*(1-dirt), .88f+.19f*ride, dt)
                        & Mix(bodySlide, (.33f-.12f*cabin)*grind, .73f+.57f*Mathf.Clamp01(rubSpeed/25), dt);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            foreach (var s in new[] { motor, cruise, intake, road, gravel, wind, tyres, horn, effects, starter, bodySlide })
            {
                if (!s) continue;
                s.Stop();
                Object.Destroy(s);
            }
            if (cabinFilter) Object.Destroy(cabinFilter);
            if (windRoot) Object.Destroy(windRoot);
        }
    }
}
