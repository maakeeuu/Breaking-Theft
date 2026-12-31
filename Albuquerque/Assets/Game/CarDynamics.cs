using UnityEngine;

namespace ABQ
{
    internal sealed partial class Car : ICrashBody
    {
        internal const float ForwardLimit=50f; // m/s; the HUD converts to km/h.
        internal const float ElCaminoLimit=250f/3.6f;
        const float UnattendedRollingDrag=.42f, UnattendedAeroDrag=.0015f;
        internal float MaximumSpeed=>SpeedLimit(IsJesse,EngineLevel);
        // Normal contact speed, not road speed. Hard reverse impacts can qualify too.
        internal const float BreakawayClosing=6.5f;
        const float Wheelbase=2.75f;
        const float HalfTrack=.794f;
        internal const float EjectClosing=12f, WalkOffLimit=1.65f;
        float crashClosing; Vector3 crashVelocity; bool unattended;
        float speed,gas,brake;
        CarTraction tyres;
        GroundRide ride;
        float steer=>tyres.Steer;
        float wheelAngle=>tyres.WheelAngle;
        float turnRate=>tyres.Yaw;
        float slip=>tyres.Slip;
        Vector3 LocalVelocity=>Airborne?Quaternion.Inverse(model.Root.rotation)*airVelocity:tyres.Velocity;
        internal float FrontSkid=>tyres.FrontSkid;
        internal float RearSkid=>tyres.RearSkid;
        void ResetSkid()
        {
            tyres=default;
            ride.Lift();
        }
        float tilt,lean,bounce,tiltRate,leanRate,bounceRate;
        // Ground speed is measured along the slope. In flight the horizontal
        // and vertical velocities evolve independently until tire contact.
        const float Gravity=9.81f;
        float verticalSpeed,airPitch,airRoll,airYaw,lipPitchRate,lipBankRate;
        Vector3 airVelocity;
        LaunchRamp.Edge edge;
        internal bool Airborne {get; private set;}
        internal float LandingSpeed {get; private set;}
        float spinUp,shiftWait,directionWait,contactTime,groundCooldown;
        Vector3 lastGroundStrike;
        ContactHistory contacts;
        internal float Condition {get; private set;}=1;
        internal int DentedParts=>model.DentedParts;
        internal int PunctureMask=>model.Tires.Mask;
        internal float TireDeflation(int wheel)=>model.Tires.Loss(wheel);
        internal float AlignmentPull {get;private set;}
        internal bool HoodLeaking=>hoodSteam!=null && hoodSteam.HoodActive;
        CarExhaustVfx hoodSteam;
        internal int DetachedParts=>model.DetachedParts;
        internal string LastDetachedPart=>model.LastDetachedPart;
        internal Rigidbody LatestDebris=>model.LatestDebris;
        internal float EnginePull=>Mathf.Lerp(.48f,1f,Condition)*AccelerationFactor(EngineLevel);
        internal float SteeringTravel=>Mathf.Lerp(.80f,1f,Condition);
        internal float BrakePower=>TuneFactor(BrakeLevel);
        internal float SuspensionStiffness=>TuneFactor(SuspensionLevel);
        int direction=1,gear=1;
        static readonly float[] Ratios={0,2.92f,1.57f,1,.71f};
        static readonly string[] DriveLabels={"P","D1","D2","D3","D4"};

        internal Vector3 Position=>model.Root.position;
        internal float Heading=>Mathf.Atan2(model.Root.forward.x,model.Root.forward.z)*Mathf.Rad2Deg;
        internal VehicleMass RoadMass=>VehicleMass.ForCar(IsJesse);
        internal float Speed=>Slide.Active?Vector3.Dot(Slide.V,Root.forward):speed;
        internal float PedalForProbe=>gas-brake;
        internal bool Running {get; private set;}
        internal bool Cranking=>spinUp>0;
        internal float Rpm {get; private set;}
        internal bool Handbrake {get; private set;}
        internal string Gear=>!Running?(Mathf.Abs(speed)>.08f?"N":"P"):direction<0?"R":DriveLabels[gear];

