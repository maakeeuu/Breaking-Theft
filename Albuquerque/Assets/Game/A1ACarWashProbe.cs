using System;
using System.Collections;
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
            Check(!FirstSite(W(-21.65f,1.15f,-6.85f),Vector3.forward,1.65f),
                "open public entry is not sealed by invisible door/window collider");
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
                yield return Place(centre.x-16.5f,centre.z-3f,0,.055f);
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
            IEnumerator WalkTo(Vector3 goal)
            {
                var target=new Vector2(goal.x,goal.z);
                for(float timeout=3+Vector2.Distance(target,Position)*1.6f;
                    timeout>0 && Vector2.Distance(target,Position)>.13f;timeout-=Step)
                { InputVector=(target-Position).normalized;yield return null; }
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
            yield return WalkTo(W(-16.5f,0,-3f));
            Check(transform.position.x>centre.x-16.8f,"actual visitor reaches customer/cashier area");
            yield return Capture("17_Customer_Lobby",W(-20.3f,1.65f,-3.3f),W(-14.6f,1.42f,-2.95f),75);
            yield return WalkTo(W(-21.65f,0,-3.7f));
            yield return WalkTo(W(-21.65f,0,-12.0f));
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
    }
}
