using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ABQ
{
    internal sealed class PhoneAudio : IDisposable
    {
        const int Rate = 16000;
        readonly AudioSource line;
        readonly AudioClip vela, star, velaSms, starSms, dial, end, alarm;

        internal PhoneAudio(GameObject host)
        {
            line = host.AddComponent<AudioSource>();
            line.playOnAwake = false;
            line.spatialBlend = 0;
            line.bypassReverbZones = true;
            line.ignoreListenerPause = false;
            line.ignoreListenerVolume = false;
            vela = Melody(false, false);
            star = Melody(true, false);
            velaSms = Melody(false, true);
            starSms = Melody(true, true);

            // North American ringback cadence, two seconds on and four off.
            var y = new float[6 * Rate];
            Tone(y, 0, 2, 440, .058);
            Tone(y, 0, 2, 480, .058);
            dial = Clip("Ringback", y);
            y = new float[Rate / 4];
            Tone(y, 0, .085, 784, .10);
            Tone(y, .11, .12, 523, .10);
            end = Clip("Disconnect", y);
            y = new float[Rate * 2];
            for(int i=0;i<3;i++)
                for(int j=0;j<3;j++)
                {
                    double at=.62*i+.115*j;
                    Tone(y,at,.1,j==2?1319:988,.125,4);
                    Tone(y,at,.1,j==2?2638:1976,.027,9);
                }
            alarm=Clip("Alarm",y);
        }

        internal void Wake() { if(line)line.PlayOneShot(alarm); }

        internal void Ring(bool star) => Loop(star ? this.star : vela);
        internal void Dial() => Loop(dial);
        internal void SMS(bool star)
        {
            if (line) line.PlayOneShot(star ? starSms : velaSms);
        }

        void Loop(AudioClip clip)
        {
            if (!line) return;
            line.Stop();
            line.clip = clip;
            line.loop = true;
            line.Play();
        }

        internal void Stop()
        {
            if (!line) return;
            line.Stop();
            line.loop = false;
            line.clip = null;
        }

        internal void End()
        {
            Stop();
            if (line) line.PlayOneShot(end);
        }

        static AudioClip Melody(bool star, bool sms)
        {
            var y = new float[sms ? Rate * 3 / 5 : Rate * 4];
            void Note(double at, double seconds, double hz)
            {
                // A bright bell with a short, inharmonic attack on Star,
                // a narrow pulse with a third harmonic on the keypad phone.
                Tone(y, at, seconds, hz, .135, star ? 6 : 1.8);
                Tone(y, at, seconds, hz * (star ? 2.71 : 3), .043, star ? 28 : 4);
                if (star) Tone(y, at, seconds, hz * 2.004, .052, 11);
            }
            void Buzz(double at, double seconds)
            {
                Tone(y, at, seconds, 143, .075);
                Tone(y, at, seconds, 149, .045);
                Tone(y, at, seconds, 286, .035);
            }
            Buzz(0, sms ? .16 : .38);
            if (sms)
            {
                Note(.015, .11, star ? 988 : 1175);
                Note(.15, .16, star ? 1319 : 880);
                if (star) Note(.28, .30, 1568);
            }
            else
            {
                for (int i = 0; i < 2; i++)
                {
                    double t = i * 1.33;
                    Buzz(t + .57, .36);
                    if (i > 0) Buzz(t, .38);
                    if (star)
                    {
                        Note(t + .04, .36, 740);
                        Note(t + .19, .36, 988);
                        Note(t + .34, .43, 1109);
                        Note(t + .64, .29, 831);
                        Note(t + .79, .53, i == 0 ? 1319 : 988);
                    }
                    else
                    {
                        Note(t + .04, .095, 880);
                        Note(t + .16, .095, 1175);
                        Note(t + .28, .18, 880);
                        Note(t + .56, .095, 1175);
                        Note(t + .68, .25, 1319);
                    }
                }
            }
            return Clip((star ? "Star" : "Vela") + (sms ? " SMS" : " ring"), y);
        }

        // Bake mono clips once. Short ramps at both ends avoid clicks.
        static void Tone(float[] y, double at, double duration, double hz, double gain, double decay = 0)
        {
            double w = 2 * Math.PI * hz / Rate, damping = Math.Exp(-decay / Rate);
            double c = Math.Cos(w) * damping, s = Math.Sin(w) * damping;
            double re = gain, im = 0;
            int start = (int)(at * Rate), count = Math.Min((int)(duration * Rate), y.Length - start);
            for (int i = 0; i < count; i++)
            {
                double ramp = Math.Min(1, Math.Min(i / 96.0, (count - 1 - i) / 256.0));
                y[start + i] += (float)(im * ramp);
                double next = re * c - im * s;
                im = im * c + re * s;
                re = next;
            }
        }

        static AudioClip Clip(string name, float[] y)
        {
            var clip = AudioClip.Create(name, y.Length, 1, Rate, false);
            clip.SetData(y, 0);
            return clip;
        }

        public void Dispose()
        {
            Stop();
            if (line) Object.Destroy(line);
            foreach (var clip in new[] { vela, star, velaSms, starSms, dial, end, alarm })
                if (clip) Object.Destroy(clip);
        }
    }
}
