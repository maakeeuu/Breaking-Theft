using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using UnityEngine;
using Object=UnityEngine.Object;

namespace ABQ
{
    // QA only: attached from Ducati848Probe, never installed in normal vehicle prefabs.
    // Observes real sources after vehicle visual/audio update. Listener sample capture is
    // best effort on the actual Unity audio thread; does not inject/change mixed audio.
    [DefaultExecutionOrder(10000)]
    public sealed class Ducati848AudioWitness : MonoBehaviour
    {
        Ducati848Vehicle bike;
        AudioSource[] sources;
        AudioSource engineFx;
        AudioListener originalListener,isolatedListener;
        string folder,phase="none";
        readonly StringBuilder rows=new StringBuilder("phase,game_time,wall_time,rpm,speed_mps,gear,running,cranking,stand,exh_voices,max_volume,high_load_gain,coast_gain,fx_playing,listener_peak,captured_samples,clips\n");
        readonly StringBuilder fmodRows=new StringBuilder("phase,wall_time,rpm,speed,gear,backend,loop,transition,kind,sample,rpm_target,rpm_final,load_target,load_final,loop_gain,transition_gain,native_instances,native_listeners,legacy_engine_voices,master_paused,master_volume,start_events,stop_events,shift_events,limiter_events,shift_from,shift_to,spatial_verified,emitter_error_m,listener_error_m\n");
        bool nativeSeen,duplicateLegacy,invalidNativeListener,recordedSeen,recordedShift;
        int nativeMaxInstances,nativeShiftCount;
        bool nativeSpatial;
        float nativeEmitterError,nativeListenerError;
        readonly float[] block=new float[1024];
        float[] recording;
        int rate, recordedFrames, callbackBlocks, captureChannels;
        volatile bool captureEnabled;
        bool listenerBound,ended,seenStartup,seenIdle,seenAccel,seenCoast,seenParked,seenShift,seenGearChange;
        float idleRpm,accelRpm,peakMeasured,activeExhaustMax,shiftDeadline=-1;
        float nextRead;
        int previousGear, observed, activeVoiceMax;
        float maxListenerSample;
        float previousRpm;
        int shiftEvents;

        internal static Ducati848AudioWitness Begin(Ducati848Vehicle bike,string folder)
        {
            if(!bike)return null;
            AudioListener listener=null;
            foreach(var candidate in Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude,FindObjectsSortMode.None))
                if(candidate&&candidate.isActiveAndEnabled){listener=candidate;break;}
            // Shoulder camera also owns one or more AudioSources. Putting a custom
            // audio filter directly on that object causes Unity to bind the filter
            // to both a source and listener; keep its single QA listener isolated.
            var host=new GameObject("Ducati QA isolated audio listener");
            host.transform.SetParent(listener?listener.transform:bike.transform,false);
            AudioListener isolated=null;
            if(listener)
            {
                listener.enabled=false;
                isolated=host.AddComponent<AudioListener>();
                isolated.velocityUpdateMode=listener.velocityUpdateMode;
            }
            var witness=host.AddComponent<Ducati848AudioWitness>();
            witness.originalListener=listener;witness.isolatedListener=isolated;
            witness.bike=bike;witness.folder=folder;
            witness.sources=bike.GetComponentsInChildren<AudioSource>(true);
            foreach(var s in witness.sources)if(s&&s.gameObject.name=="Engine transient")witness.engineFx=s;
            witness.listenerBound=isolated&&isolated.isActiveAndEnabled;
            witness.rate=AudioSettings.outputSampleRate;
            if(witness.listenerBound&&witness.rate>=8000&&witness.rate<=192000)
                witness.recording=new float[Mathf.Min(witness.rate*180,16000000)];
            witness.previousGear=bike.Gear;
            witness.previousRpm=bike.Rpm;
            return witness;
        }

        internal void Mark(string value)
        {
            if(ended)return;
            phase=value??"none";
            captureEnabled=recording!=null&&phase!="none";
            nextRead=0;
            Sample(true);
        }

        void LateUpdate()
        {
            if(!ended&&bike)Sample(false);
        }