        ScrapeTrail scrapeTrail;
        float ICrashBody.Mass=>RoadMass.Kg;
        ref ContactHistory ICrashBody.Contacts=>ref contacts;
        Vector3 ICrashBody.VelocityAt(Vector3 point)=>rolledOver?Vector3.zero:Airborne?
            FlightVelocity+Vector3.Cross(spin,point-Position-Root.up*MassHeight):
            RoadVelocity+Vector3.Cross(Vector3.up*RoadYaw,point-Position);

        Vector3 Impact(Vector3 from,Quaternion rotation,Vector3 to,Quaternion next,
            Vector3 point,Vector3 normal,float h,Transform target,out Car other)
        {
            var body=walk.CrashTarget(target,out other);
            return CrashContact.Sweep(this,body,from,rotation,to,next,point,normal,h);
        }

        void ICrashBody.Strike(in CrashContact hit)=>ApplyContact(hit,false);

        internal static bool ThroughWindshield(Vector3 localPoint,Vector3 inward,float closing,float forwardSpeed)
            =>localPoint.z>.25f && inward.z<-.55f && closing*-inward.z>=EjectClosing &&
              forwardSpeed>=EjectClosing*.75f;

        void ApplyContact(in CrashContact hit,bool ground)
        {
            var local=Root.InverseTransformPoint(hit.Point);
            var axis=Root.InverseTransformDirection(hit.Inward);
            float strength=hit.Strength;
            var carry=Airborne?FlightVelocity:RoadVelocity;
            if(hit.Primary && (hit.Rub || hit.Scrape>hit.Closing*1.25f))audio.Scrape(hit.Scrape);
            bool stamp=true;
            if(hit.Rub)
            {
                if(!scrapeTrail.Accept(local,Time.time,out stamp))return;
            }
            else
            {
                if(hit.Primary)
                {
                    if(ground)
                    {
                        if(groundCooldown>0 && (local-lastGroundStrike).sqrMagnitude<1.44f)return;
                        lastGroundStrike=local;
                        groundCooldown=.42f;
                    }
                    if(!ground)audio.Impact(hit.Dose);
                    if(!ground && !Slide.Active && (Seated || ExitingAtSpeed) &&
                        ThroughWindshield(local,axis,hit.Closing,Vector3.Dot(carry,Root.forward)))
                    {
                        crashClosing=hit.Closing;
                        crashVelocity=carry;
                    }
                }
                Condition=Mathf.Max(0,Condition-.32f*strength);
                if(hit.Dose>=13.5f && Condition<=.78f && local.z>1 && axis.z<-.55f)
                {
                    float side=local.x<-.04f?-1f:1f;
                    float pull=Mathf.Lerp(.012f,.026f,Mathf.InverseLerp(13.5f,24,hit.Dose));
                    if(pull>=Mathf.Abs(AlignmentPull))AlignmentPull=side*pull;
                    hoodSteam??=new CarExhaustVfx(model.Body,walk.view.transform,model.ExhaustOutlets,model.HoodOutlets,DisplayName);
                    hoodSteam.Leak(side,strength);
                }
            }

            if(Seated)driveCamera.Hit(axis,hit.Dose,hit.Scrape);
            if(hit.Primary && (hit.Scrape>2 || hit.Dose>5))
                (crashDebris??=new CrashDebris(walk.view.transform)).Emit(hit.Point,-hit.Inward,carry,hit.Dose,hit.Scrape);
            if(!stamp)return;

            local.x=Mathf.Clamp(local.x,IsJesse?-HalfWidth:-.94f,IsJesse?HalfWidth:.94f);
            local.y=Mathf.Clamp(local.y,IsJesse?.25f:.36f,IsJesse?1.46f:1.67f);
            local.z=Mathf.Clamp(local.z,IsJesse?-HalfLength:-2.27f,IsJesse?HalfLength:2.27f);
            model.Dent(Root.TransformPoint(local),hit.Inward,strength,CrashProfile.RubDirection(hit.Relative,hit.Inward),hit.Rub);
            if(!hit.Rub)
            {
                var fragments=Vector3.ProjectOnPlane(carry,hit.Inward)*.72f;
                model.Windows.Crash(hit.Point,hit.Inward,fragments,hit.Dose);
            }
            // Keep the actual, unclamped contact for the breakaway fittings.
            model.TryDetachPart(hit.Point,hit.Inward,hit.Relative);
        }

