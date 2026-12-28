using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace ABQ
{
    // External cameras use the travel vector and keep a level horizon.
    // Avoid a half-turn when the nose passes through vertical in a flip.
    internal struct FlightView
    {
        float blend,heading;
        internal float Pitch,Height;
        internal float Pullback=>blend*.88f;

        internal float Follow(float roadYaw,float takeoff,Vector3 velocity,float climb,bool flying,float dt)
        {
            if(flying)
            {
                float course=Mathf.Atan2(velocity.x,velocity.z)*Mathf.Rad2Deg;
                float alignment=Mathf.Abs(Mathf.DeltaAngle(takeoff,course));
                float amount=Mathf.InverseLerp(4,17,velocity.magnitude)*Mathf.InverseLerp(95,40,alignment);
                heading=Mathf.LerpAngle(takeoff,course,amount);
            }
            float k=1-Mathf.Exp(-(flying?3.1f:4.6f)*dt);
            blend=Mathf.Lerp(blend,flying?1:0,k);
            // Lag the rise a little and look further down on descent. Keep
            // that offset through the first instant of suspension compression.
            float descent=flying?Mathf.Clamp(-climb,-8,15):0;
            Height=Mathf.Lerp(Height,descent*.035f,1-Mathf.Exp(-7*dt));
            Pitch=Mathf.Lerp(Pitch,descent*.65f,1-Mathf.Exp(-4.8f*dt));
            return flying?heading:Mathf.LerpAngle(roadYaw,heading,blend);
        }
    }

    internal sealed partial class Car : System.IDisposable
    {
        enum State { Parked, Entering, Driving, Leaving, MovingLeaving }
        readonly Walk walk;
        readonly Cast actorCast;
        readonly WalterMotion pose;
        readonly CharacterController controller;
        readonly Mesa model;
        readonly Street street;
        readonly CarAudio audio;
        readonly DesertDust dust;
        readonly TireTracks tracks;
        readonly CarExhaustVfx exhaust;
        readonly float walkFov,walkNear;
        internal float OnFootFov=>walkFov;
        internal float OnFootNear=>walkNear;
        Vector3 exitViewCar;
        float exitFov,exitNear;
        readonly Vector3 threshold;
        State state;
        Pose start,viewStart;
        FlightView flightView;
        float phase,releasedDoor,flash,blink,notice,orbit,lookPitch,lookDelay,followYaw,reach,crashOrbit;
        string message;
        int signal;
        bool cancelArmed,hazards,shut,locked=true;
        bool? manualLight;
        bool jesseIgnition;

        internal bool IsJesse { get; }
        internal bool OwnsActor=>!IsJesse || actorCast.IsJesse;
        internal bool CanUseKey=>IsJesse?OwnsActor && !jesseIgnition:walk.Keys.Owned;
        internal bool HasIgnitionKey=>IsJesse?jesseIgnition:walk.Keys.InIgnition;
        internal Street World=>street;
        internal Transform Root=>model.Root;
        internal float Dirt=>model.Grime.Amount;
        internal Vector3 DriverThresholdWorld=>model.Root.TransformPoint(threshold);
        internal float HalfLength=>IsJesse?2.63f:2.45f;
        internal float HalfWidth=>IsJesse?.98f:1.02f;
        internal string DisplayName=>IsJesse?"El Camino":"Cernado Mesa";

        internal bool Occupied=>state!=State.Parked;
        internal bool Seated=>state==State.Driving;
        internal bool ExitingAtSpeed=>state==State.MovingLeaving;
        internal Vector3 WindshieldFocus=>model.Body.TransformPoint(IsJesse?model.FrontGlassCentre:new Vector3(-.39f,1.37f,.73f));
        // Probe-only geometric visibility: a real windshield/near side glass is
        // transmissive, whereas a rear panel, roof, dashboard or solid wall is not.
        internal bool WindshieldReadable(Camera camera)=>ViewPoint(camera,WindshieldFocus,true);
        internal bool DriverReadable(Camera camera,Vector3 point)=>ViewPoint(camera,point,false);
        bool ViewPoint(Camera camera,Vector3 point,bool glass)
        {
            var uv=camera.WorldToViewportPoint(point);
            if(uv.z<=0 || uv.x<.04f || uv.x>.96f || uv.y<.05f || uv.y>.95f)return false;
            var direction=point-camera.transform.position;float distance=direction.magnitude;
            if(distance<.10f)return false;
            direction/=distance;
            if(Physics.Raycast(camera.transform.position,direction,Mathf.Max(0,distance-.08f),1,QueryTriggerInteraction.Ignore))return false;
            // Transparent front side glass may be in front of the view; continue
            // tracing rather than treating it as proof the windshield is visible.
            float passed=0;
            for(int ray=0;ray<6 && passed<distance+.08f;ray++)
            {
                if(!model.Windows.Query(new Ray(camera.transform.position+direction*passed,direction),
                    distance+.08f-passed,out var hit))return true;
                float at=passed+hit.Distance;
                if(at>=distance-.08f || glass && hit.Pane==0)return true;
                if(hit.Pane is not (0 or 1 or 2))return false; // actual opaque pillar/roof/panel
                passed=at+.025f;
            }
            return passed>=distance-.08f;
        }
        internal Vector3 ReleaseForward {get;private set;}
        internal float ReleaseSpeed {get;private set;}
        MesaHood hood;
        internal void EnableHoodContact()
        {
            hood??=IsJesse?new MesaHood(model.Body,model.CrashHood):new MesaHood(model.Body);
            hood.Enable(true);
        }
        internal void DisableHoodContact()=>hood?.Enable(false);
        internal float HoodDepth(Vector3 point)=>hood?.Depth(point)??0;
        internal float ExitProgress=>ExitingAtSpeed?phase:0;
        internal bool Locked=>locked;
        bool inside;
        Renderer[] cabinHead;
        List<(Renderer surface,ShadowCastingMode shadows,bool forceOff)> cabinHeadState;
        internal bool Inside
        {
            get=>inside;
            private set
            {
                if(inside==value)return;
                inside=value;
                if(IsJesse)SetCabinHeadHidden(value);
            }
        }

        // First-person eyes are inside/near the animated head. Mask only the
        // six separate Jesse head surfaces, retaining hands, clothing, shadows
        // and the original Mesa driver's camera path.
        void SetCabinHeadHidden(bool hide)
        {
            if(hide)
            {
                if(cabinHead==null)
                {
                    var jesse=actorCast?actorCast.transform.Find("Jesse"):null;
                    if(!jesse)return;
                    cabinHead=System.Array.FindAll(jesse.GetComponentsInChildren<Renderer>(true),
                        surface=>surface.name is "JP • Face" or "JP • Eyes" or "JP • Ear L" or "JP • Ear R"
                            or "JP • Expression" or "JP_SweptHair");
                }
                cabinHeadState??=new(cabinHead.Length);
                foreach(var surface in cabinHead)
                {
                    if(!surface)continue;
                    cabinHeadState.Add((surface,surface.shadowCastingMode,surface.forceRenderingOff));
                    // Expression does not originally cast shadows. Do not
                    // introduce any new shadow merely to hide that layer.
                    if(surface.shadowCastingMode==ShadowCastingMode.Off)surface.forceRenderingOff=true;
                    else surface.shadowCastingMode=ShadowCastingMode.ShadowsOnly;
                }
            }
            else if(cabinHeadState!=null)
            {
                foreach(var saved in cabinHeadState)
                {
                    if(!saved.surface)continue;
                    saved.surface.shadowCastingMode=saved.shadows;
                    saved.surface.forceRenderingOff=saved.forceOff;
                }
                cabinHeadState.Clear();
            }
        }
        internal bool Lights=>Running && (manualLight??(walk.Sky.Sun.y<.13f));
        internal bool LeftBlink=>flash>0 || (hazards || signal<0) && blink<.38f;
        internal bool RightBlink=>flash>0 || (hazards || signal>0) && blink<.38f;
        internal KeyCode TestKey;
        internal bool TestBrake,TestHorn;
        bool Down(KeyCode k)=>Probe.Active?TestKey==k:Input.GetKeyDown(k);
        bool Use=>Probe.Active?Probe.UseHatch:Input.GetKeyDown(KeyCode.E);

        internal Car(Walk owner,WalterMotion actor,CharacterController body) :
            this(owner,actor,body,false,null,new Vector3(7.33f,0,-12.52f),Quaternion.Euler(0,180,0)) { }

        internal Car(Walk owner,WalterMotion actor,CharacterController body,Street sharedStreet,Vector3 spawn,Quaternion heading) :
            this(owner,actor,body,true,sharedStreet,spawn,heading) { }

        Car(Walk owner,WalterMotion actor,CharacterController body,bool jesse,Street sharedStreet,Vector3 spawn,Quaternion heading)
        {
            IsJesse=jesse;
            model=jesse?new Mesa(true):new Mesa();
            street=sharedStreet??new Street(model.Root);
            if(sharedStreet!=null)sharedStreet.RegisterVehicle(model.Root);
            walk=owner;
            actorCast=owner.GetComponent<Cast>();
            pose=actor;
            controller=body;
            walkFov=walk.view.fieldOfView;
            walkNear=walk.view.nearClipPlane;
            var standing=jesse?model.SeatRig.Threshold:new Vector3(-1.47f,0,.15f);
            if(jesse)
            {
                // The authored sill anchor is close to the car body; the
                // controller must land beyond the hull with capsule clearance.
                standing.x=Mathf.Min(standing.x,-HalfWidth-body.radius-.08f);
                model.SeatRig.Threshold=standing;
            }
            threshold=standing;
            model.Root.SetPositionAndRotation(spawn,heading);
            model.Axles(0,0,0,0,0,0);
            audio=new CarAudio(model.Root.gameObject,jesse);
            dust=new DesertDust(model.Root,walk.view.transform,model.HalfTrack,model.Wheelbase*.5f);
            tracks=new TireTracks(jesse?.113f:.107f);
            exhaust=new CarExhaustVfx(model.Body,walk.view.transform,model.ExhaustOutlets,model.HoodOutlets,jesse?"El Camino":"Mesa");
            Feedback(.01f);
        }

        bool AtDriverDoor(Vector3 local)=>IsJesse?Mathf.Abs(local.x-threshold.x)<.75f &&
            Mathf.Abs(local.z-threshold.z)<1.17f && Mathf.Abs(local.y-threshold.y)<.45f:
            local.x<-.8f && local.x> -2.35f && Mathf.Abs(local.z-.24f)<1.17f && Mathf.Abs(local.y)<.45f;

        // Walk arbitrates the physical E/U input once for both cars. At-door
        // priority wins over another car merely within remote-lock distance.
        internal float ApproachPriority(Vector3 actorPos)
        {
            if(Occupied || unattended || Slide.Active)return float.PositiveInfinity;
            var local=model.Root.InverseTransformPoint(actorPos);
            float sq=local.sqrMagnitude;
            return sq>100?float.PositiveInfinity:AtDriverDoor(local)?sq:100+sq;
        }

        bool InsertIgnition()
        {
            if(!IsJesse)return walk.Keys.InsertIntoIgnition(model.Body);
            if(!OwnsActor || jesseIgnition)return false;
            jesseIgnition=true;if(model.IgnitionKey)model.IgnitionKey.SetActive(true);audio.Click();return true;
        }

        bool RemoveIgnition()
        {
            if(!IsJesse)return walk.Keys.RemoveFromIgnition();
            if(!OwnsActor || !jesseIgnition)return false;
            jesseIgnition=false;if(model.IgnitionKey)model.IgnitionKey.SetActive(false);audio.Click();return true;
        }

        void Lock(bool value)
        {
            locked=value;
            flash=value?.22f:.41f;
            audio.Lock(value);
        }

        void Tell(string text)
        {
            notice=1.6f;
            message=text;
        }

        internal bool Approach(bool available,float dt,bool edges=true)
        {
            if(!available || unattended || Slide.Active)return false;
            Vector3 local=model.Root.InverseTransformPoint(walk.transform.position);
            if(local.sqrMagnitude>100)return false;
            if(OnSide)
            {
                if(local.sqrMagnitude<=25)walk.menu.MovementHint="F1   Поставить на колёса";
                return false;
            }
            bool keys=CanUseKey;
            bool canBoard=OwnsActor && (keys || (!locked && HasIgnitionKey));
            bool byDoor=AtDriverDoor(local);
            if(!OwnsActor)
            {
                if(byDoor)walk.menu.MovementHint="Эта машина Джесси";
                return false;
            }
            if(edges && Down(KeyCode.U))
            {
                if(!TrunkClosed){Tell("Сначала закройте багажник");return false;}
                if(keys)Lock(!locked);
                Tell(!keys?"Нужна связка ключей":locked?"Машина заперта":"Машина открыта");
            }
            if(byDoor && !TrunkClosed)
            {
                walk.menu.MovementHint=IsJesse?"Сначала поднимите борт":"Сначала закройте багажник";
                return false;
            }
            if(notice>0)walk.menu.MovementHint=message;
            else if(byDoor)walk.menu.MovementHint=!canBoard?"Нужны ключи со столика":
                locked?"E   Отпереть и сесть":"E   Сесть за руль";
            if(!byDoor || !canBoard || !edges || !Use)return false;
            if(locked)Lock(false);
            walk.Keys.Pocket();
            walk.Cash.Pocket();
            walk.menu.Wheel.FreeHand();
            walk.Weapon.Show(false);
            walk.menu.MovementHint=walk.menu.HatchHint=null;
            walk.menu.HandsBusy=true;
            controller.enabled=false;
            walk.transform.GetPositionAndRotation(out start.position,out start.rotation);
            walk.view.transform.GetPositionAndRotation(out viewStart.position,out viewStart.rotation);
            state=State.Entering;
            phase=notice=lookDelay=orbit=lookPitch=crashOrbit=0;
            flightView=default;
            reach=5.8f;
            followYaw=Heading;
            shut=false;
            return true;
        }

        void Leave()
        {
            if(rocking){Tell("Дождитесь остановки машины");return;}
            if(OnSide && !Airborne)
            {
                if(!RolledExitPoint(out var spot)){Tell("Нет места для выхода");return;}
                if(Inside)HDCamera.GetOrCreate(walk.view).Reset();
                state=State.Parked;Inside=hazards=cancelArmed=Handbrake=false;
                signal=0;manualLight=null;audio.Horn(false);
                walk.transform.SetPositionAndRotation(spot,Quaternion.Euler(0,Heading,0));
                walk.view.fieldOfView=walkFov;
                walk.view.nearClipPlane=walkNear;
                walk.view.cullingMask=~0;
                walk.SetOrbit(Heading+90,10,2.1f);
                walk.menu.HandsBusy=false;
                controller.enabled=true;
                pose.Drive(0,.016f);
                return;
            }
            if(Airborne)
            {
                // E in flight is a voluntary bailout. Keep the vehicle's actual
                // trajectory and hand the driver to the same physical fall rig
                // used by a moving exit, instead of silently ignoring the input.
                walk.transform.SetPositionAndRotation(model.Body.position,model.Body.rotation);
                pose.Motorist(1,steer,gas-brake,.016f,model.SeatRig);
                var root=model.Root;
                var fallback=root.TransformPoint(threshold);
                releasedDoor=1;model.Door(1);audio.Door(true);
                Vector3 velocity=airVelocity+Vector3.up*verticalSpeed-root.right*2.35f+Vector3.up*1.15f;
                ReleaseDriver(velocity,0,fallback);
                return;
            }
            if(Mathf.Abs(speed)>WalkOffLimit)
            {
                state=State.MovingLeaving;
                walk.view.transform.GetPositionAndRotation(out viewStart.position,out viewStart.rotation);
                exitViewCar=Position;exitFov=walk.view.fieldOfView;exitNear=walk.view.nearClipPlane;
                phase=notice=orbit=lookDelay=lookPitch=0;
                if(Inside)HDCamera.GetOrCreate(walk.view).Reset();
                Inside=false;shut=false;
                audio.Door(true);audio.Horn(false);
                return;
            }
            var landing=model.Root.TransformPoint(threshold);
            landing.y=Street.Height(landing);
            if(!Street.CanStand(landing) || !model.DoorSweepClear()){Tell("У двери мало места");return;}
            state=State.Leaving;
            start=new Pose(landing,model.Root.rotation*Quaternion.Euler(0,-90,0));
            if(Inside)HDCamera.GetOrCreate(walk.view).Reset();
            shut=Inside=hazards=cancelArmed=Handbrake=false;
            phase=notice=orbit=lookDelay=lookPitch=0;
            speed=0;
            ResetSkid();
            manualLight=null;
            signal=0;
            Power(false);
            audio.Horn(false);
        }

        // Run the authored seated-to-door transfer on the current sprung car pose,
        // while the moving car still has inertia. Only then release the posed rig.
        void MovingExit(float dt)
        {
            Dynamics(Vector2.zero,false,dt);
            if(crashClosing>0)
            {
                Eject(crashVelocity,crashClosing);
                crashClosing=0;
                return;
            }
            phase=Mathf.Min(1,phase+dt/.72f);
            var root=model.Root;
            Vector3 doorstep=root.TransformPoint(threshold);
            doorstep.y=Street.Height(doorstep);
            model.Door(Ease(0,.40f,phase));
            walk.transform.SetPositionAndRotation(model.Body.position,model.Body.rotation);
            pose.Bailout(phase,dt,model.SeatRig);
            if(phase<1)return;
            Vector3 velocity=root.rotation*(LocalVelocity*.94f);
            // Follow the accelerating lateral push at the end of the animation.
            // Keep the lift small: he throws his body out, not a vertical jump.
            releasedDoor=1;
            // A small upward push at the sill keeps the bent/trailing limbs
            // airborne while inertia carries him forward (1.35m/s is <10cm
            // ballistic rise, not a vertical jump or added forward thrust).
            float lift=Mathf.Lerp(.60f,1.35f,Mathf.InverseLerp(4,23,Mathf.Abs(speed)));
            ReleaseDriver(velocity-root.right*2.65f+Vector3.up*lift,0,doorstep);
        }

        void Eject(Vector3 velocity,float closing)
        {
            // Match the last actual driver seat before exchanging animation for physics.
            // No walking pose, side teleport, or new artificial windshield geometry.
            walk.transform.SetPositionAndRotation(model.Body.position,model.Body.rotation);
            pose.Motorist(1,steer,gas-brake,.016f,model.SeatRig);
            var root=model.Root;
            var fallback=root.TransformPoint(threshold);
            fallback.y=Street.Height(fallback);
            EnableHoodContact();
            ReleaseDriver(velocity+Vector3.up*2.2f,closing,fallback);
        }

        void ReleaseDriver(Vector3 velocity,float closing,Vector3 fallback)
        {
            ReleaseSpeed=Mathf.Abs(speed);
            ReleaseForward=model.Root.forward*(speed<0?-1:1);
            if(Inside)HDCamera.GetOrCreate(walk.view).Reset();
            state=State.Parked;Inside=hazards=cancelArmed=false;
            signal=0;manualLight=null;
            if(closing>0){releasedDoor=0;model.Door(0);}
            // DriverFall interpolates from the currently visible camera/FOV.
            walk.view.cullingMask=~0;
            walk.menu.HandsBusy=true;walk.menu.MovementHint=walk.menu.HatchHint=null;
            if(walk.menu.Phone.Open)walk.menu.Phone.Toggle();
            audio.Horn(false);
            unattended=Airborne || closing==0 && Mathf.Abs(speed)>.1f;
            Power(false);
            walk.Fall.Start(velocity,closing,fallback);
        }

        // The abandoned car carries on independently; no throttle and a progressive stop.
        internal void Coast(float dt)
        {
            if(dt<=0)return;
            if(model.Tires.Mask!=0 && model.Tires.Advance(dt) && !Occupied && !unattended)
                model.Axles(steer,wheelAngle,speed,turnRate,Rpm,0);
            if(releasedDoor>0)
            {
                releasedDoor=Mathf.MoveTowards(releasedDoor,0,dt*1.45f);
                model.Door(Ease(0,1,releasedDoor));
                if(releasedDoor==0)audio.Door(false);
            }
            if(!unattended || Slide.Active)return;
            Dynamics(Vector2.zero,false,dt);
            if(!Airborne && Mathf.Abs(speed)<.03f){speed=0;unattended=false;Power(false);}
        }

        static float Ease(float a,float b,float value)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,value));

        bool boardLatch;
        float previousDriverSpeed;

        void Board(float dt)
        {
            bool enter=state==State.Entering;
            phase=Mathf.Min(1,phase+dt/1.53f);
            float progress=enter?phase:1-phase;
            float seat=Ease(.25f,.76f,progress);
            float align=Ease(0,.24f,progress);
            // Reverse travel uses the inner latch first. Grip leads the first angular motion.
            float open=Ease(.165f,.34f,progress)*(1-Ease(.70f,.85f,progress));
            if(!boardLatch && open>.004f){boardLatch=true;audio.Door(true);}
            model.Door(open);
            if(!shut && phase>.91f){shut=true;audio.Door(false);}
            var root=model.Root;
            var point=Vector3.Lerp(start.position,root.TransformPoint(threshold),align);
            var rotation=Quaternion.Slerp(start.rotation,root.rotation*Quaternion.Euler(0,90,0),align);
            walk.transform.SetPositionAndRotation(Vector3.Lerp(point,root.position,seat),Quaternion.Slerp(rotation,root.rotation,seat));
            pose.DriverLoad=Vector2.zero;
            pose.Motorist(seat,0,0,dt,model.SeatRig,enter?1:-1);
            float outside=Ease(.01f,.145f,progress)*(1-Ease(.24f,.37f,progress));
            float inside=Ease(.56f,.71f,progress)*(1-Ease(.85f,.97f,progress));
            if(!IsJesse && Mathf.Max(outside,inside)>.001f)
                pose.ApplyCarHandle(model.HandleWorld(inside>outside),outside>=inside?1:-1,Mathf.Max(outside,inside));
            Dynamics(Vector2.zero,false,dt);
            if(phase<1)return;
            boardLatch=false;
            previousDriverSpeed=speed;
            state=enter?State.Driving:State.Parked;
            if(enter)
            {
                if(HasIgnitionKey || InsertIgnition())Power(true);
            }
            else
            {
                walk.view.fieldOfView=walkFov;
                walk.view.nearClipPlane=walkNear;
                walk.view.cullingMask=~0;
                walk.SetOrbit(Heading+90,10,2.1f);
                walk.menu.HandsBusy=false;
                controller.enabled=true;
                pose.Drive(0,dt);
            }
        }

        void Indicate(int side)
        {
            hazards=false;
            signal=signal==side?0:side;
            blink=0;
            cancelArmed=false;
            audio.Click();
        }

        internal void Advance(float dt,float elapsed)
        {
            walk.menu.MovementHint=null;
            // P/Escape and the navigation keys belong to the handset. Keep the driver in
            // the seat until the handset is fully stowed, even on a simultaneous E press.
            if(Seated && !Slide.Active && Use && !walk.menu.Phone.Open && !walk.menu.Phone.Visible)Leave();
            bool changeKey=Seated && Down(KeyCode.F) && !walk.menu.Phone.Open && !walk.menu.Phone.Visible;
            if(!Occupied)return; // A moving exit detached the driver this frame.
            if(ExitingAtSpeed)MovingExit(dt);
            else if(!Seated)Board(dt);
            else
            {
                float powered=Running?elapsed:Cranking?Mathf.Max(0,elapsed-spinUp):0;
                AdvanceIgnition(elapsed);
                ConsumeFuel(powered);
                var input=Probe.Active?Probe.InputVector:new Vector2(
                    (Input.GetKey(KeyCode.D)?1:0)-(Input.GetKey(KeyCode.A)?1:0),
                    (Input.GetKey(KeyCode.W)?1:0)-(Input.GetKey(KeyCode.S)?1:0));
                bool usingPhone=walk.menu.Phone.Open || walk.menu.Phone.Visible;
                if((OnSide || Airborne) && usingPhone)input=Vector2.zero;
                FuelService(elapsed,OnSide || changeKey || input!=Vector2.zero);
                if(changeKey && !OnSide)
                {
                    if(Slide.Active || Mathf.Abs(speed)>.08f)Tell("Сначала остановитесь");
                    else if(HasIgnitionKey && !Running && !Cranking && !OutOfFuel)Power(true);
                    else if(RemoveIgnition())
                    {
                        Power(false);
                        Tell("Ключи в кармане");
                    }
                    else if(InsertIgnition())Power(true);
                }
                if(Down(KeyCode.L))manualLight=!Lights;
                if(Down(KeyCode.X))
                {
                    hazards=!hazards;
                    signal=0;
                    blink=0;
                    audio.Click();
                }
                if(Down(KeyCode.Q))Indicate(-1);
                if(Down(KeyCode.R))Indicate(1);
                if(Down(KeyCode.C))
                {
                    // A hard cut must not reproject pixels from the previous viewpoint.
                    HDCamera.GetOrCreate(walk.view).Reset();
                    Inside=!Inside;
                    orbit=lookPitch=lookDelay=crashOrbit=0;
                    followYaw=freeBody?flightHeading:Heading;
                    flightView=default;
                }
                Dynamics(input,Probe.Active?TestBrake:Input.GetKey(KeyCode.Space),dt,
                    usingPhone?0:AirControls.ReadPitch());
                if(crashClosing>0)
                {
                    Eject(crashVelocity,crashClosing);
                    crashClosing=0;
                    return;
                }
                if(signal!=0)
                {
                    if(signal*steer>.51f)cancelArmed=true;
                    if(cancelArmed && signal*steer<.17f)signal=0;
                }
                audio.Horn(Probe.Active?TestHorn:Input.GetKey(KeyCode.B));
                walk.transform.SetPositionAndRotation(model.Body.position,model.Body.rotation);
                float longitudinal=Mathf.Clamp((Speed-previousDriverSpeed)/Mathf.Max(.008f,dt),-9f,8f);
                previousDriverSpeed=Speed;
                var load=Airborne?Vector2.zero:new Vector2(Mathf.Clamp(tyres.LateralLoad/9f,-1,1),longitudinal/9f);
                pose.DriverLoad=Vector2.Lerp(pose.DriverLoad,load,1-Mathf.Exp(-dt*9.5f));
                pose.Motorist(1,steer,gas-brake,dt,model.SeatRig);
                if(notice>0)walk.menu.MovementHint=message;
            }
        }

        // One authoritative tick per active world frame, after movement. This
        // also ages detached VFX and audio fades while the player is falling,
        // driving, sleeping or walking away from the parked car.
        internal void WorldFeedback(float dt)
        {
            if(dt<=0)return;
            TickTrunk(dt);
            pairCooldown=Mathf.Max(0,pairCooldown-dt);
            if(!Occupied && !unattended && Rpm>0)
                Rpm=Mathf.MoveTowards(Rpm,0,dt*3200);
            hoodSteam?.TickHood(dt,model.Root.forward*speed);
            Feedback(dt);
        }

        void Feedback(float dt)
        {
            notice=Mathf.Max(0,notice-dt);
            flash=Mathf.Max(0,flash-dt);
            if(hazards || signal!=0)
            {
                bool wasOn=blink<.38f;
                blink=(blink+dt)%.76f;
                if(wasOn!=(blink<.38f))audio.Click();
            }
            model.Lamps(Lights,Seated && (brake>.08f || Handbrake),LeftBlink,RightBlink,Running && direction<0,Running,
                hazards || signal<0,hazards || signal>0);
            audio.Drive(Rpm,gas,Mathf.Abs(Speed),skid,Running,Inside,dt,direction*gear,
                Airborne,!Airborne && speed!=0 && Street.IsDustSurface(Position));
            model.Grime.Apply(model.Wheelbase);
            if(Seated && model.Grime.Washing)dust.Rinse(dt);
            if(Seated && !Airborne) dust.Vehicle(speed,slip,Running,Handbrake,brake>.08f,dt);
            else dust.Tick(dt);
            tracks.Advance(model,FrontSkid,RearSkid,!Airborne && (Occupied || unattended),Mathf.Abs(speed),dt);
            exhaust.Tick(speed,Rpm,Running,dt);
        }

        // A modest continuous driver-side bias only when a real solid obstacle
        // lies in a high-closing-speed forward path. Avoid hidden camera cuts.
        void ApproachImpactView(float dt)
        {
            float wanted=0;
            if(Seated && !Airborne && !Inside && lookDelay<=0 && speed>=EjectClosing)
            {
                var root=model.Root;
                float range=Mathf.Clamp(speed*.98f,8f,36f);
                var nose=root.TransformPoint(new Vector3(0,.82f,2.24f));
                if(Physics.BoxCast(nose,new Vector3(.77f,.33f,.12f),root.forward,out var hit,
                    root.rotation,range,1,QueryTriggerInteraction.Ignore) &&
                    Mathf.Abs(hit.normal.y)<.55f && -Vector3.Dot(root.forward*speed,hit.normal)>=EjectClosing)
                    wanted=100f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(range,range*.36f,hit.distance));
            }
            crashOrbit=Mathf.MoveTowards(crashOrbit,wanted,dt*140f);
        }

        internal void View(float dt)
        {
            var camera=walk.view;
            float mx=0,my=0;
            if(!Probe.Active && Seated)
            {
                mx=Input.GetAxisRaw("Mouse X")*2.35f*walk.menu.Sensitivity;
                my=Input.GetAxisRaw("Mouse Y")*1.93f*walk.menu.Sensitivity;
            }
            if(Mathf.Abs(mx)+Mathf.Abs(my)>.01f)lookDelay=1.25f;
            else lookDelay-=dt;
            orbit=Mathf.DeltaAngle(0,orbit+mx);
            lookPitch=Mathf.Clamp(lookPitch-my,Inside?-38:-16,Inside?42:36);
            if(lookDelay<0 && Mathf.Abs(speed)>.6f)
            {
                float k=1-Mathf.Exp(-3.2f*dt);
                orbit=Mathf.LerpAngle(orbit,0,k);
                lookPitch=Mathf.Lerp(lookPitch,0,k);
            }
            // Keep Mesa's established clip. El Camino needs the smaller cabin
            // plane; its driver's separately masked head will not obstruct it.
            camera.cullingMask=~0;
            camera.nearClipPlane=Inside?(IsJesse?.05f:.225f):walkNear;
            if(Inside)
            {
                orbit=Mathf.Clamp(orbit,-117,117);
                camera.fieldOfView=70;
                camera.transform.SetPositionAndRotation(model.Body.TransformPoint(IsJesse?model.SeatRig.Eye:new Vector3(-.39f,1.425f,.155f)),
                    model.Body.rotation*Quaternion.Euler(9+lookPitch,orbit,0));
                return;
            }
            float blend=state==State.Entering?Ease(.04f,.92f,phase):
                ExitingAtSpeed?Ease(0,.92f,phase):1;
            float pace=Mathf.InverseLerp(2,19,Airborne?airVelocity.magnitude:Mathf.Abs(Speed));
            float chase=Seated && !Airborne && speed>5 ? tyres.ChaseOffset : 0;
            float facing=flightView.Follow(Heading+chase,flightHeading,airVelocity,verticalSpeed,freeBody && !rocking,dt);
            float difference=Mathf.DeltaAngle(followYaw,facing);
            float maxTurn=155*dt;
            followYaw+=Mathf.Clamp(difference*(1-Mathf.Exp(-7.8f*dt)),-maxTurn,maxTurn);
            // Look over the open door during the transfer, then settle behind the axle.
            ApproachImpactView(dt);
            float side=Seated?crashOrbit:state==State.Leaving || ExitingAtSpeed?90*Ease(0,.78f,phase):Mathf.Sin(Mathf.PI*phase)*57;
            var pivot=freeBody || OnSide ? Position+model.Root.up*MassHeight+Vector3.up*(.92f-MassHeight) : model.Body.position+Vector3.up*.92f;
            pivot.y+=flightView.Height;
            float yaw=followYaw+orbit+side;
            var rotation=Quaternion.Euler(17+lookPitch+flightView.Pitch,yaw,0);
            Vector3 back=rotation*Vector3.back;
            float range=ClearBoom(pivot,back,6.55f+.76f*pace+flightView.Pullback);
            reach=Mathf.Min(range,Mathf.MoveTowards(reach,range,dt*4.8f));
            float close=Ease(6.3f,3.8f,reach);
            float pitch=17+lookPitch+flightView.Pitch+close*9;
            // Keep the eye above the roof when backed up to a wall. The steep
            // ray can also encounter a garage lintel, so constrain the final ray.
            float tight=Ease(3.55f,1.05f,reach);
            pitch=Mathf.Lerp(pitch,Mathf.Max(pitch,68),tight);
            rotation=Quaternion.Euler(pitch,yaw,0);
            back=rotation*Vector3.back;
            float eyeDistance=close>0 ? ClearBoom(pivot,back,Mathf.Lerp(reach,3.55f,tight)) : reach;
            camera.fieldOfView=Mathf.Lerp(ExitingAtSpeed?exitFov:walkFov,57+6*pace+close*13,blend);
            if(ExitingAtSpeed)camera.nearClipPlane=Mathf.Lerp(exitNear,walkNear,blend);
            var eye=ExitingAtSpeed?viewStart.position+Position-exitViewCar:viewStart.position;
            var point=Vector3.Lerp(eye,pivot+back*eyeDistance,blend);
            rotation=Quaternion.Slerp(viewStart.rotation,rotation,blend);
            if(state==State.Leaving)
            {
                float release=Ease(.46f,1,phase);
                var onFoot=Quaternion.Euler(10,Heading+90,0);
                point=Vector3.Lerp(point,start.position+Vector3.up*1.48f+onFoot*new Vector3(.38f,0,-2.1f),release);
                rotation=Quaternion.Slerp(rotation,onFoot,release);
                camera.fieldOfView=Mathf.Lerp(camera.fieldOfView,walkFov,release);
            }
            if(blend<1 || state==State.Leaving)
            {
                Vector3 ray=point-pivot;
                float length=ray.magnitude;
                if(length>.06f)point=pivot+ray/length*ClearBoom(pivot,ray/length,length);
            }
            camera.transform.SetPositionAndRotation(point,rotation);
        }

        internal static float ClearBoom(Vector3 pivot,Vector3 direction,float length)
        {
            // Cars are on layer 9. Include physical walls as well as detailed
            // glass and foliage proxies, without hitting the car itself.
            const int obstacles=1 | (1<<Revolver.TargetLayer);
            return Physics.SphereCast(pivot,.19f,direction,out var wall,length,obstacles,QueryTriggerInteraction.Ignore)
                ? Mathf.Clamp(wall.distance-.055f,.05f,length) : length;
        }

        public void Dispose()
        {
            if(IsJesse && Inside && walk && walk.view)walk.view.nearClipPlane=walkNear;
            Inside=false;
            dust?.Dispose();
            tracks.Dispose();
            exhaust?.Dispose();
            hoodSteam?.Dispose();
            audio.Dispose();
            hood?.Dispose();
            model.Dispose();
        }

        internal void AbortForRespawn()
        {
            if(!Occupied)return;
            if(IsJesse && Inside)walk.view.nearClipPlane=walkNear;
            state=State.Parked;Inside=hazards=cancelArmed=Handbrake=false;
            unattended=Airborne;
            signal=0;manualLight=null;releasedDoor=phase=notice=0;
            speed=gas=brake=0;
            ResetSkid();
            Power(false);audio.Horn(false);model.Door(0);hood?.Enable(false);
        }
    }
}

