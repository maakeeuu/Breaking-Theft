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
    // Opt-in exterior-only actual-player audit. Normal F6/input/vehicle paths;
    // camera-only staging is explicitly limited to photographic viewpoints.
    public sealed partial class Probe
    {
        IEnumerator ExteriorPassOnly()
        {
            var args=Environment.GetCommandLineArgs();int output=Array.IndexOf(args,"-exteriorOutput");
            bool a1aSignOnly=Array.IndexOf(args,"-exteriorA1ASignOnly")>=0;
            if(output>=0&&output+1<args.Length){folder=Path.GetFullPath(args[output+1]);Directory.CreateDirectory(folder);}
            var body=GetComponent<CharacterController>();var cam=walker.view;var menu=walker.menu;
            var car=walker.Car;int hp=walker.Health.Hp;bool protagonist=GetComponent<Cast>().IsJesse;var originalCar=car.Position;
            var sites=new[]{"Walter White exterior site","Saul Goodman office site","A1A Car Wash site","Jesse Pinkman house site","Los Pollos Hermanos site"};
            var labels=new[]{"Walter","Saul","A1A","Jesse","LosPollos"};
            var expected=new[]{new Vector2(0,-16.3f),new Vector2(415.12f,336.45f),new Vector2(96.45f,-1781.15f),new Vector2(-10611,-3866.1f),new Vector2(CityBuildings.LosPollosCentre.x,CityBuildings.LosPollosCentre.z-11f)};
            var roots=sites.Select(GameObject.Find).ToArray();
            Check(roots.All(r=>r),"all four authored exterior sites and unchanged Los Pollos exist");
            if(roots.Any(r=>!r)){Application.Quit(1);yield break;}
            Vector3 W(int site,float x,float y,float z)=>roots[site].transform.TransformPoint(new Vector3(x,y,z));
            Vector3 L(int site,Vector3 p)=>roots[site].transform.InverseTransformPoint(p);
            IEnumerator TapDev(KeyCode key){menu.TestPhoneKey=key;yield return null;yield return null;}
            IEnumerator TapCar(KeyCode key){car.TestKey=key;UseHatch=key==KeyCode.E;yield return null;car.TestKey=KeyCode.None;UseHatch=false;}
            bool routeOk=true;
            IEnumerator WalkTo(int site,float x,float z,string label,Action sample=null)
            {
                if(!routeOk)yield break;
                walker.SetOrbit(0,8,2.1f);var target=W(site,x,0,z);Vector2 goal=new Vector2(target.x,target.z);
                float limit=3f+Vector2.Distance(Position,goal)*2.1f;
                for(float t=0;t<limit&&Vector2.Distance(Position,goal)>.115f;t+=Step)
                {var delta=goal-Position;InputVector=delta.normalized*Mathf.Clamp(delta.magnitude*3.1f,.30f,1f);yield return null;sample?.Invoke();}
                yield return Hold(Vector2.zero,.25f);sample?.Invoke();
                routeOk=Vector2.Distance(Position,goal)<.25f&&body.enabled&&body.isGrounded&&walker.Health.Hp==hp;
                Check(routeOk,$"{labels[site]} real visitor {label} local={L(site,transform.position):F3} target=({x:F2},{z:F2}) grounded={body.isGrounded}");
            }
            IEnumerator Route(int site,(float x,float z,string label)[] points,Action sample=null)
            {foreach(var p in points)yield return WalkTo(site,p.x,p.z,p.label,sample);}
            IEnumerator Capture(string label,Vector3 eye,Vector3 aim,float fov)
            {
                bool was=walker.enabled;int layers=cam.cullingMask;float fo=cam.fieldOfView;var pose=new Pose(cam.transform.position,cam.transform.rotation);
                try
                {
                    CapturingHead=true;walker.enabled=false;cam.cullingMask=layers&~(1<<8);
                    cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(aim-eye));cam.fieldOfView=fov;HDCamera.GetOrCreate(cam).Reset();
                    const int width=1920,height=1080;
                    var rt=RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
                    var req=new RenderPipeline.StandardRequest{destination=rt};var prior=RenderTexture.active;Texture2D frame=null;
                    try
                    {
                        bool ok=RenderPipeline.SupportsRenderRequest(cam,req);Check(ok,"HDRP exterior camera supports "+label);if(!ok)yield break;
                        for(int sample=0;sample<6;sample++){yield return null;RenderPipeline.SubmitRenderRequest(cam,req);}
                        RenderTexture.active=rt;frame=new Texture2D(width,height,TextureFormat.RGB24,false);frame.ReadPixels(new Rect(0,0,width,height),0,0);frame.Apply(false);
                        Check(HasPicture(frame),label+" actual rendered frame 1920x1080");File.WriteAllBytes(Path.Combine(folder,label+".png"),frame.EncodeToPNG());
                        Debug.Log($"EXTERIOR CAMERA {label} eye={eye:F3} aim={aim:F3} fov={fov}");
                    }finally{RenderTexture.active=prior;if(frame)Destroy(frame);RenderTexture.ReleaseTemporary(rt);}
                }finally{cam.transform.SetPositionAndRotation(pose.position,pose.rotation);cam.fieldOfView=fo;cam.cullingMask=layers;HDCamera.GetOrCreate(cam).Reset();walker.enabled=was;CapturingHead=false;}
            }
            IEnumerator V(int site,string label,float x,float y,float z,float tx,float ty,float tz,float fov=67)
                =>Capture(labels[site]+"_"+label,W(site,x,y,z),W(site,tx,ty,tz),fov);
            var street=new[]{(0f,1.58f,-25f,3.8f,1.9f,-3.0f),(-4.3f,1.62f,-23f,-2.1f,2.5f,-4.8f),(-41.5f,1.4f,-23.7f,-26f,3f,-8f),(1.3f,1.55f,-13.9f,3.3f,2f,-3.3f)};
            IEnumerator DayViews(int i)
            {
                var v=street[i];yield return V(i,"Street",v.Item1,v.Item2,v.Item3,v.Item4,v.Item5,v.Item6,i==3?58:67);
                if(i==0)
                {
                    yield return V(i,"Front",5,1.60f,-19.8f,5,1.75f,-3.4f);
                    yield return V(i,"Left",-9,1.55f,-13,1.2f,1.65f,-2.8f);
                    yield return V(i,"Right",22.2f,1.55f,-14.5f,8.5f,1.7f,-2.8f);
                    yield return V(i,"Rear",17.5f,1.65f,19.5f,7.2f,1.3f,7.3f);
                    yield return V(i,"Aerial",25,20,19,7,0,1.5f,68);
                    yield return V(i,"FrontGround",-3.3f,.93f,-13.5f,1,1.55f,-6.7f,75);
                    yield return V(i,"CarHeight",8.8f,1.12f,-19.7f,7.2f,1.35f,-5.9f,67);
                    yield return V(i,"PoolRetainingBed",14.6f,1.35f,16.9f,6.8f,1.1f,7.55f,70);
                    yield return V(i,"YardTreeDetail",-3.75f,.95f,-12.5f,-.76f,2.1f,-10.56f,72);
                    yield return V(i,"WoodGateAndSide",-4.1f,1.45f,-7.8f,-4.6f,1.4f,5,70);
                }
                else if(i==1)
                {
                    yield return V(i,"Front",0,1.62f,-21.5f,0,2.65f,-4.7f);
                    yield return V(i,"Left",-24,1.62f,-15,0,2.7f,-3.2f);
                    yield return V(i,"Right",24,1.62f,-14,0,2.7f,-4.1f);
                    yield return V(i,"Rear",18.5f,1.63f,13.4f,0,2.6f,6.1f);
                    yield return V(i,"Aerial",25,24,15,0,0,-3,70);
                    yield return V(i,"ParkingSurface",-12,.84f,-15.0f,-2,0,-10.2f,75);
                    yield return V(i,"CarHeight",3.5f,1.12f,-20.4f,3.5f,1.5f,-5,65);
                    yield return V(i,"NeighborSignRail",-16,1.55f,-11.2f,-12.9f,2.4f,-4.8f,74);
                    yield return V(i,"Median",2.1f,1.15f,-13.9f,-4.0f,.35f,-12f,75);
                }
                else if(i==2)
                {
                    yield return V(i,"Front",-18,1.62f,-24.5f,-3,4.0f,-2);
                    yield return V(i,"Left",-45,1.55f,-2.0f,-20,4.4f,.9f);
                    yield return V(i,"Right",43,1.55f,-3,18,4,0);
                    yield return V(i,"Rear",-36.5f,1.2f,29.3f,-1,4.9f,5);
                    yield return V(i,"Aerial",45,32,28,0,2,0,71);
                    yield return V(i,"ParkingSurface",-30.8f,1.6f,-7.8f,-27,0,-2.1f,75);
                    yield return V(i,"CarHeight",-38.4f,1.12f,1.0f,-17,2,3.3f,67);
                    yield return V(i,"RearShelter",-25.7f,1.6f,16.3f,-25.7f,1,11.8f,70);
                    yield return V(i,"AccessMarkings",32,1.15f,-13.8f,34,0,-8.3f,75);
                }
                else
                {
                    yield return V(i,"Front",1,1.82f,-18.7f,1,3.4f,1,66);
                    yield return V(i,"Left",-14.6f,1.6f,-14,-4.7f,3.3f,-1.7f,60);
                    yield return V(i,"Right",20.8f,1.85f,-15,4,3,1,68);
                    yield return V(i,"Rear",9.6f,2.45f,14.2f,-1.8f,3.5f,8.6f,72);
                    yield return V(i,"Aerial",22.7f,17.4f,16.3f,2,2.8f,1.9f,70);
                    yield return V(i,"ReversePorch",-4.87f,1.90f,-2,1,1.40f,-11.2f,65);
                    yield return V(i,"CarHeight",13.58f,1.12f,-15.4f,13.58f,1.55f,-3.0f,67);
                    yield return V(i,"CurbTree",-5.4f,.85f,-12.7f,-2.85f,1.8f,-10.65f,72);
                    yield return V(i,"CourtyardGate",9.8f,1.5f,-6.2f,9.8f,1.75f,-3.58f,67);
                    yield return V(i,"CourtyardReverse",10.2f,1.55f,-1.5f,9.8f,1.65f,-3.58f,72);
                }
            }
            IEnumerator WarmPerformance(int i)
            {
                yield return Hold(Vector2.zero,2f);var ms=new List<float>();float elapsed=0;
                // No changes to the user's graphics preset, upscaler, AA, render scale, vSync or target frame rate.
                while(elapsed<4f||ms.Count<30){yield return null;float delta=Time.unscaledDeltaTime;if(delta<=0)continue;ms.Add(delta*1000);elapsed+=delta;if(ms.Count>=1500)break;}
                ms.Sort();if(ms.Count>0)Debug.Log($"EXTERIOR PERF {labels[i]} n={ms.Count} mean={ms.Average():F2}ms median={ms[ms.Count/2]:F2}ms p95={ms[Mathf.Clamp(Mathf.CeilToInt(ms.Count*.95f)-1,0,ms.Count-1)]:F2}ms renderer={SystemInfo.graphicsDeviceName} {Screen.width}x{Screen.height}.");
            }
            bool Live(Collider c)=>c&&c.enabled&&c.gameObject.activeInHierarchy;
            bool RayOwn(Collider c,Vector3 p,Vector3 normal,int mask)=>Physics.Raycast(p+normal*.075f,-normal,out var hit,.15f,mask,QueryTriggerInteraction.Ignore)&&hit.collider==c;
            void CheckPanes(int site)
            {
                if(site==1||site==2)
                {
                    var panes=roots[site].GetComponentsInChildren<SaulOfficePane>();int wanted=site==1?39:160;
                    bool ok=panes.Length==wanted&&panes.All(p=>p&&!p.IsBroken&&Live(p.Query)&&Live(p.Movement)&&p.Glass&&p.Glass.enabled)&&panes.Select(p=>p.Query).Distinct().Count()==wanted&&panes.Select(p=>p.Movement).Distinct().Count()==wanted;
                    Check(ok,labels[site]+" retains all "+wanted+" independent intact pane bindings");
                    if(!ok)return;int exact=0;
                    foreach(var p in panes){var size=p.Query.size;var axis=size.x<=size.y&&size.x<=size.z?Vector3.right:size.y<=size.z?Vector3.up:Vector3.forward;var n=p.Query.transform.TransformDirection(axis);var c=p.Query.transform.TransformPoint(p.Query.center);
                        if(RayOwn(p.Query,c,n,1<<Revolver.TargetLayer)&&RayOwn(p.Query,c,-n,1<<Revolver.TargetLayer)&&RayOwn(p.Movement,c,n,1)&&RayOwn(p.Movement,c,-n,1))exact++;}
                    Check(exact==wanted,$"{labels[site]} {exact}/{wanted} own both movement and query faces with new environment");
                }
                if(site==3)
                {
                    var panes=roots[site].GetComponentsInChildren<JesseHousePane>();int exact=0;
                    foreach(var p in panes)if(p&&!p.IsBroken&&Live(p.Query)&&Live(p.Movement)&&p.Glass&&p.Glass.enabled&&
                        RayOwn(p.Query,p.AimPoint,p.Normal,1<<Revolver.TargetLayer)&&RayOwn(p.Query,p.AimPoint,-p.Normal,1<<Revolver.TargetLayer)&&RayOwn(p.Movement,p.AimPoint,p.Normal,1)&&RayOwn(p.Movement,p.AimPoint,-p.Normal,1))exact++;
                    Check(panes.Length==169&&exact==169&&panes.Select(p=>p.Query).Distinct().Count()==169,"Jesse all 169 independent exact both-sided physical/query panes preserved");
                    Check(roots[site].GetComponentsInChildren<SaulOfficeDoor>().Length==22&&roots[site].GetComponentsInChildren<JesseGarageDoor>().Length==2,"Jesse existing 22 hinged doors and two garage gates preserved");
                }
            }
            IEnumerator Visitor(int i)
            {
                routeOk=true;
                if(i==0)
                {
                    float front=0,garage=0,slider=0;
                    void sample(){front=Mathf.Max(front,Mathf.Abs(walker.Doors.FrontAngle));garage=Mathf.Max(garage,Mathf.Abs(walker.Doors.GarageAngle));slider=Mathf.Max(slider,walker.Doors.Slide);}
                    yield return Route(i,new[]{(-3.48f,-16.3f,"sidewalk"),(-3.48f,-8.6f,"side approach"),(-4.42f,-8.6f,"west passage"),(-4.42f,10.56f,"side yard to rear"),(2.83f,10.56f,"pool west deck"),(2.90f,9.21f,"deck corner"),(15.87f,9.21f,"pool south deck"),(15.87f,15.78f,"rear yard"),(15.87f,9.21f,"rear return"),(2.90f,9.21f,"pool corner return"),(2.83f,10.56f,"west deck return"),(.87f,9.85f,"terrace approach"),(.87f,7.92f,"terrace"),(.87f,5.73f,"patio slider"),(1.56f,5.63f,"inside patio")},sample);
                    Check(routeOk&&!walker.Pool.Wet&&slider>1.0f,"Walter real deck/old pool boundary and patio slider remain usable");
                    yield return Route(i,new[]{(1.81f,3.54f,"dining access"),(4.56f,3.68f,"dining step"),(4.56f,1.84f,"hall access"),(4.56f,-1.34f,"garage approach"),(6.88f,-1.34f,"garage passage"),(6.88f,-4.65f,"garage inside"),(6.88f,-1.34f,"garage exit"),(4.56f,-1.34f,"garage return"),(4.56f,1.84f,"hall return"),(1.81f,1.84f,"front approach"),(1.81f,-3.45f,"front door out"),(3.83f,-3.45f,"porch"),(4.02f,-9.6f,"driveway access"),(9.23f,-16.3f,"public sidewalk exit")},sample);
                    Check(routeOk&&front>50&&garage>50,"Walter existing front and garage hinge real passage remains operational");
                }
                else if(i==1)
                {
                    var entry=roots[i].GetComponentsInChildren<SaulOfficeDoor>().SingleOrDefault(d=>d.DoorId=="SAUL_ENTRY");float peak=0;
                    yield return Route(i,new[]{(-4.88f,-4.0f,"front ramp to door"),(-4.0f,-3.55f,"actual entry"),(-4.88f,-7.55f,"exit to ramp"),(-4.88f,-11.8f,"parking approach"),(-4.88f,-14.5f,"leave frontage")},()=>{if(entry)peak=Mathf.Max(peak,Mathf.Abs(entry.Angle));});
                    Check(routeOk&&entry&&peak>55,"Saul front door remains operable from revised curb/parking approach");
                }
                else if(i==2)
                {
                    var entry=roots[i].GetComponentsInChildren<SaulOfficeDoor>().SingleOrDefault(d=>d.DoorId=="A1A_PUBLIC_ENTRY");float peak=0;
                    yield return Route(i,new[]{(-21.65f,-6.05f,"customer entrance"),(-21.65f,-3.7f,"actual public door entry"),(-21.65f,-12f,"forecourt exit")},()=>{if(entry)peak=Mathf.Max(peak,Mathf.Abs(entry.Angle));});
                    Check(routeOk&&entry&&peak>55,"A1A actual public entry remains accessible from revised exterior");
                }
                else if(i==3)
                {
                    var front=roots[i].GetComponentsInChildren<SaulOfficeDoor>().SingleOrDefault(d=>d.DoorId=="JESSE_FRONT");
                    var gate=roots[i].GetComponentsInChildren<SaulOfficeDoor>().SingleOrDefault(d=>d.DoorId=="JESSE_YARDGATE");float frontPeak=0,gatePeak=0;
                    void sample(){if(front)frontPeak=Mathf.Max(frontPeak,Mathf.Abs(front.Angle));if(gate)gatePeak=Mathf.Max(gatePeak,Mathf.Abs(gate.Angle));}
                    yield return Route(i,new[]{(-8f,-7.0f,"front lawn path"),(-5.1f,-6.8f,"curved path"),(-4.87f,-3.75f,"porch step approach"),(-4.87f,-2.72f,"porch"),(-4.87f,.55f,"front door entry"),(-4.87f,-3.75f,"front door return"),(-3f,-6.5f,"garden path"),(3f,-7f,"front garden"),(9.83f,-10.65f,"gate approach sidewalk"),(9.80f,-6f,"gate walkway"),(9.80f,-4.5f,"gate approach"),(9.80f,-2.5f,"actual open gate crossed"),(10.15f,-1f,"courtyard"),(10.77f,3.30f,"courtyard paving"),(10.56f,5.9f,"rear access"),(10.77f,3.30f,"rear return"),(10.15f,-1f,"yard return"),(9.80f,-2.5f,"gate reverse approach"),(9.80f,-4.5f,"gate reverse crossing"),(9.80f,-6f,"leave site")},sample);
                    Check(routeOk&&front&&gate&&frontPeak>55&&gatePeak>55,"Jesse real porch/front door and revised courtyard pedestrian gate remain operational");
                }
            }
            for(int i=0;i<sites.Length;i++)
            {
                if(a1aSignOnly&&i!=2)continue;
                yield return TapDev(KeyCode.F6);Check(menu.DevelopmentTeleportOpen,"F6 open for exterior "+labels[i]);
                for(int n=0;n<i;n++)yield return TapDev(KeyCode.DownArrow);
                yield return TapDev(KeyCode.Return);yield return Hold(Vector2.zero,.65f);
                bool landed=!menu.DevelopmentTeleportOpen&&!menu.Paused&&Vector2.Distance(Position,expected[i])<.20f&&body.enabled&&body.isGrounded&&
                    walker.Health.Hp==hp&&GetComponent<Cast>().IsJesse==protagonist&&Vector3.Distance(car.Position,originalCar)<.05f;
                Check(landed,$"F6 actual safe exterior landing {labels[i]} pos={Position}, y={transform.position.y:F3}");
                if(menu.DevelopmentTeleportOpen)yield return TapDev(KeyCode.Escape);
                if(i==4||!landed)continue;
                if(i==0){var w=roots[0].GetComponent<WalterExteriorSite>();Check(w&&w.ReplacedRenderers==6&&w.ReplacedColliders==11,"Walter only six audited old whole render/query rows and five exact obsolete movement boxes replaced");}
                Physics.SyncTransforms();CheckPanes(i);
                var date=menu.Clock.Now.Date;menu.Clock.SkipTo(date.AddHours(14));yield return Hold(Vector2.zero,2f);
                yield return WarmPerformance(i);yield return DayViews(i);yield return Visitor(i);
                if(a1aSignOnly)
                {
                    // The period sign has one printed face toward the approach and a metal reverse.
                    yield return V(i,"OneWayApproach",-36.05f,2.50f,-20.55f,-36.05f,2.55f,-17.95f,43);
                    yield return V(i,"OneWayReverse",-36.05f,2.50f,-15.35f,-36.05f,2.55f,-17.95f,43);
                }
                var v=street[i];menu.Clock.SkipTo(date.AddHours(18.5));yield return Hold(Vector2.zero,3f);
                yield return V(i,"Evening",v.Item1,v.Item2,v.Item3,v.Item4,v.Item5,v.Item6);
                menu.Clock.SkipTo(date.AddDays(1).AddHours(1));yield return Hold(Vector2.zero,4.5f);
                yield return V(i,"Night",v.Item1,v.Item2,v.Item3,v.Item4,v.Item5,v.Item6);
                menu.Clock.SkipTo(date.AddDays(1).AddHours(14));yield return Hold(Vector2.zero,1f);
            }
            if(a1aSignOnly)
            {
                Debug.Log($"EXTERIOR A1A SIGN ONLY complete. Passed = {!failed}; evidence={folder}");Application.Quit(failed?1:0);yield break;
            }
            // Vehicle test on actual Walter driveway, then the actual straight
            // Saul road-to-stall lane. A1A tunnel and Jesse twin garage gate
            // motion use their existing dedicated local actual-player probes.
            var mesa=GameObject.Find("Cernado Mesa");
            Check(mesa&&!car.Occupied&&Mathf.Abs(car.Speed)<.05f,"unchanged parked Mesa available for exterior drive checks");
            if(mesa&&!car.Occupied&&Mathf.Abs(car.Speed)<.05f)
            {
                if(!walker.Keys.Owned){yield return Place(-.41f,-1.23f,0);TakeKeys=true;yield return null;TakeKeys=false;yield return Hold(Vector2.zero,1f);}
                Check(walker.Keys.Owned,"normal key pickup before exterior driving");
                if(walker.Keys.Owned)
                {
                    walker.Keys.Pocket();
                    IEnumerator DriveDistance(float distance,bool reverse,string label)
                    {
                        Vector3 start=car.Position,axis=Quaternion.Euler(0,car.Heading,0)*Vector3.forward;float condition=car.Condition;int dents=car.DentedParts;
                        int sign=reverse?-1:1;float drift=0;car.TestBrake=false;
                        for(float t=0;t<30&&sign*Vector3.Dot(car.Position-start,axis)<distance&&car.Seated&&car.Condition==condition;t+=Step)
                        {float v=sign*car.Speed;InputVector=new Vector2(0,sign*Mathf.Clamp01((2.3f-v)*.55f+.16f));yield return null;drift=Mathf.Max(drift,Mathf.Abs(Vector3.Dot(car.Position-start,Vector3.Cross(Vector3.up,axis))));if(drift>.65f)break;}
                        InputVector=Vector2.zero;car.TestBrake=true;yield return Hold(Vector2.zero,1.8f);
                        float traveled=sign*Vector3.Dot(car.Position-start,axis);
                        Check(traveled>=distance-.25f&&traveled<distance+1.6f&&drift<.65f&&Mathf.Abs(car.Speed)<.08f&&car.Condition==condition&&car.DentedParts==dents&&walker.Health.Hp==hp,
                            $"{label}: actual Mesa travel={traveled:F2}m drift={drift:F3} condition={car.Condition:F3} stopped={Mathf.Abs(car.Speed)<.08f}");
                    }
                    try
                    {
                        yield return Place(8.92f,-12.67f,-90);yield return TapCar(KeyCode.E);yield return Hold(Vector2.zero,3.2f);
                        Check(car.Seated&&car.Running&&!body.enabled,"actual Walter driveway boarding and ignition");
                        if(car.Seated&&car.Running)
                        {
                            yield return DriveDistance(9f,false,"Walter driveway to public road");
                            Check(car.Position.z<-20.0f,"actual Walter front road reached without contact");
                            yield return DriveDistance(6.7f,true,"Walter reverse from road to driveway");
                            Check(car.Position.z>-17f,"Walter driveway return above public curb");
                            yield return V(0,"MesaDriveway",10.5f,1.55f,-18.9f,car.Position.x,.9f,car.Position.z,63);
                            yield return TapCar(KeyCode.E);yield return Hold(Vector2.zero,2f);
                            Check(!car.Occupied&&body.enabled&&body.isGrounded,"ordinary parked exit on Walter plot");
                        }
                        if(!car.Occupied&&Mathf.Abs(car.Speed)<.08f)
                        {
                            // One test setup on the confirmed Saul road. No pose writes once boarded.
                            var staging=W(1,3.5f,0,-24);staging.y=Street.Height(staging);
                            Check(RoadNetwork.TryHeight(staging,out _),"Saul car staged on unchanged real frontage road");
                            mesa.transform.SetPositionAndRotation(staging,Quaternion.identity);Physics.SyncTransforms();
                            var landing=mesa.transform.TransformPoint(new Vector3(-1.59f,0,.24f));landing.y=Street.Height(landing);
                            yield return Place(landing.x,landing.z,0,landing.y);yield return TapCar(KeyCode.E);yield return Hold(Vector2.zero,3.2f);
                            Check(car.Seated&&car.Running&&!body.enabled,"actual Saul frontage boarding");
                            if(car.Seated&&car.Running)
                            {
                                yield return DriveDistance(12.1f,false,"Saul actual road to parking stall");
                                var local=L(1,car.Position);Check(local.z>-12.5f&&local.z<-10.5f,"Saul revised parking stall reached");
                                yield return V(1,"MesaParking",7,1.4f,-14.7f,local.x,.85f,local.z,66);
                                yield return DriveDistance(10.3f,true,"Saul actual reverse parking exit");
                                Check(L(1,car.Position).z<-21f,"Saul parking exit reaches unchanged road");
                                yield return TapCar(KeyCode.E);yield return Hold(Vector2.zero,2f);Check(!car.Occupied&&body.enabled&&body.isGrounded,"ordinary parked exit at Saul");
                            }
                        }
                    }finally{InputVector=Vector2.zero;TakeKeys=UseHatch=car.TestBrake=false;car.TestKey=KeyCode.None;}
                }
            }
            Debug.Log($"EXTERIOR PASS complete. Passed = {!failed}; evidence={folder}");Application.Quit(failed?1:0);
        }
    }
}
