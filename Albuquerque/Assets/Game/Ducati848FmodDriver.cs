using System;
using UnityEngine;
#if ABQ_FMOD
using FMODUnity;
using UnityObject = UnityEngine.Object;

namespace ABQ
{
    // One FMOD Studio listener follows whichever single Unity AudioListener owns the current camera.
    // Unity's existing audio subsystem, source levels and listener are deliberately left enabled.
    [DefaultExecutionOrder(9500)]
    public sealed class Ducati848FmodDriver : MonoBehaviour
    {
        static Ducati848FmodDriver instance;
        static int users;
        static bool quitting;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetRuntime(){instance=null;users=0;quitting=false;}
        AudioListener current;
        StudioListener studioListener;
        bool ownsListener, reported, poseValid;
        Vector3 lastPosition;
        FMOD.Studio.Bus bus;
        float lastVolume=-1;
        bool? lastPause;
        float searchAt;

        internal static Ducati848FmodDriver Acquire()
        {
            if(quitting)return null;
            if(!instance)
            {
                var go=new GameObject("Ducati FMOD Context");
                DontDestroyOnLoad(go);
                instance=go.AddComponent<Ducati848FmodDriver>();
            }
            users++;
            instance.Sync();
            return instance;
        }
        internal static void Release(Ducati848FmodDriver d)
        {
            if(!d)return;
            users=Mathf.Max(0,users-1);
            if(users==0 && instance==d){instance=null;Destroy(d.gameObject);}
        }
        void RemoveOwnedListener()
        {
            if(ownsListener && studioListener)
            {
                studioListener.enabled=false; // remove native registration immediately, before adding another
                Destroy(studioListener);
            }
            ownsListener=false;studioListener=null;current=null;poseValid=false;
        }
        AudioListener FindActiveListener()
        {
            if(current&&current.isActiveAndEnabled&&Time.unscaledTime<searchAt)return current;
            searchAt=Time.unscaledTime+.25f;
            foreach(var l in UnityObject.FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude,FindObjectsSortMode.None))
                if(l&&l.isActiveAndEnabled)return l;
            return null;
        }
        internal bool Sync()
        {
            if(quitting || !this)return false;
            try
            {
                var next=FindActiveListener();
                if(next!=current || (next&&(!studioListener||!studioListener.isActiveAndEnabled)))
                {
                    RemoveOwnedListener();
                    if(next)
                    {
                        // An imported fixture or later project feature may already supply a listener.
                        // Never add a second native listener behind its back.
                        var same=next.GetComponent<StudioListener>();
                        if(!same)
                        {
                            if(StudioListener.ListenerCount>0)
                            {
                                if(!reported){reported=true;Debug.LogWarning("ABQ Ducati FMOD: another Studio listener is registered; waiting for the active camera listener.");}
                                return false;
                            }
                            studioListener=next.gameObject.AddComponent<StudioListener>();ownsListener=true;
                        }
                        else if(same.isActiveAndEnabled)studioListener=same;
                        else return false;
                        current=next;poseValid=false;
                    }
                }
                if(RuntimeManager.IsInitialized)
                {
                    if(!bus.isValid()) RuntimeManager.StudioSystem.getBus("bus:/",out bus);
                    if(bus.isValid())
                    {
                        // The FMOD bus is separate from all existing Unity AudioSources.
                        float v=Mathf.Clamp01(AudioListener.volume);
                        bool p=AudioListener.pause||!current;
                        if(Mathf.Abs(v-lastVolume)>.0005f){if(bus.setVolume(v)==FMOD.RESULT.OK)lastVolume=v;}
                        if(lastPause!=p){if(bus.setPaused(p)==FMOD.RESULT.OK)lastPause=p;}
                    }
                }
                return current&&studioListener&&studioListener.isActiveAndEnabled&&StudioListener.ListenerCount==1&&RuntimeManager.IsInitialized;
            }
            catch(Exception e)
            {
                if(!reported){reported=true;Debug.LogWarning("ABQ Ducati FMOD listener unavailable: "+e.Message);}
                return false;
            }
        }
        internal static bool BusPaused { get {return instance&&instance.bus.isValid()&&instance.bus.getPaused(out bool p)==FMOD.RESULT.OK?p:instance&&instance.lastPause==true;} }
        internal static float BusVolume { get {return instance&&instance.bus.isValid()&&instance.bus.getVolume(out float v)==FMOD.RESULT.OK?v:instance?Mathf.Max(0,instance.lastVolume):0;} }
        internal static Vector3 ListenerPosition => instance&&instance.current?instance.current.transform.position:Vector3.zero;
        void LateUpdate()
        {
            if(!Sync()||!current)return;
            var t=current.transform;
            var p=t.position;
            float dt=Time.unscaledDeltaTime;
            Vector3 velocity=poseValid&&dt>.0005f&&Vector3.Distance(p,lastPosition)<20f?
                Vector3.ClampMagnitude((p-lastPosition)/dt,70f):Vector3.zero;
            if(AudioListener.pause)velocity=Vector3.zero;
            lastPosition=p;poseValid=true;
            // Keep camera doppler correct even for the game's non-Rigidbody camera,
            // whilst StudioListener continues to handle the official single-listener registration.
            RuntimeManager.StudioSystem.setListenerAttributes(0,RuntimeUtils.To3DAttributes(t,velocity));
        }
        void OnApplicationQuit(){quitting=true;}
        void OnDestroy()
        {
            if(instance==this)instance=null;
            if(!quitting)RemoveOwnedListener();
        }
    }

