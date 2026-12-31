using UnityEngine;
using System.Collections.Generic;

namespace ABQ
{
    // Same steering rack, tyre compounds, curb sweep and flight inputs as the cars.
    // The rigidbody carries the mass, two independent tyre contact patches carry
    // suspension and friction. Axes: X transverse, Y up, Z forward.
    [DisallowMultipleComponent, RequireComponent(typeof(Rigidbody))]
    public sealed partial class Ducati848Vehicle : MonoBehaviour
    {
        internal const float Wheelbase=1.43f, FrontRadius=.2999f, RearRadius=.3149f;
        internal const float DryMass=169f, RunningWithoutFuel=184f, TankCapacity=15.5f;
        internal const float FullMass=RunningWithoutFuel+TankCapacity*.74f;
        internal const float Primary=61f/33f, Final=39f/15f, MaxRpm=10800f, Idle=1300f;
        const float AutoShiftSeconds=.13f,AutoUpshiftRpm=10100f,AutoDownshiftRpm=4600f;
        internal static readonly float[] Ratios={0,37f/15,30f/17,28f/20,26f/22,24f/23,23f/24};
        internal static readonly Vector3 Rake=new(0,.9099613f,-.4146932f);
        // Approved Final04 hinge, Blender XYZ -> Unity XZY; reflection reverses angle.
        internal static readonly Vector3 StandAxis=new(.78763f,-.60312f,-.12602f);
        internal const float StandDeploy=83.169f,ParkLean=13.7f;
        internal const float PeakPowerKw=95.615f;
        static readonly float[] TorqueRpm={1200,1500,2500,4000,5500,7000,8250,9000,10000,10800};
        static readonly float[] TorqueNm={26,35,52,68,78,88,96,95,91.306f,78};
        internal static float Torque(float rpm)
        {
            rpm=Mathf.Clamp(rpm,Idle,MaxRpm);
            int i=0;while(i<TorqueRpm.Length-2 && rpm>TorqueRpm[i+1])i++;
            return Mathf.Min(Mathf.Lerp(TorqueNm[i],TorqueNm[i+1],Mathf.InverseLerp(TorqueRpm[i],TorqueRpm[i+1],rpm)),PeakPowerKw*9549.2966f/rpm);
        }
        internal static float Ratio(int gear)=>gear is >=1 and <=6?Primary*Ratios[gear]*Final:0;
        internal static float RoadRpm(float metresPerSecond,int gear)=>Mathf.Abs(metresPerSecond)*60*Ratio(gear)/(2*Mathf.PI*RearRadius);
        internal static float SteeringLimit(float speed)
            =>Mathf.Min(28.5f,Mathf.Atan(9.81f*Mathf.Tan(42f*Mathf.Deg2Rad)*Wheelbase/Mathf.Max(speed*speed,1))*Mathf.Rad2Deg);
        internal struct Controls
        {
            internal float Throttle,Brake,RearBrake,Steer,Pitch;
            internal bool Clutch,Manual;
            internal bool ShiftUp,ShiftDown,Neutral,Ignition,Horn,SignalLeft,SignalRight,Hazards,HighBeam;
        }
        Rigidbody rb;
        Transform steering,frontTravel,frontWheel,rearSwing,rearWheel,stand,throttleGrip,leverL,leverR,brakePedal,gearPedal;
        Transform riderSeat,riderHandL,riderHandR,riderFootL,riderFootR;
        Transform shockPivot,shockLower,shockStretch;float shockRestLength,rearArmRadius,rearArmRestY,rearArmPhase;
        internal float ShockLength=>shockPivot&&shockLower?Vector3.Distance(shockPivot.position,shockLower.position):0;
        Quaternion steeringRest,frontRest,rearSwingRest,rearRest,standRest,gripRest,leverLRest,leverRRest,brakeRest,gearRest;
        Vector3 travelRest,steeringAxisLocal,travelAxisLocal,frontSpinLocal,rearSpinLocal,swingAxisLocal,standAxisLocal;
        Ducati848Audio audio;
        readonly DucatiTurboModel turbo=new();
        readonly DucatiBurnoutModel burnout=new();
        DucatiBurnoutFx burnoutFx;
        Vector3 burnoutFrontContact,burnoutRearContact,burnoutAnchor;
        internal bool BurnoutActive=>burnout.Active;
        internal float BurnoutHeat=>burnout.Heat;
        internal float BurnoutRearSurfaceSpeed=>burnout.RearSpeed;
        internal int BurnoutSmokeCount=>burnoutFx!=null?burnoutFx.SmokeCount:0;
        internal int BurnoutMarkCount=>burnoutFx!=null?burnoutFx.MarkCount:0;
        internal Vector3 BurnoutFrontContact=>burnoutFrontContact;
        internal Vector3 BurnoutRearContact=>burnoutRearContact;
        internal float BurnoutFrontSpin=>frontSpin;
        internal float BurnoutRearSpin=>rearSpin;
        DucatiTurboAudio turboAudio;
        internal bool TurboInstalled {get;private set;}
        internal int EngineLevel {get;private set;}
        internal int BrakeLevel {get;private set;}
        internal int SuspensionLevel {get;private set;}
        internal float TurboBoost=>turbo.Boost;
        internal float TurboRotorSpeed=>turbo.RotorSpeed;
        internal float TurboTorqueMultiplier=>turbo.TorqueMultiplier;
        internal float EngineDriveRequested {get;private set;}
        internal float EngineDriveCapped {get;private set;}
        internal float RearTyreLimit {get;private set;}
        internal float RearDriveForce {get;private set;}
        internal float AntiWheelieFactor {get;private set;}
        internal float TurboDriveHeadroom {get;private set;}
        internal float TurboWhistle=>turboAudio!=null?turboAudio.WhistleGain:0;
        internal int TurboFlutterCount=>turbo.FlutterCount;
        internal bool TurboFlutterPlaying=>turboAudio!=null&&turboAudio.FlutterPlaying;
        internal SavedDucati CaptureParked()=>new()
        {
            present=true,pose=new SavedPose(transform),locked=Locked,turbo=TurboInstalled,
            fuel=FuelLitres,engine=EngineLevel,brakes=BrakeLevel,suspension=SuspensionLevel
        };
        internal void RestoreParked(SavedDucati data)
        {
            var p=data.pose.position;
            p.y=Street.Height(p)+.015f;
            Park(p,data.pose.rotation.eulerAngles.y);
            Locked=data.locked;
            EngineLevel=data.engine;BrakeLevel=data.brakes;SuspensionLevel=data.suspension;
            tank.RestoreLitres(data.fuel);
            SetTurboInstalled(data.turbo);
        }
        // Never tune in motion.
        internal bool CanService=>rb&&!Fallen&&!Autonomous&&!transferring&&!burnout.Active&&PlanarSpeed<=.08f&&(Mounted||rb.isKinematic);
        internal bool Tune(ServicePart part,int level)
        {
            if(!CanService||level<0||level>3)return false;
            switch(part)
            {
                case ServicePart.Engine:EngineLevel=level;return true;
                case ServicePart.Tires:BrakeLevel=level;return true;
                case ServicePart.Body:SuspensionLevel=level;return true;
                default:return false;
            }
        }
        internal bool SetTurboInstalled(bool enabled)
        {
            if(!CanService)return false;
            if(enabled==TurboInstalled)return true;
            TurboInstalled=enabled;ResetTurbo();
            if(enabled)turboAudio=new DucatiTurboAudio(transform);
            else {turboAudio?.Dispose();turboAudio=null;}
            return true;
        }
        void ResetTurbo(){turbo.Reset();turboAudio?.Stop();}
        internal static float DesiredLeanAngle(float speed,float yawRate)
        {
            // Arcade road handling: match the turn direction, but keep the commanded
            // banking moderate; chassis support and tyre forces remain physical.
            float bank=-Mathf.Atan(speed*yawRate/9.81f)*Mathf.Rad2Deg*.84f;
            return Mathf.Clamp(bank,-35,35)*Mathf.InverseLerp(1.0f,5.5f,speed);
        }
        // Filter each contact independently over a surface boundary. Shocks
        // supply the normal load on the bike, including fore/aft transfer.
        struct Patch
        {
            internal RoadCompound material;
            internal float grip,loss,depth;
            Vector3 last;
            (float grip,float resistance,float depth) target;
            internal void Sample(Vector3 p,float dt)
            {
                if(grip==0 || (last-p).sqrMagnitude>.0225f)
                {
                    material=Street.TyreSurface(p);
                    target=GroundRide.SurfaceAt(material,p);
                    last=p;
                }
                float blend=grip==0?1:1-Mathf.Exp(-16*dt);
                grip+=(target.grip-grip)*blend;
                loss+=(target.resistance-loss)*blend;
                depth+=(target.depth-depth)*blend;
            }
        }
        Patch frontPatch,rearPatch;
        internal float RearGrip=>rearPatch.grip;
        AirControls air;
        float steerVelocity,unsupported,lift,slide,frontRolling;
        internal float RiderPitch {get;private set;}
        internal float RiderLift=>lift;
        internal float RearSlide=>slide;
        internal bool InFlight=>unsupported>.065f;
        readonly RaycastHit[] groundHits=new RaycastHit[12];
        Renderer[] lamps;
        MaterialPropertyBlock block;
        Light lowBeam,highBeam,rearLamp;
        readonly List<(Renderer renderer,int slot,int kind,Color color)> lampSlots=new();
        readonly List<(Renderer renderer,int position,int segment)> dashSegments=new();
        static readonly int[] SevenSegment={63,6,91,79,102,109,125,7,127,111};
        int displayedSpeed=-2,displayedTach=-2;
        internal Rigidbody Body=>rb;
        internal Vector3 SeatPoint=>riderSeat?riderSeat.position:transform.TransformPoint(new(0,.83f,-.31f));
        internal Vector3 HandPoint(bool right)=> (right?riderHandR:riderHandL)?(right?riderHandR:riderHandL).position:
            transform.TransformPoint(new(right?.315f:-.315f,.865f,.30f));
        internal Vector3 GripForward=>Vector3.Cross(HandPoint(true)-HandPoint(false),transform.up).normalized;
        internal Vector3 FootPoint(bool right)=> (right?riderFootR:riderFootL)?(right?riderFootR:riderFootL).position:
            transform.TransformPoint(new(right?.235f:-.235f,.405f,-.22f));
        internal bool Running{get;private set;}
        internal Ducati848FmodState NativeAudioState=>audio!=null?audio.NativeState:default;
        internal bool Cranking=>crank>0;
        internal int Gear{get;private set;}
        internal float Rpm{get;private set;}=Idle;
        internal float Speed=>rb&&!rb.isKinematic?Vector3.Dot(rb.linearVelocity,FlatForward):0;
        internal float PlanarSpeed=>rb&&!rb.isKinematic?Vector3.ProjectOnPlane(rb.linearVelocity,Vector3.up).magnitude:0;
        internal float Skid{get;private set;}
        internal float Lean=>Vector3.SignedAngle(Vector3.up,Vector3.ProjectOnPlane(transform.up,FlatForward),FlatForward);
        internal float WheelSteer=>steerAngle;
        internal bool FrontGround{get;private set;}
        internal bool RearGround{get;private set;}
        internal bool Mounted{get;private set;}
        internal bool Autonomous{get;private set;}
        internal bool Fallen{get;private set;}
        internal bool StandDown{get;private set;}=true;
        internal float StandTravel=>standProgress;
        internal bool Locked{get;private set;}
        internal void ToggleLock(){if(!Mounted&&!Autonomous&&!Fallen)Locked=!Locked;}
        internal float CrashClosing{get;private set;}
        internal string LastImpactObject{get;private set;}
        internal float LastImpactNormalSpeed{get;private set;}
        internal Vector3 CrashVelocity{get;private set;}
        readonly FuelTank tank=new();
        internal double FuelLitres=>tank.Litres;
        internal bool OutOfFuel=>tank.Empty;
        internal FuelTank.Offer QuoteFuel(Finances.Account account,bool pump)=>tank.Quote(account,pump);
        internal bool PurchaseFuel(Finances ledger,bool jesse,FuelTank.Offer offer)=>tank.Purchase(ledger,jesse,offer);
        internal bool LeftSignal=>hazards||signal<0;
        internal bool RightSignal=>hazards||signal>0;
        internal bool HighBeam=>high;
        internal float FrontSuspension{get;private set;}
        internal float RearSuspension{get;private set;}
        internal float HandError,FootError;
        bool hazards,high,paused,limiter,transferring,autoShiftMatching;
        int signal;
        Controls controls;
        float crank,throttle,frontBrake,rearBrake,steerAngle,frontSpin,rearSpin,shiftTimer,clutchCoupling,standProgress=1,blink,collisionCooldown,fallAge,lastSteer;
        float normalMass=FullMass,riderMass,steeringIntent;
        float frontVisual, rearVisual, visualSpeed;
        Vector3 flatForward,preStepLinear,preStepAngular,brakeHeading;
        internal Vector3 FlatForward
        {
            get {
                var f=Vector3.ProjectOnPlane(transform.forward,Vector3.up);
                // The nose points backwards partway through a somersault.
                // Keep the horizon and heading continuous over both poles.
                if(InFlight && (transform.up.y<.35f || f.sqrMagnitude<.25f))
                {
                    var course=Vector3.ProjectOnPlane(rb.linearVelocity,Vector3.up);
                    if(course.sqrMagnitude>4f)f=course;
                    else f=flatForward;
                }
                if(f.sqrMagnitude>.04f)flatForward=f.normalized;
                return flatForward.sqrMagnitude>.1f?flatForward:Vector3.forward;
            }
        }
        static Transform Resolve(Transform root,string name)
        {
            if(root.name==name)return root;
            foreach(Transform c in root){var r=Resolve(c,name);if(r)return r;}return null;
        }
        internal Transform FindNode(string name)=>Resolve(transform,name);
        static Quaternion Rot(Transform t)=>t?t.localRotation:Quaternion.identity;
        void Awake()
        {
            block=new MaterialPropertyBlock();
            rb=GetComponent<Rigidbody>();rb.mass=FullMass;rb.centerOfMass=new Vector3(0,.52f,-.027f);
            rb.inertiaTensorRotation=Quaternion.identity;rb.inertiaTensor=new Vector3(52,47,18);
            rb.interpolation=RigidbodyInterpolation.Interpolate;rb.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;
            rb.maxAngularVelocity=12f;rb.isKinematic=true;rb.useGravity=true;
            steering=FindNode("Steering_Pivot");frontTravel=FindNode("FrontSuspension_Travel");frontWheel=FindNode("FrontWheel_Pivot");
            rearSwing=FindNode("RearSwingarm_Pivot");rearWheel=FindNode("RearWheel_Pivot");stand=FindNode("Kickstand_Pivot");
            throttleGrip=FindNode("Throttle_Pivot");leverL=FindNode("ClutchLever_Pivot");leverR=FindNode("BrakeLever_Pivot");
            brakePedal=FindNode("RearBrakePedal_Pivot");gearPedal=FindNode("GearPedal_Pivot");
            steeringRest=Rot(steering);frontRest=Rot(frontWheel);rearRest=Rot(rearWheel);rearSwingRest=Rot(rearSwing);
            standRest=Rot(stand);gripRest=Rot(throttleGrip);leverLRest=Rot(leverL);leverRRest=Rot(leverR);brakeRest=Rot(brakePedal);gearRest=Rot(gearPedal);
            travelRest=frontTravel?frontTravel.localPosition:default;
            steeringAxisLocal=steering?steering.InverseTransformDirection(transform.TransformDirection(Rake)):Rake;
            travelAxisLocal=frontTravel&&frontTravel.parent?frontTravel.parent.InverseTransformDirection(transform.TransformDirection(Rake)):Rake;
            frontSpinLocal=frontWheel?frontWheel.InverseTransformDirection(transform.right):Vector3.right;
            rearSpinLocal=rearWheel?rearWheel.InverseTransformDirection(transform.right):Vector3.right;
            swingAxisLocal=rearSwing?rearSwing.InverseTransformDirection(transform.right):Vector3.right;
            if(rearSwing&&rearWheel)
            {
                var arm=transform.InverseTransformDirection(rearWheel.position-rearSwing.position);
                rearArmRestY=arm.y;rearArmRadius=new Vector2(arm.z,arm.y).magnitude;
                rearArmPhase=Mathf.Asin(Mathf.Clamp(arm.y/Mathf.Max(.001f,rearArmRadius),-1f,1f));
            }
            standAxisLocal=stand?stand.InverseTransformDirection(transform.TransformDirection(StandAxis)):StandAxis;
            shockPivot=FindNode("RearShock_Pivot");shockLower=FindNode("RearShockLower");
            if(shockPivot&&shockLower)
            {
                // Source geometry has world-aligned local coordinates. Align a
                // runtime child Y to the true joint axis while preserving all rest
                // mesh positions. Then change only axial length as the swingarm moves.
                var children=new List<Transform>();foreach(Transform child in shockPivot)children.Add(child);
                var axis=shockPivot.InverseTransformPoint(shockLower.position);
                shockRestLength=axis.magnitude;
                if(shockRestLength>.01f)
                {
                    shockStretch=new GameObject("RearShock_ArticulatedGeometry").transform;
                    shockStretch.SetParent(shockPivot,false);
                    shockStretch.localRotation=Quaternion.FromToRotation(Vector3.up,axis.normalized);
                    foreach(var child in children)child.SetParent(shockStretch,true);
                }
            }
            riderSeat=FindNode("RiderSeat");riderHandL=FindNode("RiderHand_L");riderHandR=FindNode("RiderHand_R");
            riderFootL=FindNode("RiderFoot_L");riderFootR=FindNode("RiderFoot_R");
            lowBeam=MakeLamp("Low beam",new Vector3(.10f,.815f,.76f),Quaternion.Euler(4,0,0),LightType.Spot,4000f,75f,35f,new Color(1,.90f,.72f));
            highBeam=MakeLamp("High beam",new Vector3(-.10f,.815f,.76f),Quaternion.Euler(-2,0,0),LightType.Spot,6900f,100f,22f,new Color(1,.94f,.84f));
            rearLamp=MakeLamp("Tail spill",new Vector3(0,.90f,-.92f),Quaternion.Euler(0,180,0),LightType.Point,13f,2.1f,45,new Color(1,.05f,.012f));
            lamps=GetComponentsInChildren<Renderer>(true);
            foreach(var r in lamps)
            {
                string name=r.name;
                int digit=name.IndexOf("DashSpeedDigit",System.StringComparison.Ordinal);
                int tach=name.IndexOf("DashTachSegment_",System.StringComparison.Ordinal);
                if(digit>=0 && name.Length>=digit+19 && int.TryParse(name.Substring(digit+14,1),out int position) &&
                    int.TryParse(name.Substring(digit+18,1),out int seg) && position>=0&&position<4&&seg>=0&&seg<7)
                    dashSegments.Add((r,position,seg));
                else if(tach>=0 && name.Length>=tach+18 && int.TryParse(name.Substring(tach+16,2),out int step))
                    dashSegments.Add((r,4,step));
                var slots=r.sharedMaterials;
                for(int s=0;s<slots.Length;s++)
                {
                    if(!slots[s])continue;
                    string n=slots[s].name;
                    int kind=n switch
                    {
                        "DUC_HeadlampLow"=>1,"DUC_HeadlampHigh"=>2,"DUC_TailEmitter"=>3,
                        "DUC_IndicatorFrontL" or "DUC_IndicatorRearL"=>4,
                        "DUC_IndicatorFrontR" or "DUC_IndicatorRearR"=>5,
                        "DUC_PositionLamp" or "DUC_PlateLight"=>6,
                        "DUC_DashNeutral"=>7,"DUC_DashHighBeam"=>8,"DUC_DashTurnL"=>9,"DUC_DashTurnR"=>10,
                        "DUC_DashShift0"=>11,"DUC_DashShift1"=>12,"DUC_DashShift2"=>13,
                        "DUC_DashFuel"=>14,"DUC_DashOil"=>15,_=>0
                    };
                    if(kind>0)
                    {
                        Color c=kind is 1 or 2 or 6?new Color(1,.91f,.77f):
                            kind is 3 or 11 or 12 or 13 or 15?new Color(1,.018f,.006f):
                            kind is 4 or 5 or 14?new Color(1,.31f,.008f):
                            kind==8?new Color(.12f,.33f,1):new Color(.03f,1,.15f);
                        lampSlots.Add((r,s,kind,c));
                    }
                }
            }
            audio=new Ducati848Audio(gameObject,FindNode("EngineAudio"),FindNode("ExhaustAudio"),FindNode("IntakeAudio"));
        }
        Light MakeLamp(string name,Vector3 local,Quaternion q,LightType type,float intensity,float range,float angle,Color color)
        {
            var o=new GameObject(name);o.transform.SetParent(transform,false);o.transform.localPosition=local;o.transform.localRotation=q;
            var l=o.AddComponent<Light>();l.type=type;l.color=color;l.intensity=intensity;l.range=range;l.spotAngle=angle;
            l.shadows=LightShadows.None;l.enabled=false;return l;
        }
        internal void Park(Vector3 p,float yaw)
        {
            ResetTurbo();burnout.Reset();
            Mounted=Autonomous=Fallen=false;Running=false;crank=0;Gear=0;controls=default;Rpm=Idle;
            transferring=false;StandDown=true;standProgress=1;rb.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;rb.isKinematic=true;rb.mass=normalMass;rb.centerOfMass=new(0,.52f,-.027f);rb.inertiaTensor=new(52,47,18);
            var parkedRotation=Quaternion.Euler(0,yaw,ParkLean);
            rb.position=p;rb.rotation=parkedRotation;
            transform.SetPositionAndRotation(p,parkedRotation);flatForward=Quaternion.Euler(0,yaw,0)*Vector3.forward;
            Physics.SyncTransforms();
            frontPatch=rearPatch=default;steerVelocity=unsupported=lift=slide=frontRolling=RiderPitch=0;air.Release();
            clutchCoupling=0;limiter=false;
            frontSpin=rearSpin=steerAngle=0;CrashClosing=0;signal=0;hazards=high=false;
            LastImpactObject=null;LastImpactNormalSpeed=0;preStepLinear=preStepAngular=brakeHeading=Vector3.zero;collisionCooldown=0;
            throttle=frontBrake=rearBrake=shiftTimer=lastSteer=steeringIntent=Skid=0;FrontSuspension=RearSuspension=0;autoShiftMatching=false;
            frontVisual=rearVisual=0;FrontGround=RearGround=false;HandError=FootError=0;RefreshVisual(1f);
        }
        // During the boarding/disembarking pose the chassis stays kinematic,
        // but the actor's support transfers smoothly between stand and legs.
        internal void SetTransferParkBlend(float parked)
        {
            if(!rb.isKinematic||Fallen)return;
            transferring=parked<.9999f;
            parked=Mathf.Clamp01(parked);
            float heading=Quaternion.LookRotation(FlatForward,Vector3.up).eulerAngles.y;
            transform.rotation=Quaternion.Euler(0,heading,ParkLean*parked);
            standProgress=parked;StandDown=parked>.999f;
            RefreshVisual(0);
        }
        internal void StartRide(float addedMass,bool autonomous=false)
        {
            if(Fallen||Mounted||Autonomous)return;
            transferring=false;
            var upright=Quaternion.LookRotation(FlatForward,Vector3.up);
            var position=transform.position+Vector3.up*.016f;
            // Publish the exact kinematic pose to PhysX before switching to a
            // dynamic body. Same-frame autonomous spawn must not simulate at
            // the prefab origin or at the previously interpolated park pose.
            rb.position=position;rb.rotation=upright;
            transform.SetPositionAndRotation(position,upright);
            Physics.SyncTransforms();
            rb.isKinematic=false;rb.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;rb.linearVelocity=Vector3.zero;rb.angularVelocity=Vector3.zero;
            riderMass=addedMass;rb.mass=normalMass+riderMass;
            rb.centerOfMass=new(0,Mathf.Lerp(.52f,1.02f,riderMass/rb.mass),-.075f);rb.inertiaTensor=new(77,59,35);
            air=new AirControls(rb.inertiaTensor,new Vector3(216,89,108));
            Mounted=!autonomous;Autonomous=autonomous;controls=default;Gear=1;crank=.96f;StandDown=false;audio.StartEngine();audio.Stand(false);
            audio.Mount();fallAge=0;CrashClosing=0;
        }
        internal bool StopRide()
        {
            if(InFlight||PlanarSpeed>1.25f||Fallen)return false;
            var p=transform.position; p.y=Street.Height(p)+.015f;
            audio.StopEngine();audio.Stand(true);
            Park(p,Quaternion.LookRotation(FlatForward).eulerAngles.y);return true;
        }
        internal void AbortRide()
        {
            audio.StopEngine();
            var p=transform.position;p.y=Street.Height(p)+.015f;
            Park(p,Quaternion.LookRotation(FlatForward).eulerAngles.y);
        }
        // Compatible entry for a future lane driver. No traffic system is created here.
        internal void SetControl(Controls c){controls=c;}
        internal void SetPaused(bool value)
        {
            if(value==paused)return;paused=value;
            if(rb && (!rb.isKinematic) && value)rb.Sleep();
            else if(rb && !rb.isKinematic)rb.WakeUp();
        }
        internal void ConsumeEdges()
        {
            if(controls.Ignition)
            {
                if(Running||Cranking){Running=false;crank=0;audio.StopEngine();ResetTurbo();burnout.Reset();}
                else if(FuelLitres>0){crank=.96f;audio.StartEngine();}
            }
            if(controls.Neutral)Gear=0;
            if(controls.ShiftUp){Gear=Mathf.Min(6,Gear+1);shiftTimer=.18f;}
            if(controls.ShiftDown){Gear=Mathf.Max(0,Gear-1);shiftTimer=.18f;}
            if(controls.SignalLeft){signal=signal==-1?0:-1;hazards=false;}
            if(controls.SignalRight){signal=signal==1?0:1;hazards=false;}
            if(controls.Hazards){hazards=!hazards;signal=0;}
            if(controls.HighBeam)high=!high;
            controls.ShiftUp=controls.ShiftDown=controls.Ignition=controls.Neutral=controls.SignalLeft=controls.SignalRight=controls.Hazards=controls.HighBeam=false;
        }
        // The rear tyre has to carry the rider before a wheelie can begin.
        // Leaning forwards or braking unloads the back and returns the fork.
        void WeightShift(float speed,float brake,float dt)
        {
            float pitch=Mathf.Clamp(controls.Pitch,-1,1);
            RiderPitch+=(pitch-RiderPitch)*(1-Mathf.Exp(-dt*8.6f));
            float request=Running && Gear>0 && !controls.Clutch && !burnout.Active && RearGround
                ?Mathf.Max(0,-pitch)*Mathf.Clamp01(controls.Throttle)*(1-brake):0;
            request*=Mathf.InverseLerp(.6f,4f,speed)*(1-.68f*Mathf.InverseLerp(.18f,.94f,Mathf.Abs(steeringIntent)));
            float drop=brake>.2f||pitch>.1f?5.8f:3.9f;
            lift=Mathf.MoveTowards(lift,request,dt*(request>lift?2.45f:drop));

            float slideInput=RearGround && !burnout.Active?Mathf.Clamp01(controls.RearBrake)*
                Mathf.InverseLerp(2f,6f,PlanarSpeed)*Mathf.InverseLerp(.04f,.55f,Mathf.Abs(steeringIntent)):0;
            slide=Mathf.MoveTowards(slide,slideInput,dt*(slideInput>slide?5f:2.9f));
        }