        internal void StopAfterVehicleContact()
        {
            if(Airborne)return;
            if(Mathf.Abs(speed)>.001f)tiltRate+=Mathf.Clamp(speed*3,-36,36);
            contactTime=.18f;speed=gas=0;tyres.ClearMotion();
            if(!Occupied && unattended){unattended=false;Power(false);}
        }

        void Power(bool on)
        {
            if(on)
            {
                if(OnSide || Running || Cranking || !Seated || (IsJesse?!jesseIgnition:!walk.Keys.InIgnition))return;
                if(OutOfFuel){Tell("Бак пуст");return;}
                spinUp=1.05f; // Existing 0.98-second starter cue; torque follows the catch.
                audio.StartEngine();
            }
            else
            {
                if(!Running && !Cranking)return;
                spinUp=0;
                Running=false;
                audio.CancelStart();
            }
            gas=brake=shiftWait=directionWait=0;
            direction=gear=1;
        }

        // Integrate in short steps so counter-steering, wheel grip and damping
        // stay consistent even if HDRP drops a frame.
        void Dynamics(Vector2 input,bool hand,float dt,float pitchCommand=0,float service=0)
        {
            LandingSpeed=0;
            if(Slide.Active)return;
            var startPosition=Position;
            Handbrake=hand;
            int steps=Mathf.CeilToInt(dt*120);
            // A narrow raised kerb needs a sample even at highway speed.
            steps=Mathf.Max(steps,Mathf.CeilToInt(dt*(Airborne?airVelocity.magnitude:Mathf.Abs(speed))/.25f));
            if(steps>0)
            {
                // All substeps in this frame use the same h and handbrake state.
                float h=dt/steps;
                float rpmBlend=1-Mathf.Exp(-11*h);
                for(int i=0;i<steps;i++)
                {
                    Integrate(input,h,i==steps-1,rpmBlend,pitchCommand,service);
                    // An ejection transfers the driver to the physics rig at the
                    // first qualifying contact. A long render frame must not let
                    // the stopped car accelerate again before that transfer.
                    if(crashClosing>0 || Slide.Active)break;
                }
            }
            model.Axles(steer,wheelAngle,freeBody?freeWheelSpeed:tyres.Velocity.z,freeBody?0:turnRate,
                Rpm,dt,Handbrake && !Airborne,Airborne?0:tyres.WheelSpin,Speed);
            model.ExposeFloor();
            if(!Airborne)model.Grime.Travel(startPosition,model);
        }

        // The recorded starter follows scaled game time, not the capped drive substeps.
        void AdvanceIgnition(float elapsed)
        {
            if(!Cranking)return;
            spinUp=Mathf.Max(0,spinUp-elapsed);
            if(spinUp==0)Running=true;
        }

