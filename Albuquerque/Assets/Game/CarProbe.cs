using System.Collections;
using UnityEngine;

namespace ABQ
{
    public sealed partial class Probe
    {
        internal static bool TakeKeys;

        // Same controls and permanent house collision as normal play. No test wall,
        // transform teleport, direct Impact call or damage flag. Use in a fresh session.
        IEnumerator GarageImpact(Car car)
        {
            var root=GameObject.Find("Cernado Mesa").transform;
            var garage=GameObject.Find("Wall Garage").GetComponent<BoxCollider>();
            var filters=root.GetComponentsInChildren<MeshFilter>(true);
            var original=new Mesh[filters.Length];
            for(int i=0;i<filters.Length;i++)original[i]=filters[i].sharedMesh;

            IEnumerator RearQuarter(string label)
            {
                var cam=walker.view;
                bool enabledBefore=walker.enabled;
                var before=new Pose(cam.transform.position,cam.transform.rotation);
                float fov=cam.fieldOfView;
                try
                {
                    walker.enabled=false;
                    var eye=root.TransformPoint(new Vector3(2.30f,1.30f,-4.75f));
                    var focus=root.TransformPoint(new Vector3(0,.70f,-1.95f));
                    cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(focus-eye));
                    cam.fieldOfView=38;
                    UnityEngine.Rendering.HighDefinition.HDCamera.GetOrCreate(cam).Reset();
                    yield return Snap(label);
                }
                finally
                {
                    cam.fieldOfView=fov;
                    cam.transform.SetPositionAndRotation(before.position,before.rotation);
                    UnityEngine.Rendering.HighDefinition.HDCamera.GetOrCreate(cam).Reset();
                    walker.enabled=enabledBefore;
                }
            }

            try
            {
                car.TestBrake=false;
                for(float t=0;t<12f && car.Position.z> -21.5f;t+=Step)
                { InputVector=Vector2.up; yield return null; }
                car.TestBrake=true;
                yield return Hold(Vector2.zero,2.4f);
                Check(car.Position.z<=-21.5f && car.Speed==0 && car.DentedParts==0 && car.Condition==1,
                    "undamaged Mesa straight down the existing driveway; garage in line behind rear bumper");
                if(failed)yield break;
                yield return RearQuarter("MesaGarageBefore");

                car.TestBrake=false;
                float fastest=0;
                for(float t=0;t<16f && car.Condition==1;t+=Step)
                {
                    InputVector=Vector2.down;
                    yield return null;
                    fastest=Mathf.Max(fastest,-car.Speed);
                }
                InputVector=Vector2.zero;
                // The rectangular rear hull contacts the actual closed garage frontage;
                // suspension and chassis stay in the last safe, non-penetrating pose.
                var bumper=root.TransformPoint(new Vector3(0,.55f,-2.26f));
                Check(fastest>3f && car.Speed==0 && car.Condition<1 && car.DentedParts>0 &&
                    Vector3.Distance(bumper,garage.ClosestPoint(bumper))<.32f,
                    "ordinary reverse driving dents the car at the real garage wall");
                if(failed)yield break;

                int changed=0,frontChanged=0;
                float peak=0,inward=0;
                for(int i=0;i<filters.Length;i++)
                {
                    var current=filters[i].sharedMesh;
                    if(!current || current==original[i] || !current.name.EndsWith(" (dented)",System.StringComparison.Ordinal))continue;
                    var rest=original[i].vertices;
                    var actual=current.vertices;
                    Check(rest.Length==actual.Length,"dent preserves topology of "+original[i].name);
                    if(rest.Length!=actual.Length)continue;
                    var localToCar=root.worldToLocalMatrix*filters[i].transform.localToWorldMatrix;
                    for(int j=0;j<rest.Length;j++)
                    {
                        var delta=localToCar.MultiplyVector(actual[j]-rest[j]);
                        if(delta.sqrMagnitude<=1e-8f)continue;
                        changed++;
                        peak=Mathf.Max(peak,delta.magnitude);
                        inward=Mathf.Max(inward,delta.z);  // rear panel moves toward cabin
                        if(localToCar.MultiplyPoint3x4(rest[j]).z>0)frontChanged++;
                    }
                }
                Check(changed>0 && frontChanged==0 && peak>.02f && inward>.02f,
                    "actual rear render vertices move inward more than 2 cm; opposite end unchanged");
                Debug.Log($"ABQ GARAGE IMPACT approach={fastest:F2} m/s changedVertices={changed} frontChanged={frontChanged} maxDepth={peak:F3} m condition={car.Condition:F3}");

                // Pull away from the wall so the same rear-quarter view can see the dent.
                float condition=car.Condition;
                for(float t=0;t<14f && car.Position.z> -21.5f;t+=Step)
                { InputVector=Vector2.up; yield return null; }
                car.TestBrake=true;
                yield return Hold(Vector2.zero,2.4f);
                Check(car.Speed==0 && car.Position.z<=-21.5f && car.Condition==condition,
                    "garage impact persists after driving away and parking on street");
                yield return RearQuarter("MesaGarageAfter");
            }
            finally {InputVector=Vector2.zero;car.TestBrake=false;}
        }