        // Balance about the loaded rear patch. The tyre force already pitches
        // the chassis, so compensate only the estimated moment about that axle.
        // Wheel contact, elevation and take-off still come from the suspension.
        float LiftTorque(float normal,float pitchRate,float speed)
        {
            float nose=transform.forward.y;
            float influence=Mathf.Max(lift,Mathf.InverseLerp(.045f,.28f,nose)*Mathf.Max(0,-RiderPitch));
            if(influence<.001f || !RearGround)return normal;
            float theta=Mathf.Asin(Mathf.Clamp(nose,-1,1));
            float arm=Wheelbase*.5f+rb.centerOfMass.z,height=rb.centerOfMass.y-RearRadius;
            float cosine=Mathf.Cos(theta);
            float transfer=rb.mass*9.81f*(arm*cosine-height*nose)
                -RearDriveForce*(RearRadius+height*cosine+arm*nose);
            float angle=Mathf.Lerp(34,24,Mathf.InverseLerp(35,65,speed))*Mathf.Deg2Rad;
            float error=theta-angle*lift;
            float assist=Mathf.Clamp(error*9300f-pitchRate*2180f-transfer,-2400,1900);
            return Mathf.Lerp(normal,assist,Mathf.SmoothStep(0,1,influence*2.9f));
        }

