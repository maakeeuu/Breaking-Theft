using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace ABQ
{
    // Opt-in regression using the real input path and character controller.
    // Isolated fixture scene is disposed, no modifications to authoring assets.
    public sealed partial class Probe
    {
        IEnumerator WorldActingOnly()
        {
            var args=Environment.GetCommandLineArgs();
            int i=Array.IndexOf(args,"-worldActingOutput");
            string run=i>=0&&i+1<args.Length?Path.GetFullPath(args[i+1]):Path.Combine(folder,"WorldActing-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmssfff"));
            var root=Path.GetFullPath(Path.Combine(Application.dataPath,"../../.."))+Path.DirectorySeparatorChar;
            if(!run.StartsWith(root,StringComparison.OrdinalIgnoreCase)||Directory.Exists(run))
            {
                Check(false,"World acting evidence output outside dedicated VEX tree or already exists");
                Application.Quit(1);yield break;
            }
            Directory.CreateDirectory(run);folder=run;
            if(Array.IndexOf(args,"-phaseJesse")>=0){var cast=GetComponent<Cast>();cast.SwitchTo(true);yield return null;Check(cast.IsJesse,"Jesse actual mesh bound for world actions");}
            var body=GetComponent<CharacterController>();var motion=GetComponent<WalterMotion>();
            var lab=new AnimationLabCourse();
            var fixtures=new GameObject("World action QA fixtures");
            var shader=Shader.Find("HDRP/Lit");
            var marker=new Material(shader){name="QA physical fixture"};
            marker.SetColor("_BaseColor",new Color(.23f,.58f,.67f,1));
            GameObject Box(string id,Vector3 p,Vector3 s)
            {
                var o=GameObject.CreatePrimitive(PrimitiveType.Cube);
                o.name=id;o.transform.SetParent(fixtures.transform,false);
                o.transform.position=p;o.transform.localScale=s;
                o.GetComponent<MeshRenderer>().sharedMaterial=marker;
                Physics.SyncTransforms();return o;
            }
            void Remove(GameObject obj){obj.SetActive(false);Destroy(obj);Physics.SyncTransforms();}
            bool Stand(Vector3 estimate,out Vector3 p)
            {
                p=estimate;var radius=body.radius;
                if(!Physics.Raycast(estimate+Vector3.up*.27f,Vector3.down,out var hit,.80f,1,QueryTriggerInteraction.Ignore) ||
                    hit.normal.y<.80f)return false;
                p=hit.point;
                return !Physics.CheckCapsule(p+Vector3.up*(radius+.05f),p+Vector3.up*(body.height-radius+.03f),
                    radius-.025f,1,QueryTriggerInteraction.Ignore);
            }
            IEnumerator Stage(Vector3 feet,float yaw)
            {
                walker.TestGait=GroundGait.Walk;
                yield return Place(feet.x,feet.z,yaw,feet.y);
                walker.SetOrbit(0,10,2.4f);
                yield return Hold(Vector2.zero,.25f);
            }
            IEnumerator TapE()
            {
                UseHatch=true;yield return null;UseHatch=false;
            }
            Vector3 at=lab.Origin;

            IEnumerator Traverse(string name,float x,float depth,bool elevated,bool blockedCase)
            {
                // Out-of-the-way flat pad in the opt-in lab. The obstacle is static,
                // all collision queries see the same visible boxes.
                var obstacle=Box(name+" physical obstacle",at+new Vector3(x,.26f,32),new Vector3(1.7f,.52f,depth));
                GameObject blocker=null;
                float near=32-depth*.5f;
                if(blockedCase)
                    blocker=Box("Blocked landing",at+new Vector3(x,.91f,32+depth*.5f+.45f),new Vector3(1.8f,1.82f,.35f));
                yield return Stage(at+new Vector3(x,0,near-.68f),0);
                Check(body.isGrounded,name+" real supported start");
                if(!blockedCase)PhaseIIFilm.Mark(12,true,name);
                Vector3 start=transform.position;
                float clock=0,peak=0,peakY=start.y;int active=0;bool kind=false,captured=false;var loaded=new System.Collections.Generic.List<float>(160);var other=new System.Collections.Generic.List<float>(160);
                var clothing=GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(s=>s.enabled&&s.gameObject.activeInHierarchy&&s.sharedMesh&&(s.name=="Tailoring"||s.name=="JPJeans"||s.sharedMesh.name=="Tailoring"||s.sharedMesh.name=="JPJeans"));
                var joints=transform.Find("Walter").GetComponentsInChildren<Transform>(true);
                var kl=Array.Find(joints,b=>b.name=="WW_KneeL");var kr=Array.Find(joints,b=>b.name=="WW_KneeR");
                var solidBounds=obstacle.GetComponent<BoxCollider>().bounds;var solidLo=solidBounds.min;var solidHi=solidBounds.max;var baked=(!blockedCase&&clothing)?new Mesh():null;
                var verts=new System.Collections.Generic.List<Vector3>(122000);
                var csv=new System.Text.StringBuilder("frame,utc_ms,progress,palm_load,palm_error_m,palm2_load,palm2_error_m,kneeL_inside_m,kneeR_inside_m,baked_solid_max_m,source_vertices_inside_3cm,worst_vertex_id,worst_x,worst_y,worst_z,material,dominant_bone,closest_joint\n");
                float peakClip=0,nextBake=0;int samplesOver=0,samplesBake=0;
                BoneWeight[] readWeights=clothing&&clothing.sharedMesh.isReadable?clothing.sharedMesh.boneWeights:null;
                Transform[] palette=clothing?clothing.bones:null;Material[] mats=clothing?clothing.sharedMaterials:null;int[] group=null;
                string Dominant(int id){if(id<0||readWeights==null||id>=readWeights.Length)return "unavailable";var bw=readWeights[id];int j=bw.boneIndex0;float best=bw.weight0;if(bw.weight1>best){best=bw.weight1;j=bw.boneIndex1;}if(bw.weight2>best){best=bw.weight2;j=bw.boneIndex2;}if(bw.weight3>best)j=bw.boneIndex3;return j>=0&&j<palette.Length&&palette[j]?palette[j].name:"unbound";}
                float Depth(Vector3 p){if(p.x<solidLo.x||p.x>solidHi.x||p.y<solidLo.y||p.y>solidHi.y||p.z<solidLo.z||p.z>solidHi.z)return 0;return Mathf.Min(Mathf.Min(p.x-solidLo.x,solidHi.x-p.x),Mathf.Min(Mathf.Min(p.y-solidLo.y,solidHi.y-p.y),Mathf.Min(p.z-solidLo.z,solidHi.z-p.z)));}
                InputVector=Vector2.up;Jump=true;
                while(clock<1.78f)
                {
                    yield return null;
                    Jump=false;
                    clock+=Step;
                    bool advancing=walker.WorldTraversalActive;
                    if(advancing)
                    {
                        active++;kind=walker.TraversalMantle;
                        // Sample actual deformed clothing periodically, not its desired contacts.
                        float clip=float.NaN;int inside=0,worst=-1;var worstPoint=Vector3.zero;string matName="",nearest="";
                        if(baked && clock>=nextBake){nextBake=clock+.042f;clothing.BakeMesh(baked);verts.Clear();baked.GetVertices(verts);
                            if(group==null){group=new int[verts.Count];for(int mi=0;mi<baked.subMeshCount;mi++)foreach(int id in baked.GetIndices(mi))group[id]=mi;}
                            var mat=clothing.transform.localToWorldMatrix;clip=0;
                            for(int vi=0;vi<verts.Count;vi++){var vp=mat.MultiplyPoint3x4(verts[vi]);float depthInside=Depth(vp);if(depthInside>clip){clip=depthInside;worst=vi;worstPoint=vp;}if(depthInside>.03f)inside++;}
                            if(worst>=0){int mi=group[worst];matName=mi>=0&&mi<mats.Length&&mats[mi]?mats[mi].name.Replace(",",";"):"unknown";float best=float.PositiveInfinity;foreach(var j in joints){if(!j.name.StartsWith("WW_",StringComparison.Ordinal))continue;float sq=(j.position-worstPoint).sqrMagnitude;if(sq<best){best=sq;nearest=j.name;}}}
                            samplesBake++;if(clip>.035f)samplesOver++;peakClip=Mathf.Max(peakClip,clip);}
                        csv.AppendLine(FormattableString.Invariant($"{Time.frameCount},{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()},{walker.TraversalProgress:F4},{motion.TraversalPalmLoad:F4},{motion.TraversalPalmError:F4},{motion.TraversalSecondPalmLoad:F4},{motion.TraversalSecondPalmError:F4},{(kl?Depth(kl.position):float.NaN):F4},{(kr?Depth(kr.position):float.NaN):F4},{clip:F4},{inside},{worst},{worstPoint.x:F4},{worstPoint.y:F4},{worstPoint.z:F4},{matName},{Dominant(worst)},{nearest}"));
                        if(motion.TraversalPalmLoad>.95f)loaded.Add(motion.TraversalPalmError);if(motion.TraversalSecondPalmLoad>.95f)other.Add(motion.TraversalSecondPalmError);
                        peak=Mathf.Max(peak,walker.TraversalProgress);
                        peakY=Mathf.Max(peakY,transform.position.y);
                        // No second player motor drives us off the completed
                        // landing as the traversal reaches its handoff frame.
                        InputVector=Vector2.zero;
                        if(!captured&&peak>.35f){captured=true;yield return new WaitForEndOfFrame();SaveFrame(name+"_Contact");}
                    }
                    else if(active>0)break;
                    else if(blockedCase)InputVector=Vector2.zero;
                }
                InputVector=Vector2.zero;Jump=false;
                yield return Hold(Vector2.zero,.55f);
                float rise=transform.position.y-at.y,travel=transform.position.z-start.z;
                Debug.Log($"ABQ WORLD ACTING {name} activeFrames={active} kind={kind} peak={peak:F3} maxY={peakY-at.y:F3} landingRise={rise:F3} travel={travel:F3}");
                if(blockedCase)
                    Check(active==0&&!walker.WorldTraversalActive,name+" blocked end refused context action; ordinary jump allowed");
                else
                {
                    Check(active>=4&&kind==elevated&&peak>.82f,name+" actual phased "+(elevated?"mantle":"vault"));
                    float targetZ=at.z+32+(elevated?-depth*.5f+.31f:depth*.5f+.27f);
                    Check(!walker.WorldTraversalActive&&body.isGrounded&&body.enabled&&transform.position.z>=targetZ-.10f&&
                        Mathf.Abs(rise-(elevated?.52f:0))<.17f,name+" supported physical landing and controller released");
                    yield return Snap(name+"_Landing");
                }
                if(!blockedCase){loaded.Sort();other.Sort();float P95(System.Collections.Generic.List<float> a)=>a.Count==0?float.NaN:a[Mathf.Clamp(Mathf.CeilToInt(.95f*a.Count)-1,0,a.Count-1)];
                    Debug.Log(FormattableString.Invariant($"PHASEII_HAND {name} fullPalmSamples={loaded.Count} p95ErrorM={P95(loaded):F4} max={((loaded.Count>0)?loaded[loaded.Count-1]:float.NaN):F4} secondSamples={other.Count} secondP95={P95(other):F4}"));}
                if(!blockedCase){
                    File.WriteAllText(Path.Combine(run,name+"-actual-contact.csv"),csv.ToString());
                    Debug.Log(FormattableString.Invariant($"PHASEII_MESH {name} visibleSkin={(clothing?clothing.name:"missing")} measured={samplesBake} samplesOver35mm={samplesOver} peakInsideClosedBlockM={peakClip:F4}"));
                    if(PhaseIIFilm.Active)Check(baked&&samplesBake>=3,name+" independent baked clothing witness present");
                    PhaseIIFilm.Mark(12,false,name);
                }
                if(baked)Destroy(baked);
                Remove(obstacle);if(blocker)Remove(blocker);
            }
            PhaseIIReviewCamera observer=null;
            float oldFov=walker.view.fieldOfView;
            if(PhaseIIFilm.Active){observer=walker.view.gameObject.AddComponent<PhaseIIReviewCamera>();observer.subject=transform;observer.cam=walker.view;observer.yaw=80;observer.distance=4.4f;observer.lens=40;observer.bone=transform.Find("Walter").GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name=="WW_Hips");observer.raise=.03f;}
            try
            {
                yield return Traverse("Vault",-15,.23f,false,false);
                yield return Traverse("Mantle",-11,1.5f,true,false);
                if(observer){observer.follow=false;walker.view.fieldOfView=oldFov;}
                yield return Traverse("BlockedVault",-7,.23f,false,true);

                var site=GameObject.Find("Jesse Pinkman house site");
                Check(site!=null,"real Jesse landmark loaded");
                if(site)
                {
                    // Independent source model measurements: centre and front
                    // established from the original author script for each chair.
                    var candidates=new[]{
                        (id:"COL_LivingSofa",front:Vector3.forward,depth:.88f,seat:.52f),
                        (id:"COL_LivingArmchair",front:Vector3.left,depth:.82f,seat:.52f),
                        (id:"COL_FamilySofa",front:Vector3.forward,depth:.94f,seat:.52f),
                        (id:"COL_FamilyChair",front:Vector3.right,depth:.90f,seat:.52f),
                        (id:"COL_TowerChair",front:Vector3.forward,depth:.51f,seat:.5445f),
                        (id:"COL_NorthBedroomChair",front:Vector3.back,depth:.51f,seat:.5445f),
                        (id:"COL_MasterDeskChair",front:Vector3.back,depth:.51f,seat:.5445f),
                        (id:"COL_DiningChairW0",front:Vector3.right,depth:.51f,seat:.5445f),
                        (id:"COL_DiningChairE1",front:Vector3.left,depth:.51f,seat:.5445f)};
                    bool rested=false;
                    foreach(var c in candidates)
                    {
                        var proxy=site.GetComponentsInChildren<BoxCollider>().FirstOrDefault(b=>b.name==c.id);
                        if(!proxy)continue;
                        var b=proxy.bounds;Vector3 facing=site.transform.TransformDirection(c.front);
                        Vector3 estimate=b.center+facing*(c.depth*.5f+body.radius+.15f);
                        estimate.y=b.min.y+.05f;
                        if(!Stand(estimate,out var p))continue;
                        float facingYaw=Mathf.Atan2(facing.x,facing.z)*Mathf.Rad2Deg;
                        yield return Stage(p,facingYaw+180);
                        walker.SetOrbit(facingYaw+138,13,2.4f);
                        PhaseIIFilm.Mark(13,true);
                        yield return TapE();
                        // Real entry includes the 180-degree alignment before the
                        // controlled sit. Sample its completed pose, not a fixed
                        // early point, with a hard gameplay-time timeout.
                        float seatingSeconds=0;
                        while(walker.WorldSeatActive&&!walker.menu.FurniturePhoneAllowed&&seatingSeconds<2.8f)
                        {yield return null;seatingSeconds+=Step;}
                        Debug.Log($"ABQ WORLD ACTING tried {c.id} active={walker.WorldSeatActive} full={walker.menu.FurniturePhoneAllowed} grounded={body.isGrounded} seconds={seatingSeconds:F2}");
                        if(!walker.WorldSeatActive)continue;
                        var pelvis=GetComponentsInChildren<Transform>().FirstOrDefault(t=>t.name=="WW_Hips");
                        Check(body.enabled&&body.isGrounded&&walker.menu.FurniturePhoneAllowed&&pelvis!=null,
                              c.id+" real E seated on supported stance");
                        if(pelvis)
                        {
                            float gap=pelvis.position.y-(b.min.y+c.seat);
                            Vector3 v=pelvis.position-b.center;v.y=0;
                            Check(gap>=.015f&&gap<.24f&&v.magnitude<b.extents.magnitude,
                                c.id+" pelvis on actual cushion, not collider top gap="+gap.ToString("F3"));
                        }
                        var ankles=GetComponentsInChildren<Transform>().Where(t=>t.name=="WW_FootL"||t.name=="WW_FootR").ToArray();
                        foreach(var foot in ankles)
                        {
                            float lift=foot.position.y-transform.position.y;
                            float ahead=Vector3.Dot(foot.position-b.center,facing);
                            Check(lift>=.025f&&lift<=.19f&&ahead>=c.depth*.5f-.025f,
                                c.id+" "+foot.name+" ankle above floor and outside seat front lift="+lift.ToString("F3")+" ahead="+ahead.ToString("F3"));
                        }
                        Check(ankles.Length==2,"two actual foot joints measured");
                        walker.SetOrbit(facingYaw+138,13,2.3f);
                        yield return Snap("Furniture_Seated");
                        walker.SetOrbit(facingYaw+58,12,2.0f);
                        yield return Snap("Furniture_Seated_Side");
                        walker.SetOrbit(facingYaw+138,13,2.3f);
                        walker.menu.TestPhoneKey=KeyCode.P;
                        yield return Hold(Vector2.zero,.80f);
                        Check(walker.menu.Phone.Open&&walker.menu.Phone.Raised&&walker.WorldSeatActive,
                              "seated phone permitted only in supported seated state");
                        yield return Snap("Furniture_Handset");
                        walker.menu.TestPhoneKey=KeyCode.P;
                        yield return Hold(Vector2.zero,.65f);
                        yield return TapE();yield return Hold(Vector2.zero,1.02f);
                        Check(!walker.WorldSeatActive&&body.enabled&&body.isGrounded&&!walker.menu.HandsBusy,
                              c.id+" E rise returns normal movement authority");
                        if(walker.WorldSeatActive)break;
                        rested=true;
                        yield return Snap("Furniture_Standing");PhaseIIFilm.Mark(13,false);
                        break;
                    }
                    Check(rested,"at least one actual authored furniture interaction completed");

                    // A normal walk through a real existing landmark door.
                    var door=site.GetComponentsInChildren<SaulOfficeDoor>().FirstOrDefault(d=>d.DoorId=="JESSE_FRONT");
                    if(door)
                    {
                        Vector3 along=door.ClosedCenter-door.transform.position;along.y=0;along.Normalize();
                        Vector3 normal=Vector3.Cross(Vector3.up,along);
                        Vector3 lane=door.ClosedCenter+along*door.Width*.19f;
                        bool mounted=Stand(lane+normal*.97f,out var from)&&Stand(lane-normal*.97f,out _);
                        if(!mounted){normal=-normal;mounted=Stand(lane+normal*.97f,out from);}
                        Check(mounted,"Jesse front door real approach");
                        if(mounted)
                        {
                            float angle=Mathf.Atan2(-normal.x,-normal.z)*Mathf.Rad2Deg;
                            yield return Stage(from,angle);PhaseIIFilm.Mark(14,true);
                            // From the outdoor approach side, look diagonally into the room; actual
                            // character remains controlled relative to orbit 0 as in the original route.
                            if(observer){observer.follow=true;observer.fixedTarget=false;observer.clearSight=true;observer.yaw=angle+167;observer.distance=3.25f;observer.lens=48;}
                            float maxReach=0,peakSwing=0;int reachableFrames=0;
                            Vector3 first=default,last=default;
                            InputVector=new Vector2(-normal.x,-normal.z);
                            for(float t=0;t<3.0f;t+=Step)
                            {
                                yield return null;peakSwing=Mathf.Max(peakSwing,Mathf.Abs(door.Angle));
                                if(motion.Reach>.12f&&Vector3.Distance(motion.ReachTarget,door.transform.position)<2.1f)
                                {
                                    if(reachableFrames++==0)first=motion.ReachTarget;
                                    last=motion.ReachTarget;maxReach=Mathf.Max(maxReach,motion.Reach);
                                }
                                if(Vector3.Dot(transform.position-lane,-normal)>.70f)break;
                            }
                            InputVector=Vector2.zero;
                            yield return Hold(Vector2.zero,.30f);
                            Debug.Log($"ABQ WORLD ACTING door peak={peakSwing:F1} reach={maxReach:F2} frames={reachableFrames} targetDelta={Vector3.Distance(first,last):F3}");
                            Check(peakSwing>60&&reachableFrames>=2&&maxReach>.20f&&Vector3.Distance(first,last)>.02f,
                                  "real moving hinge with moving reachable hand contact");
                            Check(Vector3.Dot(transform.position-lane,-normal)>.35f&&body.isGrounded,"door remains passable");
                            yield return Snap("Door_After");PhaseIIFilm.Mark(14,false);
                            if(observer){observer.follow=false;walker.view.fieldOfView=oldFov;}
                        }
                    }
                    else Check(false,"real Jesse front door unavailable");
                }

                // Reuse the actual physical ring and normal E approach path.
                yield return Stage(new Vector3(-.41f,0,-1.23f),0);
                TakeKeys=true;yield return null;TakeKeys=false;
                yield return Hold(Vector2.zero,1.0f);
                Check(walker.Keys.Owned,"existing physical key pickup");
                if(walker.Keys.Owned)
                {
                    walker.Keys.Pocket();
                    var car=walker.Car;var r=Quaternion.Euler(0,car.Heading,0);
                    var blocker=Box("Mesa real swing obstruction",car.Position+r*new Vector3(-1.58f,1.05f,.52f),new Vector3(.20f,.30f,.20f));
                    yield return Stage(new Vector3(8.92f,0,-12.67f),-90);
                    yield return TapE();yield return Hold(Vector2.zero,.50f);
                    Check(!car.Occupied&&body.enabled,"real E rejected with obstruction in driver's door swing");
                    yield return Snap("Mesa_Blocked");
                    Remove(blocker);
                    // Do not change the vehicle or its driving camera. This opt-in witness stays
                    // outside the actual driver's sill, even when the ordinary car boom goes rear.
                    if(observer){observer.fixedTarget=true;observer.worldTarget=car.Position+r*new Vector3(-.72f,.98f,.30f);observer.raise=0;observer.clearSight=false;observer.yaw=car.Heading-102;observer.elevation=8;observer.distance=4.05f;observer.lens=38;observer.follow=true;}
                    yield return Hold(Vector2.zero,.25f);
                    PhaseIIFilm.Mark(16,true);
                    yield return TapE();yield return Hold(Vector2.zero,1.9f);
                    Check(car.Seated&&walker.Keys.InIgnition,"real E enters and inserts original ring when obstruction removed");
                    yield return Snap("Mesa_Unblocked");
                    if(car.Seated)
                    {
                        yield return TapE();yield return Hold(Vector2.zero,1.75f);
                        Check(!car.Occupied&&body.enabled,"real E exits and returns controller after cleared swing");
                    }
                }
                PhaseIIFilm.Mark(16,false);
                Debug.Log("ABQ WORLD ACTING evidence="+run+" complete Passed = "+!failed);
            }
            finally
            {
                InputVector=Vector2.zero;Jump=UseHatch=TakeKeys=false;
                if(observer){observer.enabled=false;Destroy(observer);walker.view.fieldOfView=oldFov;}
                walker.TestGait=GroundGait.Walk;lab.Dispose();Destroy(fixtures);Destroy(marker);
            }
            Application.Quit(failed?1:0);
        }
    }
}
