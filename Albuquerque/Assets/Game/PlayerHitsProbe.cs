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

        IEnumerator GlassAmmo()
        {
            if(walker.Weapon.Loaded>0)yield break;
            walker.TestAim=false;walker.TestReload=true;
            yield return null;yield return Hold(Vector2.zero,2.4f);
            walker.TestAim=true;yield return Hold(Vector2.zero,.35f);
            Check(walker.Weapon.Loaded>0 && !walker.Weapon.Reloading,"normal revolver reload for successive panes");
        }

        // Real UI aim/input at two tested positions on each identified window.
        // Querying is only diagnostic; PlayerFire uses the normal weapon/scene path.
        IEnumerator PlayerPane(int id)
        {
            var car=walker.Car;string surface=car.GlassName(id),label=surface.Replace("MesaGlass/","MesaGlass");
            var point=car.GlassAim(id,0,out var outward);
            // Sloping rear glass still needs a view from behind rather than directly above.
            outward.y=0;outward.Normalize();
            var station=point+outward*(id==0?2.80f:id>=7?1.95f:1.42f);
            float yaw=Mathf.Atan2(-outward.x,-outward.z)*Mathf.Rad2Deg;
            walker.TestAim=false;
            yield return Place(station.x,station.z,yaw,Street.Height(station));
            walker.TestAim=true;yield return Hold(Vector2.zero,.60f);
            int broken=car.BrokenWindows;var old=new int[9];
            for(int j=0;j<9;j++)old[j]=car.GlassImpacts(j);
            float fraction=1,openDistance=0;int cracks=0;
            for(int stage=0;stage<2;stage++)
            {
                yield return GlassAmmo();
                point=car.GlassAim(id,stage,out _);
                yield return AimAtVisiblePoint(point,$"{surface} shot {stage+1}");
                if(!centered)yield break;
                var ray=walker.view.ViewportPointToRay(new Vector3(.5f,.5f));
                bool actual=car.TryRaySurface(ray,8f,out var prior);
                Check(actual && prior.Pane==id,$"real unblocked ray to {surface}: {(actual?prior.Name:"clear")}");
                if(!actual || prior.Pane!=id)yield break;
                if(stage==0)yield return Shot(label+"Intact");
                if(stage==1)openDistance=prior.Distance;
                yield return PlayerFire(surface);
                // No other pane, even one sharing a renderer, receives this hit.
                for(int j=0;j<9;j++)
                    if(j!=id)Check(car.GlassImpacts(j)==old[j],$"{surface} stage {stage+1}: neighboring {car.GlassName(j)} unchanged");
                int impact=car.GlassImpacts(id);float retained=car.GlassFraction(id);
                int lines=car.GlassCracks(id);int holes=car.GlassHoles(id);
                if(stage==0)
                {
                    float error=Vector3.Distance(prior.Point,car.GlassImpactPoint(id));
                    int seed=car.GlassPattern(id),branches=car.GlassBranches(id),rings=car.GlassRings(id);
                    float coverage=car.GlassCrackCoverage(id);
                    Check(impact==1 && holes==1 && retained<fraction-.00001f && retained>.90f &&
                        lines>cracks && car.BrokenWindows==broken && seed>0 &&
                        branches>=16 && branches<=26 && rings>=5 && rings<=8 && coverage>.82f && error<.065f,
                        $"{surface} stage 1: retained={retained:P3} holes={holes} fractureVertices={lines} actual impact error={error:F4}m; web coverage={coverage:P1}");
                    Debug.Log($"ABQ GLASS PATTERN {surface} seed={seed} branches={branches} rings={rings} coverage={coverage:F3} impact={car.GlassImpactPoint(id):F4}");
                }
                else
                {
                    Check(impact==2 && retained>0 && retained<.05f && lines==0 && holes==0 && car.BrokenWindows==broken+1,
                        $"{surface} stage 2: opened, edge residue={retained:P3}");
                }
                Debug.Log($"ABQ GLASS {surface} {stage+1} impacts={impact} holes={holes} retained={retained:F5} lines={lines}");
                fraction=retained;cracks=lines;
                yield return Hold(Vector2.zero,stage==1?1f:.65f);
                yield return Shot(label+"Stage"+(stage+1));
            }
            yield return AimAtVisiblePoint(point,"open "+surface);
            if(!centered)yield break;
            var openRay=walker.view.ViewportPointToRay(new Vector3(.5f,.5f));
            Check(!car.TryRaySurface(openRay,8,out var after) || (after.Pane!=id && after.Distance>openDistance+.01f),
                "open pane lets ray reach a farther surface or clear space: "+surface);
        }

        IEnumerator PlayerCarWindow() {yield return PlayerPane(2);}
        IEnumerator PlayerWindshield() {yield return PlayerPane(0);}

        IEnumerator VehicleGlassOnly()
        {
            var wheel=walker.menu.Wheel;wheel.Begin();wheel.Point(Vector2.one*4f);wheel.End(true);
            var args=System.Environment.GetCommandLineArgs();int flag=System.Array.IndexOf(args,"-abqGlassPane");
            try
            {
                if(flag>=0 && flag+1<args.Length && int.TryParse(args[flag+1],out int one) && one>=0 && one<9)
                    yield return PlayerPane(one);
                else if(System.Array.IndexOf(args,"-abqGlassSides")>=0)
                    for(int id=1;id<9;id++)yield return PlayerPane(id);
                else
                    for(int id=0;id<9;id++)yield return PlayerPane(id);
            }
            finally{walker.TestFire=walker.TestAim=walker.TestReload=false;walker.TestLook=InputVector=Vector2.zero;}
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
