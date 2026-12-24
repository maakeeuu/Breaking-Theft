using System.Collections;
using UnityEngine;

namespace ABQ
{
    // -abqTest -abqPlayerHits. Initial test stations reuse Place, but the
    // shoulder view, obstruction, pitch limits, input handling, delayed shot,
    // impacts and item interactions below all go through ordinary gameplay.
    public sealed partial class Probe
    {
        bool centered;
        const float FrameTolerance = .8f; // angular aim, expressed at 1080p
        IEnumerator AimAtVisiblePoint(Vector3 target,string label)
        {
            var cam=walker.view;
            float error=float.PositiveInfinity;
            int stable=0;
            for(float t=0;t<6f;t+=Step)
            {
                yield return new WaitForEndOfFrame();
                var pixel=cam.WorldToScreenPoint(target);
                var center=cam.pixelRect.center;
                error=pixel.z>0 ? Vector2.Distance(new Vector2(pixel.x,pixel.y),center)*1080f/cam.pixelHeight
                    : float.PositiveInfinity;
                if(error<FrameTolerance)
                {
                    if(++stable>=3)break;
                    continue;
                }
                stable=0;
                var d=cam.transform.InverseTransformDirection((target-cam.transform.position).normalized);
                float horizontal=Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg;
                float vertical=Mathf.Atan2(d.y,Mathf.Sqrt(d.x*d.x+d.z*d.z))*Mathf.Rad2Deg;
                // Same axes/sensitivity/limits as a mouse, no camera or muzzle transform writes.
                float sens=walker.menu.Sensitivity*Mathf.Lerp(1,.58f,walker.Weapon.Raised);
                walker.TestLook=new Vector2(Mathf.Clamp(horizontal*.85f,-9,9)/(2.35f*sens),
                    Mathf.Clamp(vertical*.85f,-7,7)/(1.93f*sens));
            }
            walker.TestLook=Vector2.zero;
            centered=stable>=3;
            Check(centered,$"player aims {label}; error={error:F2}px/1080, camera={cam.transform.position}, down={Mathf.Asin(-cam.transform.forward.y)*Mathf.Rad2Deg:F1}");
        }

        IEnumerator PlayerFire(string expected)
        {
            var gun=walker.Weapon;
            int ammo=gun.Loaded;
            walker.TestFire=true; // same branch as GetMouseButtonDown(0); Walk resets it.
            for(float t=0;t<1f && gun.Loaded==ammo;t+=Step)yield return new WaitForEndOfFrame();
            Check(gun.Loaded==ammo-1 && (expected==null || gun.LastSurface==expected),
                $"player input: ammo {ammo}->{gun.Loaded}, expected={expected??"non-key surface"}, actual={gun.LastSurface}");
        }

