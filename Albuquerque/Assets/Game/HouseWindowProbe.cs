using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ABQ
{
    public sealed partial class Probe
    {
        // Select a point actually visible from this station, avoiding mullions and blinds.
        // Shoot with ordinary input. No injected hit, repositioned camera, or fake damage.
        IEnumerator WindowClick(string id,Vector3 side)
        {
            var parts=new List<BoxCollider>();
            foreach(var c in FindObjectsByType<BoxCollider>())
                if(c.enabled && c.gameObject.layer==Revolver.TargetLayer && c.name.StartsWith("HouseWindow_"))parts.Add(c);
            var pane=parts.Find(p=>p.name=="HouseWindow_"+id);
            Check(pane,"find intact "+id);if(!pane)yield break;
            var bounds=pane.bounds;var center=bounds.center;
            var station=center+side*1.9f;
            yield return Place(station.x,station.z,Quaternion.LookRotation(-side).eulerAngles.y);
            walker.TestAim=true;
            yield return Hold(Vector2.zero,.65f);
            var tangent=Vector3.Cross(Vector3.up,side);
            float half=Mathf.Abs(tangent.x)*bounds.extents.x+Mathf.Abs(tangent.z)*bounds.extents.z;
            Vector3 target=center;bool found=false;
            foreach(float y in new[]{.21f,-.26f,.57f,-.58f})
            {
                foreach(float x in new[]{-.46f,.35f,-.15f,.67f})
                {
                    var pt=center+tangent*(half*x)+Vector3.up*(bounds.extents.y*y);
                    var eye=walker.view.transform.position;var ray=new Ray(eye,(pt-eye).normalized);
                    if(walker.Weapon.ProbeSurface(ray,Vector3.Distance(pt,eye)+.06f)!=pane.name)continue;
                    target=pt;found=true;break;
                }
                if(found)break;
            }
            Check(found,"unobstructed point on "+id);if(!found)yield break;
            yield return AimAtVisiblePoint(target,id);if(!centered)yield break;
            yield return Shot("HouseWindowBefore"+id);
            yield return PlayerFire(pane.name);
            foreach(var p in parts)
                Check(p.enabled!=(p.name==pane.name),"only the struck aperture opens: "+p.name);
            yield return Hold(Vector2.zero,.55f);
            yield return AimAtVisiblePoint(target,"broken "+id);if(!centered)yield break;
            var rayAfter=walker.view.ViewportPointToRay(new Vector3(.5f,.5f));
            Check(walker.Weapon.ProbeSurface(rayAfter,80)!=pane.name,"no invisible repeat target at "+id);
            yield return PlayerFire(null);
            Check(walker.Weapon.LastSurface!=pane.name,"second click passes the broken skin of "+id);
            yield return Shot("HouseWindowAfter"+id);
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
