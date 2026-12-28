using UnityEngine;

namespace ABQ
{
    internal sealed partial class Car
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
        float steer=>tyres.Steer;
        float wheelAngle=>tyres.WheelAngle;
        float turnRate=>tyres.Yaw;
        float slip=>tyres.Slip;
        Vector3 LocalVelocity=>Airborne?Quaternion.Inverse(model.Root.rotation)*airVelocity:tyres.Velocity;
        internal float FrontSkid=>tyres.FrontSkid;
        internal float RearSkid=>tyres.RearSkid;
        float skid=>Mathf.Max(FrontSkid,RearSkid);
        void ResetSkid()=>tyres=default;
        float tilt,lean,bounce,tiltRate,leanRate,bounceRate;
        // Ground speed is measured along the slope. In flight the horizontal
        // and vertical velocities evolve independently until tire contact.
        const float Gravity=9.81f;
        float verticalSpeed,airPitch,airRoll,airYaw;
        Vector3 airVelocity;
        LaunchRamp.Edge edge;
        internal bool Airborne {get; private set;}
        internal float LandingSpeed {get; private set;}
        float spinUp,shiftWait,directionWait,contactTime,impactCooldown;
        float pairCooldown;
        // A fresh car is identical to the original. Condition is kept for the
        // lifetime of this scene, across changes of driver/seat, not saved to disk.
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

        Vector3 VelocityAt(Vector3 point)=>(Airborne?airVelocity:RoadVelocity)+
            Vector3.Cross(Vector3.up*RoadYaw,point-Position);

        Car OtherVehicle(Transform root)
        {
            if(!root || walk.Vehicles==null)return null;
            foreach(var vehicle in walk.Vehicles)if(vehicle!=this && vehicle.Root==root)return vehicle;
            return null;
        }

        Vector3 Impact(Vector3 from,Quaternion rotation,Vector3 to,Quaternion next,
                    Vector3 point,Vector3 normal,float h,Car other=null)
        {
            // Zero normal is a play-area limit, not a physical object. Ordinary
            // wheel suspension, braking and supported curb transitions never enter here.
            if(impactCooldown>0 || normal.sqrMagnitude<.25f || Mathf.Abs(normal.y)>.68f || h<=0)return Vector3.zero;
            normal.Normalize();
            // The contacted hull point, not the car's total speed: a glancing pass
            // or slow parking bump must not take the same toll as a head-on crash.
            var toLocal=Quaternion.Inverse(next);
            Vector3 local=toLocal*(point-to);
            Vector3 previousPoint=from+rotation*local;
            Vector3 motion=point-previousPoint;
            Vector3 relativeVelocity=other==null?motion/h:motion/h-other.VelocityAt(point);
            float closing=other==null?-Vector3.Dot(motion,normal)/h:-Vector3.Dot(relativeVelocity,normal);
            if(closing<=2.4f)return Vector3.zero;
            if(other!=null)
            {
                // One accepted contact per pair, even when both kinematic
                // vehicles move in the same frame and test their hulls in turn.
                if(pairCooldown>0 || other.pairCooldown>0)return Vector3.zero;
                pairCooldown=other.pairCooldown=.42f;
                other.ReceiveVehicleContact(point,-normal,-relativeVelocity,closing);
            }
            if((Seated || ExitingAtSpeed) && closing>=EjectClosing)
            {
                crashClosing=closing;
                crashVelocity=rotation*LocalVelocity;
            }
            float strength=Mathf.InverseLerp(2.4f,17f,closing);
            impactCooldown=.42f;
            audio.Impact(closing);
            Condition=Mathf.Max(0,Condition-.32f*strength);
            // Only a genuinely severe front contact; an already worn car does
            // not develop a new alignment fault from a scratch or rear impact.
            if(closing>=13.5f && Condition<=.78f && local.z>1.0f && (toLocal*normal).z<-.55f)
            {
                float side=local.x<-.04f?-1f:1f;
                float magnitude=Mathf.Lerp(.012f,.026f,Mathf.InverseLerp(13.5f,24f,closing));
                if(magnitude>=Mathf.Abs(AlignmentPull))AlignmentPull=side*magnitude;
                hoodSteam??=new CarExhaustVfx(model.Body,walk.view.transform,model.ExhaustOutlets,model.HoodOutlets,IsJesse?"El Camino":"Mesa");
                hoodSteam.Leak(side,strength);
            }
            // Show the mark on the old pose (the blocked trial pose was not accepted).
            if(IsJesse)
            {
                local.x=Mathf.Clamp(local.x,-HalfWidth,HalfWidth);
                local.y=Mathf.Clamp(local.y,.25f,1.41f);
                local.z=Mathf.Clamp(local.z,-HalfLength,HalfLength);
            }
            else
            {
                local.x=Mathf.Clamp(local.x,-.94f,.94f);
                local.y=Mathf.Clamp(local.y,.44f,1.26f);
                local.z=Mathf.Clamp(local.z,-2.27f,2.27f);
            }
            Vector3 surfaceNormal=rotation*(toLocal*normal);
            model.Dent(from+rotation*local,surfaceNormal,strength);
            // Use the physical contact, not the cosmetic dent's clamped stamp.
            // A qualifying strike still sheds nothing when no attached piece is nearby.
            if(closing>=BreakawayClosing)
                model.TryDetachPart(previousPoint,surfaceNormal,relativeVelocity);
            return relativeVelocity;
        }