        IEnumerator PlayerKey()
        {
            var keys=walker.Keys;
            var model=keys.Model;
            yield return Place(-.41f,-1.23f,0); // existing pickup route at the low table
            var start=model.position;
            walker.TestAim=true;
            yield return Hold(Vector2.zero,.6f);
            // Negative control safely beyond the ring silhouette and the HUD aperture.
            yield return AimAtVisiblePoint(start+Vector3.right*.13f,"clear of table prop");
            if(!centered)yield break;
            yield return PlayerFire(null);
            Check(walker.Weapon.LastSurface!="HouseKeys" && keys.NearRing(start) && model.position==start,"a nearby miss does not move the ring");
            yield return Hold(Vector2.zero,.45f);
            var opening=model.TransformPoint(new Vector3(.004f,.004f,0));
            yield return AimAtVisiblePoint(opening,"loose ring opening at pickup distance");
            if(!centered)yield break;
            var cam=walker.view;
            var ray=cam.ViewportPointToRay(new Vector3(.5f,.5f));
            var targetDistance=Vector3.Distance(ray.origin,opening);
            // Deliberately target open air inside the ring rather than a chosen
            // precomputed mesh triangle. The visible-wire reticle logic must be used.
            Check(!keys.TryRayHit(ray,targetDistance+.15f,out _),"player reticle center is in ring opening, not on a preselected triangle");
            Check(!Physics.Raycast(ray,out var obstruction,targetDistance-.025f,1<<Revolver.TargetLayer,
                    QueryTriggerInteraction.Ignore),"no earlier scene obstruction; "+(obstruction.collider?obstruction.collider.name:"clear"));
            yield return Shot("KeysPlayerAim");
            yield return PlayerFire("HouseKeys");
            float peak=0,travel=0,visibleTravel=0;
            for(float t=0;t<4.2f;t+=Step)
            {
                yield return new WaitForEndOfFrame();
                var p=model.position;
                peak=Mathf.Max(peak,p.y-start.y);
                travel=Mathf.Max(travel,(p-start).magnitude);
                var v=cam.WorldToViewportPoint(p);
                if(v.z>cam.nearClipPlane && v.x>0 && v.x<1 && v.y>0 && v.y<1 &&
                    !Physics.Linecast(cam.transform.position,p+Vector3.up*.015f,1<<Revolver.TargetLayer,QueryTriggerInteraction.Ignore))
                    visibleTravel=Mathf.Max(visibleTravel,(p-start).magnitude);
                if(t>.18f && keys.NearRing(p)) break;
            }
            Vector3 settled=model.position;
            Check(keys.Model==model && !keys.Owned && keys.NearRing(settled) && peak>.025f &&
                travel>.12f && visibleTravel>.06f && (settled-start).magnitude>.06f,
                $"input-driven loose ring moved visibly and settled: peak={peak:F3} travel={travel:F3} visible={visibleTravel:F3} rest={settled}");
            yield return Hold(Vector2.zero,.28f);
            Check((model.position-settled).sqrMagnitude<.000001f,"same ring remains at rest");
            yield return Shot("KeysPlayerRest");
            walker.TestAim=false;
            walker.menu.Wheel.FreeHand();
            // The ring might end up on either side of the table. Approach only
            // from within reach, with normal game visibility and F arbitration.
            for(int i=0;i<8 && !keys.CanTake;i++)
            {
                var off=Quaternion.Euler(0,45*i,0)*Vector3.back*.56f;
                yield return Place(settled.x+off.x,settled.z+off.z,45*i);
            }
            Check(keys.CanTake && keys.Reachable(settled),"settled ring offers real pickup");
            TakeKeys=true;yield return null;TakeKeys=false;
            yield return Hold(Vector2.zero,1f);
            Check(keys.Owned && keys.InHand && keys.Model==model,"normal F picks up the same ring");
        }

        IEnumerator PlayerCarWindow()
        {
            var car=walker.Car;
            var q=Quaternion.Euler(0,car.Heading,0);
            Vector3 pane=car.Position+q*new Vector3(-.794f,1.35f,.308f);
            var station=pane+q*Vector3.left*1.42f;
            yield return Place(station.x,station.z,car.Heading+90);
            walker.TestAim=true;
            yield return Hold(Vector2.zero,.55f);
            yield return AimAtVisiblePoint(pane,"parked driver window");
            if(!centered)yield break;
            var ray=walker.view.ViewportPointToRay(new Vector3(.5f,.5f));
            bool bound=car.TryRaySurface(ray,8f,out var prior);
            Check(bound && prior.Name=="MesaGlass/FrontDriver","first visible car surface is driver window");
            if(!bound || prior.Name!="MesaGlass/FrontDriver")yield break;
            int broken=car.BrokenWindows;
            yield return Shot("MesaPlayerGlassBefore");
            yield return PlayerFire("MesaGlass/FrontDriver");
            Check(car.BrokenWindows==broken+1,"one car pane broke on normal click");
            yield return Hold(Vector2.zero,.6f);
            yield return AimAtVisiblePoint(pane,"now-open driver window");
            ray=walker.view.ViewportPointToRay(new Vector3(.5f,.5f));
            bool behind=car.TryRaySurface(ray,8f,out var after);
            Check(!behind || (after.Name!=prior.Name && after.Distance>prior.Distance+.01f),
                $"next view ray beyond window: {(behind?after.Name:"clear")}");
            yield return PlayerFire(null);
            Check(walker.Weapon.LastSurface!=prior.Name && car.BrokenWindows>=broken+1,"another click does not re-break the missing pane");
            yield return Shot("MesaPlayerGlassAfter");
        }

