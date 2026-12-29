using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace ABQ
{
    public sealed partial class Probe
    {
        // Opt in with -abqTest -abqPiermont. Record real presentation times so
        // slower captures can be encoded as variable-rate footage without speedup.
        string piermontClip;
        // A minimized Windows player can update without presenting any frames.
        // Exercise the same six stations with real HDRP work on every iteration.
        // Synchronize one pixel per frame so no queued draws inflate throughput.
        // This includes synchronization overhead, separate from the baseline.
        IEnumerator RenderStation(string name)
        {
            var camera=walker.view;
            var rt=RenderTexture.GetTemporary(Screen.width,Screen.height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            var request=new RenderPipeline.StandardRequest{destination=rt};
            var samples=new double[3000];
            int n=0,total=0;
            double elapsed=0;
            bool queued=Array.IndexOf(Environment.GetCommandLineArgs(),"-piermontQueue")>=0;
            int done=0,errors=0;
            void Complete(AsyncGPUReadbackRequest req){done++;if(req.hasError)errors++;}
            try
            {
                if(!SystemInfo.supportsAsyncGPUReadback || !RenderPipeline.SupportsRenderRequest(camera,request))
                {Check(false,"Piermont offscreen measurement unsupported");yield break;}
                while(n<samples.Length && (elapsed<8000 || n<12))
                {
                    RenderPipeline.SubmitRenderRequest(camera,request);
                    if(queued)
                    {
                        // Keep at most two frames in flight. Drain at warmup and
                        // at the end so throughput includes the final GPU work.
                        AsyncGPUReadback.Request(rt,0,0,1,0,1,0,1,Complete);
                        if(total==23 || total+1-done>=3)AsyncGPUReadback.WaitAllRequests();
                    }
                    else
                    {
                        var pixel=AsyncGPUReadback.Request(rt,0,0,1,0,1,0,1);
                        pixel.WaitForCompletion();
                        if(pixel.hasError){Check(false,"readback failed "+name);yield break;}
                    }
                    total++;
                    yield return null;
                    if(total<=24)continue;
                    double dt=Time.unscaledDeltaTime*1000;
                    samples[n++]=dt;elapsed+=dt;
                }
                if(queued)
                {
                    double start=Time.realtimeSinceStartupAsDouble;
                    AsyncGPUReadback.WaitAllRequests();
                    double drain=1000*(Time.realtimeSinceStartupAsDouble-start);
                    elapsed+=drain;samples[n-1]+=drain;
                    Check(done==total && errors==0,$"GPU frames {name} complete={done}/{total} errors={errors}");
                    name+="-queued";
                }
                Array.Sort(samples,0,n);
                int tail=Mathf.CeilToInt(n*.01f);
                double slow=0;
                for(int i=n-tail;i<n;i++)slow+=samples[i];
                Debug.Log(FormattableString.Invariant($"PIERMONT HDRP {name} n={n} ms={elapsed:F2} fps={n*1000/elapsed:F2} p50={samples[n/2]:F2} p95={samples[Mathf.CeilToInt(n*.95f)-1]:F2} p99={samples[Mathf.CeilToInt(n*.99f)-1]:F2} low1={1000*tail/slow:F2} worst={samples[n-1]:F2}"));
            }
            finally
            {
                RenderTexture.ReleaseTemporary(rt);
            }
        }

        // A separate run from the film. Sample complete HDRP frames while
        // the normal character/vehicle controllers advance across the district.
        IEnumerator TravelFrames()
        {
            var camera=walker.view;
            var rt=RenderTexture.GetTemporary(Screen.width,Screen.height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            var request=new RenderPipeline.StandardRequest{destination=rt};
            var eof=new WaitForEndOfFrame();
            string leg=null;
            double previous=0;
            int n=0,errors=0;
            var rows=new (string leg,int frame,double ms,Vector3 at,int cells)[32000];
            try
            {
                if(!SystemInfo.supportsAsyncGPUReadback || !RenderPipeline.SupportsRenderRequest(camera,request))
                {Check(false,"Piermont moving HDRP measurement unsupported");yield break;}
                while(true)
                {
                    yield return eof;
                    if(piermontClip is not ("03-Walk" or "07-Driving" or "15-Jesse" or "02-FrontDoor"))
                    {leg=null;continue;}
                    RenderPipeline.SubmitRenderRequest(camera,request);
                    var pixel=AsyncGPUReadback.Request(rt,0,0,1,0,1,0,1);
                    pixel.WaitForCompletion();
                    double now=Time.realtimeSinceStartupAsDouble;
                    if(pixel.hasError)errors++;
                    if(leg==piermontClip && n<rows.Length)
                        rows[n++]=(leg,Time.frameCount,1000*(now-previous),camera.transform.position,PiermontDistrict.ActiveCells);
                    leg=piermontClip;
                    previous=now;
                }
            }
            finally
            {
                RenderTexture.ReleaseTemporary(rt);
                using var log=new StreamWriter(Path.Combine(folder,"Travel.csv"));
                log.WriteLine("leg,frame,ms,x,y,z,cells");
                for(int i=0;i<n;i++)
                {
                    var r=rows[i];
                    log.WriteLine(FormattableString.Invariant($"{r.leg},{r.frame},{r.ms:F5},{r.at.x:F3},{r.at.y:F3},{r.at.z:F3},{r.cells}"));
                }
                Check(n>0 && n<rows.Length && errors==0,$"Piermont moving HDRP frames {n} errors={errors}");
            }
        }

        IEnumerator PiermontFrames()
        {
            string path=Path.Combine(folder,"FilmFrames");
            Directory.CreateDirectory(path);
            int width=Screen.width,height=Screen.height,count=0;
            var camera=walker.view;
            var rt=RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            var request=new RenderPipeline.StandardRequest{destination=rt};
            var frame=new Texture2D(width,height,TextureFormat.RGB24,false);
            var eof=new WaitForEndOfFrame();
            double next=0;
            try
            {
                using var index=new StreamWriter(Path.Combine(path,"frames.csv"));
                index.WriteLine("clip,file,realtime_s,frame,activeCells,x,y,z,last_frame_ms,allocated_bytes,gfx_driver_bytes");
                while(true)
                {
                    yield return eof;
                    double now=Time.realtimeSinceStartupAsDouble;
                    if(piermontClip==null || now<next)continue;
                    next=now+1.0/60;
                    // The Windows backbuffer can be black when minimized. Render
                    // the live player camera after movement, without menu overlays.
                    var prior=RenderTexture.active;
                    try
                    {
                        RenderPipeline.SubmitRenderRequest(camera,request);
                        RenderTexture.active=rt;
                        frame.ReadPixels(new Rect(0,0,width,height),0,0,false);
                        if(count==0)Check(HasPicture(frame),"Piermont film has HDRP picture");
                        string name=$"frame-{count++:D6}.jpg";
                        File.WriteAllBytes(Path.Combine(path,name),frame.EncodeToJPG(90));
                        var p=transform.position;
                        index.WriteLine(FormattableString.Invariant($"{piermontClip},{name},{now:F6},{Time.frameCount},{PiermontDistrict.ActiveCells},{p.x:F3},{p.y:F3},{p.z:F3},{1000*Step:F3},{Profiler.GetTotalAllocatedMemoryLong()},{Profiler.GetAllocatedMemoryForGraphicsDriver()}"));
                        if(count%10==0)index.Flush();
                    }
                    finally { RenderTexture.active=prior; }
                }
            }
            finally
            {
                Destroy(frame);
                RenderTexture.ReleaseTemporary(rt);
                Check(count>0,$"Piermont recorded {count} timestamped player camera frames");
            }
        }

        // Keep the frame sample used for performance separate from film
        // (which includes readback, JPEG and filesystem costs).
        IEnumerator PiermontTiming()
        {
            const int limit=3000;
            var elapsed=new float[limit];
            var cells=new int[limit];
            var stamp=new double[limit];
            int n=0;
            double start=Time.realtimeSinceStartupAsDouble;
            while(n<limit && Time.realtimeSinceStartupAsDouble-start<6)
            {
                yield return null;
                stamp[n]=Time.realtimeSinceStartupAsDouble-start;
                elapsed[n]=1000*Step;
                cells[n++]=PiermontDistrict.ActiveCells;
            }
            using var log=new StreamWriter(Path.Combine(folder,"PiermontTiming.csv"));
            log.WriteLine("elapsed_s,frame_ms,active_cells");
            for(int i=0;i<n;i++)log.WriteLine(FormattableString.Invariant($"{stamp[i]:F6},{elapsed[i]:F4},{cells[i]}"));
            Array.Sort(elapsed,0,n);
            Check(n>=12,$"Piermont uncaptured frames n={n}");
            if(n>0)Debug.Log(FormattableString.Invariant($"PIERMONT PERF n={n} fps={n/stamp[n-1]:F2} p50={elapsed[n/2]:F2}ms p95={elapsed[Mathf.CeilToInt(n*.95f)-1]:F2}ms peak={elapsed[n-1]:F2}ms"));
            Debug.Log($"PIERMONT MEMORY UnityAllocated={Profiler.GetTotalAllocatedMemoryLong()} UnityReserved={Profiler.GetTotalReservedMemoryLong()} gfxDriver={Profiler.GetAllocatedMemoryForGraphicsDriver()} RAMcapacityMB={SystemInfo.systemMemorySize} GPUcapacityMB={SystemInfo.graphicsMemorySize}");
        }

        IEnumerator PiermontTour()
        {
            var args=Environment.GetCommandLineArgs();
            bool quick=Array.IndexOf(args,"-piermontQuick")>=0;
            bool video=!quick && Array.IndexOf(args,"-piermontVideo")>=0;
            var cam=walker.view;
            var clock=walker.menu.Clock;
            var cast=GetComponent<Cast>();
            var controller=GetComponent<CharacterController>();
            var car=walker.MesaCar;
            var day=clock.Now.Date.AddDays(1);
            clock.SkipTo(day.AddHours(14));
            Vector3 Site(float x,float z,float h=0)=>new Vector3(x,Street.Height(new Vector3(x,0,z))+h,z);
            yield return Place(4,-16.3f,0,Site(4,-16.3f).y);
            yield return Hold(Vector2.zero,1.4f);
            Check(!cast.IsJesse && controller.isGrounded && PiermontDistrict.ActiveCells>0,
                $"Walter grounded near home at {transform.position}, cells={PiermontDistrict.ActiveCells}");

            // Photographic viewpoints only. Restore the same camera and actor
            // before starting each gameplay route. No movement during a flyover.
            IEnumerator View(string name,Vector3 eye,Vector3 aim,float lens,string clip=null,Vector3 drift=default)
            {
                var previous=new Pose(cam.transform.position,cam.transform.rotation);
                float fov=cam.fieldOfView,far=cam.farClipPlane;
                int mask=cam.cullingMask;
                bool enabledBefore=walker.enabled;
                try
                {
                    walker.enabled=false;
                    CapturingHead=true;
                    cam.cullingMask=mask&~(1<<8);
                    cam.fieldOfView=lens;
                    cam.farClipPlane=Mathf.Max(far,850);
                    void Point(Vector3 at)
                    {
                        var rotation=(aim-at).normalized.y<-.99999f ? Quaternion.Euler(90,0,0) : Quaternion.LookRotation(aim-at);
                        cam.transform.SetPositionAndRotation(at,rotation);
                    }
                    Point(eye);
                    HDCamera.GetOrCreate(cam).Reset();
                    yield return Hold(Vector2.zero,.32f);
                    yield return CaptureActualCamera(name);
                    if(video && clip!=null)
                    {
                        piermontClip=clip;
                        for(float t=0;t<4;t+=Step)
                        {
                            Point(eye+drift*Mathf.SmoothStep(0,1,t/4));
                            yield return null;
                        }
                    }
                }
                finally
                {
                    piermontClip=null;
                    cam.transform.SetPositionAndRotation(previous.position,previous.rotation);
                    cam.cullingMask=mask;cam.farClipPlane=far;cam.fieldOfView=fov;
                    walker.enabled=enabledBefore;CapturingHead=false;
                    HDCamera.GetOrCreate(cam).Reset();
                }
            }

            // Waypoints feed the normal gait, input and door-push path. A blocked
            // waypoint ends that continuous route rather than moving through it.
            bool clear=true;
            float peak=0;
            IEnumerator Go(float x,float z,string label,GroundGait gait=GroundGait.Walk)
            {
                if(!clear)yield break;
                var goal=new Vector2(x,z);
                var start=Position;
                float heading=Mathf.Atan2(x-start.x,z-start.y)*Mathf.Rad2Deg;
                walker.SetOrbit(heading,9,2.24f);
                walker.TestGait=gait;
                float timeout=5+Vector2.Distance(start,goal)*1.6f;
                float best=float.MaxValue,stalled=0;
                while(timeout>0 && stalled<3)
                {
                    Vector2 delta=goal-Position;
                    float d=delta.magnitude;
                    if(d<.15f)break;
                    if(d<best-.05f){best=d;stalled=0;}
                    if(d<3)walker.TestGait=GroundGait.Walk;
                    InputVector=LocalInput(delta.normalized*Mathf.Clamp(d*2.7f,.28f,1),heading);
                    yield return null;
                    timeout-=Step;stalled+=Step;
                    peak=Mathf.Max(peak,Mathf.Abs(walker.Doors.FrontAngle));
                }
                yield return Hold(Vector2.zero,.3f);
                clear=Vector2.Distance(goal,Position)<.36f && controller.enabled && controller.isGrounded;
                Check(clear,$"Piermont {label} {gait} from={start} target={goal} reached={transform.position:F3} grounded={controller.isGrounded} cells={PiermontDistrict.ActiveCells}");
            }

            // Same aim and trigger actions as the house-window probe. This
            // route leaves the hit aperture in place across distant visits.
            BoxCollider[] glass=null;
            string broken=null;
            void GlassState(string label)
            {
                Check(broken!=null && glass.All(p=>p && p.enabled==(p.name!=broken)),
                    $"Piermont only {broken} open {label}");
            }
            IEnumerator Window()
            {
                glass=FindObjectsByType<BoxCollider>().Where(p=>p.enabled &&
                    p.gameObject.layer==Revolver.TargetLayer &&
                    p.name.StartsWith("HouseWindow_Breakfast_",StringComparison.Ordinal)).ToArray();
                Check(glass.Length==4,"Piermont four intact breakfast panes");
                if(glass.Length!=4)yield break;
                var room=glass[0].bounds;
                foreach(var pane in glass)room.Encapsulate(pane.bounds);
                var station=room.center+Vector3.back*1.9f;
                var wheel=walker.menu.Wheel;
                wheel.Begin();wheel.Point(Vector2.one*4f);wheel.End(true);
                yield return Place(station.x,station.z,0);
                piermontClip="08-Glass";
                walker.TestAim=true;
                yield return Hold(Vector2.zero,.8f);
                Vector3 target=Vector3.zero;
                // Use the same lower pane across runs. Unspecified collider
                // enumeration order sometimes chose D behind the curtain,
                // visible to the shoulder camera but blocked at the muzzle.
                foreach(var pane in glass.Where(p=>p.name=="HouseWindow_Breakfast_B"))
                {
                    var box=pane.bounds;
                    foreach(var offset in new[]{Vector2.zero,new Vector2(-.46f,.21f),
                        new Vector2(.35f,-.26f),new Vector2(-.15f,.57f),new Vector2(.67f,-.58f)})
                    {
                        target=box.center+new Vector3(offset.x*box.extents.x,offset.y*box.extents.y,0);
                        var d=target-cam.transform.position;
                        if(walker.Weapon.ProbeSurface(new Ray(cam.transform.position,d.normalized),d.magnitude+.06f)!=pane.name)continue;
                        broken=pane.name;
                        break;
                    }
                    if(broken!=null)break;
                }
                Check(broken!=null,"Piermont breakfast window visible");
                if(broken==null)yield break;
                yield return AimAtVisiblePoint(target,broken);
                if(!centered)yield break;
                yield return CaptureActualCamera("GlassBefore");
                yield return PlayerFire(broken);
                yield return Hold(Vector2.zero,1.3f);
                GlassState("after shot");
                yield return CaptureActualCamera("GlassAfter");
            }
            IEnumerator Tap(KeyCode key)
            {
                walker.menu.TestPhoneKey=key;
                yield return null;
                yield return null;
            }
            IEnumerator Landmarks()
            {
                string[] names={"Walter","Saul","A1A","Jesse","LosPollos"};
                var places=new[]{new Vector2(0,-16.3f),new Vector2(415.12f,336.45f),
                    new Vector2(96.45f,-1781.15f),new Vector2(-10611,-3866.1f),
                    new Vector2(CityBuildings.LosPollosCentre.x,CityBuildings.LosPollosCentre.z-11f)};
                var parked=car.Position;
                int health=walker.Health.Hp;
                piermontClip="14-Landmarks";
                foreach(int i in new[]{1,2,3,4,0})
                {
                    yield return Tap(KeyCode.F6);
                    Check(walker.menu.DevelopmentTeleportOpen,"F6 menu "+names[i]);
                    for(int arrow=0;arrow<i;arrow++)yield return Tap(KeyCode.DownArrow);
                    yield return Tap(KeyCode.Return);
                    yield return Hold(Vector2.zero,1.6f);
                    Check(!walker.menu.DevelopmentTeleportOpen && controller.isGrounded &&
                        Vector2.Distance(Position,places[i])<.25f && !cast.IsJesse &&
                        walker.Health.Hp==health && Vector3.Distance(parked,car.Position)<.05f,
                        $"F6 {names[i]} arrival={transform.position}, cells={PiermontDistrict.ActiveCells}");
                    if(walker.menu.DevelopmentTeleportOpen)yield return Tap(KeyCode.Escape);
                    yield return CaptureActualCamera("F6-"+names[i]);
                    if(i==4)
                    {
                        Vector3 centre=CityBuildings.LosPollosCentre;
                        yield return View("Restaurant",centre+new Vector3(7,4,-35),centre+new Vector3(0,3,-6),52);
                        piermontClip="14-Landmarks";
                    }
                }
                piermontClip=null;
                if(broken!=null)GlassState("after F6 return");
            }

            IEnumerator Seams()
            {
                yield return View("GarageRake",Site(-10,-17,1.63f),Site(-19.03f,-7.36f,3.35f),49);
                yield return View("OrlandoRake",Site(-20,-27,1.77f),Site(-11.81f,-36.68f,3.26f),50);
                yield return View("SouthRake",Site(26,-17,1.65f),Site(33.1f,-7.77f,3.5f),50);
            }

            // Isolate surface diagnostics from the timed route. No input replay,
            // video capture, or modification of the camera benchmark.
            if(Array.IndexOf(args,"-piermontFinishes")>=0)
            {
                yield return Seams();
                yield return View("PiermontBays",Site(38,-22,3.6f),Site(48,-6,2.32f),53);
                yield return View("Canopy",Site(43,10.4f,3.8f),Site(49.97f,14.7f,6.6f),63);
                yield return View("RearBorder",Site(46,12.5f,4.35f),Site(47,18.1f,.75f),65);
                yield return View("Treetops",Site(31,-3,13.2f),Site(21,28,5),55);
                yield return View("BoardFence",Site(44,12.4f,1.68f),Site(51,18.2f,1.4f),60);
                yield return View("Fronts",Site(-3,-25,1.65f),Site(-14,-7,2.1f),51);
                clock.SkipTo(day.AddHours(22));
                yield return Hold(Vector2.zero,2);
                yield return View("CanopyNight",Site(43,10.4f,3.8f),Site(49.97f,14.7f,6.6f),63);
                Debug.Log($"ABQ PIERMONT finishes. Passed = {!failed}");
                Application.Quit(failed?1:0);
                yield break;
            }

            bool travel=!quick && !video && Array.IndexOf(args,"-piermontTravel")>=0;
            IEnumerator film=video?PiermontFrames():travel?TravelFrames():null;
            if(film!=null)StartCoroutine(film);
            try
            {
                yield return View("Garage",Site(5,-23,1.68f),Site(5,-4,1.82f),60,"11a-Day",Vector3.left*5);
                yield return View("PiermontEast",Site(-23,-24,2.1f),Site(6,-16,1.95f),64);
                yield return View("PiermontWest",Site(33,-20,1.8f),Site(1,-28,1.95f),66);
                yield return View("Overview",new Vector3(10,418,5),new Vector3(10,0,5),66,"01-Overview",Vector3.down*180);
                if(!quick)
                {
                    yield return View("Fronts",Site(-3,-25,1.65f),Site(-14,-7,2.1f),51,"04-Facades",Vector3.left*13);
                    // Same lens and station, change real streaming distance by
                    // moving the focus along Piermont between photographic views.
                    foreach(var sample in new[]{(x:87f,name:"FrontsMid"),(x:169f,name:"FrontsFar")})
                    {
                        yield return Place(sample.x,-23,0,Site(sample.x,-23).y);
                        yield return Hold(Vector2.zero,2);
                        yield return View(sample.name,Site(-3,-25,1.65f),Site(-14,-7,2.1f),51);
                    }
                    // Visit the actual block before photographing its close LOD.
                    foreach(var sample in new[]{
                        (x:-145f,z:91f,tx:-170f,tz:92f,name:"LaPlaya",clip:"14-UpperFloor"),
                        (x:-148f,z:-2f,tx:-124f,tz:-8f,name:"LowWing",clip:(string)null),
                        (x:-233f,z:-32f,tx:-212f,tz:-30f,name:"BayCourt",clip:(string)null),
                        (x:66f,z:-25f,tx:71f,tz:-1f,name:"Veneer",clip:"15-Veneer"),
                        (x:214f,z:-20f,tx:205f,tz:4f,name:"Brick",clip:(string)null),
                        (x:93f,z:59f,tx:93f,tz:32f,name:"Siding",clip:(string)null)})
                    {
                        yield return Place(sample.x,sample.z,0,Site(sample.x,sample.z).y);
                        yield return Hold(Vector2.zero,1.8f);
                        yield return View(sample.name,Site(sample.x,sample.z,2f),Site(sample.tx,sample.tz,2.4f),
                            48,sample.clip,sample.x<0?Vector3.back*9:Vector3.right*10);
                        if(sample.name=="LaPlaya")
                        {
                            yield return View("UpperWing",Site(-153,78,6),Site(-170,92,3.8f),49);
                            yield return View("CrossGables",Site(-150,51,4.4f),Site(-169,37,2.7f),51);
                        }
                        if(sample.name=="Veneer")
                        {
                            yield return View("Recess",Site(72,-15.5f,1.66f),Site(75,-9.6f,1.56f),55);
                            yield return View("PiermontBays",Site(38,-22,3.6f),Site(48,-6,2.32f),53,"16-Bays",Vector3.right*8);
                            yield return View("PiermontFront",Site(71,-24,1.85f),Site(71,-7,1.74f),50);
                            yield return View("GravelBed",Site(61,-19,2.15f),Site(73.5f,-12,1.3f),55,
                                "17-Garden",Vector3.right*7);
                        }
                        if(sample.name=="Siding")
                        {
                            yield return View("Espejo",Site(72,58,1.9f),Site(72,43,1.65f),57);
                            yield return View("EspejoPath",Site(67,57,2),Site(73.5f,47,1.1f),54);
                            yield return View("GardenWalls",Site(81,78,10),Site(72,99,.9f),54,
                                "18-Parcels",Vector3.right*14);
                            yield return View("Ironwork",Site(72,139,1.9f),Site(83,131,1.4f),55);
                        }
                    }
                    yield return View("SideRun",Site(128.8f,-12,2.4f),Site(128.8f,-2,1.35f),61);
                    yield return View("Courtyards",Site(95,49,32),Site(75,14,1),57);
                    yield return View("BlockWall",Site(84,91,5.4f),Site(75,100,1),61);
                    yield return Place(-34.3f,203.9f,0,Site(-34.3f,203.9f).y);
                    yield return Hold(Vector2.zero,2);
                    yield return View("RearJunction",Site(-34.3f,203.9f,3.8f),Site(-41.4f,211,1.05f),63);
                    yield return Place(4,-16.3f,0,Site(4,-16.3f).y);
                    yield return Hold(Vector2.zero,2);
                    yield return View("PatioRoof",Site(24.1f,18.3f,2),Site(24.5f,11.3f,1.5f),60);
                    yield return View("DryCreek",Site(24.5f,-25.5f,2.25f),Site(31,-34,1),60);
                    yield return View("OpenGate",Site(40.65f,-10.65f,1.65f),Site(38.85f,-5.7f,1.32f),61);
                    yield return View("BoardFence",Site(44,12.4f,1.68f),Site(51,18.2f,1.4f),60);
                    yield return View("Canopy",Site(43,10.4f,3.8f),Site(49.97f,14.7f,6.6f),63,
                        "19-Canopy",Vector3.left*4);
                    yield return View("RearBorder",Site(46,12.5f,4.35f),Site(47,18.1f,.75f),65);
                    yield return View("Treetops",Site(31,-3,13.2f),Site(21,28,5),55);
                    yield return Seams();
                    yield return View("PaleGable",Site(33,-22,1.75f),Site(33,-38,1.85f),55);
                    yield return View("Timber",Site(-8,-23,1.75f),Site(-8,-39,1.7f),56);
                    yield return View("SouthGable",Site(22,-23,1.8f),Site(31,-4,2.3f),55);
                    yield return View("OrlandoGate",Site(16,-34,1.72f),Site(4,-47,1.55f),64);
                    yield return View("Hedge",Site(8,-43,1.8f),Site(22,-49,1.7f),62);
                    yield return View("Orlando",Site(-2,-32,7.2f),Site(13,-22,.2f),60,"05-Orlando",Vector3.right*9);
                    yield return View("Verge",Site(17,-23,1.55f),Site(33,-37,2.4f),58,"06-Verge",Vector3.right*12);
                    yield return View("Block",Site(45,-85,56),Site(6,-18,0),60,"09-Geometry",Vector3.left*55);
                    yield return View("HouseContext",Site(-2,-21,1.58f),Site(3.8f,-3,1.9f),60,"10-Context",Vector3.right*9);
                    walker.SetOrbit(90,8,2.38f);
                    yield return Hold(Vector2.zero,1.1f);
                    yield return PiermontTiming();
                    if(video)
                    {
                        piermontClip="13-Performance";
                        yield return Hold(Vector2.zero,5);
                        piermontClip=null;
                    }
                    yield return Place(1.81f,-3.45f,90);
                    walker.SetOrbit(90,9,1.76f);
                    yield return CaptureActualCamera("Interior");
                    piermontClip="02-FrontDoor";
                    yield return Go(3.92f,-3.45f,"outward door");
                    yield return Go(4.02f,-9.6f,"front path");
                    yield return Go(4.09f,-16.3f,"sidewalk");
                    Check(clear && peak>50,$"front door outward peak {peak:F1}");
                    peak=0;
                    yield return Go(4.02f,-9.6f,"return");
                    yield return Go(3.92f,-3.45f,"porch");
                    yield return Go(1.81f,-3.45f,"return inside");
                    Check(clear && peak>50,$"front door inward peak {peak:F1}");
                    piermontClip=null;
                    yield return Place(4,-16.3f,0,Site(4,-16.3f).y);
                    clear=true;
                    piermontClip="03-Walk";
                    yield return Go(-14,-16.3f,"near sidewalk");
                    yield return Go(-14,-28.9f,"cross both curbs");
                    yield return Go(12.8f,-28.9f,"opposite side",GroundGait.Jog);
                    yield return Go(12.8f,-75,"Orlando",GroundGait.Run);
                    yield return Go(12.8f,-23,"return",GroundGait.Sprint);
                    piermontClip=null;
                    yield return CaptureActualCamera("WalterStreet");
                    yield return Window();
                    walker.TestAim=walker.TestFire=false;
                    walker.TestLook=InputVector=Vector2.zero;
                    piermontClip=null;
                    yield return Hold(Vector2.zero,.75f);

                    // Switching heroes takes the player far beyond the district.
                    // Observe the actual live cell count, including the return.
                    int near=PiermontDistrict.ActiveCells;
                    piermontClip="12-Streaming";
                    Check(cast.SwitchTo(true),"Jesse selected");
                    yield return Hold(Vector2.zero,2);
                    int away=PiermontDistrict.ActiveCells;
                    Check(cast.IsJesse && away<near,$"far checkpoint={Position}, cells {near}->{away}");
                    yield return Place(-24,-22.8f,90,Site(-24,-22.8f).y);
                    yield return Hold(Vector2.zero,1.4f);
                    Check(PiermontDistrict.ActiveCells>away && controller.isGrounded,
                        $"near cells restored {away}->{PiermontDistrict.ActiveCells}");
                    piermontClip="15-Jesse";
                    clear=true;
                    yield return Go(2,-22.8f,"Jesse across block",GroundGait.Jog);
                    yield return Go(30,-22.8f,"Jesse crosses junction",GroundGait.Run);
                    piermontClip=null;
                    yield return CaptureActualCamera("JesseStreet");
                    Check(cast.SwitchTo(false),"return to Walter");
                    yield return Hold(Vector2.zero,1);
                    yield return Landmarks();

                    // Teleport stress is separate from the uninterrupted walk and drive.
                    // Exercise a live boundary and the remote ground in alternating order.
                    int crossed=0;
                    float slowest=0;
                    for(int i=0;i<12;i++)
                    {
                        var p=i%4==3?new Vector3(-2500,-.045f,-2200):Site(i%2==0?57:63,-23.9f);
                        yield return Place(p.x,p.z,i%2==0?90:270,p.y);
                        for(int frame=0;frame<24;frame++)
                        {
                            yield return null;
                            slowest=Mathf.Max(slowest,Time.unscaledDeltaTime);
                        }
                        if(controller.isGrounded && Vector2.Distance(Position,new Vector2(p.x,p.z))<.4f)crossed++;
                    }
                    Check(crossed==12,$"Piermont stress grounded {crossed}/12, peak observed frame {1000*slowest:F2}ms");
                    if(broken!=null)GlassState("after streaming stress");

                    yield return Place(-.41f,-1.23f,0);
                    TakeKeys=true;yield return null;TakeKeys=false;
                    yield return Hold(Vector2.zero,1);
                    walker.Keys.Pocket();
                    // Set up only the initial parking position. From key-on to
                    // parking all displacement and steering are the Mesa's own.
                    var start=Site(-38,-23.9f);
                    car.Root.SetPositionAndRotation(start,Quaternion.Euler(0,90,0));
                    Physics.SyncTransforms();
                    var door=car.DriverThresholdWorld;
                    yield return Place(door.x,door.z,0,Street.Height(door));
                    UseHatch=true;car.TestKey=KeyCode.E;yield return null;
                    UseHatch=false;car.TestKey=KeyCode.None;
                    yield return Hold(Vector2.zero,3.8f);
                    Check(car.Seated && car.Running,"Mesa entered and running");
                    piermontClip="07-Driving";
                    float speed=0;
                    for(float t=0;t<34 && car.Seated && car.Position.x<104 && car.Condition==1;t+=Step)
                    {
                        float yaw=90+Mathf.Clamp((car.Position.z-start.z)*6,-12,12);
                        InputVector=new Vector2(Mathf.Clamp(Mathf.DeltaAngle(car.Heading,yaw)*.075f,-1,1),
                            Mathf.Clamp01((9-car.Speed)*.45f+.20f));
                        speed=Mathf.Max(speed,car.Speed);
                        yield return null;
                    }
                    car.TestBrake=true;
                    yield return Hold(Vector2.zero,2.6f);
                    piermontClip=null;
                    Check(car.Seated && car.Position.x>=104 && car.Condition==1 && Mathf.Abs(car.Speed)<.05f,
                        $"Mesa crossing and braking start={start} end={car.Position} peak={speed:F2} m/s");
                    yield return CaptureActualCamera("MesaParked");
                    car.TestBrake=false;
                    clock.SkipTo(day.AddHours(22));
                    yield return Hold(Vector2.zero,2);
                    yield return View("CanopyNight",Site(43,10.4f,3.8f),Site(49.97f,14.7f,6.6f),63);
                    yield return View("PiermontNight",Site(5,-23,1.68f),Site(5,-4,1.82f),60,"11b-Night",Vector3.left*5);
                }
            }
            finally
            {
                piermontClip=null;
                if(film!=null){StopCoroutine(film);(film as IDisposable)?.Dispose();}
                InputVector=Vector2.zero;
                TakeKeys=UseHatch=car.TestBrake=false;
                car.TestKey=KeyCode.None;
                walker.TestGait=GroundGait.Walk;
            }
            Debug.Log($"ABQ PIERMONT complete. Passed = {!failed}");
            Application.Quit(failed?1:0);
        }
    }
}