#else
namespace ABQ
{
#endif
    internal struct Ducati848FmodState
    {
        internal bool Enabled,LoopPlaying,TransitionPlaying,MasterPaused,SpatialVerified;
        internal string Transition,Sample;
        internal float Rpm,Load,FinalRpm,FinalLoad,LoopGain,TransitionGain,MasterVolume,EmitterError,ListenerError;
        internal int ListenerCount,NativeInstances,ShiftEvents,LimiterEvents,StartEvents,StopEvents;
        internal int Gear,ShiftFrom,ShiftTo;
    }

    internal interface IDucatiFmodVoice : IDisposable
    {
        bool Available { get; }
        bool StartEngine();
        bool CancelStart();
        bool StopEngine(bool running);
        void Suspend();
        bool Drive(float rpm,float throttle,float speed,int gear,float clutch,bool running,bool limiting,
            float dt,float direction,float distance,float cutoff);
        Ducati848FmodState Snapshot();
    }

#if ABQ_FMOD
    internal sealed class Ducati848FmodVoice : IDucatiFmodVoice
    {
        const string Base="event:/Ducati848/";
        // Local bike trim only: the FMOD master still follows the game's master slider 1:1.
        const float EngineMixGain=.27f, EngineIdleMixGain=.115f;
        const float ShiftAccentSeconds=.155f, ShiftAccentShare=.12f;
        static readonly float[] shiftSourceRpm={3251,7809,8558,8194,7640};
        static readonly string[] starts={"Game/StartA","Game/StartB","Game/StartC"};
        static readonly string[] stops={"Game/StopA","Game/StopB"};
        static int startSequence,stopSequence;
        readonly GameObject host;
        readonly Rigidbody body;
        readonly Transform exhaust,engine;
        readonly Ducati848FmodDriver driver;
        readonly NativeVoice loop=new NativeVoice(), trans=new NativeVoice();
        FMOD.Studio.EventDescription engineDescription;
        FMOD.Studio.PARAMETER_ID rpmId,loadId;
        bool ready,broken,disposed,hadRunning;
        int previousGear,shiftFrom,shiftTo,shiftEvents,limiterEvents,startEvents,stopEvents;
        float lastRpm=1300,lastLoad=-1,loopGain,transitionAge,transitionDuration,transitionGain,transitionCancel=-1,nextLimiterTime;
        string transitionKind="",samplePath="";
        internal Ducati848FmodVoice(GameObject owner,Transform exhaustPoint,Transform enginePoint)
        {
            host=owner;body=owner.GetComponent<Rigidbody>();exhaust=exhaustPoint;engine=enginePoint;
            driver=Ducati848FmodDriver.Acquire();
        }
        sealed class NativeVoice
        {
            internal FMOD.Studio.EventInstance Instance;
            FMOD.DSP lowpass;
            FMOD.ChannelGroup group;
            internal bool Valid=>Instance.isValid();
            internal bool Playing
            {
                get
                {
                    return Valid&&Instance.getPlaybackState(out var state)==FMOD.RESULT.OK&&
                        state!=FMOD.Studio.PLAYBACK_STATE.STOPPED;
                }
            }
            internal void Update(FMOD.ATTRIBUTES_3D attr,float gain,float cutoff)
            {
                if(!Valid)return;
                Instance.set3DAttributes(attr);Instance.setVolume(Mathf.Clamp01(gain));
                // Reuses the existing vehicle's geometric occlusion raycast, but applies it inside FMOD.
                if(!lowpass.hasHandle() && cutoff<20500 &&
                    Instance.getChannelGroup(out group)==FMOD.RESULT.OK && group.hasHandle())
                {
                    if(RuntimeManager.CoreSystem.createDSPByType(FMOD.DSP_TYPE.LOWPASS_SIMPLE,out lowpass)==FMOD.RESULT.OK)
                    {
                        if(group.addDSP(0,lowpass)!=FMOD.RESULT.OK){lowpass.release();lowpass.clearHandle();}
                    }
                }
                if(lowpass.hasHandle())lowpass.setParameterFloat((int)FMOD.DSP_LOWPASS_SIMPLE.CUTOFF,Mathf.Clamp(cutoff,1000,22000));
            }
            internal void Release(bool immediate)
            {
                if(lowpass.hasHandle())
                {
                    if(group.hasHandle())group.removeDSP(lowpass);
                    lowpass.release();lowpass.clearHandle();group.clearHandle();
                }
                if(Valid)
                {
                    Instance.stop(immediate?FMOD.Studio.STOP_MODE.IMMEDIATE:FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
                    Instance.release();
                }
                Instance.clearHandle();
            }
        }
        void Fail(string reason)
        {
            if(broken)return;
            broken=true;ready=false;
            try{loop.Release(true);trans.Release(true);}catch(Exception){}
            Debug.LogWarning("ABQ Ducati FMOD fallback to preserved Unity engine audio: "+reason);
        }
        public bool Available
        {
            get
            {
                if(disposed||broken||!host||!driver)return false;
                if(!driver.Sync()){if(ready)Suspend();return false;}
                if(ready)return true;
                try
                {
                    if(RuntimeManager.AnyBankLoading())return false;
                    if(!RuntimeManager.HasBankLoaded("Ducati848"))
                    {Fail("Ducati848 bank was not loaded");return false;}
                    var system=RuntimeManager.StudioSystem;
                    if(system.getEvent(Base+"Engine",out engineDescription)!=FMOD.RESULT.OK ||
                        engineDescription.is3D(out bool is3d)!=FMOD.RESULT.OK || !is3d ||
                        engineDescription.getParameterDescriptionByName("RPM",out var p)!=FMOD.RESULT.OK ||
                        engineDescription.getParameterDescriptionByName("Load",out var q)!=FMOD.RESULT.OK)
                    {Fail("Engine event / RPM / Load / 3D metadata missing");return false;}
                    rpmId=p.id;loadId=q.id;ready=true;
                    Debug.Log("ABQ DUCATI FMOD READY bank=Ducati848 3D Engine RPM/Load verified runtime=0x"+FMOD.VERSION.number.ToString("X"));
                    return true;
                }
                catch(Exception e){Fail(e.Message);return false;}
            }
        }
        FMOD.ATTRIBUTES_3D Attributes(Transform point)
        {
            Vector3 velocity=body&&!body.isKinematic?Vector3.ClampMagnitude(body.linearVelocity,80):Vector3.zero;
            return RuntimeUtils.To3DAttributes(point?point:host.transform,velocity);
        }
        bool MakeLoop(float rpm,float load)
        {
            if(loop.Valid)return true;
            if(engineDescription.createInstance(out loop.Instance)!=FMOD.RESULT.OK)return false;
            loop.Instance.set3DAttributes(Attributes(exhaust));
            loop.Instance.setVolume(0);
            if(loop.Instance.setParameterByID(rpmId,rpm,true)!=FMOD.RESULT.OK||
               loop.Instance.setParameterByID(loadId,load,true)!=FMOD.RESULT.OK||
               loop.Instance.start()!=FMOD.RESULT.OK){loop.Release(true);return false;}
            loopGain=0;return true;
        }
        bool PlayTransition(string path,string kind,float seconds,float pitch=1)
        {
            trans.Release(true);
            if(RuntimeManager.StudioSystem.getEvent(Base+path,out var desc)!=FMOD.RESULT.OK ||
               desc.createInstance(out trans.Instance)!=FMOD.RESULT.OK)return false;
            trans.Instance.set3DAttributes(Attributes(kind=="start"?engine:exhaust));
            trans.Instance.setVolume(0);
            trans.Instance.setPitch(Mathf.Clamp(pitch,.65f,1.55f));
            if(trans.Instance.start()!=FMOD.RESULT.OK){trans.Release(true);return false;}
            transitionAge=0;transitionDuration=seconds;transitionKind=kind;
            transitionCancel=-1;samplePath=path;transitionGain=0;
            return true;
        }
        public bool StartEngine()
        {
            if(!Available)return false;
            try
            {
                loop.Release(true);loopGain=0;hadRunning=false;previousGear=0;
                var path=starts[(startSequence++&int.MaxValue)%starts.Length];
                if(!PlayTransition(path,"start",1.15f)){Fail("native start instance");return false;}
                startEvents++;return true;
            }
            catch(Exception e){Fail(e.Message);return false;}
        }
        public bool CancelStart()
        {
            if(!Available)return false;
            trans.Release(true);transitionKind="";samplePath="";transitionGain=0;return true;
        }
        public bool StopEngine(bool running)
        {
            if(!Available)return false;
            try
            {
                // Start cancellation is not an engine shutdown recording.
                if(!running&&!hadRunning){CancelStart();loop.Release(true);loopGain=0;return true;}
                hadRunning=false;previousGear=0;
                var path=stops[(stopSequence++&int.MaxValue)%stops.Length];
                if(!PlayTransition(path,"stop",path.EndsWith("A",StringComparison.Ordinal)?.96f:.82f))
                {Fail("native stop instance");return false;}
                stopEvents++;
                return true;
            }
            catch(Exception e){Fail(e.Message);return false;}
        }
        static float SignedLoad(float rpm,float throttle,float speed,int gear,float clutch)
        {
            if(throttle<.015f)return -1f;
            if(gear>0 && Mathf.Abs(speed)>.7f && clutch>.18f)
            {
                // Native MEDIUM regions are measured fractions of full-load torque.
                // Closed throttle under a coupled drivetrain is explicitly negative/coast.
                float drag=(6+12*Mathf.InverseLerp(1800,9500,rpm))/Ducati848Vehicle.Torque(rpm);
                float net=throttle-drag*(1-throttle);
                if(net<0)return Mathf.Clamp(net/Mathf.Max(.08f,drag),-1f,0f);
                return Mathf.Clamp01(net);
            }
            return Mathf.Clamp01(throttle);
        }
        void MaybeShift(int gear,float rpm)
        {
            if(previousGear>0&&gear>0&&gear>previousGear&&transitionKind!="start"&&transitionKind!="stop")
            {
                int i=Mathf.Clamp(previousGear-1,0,4);
                float ratio=rpm/shiftSourceRpm[i];
                // Use the corresponding genuine shift where its measured RPM fits; if not,
                // use the closest recorded upshift transient rather than pitching an idle recording
                // several octaves. Actual gear targets are preserved in the telemetry.
                if(ratio<.65f||ratio>1.55f)
                {
                    float best=float.PositiveInfinity;
                    for(int j=0;j<shiftSourceRpm.Length;j++)
                    {float d=Mathf.Abs(Mathf.Log(Mathf.Max(1300,rpm)/shiftSourceRpm[j]));if(d<best){best=d;i=j;}}
                    ratio=rpm/shiftSourceRpm[i];
                }
                shiftFrom=previousGear;shiftTo=gear;
                if(PlayTransition($"Game/Shift{i+1}to{i+2}","shift",ShiftAccentSeconds,ratio))shiftEvents++;
            }
            // Downshifts are represented by the real RPM/Load trajectory, rather than a false reversed upshift recording.
            previousGear=gear;
        }
        public bool Drive(float rpm,float throttle,float speed,int gear,float clutch,bool running,bool limiting,
            float dt,float direction,float distance,float cutoff)
        {
            if(!Available)return false;
            try
            {
                dt=Mathf.Clamp(dt,0,.1f);
                lastRpm=Mathf.Clamp(rpm,1300,10800);
                lastLoad=SignedLoad(lastRpm,throttle,speed,gear,clutch);
                if(trans.Valid)
                {
                    transitionAge+=dt;
                    if((transitionAge>.12f&&!trans.Playing)||transitionAge>=transitionDuration+.04f||
                        (transitionCancel>=0&&transitionAge-transitionCancel>.11f))
                    {trans.Release(true);transitionKind="";samplePath="";transitionGain=0;}
                }
                if(running)
                {
                    if(!MakeLoop(lastRpm,lastLoad)){Fail("continuous Engine start");return false;}
                    if(loop.Instance.setParameterByID(rpmId,lastRpm)!=FMOD.RESULT.OK||
                        loop.Instance.setParameterByID(loadId,lastLoad)!=FMOD.RESULT.OK){Fail("continuous Engine parameter update");return false;}
                    if(hadRunning)MaybeShift(gear,lastRpm);else previousGear=gear;
                    if(limiting && transitionKind.Length==0 && Time.unscaledTime>=nextLimiterTime)
                    {
                        if(PlayTransition("Game/LimiterPulse","limiter",.76f,lastRpm/10677f))
                        {limiterEvents++;nextLimiterTime=Time.unscaledTime+.50f;}
                    }
                    if(!limiting&&transitionKind=="limiter"&&transitionCancel<0)transitionCancel=transitionAge;
                }
                hadRunning=running;
                float mix=0;
                if(trans.Valid)
                {
                    switch(transitionKind)
                    {
                        case "start":mix=running?1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.91f,1.15f,transitionAge)):1;break;
                        case "stop":mix=Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.10f,transitionAge));break;
                        // R2 replaced up to 91% of the live exhaust for 850 ms with a recording
                        // of an entire different RPM trajectory, long after the physical shift.
                        // Let the actual RPM fall speak. Retain a brief, low-level attack from
                        // the genuine shift, then hand the last few percent back smoothly.
                        case "shift":
                            mix=ShiftAccentShare*Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.035f,transitionAge))*
                                (1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.085f,ShiftAccentSeconds,transitionAge)));
                            break;
                        default:
                            mix=.91f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.085f,transitionAge))*
                                (1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(transitionDuration-.16f,transitionDuration,transitionAge)));
                            break;
                    }
                    if(transitionCancel>=0)mix*=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(transitionCancel,transitionCancel+.10f,transitionAge));
                }
                // Unity's volume control is mirrored only on the FMOD master. Spatializer supplies
                // real distance rolloff and panning; these per-instance weights are complementary,
                // not duplicate full-volume engine layers.
                // Matched five-meter game captures put the bike +10.44 LU driving and +18.02 LU idling against both cars.
                // Keep the low-to-high-RPM gain continuous and independent of the on/off throttle state.
                float calibratedGain=Mathf.SmoothStep(EngineIdleMixGain,EngineMixGain,Mathf.InverseLerp(1300f,3600f,lastRpm));
                float baseGain=calibratedGain*Mathf.Clamp01(direction)*(.80f+.13f*Mathf.Clamp01(throttle));
                if(distance>80)baseGain=0;
                float desired=running?baseGain*(1-mix):transitionKind=="stop"?baseGain*(1-mix)*.65f:0;
                loopGain=Mathf.MoveTowards(loopGain,desired,dt*11f);
                if(trans.Valid)loopGain=Mathf.Min(loopGain,baseGain*(1-mix));
                transitionGain=baseGain*mix;
                if(loop.Valid)
                {
                    loop.Update(Attributes(exhaust),loopGain,cutoff);
                    if(!running&&loopGain<.004f)loop.Release(false);
                }
                if(trans.Valid)trans.Update(Attributes(transitionKind=="start"?engine:exhaust),transitionGain,cutoff);
                return true;
            }
            catch(Exception e){Fail(e.Message);return false;}
        }
        public void Suspend()
        {
            loop.Release(true);trans.Release(true);transitionKind="";samplePath="";loopGain=transitionGain=0;hadRunning=false;previousGear=0;
        }
        public Ducati848FmodState Snapshot()
        {
            float finalRpm=lastRpm,finalLoad=lastLoad,actualLoopGain=loopGain,actualTransGain=transitionGain,emitterError=0,listenerError=0;
            bool spatialVerified=false;
            if(trans.Valid)trans.Instance.getVolume(out actualTransGain);
            if(loop.Valid)
            {
                loop.Instance.getParameterByID(rpmId,out _,out finalRpm);
                loop.Instance.getParameterByID(loadId,out _,out finalLoad);
                loop.Instance.getVolume(out actualLoopGain);
                if(loop.Instance.get3DAttributes(out var ea)==FMOD.RESULT.OK&&RuntimeManager.StudioSystem.getListenerAttributes(0,out var la)==FMOD.RESULT.OK)
                {
                    emitterError=Vector3.Distance((exhaust?exhaust:host.transform).position,new Vector3(ea.position.x,ea.position.y,ea.position.z));
                    listenerError=Vector3.Distance(Ducati848FmodDriver.ListenerPosition,new Vector3(la.position.x,la.position.y,la.position.z));
                    spatialVerified=float.IsFinite(emitterError)&&float.IsFinite(listenerError);
                }
            }
            return new Ducati848FmodState{
                Enabled=ready&&!broken&&!disposed,LoopPlaying=loop.Playing,
                TransitionPlaying=trans.Playing,Transition=transitionKind,Sample=samplePath,
                Rpm=lastRpm,Load=lastLoad,FinalRpm=finalRpm,FinalLoad=finalLoad,LoopGain=actualLoopGain,
                TransitionGain=actualTransGain,SpatialVerified=spatialVerified,EmitterError=emitterError,ListenerError=listenerError,ListenerCount=StudioListener.ListenerCount,
                NativeInstances=(loop.Valid?1:0)+(trans.Valid?1:0),MasterPaused=Ducati848FmodDriver.BusPaused,
                MasterVolume=Ducati848FmodDriver.BusVolume,Gear=previousGear,ShiftFrom=shiftFrom,ShiftTo=shiftTo,
                ShiftEvents=shiftEvents,LimiterEvents=limiterEvents,StartEvents=startEvents,StopEvents=stopEvents
            };
        }
        public void Dispose()
        {
            if(disposed)return;disposed=true;
            try{loop.Release(true);trans.Release(true);}finally{Ducati848FmodDriver.Release(driver);}
        }
    }
#endif
}
