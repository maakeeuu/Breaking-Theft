using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace ABQ
{
    [RequireComponent(typeof(CharacterController),typeof(WalterMotion))]
    public sealed partial class Walk : MonoBehaviour
    {
        public PauseMenu menu;
        public Camera view;
        public Volume lighting;
        public RoomSound sound;
        public Light sun;
        CharacterController body;
        WalterMotion motion;
        internal VitalSigns Health { get; private set; }
        Pose spawn;
        readonly HeroSession heroSession=new();
        SwitchFlight flight;
        int flightReleaseFrame=-1;
        internal bool SwitchFlightRunning=>flight?.Running==true;
        internal bool SwitchInputLocked=>SwitchFlightRunning || flightReleaseFrame==Time.frameCount;
        internal float SwitchFlightProgress=>flight?.Progress??0f;
        internal string SwitchFlightPhase=>flight?.Phase??"Idle";
        internal bool BeginSwitchFlight(bool jesse)=>flight!=null && flight.Begin(jesse);
        internal void SkipSwitchFlight(){if(SwitchFlightRunning){flight.Stop(true);flightReleaseFrame=Time.frameCount;}}
        internal void AbortSwitchFlight(){if(SwitchFlightRunning){flight.Stop(false);flightReleaseFrame=Time.frameCount;}}
        internal void DrawSwitchFlight()=>flight?.Draw();
        internal CashCarry Cash { get; private set; }
        internal HouseKeys Keys { get; private set; }
        internal Revolver Weapon { get; private set; }
        internal bool TestAim, TestFire, TestReload, TestDropWeapon, TestTakeWeapon;
        internal Vector2 TestLook; // QA mouse axes, consumed once through normal orbit controls.
        YardAccess access;
        internal PoolTravel Pool { get; private set; }
        internal Passage Doors { get; private set; }
        internal bool Jumping { get; private set; }
        const float Gravity=12.8f;
        float vertical, launchSpeed, impactCooldown;
        bool quiet, boardJump;
        float groundStep;
        internal DriverFall Fall {get;private set;}
        Cast actorCast;
        Car driver;
        Car[] vehicles;
        internal Car MesaCar { get; private set; }
        internal Car JesseCar { get; private set; }
        internal FuelInteraction Fuel {get; private set;}
        internal DrinkVending Vending {get; private set;}
        internal System.Collections.Generic.IReadOnlyList<Car> Vehicles => vehicles;
        internal Car Car => driver ?? (actorCast && actorCast.IsJesse?JesseCar:MesaCar);
        internal bool CanSwitchHero => !DucatiOccupied && !NpcSandbox && !menu.AppearanceMenuOpen && !SwitchInputLocked && body && body.enabled && (driver==null || !driver.Occupied) &&
            Fall!=null && !Fall.Active && !Health.Dead && !Jumping && !Pool.Wet && !access.Moving &&
            !menu.Paused && !menu.SleepBusy && !WorldTraversalActive && !menu.HandsBusy && !menu.Phone.Open && !menu.Phone.Visible &&
            !menu.Wheel.Active && !Keys.Busy && !Cash.Busy;
        internal HeroCheckpoint CurrentCheckpoint => new(transform.position,transform.rotation,yaw,pitch,distance,access.Below);
        internal Car NearbyVehicle(float range)
        {
            Car closest=null;float best=range*range;
            if(vehicles==null)return null;
            foreach(var vehicle in vehicles)
            {
                float d=(vehicle.Position-transform.position).sqrMagnitude;
                if(d<best){best=d;closest=vehicle;}
            }
            return closest;
        }
        internal DesertDust dust;
        CityAmbience ambience;
        bool ambienceActive;
        internal DayNight Sky { get; private set; }
        internal DynamicEnvironment Environment { get; private set; }
        internal WorldInterior Interior { get; private set; }
        HDAdditionalCameraData hd;
        Vector3 velocity;
        readonly GroundLocomotion ground = new GroundLocomotion();
        Cast groundCast;
        internal GroundGait TestGait;
        internal GroundGait RequestedGait {get; private set;}
        internal Vector3 GroundTargetVelocity {get; private set;}
        internal Vector3 GroundActualVelocity {get; private set;}
        internal float GaitExertion => ground.Exertion;
        internal float GroundAcceleration {get; private set;}
        internal BodyDynamics Dynamics {get; private set;}
        float jumpGather, jumpPose, boostHeld, lastShift = -10;
        int lastGroundTick=-2, supportTick=-2;
        float contactGrip=1;
        Vector3 contactNormal=Vector3.up;
        void RememberTraction(MotionSupportReadout s)
        {
            supportTick=-2; contactGrip=1; contactNormal=Vector3.up;
            if(!s.Active)return;
            var a=s.Left; var b=s.Right;
            float wA=a.Supported?(a.Locked?1f:.12f):0f,wB=b.Supported?(b.Locked?1f:.12f):0f;
            float sum=wA+wB; if(sum<=.001f)return;
            static float Grip(FootSurfaceKind k)=>k switch {
                FootSurfaceKind.Loose=>.79f,FootSurfaceKind.Grass=>.89f,FootSurfaceKind.Tread=>.93f,_=>1f
            };
            contactGrip=(wA*Grip(a.Surface)+wB*Grip(b.Surface))/sum;
            contactNormal=(wA*a.TerrainNormal+wB*b.TerrainNormal).normalized;
            supportTick=Time.frameCount;
        }
        bool briskWalk, sprintHeld;
        float turnRate;

        GroundGait ReadGait(float dt)
        {
            if(Probe.Active)return TestGait;
            if(Input.GetKeyDown(KeyCode.CapsLock))briskWalk=!briskWalk;
            bool shift=Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift);
            if(Input.GetKeyDown(KeyCode.LeftShift)||Input.GetKeyDown(KeyCode.RightShift)){
                sprintHeld=Time.unscaledTime-lastShift<=.32f; lastShift=Time.unscaledTime;
            }
            boostHeld=shift?boostHeld+dt:0;
            if(!shift)sprintHeld=false;
            if(Input.GetKey(KeyCode.Z))return GroundGait.Slow;
            if(shift)return sprintHeld?GroundGait.Sprint:boostHeld<.65f?GroundGait.Jog:GroundGait.Run;
            return briskWalk?GroundGait.Brisk:GroundGait.Walk;
        }
        void ClearGroundMotion()
        {
            CancelWorldTraversal(); ground.Reset(); Dynamics?.Reset(); motion.ResetFootContacts(); supportTick=-2;
            GroundActualVelocity=GroundTargetVelocity=Vector3.zero; GroundAcceleration=0;
            jumpGather=jumpPose=boostHeld=0; lastShift=-10; sprintHeld=false; lastGroundTick=-2;
        }
        void OnControllerColliderHit(ControllerColliderHit hit)=>Dynamics?.Observe(hit);
        float yaw=-28, pitch=9, distance=1.86f, boom=1.86f;
        int previous=-1;
        const int World=(1<<0)|(1<<9);

        void Awake()
        {
            if (!TryGetComponent<Cast>(out actorCast)) actorCast=gameObject.AddComponent<Cast>();
            motion=GetComponent<WalterMotion>();
            groundCast=GetComponent<Cast>();
            var variants=Resources.Load<ShaderVariantCollection>("ABQ/StreetVariants");
            if(variants && !variants.isWarmedUp)variants.WarmUp();
            Weapon = new Revolver(this,motion);
            Keys = new HouseKeys(this,motion);
            Cash = new CashCarry(this,motion,menu.Ledger);
            body=GetComponent<CharacterController>();
            hd=view.GetComponent<HDAdditionalCameraData>();
            menu.Upscaler.Attach(view);
            menu.ApplyUpscalerPreference();
            motion.OnStep+=sound.Step;
            dust=new DesertDust(transform,view.transform);
            motion.OnStep+=dust.Step;
            access=new YardAccess(this,body,motion);
            Pool=new PoolTravel(this,body,motion);
            spawn=new Pose(transform.position,transform.rotation);
            Health=new VitalSigns(this);
            Doors=new Passage(transform,motion);
            groundStep=body.stepOffset;
            Sky=new DayNight(this);
            Environment=new DynamicEnvironment(this);
            Environment.Reset(transform.position,menu.SkyMinutes);
            Fall=new DriverFall(this);
            MesaCar=new Car(this,motion,body);
            JesseCar=new Car(this,motion,body,MesaCar.World,VehicleWorldPolicy.JesseParking,
                Quaternion.Euler(0,VehicleWorldPolicy.JesseParkingHeading,0));
            vehicles=new[]{MesaCar,JesseCar};
            SpawnDucati();
            Fuel=new FuelInteraction(this,motion);
            Vending=new DrinkVending(this,motion,MesaCar.World.VendingMachines);
            Dynamics=new BodyDynamics(this,body);
            if(!TryGetComponent<AnimationDebugOverlay>(out _))gameObject.AddComponent<AnimationDebugOverlay>();
            Interior=new WorldInterior();
            Televisions=new HouseTelevisions(this);
            if(!Probe.Active || PauseMenu.StoryTest || Probe.MeasureVehicles)Rv=new Motorhome(this);
            ambience=new CityAmbience();
            Streets=menu.StreetPlan();
            Flow=new Traffic(this,Streets);
            Crowd=new Passers(this);
            flight=new SwitchFlight(this,actorCast);
            menu.rayTracingAvailable=SystemInfo.supportsRayTracing && SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D12
                && GraphicsSettings.currentRenderPipeline is HDRenderPipelineAsset asset && asset.currentPlatformRenderPipelineSettings.supportRayTracing;
            if(Probe.Active) gameObject.AddComponent<Probe>();
        }

        void OnDisable()
        {
            AbortDucati();
            AbortSwitchFlight();
            if(WorldTraversalActive)CancelWorldTraversal();
            ambience?.Reset();
            Fuel?.Cancel();
            Vending?.Interrupt();
            if(windowActive)EndWindowVault(false);
        }

        void OnDestroy()
        {
            Crowd?.Dispose();
            Flow?.Dispose();
            Televisions?.Dispose();
            DisposeTraversalAudio();
            Dynamics?.Dispose();
            flight?.Dispose();
            Fall?.Dispose();
            if(motion && sound)motion.OnStep-=sound.Step;
            if(dust!=null)
            {
                motion.OnStep-=dust.Step;
                dust.Dispose();
            }
            Vending?.Dispose();
            DisposeDucati();
            Rv?.Dispose();
            JesseCar?.Dispose();
            MesaCar?.Dispose();
            MesaCar?.World?.Dispose();
            Sky?.Dispose();
            Environment?.Dispose();
            ambience?.Dispose();
            Health?.Dispose();
            Cash?.Dispose();
            Keys?.Dispose();
            Weapon?.Dispose();
        }

        void Quality()
        {
            int g=menu.GraphicsLevel;
            bool dxr=menu.RayTracing;
            var budget=menu.Budget;
            int k=budget.Key | (dxr?4:0);
            if(k==previous)return;
            bool baseChanged=previous<0 || (previous&7)!=(k&7);
            previous=k;
            var p=lighting.profile;
            p.TryGet<ScreenSpaceAmbientOcclusion>(out var ao);
            ao.rayTracing.Override(dxr);
            ao.intensity.Override(dxr?1.18f:1.55f);
            // HDRP reads the quality table unless the volume uses custom settings.
            // Sandia's first ray-traced preset uses one sample per pixel.
            ao.quality.Override(dxr?0:g);
            p.TryGet<ScreenSpaceReflection>(out var reflections);
            reflections.enabled.Override(budget.Reflections);
            p.TryGet<GlobalIllumination>(out var gi);
            gi.enable.Override(budget.Indirect);
            p.TryGet<ContactShadows>(out var cs);
            cs.enable.Override(budget.Contacts);
            if(p.TryGet<SandiaSky>(out var sky))sky.updatePeriod.Override(budget.SkyPeriod);
            hd.customRenderingSettings=true;
            hd.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)FrameSettingsField.RayTracing]=true;
            hd.renderingPathCustomFrameSettings.SetEnabled(FrameSettingsField.RayTracing,dxr);
            sun.GetComponent<HDAdditionalLightData>().SetShadowResolution(budget.ShadowResolution);
            if(baseChanged)
            {
                menu.ApplySamplingQuality(hd);
                menu.Upscaler.Apply();
            }
            Debug.Log($"ABQ quality {g}, DXR ambient occlusion {dxr}. Hardware supported: {menu.rayTracingAvailable}");
        }

        bool SupportedCheckpoint(HeroCheckpoint checkpoint)
        {
            Vector3 p=checkpoint.Position;
            if(!float.IsFinite(p.x) || !float.IsFinite(p.y) || !float.IsFinite(p.z) ||
               Mathf.Abs(p.x)>Street.Limit-.36f || Mathf.Abs(p.z)>Street.Limit-.36f)return false;
            // Use the physical floor at these feet, never a coarse terrain
            // height: Jesse has three floors and Walter has a crawlspace.
            if(!Physics.Raycast(p+Vector3.up*.18f,Vector3.down,out var floor,.40f,1,QueryTriggerInteraction.Ignore) ||
                floor.normal.y<.65f)return false;
            if(checkpoint.Below && (p.y>-.6f || Interior.At(p)!=InteriorKind.Walter))return false;
            float radius=checkpoint.Below?.34f:.241f;
            float height=checkpoint.Below?1.05f:1.79f;
            // Match normal controller skin tolerance and allow contact with
            // sloping floors, but reject solids above and other vehicles.
            float inset=Mathf.Min(.035f,body.skinWidth);
            return !Physics.CheckCapsule(p+Vector3.up*(radius+.07f),p+Vector3.up*(height-radius),
                radius-inset,World,QueryTriggerInteraction.Ignore);
        }

        HeroCheckpoint? FindHome(bool jesse)
        {
            // Actual clear floor endpoints from JesseHouseProbe's staircase
            // traversal and Walter's authored starting point. Use a short ray
            // to settle each candidate onto its own floor, never another storey.
            Vector3[] candidates=jesse?new[]{JesseHouseSite.Centre+new Vector3(.4f,.32f,-.92f),
                JesseHouseSite.Centre+new Vector3(4.91f,.32f,-3.43f),
                JesseHouseSite.Centre+new Vector3(-1.64f,.77f,-.92f)}:
                new[]{spawn.position,spawn.position+Vector3.right*.65f,spawn.position+Vector3.left*.65f,
                    spawn.position+Vector3.forward*.65f,spawn.position+Vector3.back*.65f};
            foreach(Vector3 estimate in candidates)
            {
                if(!Physics.Raycast(estimate+Vector3.up*.18f,Vector3.down,out var floor,.40f,1,QueryTriggerInteraction.Ignore) ||
                    floor.normal.y<.65f)continue;
                // Preserve Walter's established authored spawn exactly when it
                // remains clear. Jesse's indoor anchors are floor references.
                Vector3 point=!jesse && estimate==spawn.position?spawn.position:floor.point+Vector3.up*.016f;
                if(Interior.At(point)!=(jesse?InteriorKind.Jesse:InteriorKind.Walter))continue;
                var candidate=new HeroCheckpoint(point,jesse?JesseHouseSite.Facing:spawn.rotation,
                    jesse?180f:-28f,9f,1.86f,false);
                if(SupportedCheckpoint(candidate))return candidate;
            }
            return null;
        }

        internal bool PrepareHeroSwitch(out HeroCheckpoint incoming)
        {
            incoming=default;
            if(!CanSwitchHero || Rv?.Inside==true || menu.BloodActive || !actorCast.IsJesse && !menu.JesseUnlocked)return false;
            Physics.SyncTransforms();
            if(!heroSession.TrySwitch(actorCast.IsJesse,CurrentCheckpoint,SupportedCheckpoint,FindHome,out incoming))return false;
            // Stow the old hero's hand props before changing ownership. The
            // world copies, physical key ring and ignition state never move.
            Keys.Advance(0,false,false);
            Cash.Advance(0,false,false);
            Weapon.Show(false);
            return true;
        }

        internal bool RevalidateFlight(bool jesse,ref HeroCheckpoint target)
        {
            Physics.SyncTransforms();
            if(SupportedCheckpoint(target))return true;
            var fallback=FindHome(jesse);
            if(!fallback.HasValue)return false;
            target=fallback.Value;return true;
        }

        internal void CompleteHeroSwitch(HeroCheckpoint incoming,bool resetHistory=true)
        {
            driver=null;
            Relocate(incoming,resetHistory);
            Health.HeroRelocated();
            menu.Phone.SyncOwner();
            menu.HeroMapRelocated(actorCast.IsJesse,true);
        }

        void Relocate(HeroCheckpoint checkpoint,bool resetHistory=true)
        {
            Pool.Reset();
            body.enabled=false;
            access.SetStance(checkpoint.Below);
            transform.SetPositionAndRotation(checkpoint.Position,checkpoint.Rotation);
            if(!checkpoint.Below)body.stepOffset=groundStep;
            body.enabled=true;
            Physics.SyncTransforms();
            velocity=Vector3.zero;
            vertical=turnRate=impactCooldown=launchSpeed=0;
            quiet=boardJump=Jumping=menu.HandsBusy=menu.Quiet=menu.UsingHatch=false;
            menu.MovementHint=menu.HatchHint=null;
            TestLook=Vector2.zero;
            TestAim=TestFire=TestReload=TestDropWeapon=TestTakeWeapon=false;
            Doors.ResetActorContact();
            motion.Air=-1;
            motion.Injury=Health.Injury;
            motion.Sneak=motion.Bump=motion.Land=motion.Reach=motion.KeyReach=motion.KeyThrow=0;
            motion.Crouch=checkpoint.Below?1f:0f;
            sound.HeroRelocated();
            SetOrbit(checkpoint.Yaw,checkpoint.Pitch,checkpoint.Distance);
            motion.ResetLocomotion();
            motion.Drive(0,.05f);
            Sky.Advance(menu.SkyMinutes,checkpoint.Position,1f);
            DisplayOrbit(0f);
            if(resetHistory)HDCamera.GetOrCreate(view).Reset();
        }

        void Revive()
        {
            AbortDucati();
            Rv?.Abort();
            Fall?.Clear();
            if(driver!=null){driver.AbortForRespawn();driver=null;}
            Physics.SyncTransforms();
            var home=FindHome(actorCast.IsJesse);
            if(!home.HasValue)
            {
                // If every indoor candidate is physically obstructed, use
                // a supported nearby exterior point rather than embedding
                // the live capsule inside an obstruction.
                Vector3 origin=actorCast.IsJesse?VehicleWorldPolicy.JesseRespawn:spawn.position;
                float heading=actorCast.IsJesse?180f:-28f;
                for(int i=0;i<96 && !home.HasValue;i++)
                {
                    Vector3 p=origin+(i==0?Vector3.zero:Quaternion.Euler(0,i*45f,0)*Vector3.forward*(i<24?1.5f*(1+i/8):6f*(1+i/8)));
                    if(!Physics.Raycast(p+Vector3.up*1.2f,Vector3.down,out var floor,2.4f,1,QueryTriggerInteraction.Ignore))continue;
                    var candidate=new HeroCheckpoint(floor.point+Vector3.up*.016f,Quaternion.Euler(0,heading,0),heading,9,1.86f,false);
                    if(SupportedCheckpoint(candidate))home=candidate;
                }
            }
            // Only if every verified nearby point failed (for example a broken
            // world collider fixture), retain the emergency point by this
            // hero's own house rather than teleporting to the other hero.
            var safe=home??(actorCast.IsJesse?new HeroCheckpoint(VehicleWorldPolicy.JesseRespawn,JesseHouseSite.Facing,180,9,1.86f,false):
                new HeroCheckpoint(spawn.position,spawn.rotation,-28,9,1.86f,false));
            Relocate(safe);
            heroSession.Remember(actorCast.IsJesse,safe);
            menu.HeroMapRelocated(actorCast.IsJesse,false);
        }

        // Development-only relocation. Preserve the active protagonist, health,
        // inventory and car; never bypass a vehicle/hatch/swimming animation.
        internal string DevelopmentTeleportRestriction
        {
            get
            {
                if(DucatiOccupied || Car.Occupied || Rv?.Inside==true)return "Сначала выйдите из автомобиля.";
                if(Vending.HandBusy || Fuel.Active || Health.Dead || Fall.Active || WorldTraversalActive || WorldSeatActive || Jumping || Pool.Wet || access.Moving || access.Below ||
                    !body.enabled || !body.isGrounded || menu.SleepBusy || menu.Choosing ||
                    Keys.Busy || Cash.Busy || Weapon.Reloading || Weapon.Aiming)
                    return "Телепортация доступна, когда персонаж стоит на ногах.";
                return null;
            }
        }

        internal bool TryDevelopmentTeleport(Vector3 candidate,float heading,out string error)
        {
            error=DevelopmentTeleportRestriction;
            if(error!=null)return false;

            // Limit the downward query to exterior floor height. Never land on
            // a roof, in the basement, inside a planter or without real support.
            Physics.SyncTransforms();
            if(Mathf.Abs(candidate.x)>Street.Limit-.5f || Mathf.Abs(candidate.z)>Street.Limit-.5f ||
                !Physics.Raycast(candidate+Vector3.up*1.35f,Vector3.down,out var hit,2.1f,World,QueryTriggerInteraction.Ignore) ||
                hit.normal.y<.85f || Mathf.Abs(hit.point.y-candidate.y)>.45f)
            {
                error="Не удалось найти безопасную точку на земле.";
                return false;
            }
            Vector3 feet=new Vector3(candidate.x,hit.point.y+.025f,candidate.z);
            float r=body.radius+.035f;
            if(Physics.CheckCapsule(feet+Vector3.up*(r+.035f),feet+Vector3.up*(body.height-r),r,World,QueryTriggerInteraction.Ignore))
            {
                error="Точка занята. Телепортация отменена.";
                return false;
            }

            ClearGroundMotion();
            body.enabled=false;
            transform.SetPositionAndRotation(feet,Quaternion.Euler(0,heading,0));
            body.stepOffset=groundStep;
            body.enabled=true;
            Physics.SyncTransforms();
            velocity=Vector3.zero; vertical=-1.5f; turnRate=impactCooldown=0f;
            quiet=boardJump=Jumping=menu.HandsBusy=menu.Quiet=false;
            menu.MovementHint=menu.HatchHint=null;
            motion.Air=-1;
            motion.Sneak=motion.Bump=motion.Land=motion.Crouch=0;
            motion.Injury=Health.Injury;
            sound.StepVolume=1;
            SetOrbit(heading,9,1.86f);
            motion.Drive(0,.05f);
            HDCamera.GetOrCreate(view).Reset();
            return true;
        }

        void Update()
        {
            Quality();
            if(menu.FittingOpen)return;
            Televisions?.Advance();
            if(SwitchInputLocked || menu.DevelopmentTeleportClosedThisFrame || menu.BatchClosedThisFrame || menu.FilmReleased)
            {
                if(ambienceActive){ambience.Reset();ambienceActive=false;}
                return;
            }
            // ReleaseDriver sets Parked before starting the fall; retain that
            // one driver reference until the next complete on-foot frame.
            if(driver!=null && !driver.Occupied && !Fall.Active)driver=null;
            float elapsed=Time.deltaTime;
            if(NpcSandbox){AdvanceNpcSandbox(elapsed);return;}
            bool active=!menu.Paused && !menu.Choosing && elapsed>0;
            Weapon.AdvanceDrop(active?elapsed:0f);
            if(active)
            {
                ambience.Advance(this,elapsed);
                Flow.Advance(elapsed);
                Crowd.Advance(elapsed);
                ambienceActive=true;
                MesaCar.World.Stations.Advance(transform.position,Sky.Sun.y,elapsed);
                MesaCar.World.Clothes.Advance(this,elapsed);
                foreach(var vehicle in vehicles)vehicle.Coast(elapsed);
                foreach(var vehicle in vehicles)vehicle.AdvanceSlide(elapsed);
                Rv?.Drive.AdvanceSlide(elapsed);
                Cash.AdvanceWorld(elapsed);
                Vending.AdvanceWorld(elapsed);
                Keys.AdvanceWorld(elapsed);
            }
            try
            {
                SimulateFrame(elapsed);
            }
            finally
            {
                if(active)foreach(var vehicle in vehicles)vehicle.WorldFeedback(elapsed);
            }
        }

        void SimulateFrame(float elapsed)
        {
            if(menu.FilmPlaying)
            {
                if(WorldTraversalActive)CancelWorldTraversal();
                velocity=Vector3.zero;
                vertical=turnRate=jumpGather=0;
                ground.Rest();
                if(!menu.Paused)motion.Drive(0,elapsed);
                return;
            }
            if(Fuel.Active && (Health.Dead || Fall.Active))Fuel.Cancel();
            if(Vending.HandBusy && (Health.Dead || Fall.Active || Pool.Wet || Car.Occupied))Vending.Interrupt();
            if(windowActive && (Health.Dead || Fall.Active))EndWindowVault(false);
            if(WorldTraversalActive && (Health.Dead || Fall.Active || Pool.Wet || Car.Occupied))CancelWorldTraversal();
            if(Health.Dead)
            {
                // The defeat screen owns its clock. Let the body finish its
                // initial reaction without advancing the free-roam respawn.
                if(menu.Paused && (!menu.MissionFailed || elapsed<=0))return;
                if(!menu.MissionFailed && Health.DeathFrame(Time.unscaledDeltaTime))Revive();
                else if(!Fall.Active)
                {
                    float age=menu.MissionFailed?menu.FailureElapsed:Health.Elapsed;
                    if(!Pool.Wet)motion.Crouch=Mathf.SmoothStep(0,1,age/.92f);
                    motion.Drive(0,elapsed);
                }
                return;
            }
            if(!menu.Paused && !menu.Choosing)
            {
                Sky.Advance(menu.SkyMinutes,transform.position,elapsed);
                Environment?.Advance(menu.SkyMinutes,transform.position,elapsed);
            }
            if(windowActive)
            {
                if(!menu.Paused && !menu.Choosing && elapsed>0)AdvanceWindowVault(elapsed);
                return;
            }
            if(Fall.Active)
            {
                if(!menu.Paused && !menu.Choosing && elapsed>0)Health.Advance(elapsed,false);
                if(!menu.Paused && !menu.Choosing && elapsed>0 && Fall.Step(elapsed,out var feet))
                {
                    Fall.Clear();
                    transform.position=feet;
                    velocity=Vector3.zero;vertical=-1.5f;turnRate=0;
                    quiet=Jumping=boardJump=menu.HandsBusy=menu.Quiet=false;
                    motion.Injury=Health.Injury;motion.Crouch=motion.Sneak=motion.Land=0;
                    body.enabled=true;
                    SetOrbit(transform.eulerAngles.y,10,2.1f);
                    motion.Drive(0,elapsed);
                }
                return;
            }
            // Traversal owns input and controller motion until a supported landing or safe abort.
            if(WorldTraversalActive)
            {
                if(!menu.Paused && !menu.Choosing && elapsed>0)
                {Health.Advance(elapsed,false);AdvanceWorldTraversal(elapsed);}
                return;
            }
            if(menu.SleepBusy)
            {
                velocity=Vector3.zero;
                turnRate=0;
                if(menu.Paused || menu.SleepPicking)return;
                menu.Quiet=quiet=false;
                motion.Sneak=motion.Bump=0;
                if(menu.LyingDown)motion.Recline(menu.OnSofa,elapsed);
                else motion.Drive(0,elapsed);
                return;
            }
            if(AdvanceDucati(elapsed))return;
            if(Car.Occupied)
            {
                if(menu.Paused || menu.Choosing || elapsed<=0)return;
                Health.Advance(elapsed,false);
                // CarDynamics already subdivides its own physics at 120 Hz.
                Car.Advance(elapsed,elapsed);
                return;
            }
            if(Rv!=null)
            {
                if(menu.Paused || menu.Choosing || elapsed<=0)
                {
                    if(Rv.Inside)return;
                }
                else if(Rv.Advance(elapsed,CanSwitchHero && body.isGrounded && !menu.StoryInputUsed &&
                    !WorldSeatActive && !WorldTraversalActive && !Vending.HandBusy && !Fuel.Active && !Weapon.Reloading && !Weapon.Aiming))
                    return;
            }
            if (Keys.InHand && (!Keys.Owned || menu.Phone.Open || menu.Wheel.Equipped)) Keys.Pocket();
            if (Cash.InHand && (menu.Phone.Open || menu.Wheel.Equipped)) Cash.Pocket();
            Weapon.Show(!menu.HasCase && !Vending.HandBusy && !Keys.InHand && !Keys.Busy && !Cash.InHand && !Cash.Busy && menu.Wheel.Equipped && !menu.Phone.Open && !menu.Phone.Visible &&
                !Jumping && !Pool.Wet && motion.Swim <= 0 && !access.Moving && !access.Below);
            if (menu.Choosing)
            {
                velocity = Vector3.zero;
                turnRate = 0;
                return;
            }
            if(menu.Paused||elapsed<=0)return;
            // Keep the old collision/stability step limit without discarding time.
            // Button edges and mouse deltas belong to the rendered frame exactly
            // once; continuous input, movement and timers consume every substep.
            int steps=Mathf.CeilToInt(elapsed/.05f);
            float dt=elapsed/steps;
            for(int i=0;i<steps;i++)
            {
                if(DucatiOccupied || Car.Occupied || menu.SleepBusy || Health.Dead || Fall.Active || windowActive)break;
                StepWalking(dt,i==0,elapsed);
            }
        }

        void StepWalking(float dt,bool edges,float elapsed)
        {
            Health.Advance(dt,body.enabled && body.isGrounded && !Jumping && !access.Moving &&
                !Keys.Busy && !Cash.Busy && velocity.sqrMagnitude<.001f && !Weapon.Aiming && !Weapon.Reloading);
            if(Health.Dead)return;
            motion.Injury=Health.Injury;
            if(AdvanceWorldTraversal(dt))return;
            var position=transform.position;
            bool free = !Vending.HandBusy && !menu.StoryInputUsed && !menu.HasCase && !Fuel.Active && !Pool.Wet && !Jumping && !access.Moving && !menu.Phone.Open && !menu.Phone.Visible;
            Cash.Advance(dt,free && !Keys.Busy && !Keys.InHand && !access.Below,edges);
            Keys.Advance(dt,free && !Cash.Busy && !Cash.InHand && !Cash.CanTake,edges);
            // F/G already belong to cash or keys when one of those controls is active.
            if(edges)
            {
                Weapon.WorldInput(free && !access.Below && !menu.HandsBusy && body.isGrounded &&
                    !Keys.Busy && !Keys.InHand && !Cash.Busy && !Cash.InHand,
                    Probe.Active ? TestDropWeapon : Input.GetKeyDown(KeyCode.G),
                    Probe.Active ? TestTakeWeapon : Input.GetKeyDown(KeyCode.F));
                TestDropWeapon = TestTakeWeapon = false;
            }
            if (Keys.Busy || Cash.Busy)
            {
                velocity = Vector3.zero;
                turnRate = 0;
                if(edges)Weapon.Advance(elapsed,pitch,false,false,false);
                Doors.Tick(velocity,dt);
                motion.Drive(0,dt);
                Keys.AfterPose();
                Cash.AfterPose();
                return;
            }
            bool use=edges && (Probe.Active?Probe.UseHatch:Input.GetKeyDown(KeyCode.E));
            if (use && menu.HatchHint != null) Keys.Pocket();
            bool jump=edges && (Probe.Active?Probe.Jump:Input.GetKeyDown(KeyCode.Space));
            bool toggle=edges && (Probe.Active?Probe.ToggleQuiet:Input.GetKeyDown(KeyCode.LeftControl));
            if(menu.HasCase)use=toggle=jump=quiet=false;
            menu.MovementHint=null;
            Pool.Flex(dt,body.enabled && body.isGrounded);
            if(!Pool.Wet && access.Tick(dt,use))
            {
                Keys.Pocket();
                Cash.Pocket();
                Weapon.Show(false);
                if(edges)Weapon.Advance(elapsed,pitch,false,false,false);
                menu.UsingHatch=access.Moving;
                menu.Quiet=quiet=false;
                motion.Sneak=vertical=turnRate=0;
                velocity=Vector3.zero;
                Doors.Tick(velocity,dt);
                return;
            }
            bool canEnter=free && body.isGrounded && !access.Below && !Weapon.Aiming && !Weapon.Reloading;
            if(Fuel.Tick(dt,edges,use,canEnter && !Keys.InHand && !Cash.InHand && !menu.HandsBusy))
            {
                if(edges && !Probe.Active)
                {
                    yaw+=Input.GetAxisRaw("Mouse X")*2.35f*menu.Sensitivity;
                    pitch=Mathf.Clamp(pitch-Input.GetAxisRaw("Mouse Y")*1.93f*menu.Sensitivity,-25,54);
                }
                ground.Rest();
                velocity=Vector3.zero;
                turnRate=jumpGather=0;
                menu.Quiet=quiet=false;
                motion.Sneak=0;
                return;
            }
            if(Fuel.OwnsInput)canEnter=false;
            if(Fuel.Active)toggle=jump=false;
            if(Vending.Tick(dt,edges,use,canEnter && !Keys.InHand && !Cash.InHand && !menu.HandsBusy,false))
            {
                ground.Rest();velocity=Vector3.zero;turnRate=jumpGather=0;
                menu.Quiet=quiet=false;return;
            }
            if(Vending.OwnsInput)canEnter=false;
            if(Vending.HandBusy)toggle=jump=false;
            if(canEnter && edges && TryWindowVault(jump))return;
            if(canEnter && !WorldSeatActive && !WorldTraversalActive && ApproachDucati(use))return;
            int approach=canEnter?VehicleWorldPolicy.PickApproach(MesaCar.ApproachPriority(position),
                JesseCar.ApproachPriority(position),actorCast.IsJesse):-1;
            if(approach>=0 && vehicles[approach].Approach(canEnter,dt,edges))
            {
                driver=vehicles[approach];
                velocity=Vector3.zero;
                motion.Sneak=motion.Land=motion.Bump=vertical=turnRate=0;
                menu.Quiet=quiet=false;
                return;
            }
            if(canEnter &&
                menu.RestNearby(position,use))
            {
                velocity=Vector3.zero;
                turnRate=0;
                return;
            }
            if(canEnter && TryRestAtFurniture(position,use,dt))return;
            if(toggle && !access.Below && !Pool.Wet && !Jumping)quiet=!quiet;
            menu.Quiet=quiet;
            motion.Sneak=Mathf.MoveTowards(motion.Sneak,quiet && !Jumping?1:0,dt*4.2f);
            motion.Land=Mathf.MoveTowards(motion.Land,0,dt*4.6f);
            sound.StepVolume=Pool.Wet?0:Mathf.Lerp(1,.17f,motion.Sneak);

            Vector2 input=new Vector2((Input.GetKey(KeyCode.D)?1:0)-(Input.GetKey(KeyCode.A)?1:0),
                (Input.GetKey(KeyCode.W)?1:0)-(Input.GetKey(KeyCode.S)?1:0));
            bool aimHeld=Probe.Active ? TestAim : Input.GetMouseButton(1);
            if(Televisions?.Watching!=true && (!Probe.Active || (edges && TestLook!=Vector2.zero)))
            {
                Vector2 look=edges ? (Probe.Active ? TestLook :
                    new Vector2(Input.GetAxisRaw("Mouse X"),Input.GetAxisRaw("Mouse Y"))) : Vector2.zero;
                if(edges)TestLook=Vector2.zero;
                float sensitivity=menu.Sensitivity*Mathf.Lerp(1,.58f,Weapon.Raised);
                yaw+=look.x*2.35f*sensitivity;
                // At normal pickup reach the shoulder camera needs ~66 degrees
                // to centre the low coffee table. Retain the walking limit.
                float maxDown=Weapon.Drawn && aimHeld ? 77f : Mathf.MoveTowards(Mathf.Max(54f,pitch),54f,dt*96f);
                pitch=Mathf.Clamp(pitch-look.y*1.93f*sensitivity,-25,maxDown);
                if(edges && !Probe.Active)distance=Mathf.Clamp(distance-Input.mouseScrollDelta.y*.16f,.92f,2.48f);
            }
            if(Probe.Active)input=Probe.InputVector;
            // Keep the original frame-level item timers and input edges; only
            // the continuous locomotion below is subdivided.
            if(edges)
            {
                Weapon.Advance(elapsed,pitch,aimHeld,
                    Probe.Active ? TestFire : Input.GetMouseButtonDown(0),
                    Probe.Active ? TestReload : Input.GetKeyDown(KeyCode.R));
                TestFire = TestReload = false;
                if(lastGroundTick!=Time.frameCount-1){ground.Rest();jumpGather=jumpPose=boostHeld=0;sprintHeld=false;}
                lastGroundTick=Time.frameCount;
                RequestedGait=ReadGait(elapsed);
            }
            Vector3 desired=Quaternion.Euler(0,yaw,0)*Vector3.ClampMagnitude(new Vector3(input.x,0,input.y),1);
            // Keep the actual button direction; locomotion attenuation can become zero while turning away.
            Vector3 traversalIntent=desired;
            if (Weapon.Aiming || Weapon.Raised > 0)
            {
                float facing = Mathf.MoveTowardsAngle(transform.eulerAngles.y, yaw, 1000f*dt);
                transform.rotation = Quaternion.Euler(0,facing,0);
                turnRate = 0;
                desired *= .63f;
            }
            else if(desired.sqrMagnitude>.01f && !Pool.Climbing && !boardJump)
            {
                float target=Mathf.Atan2(desired.x,desired.z)*Mathf.Rad2Deg;
                float fast=Mathf.InverseLerp(1.7f,5.5f,velocity.magnitude);
                float turnCap=Mathf.Lerp(440f,202f,fast);
                if(Jumping)turnCap=Mathf.Min(turnCap,170f);
                float facing=Mathf.SmoothDampAngle(transform.eulerAngles.y,target,ref turnRate,
                    Pool.Wet?.19f:Mathf.Lerp(.12f,.22f,fast),Pool.Wet?280:turnCap,dt);
                transform.rotation=Quaternion.Euler(0,facing,0);
                desired*=Mathf.Clamp01(Vector3.Dot(transform.forward,desired));
            }
            else turnRate=0;

            if(Pool.Wet)
            {
                Doors.Tick(Vector3.zero,dt);
                Pool.Move(desired,use,dt);
                menu.HandsBusy=Pool.Wet;
                return;
            }

            // Only a supported outdoor stance can initiate a jump. Preserve
            // momentum in flight, with limited steering and no second takeoff.
            bool canLaunch=Interior.At(position)==InteriorKind.Outside && !access.Below && !Jumping && body.isGrounded;
            // A deliberate Space edge (or its existing gather window) alone can start contextual traversal.
            if((jump || jumpGather>0f) && canLaunch && canEnter && !quiet && TryBeginWorldTraversal(traversalIntent,dt))return;
            if(jump && canLaunch && jumpGather<=0f)jumpGather=.075f;
            bool launch=jumpGather>0 && jumpGather<=dt && canLaunch;
            jumpPose=jumpGather>0 && canLaunch?Mathf.Sin(Mathf.PI*.7f*(1-jumpGather/.075f)):
                Mathf.MoveTowards(jumpPose,0,dt*12f);
            jumpGather=canLaunch?Mathf.Max(0,jumpGather-dt):0;
            if(launch)
            {
                Keys.Pocket();
                Cash.Pocket();
                Weapon.Show(false);
                Jumping=true;
                boardJump=Pool.OnBoard;
                launchSpeed=vertical=boardJump?5.65f:3.98f;
                if(menu.Phone.Open)menu.Phone.Toggle();
                if(boardJump)
                {
                    Pool.Launch();
                    velocity=new Vector3(-3.73f,0,Mathf.Clamp((12.475f-position.z)*2,-.55f,.55f));
                }
                else velocity+=desired*.77f;
            }
            if(boardJump)transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.Euler(0,-90,0),dt*490);
            if(!access.Below)
            {
                bool nearBoard=position.x>13 && position.x<15.62f && Mathf.Abs(position.z-12.475f)<.78f;
                float step=Jumping||PollosSite.FlatBoHDoorAisle(position)?0:nearBoard?.39f:groundStep;
                if(body.stepOffset!=step)body.stepOffset=step;
            }
            if(!Jumping)
            {
                // Swimming, ladders, vehicles, interactions and ragdoll retain their existing root owners.
                bool restricted=Vending.HandBusy || menu.HasCase || Fuel.Active || Weapon.Raised>.01f || Weapon.Aiming || menu.Phone.Visible || access.Below || quiet;
                if(restricted)RequestedGait=GroundGait.Walk;
                float speed=GroundLocomotion.Speed(RequestedGait,groundCast && groundCast.IsJesse);
                speed=ground.Pace(desired.sqrMagnitude>.0001f?speed:0,dt);
                speed=access.Below?.64f:Mathf.Lerp(speed,.76f,motion.Sneak);
                speed*=1-.43f*Health.Injury;
                bool supported=supportTick==Time.frameCount-1;
                float grip=supported?contactGrip:1;
                float uphill=supported?Mathf.Clamp01(-Vector3.Dot(contactNormal,desired)):0;
                if(speed>2.25f)speed*=1-.38f*uphill;
                GaitStairInfo stairs;
                using(AnimationLabCost.Open(0)){ stairs=motion.SenseStairs(desired); }
                float longitudinal=stairs.Valid?Mathf.Abs(Vector3.Dot(desired.normalized,stairs.Uphill)):0;
                if(longitudinal>=.7f)
                {
                    bool fast=!restricted && (int)RequestedGait>=(int)GroundGait.Jog;
                    speed=Mathf.Min(speed,GroundLocomotion.StairSpeed(stairs.Depth,stairs.Rise,longitudinal,fast));
                }
                GroundTargetVelocity=desired*speed;
                float x=velocity.x,z=velocity.z;
                using(AnimationLabCost.Open(0)){
                    ground.Advance(ref x,ref z,GroundTargetVelocity.x,GroundTargetVelocity.z,grip*(1-.23f*Health.Injury),dt);
                }
                velocity=new Vector3(x,0,z);
            }
            else if(!boardJump && desired.sqrMagnitude>.01f)
                velocity=Vector3.MoveTowards(velocity,desired*Mathf.Max(2.19f,velocity.magnitude),dt*1.24f);

            Doors.Tick(Jumping?Vector3.zero:velocity,dt);
            impactCooldown-=dt;
            if(Mathf.Abs(motion.Bump)>.33f && impactCooldown<=0)
            {
                sound.Bump(Mathf.Abs(motion.Bump));
                impactCooldown=.68f;
            }
            if(!Jumping && body.isGrounded)vertical=-1.5f;
            float mid=vertical-.5f*Gravity*dt;
            vertical=Mathf.Max(-13,vertical-Gravity*dt);
            CollisionFlags flags;
            using(AnimationLabCost.Open(0)){
                Dynamics.BeginMove(velocity,mid,dt);
                flags=body.Move((velocity+Doors.Deflection+Dynamics.CatchVelocity+Vector3.up*mid)*dt);
            }
            if((flags&CollisionFlags.Above)!=0)vertical=Mathf.Min(vertical,0);
            if(vertical<0 && !access.Below && Pool.Enter(velocity,vertical))
            {
                velocity=Vector3.zero;
                vertical=turnRate=motion.Sneak=0;
                menu.Quiet=quiet=Jumping=boardJump=false;
                menu.HandsBusy=true;
                Keys.Pocket();
                Cash.Pocket();
                Weapon.Show(false);
                motion.Drive(0,dt);
                return;
            }
            if(Dynamics.EndMove(flags,dt))return;
            if((flags&CollisionFlags.Below)!=0 && vertical<=0)
            {
                if(Jumping || vertical< -3.2f)
                {
                    motion.Land=Mathf.Clamp01(-vertical/5);
                    sound.Land(motion.Land);
                    if(!access.Below)Health.Land(-vertical);
                    velocity*=.72f;
                }
                Jumping=boardJump=false;
                vertical=-1.5f;
            }
            motion.Air=Jumping?Mathf.Clamp01(.5f-.5f*vertical/launchSpeed):-1;
            menu.HandsBusy=Jumping || Fuel.Active || Vending.HandBusy;
            var delta=transform.position-position;
            delta.y=0;
            float oldSpeed=GroundActualVelocity.magnitude;
            GroundActualVelocity=delta/dt;
            GroundAcceleration=(GroundActualVelocity.magnitude-oldSpeed)/dt;
            // Do not store full sprint momentum against an immovable wall.
            if((flags&CollisionFlags.Sides)!=0 && Vector3.Dot(velocity,GroundActualVelocity)<velocity.sqrMagnitude*.23f)
                velocity=Vector3.ClampMagnitude(GroundActualVelocity,velocity.magnitude);
            Fuel.CarryPose();
            using(AnimationLabCost.Open(1)){
                motion.SubmitFootSupport(body.isGrounded && !Jumping, Time.frameCount);
                motion.DriveGround(Jumping?Vector3.zero:transform.InverseTransformDirection(GroundActualVelocity),
                    ground.PitchLoad,jumpPose,ground.Exertion,dt,Dynamics);
                RememberTraction(motion.FootSupport);
            }
            Keys.AfterPose();
            Cash.AfterPose();
        }

        internal bool SeatSupportData(out Vector3 left,out Vector3 right,out Vector3 seat,out Vector3 facing,out float depth)
        {
            left=seatSoleLeft;right=seatSoleRight;seat=seatSurface;facing=seatForward;depth=seatDepth;
            return WorldSeatActive && seatFurniture && facing.sqrMagnitude>.8f;
        }
        void LateUpdate()
        {
            if(menu.FittingOpen)
            {
                menu.FittingPose();
                MesaCar.World.UpdateDistricts(view,transform.position,menu.HighFps,false);
                return;
            }
            Televisions?.Interact();
            bool flying=SwitchFlightRunning;
            if(menu.HasCase && !menu.Paused)motion.HoldCase();
            if(!menu.StoryView())UpdateView();
            // The switch flight owns its temporary zoom and restores the saved camera.
            if(!flying && view.farClipPlane!=menu.DrawDistance)
                view.farClipPlane=menu.DrawDistance;
            MesaCar.World.UpdateDistricts(view,transform.position,menu.HighFps,flying);
        }

        void UpdateView()
        {
            if(SwitchFlightRunning)
            {
                flight.Advance(Time.unscaledDeltaTime);
                if(!flight.Running)flightReleaseFrame=Time.frameCount;
                return;
            }
            if(menu.MissionFailed && Health.Dead && Fall.Active && Time.deltaTime>0)
            {
                Fall.Display(Time.deltaTime);
                return;
            }
            if(menu.Paused || menu.Choosing)return;
            if(Rv?.Inside==true && !Health.Dead){Rv.View(Time.deltaTime);return;}
            if(NpcSandbox){DisplayOrbit(Time.deltaTime);return;}
            using(AnimationLabCost.Open(1))Dynamics.CaptureFinalPose(Time.deltaTime);
            dust?.Tick(Time.deltaTime);
            if(Fall.Active){Fall.Display(Time.unscaledDeltaTime);return;}
            if(Health.Dead)return;
            if(DucatiOccupied){ViewDucati(Time.deltaTime);return;}
            if(Car.Occupied)
            {
                Car.View(Time.deltaTime);
                return;
            }
            if(menu.LyingDown)
            {
                bool sofa=menu.OnSofa;
                Vector3 centre=sofa?new Vector3(0,.71f,-4.17f):new Vector3(13.31f,.92f,5.77f);
                Vector3 offset=sofa?new Vector3(-.48f,1.24f,1.76f):new Vector3(-1.39f,1.33f,-1.15f);
                view.transform.SetPositionAndRotation(centre+offset*(1-.055f*menu.SleepProgress),
                    Quaternion.LookRotation(-offset));
                view.cullingMask=~0;
                return;
            }
            if(menu.SleepPicking)return;
            if(access.Moving)
            {
                access.View();
                Weapon.ResolveShot(view);
                return;
            }
            DisplayOrbit(Time.deltaTime);
            Weapon.ResolveShot(view);
            Televisions?.FramePicture();
        }

        void DisplayOrbit(float dt)
        {
            // Merge the shoulder camera with the lower stance and waterline.
            float raised=NpcSandbox?0:Mathf.SmoothStep(0,1,Weapon.Raised);
            float elevation=NpcSandbox?pitch:Pool.Wet ? Mathf.Max(6,pitch) : pitch-Weapon.Recoil*1.8f;
            var rot=Quaternion.Euler(elevation,yaw,0);
            var pose=NpcSandbox && actorCast.NpcMotion?actorCast.NpcMotion:motion;
            float cameraHeight=NpcSandbox?Mathf.Clamp(actorCast.NpcHeight*.84f,1.20f,1.55f):1.48f+.055f*raised;
            Vector3 pivot=transform.position+Vector3.up*(access.Below?.79f:cameraHeight);
            pivot.y-=pose.Sneak*.14f+(NpcSandbox?pose.Land:pose.VisualLandingImpact)*.067f;
            if(Pool.Wet)pivot.y=Mathf.Max(pivot.y,.23f);
            if(windowActive)pivot=WindowPivot(pivot);
            if(!windowActive&&!NpcSandbox)pivot=TraversalOrbitPivot(pivot,dt);
            else ResetTraversalOrbit();
            float range=access.Below ? Mathf.Min(distance,1.42f) : Mathf.Lerp(distance,.86f,raised);
            bool follow=FollowOnFoot(ref pivot,ref range,raised,dt);
            Vector3 ray=rot*new Vector3(access.Below?.25f:.38f+.075f*raised,0,-range);
            float desiredReach=ray.magnitude;
            float reach=desiredReach;
            if(windowActive)reach=WindowCameraReach(pivot,ray.normalized,reach);
            else if(Physics.SphereCast(pivot,.133f,ray.normalized,out RaycastHit hit,reach,World,QueryTriggerInteraction.Ignore))
                reach=Mathf.Max(.048f,hit.distance-.034f);
            float boomTarget=TraversalOrbitReach(pivot,ray.normalized,reach,desiredReach,dt);
            float boomSpeed=(WorldTraversalActive||traversalOrbitFollowing||traversalCameraSettling)&&boomTarget<boom?4.8f:3.3f;
            if(follow)SetShoulderClearance(reach,desiredReach,dt);
            else boom=Mathf.Min(reach,Mathf.MoveTowards(boom,boomTarget,dt*boomSpeed));
            Vector3 cameraPosition=TraversalSafeCameraPosition(pivot,pivot+ray.normalized*boom,dt);
            view.transform.SetPositionAndRotation(cameraPosition,rot);
            view.cullingMask=(follow?shoulderHidden:boom<.45f)?~(1<<8):~0;
        }
        public void SetOrbit(float horizontal,float vertical,float range)
        {
            yaw=horizontal;pitch=vertical;distance=range;boom=range;ResetTraversalOrbit();ResetFollow();
        }
    }
}