        // The contacted car receives the same accepted closing-speed dose on
        // its own actual surface, not a second fake collision and not shared
        // damage state. No new ejection of a parked or unattended actor.
        internal void ReceiveVehicleContact(Vector3 point,Vector3 inward,Vector3 relativeVelocity,float closing)
        {
            float strength=Mathf.InverseLerp(2.4f,17f,closing);
            Condition=Mathf.Max(0,Condition-.32f*strength);
            var rotation=model.Root.rotation;
            var inverse=Quaternion.Inverse(rotation);
            var local=inverse*(point-Position);
            if(closing>=13.5f && Condition<=.78f && local.z>1.0f && (inverse*inward).z<-.55f)
            {
                float contactSide=local.x<-.04f?-1f:1f;
                float amount=Mathf.Lerp(.012f,.026f,Mathf.InverseLerp(13.5f,24f,closing));
                if(amount>=Mathf.Abs(AlignmentPull))AlignmentPull=contactSide*amount;
                hoodSteam??=new CarExhaustVfx(model.Body,walk.view.transform,model.ExhaustOutlets,model.HoodOutlets,IsJesse?"El Camino":"Mesa");
                hoodSteam.Leak(contactSide,strength);
            }
            local.x=Mathf.Clamp(local.x,IsJesse?-HalfWidth:-.94f,IsJesse?HalfWidth:.94f);
            local.y=Mathf.Clamp(local.y,IsJesse?.25f:.44f,IsJesse?1.41f:1.26f);
            local.z=Mathf.Clamp(local.z,IsJesse?-HalfLength:-2.27f,IsJesse?HalfLength:2.27f);
            model.Dent(Position+rotation*local,inward,strength);
            if(closing>=BreakawayClosing)model.TryDetachPart(point,inward,relativeVelocity);
        }