        // A separate short action probe: no direct Shatter calls and no forced hit points.
        IEnumerator PlayerWindshield()
        {
            var car=walker.Car;var q=Quaternion.Euler(0,car.Heading,0);
            var focus=car.WindshieldFocus;
            var station=car.Position+q*new Vector3(-.2f,0,3.55f);
            yield return Place(station.x,station.z,car.Heading+180);
            walker.TestAim=true;yield return Hold(Vector2.zero,.6f);
            yield return AimAtVisiblePoint(focus,"intact front windshield");
            if(!centered)yield break;
            int start=car.BrokenWindows;
            yield return PlayerFire("MesaGlass/FrontWindshield");
            Check(!car.WindshieldBroken && car.BrokenWindows==start &&
                car.WindshieldGlassFraction>.97f && car.WindshieldGlassFraction<.99999f &&
                car.WindshieldCrackVertices>12,
                $"first shot: real perforation, visible cracks, retained sheet={car.WindshieldGlassFraction:P3}");
            yield return Shot("MesaWindshieldFirstImpact");
            yield return Hold(Vector2.zero,.55f);
            yield return AimAtVisiblePoint(focus+q*Vector3.right*.28f,"different point on surviving sheet");
            if(!centered)yield break;
            yield return PlayerFire("MesaGlass/FrontWindshield");
            Check(car.WindshieldBroken && car.BrokenWindows==start+1 &&
                car.WindshieldGlassFraction>0 && car.WindshieldGlassFraction<.05f && car.WindshieldCrackVertices==0,
                $"second shot: only the perimeter scraps survive, retained={car.WindshieldGlassFraction:P2}");
            yield return Hold(Vector2.zero,.9f);
            var ray=walker.view.ViewportPointToRay(new Vector3(.5f,.5f));
            Check(!car.TryRaySurface(ray,8,out var h) || h.Pane!=0,"next ray passes the clear windshield opening");
            yield return Shot("MesaWindshieldTornOut");
        }

        IEnumerator VehicleGlassOnly()
        {
            var wheel=walker.menu.Wheel;wheel.Begin();wheel.Point(Vector2.one*4f);wheel.End(true);
            try
            {
                yield return PlayerWindshield();
                yield return PlayerCarWindow(); // independent tempered door still breaks in one.
            }
            finally{walker.TestFire=walker.TestAim=false;walker.TestLook=InputVector=Vector2.zero;}
            Debug.Log($"ABQ VEHICLE GLASS complete. Passed = {!failed}");
            Application.Quit(failed?1:0);
        }

        IEnumerator PlayerHitsOnly()
        {
            var wheel=walker.menu.Wheel;
            wheel.Begin();wheel.Point(Vector2.one*4f);wheel.End(true);
            try
            {
                yield return PlayerKey();
                // Give independent glass diagnostics even when a key assertion fails.
                walker.TestAim=false;
                walker.Keys.Pocket();
                yield return Hold(Vector2.zero,.45f);
                wheel.Begin();wheel.Point(Vector2.one*4f);wheel.End(true);
                yield return PlayerCarWindow();
            }
            finally { walker.TestAim=walker.TestFire=TakeKeys=false;walker.TestLook=InputVector=Vector2.zero;}
            Debug.Log($"ABQ PLAYER HITS complete. Passed = {!failed}");
            Application.Quit(failed?1:0);
        }
    }
}
