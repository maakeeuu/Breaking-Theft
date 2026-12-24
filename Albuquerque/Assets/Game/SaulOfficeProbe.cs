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
    // Activated only by -abqTest -abqSaulOffice. Uses the actual city, controller, clock, and player HDRP camera.
    // This follow-up covers the corrected reference layout, flush wooden door closures, and re-bound glazing.
    public sealed partial class Probe
    {
        IEnumerator SaulOfficeOnly()
        {
            var args=Environment.GetCommandLineArgs(); int opt=Array.IndexOf(args,"-saulOutput");
            if(opt>=0 && opt+1<args.Length){ folder=Path.GetFullPath(args[opt+1]); Directory.CreateDirectory(folder); }
            var site=GameObject.Find("Saul Goodman office site");
            Check(site && !GameObject.Find("Saul strip mall"),"unique authored office replaces proxy");
            if(!site){Application.Quit(1);yield break;}
            var centre=site.transform.position;
            Vector3 W(float x,float y,float z)=>centre+new Vector3(x,y,z);
            var solids=site.GetComponentsInChildren<Collider>();
            var rr=site.GetComponentsInChildren<MeshRenderer>();
            var doors=site.GetComponentsInChildren<SaulOfficeDoor>();
            var panes=site.GetComponentsInChildren<SaulOfficePane>();
            bool Live(Collider c)=>c && c.enabled && c.gameObject.activeInHierarchy;
            bool Visible(Renderer r)=>r && r.enabled && r.gameObject.activeInHierarchy;
            Check(rr.Length>10 && rr.All(r=>r.sharedMaterial && r.sharedMaterial.shader.name=="HDRP/Lit"),"HDRP render/material coverage: "+rr.Length);
            Check(solids.Length>=10 && solids.All(c=>c is BoxCollider && !c.isTrigger),"simple physical collision and query boxes: "+solids.Length);
            Check(doors.Length>=3 && doors.Select(d=>d.DoorId).Distinct().Count()==doors.Length,
                "three distinct runtime doors: "+string.Join(", ",doors.Select(d=>d.DoorId)));
            Check(doors.All(d=>Mathf.Abs(d.Angle)<.10f && d.Width>.9f && Mathf.Abs(d.OpenAngle)>60),
                "all authored doors start CLOSED; real hinges and walkable leaf widths");
            Check(panes.Length==39 && panes.All(p=>p.Query && p.Glass && p.Movement && p.Query.gameObject.layer==Revolver.TargetLayer &&
                p.Movement.gameObject.layer==0 && !p.IsBroken && Live(p.Query) && Live(p.Movement) && Visible(p.Glass)),
                "independently authored storefront/door/reception panes intact: "+panes.Length);
            Check(panes.Select(p=>p.Query).Distinct().Count()==panes.Length &&
                panes.Select(p=>p.Movement).Distinct().Count()==panes.Length &&
                panes.Select(p=>p.Glass).Distinct().Count()==panes.Length &&
                panes.SelectMany(p=>p.Lettering).Distinct().Count()==panes.Sum(p=>p.Lettering.Count),
                "no shared pane query, movement slab, mesh or lettering renderer");
            if(doors.Length<3 || panes.Length==0 || panes.Any(p=>!p.Query || !p.Glass || !p.Movement))
            { Application.Quit(1);yield break; }

            Collider FirstSite(Vector3 origin, Vector3 dir, float distance, int mask=1)
            {
                return Physics.RaycastAll(origin,dir,distance,mask,QueryTriggerInteraction.Ignore)
                    .OrderBy(h=>h.distance).Select(h=>h.collider).FirstOrDefault(c=>c.transform.IsChildOf(site.transform));
            }
            Collider FindSolid(string key)=>solids.FirstOrDefault(c=>c.gameObject.layer==0 && c.name.IndexOf(key,StringComparison.Ordinal)>=0);
            bool HitNamed(Vector3 origin,Vector3 direction,float distance,string key)
            {
                var hit=FirstSite(origin,direction,distance);
                return hit && hit.name.IndexOf(key,StringComparison.Ordinal)>=0;
            }
            bool DoorBlocked(SaulOfficeDoor door,Vector3 normal)
            {
                var p=door.ClosedCenter+Vector3.up*1.12f;
                var hit=FirstSite(p-normal*.58f,normal,1.16f);
                return hit && hit.transform.IsChildOf(door.transform);
            }
            Vector3 PaneNormal(SaulOfficePane p)
            {
                var q=p.Query;var e=q.size;
                var n=e.x<=e.y && e.x<=e.z?Vector3.right:e.y<=e.z?Vector3.up:Vector3.forward;
                return q.transform.TransformDirection(n).normalized;
            }
            bool NearPaneRay(SaulOfficePane p,Vector3 point,Vector3 n,int mask,Collider target)
            {
                return Physics.Raycast(point+n*.095f,-n,out var hit,.19f,mask,QueryTriggerInteraction.Ignore) && hit.collider==target;
            }

            SaulOfficePane Pane(string id)=>panes.SingleOrDefault(p=>p.Query.name.EndsWith(id,StringComparison.Ordinal));
            var heroFixed=Enumerable.Range(1,6).Select(i=>Pane("SAUL_R"+i.ToString("00")+"_LOW")).ToArray();
            var entryPane=Pane("SAUL_ENTRY_LEAF");
            var entryDoor=doors.SingleOrDefault(d=>d.DoorId=="SAUL_ENTRY");
            var studyDoor=doors.SingleOrDefault(d=>d.DoorId=="SAUL_STUDY");
            var staffDoor=doors.SingleOrDefault(d=>d.DoorId=="SAUL_SECRETARY");
            Check(entryDoor && studyDoor && staffDoor &&
                Vector3.Distance(entryDoor.ClosedCenter,W(-4.891f,.085f,-5.50f))<.035f &&
                Vector3.Distance(studyDoor.ClosedCenter,W(0,.085f,1.55f))<.035f &&
                Vector3.Distance(staffDoor.ClosedCenter,W(3.75f,.085f,-4.50f))<.045f,
                "reference plan: entrance far left, centre study door, east cashier door");
            Check(heroFixed.All(p=>p && p.Query.bounds.min.y>centre.y+.74f && p.Query.bounds.max.y>centre.y+2.80f) &&
                heroFixed.Zip(heroFixed.Skip(1),(a,b)=>a.Query.bounds.center.x<b.Query.bounds.center.x).All(x=>x) &&
                Pane("SAUL_ENTRY_TOP"),"six distinct tall panes right of entrance, opaque red kick panels below");
            Check(Enumerable.Range(1,3).All(i=>Pane("SAUL_RECEPTION_"+i.ToString("00"))) &&
                Enumerable.Range(1,3).All(i=>Mathf.Abs(Pane("SAUL_RECEPTION_"+i.ToString("00")).Query.bounds.center.x-centre.x-3.75f)<.035f),
                "three independent cashier panes on the east wall");
            Check(entryPane && entryDoor && entryPane.Lettering.Count==1 &&
                entryPane.Query.transform.IsChildOf(entryDoor.transform) && entryPane.Movement.transform.IsChildOf(entryDoor.transform) &&
                entryPane.Glass.transform.IsChildOf(entryDoor.transform) && entryPane.Lettering[0].transform.IsChildOf(entryDoor.transform) &&
                heroFixed.Skip(1).Take(4).All(p=>p && p.Lettering.Count==1) && heroFixed[0] && heroFixed[0].Lettering.Count==0 &&
                heroFixed[5] && heroFixed[5].Lettering.Count==0 && panes.Count(p=>p.Lettering.Count>0)==5,
                "exact print owners: moving entry leaf + OPEN and three lettering panes");
            var canopy=site.GetComponentsInChildren<Light>().Where(l=>l.name.StartsWith("LIGHT_SAUL_DOWN_",StringComparison.Ordinal)).ToArray();
            Check(canopy.Length==4 && canopy.All(l=>l.enabled && l.type==LightType.Spot && Vector3.Dot(l.transform.forward,Vector3.down)>.99f),
                "four authored downward canopy lights, local to the office");
            if(!entryPane || !entryDoor || !studyDoor || !staffDoor || entryPane.Lettering.Count!=1 || heroFixed.Any(p=>!p) || !Pane("SAUL_RECEPTION_02"))
            { Application.Quit(1);yield break; }

            // Check every pane before walking or firing. Near-side rays from both sides
            // must address that pane, never its mullion or an overlapping shared hitbox.
            Physics.SyncTransforms();
            int queryReady=0, solidReady=0;
            foreach(var p in panes)
            {
                var point=p.Query.bounds.center;var n=PaneNormal(p);
                bool hitBoth=NearPaneRay(p,point,n,1<<Revolver.TargetLayer,p.Query) &&
                    NearPaneRay(p,point,-n,1<<Revolver.TargetLayer,p.Query);
                bool walkBoth=NearPaneRay(p,point,n,1,p.Movement) &&
                    NearPaneRay(p,point,-n,1,p.Movement);
                if(hitBoth)queryReady++;else Check(false,"pane shot geometry from both sides: "+p.Query.name);
                if(walkBoth)solidReady++;else Check(false,"pane movement geometry from both sides: "+p.Query.name);
            }
            Check(queryReady==panes.Length && solidReady==panes.Length,
                $"all {panes.Length} panes have unobstructed independent shot and solid geometry (query={queryReady}, solids={solidReady})");

            // Test real opaque triangles, not a collider drawn over an invisible gap.
            // Rays sample both jamb lines and the lintel from straight and slightly
            // oblique views; the normal 2.5 mm threshold is deliberately not a hole test.
            bool OpaqueClosure(SaulOfficeDoor door,Vector3 normal)
            {
                var leaf=door.GetComponentsInChildren<BoxCollider>().FirstOrDefault(c=>c.gameObject.layer==0 &&
                    c.name.Contains("Leaf"));
                if(!leaf)return false;
                var p0=door.ClosedCenter;
                var tangent=Vector3.Cross(Vector3.up,normal).normalized;
                float high=leaf.bounds.max.y-p0.y;
                var region=leaf.bounds;region.Expand(.75f);
                var meshSet=rr.Where(r=>Visible(r) && r.sharedMaterial.GetFloat("_SurfaceType")<.5f &&
                    r.sharedMaterial.GetFloat("_AlphaCutoffEnable")<.5f && r.bounds.Intersects(region))
                    .Select(r=>(view:r,asset:r.GetComponent<MeshFilter>()?.sharedMesh))
                    .Where(a=>a.asset && a.asset.isReadable)
                    .Select(a=>(a.view,vertices:a.asset.vertices,indices:a.asset.triangles)).ToArray();
                if(meshSet.Length==0)return false;
                bool Blocked(Vector3 origin,Vector3 direction)
                {
                    var ray=new Ray(origin,direction);
                    foreach(var item in meshSet)
                    {
                        if(!item.view.bounds.IntersectRay(ray,out float boundsDistance) || boundsDistance>.70f)continue;
                        var m=item.view.transform.worldToLocalMatrix;
                        var o=m.MultiplyPoint3x4(origin);var d=m.MultiplyVector(direction);
                        var v=item.vertices;var t=item.indices;
                        for(int i=0;i<t.Length;i+=3)
                        {
                            var a=v[t[i]];var e1=v[t[i+1]]-a;var e2=v[t[i+2]]-a;
                            var h=Vector3.Cross(d,e2);float det=Vector3.Dot(e1,h);
                            if(Mathf.Abs(det)<1e-10f)continue;
                            float inv=1/det;var q=o-a;float u=Vector3.Dot(q,h)*inv;
                            if(u<-.00001f || u>1.00001f)continue;
                            h=Vector3.Cross(q,e1);float w=Vector3.Dot(d,h)*inv;
                            if(w<-.00001f || u+w>1.00001f)continue;
                            float distance=Vector3.Dot(e2,h)*inv;
                            if(distance>=0 && distance<=.70f)return true;
                        }
                    }
                    return false;
                }
                int samples=0,misses=0;
                void Sample(Vector3 p)
                {
                    foreach(float angle in new[]{-.10f,0f,.10f})
                    {
                        var dir=(normal+tangent*angle).normalized;
                        samples++;
                        if(Blocked(p-dir*.35f,dir))continue;
                        if(misses<4)Debug.Log($"SAUL SEAM open ray {door.DoorId}: world={p:F4} angle={angle:F2}");
                        misses++;
                    }
                }
                foreach(float side in new[]{-1f,1f})
                    foreach(float offset in new[]{-.006f,0f,.006f})
                        foreach(float height in new[]{.17f,.56f,1.15f,high*.88f})
                            Sample(p0+tangent*(side*(door.Width*.5f+offset))+Vector3.up*height);
                foreach(float along in new[]{-.43f,-.21f,0f,.21f,.43f})
                    foreach(float offset in new[]{-.006f,0f,.006f})
                        Sample(p0+tangent*(door.Width*along)+Vector3.up*(high+offset));
                Debug.Log($"SAUL SEAM {door.DoorId}: {samples-misses}/{samples} opaque mesh ray intersections, {meshSet.Length} readable candidates");
                return misses==0;
            }

            // Check the seam itself, not just a ray through the middle of a wall.
            var roof=FindSolid("COL_Roof");
            Check(roof && HitNamed(W(0,3.8f,-2),Vector3.up,1f,"COL_Roof") &&
                HitNamed(W(4.85f,3.8f,-1.8f),Vector3.up,1f,"COL_Roof"),"solid ceiling over waiting room and staff nook");
            foreach(string name in new[]{"LobbyWest","LobbyEast","LobbyLintel","CashierHeaderWall","CashierDoorHeader","CashierReturnSouth","CashierReturnMid","CashierReturnNorth"})
            {
                var c=FindSolid(name);
                Check(c && roof && c.bounds.max.y>=roof.bounds.min.y-.015f,
                    $"wall {name} extends to roof underside; wall={ (c?c.bounds.max.y:0):F3} ceiling={ (roof?roof.bounds.min.y:0):F3}");
            }
            // Opaque furniture proxies must remain separate from fragile glass.
            foreach(string name in new[]{"StaffCounter","StaffCabinet_0","StaffCabinet_1","StaffConsole","StaffChair","RowSeatsFront","RowSeatsBackWest","RowSeatsBackEast","RowSeatsCenterLeftA","RowSeatsCenterLeftB","RowSeatsCenterRightA","RowSeatsCenterRightB","StudySettee"})
                Check(Live(FindSolid(name)),"authored opaque furniture collider: "+name);
            var date=walker.menu.Clock.Now.Date;
            walker.menu.Clock.SkipTo(date.AddHours(14));
            yield return Hold(Vector2.zero,.8f);
            var cam=walker.view;

            IEnumerator Capture(string label,Vector3 station,Vector3 target,float fov)
            {
                bool was=walker.enabled; int layers=cam.cullingMask;float fo=cam.fieldOfView;
                var pose=new Pose(cam.transform.position,cam.transform.rotation);
                try
                {
                    CapturingHead=true;walker.enabled=false;cam.cullingMask=layers&~(1<<8);
                    cam.transform.SetPositionAndRotation(station,Quaternion.LookRotation(target-station));
                    cam.fieldOfView=fov;HDCamera.GetOrCreate(cam).Reset();
                    // A hidden/minimized player on Windows may not present a desktop backbuffer.
                    // Ask the active HDRP to render THIS live game camera, with its normal pipeline/volumes,
                    // into an explicit target instead of ScreenCapture of that missing backbuffer.
                    int width=Mathf.Max(640,Screen.width), height=Mathf.Max(360,Screen.height);
                    var rt=RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
                    var request=new RenderPipeline.StandardRequest{destination=rt};
                    var prior=RenderTexture.active;Texture2D image=null;
                    try
                    {
                        Check(RenderPipeline.SupportsRenderRequest(cam,request),"HDRP player camera supports offscreen capture "+label);
                        for(int sample=0;sample<4;sample++)
                        {
                            yield return null;
                            RenderPipeline.SubmitRenderRequest(cam,request);
                        }
                        RenderTexture.active=rt;
                        image=new Texture2D(width,height,TextureFormat.RGB24,false);
                        image.ReadPixels(new Rect(0,0,width,height),0,0);image.Apply(false);
                        Check(HasPicture(image),label+" rendered by player camera");
                        File.WriteAllBytes(Path.Combine(folder,label+".png"),image.EncodeToPNG());
                        Debug.Log($"SAUL CAMERA {label}: {cam.name}, eye={station}, aim={target}, FOV={fov}, mask={cam.cullingMask}, {width}x{height}");
                    }
                    finally
                    {
                        RenderTexture.active=prior;if(image)Destroy(image);RenderTexture.ReleaseTemporary(rt);
                    }
                }
                finally
                {
                    cam.transform.SetPositionAndRotation(pose.position,pose.rotation);
                    cam.fieldOfView=fo;cam.cullingMask=layers;HDCamera.GetOrCreate(cam).Reset();
                    walker.enabled=was;CapturingHead=false;
                }
            }

            IEnumerator WalkTo(Vector3 goal,Action tick=null)
            {
                var target=new Vector2(goal.x,goal.z);
                for(float timeout=3+Vector2.Distance(target,Position)*1.6f;
                    timeout>0 && Vector2.Distance(target,Position)>.13f;timeout-=Step)
                {
                    InputVector=(target-Position).normalized;
                    yield return null;
                    tick?.Invoke();
                }
                yield return Hold(Vector2.zero,.16f);
                Check(Vector2.Distance(target,Position)<=.20f,$"actual walking capsule reached {goal.x:F2},{goal.z:F2}, position={Position}");
            }

            IEnumerator DoorRoute(string id,string label,Vector3 normal,Vector3 outer,Vector3 inner,
                Vector3 cameraStation,Vector3 cameraTarget,Vector3? innerNear=null,Vector3? outerNear=null)
            {
                var door=doors.SingleOrDefault(d=>d.DoorId==id);
                Check(door,"runtime door "+id);
                if(!door)yield break;
                // Setup is only on a safe side; the crossings themselves are normal Walk input.
                yield return Place(outer.x,outer.z,0,outer.y);
                walker.SetOrbit(0,8,2.1f);
                yield return Hold(Vector2.zero,2f);
                Physics.SyncTransforms();
                Check(Mathf.Abs(door.Angle)<.15f && DoorBlocked(door,normal),id+" closed leaf physically blocks doorway");
                if(id!="SAUL_ENTRY")Check(OpaqueClosure(door,normal),id+" actual opaque door/frame geometry seals side and top seams");
                yield return Capture(label+"_Closed",cameraStation,cameraTarget,65);
                var oldGlass=entryPane.Glass.bounds.center;
                var oldPrint=entryPane.Lettering[0].bounds.center;
                var doorCentre=door.ClosedCenter;
                // Keep recording through the actual walk; save an open frame before the spring returns.
                float peak=0;bool openPicture=false;
                IEnumerator Cross(Vector3 dest,bool visual)
                {
                    var target=new Vector2(dest.x,dest.z);
                    for(float timeout=3+Vector2.Distance(target,Position)*1.6f;
                        timeout>0 && Vector2.Distance(target,Position)>.13f;timeout-=Step)
                    {
                        InputVector=(target-Position).normalized;
                        yield return null;
                        peak=Mathf.Max(peak,Mathf.Abs(door.Angle));
                        if(visual && !openPicture && Mathf.Abs(door.Angle)>=Mathf.Abs(door.OpenAngle)*.82f && !DoorBlocked(door,normal))
                        {
                            openPicture=true;
                            if(id=="SAUL_ENTRY")
                                Check(Vector3.Distance(oldGlass,entryPane.Glass.bounds.center)>.35f &&
                                    Vector3.Distance(oldPrint,entryPane.Lettering[0].bounds.center)>.35f,
                                    "entry glass and its printed lettering both actually move with opening leaf");
                            InputVector=Vector2.zero;
                            yield return Capture(label+"_Open",cameraStation,cameraTarget,65);
                        }
                    }
                    yield return Hold(Vector2.zero,.16f);
                    Check(Vector2.Distance(target,Position)<=.20f,$"{id} walk actually reached {dest.x:F2},{dest.z:F2} at {Position}");
                }
                if(outerNear.HasValue)yield return Cross(outerNear.Value,true);
                if(innerNear.HasValue)yield return Cross(innerNear.Value,true);
                yield return Cross(inner,true);
                Check(peak>=Mathf.Abs(door.OpenAngle)*.82f && openPicture &&
                    Vector3.Dot(transform.position-doorCentre,normal)>.30f,
                    $"{id} opened from first side and avatar crossed leaf: peak={peak:F1}");
                yield return Hold(Vector2.zero,2.0f);
                Physics.SyncTransforms();
                Check(Mathf.Abs(door.Angle)<.15f && DoorBlocked(door,normal),id+" auto-closes when first side clears sweep");
                if(id=="SAUL_SECRETARY")
                    yield return Capture("07_Secretary_Workspace",W(4.95f,1.62f,-3.62f),W(4.85f,1.02f,-1.2f),68);
                if(id=="SAUL_ENTRY")
                {
                    // New front door to the study aisle; no setup teleport between rows.
                    yield return WalkTo(W(0,.08f,-3.85f));
                    yield return WalkTo(W(0,.08f,.15f));
                    yield return WalkTo(W(0,.08f,-3.85f));
                    yield return WalkTo(inner);
                }
                peak=0;
                if(innerNear.HasValue)yield return Cross(innerNear.Value,false);
                if(outerNear.HasValue)yield return Cross(outerNear.Value,false);
                yield return Cross(outer,false);
                Check(peak>=Mathf.Abs(door.OpenAngle)*.82f &&
                    Vector3.Dot(transform.position-doorCentre,normal)<-.30f,
                    $"{id} opens from reverse side, actual capsule exits: peak={peak:F1}");
                yield return Hold(Vector2.zero,2.0f);
                Physics.SyncTransforms();
                Check(Mathf.Abs(door.Angle)<.15f && DoorBlocked(door,normal),id+" returned to real closed barrier");
                if(id!="SAUL_ENTRY")Check(OpaqueClosure(door,normal),id+" side/top seam remains light-tight after both crossings");
                else Check(Vector3.Distance(oldGlass,entryPane.Glass.bounds.center)<.015f &&
                    Vector3.Distance(oldPrint,entryPane.Lettering[0].bounds.center)<.015f,
                    "entry glass and print return to their exact closed pose");
            }
            yield return DoorRoute("SAUL_ENTRY","01_Entry",Vector3.forward,W(-4.88f,.10f,-7.55f),W(-4.0f,.08f,-3.55f),
                W(-6.25f,1.65f,-9.3f),W(-4.45f,1.42f,-5.5f),W(-4.88f,.08f,-4.0f));
            yield return DoorRoute("SAUL_STUDY","03_Study",Vector3.forward,W(0,.08f,-.35f),W(0,.08f,3.85f),
                W(.05f,1.65f,-1.1f),W(0,1.33f,1.55f),W(0,.08f,2.4f));
            yield return DoorRoute("SAUL_SECRETARY","05_Secretary",Vector3.right,W(1.8f,.08f,-3.85f),W(4.95f,.08f,-1.88f),
                W(1.95f,1.66f,-3.0f),W(3.75f,1.25f,-4.5f),W(4.60f,.08f,-4.5f),W(2.85f,.08f,-4.5f));

            // Probe actual horizontal contact on solid furniture using the walking
            // capsule, rather than calling the desk/seat colliders directly.
            IEnumerator FurnitureContact(string name,Vector3 from,Vector3 aim)
            {
                var collider=FindSolid(name);
                Check(Live(collider),"furniture contact target "+name);
                if(!collider)yield break;
                yield return Place(from.x,from.z,0,from.y);
                walker.SetOrbit(0,8,2.1f);
                Vector2 goal=new Vector2(aim.x,aim.z),begin=Position;
                for(float t=0;t<1.10f;t+=Step)
                {
                    InputVector=(goal-Position).normalized;
                    yield return null;
                }
                yield return Hold(Vector2.zero,.15f);
                var body=GetComponent<CharacterController>();
                var testPoint=transform.position+Vector3.up*.45f;
                var near=collider.ClosestPoint(testPoint);
                float horizontal=Vector2.Distance(new Vector2(near.x,near.z),new Vector2(testPoint.x,testPoint.z));
                Check(Vector2.Distance(begin,Position)>.14f && Vector2.Distance(goal,Position)>.25f &&
                    horizontal>=body.radius-.075f && horizontal<=body.radius+.15f,
                    $"capsule blocked by {name}: moved={Vector2.Distance(begin,Position):F2}m clearance={horizontal:F2}m r={body.radius:F2}m");
            }
            yield return FurnitureContact("RowSeatsFront",W(-1.62f,.08f,-4.10f),W(-1.62f,.08f,-4.89f));
            yield return FurnitureContact("RowSeatsCenterRightB",W(1.60f,.08f,-1.74f),W(1.60f,.08f,-2.50f));
            yield return FurnitureContact("StaffCounter",W(4.95f,.08f,-1.88f),W(4.03f,.08f,-1.88f));

            // Match the supplied photographs: a high reception corner looks toward
            // the front six blind-covered panes and side cashier, and the central
            // round window looks back over the desk to the study entrance.
            yield return Capture("08_Reception_Reference",W(-4.78f,3.33f,.92f),W(.6f,.68f,-2.72f),68);
            yield return Capture("09_Reception_Desk_Seams",W(-3.6f,1.69f,-3.85f),W(3.75f,1.79f,-1.67f),80);
            yield return Capture("10_Study_From_Central_Round_Window",W(0,3.04f,8.64f),W(0,1.65f,1.55f),64);
            yield return Capture("11_Front_Glass_Before",W(-.7f,1.85f,-16f),W(-.7f,2.35f,-5.5f),73);
            walker.menu.Clock.SkipTo(date.AddDays(1).AddHours(1));
            yield return Hold(Vector2.zero,1f);
            Check(walker.Sky.Moon.y>0,"night canopy/roof-sign evidence uses actual nighttime");
            yield return Capture("15_Front_Night_Reference",W(-8.8f,1.6f,-14.5f),W(-.7f,3.0f,-5.2f),68);
            walker.menu.Clock.SkipTo(date.AddDays(1).AddHours(14));
            yield return Hold(Vector2.zero,1f);

            // Only marked pane renderers (and the art stuck to their own glass)
            // may disappear. Every initially live opaque frame stays enabled.
            var fragile=new HashSet<MeshRenderer>(panes.Select(p=>p.Glass).Concat(panes.SelectMany(p=>p.Lettering)));
            var fixedRenderers=rr.Where(r=>Visible(r) && !fragile.Contains(r)).ToArray();
            var fixedColliders=solids.Where(c=>Live(c) && !panes.Any(p=>c==p.Query || c==p.Movement)).ToArray();
            var shotPanes=new HashSet<SaulOfficePane>();
            var wheel=walker.menu.Wheel;
            wheel.Begin();wheel.Point(Vector2.one*4f);wheel.End(true);
            IEnumerator ShootPane(string id,Vector3 outward,bool inside,bool picture=false)
            {
                var pane=panes.SingleOrDefault(p=>p.Query.name.EndsWith(id,StringComparison.Ordinal));
                Check(pane,"find the authored independent target "+id);
                if(!pane)yield break;
                var point=pane.Query.bounds.center;
                Check(Mathf.Abs(Vector3.Dot(outward,PaneNormal(pane)))>.98f,id+" uses correct reoriented pane normal");
                var pos=point+outward*2.50f;
                float yaw=Mathf.Atan2(-outward.x,-outward.z)*Mathf.Rad2Deg;
                walker.TestAim=false;
                yield return Place(pos.x,pos.z,yaw,inside?.08f:0f);
                walker.SetOrbit(yaw,10,2.38f);
                walker.TestAim=true;
                yield return Hold(Vector2.zero,.60f);
                yield return GlassAmmo();
                yield return AimAtVisiblePoint(point,id);
                if(!centered)yield break;
                var ray=cam.ViewportPointToRay(new Vector3(.5f,.5f));
                bool actual=Physics.Raycast(ray,out var before,9f,1<<Revolver.TargetLayer,QueryTriggerInteraction.Ignore)
                    && before.collider==pane.Query;
                Check(actual,$"actual player reticle reaches {id}: {(before.collider?before.collider.name:"clear")}");
                if(!actual)yield break;
                yield return PlayerFire(pane.Query.name); // normal fire input -> muzzle/aim resolution -> actual shot handler
                yield return Hold(Vector2.zero,.65f);
                shotPanes.Add(pane);
                Physics.SyncTransforms();
                Check(pane.IsBroken && !Live(pane.Query) && !Live(pane.Movement) && !Visible(pane.Glass) &&
                    pane.Lettering.All(r=>!Visible(r)),id+" actual shot removes only that glass, movement slab and its own printed letters");
                Check(panes.All(p=>shotPanes.Contains(p)?
                    p.IsBroken && !Live(p.Query) && !Live(p.Movement) && !Visible(p.Glass):
                    !p.IsBroken && Live(p.Query) && Live(p.Movement) && Visible(p.Glass) && p.Lettering.All(Visible)),
                    id+" other glazing sections and their own lettering stay intact");
                Check(fixedRenderers.All(Visible) && fixedColliders.All(Live),
                    id+" surrounding opaque frames, door hardware, partitions, colliders and furniture remain intact");
                Check(!NearPaneRay(pane,point,outward,1<<Revolver.TargetLayer,pane.Query) &&
                    !NearPaneRay(pane,point,outward,1,pane.Movement),id+" physical/query opening is now clear of this pane");
                walker.TestAim=false;
                if(picture)
                {
                    if(id.Contains("RECEPTION"))yield return Capture("14_Secretary_Glass_After",W(1.0f,1.66f,-1.73f),W(3.75f,1.71f,-1.73f),72);
                    else yield return Capture("12_Front_One_Pane_After",W(-.7f,1.85f,-16f),W(-.7f,2.35f,-5.5f),73);
                }
            }

            try
            {
                // All 39 panes had two-sided solid and query checks above.
                // Four actual pistol shots: central new lettering, separate OPEN,
                // the repositioned printed door and one side cashier pane.
                yield return ShootPane("SAUL_R04_LOW",Vector3.back,false,true);
                yield return ShootPane("SAUL_R02_LOW",Vector3.back,false);
                yield return ShootPane("SAUL_ENTRY_LEAF",Vector3.back,false);
                yield return ShootPane("SAUL_RECEPTION_02",Vector3.left,true,true);
                Check(shotPanes.Count==4 && panes.Count(p=>p.IsBroken)==4,"exactly four real pistol shots broke exactly four independent panes");
                yield return Capture("13_Front_Glass_After",W(0,1.85f,-15.0f),W(0,1.65f,-5.5f),77);
                // The glass door itself must still work after losing its pane.
                walker.TestAim=false;wheel.FreeHand();
                var entry=doors.SingleOrDefault(d=>d.DoorId=="SAUL_ENTRY");
                if(entry)
                {
                    yield return Place(centre.x-4.88f,centre.z-7.55f,0,.10f);
                    walker.SetOrbit(0,8,2.1f);
                    float peak=0;
                    yield return WalkTo(W(-4.88f,.08f,-4.0f),()=>peak=Mathf.Max(peak,Mathf.Abs(entry.Angle)));
                    yield return WalkTo(W(-4.0f,.08f,-3.55f),()=>peak=Mathf.Max(peak,Mathf.Abs(entry.Angle)));
                    yield return Hold(Vector2.zero,2f);
                    Check(peak>50 && Mathf.Abs(entry.Angle)<.15f && transform.position.z>centre.z-3.8f,
                        $"glass-free leaf retains actual hinge motion and auto-return; peak={peak:F1}");
                }
            }
            finally
            {
                walker.TestAim=walker.TestFire=walker.TestReload=false;
                walker.TestLook=InputVector=Vector2.zero;
            }
            Debug.Log($"SAUL OFFICE PLAYER complete. Passed = {!failed}; evidence={folder}");
            Application.Quit(failed?1:0);
        }
    }
}
