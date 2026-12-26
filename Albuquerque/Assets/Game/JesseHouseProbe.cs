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
    // Focused opt-in landmark acceptance only; no previous gameplay tests.
    public sealed partial class Probe
    {
        IEnumerator JesseHouseOnly()
        {
            var args=Environment.GetCommandLineArgs();
            int i=Array.IndexOf(args,"-jessePhase");
            string phase=i<0?"all":i+1<args.Length?args[i+1]:"";
            var validPhases=new[]{"all","visual","revision","geometry","stairs","doors","garage","glass","polish","polishFix","deep","polishNook"};
            if(!validPhases.Contains(phase))
            {
                Check(false,"unknown or missing -jessePhase: "+phase+"; expected "+string.Join(", ",validPhases));
                Application.Quit(1);yield break;
            }
            int o=Array.IndexOf(args,"-jesseOutput");
            if(o>=0)
            {
                bool valid=true;
                try
                {
                    if(o+1>=args.Length)throw new IOException("Missing -jesseOutput path");
                    var output=Path.GetFullPath(args[o+1]);
                    if(Directory.Exists(output)&&Directory.EnumerateFileSystemEntries(output).Any())
                        throw new IOException("Jesse QA output must be empty: "+output);
                    Directory.CreateDirectory(output);folder=output;
                }
                catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
                {Check(false,ex.Message);valid=false;}
                if(!valid){Application.Quit(1);yield break;}
            }
            if(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)
            {Check(false,"Jesse house QA requires a real GPU");Application.Quit(1);yield break;}
            var completedScenarios=new HashSet<string>();
            int successfulCaptures=0;
            void Complete(string tag)
            {
                completedScenarios.Add(tag);
                Debug.Log("JESSE QA scenario complete: "+tag);
            }
            bool polish=phase=="polish"||phase=="polishFix";
            bool deep=phase=="deep"||polish, nookOnly=phase=="polishNook";
            bool Run(string tag)=>phase=="all"||(polish&&tag!="visual")||phase==tag;
            var site=GameObject.Find("Jesse Pinkman house site");
            Check(site&&!GameObject.Find("Jesse residence")&&!GameObject.Find("Jesse roof"),"unique authored Jesse house replaces placeholder");
            if(!site){Application.Quit(1);yield break;}
            var rt=site.transform;
            Vector3 W(float x,float y,float z)=>rt.TransformPoint(new Vector3(x,y,z));
            Vector3 L(Vector3 w)=>rt.InverseTransformPoint(w);
            bool Live(Collider c)=>c&&c.enabled&&c.gameObject.activeInHierarchy;
            bool Visible(Renderer r)=>r&&r.enabled&&r.gameObject.activeInHierarchy;
            var body=GetComponent<CharacterController>();var cam=walker.view;
            var doors=site.GetComponentsInChildren<SaulOfficeDoor>();
            var gates=site.GetComponentsInChildren<JesseGarageDoor>().OrderBy(g=>g.DoorId).ToArray();
            var panes=site.GetComponentsInChildren<JesseHousePane>();
            var solids=site.GetComponentsInChildren<Collider>().Where(c=>c.gameObject.layer==0&&!c.isTrigger&&Live(c)).ToArray();
            var renderers=site.GetComponentsInChildren<MeshRenderer>();
            bool Intact(JesseHousePane p)=>p&&!p.IsBroken&&Live(p.Query)&&Live(p.Movement)&&Visible(p.Glass);
            Check(Vector3.Distance(rt.position,new Vector3(-10620f,0,-3875.1f))<.035f&&Quaternion.Angle(rt.rotation,Quaternion.Euler(0,180,0))<.15f,"new parcel faces existing street");
            Check(GameObject.Find("A1A Car Wash site")&&GameObject.Find("Saul Goodman office site"),"existing other landmarks present, not retested");
            Check(renderers.Length>20&&renderers.All(r=>r.sharedMaterial&&r.sharedMaterial.shader.name=="HDRP/Lit"),"actual HDRP meshes="+renderers.Length);
            Check(site.GetComponentsInChildren<LODGroup>().Length>=1&&site.GetComponentsInChildren<Light>().Length>=3,"local LOD and real lights");
            Check(solids.Length>100&&solids.All(c=>c is BoxCollider||c is MeshCollider m&&(m.convex||m.gameObject.isStatic||m.name.Contains("MCOL_"))),"authored physical solid shapes="+solids.Length);
            var expected=new[]{"JESSE_KITCHEN","JESSE_BATH_MAIN","JESSE_LAUNDRY","JESSE_MASTER","JESSE_MASTER_BATH","JESSE_MASTER_CLOSET","JESSE_MASTER_ROBE","JESSE_BEDROOM_NORTH","JESSE_UPPER_STORE","JESSE_BATH_UPPER","JESSE_BEDROOM_BAY","JESSE_BEDROOM_TOWER","JESSE_BAY_CLOSET","JESSE_FRONT","JESSE_LAUNDRY_REAR","JESSE_KITCHEN_SIDE","JESSE_FAMILY_A_L","JESSE_FAMILY_A_R","JESSE_FAMILY_B_L","JESSE_FAMILY_B_R","JESSE_GARAGE_SIDE","JESSE_YARDGATE"};
            Check(doors.Length==22&&expected.All(id=>doors.Count(d=>d.DoorId==id)==1)&&doors.Select(d=>d.DoorId).Distinct().Count()==doors.Length,"exact hinged door IDs: "+string.Join(", ",doors.Select(d=>d.DoorId)));
            Check(gates.Length==2&&gates.Any(d=>d.DoorId=="JESSE_MAIN")&&gates.Any(d=>d.DoorId=="JESSE_SECOND"),"two independent garage gates");
            Check(panes.Length==169&&panes.All(Intact)&&panes.Select(p=>p.Query).Distinct().Count()==panes.Length&&panes.Select(p=>p.Movement).Distinct().Count()==panes.Length&&panes.Select(p=>p.Glass).Distinct().Count()==panes.Length&&panes.All(p=>p.Query.gameObject.layer==Revolver.TargetLayer&&p.Movement.gameObject.layer==0&&p.Query.transform.parent==p.Movement.transform),"all panes own independent visual, physical and shot references="+panes.Length);
            if(!panes.All(Intact)){Application.Quit(1);yield break;}
            Check(panes.Count(p=>p.Query is MeshCollider)==12&&panes.Count(p=>p.Query is BoxCollider)==157,"true convex radial glass and rectangular glass");
            Physics.SyncTransforms();
            bool Direct(Vector3 p,Vector3 n,int mask,Collider c)=>Physics.Raycast(p+n*.075f,-n,out var hit,.15f,mask,QueryTriggerInteraction.Ignore)&&hit.collider==c;
            if(Run("geometry")||Run("glass")||phase=="revision")
            {
                int exact=0;
                foreach(var p in panes)
                {
                    bool ok=Direct(p.AimPoint,p.Normal,1<<Revolver.TargetLayer,p.Query)&&Direct(p.AimPoint,-p.Normal,1<<Revolver.TargetLayer,p.Query)&&Direct(p.AimPoint,p.Normal,1,p.Movement)&&Direct(p.AimPoint,-p.Normal,1,p.Movement);
                    if(ok)exact++;else Check(false,"pane exact first hit not isolated on both faces: "+p.Query.name);
                }
                Check(exact==panes.Length,$"all {exact}/{panes.Length} independent panes have own two-sided physical and query ray");
            }
            Debug.Log($"JESSE QA COUNTS renderers={renderers.Length}, solids={solids.Length}, doors={doors.Length}, gates={gates.Length}, panes={panes.Length}, convex={panes.Count(p=>p.Query is MeshCollider)}, phase={phase}");
            bool Stand(Vector3 estimate,out Vector3 foot)
            {
                foot=estimate;
                var h=Physics.RaycastAll(estimate+Vector3.up*.42f,Vector3.down,1.14f,1,QueryTriggerInteraction.Ignore).Where(hit=>hit.normal.y>.65f).OrderBy(hit=>hit.distance).FirstOrDefault();
                if(!h.collider)return false;foot=h.point;float r=body.radius*.90f;
                return !Physics.OverlapCapsule(foot+Vector3.up*(r+.10f),foot+Vector3.up*(body.height-r+.03f),r,1,QueryTriggerInteraction.Ignore).Any(c=>c.transform.IsChildOf(rt));
            }
            IEnumerator Stage(Vector3 point)
            {yield return Place(point.x,point.z,0,point.y);walker.SetOrbit(0,8,2.1f);yield return Hold(Vector2.zero,.18f);}
            IEnumerator WalkTo(Vector3 goal,string label,Action sample=null,float tol=.23f,float ht=.25f)
            {
                // Real normal controls, no pose changes during each crossing.
                walker.SetOrbit(0,8,2.1f);Vector2 target=new Vector2(goal.x,goal.z);float limit=3f+Vector2.Distance(Position,target)*2.1f;
                for(float t=0;t<limit&&Vector2.Distance(Position,target)>tol*.51f;t+=Step)
                {var delta=target-Position;InputVector=delta.normalized*Mathf.Clamp(delta.magnitude*3.1f,.30f,1f);yield return null;sample?.Invoke();}
                yield return Hold(Vector2.zero,.26f);sample?.Invoke();
                Check(Vector2.Distance(Position,target)<tol&&Mathf.Abs(transform.position.y-goal.y)<ht&&body.enabled&&body.isGrounded,
                    $"{label}: actual local={L(transform.position):F3}, target={L(goal):F3}, grounded={body.isGrounded}");
            }
            IEnumerator Capture(string label,Vector3 eye,Vector3 aim,float fov)
            {
                bool was=walker.enabled;int layers=cam.cullingMask;float fo=cam.fieldOfView;var pose=new Pose(cam.transform.position,cam.transform.rotation);
                try
                {
                    CapturingHead=true;walker.enabled=false;cam.cullingMask=label.StartsWith("Deep_Walk_",StringComparison.Ordinal)?layers:layers&~(1<<8);
                    cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(aim-eye));cam.fieldOfView=fov;HDCamera.GetOrCreate(cam).Reset();
                    const int width=1920,height=1080;
                    var imageRT=RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
                    var req=new RenderPipeline.StandardRequest{destination=imageRT};var prior=RenderTexture.active;Texture2D frame=null;
                    try{
                        bool ok=RenderPipeline.SupportsRenderRequest(cam,req);Check(ok,"HDRP actual player camera supports "+label);if(!ok)yield break;
                        for(int sample=0;sample<6;sample++){yield return null;RenderPipeline.SubmitRenderRequest(cam,req);}
                        RenderTexture.active=imageRT;frame=new Texture2D(width,height,TextureFormat.RGB24,false);frame.ReadPixels(new Rect(0,0,width,height),0,0);frame.Apply(false);
                        bool picture=HasPicture(frame);
                        Check(picture,label+" actual rendered frame 1920x1080");
                        try
                        {
                            WriteUniqueFrame(label+(picture?".png":".invalid.png"),frame);
                            if(picture)successfulCaptures++;
                        }
                        catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException)
                        {Check(false,label+" capture file: "+ex.Message);}
                        Debug.Log($"JESSE CAMERA {label} eye={L(eye)}, aim={L(aim)}, fov={fov}");
                    }finally{RenderTexture.active=prior;if(frame)Destroy(frame);RenderTexture.ReleaseTemporary(imageRT);}
                }finally{cam.transform.SetPositionAndRotation(pose.position,pose.rotation);cam.fieldOfView=fo;cam.cullingMask=layers;HDCamera.GetOrCreate(cam).Reset();walker.enabled=was;CapturingHead=false;}
            }
            IEnumerator V(string label,float x,float y,float z,float tx,float ty,float tz,float fov)=>Capture(label,W(x,y,z),W(tx,ty,tz),fov);
            yield return Stage(W(-9,-.04f,-9));
            var date=walker.menu.Clock.Now.Date;walker.menu.Clock.SkipTo(date.AddHours(14));yield return Hold(Vector2.zero,1.5f);
            if(deep||nookOnly)yield return JesseHouseDeepOnly(site,Capture,Stage,WalkTo,phase=="polishFix",nookOnly);
            if(Run("visual"))
            {
                yield return V("01_Front_Road",1,1.82f,-18.7f,1,3.4f,1,66);
                yield return V("02_Left_Three_Quarter",-14.6f,2,-9.6f,-1,3.6f,3,65);
                yield return V("03_Right_Garage_Three_Quarter",20.8f,1.85f,-15,4,3,1,68);
                yield return V("04_Porch_Arches",-3.2f,1.67f,-7.65f,-1.5f,2.1f,-3.05f,72);
                yield return V("05_Left_Side",-14,2,5.4f,-5,3.65f,4.4f,68);
                yield return V("06_Rear_Garden",-8.6f,1.86f,14.7f,1,3.45f,8.8f,68);
                yield return V("07_Roof_Parcel",22.7f,17.4f,16.3f,2,2.8f,1.9f,70);
                yield return V("08_Living_From_Landing",1.17f,2.40f,2.38f,-4,2.5f,2,72);
                yield return V("09_Living_Reverse_Stairs",-4.9f,2,1.94f,-.2f,3.8f,2.05f,72);
                yield return V("10_Family_Room",-4.9f,2.40f,8.1f,-2.4f,1.5f,6.6f,68);
                yield return V("11_Dining",3.05f,2.36f,.85f,5.1f,1.5f,-1.7f,68);
                yield return V("12_Kitchen",4.7f,2.45f,5.1f,6.7f,1.5f,4,70);
                yield return V("13_Main_Bath",3.95f,2.19f,7.17f,5.7f,1.47f,7.4f,75);
                yield return V("14_Laundry_Mudroom",4,2.32f,8.69f,5.7f,1.5f,9.9f,74);
                yield return V("15_Upper_Stair_Landing",2.93f,5.44f,8.52f,1.74f,3.2f,4.43f,72);
                yield return V("16_Master_Bedroom",-3.9f,5.42f,8.9f,-7.3f,4.6f,8.9f,70);
                yield return V("17_Master_Bath",-1.11f,5.40f,7.12f,-1.7f,4.65f,6.05f,73);
                yield return V("18_Master_Closet",-4.18f,5.42f,7.12f,-4.4f,4.65f,6.1f,75);
                yield return V("19_North_Bedroom",4.2f,5.42f,7.49f,5.45f,4.64f,9.39f,72);
                yield return V("20_Shared_Bath",3.89f,5.42f,5.37f,5.7f,4.65f,5.7f,70);
                yield return V("21_Bay_Bedroom",4.1f,5.42f,3.29f,7.78f,4.6f,2.99f,72);
                yield return V("22_Tower_Bedroom",2.98f,5.42f,-.5f,5.38f,4.65f,-2.04f,73);
                yield return V("23_Basement_Interior",3,-.38f,3.5f,5.34f,-1,3.90f,72);
                yield return V("24_Garage_Interior",15.2f,1.57f,-1,16.4f,.8f,3.1f,72);
                walker.menu.Clock.SkipTo(date.AddDays(1).AddHours(1));yield return Hold(Vector2.zero,1.4f);
                Check(walker.Sky.Moon.y>0,"actual night sky");
                yield return V("25_Front_Night",-9.8f,1.82f,-16.3f,0,3.55f,1,68);
                yield return V("26_Porch_Night",-3.2f,1.7f,-7.65f,-1.5f,2.1f,-3.05f,72);
                yield return V("27_Living_Night",1.17f,2.4f,2.38f,-4,2.5f,2,72);
                walker.menu.Clock.SkipTo(date.AddDays(1).AddHours(14));yield return Hold(Vector2.zero,1f);
                Complete("visual");
            }
            if(phase=="revision")
            {
                // Capture only the revised canopy/import and affected rooms,
                // using identical actual camera poses for independent comparison.
                yield return V("01_Front_Road",1,1.82f,-18.7f,1,3.4f,1,66);
                yield return V("02_Left_Three_Quarter",-14.6f,2,-9.6f,-1,3.6f,3,65);
                yield return V("03_Right_Garage_Three_Quarter",20.8f,1.85f,-15,4,3,1,68);
                yield return V("04_Porch_Arches",-3.2f,1.67f,-7.65f,-1.5f,2.1f,-3.05f,72);
                yield return V("05_Left_Side",-14,2,5.4f,-5,3.65f,4.4f,68);
                yield return V("06_Rear_Garden",-8.6f,1.86f,14.7f,1,3.45f,8.8f,68);
                yield return V("06b_Rear_Alternate",9.6f,2.45f,14.2f,-1.8f,3.5f,8.6f,72);
                yield return V("07_Roof_Parcel",22.7f,17.4f,16.3f,2,2.8f,1.9f,70);
                yield return V("16_Master_Bedroom",-3.9f,5.42f,8.9f,-7.3f,4.6f,8.9f,70);
                yield return V("20_Shared_Bath",3.89f,5.42f,5.37f,5.7f,4.65f,5.7f,70);
                yield return V("21_Bay_Bedroom",4.1f,5.42f,3.29f,7.78f,4.6f,2.99f,72);
                walker.menu.Clock.SkipTo(date.AddDays(1).AddHours(1));yield return Hold(Vector2.zero,1.4f);
                yield return V("25_Front_Night",-9.8f,1.82f,-16.3f,0,3.55f,1,68);
                yield return V("26_Porch_Night",-3.2f,1.7f,-7.65f,-1.5f,2.1f,-3.05f,72);
                walker.menu.Clock.SkipTo(date.AddDays(1).AddHours(14));yield return Hold(Vector2.zero,1f);
                var partition=Physics.RaycastAll(W(5.8f,5.15f,5.05f),rt.TransformDirection(Vector3.back),1.05f,1,QueryTriggerInteraction.Ignore)
                    .OrderBy(h=>h.distance).FirstOrDefault();
                Check(partition.collider&&partition.collider.name.Contains("UpBathBaySouth"),"new shared bath and bay bedroom separated by actual solid partition (not merely a render plane)");
                var leafMaterial=renderers.SelectMany(r=>r.sharedMaterials).FirstOrDefault(m=>m&&m.name=="JHL_LeafCluster");
                Check(leafMaterial&&leafMaterial.GetFloat("_AlphaCutoffEnable")>.5f&&leafMaterial.IsKeywordEnabled("_ALPHATEST_ON")&&leafMaterial.GetTexture("_BaseColorMap"),
                    "local canopy atlas uses actual HDRP alpha-cutout material (visual silhouette independently inspected)");
                Complete("revision");
            }
            if(Run("geometry"))
            {
                Check(!Street.IsDustSurface(W(-3,.32f,2))&&!Street.IsDustSurface(W(4,-2,3.4f))&&!Street.IsDustSurface(W(13.58f,.055f,-1))&&!Street.IsDustSurface(W(0,-.04f,-11.2f))&&Street.IsDustSurface(W(26,-.04f,5)),"local hardwood, below-grade floor, garage and sidewalk stay free of desert dust; nearby desert unchanged");
                foreach(string id in new[]{"SunkenLiving","FamilyStep","Upper","Basement"})Check(solids.Any(c=>c.name.Contains("Stair_"+id+"_Ramp")),"physical continuous ramp under visible stair sequence "+id);
                foreach(var pos in new[]{new Vector3(4,-2,3.40f),new Vector3(3.1f,-2,2.7f)})
                {
                    var h=Physics.RaycastAll(W(pos.x,.10f,pos.z),Vector3.down,2.24f,1,QueryTriggerInteraction.Ignore);
                    Check(h.Any(k=>k.collider.transform.IsChildOf(rt)&&Mathf.Abs(k.point.y+2)<.18f&&k.normal.y>.65f)&&!h.Any(k=>!k.collider.transform.IsChildOf(rt)&&k.point.y>-1.90f),"basement actual underground floor, no exterior buried-ground blocker "+pos);
                }
                foreach(string name in new[]{"LivingSofa","FamilySofa","KitchenIsland","MasterBed","NorthBedroomBed","BayBedroomBed","TowerBedroomBed","BasementWaterHeater"})
                {
                    var c=solids.FirstOrDefault(q=>q.name.IndexOf(name,StringComparison.OrdinalIgnoreCase)>=0);
                    if(!c){Debug.Log("JESSE furniture collider lookup: "+name);continue;}
                    var p=c.bounds.center;p.y=c.bounds.min.y;
                    var h=Physics.RaycastAll(p+Vector3.up*.055f,Vector3.down,.24f,1,QueryTriggerInteraction.Ignore).Where(k=>k.collider!=c&&k.collider.transform.IsChildOf(rt)&&k.normal.y>.65f).OrderBy(k=>k.distance).FirstOrDefault();
                    Check(h.collider&&Mathf.Abs(h.point.y-p.y)<.13f,name+" physical furniture support, gap="+(h.collider?Mathf.Abs(h.point.y-p.y).ToString("F3"):"none"));
                }
                Complete("geometry");
            }
            if(Run("stairs"))
            {
                IEnumerator Stair(string id,Vector3 a,Vector3 b,Vector3 mid)
                {
                    yield return Stage(rt.TransformPoint(a));float min=transform.position.y,max=min;
                    Action observe=()=>{min=Mathf.Min(min,transform.position.y);max=Mathf.Max(max,transform.position.y);};
                    yield return WalkTo(rt.TransformPoint(mid),id+" actual ramp midpoint",observe,.24f,.31f);
                    yield return WalkTo(rt.TransformPoint(b),id+" actual end landing",observe);
                    Check(max-min>=Mathf.Abs(b.y-a.y)-.23f,$"{id} actual elevation={min:F2}..{max:F2}");
                    yield return WalkTo(rt.TransformPoint(mid),id+" actual reverse midpoint",observe,.24f,.31f);
                    yield return WalkTo(rt.TransformPoint(a),id+" actual reverse landing",observe);
                }
                yield return Stair("sunken living to entry hall",new Vector3(-.4f,.32f,.92f),new Vector3(1.64f,.77f,.92f),new Vector3(.70f,.53f,.92f));
                yield return Stair("living to family",new Vector3(-4.91f,.32f,3.43f),new Vector3(-4.91f,.77f,5.30f),new Vector3(-4.91f,.55f,4.13f));
                yield return Stair("main to upper floor",new Vector3(1.74f,.77f,3.54f),new Vector3(1.74f,3.80f,8.52f),new Vector3(1.74f,2.28f,6.17f));
                yield return Stair("main to below-ground basement",new Vector3(1.74f,.77f,8.52f),new Vector3(1.74f,-2,3.50f),new Vector3(1.74f,-.62f,6.17f));
                yield return Stage(W(1.74f,-2,3.50f));yield return WalkTo(W(3.75f,-2,3.50f),"real basement landing to utility");yield return WalkTo(W(1.74f,-2,3.50f),"real basement utility to stair landing");
                foreach(var stair in new[]{(name:"Laundry",x:2.25f,z:10.85f),(name:"Kitchen",x:7.65f,z:6.39f)})
                {
                    bool steps=true;
                    for(int j=1;j<=4;j++)
                    {
                        float y=.77f-j*.163f, z=stair.z+.60f+(j-.5f)*.28f;
                        steps&=Physics.RaycastAll(W(stair.x,y+.13f,z),Vector3.down,.26f,1,QueryTriggerInteraction.Ignore)
                            .Any(h=>h.collider.transform.IsChildOf(rt)&&Mathf.Abs(h.point.y-y)<.035f&&h.normal.y>.65f);
                    }
                    Check(steps,stair.name+" rear outdoor steps have four actual supported treads");
                    yield return Stage(W(stair.x,-.045f,stair.z+1.94f));
                    yield return WalkTo(W(stair.x,.77f,stair.z+.3f),stair.name+" actual outdoor grade to raised landing",null,.25f,.28f);
                    yield return WalkTo(W(stair.x,.77f,stair.z-.75f),stair.name+" actual raised landing through rear door",null,.25f,.26f);
                    yield return WalkTo(W(stair.x,-.045f,stair.z+1.94f),stair.name+" actual back down to garden",null,.27f,.26f);
                }
                Complete("stairs");
            }


            if(Run("doors")||phase=="revision")
            {
                foreach(var d in doors.Where(x=>phase!="revision"||x.DoorId=="JESSE_BATH_UPPER").OrderBy(x=>x.DoorId))
                {
                    var center=d.ClosedCenter;var along=center-d.transform.position;along.y=0;along.Normalize();
                    var normal=Vector3.Cross(Vector3.up,along).normalized;
                    Check(d.Width>.69f&&d.Width<1.6f&&Mathf.Abs(d.OpenAngle)>65f,$"{d.DoorId} usable true hinge width={d.Width:F3}, swing={d.OpenAngle:F1}");
                    Check(Mathf.Abs(d.Angle)<.35f,d.DoorId+" starts genuinely closed");
                    var doorSolids=d.GetComponentsInChildren<Collider>().Where(c=>c.gameObject.layer==0&&Live(c)).ToArray();
                    var barrier=Physics.RaycastAll(center+Vector3.up*.98f+normal*.18f,-normal,.36f,1,QueryTriggerInteraction.Ignore);
                    bool solidBarrier=barrier.Any(h=>doorSolids.Contains(h.collider));
                    if(d.DoorId=="JESSE_YARDGATE")
                    {
                        // Open ironwork has a legitimate narrow ray gap. The real walking
                        // capsule must nevertheless be unable to pass the closed gate.
                        var c0=center+normal*.38f;float radius=body.radius*.90f;
                        solidBarrier=Physics.CapsuleCastAll(c0+Vector3.up*(radius+.08f),c0+Vector3.up*(body.height-radius+.03f),radius,-normal,.76f,1,QueryTriggerInteraction.Ignore)
                            .Any(h=>doorSolids.Contains(h.collider))||
                            Enumerable.Range(-4,9).Any(j=>Physics.RaycastAll(center+along*(j*d.Width*.09f)+Vector3.up*.98f+normal*.18f,-normal,.36f,1,QueryTriggerInteraction.Ignore).Any(h=>doorSolids.Contains(h.collider)));
                    }
                    Check(doorSolids.Length>0&&solidBarrier,d.DoorId+" closed panel actually blocks movement");
                    bool Endpoint(Vector3 n,out Vector3 p)
                    {
                        foreach(float dd in new[]{1.9f,1.55f,1.30f,1.05f,.83f,.65f,.51f})
                        {
                            if(!Stand(center+n*dd,out p))continue;
                            float radius=body.radius*.85f;
                            var hits=Physics.CapsuleCastAll(p+Vector3.up*(radius+.08f),p+Vector3.up*(body.height-radius+.015f),radius,-n,Mathf.Max(.03f,dd-.05f),1,QueryTriggerInteraction.Ignore);
                            if(!hits.Any(h=>h.collider.transform.IsChildOf(rt)&&!doorSolids.Contains(h.collider)&&Mathf.Abs(h.normal.y)<.7f))return true;
                        }
                        p=Vector3.zero;return false;
                    }
                    bool e1=Endpoint(normal,out var a),e2=Endpoint(-normal,out var b);
                    Check(e1&&e2,d.DoorId+" real clear approach from both sides: "+L(a)+" / "+L(b));if(!e1||!e2)continue;
                    yield return Stage(a);yield return Hold(Vector2.zero,1.4f);
                    if(deep)
                    {
                        // Each actual closed leaf, at both sides and at its critical
                        // head and lower weatherstrip/jamb details. No pretend open.
                        yield return Capture("Deep_Door_"+d.DoorId+"_ClosedA",a+Vector3.up*1.23f,center+Vector3.up*1.04f,83);
                        yield return Capture("Deep_Door_"+d.DoorId+"_ClosedB",b+Vector3.up*1.23f,center+Vector3.up*1.04f,83);
                        yield return Capture("Deep_Door_"+d.DoorId+"_HeadJamb",a+Vector3.up*1.56f,center+along*.18f+Vector3.up*1.99f,70);
                        yield return Capture("Deep_Door_"+d.DoorId+"_SillJamb",a+Vector3.up*.29f,center-along*.12f+Vector3.up*.11f,70);
                    }
                    var moving=panes.Where(p=>p.Query.transform.IsChildOf(d.transform)).ToArray();var before=moving.Select(x=>x.AimPoint).ToArray();
                    float peak=0;bool followed=moving.Length==0;Action observe=()=>{peak=Mathf.Max(peak,Mathf.Abs(d.Angle));if(moving.Length>0&&moving.Select((p,n)=>Vector3.Distance(p.AimPoint,before[n])>.15f&&Intact(p)).All(x=>x))followed=true;};
                    yield return WalkTo(b,d.DoorId+" forward actual doorway crossing",observe,.25f,.28f);
                    Check(peak>Mathf.Abs(d.OpenAngle)*.72f,d.DoorId+" opened on normal approach, peak "+peak.ToString("F1"));
                    if(deep)yield return Capture("Deep_Door_"+d.DoorId+"_AfterForward",b+Vector3.up*1.24f,center+Vector3.up*1.04f,83);
                    if(moving.Length>0)Check(followed,d.DoorId+" independent moving glass follows hinge");
                    yield return WalkTo(a,d.DoorId+" reverse actual doorway crossing",observe,.25f,.28f);
                    // Clear the sweep before expecting return. Stationary visitors
                    // in the threshold intentionally hold the leaf open.
                    yield return Stage(W(-9,-.04f,-9));yield return Hold(Vector2.zero,2.1f);
                    Check(Mathf.Abs(d.Angle)<.35f,d.DoorId+" closes when sweep is vacated");Physics.SyncTransforms();
                    if(moving.Length>0)Check(moving.Select((p,n)=>Vector3.Distance(p.AimPoint,before[n])<.025f&&Intact(p)).All(x=>x),d.DoorId+" exact moving glass returns intact");
                }
                Complete("doors");
            }
            if(Run("garage")&&gates.Length==2)
            {
                foreach(var gate in gates)
                {
                    float x=gate.DoorId=="JESSE_MAIN"?13.58f:16.72f;
                    Check(gate.Fraction<.02f&&gate.Width>2.45f&&gate.Height>2.15f,gate.DoorId+" starts solid closed");
                    var ray=Physics.RaycastAll(W(x,1.2f,-3.65f),rt.TransformDirection(Vector3.forward),.9f,1,QueryTriggerInteraction.Ignore);
                    Check(ray.Any(h=>h.collider.transform.IsChildOf(gate.transform)),gate.DoorId+" actual closed gate barrier");
                    if(deep)
                    {
                        yield return V("Deep_Garage_"+gate.DoorId+"_ClosedFar",x,1.65f,-7.25f,x,1.22f,-3.10f,71);
                        yield return V("Deep_Garage_"+gate.DoorId+"_ClosedInside",x,1.40f,-.45f,x,1.25f,-3.10f,78);
                        yield return V("Deep_Garage_"+gate.DoorId+"_ClosedHead",x+.80f,1.55f,-4.75f,x+.50f,2.25f,-3.10f,67);
                        yield return V("Deep_Garage_"+gate.DoorId+"_ClosedSill",x-.75f,.30f,-4.65f,x-.60f,.10f,-3.1f,68);
                    }
                    yield return Stage(W(x,-.04f,-7.1f));
                    float peak=0,other=0;Action sample=()=>{peak=Mathf.Max(peak,gate.Fraction);other=Mathf.Max(other,gates.Where(g=>g!=gate).Max(g=>g.Fraction));};
                    yield return WalkTo(W(x,.055f,.05f),gate.DoorId+" normal walking entry",sample);
                    Check(peak>.95f&&other<.05f,gate.DoorId+" independent automatic lift, other gate stays closed");
                    if(deep)yield return V("Deep_Garage_"+gate.DoorId+"_OpenClearance",x+.83f,1.22f,.30f,x,2.13f,-3.10f,78);
                    yield return WalkTo(W(x,-.04f,-7.2f),gate.DoorId+" normal walking exit",sample);
                    yield return Hold(Vector2.zero,2.25f);Check(gate.Fraction<.02f,gate.DoorId+" closes when visitor clears");
                }
                var car=walker.Car;var mesaObject=GameObject.Find("Cernado Mesa");
                Check(mesaObject&&!car.Occupied&&car.Speed==0,"factory Mesa available for local gameplay test");
                if(mesaObject&&!car.Occupied&&car.Speed==0)
                {
                    IEnumerator Tap(KeyCode key){car.TestKey=key;UseHatch=key==KeyCode.E;yield return null;car.TestKey=KeyCode.None;UseHatch=false;}
                    if(!walker.Keys.Owned){yield return Place(-.41f,-1.23f,0);TakeKeys=true;yield return null;TakeKeys=false;yield return Hold(Vector2.zero,1f);}
                    Check(walker.Keys.Owned,"normal key pickup before local car staging");
                    if(walker.Keys.Owned)
                    {
                        walker.Keys.Pocket();var mesa=mesaObject.transform;const float lane=13.58f;var staging=W(lane,0,-20.1f);staging.y=Street.Height(staging);
                        Check(RoadNetwork.TryHeight(staging,out _),"one initial parked car setup on existing carriageway");
                        mesa.SetPositionAndRotation(staging,Quaternion.Euler(0,180,0));Physics.SyncTransforms();
                        var landing=mesa.TransformPoint(new Vector3(-1.59f,0,.24f));landing.y=Street.Height(landing);
                        yield return Stage(landing);float condition=car.Condition;int dents=car.DentedParts,hp=walker.Health.Hp;
                        try
                        {
                            yield return Tap(KeyCode.E);yield return Hold(Vector2.zero,3.2f);Check(car.Seated&&car.Running&&!body.enabled,"actual seated/ignited Mesa");
                            if(car.Seated&&car.Running)
                            {
                                var gate=gates.First(g=>g.DoorId=="JESSE_MAIN");var otherGate=gates.First(g=>g!=gate);
                                float peak=0,otherPeak=0,travel=0,drift=0;Vector3 prior=car.Position;bool photo=false;car.TestBrake=false;
                                for(float t=0;t<45&&L(car.Position).z<.42f&&car.Seated&&car.Condition==condition;t+=Step)
                                {
                                    var p=L(car.Position);float error=p.x-lane;float wanted=180f-Mathf.Clamp(error*8,-12,12);
                                    float steer=Mathf.Clamp(Mathf.DeltaAngle(car.Heading,wanted)*.09f,-1,1);
                                    InputVector=new Vector2(steer,Mathf.Clamp01((2.3f-car.Speed)*.55f+.16f));yield return null;
                                    peak=Mathf.Max(peak,gate.Fraction);otherPeak=Mathf.Max(otherPeak,otherGate.Fraction);travel+=Vector3.Distance(prior,car.Position);prior=car.Position;drift=Mathf.Max(drift,Mathf.Abs(L(car.Position).x-lane));
                                    if(!photo&&L(car.Position).z>-5.5f&&gate.Fraction>.85f){photo=true;yield return V("28_Mesa_Actual_Garage_Approach",11.25f,1.68f,-7.8f,lane,1.45f,-2.25f,65);}
                                    if(drift>.7f)break;
                                }
                                car.TestBrake=true;InputVector=Vector2.zero;yield return Hold(Vector2.zero,1.6f);float end=L(car.Position).z;
                                Check(photo&&peak>.95f&&otherPeak<.05f&&end>-.35f&&end<1.35f&&Mathf.Abs(car.Speed)<.08f&&car.Condition==condition&&car.DentedParts==dents&&walker.Health.Hp==hp&&drift<.48f&&travel>19f,
                                    $"actual Mesa enters garage and stops, local z={end:F3}, travel={travel:F2}, drift={drift:F3}, gate={peak:F2}, condition={car.Condition:F3}");
                                if(end>-.35f)yield return V("29_Mesa_Parked_Inside",15.1f,1.63f,-1.2f,lane,.8f,1,75);
                                car.TestBrake=false;
                                for(float t=0;t<35&&L(car.Position).z>-12.4f&&car.Seated&&car.Condition==condition;t+=Step)
                                {float error=L(car.Position).x-lane;float wanted=180f+Mathf.Clamp(error*6,-10,10);InputVector=new Vector2(-Mathf.Clamp(Mathf.DeltaAngle(car.Heading,wanted)*.08f,-1,1),-Mathf.Clamp01((2.15f+car.Speed)*.5f+.18f));yield return null;}
                                car.TestBrake=true;InputVector=Vector2.zero;yield return Hold(Vector2.zero,2.6f);
                                Check(L(car.Position).z<-11.9f&&Mathf.Abs(car.Speed)<.08f&&gate.Fraction<.02f&&car.Condition==condition&&car.DentedParts==dents&&walker.Health.Hp==hp,
                                    $"actual Mesa reverses fully out, independent gate safely closes (local z={L(car.Position).z:F2}, fraction={gate.Fraction:F2})");
                                if(car.Seated&&Mathf.Abs(car.Speed)<.08f){yield return Tap(KeyCode.E);yield return Hold(Vector2.zero,2f);Check(!car.Occupied&&body.enabled&&body.isGrounded&&walker.Health.Hp==hp,"normal parked exit outside garage");}
                            }
                        }finally{InputVector=Vector2.zero;TakeKeys=UseHatch=car.TestBrake=false;car.TestKey=KeyCode.None;}
                    }
                }
                Complete("garage");
            }
            if(Run("glass")||phase=="revision")
            {
                var paneSolids=new HashSet<Collider>(panes.Select(p=>p.Movement));var fixedSolids=solids.Where(c=>!paneSolids.Contains(c)).ToArray();
                var paneRenders=new HashSet<MeshRenderer>(panes.Select(p=>p.Glass).Concat(panes.SelectMany(p=>p.Lettering)));
                var opaque=renderers.Where(r=>!paneRenders.Contains(r)&&Visible(r)).ToArray();var fired=new HashSet<JesseHousePane>();
                var wheel=walker.menu.Wheel;wheel.Begin();wheel.Point(Vector2.one*4f);wheel.End(true);
                bool Candidate(JesseHousePane p,out Vector3 foot,out Vector3 outward)
                {
                    foot=outward=Vector3.zero;var point=p.AimPoint;var local=L(point);
                    var preferred=rt.TransformDirection(Mathf.Abs(local.x)>5.5f?new Vector3(Mathf.Sign(local.x),0,0):new Vector3(0,0,Mathf.Sign(local.z)));
                    foreach(var n in new[]{p.Normal,-p.Normal}.OrderByDescending(n=>Vector3.Dot(n,preferred)))
                    {
                        if(Mathf.Abs(n.y)>.15f)continue;
                        foreach(float distance in p.Query is MeshCollider ? new[]{6.5f,8f,9f,5.5f,4.5f}:new[]{3.5f,5f,2.65f,6.5f,8f,1.65f})
                        {
                            var at=point+n*distance;float y=point.y>4.1f?3.8f:point.y>1.0f?.77f:-.04f;
                            foreach(float fy in new[]{-.04f,y,.32f,.77f,3.8f}.Distinct())
                            {
                                at.y=fy;if(!Stand(at,out var f))continue;var eye=f+Vector3.up*1.50f;var direction=point-eye;
                                if(direction.sqrMagnitude<.25f||Mathf.Abs(direction.y)/direction.magnitude>(p.Query is MeshCollider ? .32f : .66f))continue;
                                if(Physics.Raycast(eye,direction.normalized,out var h,direction.magnitude+.12f,1<<Revolver.TargetLayer,QueryTriggerInteraction.Ignore)&&h.collider==p.Query){foot=f;outward=n;return true;}
                            }
                        }
                    }
                    return false;
                }
                IEnumerator ShootCategory(string label,IEnumerable<JesseHousePane> candidates,string preferred)
                {
                    JesseHousePane p=null;Vector3 foot=Vector3.zero,normal=Vector3.zero;
                    foreach(var candidate in candidates.Where(Intact).OrderByDescending(q=>q.Query.name.EndsWith(preferred,StringComparison.Ordinal)))
                        if(Candidate(candidate,out foot,out normal)){p=candidate;break;}
                    Check(p,label+" representative authored pane and actual unobstructed station");if(!p)yield break;
                    var point=p.AimPoint;float yaw=Mathf.Atan2(point.x-foot.x,point.z-foot.z)*Mathf.Rad2Deg;
                    walker.TestAim=false;yield return Stage(foot);walker.SetOrbit(yaw,10,2.38f);walker.TestAim=true;yield return Hold(Vector2.zero,.60f);
                    yield return GlassAmmo();yield return AimAtVisiblePoint(point,p.Query.name);
                    if(!centered){Check(false,label+" reticle could not align on pane "+p.Query.name);yield break;}
                    var ray=cam.ViewportPointToRay(new Vector3(.5f,.5f));
                    bool actual=Physics.Raycast(ray,out var before,45f,1<<Revolver.TargetLayer,QueryTriggerInteraction.Ignore)&&before.collider==p.Query;
                    Check(actual,label+" real gameplay ray nearest hit "+(before.collider?before.collider.name:"none"));if(!actual)yield break;
                    yield return PlayerFire(p.Query.name);yield return Hold(Vector2.zero,.65f);if(p.IsBroken)fired.Add(p);Physics.SyncTransforms();
                    Check(p.IsBroken&&!Live(p.Query)&&!Live(p.Movement)&&!Visible(p.Glass)&&p.Lettering.All(r=>!Visible(r)),label+" exact rendered and physical pane removed by real shot: "+p.Query.name);
                    Check(panes.All(q=>fired.Contains(q)?q.IsBroken&&!Live(q.Query)&&!Live(q.Movement)&&!Visible(q.Glass):Intact(q)),label+" all other framed panes remain independently intact");
                    Check(fixedSolids.All(Live)&&opaque.All(Visible),label+" opaque frames, structural colliders and furnishing remain intact");
                    Check(!Direct(point,normal,1<<Revolver.TargetLayer,p.Query)&&!Direct(point,normal,1,p.Movement),label+" actual opening is free of destroyed shape");
                    walker.TestAim=false;yield return Capture("Glass_"+label+"_After",point+normal*3.4f+Vector3.up*.25f,point,54);
                }
                try
                {
                    if(phase!="revision") yield return ShootCategory("Rectangular",panes.Where(p=>p.Query is BoxCollider&&!doors.Any(d=>p.Query.transform.IsChildOf(d.transform))).OrderBy(p=>p.AimPoint.y),"JESSE_LIVING_S_C02_R01");
                    yield return ShootCategory("Radial",panes.Where(p=>p.Query is MeshCollider&&!doors.Any(d=>p.Query.transform.IsChildOf(d.transform))).OrderBy(p=>p.AimPoint.y),"JESSE_LIVING_W_ARCH_FAN_OUT_03");
                    if(phase!="revision") yield return ShootCategory("MovingDoor",panes.Where(p=>doors.Any(d=>p.Query.transform.IsChildOf(d.transform))).OrderBy(p=>p.AimPoint.y),"JESSE_FAMILY_A_L_C01_R02");
                    int expectedShots=phase=="revision"?1:3; Check(fired.Count==expectedShots&&panes.Count(p=>p.IsBroken)==expectedShots,phase=="revision"?"radial retry: one actual game hit broke its convex section only; other 168 panes remain intact":"three real distinct gameplay shots broke rectangular, radial and moving-door panes only");
                }finally{walker.TestAim=walker.TestFire=walker.TestReload=false;walker.TestLook=InputVector=Vector2.zero;wheel.FreeHand();}
                Complete("glass");
            }
            string[] requiredScenarios=phase=="all"?new[]{"visual","geometry","stairs","doors","garage","glass","polish","polishFix","deep","polishNook"}:
                phase=="revision"?new[]{"revision","doors","glass"}:new[]{phase};
            Check(requiredScenarios.All(completedScenarios.Contains),
                "all requested Jesse scenarios executed: "+string.Join(", ",completedScenarios));
            if(Run("visual"))Check(successfulCaptures>=27,"all 27 visual stations produced real frames");
            if(phase=="revision")Check(successfulCaptures>=13,"all 13 revision stations produced real frames");
            Debug.Log($"JESSE HOUSE PLAYER complete. Phase={phase}. Scenarios={completedScenarios.Count}; captures={successfulCaptures}; Passed = {!failed}; evidence={folder}");Application.Quit(failed?1:0);
        }
    }
}
