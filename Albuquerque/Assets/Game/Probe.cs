using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using System.Collections;
using System.IO;
using System;

namespace ABQ
{
    // Opt-in player smoke test. No files are written in a normal game.
    [DefaultExecutionOrder(100)]
    public sealed partial class Probe:MonoBehaviour
    {
        public static readonly bool Active=Array.IndexOf(Environment.GetCommandLineArgs(), "-abqTest")>=0;
        internal static readonly bool Comms=Active && Array.IndexOf(Environment.GetCommandLineArgs(), "-abqComms")>=0;
        internal static readonly bool MeasureVehicles=Active && Array.IndexOf(Environment.GetCommandLineArgs(), "-abqVehicleMass")>=0;
        static readonly bool Tour=Active && Array.IndexOf(Environment.GetCommandLineArgs(), "-abqHouse")>=0;
        static readonly bool Outside=Active && Array.IndexOf(Environment.GetCommandLineArgs(), "-abqOutside")>=0;
        public static bool UseHatch, Jump, ToggleQuiet;
        static readonly bool Movement=Active && Array.IndexOf(Environment.GetCommandLineArgs(), "-abqMovement")>=0;
        public static Vector2 InputVector;
        internal static bool CapturingHead { get; private set; }
        Walk walker;
        bool followingStride;
        Pose gameplayPose;
        bool failed;
        // An explicitly separate run may continue nonvisual assertions where a
        // hidden Win32 player exposes no composited swap chain. Strict legacy
        // screen tests remain unchanged unless this flag is present.
        internal static bool AuditLogicOnly=>Active && Array.IndexOf(Environment.GetCommandLineArgs(), "-abqAuditLogic")>=0;
        bool lastUiReadbackMissing;
        string folder;
        static bool FrameMetrics => Active && Array.IndexOf(Environment.GetCommandLineArgs(), "-abqFrameMetrics")>=0;

        void OnEnable() => Application.logMessageReceived += RecordError;
        void OnDisable() => Application.logMessageReceived -= RecordError;
        void RecordError(string message, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Assert || type == LogType.Exception)
                failed = true;
        }

        // The original DX12-only build could finish the route with a solid magenta frame.
        static bool HasPicture(Texture2D frame)
        {
            float light = 0, dark = 1;
            // Sample densely enough to hit the narrow buttons in the exit prompt.
            const int columns=64, rows=48;
            int pink = 0;
            for (int y = 1; y <= rows; y++)
                for (int x = 1; x <= columns; x++)
                {
                    Color pixel = frame.GetPixel(x * frame.width / (columns+1), y * frame.height / (rows+1));
                    if (pixel.r > .95f && pixel.g < .05f && pixel.b > .95f) pink++;
                    light = Mathf.Max(light, pixel.grayscale);
                    dark = Mathf.Min(dark, pixel.grayscale);
                }
            return pink < columns*rows/48 && light - dark > .05f;
        }

        void Check(bool ok,string label)
        {
            if(ok) Debug.Log($"ABQ TEST PASS {label}");
            else
            {
                failed=true;
                Debug.LogError($"ABQ TEST FAIL {label} avatar={transform.position}");
            }
        }

        IEnumerator Snap(string name)
        {
            for(int i=0;i<14;i++)yield return null;
            yield return new WaitForEndOfFrame();
            SaveFrame(name);
            if(lastUiReadbackMissing && AuditLogicOnly && walker.view.isActiveAndEnabled && !walker.menu.Paused)
                yield return CaptureActualCamera(name+"_Offscreen");
        }

        // Start and Cast have the same camera pose. Vertical contrast survives
        // the blur and tint but reverses sign if the captured frame is inverted.
        readonly float[] contrast=new float[15*7];
        void CheckBackdrop(Texture2D tex,bool reference)
        {
            int k=0;
            float score=0;
            for(int i=3;i<=17;i++)
                for(int j=3;j<=9;j++)
                {
                    int x=i*tex.width/20,y=j*tex.height/20;
                    float delta=tex.GetPixel(x,y).grayscale-tex.GetPixel(x,tex.height-1-y).grayscale;
                    if(reference)contrast[k]=delta;
                    else score+=delta*contrast[k];
                    ++k;
                }
            if(!reference)Check(score>0,$"selector orientation score={score:F3}");
        }

