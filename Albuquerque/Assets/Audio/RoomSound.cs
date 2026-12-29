using UnityEngine;

namespace ABQ
{
    [DisallowMultipleComponent]
    public sealed class RoomSound : MonoBehaviour
    {
        public Transform player;
        public float StepVolume { get; set; } = 1f;
        readonly AudioClip[] legacySteps = new AudioClip[8];
        readonly Footsteps steps = new();
        WalterMotion gait;
        bool pendingStep;
        readonly AudioClip[] ticks = new AudioClip[2];
        readonly AudioClip[] passes = new AudioClip[2];
        readonly AudioClip[] birds = new AudioClip[3];
        readonly AudioSource[] shoes = new AudioSource[2];
        readonly System.Collections.Generic.List<(AudioSource source, float gain)> localAmbience = new();
        readonly System.Random random = new System.Random();
        GameObject emitters;
        AudioSource clock, traffic, finches;
        AudioSource water, impact;
        AudioClip plunge, stroke, spring, landing, brush;
        float nextStroke, nextBump;
        int nextFoot, beat, lastStep = -1, lastBird = -1;
        float tickCountdown = .85f, birdCountdown = 3.3f, carCountdown = 7.5f;
        float travel, travelTime, direction;
        bool localAudible = true;

        static AudioClip Clip(string name) => Resources.Load<AudioClip>("Sandia/" + name);
        static void LoadGroup(AudioClip[] bank, string prefix)
        {
            for (int i = 0; i < bank.Length; ++i) bank[i] = Clip(prefix + i);
        }

        float Range(float low, float high) => Mathf.Lerp(low, high, (float)random.NextDouble());

        int Draw(int length, ref int last)
        {
            int i = random.Next(length - 1);
            if (i >= last && last >= 0) ++i;
            last = i;
            return i;
        }

        AudioSource Source(string name, Vector3 position, float gain, float spatial, AudioClip bed = null, bool local = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(emitters.transform, false);
            go.transform.position = position;
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = spatial;
            s.dopplerLevel = 0f;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = 2.4f;
            s.maxDistance = 17f;
            s.volume = gain;
            if (local) localAmbience.Add((s, gain));
            if (bed)
            {
                s.clip = bed;
                s.loop = true;
                s.time = Range(0, bed.length * .8f);
                s.Play();
            }
            return s;
        }

        void Awake()
        {
            emitters = new GameObject("Living room | Audio");
            LoadGroup(legacySteps, "Rug");
            steps.Load();
            if (player) gait = player.GetComponent<WalterMotion>();
            LoadGroup(ticks, "Clock");
            LoadGroup(passes, "Pass");
            LoadGroup(birds, "Finch");
            var window = new Vector3(0, 1.64f, -4.95f);
            Source("Room tone", new Vector3(-2.6f, 1.75f, 2.5f), .38f, .32f, Clip("Courtyard"), local: true);
            Source("Street", window, .29f, .74f, Clip("Road"), local: true);
            traffic = Source("Passing car", window, .62f, .85f, local: true);
            clock = Source("Mantel clock", new Vector3(-2.56f, 1.48f, -.66f), .16f, .86f, local: true);
            finches = Source("Finches", window, .29f, .81f, local: true);
            shoes[0] = Source("Left shoe", Vector3.zero, .96f, .40f);
            shoes[1] = Source("Right shoe", Vector3.zero, .96f, .40f);
            water = Source("Water", Vector3.zero, .89f, .66f);
            impact = Source("Body and board", Vector3.zero, .84f, .46f);
            plunge = WaterClip(true);
            stroke = WaterClip(false);
            spring = ImpactClip("Springboard", .62f, 92, .48f);
            landing = ImpactClip("Footfall", .30f, 68, .25f);
            brush = ImpactClip("Shoulder", .22f, 126, .09f);
            RefreshLocalAmbience();
        }

        public void Step()
        {
            // OnStep is raised just before the gait solver places this frame's feet.
            // Consume its finished contact later in the same frame.
            pendingStep = isActiveAndEnabled && !AudioListener.pause && StepVolume > 0;
        }