        // Explicit QA only. The normal player never adds Probe; the ordinary car
        // smoke run does not enter this route. Use -abqTest -abqCar -abqRoadSweep.
        IEnumerator CompareParkedCar()
        {
            var menu=walker.menu;
            bool previousTrace=menu.RayTracing;
            try
            {
                for(int pass=0; pass<(menu.rayTracingAvailable?2:1); ++pass)
                {
                    bool trace=pass!=0;
                    menu.PreviewTrace(trace);
                    yield return null; // let Walk.Quality apply the change
                    UnityEngine.Rendering.HighDefinition.HDCamera.GetOrCreate(walker.view).Reset();
                    yield return new WaitForSecondsRealtime(1.0f);
                    yield return Measure(trace?"RoadCarDXRon":"RoadCarDXRoff");
                }
            }
            finally { menu.PreviewTrace(previousTrace); }
        }

        IEnumerator DriveRoadEnd(Car car, bool east)
        {
            float direction=east?1f:-1f;
            float target=east?44f:-39f;
            car.TestBrake=false;
            for(float t=0;t<45f && direction*(target-car.Position.x)>0;t+=Step)
            {
                float targetHeading=90f+Mathf.Clamp((car.Position.z+22.9f)*direction*6f,-14f,14f);
                float turn=Mathf.Clamp(direction*Mathf.DeltaAngle(car.Heading,targetHeading)*.075f,-1,1);
                InputVector=new Vector2(turn,Mathf.Abs(car.Speed)<5.3f?direction:0f);
                yield return null;
            }
            InputVector=Vector2.zero;
            car.TestBrake=true;
            yield return Hold(Vector2.zero,1.3f);
            string end=east?"East":"West";
            Check(direction*(car.Position.x-target)>=0 && car.Speed==0,end+" road endpoint reached and stopped");
            Debug.Log($"ABQ ROAD {end} car={car.Position} heading={car.Heading}");
        }

