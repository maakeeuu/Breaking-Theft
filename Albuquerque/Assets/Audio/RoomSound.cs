using UnityEngine;

namespace ABQ
{
    [DisallowMultipleComponent]
    public sealed class RoomSound : MonoBehaviour
    {
        public Transform player;
        readonly AudioClip[] steps = new AudioClip[8];
        readonly AudioClip[] ticks = new AudioClip[2];
        readonly AudioClip[] passes = new AudioClip[2];
        readonly AudioClip[] birds = new AudioClip[3];
        readonly AudioSource[] shoes = new AudioSource[2];
        readonly System.Random random = new System.Random();
        GameObject emitters;
        AudioSource clock, traffic, finches;
        int nextFoot, beat, lastStep = -1, lastBird = -1;
        float tickCountdown = .85f, birdCountdown = 3.3f, carCountdown = 7.5f;
        float travel, travelTime, direction;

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

        AudioSource Source(string name, Vector3 position, float gain, float spatial, AudioClip bed = null)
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
            LoadGroup(steps, "Rug");
            LoadGroup(ticks, "Clock");
            LoadGroup(passes, "Pass");
            LoadGroup(birds, "Finch");
            var window = new Vector3(0, 1.64f, -4.95f);
            Source("Room tone", new Vector3(-2.6f, 1.75f, 2.5f), .38f, .32f, Clip("Courtyard"));
            Source("Street", window, .29f, .74f, Clip("Road"));
            traffic = Source("Passing car", window, .62f, .85f);
            clock = Source("Mantel clock", new Vector3(-2.56f, 1.48f, -.66f), .16f, .86f);
            finches = Source("Finches", window, .29f, .81f);
            shoes[0] = Source("Left shoe", Vector3.zero, .96f, .40f);
            shoes[1] = Source("Right shoe", Vector3.zero, .96f, .40f);
        }

        public void Step()
        {
            if (!isActiveAndEnabled || AudioListener.pause || !player || !shoes[0]) return;
            var source = shoes[nextFoot];
            source.transform.position = player.TransformPoint(nextFoot == 0 ? -.103f : .103f, .035f, .22f);
            source.pitch = Range(.94f, 1.055f);
            source.PlayOneShot(steps[Draw(steps.Length, ref lastStep)], Range(.81f, 1f));
            nextFoot ^= 1;
        }

        void Update()
        {
            if (AudioListener.pause || Time.deltaTime <= 0) return;
            float dt = Time.deltaTime;
            tickCountdown -= dt;
            if (tickCountdown <= 0)
            {
                clock.PlayOneShot(ticks[beat]);
                beat ^= 1;
                tickCountdown += 1f;
            }
            birdCountdown -= dt;
            if (birdCountdown <= 0)
            {
                var outside = new Vector3(Range(-2.2f, 2.2f), Range(1.7f, 3.2f), random.Next(2) == 0 ? -5.6f : 5.6f);
                finches.transform.position = outside;
                finches.pitch = Range(.84f, 1.13f);
                finches.PlayOneShot(birds[Draw(birds.Length, ref lastBird)], Range(.60f, 1f));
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
                traffic.Play();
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
            if (emitters) emitters.SetActive(false);
        }
        void OnEnable()
        {
            if (!emitters || emitters.activeSelf) return;
            emitters.SetActive(true);
            foreach (var s in emitters.GetComponentsInChildren<AudioSource>())
                if (s.loop) s.Play();
        }
        void OnDestroy()
        {
            if (emitters) Destroy(emitters);
        }
    }
}
