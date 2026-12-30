using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace ABQ
{
    public sealed partial class Probe
    {
        IEnumerator SchoolRepairHarness()
        {
            // A failed nested IEnumerator must exit the stand-alone player with a
            // failing status, rather than silently abandoning the running probe.
            var stack = new Stack<IEnumerator>();
            stack.Push(SchoolRepairCheck());
            while(stack.Count>0)
            {
                var it=stack.Peek();
                object current=null;
                bool more=false;
                try { more=it.MoveNext(); if(more)current=it.Current; }
                catch(Exception e) { Check(false,"school runtime exception: "+e); yield break; }
                if(!more){stack.Pop();continue;}
                if(current is IEnumerator next){stack.Push(next);continue;}
                yield return current;
            }
        }

        IEnumerator SchoolRepairCheck()
        {
            var site=GameObject.Find("Walter White school site");
            Check(Application.companyName=="ABQ QA" && Application.productName.StartsWith("Breaking Theft QA ",StringComparison.Ordinal),
                "school test isolated from production player profile");
            Check(site && walker && walker.view && SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null,
                "live school site and actual graphics device");
            if(failed)yield break;
            var modes=Environment.GetCommandLineArgs();
            if(Array.IndexOf(modes,"-abqSchoolMissionOnly")>=0){
                yield return walker.menu.CheckSchoolRepair(Check, SchoolStoryView); yield break;
            }
            if(Array.IndexOf(modes,"-abqSchoolDoorsOnly")>=0){
                yield return SchoolDoorPlayCheck.Run(site,GetComponent<CharacterController>(),Check); yield break;
            }
            if(Array.IndexOf(modes,"-abqSchoolGroundOnly")>=0){
                Check(SchoolGroundQA.Run(site),"focused real scene ground");yield break;
            }
            var ground=site.GetComponentsInChildren<Renderer>(true);
            var activeMats=ground.SelectMany(r=>r.sharedMaterials).Where(m=>m).Distinct().ToArray();
            int registered=ground.Count(r=>r is MeshRenderer && r.GetComponent<MeshFilter>());
            int pbr=activeMats.Count(m=>m.shader && m.shader.name=="HDRP/Lit" && m.HasProperty("_BaseColorMap") && m.GetTexture("_BaseColorMap"));
            Check(registered>=1374 && pbr>25,$"authored school geometry and physically-based maps survived standalone packaging: meshes={registered} textured materials={pbr}");
            var parking=ground.FirstOrDefault(r=>r.name.Contains("South circulation lane asphalt",StringComparison.OrdinalIgnoreCase));
            var entrance=site.transform.Find("SchoolEntrance");
            var seat=site.transform.Find("SchoolPrepStand");
            Check(parking && entrance && seat,"school outdoor surface and gameplay stands present");
            if(failed)yield break;
            Vector3 at=parking.bounds.center;
            at.y=parking.bounds.max.y+.025f;
            Vector3 look=entrance.position-at;
            float face=Mathf.Atan2(look.x,look.z)*Mathf.Rad2Deg;
            walker.StageActor(at,face);
            walker.SetOrbit(face,7,2.1f);
            yield return Hold(Vector2.zero,.85f);
            yield return CaptureActualCamera("01_Parking");
            float feet=transform.position.y;
            Check(Mathf.Abs(feet-parking.bounds.max.y)<.22f,$"player settles on rendered parking: feet={feet:F3} rendered={parking.bounds.max.y:F3}");
            MeasureSchoolSoles(_=>parking.bounds.max.y,"parked on visible asphalt",.09f);
            yield return WalkSchoolSteps(site);
            // The independent capsule matrix traverses the same stair we just
            // climbed. Park the real controlled avatar away from those synthetic
            // probes so two QA pedestrians do not block each other at the landing.
            walker.StageActor(at,face);
            Physics.SyncTransforms();
            Check(SchoolGroundQA.Run(site),"authored grade, stairs, floors, road seam and furniture support");
            if(failed)yield break;
            yield return SchoolDoorPlayCheck.Run(site,GetComponent<CharacterController>(),Check);
            if(failed)yield break;
            yield return walker.menu.CheckSchoolRepair(Check, SchoolStoryView);
            if(!failed)yield return CheckSchoolRoomLighting(site);
        }

        void MeasureSchoolSoles(Func<Vector3,float> top,string label,float maxAbove)
        {
            // Independent of the capsule and locomotion prediction: render-pose
            // sole vertices within 32 cm of either foot, in the same world frame
            // as the actual horizontal parking surface.
            var joints=walker.GetComponentsInChildren<Transform>(true);
            var left=joints.FirstOrDefault(b=>b.name=="WW_FootL");
            var right=joints.FirstOrDefault(b=>b.name=="WW_FootR");
            if(!left || !right){Check(false,label+": Walter foot bones not found");return;}
            float gl=float.PositiveInfinity,gr=float.PositiveInfinity;
            int samples=0;
            foreach(var skin in walker.GetComponentsInChildren<SkinnedMeshRenderer>(false))
            {
                if(!skin.enabled || !skin.sharedMesh)continue;
                var mats=skin.sharedMaterials;
                if(!mats.Any(m=>m && m.name.Contains("Sole",StringComparison.OrdinalIgnoreCase)))continue;
                var m=new Mesh();
                try
                {
                    skin.BakeMesh(m);
                    var v=m.vertices;
                    for(int i=0;i<mats.Length && i<m.subMeshCount;i++)
                    {
                        if(!mats[i] || !mats[i].name.Contains("Sole",StringComparison.OrdinalIgnoreCase))continue;
                        foreach(int j in m.GetIndices(i).Distinct())
                        {
                            var w=skin.transform.TransformPoint(v[j]);
                            float dl=(w-left.position).sqrMagnitude,dr=(w-right.position).sqrMagnitude;
                            if(Mathf.Min(dl,dr)>.1024f)continue;
                            float d=w.y-top(w); samples++;
                            if(dl<dr)gl=Mathf.Min(gl,d);else gr=Mathf.Min(gr,d);
                        }
                    }
                }
                finally{UnityEngine.Object.Destroy(m);}
            }
            Check(samples>=10 && gl>=-.04f && gr>=-.04f && Mathf.Min(gl,gr)<maxAbove && Mathf.Max(gl,gr)<maxAbove+.14f,
                $"{label}: actual visible shoe minima left={gl:F3}m right={gr:F3}m vertices={samples}");
        }
        IEnumerator WalkSchoolSteps(GameObject site)
        {
            // Profile measured from the exact G15 cast bay's render triangles;
            // it is deliberately not inferred from a sloped collider. The probe
            // never substitutes a route teleport for normal controller motion.
            var t=site.transform;
            float Top(Vector3 v){
                float z=t.InverseTransformPoint(v).z;
                int tread=Mathf.Clamp(Mathf.CeilToInt((7.65f-z)/.4f),0,6);
                return t.TransformPoint(new Vector3(1,-.60f+.14f*tread,z)).y;
            }
            Vector3 start=t.TransformPoint(new Vector3(1,-.600f,8.2f));
            float heading=t.eulerAngles.y+180f;
            walker.StageActor(start,heading);
            walker.SetOrbit(heading,14,2.1f);
            var prior=walker.TestGait;
            walker.TestGait=GroundGait.Walk;
            yield return Hold(Vector2.zero,.45f);
            yield return CaptureActualCamera("01B_Courtyard_Approach");
            Vector3 initial=transform.position;
            float elapsed=0,peakDrop=0,prevY=initial.y;
            bool mid=false;
            try
            {
                while(t.InverseTransformPoint(transform.position).z>4.86f && elapsed<16f)
                {
                    InputVector=Vector2.up;
                    yield return null;
                    elapsed+=Time.unscaledDeltaTime;
                    peakDrop=Mathf.Max(peakDrop,prevY-transform.position.y);prevY=transform.position.y;
                    if(!mid && t.InverseTransformPoint(transform.position).z<=6.45f)
                    {
                        mid=true;InputVector=Vector2.zero;
                        yield return Hold(Vector2.zero,.75f);
                        walker.SetOrbit(heading-75,13,3.8f);
                        yield return Hold(Vector2.zero,.25f);
                        yield return CaptureActualCamera("02_Actual_Player_Steps");
                        walker.SetOrbit(heading,14,2.1f);
                        MeasureSchoolSoles(Top,"stationary on actual rendered treads",.13f);
                    }
                }
            }
            finally{InputVector=Vector2.zero;walker.TestGait=prior;}
            yield return Hold(Vector2.zero,.55f);
            yield return CaptureActualCamera("02B_Upper_Landing");
            var end=t.InverseTransformPoint(transform.position);
            Check(mid && end.z<5.05f && end.y>.16f && end.y<.34f && peakDrop<.17f,
                $"normal Walter Walk climbs all six visible steps, landing={end.y:F3} progress={start.z-transform.position.z:F3}m greatest drop={peakDrop:F3}m");
            MeasureSchoolSoles(Top,"standing on actual rendered upper landing",.10f);
        }
        IEnumerator CheckSchoolRoomLighting(GameObject site)
        {
            // These are inspection views in the real running HDRP player, not
            // offline source renders or gameplay route evidence. Names/positions
            // refer only to this fictional asset. No grade/exposure is overridden.
            var surfaces=site.GetComponentsInChildren<MeshRenderer>(true);
            MeshRenderer R(string name)=>surfaces.FirstOrDefault(r=>r.name==name);
            var view=walker.view;
            bool walking=walker.enabled;
            var saved=new Pose(view.transform.position,view.transform.rotation);
            float fov=view.fieldOfView; walker.enabled=false;
            try
            {
                IEnumerator Room(string name,string ground,string detail,float fx,float fz,float gazeHeight,float eyeHeight)
                {
                    var plane=R(ground);var focus=R(detail);
                    Check(plane && focus,name+" authored room floor and furnishing present");
                    if(!plane || !focus)yield break;
                    var b=plane.bounds;
                    float h=site.transform.TransformPoint(new Vector3(0,.24f,0)).y;
                    var eye=new Vector3(Mathf.Lerp(b.min.x,b.max.x,fx),h+eyeHeight,Mathf.Lerp(b.min.z,b.max.z,fz));
                    var at=focus.bounds.center; at.y=h+gazeHeight;
                    if(name=="06_Lobby_Inspection")
                    {
                        var foyer=site.transform.Find("SchoolFoyerZone");
                        var target=site.transform.Find("SchoolEntrance");
                        eye=foyer.position-site.transform.forward*1.1f+Vector3.up*eyeHeight;
                        at=target.position+Vector3.up*gazeHeight;
                    }
                    view.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(at-eye));
                    view.fieldOfView=68;
                    yield return new WaitForSecondsRealtime(.58f);
                    var lights=site.GetComponentInChildren<SchoolPracticalLights>();
                    int active=lights?lights.ActiveFixtureCount:0;
                    Check(active>0 && active<=18,name+" practicals enabled locally: "+active);
                    yield return CaptureActualCamera(name);
                }
                yield return Room("06_Lobby_Inspection","INT.Entry hall | speckled flooring","INT.Lobby | entrance mat, gallery seating, plants and faceplates",.5f,.5f,1.05f,1.54f);
                yield return Room("07_Office_Inspection","INT.Principal office | flooring","INT.Principal | walnut writing desk",.17f,.82f,.91f,1.49f);
                yield return Room("08_Fieldhouse_Inspection","INT.Fieldhouse | sprung maple floor and slab","INT.Fieldhouse | scorer table with control unit and rolling ball cart",.31f,.29f,1.65f,1.64f);
                yield return Room("09_Reading_Room_Inspection","INT.Library reading room | flooring","INT.Library | two-tier enamel returns trolley with swivel casters",.16f,.31f,1.02f,1.50f);
                yield return Room("10_Staff_Washroom_Inspection","INT.Ceramic wainscot, border and non-slip mosaic","INT.Wall-hung lavatory",.81f,.82f,.90f,1.51f);
            }
            finally
            {
                view.transform.SetPositionAndRotation(saved.position,saved.rotation);
                view.fieldOfView=fov;walker.enabled=walking;
            }
        }
        IEnumerator SchoolStoryView(string name)
        {
            if(name.StartsWith("04_",StringComparison.Ordinal) || name.StartsWith("05_",StringComparison.Ordinal))
            {
                var physical=GameObject.Find("Walter White school site")?.GetComponentInChildren<SchoolPracticalLights>(true);
                var lamps=physical?physical.fixtures:null;
                int active=lamps?.Count(l=>l && l.isActiveAndEnabled)??0;
                Check(lamps!=null && lamps.Length>0 && active>0 && active<=18 && lamps.All(l=>l && l.shadows==LightShadows.None),
                    $"interior practical lighting awake with bounded light budget: {active}/{lamps?.Length??0}, no dynamic shadow casters");
            }
            yield return CaptureActualCamera(name);
        }
    }
}
