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
        internal Car Car { get; private set; }
        internal DesertDust dust;
        internal DayNight Sky { get; private set; }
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
            if (!TryGetComponent<Cast>(out _)) gameObject.AddComponent<Cast>();
            motion=GetComponent<WalterMotion>();
            groundCast=GetComponent<Cast>();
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
            Fall=new DriverFall(this);
            Car=new Car(this,motion,body);
            Dynamics=new BodyDynamics(this,body);
            if(!TryGetComponent<AnimationDebugOverlay>(out _))gameObject.AddComponent<AnimationDebugOverlay>();
            menu.rayTracingAvailable=SystemInfo.supportsRayTracing && SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D12
                && GraphicsSettings.currentRenderPipeline is HDRenderPipelineAsset asset && asset.currentPlatformRenderPipelineSettings.supportRayTracing;
            if(Probe.Active) gameObject.AddComponent<Probe>();
        }

        void OnDestroy()
        {
            Dynamics?.Dispose();
            Fall?.Clear();
            if(dust!=null)
            {
                motion.OnStep-=dust.Step;
                dust.Dispose();
            }
            Car?.Dispose();
            Sky?.Dispose();
            Health?.Dispose();
            Cash?.Dispose();
            Keys?.Dispose();
            Weapon?.Dispose();
        }

        void Quality()
        {
            int g=menu.GraphicsLevel;
            bool dxr=menu.RayTracing;
            int k=g+(dxr?4:0);
            if(k==previous)return;
            previous=k;
            var p=lighting.profile;
            p.TryGet<ScreenSpaceAmbientOcclusion>(out var ao);
            ao.rayTracing.Override(dxr);
            ao.intensity.Override(dxr?1.18f:1.55f);
            // HDRP reads the quality table unless the volume uses custom settings.
            // Sandia's first ray-traced preset uses one sample per pixel.
            ao.quality.Override(dxr?0:g);
            p.TryGet<ScreenSpaceReflection>(out var reflections);
            reflections.enabled.Override(g>0);
            p.TryGet<GlobalIllumination>(out var gi);
            gi.enable.Override(g==2);
            p.TryGet<ContactShadows>(out var cs);
            cs.enable.Override(g>0);
            hd.customRenderingSettings=true;
            hd.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)FrameSettingsField.RayTracing]=true;
            hd.renderingPathCustomFrameSettings.SetEnabled(FrameSettingsField.RayTracing,dxr);
            sun.GetComponent<HDAdditionalLightData>().SetShadowResolution(g==2?2048:g==1?1536:1024);
            menu.ApplySamplingQuality(hd);
            menu.Upscaler.Apply();
            Debug.Log($"ABQ quality {g}, DXR ambient occlusion {dxr}. Hardware supported: {menu.rayTracingAvailable}");
        }

        void Revive()
        {
            ClearGroundMotion();
            Fall?.Clear();
            Pool.Reset();
            body.enabled=false;
            transform.SetPositionAndRotation(spawn.position,spawn.rotation);
            body.stepOffset=groundStep;
            body.enabled=true;
            velocity=Vector3.zero;
            vertical=turnRate=impactCooldown=0;
            quiet=boardJump=Jumping=menu.HandsBusy=menu.Quiet=false;
            menu.MovementHint=menu.HatchHint=null;
            motion.Air=-1;
            motion.Injury=motion.Sneak=motion.Bump=motion.Land=motion.Crouch=0;
            sound.StepVolume=1;
            SetOrbit(-28,9,1.86f);
            motion.Drive(0,.05f);
        }

        // Development-only relocation. Preserve the active protagonist, health,
        // inventory and car; never bypass a vehicle/hatch/swimming animation.
        internal string DevelopmentTeleportRestriction
        {
            get
            {
                if(Car.Occupied)return "Сначала выйдите из автомобиля.";
                if(Health.Dead || Fall.Active || WorldTraversalActive || WorldSeatActive || Jumping || Pool.Wet || access.Moving || access.Below ||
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
            // The same mouse click that chose a destination must not fire a
            // weapon or perform any other gameplay action after closing F6.
            if(menu.DevelopmentTeleportClosedThisFrame)return;
            Weapon.AdvanceDrop(menu.Paused || menu.Choosing ? 0f : Time.deltaTime);
            if(!menu.Paused && !menu.Choosing)Car.Coast(Time.deltaTime); // align vehicle coast with full PhysX simulation time
            if(Health.Dead)
            {
                if(menu.Paused)return;
                if(Health.DeathFrame(Time.unscaledDeltaTime))Revive();
                else if(!Fall.Active)
                {
                    if(!Pool.Wet)motion.Crouch=Mathf.SmoothStep(0,1,Health.Elapsed/.92f);
                    motion.Drive(0,Time.deltaTime);
                }
                return;
            }
            float dt=Mathf.Min(.05f,Time.deltaTime);
            if(!menu.Paused && !menu.Choosing)Sky.Advance(menu.SkyMinutes,transform.position,dt);
            if(Fall.Active)
            {
                if(!menu.Paused && !menu.Choosing && dt>0)Health.Advance(Time.deltaTime,false);
                if(!menu.Paused && !menu.Choosing && dt>0 && Fall.Step(Time.deltaTime,out var feet))
                {
                    Fall.Clear();
                    transform.position=feet;
                    velocity=Vector3.zero;vertical=-1.5f;turnRate=0;
                    quiet=Jumping=boardJump=menu.HandsBusy=menu.Quiet=false;
                    motion.Injury=Health.Injury;motion.Crouch=motion.Sneak=motion.Land=0;
                    body.enabled=true;
                    SetOrbit(transform.eulerAngles.y,10,2.1f);
                    motion.Drive(0,dt);
                }
                return;
            }
            if(menu.SleepBusy)
            {
                velocity=Vector3.zero;
                turnRate=0;
                if(menu.Paused || menu.SleepPicking)return;
                menu.Quiet=quiet=false;
                motion.Sneak=motion.Bump=0;
                if(menu.LyingDown)motion.Recline(menu.OnSofa,dt);
                else motion.Drive(0,dt);
                return;
            }
            if(Car.Occupied)
            {
                if(menu.Paused || menu.Choosing || dt<=0)return;
                Health.Advance(Time.deltaTime,false);
                Car.Advance(dt,Time.deltaTime);
                return;
            }
            if (Keys.InHand && (!Keys.Owned || menu.Phone.Open || menu.Wheel.Equipped)) Keys.Pocket();
            if (Cash.InHand && (menu.Phone.Open || menu.Wheel.Equipped)) Cash.Pocket();
            Weapon.Show(!Keys.InHand && !Keys.Busy && !Cash.InHand && !Cash.Busy && menu.Wheel.Equipped && !menu.Phone.Open && !menu.Phone.Visible &&
                !Jumping && !Pool.Wet && motion.Swim <= 0 && !access.Moving && !access.Below);
            if (menu.Choosing)
            {
                velocity = Vector3.zero;
                turnRate = 0;
                return;
            }
            if(menu.Paused||dt<=0)return;
            Health.Advance(Time.deltaTime,body.enabled && body.isGrounded && !Jumping && !access.Moving &&
                !Keys.Busy && !Cash.Busy && velocity.sqrMagnitude<.001f && !Weapon.Aiming && !Weapon.Reloading);
            if(Health.Dead)return;
            motion.Injury=Health.Injury;
            if(AdvanceWorldTraversal(dt))return;
            var position=transform.position;
            bool free = !Pool.Wet && !Jumping && !access.Moving && !menu.Phone.Open && !menu.Phone.Visible;
            Cash.Advance(dt,free && !Keys.Busy && !Keys.InHand && !access.Below);
            Keys.Advance(dt,free && !Cash.Busy && !Cash.InHand && !Cash.CanTake);
            // F/G already belong to cash or keys when one of those controls is active.
            Weapon.WorldInput(free && !access.Below && !menu.HandsBusy && body.isGrounded &&
                !Keys.Busy && !Keys.InHand && !Cash.Busy && !Cash.InHand,
                Probe.Active ? TestDropWeapon : Input.GetKeyDown(KeyCode.G),
                Probe.Active ? TestTakeWeapon : Input.GetKeyDown(KeyCode.F));
            TestDropWeapon = TestTakeWeapon = false;
            if (Keys.Busy || Cash.Busy)
            {
                velocity = Vector3.zero;
                turnRate = 0;
                Weapon.Advance(Time.deltaTime,pitch,false,false,false);
                Doors.Tick(velocity,dt);
                motion.Drive(0,dt);
                Keys.AfterPose();
                Cash.AfterPose();
                return;
            }
            bool use=Probe.Active?Probe.UseHatch:Input.GetKeyDown(KeyCode.E);
            if (use && menu.HatchHint != null) Keys.Pocket();
            bool jump=Probe.Active?Probe.Jump:Input.GetKeyDown(KeyCode.Space);
            bool toggle=Probe.Active?Probe.ToggleQuiet:Input.GetKeyDown(KeyCode.LeftControl);
            menu.MovementHint=null;
            Pool.Flex(dt,body.enabled && body.isGrounded);
            if(!Pool.Wet && access.Tick(dt,use))
            {
                Keys.Pocket();
                Cash.Pocket();
                Weapon.Show(false);
                Weapon.Advance(Time.deltaTime,pitch,false,false,false);
                menu.UsingHatch=access.Moving;
                menu.Quiet=quiet=false;
                motion.Sneak=vertical=turnRate=0;
                velocity=Vector3.zero;
                Doors.Tick(velocity,dt);
                return;
            }
            bool canEnter=free && body.isGrounded && !access.Below && !Weapon.Aiming && !Weapon.Reloading;
            if(Car.Approach(canEnter,dt))
            {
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
            if(!Probe.Active || TestLook!=Vector2.zero)
            {
                Vector2 look=Probe.Active ? TestLook : new Vector2(Input.GetAxisRaw("Mouse X"),Input.GetAxisRaw("Mouse Y"));
                TestLook=Vector2.zero;
                float sensitivity=menu.Sensitivity*Mathf.Lerp(1,.58f,Weapon.Raised);
                yaw+=look.x*2.35f*sensitivity;
                // At normal pickup reach the shoulder camera needs ~66 degrees
                // to centre the low coffee table. Retain the walking limit.
                float maxDown=Weapon.Drawn && aimHeld ? 77f : Mathf.MoveTowards(Mathf.Max(54f,pitch),54f,dt*96f);
                pitch=Mathf.Clamp(pitch-look.y*1.93f*sensitivity,-25,maxDown);
                if(!Probe.Active)distance=Mathf.Clamp(distance-Input.mouseScrollDelta.y*.16f,.92f,2.48f);
            }
            if(Probe.Active)input=Probe.InputVector;
            // The movement cap protects collision steps. Weapon timers follow scaled game time.
            Weapon.Advance(Time.deltaTime,pitch,aimHeld,
                Probe.Active ? TestFire : Input.GetMouseButtonDown(0),
                Probe.Active ? TestReload : Input.GetKeyDown(KeyCode.R));
            TestFire = TestReload = false;
            if(lastGroundTick!=Time.frameCount-1){ground.Rest();jumpGather=jumpPose=boostHeld=0;sprintHeld=false;}
            lastGroundTick=Time.frameCount;
            RequestedGait=ReadGait(dt);
            Vector3 desired=Quaternion.Euler(0,yaw,0)*Vector3.ClampMagnitude(new Vector3(input.x,0,input.y),1);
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
            if(jump && TryBeginWorldTraversal(desired,dt))return;
            bool canLaunch=HousePlan.Outside(position.x,position.z) && !access.Below && !Jumping && body.isGrounded;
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
                float step=Jumping?0:nearBoard?.39f:groundStep;
                if(body.stepOffset!=step)body.stepOffset=step;
            }
            if(!Jumping)
            {
                // Swimming, ladders, vehicles, interactions and ragdoll retain their existing root owners.
                bool restricted=Weapon.Raised>.01f || Weapon.Aiming || menu.Phone.Visible || access.Below || quiet;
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
            menu.HandsBusy=Jumping;
            var delta=transform.position-position;
            delta.y=0;
            float oldSpeed=GroundActualVelocity.magnitude;
            GroundActualVelocity=delta/dt;
            GroundAcceleration=(GroundActualVelocity.magnitude-oldSpeed)/dt;
            // Do not store full sprint momentum against an immovable wall.
            if((flags&CollisionFlags.Sides)!=0 && Vector3.Dot(velocity,GroundActualVelocity)<velocity.sqrMagnitude*.23f)
                velocity=Vector3.ClampMagnitude(GroundActualVelocity,velocity.magnitude);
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
            if(menu.Paused || menu.Choosing)return;
            using(AnimationLabCost.Open(1))Dynamics.CaptureFinalPose(Time.deltaTime);
            dust?.Tick(Mathf.Min(.05f,Time.deltaTime));
            if(Fall.Active){Fall.Display(Time.unscaledDeltaTime);return;}
            if(Health.Dead)return;
            if(Car.Occupied)
            {
                Car.View(Mathf.Min(.05f,Time.deltaTime));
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
            float raised = Mathf.SmoothStep(0,1,Weapon.Raised);
            if(access.Moving)
            {
                access.View();
                Weapon.ResolveShot(view);
                return;
            }
            // Merge the shoulder camera with the lower stance and waterline.
            float elevation=Pool.Wet ? Mathf.Max(6,pitch) : pitch-Weapon.Recoil*1.8f;
            var rot=Quaternion.Euler(elevation,yaw,0);
            Vector3 pivot=transform.position+Vector3.up*(access.Below?.79f:1.48f+.055f*raised);
            pivot.y-=motion.Sneak*.14f+motion.VisualLandingImpact*.067f;
            if(Pool.Wet)pivot.y=Mathf.Max(pivot.y,.23f);
            float range=access.Below ? Mathf.Min(distance,1.42f) : Mathf.Lerp(distance,.86f,raised);
            Vector3 ray=rot*new Vector3(access.Below?.25f:.38f+.075f*raised,0,-range);
            float reach=ray.magnitude;
            if(Physics.SphereCast(pivot,.133f,ray.normalized,out RaycastHit hit,reach,World,QueryTriggerInteraction.Ignore))
                reach=Mathf.Max(.048f,hit.distance-.034f);
            boom=Mathf.Min(reach,Mathf.MoveTowards(boom,reach,Time.deltaTime*3.3f));
            view.transform.SetPositionAndRotation(pivot+ray.normalized*boom,rot);
            view.cullingMask=boom<.45f?~(1<<8):~0;
            Weapon.ResolveShot(view);
        }
        public void SetOrbit(float horizontal,float vertical,float range)
        {
            yaw=horizontal;pitch=vertical;distance=range;boom=range;
        }
    }
}
