using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using Debug=UnityEngine.Debug;

namespace ABQ
{
    // Test only. Override the actual gameplay camera after Walk.LateUpdate and before the
    // FMOD listener samples it. All three vehicles use the same five-metre exterior view,
    // measured relative to their actual engine audio emitter, not the driver's head.
    [DefaultExecutionOrder(9000)]
    public sealed class Ducati848MixCamera : MonoBehaviour
    {
        internal Transform emitter,vehicle;
        internal float Distance {get;private set;}
        internal void PlaceNow()
        {
            if(!emitter||!vehicle)return;
            var back=Vector3.ProjectOnPlane(-vehicle.forward,Vector3.up).normalized;
            var offset=(back+.32f*Vector3.up).normalized*5f;
            transform.SetPositionAndRotation(emitter.position+offset,Quaternion.LookRotation(-offset,Vector3.up));
            Distance=Vector3.Distance(transform.position,emitter.position);
        }
        void LateUpdate()=>PlaceNow();
    }
    public sealed partial class Probe
    {
        IEnumerator DucatiMixComparison(string which)
        {
            bool motorcycle=which=="Ducati",jesse=which=="ElCamino";
            Check(motorcycle||jesse||which=="Mesa","recognised audio comparison vehicle: "+which);
            if(failed)yield break;
            var cast=GetComponent<Cast>();cast.SwitchTo(jesse);
            var bike=walker.Ducati;var car=jesse?walker.JesseCar:walker.MesaCar;
            var start=new Vector3(-2100f,0,-1800f);start.y=Street.Height(start);
            var facing=Quaternion.Euler(0,90,0);
            if(motorcycle)
            {
                Check(bike,"stock Ducati instantiated for sound comparison");if(!bike)yield break;
                bike.Park(start+Vector3.up*.015f,90);
                var p=bike.transform.position-Vector3.Cross(Vector3.up,bike.FlatForward)*.89f-bike.FlatForward*.24f;
                p.y=Street.Height(p)+.02f;walker.DucatiTestRelocate(p,Quaternion.LookRotation(bike.FlatForward));
                walker.SetOrbit(25,13,2.1f);Physics.SyncTransforms();
                yield return Hold(Vector2.zero,.45f);
                UseHatch=true;yield return null;UseHatch=false;
                yield return Hold(Vector2.zero,3.8f);
                Check(walker.DucatiRiding&&bike.Mounted&&bike.Running&&bike.NativeAudioState.Enabled,"running Ducati FMOD via actual mounting and ignition");
            }
            else
            {
                if(!jesse)
                {
                    yield return Place(-.41f,-1.23f,0);TakeKeys=true;yield return null;TakeKeys=false;
                    yield return Hold(Vector2.zero,1f);Check(walker.Keys.Owned,"Walter collected Mesa keys");walker.Keys.Pocket();
                }
                car.Root.SetPositionAndRotation(start,facing);Physics.SyncTransforms();
                var p=car.DriverThresholdWorld;yield return Place(p.x,p.z,car.Heading+90,Street.Height(p));
                walker.SetOrbit(car.Heading+90,10,2.38f);yield return Hold(Vector2.zero,.30f);
                if(car.Locked){car.TestKey=KeyCode.U;yield return null;car.TestKey=KeyCode.None;}
                car.TestKey=KeyCode.E;UseHatch=true;yield return null;UseHatch=false;car.TestKey=KeyCode.None;
                yield return Hold(Vector2.zero,3.6f);
                Check(car.Seated&&car.Running&&walker.Car==car&&!car.Inside,"running "+which+" via actual boarding/ignition, exterior mix");
            }
            if(failed)yield break;
            var cam=walker.view.gameObject.AddComponent<Ducati848MixCamera>();
            cam.emitter=motorcycle?bike.FindNode("ExhaustAudio"):car.Root;
            cam.vehicle=motorcycle?bike.transform:car.Root;
            Check(cam.emitter&&cam.vehicle,"actual sound emitter present");if(failed){Destroy(cam);yield break;}
            cam.PlaceNow();
            AudioSource whine=null,chain=null;int whineCount=0,chainCount=0;
            if(motorcycle)
            {
                foreach(var src in bike.GetComponentsInChildren<AudioSource>(true))
                {
                    if(src.gameObject.name=="gear_whine"){whine=src;whineCount++;}
                    if(src.gameObject.name=="chain"){chain=src;chainCount++;}
                }
                Check(whineCount==1&&chainCount==1&&whine&&chain,"exactly one independent gearbox source and one replacement chain source");
                Check(whine&&chain&&whine.loop&&chain.loop&&whine.spatialBlend==1&&chain.spatialBlend==1&&whine.bypassReverbZones&&chain.bypassReverbZones&&whine.reverbZoneMix==0&&chain.reverbZoneMix==0,"two dry spatial mechanical layers, no reverb");
                if(failed){Destroy(cam);yield break;}
            }
            var data=new StringBuilder("utc_ticks,real_s,from_marker_s,phase,speed_mps,rpm,gear,throttle,listener_m,master,loop_gain,transition_gain,kind,sample,shift_count,gear_whine_gain,gear_whine_pitch,gear_whine_active,chain_gain,chain_pitch,chain_active\n");
            bool idleAudible=false,movingWhine=false,movingChain=false,coastWhine=false,coastChain=false,approvedLengths=true;
            float maxWhine=0,maxChain=0,loWhine=99,loChain=99,hiWhine=0,hiChain=0;
            bool active(AudioSource src)=>src&&src.isPlaying&&src.volume>.001f&&src.clip;
            double marker=0;string phase="pre";float throttle=0;
            var startFlag=Path.Combine(folder,"MixCaptureStart.txt");
            var clock=new Stopwatch();double now()=>Time.realtimeSinceStartupAsDouble;
            float speed()=>motorcycle?bike.Speed:car.Speed;
            int shiftBase=motorcycle?bike.NativeAudioState.ShiftEvents:0;
            void command(float input)
            {
                throttle=input;
                if(motorcycle)walker.DucatiProbeControl=new Ducati848Vehicle.Controls{Throttle=input};
                else InputVector=new Vector2(0,input);
            }
            void row()
            {
                var t=now();var native=motorcycle?bike.NativeAudioState:default;
                bool wa=active(whine),ca=active(chain);
                float wg=whine?whine.volume:0,wp=whine?whine.pitch:0,cg=chain?chain.volume:0,cp=chain?chain.pitch:0;
                if(motorcycle)
                {
                    if(phase=="idle")idleAudible|=wa||ca;
                    if(wa){maxWhine=Mathf.Max(maxWhine,wg);approvedLengths&=whine.clip.name=="gear_whine"&&Mathf.Abs(whine.clip.length-8)<.001f;}
                    if(ca){maxChain=Mathf.Max(maxChain,cg);approvedLengths&=chain.clip.name=="chain"&&Mathf.Abs(chain.clip.length-8)<.001f;}
                    if(phase=="accel"&&speed()>7)
                    {
                        if(wa){movingWhine=true;loWhine=Mathf.Min(loWhine,wp);hiWhine=Mathf.Max(hiWhine,wp);}
                        if(ca){movingChain=true;loChain=Mathf.Min(loChain,cp);hiChain=Mathf.Max(hiChain,cp);}
                    }
                    if(phase=="coast"&&speed()>7){coastWhine|=wa;coastChain|=ca;}
                }
                data.Append(FormattableString.Invariant($"{DateTime.UtcNow.Ticks},{t:F6},{t-marker:F6},{phase},{speed():F4},{(motorcycle?bike.Rpm:car.Rpm):F1},{(motorcycle?bike.Gear.ToString():car.Gear)},{throttle:F3},{cam.Distance:F4},{AudioListener.volume:F3},{native.LoopGain:F4},{native.TransitionGain:F4},{native.Transition},{native.Sample},{native.ShiftEvents},{wg:F4},{wp:F4},{wa},{cg:F4},{cp:F4},{ca}\n"));
            }
            try
            {
                string ready=Path.Combine(folder,"MixReady.txt");
                File.WriteAllText(ready,which+" ready "+DateTime.UtcNow.ToString("O",CultureInfo.InvariantCulture));
                Debug.Log("ABQ MIX READY "+which);
                double limit=now()+75;
                while(!File.Exists(startFlag)&&now()<limit)yield return null;
                Check(File.Exists(startFlag),"process recording started before comparison");if(failed)yield break;
                marker=now();clock.Start();phase="idle";command(0);
                while(now()-marker<3.2){row();yield return null;}
                phase="accel";command(1);double at=now();
                float peak=0;var gears=new HashSet<string>();
                // The same early 11-20m/s full-load band is comparable for all vehicles.
                // Ducati continues through real upshifts and their complete recoveries.
                while(now()-at<25 && speed()<(motorcycle?46f:30f))
                {
                    row();peak=Mathf.Max(peak,speed());gears.Add(motorcycle?bike.Gear.ToString():car.Gear);yield return null;
                }
                row();Check(peak>=20f&&gears.Count>=1,which+" same road real acceleration peak "+peak.ToString("F2"));
                if(motorcycle)Check(bike.NativeAudioState.ShiftEvents>shiftBase&&!bike.Fallen,
                    "real native shift in comparative drive "+(bike.NativeAudioState.ShiftEvents-shiftBase));
                phase="coast";command(0);at=now();
                while(now()-at<2.8){row();yield return null;}
                phase="brake";if(motorcycle)walker.DucatiProbeControl=new Ducati848Vehicle.Controls{Brake=1,RearBrake=1};
                else car.TestBrake=true;
                at=now();
                while(now()-at<14 && Mathf.Abs(speed())>.4f){row();yield return null;}
                Check(Mathf.Abs(speed())<=.6f,"braked after sound comparison");Check(Mathf.Abs(cam.Distance-5)<.01f,"same verified exterior 5m listener");
                if(motorcycle)
                {
                    phase="settle";at=now();while(now()-at<.35){row();yield return null;}
                    Check(!idleAudible&&!active(whine)&&!active(chain),"gearbox and chain silent stationary before and after the drive");
                    Check(movingWhine&&movingChain&&coastWhine&&coastChain&&approvedLengths,"both exact approved 8-second loops actually played under power and coast");
                    Check(maxWhine>.03f&&maxWhine<=.151f&&maxChain>.03f&&maxChain<=.131f,"quiet separately bounded gearbox/chain gains");
                    Check(hiWhine-loWhine>.2f&&hiChain-loChain>.2f,"both mechanical pitches respond to real drivetrain and wheel speed");
                }
                phase="end";row();File.WriteAllText(Path.Combine(folder,"MixFrames.csv"),data.ToString());
                Debug.Log("ABQ MIX RECORDED "+which+" elapsed="+(now()-marker).ToString("F2"));
                while(clock.Elapsed.TotalSeconds<46)yield return null;
            }
            finally
            {
                InputVector=Vector2.zero;UseHatch=TakeKeys=false;if(car!=null)car.TestBrake=false;
                walker.DucatiProbeControl=default;Destroy(cam);
                File.WriteAllText(Path.Combine(folder,"MixFrames.csv"),data.ToString());
            }
        }
    }
}