        void Integrate(Vector2 input,float h,bool finalStep,float rpmBlend,float pitchCommand,float service)
        {
            float coastBrake=!Running && OutOfFuel && speed*input.y<0?Mathf.Abs(input.y):0;
            if(!Running)input.y=0; // No drive or reverse selection without the key or during crank.
            shiftWait=Mathf.Max(0,shiftWait-h);
            contactTime=Mathf.Max(0,contactTime-h);
            if(groundCooldown>0)groundCooldown=Mathf.Max(0,groundCooldown-h);
            if(rolledOver)
            {
                RockFromRest(input.x,h);
                return;
            }
            if(Airborne)
            {
                Fly(input,h,finalStep,rpmBlend,pitchCommand);
                return;
            }
            bool reversing=input.y*direction<0;
            // Deliberate dwell at zero between braking and opposite drive.
            if(reversing && speed==0 && !Handbrake && spinUp<=0)
            {
                if((directionWait+=h)>.30f)
                {
                    direction=-direction;
                    directionWait=0;
                    gear=1;
                    reversing=false;
                }
            }
            else directionWait=0;
            float pedal=Running && spinUp<=0 && !Handbrake && !reversing?Mathf.Abs(input.y):0;
            gas=Mathf.MoveTowards(gas,pedal,h*(pedal>gas?3.2f:8));
            brake=Mathf.MoveTowards(brake,Mathf.Max(service,reversing?Mathf.Abs(input.y):coastBrake),h*7.5f);
            float before=speed;
            float v=Mathf.Abs(speed);
            var rotation=model.Root.rotation;
            bool onRamp=Street.RampSurface(Position,out float deck,out var grade);
            float slope=onRamp?Vector3.Dot(grade,rotation*Vector3.forward):0;
            float cosine=1/Mathf.Sqrt(1+slope*slope);
            MotorForces(IsJesse,v,direction,EngineLevel,Condition,out float drive,out float resist);
            if(unattended)resist+=UnattendedRollingDrag+UnattendedAeroDrag*v*v;
            if(model.Tires.Total>0)resist+=.19f*model.Tires.Total;
            // Cornering scrubs energy. A slide loses more than a clean line.
            resist+=Mathf.Min(2.6f,Mathf.Abs(turnRate*speed)*.038f+Mathf.Abs(slip)*.24f);
            if(onRamp && speed!=0)
            {
                // Hold at rest, including after releasing the accelerator on the ramp.
                float uphill=Gravity*slope*cosine;
                if(uphill*speed>0)speed=Mathf.MoveTowards(speed,0,h*Mathf.Abs(uphill));
                else speed-=uphill*h;
            }
            float clutch=1-.57f*Mathf.Sin(Mathf.PI*shiftWait/.24f);
            float thrust=Running && !reversing && !Handbrake && contactTime<=0?gas*drive*clutch:0;
            if(direction<0)thrust=-Mathf.Min(thrust,Mathf.Max(0,speed+7.8f)/h);
            if(Running && !unattended && !Handbrake)
                resist+=(1-gas)*(1-brake)*clutch*Mathf.InverseLerp(2,15,v)*(.10f+.13f*Ratios[gear]);
            tyres.SetContact(onRamp?TyrePatch.Paved:ride.Footprint(Position,rotation,model.Wheelbase,model.HalfTrack,
                RoadMass,tyres.FrontShift,tyres.LateralLoad,h));
            speed=tyres.ApplyForces(RoadMass,speed,thrust,Mathf.Max(brake,Handbrake?.70f:0),
                BrakePower,resist,model.Wheelbase,model.Tires.Total,h);
            speed=Mathf.Min(MaximumSpeed,speed);
            if(!Running && !unattended && !OutOfFuel)speed=0;

            tyres.Step(input.x,speed,gas,brake,Handbrake,unattended,IsJesse,model.Wheelbase,
                SteeringTravel,AlignmentPull+model.Tires.Pull,model.Tires.Total,h,handling:HandlingFactor);
            var next=rotation*Quaternion.AngleAxis(turnRate*h*Mathf.Rad2Deg,Vector3.up);
            var velocity=tyres.Velocity;
            velocity.z*=cosine;
            // Slip is already expressed in the new wheel frame.
            var travel=next*velocity*h;
            var point=Position+travel;
            if(onRamp)point.y=deck+Vector3.Dot(grade,point-Position);
            if(speed!=0 && street.BlocksCar(model.Hulls,model.Wheelbase,model.HalfTrack,Position,rotation,point,next,out var hitPoint,out var hitNormal,out var hitVehicle,mover:this))
            {
                var contact=Impact(Position,rotation,point,next,hitPoint,hitNormal,h,hitVehicle,out var other);
                if((other==null || !other.FreeContact) && Trip(Position,rotation,travel/h,hitNormal,contact))
                {other?.StopAfterVehicleContact();return;}
                if(!hitVehicle && !onRamp && ChassisSlide.GuideAlongWall(street,model.Hulls,model.Wheelbase,
                    model.HalfTrack,0,Position,rotation,ref point,next,hitNormal,speed,h,ref tyres,out var guided))
                {
                    speed=guided;
                    travel=point-Position;
                }
                else
                {
                    if(!walk.RoadImpact(Root,hitVehicle,hitPoint,hitNormal,travel/h))
                    {
                        other?.StopAfterVehicleContact();
                        if(!hitVehicle)Slide.Scrape(travel/h,hitNormal,turnRate,hitPoint-Position,RoadMass);
                    }
                    contactTime=.18f;
                    speed=gas=0;
                    tyres.ClearMotion();
                    float lost=before-Vector3.Dot(Slide.V,rotation*Vector3.forward);
                    tiltRate+=Mathf.Clamp(lost*3,-36,36);
                    leanRate+=Mathf.Clamp(Vector3.Dot(Slide.V-travel/h,rotation*Vector3.right)*3,-32,32);
                    point=Position;
                    next=rotation;
                }
            }
            float accel=Mathf.Clamp((Speed-before)/h,-10,10);
            // Follow the deck tangent past the lip. Sampling the unsupported
            // front wheels against the road here would pitch the car straight down.
            if(onRamp && !Street.IsRamp(point) && point.y>Street.Height(point)+.20f)
            {
                float sag=LaunchRamp.Overhang(Position,rotation,model.Wheelbase*.5f,speed);
                edge=new LaunchRamp.Edge(point,grade,sag,Mathf.Abs((rotation*Vector3.forward).x)*model.Wheelbase*.5f);
                point.y-=sag;
                Airborne=true;
                ride.Lift();
                tyres.Lift();
                airVelocity=travel/h;
                verticalSpeed=Vector3.Dot(grade,airVelocity);
                airYaw=turnRate;
                speed*=cosine;
                lipRoll=DepartureRoll(point,next);
                lipPitchRate=lipBankRate=0;
                model.Root.SetPositionAndRotation(point,next);
                if(finalStep)PublishSuspension();
            }
            else Suspend(point,next,accel,tyres.LateralLoad,h,finalStep||crashClosing>0);
            // Engine load follows the driven wheels, not the sideways travel.
            float rollingSpeed=Mathf.Abs(tyres.Velocity.z+tyres.WheelSpin);
            float rpm=rollingSpeed*83.5f*(direction<0?2.38f:Ratios[gear]);
            if(shiftWait<=0 && direction>0)
            {
                int old=gear;
                if(rpm>Mathf.Lerp(2650,4900,gas) && gear<4)gear++;
                else if(gear>1 && rpm<Mathf.Lerp(1150,2010,gas))gear--;
                if(old!=gear)shiftWait=.24f;
            }
            float idle=spinUp>0?1200:760+gas*840;
            Rpm=Mathf.Lerp(Rpm,Running?Mathf.Clamp(rpm,idle,5800):0,rpmBlend);
        }