        void SaveFrame(string name)
        {
            // QA-only alternative readback method for a hidden player window.
            // Do not call camera-only fallback here: the actual UI pixels are
            // required by map/title image checks, and an empty frame must fail.
            lastUiReadbackMissing=false;
            var tex=ScreenCapture.CaptureScreenshotAsTexture();
            if ((!tex || !HasPicture(tex)) && Array.IndexOf(Environment.GetCommandLineArgs(), "-abqAuditCapture")>=0)
            {
                var rt=RenderTexture.GetTemporary(Screen.width,Screen.height,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
                var prior=RenderTexture.active;
                Texture2D alternate=null;
                try
                {
                    ScreenCapture.CaptureScreenshotIntoRenderTexture(rt);
                    RenderTexture.active=rt;
                    alternate=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
                    alternate.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);
                    alternate.Apply(false);
                    if(HasPicture(alternate)){if(tex)Destroy(tex);tex=alternate; alternate=null;}
                }
                finally{RenderTexture.active=prior;RenderTexture.ReleaseTemporary(rt);if(alternate)Destroy(alternate);}
            }
            if(!tex)
            {
                if(AuditLogicOnly){LogMissingUi(name);return;}
                Check(false,name+" screenshot");
                return;
            }
            try
            {
                bool visible=HasPicture(tex);
                if(!visible && AuditLogicOnly){LogMissingUi(name);return;}
                Check(visible, name+" rendering");
                if(!visible)
                {
                    WriteUniqueFrame(name+".invalid.png",tex);
                    return;
                }
                if(name is "Start" or "Cast")CheckBackdrop(tex,name=="Start");
                if(name is "Weapons" or "Items" or "JesseItems")
                {
                    // Ignore cards, labels and portraits. A black capture with bright UI
                    // passes HasPicture even if no part of the actual room is visible.
                    float min = 1, max = 0;
                    for (int row = 2; row <= 8; row++)
                        foreach (int x in new[] {1, 2, 3, 4, 5, 6})
                        {
                            float light = tex.GetPixel(tex.width*x/24, tex.height*row/10).grayscale;
                            min = Mathf.Min(min, light);
                            max = Mathf.Max(max, light);
                        }
                    Check(max-min > .08f, $"{name} scene visible behind wheel, contrast={max-min:F2}");
                }
                WriteUniqueFrame(name+".png",tex);
            }
            catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException)
            {
                Check(false,name+" screenshot: "+ex.Message);
            }
            finally { Destroy(tex); }
            Debug.Log($"ABQ TEST {name} avatar={transform.position} camera={walker.view.transform.position} frame={Time.frameCount}");
        }

        void LogMissingUi(string name)
        {
            lastUiReadbackMissing=true;
            Debug.LogWarning("ABQ UI PIXEL CHECK NOT RUN (hidden swap chain) "+name);
            var backdrop=walker.menu.AuditTitleBackdrop;
            if(!backdrop || !backdrop.IsCreated())return;
            var prior=RenderTexture.active;
            Texture2D title=null;
            try
            {
                RenderTexture.active=backdrop;
                title=new Texture2D(backdrop.width,backdrop.height,TextureFormat.RGB24,false);
                title.ReadPixels(new Rect(0,0,backdrop.width,backdrop.height),0,0);title.Apply(false);
                // Smoke shader output only. Do not pass off as a composited menu.
                WriteUniqueFrame(name+".title-backdrop.png",title);
                Debug.Log("ABQ TITLE BACKDROP readback (no IMGUI) "+name);
            }
            finally{RenderTexture.active=prior;if(title)Destroy(title);}
        }

        void WriteUniqueFrame(string filename,Texture2D frame)
        {
            byte[] png=frame.EncodeToPNG();
            if(png==null || png.Length==0)throw new IOException("Empty encoded QA frame: "+filename);
            // Never replace a successful screenshot from another run or test.
            using var file=new FileStream(Path.Combine(folder,filename),FileMode.CreateNew,FileAccess.Write);
            file.Write(png,0,png.Length);
        }

        IEnumerator CaptureActualCamera(string name)
        {
            if(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)
            { Check(false,name+" cannot capture Null graphics device"); yield break; }
            var cam=walker.view;
            var rt=RenderTexture.GetTemporary(Mathf.Max(640,Screen.width),Mathf.Max(360,Screen.height),
                24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            var prior=RenderTexture.active;
            Texture2D frame=null;
            try
            {
                var request=new RenderPipeline.StandardRequest{destination=rt};
                if(!RenderPipeline.SupportsRenderRequest(cam,request))
                { Check(false,name+" HDRP player camera render request unavailable"); yield break; }
                bool rendered=true;
                for(int sample=0;sample<6;sample++)
                {
                    yield return null;
                    try { RenderPipeline.SubmitRenderRequest(cam,request); }
                    catch(Exception ex) { Check(false,name+" camera request: "+ex.Message); rendered=false; }
                    if(!rendered)break;
                }
                if(!rendered)yield break;
                try
                {
                    RenderTexture.active=rt;
                    frame=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
                    frame.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);frame.Apply(false);
                    bool picture=HasPicture(frame);
                    Check(picture,name+" actual HDRP player camera rendering (UI excluded)");
                    WriteUniqueFrame(name+(picture?".camera.png":".camera.invalid.png"),frame);
                    Debug.Log($"ABQ CAMERA CAPTURE {name} eye={cam.transform.position} rotation={cam.transform.rotation} "+
                        $"size={rt.width}x{rt.height} fov={cam.fieldOfView} UI excluded");
                }
                catch(Exception ex) { Check(false,name+" camera readback/file: "+ex.Message); }
            }
            finally
            {
                RenderTexture.active=prior;
                if(frame)Destroy(frame);
                RenderTexture.ReleaseTemporary(rt);
            }
        }

        static string P95(double[] samples,int n)
        {
            if(n<12)return "unavailable";
            Array.Sort(samples,0,n);
            return samples[Mathf.CeilToInt(.95f*n)-1].ToString("F2",System.Globalization.CultureInfo.InvariantCulture);
        }

        static void TakeTiming(double value,double[] samples,ref int count)
        {
            if(value>0 && !double.IsNaN(value) && !double.IsInfinity(value) && count<samples.Length)
                samples[count++]=value;
        }

        IEnumerator SampleFrames(string name,float durationMs,int maxSamples)
        {
            // FrameTimingStats is enabled only on the opt-in QA build. This
            // captures actual CPU/GPU timings if the active backend exposes them.
            bool timing=FrameMetrics && FrameTimingManager.IsFeatureEnabled() &&
                SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null;
            var ms=new float[maxSamples];
            double[] cpu=timing?new double[maxSamples]:null, main=timing?new double[maxSamples]:null,
                render=timing?new double[maxSamples]:null, gpu=timing?new double[maxSamples]:null;
            var latest=timing?new FrameTiming[1]:null;
            int n=0, cn=0, mn=0, rn=0, gn=0;
            ulong lastStamp=0;
            float sum=0;
            // Do not include an immediately preceding screenshot readback.
            yield return null;
            while(n<ms.Length && (sum<durationMs || n<12))
            {
                if(timing)FrameTimingManager.CaptureFrameTimings();
                yield return null;
                ms[n]=1000f*Time.unscaledDeltaTime;
                sum+=ms[n++];
                if(!timing || FrameTimingManager.GetLatestTimings(1,latest)==0)continue;
                var ft=latest[0];
                // The driver can return the same completed frame more than once.
                // Count only fresh, nonzero timestamps rather than inventing data.
                if(ft.frameStartTimestamp==0 || ft.frameStartTimestamp==lastStamp)continue;
                lastStamp=ft.frameStartTimestamp;
                TakeTiming(ft.cpuFrameTime,cpu,ref cn);
                TakeTiming(ft.cpuMainThreadFrameTime,main,ref mn);
                TakeTiming(ft.cpuRenderThreadFrameTime,render,ref rn);
                TakeTiming(ft.gpuFrameTime,gpu,ref gn);
            }
            Array.Sort(ms,0,n);
            if(FrameMetrics)
            {
                int tail=Mathf.CeilToInt(n*.01f);
                float slow=0;
                for(int i=n-tail;i<n;i++)slow+=ms[i];
                Debug.Log(FormattableString.Invariant($"PIERMONT SAMPLE {name} p50={ms[n/2]:F3} p99={ms[Mathf.CeilToInt(.99f*n)-1]:F3} low1={1000*tail/slow:F2} worst={ms[n-1]:F3}"));
            }
            Debug.Log(FormattableString.Invariant($"ABQ TEST frames {name} quality={walker.menu.GraphicsLevel} DXR={walker.menu.RayTracing} n={n} mean={sum/n:F2}ms p95={ms[Mathf.CeilToInt(.95f*n)-1]:F2}ms elapsed={sum:F0}ms"));
            if(FrameMetrics)
            {
                if(!timing)Debug.Log("ABQ PERF "+name+" CPU/GPU timings unavailable");
                else Debug.Log($"ABQ PERF {name} cpuFrameP95={P95(cpu,cn)} nCpu={cn} "+
                    $"mainP95={P95(main,mn)} nMain={mn} renderP95={P95(render,rn)} nRender={rn} "+
                    $"gpuP95={P95(gpu,gn)} nGpu={gn}");
            }
        }

        IEnumerator Measure(string name)
        {
            yield return Snap(name);
            yield return SampleFrames(name,FrameMetrics?6000f:2000f,FrameMetrics?3600:360);
        }

        // Controlled renderer A/B only: real in-player cameras and complete
        // geometry, but no walking/vehicle variability between comparisons.
        IEnumerator FixedPerformance()
        {
            if(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)
            { Check(false,"fixed performance requires a real GPU");Application.Quit(1);yield break; }
            var cam=walker.view;
            var original=new Pose(cam.transform.position,cam.transform.rotation);
            float fov=cam.fieldOfView;
            bool walking=walker.enabled, head=CapturingHead;
            int vSync=QualitySettings.vSyncCount, target=Application.targetFrameRate;
            var stations=new[]{
                (name:"PerfHouse",eye:new Vector3(2.29f,1.725f,-3.76f),angles:new Vector3(9,-28,0)),
                (name:"PerfStreetEast",eye:new Vector3(0,1.75f,-22),angles:new Vector3(0,90,0)),
                (name:"PerfStreetWest",eye:new Vector3(18,1.75f,-22),angles:new Vector3(0,-90,0)),
                (name:"PerfStreetNorth",eye:new Vector3(0,1.75f,-22),angles:Vector3.zero),
                (name:"PerfYardEast",eye:new Vector3(10,1.75f,11),angles:new Vector3(0,90,0)),
                (name:"PerfYardSouth",eye:new Vector3(10,1.75f,17),angles:new Vector3(0,180,0))
            };
            try
            {
                // Both A/B builds use the same in-game day/time and the same
                // exact sky input, independently of startup/frame-time drift.
                var fixedTime=walker.menu.Clock.Now.Date.AddDays(1).AddHours(14);
                walker.menu.Clock.SkipTo(fixedTime);
                yield return Hold(Vector2.zero,2f);
                walker.enabled=false;CapturingHead=true;
                walker.Sky.Advance(14*60,transform.position,1f);
                if(RenderPipelineManager.currentPipeline is HDRenderPipeline pipeline)
                    pipeline.RequestSkyEnvironmentUpdate();
                Debug.Log($"ABQ FIXED PERF clock={fixedTime:O} skyMinutes=840 actualClock={walker.menu.Clock.Now:O}");
                QualitySettings.vSyncCount=0;Application.targetFrameRate=-1;
                cam.fieldOfView=61;
                foreach(var station in stations)
                {
                    cam.transform.SetPositionAndRotation(station.eye,Quaternion.Euler(station.angles));
                    HDCamera.GetOrCreate(cam).Reset();
                    yield return new WaitForSecondsRealtime(2.5f);
                    yield return CaptureActualCamera(station.name);
                    yield return new WaitForSecondsRealtime(1.5f);
                    if(Array.IndexOf(Environment.GetCommandLineArgs(),"-piermontRender")>=0)
                        yield return RenderStation(station.name);
                    else yield return SampleFrames(station.name,8000f,6000);
                }
            }
            finally
            {
                cam.transform.SetPositionAndRotation(original.position,original.rotation);
                cam.fieldOfView=fov;HDCamera.GetOrCreate(cam).Reset();
                walker.enabled=walking;CapturingHead=head;
                QualitySettings.vSyncCount=vSync;Application.targetFrameRate=target;
            }
            Debug.Log($"ABQ FIXED PERF complete. Passed = {!failed}");
            Application.Quit(failed?1:0);
        }

        // Probe timers consume true elapsed time, not Walk's integration step cap.
        // Slow frames must not silently stretch a QA deadline.
        static float Step => Time.unscaledDeltaTime;

        IEnumerator Hold(Vector2 input,float seconds)
        {
            InputVector=input;
            for(float t=0;t<seconds;t+=Step)yield return null;
        }

        // Walk with the normal controller, braking just before each doorway.
        // A stalled route must terminate even when the game clock is paused.
        Vector2 Position => new Vector2(transform.position.x,transform.position.z);
        bool blocked;
        IEnumerator Visit(float x,float z,string shot=null,float yaw=0,float pitch=13)
        {
            if(blocked)yield break;
            Vector2 goal=new Vector2(x,z);
            float timeout=2+(goal-Position).magnitude*(transform.position.y<-.5f?2:1);
            while((goal-Position).sqrMagnitude>.13f*.13f && timeout>0)
            {
                InputVector=(goal-Position).normalized;
                yield return null;
                timeout-=Step;
            }
            yield return Hold(Vector2.zero,.21f);
            blocked=(goal-Position).sqrMagnitude>.18f*.18f;
            Check(!blocked,$"route {goal} {shot} reached={Position}");
            if(blocked || shot==null)yield break;
            float floor=shot is "Crawl" or "Vent"?-1.38f:shot=="Hatch"?.13f:Outside || shot=="Garage"?0:.13f;
            Check(Mathf.Abs(transform.position.y-floor)<.055f,$"{shot} floor y={transform.position.y:F3}");
            var cam=walker.view;
            cam.transform.GetPositionAndRotation(out var pos,out var rot);
            int mask=cam.cullingMask;
            float fov=cam.fieldOfView;
            walker.enabled=false;
            try
            {
                CapturingHead=true;
                cam.cullingMask=mask&~(1<<8);
                cam.fieldOfView=71;
                cam.transform.SetPositionAndRotation(transform.position+Vector3.up*(floor<0?.74f:1.54f),Quaternion.Euler(pitch,yaw,0));
                yield return Snap(shot);
            }
            finally
            {
                cam.transform.SetPositionAndRotation(pos,rot);
                cam.cullingMask=mask;
                cam.fieldOfView=fov;
                CapturingHead=false;
                walker.enabled=true;
            }
        }

        IEnumerator CrossHatch(bool descend)
        {
            if(blocked)yield break;
            Check(walker.menu.HatchHint!=null,"hatch prompt");
            UseHatch=true;
            yield return null;
            UseHatch=false;
            yield return Hold(Vector2.zero,descend?1.33f:1.04f);
            yield return Snap(descend?"Shaft":"Climb");
            if(descend)
            {
                var before=transform.position;
                walker.menu.SetPaused(true);
                try
                {
                    for(int i=0;i<5;i++)yield return null;
                    Check(walker.menu.UsingHatch && transform.position==before,"pause in hatch");
                }
                finally { walker.menu.SetPaused(false); }
            }
            yield return Hold(Vector2.zero,descend?1.56f:1.86f);
            var controller=GetComponent<CharacterController>();
            blocked=!controller.enabled || Mathf.Abs(transform.position.y-(descend?-1.38f:.13f))>.05f;
            Check(!blocked && controller.isGrounded && !walker.menu.UsingHatch,
                $"hatch descent={descend} floor={transform.position.y:F3}");
            yield return Snap(descend?"Below":"Return");
            walker.SetOrbit(0,8,2.31f);
        }

        IEnumerator OutsideTour()
        {
            walker.SetOrbit(0,8,2.31f);
            yield return Visit(1.81f,-2.36f);
            yield return Visit(1.81f,3.54f);
            yield return Visit(1.56f,5.63f);
            yield return Visit(.87f,5.73f);
            yield return Visit(.87f,7.92f,"Terrace",-74,7);
            yield return Visit(.87f,9.85f);
            yield return Visit(2.94f,10.48f,"Pool",67,10);
            if(!blocked)
            {
                walker.SetOrbit(70,13,2.25f);
                yield return Snap("PoolWalk");
                yield return Measure("Deck");
                walker.menu.SetPaused(true);
                try { yield return Snap("Plot"); }
                finally { walker.menu.SetPaused(false); }
                walker.SetOrbit(0,8,2.31f);
            }
            yield return Visit(2.86f,12.46f);
            yield return Hold(Vector2.zero,.21f);
            yield return Visit(2.83f,12.47f);
            yield return Visit(2.83f,10.56f);
            yield return Visit(2.90f,9.21f);
            yield return Visit(15.87f,9.21f);
            yield return Visit(15.87f,15.78f,"Rear",-120,6);
            yield return Visit(15.87f,9.21f);
            yield return Visit(2.90f,9.21f);
            yield return Visit(2.83f,10.56f);
            yield return Visit(-4.42f,10.56f);
            yield return Visit(-4.42f,-8.6f);
            yield return Visit(-3.48f,-8.6f);
            yield return Visit(-3.48f,-16.3f);
            yield return Visit(4.09f,-16.3f,"Front",6,-6);
            yield return Visit(9.23f,-16.3f,"Drive",-24,-6);
            yield return Visit(4.02f,-9.6f,"GarageFront",38,-12);
            yield return Visit(3.83f,-3.45f);
            yield return Visit(1.81f,-3.45f,"Entry",92,4);
            yield return Visit(1.81f,1.84f);
            yield return Visit(16.87f,1.84f,"Hatch",80,54);
            yield return CrossHatch(true);
            if(blocked)yield break;
            walker.menu.SetPaused(true);
            try { yield return Snap("CrawlMap"); }
            finally { walker.menu.SetPaused(false); }
            var selector=walker.menu.Selector;
            var crawl=walker.CurrentCheckpoint;
            selector.Begin();
            selector.Move(1);
            selector.End(true);
            Check(GetComponent<Cast>().IsJesse && !walker.CurrentCheckpoint.Below &&
                Vector3.Distance(transform.position,crawl.Position)>1000f,"crawl character change enters Jesse's home");
            yield return Hold(Vector2.zero,.4f);
            selector.Begin();selector.Move(-1);selector.End(true);
            yield return Hold(Vector2.zero,.4f);
            Check(!GetComponent<Cast>().IsJesse && walker.CurrentCheckpoint.Below &&
                Vector3.Distance(transform.position,crawl.Position)<.09f,"Walter returns to exact crawl checkpoint");
            yield return Visit(15.7f,2,"Crawl",-90,6);
            walker.SetOrbit(-90,8,1.56f);
            yield return Snap("LowPassage");
            walker.SetOrbit(0,8,2.31f);
            yield return Visit(17.39f,2,"Vent",0,3);
            yield return CrossHatch(false);
            Check(!GetComponent<Cast>().IsJesse && !walker.CurrentCheckpoint.Below,
                "Walter exits crawlspace after returning from Jesse");
            yield return Visit(15.36f,1.84f);
            // Complete the loop in the other direction, along the bedroom side.
            yield return Visit(1.81f,1.84f);
            yield return Visit(1.81f,-3.45f);
            yield return Visit(3.96f,-3.45f);
            yield return Visit(3.96f,-10.65f);
            // The original straight route now intersects the legitimately
            // parked Mesa (x7.33,z-12.52). Walk around its rear via the
            // existing clear frontage instead of bypassing the real hull.
            yield return Visit(4.09f,-16.3f);
            yield return Visit(9.23f,-16.3f);
            yield return Visit(9.23f,-10.65f);
            yield return Visit(19.98f,-10.65f);
            yield return Visit(19.98f,9.20f);
            yield return Visit(2.84f,9.20f);
            yield return Visit(2.84f,8.35f);
            yield return Visit(.87f,8.35f);
            yield return Visit(.87f,5.72f);
            yield return Visit(1.56f,5.63f);
            if(!blocked)Check(transform.position.y>.1f,"return through patio");
        }

        IEnumerator HouseTour()
        {
            walker.SetOrbit(0,8,2.31f);
            yield return Visit(1.81f,3.54f,"Dining",-58);
            // Maximum boom at a steep angle must stay below the ceiling.
            walker.SetOrbit(0,54,2.48f);
            yield return new WaitForEndOfFrame();
            Check(walker.view.transform.position.y<2.8f,"ceiling clearance");
            walker.SetOrbit(0,8,2.31f);
            yield return Visit(4.56f,3.68f,"Breakfast",23);
            yield return Visit(4.56f,1.84f,"Hall",90,5);
            // The recessed front porch occupies the old aisle. Follow the
            // walkway around its corner, past the shelving, into the garage bay.
            yield return Visit(4.56f,-1.34f);
            yield return Visit(6.88f,-1.34f);
            yield return Visit(6.88f,-4.65f,"Garage",-7,7);
            yield return Visit(6.88f,-1.34f);
            yield return Visit(4.56f,-1.34f);
            yield return Visit(4.56f,1.84f);
            yield return Visit(8.83f,1.84f,"Fridge",42,7);
            yield return Visit(8.83f,3.39f,"Kitchen",15);
            yield return Visit(8.83f,1.84f);
            yield return Visit(11.985f,1.84f,"Gallery",-90,5);
            yield return Visit(11.985f,.42f,"Nursery",180);
            yield return Visit(11.985f,1.84f);
            yield return Visit(12.475f,1.84f);
            yield return Visit(12.475f,3.56f,"Bedroom",23);
            yield return Visit(15.48f,3.61f);
            // The wardrobe and the vanity project into the respective doorways.
            yield return Visit(16.03f,3.51f);
            yield return Visit(16.67f,3.68f,"Wardrobe",117,10);
            yield return Visit(16.03f,3.51f);
            yield return Visit(15.4f,3.53f);
            yield return Visit(15.4f,5.18f);
            yield return Visit(16.51f,5.18f,"Bathroom",47,14);
            yield return Visit(16.51f,5.18f,"Vanity",128,12);
            yield return Visit(15.4f,5.18f);
            yield return Visit(15.4f,3.66f);
            yield return Visit(12.475f,3.66f);
            yield return Visit(12.475f,1.84f);
            yield return Visit(16.34f,1.84f,"Utility",86,15);
            yield return Visit(17.23f,1.84f);
            yield return Visit(17.23f,-.18f,"Junior",-167,16);
            if(blocked)yield break;
            walker.SetOrbit(-161,11,1.75f);
            yield return Snap("HouseHud");
            walker.menu.SetPaused(true);
            try { yield return Snap("HouseMap"); }
            finally { walker.menu.SetPaused(false); }
        }

        IEnumerator Reverse()
        {
            float start=transform.position.z;
            bool smooth=transform.forward.z>.98f, braked=false;
            InputVector=Vector2.down;
            float peak=0;
            for(float t=0;t<1.35f;t+=Step)
            {
                float yaw=transform.eulerAngles.y;
                float z=transform.position.z;
                yield return null;
                float angle=Mathf.Abs(Mathf.DeltaAngle(yaw,transform.eulerAngles.y));
                smooth &= angle<=(t==0?320f:460f)*Step+.05f;
                if(Step>0 && Mathf.Abs(transform.position.z-z)<.2f*Step)braked=true;
                if(Step>0) peak=Mathf.Max(peak,angle/Step);
            }
            float travel=start-transform.position.z;
            Check(smooth && braked && transform.forward.z<-.98f && travel>.3f,
                $"W-S turn peak={peak:F1} deg/s braked={braked} travel={travel:F2}m");
        }

        void FrameDetail(Vector3 target, float yaw, float elevation, float distance)
        {
            var direction = transform.rotation * Quaternion.Euler(-elevation, yaw, 0) * Vector3.forward;
            walker.view.transform.SetPositionAndRotation(transform.TransformPoint(target) + distance * direction,
                Quaternion.LookRotation(-direction));
        }

        void FrameShirt(float yaw, float elevation, float height)
        {
            float distance = .82f * Mathf.Max(1f, 1.65f / walker.view.aspect);
            FrameDetail(Vector3.up * height, yaw, elevation, distance);
        }

        void LateUpdate()
        {
            if (!followingStride) return;
            walker.view.transform.GetPositionAndRotation(out gameplayPose.position, out gameplayPose.rotation);
            FrameShirt(180f, 12f, 1.39f);
        }

        // Sample every rendered frame, including the transitions. The test
        // does not move the player or supply any camera input during this cycle.
        IEnumerator CheckPhoneCamera()
        {
            var view = walker.view;
            var phone = walker.menu.Phone;
            view.transform.GetPositionAndRotation(out var position, out var rotation);
            float fov = view.fieldOfView;
            float drift = 0f, turn = 0f, zoom = 0f;
            var cast = GetComponent<Cast>();
            var layers = new System.Collections.Generic.List<(SkinnedMeshRenderer mesh, int focus, int breath)>();
            if (cast.IsJesse)
                foreach (var mesh in transform.Find("Jesse").GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    int focus = mesh.sharedMesh.GetBlendShapeIndex("JPFocus");
                    int breath = mesh.sharedMesh.GetBlendShapeIndex("JPBreath");
                    if (focus >= 0 && breath >= 0) layers.Add((mesh, focus, breath));
                }
            float minBreath = 100, maxBreath = 0, peakFocus = 0, lastFocus = 0;
            bool matched = true;
            int samples = 0;
            var endOfFrame = new WaitForEndOfFrame();
            foreach (bool opening in new[] { true, false })
            {
                phone.Toggle();
                float end = Time.time + (opening ? .69f : .52f);
                do
                {
                    yield return endOfFrame;
                    if (layers.Count == 2)
                    {
                        var a = layers[0];
                        var b = layers[1];
                        lastFocus = a.mesh.GetBlendShapeWeight(a.focus);
                        float weight = a.mesh.GetBlendShapeWeight(a.breath);
                        matched &= Mathf.Abs(lastFocus - b.mesh.GetBlendShapeWeight(b.focus)) < .001f
                                && Mathf.Abs(weight - b.mesh.GetBlendShapeWeight(b.breath)) < .001f;
                        peakFocus = Mathf.Max(peakFocus, lastFocus);
                        minBreath = Mathf.Min(minBreath, weight);
                        maxBreath = Mathf.Max(maxBreath, weight);
                    }
                    drift = Mathf.Max(drift, Vector3.Distance(position, view.transform.position));
                    turn = Mathf.Max(turn, Quaternion.Angle(rotation, view.transform.rotation));
                    zoom = Mathf.Max(zoom, Mathf.Abs(fov - view.fieldOfView));
                    samples++;
                } while (Time.time < end);
                if (opening ? !phone.Raised : phone.Visible)
                    Debug.LogError("ABQ TEST incomplete phone transition");
            }
            if (cast.IsJesse)
                Check(layers.Count == 2 && matched && maxBreath - minBreath > 2f && peakFocus > 45f && peakFocus - lastFocus > 8f,
                    $"Jesse face layers={layers.Count} synced={matched} breath={minBreath:F1}..{maxBreath:F1} focus={peakFocus:F1}->{lastFocus:F1}");
            string report = $"ABQ CAMERA frames={samples} position={drift:F6}m rotation={turn:F4}deg fov={zoom:F4}deg";
            if (drift > .0001f || turn > .001f || zoom > .001f) Debug.LogError(report);
            else Debug.Log(report);
        }

        IEnumerator CheckStar()
        {
            var selector=walker.menu.Selector;
            var phone=walker.menu.Phone;
            var camera=walker.view;
            float previousFov=camera.fieldOfView;
            phone.Toggle();
            yield return new WaitForSeconds(.72f);
            selector.Begin();
            if(selector.Active)Debug.LogError("ABQ TEST selector active with phone");
            var handset = GetComponent<WalterMotion>().Handset;
            Check(phone.Raised && phone.Page == 0 && handset.Find("StarLCD"), "Star pickup");
            if (!handset.Find("StarLCD")) yield break;
            bool StarPage(int n) => phone.Page == n && phone.Display.Page == n && DisplayMatches("StarLCD");
            walker.SetOrbit(145,3,1.35f);
            yield return Snap("StarHome");
            phone.Navigate(-1,0);
            Check(StarPage(13), "Star clock");
            yield return Snap("StarWidgets");
            phone.Navigate(-1,0);
            Check(StarPage(14), "Star weather");
            yield return Snap("StarWeather");
            phone.Navigate(1,0);
            phone.Navigate(1,0);
            Check(StarPage(0), "Star desktops wrap");
            phone.Navigate(0,0);
            for (int i=1;i<=12;i++)
            {
                Check(StarPage(i), $"Star app {i}");
                phone.Navigate(1,0);
                if (i%3==0) phone.Navigate(0,1);
            }
            phone.Navigate(-1,0);
            phone.Navigate(0,-1);
            Check(StarPage(12), "Star settings wrap");
            yield return Snap("StarMenu");
            phone.Back();
            Check(phone.Raised && StarPage(0), "Star wallpaper restored");
            walker.enabled=false;
            CapturingHead=true;
            try
            {
                camera.fieldOfView=34;
                FrameDetail(new Vector3(.05f,1.395f,.13f),68f,6f,1.42f);
                yield return Snap("JessePhone");
                FrameDetail(handset.localPosition,152f,33f,.395f);
                yield return Snap("JesseGrip");
                FrameDetail(handset.localPosition,28f,2f,.43f);
                yield return Snap("StarBack");
            }
            finally
            {
                camera.fieldOfView=previousFov;
                CapturingHead=false;
                walker.enabled=true;
            }
            phone.Toggle();
            yield return new WaitForSeconds(.55f);
        }

        IEnumerator CheckVelaReturn()
        {
            var phone=walker.menu.Phone;
            phone.Toggle();
            yield return new WaitForSeconds(.72f);
            Check(phone.Raised && phone.Page == 0 && GetComponent<WalterMotion>().Handset.Find("VelaLCD"),
                "Vela pickup after Star");
            phone.Back();
            yield return new WaitForSeconds(.55f);
            Check(!phone.Visible, "Vela stowed after Star");
        }

        bool DisplayMatches(string screenName)
        {
            var phone = walker.menu.Phone;
            var panel = GetComponent<WalterMotion>().Handset.Find(screenName);
            if (!panel || !phone.Raised || phone.Display.Stamp != walker.menu.Clock.Now) return false;
            var props = new MaterialPropertyBlock();
            panel.GetComponent<Renderer>().GetPropertyBlock(props);
            return props.GetTexture("_BaseColorMap") == phone.Display.Image &&
                   props.GetTexture("_EmissiveColorMap") == phone.Display.Image;
        }

        IEnumerator ClockOnly()
        {
            var clock = walker.menu.Clock;
            var phone = walker.menu.Phone;
            var cast = GetComponent<Cast>();
            var sample = new GameClock();
            void At(double elapsed, int day, int hour, int minute)
            {
                sample.Advance(elapsed - sample.ActiveSeconds);
                Check(sample.Now == new DateTime(2009,6,day,hour,minute,0), $"clock {sample.Now:dd HH:mm}");
            }
            At(0,9,17,4);
            At(1776,9,22,0);
            At(2136,10,0,0);
            At(3216,10,6,0);
            At(7200,10,17,4);
            At(8976,10,22,0);

            walker.SetOrbit(145,3,1.35f);
            phone.Toggle();
            yield return new WaitForSeconds(.72f);
            Check(DisplayMatches("VelaLCD"), "clock Vela home");
            yield return Snap("TimeVela");
            var before = clock.Now;
            yield return new WaitForSeconds(6.1f);
            Check(clock.Now > before && DisplayMatches("VelaLCD"), "clock daytime tick");
            phone.Navigate(0,0);
            yield return Snap("TimeVelaMenu");
            walker.menu.SetPaused(true);
            double paused = clock.ActiveSeconds;
            yield return new WaitForSecondsRealtime(.32f);
            Check(clock.ActiveSeconds == paused, "clock pause");
            walker.menu.SetPaused(false);
            phone.Toggle();
            yield return new WaitForSeconds(.55f);
            double closed = clock.ActiveSeconds;
            cast.SwitchTo(true);
            yield return new WaitForSeconds(.4f);
            Check(clock.ActiveSeconds > closed && !phone.Visible, "clock stowed and switched");
            phone.Toggle();
            yield return new WaitForSeconds(.72f);
            Check(DisplayMatches("StarLCD"), "clock Star home");
            phone.Navigate(-1,0);
            // Skip the wait in this probe only. Let the normal update cross midnight.
            clock.Advance(2133.1 - clock.ActiveSeconds);
            yield return null;
            Check(clock.Now.Hour == 23 && clock.Now.Minute == 59 && DisplayMatches("StarLCD"), "clock before midnight");
            yield return Snap("TimeBefore");
            yield return new WaitForSeconds(2.95f);
            Check(clock.Now.Day == 10 && clock.Now.Hour == 0 && DisplayMatches("StarLCD"), "clock midnight");
            yield return Snap("TimeAfter");
            phone.Navigate(0,0);
            yield return Snap("TimeStarMenu");
            phone.Back();
            phone.Navigate(-1,0);
            var view = walker.view;
            float fov = view.fieldOfView;
            walker.enabled = false;
            CapturingHead = true;
            try
            {
                view.fieldOfView = 28;
                FrameDetail(GetComponent<WalterMotion>().Handset.localPosition,152f,33f,.395f);
                yield return Snap("TimeGrip");
            }
            finally
            {
                view.fieldOfView = fov;
                CapturingHead = false;
                walker.enabled = true;
            }
            Debug.Log($"ABQ CLOCK complete. Passed = {!failed}");
            Application.Quit(failed?1:0);
        }

        IEnumerator PhoneOnly()
        {
            var cast=GetComponent<Cast>();
            cast.SwitchTo(true);
            yield return new WaitForSeconds(.48f);
            yield return CheckPhoneCamera();
            yield return CheckStar();
            cast.SwitchTo(false);
            yield return CheckVelaReturn();
            Debug.Log($"ABQ PHONE complete. Passed = {!failed}");
            Application.Quit(failed?1:0);
        }

        IEnumerator InventoryOnly()
        {
            var menu = walker.menu;
            var wheel = menu.Wheel;
            var gun = walker.Weapon;
            var phone = menu.Phone;
            var cast = GetComponent<Cast>();
            var actor = GetComponent<WalterMotion>();
            float speed = Time.timeScale;
            wheel.Begin();
            wheel.Point(Vector2.one * 4);
            menu.Selector.Begin();
            Check(wheel.Selected == Gear.Lcr && !menu.Selector.Active && Time.timeScale < speed, "Walter weapon slot and focus");
            yield return new WaitForSecondsRealtime(.48f);
            yield return Snap("Weapons");
            wheel.SwitchTab();
            wheel.Cycle(1);
            Check(wheel.Selected == Gear.Wallet && Array.IndexOf(wheel.Slots, Gear.Keys) < 0 &&
                Array.IndexOf(wheel.Slots, Gear.Lcr) < 0, "wallet before picking up the keys");
            wheel.Cycle(-1);
            Check(wheel.Selected==Gear.Vela,"phone and wallet available");
            yield return Snap("Items");
            wheel.SwitchTab();
            wheel.Cycle(-1);
            wheel.End(true);
            yield return new WaitForSeconds(.3f);
            bool grip = false;
            foreach (var skin in GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                int i = skin.sharedMesh.GetBlendShapeIndex(WalterMotion.RevolverGripName);
                if (i >= 0 && skin.GetBlendShapeWeight(i) > 90) grip = true;
            }
            Check(grip && gun.Drawn && Time.timeScale == speed, "LCR grip and unfreeze");
            walker.SetOrbit(-65,4,1.86f);
            walker.TestAim = true;
            yield return new WaitForSeconds(.48f);
            yield return Snap("Aim");
            walker.TestFire = true;
            yield return null;
            yield return new WaitForEndOfFrame();
            SaveFrame("Shot");
            Check(gun.Hits == 1 && gun.Loaded == 4 && gun.Recoil > .9f, "impact and recoil on " + gun.LastSurface);
            // The PNG readback can consume a large part of a game frame.
            yield return null;
            yield return new WaitForSeconds(.34f);
            walker.enabled = false;
            CapturingHead = true;
            float fov = walker.view.fieldOfView;
            walker.view.fieldOfView = 32;
            FrameDetail(actor.Revolver.localPosition + new Vector3(0,.036f,.042f),90,12,.49f);
            yield return Snap("LCRGrip");
            walker.view.fieldOfView = fov;
            CapturingHead = false;
            walker.enabled = true;
            yield return null;
            for (int i = 0; i < 4; i++)
            {
                walker.SetOrbit(-65 + (i+1)*3,6,1.86f);
                walker.TestFire = true;
                yield return new WaitForSeconds(.36f);
                Check(gun.Loaded == 3-i && gun.Hits == i+2,
                    $"shot {i+2}, loaded={gun.Loaded}, hits={gun.Hits}, surface={gun.LastSurface}");
            }
            int hits = gun.Hits;
            walker.TestFire = true;
            yield return new WaitForSeconds(.25f);
            Check(gun.Loaded == 0 && gun.Hits == hits && hits == 5 && gun.Reserve == 20, "five shots then dry fire");
            walker.TestReload = true;
            yield return new WaitForSeconds(.56f);
            Check(gun.Reloading && gun.Loaded == 0, "reload started");
            yield return Snap("Reload");
            yield return new WaitForSeconds(1.85f);
            Check(!gun.Reloading && gun.Loaded == 5 && gun.Reserve == 15, "reload 5 + 15");
            walker.TestAim = false;
            yield return new WaitForSeconds(.4f);
            wheel.Begin();
            wheel.SwitchTab();
            Check(wheel.Selected == Gear.Vela, "Walter phone in items");
            wheel.End(true);
            yield return new WaitForSeconds(.75f);
            wheel.Begin();
            menu.Selector.Begin();
            Check(phone.Raised && !gun.Drawn && !wheel.Active && !menu.Selector.Active, "phone excludes weapon and selectors");
            phone.Toggle();
            yield return new WaitForSeconds(.6f);
            Check(gun.Drawn, "return weapon");
            cast.SwitchTo(true);
            yield return null;
            wheel.Begin();
            Check(!gun.Drawn && wheel.Selected == Gear.Hands && Array.IndexOf(wheel.Slots, Gear.Lcr) < 0, "Jesse loadout");
            wheel.SwitchTab();
            Check(wheel.Selected == Gear.Star, "Jesse phone in items");
            yield return new WaitForSecondsRealtime(.26f);
            yield return Snap("JesseItems");
            wheel.End(false);
            cast.SwitchTo(false);
            yield return null;
            wheel.Begin();
            wheel.Point(Vector2.down * 4);
            Check(wheel.Selected == Gear.None, "empty sector");
            wheel.End(true);
            yield return null;
            wheel.Begin();
            wheel.Cycle(1);
            wheel.End(false);
            yield return null;
            Check(gun.Drawn && gun.Reserve == 15 && Time.timeScale == speed, "empty slot and cancel preserve loadout");
            wheel.Begin();
            wheel.Cycle(1);
            wheel.End(true);
            yield return null;
            Check(!gun.Drawn, "holster");
            // Run via the same interaction path as F/G. Keep the original loadout
            // checks above intact; the extended sequence now transfers the same item.
            yield return Place(1.09f,-2.36f,-28);
            wheel.Begin();
            wheel.Point(Vector2.one * 4);
            wheel.End(true);
            yield return new WaitForSeconds(.32f);
            var unique=actor.Revolver;
            walker.TestFire=true;
            yield return new WaitForSeconds(.72f);
            int beforeDrop=gun.Loaded, beforeReserve=gun.Reserve;
            Check(unique && beforeDrop==4 && beforeReserve==15,"partial ammo before transfer");
            walker.TestReload=true;
            yield return null;
            Check(gun.Reloading,"reload in progress at drop");
            walker.TestDropWeapon=walker.TestFire=true;
            yield return null;
            yield return new WaitForSeconds(.76f);
            Check(unique && unique.parent==null && unique.gameObject.activeSelf && !gun.Drawn &&
                  !gun.OwnedBy(false) && !gun.OwnedBy(true) && !gun.Reloading &&
                  gun.Loaded==beforeDrop && gun.Reserve==beforeReserve,"single world item; drop cancels fire/reload without refund");
            yield return Snap("LcrDropped");
            cast.SwitchTo(true);
            yield return Place(4.56f,.23f,0);
            walker.TestTakeWeapon=true;
            yield return null;
            Check(!gun.OwnedBy(true) && !gun.Drawn && unique.parent==null,"cannot pick up from another room");
            yield return Place(1.09f,-2.36f,-28);
            Check(gun.CanTake,"nearby Jesse sees pickup prompt");
            walker.TestTakeWeapon=walker.TestFire=walker.TestReload=true;
            yield return null;
            yield return new WaitForSeconds(.4f);
            bool jesseGrasp=false;
            foreach(var skin in GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if(!skin.enabled || !skin.sharedMesh)continue;
                int morph=skin.sharedMesh.GetBlendShapeIndex(WalterMotion.GripName);
                if(morph>=0 && skin.GetBlendShapeWeight(morph)>90f)jesseGrasp=true;
            }
            Check(gun.OwnedBy(true) && !gun.OwnedBy(false) && gun.Drawn && jesseGrasp &&
                  actor.Revolver==unique && unique.parent==actor.transform && gun.Loaded==beforeDrop &&
                  gun.Reserve==beforeReserve && !gun.Reloading,"Jesse picks up same instance without firing; visible grasp");
            yield return Snap("JesseLcrPickup");
            cast.SwitchTo(false);
            yield return null;
            wheel.Begin();
            Check(!gun.Drawn && Array.IndexOf(wheel.Slots,Gear.Lcr)<0,"old owner has no duplicate");
            wheel.End(false);
            cast.SwitchTo(true);
            yield return new WaitForSeconds(.32f);
            Check(gun.Drawn && actor.Revolver==unique && gun.Loaded==beforeDrop,"ownership persists through character switches");
            walker.TestReload=true;
            yield return new WaitForSeconds(2.45f);
            Check(!gun.Reloading && gun.Loaded==5 && gun.Reserve==beforeReserve-(5-beforeDrop),"new owner's reload uses the original reserve");
            Debug.Log($"ABQ INVENTORY complete. Passed = {!failed}");
            Application.Quit(failed ? 1 : 0);
        }

        IEnumerator Start()
        {
            if(!Active)yield break;
            var args=Environment.GetCommandLineArgs();
            int output=Array.IndexOf(args,"-abqOutput");
            try
            {
                if(output>=0 && output+1>=args.Length)throw new IOException("Missing -abqOutput path");
                folder=output>=0?Path.GetFullPath(args[output+1]):
                    Path.Combine(Application.persistentDataPath,"QA",DateTime.UtcNow.ToString("yyyyMMddTHHmmss")+"-"+Guid.NewGuid().ToString("N"));
                if(titleStage>0)folder=Path.Combine(folder,"Load"+titleStage);
                if(Directory.Exists(folder))
                {
                    using var entries=Directory.EnumerateFileSystemEntries(folder).GetEnumerator();
                    if(entries.MoveNext())throw new IOException("QA output directory must be empty: "+folder);
                }
                Directory.CreateDirectory(folder);
            }
            catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
            {
                Check(false,ex.Message);
                Application.Quit(1);
                yield break;
            }
            Debug.Log("ABQ QA OUTPUT "+folder+" product="+Application.productName+" buildGuid="+Application.buildGUID);
            walker=GetComponent<Walk>();
            var menu=walker.menu;
            bool live=Array.IndexOf(Environment.GetCommandLineArgs(), "-abqLiveShadows")>=0;
            var lamps=FindObjectsByType<HDAdditionalLightData>();
            if(live)
                foreach(var lamp in lamps)
                    if(lamp.name=="Reading lamp")lamp.SetShadowUpdateMode(ShadowUpdateMode.EveryFrame);
            Debug.Log($"ABQ TEST {SystemInfo.graphicsDeviceName} {SystemInfo.graphicsDeviceType} "+
                $"{Screen.width}x{Screen.height} vSync={QualitySettings.vSyncCount}");
            // Wait out the player splash fade, even when the first frames are very fast.
            yield return new WaitForSecondsRealtime(1f);
            if(Array.IndexOf(args,"-abqTV")>=0)
            {
                yield return CheckTelevisions();
                Debug.Log($"ABQ TV complete. Passed = {!failed}");
                Application.Quit(failed?1:0);
                yield break;
            }
            if(Array.IndexOf(args,"-abqLighting")>=0){yield return LightingOnly();yield break;}
            if(MeasureVehicles)
            {
                yield return VehicleMassOnly();
                Debug.Log($"ABQ VEHICLE MASS complete. Passed = {!failed}");
                Application.Quit(failed?1:0);
                yield break;
            }
            if(Array.IndexOf(args,"-abqSchoolHorizon")>=0)
            {
                yield return CheckSchoolHorizonRuntime();
                Debug.Log($"ABQ SCHOOL HORIZON PLAYER complete. Passed = {!failed}; evidence={folder}");
                Application.Quit(failed?1:0);
                yield break;
            }
            if(Array.IndexOf(args,"-abqSchoolRepair")>=0)
            {
                yield return SchoolRepairHarness();
                Debug.Log($"ABQ SCHOOL PLAYER complete. Passed = {!failed}; evidence={folder}");
                Application.Quit(failed?1:0);
                yield break;
            }
            if(Array.IndexOf(args,"-abqTitle")>=0 || Array.IndexOf(args,"-abqState")>=0 || Array.IndexOf(args,"-abqCargo")>=0)
            {
                if(Array.IndexOf(args,"-abqTitle")>=0 && Array.IndexOf(args,"-abqMissionPins")>=0)
                    yield return menu.CheckMissionPins(Check,Snap);
                else if(Array.IndexOf(args,"-abqTitle")>=0 && Array.IndexOf(args,"-abqMissionFlow")>=0)
                    yield return menu.CheckMissionFlow(titleStage,Check,Snap,()=>failed,next=>titleStage=next);
                else if(Array.IndexOf(args,"-abqTitle")>=0)yield return TitleOnly();
                else if(Array.IndexOf(args,"-abqState")>=0)TestStateRoundTrip();
                else yield return CargoOnly();
                Debug.Log($"ABQ FRONTEND complete. Passed = {!failed}");
                Application.Quit(failed?1:0);
                yield break;
            }
            if(Array.IndexOf(args,"-abqRock")>=0)
            {
                RockOnly();
                Debug.Log($"ABQ ROCK complete. Passed = {!failed}");
                Application.Quit(failed?1:0);
                yield break;
            }
            if(Array.IndexOf(args,"-abqDrift")>=0)
            {
                DriftOnly();
                Debug.Log($"ABQ DRIFT complete. Passed = {!failed}");
                Application.Quit(failed?1:0);
                yield break;
            }
            if(Array.IndexOf(args,"-abqVehicleContact")>=0)
            {
                yield return VehicleContactOnly();
                Debug.Log($"ABQ VEHICLE CONTACT complete. Passed = {!failed}; evidence={folder}");
                if(Array.IndexOf(args,"-abqMist")<0){Application.Quit(failed?1:0);yield break;}
            }
            if(Array.IndexOf(args,"-abqMist")>=0)
            {
                bool previousFailure=failed;
                failed=false;
                yield return MistOnly();
                Debug.Log($"ABQ MIST complete. Passed = {!failed}; evidence={folder}");
                failed|=previousFailure;
                Application.Quit(failed?1:0);
                yield break;
            }
            if(Array.IndexOf(args,"-abqHorizon")>=0)
            {
                yield return HorizonOnly();
                Debug.Log($"ABQ HORIZON complete. Passed = {!failed}; evidence={folder}");
                Application.Quit(failed?1:0);
                yield break;
            }
            if(Array.IndexOf(args,"-abqBloodCargo")>=0)
            {
                yield return BloodCargoHarness();
                Debug.Log($"ABQ BLOOD PLAY {(!failed?"PASS":"FAIL")}");
                Application.Quit(failed?1:0);
                yield break;
            }
            if(Array.IndexOf(args,"-abqMainRide")>=0)
            {
                yield return MainRide();
                Debug.Log($"ABQ MAIN RIDE complete. Passed = {!failed}");
                Application.Quit(failed?1:0);yield break;
            }
            int speedFeel=Array.IndexOf(args,"-abqSpeedFeel");
            if(speedFeel>=0 && speedFeel+1<args.Length)
            {
                yield return SpeedFeelTest(args[speedFeel+1]);
                Debug.Log($"ABQ SPEED FEEL complete. Passed = {!failed}; evidence={folder}");
                Application.Quit(failed?1:0);yield break;
            }
            int mixComparison=Array.IndexOf(args,"-abqDucatiMix");
            if(mixComparison>=0 && mixComparison+1<args.Length)
            {
                yield return DucatiMixComparison(args[mixComparison+1]);
                Debug.Log($"ABQ DUCATI MIX complete. Passed = {!failed}; evidence={folder}");
                Application.Quit(failed?1:0);yield break;
            }
            if(Array.IndexOf(args,"-abqDucati")>=0)
            {
                yield return DucatiTest();
                Debug.Log($"ABQ DUCATI complete. Passed = {!failed}; evidence={folder}");
                Application.Quit(failed?1:0);
                yield break;
            }
            if(Array.IndexOf(args,"-abqOldFriend")>=0)
            {
                yield return menu.CheckOldFriend(Check,CaptureActualCamera);
                Debug.Log($"ABQ OLD FRIEND complete. Passed = {!failed}; evidence={folder}");
                Application.Quit(failed?1:0);
                yield break;
            }
            int seed=Array.IndexOf(args,"-abqSeedRecovery");
            if(seed>=0)
            {
                bool seeded=seed+1<args.Length && menu.ProbeSeedRecovery(args[seed+1]);
                Check(seeded,"recovery marker seeded only in isolated QA profile");
                Application.Quit(failed?1:0);yield break;
            }
            if(Array.IndexOf(args,"-abqPiermont")>=0){yield return PiermontTour();yield break;}
            if(Array.IndexOf(args,"-abqTraffic")>=0){yield return TrafficRoute();yield break;}
            if(Array.IndexOf(args,"-abqFootTraffic")>=0){yield return PedestrianRoute();yield break;}
            if(Array.IndexOf(args,"-abqOutfitters")>=0){yield return OutfittersRoute();yield break;}
            if(Array.IndexOf(args,"-abqWardrobe")>=0){yield return WardrobeRoute();yield break;}
            if(Array.IndexOf(args,"-abqCourse")>=0){yield return CourseRoute();yield break;}
            if(Array.IndexOf(args,"-abqFollow")>=0){yield return FollowRoute();yield break;}
            if(Array.IndexOf(args,"-abqStreetCost")>=0){yield return StreetCost();yield break;}
            if(Array.IndexOf(args,"-abqPerfFixed")>=0)
            {
                yield return FixedPerformance();
                yield break;
            }
            if(Array.IndexOf(args,"-abqMapPerf")>=0)
            {yield return MapPerformanceOnly();yield break;}
            if(Array.IndexOf(args,"-abqMap")>=0)
            {
                yield return MapRuntimeOnly();
                yield break;
            }
            if(Array.IndexOf(args,"-abqNpcAppearances")>=0)
            {yield return NpcAppearancesOnly();yield break;}
            if(Array.IndexOf(args,"-abqCinematicSwitch")>=0)
            {yield return CinematicSwitchOnly();yield break;}
            if(Array.IndexOf(args,"-abqHeroSession")>=0)
            {yield return CharacterSessionOnly();yield break;}
            if(Array.IndexOf(args,"-abqElCamino")>=0)
            {yield return ElCaminoVehicleTest();yield break;}
            if(Array.IndexOf(args,"-abqElCaminoVisual")>=0)
            {yield return ElCaminoVisualTest();yield break;}
            if(Array.IndexOf(args,"-abqGameplayRegression")>=0)
            {
                yield return GameplayRegressionTest();
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-abqPhaseIIVisual")>=0){yield return PhaseIIVisualOnly();yield break;}
            if(Array.IndexOf(Environment.GetCommandLineArgs(), "-abqBodyDynamics")>=0)
            {
                yield return BodyDynamicsOnly();
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(), "-abqGaitStairs")>=0)
            {
                yield return GaitStairProbe.Run(walker,Check,(x,z,yaw,y)=>Place(x,z,yaw,y),folder);
                Application.Quit(failed?1:0);
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(), "-abqCharacterActing")>=0)
            {
                yield return CharacterActingOnly();
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(), "-abqWorldActing")>=0)
            {
                yield return WorldActingOnly();
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(), "-abqAnimationLab")>=0)
            {
                yield return AnimationLabOnly();
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(), "-abqTeleport")>=0)
            {
                yield return DevelopmentTeleportOnly();
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(), "-abqExteriorPass")>=0)
            {
                yield return ExteriorPassOnly();
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(), "-abqJesseHouse")>=0)
            {
                yield return JesseHouseOnly();
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(), "-abqA1ACarWash")>=0)
            {
                yield return A1ACarWashOnly();
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(), "-abqRoadWalk")>=0){yield return RoadWalkOnly();yield break;}
            if(Array.IndexOf(Environment.GetCommandLineArgs(), "-abqTraversal")>=0){yield return TraversalOnly();yield break;}
            if(Array.IndexOf(Environment.GetCommandLineArgs(), "-abqVending")>=0){yield return VendingOnly();yield break;}
            if(Array.IndexOf(Environment.GetCommandLineArgs(), "-abqPollos")>=0){yield return PollosOnly();yield break;}
            if(Array.IndexOf(Environment.GetCommandLineArgs(), "-abqBirds")>=0){yield return BirdsOnly();yield break;}
            if(Array.IndexOf(Environment.GetCommandLineArgs(), "-abqPhysicalDoors")>=0){yield return PhysicalDoorsOnly();yield break;}
            if(Array.IndexOf(Environment.GetCommandLineArgs(), "-abqSaulOffice")>=0)
            {
                yield return SaulOfficeOnly();
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(), "-abqSampling")>=0)
            {
                yield return GraphicsSamplingOnly();
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(), "-abqTires")>=0)
            {
                yield return TireDamageOnly();
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(), "-abqHouseWindows")>=0)
            {
                yield return HouseWindowsOnly();
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(), "-abqVehicleGlass")>=0)
            {
                yield return VehicleGlassOnly();
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(), "-abqPlayerHits")>=0)
            {
                yield return PlayerHitsOnly();
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(), "-abqProps")>=0)
            {
                yield return Alpha4Props();
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(), "-abqCar")>=0)
            {
                yield return CarOnly();
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(), "-abqFsrScaling")>=0)
            {
                yield return FsrScalingOnly();
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(), "-abqSky")>=0)
            {
                yield return SkyOnly();
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(), "-abqSleep")>=0)
            {
                yield return SleepOnly();
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(), "-abqHealth")>=0)
            {
                yield return HealthOnly();
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(), "-abqWallet")>=0)
            {
                yield return WalletOnly();
                yield break;
            }
            if(Comms)
            {
                yield return CommsOnly();
                yield break;
            }
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-abqInventory") >= 0)
            {
                yield return InventoryOnly();
                yield break;
            }
            if(Movement || Outside)
            {
                if(Movement)yield return MovementTour();
                else yield return OutsideTour();
                Debug.Log($"ABQ TEST complete at {transform.position}. Passed = {!failed}");
                Application.Quit(failed?1:0);
                yield break;
            }
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-abqClock") >= 0)
            {
                yield return ClockOnly();
                yield break;
            }
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-abqPhone") >= 0)
            {
                yield return PhoneOnly();
                yield break;
            }
            yield return Snap("Start");
            foreach(var lamp in lamps)
                if(lamp.name=="Reading lamp")
                    Debug.Log($"ABQ TEST lighting {lamp.shadowUpdateMode} inAtlas={HDCachedShadowManager.instance.LightHasBeenPlacedInAtlas(lamp)}");
            var spawn=transform.position;
            menu.SetPaused(true);
            yield return Snap("Menu");
            menu.Page(1);
            yield return Snap("Settings");
            menu.Navigate(0,1);
            float sensitivity=menu.Sensitivity;
            menu.Navigate(1,0);
            Check(menu.Sensitivity>sensitivity,"adjust sensitivity");
            menu.Navigate(-1,0);
            menu.Navigate(0,1);
            int before=menu.GraphicsLevel;
            menu.Navigate(1,0);
            Check(menu.GraphicsLevel==(before+1)%3,"change quality");
            menu.Navigate(-1,0);
            // Settings rows evolve; exercise real navigation to the named HUD
            // row instead of accidentally toggling AA/AF/High FPS.
            Check(menu.ProbeNavigateTo("Hud"),"navigate to HUD setting");
            bool hud=menu.HudVisible;
            menu.Submit();
            Check(menu.HudVisible!=hud,"map toggle");
            menu.Submit();
            menu.Page(2);
            yield return Snap("Controls");
            menu.Page(3);
            yield return Snap("Game");
            menu.Navigate(0,-1);
            menu.Submit();
            yield return Snap("Confirm");
            Check(menu.ConfirmingExit,"exit prompt");
            menu.Back();
            Check(menu.Paused && !menu.ConfirmingExit && Time.timeScale==0 && AudioListener.pause && transform.position==spawn,"pause");
            menu.Back();
            Check(!menu.Paused && Time.timeScale==1 && !AudioListener.pause,"resume");

            int quality=menu.GraphicsLevel;
            bool trace=menu.RayTracing;
            menu.PreviewTrace(false);
            for(int i=0;i<3;i++)
            {
                menu.PreviewQuality(i);
                yield return Measure("Quality"+i);
            }
            menu.PreviewQuality(quality);
            if(menu.rayTracingAvailable)
            {
                menu.PreviewTrace(true);
                yield return Measure("DXR");
            }
            menu.PreviewTrace(trace);

            var phone = walker.menu.Phone;
            yield return CheckPhoneCamera();
            phone.Toggle();
            yield return new WaitForSeconds(.69f);
            if (!phone.Raised || phone.Page != 0) Debug.LogError("ABQ TEST missed phone standby");
            yield return Snap("Phone");
            phone.Navigate(0,0);
            for (int i = 1; i <= 9; i++)
            {
                if (phone.Page != i) Debug.LogError($"ABQ TEST invalid app tile {i}");
                phone.Navigate(1,0);
                if (i % 3 == 0) phone.Navigate(0,1);
            }
            phone.Navigate(-1,0);
            phone.Navigate(0,-1);
            if (phone.Page != 9) Debug.LogError("ABQ TEST missed phone settings");
            walker.SetOrbit(145,3,1.35f);
            yield return Snap("PhoneMenu");
            walker.menu.SetPaused(true);
            yield return null;
            if (!phone.Raised || phone.Page != 9) Debug.LogError("ABQ TEST phone lost on pause");
            walker.menu.SetPaused(false);
            walker.enabled = false;
            CapturingHead = true;
            float phoneFov = walker.view.fieldOfView;
            try
            {
                walker.view.fieldOfView = 31f;
                Vector3 centre = GetComponent<WalterMotion>().Handset.localPosition;
                FrameDetail(centre, 135f, 27f, .52f);
                yield return Snap("PhoneGrip");
                FrameDetail(centre, 28f, 2f, .58f);
                yield return Snap("PhoneBack");
                FrameDetail(new Vector3(.05f,1.395f,.13f), 68f, 6f, 1.38f);
                yield return Snap("PhonePose");
            }
            finally
            {
                CapturingHead = false;
                walker.view.fieldOfView = phoneFov;
                walker.enabled = true;
            }
            phone.Back();
            if (phone.Page != 0 || !phone.Open) Debug.LogError("ABQ TEST phone back");
            phone.Back();
            yield return new WaitForSeconds(.52f);
            if (phone.Visible || phone.Open) Debug.LogError("ABQ TEST phone remained visible");
            yield return Snap("Face");
            // The gameplay camera's shoulder offset would crop the close-ups.
            var camera = walker.view;
            float previousFov = camera.fieldOfView;
            camera.transform.GetPositionAndRotation(out gameplayPose.position, out gameplayPose.rotation);
            void RestoreView()
            {
                followingStride = false;
                CapturingHead = false;
                camera.fieldOfView = previousFov;
                camera.transform.SetPositionAndRotation(gameplayPose.position, gameplayPose.rotation);
            }
            walker.enabled = false;
            try
            {
                CapturingHead = true;
                camera.fieldOfView = 31f;
                foreach (var shot in new[] { ("Portrait", -28f), ("LeftProfile", -90f), ("RightProfile", 90f) })
                {
                    FrameDetail(new Vector3(0, 1.665f, .034f), shot.Item2, 0f, .66f);
                    yield return Snap(shot.Item1);
                }
                FrameDetail(new Vector3(0, 1.755f, .031f), 35f, 68f, .5f);
                yield return Snap("Crown");
                FrameShirt(0f, 4f, 1.43f);
                yield return Snap("ShirtFront");
                FrameShirt(180f, 12f, 1.43f);
                yield return Snap("ShirtBack");

                walker.SetOrbit(0,12,2.34f);
                walker.enabled = true;
                InputVector = Vector2.up;
                float startZ = transform.position.z;
                followingStride = true;
                for (float t = 0; t < 1.6f; t += Mathf.Min(.05f, Time.deltaTime))
                {
                    yield return null;
                    // WalterMotion starts at phase .25. The first heel strike is .34 m away.
                    if (!followingStride || transform.position.z - startZ < .34f) continue;
                    yield return new WaitForEndOfFrame();
                    SaveFrame("ShirtStride");
                    RestoreView();
                }
                if (followingStride) Debug.LogError("ABQ TEST ShirtStride missed: player did not advance 0.34 m.");
            }
            finally
            {
                if (CapturingHead) RestoreView();
                walker.enabled = true;
            }
            float sofa=transform.position.z;
            yield return Hold(Vector2.up,.4f);
            Check(sofa>spawn.z+.6f && Mathf.Abs(sofa+1.46f)<.08f && Mathf.Abs(transform.position.z-sofa)<.02f,
                $"sofa z={sofa:F2}");
            InputVector=Vector2.zero;
            yield return Snap("Move");
            walker.SetOrbit(91,11,2.21f);
            yield return Snap("Hutch");

            walker.SetOrbit(0,8,2.31f);
            phone.Toggle();
            yield return new WaitForSeconds(.65f);
            phone.Navigate(0,0);
            float beforeWalk = transform.position.z;
            InputVector=Vector2.down;
            // Include the deceleration and the full turn before sampling the walking pose.
            for(float t=0;t<1.6f && beforeWalk-transform.position.z<.42f;t+=Step)yield return null;
            yield return new WaitForEndOfFrame();
            SaveFrame("PhoneWalk");
            if (!phone.Raised || beforeWalk - transform.position.z < .25f)
                Debug.LogError("ABQ TEST missed movement with phone");
            phone.Toggle();
            yield return Hold(Vector2.zero,.25f);
            InputVector=Vector2.up;
            for(float t=0;t<2f && transform.position.z<sofa-.02f;t+=Step)yield return null;
            yield return Hold(Vector2.zero,.23f);
            Check(Mathf.Abs(transform.position.z-sofa)<.08f,"return to sofa");
            InputVector=Vector2.right;
            for(float t=0;t<2f && transform.position.x<1.7f;t+=Step)yield return null;
            yield return Hold(Vector2.zero,.3f);
            Check(Mathf.Abs(transform.position.x-1.8f)<.18f,$"aisle x={transform.position.x:F2}");
            yield return Hold(Vector2.up,1f);
            yield return Reverse();
            int firstFrame=Time.frameCount;
            double started=Time.realtimeSinceStartupAsDouble;
            InputVector=Vector2.up;
            for(float t=0;t<5.5f && transform.position.z<3.41f;t+=Step)yield return null;
            yield return Hold(Vector2.zero,.21f);
            int count=Time.frameCount-firstFrame;
            double elapsed=Time.realtimeSinceStartupAsDouble-started;
            Debug.Log($"ABQ TEST walk quality={quality} n={count} mean={elapsed*1000/count:F2}ms");
            var step=transform.position;
            Check(Mathf.Abs(step.x-1.8f)<.18f && step.z>3.1f && step.y>.10f,
                $"dining step x={step.x:F2} z={step.z:F2} y={step.y:F3}");
            yield return Snap("Boundary");
            if(Tour)yield return HouseTour();
            var controller=GetComponent<CharacterController>();
            controller.enabled=false;
            transform.SetPositionAndRotation(new Vector3(1.09f,.016f,-2.36f),Quaternion.Euler(0,-29,0));
            controller.enabled=true;
            walker.SetOrbit(-28,9,1.86f);
            yield return new WaitForSeconds(.46f);
            var cast=GetComponent<Cast>();
            var selector=walker.menu.Selector;
            int grips=0;
            foreach(var skin in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if(skin.sharedMesh.GetBlendShapeIndex(WalterMotion.GripName)>=0)grips++;
            if(grips!=2) Debug.LogError($"ABQ TEST expected two grip shapes, found {grips}");
            bool Visible(string hero)
            {
                var fb=transform.Find(hero);
                if(!fb) return false;
                var surfaces=fb.GetComponentsInChildren<Renderer>(true);
                foreach(var r in surfaces)if(!r.enabled)return false;
                return surfaces.Length>0;
            }
            var home=transform.position;
            var facing=transform.rotation;
            float speed=Time.timeScale;
            selector.Begin();
            selector.Move(1);
            yield return new WaitForSecondsRealtime(.28f);
            yield return Snap("Cast");
            selector.End(false);
            if(cast.IsJesse || Time.timeScale!=speed) Debug.LogError("ABQ TEST cancel failed");
            selector.Begin();
            selector.Move(1);
            selector.End(true);
            if(!cast.IsJesse || !Visible("Jesse") || Visible("Walter") || Time.timeScale!=speed ||
                Vector3.Distance(home,transform.position)<1000f || walker.Interior.At(transform.position)!=InteriorKind.Jesse)
                Debug.LogError("ABQ TEST Jesse session home switch failed");
            yield return Snap("JesseBack");
            walker.menu.SetPaused(true);
            yield return Snap("JesseMenu");
            walker.menu.SetPaused(false);
            yield return CheckPhoneCamera();
            walker.enabled=false;
            CapturingHead=true;
            try
            {
                camera.fieldOfView=33;
                Check(cast.PoseEyes(0,0), "Jesse neutral eyes");
                FrameDetail(Vector3.up*1.25f,22,6,1.97f);
                yield return Snap("JesseFront");
                FrameDetail(new Vector3(0,1.614f,.022f),-22,3,.78f);
                yield return Snap("JesseHead");
                FrameDetail(new Vector3(0,1.651f,.066f),5,1,.43f);
                Check(cast.PoseEyes(0,.8f), "Jesse gaze");
                yield return Snap("JesseGaze");
                Check(cast.PoseEyes(1,0), "Jesse closed lids");
                yield return Snap("JesseBlink");
                Check(cast.PoseEyes(0,0), "Jesse open lids");
                FrameDetail(new Vector3(0,1.615f,.022f),86,2,.78f);
                yield return Snap("JesseProfile");
            }
            finally
            {
                camera.fieldOfView=previousFov;
                CapturingHead=false;
                walker.enabled=true;
            }
            yield return CheckStar();
            // Measure actual walking from Jesse's own starting location.
            var jesseStart=transform.position;
            walker.SetOrbit(0,12,2.34f);
            InputVector=Vector2.up;
            yield return new WaitForSeconds(.56f);
            yield return new WaitForEndOfFrame();
            SaveFrame("JesseStride");
            InputVector=Vector2.zero;
            if(Vector2.Distance(Position,new Vector2(jesseStart.x,jesseStart.z))<.26f)
                Debug.LogError("ABQ TEST Jesse failed to advance");
            selector.Begin();
            selector.Move(-1);
            selector.End(true);
            if(cast.IsJesse || !Visible("Walter") || Visible("Jesse") ||
                Vector3.Distance(transform.position,home)>.09f || Quaternion.Angle(facing,transform.rotation)>.18f)
                Debug.LogError("ABQ TEST Walter session checkpoint switch failed");
            yield return CheckVelaReturn();
            Debug.Log($"ABQ CAST complete grips={grips}, Walter checkpoint returned at {transform.position}");
            // Check the portrait under the existing window light after the return test.
            Check(cast.SwitchTo(true),"Jesse return before portrait fixture");
            yield return Place(home.x,home.z,-133,home.y-.015f);
            yield return new WaitForSeconds(.25f);
            walker.enabled=false;
            CapturingHead=true;
            camera.fieldOfView=33;
            cast.PoseEyes(0,0);
            FrameDetail(new Vector3(0,1.608f,.026f),23,2,.765f);
            yield return Snap("JesseWindow");
            FrameDetail(new Vector3(0,1.644f,.055f),6,1,.49f);
            cast.PoseFace(0,0);
            yield return Snap("JesseRest");
            cast.PoseFace(1,1);
            yield return Snap("JesseFocus");
            cast.SwitchTo(false);
            Debug.Log($"ABQ TEST complete at {transform.position}. Passed = {!failed}");
            Application.Quit(failed?1:0);
        }
    }
}
