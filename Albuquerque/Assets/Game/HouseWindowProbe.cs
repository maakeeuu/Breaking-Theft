using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ABQ
{
    public sealed partial class Probe
    {
        // Select a point actually visible from this station, avoiding mullions and blinds.
        // Shoot with ordinary input. No injected hit, repositioned camera, or fake damage.
        IEnumerator WindowClick(string opening,Vector3 side)
        {
            var parts=new List<BoxCollider>();
            foreach(var c in FindObjectsByType<BoxCollider>())
                if(c.enabled && c.gameObject.layer==Revolver.TargetLayer && c.name.StartsWith("HouseWindow_"))parts.Add(c);
            var candidates=parts.FindAll(p=>p.name.StartsWith("HouseWindow_"+opening+"_",System.StringComparison.Ordinal));
            int expectedCount=opening=="BedroomWest"?8:4;
            Check(candidates.Count==expectedCount,"find intact quarter-panes for "+opening);
            if(candidates.Count!=expectedCount)yield break;
            var whole=candidates[0].bounds;
            foreach(var candidate in candidates)whole.Encapsulate(candidate.bounds);
            // The paired bedroom skins share an ID; prefer the near skin for
            // this camera station and then try each independently visible quarter.
            candidates.Sort((a,b)=>
            {
                int order=string.CompareOrdinal(a.name,b.name);
                return order!=0?order:Vector3.Dot(b.bounds.center,side).CompareTo(Vector3.Dot(a.bounds.center,side));
            });
            var station=whole.center+side*1.9f;
            yield return Place(station.x,station.z,Quaternion.LookRotation(-side).eulerAngles.y);
            walker.TestAim=true;
            yield return Hold(Vector2.zero,.65f);
            var tangent=Vector3.Cross(Vector3.up,side);
            BoxCollider pane=null;
            Vector3 target=whole.center;
            foreach(var candidate in candidates)
            {
                var bounds=candidate.bounds;var center=bounds.center;
                float half=Mathf.Abs(tangent.x)*bounds.extents.x+Mathf.Abs(tangent.z)*bounds.extents.z;
                foreach(float y in new[]{0f,.21f,-.26f,.57f,-.58f})
                {
                    foreach(float x in new[]{0f,-.46f,.35f,-.15f,.67f})
                    {
                        var pt=center+tangent*(half*x)+Vector3.up*(bounds.extents.y*y);
                        var eye=walker.view.transform.position;var ray=new Ray(eye,(pt-eye).normalized);
                        if(walker.Weapon.ProbeSurface(ray,Vector3.Distance(pt,eye)+.06f)!=candidate.name)continue;
                        target=pt;pane=candidate;break;
                    }
                    if(pane)break;
                }
                if(pane)break;
            }
            Check(pane,"unobstructed quarter on "+opening);if(!pane)yield break;
            string id=pane.name.Substring("HouseWindow_".Length);
            Debug.Log("Target quarter "+id);
            yield return AimAtVisiblePoint(target,id);if(!centered)yield break;
            string before=pane.name;
            var apertureBounds=pane.bounds;
            var alignedBounds=parts.FindAll(q=>q.name==before).ConvertAll(q=>q.bounds);
            bool FarFace(Ray ray,out float far)
            {
                far=0;
                var reverse=new Ray(ray.GetPoint(80),-ray.direction);
                foreach(var bounds in alignedBounds)
                {
                    if(!bounds.IntersectRay(ray,out float near)||near>80||
                        !bounds.IntersectRay(reverse,out float back)||back>80)return false;
                    far=Mathf.Max(far,80-back);
                }
                return alignedBounds.Count==expectedCount/4&&far>0;
            }
            var fixture=new GameObject("QA backstop "+id);
            fixture.layer=Revolver.TargetLayer;
            var box=fixture.AddComponent<BoxCollider>();box.size=new Vector3(.46f,.46f,.022f);
            box.excludeLayers=~0; // QA query surface, not a physical obstacle.
            try
            {
                var centre=walker.view.ViewportPointToRay(new Vector3(.5f,.5f));
                var normal=centre.direction.normalized;
                float along=Vector3.Dot(target-centre.origin,normal);
                fixture.transform.SetPositionAndRotation(centre.GetPoint(along-.19f),Quaternion.LookRotation(normal));
                Physics.SyncTransforms();
                Check(walker.Weapon.ProbeSurface(centre,80)!=before && pane.enabled,
                    "opaque blocker before the window prevents a window hit: "+id);
                // Place just beyond the farthest authored glass face. A fixed +.20 m
                // can land behind a real olive branch at Breakfast, causing a false QA miss.
                bool allFaces=FarFace(centre,out float far);
                Check(allFaces,"ray crosses every aligned authored glass skin: "+id);
                if(!allFaces)yield break;
                fixture.transform.position=centre.GetPoint(far+.04f);
                Debug.Log($"ABQ WINDOW BACKSTOP {id} aligned={alignedBounds.Count} far={far} fixture={far+.04f}");
                Physics.SyncTransforms();
                bool initialAperture=apertureBounds.IntersectRay(centre,out float initialCrossing);
                bool initialFixture=box.Raycast(centre,out var initialContact,80);
                Check(initialAperture&&initialFixture&&initialCrossing<initialContact.distance&&far<initialContact.distance,"intact ray crosses authored aperture before actual query backstop: "+id);
                Check(walker.Weapon.ProbeSurface(centre,80)==before,"intact pane occludes backstop: "+id);
                yield return Shot("HouseWindowBefore"+id);
                yield return PlayerFire(before);
                foreach(var p in parts)
                    Check(p.enabled!=(p.name==before),"only the struck aperture opens: "+p.name);

                var renderers=FindObjectsByType<MeshRenderer>();
                var changed=new HashSet<string>();
                foreach(var r in renderers)
                {
                    var pair=r.name.Split('@');
                    if(pair.Length==2 && pair[1]==id)changed.Add(pair[0]);
                }
                Check(changed.Count==(opening=="BedroomWest"?2:1),"expected visual sources: "+id);
                int originals=0;
                foreach(var r in renderers)
                {
                    if(changed.Contains(r.name)){++originals;Check(!r.enabled,"archived glass renderer hidden: "+r.name);}
                    var pair=r.name.Split('@');
                    if(pair.Length!=2 || !changed.Contains(pair[0]))continue;
                    bool expected=parts.Exists(q=>q.enabled && q.name=="HouseWindow_"+pair[1]);
                    Check(r.enabled==expected,"only surviving skins visible: "+r.name);
                }
                Check(originals==changed.Count,"all original glass groups located: "+id);
                yield return Hold(Vector2.zero,.55f);
                yield return AimAtVisiblePoint(target,"broken "+id);if(!centered)yield break;
                centre=walker.view.ViewportPointToRay(new Vector3(.5f,.5f));
                Physics.SyncTransforms();
                bool afterAperture=apertureBounds.IntersectRay(centre,out float afterCrossing);
                bool afterFixture=box.Raycast(centre,out var afterContact,80);
                bool afterAllFaces=FarFace(centre,out float afterFar);
                string afterSurface=walker.Weapon.ProbeSurface(centre,80);
                Check(afterAperture&&afterFixture&&afterCrossing<afterContact.distance&&afterAllFaces&&afterFar<afterContact.distance,"second ray crosses the same archived aperture before actual query backstop: "+id);
                Check(afterSurface==fixture.name,"second ray reaches far-side backstop: "+id);
                if(!afterAperture||!afterFixture||!afterAllFaces||afterFar>=afterContact.distance||afterSurface!=fixture.name)
                {
                    var raw=Physics.RaycastAll(centre,80,1<<Revolver.TargetLayer,QueryTriggerInteraction.Ignore);
                    System.Array.Sort(raw,(a,b)=>a.distance.CompareTo(b.distance));
                    Debug.Log($"ABQ WINDOW FIXTURE {id} active={fixture.activeInHierarchy} enabled={box.enabled} layer={fixture.layer} centre={box.bounds.center} ray={centre.origin}/{centre.direction} aperture={afterAperture}/{afterCrossing} direct={afterFixture}/{afterContact.distance} far={afterAllFaces}/{afterFar} chosen={afterSurface}");
                    foreach(var hit in raw)Debug.Log($"ABQ WINDOW RAW {id} {hit.collider.name} {hit.distance}");
                }
                yield return PlayerFire(fixture.name);
                yield return Shot("HouseWindowAfter"+id);
            }
            finally { fixture.SetActive(false);Object.Destroy(fixture); }
        }
        IEnumerator HouseWindowsOnly()
        {
            var wheel=walker.menu.Wheel;wheel.Begin();wheel.Point(Vector2.one*4f);wheel.End(true);
            try
            {
                yield return WindowClick("BedroomWest",Vector3.forward); // both aligned skins
                yield return WindowClick("Breakfast",Vector3.back); // from inside, same group
            }
            finally{walker.TestAim=walker.TestFire=false;walker.TestLook=InputVector=Vector2.zero;}
            Debug.Log($"ABQ HOUSE WINDOWS complete. Passed = {!failed}");
            Application.Quit(failed?1:0);
        }
    }
}