        internal void StopAfterVehicleContact()
        {
            if(Mathf.Abs(speed)>.001f)tiltRate+=Mathf.Clamp(speed*3,-36,36);
            contactTime=.18f;speed=gas=0;tyres.ClearMotion();
            if(Airborne)airVelocity=Vector3.zero;
            if(!Occupied && unattended && !Airborne){unattended=false;Power(false);}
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
        void Dynamics(Vector2 input,bool hand,float dt,float pitchCommand=0)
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
                    Integrate(input,h,i==steps-1,rpmBlend,pitchCommand);
                    // An ejection transfers the driver to the physics rig at the
                    // first qualifying contact. A long render frame must not let
                    // the stopped car accelerate again before that transfer.
                    if(crashClosing>0 || Slide.Active)break;
                }
            }
            model.Axles(steer,wheelAngle,freeBody?freeWheelSpeed:speed,turnRate,Rpm,dt,Handbrake && !Airborne);
            if(!Airborne)model.Grime.Travel(startPosition,model);
        }

        // The recorded starter follows scaled game time, not the capped drive substeps.
        void AdvanceIgnition(float elapsed)
        {
            if(!Cranking)return;
            spinUp=Mathf.Max(0,spinUp-elapsed);
            if(spinUp==0)Running=true;
        }

        void Integrate(Vector2 input,float h,bool finalStep,float rpmBlend,float pitchCommand)
        {
            bool coastBrake=!Running && OutOfFuel && speed*input.y<0;
            if(!Running)input.y=0; // No drive or reverse selection without the key or during crank.
            shiftWait=Mathf.Max(0,shiftWait-h);
            contactTime=Mathf.Max(0,contactTime-h);
            if(impactCooldown>0)impactCooldown=Mathf.Max(0,impactCooldown-h);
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
            brake=Mathf.MoveTowards(brake,reversing || coastBrake?1:0,h*7.5f);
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
            if(speed!=0 && street.BlocksCar(model.Hulls,model.Wheelbase,model.HalfTrack,Position,rotation,point,next,out var hitPoint,out var hitNormal,out var hitVehicle))
            {
                var other=OtherVehicle(hitVehicle);
                var contact=Impact(Position,rotation,point,next,hitPoint,hitNormal,h,other);
                if(Trip(Position,rotation,travel/h,hitNormal,contact))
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
                tyres.Lift();
                airVelocity=travel/h;
                verticalSpeed=Vector3.Dot(grade,airVelocity);
                airYaw=turnRate;
                speed*=cosine;
                lipRoll=DepartureRoll(point,next);
                model.Root.SetPositionAndRotation(point,next);
                if(finalStep)PublishSuspension();
            }
            else Suspend(point,next,accel,tyres.LateralLoad,h,finalStep||crashClosing>0);
            // Engine load follows the driven wheels, not the sideways travel.
            float rollingSpeed=Mathf.Abs(tyres.Velocity.z);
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
            gas=Mathf.MoveTowards(gas,Running?Mathf.Abs(input.y):0,6*h);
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
                out var hit,out var normal,out var vehicle))
            {
                var other=OtherVehicle(vehicle);
                var contact=Impact(Position,rotation,point,next,hit,normal,h,other);
                other?.StopAfterVehicleContact();
                if(!Trip(Position,rotation,airVelocity,normal,contact))
                    StartFlight(Position,rotation,Vector3.up*verticalSpeed,0,lipRoll);
                return;
            }
            if(supported)
            {
                FollowPlane(next,plane);
                Root.SetPositionAndRotation(point,next);
                if(finalStep)PublishSuspension();
                return;
            }
            // Once the last axle clears the lip, rotation follows inertia.
            float pitch=Mathf.Clamp(-airPitch*.009f+tiltRate*Mathf.Deg2Rad,-.32f,.32f);
            StartFlight(point,next,FlightVelocity,pitch,lipRoll+leanRate*Mathf.Deg2Rad);
        }

        void PublishSuspension()
        {
            model.SetSprungPose(bounce,airPitch+tilt,airRoll+lean);
            model.SetAxlePlane(airPitch,airRoll,0);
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
            var forward=rot*Vector3.forward*(wheelbase/2);
            var right=rot*Vector3.right*halfTrack;
            float pitch=0,roll=0;
            if(Street.RampSurface(centre,out float deck,out var grade))
            {
                float sag=LaunchRamp.Overhang(centre,rot,wheelbase*.5f,speed);
                centre.y=deck-sag;
                if(sag>0)grade.x-=sag/Mathf.Abs(forward.x);
                FollowPlane(rot,grade);
            }
            else
            {
                airPitch=airRoll=0;
                float radius=model.WheelRadius;
                float fl=Street.WheelHeight(centre+forward-right,radius),fr=Street.WheelHeight(centre+forward+right,radius);
                float bl=Street.WheelHeight(centre-forward-right,radius),br=Street.WheelHeight(centre-forward+right,radius);
                // The high back of the ramp must not lift a nearby car.
                float ceiling=Position.y+.24f;
                if(fl>ceiling || fr>ceiling || bl>ceiling || br>ceiling)
                {
                    float level=Street.Height(centre);
                    if(fl>ceiling)fl=level;
                    if(fr>ceiling)fr=level;
                    if(bl>ceiling)bl=level;
                    if(br>ceiling)br=level;
                }
                // A driveable step only loads the suspension, even in a slide.
                centre.y=(fl+fr+bl+br)*.25f;
                pitch=Mathf.Atan((bl+br-fl-fr)/(2*wheelbase))*Mathf.Rad2Deg;
                roll=Mathf.Atan((fr+br-fl-bl)/(4*halfTrack))*Mathf.Rad2Deg;
                // Let the unsprung mass climb first; the chassis then follows.
                bounce+=Position.y-centre.y;
            }
            // Positive lateral acceleration loads the outside (left in a right turn).
            var mass=RoadMass;
            float stiffness=SuspensionStiffness;
            pitch-=acceleration*mass.PitchPerG/(Gravity*stiffness);
            roll+=Mathf.Clamp(side*mass.RollPerG/(Gravity*stiffness),-6,6);
            mass.Spring(ref tilt,ref tiltRate,pitch,stiffness,h);
            mass.Spring(ref lean,ref leanRate,roll,stiffness*.88f,h);
            mass.Spring(ref bounce,ref bounceRate,0,stiffness*1.22f,h);
            if(bounce<-.095f){bounce=-.095f;bounceRate=Mathf.Max(0,bounceRate);}
            if(bounce>.11f){bounce=.11f;bounceRate=Mathf.Min(0,bounceRate);}
            model.Root.SetPositionAndRotation(centre,rot);
            // Later substeps read the root, but only the final sprung body pose is rendered.
            if(finalStep)PublishSuspension();
        }
    }
}



