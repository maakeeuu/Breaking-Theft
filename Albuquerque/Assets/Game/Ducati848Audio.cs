using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ABQ
{
    // Factory-spec 2008 848, 90-degree L-twin: independently synthesized, phase-aligned
    // 720 degree cycles at 11 RPM points and 5 exhaust loads. Speed is m/s, clutch 1 = coupled,
    // surface 0 asphalt, 1 gravel, 2 sand, 3 wet; material 0 plastic, 1 metal, 2 rubber.
    internal sealed class Ducati848Audio : IDisposable
    {
        static readonly int[] Rpm = {1200,2000,3000,4000,5000,6000,7000,8000,9000,10000,10800};
        static readonly string[,] ExhaustKeys = new string[11,5];
        static readonly string[] MechanicalKeys = new string[11], IntakeKeys = new string[11];
        static readonly string[] RoadKeys = {"road","gravel","sand","wet"};
        static readonly int[] GearMeshTeeth = {0,15,17,20,22,23,24};
        static readonly Dictionary<string,AudioClip> Clips = new Dictionary<string,AudioClip>();
        static readonly List<Ducati848Audio> Fleet = new List<Ducati848Audio>();
        static AudioListener listener;
        static float listenerSearchTime;
        static int nextIdentity;
        readonly int identity=++nextIdentity;
        readonly GameObject host;
        readonly Transform engine, exhaust, intake, wheel;
        readonly List<GameObject> owned = new List<GameObject>();
        readonly TerrainVoice[] effectsLoops;
        readonly TerrainVoice gearWhine;
        readonly Band[] banks;
        readonly AudioSource engineFx, chassisFx, horn;
        readonly Ducati848FmodVoice native;
        bool usingNative;
        readonly AudioLowPassFilter engineFxFilter, chassisFxFilter, hornFilter;
        readonly RaycastHit[] occlusionHits = new RaycastHit[12];
        int previousGear, currentSurface, nearRank;
        bool disposed, wasRunning, hornHeld, startedExplicitly;
        float smoothedRpm=1200, smoothedLoad, powerGain, direction=1f, cutoff=22000,
            updateAcousticAt, distance=10000, nextLimiter, shiftDip, previousThrottle, previousClutch=1,
            startTime, nextShift;
        double phase;
        VehicleWind.Mix windMix=VehicleWind.Evaluate(0,0,true);

        static Ducati848Audio()
        {
            for(int i=0;i<Rpm.Length;i++)
            {
                for(int j=0;j<5;j++) ExhaustKeys[i,j]="exh_"+Rpm[i]+"_"+j;
                MechanicalKeys[i]="mech_"+Rpm[i]; IntakeKeys[i]="intake_"+Rpm[i];
            }
        }

        static AudioClip Clip(string key)
        {
            if(Clips.TryGetValue(key,out var clip)) return clip;
            clip=Resources.Load<AudioClip>("Ducati848/"+key);
            Clips[key]=clip;
            if(!clip) Debug.LogError("Missing Ducati 848 audio "+key);
            else if(clip.loadState==AudioDataLoadState.Unloaded) clip.LoadAudioData();
            return clip;
        }

        Transform Point(Transform supplied,string name,Vector3 position)
        {
            if(supplied) return supplied;
            var go=new GameObject(name); go.transform.SetParent(host.transform,false);
            go.transform.localPosition=position; owned.Add(go); return go.transform;
        }

        AudioSource Source(Transform point,string name,int priority,out AudioLowPassFilter filter)
        {
            var go=new GameObject(name); go.transform.SetParent(point,false); owned.Add(go);
            var s=go.AddComponent<AudioSource>(); s.playOnAwake=false;
            s.spatialBlend=1; s.dopplerLevel=.55f; s.spread=12;
            s.rolloffMode=AudioRolloffMode.Logarithmic;
            s.minDistance=2; s.maxDistance=65; s.priority=priority;
            s.bypassReverbZones=false; s.reverbZoneMix=.72f;
            filter=go.AddComponent<AudioLowPassFilter>(); filter.lowpassResonanceQ=1; filter.cutoffFrequency=22000;
            return s;
        }

        sealed class Voice
        {
            internal readonly AudioSource s; internal readonly AudioLowPassFilter filter;
            internal string key; internal float target,pitch=1;
            internal int anchor;
            internal Voice(AudioSource source,AudioLowPassFilter lowpass){s=source;filter=lowpass;}
            internal void Stop(){s.Stop();s.volume=0;s.clip=null;key=null;target=0;}
        }

        sealed class Band
        {
            readonly Voice[] voices;
            internal Band(Ducati848Audio owner,Transform point,string name,int count,int priority)
            {
                voices=new Voice[count];
                for(int i=0;i<count;i++)
                {
                    var s=owner.Source(point,name+" "+i,priority,out var filter);
                    s.loop=true;s.volume=0;
                    voices[i]=new Voice(s,filter);
                }
            }
            internal void Begin(){foreach(var v in voices)v.target=0;}
            internal void Silence(){foreach(var v in voices)v.Stop();}
            internal void Set(string key,int anchor,float target,float pitch,double phase)
            {
                if(target<.0004f)return;
                Voice selected=null;
                for(int i=0;i<voices.Length;i++) if(voices[i].key==key){selected=voices[i];break;}
                if(selected==null)
                {
                    foreach(var v in voices) if(v.target<=0 && (selected==null||v.s.volume<selected.s.volume))selected=v;
                    if(selected==null)return;
                    selected.Stop();
                    selected.key=key;selected.anchor=anchor;
                    selected.s.clip=Clip(key);
                    if(!selected.s.clip){selected.Stop();return;}
                    selected.s.pitch=pitch;selected.s.volume=0;
                    if(selected.s.clip.loadState==AudioDataLoadState.Loaded) PlayAligned(selected,phase);
                }
                selected.target=target;selected.pitch=pitch;
            }
            static void PlayAligned(Voice v,double phase)
            {
                if(!v.s.clip || v.s.clip.loadState!=AudioDataLoadState.Loaded)return;
                double cycleCount=Math.Round(v.s.clip.samples/(double)v.s.clip.frequency*v.anchor/120.0);
                if(cycleCount<1)cycleCount=1;
                double p=phase%cycleCount;if(p<0)p+=cycleCount;
                v.s.Play();v.s.timeSamples=Mathf.Clamp((int)(v.s.clip.samples*p/cycleCount),0,v.s.clip.samples-1);
            }
            internal void End(float dt,double phase,float cutoff,int priority)
            {
                foreach(var v in voices)
                {
                    if(!v.s||v.key==null)continue;
                    v.s.pitch=v.pitch; v.s.priority=priority;
                    v.filter.cutoffFrequency=cutoff;
                    v.s.volume=Mathf.MoveTowards(v.s.volume,v.target,dt*(v.target>v.s.volume?2.8f:1.75f));
                    if(v.target>.0003f&&!v.s.isPlaying)PlayAligned(v,phase);
                    if(v.target<=.0003f&&v.s.volume<=.0001f)v.Stop();
                }
            }
        }
        sealed class TerrainVoice
        {
            internal readonly AudioSource s;internal readonly AudioLowPassFilter filter;
            internal readonly string key;
            readonly bool dryMechanical;
            internal TerrainVoice(Ducati848Audio owner,Transform point,string key,int priority,bool dryMechanical=false)
            {
                this.key=key;this.dryMechanical=dryMechanical;s=owner.Source(point,key,priority,out filter);
                s.loop=true;s.volume=0;
                if(dryMechanical){s.bypassReverbZones=true;s.reverbZoneMix=0;s.minDistance=1.6f;s.spread=4;s.dopplerLevel=.35f;}
            }
            internal void Set(float gain,float pitch,float dt,float cutoff)
            {
                filter.cutoffFrequency=cutoff; s.pitch=dryMechanical&&s.isPlaying?Mathf.Lerp(s.pitch,pitch,1-Mathf.Exp(-16*dt)):pitch;
                s.volume=Mathf.MoveTowards(s.volume,gain,dt*1.25f);
                if(s.volume>.0002f)
                {
                    if(!s.clip)s.clip=Clip(key);
                    if(s.clip&&s.clip.loadState==AudioDataLoadState.Loaded&&!s.isPlaying)s.Play();
                }
                else if(gain<=.0001f){s.Stop();s.clip=null;}
            }
        }

        internal Ducati848Audio(GameObject host,Transform enginePoint=null,Transform exhaustPoint=null,Transform intakePoint=null)
        {
            this.host=host;
            engine=Point(enginePoint,"Ducati Engine Audio",new Vector3(0,.52f,.05f));
            exhaust=Point(exhaustPoint,"Ducati Exhaust Audio",new Vector3(0,.82f,-.89f));
            intake=Point(intakePoint,"Ducati Intake Audio",new Vector3(0,.84f,.22f));
            wheel=Point(null,"Ducati Road Audio",new Vector3(0,.26f,-.31f));
            banks=new[]{new Band(this,exhaust,"Exhaust",8,80),new Band(this,engine,"Mechanical",3,106),new Band(this,intake,"Induction",3,110)};
            effectsLoops=new TerrainVoice[9];
            for(int i=0;i<4;i++)effectsLoops[i]=new TerrainVoice(this,wheel,RoadKeys[i],135);
            effectsLoops[4]=new TerrainVoice(this,wheel,"scrub",110);
            effectsLoops[5]=new TerrainVoice(this,engine,"wind",145);
            effectsLoops[5].s.bypassReverbZones=true;
            effectsLoops[5].s.reverbZoneMix=0;
            var chainPoint=Point(null,"Ducati Drive Chain Audio",new Vector3(-.14f,.38f,-.41f));
            effectsLoops[6]=new TerrainVoice(this,chainPoint,"chain",140,true);
            var gearboxPoint=Point(null,"Ducati Gearbox Audio",new Vector3(0,.47f,-.06f));
            gearWhine=new TerrainVoice(this,gearboxPoint,"gear_whine",132,true);
            effectsLoops[7]=new TerrainVoice(this,wheel,"brakes",115);
            effectsLoops[8]=new TerrainVoice(this,wheel,"slide",100);
            engineFx=Source(engine,"Engine transient",74,out engineFxFilter);
            chassisFx=Source(wheel,"Chassis transient",90,out chassisFxFilter);
            horn=Source(engine,"Horn",64,out hornFilter); horn.loop=true;horn.volume=0;
            Fleet.Add(this);
            native=new Ducati848FmodVoice(host,exhaust,engine);
        }

        static AudioListener CurrentListener()
        {
            if(!listener||!listener.isActiveAndEnabled||Time.unscaledTime>=listenerSearchTime)
            {
                listenerSearchTime=Time.unscaledTime+1f;
                listener=Object.FindAnyObjectByType<AudioListener>();
            }
            return listener;
        }

        void Acoustics(float dt)
        {
            float targetCutoff=22000, targetDirection=1;
            var l=CurrentListener();
            if(l)
            {
                var to=l.transform.position-exhaust.position;
                distance=to.magnitude;
                if(distance>.2f)targetDirection=Mathf.Lerp(.70f,1.0f,.5f+.5f*Vector3.Dot(-host.transform.forward,to.normalized));
                if(Time.unscaledTime>=updateAcousticAt)
                {
                    updateAcousticAt=Time.unscaledTime+.26f+(identity%91)*.001f;
                    nearRank=0;
                    for(int i=0;i<Fleet.Count;i++)
                    {
                        var other=Fleet[i]; if(other==this||other.disposed||!other.host||!other.wasRunning)continue;
                        float d=(other.host.transform.position-l.transform.position).sqrMagnitude;
                        if(d<(host.transform.position-l.transform.position).sqrMagnitude-.01f||(Mathf.Abs(d-(host.transform.position-l.transform.position).sqrMagnitude)<.01f&&other.identity<identity))nearRank++;
                    }
                    int hitCount=distance>.2f?Physics.RaycastNonAlloc(exhaust.position,to.normalized,occlusionHits,distance,~0,QueryTriggerInteraction.Ignore):0;
                    occluded=false;
                    for(int i=0;i<hitCount;i++)
                    {
                        var h=occlusionHits[i].collider;
                        if(!h||h.transform.IsChildOf(host.transform)||h.transform.IsChildOf(l.transform.root))continue;
                        occluded=true;break;
                    }
                }
                if(occluded)targetCutoff=3400;
            }else{distance=10000;nearRank=100;}
            direction=Mathf.Lerp(direction,targetDirection,1-Mathf.Exp(-9*dt));
            cutoff=Mathf.Lerp(cutoff,targetCutoff,1-Mathf.Exp(-6*dt));
            engineFxFilter.cutoffFrequency=chassisFxFilter.cutoffFrequency=hornFilter.cutoffFrequency=cutoff;
        }
        bool occluded;

        void Play(AudioSource source,string key,float gain,float pitch=1)
        {
            if(disposed||AudioListener.pause||!source||!source.isActiveAndEnabled)return;
            var clip=Clip(key); if(!clip||clip.loadState!=AudioDataLoadState.Loaded)return;
            source.pitch=pitch; source.PlayOneShot(clip,gain);
        }
        bool UseNative()
        {
            bool available=native!=null&&native.Available;
            if(available&&!usingNative)
            {
                foreach(var band in banks)band.Silence();
                engineFx.Stop();
            }
            if(!available&&usingNative)native.Suspend();
            usingNative=available;
            return available;
        }
        internal Ducati848FmodState NativeState
        {
            get
            {
                var state=native!=null?native.Snapshot():default;
                state.Enabled=usingNative&&state.Enabled;
                return state;
            }
        }
        internal void StartEngine()
        {
            phase=0;smoothedRpm=1200;powerGain=0;startedExplicitly=true;startTime=Time.time;
            bool fmod=UseNative()&&native.StartEngine();
            usingNative=fmod;
            // Keep the existing key/pump mechanical cues, not the old synthesized engine crank.
            Play(engineFx,"ignition",.4f);
            Play(engineFx,"pump",.30f);
            if(!fmod)Play(engineFx,"start",.75f);
        }
        internal void CancelStart()
        {
            startedExplicitly=false;engineFx.Stop();
            if(UseNative())native.CancelStart();
            Play(engineFx,"failed_start",.7f);
        }
        internal void StopEngine()
        {
            bool fmod=UseNative()&&native.StopEngine(wasRunning);
            usingNative=fmod;
            if(!fmod)Play(engineFx,"stop",.55f);
            wasRunning=false;powerGain=0;startedExplicitly=false;
        }
        internal void Horn(bool held){hornHeld=held;}
        internal void Stand(bool deployed)=>Play(chassisFx,deployed?"stand_down":"stand_up",.38f);
        internal void Mount()=>Play(chassisFx,"mount",.40f);
        internal void Impact(float closing,int material=0)
        {
            if(closing<.7f)return;
            string key=closing>9?"impact_heavy":material==1?"impact_metal":material==2?"impact_rubber":"impact_plastic";
            Play(chassisFx,key,Mathf.Lerp(.19f,.86f,Mathf.InverseLerp(.7f,14,closing)));
        }

        internal void Drive(float rpm,float load,float speed,float skid,bool running,float dt,
            int gear,float clutch=1f,bool airborne=false,int surface=0,float braking=0f,bool limiting=false,float burnoutRearSpeed=0f)
        {
            if(disposed||!host||AudioListener.pause||dt<=0)return;
            dt=Mathf.Min(dt,.1f);speed=Mathf.Abs(speed);load=Mathf.Clamp01(load);
            Acoustics(dt);
            bool fmod=UseNative();
            if(running&&!wasRunning&&!startedExplicitly){StartEngine();fmod=usingNative;}
            if(!running&&wasRunning){StopEngine();fmod=usingNative;}
            wasRunning=running;
            if(startedExplicitly&&Time.time-startTime>1.3f)startedExplicitly=false;
            if(!fmod&&running&&previousGear!=gear&&previousGear>0&&gear>0&&Time.time>=nextShift){
                nextShift=Time.time+.12f;shiftDip=.15f;
                Play(engineFx,gear>previousGear?"shift_up":"shift_down",.38f);
            }
            previousGear=running?gear:0;
            if(!fmod&&running&&previousClutch>.72f&&clutch<.25f)Play(engineFx,"clutch",.26f);
            previousClutch=clutch;
            if(!fmod&&running&&distance<20&&Time.time>nextShift)
            {
                if(load-previousThrottle>.38f){Play(engineFx,"rev_open",.21f);nextShift=Time.time+.15f;}
                else if(previousThrottle-load>.45f){Play(engineFx,"rev_close",.19f);nextShift=Time.time+.15f;}
            }
            previousThrottle=Mathf.MoveTowards(previousThrottle,load,dt*4);
            if(!fmod&&running&&rpm>=10770&&Time.time>=nextLimiter&&load>.6f)
            {
                Play(engineFx,"limiter",.22f);nextLimiter=Time.time+.13f;
            }
            shiftDip=Mathf.Max(0,shiftDip-dt);
            smoothedRpm=Mathf.Lerp(smoothedRpm,Mathf.Clamp(rpm,1200,10800),1-Mathf.Exp(-22*dt));
            smoothedLoad=Mathf.Lerp(smoothedLoad,load,1-Mathf.Exp(-12*dt));
            phase+=dt*smoothedRpm/120.0;
            float proximity=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(39,60,distance));
            bool full=distance<30&&nearRank<3;
            if(fmod)
            {
                usingNative=native.Drive(rpm,load,speed,gear,clutch,running,limiting,dt,direction,distance,cutoff);
                fmod=usingNative;
            }
            // Legacy engine synthesis stays as a strictly exclusive fallback;
            // independent road, aerodynamic wind, chain, horn and impact layers remain active.
            if(!fmod)
            {
            float startup=startedExplicitly?Mathf.SmoothStep(0,1,Mathf.InverseLerp(.47f,1.04f,Time.time-startTime)):1;
            powerGain=Mathf.MoveTowards(powerGain,running?startup:0,dt*3);
            float gain=powerGain*proximity*(1-2.8f*shiftDip)*(.58f+.18f*smoothedLoad);
            var exh=banks[0];var mech=banks[1];var ind=banks[2];
            exh.Begin();mech.Begin();ind.Begin();
            int a=0;
            while(a<Rpm.Length-2&&Rpm[a+1]<smoothedRpm)a++;
            float r=Mathf.InverseLerp(Rpm[a],Rpm[a+1],smoothedRpm);
            float lp=smoothedLoad*4f;
            int k=Mathf.Min(3,Mathf.FloorToInt(lp));float l=lp-k;
            // Phase-aligned linear crossfades, not equal-power for correlated signals:
            // unity sum weights avoid over-amplifying the same exact pulse.
            int first=full?a:(r>=.5f?a+1:a),last=full?a+1:first;
            for(int i=first;i<=last;i++)
            {
                float rw=full?(i==a?1-r:r):1f;
                float pitch=smoothedRpm/Rpm[i];
                if(full)
                {
                    exh.Set(ExhaustKeys[i,k],Rpm[i],gain*direction*rw*(1-l),pitch,phase);
                    exh.Set(ExhaustKeys[i,k+1],Rpm[i],gain*direction*rw*l,pitch,phase);
                    mech.Set(MechanicalKeys[i],Rpm[i],gain*.48f*rw,pitch,phase);
                    ind.Set(IntakeKeys[i],Rpm[i],gain*rw*(.06f+.56f*smoothedLoad),pitch,phase);
                }
                else exh.Set(ExhaustKeys[i,Mathf.Clamp(Mathf.RoundToInt(lp),0,4)],Rpm[i],gain*direction,pitch,phase);
            }
            exh.End(dt,phase,cutoff,full?76:145);
            mech.End(dt,phase,cutoff,104);
            ind.End(dt,phase,cutoff,107);
            }
            currentSurface=Mathf.Clamp(surface,0,3);
            float ground=airborne?0:Mathf.Sqrt(Mathf.Clamp01(speed/32f))*proximity;
            float detailed=full?1:0;
            for(int i=0;i<4;i++)
            {
                float roadGain=i==currentSurface?ground*(i==0?.23f:i==2?.27f:.32f):0;
                effectsLoops[i].Set(roadGain*detailed,.7f+.6f*Mathf.Clamp01(speed/45f),dt,cutoff);
            }
            float spinScrub=airborne?0:Mathf.InverseLerp(2f,16f,Mathf.Max(0,burnoutRearSpeed-speed))*proximity;
            effectsLoops[4].Set(Mathf.Max(ground*Mathf.Clamp01(skid),spinScrub*.86f)*.54f*detailed,.8f+.3f*Mathf.Clamp01(Mathf.Max(speed,burnoutRearSpeed)/30f),dt,cutoff);
            windMix=VehicleWind.Smooth(windMix,VehicleWind.Evaluate(speed,0,true),dt);
            effectsLoops[5].Set(windMix.Gain*proximity*detailed,windMix.Pitch,dt,Mathf.Min(cutoff,windMix.Cutoff));
            // A single approved chain foley replaces the old loop. Physical sprocket contact frequency
            // is rear-wheel revs/sec times 39 teeth. Keep rolling chain audible on overrun, but silent at rest.
            float rearRolling=Mathf.Max(speed+Mathf.Clamp01(skid)*load*3f,burnoutRearSpeed);
            float chainPitch=Mathf.Clamp(rearRolling*39f/(2*Mathf.PI*Ducati848Vehicle.RearRadius*480f),.10f,3f);
            float chainMove=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.6f,12f,rearRolling));
            float chainGain=chainMove*(.075f+.055f*smoothedLoad)*proximity*detailed;
            effectsLoops[6].Set(chainGain,chainPitch,dt,cutoff);
            // Dry oil-casing mesh resonance follows the selected gear teeth and linked shaft RPM.
            // During an open clutch, wheel-side shaft speed takes over and tooth load drops.
            float meshPitch=1,meshGain=0;
            if(running&&gear>=1&&gear<=6)
            {
                float engaged=Mathf.Clamp01(clutch);
                float shaftRpm=Mathf.Lerp(Ducati848Vehicle.RoadRpm(rearRolling,gear),smoothedRpm,engaged)/Ducati848Vehicle.Primary;
                meshPitch=Mathf.Clamp(shaftRpm*GearMeshTeeth[gear]/(60f*1050f),.10f,3f);
                float rolling=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.8f,9f,rearRolling));
                meshGain=rolling*(.075f+.075f*smoothedLoad)*(.25f+.75f*engaged)*proximity*detailed;
            }
            gearWhine.Set(meshGain,meshPitch,dt,cutoff);
            effectsLoops[7].Set(ground*Mathf.Clamp01(braking)*Mathf.Clamp01(skid+.13f)*.3f*detailed,1f,dt,cutoff);
            float tipped=Vector3.Dot(host.transform.up,Vector3.up)<.43f?1:0;
            effectsLoops[8].Set(ground*tipped*.55f*detailed,1f,dt,cutoff);
            if(hornHeld&&distance<60&&!horn.clip)horn.clip=Clip("horn");
            horn.volume=Mathf.MoveTowards(horn.volume,hornHeld?.65f*proximity:0,dt*5);
            if(horn.clip&&horn.clip.loadState==AudioDataLoadState.Loaded&&horn.volume>.001f&&!horn.isPlaying)horn.Play();
            if(!hornHeld&&horn.volume<.001f){horn.Stop();horn.clip=null;}
        }

        public void Dispose()
        {
            if(disposed)return;disposed=true;Fleet.Remove(this);
            native?.Dispose();
            for(int i=owned.Count-1;i>=0;i--)
                if(owned[i])Object.Destroy(owned[i]);
            owned.Clear();
        }
    }
}
