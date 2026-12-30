using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace ABQ
{
    // A real player gate: drives the selector entry point, not Cast.SwitchTo or
    // the camera animator. All frame evidence is captured from the presented
    // framebuffer (including UI) AFTER LateUpdate + rendering.
    public sealed partial class Probe
    {
        IEnumerator CinematicSwitchOnly()
        {
            var args=Environment.GetCommandLineArgs();
            bool low=Array.IndexOf(args,"-abqFilmLow")>=0;
            bool night=Array.IndexOf(args,"-abqFilmNight")>=0;
            bool visuals=Array.IndexOf(args,"-abqFilmStills")>=0;
            bool clip=Array.IndexOf(args,"-abqFilmClip")>=0;
            bool quitInFlight=Array.IndexOf(args,"-abqFilmQuit")>=0;
            bool dlss=Array.IndexOf(args,"-abqFsrStartup")>=0;
            var menu=walker.menu;var who=GetComponent<Cast>();var cam=walker.view;
            var hd=cam.GetComponent<HDAdditionalCameraData>();
            void RenderAuditOptics()
            {
                if(!AuditLogicOnly)return;
                // Hidden windows do not drive HDRP's normal render loop.
                // Submit a real render request on the exact gameplay camera so
                // volume stack is initialized AND sees actual animated volumes.
                var rt=RenderTexture.GetTemporary(480,270,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
                try
                {
                    var request=new RenderPipeline.StandardRequest{destination=rt};
                    if(!RenderPipeline.SupportsRenderRequest(cam,request))throw new InvalidOperationException("HDRP camera request unavailable");
                    RenderPipeline.SubmitRenderRequest(cam,request);
                }
                finally{RenderTexture.ReleaseTemporary(rt);}
            }
            var body=GetComponent<CharacterController>();var selector=menu.Selector;
            var car=walker.JesseCar;var mesa=walker.MesaCar;
            var cp=car.Position;var mp=mesa.Position;
            var kr=walker.Keys.Model;var kp=kr.position;
            menu.PreviewQuality(low?0:2);menu.PreviewTrace(false);
            menu.Clock.SkipTo(menu.Clock.Now.Date.AddDays(1).AddHours(night?23:14));
            yield return Hold(Vector2.zero,1.2f);
            var baseline=walker.CurrentCheckpoint;
            Pose PoseOfCamera()=>new Pose(cam.transform.position,cam.transform.rotation);
            float Flat(Vector3 a,Vector3 b)=>Vector2.Distance(new Vector2(a.x,a.z),new Vector2(b.x,b.z));
            bool SameCamera(Pose a,Pose b)=>Vector3.Distance(a.position,b.position)<.22f && Quaternion.Angle(a.rotation,b.rotation)<1.1f;
            bool Finite(Vector3 v)=>float.IsFinite(v.x)&&float.IsFinite(v.y)&&float.IsFinite(v.z);
            bool StableWorld()=>Vector3.Distance(car.Position,cp)<.01f && Vector3.Distance(mesa.Position,mp)<.01f &&
                !car.Occupied && !mesa.Occupied && kr && kr.position==kp;
            bool Grounded()=>body && body.enabled && body.isGrounded;
            int ActiveVolumes()
            {
                int n=0;
                foreach(var v in Resources.FindObjectsOfTypeAll<Volume>())
                    if(v && v.gameObject.scene.IsValid() && v.isActiveAndEnabled && v.weight>.0001f) n++;
                return n;
            }
            var gpu=SystemInfo.graphicsDeviceType;
            var backend=menu.Upscaler.ActiveBackend;var initialProvider=ActualUpscaler(cam);
            float fov=cam.fieldOfView, near=cam.nearClipPlane,far=cam.farClipPlane;
            int mask=cam.cullingMask;var aa=hd.antialiasing;
            var af=QualitySettings.anisotropicFiltering;int vol=ActiveVolumes();
            var activePipeline=GraphicsSettings.currentRenderPipeline;
            var initProfile=walker.lighting.profile;
            bool hud=menu.HudVisible;
            bool SettingsRestored()=>menu.GraphicsLevel==(low?0:2) && !menu.RayTracing &&
                menu.HudVisible==hud && hd.antialiasing==aa && menu.Upscaler.ActiveBackend==backend &&
                ActualUpscaler(cam)==initialProvider && QualitySettings.anisotropicFiltering==af &&
                walker.lighting.profile==initProfile && GraphicsSettings.currentRenderPipeline==activePipeline &&
                Mathf.Abs(cam.fieldOfView-fov)<.08f && Mathf.Abs(cam.nearClipPlane-near)<.0008f &&
                Mathf.Abs(cam.farClipPlane-far)<.5f && cam.cullingMask==mask && ActiveVolumes()==vol;
            void Open(bool next,bool commit=true)
            {
                selector.Begin();Check(selector.Active,"actual selector accepts focused on-foot input");
                selector.Move(next?1:-1);selector.End(commit);
            }
            void Finish()
            {
                InputVector=Vector2.zero;walker.TestLook=Vector2.zero;
                Debug.Log($"ABQ CINEMATIC SWITCH complete. Passed = {!failed}; low={low} night={night} actualProvider={initialProvider}");Application.Quit(failed?1:0);
            }
            IEnumerator Settle(){InputVector=Vector2.zero;yield return Hold(Vector2.zero,.48f);yield return new WaitForEndOfFrame();}
            // Avoid PNG encoding during the flight itself. Track readback frames
            // separately; never use their frame times as a GPU benchmark.
            var shots=new List<(string name,Texture2D frame)>();
            void Capture(string name)
            {
                var img=ScreenCapture.CaptureScreenshotAsTexture();
                if(img)shots.Add((name,img));
                else Check(false,"framebuffer unavailable "+name);
            }
            void FlushShots()
            {
                foreach(var s in shots)
                {
                    try {
                        Check(s.frame.width==Screen.width && s.frame.height==Screen.height,s.name+" true presented framebuffer dimensions");
                        WriteUniqueFrame(s.name+".png",s.frame);
                    } finally {Destroy(s.frame);}
                }
                shots.Clear();
            }
            Check(gpu!=GraphicsDeviceType.Null && !who.IsJesse && Grounded() && walker.Interior.At(transform.position)==InteriorKind.Walter,
                "starts Walter at his home on actual GPU");
            Check(!dlss || (backend==UpscalerBackend.DLSS && initialProvider=="DLSS" && menu.Upscaler.HasReducedInput),
                "requested graphics backend actually selected by HDRP: "+initialProvider);
            Check(!walker.SwitchFlightRunning && walker.SwitchFlightPhase=="Idle","no transition in normal gameplay");
            var walterCam=PoseOfCamera();
            Open(true,false);yield return Settle();
            Check(!walker.SwitchFlightRunning && !who.IsJesse && SameCamera(walterCam,PoseOfCamera()),"cancel selector holds original camera/hero");
            if(failed){Finish();yield break;}
            selector.Begin();selector.End(true);yield return Settle();
            Check(!who.IsJesse && !walker.SwitchFlightRunning && SameCamera(walterCam,PoseOfCamera()) && SettingsRestored(),
                "reselecting active hero leaves gameplay and camera unmodified");
            if(quitInFlight)
            {
                Open(true);yield return null;
                Check(walker.SwitchFlightRunning,"real player quits with active flight and temporary effects");
                Finish();yield break;
            }
            // Record per-frame positions even on no-capture passes so transition
            // timings and camera paths can be checked independently from stills.
            IEnumerator Observe(bool target,string label,bool longDistance,bool takeShots,bool injectInput)
            {
                bool record=clip && label=="Walter-to-Jesse";
                var clipIndex=new StringBuilder("filename,realtimeSeconds\n");
                double clipStart=Time.realtimeSinceStartupAsDouble,nextClipAt=clipStart;int clips=0;
                void RecordFrame()
                {
                    if(!record || Time.realtimeSinceStartupAsDouble<nextClipAt)return;
                    var now=Time.realtimeSinceStartupAsDouble;
                    nextClipAt=now+1.0/30;
                    var img=ScreenCapture.CaptureScreenshotAsTexture();
                    if(!img){Check(false,"clip readback unavailable");return;}
                    try
                    {
                        string name="frame-"+(clips++).ToString("D4")+".jpg";
                        string dir=Path.Combine(folder,"FilmFrames");Directory.CreateDirectory(dir);
                        File.WriteAllBytes(Path.Combine(dir,name),img.EncodeToJPG(90));
                        clipIndex.AppendLine(FormattableString.Invariant($"{name},{now-clipStart:F6}"));
                    }finally{Destroy(img);}
                }
                if(record)
                    while(Time.realtimeSinceStartupAsDouble-clipStart<.48){yield return new WaitForEndOfFrame();RecordFrame();}
                var initial=PoseOfCamera();var fromBody=transform.position;
                RenderAuditOptics();
                var renderedStack=HDCamera.GetOrCreate(cam).volumeStack;
                float baseEv=renderedStack.GetComponent<ColorAdjustments>().postExposure.value;
                bool exteriorExposureObserved=false;
                float baseBlur=renderedStack.GetComponent<MotionBlur>().intensity.value;
                float baseVignette=renderedStack.GetComponent<Vignette>().intensity.value;
                var baseDof=renderedStack.GetComponent<DepthOfField>().focusMode.value;
                bool opticsObserved=false;
                var fromHero=who.IsJesse;
                var t0=Time.realtimeSinceStartupAsDouble;
                var trace=new StringBuilder("frame,time,progress,phase,hero,cameraX,cameraY,cameraZ,fov,near,far,avatarX,avatarY,avatarZ,heroViewportX,heroViewportY,heroCameraDepth\n");
                var names=new HashSet<string>();
                var targets=new[]{.04f,.16f,.32f,.48f,.64f,.80f,.94f};
                var sampleNames=new[]{"01-launch","02-roof","03-climb","04-transit","05-inbound","06-descent","07-settle"};
                var lastEye=initial.position;float peak=lastEye.y,travel=0,prev=-1;
                Vector3 landed=Vector3.zero;bool committed=false,finite=true,monotonic=true,immutable=true,secondDenied=false;
                int changes=0,frames=0,k=0;bool old=fromHero;
                if(takeShots) {yield return new WaitForEndOfFrame();Capture(label+"-00-before");}
                Open(target);
                t0=Time.realtimeSinceStartupAsDouble;
                Check(walker.SwitchFlightRunning && who.IsJesse==fromHero,label+" begins a real flight before changing the character");
                double deadline=t0+15;
                while(walker.SwitchFlightRunning && Time.realtimeSinceStartupAsDouble<deadline)
                {
                    yield return new WaitForEndOfFrame();
                    double now=Time.realtimeSinceStartupAsDouble;
                    RecordFrame();
                    if(!walker.SwitchFlightRunning)break;
                    var eye=cam.transform.position;var bodyPos=transform.position;
                    string ph=walker.SwitchFlightPhase;
                    float t=walker.SwitchFlightProgress;
                    if(injectInput && !secondDenied && t>.10f && t<.44f){
                        selector.Begin();secondDenied=!selector.Active;
                        if(selector.Active)selector.End(false);
                    }
                    InputVector=injectInput && t<.28f?Vector2.right:Vector2.zero;
                    if(old!=who.IsJesse){changes++;old=who.IsJesse;}
                    if(who.IsJesse==target && !committed){committed=true;landed=bodyPos;}
                    immutable&=Flat(bodyPos,committed?landed:fromBody)<.045f;
                    monotonic&=t>=prev-.0001f && t>=0 && t<=1;
                    finite&=Finite(eye) && float.IsFinite(cam.fieldOfView);
                    if(t>.28f && t<.72f){
                        RenderAuditOptics();
                        var stack=HDCamera.GetOrCreate(cam).volumeStack;
                        float evShift=stack.GetComponent<ColorAdjustments>().postExposure.value-baseEv;
                        exteriorExposureObserved|=night?evShift>.18f:evShift<-.18f;
                        opticsObserved|=stack.GetComponent<DepthOfField>().focusMode.value==DepthOfFieldMode.Manual &&
                            (Mathf.Abs(stack.GetComponent<MotionBlur>().intensity.value-baseBlur)>.015f ||
                             Mathf.Abs(stack.GetComponent<Vignette>().intensity.value-baseVignette)>.015f);
                    }
                    prev=t;travel+=Vector3.Distance(eye,lastEye);lastEye=eye;peak=Mathf.Max(peak,eye.y);names.Add(ph);frames++;
                    var viewport=cam.WorldToViewportPoint(bodyPos+Vector3.up);
                    trace.AppendLine(FormattableString.Invariant($"{Time.frameCount},{now-t0:F4},{t:F5},{ph},{(who.IsJesse?1:0)},{eye.x:F4},{eye.y:F4},{eye.z:F4},{cam.fieldOfView:F3},{cam.nearClipPlane:F4},{cam.farClipPlane:F2},{bodyPos.x:F4},{bodyPos.y:F4},{bodyPos.z:F4},{viewport.x:F5},{viewport.y:F5},{viewport.z:F3}"));
                    if(takeShots && k<targets.Length && t>=targets[k]){
                        Capture(label+"-"+sampleNames[k]+"-p"+Mathf.RoundToInt(t*100));k++;
                    }
                }
                InputVector=Vector2.zero;
                double duration=Time.realtimeSinceStartupAsDouble-t0;
                File.WriteAllText(Path.Combine(folder,label+"-frames.csv"),trace.ToString());
                Check(!walker.SwitchFlightRunning && walker.SwitchFlightPhase=="Idle" && who.IsJesse==target,
                    label+" hands control to the requested character");
                Check(setPhases() && monotonic && finite && frames>=7 && duration>.25 && duration<12,
                    $"{label} ascent/transit/descent on changing presented frames n={frames} duration={duration:F2}s phases={string.Join(",",names)}");
                bool setPhases()=>names.Contains("Departure") && names.Contains("Transit") && names.Contains("Arrival");
                Check(changes==1 && committed && immutable,label+" single checkpoint handoff; buffered movement did not drift");
                Check(exteriorExposureObserved,label+" exterior HDRP exposure changes in the intended day or night direction");
                Check(opticsObserved,label+" actually blends temporary optics into the player HDCamera volume stack");
                if(injectInput)Check(secondDenied,label+" rejects a second selector while moving");
                float required=longDistance?15f:.90f;
                Check(peak-Mathf.Max(initial.position.y,cam.transform.position.y)>required &&
                    travel>required*1.6f,$"{label} actual camera rose above both endpoints: peak={peak:F1} travel={travel:F1}");
                if(takeShots)Check(k==targets.Length,label+" complete seven distinct in-flight frames "+k);
                if(record)
                {
                    double end=Time.realtimeSinceStartupAsDouble+.65;
                    while(Time.realtimeSinceStartupAsDouble<end){yield return new WaitForEndOfFrame();RecordFrame();}
                    File.WriteAllText(Path.Combine(folder,"FilmFrames","times.csv"),clipIndex.ToString());
                    Check(clips>=14,"real continuous capture contains distinct rendered game frames: "+clips);
                }
                yield return Settle();
                if(takeShots){Capture(label+"-08-gameplay");FlushShots();}
                RenderAuditOptics();
                var after=HDCamera.GetOrCreate(cam).volumeStack;
                Check(Mathf.Abs(after.GetComponent<ColorAdjustments>().postExposure.value-baseEv)<.001f &&
                    Mathf.Abs(after.GetComponent<MotionBlur>().intensity.value-baseBlur)<.001f &&
                    Mathf.Abs(after.GetComponent<Vignette>().intensity.value-baseVignette)<.001f &&
                    after.GetComponent<DepthOfField>().focusMode.value==baseDof,label+" HDRP camera stack restores original blur, vignette and focus mode");
                Check(SettingsRestored() && Grounded() && StableWorld(),label+" restores gameplay FOV/clips, HUD config, quality, AA, provider and volume ownership");
                Debug.Log($"ABQ CINEMATIC END {label} realDuration={duration:F3} frameCount={frames} peakWorldY={peak:F2} eye={cam.transform.position:F2} destination={transform.position:F2} FOV={cam.fieldOfView:F2} near={cam.nearClipPlane:F3} far={cam.farClipPlane:F1} activeVolumes={ActiveVolumes()}/{vol}");
            }
            yield return Observe(true,"Walter-to-Jesse",true,visuals,true);
            Check(who.IsJesse && walker.Interior.At(transform.position)==InteriorKind.Jesse &&
                Flat(transform.position,baseline.Position)>1000,"first Jesse switch lands inside his actual distant home");
            if(failed){Finish();yield break;}
            var jesseHome=walker.CurrentCheckpoint;
            yield return Observe(false,"Jesse-to-Walter",true,visuals,false);
            Check(!who.IsJesse && Flat(transform.position,baseline.Position)<.05f && SameCamera(PoseOfCamera(),walterCam),
                "return lands in Walter home with original camera orbit");
            if(failed){Finish();yield break;}
            // Both heroes are now remembered, so put Walter at a supported
            // real exterior by Jesse's house. Only this fixture relocation is
            // synthetic; subsequent switches use the production selector.
            var rt=GameObject.Find("Jesse Pinkman house site").transform;
            var yard=rt.TransformPoint(new Vector3(-4.70f,-.04f,-4.50f));
            yield return Place(yard.x,yard.z,119,yard.y);walker.SetOrbit(119,17,1.75f);yield return Settle();
            var outside=walker.CurrentCheckpoint;var outsideCam=PoseOfCamera();
            Check(Grounded() && walker.Interior.At(transform.position)==InteriorKind.Outside && Flat(outside.Position,jesseHome.Position)<16,
                "nearby outside-to-inside fixture is truly grounded close to the target");
            yield return Observe(true,"Near-yard-to-house",false,visuals,false);
            Check(who.IsJesse && Flat(transform.position,jesseHome.Position)<.05f,"nearby flight restores Jesse inside");
            if(failed){Finish();yield break;}
            Open(false);yield return null;menu.TestPhoneKey=KeyCode.Space;yield return null;yield return Settle();
            Check(!who.IsJesse && !walker.SwitchFlightRunning && Flat(transform.position,outside.Position)<.05f && SameCamera(PoseOfCamera(),outsideCam) && SettingsRestored(),
                "skip before midpoint commits requested hero and restores exterior orbit");
            Open(true);yield return null;menu.TestPhoneKey=KeyCode.Escape;yield return null;
            Check(who.IsJesse && menu.Paused && !walker.SwitchFlightRunning && Time.timeScale==0,
                "pausing mid-flight finishes on intended hero and owns input");
            menu.SetPaused(false);yield return Settle();
            Check(!menu.Paused && Time.timeScale>.99f && Grounded() && SettingsRestored(),"resume restores game camera and unscaled input");
            Open(false);
            double until=Time.realtimeSinceStartupAsDouble+12;
            while(walker.SwitchFlightRunning && !(!who.IsJesse && walker.SwitchFlightProgress>.57f) && Time.realtimeSinceStartupAsDouble<until)yield return null;
            bool midpoint=walker.SwitchFlightRunning && !who.IsJesse;walker.SkipSwitchFlight();yield return Settle();
            Check(midpoint && !who.IsJesse && Flat(transform.position,outside.Position)<.05f && SettingsRestored(),"skip after midpoint does not commit twice");
            Open(true);yield return null;
            walker.Health.VehicleTraumaDose(1000);
            yield return null;yield return null;
            Check(walker.Health.Dead && !who.IsJesse && !walker.SwitchFlightRunning,"death before midpoint aborts without resurrecting or changing the dying actor");
            yield return new WaitForSecondsRealtime(4.9f);yield return Settle();
            Check(!walker.Health.Dead && !who.IsJesse && walker.Interior.At(transform.position)==InteriorKind.Walter && SettingsRestored() && Grounded(),"normal death recovery restores Walter and camera after interruption");
            var before=transform.position;yield return Hold(Vector2.right,.23f);yield return Settle();
            Check(Flat(before,transform.position)>.025f,"real controller accepts fresh movement after flight cleanup");
            // Death on the other side of the checkpoint handover belongs to
            // the new hero; finishing the camera must never revive the actor.
            Open(true);until=Time.realtimeSinceStartupAsDouble+12;
            while(walker.SwitchFlightRunning && (!who.IsJesse || walker.SwitchFlightProgress<.57f) && Time.realtimeSinceStartupAsDouble<until)yield return null;
            bool reached=walker.SwitchFlightRunning && who.IsJesse;
            walker.Health.VehicleTraumaDose(1000);yield return null;yield return null;
            Check(reached && who.IsJesse && walker.Health.Dead && !walker.SwitchFlightRunning,"death after handoff aborts on the new hero without another switch");
            yield return new WaitForSecondsRealtime(4.9f);yield return Settle();
            Check(who.IsJesse && !walker.Health.Dead && Grounded() && walker.Interior.At(transform.position)==InteriorKind.Jesse && SettingsRestored() && StableWorld(),
                "interrupted destination hero respawns normally at his own home with unchanged parked cars");
            Finish();
        }
    }
}
