using System.Collections;
using UnityEngine;

namespace ABQ
{
    public sealed partial class Probe
    {
        // Opt-in, full normal input path. No synthetic speed, collision, damage or ragdoll calls.
        IEnumerator VehicleEjection(Car car,bool crash)
        {
            var health=walker.Health;
            var body=GetComponent<CharacterController>();
            var menu=walker.menu;
            var tumble=walker.Fall;
            GameObject pole=null;
            float normalFixedStep=Time.fixedDeltaTime;
            bool criticalRecovery=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-abqCrashRecovery")>=0;
            Vector3 Forward()=>Quaternion.Euler(0,car.Heading,0)*Vector3.forward;
            IEnumerator TapDoor()
            {
                UseHatch=true;
                yield return null;
                UseHatch=false;
            }
            IEnumerator AnimatedExit(string label)
            {
                var carStart=car.Position;
                var door=GameObject.Find("Cernado Mesa").transform.Find("Suspension/Door");
                if(!door)foreach(var part in GameObject.Find("Cernado Mesa").GetComponentsInChildren<Transform>())
                    if(part.name=="Door"){door=part;break;}
                Quaternion closed=door?door.localRotation:Quaternion.identity;
                yield return TapDoor();
                Check(car.ExitingAtSpeed && car.Occupied && !tumble.Active && !body.enabled,
                    label+" begins animated door exit before releasing physics");
                bool open=false;
                for(float t=0;t<2.5f && !tumble.Active;t+=Step)
                {
                    if(door && Quaternion.Angle(closed,door.localRotation)>24 && car.ExitProgress>.20f && !open)
                    {
                        open=true;yield return Shot(label+"DoorExit");
                    }
                    yield return null;
                }
                Vector3 release=Quaternion.Euler(0,-car.Heading,0)*(tumble.StartFocus-car.Position);
                Vector3 outward=Quaternion.Euler(0,car.Heading,0)*Vector3.left;
                Check(open && tumble.Active && !car.Occupied && !body.enabled &&
                    Vector3.Distance(carStart,car.Position)>.5f && !tumble.StartedInSeat,
                    label+" door opened and animation completed on the moving car");
                Check(release.x< -1.0f && release.y>.42f && release.y<1.05f &&
                    Vector3.Dot(tumble.LastLaunch,outward)>1.7f && tumble.LastLaunch.y>0 &&
                    tumble.LastLaunch.y*tumble.LastLaunch.y/(2*Physics.gravity.magnitude)<.12f &&
                    Vector3.Dot(tumble.LastLaunch,car.ReleaseForward)<=car.ReleaseSpeed+.12f &&
                    tumble.InitialForwardVelocity<=car.ReleaseSpeed+.12f && tumble.LaunchGroundClearance>.10f && tumble.TorsoTilt>38 && tumble.DamageEvents==0 && health.Hp==tumble.StartHealth,
                    label+" low sideways push from bent body, no standing or upfront injury");
                yield return Shot(label+"PushOff");
            }

            IEnumerator Accelerate(float target)
            {
                car.TestBrake=false;
                for(float t=0;t<80 && car.Seated && car.Speed<target;t+=Step)
                {InputVector=Vector2.up;yield return null;}
                InputVector=Vector2.zero;
                Check(car.Seated && car.Speed>=target && car.Condition==1,
                    $"unobstructed acceleration to {target:F1} m/s (actual {car.Speed:F1})");
            }
            // Avatar placement is just the existing QA staging helper; boarding is still E,
            // real keys, seat animation and ignition. Never teleport the Mesa itself.
            IEnumerator BoardStopped()
            {
                Vector3 side=Quaternion.Euler(0,car.Heading,0)*new Vector3(-1.47f,0,.15f);
                Vector3 door=car.Position+side;
                yield return Place(door.x,door.z,car.Heading+90,Street.Height(door));
                yield return TapDoor();
                yield return Hold(Vector2.zero,1.9f);
                Check(car.Seated && !body.enabled && menu.HandsBusy,"return to stopped Mesa with retained keys");
                if(!car.Seated)yield break;
                yield return Hold(Vector2.zero,1.3f); // Automatic starter on reboarding.
                Check(car.Running && car.Speed==0,"restart Mesa after returning to seat");
            }
            IEnumerator ObserveFall(Vector3 forward,float approach,string label,bool pause)
            {
                Check(tumble.Active && !car.Occupied && !body.enabled && menu.HandsBusy,
                    label+" leaves the seat and suspends ordinary controls");
                if(!tumble.Active)yield break;
                var actor=GetComponent<Cast>();bool wasJesse=actor.IsJesse;
                Vector3 beforeSwitch=transform.position;
                menu.Selector.Begin();bool selectorDenied=!menu.Selector.Active;
                menu.Selector.End(false);
                Check(selectorDenied && !actor.SwitchTo(!wasJesse) && actor.IsJesse==wasJesse &&
                    transform.position==beforeSwitch && tumble.Active,
                    label+" actual ragdoll blocks both character selection paths");
                var physical=GameObject.Find("Driver tumble");
                var limbs=physical?physical.GetComponentsInChildren<Rigidbody>():System.Array.Empty<Rigidbody>();
                Check(tumble.PartCount>=8 && limbs.Length==tumble.PartCount &&
                      physical.GetComponentsInChildren<CharacterJoint>().Length>=7 &&
                      System.Array.TrueForAll(limbs,b=>!b.isKinematic && b.useGravity),
                    label+" launches an articulated dynamic body, not a canned animation");
                Check(Vector3.Dot(tumble.LastLaunch,forward)>approach*.8f && tumble.LastLaunch.y>0,
                    label+" preserves forward momentum and lifts the body");
                yield return Shot(label+"Launch");
                if(pause && !health.Dead && tumble.Active)
                {
                    menu.SetPaused(true);
                    try
                    {
                        // Wait one frame for interpolation to catch up before recording.
                        yield return null;
                        Vector3 held=tumble.Focus, heldCar=car.Position;
                        int heldHealth=health.Hp;
                        yield return new WaitForSecondsRealtime(.3f);
                        Check(tumble.Active && Vector3.Distance(held,tumble.Focus)<.025f &&
                              Vector3.Distance(heldCar,car.Position)<.025f && health.Hp==heldHealth,
                            "pause freezes tumble, abandoned vehicle and injury");
                    }
                    finally {menu.SetPaused(false);}
                }
                if(!tumble.Active || limbs.Length==0)yield break;
                Vector3 origin=tumble.Focus;
                Quaternion initial=limbs[0].rotation;
                float travel=0,roll=0,tilt=tumble.TorsoTilt,separation=0;
                bool playerFramed=true;
                // Observe enough *simulation* time even if the death effect runs
                // at 0.16x; still sample the physical torso axis, not only a proxy.
                for(float t=0,real=0;t<.55f && real<2.6f && tumble.Active && !tumble.GettingUp;
                    t+=Time.deltaTime,real+=Step)
                {
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    if(!tumble.Active)break;
                    travel=Mathf.Max(travel,Vector3.Dot(tumble.Focus-origin,forward));
                    roll=Mathf.Max(roll,Quaternion.Angle(initial,limbs[0].rotation));
                    tilt=Mathf.Max(tilt,tumble.TorsoTilt);
                    separation=Mathf.Max(separation,Vector3.Dot(car.Position-tumble.Focus,forward));
                    if(!tumble.StartedInSeat && t>.10f)
                    {
                        var uv=walker.view.WorldToViewportPoint(tumble.Focus);
                        playerFramed&=uv.z>0 && uv.x>.04f && uv.x<.96f && uv.y>.04f && uv.y<.96f;
                    }
                }
                // The first airborne frames may remain parallel. Check the
                // rolling/grounded separation over the complete fall below.
                Check(travel>.18f && roll>8 && tilt>42,label+" physical forward travel, rotation and visible torso tips away from vertical");
                if(!tumble.StartedInSeat)Check(playerFramed,label+" current player stays in live follow camera during slow frames");
                if(tumble.Active)
                {
                    Vector3 sight=tumble.Focus-walker.view.transform.position;
                    Check(sight.sqrMagnitude>.01f && Vector3.Dot(sight.normalized,walker.view.transform.forward)>.75f,
                        label+" camera follows the fallen character");
                    yield return Shot(label+"Tumble");
                }
                Debug.Log($"ABQ EJECTION {label} approach={approach:F2} launch={tumble.LastLaunch} travel={travel:F2} roll={roll:F1} torsoTilt={tilt:F1} carLead={separation:F2} hoodDepth={tumble.HoodPenetration:F3} hoodContacts={tumble.HoodContacts} hp={health.Hp}");
            }
            IEnumerator CrashSequence()
            {
                bool before=!tumble.CrossedWindshield && !car.WindshieldBroken;
                bool visibleBefore=before && car.WindshieldReadable(walker.view);
                int frames=0;
                var head=tumble.VisualHead;var camera=walker.view.transform.position;
                float maxStep=0,maxCameraStep=0;
                if(before)yield return Shot("MesaCrashBeforeGlass");
                for(float t=0;t<1.8f && !tumble.CrossedWindshield && tumble.Active;t+=Step)
                {
                    yield return null;
                    frames++;
                    maxStep=Mathf.Max(maxStep,Vector3.Distance(head,tumble.VisualHead));
                    maxCameraStep=Mathf.Max(maxCameraStep,Vector3.Distance(camera,walker.view.transform.position));
                    head=tumble.VisualHead;camera=walker.view.transform.position;
                    if(!visibleBefore && !tumble.CrossedWindshield && car.WindshieldReadable(walker.view))
                    {
                        visibleBefore=true;
                        yield return Shot("MesaCrashVisibleBeforeGlass");
                    }
                }
                bool glassAt=car.WindshieldReadable(walker.view);
                bool driverAt=car.DriverReadable(walker.view,tumble.VisualHead);
                bool visibleAt=glassAt && driverAt;
                Check(before && frames>=2 && tumble.CrossedWindshield && car.WindshieldBroken &&
                       maxStep<1.8f && maxCameraStep<2.8f && !health.Dead,
                       "actual visible pre/crossing glass sequence, bounded character/camera travel, driver alive");
                Check(visibleBefore && visibleAt,"same live gameplay camera actually sees windshield and driver at crossing");
                yield return Shot("MesaCrashAtGlass");
                yield return null;
                yield return Shot("MesaCrashAfterGlass");
                Debug.Log($"ABQ EJECTION CROSS frames={frames} headStep={maxStep:F2} cameraStep={maxCameraStep:F2} visibleBefore={visibleBefore} glassAt={glassAt} driverAt={driverAt} visibleAt={visibleAt} hp={health.Hp}");
            }

            IEnumerator FatalOutcome(string label,int cashBefore)
            {
                for(float t=0;t<6 && !health.Dead && tumble.Active;t+=Step)yield return null;
                Check(health.Dead && !health.Drowned && health.Hp==0 && tumble.Active && !car.Occupied,
                    label+" fatal trauma uses the normal death path with the ragdoll still present");
                if(!health.Dead)yield break;
                if(!tumble.StartedInSeat)
                {
                    Check(tumble.GroundedCarLead>.25f && tumble.GroundedSpeedGap>.6f,
                        label+" real road friction slows driver; unrestricted coast pulls ahead");
                    bool cleanFlight=tumble.FirstGroundAge>=.28f && tumble.FirstGroundAge<=.56f &&
                        tumble.FirstGroundTravel>=6f;
                    // A genuinely light foot/hand brush after substantial flight
                    // differs from load-bearing torso contact. Preserve both
                    // measured events and reject any immediate ground spawn.
                    bool lightBrush=!tumble.FirstGroundWasCore && tumble.FirstGroundImpulse<1.8f &&
                        tumble.FirstGroundAge>=.22f && tumble.FirstGroundTravel>=4.5f &&
                        tumble.FirstCoreGroundAge>=.28f && tumble.FirstCoreGroundTravel>=6f;
                    Check(tumble.LaunchGroundClearance>.10f && (cleanFlight || lightBrush) &&
                        tumble.FirstGroundTravel<=tumble.InitialForwardVelocity*(tumble.FirstGroundAge+.09f),
                        label+" clear airborne forward inertia before real landing (light limb brush and core landing measured separately)");
                    Check(tumble.BodyMass>=65f && tumble.BodyMass<=82f &&
                        tumble.MaxRoadRebound<1.40f && tumble.MaxGroundedSpin<9.5f,
                        label+" human-sized mass, low rebound and damped grounded spin");
                    Debug.Log($"ABQ EJECTION FLIGHT t={tumble.FirstGroundAge:F3}s distance={tumble.FirstGroundTravel:F2} coreT={tumble.FirstCoreGroundAge:F3} coreDistance={tumble.FirstCoreGroundTravel:F2} clearance={tumble.LaunchGroundClearance:F3} firstImpulse={tumble.FirstGroundImpulse:F2} COMpeak={tumble.MaxRoadRebound:F2} spin={tumble.MaxGroundedSpin:F2} mass={tumble.BodyMass:F1}");
                }
                Check(tumble.StartHealth==health.Max && tumble.DamageEvents>=5 &&
                    tumble.FirstDamageHealth>0 && tumble.FirstDamageHealth<tumble.StartHealth &&
                    tumble.FatalAge-tumble.FirstDamageAge>=.85f,
                    label+" multiple spaced actual impacts reduce health progressively before death");
                Debug.Log($"ABQ EJECTION PROGRESSION initial={tumble.StartHealth} afterFirst={tumble.FirstDamageHealth} count={tumble.DamageEvents} firstTime={tumble.FirstDamageAge:F2} fatalTime={tumble.FatalAge:F2}");
                int expectedFee=Mathf.Min(200,Mathf.CeilToInt(cashBefore*.1f));
                var ledger=menu.Ledger.For(GetComponent<Cast>().IsJesse);
                Check(health.Fee==expectedFee && ledger.Cash==cashBefore-expectedFee,
                    label+" death fee charged once");
                yield return Shot(label+"Death");
                for(float t=0;t<15 && (health.Dead || tumble.Active);t+=Step)yield return null;
                yield return Hold(Vector2.zero,.36f);
                Check(!health.Dead && health.Hp==health.Max && !tumble.Active && tumble.PartCount==0 &&
                      !GameObject.Find("Driver tumble") && body.enabled && body.isGrounded &&
                      !menu.HandsBusy && !car.Occupied && Time.timeScale==1 &&
                      ledger.Cash==cashBefore-expectedFee,
                    label+" respawn clears all physics bodies, restores controls and does not repeat the fee");
                yield return Shot(label+"Respawn");
            }

            IEnumerator CrashOutcome(string label,int cashBefore)
            {
                float gettingUp=0;bool recoveryLocked=true,criticalPrepared=false;
                for(float t=0;t<25 && tumble.Active && !health.Dead;t+=Step)
                {
                    // This opt-in diagnostic really crashes into the pole first.
                    // Once the injured body has physical road support, set the
                    // specific low-HP precondition from the user report, without
                    // falsely attributing this QA-only dose to the collision.
                    if(criticalRecovery && !criticalPrepared && !tumble.GettingUp &&
                        tumble.DamageEvents>0 && tumble.RecoveryRoadSupport && tumble.RecoverySupportSeconds>=.10f)
                    {
                        if(health.Hp>8)
                        {
                            float hp=health.Fraction*health.Max;
                            health.VehicleTraumaDose(Mathf.Max(0,hp-7.99f));
                            Check(health.Hp==8 && !health.Dead,"QA low-HP precondition after genuine pole crash; alive at eight HP");
                        }
                        criticalPrepared=health.Hp>0 && health.Hp<=8 && !health.Dead;
                        Debug.Log($"ABQ EJECTION CRITICAL RECOVERY setup hp={health.Hp} actualCrashDoses={tumble.DamageEvents} support={tumble.RecoverySupportSeconds:F2}");
                    }
                    if(tumble.GettingUp)
                    {
                        if(gettingUp==0)yield return Shot(label+"GetUp");
                        gettingUp+=Step;
                        recoveryLocked&=!body.enabled && menu.HandsBusy && !health.Dead;
                    }
                    yield return null;
                }
                Check(tumble.HoodPenetration<.16f,"hood clearance maintained across whole crash fall");
                if(health.Dead)
                {
                    Check(!criticalRecovery,"critical survivor regression requires actual crash survival");
                    yield return FatalOutcome(label,cashBefore);
                    yield break;
                }
                // The impact's actual energy and contacts choose the outcome.
                // Do not demand a death where the fully simulated driver survives.
                yield return Hold(Vector2.zero,.40f);
                var ledger=menu.Ledger.For(GetComponent<Cast>().IsJesse);
                Check(!health.Dead && health.Hp>0 && health.Hp<health.Max && tumble.DamageEvents>=2 &&
                    tumble.FirstDamageHealth>0 && !tumble.Active && !car.Occupied && tumble.PartCount==0 &&
                    body.enabled && body.isGrounded && !menu.HandsBusy && recoveryLocked && gettingUp>1.2f &&
                    ledger.Cash==cashBefore && Time.timeScale==1 && Mathf.Approximately(Time.fixedDeltaTime,normalFixedStep),
                    "actual surviving crash: progressive injury, physical settle/get-up, control and physics restored with no death charge");
                if(criticalRecovery)
                {
                    Check(criticalPrepared && health.Hp>0 && health.Hp<=8 && !health.Dead &&
                        !tumble.Active && body.enabled && !menu.HandsBusy && ledger.Cash==cashBefore,
                        "critical injured survivor really gets up alive with controls restored, not treated as dead");
                    Vector3 before=transform.position;
                    Vector3 away=Vector3.ProjectOnPlane(transform.position-car.Position,Vector3.up).normalized;
                    if(away.sqrMagnitude<.1f)away=transform.forward;
                    yield return Hold(LocalInput(away,transform.eulerAngles.y),.65f);
                    Check(Vector3.Distance(before,transform.position)>.12f && !health.Dead &&
                        body.enabled && !menu.HandsBusy,"critical survivor walks under normal player control");
                    InputVector=Vector2.zero;
                }
                Debug.Log($"ABQ EJECTION CRASH SURVIVOR hp={health.Hp} contacts={tumble.DamageEvents} getUp={gettingUp:F2} hoodDepth={tumble.HoodPenetration:F3} critical={criticalPrepared}");
                yield return Shot(label+"Recovered");
            }

            try
            {
                // Same eastbound route and steering feedback as the ordinary car and top-speed probes.
                yield return Hold(Vector2.up,1.25f);
                for(float t=0;t<4 && car.Position.z> -18.54f && car.Seated;t+=Step)
                {InputVector=new Vector2(0,car.Speed<4.2f?1:0);yield return null;}
                for(float t=0;t<4.5f && Mathf.DeltaAngle(90,car.Heading)>12 && car.Seated;t+=Step)
                {InputVector=new Vector2(-1,car.Speed<3.9f?1:0);yield return null;}
                yield return Hold(Vector2.up,.84f);
                Check(car.Seated && Mathf.Abs(Mathf.DeltaAngle(90,car.Heading))<15 && car.Position.x>12 &&
                      car.Condition==1,"ejection route reaches the street without a collision");
                if(failed)yield break;
                for(float t=0;t<45 && car.Position.x<125 && car.Seated;t+=Step)
                {
                    float yaw=90+Mathf.Clamp((car.Position.z+22.9f)*4,-14,14);
                    float turn=Mathf.Clamp(Mathf.DeltaAngle(car.Heading,yaw)*.075f,-1,1);
                    InputVector=new Vector2(turn,car.Speed<10?1:0);
                    yield return null;
                }
                car.TestBrake=true;
                yield return Hold(Vector2.zero,3);
                Check(car.Seated && car.Running && car.Position.x>=125 && car.Speed==0 && car.Condition==1,
                    "ejection route staged safely on open desert");
                if(failed)yield break;

                if(!crash)
                {
                    yield return Accelerate(7.5f);
                    if(failed)yield break;
                    float approach=car.Speed;
                    int hp=health.Hp;
                    Vector3 forward=Forward(), exitPoint=car.Position;
                    yield return AnimatedExit("MesaMovingExit");
                    yield return ObserveFall(forward,approach,"MesaMovingExit",true);
                    if(failed)yield break;
                    float recovering=0;bool recoveryLocked=true;double observedSimSeconds=0,firstRiseSim=-1,lastRiseSim=-1;int observedRecoveryFrames=0,unlockedRecoveryFrames=0;
                    for(float t=0;t<25 && (tumble.Active || Mathf.Abs(car.Speed)>.03f);t+=Step)
                    {
                        if(tumble.GettingUp)
                        {
                            if(recovering==0)yield return Shot("MesaMovingExitGetUp");
                            recovering+=Step;
                            observedSimSeconds+=Time.deltaTime;observedRecoveryFrames++;if(firstRiseSim<0)firstRiseSim=Time.timeAsDouble;lastRiseSim=Time.timeAsDouble;if(body.enabled||!menu.HandsBusy||health.Dead)unlockedRecoveryFrames++;
                            recoveryLocked&=!body.enabled && menu.HandsBusy && !health.Dead;
                        }
                        yield return null;
                    }
                    // Preserve old capped counter as a diagnostic. At 10 actual FPS, the probe's
                    // 50 ms loop guard counts half a second during one second of gameplay; the
                    // real rise uses Time.deltaTime. Measure the same simulation clock on the
                    // observed direct GettingUp interval instead. Same 1.2s threshold and lock.
                    double observedRise=lastRiseSim>=firstRiseSim&&firstRiseSim>=0?lastRiseSim-firstRiseSim:0;
                    Debug.Log(System.FormattableString.Invariant($"PHASEII_CAR_RECOVERY simBetweenFirstLastS={observedRise:F4} sumObservedDeltaS={observedSimSeconds:F4} oldCappedProbeS={recovering:F4} observedFrames={observedRecoveryFrames} unlockedFrames={unlockedRecoveryFrames}"));
                    Check(observedRise>1.2 && recoveryLocked && unlockedRecoveryFrames==0,"survivor plays grounded get-up with controls locked before standing");
                    Check(tumble.GroundedCarLead>.25f && tumble.GroundedSpeedGap>.6f,
                        "ground friction slows moderate bail while independent coasting car pulls ahead");
                    Check(tumble.FirstGroundAge>0 && tumble.BodyMass>=65f && tumble.BodyMass<=82f &&
                        tumble.MaxRoadRebound<1.40f && tumble.MaxGroundedSpin<9.5f,
                        "moderate exit uses actual ground contact and a heavy low-bounce body");
                    yield return Hold(Vector2.zero,.4f);
                    Check(!health.Dead && health.Hp<=hp && health.Hp>0 &&
                          (tumble.DamageEvents==0?health.Hp==hp:health.Hp<hp) &&
                          !tumble.Active && tumble.PartCount==0 && body.enabled && body.isGrounded &&
                          !menu.HandsBusy && car.Speed==0 && Vector3.Dot(car.Position-exitPoint,forward)>.5f,
                        "moderate moving exit survives according to measured impacts, recovers; abandoned car coasts independently then stops");
                    Debug.Log($"ABQ EJECTION MODERATE initial={hp} final={health.Hp} doses={tumble.DamageEvents}");
                    if(failed)yield break;
                    yield return Shot("MesaMovingExitRecovered");
                    yield return BoardStopped();
                    if(failed)yield break;
                    int recoveredHp=health.Hp;
                    yield return TapDoor();
                    yield return Hold(Vector2.zero,1.95f);
                    Check(!car.Occupied && !tumble.Active && body.enabled && body.isGrounded &&
                          health.Hp==recoveredHp && !menu.HandsBusy,"parked exit remains normal and harmless");
                    if(failed)yield break;
                    // Heal through the existing inventory wheel, exactly as HealthOnly
                    // exercises it. Fatal test must start at full HP independently of the
                    // moderate fall; injured players can naturally die in fewer hits.
                    int kits=health.Count(false);
                    if(health.Hp<health.Max)
                    {
                        var wheel=menu.Wheel;
                        wheel.Begin();
                        if(!wheel.Items)wheel.SwitchTab();
                        wheel.Point(new Vector2(3,-3));
                        Check(wheel.Selected==Gear.Kit,"select actual medkit through inventory");
                        wheel.End(true);
                        yield return Hold(Vector2.zero,.3f);
                        Check(health.Hp==health.Max && health.Count(false)==kits-1,"restore full health with a real medkit before severe test");
                    }
                    else Check(health.Hp==health.Max && health.Count(false)==kits,"harmless moderate fall leaves full health; no unnecessary medkit");
                    if(failed)yield break;
                    yield return BoardStopped();
                    if(failed)yield break;
                }

                // Severe jump or impact starts from ordinary throttle on the open desert.
                yield return Accelerate(25f);
                if(failed)yield break;
                Vector3 facing=Forward();
                float severeSpeed=car.Speed;
                int cash=menu.Ledger.For(GetComponent<Cast>().IsJesse).Cash;
                string name=crash?"MesaCrashEjection":"MesaFastExit";
                int glassBefore=car.BrokenWindows;
                if(crash)
                {
                    Check(!car.WindshieldBroken,"front windshield intact before real impact");
                    // A visible, opt-in narrow pole makes the actual collision deterministic.
                    // The normal layer-0 collider is detected by Street.BlocksCar.
                    pole=GameObject.CreatePrimitive(PrimitiveType.Cube);
                    pole.name="QA ejection pole";
                    pole.layer=0;
                    pole.transform.SetPositionAndRotation(car.Position+facing*24f+Vector3.up*2.6f,
                        Quaternion.Euler(0,car.Heading,0));
                    pole.transform.localScale=new Vector3(.34f,5.2f,.34f);
                    pole.GetComponent<Renderer>().sharedMaterial=
                        GameObject.Find("Backyard__YSand").GetComponent<Renderer>().sharedMaterial;
                    Physics.SyncTransforms();
                    InputVector=Vector2.up;
                    yield return Shot("MesaCrashPole");
                    for(float t=0;t<4 && car.Seated && car.Condition==1;t+=Step)
                    {severeSpeed=Mathf.Max(severeSpeed,car.Speed);yield return null;}
                    InputVector=Vector2.zero;
                    var nose=car.Position+facing*2.27f+Vector3.up*.8f;
                    bool realHit=Vector3.Distance(pole.GetComponent<Collider>().ClosestPoint(nose),nose)<.45f;
                    Check(severeSpeed>=Car.EjectClosing && car.Condition<1 && car.Speed==0 &&
                          car.DentedParts>0 && realHit && !car.Occupied && tumble.Active,
                        "strong physical pole impact stops/damages car and ejects driver without E");
                    Check(Mathf.Abs(car.AlignmentPull)>.001f && Mathf.Abs(car.AlignmentPull)<.03f && car.HoodLeaking,
                        "severe front contact starts restrained hood steam and small steering offset");
                    Vector3 seat=Quaternion.Euler(0,-car.Heading,0)*(tumble.StartFocus-car.Position);
                    Check(tumble.StartedInSeat && Mathf.Abs(seat.x+.39f)<.23f &&
                        Mathf.Abs(seat.y-.695f)<.30f && Mathf.Abs(seat.z-.155f)<.25f,
                        "launch begins at actual seated pelvis, not a doorstep or walking pose");
                    yield return CrashSequence();
                }
                else yield return AnimatedExit("MesaFastExit");
                yield return ObserveFall(facing,severeSpeed,name,false);
                if(crash)
                {
                    Check(tumble.CrossedWindshield && car.WindshieldBroken &&
                        car.BrokenWindows==glassBefore+1 && car.WindshieldGlassFraction>0 && car.WindshieldGlassFraction<.05f,
                        $"physical head/crown crossing tears the real front pane, {car.WindshieldGlassFraction:P2} at perimeter");
                    Check(tumble.HoodPenetration<.16f,$"driver stays above solid hood, depth={tumble.HoodPenetration:F3}, real hood contacts={tumble.HoodContacts}");
                }
                if(failed)yield break;
                if(crash)yield return CrashOutcome(name,cash);
                else yield return FatalOutcome(name,cash);
            }
            finally
            {
                UseHatch=false;InputVector=Vector2.zero;car.TestKey=KeyCode.None;car.TestBrake=false;
                if(pole)Destroy(pole);
            }
        }
    }
}