        // Unity audio thread only. Do not call Unity APIs or allocate here.
        void OnAudioFilterRead(float[] data,int channels)
        {
            if(!captureEnabled||recording==null||channels<1||data==null)return;
            captureChannels=channels;
            int at=Volatile.Read(ref recordedFrames);
            int n=Math.Min(data.Length/channels,recording.Length-at);
            if(n<=0)return;
            for(int i=0;i<n;i++)
            {
                float sum=0;
                for(int ch=0;ch<channels;ch++)sum+=data[i*channels+ch];
                recording[at+i]=sum/channels;
            }
            Volatile.Write(ref recordedFrames,at+n);
            Interlocked.Increment(ref callbackBlocks);
        }

        void Sample(bool forceRow)
        {
            if(!bike||sources==null)return;
            observed++;
            float rpm=bike.Rpm,speed=Mathf.Abs(bike.Speed);
            int gear=bike.Gear,voices=0,allLoops=0,legacyEngineVoices=0;
            float maxVol=0,wotGain=0,coastGain=0;
            bool validPitch=false;
            bool fx=engineFx&&engineFx.isPlaying;
            bool row=forceRow||Time.unscaledTime>=nextRead;
            StringBuilder clips=row?new StringBuilder(160):null;
            for(int i=0;i<sources.Length;i++)
            {
                var s=sources[i];if(!s||!s.isPlaying||s.volume<.0005f)continue;
                if(s.loop)allLoops++;
                if(!s.clip)continue;
                var name=s.clip.name;
                if(name.StartsWith("exh_",StringComparison.Ordinal)||name.StartsWith("mech_",StringComparison.Ordinal)||name.StartsWith("intake_",StringComparison.Ordinal))legacyEngineVoices++;
                if(name.StartsWith("Shift",StringComparison.Ordinal)){recordedShift=fx=true;continue;}
                bool idle=name=="Ducati_Idle_Free";
                if(!idle && !name.StartsWith("Ducati_",StringComparison.Ordinal))continue;
                recordedSeen=true;
                voices++;maxVol=Mathf.Max(maxVol,s.volume);
                int anchor=1300;
                if(idle || name.EndsWith("_COAST",StringComparison.Ordinal))coastGain+=s.volume;
                if(name.EndsWith("_WOT",StringComparison.Ordinal))wotGain+=s.volume;
                if((idle || name.Length>=12 && int.TryParse(name.AsSpan(7,5),out anchor)) &&
                    Mathf.Abs(s.pitch*anchor-rpm)<Mathf.Max(350,rpm*.18f))validPitch=true;
                if(row)clips.Append(name).Append(':').Append(s.volume.ToString("F3",CultureInfo.InvariantCulture)).Append('@').Append(s.pitch.ToString("F3",CultureInfo.InvariantCulture)).Append(';');
            }
            duplicateLegacy|=legacyEngineVoices>0;
            var native=bike.NativeAudioState;
            if(native.Enabled)
            {
                nativeSeen=true;
                duplicateLegacy|=legacyEngineVoices>0 || recordedSeen;
                invalidNativeListener|=native.ListenerCount!=1;
                nativeMaxInstances=Mathf.Max(nativeMaxInstances,native.NativeInstances);
                nativeShiftCount=Mathf.Max(nativeShiftCount,native.ShiftEvents);
                if(native.LoopPlaying&&native.SpatialVerified)
                {
                    nativeSpatial=true;
                    nativeEmitterError=Mathf.Max(nativeEmitterError,native.EmitterError);
                    nativeListenerError=Mathf.Max(nativeListenerError,native.ListenerError);
                }
                voices=native.LoopPlaying?1:0;maxVol=native.LoopGain;
                wotGain=native.LoopPlaying&&native.FinalLoad>.25f?native.LoopGain:0;
                coastGain=native.LoopPlaying&&native.FinalLoad<-.1f?native.LoopGain:0;
                validPitch=native.LoopPlaying&&Mathf.Abs(native.Rpm-rpm)<100&&Mathf.Abs(native.FinalRpm-rpm)<Mathf.Max(450,rpm*.28f);
                fx=native.TransitionPlaying;
                if(row)clips.Append("FMOD:").Append(native.Sample).Append('@').Append(native.FinalRpm.ToString("F1",CultureInfo.InvariantCulture));
            }
            activeVoiceMax=Mathf.Max(activeVoiceMax,voices);
            activeExhaustMax=Mathf.Max(activeExhaustMax,maxVol);
            if(phase=="startup"&&bike.Cranking&&fx&&(!native.Enabled||native.Transition=="start"))seenStartup=true;
            if(phase=="idle"&&bike.Running&&speed<.75f&&voices>0&&coastGain>.005f&&validPitch)
            {
                seenIdle=true;idleRpm=Mathf.Max(idleRpm,rpm);
            }
            if(phase=="accel"&&bike.Running&&speed>1&&voices>0&&wotGain>.01f&&validPitch)
            {
                accelRpm=Mathf.Max(accelRpm,rpm);
                if(rpm>2300)seenAccel=true;
            }
            if(phase=="coast"&&bike.Running&&speed>.7f&&voices>0&&coastGain>.01f&&validPitch)
                seenCoast=true;
            if(phase=="parked"&&!bike.Running&&!bike.Cranking&&bike.StandDown&&allLoops==0&&(!native.Enabled||!native.LoopPlaying))
                seenParked=true;
            if(bike.Running&&previousGear>0&&gear>0&&previousGear!=gear)
            {
                seenGearChange=true;shiftDeadline=Time.unscaledTime+.26f;shiftEvents++;
            }
            if(Time.unscaledTime<=shiftDeadline&&fx&&(!native.Enabled||native.Transition=="shift"))seenShift=true;
            previousGear=gear;previousRpm=rpm;
            if(!row)return;
            nextRead=Time.unscaledTime+.08f;
            float localPeak=0;
            if(listenerBound)
            {
                try
                {
                    AudioListener.GetOutputData(block,0);
                    for(int i=0;i<block.Length;i++)localPeak=Mathf.Max(localPeak,Mathf.Abs(block[i]));
                    maxListenerSample=Mathf.Max(maxListenerSample,localPeak);
                }
                catch(Exception){/* audio driver may not expose listener samples in headless mode */}
            }
            rows.Append(FormattableString.Invariant($"{phase},{Time.time:F4},{Time.realtimeSinceStartup:F4},{rpm:F1},{speed:F3},{gear},{bike.Running},{bike.Cranking},{bike.StandDown},{voices},{maxVol:F4},{wotGain:F4},{coastGain:F4},{fx},{localPeak:F5},{Volatile.Read(ref recordedFrames)},"));
            rows.Append(clips).Append('\n');
            fmodRows.Append(FormattableString.Invariant($"{phase},{Time.realtimeSinceStartup:F4},{rpm:F1},{speed:F3},{gear},{native.Enabled},{native.LoopPlaying},{native.TransitionPlaying},{native.Transition},{native.Sample},{native.Rpm:F1},{native.FinalRpm:F1},{native.Load:F4},{native.FinalLoad:F4},{native.LoopGain:F4},{native.TransitionGain:F4},{native.NativeInstances},{native.ListenerCount},{legacyEngineVoices},{native.MasterPaused},{native.MasterVolume:F3},{native.StartEvents},{native.StopEvents},{native.ShiftEvents},{native.LimiterEvents},{native.ShiftFrom},{native.ShiftTo},{native.SpatialVerified},{native.EmitterError:F3},{native.ListenerError:F3}\n"));
        }

