using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ABQ
{
    public sealed partial class Probe
    {
        // Actual posed vertices in sprung-car coordinates; do not use the
        // head joint, unposed shared mesh bounds or a hidden render as proof.
        static Vector3[] CabinBaked(SkinnedMeshRenderer skin,Transform frame)
        {
            var mesh=new Mesh();
            try
            {
                skin.BakeMesh(mesh);
                var points=mesh.vertices;
                for(int i=0;i<points.Length;i++)points[i]=frame.InverseTransformPoint(skin.transform.TransformPoint(points[i]));
                return points;
            }
            finally{Destroy(mesh);}
        }

        static Vector3[] CabinTriangles(Transform meshObject,Transform frame)
        {
            if(!meshObject)return Array.Empty<Vector3>();
            var filter=meshObject.GetComponentInChildren<MeshFilter>();
            if(!filter || !filter.sharedMesh || !filter.sharedMesh.isReadable)return Array.Empty<Vector3>();
            var points=filter.sharedMesh.vertices;var indices=filter.sharedMesh.triangles;
            var result=new Vector3[indices.Length];
            for(int i=0;i<indices.Length;i++)result[i]=frame.InverseTransformPoint(filter.transform.TransformPoint(points[indices[i]]));
            return result;
        }

        // Exact X/Z triangle interpolation: choose the lower surface for roof,
        // upper for cushion and floor. Flat vertical triangles have no hit.
        static float CabinY(Vector3 v,Vector3[] tris,bool top,float ceiling=float.PositiveInfinity)
        {
            float result=top?float.NegativeInfinity:float.PositiveInfinity;
            for(int i=0;i<tris.Length;i+=3)
            {
                var a=tris[i];var b=tris[i+1];var c=tris[i+2];
                if(Mathf.Max(a.y,Mathf.Max(b.y,c.y))>ceiling ||
                    v.x<Mathf.Min(a.x,Mathf.Min(b.x,c.x))-.0001f || v.x>Mathf.Max(a.x,Mathf.Max(b.x,c.x))+.0001f ||
                    v.z<Mathf.Min(a.z,Mathf.Min(b.z,c.z))-.0001f || v.z>Mathf.Max(a.z,Mathf.Max(b.z,c.z))+.0001f)continue;
                float ux=b.x-a.x,uz=b.z-a.z,wx=c.x-a.x,wz=c.z-a.z;
                float det=ux*wz-uz*wx;if(Mathf.Abs(det)<1e-8f)continue;
                float dx=v.x-a.x,dz=v.z-a.z;
                float r=(dx*wz-dz*wx)/det,q=(ux*dz-uz*dx)/det;
                if(r<-.0001f || q<-.0001f || r+q>1.0001f)continue;
                float y=a.y+r*(b.y-a.y)+q*(c.y-a.y);
                result=top?Mathf.Max(result,y):Mathf.Min(result,y);
            }
            return result;
        }

        // For each independently exported closed material mesh, classify
        // penetration only when all three orthogonal parity rays agree. The
        // nearest axis crossing is a conservative upper bound on the actual
        // distance to a triangle (not a bounding-box overlap). Coincident
        // triangle edges count once. This test runs only in the opt-in probe.
        static float CabinSolidDepth(Vector3 point,Vector3[] tris,List<float> hits)
        {
            float depth=float.PositiveInfinity;
            for(int axis=0;axis<3;axis++)
            {
                int u=(axis+1)%3,v=(axis+2)%3;hits.Clear();
                for(int i=0;i<tris.Length;i+=3)
                {
                    var a=tris[i];var b=tris[i+1];var c=tris[i+2];
                    if(point[u]<Mathf.Min(a[u],Mathf.Min(b[u],c[u]))-.0001f || point[u]>Mathf.Max(a[u],Mathf.Max(b[u],c[u]))+.0001f ||
                        point[v]<Mathf.Min(a[v],Mathf.Min(b[v],c[v]))-.0001f || point[v]>Mathf.Max(a[v],Mathf.Max(b[v],c[v]))+.0001f)continue;
                    float bu=b[u]-a[u],bv=b[v]-a[v],cu=c[u]-a[u],cv=c[v]-a[v];
                    float det=bu*cv-bv*cu;if(Mathf.Abs(det)<1e-8f)continue;
                    float du=point[u]-a[u],dv=point[v]-a[v];
                    float r=(du*cv-dv*cu)/det,q=(bu*dv-bv*du)/det;
                    if(r<-.00001f || q<-.00001f || r+q>1.00001f)continue;
                    float delta=a[axis]+r*(b[axis]-a[axis])+q*(c[axis]-a[axis])-point[axis];
                    depth=Mathf.Min(depth,Mathf.Abs(delta));
                    if(delta>.0007f)hits.Add(delta);
                }
                hits.Sort();float last=float.NegativeInfinity;int crossings=0;
                foreach(float d in hits)
                    if(d-last>.0012f){crossings++;last=d;}
                if((crossings&1)==0)return 0;
            }
            return float.IsInfinity(depth)?0:depth;
        }

        // Fresh -abqTest -abqElCamino. The actual controls integrate all vehicle
        // movement. Only the player is staged beside each car, and the final
        // separate garage-impact fixture parks the stopped car at its start.
        IEnumerator ElCaminoVehicleTest()
        {
            var mesa=walker.MesaCar;var car=walker.JesseCar;
            var cast=GetComponent<Cast>();var controller=GetComponent<CharacterController>();
            Vector3 mesaSpawn=mesa.Position,jesseSpawn=car.Position;
            Transform ring=walker.Keys.Model;Vector3 ringStart=ring.position;
            float jesseTurn=0,mesaTurn=0;

            IEnumerator AtDoor(Car target)
            {
                Vector3 p=target.DriverThresholdWorld;
                yield return Place(p.x,p.z,target.Heading+90,Street.Height(p));
                walker.SetOrbit(target.Heading+90,10,2.38f);
                yield return Hold(Vector2.zero,.25f);
            }
            IEnumerator Key(Car target,KeyCode key)
            {
                target.TestKey=key;UseHatch=key==KeyCode.E;
                yield return null;
                target.TestKey=KeyCode.None;UseHatch=false;
            }
            IEnumerator Board(Car target)
            {
                yield return AtDoor(target);
                yield return Key(target,KeyCode.E);
                yield return Hold(Vector2.zero,3.1f);
                Check(target.Seated && target.Running && !controller.enabled && walker.Car==target,
                    target.DisplayName+" actual boarding, seated rig and normal ignition");
            }
            IEnumerator Park(Car target,float seconds=6f)
            {
                target.TestBrake=true;
                yield return Hold(Vector2.zero,seconds);
                Check(target.Speed==0 && target.Seated,target.DisplayName+" normal handbrake stop");
                yield return Key(target,KeyCode.F);
                yield return Key(target,KeyCode.E);
                yield return Hold(Vector2.zero,1.9f);
                target.TestBrake=false;
                Check(!target.Occupied && !target.Running && controller.enabled && !target.HasIgnitionKey,
                    target.DisplayName+" normal parked exit and key removal");
            }

            // Same real 90 km/h approach and same right-steer input; log measured
            // movement rather than extrapolating from a tuning constant.
            IEnumerator Steering(Car target,Action<float> measured)
            {
                target.TestBrake=false;
                for(float t=0;t<45f && target.Speed<25f;t+=Step)
                {InputVector=Vector2.up;yield return null;}
                Check(target.Speed>=24.9f && target.Speed<25.7f && target.Condition==1,
                    target.DisplayName+" clean 90 km/h handling entry");
                if(failed)yield break;
                float begin=target.Heading, elapsed=0,peakYaw=0;
                while(elapsed<1f)
                {
                    float before=target.Heading;
                    InputVector=Vector2.right;yield return null;
                    float dt=Step;elapsed+=dt;
                    peakYaw=Mathf.Max(peakYaw,Mathf.Abs(Mathf.DeltaAngle(before,target.Heading))/Mathf.Max(.001f,dt));
                }
                float yaw=Mathf.DeltaAngle(begin,target.Heading),normalised=yaw/elapsed;
                InputVector=Vector2.zero;yield return Hold(Vector2.zero,1.0f);
                float settled=target.Heading;yield return Hold(Vector2.zero,.65f);
                float residual=Mathf.Abs(Mathf.DeltaAngle(settled,target.Heading));
                measured(normalised);
                Check(yaw>28f && yaw<66f && peakYaw<70f && residual<.5f && target.Condition==1,
                    $"{target.DisplayName} measured steering {normalised:F2} deg/s, peak={peakYaw:F2}, neutral={residual:F3}");
                target.TestBrake=true;yield return Hold(Vector2.zero,5f);target.TestBrake=false;
                Check(target.Speed==0,target.DisplayName+" stopped after handling sample");
            }

            void Finish()
            {
                Debug.Log($"ABQ ELCAMINO VEHICLE complete. Passed = {!failed}");
                Application.Quit(failed?1:0);
            }
            try
            {
                Check(mesa!=car && !mesa.IsJesse && car.IsJesse && mesa.World==car.World &&
                    Vector3.Distance(mesaSpawn,jesseSpawn)>1000f && mesa.Condition==1 && car.Condition==1,
                    "two independent parked cars, one existing world, original Mesa unchanged");
                cast.SwitchTo(false);yield return AtDoor(car);
                yield return Key(car,KeyCode.U);yield return Key(car,KeyCode.E);
                Check(!car.Occupied && car.Locked && !car.HasIgnitionKey,"Walter cannot take Jesse-only car");
                cast.SwitchTo(true);yield return AtDoor(car);
                yield return Shot("ElCaminoParking");
                yield return Key(car,KeyCode.U);
                Check(!car.Locked && car.LeftBlink && car.RightBlink && mesa.Locked,"Jesse unlocks only his own car");
                yield return Board(car);
                if(failed){Finish();yield break;}
                Check(car.HasIgnitionKey && !walker.Keys.InIgnition && ring.position==ringStart &&
                    mesa.Position==mesaSpawn && !mesa.Running,"separate ignition leaves the original ring/Mesa untouched");
                // Leaving with the key still in the lock must not let a remote
                // lock use a second copy of the logical key. Reboarding can
                // start an unlocked vehicle using that same inserted key.
                yield return Key(car,KeyCode.E);yield return Hold(Vector2.zero,1.9f);
                Check(!car.Occupied && car.HasIgnitionKey && !car.CanUseKey,"Jesse leaves his key in the ignition");
                yield return Key(car,KeyCode.U);
                Check(!car.Locked,"remote lock cannot duplicate the inserted key");
                yield return Board(car);
                if(failed){Finish();yield break;}
                yield return Key(car,KeyCode.F);
                yield return Hold(Vector2.up,1f);
                Check(!car.Running && !car.HasIgnitionKey && car.Speed==0,"removed Jesse key disables throttle");
                yield return Key(car,KeyCode.F);yield return Hold(Vector2.zero,1.35f);
                Check(car.Running && car.HasIgnitionKey,"independent starter catches after normal reinsertion");
                // Independent snapshot of the actual six head renderers and
                // all body surfaces before switching the normal view control.
                var headNames=new[]{"JP • Face","JP • Eyes","JP • Ear L","JP • Ear R","JP • Expression","JP_SweptHair"};
                var actorSurfaces=transform.Find("Jesse").GetComponentsInChildren<Renderer>(true);
                var heads=Array.FindAll(actorSurfaces,r=>Array.IndexOf(headNames,r.name)>=0);
                var surfaceState=Array.ConvertAll(actorSurfaces,r=>(surface:r,
                    enabled:r.enabled,shadows:r.shadowCastingMode,forceOff:r.forceRenderingOff));
                Check(heads.Length==headNames.Length && Array.TrueForAll(heads,r=>r.enabled && !r.forceRenderingOff &&
                    r.shadowCastingMode!=ShadowCastingMode.ShadowsOnly) &&
                    Array.Exists(actorSurfaces,r=>r.name=="JP_Hands" && r.enabled),
                    "actual Jesse head layers and hands visible before first-person");
                bool AllSurfacesRestored()=>Array.TrueForAll(surfaceState,s=>s.surface &&
                    s.surface.enabled==s.enabled && s.surface.shadowCastingMode==s.shadows && s.surface.forceRenderingOff==s.forceOff);
                bool HeadMasked()=>Array.TrueForAll(surfaceState,s=>s.surface && s.surface.enabled==s.enabled &&
                    (Array.IndexOf(headNames,s.surface.name)>=0?
                        s.shadows==ShadowCastingMode.Off?s.surface.forceRenderingOff && s.surface.shadowCastingMode==s.shadows:
                            s.surface.shadowCastingMode==ShadowCastingMode.ShadowsOnly && s.surface.forceRenderingOff==s.forceOff:
                        s.surface.shadowCastingMode==s.shadows && s.surface.forceRenderingOff==s.forceOff));
                var bodyFrame=car.Root.Find("Suspension");
                var liner=CabinTriangles(Find("JEC_Headlining_Belt"),bodyFrame);
                var cushion=CabinTriangles(Find("JEC_DriverSeatModel_RedVinyl"),bodyFrame);
                var mat=CabinTriangles(Find("JEC_Cabin_Rubber"),bodyFrame);
                var jeans=Array.Find(actorSurfaces,r=>r.name=="JPJeans") as SkinnedMeshRenderer;
                var eyesSkin=Array.Find(actorSurfaces,r=>r.name=="JP • Eyes") as SkinnedMeshRenderer;
                Vector3 RealEyes()
                {
                    if(!eyesSkin)return Vector3.one*999;
                    var points=CabinBaked(eyesSkin,bodyFrame);Vector3 sum=Vector3.zero;
                    foreach(var p in points)sum+=p;
                    return points.Length>0?sum/points.Length:Vector3.one*999;
                }
                void Fit(string label)
                {
                    float crown=float.NegativeInfinity,margin=float.PositiveInfinity;
                    int upper=0,under=0;
                    foreach(var r in heads)
                    {
                        if(r is not SkinnedMeshRenderer skin)continue;
                        foreach(var p in CabinBaked(skin,bodyFrame))
                        {
                            crown=Mathf.Max(crown,p.y);
                            // The authored liner's lowest main surface exceeds
                            // 1.33m. Test every potentially contacting vertex.
                            if(p.y<1.24f)continue;
                            upper++;
                            float y=CabinY(p,liner,false);
                            if(float.IsPositiveInfinity(y))continue;
                            under++;margin=Mathf.Min(margin,y-p.y);
                        }
                    }
                    Check(car.Seated && !car.Inside && AllSurfacesRestored() && liner.Length>0 &&
                        upper>0 && under==upper && margin>=.030f,
                        $"{label}: all real visible crown vertices clear actual roof underside ({margin:F3}m, crown={crown:F3}, {under}/{upper})");
                    if(!jeans || !jeans.sharedMesh)
                    {
                        Check(false,label+" actual denim skin missing");return;
                    }
                    var points=CabinBaked(jeans,bodyFrame);
                    float seatGap=float.PositiveInfinity,soleGap=float.PositiveInfinity,soleLow=float.PositiveInfinity;
                    int seatContact=0,floorContact=0;
                    // The shipped skinned source mesh need not be CPU readable;
                    // BakeMesh supplies actual deformed vertices. Classify by
                    // physical seat/footwell coordinates, not imported weights.
                    foreach(var p in points)
                    {
                        if(Mathf.Abs(p.x+.392f)<.20f && Mathf.Abs(p.z-.020f)<.17f && p.y>.40f && p.y<.80f)
                        {
                            float y=CabinY(p,cushion,true,.625f);
                            if(!float.IsNegativeInfinity(y)){seatContact++;seatGap=Mathf.Min(seatGap,p.y-y);}
                        }
                        soleLow=Mathf.Min(soleLow,p.y);
                        if(p.y<.59f && p.z>.23f)
                        {
                            float y=CabinY(p,mat,true);
                            if(!float.IsNegativeInfinity(y)){floorContact++;soleGap=Mathf.Min(soleGap,p.y-y);}
                        }
                    }
                    Check(seatContact>0 && seatGap>=-.045f && seatGap<.055f,
                        $"{label}: actual denim supported by adjusted cushion (compression {-seatGap:F3}m)");
                    Check(floorContact>0 && soleLow>=.348f && soleGap>=-.015f,
                        $"{label}: actual shoe soles clear lowered cabin floor (low={soleLow:F3}, mat={soleGap:F3})");
                    // Wheels and dash are the actual imported closed solid
                    // geometry, read again after steering changes their pose.
                    // Sub-centimetre cloth contact is not the former knee
                    // visibly crossing the steering wheel/instrument panel.
                    float wheelDepth=0,dashDepth=0;string worstWheel="",worstDash="";
                    int tested=0;var hits=new List<float>(12);
                    foreach(string part in new[]{
                        "JEC_SteeringWheel_BlackVinyl","JEC_SteeringWheel_RedVinyl","JEC_SteeringWheel_Charcoal","JEC_SteeringWheel_Steel",
                        "JEC_Dashboard_DashVinyl","JEC_Dashboard_BlackVinyl","JEC_Dashboard_Charcoal",
                        "JEC_CenterConsole_RedVinyl","JEC_CenterConsole_DashVinyl","JEC_CenterConsole_BlackVinyl"})
                    {
                        var tris=CabinTriangles(Find(part),bodyFrame);
                        if(tris.Length==0)continue;
                        tested++;
                        var bounds=new Bounds(tris[0],Vector3.zero);
                        foreach(var p in tris)bounds.Encapsulate(p);
                        bool wheel=part.StartsWith("JEC_SteeringWheel",StringComparison.Ordinal);
                        foreach(var p in points)
                        {
                            if(p.y<.58f || p.z<.10f || !bounds.Contains(p))continue;
                            float depth=CabinSolidDepth(p,tris,hits);
                            if(wheel && depth>wheelDepth){wheelDepth=depth;worstWheel=part;}
                            else if(!wheel && depth>dashDepth){dashDepth=depth;worstDash=part;}
                        }
                    }
                    Check(tested==10 && wheelDepth<=.012f && dashDepth<=.015f,
                        $"{label}: actual denim vs posed wheel/dash/console solids, max wheel={wheelDepth:F3} {worstWheel}, dash={dashDepth:F3} {worstDash}");
                    Debug.Log($"ABQ ELCAMINO SEATED {label}: eye={RealEyes().ToString("F3")} knees={bodyFrame.InverseTransformPoint(FindBone("WW_KneeL").position).ToString("F3")}/{bodyFrame.InverseTransformPoint(FindBone("WW_KneeR").position).ToString("F3")}");
                }
                Transform FindBone(string name)=>Array.Find(GetComponentsInChildren<Transform>(true),t=>t.name==name);
                Fit("idle seating");
                yield return Hold(Vector2.right,.45f);Fit("right steering");
                yield return Hold(Vector2.left,.45f);Fit("left steering");
                yield return Hold(Vector2.zero,.65f);
                yield return Hold(Vector2.up,.8f);
                Check(car.Seated && car.PedalForProbe>.7f && car.Speed>0,
                    "actual accelerator applied before checking knee geometry");
                Fit("accelerator");
                yield return Hold(Vector2.down,.20f);
                Check(car.Seated && car.PedalForProbe<-.4f,
                    "actual opposite pedal applied before checking brake knee geometry");
                Fit("brake");
                car.TestBrake=true;yield return Hold(Vector2.zero,3.5f);car.TestBrake=false;
                Check(car.Seated && car.Speed==0 && car.Condition==1,"seat-fit probe stops normally after pedal samples");
                yield return Hold(Vector2.zero,.25f);
                yield return Shot("ElCaminoSeatedRear");
                // Actual GPU shots of the full unmasked seated character.
                // Freeze only the QA camera, never hide the vehicle or Jesse.
                IEnumerator SeatedView(string name,Vector3 relative,Vector3? focus=null,float lens=47)
                {
                    var camera=walker.view;
                    var position=camera.transform.position;var rotation=camera.transform.rotation;
                    float fov=camera.fieldOfView,near=camera.nearClipPlane;
                    walker.enabled=false;
                    try
                    {
                        Vector3 target=car.Root.TransformPoint(focus??new Vector3(0,.82f,0));
                        Vector3 at=car.Root.TransformPoint(relative);
                        camera.fieldOfView=lens;camera.nearClipPlane=Mathf.Min(near,.025f);
                        camera.transform.SetPositionAndRotation(at,Quaternion.LookRotation(target-at));
                        UnityEngine.Rendering.HighDefinition.HDCamera.GetOrCreate(camera).Reset();
                        for(int i=0;i<8;i++)yield return null;
                        yield return Shot(name);
                    }
                    finally
                    {
                        camera.transform.SetPositionAndRotation(position,rotation);camera.fieldOfView=fov;camera.nearClipPlane=near;
                        UnityEngine.Rendering.HighDefinition.HDCamera.GetOrCreate(camera).Reset();
                        walker.enabled=true;
                    }
                }
                yield return SeatedView("ElCaminoSeatedSide",new Vector3(-5.4f,1.95f,.3f));
                yield return SeatedView("ElCaminoSeatedFrontHigh",new Vector3(3.5f,3.8f,5.6f));
                yield return SeatedView("ElCaminoSeatedInterior",new Vector3(.36f,1.18f,-.08f),
                    new Vector3(-.40f,.87f,.18f),65);
                yield return SeatedView("ElCaminoSeatedFootwell",new Vector3(.035f,1.02f,.08f),
                    new Vector3(-.42f,.54f,.50f),75);
                yield return Hold(Vector2.zero,.25f);
                Vector3 actualEyes=RealEyes();
                yield return Key(car,KeyCode.C);yield return Hold(Vector2.zero,.30f);
                yield return new WaitForEndOfFrame();
                Check(car.Inside && HeadMasked() && Mathf.Abs(walker.view.nearClipPlane-.05f)<.001f,
                    "El Camino near clip and six hidden head layers preserve hands and other renderers");
                Transform Find(string name)=>Array.Find(car.Root.GetComponentsInChildren<Transform>(true),t=>t.name==name);
                var eye=Find("JEC_DriverEye");var handL=Find("JEC_SteeringGrip_L");var handR=Find("JEC_SteeringGrip_R");
                var bones=GetComponentsInChildren<Transform>(true);
                var wristL=Array.Find(bones,t=>t.name=="WW_HandL");var wristR=Array.Find(bones,t=>t.name=="WW_HandR");
                Check(Vector3.Distance(bodyFrame.InverseTransformPoint(walker.view.transform.position),actualEyes)<.07f,
                    $"first-person camera within 7cm of actual posed eyes ({actualEyes.ToString("F3")})");
                Check(car.Inside && eye && Vector3.Distance(walker.view.transform.position,eye.position)<.07f &&
                    handL && handR && wristL && wristR && Vector3.Distance(wristL.position,handL.position)<.20f &&
                    Vector3.Distance(wristR.position,handR.position)<.20f,"cockpit camera and actual rim grips align with authored anchors");
                yield return Shot("ElCaminoCockpit");
                // Nighttime visibility through the same actual windshield and
                // seated camera. Advance the normal shared game clock, then
                // return to the original time of day on the following date
                // (GameClock intentionally never rewinds session time).
                var clock=walker.menu.Clock;
                DateTime daytime=clock.Now,night=daytime.Date.AddHours(23).AddMinutes(30);
                bool daytimeLights=car.Lights;
                if(night<=daytime)night=night.AddDays(1);
                clock.SkipTo(night);
                yield return Hold(Vector2.zero,2.1f);
                if(!car.Lights)yield return Key(car,KeyCode.L);
                yield return Hold(Vector2.zero,.3f);
                Check(car.Seated && car.Inside && car.Running && car.Lights && walker.Sky.Sun.y<0f,
                    "actual seated El Camino night cockpit with headlights on");
                yield return Shot("ElCaminoCockpitNight");
                clock.SkipTo(night.Date.AddDays(1).Add(daytime.TimeOfDay));
                yield return Hold(Vector2.zero,2.1f);
                if(car.Lights!=daytimeLights)yield return Key(car,KeyCode.L);
                Check(car.Seated && car.Inside && car.Lights==daytimeLights && walker.Sky.Sun.y>0f,
                    "daytime cockpit and previous headlight state restored");
                yield return Key(car,KeyCode.C);
                yield return Hold(Vector2.zero,.3f);
                Check(!car.Inside && AllSurfacesRestored() && Mathf.Abs(walker.view.nearClipPlane-car.OnFootNear)<.001f,
                    "ordinary C restores all original Jesse renderer states and camera near clip");
                yield return Shot("ElCaminoExterior");
                if(Array.IndexOf(Environment.GetCommandLineArgs(),"-abqElCaminoCockpitOnly")>=0)
                {
                    // Re-enter first-person and exit by ordinary F/E without
                    // switching views beforehand, covering the other restore path.
                    yield return Key(car,KeyCode.C);
                    yield return Hold(Vector2.zero,.3f);
                    Check(car.Inside && HeadMasked(),"focused cockpit repeats normal first-person entry");
                    yield return Park(car,.5f);
                    Check(!car.Inside && AllSurfacesRestored() && Mathf.Abs(walker.view.nearClipPlane-car.OnFootNear)<.001f,
                        "normal first-person parked exit restores all Jesse surfaces and on-foot near clip");
                    yield return Shot("ElCaminoStandingAfterExit");
                    Debug.Log($"ABQ ELCAMINO COCKPIT ONLY complete. Passed = {!failed}");
                    Finish();yield break;
                }
                bool lights=car.Lights;yield return Key(car,KeyCode.L);
                Check(car.Lights!=lights,"Jesse manual headlights work independently");
                yield return Key(car,KeyCode.X);
                Check(car.LeftBlink && car.RightBlink && !mesa.LeftBlink && !mesa.RightBlink,"Jesse hazard lights independent");
                yield return Key(car,KeyCode.X);
                car.TestHorn=true;yield return Hold(Vector2.zero,.2f);
                var horn=Array.Find(car.Root.GetComponents<AudioSource>(),s=>s.clip && s.clip.name=="el_horn");
                Check(horn && horn.isPlaying,"normal horn loop plays on Jesse car source");
                car.TestHorn=false;yield return Hold(Vector2.zero,.2f);
                Check(horn && !horn.isPlaying,"horn stops on released control");
                yield return Hold(Vector2.down,1.4f);
                Check(car.Speed< -1.2f && car.Gear=="R","reverse and its interlock engage");
                car.TestBrake=true;yield return Hold(Vector2.zero,1.8f);car.TestBrake=false;
                if(failed){Finish();yield break;}
                // Leave the actual Jesse parking plot heading north before
                // turning; clear the authored parcel before the handling pass.
                for(float t=0;t<12f && car.Position.z<jesseSpawn.z+28f;t+=Step)
                {InputVector=Vector2.up;yield return null;}
                car.TestBrake=true;yield return Hold(Vector2.zero,4f);car.TestBrake=false;
                Check(car.Speed==0 && car.Condition==1 && car.Position.z>jesseSpawn.z+27f,"Jesse car leaves actual parking place normally");
                if(failed){Finish();yield break;}
                yield return Steering(car,v=>jesseTurn=v);
                if(failed){Finish();yield break;}

                // Long, actual level ground run; no velocity or heading setters.
                float elapsed=0,held=0,peak=0,first=-1;var origin=car.Position;
                while(elapsed<100f && held<2f)
                {
                    InputVector=Vector2.up;yield return null;float dt=Step;elapsed+=dt;
                    peak=Mathf.Max(peak,car.Speed);
                    if(car.Speed>=car.MaximumSpeed-.001f)
                    {if(first<0)first=elapsed;held+=dt;}else held=0;
                    if(!car.Seated || car.Condition<1)break;
                }
                float travel=Vector3.Distance(origin,car.Position);
                Debug.Log($"ABQ ELCAMINO TOP SPEED peak={peak*3.6f:F2} km/h firstLimit={first:F2}s held={held:F2}s travel={travel:F1}m");
                Check(held>=2 && peak<=car.MaximumSpeed+.001f && car.Condition==1 && travel>500 && first>10f,
                    "actual full-throttle run reaches and holds 250 km/h without damage or teleport");
                if(failed){Finish();yield break;}
                yield return Park(car,12f);Vector3 jessePark=car.Position;
                if(failed){Finish();yield break;}

                // Existing Walter keys/vehicle route remains playable and its
                // handling is measured at exactly the same requested entry speed.
                cast.SwitchTo(false);yield return Place(-.41f,-1.23f,0);
                TakeKeys=true;yield return null;TakeKeys=false;
                yield return Hold(Vector2.zero,1f);Check(walker.Keys.Owned,"original physical Mesa ring still collectible");
                if(!walker.Keys.Owned){Finish();yield break;}
                walker.Keys.Pocket();yield return Board(mesa);
                if(failed){Finish();yield break;}
                for(float t=0;t<45f && mesa.Position.x<125;t+=Step)
                {
                    // First leave the driveway south; then steer onto the
                    // existing eastbound street using the ordinary controls.
                    float yaw=mesa.Position.z> -21.7f?180f:90f+Mathf.Clamp((mesa.Position.z+22.9f)*4,-14,14);
                    float steering=Mathf.Clamp(Mathf.DeltaAngle(mesa.Heading,yaw)*.075f,-1,1);
                    InputVector=new Vector2(steering,mesa.Speed<7?1:0);yield return null;
                }
                mesa.TestBrake=true;yield return Hold(Vector2.zero,4);mesa.TestBrake=false;
                Check(mesa.Position.x>=125 && mesa.Condition==1 && mesa.Speed==0,"Mesa leaves original driveway without damage");
                if(failed){Finish();yield break;}
                yield return Steering(mesa,v=>mesaTurn=v);
                Debug.Log($"ABQ ELCAMINO HANDLING measured Jesse={jesseTurn:F2} Mesa={mesaTurn:F2} deg/s");
                Check(jesseTurn>mesaTurn*1.05f && car.Position==jessePark && !car.Occupied,
                    "El Camino responds more strongly at equal 90 km/h, independent parking persists");
                yield return Park(mesa);Vector3 mesaPark=mesa.Position;
                if(failed){Finish();yield break;}

                // Separate parked QA fixture, not a velocity injection: test the
                // real existing garage frontage and actual collision/dent path.
                cast.SwitchTo(true);
                car.Root.SetPositionAndRotation(new Vector3(7.33f,Street.Height(new Vector3(7.33f,0,-18.7f)),-18.7f),Quaternion.identity);
                Physics.SyncTransforms();yield return Board(car);
                if(failed){Finish();yield break;}
                float closing=0;
                for(float t=0;t<12f && car.Condition==1;t+=Step)
                {InputVector=Vector2.up;yield return null;closing=Mathf.Max(closing,car.Speed);}
                InputVector=Vector2.zero;
                Check(car.Condition<1 && car.DentedParts>0 && closing>3f && mesa.Condition==1 && mesa.Position==mesaPark,
                    "real garage impact dents only El Camino, does not alter parked Mesa");
                if(closing>=Car.BreakawayClosing)Check(car.DetachedParts>0,"qualifying garage impact detaches authored front fitting");
                if(!car.Seated){Finish();yield break;}
                yield return Park(car);
                if(failed){Finish();yield break;}

                // A genuine pair-contact fixture: both are parked first, then
                // the same E/W path drives El Camino into the actual Mesa hull.
                // This distinguishes independent collision state from a
                // duplicate/shared damage counter.
                mesa.Root.SetPositionAndRotation(new Vector3(-2000,Street.Height(new Vector3(-2000,0,-1000)),-1000),Quaternion.identity);
                car.Root.SetPositionAndRotation(new Vector3(-2000,Street.Height(new Vector3(-2000,0,-1013)),-1013),Quaternion.identity);
                Physics.SyncTransforms();yield return Board(car);
                if(failed){Finish();yield break;}
                float mesaBefore=mesa.Condition,jesseBefore=car.Condition;
                for(float t=0;t<12f && mesa.Condition==mesaBefore;t+=Step)
                {InputVector=Vector2.up;yield return null;}
                InputVector=Vector2.zero;
                float mesaAfter=mesa.Condition,jesseAfter=car.Condition;
                Check(mesaAfter<mesaBefore && jesseAfter<jesseBefore && mesa.Slide.Active && car.Slide.Active &&
                    Vector3.Distance(mesa.Position,car.Position)>3.8f,
                    "actual vehicle-to-vehicle hull collision damages both independent cars and transfers momentum");
                yield return Hold(Vector2.zero,3f);
                Check(!mesa.Slide.Active && !car.Slide.Active,"tyre friction settles both cars");
                Check(mesa.Condition==mesaAfter && car.Condition==jesseAfter,"single pair contact does not double-apply damage");
                yield return Park(car);
                if(failed){Finish();yield break;}

                // Use Walter's existing gameplay item and normal reticle path
                // while his selected default car is the Mesa. The other car's
                // actual pane must win the world query, not the hero's car.
                cast.SwitchTo(false);
                var wheelMenu=walker.menu.Wheel;wheelMenu.Begin();wheelMenu.Point(Vector2.one*4f);wheelMenu.End(true);
                var passenger=car.GlassAim(1,0,out var passengerOut);
                passengerOut.y=0;passengerOut.Normalize();
                var station=passenger+passengerOut*2.15f;
                float facing=Mathf.Atan2(-passengerOut.x,-passengerOut.z)*Mathf.Rad2Deg;
                yield return Place(station.x,station.z,facing,Street.Height(station));
                walker.TestAim=true;yield return Hold(Vector2.zero,.6f);
                yield return AimAtVisiblePoint(passenger,"El Camino passenger pane with Walter active");
                if(!centered){Finish();yield break;}
                yield return PlayerFire(car.GlassName(1));
                Check(car.GlassImpacts(1)==1 && mesa.GlassImpacts(1)==0 && walker.Car==mesa,
                    "normal game input reaches actual El Camino glass, not Walter's Mesa");
                walker.TestAim=false;
                if(failed){Finish();yield break;}

                // Model-level contact regression on actual visible geometry:
                // use the same pane/rubber query and state transition as the
                // game's normal surface hits, without a fabricated target.
                Vector3 aim=car.GlassAim(0,0,out var outward);
                var ray=new Ray(aim+outward*1.05f,-outward);
                bool pane=car.TryRaySurface(ray,2f,out var surface) && surface.Pane==0;
                if(!pane){ray=new Ray(aim-outward*1.05f,outward);pane=car.TryRaySurface(ray,2f,out surface)&&surface.Pane==0;}
                Check(pane,"real El Camino windscreen query");
                if(pane)
                {
                    car.StrikeSurface(surface,ray.direction);
                    Check(car.GlassImpacts(0)==1 && car.GlassCracks(0)>0 && mesa.BrokenWindows==0,"authored pane cracks only on El Camino");
                    car.StrikeSurface(surface,ray.direction);
                    Check(car.BrokenWindows==1 && mesa.BrokenWindows==0,"separate authored pane shatters");
                }
                var wheel=Find("JEC_Wheel_FL");bool rubber=false;MesaSurface tyre=default;
                if(wheel)
                    for(int i=0;i<16 && !rubber;i++)
                    {
                        float a=i*Mathf.PI/8;
                        var at=wheel.position+car.Root.up*(.28f*Mathf.Sin(a))+car.Root.forward*(.28f*Mathf.Cos(a));
                        var from=at-car.Root.right*1.6f;
                        rubber=car.TryRaySurface(new Ray(from,car.Root.right),2f,out tyre) && tyre.SurfacePose &&
                            (tyre.SurfacePose.name.EndsWith("_Tire",StringComparison.Ordinal)||tyre.SurfacePose.name.EndsWith("_Tread",StringComparison.Ordinal));
                    }
                Check(rubber,"actual front tyre geometry is first visible surface");
                if(rubber)
                {
                    // The preliminary geometric hit supplies only a QA target;
                    // the physical reticle, ordinary fire input and actual world
                    // routing determine which vehicle receives the game event.
                    var tireStation=tyre.Point-car.Root.right*2.25f;
                    yield return Place(tireStation.x,tireStation.z,car.Heading+90,Street.Height(tireStation));
                    walker.TestAim=true;yield return Hold(Vector2.zero,.6f);
                    yield return AimAtVisiblePoint(tyre.Point,"El Camino front-left tyre with Walter active");
                    if(!centered){Finish();yield break;}
                    string actual=walker.Weapon.ProbeSurface(walker.view.ViewportPointToRay(new Vector3(.5f,.5f)),8);
                    Check(actual!=null && (actual.EndsWith("_Tire",StringComparison.Ordinal)||actual.EndsWith("_Tread",StringComparison.Ordinal)),
                        "ordinary reticle resolves authored rubber before firing");
                    if(failed){Finish();yield break;}
                    yield return PlayerFire(actual);walker.TestAim=false;
                    yield return Hold(Vector2.zero,3.5f);
                    Check((car.PunctureMask&1)!=0 && car.TireDeflation(0)>.99f && mesa.PunctureMask==0,
                        "authored El Camino tyre deflates independently while parked");
                }
                yield return Shot("ElCaminoDamage");
            }
            finally
            {
                InputVector=Vector2.zero;TakeKeys=UseHatch=false;
                walker.TestAim=walker.TestFire=false;walker.TestLook=Vector2.zero;
                mesa.TestKey=car.TestKey=KeyCode.None;
                mesa.TestBrake=car.TestBrake=mesa.TestHorn=car.TestHorn=false;
            }
            Finish();
        }
    }
}