        void LateUpdate()
        {
            if (!pendingStep) return;
            pendingStep = false;
            if (AudioListener.pause || !player || !shoes[0] || StepVolume <= 0f) return;
            if (gait) nextFoot = gait.GaitPhase < .5f ? 0 : 1;
            var source = shoes[nextFoot];
            var support = gait ? gait.FootSupport : default;
            var contact = nextFoot == 0 ? support.Left : support.Right;
            if (!support.Active || !contact.Supported || !contact.Collider)
            {
                var at = player.TransformPoint(nextFoot == 0 ? -.103f : .103f, .4f, .22f);
                if (!Physics.Raycast(at, Vector3.down, out var hit, .9f, (1 << 0) | (1 << 9),
                    QueryTriggerInteraction.Ignore) || hit.normal.y < .59f) return;
                contact = new FootContactReadout { Collider = hit.collider, SolePoint = hit.point };
            }
            source.transform.position = contact.SolePoint + Vector3.up * .035f;
            var clip = steps.Pick(contact, random, out float gain);
            if (!clip) clip = legacySteps[Draw(legacySteps.Length, ref lastStep)];
            source.pitch = Range(.94f, 1.055f) * Mathf.Lerp(.89f, 1f, StepVolume);
            if (clip) source.PlayOneShot(clip, gain * Range(.81f, 1f) * Mathf.Clamp01(StepVolume));
            nextFoot ^= 1;
        }

        // Bake the short one-shots once. Runtime playback uses the same listener,
        // menu volume and pause behavior as the existing room recordings.
        const int Rate = 24000;
        const float Tau = 2 * Mathf.PI;
        static AudioClip Finish(string name, float[] samples)
        {
            float peak = .001f;
            foreach (float sample in samples) peak = Mathf.Max(peak, Mathf.Abs(sample));
            for (int i = 0; i < samples.Length; ++i)
                samples[i] *= (.79f / peak) * Mathf.Clamp01((samples.Length - 1 - i) / 300f);
            var clip = AudioClip.Create(name, samples.Length, 1, Rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        AudioClip WaterClip(bool deep)
        {
            var samples = new float[deep ? Rate : Rate / 2];
            float slow = 0, fast = 0;
            for (int i = 0; i < samples.Length; ++i)
            {
                float t = (float)i / Rate;
                float hiss = Range(-1, 1);
                fast += .57f * (hiss - fast);
                slow += .051f * (hiss - slow);
                float froth = (fast - slow) * .35f + slow * 1.48f;
                float front = deep ? .015f : .093f;
                float envelope = (1 - Mathf.Exp(-t / front)) * Mathf.Exp(-(deep ? 4.2f : 7f) * t);
                float burst = .86f + .18f * Mathf.Sin(49 * t) + .13f * Mathf.Sin(117 * t);
                samples[i] = froth * envelope * burst;
            }
            // Rising resonances scattered across the tail stand out as the spray settles.
            for (int j = 0; j < (deep ? 104 : 36); ++j)
            {
                float offset = Range(.04f, deep ? .92f : .42f);
                int start = (int)(offset * Rate);
                float f = Range(320, 1990), decay = Range(60, 149);
                float gain = Range(.017f, .12f) * Mathf.Exp(-(deep ? 2.95f : 5f) * offset);
                for (int k = 0; k < Rate / 12 && start + k < samples.Length; ++k)
                {
                    float t = (float)k / Rate;
                    samples[start + k] += gain * Mathf.Sin(Tau * f * t * (1 + t * 1.6f))
                        * Mathf.Exp(-t * decay) * Mathf.Clamp01(t * 950f);
                }
            }
            return Finish(deep ? "Plunge" : "Stroke", samples);
        }

        AudioClip ImpactClip(string name, float duration, float frequency, float resonance)
        {
            var samples = new float[(int)(Rate * duration)];
            float filtered = 0;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = (float)i / Rate;
                filtered += .195f * (Range(-1, 1) - filtered);
                float phase = Tau * frequency * t * (1 + .21f * Mathf.Exp(-25f * t));
                float tone = Mathf.Sin(phase) + .31f * Mathf.Sin(phase * 2.37f);
                float thump = filtered * Mathf.Exp(-t * 27f);
                float tail = resonance * tone * Mathf.Exp(-t * 6f / duration);
                samples[i] = (thump + tail) * Mathf.Clamp01(t * 450f);
            }
            return Finish(name, samples);
        }

        void Effect(AudioSource source, AudioClip clip, float gain, float height)
        {
            if (!isActiveAndEnabled || AudioListener.pause || !player || !source || gain <= 0f) return;
            var p = player.position;
            p.y = source == water ? -.139f : p.y + height;
            source.transform.position = p;
            source.pitch = Range(.91f, 1.07f);
            source.PlayOneShot(clip, gain);
        }

        public void Splash(float strength)
        {
            Effect(water, plunge, Mathf.Lerp(.24f, .67f, strength), 0);
            nextStroke = Time.time + .55f;
        }

        public void Spring() => Effect(impact, spring, .28f, .05f);
        public void Land(float strength) => Effect(impact, landing, .4f * Mathf.Clamp01(strength), .035f);

        public void Stroke(float effort)
        {
            if (Time.time < nextStroke || effort < .02f) return;
            Effect(water, stroke, Mathf.Lerp(.084f, .23f, effort), 0);
            nextStroke = Time.time + Mathf.Lerp(1.02f, .64f, effort);
        }

        public void Bump(float strength)
        {
            if (Time.time < nextBump || strength < .025f) return;
            Effect(impact, brush, .23f * Mathf.Clamp01(strength), 1.43f);
            nextBump = Time.time + .4f;
        }

        bool RefreshLocalAmbience()
        {
            // Partial spatialBlend leaves a non-spatial component audible even
            // beyond maxDistance. Preserve the existing mix near the residence,
            // fade it out past the whole lot, and suspend inaudible loop playback.
            float distance = player ? player.position.magnitude : 0f;
            float weight = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(30f, 50f, distance));
            bool audible = weight > 0f;
            foreach (var (source, gain) in localAmbience)
            {
                source.volume = gain * weight;
                if (audible == localAudible) continue;
                if (source.loop)
                {
                    if (audible) source.UnPause();
                    else source.Pause();
                }
                else if (!audible) source.Stop();
            }
            localAudible = audible;
            return audible;
        }