        // The airborne car carries its launch velocity, including any drift.
        // Throttle can spin the unloaded engine but cannot bend the trajectory.
        void Fly(Vector2 input,float h,bool finalStep,float rpmBlend,float pitchCommand)
        {
            gas=Mathf.MoveTowards(gas,Running?Mathf.Max(0,input.y*direction):0,6*h);
            brake=Mathf.MoveTowards(brake,Mathf.Max(0,-input.y*direction),7.5f*h);
            float freeRev=Running?760+gas*4910:0;
            Rpm=Mathf.Lerp(Rpm,freeRev,freeRev>Rpm?rpmBlend:1-Mathf.Exp(-2.2f*h));
            if(freeBody){StepBody(h,input.x,pitchCommand);return;}
            var rotation=Root.rotation;
            var next=rotation*Quaternion.AngleAxis(airYaw*h*Mathf.Rad2Deg,Vector3.up);
            var point=Position+airVelocity*h;
            point.y+=(verticalSpeed-.5f*Gravity*h)*h;
            verticalSpeed-=Gravity*h;
            bool supported=edge.Support(ref point,ref airVelocity,ref verticalSpeed,next,
                HalfLength,HalfWidth,h,Gravity,out var plane);
            if(street.BlocksCar(model.Hulls,model.Wheelbase,model.HalfTrack,Position,rotation,point,next,
                out var hit,out var normal,out var vehicle,mover:this))
            {
                var contact=Impact(Position,rotation,point,next,hit,normal,h,vehicle,out var other);
                other?.StopAfterVehicleContact();
                if(!Trip(Position,rotation,FlightVelocity,normal,contact))
                {
                    LeaveEdge(Position,rotation,ChassisSlide.AlongSurface(FlightVelocity,normal));
                }
                return;
            }
            if(supported)
            {
                float pitch=airPitch,bank=airRoll;
                FollowPlane(next,plane);
                // Carry the actual pivot rate off the last support. A slow
                // tip and a clean, fast jump can have the same deck angle.
                lipPitchRate=Mathf.Clamp(Mathf.DeltaAngle(pitch,airPitch)*Mathf.Deg2Rad/h,-1.7f,1.7f);
                lipBankRate=Mathf.Clamp(Mathf.DeltaAngle(bank,airRoll)*Mathf.Deg2Rad/h,-1.7f,1.7f);
                Root.SetPositionAndRotation(point,next);
                if(finalStep)PublishSuspension();
                return;
            }
            // Once the last axle clears the lip, rotation follows inertia.
            LeaveEdge(point,next,FlightVelocity);
        }

