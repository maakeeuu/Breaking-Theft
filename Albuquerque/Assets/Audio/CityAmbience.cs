using UnityEngine;

namespace ABQ
{
    // One diffuse bed and one moving emitter. Their timing follows audio/game time,
    // not the accelerated clock (sleep must never queue a night's worth of cues).
    internal sealed class CityAmbience : System.IDisposable
    {
        enum Cue { Dog, Siren, Flight, Freight, Cicadas }
        readonly AudioClip[] clips = new AudioClip[5];
        readonly System.Random random = new();
        readonly GameObject root = new("Albuquerque | Distant sound");
        readonly AudioSource bed, passing;
        readonly AudioLowPassFilter shelter;
        readonly Cue[] sequence = { Cue.Dog, Cue.Siren, Cue.Flight, Cue.Freight };
        int cursor = 4;
        Cue previous = Cue.Cicadas;
        Vector3 last, from, travel;
        float delay, gain, cover, activity, sampleAt, elapsed;
        bool started;

        internal CityAmbience()
        {
            for(int i=0;i<clips.Length;i++)
            {
                int slot=i;
                var request=Resources.LoadAsync<AudioClip>("CityAudio/"+(Cue)i);
                request.completed+=_ =>
                {
                    if(!root || request.asset is not AudioClip clip)return;
                    clips[slot]=clip;
                    if(clip.loadState==AudioDataLoadState.Unloaded)clip.LoadAudioData();
                };
            }
            bed = Source("Cottonwoods",0);
            bed.loop = true;
            passing = Source("Distant pass",1);
            passing.spread=48f;
            shelter = passing.gameObject.AddComponent<AudioLowPassFilter>();
            shelter.lowpassResonanceQ = 1;
            delay = Range(6,12);
        }

        AudioSource Source(string name,float spatial)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(root.transform,false);
            var source = obj.AddComponent<AudioSource>();
            source.playOnAwake=false;
            source.volume=0;
            source.spatialBlend=spatial;
            source.priority=190;
            source.dopplerLevel=0; // the recordings already contain the pass-by
            source.rolloffMode=AudioRolloffMode.Linear;
            return source;
        }

        float Range(float a,float b)=>Mathf.Lerp(a,b,(float)random.NextDouble());

        Cue Next()
        {
            if(cursor==sequence.Length)
            {
                for(int i=sequence.Length-1;i>0;--i)
                {
                    int j=random.Next(i+1);
                    (sequence[i],sequence[j])=(sequence[j],sequence[i]);
                }
                if(sequence[0]==previous)(sequence[0],sequence[1])=(sequence[1],sequence[0]);
                cursor=0;
            }
            return sequence[cursor++];
        }

        void StartPass(Vector3 p)
        {
            Cue cue = Next();
            delay = Range(7,14);
            if(activity<.25f && (cue==Cue.Dog || cue==Cue.Siren))return;
            var clip=clips[(int)cue];
            if(!clip || clip.loadState!=AudioDataLoadState.Loaded)return;
            var (radius,altitude,length,level)=cue switch
            {
                Cue.Dog => (92f,1.8f,0f,.125f),
                Cue.Siren => (206f,2f,286f,.077f),
                Cue.Flight => (285f,425f,1290f,.18f),
                _ => (485f,4f,30f,.092f)
            };
            Vector3 offset=Quaternion.Euler(0,Range(0,360),0)*Vector3.forward;
            travel=Vector3.Cross(Vector3.up,offset)*(random.Next(2)==0?length:-length);
            from=p+offset*radius*Range(.84f,1.26f)+Vector3.up*altitude-travel*(cue==Cue.Flight?.32f:.52f);
            passing.transform.position=from;
            passing.maxDistance=radius*3.4f;
            passing.minDistance=radius*.64f;
            passing.clip=clip;
            passing.pitch=Range(.92f,1.055f);
            gain=level*Range(.78f,1.1f)*(cue==Cue.Flight?1f:Mathf.Lerp(.48f,1f,activity));
            passing.volume=gain*cover;
            passing.Play();
            previous=cue;
            delay=Range(14,32);
        }

        internal void Advance(Walk walk,float dt)
        {
            if(dt<=0 || AudioListener.pause)return;
            Vector3 p=walk.transform.position;
            if(started && (p-last).sqrMagnitude>65f*65f)Reset();
            last=p;
            bool cabin=walk.Car.Seated && walk.Car.Inside;
            bool indoors=!cabin && walk.Interior.At(p)!=InteriorKind.Outside;
            float target=cabin?.34f:indoors?.20f:1f;
            cover=started?Mathf.Lerp(cover,target,1-Mathf.Exp(-5*dt)):target;
            if((sampleAt-=dt)<=0)
            {
                sampleAt=.65f;
                // Use a wider neighbourhood around sites so a step off the
                // pavement does not abruptly turn a residential lot into desert.
                bool town=indoors || p.sqrMagnitude<260*260 ||
                    (p-JesseHouseSite.Centre).sqrMagnitude<260*260 ||
                    (p-CityBuildings.SaulOfficeCentre).sqrMagnitude<245*245 ||
                    (p-CityBuildings.LosPollosCentre).sqrMagnitude<245*245 ||
                    (p-CityBuildings.CarWashCentre).sqrMagnitude<245*245 ||
                    FuelStations.OnLot(p);
                float ambient=town?1:RoadNetwork.IsPaved(p)?.39f:0;
                activity=Mathf.MoveTowards(activity,ambient,started?.25f:1);
            }
            started=true;
            elapsed+=dt;
            var loop=clips[(int)Cue.Cicadas];
            if(!bed.clip && loop && loop.loadState==AudioDataLoadState.Loaded)bed.clip=loop;
            float day=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.12f,.29f,walk.Sky.Sun.y));
            float level=.034f*day*cover*cover*(.8f+.2f*Mathf.Sin(.31f*elapsed))*(1.15f-.3f*activity);
            bed.volume=Mathf.MoveTowards(bed.volume,level,dt*.025f);
            if(bed.volume>0 && bed.clip && !bed.isPlaying)bed.Play();
            if(bed.volume<=0 && bed.isPlaying)bed.Stop();
            if(passing.isPlaying)
            {
                passing.transform.position=from+travel*(passing.time/passing.clip.length);
                passing.volume=gain*cover;
                shelter.cutoffFrequency=Mathf.Lerp(1150,6000,cover*cover);
            }
            else if((delay-=dt)<=0)StartPass(p);
        }

        internal void Reset()
        {
            // The scene can release the audio root before Walk.OnDisable runs.
            if(passing)passing.Stop();
            if(bed){bed.Stop();bed.volume=0;}
            started=false;
            delay=Range(6,12);
            sampleAt=0;
        }

        public void Dispose()=>Object.Destroy(root);
    }
}