        internal void HeroRelocated()
        {
            pendingStep=false;
            StepVolume=1f;
            foreach(var shoe in shoes)if(shoe)shoe.Stop();
            if(water)water.Stop();
            if(impact)impact.Stop();
            RefreshLocalAmbience();
        }

        void Update()
        {
            if (AudioListener.pause || Time.deltaTime <= 0) return;
            bool audible = RefreshLocalAmbience();
            float dt = Time.deltaTime;
            tickCountdown -= dt;
            if (tickCountdown <= 0)
            {
                if (audible) clock.PlayOneShot(ticks[beat]);
                beat ^= 1;
                tickCountdown += 1f;
            }
            birdCountdown -= dt;
            if (birdCountdown <= 0)
            {
                var outside = new Vector3(Range(-2.2f, 2.2f), Range(1.7f, 3.2f), random.Next(2) == 0 ? -5.6f : 5.6f);
                finches.transform.position = outside;
                finches.pitch = Range(.84f, 1.13f);
                var bird = birds[Draw(birds.Length, ref lastBird)];
                float gain = Range(.60f, 1f);
                if (audible) finches.PlayOneShot(bird, gain);
                birdCountdown = Range(10.2f, 26f);
            }
            carCountdown -= dt;
            if (carCountdown <= 0)
            {
                traffic.clip = passes[random.Next(passes.Length)];
                traffic.pitch = Range(.93f, 1.08f);
                travelTime = traffic.clip.length / traffic.pitch;
                travel = 0f;
                direction = random.Next(2) == 0 ? 1f : -1f;
                if (audible) traffic.Play();
                carCountdown = Range(22f, 53f);
            }
            if (travel < travelTime)
            {
                travel += dt;
                float x = Mathf.Clamp((travel / travelTime - .438f) * 22f, -5f, 5f);
                traffic.transform.position = new Vector3(direction * x, 1.1f, -5.7f);
            }
        }

        void OnDisable()
        {
            pendingStep = false;
            if (emitters) emitters.SetActive(false);
        }
        void OnEnable()
        {
            if (!emitters || emitters.activeSelf) return;
            emitters.SetActive(true);
            foreach (var s in emitters.GetComponentsInChildren<AudioSource>())
                if (s.loop) s.Play();
            localAudible = true;
            RefreshLocalAmbience();
        }
        void OnDestroy()
        {
            if (emitters) Destroy(emitters);
            foreach (var clip in new[] { plunge, stroke, spring, landing, brush })
                if (clip) Destroy(clip);
        }
    }
}
