using System;
using UnityEngine;

namespace ABQ
{
    internal sealed class MixingAudio : IDisposable
    {
        readonly AudioSource foley;
        readonly AudioSource[] layers;
        readonly AudioClip glass, click, seal, strikeA, strikeB;

        public MixingAudio(GameObject host)
        {
            foley = Source(host);
            string[] names = { "Grain", "Pour", "Stir", "Simmer", "Cooler" };
            layers = new AudioSource[names.Length];
            for (int i = 0; i < layers.Length; i++)
            {
                var voice = layers[i] = Source(host);
                voice.loop = true;
                voice.volume = 0f;
                voice.clip = Load(names[i]);
            }
            glass = Load("Glass");
            click = Load("Click");
            seal = Load("Seal");
            strikeA = Load("StrikeA");
            strikeB = Load("StrikeB");
        }

        static AudioClip Load(string name) => Resources.Load<AudioClip>("NM/MixingAudio/" + name);

        static AudioSource Source(GameObject host)
        {
            var source = host.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.ignoreListenerPause = true;
            source.ignoreListenerVolume = false;
            source.bypassReverbZones = true;
            source.priority = 28;
            return source;
        }

        // A short crossfade keeps the previous sound from popping when an action changes.
        internal void Run(int layer, float amount)
        {
            amount = Mathf.Clamp01(amount);
            float blend = 1f - Mathf.Exp(-28f * Time.unscaledDeltaTime);
            for (int i = 0; i < layers.Length; ++i)
            {
                var voice = layers[i];
                if (!voice || !voice.clip || !voice.isActiveAndEnabled) continue;
                bool active = layer == i + 1 && amount > .001f;
                if (!active && !voice.isPlaying) continue;
                float gain = i switch { 3 => .17f, 4 => .09f, _ => .31f };
                float target = active ? gain * Mathf.Sqrt(amount) : 0f;
                voice.volume = Mathf.Lerp(voice.volume, target, blend);
                if (active)
                {
                    float pitch = i switch { 2 => .77f + .44f * amount, 4 => 1f, _ => .94f + .1f * amount };
                    voice.pitch = Mathf.Lerp(voice.pitch, pitch, blend);
                    if (!voice.isPlaying) voice.Play();
                }
                else if (voice.volume < .001f) voice.Stop();
            }
        }

        void Play(AudioClip clip, float gain)
        {
            if (foley && foley.isActiveAndEnabled && clip && AudioListener.volume > 0f)
                foley.PlayOneShot(clip, gain);
        }

        internal void Glass() => Play(glass, .23f);
        internal void Click() => Play(click, .25f);
        internal void Seal() => Play(seal, .34f);
        internal void Strike(int index) => Play((index & 1) == 0 ? strikeA : strikeB, .39f);

        internal void Quiet()
        {
            if (foley) foley.Stop();
            foreach (var voice in layers)
            {
                if (!voice) continue;
                voice.Stop();
                voice.volume = 0f;
            }
        }

        public void Dispose()
        {
            Quiet();
            foreach (var voice in layers)
                if (voice) UnityEngine.Object.Destroy(voice);
            if (foley) UnityEngine.Object.Destroy(foley);
        }
    }
}