        void FixedUpdate()
        {
            if(!rb||rb.isKinematic||paused)return;
            float dt=Time.fixedDeltaTime;
            collisionCooldown=Mathf.Max(0,collisionCooldown-dt);
            if(Fallen){fallAge+=dt;return;}
            if(!Mounted&&!Autonomous)return;
            preStepLinear=rb.linearVelocity;preStepAngular=rb.angularVelocity;
            if(crank>0){crank=Mathf.Max(0,crank-dt);if(crank==0&&FuelLitres>0)Running=true;}
            float speed=Mathf.Max(0,Speed);float planarSpeed=PlanarSpeed;
            float brakeRequest=Mathf.Max(Mathf.Clamp01(controls.Brake),Mathf.Clamp01(controls.RearBrake));
            bool wasBurnout=burnout.Active;
            burnout.Gate(Running,Gear>0,FrontGround&&RearGround,planarSpeed,controls.Throttle,controls.Brake,controls.RearBrake,controls.Clutch);
            if(burnout.Active&&!wasBurnout)
            {
                burnoutAnchor=burnoutFrontContact;
                if(!controls.Manual){Gear=1;shiftTimer=0;autoShiftMatching=false;}
            }
            // Burnout uses the front brake alone. Everywhere else the existing linked
            // brake and throttle cancellation remain intact (including fast braking).
            WeightShift(speed,brakeRequest,dt);
            float throttleIntent=Mathf.Clamp01(controls.Throttle)*(burnout.Active?1f:1f-.98f*brakeRequest);
            throttle=Mathf.MoveTowards(throttle,throttleIntent,dt*4.5f);
            frontBrake=Mathf.MoveTowards(frontBrake,Mathf.Clamp01(controls.Brake),dt*8f);
            rearBrake=Mathf.MoveTowards(rearBrake,burnout.Active?0f:Mathf.Clamp01(controls.RearBrake+controls.Brake*.36f),dt*8f);
            shiftTimer=Mathf.Max(0,shiftTimer-dt);
            float lockedRpm=RoadRpm(speed,Gear);
            // Raw pedal intent (not the lagged throttle) gates automatic shifts:
            // releasing gas or using either brake holds the selected gear, even at rest.
            bool autoDemand=controls.Throttle>.025f&&brakeRequest<=.05f&&!controls.Clutch;
            if(!controls.Manual && Gear>0 && shiftTimer<=0 && Running && autoDemand)
            {
                int selected=Gear;
                if(Gear<6&&lockedRpm>AutoUpshiftRpm&&throttle>.22f)selected++;
                else if(Gear>1&&lockedRpm<AutoDownshiftRpm)
                {
                    // Evaluate the available reductions at the real road speed,
                    // then commit just one gear change. No audible cascade through
                    // intervening gears; at standstill it naturally selects first.
                    while(selected>1&&RoadRpm(speed,selected)<AutoDownshiftRpm)selected--;
                }
                if(selected!=Gear)
                {
                    Gear=selected;shiftTimer=AutoShiftSeconds;
                    // During the automatic shift, match the engine to the
                    // new reduction instead of free-revving while the user
                    // keeps W down. A launch from rest retains clutch slip.
                    autoShiftMatching=RoadRpm(speed,Gear)>Idle*1.40f;
                }
            }
            lockedRpm=RoadRpm(speed,Gear);
            float clutchTarget=Gear==0||controls.Clutch||shiftTimer>0||!Running?0:
                controls.Manual?1:Mathf.Lerp(.15f,1,Mathf.InverseLerp(.6f,7f,speed))+throttle*.38f;
            // Keep the dashboard gear held during braking, but release the
            // automatic clutch near idle road RPM so even sixth can stop safely.
            if(!controls.Manual&&!autoDemand)
                clutchTarget*=Mathf.InverseLerp(Idle*.90f,Idle*1.40f,lockedRpm);
            if(burnout.Active)clutchTarget=1f;
            // A slightly quicker automatic shift must still disengage the clutch.
            // Manual shift duration, engagement rate and stall behavior stay intact.
            float clutchRate=!controls.Manual&&shiftTimer>0?8f:5.5f;
            clutchCoupling=Mathf.MoveTowards(clutchCoupling,Mathf.Clamp01(clutchTarget),dt*clutchRate);
            if(!burnout.Active && controls.Manual && Running && Gear>0 && clutchCoupling>.97f && lockedRpm<700 && throttle<.08f){Running=false;audio.StopEngine();}
            float freeRpm=Idle+(MaxRpm-Idle)*throttle*.98f;
            // Keep matching through re-engagement, not just shiftTimer: the
            // old free-rev branch produced a second ~1000 RPM flare before
            // the clutch settled. Never impose a match on manual or launch.
            if(controls.Manual||!Running||Gear==0||controls.Clutch||lockedRpm<Idle*1.25f||
                (shiftTimer<=0&&clutchCoupling>=.98f))autoShiftMatching=false;
            if(autoShiftMatching)freeRpm=Mathf.Max(Idle,lockedRpm);
            float targetRpm=Running?Mathf.Clamp(Mathf.Lerp(freeRpm,Mathf.Max(Idle,lockedRpm),clutchCoupling),Idle,MaxRpm):0;
            // The rear is physically slipping on the road: wheel-side RPM is no
            // longer bound to chassis speed. Real limiter hysteresis cuts and recovers.
            if(burnout.Active&&Running)targetRpm=limiter?MaxRpm-430f:Mathf.Lerp(Idle,MaxRpm,throttle);
            // Under low-speed automatic clutch slip the engine can turn faster than the shaft.
            Rpm=Mathf.MoveTowards(Rpm,targetRpm,dt*(targetRpm>Rpm?14500f:11500f));
            if(Running&&Rpm>=MaxRpm-22)limiter=true;
            if(!Running||Rpm<MaxRpm-320)limiter=false;
            float spinTarget=Gear>0?Mathf.Clamp(Rpm*2f*Mathf.PI*RearRadius/(60f*Ratio(Gear)),0f,44f):0f;
            burnout.Step(dt,planarSpeed,spinTarget);
            if(TurboInstalled)
            {
                int previousFlutter=turbo.FlutterCount;
                // Full spinning tyre load keeps the compressor fed even on limiter pulses;
                // releasing S while W remains held is neither boost dump nor throttle lift.
                turbo.Step(dt,true,Running,Rpm,throttleIntent,burnout.Active?throttle:limiter?0:throttle,clutchCoupling);
                if(turbo.FlutterCount!=previousFlutter)turboAudio?.Pulse(turbo.FlutterStrength,turbo.FlutterRotorSpeed,turbo.FlutterCount);
            }
            float power=Running&&!limiter?Torque(Mathf.Max(Idle,Rpm))*throttle*(1f+.06f*EngineLevel)*turbo.TorqueMultiplier:0f;
            float drive=Ratio(Gear)*power*.9f*clutchCoupling/RearRadius;
            float engineDrag=Running?Ratio(Gear)*(6f+12f*Mathf.InverseLerp(1800,9500,Rpm))*(1-throttle)*clutchCoupling/RearRadius:0;
            if(speed>1)drive-=engineDrag;
            EngineDriveRequested=drive;AntiWheelieFactor=TurboDriveHeadroom=0;
            // Keep the 848's strong acceleration but limit throttle torque as the
            // actual front suspension reaches droop or the chassis pitches upward.
            // This preserves real wheel contact rather than setting a grounded flag.
            if(drive>0)
            {
                float extensionGuard=FrontGround?Mathf.Lerp(.51f,1f,Mathf.InverseLerp(-.052f,-.020f,FrontSuspension)):.30f;
                float noseGuard=1f-.60f*Mathf.InverseLerp(.035f,.115f,Vector3.Dot(transform.forward,Vector3.up));
                float antiWheelie=Mathf.Lerp(Mathf.Min(extensionGuard,noseGuard),1f,lift);
                AntiWheelieFactor=antiWheelie;
                if(TurboInstalled)
                    TurboDriveHeadroom=DucatiTurboModel.SafeDriveHeadroom(true,turbo.Boost,FrontGround,RearGround,burnout.Active,
                        speed,Mathf.Max(Mathf.Abs(controls.Steer),Mathf.Abs(steeringIntent)),Lean,antiWheelie);
                drive=Mathf.Min(drive,rb.mass*9.81f*(.76f+TurboDriveHeadroom)*antiWheelie);
            }
            EngineDriveCapped=drive;RearTyreLimit=RearDriveForce=0;
            if(Running)tank.Burn(dt*(1f+.22f*turbo.Boost)*(burnout.Active?1.55f:1f),speed,265f/3.6f);
            if(FuelLitres<=0&&Running){Running=false;audio.StopEngine();ResetTurbo();burnout.Reset();}
            float sideInput=Mathf.Clamp(controls.Steer,-1,1);
            float rack=CarTraction.SteerTowards(sideInput,speed,false,32,1,dt,ref steeringIntent,ref steerVelocity);
            float steerTarget=(burnout.Active?sideInput:rack)*SteeringLimit(speed)*(1-.58f*lift);
            // Small countersteer uses the filtered input; it cannot inject a large
            // impulse on keyboard reversal, nor alter low-speed or burnout response.
            float counter=speed>8?Mathf.Clamp((steeringIntent-lastSteer)*-16,-3,3):0;
            lastSteer=Mathf.MoveTowards(lastSteer,steeringIntent,dt*4);
            steerAngle=Mathf.MoveTowards(steerAngle,steerTarget,dt*Mathf.Lerp(100,33,Mathf.InverseLerp(5,35,speed)));
            var f=FlatForward;var r=Vector3.Cross(Vector3.up,f).normalized;
            // Under essentially straight braking the rider/steering geometry
            // stabilises heading against small tyre disturbances. The target is
            // the actual heading when braking starts, not a road spline/teleport.
            bool straightBraking=brakeRequest>.18f&&Mathf.Abs(controls.Steer)<.065f&&Mathf.Abs(steerAngle)<1.5f&&planarSpeed>12f;
            if(straightBraking){if(brakeHeading.sqrMagnitude<.5f)brakeHeading=f;}
            else brakeHeading=Vector3.zero;
            float straightAssist=straightBraking?Mathf.InverseLerp(15f,48f,planarSpeed)*Mathf.InverseLerp(.18f,.8f,brakeRequest):0;
            float steerUse=steerAngle*Mathf.Deg2Rad;
            float grip=frontPatch.grip>0&&rearPatch.grip>0?(frontPatch.grip+rearPatch.grip)*.5f:1;
            float cornerBudget=VehicleMass.Mesa.CornerGrip*grip*Mathf.Sqrt(1-.52f*brakeRequest*brakeRequest);
            float yawRate=burnout.Active?sideInput*.62f:
                CarTraction.LimitYaw(speed*Mathf.Tan(steerUse)/Wheelbase,cornerBudget/Mathf.Max(speed,1));
            float desiredLean=burnout.Active?Mathf.Clamp(-controls.Steer*4f,-4f,4f):
                Mathf.Lerp(DesiredLeanAngle(speed,yawRate),-steeringIntent*23f,slide)*(1-.50f*lift);
            var expectedUp=Quaternion.AngleAxis(desiredLean,f)*Vector3.up;
            var w=rb.angularVelocity;
            Skid=0;
            // Linked braking has anti-stoppie modulation using actual rear
            // droop/nose dive; no wheel is marked grounded by this assist.
            float rearGuard=RearGround?Mathf.Lerp(.48f,1f,Mathf.InverseLerp(-.052f,-.020f,RearSuspension)):.28f;
            float diveGuard=1f-.62f*Mathf.InverseLerp(.035f,.115f,-Vector3.Dot(transform.forward,Vector3.up));
            float effectiveFrontBrake=frontBrake*Mathf.Min(rearGuard,diveGuard);
            FrontGround=WheelContact(true,r,f,Quaternion.AngleAxis(steerAngle,Vector3.up)*f,0,effectiveFrontBrake,dt,out float frontLoad,out float fc);
            RearGround=WheelContact(false,r,f,f,drive,rearBrake,dt,out float rearLoad,out float rc);
            if(burnout.Active&&RearGround)Skid=Mathf.Max(Skid,Mathf.InverseLerp(2f,13f,burnout.RearSpeed));
            FrontSuspension=Mathf.Lerp(FrontSuspension,fc,1-Mathf.Exp(-dt*17));
            RearSuspension=Mathf.Lerp(RearSuspension,rc,1-Mathf.Exp(-dt*17));
            float supportBlend=1f-Mathf.InverseLerp(.6f,4.0f,planarSpeed);
            // At walking speed the rider can physically reach the road: a
            // limited stabilising torque approximates that planted-foot support.
            // It is not available in mid-air or at fast cornering speed.
            bool footReach=transform.up.y>.6f && supportBlend>0 && Physics.Raycast(transform.position+Vector3.up*.68f,
                Vector3.down,out var supportHit,.95f,1,QueryTriggerInteraction.Ignore)&&supportHit.normal.y>.65f;
            if(FrontGround||RearGround||footReach)
            {
                // A hard landing can cross the entire fork travel in a single
                // fixed step. Absorb the remaining impact at the rider's mass,
                // leaving the suspension to settle without rebounding off the hull.
                if(unsupported>.08f && preStepLinear.y< -3 && (FrontGround||RearGround))
                {
                    float carried=(frontLoad+rearLoad)*dt/rb.mass;
                    float absorption=Mathf.Max(0,-preStepLinear.y-carried-1.6f);
                    rb.AddForce(Vector3.up*absorption,ForceMode.VelocityChange);
                }
                unsupported=0;air.Release();
                // Independent motorcycle roll and pitch PD torques; increased
                // damping arrests overshoot on steering release and brake dive.
                Vector3 err=Vector3.Cross(transform.up,expectedUp);
                float actualBank=Lean;
                float bankReserve=Mathf.InverseLerp(32f,45f,Mathf.Abs(actualBank));
                // Stronger near-limit restorative roll torque, with near-critical
                // damping at speed. Contact gravity and the lateral tyre impulse
                // are both external torques, so an angle command alone is not a cap.
                float ridingDamping=Mathf.Lerp(500f,660f,Mathf.InverseLerp(8f,22f,speed));
                float balance=(1-Mathf.Abs(steeringIntent))*Mathf.InverseLerp(3,10,planarSpeed);
                float soft=(1-grip)*Mathf.InverseLerp(4,14,planarSpeed);
                float rollTorque=Vector3.Dot(err,f)*(Mathf.Lerp(3650f,4400f,supportBlend)+1200f*straightAssist
                    +4000f*soft+4600f*balance+4000f*slide)
                    -Vector3.Dot(w,f)*(Mathf.Lerp(ridingDamping,550f,supportBlend)+140f*straightAssist+270f*bankReserve+340f*soft+240f*balance+290f*slide);
                if(FrontGround||RearGround)
                    rollTorque-=Mathf.Sign(actualBank)*Mathf.Clamp((Mathf.Abs(actualBank)-35f)*160f,0f,2450f);
                float pitchTorque=Vector3.Dot(err,r)*Mathf.Lerp(2400f,3800f,supportBlend)-Vector3.Dot(w,r)*Mathf.Lerp(280f,460f,supportBlend);
                pitchTorque=LiftTorque(pitchTorque,Vector3.Dot(w,r),speed);
                Vector3 balanceTorque=f*rollTorque+r*pitchTorque;
                balanceTorque+=f*counter*18f;
                rb.AddTorque(Vector3.ClampMagnitude(balanceTorque,Mathf.Lerp(3100,3600,supportBlend)+650f*straightAssist+1250f*bankReserve));
                float yawTorque=burnout.Active?Mathf.Clamp((yawRate-w.y)*260f,-340f,340f):Mathf.Clamp((yawRate-w.y)*90,-160,160);
                if(slide>0)
                {
                    float pivot=steeringIntent*Mathf.Lerp(2.25f,1.25f,Mathf.InverseLerp(9,43,planarSpeed));
                    yawTorque=Mathf.Lerp(yawTorque,Mathf.Clamp((pivot-w.y)*485f,-960,960),slide);
                }
                if(!burnout.Active)
                    yawTorque+=Mathf.Clamp((yawRate-w.y)*(110f+290f*balance+280f*soft),-290,290)*(1-slide);
                if(straightBraking)
                {
                    float error=Vector3.SignedAngle(f,brakeHeading,Vector3.up)*Mathf.Deg2Rad;
                    float corrective=error*1900f-w.y*380f;
                    yawTorque+=Mathf.Clamp(corrective,-950f,950f)*Mathf.Lerp(.30f,1f,straightAssist);
                }
                rb.AddTorque(Vector3.up*yawTorque);
                // Stationary brake locks; it does not reverse the bike.
                if(throttle<.06f && supportBlend>0)
                {
                    float hold=Mathf.Max(brakeRequest,1f-Mathf.InverseLerp(.18f,.8f,planarSpeed));
                    rb.AddForce(-Vector3.ProjectOnPlane(rb.linearVelocity,Vector3.up)*rb.mass*supportBlend*hold*6f);
                }
            }
            else
            {
                // Ignore a momentary loss of support over a seam. Apply only
                // the angular impulse requested by the same car flight model.
                unsupported+=dt;
                if(InFlight && Mounted)
                {
                    var before=Quaternion.Inverse(rb.rotation)*rb.angularVelocity;
                    var after=before;
                    air.Drive(ref after,sideInput,controls.Pitch,controls.RearBrake>.5f,dt,3.04f);
                    // An unloaded fork produces a small nose-down kick at the lip.
                    // Dampen that kick near level flight only. A rider-commanded
                    // rotation keeps its angular momentum through the inverted arc.
                    if(Mathf.Abs(controls.Pitch)<.05f && transform.up.y>.36f)
                    {
                        float angle=Mathf.Asin(Mathf.Clamp(transform.forward.y,-1,1));
                        float flight=Mathf.Atan2(preStepLinear.y,Mathf.Max(1f,planarSpeed));
                        float trim=Mathf.Clamp(flight*.42f+.068f,-.015f,.33f);
                        float desired=Mathf.Clamp((angle-trim)*2.1f,-1.2f,1.2f);
                        after.x=Mathf.MoveTowards(after.x,desired,dt*3.1f);
                    }
                    rb.AddTorque(rb.rotation*(after-before),ForceMode.VelocityChange);
                }
            }
            // Drag coefficient area is a calibrated gameplay estimate, never a factory value.
            Vector3 planar=Vector3.ProjectOnPlane(rb.linearVelocity,Vector3.up);
            if(planar.sqrMagnitude>.01f)
                rb.AddForce(-planar.normalized*(.5f*1.12f*.365f*(1-.12f*RiderPitch)*planar.sqrMagnitude+.013f*rb.mass*9.81f));
            float tilt=Vector3.Angle(transform.up,Vector3.up);
            if((FrontGround||RearGround||footReach)&&tilt>65&&planarSpeed>1.2f)Crash(Mathf.Max(1.5f,planarSpeed*.45f),"tilt");
            frontRolling=FrontGround?speed:Mathf.MoveTowards(frontRolling,0,dt*(.65f+frontBrake*35));
            if(!burnout.Active)frontSpin=Mathf.Repeat(frontSpin+frontRolling/FrontRadius*Mathf.Rad2Deg*dt,360);
            float rearVisualSpeed=burnout.Active||burnout.Launch>0?Mathf.Max(speed,burnout.RearSpeed):speed+Skid*throttle*3f;
            rearSpin=Mathf.Repeat(rearSpin+rearVisualSpeed*(1f-.93f*rearBrake)/RearRadius*Mathf.Rad2Deg*dt,360);
        }
        bool WheelContact(bool front,Vector3 right,Vector3 forward,Vector3 direction,float drive,float brake,float dt,out float load,out float compression)
        {
            float rad=front?FrontRadius:RearRadius;
            float section=front?.060f:.090f;
            float z=(front?1:-1)*Wheelbase*.5f;
            Vector3 hub=transform.TransformPoint(new Vector3(0,rad,z));
            // Rounded tread profile: leaning reduces the hub's vertical radius.
            compression=-(front?.053f:.050f);load=0;
            if(transform.up.y<.06f)return false;
            // Pitch does not shrink a tyre. Only the axle's sideways
            // inclination changes the height of the hub over the ground.
            float bank=transform.right.y;
            float verticalRadius=(rad-section)*Mathf.Sqrt(Mathf.Max(0,1-bank*bank))+section;
            float descent=InFlight?Mathf.Clamp(-rb.GetPointVelocity(hub).y*dt,0,.7f):0;
            var origin=hub+Vector3.up*.18f;
            int count=Physics.RaycastNonAlloc(origin,Vector3.down,groundHits,.18f+verticalRadius+Mathf.Max(.075f,descent),(1<<0)|(1<<9),QueryTriggerInteraction.Ignore);
            RaycastHit best=default;float bestDist=float.PositiveInfinity;
            for(int i=0;i<count;i++)
            {
                var h=groundHits[i];if(h.collider.attachedRigidbody==rb||h.normal.y<.46f)continue;
                if(h.distance<bestDist){bestDist=h.distance;best=h;}
            }
            if(float.IsPositiveInfinity(bestDist))return false;
            if(front)burnoutFrontContact=best.point;else burnoutRearContact=best.point;
            ref Patch patch=ref (front?ref frontPatch:ref rearPatch);
            patch.Sample(best.point,dt);
            float depth=verticalRadius+.18f-bestDist-patch.depth;
            // A centre ray misses a kerb until the fork is over its face. Use
            // the same swept tread as the cars, without broadening the ramp
            // or turning a vehicle roof into road support.
            if(best.collider.gameObject.layer==0 && !Street.IsRamp(hub) && best.normal.y>.94f)
            {
                float rolling=Street.WheelHeight(hub,verticalRadius);
                float rise=rolling-best.point.y;
                if(rise>0 && rise<.236f)depth+=rise;
            }
            // Robustly damp travel while maintaining the authored neutral ground height.
            float travel=front?.127f:.12f;
            compression=Mathf.Clamp(depth,-travel*.42f,travel*.70f);
            float staticLoad=rb.mass*9.81f*(front?.49f:.51f);
            Vector3 velocity=rb.GetPointVelocity(best.point);
            float contactVelocity=Vector3.Dot(velocity,best.normal);
            if(depth< -travel*.42f && depth+descent<=0)return false;
            load=Mathf.Clamp(staticLoad+depth*(front?34000f:39000f)*(1f+.055f*SuspensionLevel)-contactVelocity*3900f*(1f+.065f*SuspensionLevel),0,staticLoad*4f);
            rb.AddForceAtPosition(best.normal*load,best.point);
            var longitudinal=Vector3.ProjectOnPlane(direction,best.normal).normalized;
            var lateral=Vector3.Cross(best.normal,longitudinal).normalized;
            float vx=Vector3.Dot(velocity,longitudinal),vy=Vector3.Dot(velocity,lateral);
            float mu=1.04f*patch.grip;
            float tyreLimit=mu*load;
            // Lateral slip behaves closer to an angle at high road speed;
            // overly stiff linear side-velocity damping plus saturated brake
            // friction can otherwise amplify tiny yaw perturbations.
            float highBrake=Mathf.InverseLerp(18f,60f,Mathf.Abs(vx))*Mathf.InverseLerp(.12f,.60f,brake);
            float tyreForce=-vy*rb.mass*Mathf.Lerp(7.5f,2.1f,highBrake);
            if(!front && slide>0)
            {
                tyreForce*=1f-.94f*slide;
                highBrake*=1f-slide;
            }
            float brakeForce=brake*Mathf.Min(load*1.15f*(1f+.08f*BrakeLevel),Mathf.Abs(vx)*rb.mass/Mathf.Max(.18f,dt*5));
            float rollingLoss=patch.loss*load/9.81f*Mathf.Clamp01(Mathf.Abs(vx)*2);
            float traction=drive-Mathf.Sign(vx)*(brakeForce+rollingLoss);
            if(!front && vx<.05f && drive<0)traction=0;
            Vector2 demand=new(traction,tyreForce);
            if(burnout.Active)
            {
                if(front)
                {
                    // Friction-limited brake hold at the original contact patch;
                    // the physical rigidbody is never pinned or teleported. Pivot
                    // load and collisions can still break traction as normal.
                    Vector3 correction=Vector3.ClampMagnitude(Vector3.ProjectOnPlane(burnoutAnchor-best.point,best.normal),.60f);
                    Vector3 hold=(correction*19f-Vector3.ProjectOnPlane(velocity,best.normal)*22f)*rb.mass;
                    demand=new Vector2(Vector3.Dot(hold,longitudinal),Vector3.Dot(hold,lateral));
                }
                else
                {
                    // Spinning tyre has little longitudinal traction and can sweep
                    // sideways under A/D around the fully braked front contact.
                    float desiredSide=-controls.Steer*.62f*Wheelbase;
                    demand=new Vector2(Mathf.Min(Mathf.Max(0,drive),tyreLimit*.13f),Mathf.Clamp((desiredSide-vy)*rb.mass*3.2f,-tyreLimit*.42f,tyreLimit*.42f));
                }
            }
            Vector2 actual=Vector2.ClampMagnitude(demand,tyreLimit);
            if(highBrake>.01f)
            {
                // Brake modulation retains a lateral friction reserve; the sum
                // of both actual forces remains within the same tyre circle.
                float lateralSafe=Mathf.Clamp(demand.y,-tyreLimit*.85f,tyreLimit*.85f);
                float longitudinalSafe=Mathf.Sqrt(Mathf.Max(0,tyreLimit*tyreLimit-lateralSafe*lateralSafe))*.94f;
                Vector2 balanced=new(Mathf.Clamp(demand.x,-longitudinalSafe,longitudinalSafe),lateralSafe);
                actual=Vector2.Lerp(actual,balanced,highBrake);
            }
            float slip=Mathf.Clamp01(Mathf.Abs(vy)*.18f+(demand-actual).magnitude/Mathf.Max(100,tyreLimit)*.5f);
            Skid=Mathf.Max(Skid,Mathf.Lerp(0,slip,Mathf.InverseLerp(.3f,4f,Mathf.Abs(vx))));
            rb.AddForceAtPosition(longitudinal*actual.x+lateral*actual.y,best.point);
            if(!front){RearTyreLimit=tyreLimit;RearDriveForce=actual.x;}
            return load>15;
        }
        void OnCollisionEnter(Collision hit)
        {
            if(rb.isKinematic||Fallen)return;
            if(transform.up.y<.12f && hit.contactCount>0)
            {
                Crash(Mathf.Max(3f,preStepLinear.magnitude*.53f),"inverted landing");
                return;
            }
            float closing=0,reported=0,preImpact=0;
            for(int i=0;i<hit.contactCount;i++)
            {
                var c=hit.GetContact(i);
                if(c.otherCollider.TryGetComponent<PiermontGround>(out _) ||
                    Street.CanClimb(c.otherCollider.bounds,Street.Height(c.point)))continue;
                // Ignore road support contacts; for a fresh side impact, the
                // normal-speed magnitude is invariant to Unity's collider
                // ordering. CCD may already have resolved the velocity by the
                // callback, so preserve the actual previous physics-step velocity.
                if(Mathf.Abs(c.normal.y)>=.72f)continue;
                var other=c.otherCollider.attachedRigidbody;
                Vector3 otherVelocity=other?other.GetPointVelocity(c.point):Vector3.zero;
                Vector3 approach=preStepLinear+Vector3.Cross(preStepAngular,c.point-rb.worldCenterOfMass)-otherVelocity;
                if(StreetDamage.Bike(c.otherCollider,c.point,c.normal,approach))continue;
                reported=Mathf.Max(reported,Mathf.Abs(Vector3.Dot(hit.relativeVelocity,c.normal)));
                preImpact=Mathf.Max(preImpact,Mathf.Abs(Vector3.Dot(approach,c.normal)));
            }
            closing=Mathf.Max(reported,preImpact);
            if(closing<=.2f)return;
            LastImpactObject=hit.gameObject.name;LastImpactNormalSpeed=closing;
            if(Probe.Active)Debug.Log($"ABQ DUCATI CONTACT object={LastImpactObject} normalSpeed={closing:F2} callback={reported:F2} preStep={preImpact:F2} position={transform.position}");
            if(collisionCooldown<=0){collisionCooldown=.2f;audio.Impact(closing,1);}
            // Audio debounce must not suppress a genuine high-energy compound hit.
            if(closing>7f)Crash(closing,"impact:"+LastImpactObject);
        }
        void Crash(float closing,string reason)
        {
            if(Fallen)return;
            if(Probe.Active)Debug.Log($"ABQ DUCATI CRASH reason={reason} closing={closing:F2} speed={Speed:F2} planar={PlanarSpeed:F2} roll={Lean:F2} tilt={Vector3.Angle(transform.up,Vector3.up):F2} front={FrontGround} rear={RearGround} position={transform.position}");
            ResetTurbo();burnout.Reset();
            Fallen=true;Mounted=Autonomous=false;Running=false;crank=0;Gear=0;controls=default;
            CrashVelocity=reason.StartsWith("impact:")?Vector3.Lerp(rb.linearVelocity,preStepLinear,.65f):rb.linearVelocity;CrashClosing=closing;rb.mass=normalMass;rb.centerOfMass=new(0,.52f,-.027f);
            rb.inertiaTensor=new(52,47,18);audio.StopEngine();StandDown=false;
        }
        internal float TakeCrash(out Vector3 velocity)
        {
            velocity=CrashVelocity;float c=CrashClosing;CrashClosing=0;return c;
        }
        Pose droppedPose,recoveredPose;
        internal bool BeginRecovery()
        {
            if(!Fallen || rb.linearVelocity.sqrMagnitude>1.4f || rb.angularVelocity.sqrMagnitude>1.2f || fallAge<.8f)return false;
            var point=rb.position;
            if(!Physics.Raycast(point+Vector3.up*1.35f,Vector3.down,out var ground,2.4f,1,QueryTriggerInteraction.Ignore)
                || ground.normal.y<.65f)return false;
            point.y=ground.point.y+.015f;
            droppedPose=new Pose(rb.position,rb.rotation);
            recoveredPose=new Pose(point,Quaternion.LookRotation(FlatForward));
            rb.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;
            rb.isKinematic=true;transferring=true;
            return true;
        }

