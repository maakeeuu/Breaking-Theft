using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace ABQ
{
    public sealed partial class Probe
    {
        IEnumerator FollowRoute()
        {
            var cam = walker.view;
            float lens = cam.fieldOfView;
            walker.menu.Clock.SkipTo(walker.menu.Clock.Now.Date.AddDays(1).AddHours(14));
            yield return Place(-12,-23,90,Street.Height(new Vector3(-12,0,-23)));
            walker.SetOrbit(90,10,1.9f);
            yield return Hold(Vector2.zero,.8f);
            float still = walker.FollowReach;
            yield return CaptureActualCamera("Rest");
            walker.TestGait = GroundGait.Walk;
            yield return Hold(Vector2.up,1.7f);
            float walk = walker.FollowReach;
            walker.TestGait = GroundGait.Sprint;
            yield return Hold(Vector2.up,2.1f);
            float sprint = walker.FollowReach;
            Check(walk >= still-.01f && sprint > walk+.22f && sprint < 2.6f,
                $"continuous following rest={still:F3} walk={walk:F3} sprint={sprint:F3} speed={walker.GroundActualVelocity.magnitude:F2}");
            yield return CaptureActualCamera("Sprint");
            yield return Hold(Vector2.up,.27f);
            yield return PressJump();
            bool lifted = false;
            float peak = 0;
            var displayed = new WaitForEndOfFrame();
            yield return displayed;
            Vector3 prev = cam.transform.position-transform.position;
            for(float t=0; t<1.6f; t+=Step)
            {
                yield return displayed;
                lifted |= walker.Jumping;
                var delta = cam.transform.position-transform.position;
                if ((delta-prev).magnitude>.25f)Debug.Log($"ABQ FOLLOW dt={Step:F3} pos={transform.position} delta={delta} prev={prev} arm={walker.FollowReach}");
                peak = Mathf.Max(peak,(delta-prev).magnitude);
                prev=delta;
            }
            Check(lifted && !walker.Jumping && peak<.35f,$"jump and settle max relative step {peak:F3}m");
            walker.TestGait = GroundGait.Walk;
            yield return Hold(Vector2.zero,2.1f);
            Check(Mathf.Abs(walker.FollowReach-still)<.018f && Mathf.Abs(lens-cam.fieldOfView)<.001f,
                "stop restores rest distance without changing driving lens");
            yield return Place(2.29f,-3.76f,0,.13f);
            walker.SetOrbit(-28,9,2.38f);
            yield return Hold(Vector2.zero,.55f);
            yield return CaptureActualCamera("Interior");
            int collisions=0, clear=0;
            float closest=10;
            for(float angle=0;angle<440;)
            {
                float step = Mathf.Min(6,140*Step);
                angle+=step;
                walker.TestLook=new Vector2(step/(2.35f*walker.menu.Sensitivity),0);
                yield return displayed;
                if(Physics.CheckSphere(cam.transform.position,.055f,513,QueryTriggerInteraction.Ignore))
                    collisions++;
                closest=Mathf.Min(closest,walker.FollowReach);
                if(walker.FollowReach>2)clear++;
            }
            Check(collisions==0 && clear>0 && closest<2.1f,$"indoor orbit intersections={collisions} clear={clear} min={closest:F2}");
            Debug.Log($"ABQ FOLLOW complete. Passed = {!failed}");
            Application.Quit(failed?1:0);
        }

        IEnumerator StreetCost()
        {
            var cam = walker.view;
            walker.menu.Clock.SkipTo(walker.menu.Clock.Now.Date.AddDays(1).AddHours(14));
            yield return Hold(Vector2.zero,1.5f);
            walker.enabled = false;
            CapturingHead = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            cam.fieldOfView=61;
            var meshes=new List<(Renderer r,string mat,int tris)>();
            foreach(var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if(!r.enabled || !r.sharedMaterial || !r.TryGetComponent<MeshFilter>(out var f) || !f.sharedMesh)continue;
                int count=0;
                for(int s=0;s<f.sharedMesh.subMeshCount;s++)count+=(int)f.sharedMesh.GetIndexCount(s)/3;
                meshes.Add((r,r.sharedMaterial.name,count));
            }
            foreach(bool inside in new[]{false,true})
            {
                string id=inside?"Room":"Front";
                cam.transform.SetPositionAndRotation(inside?new Vector3(2.29f,1.725f,-3.76f):new Vector3(0,1.75f,-22),
                    inside?Quaternion.Euler(9,-28,0):Quaternion.identity);
                HDCamera.GetOrCreate(cam).Reset();
                yield return new WaitForSecondsRealtime(2.5f);
                var planes=GeometryUtility.CalculateFrustumPlanes(cam);
                var seen=meshes.Where(p=>p.r && GeometryUtility.TestPlanesAABB(planes,p.r.bounds)).ToArray();
                var roots=seen.GroupBy(p=>p.r.transform.root.name).OrderByDescending(x=>x.Sum(p=>p.tris)).ToArray();
                foreach(var group in roots.Take(10))
                {
                    Debug.Log($"ABQ COST {id} {group.Key} n={group.Count()} triangles={group.Sum(p=>p.tris)} "+
                        string.Join(", ",group.OrderByDescending(p=>p.tris).Take(4).Select(p=>$"{p.r.name} {p.mat} {p.tris}")));
                }
                yield return SampleFrames(id+"All",2100,1800);
                var lights=Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l=>l.enabled && l.type!=LightType.Directional).ToArray();
                foreach(var group in lights.Where(l=>Vector3.Distance(l.transform.position,Vector3.zero)<50)
                    .GroupBy(l=>l.type.ToString()+(l.shadows!=LightShadows.None?"Shadows":"")))
                {
                    var set=group.ToArray();
                    Debug.Log($"ABQ COST {id} light {group.Key} n={set.Length} {string.Join(", ",set.Select(l=>l.name).Take(20))}");
                    foreach(var l in set)l.enabled=false;
                    yield return new WaitForSecondsRealtime(.42f);
                    yield return SampleFrames(id+"No"+group.Key,1750,1400);
                    foreach(var l in set)if(l)l.enabled=true;
                }
                foreach(var l in lights)l.enabled=false;
                yield return new WaitForSecondsRealtime(.42f);
                yield return SampleFrames(id+"NoLocalLights",1750,1400);
                foreach(var l in lights)if(l)l.enabled=true;
                var sizes=roots.OrderByDescending(x=>x.Count()).Take(4).Select(x=>x.Key);
                foreach(var name in roots.Take(4).Select(x=>x.Key).Concat(sizes).Distinct())
                {
                    var set=seen.Where(p=>p.r && p.r.transform.root.name==name && p.r.enabled).ToArray();
                    foreach(var p in set)p.r.forceRenderingOff=true;
                    yield return new WaitForSecondsRealtime(.42f);
                    yield return SampleFrames(id+"Minus"+name.Replace(" ",""),1750,1400);
                    foreach(var p in set)if(p.r)p.r.forceRenderingOff=false;
                }
                yield return new WaitForSecondsRealtime(.55f);
                yield return SampleFrames(id+"Restored",1800,1400);
            }
            Debug.Log($"ABQ COST complete. Passed = {!failed}");
            Application.Quit(failed?1:0);
        }
    }
}