        IEnumerator RoadView(bool east)
        {
            var cam=walker.view;
            var saved=new Pose(cam.transform.position,cam.transform.rotation);
            float originalFar=cam.farClipPlane;
            float originalFov=cam.fieldOfView;
            bool wasEnabled=walker.enabled;
            string label=east?"RoadEast":"RoadWest";
            try
            {
                walker.enabled=false;
                // Repeatable driver-side roadside viewpoint, facing the house.
                Vector3 eye=new Vector3(east?49:-44, 2.8f, -23);
                cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(new Vector3(3,1.8f,0)-eye));
                cam.fieldOfView=61f;
                UnityEngine.Rendering.HighDefinition.HDCamera.GetOrCreate(cam).Reset();
                yield return new WaitForSecondsRealtime(1f);
                yield return Measure(label);

                // Transform bounds along camera forward. Only a conservative
                // enclosure check: visibility itself is assessed from the PNG pair.
                float maxDepth=float.NegativeInfinity;
                int renderers=0;
                foreach(var renderer in FindObjectsByType<MeshRenderer>())
                {
                    if(!renderer.name.StartsWith("Outside__",System.StringComparison.Ordinal))continue;
                    var bounds=renderer.bounds; var f=cam.transform.forward;
                    float radius=Vector3.Dot(bounds.extents,new Vector3(Mathf.Abs(f.x),Mathf.Abs(f.y),Mathf.Abs(f.z)));
                    maxDepth=Mathf.Max(maxDepth,Vector3.Dot(bounds.center-eye,f)+radius);
                    ++renderers;
                }
                Check(renderers>0,label+" exterior landmarks present");
                Debug.Log($"ABQ ROAD {label} far={originalFar:F2} conservativeExteriorDepth={maxDepth:F2} exteriorMeshes={renderers}");
                Check(maxDepth<=originalFar,label+" exterior bounds inside far plane");

                // Reference image for visual inspection only; never used for timings.
                cam.farClipPlane=Mathf.Max(originalFar,160f);
                UnityEngine.Rendering.HighDefinition.HDCamera.GetOrCreate(cam).Reset();
                yield return new WaitForSecondsRealtime(1f);
                yield return Snap(label+"FarReference");
            }
            finally
            {
                cam.farClipPlane=originalFar; cam.fieldOfView=originalFov;
                cam.transform.SetPositionAndRotation(saved.position,saved.rotation);
                UnityEngine.Rendering.HighDefinition.HDCamera.GetOrCreate(cam).Reset();
                walker.enabled=wasEnabled;
            }
        }

        IEnumerator RoadSweep(Car car)
        {
            try
            {
                yield return DriveRoadEnd(car,true);
                yield return RoadView(true);
                yield return DriveRoadEnd(car,false);
                yield return RoadView(false);
            }
            finally { car.TestBrake=false; InputVector=Vector2.zero; }
        }

        // Opt-in physical contact check: a temporary solid on the normal world
        // layer, not a call to a damage/debug setter. The ordinary route is unchanged.
        IEnumerator DamageWall(Car car)
        {
            var forward=Quaternion.Euler(0,car.Heading,0)*Vector3.forward;
            var fixture=GameObject.CreatePrimitive(PrimitiveType.Cube);
            fixture.name="QA temporary impact wall";
            fixture.transform.SetPositionAndRotation(car.Position+forward*11f+Vector3.up*.83f,
                Quaternion.LookRotation(forward));
            fixture.transform.localScale=new Vector3(5.2f,1.8f,.45f);
            Physics.SyncTransforms();
            try
            {
                Check(car.Condition==1 && car.DentedParts==0,"curb, braking and ordinary driving leave factory body intact");
                car.TestBrake=false;
                for(float t=0;t<6f && car.Condition==1;t+=Step)
                {
                    InputVector=Vector2.up;
                    yield return null;
                }
                InputVector=Vector2.zero;
                Check(car.Condition<1 && car.Condition>=0 && car.DentedParts>0 && car.Speed==0,
                    "real solid stops car, dents painted mesh and reduces condition");
                Check(car.EnginePull<1 && car.SteeringTravel<1,"damage affects engine pull and steering travel");
                float damaged=car.Condition;
                int parts=car.DentedParts;
                yield return Hold(Vector2.up,.8f);
                Check(car.Condition==damaged && car.DentedParts==parts,"pressing against the wall does not stack damage");
                yield return Shot("MesaImpact");
            }
            finally
            {
                InputVector=Vector2.zero;
                car.TestBrake=false;
                Object.Destroy(fixture);
            }
        }

        // Opt-in -abqTest -abqCar -abqTopSpeed. Use normal controls and the real
        // longitudinal integrator. Never teleport the car or set its velocity.
        IEnumerator DesertTopSpeed(Car car)
        {
            car.TestBrake=false;
            try
            {
                // Leave the authored street eastwards before the timed run.
                for(float t=0;t<40 && car.Position.x<125;t+=Step)
                {
                    float yaw=90+Mathf.Clamp((car.Position.z+22.9f)*4,-14,14);
                    float turn=Mathf.Clamp(Mathf.DeltaAngle(car.Heading,yaw)*.075f,-1,1);
                    InputVector=new Vector2(turn,car.Speed<10?1:0);
                    yield return null;
                }
                car.TestBrake=true;
                yield return Hold(Vector2.zero,3);
                bool staged=car.Position.x>=125 && car.Seated && car.Running && car.Condition==1 && car.Speed==0;
                Check(staged,"top-speed run staged at rest on clear desert");
                if(!staged)yield break;

                car.TestBrake=false;
                Vector3 start=car.Position;
                float elapsed=0, firstAtLimit=-1, atLimit=0, peak=0;
                while(elapsed<120f && atLimit<3f)
                {
                    InputVector=Vector2.up;
                    yield return null;
                    elapsed+=Step;
                    peak=Mathf.Max(peak,car.Speed);
                    if(car.Speed>=Car.ForwardLimit-.001f)
                    {
                        if(firstAtLimit<0)firstAtLimit=elapsed;
                        atLimit+=Step;
                    }
                    else atLimit=0;
                }
                float distance=Vector3.Distance(start,car.Position);
                Check(atLimit>=3 && peak<=Car.ForwardLimit+.001f && car.Condition==1 &&
                    firstAtLimit>15 && distance>500,"full throttle reaches and holds 180 km/h on level desert");
                Debug.Log($"ABQ TOP SPEED peak={peak*3.6f:F2} km/h firstLimit={firstAtLimit:F2}s travel={distance:F1}m");
                car.TestBrake=true;
                yield return Hold(Vector2.zero,10);
                Check(car.Speed==0,"handbrake stops car after top-speed run");
            }
            finally {InputVector=Vector2.zero;car.TestBrake=false;}
        }

        // Fresh -abqTest -abqCar -abqIgnition. Use the same input routes as play,
        // starting after the real table pickup and normal boarding. Never force Power or ownership.
        IEnumerator PhysicalIgnition(Car car)
        {
            var keys=walker.Keys;
            var ring=keys.Model;
            var cast=GetComponent<Cast>();
            var cc=GetComponent<CharacterController>();
            IEnumerator Press(KeyCode key)
            {
                car.TestKey=key; UseHatch=key==KeyCode.E;
                yield return null;
                car.TestKey=KeyCode.None; UseHatch=false;
            }
            IEnumerator ParkedDoor()
            {
                yield return Press(KeyCode.E);
                yield return Hold(Vector2.zero,1.8f);
            }
            bool Mounted()=>keys.Model==ring && keys.InIgnition && !keys.Owned &&
                ring.parent && ring.parent.name=="Suspension" && ring.GetComponentInChildren<Renderer>().enabled;
            bool Pocket()=>keys.Model==ring && !keys.InIgnition && keys.Owned &&
                !keys.InHand && !ring.parent && !ring.GetComponentInChildren<Renderer>().enabled;
            try
            {
                yield return Hold(Vector2.zero,1.4f);
                Check(!cast.IsJesse && car.Seated && car.Running && Mounted(),"Walter: original table ring drives Mesa");
                yield return Press(KeyCode.F);
                Check(Pocket() && !car.Running && !car.Cranking,"Walter: physical removal cuts ignition");
                yield return Hold(Vector2.up,1.4f);
                Check(!car.Running && !car.Cranking && car.Speed==0,"no key, no throttle");
                yield return Hold(Vector2.zero,.1f);
                yield return Press(KeyCode.F);
                Check(Mounted() && car.Cranking && !car.Running,"Walter: key inserted before crank");
                yield return Hold(Vector2.up,.60f);
                Check(car.Cranking && !car.Running && car.Speed==0,"starter blocks early throttle");
                yield return Hold(Vector2.zero,.1f);
                yield return Press(KeyCode.F);
                yield return Hold(Vector2.zero,1.25f);
                Check(Pocket() && !car.Running && !car.Cranking,"removed key cancels pending start");
                // Keep the real starter cue and crank countdown aligned even when HDRP drops under 20fps.
                int oldRate=Application.targetFrameRate, oldSync=QualitySettings.vSyncCount;
                try
                {
                    QualitySettings.vSyncCount=0;
                    Application.targetFrameRate=10;
                    yield return new WaitForSecondsRealtime(.35f);
                    float began=Time.realtimeSinceStartup;
                    yield return Press(KeyCode.F);
                    Check(Mounted() && car.Cranking && !car.Running,"low FPS: physical key starts crank");
                    int samples=0; float sampleTime=0;
                    while(car.Cranking && Time.realtimeSinceStartup-began<2.8f)
                    {
                        yield return null;
                        samples++; sampleTime+=Time.unscaledDeltaTime;
                    }
                    float seconds=Time.realtimeSinceStartup-began, average=sampleTime/Mathf.Max(1,samples);
                    Debug.Log($"ABQ IGNITION capped10fps duration={seconds:F3}s meanFrame={average:F3}s frames={samples}");
                    Check(car.Running && average>.075f && seconds>=.85f && seconds<1.6f,
                        "low FPS: starter catches within 1.6s at real sub-20fps");
                }
                finally {Application.targetFrameRate=oldRate;QualitySettings.vSyncCount=oldSync;}
                yield return Hold(Vector2.zero,.35f);
                Check(Mounted() && car.Running && car.Rpm>650 && car.Speed==0,"starter catches and idles, no automatic creep");
                yield return ParkedDoor();
                Check(!car.Occupied && cc.enabled && Mounted() && !car.Running && !car.Locked,"parked exit leaves the same ring in the lock");
                yield return Press(KeyCode.U);
                Check(!car.Locked,"cannot remotely lock keys inside");
                // The shared physical ring/parked Mesa remain in place while
                // the selected actor moves to his own home. This local
                // interaction fixture stages Jesse at the original door.
                var borrowSpot=transform.position;float borrowFacing=transform.eulerAngles.y;
                Check(cast.SwitchTo(true),"Jesse switch before shared Mesa fixture");
                yield return Place(borrowSpot.x,borrowSpot.z,borrowFacing,borrowSpot.y-.015f);
                walker.SetOrbit(car.Heading+90,10,2.38f);
                yield return Hold(Vector2.zero,.15f);
                yield return ParkedDoor();
                Check(cast.IsJesse && car.Seated && Mounted() && car.Cranking && !car.Running,"Jesse boards unlocked car using ring left by Walter");
                yield return Hold(Vector2.zero,1.4f);
                Check(car.Running && car.Speed==0,"Jesse automatic start without W");
                yield return Press(KeyCode.F);
                Check(Pocket() && !car.Running,"Jesse takes same ring from ignition");
                yield return ParkedDoor();
                yield return Press(KeyCode.U);
                Check(car.Locked && !car.Occupied && cc.enabled && Pocket(),"Jesse: parked and locked with ring in pocket");
                cast.SwitchTo(false);
                yield return Hold(Vector2.zero,.12f);
                yield return Press(KeyCode.E);
                Check(!car.Occupied && car.Locked && !keys.Owned,"Walter cannot board using Jesse's pocketed ring");
            }
            finally
            {
                car.TestKey=KeyCode.None; UseHatch=false; InputVector=Vector2.zero;
            }
        }

        IEnumerator CarOnly()
        {
            bool sweep=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-abqRoadSweep")>=0;
            var car=walker.Car;
            var menu=walker.menu;
            var body=GetComponent<CharacterController>();
            IEnumerator Tap(KeyCode key)
            {
                UseHatch=key==KeyCode.E;
                car.TestKey=key;
                yield return null;
                UseHatch=false;
                car.TestKey=KeyCode.None;
            }
            void Finish()
            {
                Debug.Log($"ABQ CAR complete. Passed = {!failed}");
                Application.Quit(failed?1:0);
            }

            yield return Place(9.54f,-16.03f,-13);
            walker.SetOrbit(-13,7,2.4f);
            yield return Hold(Vector2.zero,.58f);
            yield return Shot("MesaParking");
            // Include an unobstructed view for comparing the body and lights to the reference.
            walker.SetOrbit(-56,6,2.38f);
            yield return Hold(Vector2.zero,.21f);
            yield return Shot("MesaFrontGame");
            if(sweep)yield return CompareParkedCar();
            yield return Place(8.92f,-12.67f,-90);
            yield return Tap(KeyCode.E);
            Check(!car.Occupied && car.Locked,"Mesa requires keys");
            yield return Place(-.41f,-1.23f,0);
            TakeKeys=true;
            yield return null;
            TakeKeys=false;
            yield return Hold(Vector2.zero,1);
            Check(walker.Keys.Owned,"keys collected from the table");
            if(!walker.Keys.Owned){Finish();yield break;}
            walker.Keys.Pocket();
            yield return Place(8.92f,-12.67f,-90);
            walker.SetOrbit(-90,10,2.38f);
            yield return Tap(KeyCode.U);
            Check(!car.Locked && car.LeftBlink && car.RightBlink,"remote unlock flashes both indicators");
            yield return Tap(KeyCode.U);
            Check(car.Locked,"remote lock");
            yield return Tap(KeyCode.E);
            yield return Hold(Vector2.zero,.62f);
            yield return Shot("MesaDoor");
            yield return Hold(Vector2.zero,1.12f);
            Check(car.Seated && !body.enabled && menu.HandsBusy && !car.Locked,"entry and seat");
            if(!car.Seated){Finish();yield break;}
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-abqIgnition")>=0)
            {
                yield return PhysicalIgnition(car);
                Finish();
                yield break;
            }
            yield return Hold(Vector2.zero,1.35f);
            Check(car.Running && car.Rpm>650 && car.Speed==0,"ignition at rest");
            var args=System.Environment.GetCommandLineArgs();
            bool crash=System.Array.IndexOf(args,"-abqCrashEjection")>=0 ||
                System.Array.IndexOf(args,"-abqCrashRecovery")>=0;
            if(crash || System.Array.IndexOf(args,"-abqEjection")>=0)
            {
                yield return VehicleEjection(car,crash);
                Finish();
                yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-abqBreakaway")>=0)
            {
                yield return VehicleBreakaway(car);
                Finish();
                yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-abqGarageImpact")>=0)
            {
                yield return GarageImpact(car);
                Finish();
                yield break;
            }
            yield return Shot("MesaChase");
            yield return Tap(KeyCode.C);
            yield return Hold(Vector2.zero,.28f);
            Check(car.Inside,"cockpit camera");
            yield return Shot("MesaDriver");
            yield return Tap(KeyCode.C);
            yield return Tap(KeyCode.Q);
            Check(car.LeftBlink && !car.RightBlink,"left indicator");
            yield return Hold(Vector2.up,1.25f);
            Check(car.Speed>2 && car.Position.z< -13.7f,"progressive acceleration");
            // Moving exits are exercised on the dedicated ejection route.
            Vector3 stop=car.Position;
            menu.SetPaused(true);
            yield return new WaitForSecondsRealtime(.19f);
            Check(stop==car.Position,"pause holds car");
            menu.SetPaused(false);
            for(float t=0;t<3 && car.Position.z> -18.54f;t+=Step)
            {
                InputVector=car.Speed<4.2f?Vector2.up:Vector2.zero;
                yield return null;
            }
            Check(car.Position.z< -18.46f,"driveway to asphalt");
            for(float t=0;t<3.6f && Mathf.DeltaAngle(90,car.Heading)>12;t+=Step)
            {
                InputVector=new Vector2(-1,car.Speed<3.9f?1:0);
                yield return null;
            }
            InputVector=Vector2.zero;
            yield return Tap(KeyCode.C);
            yield return Shot("MesaTurn");
            yield return Tap(KeyCode.C);
            yield return Hold(Vector2.up,.84f);
            Debug.Log($"ABQ CAR corner {car.Position} yaw {car.Heading} speed {car.Speed}");
            Check(Mathf.Abs(Mathf.DeltaAngle(90,car.Heading))<15 && car.Position.x>12 && car.Speed>4,"turn and unwind on street");
            Check(!car.LeftBlink,"indicator cancelled");
            InputVector=Vector2.zero;
            yield return Shot("MesaRoad");
            car.TestBrake=true;
            yield return Hold(Vector2.zero,1.6f);
            Check(car.Speed==0 && car.Handbrake,"parking brake");
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-abqVehiclePhone")>=0)
            {
                yield return VehiclePhone(car);
                Finish();
                yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-abqHandling")>=0)
            {
                yield return DesertHandling(car);
                Finish();
                yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-abqTopSpeed")>=0)
            {
                yield return DesertTopSpeed(car);
                Finish();
                yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-abqDesert")>=0)
            {
                yield return Alpha4Desert(car);
                if(failed || System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-abqDamage")<0)
                { Finish(); yield break; }
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-abqDamage")>=0)
            {
                yield return DamageWall(car);
                Finish();
                yield break;
            }
            if(sweep){yield return RoadSweep(car); Finish(); yield break;}
            car.TestBrake=false;
            yield return Hold(Vector2.down,.19f);
            Check(car.Speed==0,"brake to reverse interlock");
            yield return Hold(Vector2.down,1.1f);
            Check(car.Gear=="R" && car.Speed< -1.2f,"reverse");
            yield return Hold(Vector2.up,.61f);
            yield return Hold(Vector2.zero,.38f);
            menu.Clock.SkipTo(menu.Clock.Now.Date.AddHours(23));
            yield return Hold(Vector2.zero,.55f);
            Check(car.Lights,"automatic night lights");
            yield return Tap(KeyCode.L);
            Check(!car.Lights,"manual light override");
            yield return Tap(KeyCode.L);
            yield return Tap(KeyCode.X);
            Check(car.LeftBlink && car.RightBlink,"hazards");
            yield return Shot("MesaNight");
            yield return Tap(KeyCode.C);
            yield return Hold(Vector2.zero,.22f);
            yield return Shot("MesaNightDrive");
            car.TestBrake=true;
            yield return Hold(Vector2.zero,.8f);
            yield return Tap(KeyCode.F);
            yield return Tap(KeyCode.E);
            yield return Hold(Vector2.zero,1.9f);
            Check(!car.Occupied && !car.Running && !car.Lights && !menu.HandsBusy &&
                body.enabled && body.isGrounded && walker.Keys.Owned,"exit onto road with keys");
            yield return Shot("MesaExit");
            yield return Tap(KeyCode.U);
            Check(car.Locked,"park and relock");
            Finish();
        }
    }
}
