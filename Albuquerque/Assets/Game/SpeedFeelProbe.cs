using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace ABQ
{
    public sealed partial class Probe
    {
        IEnumerator SpeedFeelTest(string which)
        {
            bool burnout=which=="Burnout"||which=="BurnoutStock";
            bool motorcycle=which=="Ducati"||which=="Turbo"||burnout;
            bool turbo=which=="Turbo"||which=="Burnout", jesse=which=="ElCamino", rvMode=which=="RV";
            Check(motorcycle||jesse||rvMode||which=="Mesa","valid speed test vehicle "+which);
            if(failed)yield break;
            var cast=GetComponent<Cast>();cast.SwitchTo(jesse);
            var bike=walker.Ducati;var car=jesse?walker.JesseCar:walker.MesaCar;
            var rv=walker.Rv;var cam=walker.view;var settings=walker.menu;
            settings.ProbeSetSpeedBlur(100);
            var start=new Vector3(-2100f,0,-1800f);start.y=Street.Height(start);
            var facing=Quaternion.Euler(0,90,0);
            Transform root=null;
            if(motorcycle)
            {
                Check(bike,"Ducati prefab exists");if(!bike)yield break;
                bike.Park(start+Vector3.up*.015f,90);
                Check(!bike.TurboInstalled&&Mathf.Abs(bike.TurboBoost)<.001f&&Mathf.Abs(bike.TurboTorqueMultiplier-1)<.001f,"factory Ducati starts without turbo or torque bonus");
                if(turbo)
                {
                    bool levels=bike.Tune(ServicePart.Engine,2)&&bike.EngineLevel==2&&bike.Tune(ServicePart.Engine,0)
                        &&bike.Tune(ServicePart.Tires,2)&&bike.BrakeLevel==2&&bike.Tune(ServicePart.Tires,0)
                        &&bike.Tune(ServicePart.Body,2)&&bike.SuspensionLevel==2&&bike.Tune(ServicePart.Body,0);
                    Check(levels,"Ducati existing workshop engine/brakes/suspension levels can be applied and removed");

                }
                root=bike.transform;
                var p=bike.transform.position-Vector3.Cross(Vector3.up,bike.FlatForward)*.89f-bike.FlatForward*.24f;
                p.y=Street.Height(p)+.02f;walker.DucatiTestRelocate(p,Quaternion.LookRotation(bike.FlatForward));
                walker.SetOrbit(25,13,2.1f);Physics.SyncTransforms();
                if(turbo)
                {
                    Check(settings.OpenDucatiWorkshopForProbe(),"actual workshop selects nearby Ducati and turbo tuning row");
                    if(!failed)
                    {
                        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-abqVisibleWorkshop")>=0)yield return Snap("Ducati_Turbo_Workshop_Stock");
                        Check(settings.ToggleDucatiTurboForProbe()&&bike.TurboInstalled,"single turbo toggle installs from actual menu row");
                        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-abqVisibleWorkshop")>=0)yield return Snap("Ducati_Turbo_Workshop_Installed");
                    }
                    settings.CloseDucatiWorkshopForProbe();
                    if(failed)yield break;
                }
                yield return Hold(Vector2.zero,.45f);
                UseHatch=true;yield return null;UseHatch=false;
                yield return Hold(Vector2.zero,3.8f);
                Check(walker.DucatiRiding&&bike.Mounted&&bike.Running,"Ducati boards and starts via actual E interaction");
            }
            else if(rvMode)
            {
                Check(rv!=null,"RV available for actual gameplay");if(rv==null)yield break;
                root=rv.Root;root.SetPositionAndRotation(start,facing);Physics.SyncTransforms();
                var p=rv.Entrance;p.y=Street.Height(p)+.02f;
                yield return Place(p.x,p.z,root.eulerAngles.y-90,p.y);
                yield return Hold(Vector2.zero,.35f);
                rv.TestUse=true;yield return null;
                yield return Hold(Vector2.zero,1.8f);
                Check(rv.Inside&&!rv.Driving&&rv.ByDoor,"enter RV aisle using actual E");
                if(failed)yield break;
                rv.Face(0);
                float elapsed=0;
                while(elapsed<12&&Vector3.ProjectOnPlane(rv.SeatSpot-transform.position,Vector3.up).magnitude>.12f)
                {
                    Vector3 delta=rv.SeatSpot-transform.position;
                    rv.TestMove=Vector2.ClampMagnitude(new Vector2(Vector3.Dot(delta,root.right),Vector3.Dot(delta,root.forward))*2.1f,1);
                    yield return null;elapsed+=Step;
                }
                rv.TestMove=Vector2.zero;yield return Hold(Vector2.zero,.35f);
                Check(rv.BySeat&&!rv.ByDoor,"walk to RV steering wheel");
                if(failed)yield break;
                rv.TestUse=true;yield return null;yield return Hold(Vector2.zero,2.4f);
                Check(rv.Driving&&rv.Drive.Running,"actual RV ignition and seated driver");
            }
            else
            {
                if(!jesse)
                {
                    yield return Place(-.41f,-1.23f,0);TakeKeys=true;yield return null;TakeKeys=false;
                    yield return Hold(Vector2.zero,1f);Check(walker.Keys.Owned,"Walter collects Mesa keys");walker.Keys.Pocket();
                }
                root=car.Root;root.SetPositionAndRotation(start,facing);Physics.SyncTransforms();
                var p=car.DriverThresholdWorld;yield return Place(p.x,p.z,car.Heading+90,Street.Height(p));
                walker.SetOrbit(car.Heading+90,10,2.38f);yield return Hold(Vector2.zero,.30f);
                if(car.Locked){car.TestKey=KeyCode.U;yield return null;car.TestKey=KeyCode.None;}
                car.TestKey=KeyCode.E;UseHatch=true;yield return null;UseHatch=false;car.TestKey=KeyCode.None;
                yield return Hold(Vector2.zero,3.6f);
                Check(car.Seated&&car.Running&&walker.Car==car&&!car.Inside,"actual "+which+" boarding and exterior camera");
            }
            if(failed)yield break;
            if(burnout){yield return BurnoutWitness(bike,turbo);yield break;}
            float speed()=>Mathf.Abs(motorcycle?bike.Speed:rvMode?rv.Drive.Speed:car.Speed);
            float rpm()=>motorcycle?bike.Rpm:rvMode?rv.Drive.Rpm:car.Rpm;
            float distance()=>Vector3.Distance(cam.transform.position,root.position);
            VehicleCameraSpring cameraState()=>motorcycle?walker.DucatiSpeedCameraState:rvMode?rv.Drive.SpeedCameraState:car.SpeedCameraState;
            var wind=root.GetComponentsInChildren<AudioSource>(true).FirstOrDefault(s=>s.gameObject.name=="wind"||s.gameObject.name=="Vehicle Aerodynamic Wind");
            Check(wind!=null,"vehicle aerodynamic source exists");
            AudioSource flutterSource=null;
            bool expectRecording=turbo&&Array.IndexOf(Environment.GetCommandLineArgs(),"-abqSpeedAudio")>=0;
            if(expectRecording)
            {
                flutterSource=root.GetComponentsInChildren<AudioSource>(true).FirstOrDefault(src=>src.gameObject.name=="Compressor pressure flutter");
                var original=Resources.Load<AudioClip>("DucatiTurboFlutter");var alternate=Resources.Load<AudioClip>("DucatiTurboFlutter02");
                Check(flutterSource&&original&&alternate&&flutterSource.clip==original&&Mathf.Abs(original.length-1.90f)<.005f&&Mathf.Abs(alternate.length-1.08f)<.005f,"actual installed turbo uses both approved recorded user clips, not synthesized fallback");
            }
            var log=new StringBuilder("time,phase,speed_mps,rpm,fov,camera_distance,camera_local_x,camera_local_y,camera_local_z,wind_gain,wind_pitch,turbo_boost,turbo_torque,whistle,flutter_count,pace,spring_lag,vertical,pitch,blur_strength,blur_frames,lean,front_ground,rear_ground,flutter_playing,physics_time,drive_requested_n,drive_capped_n,anti_wheelie,headroom,rear_limit_n,rear_drive_n\n");
            double begin=Time.realtimeSinceStartupAsDouble;
            float idleFov=cam.fieldOfView,idleDistance=distance(),maxFov=idleFov,maxDistance=idleDistance,maxWind=0,maxSpeed=0,maxBoost=0,maxTorque=1,maxWhistle=0;
            bool heardWind=false;
            int flutterBase=turbo?bike.TurboFlutterCount:0;
            float firstBoost=-1,firstThrottleTime=0,peakLag=0,brakeLag=0,peakVertical=0,maxBlur=0,maxHeadroom=0;
            bool liftFlutterPlaying=false;
            int initialBlurFrames=settings.SpeedBlurRenderedFrames;
            void Row(string phase)
            {
                var t=Time.realtimeSinceStartupAsDouble-begin;
                var xyz=root.InverseTransformPoint(cam.transform.position);
                var spring=cameraState();
                if(phase=="accel"){peakLag=Mathf.Max(peakLag,spring.Lag);maxBlur=Mathf.Max(maxBlur,settings.SpeedBlurStrength);}
                if(phase=="brake")brakeLag=Mathf.Min(brakeLag,spring.Lag);
                if(turbo&&phase=="lift")liftFlutterPlaying|=bike.TurboFlutterPlaying;
                peakVertical=Mathf.Max(peakVertical,Mathf.Abs(spring.Vertical));
                log.Append(FormattableString.Invariant($"{t:F5},{phase},{speed():F3},{rpm():F1},{cam.fieldOfView:F3},{distance():F4},{xyz.x:F4},{xyz.y:F4},{xyz.z:F4},{(wind?wind.volume:0):F5},{(wind?wind.pitch:0):F4},{(motorcycle?bike.TurboBoost:0):F4},{(motorcycle?bike.TurboTorqueMultiplier:1):F4},{(motorcycle?bike.TurboWhistle:0):F5},{(motorcycle?bike.TurboFlutterCount:0)},{spring.Pace:F4},{spring.Lag:F4},{spring.Vertical:F5},{spring.Pitch:F4},{settings.SpeedBlurStrength:F6},{settings.SpeedBlurRenderedFrames},{(motorcycle?bike.Lean:0):F3},{(motorcycle&&bike.FrontGround)},{(motorcycle&&bike.RearGround)},{(motorcycle&&bike.TurboFlutterPlaying)},{Time.fixedTime:F4},{(motorcycle?bike.EngineDriveRequested:0):F2},{(motorcycle?bike.EngineDriveCapped:0):F2},{(motorcycle?bike.AntiWheelieFactor:0):F4},{(motorcycle?bike.TurboDriveHeadroom:0):F4},{(motorcycle?bike.RearTyreLimit:0):F2},{(motorcycle?bike.RearDriveForce:0):F2}\n"));
                if(phase=="accel")
                {
                    maxFov=Mathf.Max(maxFov,cam.fieldOfView);maxDistance=Mathf.Max(maxDistance,distance());maxWind=Mathf.Max(maxWind,wind?wind.volume:0);maxSpeed=Mathf.Max(maxSpeed,speed());heardWind|=wind&&wind.clip&&wind.clip.name=="wind"&&wind.isPlaying;
                    if(turbo){maxBoost=Mathf.Max(maxBoost,bike.TurboBoost);maxTorque=Mathf.Max(maxTorque,bike.TurboTorqueMultiplier);maxWhistle=Mathf.Max(maxWhistle,bike.TurboWhistle);maxHeadroom=Mathf.Max(maxHeadroom,bike.TurboDriveHeadroom);}
                }
            }
            void Command(float gas,bool brake=false)
            {
                if(motorcycle)walker.DucatiProbeControl=new Ducati848Vehicle.Controls{Throttle=gas,Brake=brake?1:0,RearBrake=brake?1:0};
                else if(rvMode)rv.TestMove=new Vector2(0,brake?-1:gas);
                else {InputVector=new Vector2(0,brake?-1:gas);car.TestBrake=brake&&speed()<1;}
            }
            IEnumerator Sample(string phase,float duration)
            {
                double until=Time.realtimeSinceStartupAsDouble+duration;do{Row(phase);yield return null;}while(Time.realtimeSinceStartupAsDouble<until);Row(phase);
            }
            try
            {
                if(Array.IndexOf(Environment.GetCommandLineArgs(),"-abqSpeedAudio")>=0)
                {
                    File.WriteAllText(Path.Combine(folder,"SpeedAudioReady.txt"),which+" "+DateTime.UtcNow.ToString("O"));
                    var marker=Path.Combine(folder,"SpeedAudioStart.txt");
                    double limit=Time.realtimeSinceStartupAsDouble+60;
                    while(!File.Exists(marker)&&Time.realtimeSinceStartupAsDouble<limit)yield return null;
                    Check(File.Exists(marker),"isolated process audio capture started");
                    begin=Time.realtimeSinceStartupAsDouble;
                }
                Command(0);yield return Sample("idle",1.3f);
                idleFov=cam.fieldOfView;idleDistance=distance();
                Check(speed()<.2f&&(!wind||wind.volume<.003f),"stationary wind silent");
                Check(settings.SpeedBlurPercent==100&&settings.SpeedBlurStrength==0,"100% graphics setting still has no blur when stationary");
                if(turbo)Check(bike.TurboBoost<.03f&&bike.TurboWhistle<.003f&&bike.TurboFlutterCount==flutterBase,"installed turbo has no idle boost, whistle or flutter");
                yield return CaptureActualCamera(which+"_Idle");
                bool powerPull=motorcycle&&Array.IndexOf(Environment.GetCommandLineArgs(),"-abqPowerPull")>=0;
                float target=rvMode?24:motorcycle?(powerPull?65:48):30;
                Command(1);
                for(float t=0;t<34&&speed()<target;t+=Step)
                {
                    Row("accel");if(turbo&&t<.25f)firstBoost=Mathf.Max(firstBoost,bike.TurboBoost);
                    yield return null;firstThrottleTime=t;
                }
                Row("accel");
                Check(maxSpeed>=target*.88f,which+" actual acceleration "+maxSpeed.ToString("F1")+" m/s");
                Check(maxFov>idleFov+2f&&maxFov<idleFov+19f,"bounded increased FOV at speed");
                Check(maxDistance>idleDistance+.3f&&maxDistance<idleDistance+4.0f,"bounded camera boom grows at speed");
                Check(maxWind>.025f&&maxWind<.75f&&heardWind,"speed-dependent wind becomes audible without dominating");
                Check(peakLag>.025f&&peakLag<=.65f,"actual acceleration extends damped camera arm");
                Check(maxBlur>.003f&&maxBlur<=.0451f,"real speed envelope increases bounded HDRP blur strength");
                if(turbo)
                {
                    Check(firstThrottleTime>.5f&&firstBoost<.25f&&maxBoost>.60f,"turbo spool has physical lag then real loaded boost");
                    Check(maxTorque>1.12f&&maxTorque<=1.28f&&maxWhistle>.01f,"boost torque bonus and audible turbo whistle under load");
                    Check(maxHeadroom>.025f&&maxHeadroom<=.106f,"boost supplies bounded real straight-line drive headroom");
                }
                else if(motorcycle)Check(bike.TurboBoost==0&&bike.TurboFlutterCount==0&&bike.TurboWhistle<.001f&&Mathf.Abs(bike.TurboTorqueMultiplier-1)<.001f,"stock drive has no turbo effects");
                // Actual camera witness at attained speed. Freeze only for render readback.
                float prior=Time.timeScale;
                try
                {
                    Time.timeScale=0;yield return null;yield return CaptureActualCamera(which+"_Fast");
                    Check(settings.SpeedBlurReady&&settings.SpeedBlurRenderedFrames>initialBlurFrames,"real HDRP pass executed during actual camera capture");
                    settings.ProbeSetSpeedBlur(0);yield return null;yield return null;
                    Check(settings.SpeedBlurStrength==0&&settings.SpeedBlurPercent==0,"graphics slider switches speed blur off at speed");
                    int offFrames=settings.SpeedBlurRenderedFrames;
                    yield return CaptureActualCamera(which+"_Fast_BlurOff");
                    Check(settings.SpeedBlurRenderedFrames==offFrames,"disabled blur performs no GPU pass");
                    settings.ProbeSetSpeedBlur(100);
                }
                finally{Time.timeScale=prior;}
                int beforeLift=turbo?bike.TurboFlutterCount:0;
                Command(0);yield return Sample("lift",1.5f);
                if(turbo)Check(bike.TurboFlutterCount>beforeLift&&liftFlutterPlaying&&bike.TurboBoost<maxBoost,"rapid lift triggers audible flutter and boost decays");
                if(expectRecording)Check(flutterSource&&flutterSource.clip&&flutterSource.clip.name.StartsWith("DucatiTurboFlutter",StringComparison.Ordinal),"actual throttle lift selected the recorded user sample");
                Command(0,true);
                for(float t=0;t<20&&speed()>.15f;t+=Step){Command(0,true);Row("brake");yield return null;}
                Command(0,!rvMode);yield return Sample("stop",1.4f);
                Check(speed()<.3f,"actual vehicle stopped");
                Check(Mathf.Abs(cam.fieldOfView-idleFov)<1.6f,"FOV returns smoothly to idle");
                Check(!wind||wind.volume<.004f,"wind fades out when stationary");
                Check(settings.SpeedBlurStrength==0,"blur vanishes after braking at 100% setting");
                Check(brakeLag<-.025f&&brakeLag>=-.49f,"actual braking compresses camera arm");
                Check(peakVertical<=.0251f&&Mathf.Abs(cameraState().Vertical)<.002f,"micro vibration bounded and settles at rest");
                if(motorcycle)
                {
                    float turnPeak=0;bool upright=true;
                    IEnumerator Turn(float target,float side,string label)
                    {
                        for(float t=0;t<15&&speed()<target;t+=Step)
                        {
                            walker.DucatiProbeControl=new Ducati848Vehicle.Controls{Throttle=1};Row(label+"_accel");yield return null;
                        }
                        Check(speed()>target*.82f,label+" reaches test speed");
                        Vector3 heading=bike.FlatForward;
                        for(float t=0;t<3.0f&&Vector3.Angle(heading,bike.FlatForward)<32;t+=Step)
                        {
                            walker.DucatiProbeControl=new Ducati848Vehicle.Controls{Throttle=.18f,Steer=side};
                            turnPeak=Mathf.Max(turnPeak,Mathf.Abs(bike.Lean));upright&=!bike.Fallen&&walker.DucatiRiding;
                            Row(label);yield return null;
                        }
                        Check(Vector3.Angle(heading,bike.FlatForward)>10f,label+" substantial real heading change");
                        for(float t=0;t<1.15f;t+=Step)
                        {
                            walker.DucatiProbeControl=new Ducati848Vehicle.Controls{Throttle=.18f,Steer=-side};
                            turnPeak=Mathf.Max(turnPeak,Mathf.Abs(bike.Lean));upright&=!bike.Fallen&&walker.DucatiRiding;
                            Row(label+"_reverse");yield return null;
                        }
                        walker.DucatiProbeControl=default;
                        yield return Sample(label+"_release",.65f);
                        Check(upright&&Mathf.Abs(bike.Lean)<45f,label+" sustained steering and quick reversal stays upright, peak lean="+turnPeak.ToString("F1"));
                        Command(0,true);
                        for(float t=0;t<12&&speed()>.15f;t+=Step){Row(label+"_brake");yield return null;}
                        yield return Sample(label+"_stop",.7f);
                    }
                    yield return Turn(6,1,"LowSpeedFullTurn");
                    yield return Turn(23,-1,"HighSpeedFullTurn");
                    Check(upright&&turnPeak<45f&&!bike.Fallen,"both ordinary full steering requests avoid overlean and falling");
                }
                if(turbo)
                {
                    // Service is gated by actual planar speed, not the HUD longitudinal component.
                    Command(0,true);
                    double settleLimit=Time.realtimeSinceStartupAsDouble+6.0;
                    while(!bike.CanService&&Time.realtimeSinceStartupAsDouble<settleLimit){Row("service_settle");yield return null;}
                    Check(bike.CanService,"actual stationary service state after turning; planar="+bike.PlanarSpeed.ToString("F3"));
                    if(bike.CanService)
                    {
                        Check(settings.OpenDucatiWorkshopForProbe(),"actual workshop opens while stopped on Ducati");
                        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-abqVisibleWorkshop")>=0)yield return Snap("Ducati_Turbo_Workshop_Remove");
                        Check(settings.ToggleDucatiTurboForProbe()&&!bike.TurboInstalled&&bike.TurboBoost<.001f&&Mathf.Abs(bike.TurboTorqueMultiplier-1)<.001f,"removing turbo via menu restores factory torque at rest");
                        settings.CloseDucatiWorkshopForProbe();
                    }
                }
                yield return CaptureActualCamera(which+"_Stop");
            }
            finally
            {
                Command(0);if(car!=null)car.TestBrake=false;InputVector=Vector2.zero;UseHatch=TakeKeys=false;
                File.WriteAllText(Path.Combine(folder,"SpeedFeelFrames.csv"),log.ToString());
            }
        }
        IEnumerator BurnoutWitness(Ducati848Vehicle bike,bool turbo)
        {
            var data=new StringBuilder("time,phase,speed,rpm,active,heat,rear_surface_mps,front_spin,rear_spin,smoke_count,mark_count,front_x,front_z,rear_x,rear_z,boost,lean,rotor,flutter_count\n");
            double at=Time.realtimeSinceStartupAsDouble;
            float peakRpm=0,peakSpin=0,peakHeat=0,peakBoost=0;
            int peakSmoke=0,initialMarks=bike.BurnoutMarkCount;
            bool active=false,upright=true;
            void Row(string phase)
            {
                var front=bike.BurnoutFrontContact;var rear=bike.BurnoutRearContact;
                data.Append(FormattableString.Invariant($"{Time.realtimeSinceStartupAsDouble-at:F5},{phase},{bike.PlanarSpeed:F4},{bike.Rpm:F1},{bike.BurnoutActive},{bike.BurnoutHeat:F4},{bike.BurnoutRearSurfaceSpeed:F3},{bike.BurnoutFrontSpin:F3},{bike.BurnoutRearSpin:F3},{bike.BurnoutSmokeCount},{bike.BurnoutMarkCount},{front.x:F5},{front.z:F5},{rear.x:F5},{rear.z:F5},{bike.TurboBoost:F4},{bike.Lean:F3},{bike.TurboRotorSpeed:F4},{bike.TurboFlutterCount}\n"));
                if(phase=="warm"||phase=="pivot")
                {
                    active|=bike.BurnoutActive;upright&=!bike.Fallen&&walker.DucatiRiding;
                    peakRpm=Mathf.Max(peakRpm,bike.Rpm);peakSpin=Mathf.Max(peakSpin,bike.BurnoutRearSurfaceSpeed);
                    peakHeat=Mathf.Max(peakHeat,bike.BurnoutHeat);peakBoost=Mathf.Max(peakBoost,bike.TurboBoost);
                    peakSmoke=Mathf.Max(peakSmoke,bike.BurnoutSmokeCount);
                }
            }
            IEnumerator Sample(string phase,float duration)
            {double until=Time.realtimeSinceStartupAsDouble+duration;do{Row(phase);yield return null;}while(Time.realtimeSinceStartupAsDouble<until);Row(phase);}
            try
            {
                Check(!bike.BurnoutActive&&bike.BurnoutHeat<.05f&&bike.BurnoutSmokeCount==0,"cold tire and inactive burnout at idle");
                Check(RoadNetwork.IsPaved(bike.transform.position)&&bike.FrontGround&&bike.RearGround,"actual asphalt and both wheel contacts");
                var original=bike.transform.position;
                walker.DucatiProbeControl=new Ducati848Vehicle.Controls{Throttle=1,Brake=1};
                yield return Sample("cold",.20f);
                Check(bike.BurnoutSmokeCount==0&&bike.BurnoutHeat<.40f,"smoke not instantaneous when W+S begins");
                yield return Sample("warm",3.0f);
                Check(active&&upright&&bike.PlanarSpeed<1.1f,"front holds stationary while rear tire spins");
                Check(peakSpin>10f&&peakRpm>10200f,"rear wheel slips rapidly and engine reaches real limiter");
                Check(peakHeat>.55f&&peakSmoke>0,"rubber warms progressively and produces visible smoke");
                if(turbo)Check(peakBoost>.40f&&bike.TurboWhistle>.001f,"real loaded turbo spools during stationary burnout");
                else Check(peakBoost==0&&bike.TurboWhistle<.001f,"stock burnout has no turbo");
                if(turbo)
                {
                    int beforeLift=bike.TurboFlutterCount;
                    Check(bike.Rpm>9500&&bike.TurboBoost>.65f&&bike.TurboRotorSpeed>.65f,"actual 10k loaded burnout before throttle lift");
                    walker.DucatiProbeControl=new Ducati848Vehicle.Controls{Brake=1};
                    yield return Sample("flutter_first_lift",.14f);
                    Check(bike.TurboFlutterCount==beforeLift+1&&bike.TurboBoost<.18f,"actual W lift at burnout consumes charge and plays exactly one flutter");
                    int beforeSpam=bike.TurboFlutterCount;
                    for(int i=0;i<16;i++)
                    {
                        walker.DucatiProbeControl=new Ducati848Vehicle.Controls{Throttle=1,Brake=1};
                        yield return Sample("spam_on",.18f);
                        walker.DucatiProbeControl=new Ducati848Vehicle.Controls{Brake=1};
                        yield return Sample("spam_off",.06f);
                    }
                    Check(bike.TurboFlutterCount==beforeSpam,"16 fast W taps at burnout cannot retrigger flutter");
                    walker.DucatiProbeControl=new Ducati848Vehicle.Controls{Throttle=1,Brake=1};
                    yield return Sample("respool",2.5f);
                    Check(bike.TurboBoost>.75f&&bike.TurboRotorSpeed>.75f,"sustained load genuinely respools and refills pressure");
                    walker.DucatiProbeControl=new Ducati848Vehicle.Controls{Brake=1};
                    yield return Sample("flutter_recharged",.14f);
                    Check(bike.TurboFlutterCount==beforeSpam+1&&bike.TurboBoost<.18f,"recharged turbo gives exactly one new flutter");
                    walker.DucatiProbeControl=new Ducati848Vehicle.Controls{Throttle=1,Brake=1};
                    yield return Sample("respool_for_launch",2.4f);
                }
                var frontStart=bike.BurnoutFrontContact;
                var rearStart=bike.BurnoutRearContact;
                float frontSpin=bike.BurnoutFrontSpin;Vector3 heading=bike.FlatForward;
                walker.DucatiProbeControl=new Ducati848Vehicle.Controls{Throttle=1,Brake=1,Steer=1};
                yield return Sample("pivot",2.0f);
                float frontTravel=Vector3.Distance(frontStart,bike.BurnoutFrontContact);
                float rearTravel=Vector3.Distance(rearStart,bike.BurnoutRearContact);
                float yaw=Vector3.Angle(heading,bike.FlatForward);
                Check(yaw>12f&&rearTravel>frontTravel+.10f&&frontTravel<1.05f,"steering pivots substantially around actual front contact");
                Check(Mathf.Abs(Mathf.DeltaAngle(frontSpin,bike.BurnoutFrontSpin))<25f,"braked front tire remains nearly stopped");
                Check(bike.BurnoutMarkCount>initialMarks&&upright&&!bike.Fallen,"rear rubber marks deposited on real asphalt, bike upright");
                float prior=Time.timeScale;
                try{Time.timeScale=0;yield return null;yield return CaptureActualCamera(turbo?"Turbo_Burnout_Heat":"Stock_Burnout_Heat");}
                finally{Time.timeScale=prior;}
                float before=bike.PlanarSpeed;
                float boostAtLift=bike.TurboBoost;
                walker.DucatiProbeControl=new Ducati848Vehicle.Controls{Throttle=1};
                yield return Sample("launch_early",.18f);
                Check(!bike.BurnoutActive&&bike.PlanarSpeed-before<4.2f,"releasing S exits burnout without instant unrealistic velocity");
                if(turbo)Check(boostAtLift>.3f&&bike.TurboBoost>.12f,"retains real spool while throttle remains held at launch");
                yield return Sample("launch",1.3f);
                Check(bike.PlanarSpeed>3f&&!bike.Fallen&&walker.DucatiRiding,"bike accelerates smoothly out of burnout");
                walker.DucatiProbeControl=new Ducati848Vehicle.Controls{Throttle=1,Brake=1};
                yield return Sample("moving_both",.22f);
                Check(!bike.BurnoutActive,"W+S while already moving does not engage burnout");
                walker.DucatiProbeControl=new Ducati848Vehicle.Controls{Brake=1,RearBrake=1};
                yield return Sample("brake",3.2f);
                Check(bike.PlanarSpeed<1.0f&&!bike.Fallen,"normal braking after burnout");
                // Freeze the actual world and show the original marked patch, not the new stopping location.
                var cam=walker.view;var oldPos=cam.transform.position;var oldRot=cam.transform.rotation;var oldFov=cam.fieldOfView;
                bool wasEnabled=walker.enabled;float priorTime=Time.timeScale;
                try
                {
                    Time.timeScale=0;walker.enabled=false;cam.transform.position=original+new Vector3(-3.2f,5.8f,-3.3f);
                    cam.transform.rotation=Quaternion.LookRotation(original-cam.transform.position,Vector3.up);cam.fieldOfView=47;
                    yield return CaptureActualCamera(turbo?"Turbo_Burnout_Track":"Stock_Burnout_Track");
                }
                finally{cam.transform.SetPositionAndRotation(oldPos,oldRot);cam.fieldOfView=oldFov;walker.enabled=wasEnabled;Time.timeScale=priorTime;}
            }
            finally
            {
                walker.DucatiProbeControl=default;
                File.WriteAllText(Path.Combine(folder,"BurnoutFrames.csv"),data.ToString());
            }
        }

    }
}
