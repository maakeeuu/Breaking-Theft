using UnityEngine;

namespace ABQ
{
    internal sealed class DucatiTurboAudio
    {
        static AudioClip whistleClip,flutterClip,flutterAlternate;
        float flutterGain;
        readonly GameObject point;
        readonly AudioSource whistle,flutter;
        readonly AudioLowPassFilter whistleFilter,flutterFilter;
        internal float WhistleGain=>whistle?whistle.volume:0;
        internal bool FlutterPlaying=>flutter&&flutter.isPlaying;
        static AudioClip Make(string name,float[] samples)
        {
            var clip=AudioClip.Create(name,samples.Length,1,DucatiTurboSignal.Rate,false);
            clip.SetData(samples,0);return clip;
        }
        static AudioSource Source(Transform parent,string name,bool loop,int priority,out AudioLowPassFilter filter)
        {
            var go=new GameObject(name);go.transform.SetParent(parent,false);
            var source=go.AddComponent<AudioSource>();source.playOnAwake=false;source.loop=loop;
            source.spatialBlend=1;source.dopplerLevel=.55f;source.spread=12;
            source.rolloffMode=AudioRolloffMode.Logarithmic;source.minDistance=2;source.maxDistance=44;
            source.priority=priority;source.reverbZoneMix=0;source.bypassReverbZones=true;source.volume=0;
            filter=go.AddComponent<AudioLowPassFilter>();filter.lowpassResonanceQ=1;filter.cutoffFrequency=22000;
            return source;
        }
        internal DucatiTurboAudio(Transform host)
        {
            if(!whistleClip)whistleClip=Make("Turbo compressor whistle",DucatiTurboSignal.Whistle());
            if(!flutterClip)
            {
                // Prefer the approved recorded compressor surge. The procedural
                // placeholder survives only for a project missing that resource.
                flutterClip=Resources.Load<AudioClip>("DucatiTurboFlutter");
                if(!flutterClip)flutterClip=Make("Turbo compressor flutter fallback",DucatiTurboSignal.Flutter());
                else if(flutterClip.loadState==AudioDataLoadState.Unloaded)flutterClip.LoadAudioData();
                flutterAlternate=Resources.Load<AudioClip>("DucatiTurboFlutter02");
                if(flutterAlternate&&flutterAlternate.loadState==AudioDataLoadState.Unloaded)flutterAlternate.LoadAudioData();
            }
            point=new GameObject("Ducati Turbo Audio");point.transform.SetParent(host,false);
            point.transform.localPosition=new Vector3(.10f,.52f,.18f);
            whistle=Source(point.transform,"Compressor whistle",true,125,out whistleFilter);
            flutter=Source(point.transform,"Compressor pressure flutter",false,112,out flutterFilter);
            whistle.clip=whistleClip;flutter.clip=flutterClip;
        }
        internal void Drive(float boost,float demand,float rotorSpeed,float dt,float rawThrottle)
        {
            if(!point || dt<=0 || AudioListener.pause)return;
            float target=.16f*Mathf.Clamp01(demand);
            float response=1f-Mathf.Exp(-dt*12f);
            whistle.volume=Mathf.Lerp(whistle.volume,target,response);
            whistle.pitch=Mathf.Lerp(whistle.pitch,Mathf.Lerp(.54f,1.30f,rotorSpeed),response);
            whistleFilter.cutoffFrequency=Mathf.Lerp(2200f,12500f,boost);
            if(target>.002f&&!whistle.isPlaying)whistle.Play();
            else if(target<.001f&&whistle.volume<.001f){whistle.Stop();whistle.volume=0;}
            // An atmospheric surge decays naturally; a renewed throttle closes its tail softly.
            if(flutter.isPlaying)
            {
                if(rawThrottle>.35f)flutter.volume=Mathf.Lerp(flutter.volume,flutterGain*.10f,1f-Mathf.Exp(-dt*9f));
                if(flutter.volume<.008f&&rawThrottle>.35f)flutter.Stop();
            }
        }
        internal void Pulse(float strength,float rotorSpeed,int serial)
        {
            if(!point||AudioListener.pause||strength<=0)return;
            flutter.Stop();
            bool alternate=flutterAlternate&&serial%3==0;
            flutter.clip=alternate?flutterAlternate:flutterClip;
            // Alternate has about 3.3 dB greater recorded RMS; level-match without compressing the waveform.
            flutterGain=Mathf.Lerp(.29f,.54f,Mathf.Clamp01(strength))*(alternate?.68f:1f);flutter.volume=flutterGain;
            // Minute deterministic variation between successive lifts avoids an identical
            // replay every time while retaining the characteristic stu-tu-tu rhythm.
            flutter.pitch=Mathf.Lerp(.96f,1.04f,Mathf.Clamp01(rotorSpeed))*(.985f+.0075f*(serial%5));
            flutterFilter.cutoffFrequency=Mathf.Lerp(4900f,13500f,strength);
            flutter.Play();
        }
        internal void Stop()
        {
            if(!point)return;
            whistle.Stop();whistle.volume=0;flutter.Stop();flutter.volume=0;flutterGain=0;
        }
        internal void Dispose(){Stop();if(point)Object.Destroy(point);}
    }
}