        internal void End(Action<bool,string> check)
        {
            if(ended)return;
            Sample(true);ended=true;captureEnabled=false;
            // Do not mistake a source-state pass for a perceptual/recorded-audio pass.
            check(seenStartup,"Ducati actual cranking startup one-shot source played");
            check(seenIdle,"Ducati actual idle RPM/low-load exhaust sources active");
            check(seenAccel&&accelRpm>Mathf.Max(2300,idleRpm+700),
                "Ducati actual full-throttle exhaust bank advances RPM/load: idle "+idleRpm.ToString("F0")+" accel "+accelRpm.ToString("F0"));
            check(seenCoast,"Ducati actual closed/low-throttle exhaust bank under deceleration");
            check(seenGearChange&&seenShift,"Ducati actual gear transition engine transient observed; changes="+shiftEvents);
            check(seenParked,"Ducati parking stops every vehicle loop");
#if ABQ_FMOD
            check(nativeSeen&&!duplicateLegacy,"Ducati FMOD native backend active, no synthetic exhaust/mechanical/intake overlap");
            check(nativeSeen&&!invalidNativeListener&&nativeMaxInstances<=2,"Ducati FMOD one native listener and at most two owned engine/transition instances, max="+nativeMaxInstances);
            check(nativeSpatial&&nativeEmitterError<8&&nativeListenerError<8,
                "Ducati FMOD actual native 3D attributes follow exhaust/camera: max emitter="+nativeEmitterError.ToString("F2")+"m listener="+nativeListenerError.ToString("F2")+"m");
            check(nativeSeen&&nativeShiftCount>0,"Ducati FMOD genuine recorded upshift instance(s) activated: "+nativeShiftCount);
#else
            check(recordedSeen&&!nativeSeen&&!duplicateLegacy,"R6 Unity engine without overlapping synthetic or native engine");
            check(recordedShift,"R6 recorded upshift transient observed");
#endif
            check(activeVoiceMax<=8&&activeExhaustMax>.005f&&observed>0,
                "Ducati exhaust voice budget and nonzero source envelope peak="+activeExhaustMax.ToString("F3")+" max voices="+activeVoiceMax);
            try
            {
                Directory.CreateDirectory(folder);
                File.WriteAllText(Path.Combine(folder,"DucatiAudioSourceTelemetry.csv"),rows.ToString(),new UTF8Encoding(false));
                File.WriteAllText(Path.Combine(folder,"DucatiFmodNativeTelemetry.csv"),fmodRows.ToString(),new UTF8Encoding(false));
                int frames=Volatile.Read(ref recordedFrames);
                float peak=0;double sum=0;int clipped=0;
                if(recording!=null&&frames>0)
                {
                    frames=Math.Min(frames,recording.Length);
                    for(int i=0;i<frames;i++){var x=recording[i];peak=Mathf.Max(peak,Mathf.Abs(x));sum+=(double)x*x;if(Mathf.Abs(x)>.999f)clipped++;}
                    if(peak>.0001f)
                    {
                        using(var w=new BinaryWriter(File.Create(Path.Combine(folder,"DucatiActualListenerMix.wav"))))
                        {
                            w.Write(Encoding.ASCII.GetBytes("RIFF"));w.Write(36+frames*2);
                            w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));w.Write(16);w.Write((short)1);w.Write((short)1);
                            w.Write(rate);w.Write(rate*2);w.Write((short)2);w.Write((short)16);
                            w.Write(Encoding.ASCII.GetBytes("data"));w.Write(frames*2);
                            for(int i=0;i<frames;i++)w.Write((short)Mathf.RoundToInt(Mathf.Clamp(recording[i],-1,1)*32767f));
                        }
                    }
                }
                float rms=frames>0?(float)Math.Sqrt(sum/frames):0;
                Debug.Log(FormattableString.Invariant(
                    $"ABQ DUCATI AUDIO actual listener attached={listenerBound} callback_blocks={callbackBlocks} frames={frames} channels={captureChannels} rate={rate} seconds={(rate>0?frames/(float)rate:0):F3} waveform_peak={peak:F6} rms={rms:F6} clipped={clipped} snapshots_peak={maxListenerSample:F6} source_frames={observed}. Unity ListenerMix contains Unity audio only, excluding native FMOD output; separate per-process loopback required for FMOD audition."));
                if(frames==0||peak<=.0001f)Debug.LogWarning("ABQ DUCATI AUDIO no usable continuous listener waveform (driver/filter unavailable); source states checked separately. Do not claim audible recording test.");
            }
            catch(Exception e){Debug.LogWarning("ABQ DUCATI AUDIO QA evidence write error: "+e.Message);}
            RestoreListener();
            Destroy(gameObject);
        }
        void RestoreListener()
        {
            captureEnabled=false;
            if(isolatedListener)isolatedListener.enabled=false;
            if(originalListener)originalListener.enabled=true;
            originalListener=null;
        }
        void OnDestroy(){RestoreListener();}
    }
}