        void LeaveEdge(Vector3 point,Quaternion heading,Vector3 carry)
        {
            StartFlight(point,heading,carry,lipPitchRate+tiltRate*Mathf.Deg2Rad,
                lipRoll+lipBankRate+leanRate*Mathf.Deg2Rad);
        }

        void PublishSuspension()
        {
            model.SetSprungPose(bounce,airPitch+tilt,airRoll+lean);
            if(ride.Supported)model.SetHubOffsets(ride.Offsets);
            else model.SetAxlePlane(airPitch,airRoll,0);
        }

        void FollowPlane(Quaternion rot,Vector3 grade)
        {
            airPitch=-Mathf.Atan(Vector3.Dot(rot*Vector3.forward,grade))*Mathf.Rad2Deg;
            airRoll=Mathf.Atan(Vector3.Dot(rot*Vector3.right,grade))*Mathf.Rad2Deg;
        }

        void Suspend(Vector3 centre,Quaternion rot,float acceleration,float side,float h,bool finalStep)
        {
            float wheelbase=IsJesse?model.Wheelbase:Wheelbase;
            float halfTrack=IsJesse?model.HalfTrack:HalfTrack;
            float pitch=0,roll=0,heave=0,roadRate=0;
            if(Street.RampSurface(centre,out float deck,out var grade))
            {
                ride.Lift();
                float sag=LaunchRamp.Overhang(centre,rot,wheelbase*.5f,speed);
                centre.y=deck-sag;
                if(sag>0)grade.x-=sag/Mathf.Abs((rot*Vector3.forward).x*wheelbase*.5f);
                FollowPlane(rot,grade);
            }
            else
            {
                airPitch=airRoll=0;
                var suspension=ride.Sample(centre,rot,wheelbase,halfTrack,model.WheelRadius,
                    Position.y+bounce,tilt,lean,h,SuspensionStiffness);
                // Let the actual sprung mass leave a step. The four tyres must
                // all be beyond suspension droop, not merely unloaded in a turn.
                if(suspension.Unsupported && !Slide.Active && Mathf.Abs(speed)>.5f)
                {
                    centre.y=Position.y+bounce;
                    airYaw=turnRate;
                    var carry=rot*tyres.Velocity+Vector3.up*bounceRate;
                    StartFlight(centre,rot,carry,tiltRate*Mathf.Deg2Rad,leanRate*Mathf.Deg2Rad);
                    return;
                }
                centre.y=suspension.Height;
                roadRate=suspension.Rise/h;
                bounce+=Position.y+suspension.Rise-centre.y;
                pitch=suspension.Pitch;roll=suspension.Roll;heave=suspension.Heave;
            }
            // Positive lateral acceleration loads the outside (left in a right turn).
            var mass=RoadMass;
            float stiffness=SuspensionStiffness;
            pitch-=acceleration*mass.PitchPerG/(Gravity*stiffness);
            roll+=Mathf.Clamp(side*mass.RollPerG/(Gravity*stiffness),-6,6);
            mass.Spring(ref tilt,ref tiltRate,pitch,stiffness,h);
            mass.Spring(ref lean,ref leanRate,roll,stiffness*.88f,h);
            // Damp motion relative to the moving support. Store world velocity
            // between steps so a crest or takeoff retains the body's momentum.
            bounceRate-=roadRate;
            mass.Spring(ref bounce,ref bounceRate,heave,stiffness*1.22f,h);
            if(bounce<-.095f){bounce=-.095f;bounceRate=Mathf.Max(0,bounceRate);}
            if(bounce>.11f){bounce=.11f;bounceRate=Mathf.Min(0,bounceRate);}
            bounceRate+=roadRate;
            model.Root.SetPositionAndRotation(centre,rot);
            // Later substeps read the root, but only the final sprung body pose is rendered.
            if(finalStep)PublishSuspension();
        }
    }
}




