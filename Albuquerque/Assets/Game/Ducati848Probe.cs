using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;
using Unity.Profiling;
using System.Collections.Generic;

namespace ABQ
{
    public sealed partial class Probe
    {
        IEnumerator DucatiTest()
        {
            var bike=walker.Ducati;var controller=GetComponent<CharacterController>();var cast=GetComponent<Cast>();
            var menu=walker.menu;
            Check(bike,"Ducati actual Resources prefab instantiated");
            if(!bike)yield break;
            var audioWitness=Ducati848AudioWitness.Begin(bike,folder);
            var group=bike.GetComponent<LODGroup>();Check(group&&group.GetLODs().Length==5,"five real LOD groups");
            for(int i=0;i<5;i++)
            {
                if(!group)break;
                var lod=group.GetLODs()[i];long tris=0;foreach(var r in lod.renderers)if(r&&r.TryGetComponent<MeshFilter>(out var mf)&&mf.sharedMesh)
                    for(int s=0;s<mf.sharedMesh.subMeshCount;s++)tris+=(long)mf.sharedMesh.GetIndexCount(s)/3;
                Check(tris>500,"actual LOD"+i+" triangles="+tris+" renderers="+lod.renderers.Length);
            }
            var front=bike.FindNode("FrontWheel_Pivot");var rear=bike.FindNode("RearWheel_Pivot");
            Check(front&&rear&&Mathf.Abs(Vector3.Distance(front.position,rear.position)-Vector3.Distance(new Vector3(0,.2999f,.715f),new Vector3(0,.3149f,-.715f)))<.02f,"measured imported wheelbase");
            Check(Mathf.Abs(bike.ShockLength-.2845f)<.014f,"approved actual rear shock anchor distance");
            Check(Mathf.Abs(Mathf.Abs(bike.Lean)-Ducati848Vehicle.ParkLean)<.2f,"approved deployed stand parking lean");
            Check(Mathf.Abs((float)bike.FuelLitres-50)<.001f&&bike.StandDown&&!bike.Running,"normal start has 50L shared fuel policy, parked motor and stand");
            Check(Mathf.Abs(Ducati848Vehicle.Torque(10000)*10000/9549.2966f-Ducati848Vehicle.PeakPowerKw)<.03f,"user power 130 metric hp at 10000 rpm");
            float last=float.PositiveInfinity;for(int g=1;g<=6;g++){float ratio=Ducati848Vehicle.Ratio(g);Check(ratio>0&&ratio<last,"actual reduction gear "+g+" = "+ratio);last=ratio;}
            Check(Ducati848Vehicle.Torque(8250)>95f&&Ducati848Vehicle.MaxRpm==10800,"confirmed torque anchor and limiter");
            Check(Ducati848Vehicle.SteeringLimit(40)<Ducati848Vehicle.SteeringLimit(3)*.2f,"speed-reduced steering with motorcycle curvature");
            string arg=(Array.IndexOf(Environment.GetCommandLineArgs(),"-abqDucatiJesse")>=0)?"Jesse":"Both";
            float peak=0,roll=0,hand=0,foot=0;
            bool nativeMasterChecked=false;
            var rows=new System.Text.StringBuilder("hero,time,speed_mps,rpm,gear,lean_deg,hand_error_m,foot_error_m,front_ground,rear_ground,skid,front_travel,rear_travel,shock_length\n");
            var brakeRows=new System.Text.StringBuilder("hero,stage,time,forward_mps,planar_mps,pitch_deg,roll_deg,heading_deg,lateral_mps,front_ground,rear_ground,front_travel,rear_travel,fallen,x,y,z\n");
            IEnumerator Wait(float seconds)
            {
                for(float t=0;t<seconds;t+=Mathf.Max(.001f,Time.deltaTime))yield return null;
            }
            void Record(string who,float t)
            {
                rows.Append(FormattableString.Invariant($"{who},{t:F3},{bike.Speed:F3},{bike.Rpm:F1},{bike.Gear},{bike.Lean:F3},{bike.HandError:F4},{bike.FootError:F4},{bike.FrontGround},{bike.RearGround},{bike.Skid:F4},{bike.FrontSuspension:F4},{bike.RearSuspension:F4},{bike.ShockLength:F4}\n"));
                peak=Mathf.Max(peak,bike.Speed);roll=Mathf.Max(roll,Mathf.Abs(bike.Lean));
                if(Mathf.Abs(bike.Speed)>2){hand=Mathf.Max(hand,bike.HandError);foot=Mathf.Max(foot,bike.FootError);}
            }
            void PlaceActor()
            {
                Vector3 p=bike.transform.position-Vector3.Cross(Vector3.up,bike.FlatForward)*.89f-bike.FlatForward*.24f;
                p.y=Street.Height(p)+.02f;
                walker.DucatiTestRelocate(p,Quaternion.LookRotation(bike.FlatForward,Vector3.up));
                walker.SetOrbit(Quaternion.LookRotation(bike.FlatForward).eulerAngles.y-65,13,2.1f);
                Physics.SyncTransforms();
            }
            // Evidence only: render the actual attained physics pose without
            // letting six expensive HDRP readbacks add unrequested steering
            // time. No motor state, position or contact flag is fabricated.
            IEnumerator DucatiCameraStill(string name)
            {
                float priorScale=Time.timeScale;Vector3 priorBody=bike.Body.position;
                float priorFixed=Time.fixedTime;
                try
                {
                    Time.timeScale=0;yield return null;
                    yield return CaptureActualCamera(name);
                    Check(Vector3.Distance(priorBody,bike.Body.position)<.01f&&Mathf.Abs(Time.fixedTime-priorFixed)<.001f,
                        name+" still witness preserved real physics time and chassis pose");
                }
                finally{Time.timeScale=priorScale;}
            }
            IEnumerator DucatiHudStill(string name)
            {
                float priorScale=Time.timeScale;
                try{Time.timeScale=0;yield return Snap(name);}
                finally{Time.timeScale=priorScale;}
            }
            IEnumerator Witness(string who,string phase,string camera)
            {
                walker.DucatiProbeView=camera;
                yield return DucatiCameraStill("Ducati_"+who+"_"+phase+"_"+camera);
                walker.DucatiProbeView=null;
            }
            IEnumerator Mount(string stage)
            {
                audioWitness.Mark("startup");
                yield return Wait(.30f);
                UseHatch=true;yield return null;UseHatch=false;
                yield return Wait(.34f);
                if(walker.DucatiOccupied)yield return Witness(cast.IsJesse?"Jesse":"Walter",stage+"_MountTransfer","SIDE");
                yield return Wait(2.15f);
                Check(walker.DucatiRiding&&bike.Mounted&&bike.Running&&!controller.enabled&&!bike.StandDown,"E mount reaches controllable seated engine running via real Walk path");
                audioWitness.Mark("idle");
                if(!nativeMasterChecked)
                {
                    nativeMasterChecked=true;
                    float savedVolume=AudioListener.volume;
                    bool savedPause=AudioListener.pause;
                    try
                    {
                        AudioListener.volume=.35f;
                        yield return Wait(.18f);
#if ABQ_FMOD
                        Check(bike.NativeAudioState.Enabled&&Mathf.Abs(bike.NativeAudioState.MasterVolume-.35f)<.015f,
                            "Ducati FMOD master follows existing Unity game volume slider");
                        AudioListener.pause=true;
                        yield return Wait(.18f);
                        Check(bike.NativeAudioState.MasterPaused,"Ducati FMOD native bus pauses with Unity AudioListener");
                        AudioListener.pause=false;
                        yield return Wait(.18f);
                        Check(!bike.NativeAudioState.MasterPaused&&bike.NativeAudioState.LoopPlaying,
                            "Ducati FMOD resumes the same live engine instance after game audio pause");
#else
                        AudioSource idle=null;
                        foreach(var source in bike.GetComponentsInChildren<AudioSource>())
                            if(source.isPlaying && source.clip && source.clip.name=="Ducati_Idle_Free")idle=source;
                        Check(idle && !idle.ignoreListenerVolume && !idle.ignoreListenerPause && idle.volume>0,
                            "Ducati R6 idle follows Unity master mix");
                        AudioListener.pause=true;
                        yield return Wait(.12f);
                        int pausedAt=idle?idle.timeSamples:-1;
                        yield return Wait(.16f);
                        Check(idle && idle.timeSamples==pausedAt,"Ducati R6 idle transport paused with game");
                        AudioListener.pause=false;
                        yield return Wait(.18f);
                        Check(idle && idle.isPlaying && idle.timeSamples!=pausedAt,"Ducati R6 playback resumes after pause");
#endif
                    }
                    finally{AudioListener.pause=savedPause;AudioListener.volume=savedVolume;}
                    yield return Wait(.12f);
                }
            }
            IEnumerator Stop(string stage)
            {
                audioWitness.Mark("coast");
                walker.DucatiProbeControl=new Ducati848Vehicle.Controls{Brake=1,RearBrake=1};
                float t=0;
                for(;t<12&&bike.PlanarSpeed>.45f&&!bike.Fallen;t+=Mathf.Max(.001f,Time.deltaTime))
                {
                    var q=bike.transform.position;float pitch=Mathf.Asin(Mathf.Clamp(bike.transform.forward.y,-1f,1f))*Mathf.Rad2Deg;
                    brakeRows.Append(FormattableString.Invariant($"{(cast.IsJesse?"Jesse":"Walter")},{stage},{t:F3},{bike.Speed:F3},{bike.PlanarSpeed:F3},{pitch:F3},{bike.Lean:F3},{Quaternion.LookRotation(bike.FlatForward).eulerAngles.y:F3},{Vector3.Dot(bike.Body.linearVelocity,Vector3.Cross(Vector3.up,bike.FlatForward)):F3},{bike.FrontGround},{bike.RearGround},{bike.FrontSuspension:F4},{bike.RearSuspension:F4},{bike.Fallen},{q.x:F3},{q.y:F3},{q.z:F3}\n"));
                    yield return null;
                }
                for(float settle=0;settle<.45f&&!bike.Fallen;settle+=Mathf.Max(.001f,Time.deltaTime))
                {
                    var q=bike.transform.position;float pitch=Mathf.Asin(Mathf.Clamp(bike.transform.forward.y,-1f,1f))*Mathf.Rad2Deg;
                    brakeRows.Append(FormattableString.Invariant($"{(cast.IsJesse?"Jesse":"Walter")},{stage},{t+settle:F3},{bike.Speed:F3},{bike.PlanarSpeed:F3},{pitch:F3},{bike.Lean:F3},{Quaternion.LookRotation(bike.FlatForward).eulerAngles.y:F3},{Vector3.Dot(bike.Body.linearVelocity,Vector3.Cross(Vector3.up,bike.FlatForward)):F3},{bike.FrontGround},{bike.RearGround},{bike.FrontSuspension:F4},{bike.RearSuspension:F4},{bike.Fallen},{q.x:F3},{q.y:F3},{q.z:F3}\n"));
                    yield return null;
                }
                walker.DucatiProbeControl=default;
                Check(bike.PlanarSpeed<1.25f&&!bike.Fallen,"combined physical braking stops without falling, speed="+bike.PlanarSpeed.ToString("F2"));
                if(bike.Fallen||!walker.DucatiRiding)yield break;
                UseHatch=true;yield return null;UseHatch=false;yield return Wait(.28f);
                if(walker.DucatiOccupied)yield return Witness(cast.IsJesse?"Jesse":"Walter",stage+"_ExitTransfer","SIDE");
                yield return Wait(1.1f);
                Check(!walker.DucatiOccupied&&controller.enabled&&bike.StandDown&&!bike.Running,"E exits at stop, player capsule restored and parking stand deployed");
                audioWitness.Mark("parked");yield return Wait(.12f);
            }
            // Ducati-only pedestrian route: the shared Visit helper uses full
            // input until .13 m then assumes .21 s is sufficient to stop. At
            // 20–30 FPS an ordinary gait can coast beyond its .18 m gate.
            // Keep the exact waypoint and strict gate; approach with real
            // proportional controller input and bounded corrective walking.
            IEnumerator VisitDucatiRoute(Vector2 goal)
            {
                if(blocked)yield break;
                float budget=4f+1.6f*(goal-Position).magnitude;
                Vector2 beforeStop=Position;int correctivePasses=0;
                for(int attempt=0;attempt<3&&budget>0;attempt++)
                {
                    while((goal-Position).sqrMagnitude>.11f*.11f&&budget>0)
                    {
                        Vector2 delta=goal-Position;
                        InputVector=delta.normalized*Mathf.Clamp(delta.magnitude*1.7f,.42f,1f);
                        yield return null;
                        budget-=Mathf.Max(.001f,Step);
                    }
                    beforeStop=Position;InputVector=Vector2.zero;
                    for(float settle=0;settle<.30f;settle+=Mathf.Max(.001f,Step))
                    {yield return null;budget-=Mathf.Max(.001f,Step);}
                    if((goal-Position).sqrMagnitude<=.18f*.18f)break;
                    correctivePasses++;
                }
                InputVector=Vector2.zero;
                blocked=(goal-Position).sqrMagnitude>.18f*.18f;
                Check(!blocked,$"Ducati pedestrian waypoint {goal} before stop={beforeStop} settled={Position} residual={(goal-Position).magnitude:F3}m correction passes={correctivePasses}");
            }
            // First actual spawn, White-residence roadside curb.
            Check(Vector3.Distance(bike.transform.position,Walk.DucatiParking)<.20f,"normal street-side parking position near White residence");
            // Exercise the existing player capsule from the authored Walter spawn,
            // not a teleport to the bike. The known house route avoids the parked Mesa.
            if(!cast.IsJesse)
            {
                walker.SetOrbit(0,8,2.31f);blocked=false;
                foreach(var q in new[]{new Vector2(1.81f,-2.36f),new Vector2(1.81f,-3.45f),
                    new Vector2(3.96f,-3.45f),new Vector2(3.96f,-10.65f),new Vector2(4.09f,-16.3f),
                    new Vector2(7.10f,-16.3f),new Vector2(7.10f,-24.3f),new Vector2(11.86f,-26.66f)})
                    yield return VisitDucatiRoute(q);
                Check(!blocked&&Vector3.Distance(transform.position,bike.transform.position)<1.50f,
                    "Walter normal-spawn pedestrian route reaches street motorcycle without transport");
                if(!blocked)
                {
                    yield return DucatiCameraStill("Ducati_WhiteStreet_Walked");
                    yield return Mount("WhiteStreet");
                    if(walker.DucatiRiding)yield return Stop("WhiteStreet");
                }
            }
            PlaceActor();yield return Wait(.2f);yield return DucatiCameraStill("Ducati_WhiteStreet_Parked");
            yield return SampleFrames("Ducati_OneParked",FrameMetrics?2500:1000,600);
            using(var draws=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Draw Calls Count",1))
            {
                long one=0;
                for(int sample=0;sample<12;sample++){yield return null;if(draws.Valid)one=Math.Max(one,draws.LastValue);}
                var others=new List<GameObject>();
                var prefab=Resources.Load<GameObject>("Vehicles/Ducati848");
                var f=bike.FlatForward;var r=Vector3.Cross(Vector3.up,f);
                for(int k=0;k<4;k++)
                {
                    var copy=Instantiate(prefab);others.Add(copy);
                    Vector3 q=bike.transform.position+f*(3.0f+2.35f*k)+r*.14f;q.y=Street.Height(q)+.015f;
                    copy.GetComponent<Ducati848Vehicle>().Park(q,Quaternion.LookRotation(f).eulerAngles.y);
                }
                yield return Wait(.6f);
                yield return DucatiCameraStill("Ducati_FiveParked");
                yield return SampleFrames("Ducati_FiveParked",FrameMetrics?2500:1000,600);
                long five=0;for(int sample=0;sample<12;sample++){yield return null;if(draws.Valid)five=Math.Max(five,draws.LastValue);}
                int activeAudio=0,sources=0;foreach(var o in others)foreach(var a in o.GetComponentsInChildren<AudioSource>(true))
                {sources++;if(a.isPlaying)activeAudio++;}
                var materials=new HashSet<Material>();var maps=new HashSet<Texture>();
                foreach(var renderer in bike.GetComponentsInChildren<Renderer>(true))
                    foreach(var material in renderer.sharedMaterials)if(material)materials.Add(material);
                foreach(var mat in materials)foreach(var prop in new[]{"_BaseColorMap","_NormalMap","_MaskMap","_DetailMap"})
                    if(mat.HasProperty(prop)&&mat.GetTexture(prop))maps.Add(mat.GetTexture(prop));
                long textureBytes=0;foreach(var tex in maps)textureBytes+=UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(tex);
                Debug.Log($"ABQ DUCATI PERF loaded mats={materials.Count} distinct texture maps={maps.Count} texture runtime bytes={(textureBytes>0?textureBytes.ToString():"unavailable")} (not measured VRAM) draw calls one/five max of twelve frames={(one>0?one.ToString():"unavailable")}/{(five>0?five.ToString():"unavailable")} additional parked audio playing/allocated={activeAudio}/{sources}");
                foreach(var copy in others)Destroy(copy);
                yield return Wait(.15f);
            }
            for(int hero=arg=="Jesse"?1:0;hero<2;hero++)
            {
                if(cast.IsJesse!=(hero==1)){bool switched=cast.SwitchTo(hero==1);Check(switched,"switch actual hero rig before ride");if(!switched)break;}
                string who=hero==1?"Jesse":"Walter";
                // Open existing paved Menaul collector, clear of set-piece geometry.
                // Keep all motion/controls/contacts real after this initial staging.
                var p=new Vector3(-850,0,-1800f);p.y=Street.Height(p)+.015f;
                bike.Park(p,90);PlaceActor();yield return Mount("Menaul");
                if(!walker.DucatiRiding)break;
                peak=roll=hand=foot=0;
                yield return DucatiCameraStill("Ducati_"+who+"_Mounted");
                yield return Witness(who,"Mounted","SIDE");
                yield return Witness(who,"Mounted","FRONT");
                yield return Witness(who,"Mounted","DETAIL");
                var start=bike.transform.position;
                audioWitness.Mark("accel");
                walker.DucatiProbeControl=new Ducati848Vehicle.Controls{Throttle=1};
                float driveTime=0;int groundFrames=0,allFrames=0;float straightMaxSkid=0;
                for(;driveTime<7.5f&&walker.DucatiRiding;driveTime+=Mathf.Max(.001f,Time.deltaTime))
                {
                    Record(who,driveTime);allFrames++;if(bike.FrontGround&&bike.RearGround)groundFrames++;straightMaxSkid=Mathf.Max(straightMaxSkid,bike.Skid);yield return null;
                }
                Check(walker.DucatiRiding&&!bike.Fallen&&peak>28&&bike.Gear>=2&&Vector3.Distance(bike.transform.position,start)>75,
                    who+" normal throttle translates actual chassis, peak "+peak.ToString("F2")+"m/s gear "+bike.Gear);
                if(!walker.DucatiRiding)break;
                Check(allFrames>0&&groundFrames>=allFrames*.90f,who+" continuous two-wheel pavement contact ratio "+groundFrames+"/"+allFrames);
                Check(float.IsFinite(straightMaxSkid)&&straightMaxSkid<.85f,who+" measured straight acceleration skid "+straightMaxSkid.ToString("F3"));
                // Straight performance is separate from the street manoeuvre.
                // Braking from full throttle is real and uses the existing controls.
                walker.DucatiProbeControl=new Ducati848Vehicle.Controls{Brake=.60f,RearBrake=.35f};
                yield return DucatiCameraStill("Ducati_"+who+"_Straight");
                float brakeStart=bike.Speed,brakeElapsed=0;
                int brakeHeldGear=bike.Gear;bool brakeHeld=true;
                for(;brakeElapsed<12&&bike.Speed>20.3f&&walker.DucatiRiding;brakeElapsed+=Mathf.Max(.001f,Time.deltaTime))
                {brakeHeld&=bike.Gear==brakeHeldGear;Record(who,driveTime+brakeElapsed);yield return null;}
                Check(brakeHeld&&bike.Gear==brakeHeldGear,who+" automatic retains current gear during braking "+brakeHeldGear+"->"+bike.Gear);
                Check(walker.DucatiRiding&&bike.Speed>=14f&&bike.Speed<=22.6f&&brakeStart>bike.Speed,
                    who+" genuine braking into 60–80 km/h manoeuvre speed="+bike.Speed.ToString("F2")+"m/s from="+brakeStart.ToString("F2"));
                if(!walker.DucatiRiding)break;
                walker.DucatiProbeControl=new Ducati848Vehicle.Controls{Throttle=.18f};
                yield return DucatiHudStill("Ducati_"+who+"_HUD");
                yield return SampleFrames("Ducati_"+who+"_Ride",FrameMetrics?1500:700,500);
                float elapsed=driveTime+brakeElapsed;
                float steerMax=0,yawMax=0;bool paved=true;
                // Each witness is an independent short actual lane arc.
                // The return steer restores heading before the next arc, rather
                // than holding fixed steer at 170 km/h across the desert.
                foreach(var camera in new[]{"SIDE","FRONT","OVERHEAD"})
                {
                    if(!walker.DucatiRiding)break;
                    float heading=Quaternion.LookRotation(bike.FlatForward).eulerAngles.y;
                    float sign=bike.transform.position.z>-1800f?1f:-1f;
                    if(camera=="SIDE")sign=-1;
                    float throttleHold=Mathf.Clamp(.18f+(20-bike.Speed)*.05f,.06f,.42f);
                    walker.DucatiProbeControl=new Ducati848Vehicle.Controls{Steer=sign*.33f,Throttle=throttleHold,SignalLeft=sign<0,SignalRight=sign>0};
                    float arcTime=0;
                    for(;arcTime<.90f&&walker.DucatiRiding;arcTime+=Mathf.Max(.001f,Time.deltaTime))
                    {
                        Record(who,elapsed+arcTime);steerMax=Mathf.Max(steerMax,Mathf.Abs(bike.Lean));
                        paved&=!Street.IsDustSurface(bike.transform.position);
                        float directed=Mathf.DeltaAngle(heading,Quaternion.LookRotation(bike.FlatForward).eulerAngles.y)*sign;
                        if(directed>=5.0f)break;
                        yield return null;
                    }
                    float angle=Mathf.Abs(Mathf.DeltaAngle(heading,Quaternion.LookRotation(bike.FlatForward).eulerAngles.y));
                    yawMax=Mathf.Max(yawMax,angle);
                    // Capture while the physical turn angle/lean is attained;
                    // a paused still does not prolong the held steering.
                    if(walker.DucatiRiding)yield return Witness(who,"Lean",camera);
                    steerMax=Mathf.Max(steerMax,Mathf.Abs(bike.Lean));
                    paved&=!Street.IsDustSurface(bike.transform.position);
                    float returnTime=0;
                    for(;returnTime<1.8f&&walker.DucatiRiding;returnTime+=Mathf.Max(.001f,Time.deltaTime))
                    {
                        Record(who,elapsed+arcTime+returnTime);steerMax=Mathf.Max(steerMax,Mathf.Abs(bike.Lean));
                        paved&=!Street.IsDustSurface(bike.transform.position);
                        float remaining=Mathf.DeltaAngle(heading,Quaternion.LookRotation(bike.FlatForward).eulerAngles.y);
                        if(Mathf.Abs(remaining)<.85f||Mathf.Sign(remaining)!=sign)break;
                        // Release opposite steering proportionally as the
                        // original heading is approached, even at 4–10 FPS.
                        walker.DucatiProbeControl=new Ducati848Vehicle.Controls{Steer=-sign*Mathf.Clamp(Mathf.Abs(remaining)*.08f,.12f,.40f),Throttle=throttleHold};
                        yield return null;
                    }
                    Debug.Log($"ABQ DUCATI ARC {who}/{camera} elapsed={arcTime:F3}+{returnTime:F3}s heading={heading:F2} yaw={angle:F2} current={Quaternion.LookRotation(bike.FlatForward).eulerAngles.y:F2} position={bike.transform.position} paved={paved}");
                    walker.DucatiProbeControl=new Ducati848Vehicle.Controls{Throttle=.18f};
                    yield return Wait(.18f);elapsed+=arcTime+returnTime+.18f;
                }
                // Sub-degree sampling tolerance for short lane pulses with the new moderated lean.
                // The dedicated SpeedFeel probe separately exercises sustained full A/D and quick reversal.
                Check(walker.DucatiRiding&&steerMax>=4.5f&&steerMax<45&&yawMax>2.5f&&paved,
                    who+" actual balanced paved lane arcs, peak roll="+steerMax.ToString("F2")+" yaw="+yawMax.ToString("F2")+" paved="+paved);
                if(!walker.DucatiRiding)break;
                Check(hand<.065f&&foot<.085f,who+" rider peg and clip-on contact envelopes, actual max palm="+hand.ToString("F3")+"m foot="+foot.ToString("F3")+"m");
                yield return DucatiCameraStill("Ducati_"+who+"_Lean");
                // Explicit deterministic edge sequences avoid accidentally
                // toggling an already-active beam or indicator.
                walker.DucatiProbeControl=new Ducati848Vehicle.Controls{HighBeam=true,SignalRight=!bike.RightSignal};
                yield return Wait(.18f);
                Check(bike.HighBeam&&bike.RightSignal&&!bike.LeftSignal,"real lamp and indicator commands");
                yield return Stop("Menaul");
                if(walker.DucatiOccupied)break;
                Check(bike.FuelLitres<50&&bike.FuelLitres>=49.0,"fuel burns through shared 50L tank "+bike.FuelLitres.ToString("F4"));
                yield return DucatiCameraStill("Ducati_"+who+"_Exit");
            }
            // Optional long straight performance run, no synthetic velocity or gear.
            // Menaul is a real 2.83 km authored 14 m collector; stop with room before
            // east road end. Measured speed is reported, not asserted as factory vmax.
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-abqDucatiSpeed")>=0)
            {
                if(controller.enabled&&!walker.DucatiOccupied&&!walker.Fall.Active)
                {
                    // Same actual player Walk and ride ownership used for the
                    // two hero passes. The hero/camera follows the tested bike.
                    var begin=new Vector3(-2340,0,-1800);begin.y=Street.Height(begin)+.015f;
                    bike.Park(begin,90);PlaceActor();yield return Wait(.30f);
                    Check(Physics.Raycast(begin+Vector3.up,Vector3.down,2,1,QueryTriggerInteraction.Ignore),"actual ground collider at speed-test start");
                    yield return Mount("HighSpeed");
                    if(walker.DucatiRiding)
                    {
                        audioWitness.Mark("accel");walker.DucatiProbeControl=new Ducati848Vehicle.Controls{Throttle=1};
                        float vmax=0,clock=0,zero100=-1;var gears=new HashSet<int>();int frames=0,both=0;
                        var speedRows=new System.Text.StringBuilder("time,speed_mps,gear,rpm,front_ground,rear_ground\n");
                        for(;clock<48&&bike.transform.position.x<-120&&walker.DucatiRiding&&!bike.Fallen;clock+=Mathf.Max(.001f,Time.deltaTime))
                        {
                            float v=bike.Speed;vmax=Mathf.Max(vmax,v);if(v>=100/3.6f&&zero100<0)zero100=clock;
                            gears.Add(bike.Gear);frames++;if(bike.FrontGround&&bike.RearGround)both++;
                            speedRows.Append(FormattableString.Invariant($"{clock:F3},{v:F3},{bike.Gear},{bike.Rpm:F1},{bike.FrontGround},{bike.RearGround}\n"));
                            yield return null;
                        }
                        float brakeX=bike.transform.position.x;
                        walker.DucatiProbeControl=new Ducati848Vehicle.Controls{Brake=1,RearBrake=1};
                        if(walker.DucatiRiding)yield return DucatiCameraStill("Ducati_HighSpeed");
                        if(walker.DucatiRiding)yield return Stop("HighSpeed");
                        Debug.Log($"ABQ DUCATI SPEED observed max={vmax*3.6f:F1}km/h 0-100 from throttle request={zero100:F2}s gears={string.Join(",",gears)} two-wheel frames={both}/{frames} brake distance={bike.transform.position.x-brakeX:F1}m final speed={bike.PlanarSpeed:F2}m/s, no claim of measured original factory top speed");
                        Check(!bike.Fallen&&gears.Contains(6)&&vmax>60&&bike.PlanarSpeed<1.25f&&!walker.DucatiOccupied,"actual six-gear straight high speed and controlled stop/exit");
                        File.WriteAllText(Path.Combine(folder,"DucatiHighSpeedTelemetry.csv"),speedRows.ToString());
                    }
                    else Check(false,"high speed actual player mount unsuccessful");
                }
                else Check(false,"high speed actual player QA unavailable because preceding rider did not recover");
            }
            // Automatic high-gear retention regression. Both actual ridden heroes:
            // Walter brakes from sixth to a moving restart, Jesse to a full stop.
            // No synthetic velocity, gear, input bypass or staged drivetrain state.
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-abqDucatiGearbox")>=0)
            {
                var gearsRows=new System.Text.StringBuilder("hero,stage,time,speed_mps,planar_mps,gear,rpm,running,front_ground,rear_ground\n");
                for(int scenario=0;scenario<2;scenario++)
                {
                    bool fullStop=scenario==1;string who=fullStop?"Jesse":"Walter";
                    if(!controller.enabled||walker.DucatiOccupied||walker.Fall.Active)
                    {Check(false,who+" automatic gearbox test unavailable because previous rider did not recover");break;}
                    if(cast.IsJesse!=fullStop){bool switched=cast.SwitchTo(fullStop);Check(switched,who+" actual actor switched for gearbox regression");if(!switched)break;}
                    var begin=new Vector3(-2340,0,-1800);begin.y=Street.Height(begin)+.015f;
                    bike.Park(begin,90);PlaceActor();yield return Wait(.30f);
                    yield return Mount("Gearbox_"+who);
                    if(!walker.DucatiRiding){Check(false,who+" automatic gearbox actual mount unsuccessful");break;}
                    void GearRecord(string stage,float t)
                    {
                        gearsRows.Append(FormattableString.Invariant($"{who},{stage},{t:F3},{bike.Speed:F3},{bike.PlanarSpeed:F3},{bike.Gear},{bike.Rpm:F1},{bike.Running},{bike.FrontGround},{bike.RearGround}\n"));
                    }
                    walker.DucatiProbeManual=false;
                    audioWitness.Mark("accel");walker.DucatiProbeControl=new Ducati848Vehicle.Controls{Throttle=1};
                    Debug.Log("ABQ DUCATI GEARBOX CAPTURE BEGIN "+who);
                    float tDrive=0,peakRpm=0;HashSet<int> reached=new();
                    float sixthAt=-1,shiftAt=-10,minShiftError=0,maxReflare=0;
                    int sampledGear=bike.Gear,observedUpshifts=0;
                    for(;tDrive<42&&bike.transform.position.x<-440&&walker.DucatiRiding&&!bike.Fallen;tDrive+=Mathf.Max(.001f,Time.deltaTime))
                    {
                        reached.Add(bike.Gear);peakRpm=Mathf.Max(peakRpm,bike.Rpm);GearRecord("accel",tDrive);
                        float roadError=bike.Rpm-Mathf.Max(Ducati848Vehicle.Idle,Ducati848Vehicle.RoadRpm(bike.Speed,bike.Gear));
                        if(bike.Gear>sampledGear){shiftAt=tDrive;minShiftError=roadError;observedUpshifts++;}
                        sampledGear=bike.Gear;
                        // As the engine settles on its new road RPM, its error
                        // should decay instead of repeatedly flaring toward redline.
                        if(tDrive-shiftAt<=.50f)
                        {minShiftError=Mathf.Min(minShiftError,roadError);maxReflare=Mathf.Max(maxReflare,roadError-minShiftError);}
                        if(bike.Gear==6&&bike.Speed>65){if(sixthAt<0)sixthAt=tDrive;if(tDrive-sixthAt>.52f)break;}
                        yield return null;
                    }
                    Check(observedUpshifts==5&&sixthAt>=0&&tDrive-sixthAt>=.50f&&maxReflare<250,
                        who+" automatic upshifts settle into new road RPM without a second free-rev flare, measured "+maxReflare.ToString("F1")+" RPM across "+observedUpshifts);
                    Check(walker.DucatiRiding&&!bike.Fallen&&bike.Gear==6&&bike.Speed>60&&reached.Count==6,
                        who+" automatic physically reaches sixth through six actual gears speed="+bike.Speed.ToString("F2"));
                    if(!walker.DucatiRiding||bike.Fallen)break;
                    audioWitness.Mark("coast");walker.DucatiProbeControl=default;
                    bool retained=true,engineLive=true;float tCoast=0;
                    for(;tCoast<.60f&&walker.DucatiRiding&&!bike.Fallen;tCoast+=Mathf.Max(.001f,Time.deltaTime))
                    {retained&=bike.Gear==6;engineLive&=bike.Running;GearRecord("coast",tCoast);yield return null;}
                    Check(retained&&bike.Gear==6&&engineLive,who+" automatic holds sixth on closed throttle before braking");
                    walker.DucatiProbeControl=new Ducati848Vehicle.Controls{Brake=1,RearBrake=1};
                    float target=fullStop?.20f:20.8f,tBrake=0;
                    for(;tBrake<15&&bike.PlanarSpeed>target&&walker.DucatiRiding&&!bike.Fallen;tBrake+=Mathf.Max(.001f,Time.deltaTime))
                    {retained&=bike.Gear==6;engineLive&=bike.Running;GearRecord("brake",tBrake);yield return null;}
                    Check(retained&&bike.Gear==6&&engineLive&&bike.Running&&walker.DucatiRiding&&!bike.Fallen&&bike.PlanarSpeed<=target+.5f,
                        who+" automatic retains sixth through "+(fullStop?"complete stop":"intermediate braking")+" speed="+bike.PlanarSpeed.ToString("F2")+" gear="+bike.Gear);
                    if(fullStop)
                    {
                        bool idleHold=true;
                        for(float hold=0;hold<.65f&&walker.DucatiRiding&&!bike.Fallen;hold+=Mathf.Max(.001f,Time.deltaTime))
                        {GearRecord("stationary_hold",hold);idleHold&=bike.Gear==6&&bike.Running&&bike.PlanarSpeed<.70f&&Mathf.Abs(bike.Rpm-Ducati848Vehicle.Idle)<100;yield return null;}
                        Check(idleHold&&bike.Gear==6&&bike.Running,who+" holds sixth and stable live idle while stationary");
                        // Brake release alone must not trigger first gear.
                        walker.DucatiProbeControl=default;yield return Wait(.30f);
                        Check(bike.Gear==6&&bike.Running&&bike.PlanarSpeed<.70f,who+" brake release without gas still holds sixth");
                    }
                    if(!walker.DucatiRiding||bike.Fallen)break;
                    float requestSpeed=bike.Speed;int expected=fullStop?1:2;
                    Check(fullStop?bike.PlanarSpeed<.70f:requestSpeed>=18.5f&&requestSpeed<=22.5f,
                        who+" real restart speed inside "+(fullStop?"stationary":"second-gear")+" test window "+requestSpeed.ToString("F2"));
                    audioWitness.Mark("accel");walker.DucatiProbeControl=new Ducati848Vehicle.Controls{Throttle=1};
                    int firstChanged=0,changes=0,prevGear=bike.Gear;float tRestart=0,firstChangedTime=-1;
                    for(;tRestart<1.10f&&walker.DucatiRiding&&!bike.Fallen;tRestart+=Mathf.Max(.001f,Time.deltaTime))
                    {
                        if(bike.Gear!=prevGear)
                        {changes++;if(firstChanged==0){firstChanged=bike.Gear;firstChangedTime=tRestart;}prevGear=bike.Gear;}
                        peakRpm=Mathf.Max(peakRpm,bike.Rpm);engineLive&=bike.Running;GearRecord("restart",tRestart);yield return null;
                    }
                    Check(firstChanged==expected&&changes==1&&firstChangedTime>=0&&firstChangedTime<.45f,
                        who+" direct automatic gear selection 6->"+expected+" on new gas, actual first "+firstChanged+" changes="+changes+" delay="+firstChangedTime.ToString("F3"));
                    Check(engineLive&&bike.Running&&walker.DucatiRiding&&!bike.Fallen&&bike.Speed>requestSpeed+.7f&&peakRpm<=Ducati848Vehicle.MaxRpm+1,
                        who+" no stall or excess RPM, physical renewed acceleration speed="+bike.Speed.ToString("F2")+" peak RPM="+peakRpm.ToString("F1"));
                    Debug.Log("ABQ DUCATI GEARBOX CAPTURE END "+who);
                    if(walker.DucatiRiding&&!bike.Fallen)yield return Stop("Gearbox_"+who);
                    else break;
                }
                File.WriteAllText(Path.Combine(folder,"DucatiGearboxTelemetry.csv"),gearsRows.ToString());
            }
            // Optional audio-specific QA: keep actual first gear to encounter the
            // physical redline naturally rather than setting RPM or limiter flags.
            // No controls/state changes unless this isolated QA argument is supplied.
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-abqDucatiFmodLimiter")>=0)
            {
                if(controller.enabled&&!walker.DucatiOccupied&&!walker.Fall.Active)
                {
                    var begin=new Vector3(-2340,0,-1800);begin.y=Street.Height(begin)+.015f;
                    bike.Park(begin,90);PlaceActor();yield return Wait(.30f);
                    yield return Mount("Limiter");
                    if(walker.DucatiRiding)
                    {
                        var limiterRows=new System.Text.StringBuilder("time,rpm,speed,gear,front_ground,rear_ground,native_loop,native_transition,transition,sample,limiter_events,owned_instances,load_target,load_final\n");
                        float t=0,peakRpm=0,firstAudible=-1;
                        int limiterBefore=bike.NativeAudioState.LimiterEvents,limiterMax=limiterBefore;
                        bool firstGear=true,actualPulse=false;
                        audioWitness.Mark("accel");
                        Debug.Log("ABQ DUCATI LIMITER CAPTURE BEGIN");
                        walker.DucatiProbeManual=true;
                        walker.DucatiProbeControl=new Ducati848Vehicle.Controls{Manual=true,Throttle=1};
                        for(;t<12&&walker.DucatiRiding&&!bike.Fallen;t+=Mathf.Max(.001f,Time.deltaTime))
                        {
                            var state=bike.NativeAudioState;
                            peakRpm=Mathf.Max(peakRpm,bike.Rpm);firstGear&=bike.Gear==1;
                            limiterMax=Mathf.Max(limiterMax,state.LimiterEvents);
                            bool pulse=state.Enabled&&state.LoopPlaying&&state.TransitionPlaying&&state.Transition=="limiter"&&state.NativeInstances<=2;
                            actualPulse|=pulse;if(pulse&&firstAudible<0)firstAudible=t;
                            limiterRows.Append(FormattableString.Invariant($"{t:F3},{bike.Rpm:F1},{bike.Speed:F3},{bike.Gear},{bike.FrontGround},{bike.RearGround},{state.LoopPlaying},{state.TransitionPlaying},{state.Transition},{state.Sample},{state.LimiterEvents},{state.NativeInstances},{state.Load:F4},{state.FinalLoad:F4}\n"));
                            if(firstAudible>=0&&t-firstAudible>1.8f)break;
                            yield return null;
                        }
                        Check(walker.DucatiRiding&&!bike.Fallen&&firstGear&&peakRpm>=Ducati848Vehicle.MaxRpm-22,
                            "Ducati actual fixed first gear reaches physical redline without synthetic RPM; peak="+peakRpm.ToString("F1"));
                        Check(actualPulse&&limiterMax>limiterBefore,
                            "Ducati real redline activates recorded native limiter event with live engine; events="+(limiterMax-limiterBefore));
                        audioWitness.Mark("coast");
                        walker.DucatiProbeControl=new Ducati848Vehicle.Controls{Manual=true,Throttle=0};
                        bool returned=false;
                        for(float coast=0;coast<2.1f&&walker.DucatiRiding&&!bike.Fallen;coast+=Mathf.Max(.001f,Time.deltaTime))
                        {
                            var state=bike.NativeAudioState;
                            if(bike.Rpm<Ducati848Vehicle.MaxRpm-320&&state.Enabled&&state.LoopPlaying&&state.Transition!="limiter"&&state.FinalLoad<-.1f)
                                returned=true;
                            limiterRows.Append(FormattableString.Invariant($"{t+coast:F3},{bike.Rpm:F1},{bike.Speed:F3},{bike.Gear},{bike.FrontGround},{bike.RearGround},{state.LoopPlaying},{state.TransitionPlaying},{state.Transition},{state.Sample},{state.LimiterEvents},{state.NativeInstances},{state.Load:F4},{state.FinalLoad:F4}\n"));
                            yield return null;
                        }
                        Check(returned,"Ducati physical throttle release clears limiter event and returns to signed coast load");
                        File.WriteAllText(Path.Combine(folder,"DucatiFmodLimiterTelemetry.csv"),limiterRows.ToString());
                        Debug.Log("ABQ DUCATI LIMITER CAPTURE END");
                        walker.DucatiProbeManual=false;
                        if(walker.DucatiRiding&&!bike.Fallen)yield return Stop("Limiter");
                        else Check(false,"Ducati limiter controlled stop unavailable");
                    }
                    else Check(false,"Ducati limiter actual player mount unsuccessful");
                }
                else Check(false,"Ducati limiter QA unavailable because preceding rider did not recover");
            }
            audioWitness.End(Check);
            // Disposable controlled collision fixture using the real rigidbody and
            // real chassis/wheel collision proxies; never placed in normal player builds.
            var impactBike=Instantiate(Resources.Load<GameObject>("Vehicles/Ducati848")).GetComponent<Ducati848Vehicle>();
            var impactStart=new Vector3(-1250,0,-1800f);impactStart.y=Street.Height(impactStart)+.015f;
            impactBike.Park(impactStart,90);
            if(controller.enabled&&!walker.DucatiOccupied&&!walker.Fall.Active){var stand=impactStart+Vector3.forward*3;stand.y=Street.Height(stand)+.02f;walker.DucatiTestRelocate(stand,Quaternion.LookRotation(Vector3.right));}
            Physics.SyncTransforms();yield return Wait(.25f);
            Check(Physics.Raycast(impactStart+Vector3.up,Vector3.down,2,1,QueryTriggerInteraction.Ignore),"actual world ground collider at independent collision start");
            Vector3 barrierCentre=impactStart+Vector3.right*22+Vector3.up*.63f;
            var barrier=new GameObject("QA only Ducati collision barrier");barrier.transform.position=barrierCentre;
            var box=barrier.AddComponent<BoxCollider>();box.size=new Vector3(.35f,1.30f,4.0f);
            impactBike.StartRide(74.5f,true);impactBike.SetControl(new Ducati848Vehicle.Controls{Throttle=1});
            float impactPeak=0;
            var impactRows=new System.Text.StringBuilder("time,speed,planar,world_x,world_y,world_z,fallen,contact,normal_speed\n");
            for(float t=0;t<8&&!impactBike.Fallen;t+=Mathf.Max(.001f,Time.deltaTime))
            {impactPeak=Mathf.Max(impactPeak,impactBike.Speed);var pos=impactBike.transform.position;impactRows.Append(FormattableString.Invariant($"{t:F3},{impactBike.Speed:F3},{impactBike.PlanarSpeed:F3},{pos.x:F3},{pos.y:F3},{pos.z:F3},{impactBike.Fallen},{impactBike.LastImpactObject},{impactBike.LastImpactNormalSpeed:F3}\n"));yield return null;}
            Check(impactBike.Fallen&&impactBike.CrashClosing>7&&impactPeak>7&&impactBike.LastImpactObject==barrier.name,
                "physical rigidbody barrier collision trips high-impact fall, approach peak="+impactPeak.ToString("F2")+"m/s closing="+impactBike.CrashClosing.ToString("F2")+" object="+impactBike.LastImpactObject+" finish="+impactBike.transform.position+" barrier="+barrierCentre);
            File.WriteAllText(Path.Combine(folder,"DucatiCollisionTelemetry.csv"),impactRows.ToString());
            Destroy(barrier);Destroy(impactBike.gameObject);
            File.WriteAllText(Path.Combine(folder,"DucatiRideTelemetry.csv"),rows.ToString());
            File.WriteAllText(Path.Combine(folder,"DucatiBrakeTelemetry.csv"),brakeRows.ToString());
            UseHatch=false;walker.DucatiProbeControl=default;walker.DucatiProbeView=null;
            Debug.Log("ABQ DUCATI summary actual movement checks completed, logs "+folder);
        }
    }
}