        internal void RecoverPose(float phase)
        {
            float t=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.25f,.91f,phase));
            var rotation=Quaternion.Slerp(droppedPose.rotation,recoveredPose.rotation,t);
            // Roll the chassis about the line of the tyres as the rider stands.
            var p=Vector3.Lerp(droppedPose.position,recoveredPose.position,t);
            p.y+=Mathf.Sin(t*Mathf.PI)*.052f;
            transform.SetPositionAndRotation(p,rotation);
            if(phase<1)return;
            Park(recoveredPose.position,recoveredPose.rotation.eulerAngles.y);
            SetTransferParkBlend(0);
        }
        void LateUpdate()
        {
            if(!paused)RefreshVisual(Time.deltaTime);
        }
        internal void RefreshVisual(float dt)
        {
            if(steering)steering.localRotation=steeringRest*Quaternion.AngleAxis(steerAngle,steeringAxisLocal);
            if(frontTravel){frontVisual=Mathf.Lerp(frontVisual,FrontSuspension,1-Mathf.Exp(-dt*22));frontTravel.localPosition=travelRest+travelAxisLocal*(frontVisual/Rake.y);}
            if(frontWheel)frontWheel.localRotation=frontRest*Quaternion.AngleAxis(frontSpin,frontSpinLocal);
            if(rearSwing){rearVisual=Mathf.Lerp(rearVisual,RearSuspension,1-Mathf.Exp(-dt*22));                float angle=rearArmRadius>.001f?(Mathf.Asin(Mathf.Clamp((rearArmRestY+rearVisual)/rearArmRadius,-1f,1f))-rearArmPhase)*Mathf.Rad2Deg:0;
                rearSwing.localRotation=rearSwingRest*Quaternion.AngleAxis(angle,swingAxisLocal);}
            if(rearWheel)rearWheel.localRotation=rearRest*Quaternion.AngleAxis(rearSpin,rearSpinLocal);
            if(shockStretch&&shockLower)
            {
                var lower=shockPivot.InverseTransformPoint(shockLower.position);
                shockStretch.localRotation=Quaternion.FromToRotation(Vector3.up,lower.normalized);
                shockStretch.localScale=new Vector3(1,lower.magnitude/shockRestLength,1);
            }
            if(!transferring)standProgress=Mathf.MoveTowards(standProgress,StandDown?1:0,dt*2.7f);
            if(stand)stand.localRotation=standRest*Quaternion.AngleAxis(-StandDeploy*standProgress,standAxisLocal);
            if(throttleGrip)throttleGrip.localRotation=gripRest*Quaternion.AngleAxis(-32*throttle,Vector3.right);
            if(leverL)leverL.localRotation=leverLRest*Quaternion.AngleAxis(-12*(1-clutchCoupling),Vector3.up);
            if(leverR)leverR.localRotation=leverRRest*Quaternion.AngleAxis(12*frontBrake,Vector3.up);
            if(brakePedal)brakePedal.localRotation=brakeRest*Quaternion.AngleAxis(8*rearBrake,Vector3.right);
            if(gearPedal)gearPedal.localRotation=gearRest*Quaternion.AngleAxis(shiftTimer*34,Vector3.right);
            bool illuminated=Running||Cranking;
            blink=Mathf.Repeat(blink+dt,1);
            lowBeam.enabled=illuminated;highBeam.enabled=illuminated&&high;
            rearLamp.enabled=illuminated;rearLamp.intensity=frontBrake>.1f||rearBrake>.1f?32:13;
            foreach(var slot in lampSlots)
            {
                if(!slot.renderer)continue;
                float gain=slot.kind switch
                {
                    1=>illuminated?4:0,2=>illuminated&&high?6:0,
                    3=>illuminated?(frontBrake>.1f||rearBrake>.1f?6:1.2f):0,
                    4=>illuminated&&LeftSignal&&blink<.5f?4:0,5=>illuminated&&RightSignal&&blink<.5f?4:0,
                    6=>illuminated?2f:0,7=>illuminated&&Gear==0?1.5f:0,8=>illuminated&&high?2f:0,
                    9=>illuminated&&LeftSignal&&blink<.5f?1.3f:0,10=>illuminated&&RightSignal&&blink<.5f?1.3f:0,
                    11=>Running&&Rpm>=10000&&(Rpm<10800||blink<.5f)?2f:0,
                    12=>Running&&Rpm>=10400&&(Rpm<10800||blink<.5f)?2f:0,
                    13=>Running&&Rpm>=10785&&blink<.5f?2f:0,14=>illuminated&&FuelLitres<=5?1.5f:0,
                    15=>Cranking?1.5f:0,_=>0
                };
                slot.renderer.GetPropertyBlock(block,slot.slot);block.SetColor("_EmissiveColor",slot.color*gain);slot.renderer.SetPropertyBlock(block,slot.slot);
            }
            int mph=illuminated?Mathf.RoundToInt(Mathf.Abs(Speed)*2.2369363f):-1;
            int bars=illuminated?Mathf.RoundToInt(Rpm/1000f):-1;
            if(mph!=displayedSpeed||bars!=displayedTach)
            {
                displayedSpeed=mph;displayedTach=bars;
                foreach(var seg in dashSegments)
                {
                    if(!seg.renderer)continue;
                    int div=seg.position switch{0=>1000,1=>100,2=>10,_=>1};
                    bool on=seg.position==4?bars>=0&&seg.segment<=bars:mph>=0&&(SevenSegment[(mph/div)%10]&(1<<seg.segment))!=0;
                    seg.renderer.GetPropertyBlock(block);
                    block.SetColor("_BaseColor",on?new Color(.15f,.17f,.08f):new Color(.61f,.62f,.34f));seg.renderer.SetPropertyBlock(block);
                }
            }
            float skidMark=!Fallen && RearGround && rearPatch.material==RoadCompound.Pavement?
                rearBrake*Mathf.InverseLerp(2,9,PlanarSpeed)*Mathf.Lerp(.30f,.93f,slide):0;
            if((burnout.Active||skidMark>.05f)&&burnoutFx==null)burnoutFx=new DucatiBurnoutFx();
            if(burnoutFx!=null)
            {
                float mark=burnout.Active?Mathf.InverseLerp(.08f,.50f,burnout.Heat)*.96f:0f;
                burnoutFx.Update(burnoutRearContact,FlatForward,burnout.Smoke,Mathf.Max(mark,skidMark),
                    RearGround && (burnout.Active||skidMark>.05f),dt);
            }
            if(TurboInstalled&&Running)turboAudio?.Drive(turbo.Boost,turbo.Whistle,turbo.RotorSpeed,dt,controls.Throttle);
            else if(turboAudio!=null)turboAudio.Stop();
            audio?.Horn(Running&&controls.Horn);
            audio?.Drive(Rpm,throttle,Speed,Skid,Running,dt,Gear,clutchCoupling,!FrontGround&&!RearGround,rearPatch.material==RoadCompound.Sand?2:rearPatch.material==RoadCompound.Pavement?0:1,Mathf.Max(frontBrake,rearBrake),limiter,burnout.Active||burnout.Launch>0?burnout.RearSpeed:0);
        }
        void OnDestroy(){burnoutFx?.Dispose();turboAudio?.Dispose();audio?.Dispose();}
    }
}

