using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace ABQ
{
    // Activated only by -abqTest -abqA1ACarWash. No unrelated gameplay/graphics tests.
    public sealed partial class Probe
    {
        IEnumerator A1ACarWashOnly()
        {
            var args=Environment.GetCommandLineArgs(); int opt=Array.IndexOf(args,"-a1aOutput"); bool visualOnly=Array.IndexOf(args,"-a1aVisualOnly")>=0;
            if(opt>=0 && opt+1<args.Length){ folder=Path.GetFullPath(args[opt+1]); Directory.CreateDirectory(folder); }
            var site=GameObject.Find("A1A Car Wash site");
            Check(site && !GameObject.Find("A1A building") && !GameObject.Find("A1A glass front") &&
                !GameObject.Find("A1A canopy"),"unique authored A1A replaces primitive placeholder");
            if(!site){Application.Quit(1);yield break;}
            if(Array.IndexOf(args,"-a1aRinse")>=0){yield return RinseDrive(site.transform.position);yield break;}
            if(Array.IndexOf(args,"-a1aReload")>=0){yield return A1AReloadOnly(site);yield break;}
            if(Array.IndexOf(args,"-a1aCashier")>=0){yield return A1ACashierOnly(site);yield break;}
            if(Array.IndexOf(args,"-a1aFixes")>=0){yield return A1ACarWashFixes(site);yield break;}
            var centre=site.transform.position;
            Vector3 W(float x,float y,float z)=>centre+new Vector3(x,y,z);
            Check(Vector3.Distance(centre,new Vector3(118.1f,0,-1772.9f))<.035f,
                "reference scale and playable site adjacent to old road approaches: "+centre);
            Check(GameObject.Find("Saul Goodman office site"),"separate existing Saul landmark still present");
            var boxes=site.GetComponentsInChildren<Collider>().Where(c=>c.gameObject.layer==0 && c.enabled && !c.isTrigger).ToArray();
            var rr=site.GetComponentsInChildren<MeshRenderer>();
            Check(rr.Length>10 && rr.All(r=>r.sharedMaterial && r.sharedMaterial.shader.name=="HDRP/Lit"),
                "HDRP mesh/material coverage: "+rr.Length);
            Check(boxes.Length>=12 && boxes.All(c=>c is BoxCollider),"efficient authored physical boxes: "+boxes.Length);
            Check(site.GetComponentsInChildren<LODGroup>().Length>=2,"distance-based landmark renderer groups");
            var bounds=new Bounds(centre,Vector3.zero);
            foreach(var r in rr)bounds.Encapsulate(r.bounds);
            Check(bounds.size.x>49 && bounds.size.x<84 && bounds.size.z>14 && bounds.size.z<44 &&
                bounds.max.y>centre.y+9 && bounds.max.y<centre.y+15,
                $"model bounds in world metres: {bounds.min} .. {bounds.max}");
            var lights=site.GetComponentsInChildren<Light>();
            Debug.Log($"A1A QA COUNTS renderers={rr.Length}, physical={boxes.Length}, LODs={site.GetComponentsInChildren<LODGroup>().Length}, local lights={lights.Length}");
            Check(lights.Length>=5,"local fixtures illuminate the tunnel and public/customer areas");
            Physics.SyncTransforms();

            Collider FirstSite(Vector3 origin,Vector3 direction,float distance)
            {
                return Physics.RaycastAll(origin,direction,distance,1,QueryTriggerInteraction.Ignore)
                    .OrderBy(x=>x.distance).Select(x=>x.collider)
                    .FirstOrDefault(c=>c.transform.IsChildOf(site.transform));
            }
            bool Support(Vector3 at,out float y)
            {
                y=float.NaN;
                var hit=Physics.RaycastAll(at+Vector3.up*.65f,Vector3.down,1.3f,1,QueryTriggerInteraction.Ignore)
                    .Where(h=>h.collider.transform.IsChildOf(site.transform) && h.normal.y>.65f).OrderBy(h=>h.distance).FirstOrDefault();
                if(!hit.collider)return false;
                y=hit.point.y;return true;
            }
            bool RoadClear(Vector3 point,Vector3 half)
            {
                return !Physics.OverlapBox(point,half,Quaternion.identity,1,QueryTriggerInteraction.Ignore)
                    .Any(c=>c.transform.IsChildOf(site.transform));
            }
            Check(RoadNetwork.TryHeight(new Vector3(75,0,centre.z),out _) &&
                RoadNetwork.TryHeight(new Vector3(centre.x,0,-1800),out _) &&
                RoadClear(new Vector3(75,1.3f,centre.z),new Vector3(3.88f,1.23f,19f)) &&
                RoadClear(new Vector3(centre.x,1.3f,-1800),new Vector3(37.8f,1.23f,6.85f)),
                "both existing access roads and driving lanes remain unobstructed");

            // Same vehicle envelope as Mesa (1.88 m body width, 4.60 m long);
            // these casts complement, but never substitute for, the real drive below.
            var east=Quaternion.Euler(0,90,0);
            var extent=new Vector3(.94f,.79f,2.30f);
            var path=Physics.BoxCastAll(W(-43.1f,.88f,3.3f),extent,Vector3.right,east,76.1f,1,QueryTriggerInteraction.Ignore);
            var siteHits=path.Where(h=>h.collider.transform.IsChildOf(site.transform)).Select(h=>h.collider.name).Distinct().ToArray();
            Check(siteHits.Length==0,"full car-sized envelope from actual west road through both tunnel portals: "+string.Join(", ",siteHits));
            bool supported=true;float gradeError=0;
            foreach(float x in new[]{-36f,-28f,-24.5f,-18f,-8f,0f,8f,18f,24.5f,28f,33f})
                foreach(float z in new[]{3.3f-.794f,3.3f+.794f})
                {
                    var p=W(x,0,z);
                    bool ok=Support(p,out float y);
                    supported &= ok;
                    if(ok)gradeError=Mathf.Max(gradeError,Mathf.Abs(y-Street.Height(p)));
                }
            Check(supported && gradeError<.105f,$"both continuous wheel tracks have authored support; grade mismatch max={gradeError:F3}m");
            // Free marked detailing stall; approach from the forecourt, not across the deliberate outer curb.
            var parking=Physics.BoxCastAll(W(-2.04167f,.88f,-13.4f),extent,Vector3.forward,Quaternion.identity,3.3f,1,QueryTriggerInteraction.Ignore);
            Check(!parking.Any(h=>h.collider.transform.IsChildOf(site.transform)) &&
                Support(W(-2.04167f-.794f,0,-10.1f-1.375f),out _) && Support(W(-2.04167f+.794f,0,-10.1f+1.375f),out _),
                "marked detailing/parking stall has a car-sized approach, ground and clear stopping envelope");
            var post=FirstSite(W(-33.05f,1.25f,-6.30f),Vector3.right,1.7f);
            Check(post && post.name.IndexOf("CanopyPost",StringComparison.OrdinalIgnoreCase)>=0,
                "actual visible canopy column blocks movement: "+(post?post.name:"none"));
            var entry=site.GetComponentsInChildren<SaulOfficeDoor>().SingleOrDefault(d=>d.DoorId=="A1A_PUBLIC_ENTRY");
            var entryHit=FirstSite(W(-21.65f,1.15f,-6.85f),Vector3.forward,1.65f);
            Check(entry&&entryHit&&entryHit.transform.IsChildOf(entry.transform)&&Mathf.Abs(entry.Angle)<.15f,
                "closed public entrance is blocked only by its actual movable door leaf");
            var glazing=FirstSite(W(-27,5.1f,0),Vector3.right,3.1f);
            Check(glazing,"upper end glazing/window plane is physical: "+(glazing?glazing.name:"none"));
            var tunnelWall=FirstSite(W(0,1.35f,3.3f),Vector3.forward,4f);
            Check(tunnelWall,"tunnel actual side surfaces and equipment are physical: "+(tunnelWall?tunnelWall.name:"none"));

            // Stage the actual avatar on the landmark before sampling local exposure and LODs.
            yield return Place(centre.x,centre.z-15f,0,-.04f);
            walker.SetOrbit(0,8,2.1f);
            var date=walker.menu.Clock.Now.Date;
            walker.menu.Clock.SkipTo(date.AddHours(14));
            yield return Hold(Vector2.zero,1.5f);
            var cam=walker.view;
            IEnumerator Capture(string label,Vector3 station,Vector3 target,float fov)
            {
                bool was=walker.enabled; int layers=cam.cullingMask;float fo=cam.fieldOfView;
                var priorPose=new Pose(cam.transform.position,cam.transform.rotation);
                try
                {
                    CapturingHead=true;walker.enabled=false;cam.cullingMask=layers&~(1<<8);
                    cam.transform.SetPositionAndRotation(station,Quaternion.LookRotation(target-station));
                    cam.fieldOfView=fov;HDCamera.GetOrCreate(cam).Reset();
                    // Render THIS actual Unity player camera; the hidden Windows
                    // backbuffer can be entirely black even though physical checks pass.
                    int width=Mathf.Max(640,Screen.width),height=Mathf.Max(360,Screen.height);
                    var rt=RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
                    var request=new RenderPipeline.StandardRequest{destination=rt};
                    var prior=RenderTexture.active;Texture2D frame=null;
                    try
                    {
                        Check(RenderPipeline.SupportsRenderRequest(cam,request),"HDRP player camera supports "+label);
                        for(int sample=0;sample<6;sample++){yield return null;RenderPipeline.SubmitRenderRequest(cam,request);}
                        RenderTexture.active=rt;
                        frame=new Texture2D(width,height,TextureFormat.RGB24,false);
                        frame.ReadPixels(new Rect(0,0,width,height),0,0);frame.Apply(false);
                        Check(HasPicture(frame),label+" actual rendered frame");
                        File.WriteAllBytes(Path.Combine(folder,label+".png"),frame.EncodeToPNG());
                        Debug.Log($"A1A CAMERA {label}: {cam.name}, eye={station}, aim={target}, FOV={fov}, mask={cam.cullingMask}, {width}x{height}");
                    }
                    finally {RenderTexture.active=prior;if(frame)Destroy(frame);RenderTexture.ReleaseTemporary(rt);}
                }
                finally
                {
                    cam.transform.SetPositionAndRotation(priorPose.position,priorPose.rotation);
                    cam.fieldOfView=fo;cam.cullingMask=layers;HDCamera.GetOrCreate(cam).Reset();
                    walker.enabled=was;CapturingHead=false;
                }
            }
            // Source-comparable angles at common resolution, including both long and short ends.
            yield return Capture("01_Road_Day",W(-20,2.15f,-27.1f),W(-7,4.0f,-1),67);
            yield return Capture("02_Main_Facade_South",W(0,2.4f,-39f),W(0,4.5f,0),60);
            yield return Capture("03_Reference_Oblique",W(-37,1.3f,-30),W(5,4,0),70);
            yield return Capture("04_Parking",W(3,1.67f,-16.2f),W(-4,3.8f,-5.7f),78);
            yield return Capture("07_North_Long_Side",W(0,2.4f,39),W(0,4.5f,0),60);
            yield return Capture("08_East_Rear",W(43,2.05f,11),W(24.5f,4.0f,0),66);
            yield return Capture("09_West_Glazed_Gable",W(-43,2.0f,-1.7f),W(-24.5f,4.5f,0),62);
            yield return Capture("10_Roof",W(0,24,-24),W(0,4,0),65);
            yield return Capture("11_Glazing",W(-29,3.3f,-2.8f),W(-24.5f,4.8f,0),72);
            yield return Capture("12_Canopy_Columns",W(-14,1.67f,-13.9f),W(-4,3.0f,-8.7f),75);
            yield return Capture("13_Tunnel_Entry",W(-30,1.58f,3.3f),W(-15,1.77f,3.3f),76);
            yield return Capture("14_Tunnel_Exit",W(30,1.58f,3.3f),W(15,1.77f,3.3f),76);
            yield return Capture("15_Tunnel_Interior",W(0,1.60f,3.3f),W(10,1.75f,3.3f),78);
            yield return Capture("16_Pylon_Signage",W(24,2.30f,-19),W(37,6.35f,-16.1f),57);

            // Focused visual-only rerun: the previous complete player pass retained the
            // unteleported visitor and actual driven Mesa traversal evidence.
            if(visualOnly)
            {
                yield return Place(centre.x-21.65f,centre.z-12f,0,-.04f);
                walker.SetOrbit(0,8,2.1f);
                yield return Capture("05_Character_Entrance",W(-21.65f,1.67f,-10.2f),W(-21.65f,1.44f,-6.05f),70);
                yield return Place(centre.x-17.25f,centre.z-2.20f,0,.055f);
                yield return Hold(Vector2.zero,.4f);
                yield return Capture("17_Customer_Lobby",W(-20.3f,1.65f,-3.3f),W(-14.6f,1.42f,-2.95f),75);
                yield return Place(centre.x,centre.z-15f,0,-.04f);
                walker.menu.Clock.SkipTo(date.AddDays(1).AddHours(1));
                yield return Hold(Vector2.zero,1.5f);
                Check(walker.Sky.Moon.y>0,"real evening sky active for landmark night evidence");
                yield return Capture("18_Front_Night",W(-37,1.8f,-30),W(5,4,0),70);
                Debug.Log($"A1A CAR WASH VISUAL ONLY complete. Passed = {!failed}; evidence={folder}");
                Application.Quit(failed?1:0); yield break;
            }
            // Actual character movement from the forecourt through the open glazed
            // leaf to customer area and back, never setting the pose across the threshold.
            float entryPeak=0;
            IEnumerator WalkTo(Vector3 goal)
            {
                var target=new Vector2(goal.x,goal.z);
                for(float timeout=3+Vector2.Distance(target,Position)*1.6f;
                    timeout>0 && Vector2.Distance(target,Position)>.13f;timeout-=Step)
                { InputVector=(target-Position).normalized;yield return null;if(entry)entryPeak=Mathf.Max(entryPeak,Mathf.Abs(entry.Angle)); }
                yield return Hold(Vector2.zero,.16f);
                Check(Vector2.Distance(target,Position)<=.20f,$"actual visitor reached ({goal.x:F2},{goal.z:F2}) at {Position}");
            }
            yield return Place(centre.x-21.65f,centre.z-12f,0,-.04f);
            walker.SetOrbit(0,8,2.1f);
            yield return Capture("05_Character_Entrance",W(-21.65f,1.67f,-10.2f),W(-21.65f,1.44f,-6.05f),70);
            yield return WalkTo(W(-21.65f,0,-6.05f));
            yield return WalkTo(W(-21.65f,0,-3.7f));
            Check(transform.position.z>centre.z-4.0f && GetComponent<CharacterController>().isGrounded,
                "actual visitor crossed glass entrance and stands on lobby floor");
            Check(entry&&entryPeak>=Mathf.Abs(entry.OpenAngle)*.82f,"actual public door opened while the visitor crossed from outside");
            // Revised U-return counter blocks the old direct diagonal at x=-19.42.
            // Walk around it along the clear authored customer aisle.
            yield return WalkTo(W(-21.65f,0,-2.20f));
            yield return WalkTo(W(-17.25f,0,-2.20f));
            var till=FirstSite(transform.position+Vector3.up*.70f,Vector3.back,1.3f);
            Check(till&&till.name.EndsWith("LobbyCashierCounter",StringComparison.Ordinal)&&GetComponent<CharacterController>().isGrounded,
                "actual counter is reachable and physical from the clear customer aisle");
            yield return Hold(Vector2.zero,2f);
            Check(entry&&Mathf.Abs(entry.Angle)<.15f,"actual public door returns closed after visitor enters");
            yield return Capture("17_Customer_Lobby",W(-20.3f,1.65f,-3.3f),W(-14.6f,1.42f,-2.95f),75);
            entryPeak=0;
            yield return WalkTo(W(-21.65f,0,-2.20f));
            yield return WalkTo(W(-21.65f,0,-3.7f));
            yield return WalkTo(W(-21.65f,0,-12.0f));
            Check(entry&&entryPeak>=Mathf.Abs(entry.OpenAngle)*.82f,"actual public door opens for the exiting visitor");
            yield return Hold(Vector2.zero,2f);
            Check(entry&&Mathf.Abs(entry.Angle)<.15f,"actual public door returns closed after exit");
            Check(transform.position.z<centre.z-11.8f && GetComponent<CharacterController>().isGrounded,
                "actual visitor left lobby freely toward parking");

            // Real parked Mesa setup. No pose/speed changes after boarding until
            // natural entry, drive through the lot and both portals, stop and exit.
            var car=walker.Car;var body=GetComponent<CharacterController>();
            var mesaObject=GameObject.Find("Cernado Mesa");
            Check(mesaObject && !car.Occupied && car.Speed==0,"parked factory Mesa available for local A1A test");
            if(!mesaObject || car.Occupied || car.Speed!=0)
            {Application.Quit(1);yield break;}
            var mesa=mesaObject.transform;
            IEnumerator Tap(KeyCode key)
            {
                car.TestKey=key;UseHatch=key==KeyCode.E;yield return null;car.TestKey=KeyCode.None;UseHatch=false;
            }
            if(!walker.Keys.Owned)
            {
                yield return Place(-.41f,-1.23f,0);
                TakeKeys=true;yield return null;TakeKeys=false;
                yield return Hold(Vector2.zero,1f);
            }
            Check(walker.Keys.Owned,"normal key pickup before local car staging");
            if(!walker.Keys.Owned){Application.Quit(1);yield break;}
            walker.Keys.Pocket();
            var staging=W(-43.1f,0,3.3f);staging.y=Street.Height(staging);
            Check(RoadNetwork.TryHeight(staging,out _),"Mesa setup on real existing access carriageway");
            mesa.SetPositionAndRotation(staging,east);Physics.SyncTransforms();
            var landing=mesa.TransformPoint(new Vector3(-1.59f,0,.24f));landing.y=Street.Height(landing);
            Check(Street.CanStand(landing),"driver-side approach at road is clear");
            yield return Place(landing.x,landing.z,0,landing.y);
            walker.SetOrbit(0,8,2.1f);
            float condition=car.Condition;
            int dents=car.DentedParts,hp=walker.Health.Hp;
            try
            {
                yield return Tap(KeyCode.E);
                yield return Hold(Vector2.zero,3.2f);
                Check(car.Seated && car.Running && !body.enabled && car.Condition==condition &&
                    Vector3.Distance(car.Position,staging)<.08f,"actual Mesa boarding, ignition and stationary driver on west road");
                if(!car.Seated || !car.Running){Application.Quit(1);yield break;}
                car.TestBrake=false;bool photo=false,entered=false,inside=false,exited=false;
                float peak=0,lateral=0,stalled=0,maxStall=0,distance=0;Vector3 prior=car.Position;
                for(float t=0;t<65 && car.Position.x<centre.x+30.75f && car.Seated && car.Condition==condition;t+=Step)
                {
                    float error=car.Position.z-centre.z-3.3f;
                    float wanted=90f+Mathf.Clamp(error*6,-12,12);
                    float steer=Mathf.Clamp(Mathf.DeltaAngle(car.Heading,wanted)*.075f,-1,1);
                    float throttle=Mathf.Clamp01((4.1f-car.Speed)*.45f+.20f);
                    InputVector=new Vector2(steer,throttle);
                    yield return null;
                    distance+=Vector3.Distance(prior,car.Position);prior=car.Position;
                    peak=Mathf.Max(peak,car.Speed);lateral=Mathf.Max(lateral,Mathf.Abs(car.Position.z-centre.z-3.3f));
                    if(t>1 && car.Speed<.12f)stalled+=Step;else stalled=0;
                    maxStall=Mathf.Max(maxStall,stalled);
                    float localX=car.Position.x-centre.x;
                    entered |= localX>=-24.5f;
                    inside |= Mathf.Abs(localX)<.7f;
                    exited |= localX>=26.88f; // Rear bumper actually beyond east portal
                    if(!photo && localX>=-32f)
                    {
                        photo=true;
                        yield return Capture("06_Mesa_Actual_Approach",W(-36.4f,1.35f,1.15f),W(-24.5f,2.1f,3.3f),62);
                    }
                    if(stalled>2.7f || lateral>1.0f)break;
                }
                InputVector=Vector2.zero;car.TestBrake=true;yield return Hold(Vector2.zero,2.25f);
                float ended=car.Position.x-centre.x;
                Check(photo && entered && inside && exited && ended>=28.8f && ended<=35.0f &&
                    Mathf.Abs(car.Speed)<.03f && car.Seated && car.Condition==condition && car.DentedParts==dents &&
                    walker.Health.Hp==hp && lateral<.65f && maxStall<1.6f && distance>70f && peak>2.5f && peak<5.4f,
                    $"real controlled Mesa drive from access road, full tunnel, rear clear, stopped: x={ended:F2}, travel={distance:F2}m, peak={peak:F2}m/s, lateral={lateral:F3}, stall={maxStall:F2}, condition={car.Condition:F3}");
                landing=mesa.TransformPoint(new Vector3(-1.47f,0,.15f));landing.y=Street.Height(landing);
                Check(Street.CanStand(landing) && Support(landing,out _),"parked exit-side landing has real lot support and clear standing capsule");
                if(car.Seated && Mathf.Abs(car.Speed)<.03f)
                {
                    yield return Tap(KeyCode.E);
                    yield return Hold(Vector2.zero,2.0f);
                    Check(!car.Occupied && body.enabled && body.isGrounded && walker.Health.Hp==hp &&
                        Vector2.Distance(Position,new Vector2(landing.x,landing.z))<.40f,
                        "normal E exit completed on foot beyond tunnel, no door-side obstruction");
                    if(!car.Occupied)
                    {
                        yield return Tap(KeyCode.E);
                        yield return Hold(Vector2.zero,3.2f);
                        Check(car.Seated && car.Running && car.Condition==condition && !body.enabled,
                            "normal re-entry at the same parked east side succeeds");
                        if(car.Seated)
                        {
                            yield return Tap(KeyCode.E);yield return Hold(Vector2.zero,1.9f);
                            Check(!car.Occupied && body.enabled && walker.Health.Hp==hp,"normal final parked exit");
                        }
                    }
                }
            }
            finally {InputVector=Vector2.zero;TakeKeys=UseHatch=car.TestBrake=false;car.TestKey=KeyCode.None;}

            walker.menu.Clock.SkipTo(date.AddDays(1).AddHours(1));
            yield return Hold(Vector2.zero,1.05f);
            Check(walker.Sky.Moon.y>0,"real evening sky active for landmark night evidence");
            yield return Capture("18_Front_Night",W(-37,1.8f,-30),W(5,4,0),70);
            Debug.Log($"A1A CAR WASH PLAYER complete. Passed = {!failed}; evidence={folder}");
            Application.Quit(failed?1:0);
        }

        // Stage only the parked car. All subsequent motion, dirt and washing
        // come from the normal key, steering, throttle and brake paths.
        IEnumerator RinseDrive(Vector3 site)
        {
            var car=walker.MesaCar;
            float lane=site.z+3.3f;
            IEnumerator Door()
            {
                UseHatch=true;car.TestKey=KeyCode.E;
                yield return null;
                UseHatch=false;car.TestKey=KeyCode.None;
                yield return Hold(Vector2.zero,3.4f);
            }
            IEnumerator View(string name,bool tunnel=false)
            {
                var cam=walker.view;
                var pose=new Pose(cam.transform.position,cam.transform.rotation);
                float fov=cam.fieldOfView;
                try
                {
                    walker.enabled=false;CapturingHead=true;
                    var eye=car.Root.TransformPoint(tunnel?new Vector3(-.72f,1.46f,-5.7f):new Vector3(-5.4f,1.3f,-3.15f));
                    cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(car.Position+Vector3.up*.83f-eye));
                    cam.fieldOfView=tunnel?45:33;
                    HDCamera.GetOrCreate(cam).Reset();
                    yield return CaptureActualCamera(name);
                }
                finally
                {
                    cam.transform.SetPositionAndRotation(pose.position,pose.rotation);
                    cam.fieldOfView=fov;CapturingHead=false;walker.enabled=true;
                    HDCamera.GetOrCreate(cam).Reset();
                }
            }
            IEnumerator Drive(float end,float target,bool wash)
            {
                bool halfway=false;
                for(float t=0;t<80 && car.Position.x<end && car.Seated && car.Condition==1;t+=Step)
                {
                    float yaw=90+Mathf.Clamp((car.Position.z-lane)*6,-12,12);
                    InputVector=new Vector2(Mathf.Clamp(Mathf.DeltaAngle(car.Heading,yaw)*.075f,-1,1),
                        Mathf.Clamp01((target-car.Speed)*.45f+.20f));
                    yield return null;
                    if(wash && !halfway && car.Position.x>=site.x+5)
                    {
                        halfway=true;
                        Check(car.Dirt>.12f && car.Dirt<.55f,$"A1A partial rinse {car.Dirt:P1}");
                        yield return View("03-Rinsing",true);
                    }
                }
                car.TestBrake=true;
                yield return Hold(Vector2.zero,2.4f);
                car.TestBrake=false;
                Check(car.Position.x>=end && car.Seated && car.Condition==1 && Mathf.Abs(car.Speed)<.03f &&
                    (!wash || halfway),$"Mesa stopped under own control at {car.Position}, dirt {car.Dirt:P1}");
            }
            walker.menu.Clock.SkipTo(walker.menu.Clock.Now.Date.AddHours(14));
            yield return Place(-.41f,-1.23f,0);
            TakeKeys=true;yield return null;TakeKeys=false;
            yield return Hold(Vector2.zero,1f);
            walker.Keys.Pocket();
            var start=new Vector3(-170,0,lane);
            start.y=Street.Height(start);
            car.Root.SetPositionAndRotation(start,Quaternion.Euler(0,90,0));
            Physics.SyncTransforms();
            var door=car.DriverThresholdWorld;
            yield return Place(door.x,door.z,0,Street.Height(door));
            yield return Door();
            Check(car.Seated && car.Running && car.Dirt==0 && Street.IsDustSurface(start),"clean Mesa on desert ground");
            if(!failed)yield return View("01-Clean");
            if(!failed)yield return Drive(39,10,false);
            if(!failed)
            {
                float dirty=car.Dirt;
                var sill=car.Root.Find("Suspension/Body/Body__Sill").GetComponent<Renderer>().sharedMaterial;
                Check(dirty>.8f && sill.GetTexture("_BaseColorMap") is RenderTexture && walker.JesseCar.Dirt==0,
                    $"road film on Mesa, El Camino clean: {dirty:P1}");
                yield return View("02-Dirty");
                yield return Door();
                Check(!car.Occupied && car.Dirt==dirty,"road film retained after leaving the car");
                yield return Door();
                Check(car.Seated && car.Running && car.Dirt==dirty,"same dirty car re-entered");
                if(!failed)yield return Drive(site.x+29,4.1f,true);
                Check(car.Dirt==0 && !sill.GetTexture("_BaseColorMap") && car.Position.x>site.x+27,
                    "rear clear of A1A, original clean finish restored");
                if(!failed)yield return View("04-Washed");
            }
            Debug.Log($"ABQ RINSE complete. Passed = {!failed}");
            Application.Quit(failed?1:0);
        }

        // The post-playtest revision uses this isolated acceptance path. It does not
        // repeat the original city/vehicle/glass/graphics regression or alter gameplay.
        IEnumerator A1ACarWashFixes(GameObject site)
        {
            var centre=site.transform.position;
            Vector3 W(float x,float y,float z)=>centre+new Vector3(x,y,z);
            bool Live(Collider c)=>c && c.enabled && c.gameObject.activeInHierarchy;
            bool Visible(Renderer r)=>r && r.enabled && r.gameObject.activeInHierarchy;
            var allRenderers=site.GetComponentsInChildren<MeshRenderer>();
            var solids=site.GetComponentsInChildren<Collider>().Where(c=>c.gameObject.layer==0 && !c.isTrigger && Live(c)).ToArray();
            var panes=site.GetComponentsInChildren<SaulOfficePane>();
            var cam=walker.view;
            Physics.SyncTransforms();
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-a1aStaffOnly")>=0)
            {
                walker.menu.Clock.SkipTo(walker.menu.Clock.Now.Date.AddHours(14));
                yield return StaffRoute();
                Debug.Log($"A1A CAR WASH STAFF ONLY complete. Passed = {!failed}; evidence={folder}");
                Application.Quit(failed?1:0);yield break;
            }
            bool wired=panes.Length==160 && panes.All(p=>p.Query && p.Glass && p.Movement &&
                p.Query.gameObject.layer==Revolver.TargetLayer && p.Movement.gameObject.layer==0 &&
                !p.IsBroken && Live(p.Query) && Live(p.Movement) && Visible(p.Glass));
            Check(wired,"A1A all 160 architectural pane render/solid/query bindings intact; actual="+panes.Length);
            if(!wired){Application.Quit(1);yield break;}
            Check(panes.Select(p=>p.Query).Distinct().Count()==panes.Length &&
                panes.Select(p=>p.Glass).Distinct().Count()==panes.Length &&
                panes.Select(p=>p.Movement).Distinct().Count()==panes.Length,
                "every A1A pane owns distinct glazing renderer, solid slab and game shot target");
            Vector3 Normal(SaulOfficePane p)
            {
                var q=p.Query;var d=q.size;
                return q.transform.TransformDirection(d.x<=d.y&&d.x<=d.z?Vector3.right:d.y<=d.z?Vector3.up:Vector3.forward).normalized;
            }
            bool DirectAt(Vector3 point,Vector3 n,int mask,Collider expected)=>
                Physics.Raycast(point+n*.075f,-n,out var hit,.15f,mask,QueryTriggerInteraction.Ignore)&&hit.collider==expected;
            bool Direct(SaulOfficePane p,Vector3 n,int mask,Collider expected)=>DirectAt(p.Query.bounds.center,n,mask,expected);
            SaulOfficePane Pane(string id)=>panes.SingleOrDefault(p=>p.Query.name.EndsWith(id,StringComparison.Ordinal));
            int shotReady=0,solidReady=0;
            foreach(var p in panes)
            {
                var n=Normal(p);
                if(Direct(p,n,1<<Revolver.TargetLayer,p.Query)&&Direct(p,-n,1<<Revolver.TargetLayer,p.Query))shotReady++;
                else Check(false,"independent nearest shot geometry: "+p.Query.name);
                if(Direct(p,n,1,p.Movement)&&Direct(p,-n,1,p.Movement))solidReady++;
                else Check(false,"independent nearest solid slab: "+p.Movement.name);
            }
            Check(shotReady==panes.Length&&solidReady==panes.Length,$"all panes geometrically distinct from both sides: {shotReady} query, {solidReady} physical");

            // Use actual baked mesh data, rather than only ground colliders. Detect
            // nearly coplanar upward material layers at non-edge sample points.
            var horizontal=new List<(string mat,Vector3 a,Vector3 b,Vector3 c)>();
            var paint=new List<(string mat,Vector3 a,Vector3 b,Vector3 c)>();
            foreach(var r in allRenderers)
            {
                if(!Visible(r)||!r.sharedMaterial||r.bounds.max.y<centre.y-.12f||r.bounds.min.y>centre.y+.12f)continue;
                var m=r.GetComponent<MeshFilter>()?.sharedMesh;if(!m||!m.isReadable)continue;
                var mat=r.sharedMaterial.name;
                var to=site.transform.worldToLocalMatrix*r.transform.localToWorldMatrix;
                var v=m.vertices;for(int j=0;j<v.Length;j++)v[j]=to.MultiplyPoint3x4(v[j]);
                var t=m.triangles;
                for(int j=0;j<t.Length;j+=3)
                {
                    var a=v[t[j]];var b=v[t[j+1]];var c=v[t[j+2]];
                    if(Mathf.Min(a.y,b.y,c.y)<-.12f||Mathf.Max(a.y,b.y,c.y)>.12f)continue;
                    if(mat=="A1P_ADA"||mat=="A1P_Stripe")paint.Add((mat,a,b,c));
                    var n=Vector3.Cross(b-a,c-a);
                    if(n.y>1e-8f && Mathf.Abs(n.x)+Mathf.Abs(n.z)<n.y*.08f && Mathf.Min(a.z,b.z,c.z)<5.70f && Mathf.Max(a.z,b.z,c.z)>.85f && Mathf.Min(a.x,b.x,c.x)<24.5f && Mathf.Max(a.x,b.x,c.x)>-24.5f)horizontal.Add((mat,a,b,c));
                }
            }
            bool HeightAt((string mat,Vector3 a,Vector3 b,Vector3 c) t,float x,float z,out float y)
            {
                y=0;
                var a=t.a;var u=t.b-a;var v=t.c-a;
                var det=u.x*v.z-u.z*v.x;if(Mathf.Abs(det)<1e-10f)return false;
                var w=new Vector2(x-a.x,z-a.z);float s=(w.x*v.z-w.y*v.x)/det,q=(u.x*w.y-u.z*w.x)/det;
                // Ignore shared triangle edges, where both adjacent triangles may legitimately hit.
                if(s<=.00005f||q<=.00005f||s+q>=.99995f)return false;
                y=a.y+s*u.y+q*v.y;return true;
            }
            var floor=new List<(string mat,float y)>();
            int sampled=0,coincident=0;float minGap=float.PositiveInfinity;
            for(float x=-23.83f;x<23.9f;x+=.457f)
                foreach(float z in new[]{.95f,1.027f,1.093f,1.74f,2.104f,2.129f,2.255f,2.374f,2.516f,2.633f,2.653f,3.151f,3.563f,4.197f,4.841f,5.537f,5.579f})
                {
                    floor.Clear();
                    foreach(var tri in horizontal)if(HeightAt(tri,x,z,out float h))floor.Add((tri.mat,h));
                    if(floor.Count>0)sampled++;
                    for(int i=0;i<floor.Count;i++)for(int j=i+1;j<floor.Count;j++)
                    {
                        if(floor[i].mat==floor[j].mat)continue;
                        var gap=Mathf.Abs(floor[i].y-floor[j].y);minGap=Mathf.Min(minGap,gap);
                        if(gap>=.00075f)continue;
                        if(coincident<5)Debug.Log($"A1A FLOOR overlap local ({x:F3},{z:F3}): {floor[i].mat}/{floor[j].mat} gap={gap:F6}");
                        coincident++;
                    }
                }
            Check(sampled>1200 && coincident==0,$"actual floor/rail/wet geometry has no sampled unlike near-coplanar surfaces (<0.75mm), {sampled} locations, overlaps={coincident}, min gap={minGap:F5}m");
            var blue=paint.Where(t=>t.mat=="A1P_ADA").SelectMany(t=>new[]{t.a,t.b,t.c}).ToArray();
            Check(blue.Length>=3,"actual accessible parking paint field has a mesh footprint");
            float cx=-20f,cz=-16f;
            if(blue.Length>=3)
            {
                float left=blue.Min(v=>v.x),right=blue.Max(v=>v.x),bottom=blue.Min(v=>v.z),top=blue.Max(v=>v.z);
                cx=(left+right)*.5f;cz=(bottom+top)*.5f;
                bool In(Vector3 v)=>v.x>=left-.006f&&v.x<=right+.006f&&v.z>=bottom-.006f&&v.z<=top+.006f;
                var cross=paint.Where(t=>t.mat=="A1P_Stripe"&&
                    Mathf.Min(t.a.x,t.b.x,t.c.x)<right-.013f&&Mathf.Max(t.a.x,t.b.x,t.c.x)>left+.013f&&
                    Mathf.Min(t.a.z,t.b.z,t.c.z)<top-.013f&&Mathf.Max(t.a.z,t.b.z,t.c.z)>bottom+.013f&&
                    !(In(t.a)&&In(t.b)&&In(t.c))).Count();
                // Any intersecting white triangle crossing the blue field is a striping defect;
                // white wheelchair graphic itself must be wholly contained in the field.
                var icon=paint.Count(t=>t.mat=="A1P_Stripe"&&In(t.a)&&In(t.b)&&In(t.c));
                Check(right-left>.8f&&top-bottom>.9f&&right-left<2.1f&&top-bottom<2.1f&&Mathf.Abs(cx+22.875f)<.035f&&Mathf.Abs(cz+16.30f)<.035f&&left>-23.92f&&right<-21.83f&&cross==0&&icon>12,
                    $"ADA symbol centered in clear individual bay, blue={left:F3}..{right:F3}/{bottom:F3}..{top:F3}, crossing stripes={cross}, icon triangles={icon}");
            }

            int roofSamples=0;
            foreach(float x in new[]{-24f,-23.25f,-22.6f,-17f,-9f,0f,9f,17f,22.6f,23.25f,24f})
                foreach(float z in new[]{1.1f,2.15f,3.30f,4.41f,5.50f})
                {
                    float expected=Mathf.Abs(x)>22.75f?5.75f:4.85f;
                    var hit=Physics.RaycastAll(W(x,3.65f,z),Vector3.up,3.0f,1,QueryTriggerInteraction.Ignore)
                        .FirstOrDefault(h=>h.collider.transform.IsChildOf(site.transform)&&h.collider.name.Contains("TunnelCeiling_Span"));
                    if(hit.collider&&Mathf.Abs(hit.point.y-centre.y-expected)<.09f)roofSamples++;
                    else Check(false,$"tunnel ceiling local ({x:F2},{z:F2}) expected surface {expected:F2} (actual {hit.point.y:F2})");
                }
            Check(roofSamples==55,"continuous lowered tunnel ceiling including two unobstructed taller glazed-end alcoves");
            var ceilingLights=site.GetComponentsInChildren<Light>().Where(l=>l.name.StartsWith("LIGHT_A1A_TUNNEL_",StringComparison.Ordinal)).ToArray();
            Check(ceilingLights.Length==8&&ceilingLights.All(l=>l && l.enabled && l.intensity>0 &&
                Physics.RaycastAll(l.transform.position,Vector3.up,1.2f,1,QueryTriggerInteraction.Ignore)
                    .Any(h=>h.collider.name.Contains("TunnelCeiling_Span"))),"eight actual local tunnel fixture lights are below and attached to new ceiling geometry");
            // Focused clearance only: above-car ceiling changed, actual long drive was
            // already completed in Player01. Confirm large envelope remains unobstructed.
            var envelope=Physics.BoxCastAll(W(-25.8f,1.20f,3.3f),new Vector3(.94f,1.16f,2.30f),Vector3.right,
                Quaternion.Euler(0,90,0),51.6f,1,QueryTriggerInteraction.Ignore);
            Check(!envelope.Any(h=>h.collider.transform.IsChildOf(site.transform)),"revised roof and hanging equipment preserve full 2.32m vehicle envelope");

            // Distinguish the three wall-mounted cabinets, two independent freestanding
            // steel stands beside glazing, and all five grounded floor pump plinths.
            var motors=solids.Where(c=>c.name.Contains("TunnelControlUnit")).ToArray();
            var cabinets=solids.Where(c=>c.name.Contains("ControlCabinet_")).ToArray();
            var stands=solids.Where(c=>c.name.Contains("ControlStand_")).ToArray();
            Check(motors.Length==5&&cabinets.Length==5&&stands.Length==4,"five pump bases, five real control cases, four structural feet/stands");
            bool OnFloor(Collider c,float tolerance)
            {
                var b=c.bounds;var o=new Vector3(b.center.x,b.min.y+.065f,b.center.z);
                return Physics.RaycastAll(o,Vector3.down,.24f,1,QueryTriggerInteraction.Ignore)
                    .Any(h=>h.collider.name.Contains("TunnelSlab")&&Mathf.Abs(b.min.y-h.point.y)<tolerance);
            }
            Check(motors.All(c=>OnFloor(c,.05f))&&stands.All(c=>OnFloor(c,.025f)),"all visible pump bases and independent cabinet stands have actual floor support");
            int mounted=0;
            foreach(var c in cabinets)
            {
                var b=c.bounds;
                if(b.center.z-centre.z<2)
                {
                    var behind=new Vector3(b.center.x,b.center.y,b.min.z-.002f);
                    if(Physics.RaycastAll(behind,Vector3.back,.12f,1,QueryTriggerInteraction.Ignore)
                        .Any(h=>h.collider.name.Contains("CentralPartition")))mounted++;
                }
                else
                {
                    b.Expand(.018f);
                    if(stands.Count(q=>q.bounds.Intersects(b))>=2)mounted++;
                }
            }
            Check(mounted==5,"all cabinet rear faces within actual wall support depth or joined to two steel stand uprights");

            IEnumerator Capture(string label,Vector3 station,Vector3 target,float fov)
            {
                bool was=walker.enabled;int layers=cam.cullingMask;float fo=cam.fieldOfView;
                var prev=new Pose(cam.transform.position,cam.transform.rotation);
                var old=RenderTexture.active;Texture2D frame=null;RenderTexture rt=null;
                try
                {
                    CapturingHead=true;walker.enabled=false;cam.cullingMask=layers&~(1<<8);
                    cam.transform.SetPositionAndRotation(station,Quaternion.LookRotation(target-station));
                    cam.fieldOfView=fov;HDCamera.GetOrCreate(cam).Reset();
                    int width=Mathf.Max(640,Screen.width),height=Mathf.Max(360,Screen.height);
                    rt=RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
                    var request=new RenderPipeline.StandardRequest{destination=rt};
                    Check(RenderPipeline.SupportsRenderRequest(cam,request),"actual HDRP player camera: "+label);
                    for(int k=0;k<6;k++){yield return null;RenderPipeline.SubmitRenderRequest(cam,request);}
                    RenderTexture.active=rt;frame=new Texture2D(width,height,TextureFormat.RGB24,false);
                    frame.ReadPixels(new Rect(0,0,width,height),0,0);frame.Apply(false);
                    Check(HasPicture(frame),label+" actual rendered frame");
                    File.WriteAllBytes(Path.Combine(folder,label+".png"),frame.EncodeToPNG());
                    Debug.Log($"A1A FIX CAMERA {label}: eye={station}, aim={target}, FOV={fov}, {width}x{height}");
                }
                finally
                {
                    RenderTexture.active=old;if(frame)Destroy(frame);if(rt)RenderTexture.ReleaseTemporary(rt);
                    cam.transform.SetPositionAndRotation(prev.position,prev.rotation);cam.fieldOfView=fo;cam.cullingMask=layers;
                    HDCamera.GetOrCreate(cam).Reset();walker.enabled=was;CapturingHead=false;
                }
            }
            IEnumerator WalkTo(Vector3 goal)
            {
                var target=new Vector2(goal.x,goal.z);
                for(float timeout=3+Vector2.Distance(target,Position)*1.6f;
                    timeout>0&&Vector2.Distance(target,Position)>.13f;timeout-=Step)
                {InputVector=(target-Position).normalized;yield return null;}
                yield return Hold(Vector2.zero,.16f);
                Check(Vector2.Distance(target,Position)<=.22f,$"actual visitor reached ({goal.x:F2},{goal.z:F2}) at {Position}");
            }
            // Stage visitor in actual A1A location before HDRP camera/exposure samples.
            yield return Place(centre.x-21.65f,centre.z-12f,0,-.04f);
            walker.SetOrbit(0,8,2.1f);walker.menu.Clock.SkipTo(walker.menu.Clock.Now.Date.AddHours(14));
            yield return Hold(Vector2.zero,1.5f);
            yield return Capture("01_ADA",W(cx-2.2f,4.4f,cz-2.6f),W(cx,0,cz),58);
            yield return Capture("02_Tunnel_Floor",W(-23.3f,2.25f,3.3f),W(-7,1.35f,3.3f),70);
            yield return Capture("03_Tunnel_Ceiling",W(0,1.8f,3.30f),W(10,3.74f,3.30f),69);
            yield return Capture("04_Control_Mount",W(-20f,1.65f,2.9f),W(-17.25f,1.12f,.72f),60);
            yield return Capture("04B_Control_Stand",W(-11f,1.65f,3.3f),W(-8.70f,1.05f,5.55f),60);
            yield return WalkTo(W(-21.65f,0,-6.05f));
            yield return WalkTo(W(-21.65f,0,-3.70f));
            // New period U-shaped counter on the south side of the longitudinal aisle.
            yield return WalkTo(W(-21.65f,0,-2.20f));
            yield return WalkTo(W(-17.25f,0,-2.20f));
            Check(GetComponent<CharacterController>().isGrounded,"actual visitor grounded beside long cashier counter");
            var counter=solids.SingleOrDefault(c=>c.name.EndsWith("LobbyCashierCounter",StringComparison.Ordinal));
            var wings=solids.Where(c=>c.name.Contains("LobbyCashierReturn")).ToArray();
            Check(counter&&counter.bounds.size.x>3.8f&&counter.bounds.size.z<1.1f&&wings.Length==2,
                "revised longitudinal counter and two separate U-return blocks");
            var till=Physics.RaycastAll(W(-17.25f,.76f,-2.20f),Vector3.back,1.3f,1,QueryTriggerInteraction.Ignore)
                .FirstOrDefault(h=>h.collider==counter);
            Check(till.collider,"actual counter is reachable and physical from the clear customer aisle");
            yield return Capture("05_Cashier_Reference",W(-21.8f,1.63f,-2.72f),W(-13.6f,1.42f,-3.55f),65);
            yield return Capture("06_Cashier_Register",W(-17.95f,1.65f,-2.12f),W(-16.55f,1.30f,-3.25f),58);
            yield return WalkTo(W(-21.65f,0,-2.20f));yield return WalkTo(W(-21.65f,0,-3.70f));yield return WalkTo(W(-21.65f,0,-12.0f));
            Check(transform.position.z<centre.z-11.8f&&GetComponent<CharacterController>().isGrounded,"visitor freely exits revised customer area to forecourt");

            // Newly authorized staff room door uses the existing movement-driven hinge.
            IEnumerator StaffRoute()
            {
            var staff=site.GetComponentsInChildren<SaulOfficeDoor>().SingleOrDefault(d=>d.DoorId=="A1A_STAFF");
            Check(staff,"period cashier's actual staff door, not a sealed decorative panel");
            if(staff)
            {
                bool Blocks()
                {
                    var a=staff.ClosedCenter+Vector3.up*1.12f;
                    return Physics.RaycastAll(a-Vector3.right*.58f,Vector3.right,1.16f,1,QueryTriggerInteraction.Ignore)
                        .Any(h=>h.collider.transform.IsChildOf(staff.transform));
                }
                yield return Place(centre.x-14.2f,centre.z-4.83f,90,.064f);
                // InputVector is camera-local. Keep yaw zero for world-axis waypoint inputs.
                walker.SetOrbit(0,8,2.1f);yield return Hold(Vector2.zero,2f);
                Check(Mathf.Abs(staff.Angle)<.15f&&Blocks()&&staff.Width>1.10f&&staff.Width<1.35f,"staff leaf starts closed with real solid doorway collision");
                yield return Capture("06B_Staff_Door_Closed",W(-14.65f,1.65f,-4.83f),W(-12,1.42f,-4.83f),66);
                float peak=0;bool openPicture=false;
                IEnumerator Cross(Vector3 dest,bool visual)
                {
                    var target=new Vector2(dest.x,dest.z);
                    for(float timeout=3+Vector2.Distance(target,Position)*1.6f;timeout>0&&Vector2.Distance(target,Position)>.13f;timeout-=Step)
                    {
                        InputVector=(target-Position).normalized;yield return null;peak=Mathf.Max(peak,Mathf.Abs(staff.Angle));
                        if(visual&&!openPicture&&Mathf.Abs(staff.Angle)>=Mathf.Abs(staff.OpenAngle)*.82f&&!Blocks())
                        {
                            openPicture=true;InputVector=Vector2.zero;
                            yield return Capture("06C_Staff_Door_Open",W(-14.65f,1.65f,-4.83f),W(-12,1.42f,-4.83f),66);
                        }
                    }
                    yield return Hold(Vector2.zero,.16f);
                    Check(Vector2.Distance(target,Position)<=.22f,$"staff walking route actually reached {dest.x:F2},{dest.z:F2}, position={Position}");
                }
                yield return Cross(W(-9.30f,.064f,-4.83f),true);
                Check(openPicture&&peak>=Mathf.Abs(staff.OpenAngle)*.82f&&transform.position.x>centre.x-9.60f,$"normal walking opens staff leaf and crosses into rear service room, peak={peak:F1}, expected={staff.OpenAngle:F1}");
                yield return Hold(Vector2.zero,2f);Physics.SyncTransforms();Check(Mathf.Abs(staff.Angle)<.15f&&Blocks(),"staff door closes after visitor clears its swing");
                peak=0;yield return Cross(W(-14.20f,.064f,-4.83f),false);
                Check(peak>=Mathf.Abs(staff.OpenAngle)*.82f&&transform.position.x<centre.x-13.90f,$"staff door also opens from the service side and player crosses back, peak={peak:F1}");
                yield return Hold(Vector2.zero,2f);Physics.SyncTransforms();Check(Mathf.Abs(staff.Angle)<.15f&&Blocks(),"staff leaf physically closes after return");
            }
            }
            yield return StaffRoute();

            var fragile=new HashSet<MeshRenderer>(panes.Select(p=>p.Glass).Concat(panes.SelectMany(p=>p.Lettering)));
            var opaque=allRenderers.Where(r=>Visible(r)&&!fragile.Contains(r)).ToArray();
            var paneSolids=new HashSet<Collider>(panes.Select(p=>p.Movement));
            var fixedSolids=solids.Where(c=>!paneSolids.Contains(c)).ToArray();
            var fired=new HashSet<SaulOfficePane>();
            var wheel=walker.menu.Wheel;wheel.Begin();wheel.Point(Vector2.one*4f);wheel.End(true);
            IEnumerator Shoot(string id,Vector3 outward,float distance,bool inside)
            {
                var pane=Pane(id);Check(pane,"explicit authored target "+id);if(!pane)yield break;
                var point=pane.Query.bounds.center;
                Check(Mathf.Abs(Vector3.Dot(outward,Normal(pane)))>.98f,id+" selected correct physical face");
                var station=point+outward*distance;float floorY=inside?.065f:-.04f;
                float yaw=Mathf.Atan2(-outward.x,-outward.z)*Mathf.Rad2Deg;
                walker.TestAim=false;yield return Place(station.x,station.z,yaw,floorY);
                walker.SetOrbit(yaw,10,2.38f);walker.TestAim=true;yield return Hold(Vector2.zero,.60f);
                yield return GlassAmmo();yield return AimAtVisiblePoint(point,id);if(!centered)yield break;
                var ray=cam.ViewportPointToRay(new Vector3(.5f,.5f));
                bool actual=Physics.Raycast(ray,out var before,45f,1<<Revolver.TargetLayer,QueryTriggerInteraction.Ignore)&&before.collider==pane.Query;
                Check(actual,id+" real game reticle nearest hit = "+(before.collider?before.collider.name:"none"));
                if(!actual)yield break;
                yield return PlayerFire(pane.Query.name);yield return Hold(Vector2.zero,.65f);
                if(pane.IsBroken)fired.Add(pane);
                Physics.SyncTransforms();
                Check(pane.IsBroken&&!Live(pane.Query)&&!Live(pane.Movement)&&!Visible(pane.Glass)&&pane.Lettering.All(r=>!Visible(r)),
                    id+" one actual shot removes exactly this visual and physical pane");
                Check(panes.All(p=>fired.Contains(p)?p.IsBroken&&!Live(p.Query)&&!Live(p.Movement)&&!Visible(p.Glass):
                    !p.IsBroken&&Live(p.Query)&&Live(p.Movement)&&Visible(p.Glass)),id+" every other pane remains independent and intact");
                Check(opaque.All(Visible)&&fixedSolids.All(Live),id+" mullions, frames, equipment, opaque structure stay intact");
                Check(!DirectAt(point,outward,1<<Revolver.TargetLayer,pane.Query)&&!DirectAt(point,outward,1,pane.Movement),id+" glass-free physical/query opening");
                walker.TestAim=false;
            }
            try
            {
                yield return Capture("07_Side_Panes_Before",W(-14.7f,1.72f,-10.1f),W(-14.7f,1.8f,-6.05f),64);
                yield return Shoot("A1A_SIDE_S02_01",Vector3.back,2.5f,false);
                yield return Capture("08_Side_One_Pane_After",W(-14.7f,1.72f,-10.1f),W(-14.7f,1.8f,-6.05f),64);
                yield return Capture("09_Entry_Leaf_Before",W(-20.0f,1.55f,-5.27f),W(-22.3f,1.21f,-5.38f),64);
                yield return Shoot("A1A_PUBLIC_ENTRY_LEAF",Vector3.right,2.5f,true);
                yield return Capture("10_Entry_Leaf_After",W(-20.0f,1.55f,-5.27f),W(-22.3f,1.21f,-5.38f),64);
                yield return Capture("11_Upper_End_Before",W(36f,2.2f,-.64f),W(24.478f,5.3f,-.64f),60);
                yield return Shoot("A1A_UPPER_EAST_05_01",Vector3.right,9.5f,false);
                yield return Capture("12_Upper_End_After",W(36f,2.2f,-.64f),W(24.478f,5.3f,-.64f),60);
                yield return Capture("13_Shutter_Pane_Before",W(17.5f,1.9f,3.0f),W(24.21f,4.18f,3.0f),62);
                yield return Shoot("A1A_SHUTTER_EAST_04",Vector3.left,6.7f,false);
                yield return Capture("14_Shutter_Pane_After",W(17.5f,1.9f,3.0f),W(24.21f,4.18f,3.0f),62);
                Check(fired.Count==4&&panes.Count(p=>p.IsBroken)==4,"four distinct real game shots broke exactly four panes, including side, entry, high end and shutter");
            }
            finally { walker.TestAim=walker.TestFire=walker.TestReload=false;walker.TestLook=InputVector=Vector2.zero;wheel.FreeHand(); }
            Debug.Log($"A1A CAR WASH FIXES complete. Passed = {!failed}; evidence={folder}");
            Application.Quit(failed?1:0);
        }

        // Explicit same-process scene rebuild, no captured frames or persisted state.
        static int a1aReloadPhase;
        static EntityId a1aReloadPreviousId;
        static GameObject a1aReloadPrevious;
        IEnumerator A1AReloadOnly(GameObject site)
        {
            var sites=FindObjectsByType<Transform>().Count(t=>t.name=="A1A Car Wash site");
            var doors=site.GetComponentsInChildren<SaulOfficeDoor>();
            int panes=site.GetComponentsInChildren<SaulOfficePane>().Length;
            Check(sites==1&&!GameObject.Find("A1A canopy")&&doors.Length==2&&
                doors.Count(d=>d.DoorId=="A1A_PUBLIC_ENTRY")==1&&
                doors.Count(d=>d.DoorId=="A1A_STAFF")==1&&panes==160,
                $"one authored A1A site and exactly two doors/160 glazing panes at phase {a1aReloadPhase}");
            if(a1aReloadPhase==0)
            {
                if(failed){Application.Quit(1);yield break;}
                a1aReloadPrevious=site;a1aReloadPreviousId=site.GetEntityId();a1aReloadPhase=1;
                int scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex;
                Check(scene>=0,"real built scene is available for reload");
                if(failed){Application.Quit(1);yield break;}
                Debug.Log($"ABQ A1A RELOAD before instance={a1aReloadPreviousId} scene={scene}");
                var op=UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(scene,UnityEngine.SceneManagement.LoadSceneMode.Single);
                Check(op!=null,"actual scene reload requested once");
                if(failed){Application.Quit(1);yield break;}
                yield return op;
                yield break; // old scene's Probe is destroyed; new Probe enters phase 1.
            }
            Check(a1aReloadPhase==1&&!a1aReloadPrevious&&!site.GetEntityId().Equals(a1aReloadPreviousId),
                "old site destroyed and a different authored instance exists after real scene reload");
            a1aReloadPhase=2;
            Debug.Log($"A1A CAR WASH RELOAD complete. Passed = {!failed}; instance={site.GetEntityId()}; previous={a1aReloadPreviousId}");
            Application.Quit(failed?1:0);
        }

        // Follow-up 2: only new cashier orientation, decorative depth, real staff
        // aisle and now operational public entry; no tunnel or older gameplay pass.
        IEnumerator A1ACashierOnly(GameObject site)
        {
            var centre=site.transform.position;var cam=walker.view;
            Vector3 W(float x,float y,float z)=>centre+new Vector3(x,y,z);
            bool Live(Collider c)=>c&&c.enabled&&c.gameObject.activeInHierarchy;
            bool Visible(Renderer r)=>r&&r.enabled&&r.gameObject.activeInHierarchy;
            var renderers=site.GetComponentsInChildren<MeshRenderer>();
            var solids=site.GetComponentsInChildren<Collider>().Where(c=>c.gameObject.layer==0&&!c.isTrigger&&Live(c)).ToArray();
            var doors=site.GetComponentsInChildren<SaulOfficeDoor>();
            var entry=doors.SingleOrDefault(d=>d.DoorId=="A1A_PUBLIC_ENTRY");
            var staff=doors.SingleOrDefault(d=>d.DoorId=="A1A_STAFF");
            var panes=site.GetComponentsInChildren<SaulOfficePane>();
            var leaf=panes.SingleOrDefault(p=>p.Query&&p.Query.name.EndsWith("A1A_PUBLIC_ENTRY_LEAF",StringComparison.Ordinal));
            var transom=panes.SingleOrDefault(p=>p.Query&&p.Query.name.EndsWith("A1A_PUBLIC_ENTRY_TRANSOM",StringComparison.Ordinal));
            Check(entry&&staff&&leaf&&transom,"two working local public/staff hinges and separate entry leaf/transom");
            if(!entry||!staff||!leaf||!transom||!leaf.Query||!leaf.Glass||!leaf.Movement||!transom.Query||!transom.Glass||!transom.Movement)
            {Application.Quit(1);yield break;}
            Check(panes.Length==160&&leaf.Query.transform.IsChildOf(entry.transform)&&leaf.Glass.transform.IsChildOf(entry.transform)&&
                leaf.Movement.transform.IsChildOf(entry.transform)&&!transom.Query.transform.IsChildOf(entry.transform)&&
                !transom.Glass.transform.IsChildOf(entry.transform)&&!transom.Movement.transform.IsChildOf(entry.transform)&&
                leaf.Query!=transom.Query&&leaf.Glass!=transom.Glass&&leaf.Movement!=transom.Movement,
                "moving glass owns independent visual, physical and shot references; transom remains fixed on static frame");
            bool Intact(SaulOfficePane p)=>!p.IsBroken&&Live(p.Query)&&Live(p.Movement)&&Visible(p.Glass);
            Check(Intact(leaf)&&Intact(transom)&&Mathf.Abs(entry.Angle)<.15f&&entry.Width>1.20f&&entry.Width<1.38f,
                "public entry begins closed with real independently intact glazing");
            Physics.SyncTransforms();
            var leaf0=leaf.Query.bounds.center;var solid0=leaf.Movement.bounds.center;var glass0=leaf.Glass.bounds.center;
            var mid0=transom.Query.bounds.center;var transomSolid0=transom.Movement.bounds.center;var transomGlass0=transom.Glass.bounds.center;
            var frames=entry.GetComponentsInChildren<Collider>().Where(c=>Live(c)&&c.gameObject.layer==0&&c!=leaf.Movement).ToArray();
            Check(frames.Length>=4,"public leaf has real independent moving opaque frame colliders");
            bool Direct(Vector3 point,Vector3 n,int mask,Collider expected)=>
                Physics.Raycast(point+n*.075f,-n,out var hit,.15f,mask,QueryTriggerInteraction.Ignore)&&hit.collider==expected;
            bool OwnPlane(SaulOfficePane p,Vector3 n)=>Direct(p.Query.bounds.center,n,1<<Revolver.TargetLayer,p.Query)&&
                Direct(p.Query.bounds.center,-n,1<<Revolver.TargetLayer,p.Query)&&Direct(p.Query.bounds.center,n,1,p.Movement)&&Direct(p.Query.bounds.center,-n,1,p.Movement);
            SaulOfficePane Pane(string id)=>panes.SingleOrDefault(p=>p.Query&&p.Query.name.EndsWith(id,StringComparison.Ordinal));
            // New period checkerboard on both ends. The low row stays clear and
            // every blue or matte cell keeps the same independent runtime glass.
            var upper=new List<SaulOfficePane>();int clear=0,grey=0,blue=0,exact=0;
            foreach(string end in new[]{"WEST","EAST"})for(int col=1;col<=10;col++)for(int row=1;row<=3;row++)
            {
                string id=$"A1A_UPPER_{end}_{col:00}_{row:00}";var p=Pane(id);
                if(!p||!p.Glass||!p.Movement||!p.Query){Check(false,"missing upper checkerboard cell "+id);continue;}
                upper.Add(p);int outside=end=="WEST"?10-col:col-1;
                string expected=row==1?"CW_Glass":(outside+3-row)%2==0?"CW_GlassOpaqueGrey":"CW_GlassSkyBlue";
                string actual=p.Glass.sharedMaterial?p.Glass.sharedMaterial.name:"none";
                if(actual=="CW_Glass")clear++;else if(actual=="CW_GlassOpaqueGrey")grey++;else if(actual=="CW_GlassSkyBlue")blue++;
                if(actual==expected&&p.Glass.sharedMaterial.GetFloat("_SurfaceType")>.5f&&Intact(p)&&OwnPlane(p,Vector3.right))exact++;
                else Check(false,$"checker cell {id}: material={actual}, expected={expected}; independent glass and physical geometry required");
            }
            Check(upper.Count==60&&upper.Select(p=>p.Query).Distinct().Count()==60&&upper.Select(p=>p.Glass).Distinct().Count()==60&&
                upper.Select(p=>p.Movement).Distinct().Count()==60&&exact==60&&clear==20&&grey==20&&blue==20,
                $"both exterior ends match checker pattern: {clear} clear low, {grey} matte grey, {blue} light blue; all {exact}/60 independent two-sided targets");
            Check(OwnPlane(leaf,Vector3.back)&&OwnPlane(transom,Vector3.back),"closed leaf and fixed transom each addressable separately from both faces");
            bool TransomFixed()=>Intact(transom)&&Vector3.Distance(mid0,transom.Query.bounds.center)<.003f&&
                Vector3.Distance(transomSolid0,transom.Movement.bounds.center)<.003f&&Vector3.Distance(transomGlass0,transom.Glass.bounds.center)<.003f;
            bool Returned()=>Mathf.Abs(entry.Angle)<.15f&&Intact(leaf)&&Vector3.Distance(leaf0,leaf.Query.bounds.center)<.015f&&
                Vector3.Distance(solid0,leaf.Movement.bounds.center)<.015f&&Vector3.Distance(glass0,leaf.Glass.bounds.center)<.015f&&TransomFixed();

            var counter=solids.SingleOrDefault(c=>c.name.EndsWith("LobbyCashierCounter",StringComparison.Ordinal));
            var returns=solids.Where(c=>c.name.Contains("LobbyCashierReturn")).OrderBy(c=>c.bounds.center.x).ToArray();
            Check(counter&&returns.Length==2&&returns.All(c=>Mathf.Abs(c.bounds.max.z-counter.bounds.max.z)<.007f&&
                Mathf.Abs(c.bounds.max.y-counter.bounds.max.y)<.007f),"all three blue counter sections share a flush customer face and consistent top height");
            if(counter&&returns.Length==2)
                Check(Mathf.Abs(returns[0].bounds.max.x-counter.bounds.min.x)<.009f&&Mathf.Abs(returns[1].bounds.min.x-counter.bounds.max.x)<.009f&&
                    Mathf.Abs(counter.bounds.max.z-centre.z+2.69f)<.025f,"counter returns meet the main rail cleanly without a gap or offset");

            // Inspect baked native triangles, not authoring-marker claims: the ivory
            // keypad wedge rises away from the staff (south) side, the two print faces
            // address the intended viewer, and sign/diamonds stand off the actual leaf.
            var tris=new List<(string mat,Vector3 a,Vector3 b,Vector3 c,Vector3 centre,Vector3 n)>();
            foreach(var r in renderers)
            {
                if(!Visible(r)||!r.sharedMaterial)continue;
                string mat=r.sharedMaterial.name;
                bool insideStaff=r.transform.IsChildOf(staff.transform);
                if(!insideStaff && mat!="A1P_Paper"&&mat!="A1P_EquipmentBlue"&&mat!="A1P_Iron"&&mat!="A1P_GreetingPrint"&&mat!="A1P_EnergyDisplayPrint")continue;
                if(r.bounds.max.x<centre.x-20.2f||r.bounds.min.x>centre.x-11.80f||r.bounds.max.z<centre.z-5.85f||r.bounds.min.z>centre.z-2.6f)continue;
                var m=r.GetComponent<MeshFilter>()?.sharedMesh;if(!m||!m.isReadable)continue;
                var to=site.transform.worldToLocalMatrix*r.transform.localToWorldMatrix;
                var v=m.vertices;for(int j=0;j<v.Length;j++)v[j]=to.MultiplyPoint3x4(v[j]);
                var t=m.triangles;
                for(int j=0;j<t.Length;j+=3)
                {
                    var a=v[t[j]];var b=v[t[j+1]];var c=v[t[j+2]];var q=(a+b+c)/3f;
                    if(q.x< -20.2f||q.x> -11.80f||q.z< -5.85f||q.z> -2.6f)continue;
                    var n=Vector3.Cross(b-a,c-a);if(n.sqrMagnitude<1e-14f)continue;
                    tris.Add((mat,a,b,c,q,n.normalized));
                }
            }
            var caps=tris.Where(t=>(t.mat=="A1P_Paper"||t.mat=="A1P_EquipmentBlue")&&t.n.y>.75f&&
                t.centre.x> -17.20f&&t.centre.x< -16.62f&&t.centre.z> -3.96f&&t.centre.z< -3.65f&&t.centre.y>1.10f&&t.centre.y<1.35f).ToArray();
            var southKeys=caps.Where(t=>t.centre.z< -3.86f).ToArray();var northKeys=caps.Where(t=>t.centre.z> -3.77f).ToArray();
            float slope=southKeys.Length>0&&northKeys.Length>0?northKeys.Average(t=>t.centre.y)-southKeys.Average(t=>t.centre.y):0;
            Check(southKeys.Length>=8&&northKeys.Length>=8&&slope>.045f,$"actual register keypad slopes upward toward customer; low key row faces staff, slope {slope:F3}m");
            var screen=tris.Where(t=>t.mat=="A1P_Iron"&&t.centre.x> -17.08f&&t.centre.x< -16.66f&&
                t.centre.z> -3.75f&&t.centre.z< -3.62f&&t.centre.y>1.23f&&t.centre.y<1.39f&&t.n.z<-.75f).ToArray();
            Check(screen.Length>=2,"actual dark register display screen faces employee side");
            var rack=tris.Where(t=>t.mat=="A1P_GreetingPrint"&&t.centre.x> -16.15f&&t.centre.x< -14.5f&&
                t.centre.z> -5.68f&&t.centre.z< -5.25f&&t.centre.y>.45f&&t.centre.y<1.75f).ToArray();
            Check(rack.Count(t=>t.n.z>.65f)>=12&&rack.All(t=>t.n.z>0),$"magazine rack printed cover front faces aisle, {rack.Length} actual atlas faces");
            var display=tris.Where(t=>t.mat=="A1P_EnergyDisplayPrint"&&t.centre.x> -19.45f&&t.centre.x< -18.60f&&
                t.centre.z> -3.62f&&t.centre.z< -3.47f&&t.centre.y>1.15f&&t.centre.y<1.90f&&Mathf.Abs(t.n.z)>.65f).ToArray();
            Check(display.Count(t=>t.n.z>.65f)>=2&&display.All(t=>t.n.z>0),$"actual yellow energy product display print faces customer, {display.Length} faces");
            // Moller-style planar YZ barycentric intersection along X for the closed
            // staff sign and actual coloured diamond faces; no triangle-edge samples.
            var decoration=tris.Where(t=>t.centre.x> -12.14f&&t.centre.x< -11.96f&&t.n.x<-.75f).ToArray();
            var surfaces=new List<(string mat,float x)>();
            void Sample(float y,float z)
            {
                surfaces.Clear();
                foreach(var t in decoration)
                {
                    var a=t.a;var u=t.b-a;var v=t.c-a;var d=u.y*v.z-u.z*v.y;
                    if(Mathf.Abs(d)<1e-10f)continue;
                    float s=((y-a.y)*v.z-(z-a.z)*v.y)/d, q=(u.y*(z-a.z)-u.z*(y-a.y))/d;
                    if(s<=.00005f||q<=.00005f||s+q>=.99995f)continue;
                    surfaces.Add((t.mat,a.x+s*u.x+q*v.x));
                }
            }
            float Front(string mat)=>surfaces.Where(t=>t.mat==mat).Select(t=>t.x).DefaultIfEmpty(float.NaN).Min();
            int board=0,glyph=0,bad=0;float minGlyph=float.PositiveInfinity,minBoard=float.PositiveInfinity;
            for(float z=-4.965f;z< -4.695f;z+=.0073f)for(float y=1.744f;y<1.815f;y+=.0031f)
            {
                Sample(y,z);float b=Front("A1P_EquipmentBlue"),p=Front("A1P_Paper"),ivory=Front("A1P_IvoryPlaster");
                if(!float.IsNaN(b)&&!float.IsNaN(ivory))
                {
                    board++;float gap=ivory-b;minBoard=Mathf.Min(minBoard,gap);if(gap<.0025f)bad++;
                    if(!float.IsNaN(p)){glyph++;float g=b-p;minGlyph=Mathf.Min(minGlyph,g);if(g<.0015f)bad++;}
                }
            }
            Check(board>80&&glyph>6&&bad==0,$"staff plaque/white glyph actual render layers separated; board {minBoard:F4}m, glyph {minGlyph:F4}m, {glyph} glyph samples");
            int diamonds=0;float minDiamond=float.PositiveInfinity;
            var ornaments=new[]{(-.32f,-.33f),(.27f,-.28f),(.21f,-.51f),(-.28f,-1.04f),(.24f,-1.11f)};
            for(int i=0;i<ornaments.Length;i++)
            {
                Sample(1.78f+ornaments[i].Item2+.0031f,-4.83f-ornaments[i].Item1+.0041f);
                float face=Front(i%2==0?"A1P_EquipmentBlue":"A1P_CurbYellow"),panel=Front("A1P_IvoryPlaster");
                if(!float.IsNaN(face)&&!float.IsNaN(panel)&&panel-face>=.0025f){diamonds++;minDiamond=Mathf.Min(minDiamond,panel-face);}
            }
            Check(diamonds==5,$"all five decorative diamonds stand away from actual door face, min gap {minDiamond:F4}m");

            IEnumerator Capture(string label,Vector3 station,Vector3 target,float fov)
            {
                bool was=walker.enabled;int layers=cam.cullingMask;float fo=cam.fieldOfView;
                var prev=new Pose(cam.transform.position,cam.transform.rotation);var old=RenderTexture.active;Texture2D frame=null;RenderTexture rt=null;
                try
                {
                    CapturingHead=true;walker.enabled=false;cam.cullingMask=layers&~(1<<8);
                    cam.transform.SetPositionAndRotation(station,Quaternion.LookRotation(target-station));cam.fieldOfView=fov;HDCamera.GetOrCreate(cam).Reset();
                    int width=Mathf.Max(640,Screen.width),height=Mathf.Max(360,Screen.height);
                    rt=RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
                    var request=new RenderPipeline.StandardRequest{destination=rt};Check(RenderPipeline.SupportsRenderRequest(cam,request),"actual HDRP player camera: "+label);
                    for(int k=0;k<6;k++){yield return null;RenderPipeline.SubmitRenderRequest(cam,request);}
                    RenderTexture.active=rt;frame=new Texture2D(width,height,TextureFormat.RGB24,false);frame.ReadPixels(new Rect(0,0,width,height),0,0);frame.Apply(false);
                    Check(HasPicture(frame),label+" actual rendered frame");File.WriteAllBytes(Path.Combine(folder,label+".png"),frame.EncodeToPNG());
                    Debug.Log($"A1A CASHIER CAMERA {label}: eye={station}, aim={target}, FOV={fov}, {width}x{height}");
                }
                finally{RenderTexture.active=old;if(frame)Destroy(frame);if(rt)RenderTexture.ReleaseTemporary(rt);cam.transform.SetPositionAndRotation(prev.position,prev.rotation);cam.fieldOfView=fo;cam.cullingMask=layers;HDCamera.GetOrCreate(cam).Reset();walker.enabled=was;CapturingHead=false;}
            }
            IEnumerator WalkTo(Vector3 goal)
            {
                var target=new Vector2(goal.x,goal.z);
                for(float timeout=3+Vector2.Distance(target,Position)*1.6f;timeout>0&&Vector2.Distance(target,Position)>.13f;timeout-=Step)
                {InputVector=(target-Position).normalized;yield return null;}
                yield return Hold(Vector2.zero,.16f);Check(Vector2.Distance(target,Position)<=.22f,$"real cashier route reached {goal.x:F2},{goal.z:F2}, position={Position}");
            }
            float peak=0;bool openPicture=false;
            IEnumerator Cross(Vector3 dest,bool visual,bool intact)
            {
                var target=new Vector2(dest.x,dest.z);
                for(float timeout=3+Vector2.Distance(target,Position)*1.6f;timeout>0&&Vector2.Distance(target,Position)>.13f;timeout-=Step)
                {
                    InputVector=(target-Position).normalized;yield return null;peak=Mathf.Max(peak,Mathf.Abs(entry.Angle));
                    if(visual&&!openPicture&&Mathf.Abs(entry.Angle)>=Mathf.Abs(entry.OpenAngle)*.82f)
                    {
                        openPicture=true;
                        if(intact)
                        {
                            Physics.SyncTransforms();
                            Check(Vector3.Distance(leaf0,leaf.Query.bounds.center)>.55f&&Vector3.Distance(solid0,leaf.Movement.bounds.center)>.55f&&Vector3.Distance(glass0,leaf.Glass.bounds.center)>.55f&&
                                Vector3.Distance(leaf.Query.bounds.center,leaf.Movement.bounds.center)<.03f&&Vector3.Distance(leaf.Query.bounds.center,leaf.Glass.bounds.center)<.03f&&
                                leaf.Query.bounds.center.z>leaf0.z+.45f&&TransomFixed(),"door glass, solid and shot proxy all move inward together while transom stays stationary");
                            var outward=entry.transform.TransformDirection(Vector3.back).normalized;
                            Check(OwnPlane(leaf,outward)&&OwnPlane(transom,Vector3.back),"opened leaf glass remains individually hittable from both faces, fixed transom still separate");
                        }
                        InputVector=Vector2.zero;
                        yield return Capture(intact?"02_Public_Door_Open":"09_Public_GlassFree_Open",W(-20.0f,1.65f,-9.6f),W(-21.65f,1.40f,-5.85f),67);
                    }
                }
                yield return Hold(Vector2.zero,.16f);
                Check(Vector2.Distance(target,Position)<=.22f,$"public door real walker reached {dest.x:F2},{dest.z:F2}, position={Position}");
            }
            // Camera yaw zero is essential: the real input is camera-relative.
            yield return Place(centre.x-21.65f,centre.z-8.25f,0,-.04f);walker.SetOrbit(0,8,2.1f);
            walker.menu.Clock.SkipTo(walker.menu.Clock.Now.Date.AddHours(14));yield return Hold(Vector2.zero,2f);
            yield return Capture("00A_Upper_West_Checker",W(-43f,2.15f,-1.7f),W(-24.5f,5.25f,0),62);
            yield return Capture("00B_Upper_East_Checker",W(43f,2.15f,-1.7f),W(24.5f,5.25f,0),62);
            yield return Capture("01_Public_Door_Closed",W(-20.0f,1.65f,-9.6f),W(-21.65f,1.40f,-5.85f),67);
            yield return Cross(W(-21.65f,.064f,-3.65f),true,true);
            Check(openPicture&&peak>=Mathf.Abs(entry.OpenAngle)*.82f&&transform.position.z>centre.z-3.9f,$"normal public entry opens and crosses from exterior, peak={peak:F1}");
            yield return Hold(Vector2.zero,2f);Physics.SyncTransforms();Check(Returned(),"public door returns closed with exact moving glass pose and fixed transom");
            yield return WalkTo(W(-21.65f,0,-2.20f));yield return WalkTo(W(-17.25f,0,-2.20f));
            yield return Capture("03_Cashier_Customer",W(-17.25f,1.70f,-1.75f),W(-17.25f,1.30f,-3.6f),70);
            yield return Capture("04_Cashier_Reference",W(-21.8f,1.63f,-2.70f),W(-13.6f,1.43f,-3.55f),65);
            yield return Capture("04B_Energy_Display",W(-19.0f,1.72f,-1.85f),W(-19.03f,1.46f,-3.65f),62);
            yield return WalkTo(W(-21.65f,0,-2.20f));yield return WalkTo(W(-21.65f,0,-4.83f));yield return WalkTo(W(-16.91f,0,-4.83f));
            Check(GetComponent<CharacterController>().isGrounded&&Vector2.Distance(Position,new Vector2(centre.x-16.91f,centre.z-4.83f))<.25f,
                "ordinary character reaches ground behind the corrected register like a staff operator");
            yield return Capture("05_Register_Operator",W(-16.91f,1.69f,-5.18f),W(-16.91f,1.18f,-3.77f),67);
            yield return Capture("06_Rack_And_Employee_Aisle",W(-17.70f,1.65f,-4.12f),W(-15.35f,1.07f,-5.50f),68);
            yield return WalkTo(W(-14.20f,0,-4.83f));
            yield return Capture("07_Staff_Sign",W(-14.05f,1.63f,-4.83f),W(-12.0f,1.43f,-4.83f),61);
            yield return WalkTo(W(-21.65f,0,-4.83f));yield return WalkTo(W(-21.65f,0,-3.65f));
            peak=0;yield return Cross(W(-21.65f,-.04f,-8.25f),false,true);
            Check(peak>=Mathf.Abs(entry.OpenAngle)*.82f&&transform.position.z<centre.z-7.9f,$"normal public door opens and crosses from interior; peak={peak:F1}");
            yield return Hold(Vector2.zero,2f);Physics.SyncTransforms();Check(Returned(),"public door closes and restores exact leaf/glass after reverse crossing");

            // Actual game aim/fire through the closed public leaf. No direct damage call.
            var fragile=new HashSet<MeshRenderer>(panes.Select(p=>p.Glass).Concat(panes.SelectMany(p=>p.Lettering)));
            var paneSolids=new HashSet<Collider>(panes.Select(p=>p.Movement));
            var fixedRenderers=renderers.Where(r=>Visible(r)&&!fragile.Contains(r)).ToArray();
            var fixedSolids=solids.Where(c=>Live(c)&&!paneSolids.Contains(c)).ToArray();
            var wheel=walker.menu.Wheel;wheel.Begin();wheel.Point(Vector2.one*4f);wheel.End(true);
            try
            {
                var point=leaf.Query.bounds.center;
                yield return Place(point.x,point.z-2.5f,0,-.04f);walker.SetOrbit(0,10,2.38f);
                walker.TestAim=true;yield return Hold(Vector2.zero,.6f);yield return GlassAmmo();yield return AimAtVisiblePoint(point,"A1A public entry moving leaf closed");
                if(centered)
                {
                    var ray=cam.ViewportPointToRay(new Vector3(.5f,.5f));
                    bool actual=Physics.Raycast(ray,out var before,9f,1<<Revolver.TargetLayer,QueryTriggerInteraction.Ignore)&&before.collider==leaf.Query;
                    Check(actual,"actual reticle nearest hit public leaf, not stationary transom or frame");
                    if(actual)
                    {
                        yield return PlayerFire(leaf.Query.name);yield return Hold(Vector2.zero,.65f);Physics.SyncTransforms();
                        Check(leaf.IsBroken&&!Live(leaf.Query)&&!Live(leaf.Movement)&&!Visible(leaf.Glass),"actual normal shot removes independent moving leaf glass, solid and query only");
                        Check(panes.Where(p=>p!=leaf).All(Intact)&&TransomFixed()&&fixedRenderers.All(Visible)&&fixedSolids.All(Live)&&frames.All(Live),
                            "stationary transom and all 159 neighbors, frame and hinges remain intact after leaf glass breaks");
                        Check(!Direct(point,Vector3.back,1<<Revolver.TargetLayer,leaf.Query)&&!Direct(point,Vector3.back,1,leaf.Movement),"broken leaf center now a real physical opening");
                    }
                }
                walker.TestAim=false;wheel.FreeHand();
                yield return Capture("08_Public_GlassFree_Closed",W(-20.0f,1.65f,-9.6f),W(-21.65f,1.4f,-5.85f),67);
                yield return Place(centre.x-21.65f,centre.z-8.25f,0,-.04f);walker.SetOrbit(0,8,2.1f);
                peak=0;openPicture=false;yield return Cross(W(-21.65f,.064f,-3.65f),true,false);
                Check(leaf.IsBroken&&openPicture&&peak>=Mathf.Abs(entry.OpenAngle)*.82f&&frames.All(Live)&&TransomFixed()&&transform.position.z>centre.z-3.9f,
                    $"glass-free public frame still opens and permits normal walking, peak={peak:F1}");
                yield return Hold(Vector2.zero,2f);Check(Mathf.Abs(entry.Angle)<.15f&&leaf.IsBroken&&TransomFixed()&&frames.All(Live),"glass-free leaf returns mechanically closed with stationary transom intact");
                // The two newly changed visual materials are genuinely destructible
                // under normal live game input, rather than only wired as markers.
                wheel.Begin();wheel.Point(Vector2.one*4f);wheel.End(true);
                var broken=new HashSet<SaulOfficePane>{leaf};
                IEnumerator ShootUpper(string id,string material)
                {
                    var p=Pane(id);Check(p&&p.Glass&&p.Glass.sharedMaterial.name==material&&Intact(p),"new actual glass material target "+id);if(!p)yield break;
                    var at=p.Query.bounds.center;
                    walker.TestAim=false;yield return Place(at.x+10.5f,at.z,270,-.04f);walker.SetOrbit(270,10,2.38f);
                    walker.TestAim=true;yield return Hold(Vector2.zero,.6f);yield return GlassAmmo();yield return AimAtVisiblePoint(at,id);if(!centered)yield break;
                    var r=cam.ViewportPointToRay(new Vector3(.5f,.5f));
                    bool exactHit=Physics.Raycast(r,out var hit,40f,1<<Revolver.TargetLayer,QueryTriggerInteraction.Ignore)&&hit.collider==p.Query;
                    Check(exactHit,id+" real reticle reaches selected checkerboard pane");if(!exactHit)yield break;
                    yield return PlayerFire(p.Query.name);yield return Hold(Vector2.zero,.65f);walker.TestAim=false;Physics.SyncTransforms();
                    if(p.IsBroken)broken.Add(p);
                    Check(p.IsBroken&&!Live(p.Query)&&!Live(p.Movement)&&!Visible(p.Glass)&&panes.All(n=>broken.Contains(n)?n.IsBroken&&!Live(n.Query)&&!Live(n.Movement)&&!Visible(n.Glass):Intact(n)),
                        id+" only its individual matte/blue cell disappeared, all other panes retained");
                    Check(fixedRenderers.All(Visible)&&fixedSolids.All(Live)&&TransomFixed(),id+" opaque frames and fixed entry transom still intact");
                }
                yield return ShootUpper("A1A_UPPER_EAST_05_02","CW_GlassSkyBlue");
                yield return ShootUpper("A1A_UPPER_EAST_06_02","CW_GlassOpaqueGrey");
                Check(broken.Count==3&&panes.Count(p=>p.IsBroken)==3,"actual new moving-leaf, grey and blue glass fire inputs each removed exactly one independent pane");
                yield return Capture("10_Upper_East_Two_Cells_After",W(43f,2.15f,-1.7f),W(24.5f,5.25f,0),62);
            }
            finally{walker.TestAim=walker.TestFire=walker.TestReload=false;walker.TestLook=InputVector=Vector2.zero;wheel.FreeHand();}
            Debug.Log($"A1A CAR WASH CASHIER complete. Passed = {!failed}; evidence={folder}");Application.Quit(failed?1:0);
        }
    }
}
