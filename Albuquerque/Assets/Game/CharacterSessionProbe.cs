using System;
using System.Collections;
using UnityEngine;

namespace ABQ
{
    public sealed partial class PauseMenu
    {
        // QA exposes the exact route-build origin, separate from the first
        // projected road point. Inside a house those positions differ.
        internal Vector2 HeroProbeRouteOrigin=>navigationRouteOrigin;
        internal Vector2 HeroProbeRoadStart(Vector2 point)=>NearestRoadPoint(point).point;
    }

    // Fresh isolated player only. Transitions use the live selector and
    // normal controller; no production checkpoint is mutated by a test API.
    public sealed partial class Probe
    {
        IEnumerator CharacterSessionOnly()
        {
            var args=Environment.GetCommandLineArgs();
            bool resetOnly=Array.IndexOf(args,"-abqHeroSessionReset")>=0;
            var cast=GetComponent<Cast>();var body=GetComponent<CharacterController>();
            var menu=walker.menu;var cam=walker.view;
            var mesa=walker.MesaCar;var car=walker.JesseCar;
            var ring=walker.Keys.Model;var ringStart=ring.position;
            var site=GameObject.Find("Jesse Pinkman house site");
            Check(site && SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null,
                "hero session requires the actual GPU and authored house");
            if(!site){Application.Quit(1);yield break;}
            var rt=site.transform;
            Vector3 W(float x,float y,float z)=>rt.TransformPoint(new Vector3(x,y,z));
            float FlatDistance(Vector3 a,Vector3 b)=>Vector2.Distance(new Vector2(a.x,a.z),new Vector2(b.x,b.z));
            var jesseHomes=new[]{W(-.4f,.32f,.92f),W(-4.91f,.32f,3.43f),W(1.64f,.77f,.92f)};
            var gates=site.GetComponentsInChildren<JesseGarageDoor>();
            bool GatesClosed()=>gates.Length==2 && Array.TrueForAll(gates,g=>g.Fraction<.02f);
            bool AtHome()=>Array.Exists(jesseHomes,p=>FlatDistance(transform.position,p)<.08f &&
                Mathf.Abs(transform.position.y-p.y)<.13f) && body.enabled && body.isGrounded;
            var mesaPose=new Pose(mesa.Position,mesa.Root.rotation);
            var jessePose=new Pose(car.Position,car.Root.rotation);
            bool CarsParked()=>Vector3.Distance(mesa.Position,mesaPose.position)<.004f &&
                Vector3.Distance(car.Position,jessePose.position)<.004f &&
                Quaternion.Angle(mesa.Root.rotation,mesaPose.rotation)<.05f &&
                Quaternion.Angle(car.Root.rotation,jessePose.rotation)<.05f &&
                !mesa.Occupied && !car.Occupied && mesa.Speed==0 && car.Speed==0 &&
                mesa.Condition==1 && car.Condition==1;
            bool OriginalKeys()=>walker.Keys.Model==ring && ring.position==ringStart &&
                !walker.Keys.InIgnition && !mesa.HasIgnitionKey && !car.HasIgnitionKey;
            bool NearPose(HeroCheckpoint expected)
            {
                var current=walker.CurrentCheckpoint;
                return FlatDistance(current.Position,expected.Position)<.035f &&
                    Mathf.Abs(current.Position.y-expected.Position.y)<.085f &&
                    Quaternion.Angle(current.Rotation,expected.Rotation)<.18f &&
                    Mathf.Abs(Mathf.DeltaAngle(current.Yaw,expected.Yaw))<.035f &&
                    Mathf.Abs(current.Pitch-expected.Pitch)<.035f &&
                    Mathf.Abs(current.Distance-expected.Distance)<.005f && current.Below==expected.Below;
            }
            bool NearCamera(Pose expected)=>Vector3.Distance(cam.transform.position,expected.position)<.16f &&
                Quaternion.Angle(cam.transform.rotation,expected.rotation)<.35f;
            Pose ViewPose()=>new Pose(cam.transform.position,cam.transform.rotation);
            IEnumerator Settle(){InputVector=Vector2.zero;yield return Hold(Vector2.zero,.55f);yield return new WaitForEndOfFrame();}
            IEnumerator Select(bool jesse,bool commit=true)
            {
                var c=menu.Selector;
                c.Begin();
                Check(c.Active,"actual selector opened for safe on-foot state");
                c.Move(jesse?1:-1);
                c.End(commit);
                // The live selector now owns an unscaled aerial flight. Never
                // advance by a guessed number of frames or skip a valid flight.
                double deadline=Time.realtimeSinceStartupAsDouble+12;
                while(walker.SwitchFlightRunning && Time.realtimeSinceStartupAsDouble<deadline)yield return null;
                Check(!walker.SwitchFlightRunning,"actual selector releases cinematic camera before checking checkpoint");
                yield return Settle();
            }
            bool Denied(bool jesse)
            {
                bool was=cast.IsJesse;var before=transform.position;
                menu.Selector.Begin();bool closed=!menu.Selector.Active;
                menu.Selector.End(false);
                bool accepted=cast.SwitchTo(jesse);
                return closed && !accepted && was==cast.IsJesse && transform.position==before;
            }
            IEnumerator WalkTo(Vector3 goal,string label)
            {
                walker.SetOrbit(0,8,2.1f);
                Vector2 target=new Vector2(goal.x,goal.z);
                float elapsed=0,limit=4f+FlatDistance(transform.position,goal)*2.5f;
                while(elapsed<limit && Vector2.Distance(Position,target)>.10f)
                {
                    Vector2 delta=target-Position;
                    InputVector=delta.normalized*Mathf.Clamp(delta.magnitude*3.1f,.30f,1f);
                    yield return null;elapsed+=Step;
                }
                yield return Settle();
                Check(FlatDistance(transform.position,goal)<.24f && Mathf.Abs(transform.position.y-goal.y)<.25f &&
                    body.enabled && body.isGrounded,label+" actual controller local="+rt.InverseTransformPoint(transform.position).ToString("F3"));
            }
            IEnumerator Tap(Car target,KeyCode key)
            {
                target.TestKey=key;UseHatch=key==KeyCode.E;yield return null;
                target.TestKey=KeyCode.None;UseHatch=false;
            }
            bool Destination(Vector2 expected)
            {
                var player=new Vector2(transform.position.x,transform.position.z);
                Vector2 projection=menu.HeroProbeRoadStart(player);
                Debug.Log($"ABQ HERO GPS desired={expected:F3} raw={menu.MapProbeRawTarget:F3} origin={menu.HeroProbeRouteOrigin:F3} player={player:F3} first={menu.MapProbeStart:F3} projected={projection:F3}");
                return menu.MapProbeHasTarget && Vector2.Distance(menu.MapProbeRawTarget,expected)<1f &&
                    Vector2.Distance(menu.HeroProbeRouteOrigin,player)<1f &&
                    Vector2.Distance(menu.MapProbeStart,projection)<.15f;
            }
            void SubmitWaypoint(Vector2 target)
            {
                if(!menu.MapProbeCity)menu.MapProbeCommand(overview:true);
                menu.MapProbeCommand(zoomDelta:10);
                menu.MapProbePanTo(target);
                menu.MapProbeCommand(submit:true);
            }
            void Finish()
            {
                Debug.Log($"ABQ HERO SESSION complete. Passed = {!failed}; fresh={resetOnly}");
                Application.Quit(failed?1:0);
            }

            // Default actual scene spawn, no position setup before the first
            // selection. A separate fresh run of this same QA product proves
            // session locations are not persisted to PlayerPrefs or files.
            yield return Settle();
            var walterHome=walker.CurrentCheckpoint;
            Check(!cast.IsJesse && body.enabled && body.isGrounded &&
                Mathf.Abs(transform.position.x-1.09f)<.2f &&
                Mathf.Abs(transform.position.z+2.36f)<.2f && walker.Car==mesa && CarsParked() &&
                OriginalKeys() && mesa.Locked && car.Locked && GatesClosed() && !menu.MapProbeHasTarget,
                "new session starts Walter in his original home with independent untouched cars, keys and gates");
            if(failed){Finish();yield break;}
            if(resetOnly)
            {
                yield return Select(true);
                Check(cast.IsJesse && AtHome() && FlatDistance(transform.position,jesseHomes[0])<.08f &&
                    walker.Car==car && CarsParked() && OriginalKeys() && !menu.MapProbeHasTarget,
                    "fresh process starts Jesse at authored home and no previous session GPS");
                yield return Snap("HeroFreshJesse");
                yield return Select(false);
                Check(!cast.IsJesse && NearPose(walterHome) && CarsParked(),
                    "fresh process Walter's original position is restored");
                Finish();yield break;
            }

            // Actual walking away from the original Walter start (known aisle).
            yield return WalkTo(new Vector3(1.81f,.13f,-2.36f),"Walter walks to a different checkpoint");
            walker.SetOrbit(-54,15,2.24f);yield return Settle();
            var walter=walker.CurrentCheckpoint;var walterView=ViewPose();
            Check(FlatDistance(walter.Position,walterHome.Position)>.40f,"Walter saved actual non-default location");
            var walterTarget=new Vector2(330,0);var jesseTarget=new Vector2(-2500,-2200);
            menu.SetPaused(true);yield return null;SubmitWaypoint(walterTarget);
            Check(Destination(walterTarget),"Walter places his own GPS target via actual map");
            menu.SetPaused(false);yield return Settle();
            yield return Snap("HeroWalterBefore");
            yield return Select(true,false);
            Check(!cast.IsJesse && NearPose(walter) && NearCamera(walterView) && CarsParked(),
                "canceling actual selector does not move avatar or vehicles");
            yield return Select(true);
            Check(cast.IsJesse && AtHome() && FlatDistance(transform.position,jesseHomes[0])<.08f &&
                walker.Car==car && CarsParked() && OriginalKeys() && GatesClosed() &&
                !menu.MapProbeHasTarget && Vector3.Distance(cam.transform.position,transform.position)<3.1f,
                "first Jesse selection enters authored living room with grounded controller and local camera");
            menu.SetPaused(true);yield return null;
            Check(menu.MapProbeCity && menu.MapProbeLocation.Contains("Джесси") && walker.Car==car,
                "real pause map identifies Jesse's house and active vehicle");
            SubmitWaypoint(jesseTarget);
            Check(Destination(jesseTarget),"Jesse places a different GPS target");
            yield return Snap("HeroJesseMap");menu.SetPaused(false);
            yield return Snap("HeroJesseFirstHome");
            if(failed){Finish();yield break;}

            // Walk out through the known front living aisle, real hinged door,
            // porch and grade steps. No teleport fixture during the roundtrip.
            yield return WalkTo(W(-.40f,.32f,.52f),"Jesse reaches the front aisle");
            if(failed){Finish();yield break;}
            yield return WalkTo(W(-4.87f,.32f,.52f),"Jesse reaches the actual front door");
            if(failed){Finish();yield break;}
            yield return WalkTo(W(-4.87f,.32f,-1.15f),"Jesse crosses his front door");
            if(failed){Finish();yield break;}
            yield return WalkTo(W(-4.70f,.32f,-2.38f),"Jesse walks across the porch");
            yield return WalkTo(W(-4.70f,-.04f,-4.50f),"Jesse exits home to the front yard");
            if(failed){Finish();yield break;}
            walker.SetOrbit(126,19,1.63f);yield return Settle();
            var jesse=walker.CurrentCheckpoint;var jesseView=ViewPose();
            Check(FlatDistance(jesse.Position,jesseHomes[0])>4f && !jesse.Below,"Jesse actual exterior checkpoint differs from first home");
            yield return Snap("HeroJesseOutside");
            for(int cycle=0;cycle<2;cycle++)
            {
                yield return Select(false);
                Check(!cast.IsJesse && NearPose(walter) && NearCamera(walterView) && walker.Car==mesa &&
                    CarsParked() && OriginalKeys() && Destination(walterTarget),
                    "Walter exact position/facing/orbit/camera and own GPS returned cycle "+cycle);
                if(cycle==0)yield return Snap("HeroWalterReturn");
                yield return Select(true);
                Check(cast.IsJesse && NearPose(jesse) && NearCamera(jesseView) && walker.Car==car &&
                    CarsParked() && OriginalKeys() && Destination(jesseTarget),
                    "Jesse exact exterior position/facing/orbit/camera and own GPS returned cycle "+cycle);
                if(cycle==0)yield return Snap("HeroJesseReturn");
            }
            if(failed){Finish();yield break;}
            // Real airborne state and phone exclusion cannot replace a saved
            // checkpoint or teleport the player.
            Jump=true;yield return null;Jump=false;
            // The takeoff follows the physical preparation of the legs.
            for(float t=0;t<.30f && !walker.Jumping;t+=Step)yield return null;
            Check(walker.Jumping && Denied(false),"normal jump blocks both selector and direct switch");
            yield return Hold(Vector2.zero,1.4f);
            menu.Phone.Toggle();yield return Hold(Vector2.zero,.65f);
            Check(menu.Phone.Visible && Denied(false),"open phone blocks character switch");
            menu.Phone.Toggle();yield return Hold(Vector2.zero,.65f);
            // Capture the now-current stable checkpoint and block it only
            // after the actor leaves. This invisible collider exists for this
            // test scene only; it tests real capsule rejection and home fallback.
            jesse=walker.CurrentCheckpoint;
            yield return Select(false);
            var obstruction=new GameObject("QA blocked remembered checkpoint");
            try
            {
                obstruction.layer=0;obstruction.transform.position=jesse.Position+Vector3.up*.90f;
                obstruction.AddComponent<BoxCollider>().size=new Vector3(1.25f,1.80f,1.25f);
                Physics.SyncTransforms();
                yield return Select(true);
                Check(cast.IsJesse && AtHome() && FlatDistance(transform.position,jesse.Position)>3f &&
                    CarsParked() && OriginalKeys(),"blocked remembered capsule rejects unsafe point and uses own indoor home");
                yield return Snap("HeroJesseSafeFallback");
            }
            finally{Destroy(obstruction);}
            yield return null;
            if(failed){Finish();yield break;}

            // Independent, local setup for seated/door/key guards. The car
            // remains in its actual original parking spot, and E/U/F perform
            // the normal input path with no forced occupancy.
            Vector3 threshold=car.DriverThresholdWorld;
            yield return Place(threshold.x,threshold.z,car.Heading+90,Street.Height(threshold));
            walker.SetOrbit(car.Heading+90,10,2.38f);yield return Settle();
            yield return Tap(car,KeyCode.U);
            Check(!car.Locked && mesa.Locked,"Jesse unlocks only his parked El Camino after switching");
            yield return Tap(car,KeyCode.E);
            Check(car.Occupied && Denied(false),"entering car cannot switch hero");
            yield return Hold(Vector2.zero,3.1f);
            Check(car.Seated && car.Running && car.HasIgnitionKey && walker.Car==car &&
                !body.enabled && Denied(false),"seated car cannot switch hero");
            yield return Snap("HeroJesseSeated");
            yield return Tap(car,KeyCode.F);
            yield return Tap(car,KeyCode.E);
            Check(car.Occupied && Denied(false),"exiting car cannot switch hero");
            yield return Hold(Vector2.zero,1.9f);
            yield return Tap(car,KeyCode.U);yield return Settle();
            Check(cast.IsJesse && body.enabled && body.isGrounded && CarsParked() &&
                car.Locked && mesa.Locked && OriginalKeys(),"parked exit restores own key without moving either car");
            if(failed){Finish();yield break;}

            var parkedCheckpoint=walker.CurrentCheckpoint;
            yield return Select(false);
            Check(!cast.IsJesse && NearPose(walter) && CarsParked() && OriginalKeys(),
                "Walter returns exactly after Jesse exits his car");
            yield return Select(true);
            Check(cast.IsJesse && NearPose(parkedCheckpoint) && CarsParked() && OriginalKeys(),
                "Jesse returns exactly to driver's threshold after another switch");
            // A real in-game health death/respawn, not a direct relocation.
            walker.Health.VehicleTraumaDose(1000);
            Check(walker.Health.Dead && Denied(false),"dead actor cannot switch");
            yield return new WaitForSecondsRealtime(4.8f);yield return Settle();
            Check(cast.IsJesse && !walker.Health.Dead && walker.Health.Hp==walker.Health.Max &&
                AtHome() && CarsParked() && OriginalKeys() && Mathf.Abs(Time.timeScale-1)<.01f,
                "Jesse respawn uses own safe home without moving parked vehicles or keys");
            yield return Snap("HeroJesseRespawn");
            var respawn=walker.CurrentCheckpoint;
            yield return Select(false);
            Check(NearPose(walter) && !cast.IsJesse && CarsParked(),"Walter checkpoint survives Jesse respawn");
            yield return Select(true);
            Check(NearPose(respawn) && cast.IsJesse && CarsParked(),"Jesse respawn checkpoint replaces old location");
            Finish();
        }
    }
}
