using UnityEngine;

namespace ABQ
{
    internal sealed partial class Car
    {
        internal const float ForwardLimit=50f; // m/s; the HUD converts to km/h.
        internal const float ElCaminoLimit=250f/3.6f;
        const float UrbanRange=12f, HighwayDrag=.00023f, HighGearTaper=.35f, UnattendedRollingDrag=.42f, UnattendedAeroDrag=.0015f;
        // The pickup has more torque, a longer wheelbase and a firmer chassis.
        const float ElCaminoDrag=.00017f, ElCaminoTaper=.24f, ElCaminoDrive=6.1f, ElCaminoForce=108f;
        const float ElCaminoGrip=9.6f, ElCaminoAssist=18.8f, ElCaminoTurn=1.7f, ElCaminoCounter=1.65f, ElCaminoCentre=1.56f;
        internal float MaximumSpeed=>IsJesse?ElCaminoLimit:ForwardLimit;
        // Normal contact speed, not road speed. Hard reverse impacts can qualify too.
        internal const float BreakawayClosing=6.5f;
        const float Wheelbase=2.75f;
        // Road-game handling: substantially more corner authority beyond
        // parking speed, but yaw still follows wheelbase, bounded lateral
        // acceleration and the existing weighted steering/damping.
        const float HandlingBegin=8f, HandlingFull=15.2f, RoadGrip=8.45f, AssistedGrip=17.6f;
        const float TurnResponse=1.05f, CounterResponse=1.12f, CentreResponse=.84f, HighwayLockScale=.91f;
        const float HalfTrack=.794f;
        internal const float EjectClosing=12f, WalkOffLimit=1.65f;
        float crashClosing; Vector3 crashVelocity; bool unattended;
        float speed,steer,wheelAngle,turnRate,slip,gas,brake,skid;
        float tilt,lean,bounce,tiltRate,leanRate,bounceRate;
        // Ground speed is measured along the slope. In flight the horizontal
        // and vertical velocities evolve independently until tire contact.
        const float Gravity=9.81f;
        float verticalSpeed,airPitch,airRoll,airYaw,extension,landingBlend;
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
        internal float EnginePull=>Mathf.Lerp(.48f,1f,Condition);
        internal float SteeringTravel=>Mathf.Lerp(.80f,1f,Condition);
        int direction=1,gear=1;
        static readonly float[] Ratios={0,2.92f,1.57f,1,.71f};
        static readonly string[] DriveLabels={"P","D1","D2","D3","D4"};

        internal Vector3 Position=>model.Root.position;
        internal float Heading=>model.Root.eulerAngles.y;
        internal float Speed=>speed;
        internal float PedalForProbe=>gas-brake;
        internal bool Running {get; private set;}
        internal bool Cranking=>spinUp>0;
        internal float Rpm {get; private set;}
        internal bool Handbrake {get; private set;}
        internal string Gear=>!Running?(Mathf.Abs(speed)>.08f?"N":"P"):direction<0?"R":DriveLabels[gear];

        Vector3 VelocityAt(Vector3 point)=>model.Root.rotation*new Vector3(slip,0,speed)+
            Vector3.Cross(Vector3.up*turnRate,point-Position);

        Car OtherVehicle(Transform root)
        {
            if(!root || walk.Vehicles==null)return null;
            foreach(var vehicle in walk.Vehicles)if(vehicle!=this && vehicle.Root==root)return vehicle;
            return null;
        }

        void Impact(Vector3 from,Quaternion rotation,Vector3 to,Quaternion next,
                    Vector3 point,Vector3 normal,float h,Car other=null)
        {
            // Zero normal is a play-area limit, not a physical object. Ordinary
            // wheel suspension, braking and supported curb transitions never enter here.
            if(impactCooldown>0 || normal.sqrMagnitude<.25f || Mathf.Abs(normal.y)>.68f || h<=0)return;
            normal.Normalize();
            // The contacted hull point, not the car's total speed: a glancing pass
            // or slow parking bump must not take the same toll as a head-on crash.
            var toLocal=Quaternion.Inverse(next);
            Vector3 local=toLocal*(point-to);
            Vector3 previousPoint=from+rotation*local;
            Vector3 motion=point-previousPoint;
            Vector3 relativeVelocity=other==null?motion/h:motion/h-other.VelocityAt(point);
            float closing=other==null?-Vector3.Dot(motion,normal)/h:-Vector3.Dot(relativeVelocity,normal);
            if(closing<=2.4f)return;
            if(other!=null)
            {
                // One accepted contact per pair, even when both kinematic
                // vehicles move in the same frame and test their hulls in turn.
                if(pairCooldown>0 || other.pairCooldown>0)return;
                pairCooldown=other.pairCooldown=.42f;
                other.ReceiveVehicleContact(point,-normal,-relativeVelocity,closing);
            }
            if((Seated || ExitingAtSpeed) && closing>=EjectClosing)
            {
                crashClosing=closing;
                crashVelocity=rotation*new Vector3(slip,0,speed);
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
        }

        // The contacted car receives the same accepted closing-speed dose on
        // its own actual surface, not a second fake collision and not shared
        // damage state. No new ejection of a parked or unattended actor.
        void ReceiveVehicleContact(Vector3 point,Vector3 inward,Vector3 relativeVelocity,float closing)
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

        void StopAfterVehicleContact()
        {
            if(Mathf.Abs(speed)>.001f)tiltRate+=Mathf.Clamp(speed*3,-36,36);
            contactTime=.18f;speed=slip=turnRate=gas=0;
            if(Airborne)airVelocity=Vector3.zero;
            if(!Occupied && unattended && !Airborne){unattended=false;Power(false);}
        }

        void Power(bool on)
        {
            if(on)
            {
                if(Running || Cranking || !Seated || (IsJesse?!jesseIgnition:!walk.Keys.InIgnition))return;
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
        void Dynamics(Vector2 input,bool hand,float dt)
        {
            LandingSpeed=0;
            var startPosition=Position;
            Handbrake=hand;
            int steps=Mathf.CeilToInt(dt*120);
            // A narrow raised kerb needs a sample even at highway speed.
            steps=Mathf.Max(steps,Mathf.CeilToInt(dt*Mathf.Abs(speed)/.30f));
            if(steps>0)
            {
                // All substeps in this frame use the same h and handbrake state.
                float h=dt/steps;
                float yawBlend=1-Mathf.Exp(-h*(hand?6:14));
                float slipBlend=1-Mathf.Exp(-h*(hand?4.8f:9.6f));
                float rpmBlend=1-Mathf.Exp(-11*h);
                for(int i=0;i<steps;i++)
                {
                    Integrate(input,h,i==steps-1,yawBlend,slipBlend,rpmBlend);
                    // An ejection transfers the driver to the physics rig at the
                    // first qualifying contact. A long render frame must not let
                    // the stopped car accelerate again before that transfer.
                    if(crashClosing>0)break;
                }
            }
            model.Axles(steer,wheelAngle,speed,turnRate,Rpm,dt);
            if(!Airborne)model.Grime.Travel(startPosition,model);
        }

        // The recorded starter follows scaled game time, not the capped drive substeps.
        void AdvanceIgnition(float elapsed)
        {
            if(!Cranking)return;
            spinUp=Mathf.Max(0,spinUp-elapsed);
            if(spinUp==0)Running=true;
        }

        void Integrate(Vector2 input,float h,bool finalStep,float yawBlend,float slipBlend,float rpmBlend)
        {
            bool coastBrake=!Running && OutOfFuel && speed*input.y<0;
            if(!Running)input.y=0; // No drive or reverse selection without the key or during crank.
            shiftWait=Mathf.Max(0,shiftWait-h);
            contactTime=Mathf.Max(0,contactTime-h);
            if(impactCooldown>0)impactCooldown=Mathf.Max(0,impactCooldown-h);
            if(Airborne)
            {
                Fly(input,h,finalStep,rpmBlend);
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
            // Retain the city calibration (including all of reverse). Above it,
            // road load still rises and tractive effort still falls, but the
            // old town coefficients would balance at ~85 km/h on level ground.
            float city=Mathf.Min(v,UrbanRange), highway=v-city;
            float resist=.34f+.043f*city+.00143f*city*city+(IsJesse?ElCaminoDrag:HighwayDrag)*highway*(v+city);
            if(unattended)resist+=UnattendedRollingDrag+UnattendedAeroDrag*v*v;
            float drive=direction>0?(IsJesse?Mathf.Min(ElCaminoDrive,ElCaminoForce/(city+6+ElCaminoTaper*highway)):
                Mathf.Min(4.32f,64/(city+6+HighGearTaper*highway))):2.88f;
            if(Condition<1)drive*=EnginePull;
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
            if(shiftWait>0)drive*=.43f;
            if(!reversing && !Handbrake && contactTime<=0)
                speed=Mathf.Max(-7.8f,speed+gas*direction*drive*h);
            // Limit the integrated speed, not the pre-drag speed; the latter
            // made a full-throttle limiter read differently at different tick rates.
            if(IsJesse)speed=Mathf.Min(ElCaminoLimit,Mathf.MoveTowards(speed,0,h*(resist+8.45f*brake+(Handbrake?6.6f:0))));
            else speed=Mathf.Min(ForwardLimit,Mathf.MoveTowards(speed,0,h*(resist+8.45f*brake+(Handbrake?6.6f:0))));
            if(!Running && !unattended && !OutOfFuel)speed=0;

            // Parking, reverse, the existing handbrake slide and driverless
            // coast keep their original response. On faster roads the keyboard
            // builds steering more promptly and returns smoothly to centre.
            float assist=Handbrake || unattended?0:Mathf.SmoothStep(0,1,Mathf.InverseLerp(HandlingBegin,HandlingFull,v));
            float steerRate=input.x==0?4.7f+(IsJesse?ElCaminoCentre:CentreResponse)*assist:
                steer*input.x<0?6.3f+(IsJesse?ElCaminoCounter:CounterResponse)*assist:3.0f+(IsJesse?ElCaminoTurn:TurnResponse)*assist;
            steer=Mathf.MoveTowards(steer,input.x,h*steerRate);
            float lockAngle=34/(1+(IsJesse?.0045f:.0056f)*v*v);
            if(Condition<1)lockAngle*=SteeringTravel;
            // Keep a useful graduated steering range rather than reaching full
            // lateral grip on the slightest tap. Full lock still steers harder.
            float driverLock=lockAngle*Mathf.Lerp(1,HighwayLockScale,assist);
            wheelAngle=steer*(.72f+.28f*Mathf.Abs(steer))*driverLock*Mathf.Deg2Rad;
            // Do not amplify, hide or remove the established damage offsets.
            float bias=Mathf.Clamp(AlignmentPull+model.Tires.Pull,-.042f,.042f);
            if(bias!=0)wheelAngle+=bias*lockAngle*Mathf.Deg2Rad;
            float demand=speed*Mathf.Tan(wheelAngle)/(IsJesse?model.Wheelbase:Wheelbase);
            // Stronger mid-speed response with a gradual high-speed taper:
            // no abrupt snap when reaching the 250 km/h limiter.
            float roadGrip=Mathf.Lerp(IsJesse?ElCaminoGrip:RoadGrip,IsJesse?ElCaminoAssist:AssistedGrip,assist);
            roadGrip*=1-.20f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(28f,MaximumSpeed,v));
            // Braking and cornering share the same tire contact patches.
            roadGrip*=1-.18f*brake*assist;
            float grip=(Handbrake?11.2f:roadGrip)/Mathf.Max(1,v);
            if(model.Tires.Total>0)grip*=1f-.045f*model.Tires.Total;
            float yaw=Mathf.Clamp(demand*(Handbrake?1.39f:1),-grip,grip);
            // The chassis cannot pick up a full lateral load in one input tap.
            yaw=Mathf.MoveTowards(turnRate,yaw,(IsJesse?6.8f:5.7f)*h/Mathf.Max(.001f,yawBlend));
            turnRate=Mathf.Lerp(turnRate,yaw,yawBlend);
            float lateral=turnRate*speed;
            // Rear axle follows a bicycle path. Braking the rear tyres
            // allows a short outward slide, then lateral grip recovers.
            float drift=-lateral*(Handbrake?.41f:Mathf.Lerp(.023f,IsJesse?.074f:.061f,assist));
            drift=Mathf.Clamp(drift,-v*.55f,v*.55f);
            slip=Mathf.Lerp(slip,drift,slipBlend);
            if(speed==0)turnRate=slip=0;
            float skidThreshold=7.5f+(roadGrip-RoadGrip)*.8f;
            skid=Mathf.Clamp01(Mathf.Abs(slip)*.34f+Mathf.Max(0,Mathf.Abs(demand)*v-skidThreshold)*.085f+(Handbrake?.5f:0));
            var next=rotation*Quaternion.AngleAxis(turnRate*h*Mathf.Rad2Deg,Vector3.up);
            var axle=Vector3.forward*((IsJesse?model.Wheelbase:Wheelbase)/2);
            var travel=(next*axle-rotation*axle)+rotation*new Vector3(slip,0,speed*cosine)*h;
            var point=Position+travel;
            if(onRamp)point.y=deck+Vector3.Dot(grade,point-Position);
            if(speed!=0 && street.BlocksCar(model.Hulls,model.Wheelbase,model.HalfTrack,Position,rotation,point,next,out var hitPoint,out var hitNormal,out var hitVehicle))
            {
                var other=OtherVehicle(hitVehicle);
                Impact(Position,rotation,point,next,hitPoint,hitNormal,h,other);
                if(other!=null)other.StopAfterVehicleContact();
                contactTime=.18f;
                speed=slip=turnRate=gas=0;
                tiltRate+=Mathf.Clamp(before*3,-36,36);
                point=Position;
                next=rotation;
            }
            float accel=Mathf.Clamp((speed-before)/h,-10,10);
            // Follow the deck tangent past the lip. Sampling the unsupported
            // front wheels against the road here would pitch the car straight down.
            if(onRamp && !Street.IsRamp(point) && point.y>Street.Height(point)+.20f)
            {
                float sag=LaunchRamp.Overhang(Position,rotation,model.Wheelbase*.5f,speed);
                edge=new LaunchRamp.Edge(point,grade,sag,Mathf.Abs((rotation*axle).x));
                point.y-=sag;
                Airborne=true;
                airVelocity=travel/h;
                verticalSpeed=Vector3.Dot(grade,airVelocity);
                airYaw=turnRate;
                speed*=cosine;
                model.Root.SetPositionAndRotation(point,next);
                if(finalStep)PublishSuspension();
            }
            else Suspend(point,next,accel,lateral,h,finalStep||crashClosing>0);
            float rpm=Mathf.Abs(speed)*83.5f*(direction<0?2.38f:Ratios[gear]);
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

        static void Spring(ref float x,ref float velocity,float target,float stiffness,float damping,float h)
        {
            velocity+=((target-x)*stiffness-velocity*damping)*h;
            x+=velocity*h;
        }

        // The airborne car carries its launch velocity, including any drift.
        // Throttle can spin the unloaded engine but cannot bend the trajectory.
        void Fly(Vector2 input,float h,bool finalStep,float rpmBlend)
        {
            skid=0;
            gas=Mathf.MoveTowards(gas,Running?Mathf.Abs(input.y):0,6*h);
            float freeRev=Running?760+gas*4910:0;
            Rpm=Mathf.Lerp(Rpm,freeRev,freeRev>Rpm?rpmBlend:1-Mathf.Exp(-2.2f*h));
            var rotation=model.Root.rotation;
            var next=rotation*Quaternion.AngleAxis(airYaw*h*Mathf.Rad2Deg,Vector3.up);
            airYaw*=Mathf.Exp(-1.7f*h);
            var point=Position+airVelocity*h;
            point.y+=(verticalSpeed-.5f*Gravity*h)*h;
            verticalSpeed-=Gravity*h;
            bool overEdge=edge.Support(ref point,ref airVelocity,ref verticalSpeed,next,
                HalfLength,HalfWidth,h,Gravity,out var plane);
            if(overEdge)FollowPlane(next,plane);
            else
            {
                float trim=-Mathf.Atan2(verticalSpeed,Mathf.Max(6,airVelocity.magnitude))*Mathf.Rad2Deg;
                airPitch=Mathf.MoveTowards(airPitch,Mathf.Clamp(trim,-21,8),h*18);
                airRoll=Mathf.MoveTowards(airRoll,0,h*25);
            }
            extension=Mathf.MoveTowards(extension,overEdge?0:.078f,.46f*h);
            Spring(ref tilt,ref tiltRate,0,124,16,h);
            Spring(ref lean,ref leanRate,0,106,14,h);
            Spring(ref bounce,ref bounceRate,0,160,20,h);
            if(street.BlocksCar(model.Hulls,model.Wheelbase,model.HalfTrack,Position,rotation,point,next,out var hitPoint,out var hitNormal,out var hitVehicle))
            {
                var other=OtherVehicle(hitVehicle);
                Impact(Position,rotation,point,next,hitPoint,hitNormal,h,other);
                other?.StopAfterVehicleContact();
                airVelocity=Vector3.zero;
                airYaw=0;
                point.x=Position.x;point.z=Position.z;
                next=rotation;
            }
            var local=Quaternion.Inverse(next)*airVelocity;
            speed=local.z;
            slip=local.x;
            turnRate=airYaw;
            float ground=Street.Height(point);
            if(verticalSpeed<0 && !overEdge)
            {
                // Rotate onto the leading contact instead of letting the
                // bonnet pass through the ground until the centre lands.
                float drop=HalfLength*Mathf.Sin(Mathf.Abs(airPitch)*Mathf.Deg2Rad)+
                           HalfWidth*Mathf.Sin(Mathf.Abs(airRoll)*Mathf.Deg2Rad);
                if(drop>.001f)
                {
                    float clearance=Mathf.Clamp01((point.y-ground-extension)/drop);
                    airPitch*=clearance;
                    airRoll*=clearance;
                }
            }
            if(verticalSpeed<0 && point.y<=ground+extension)
            {
                Airborne=false;
                LandingSpeed=-verticalSpeed;
                audio.Land(LandingSpeed);
                // Suspension absorbs the initial impulse, then releases it as
                // a damped rebound. Cap the travel to preserve tire clearance.
                float shock=Mathf.Clamp01(LandingSpeed/12);
                bounce=extension;
                bounceRate=-Mathf.Min(4,LandingSpeed*.43f);
                tilt+=Mathf.Clamp(airPitch,-3,3);
                lean+=Mathf.Clamp(airRoll,-4,4);
                tiltRate-=shock*16;
                verticalSpeed=0;
                extension=0;
                airPitch=airRoll=0;
                speed*=1-.045f*shock;
                point.y=ground;
                model.Root.SetPositionAndRotation(point,next);
                Suspend(point,next,0,0,h,finalStep||crashClosing>0);
                return;
            }
            model.Root.SetPositionAndRotation(point,next);
            if(finalStep || crashClosing>0)PublishSuspension();
        }

        void PublishSuspension()
        {
            model.SetSprungPose(bounce,airPitch+tilt,airRoll+lean);
            model.SetAxlePlane(airPitch,airRoll,extension);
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
                float fl=Street.WheelHeight(centre+forward-right),fr=Street.WheelHeight(centre+forward+right);
                float bl=Street.WheelHeight(centre-forward-right),br=Street.WheelHeight(centre-forward+right);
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
                centre.y=(fl+fr+bl+br)*.25f;
                pitch=Mathf.Atan((bl+br-fl-fr)/(2*wheelbase))*Mathf.Rad2Deg;
                roll=Mathf.Atan((fr+br-fl-bl)/(4*halfTrack))*Mathf.Rad2Deg;
                // Let the unsprung mass climb first; the chassis then follows.
                bounce+=Position.y-centre.y;
            }
            pitch-=acceleration*(IsJesse?.175f:.235f);
            roll+=Mathf.Clamp(side*(IsJesse?.28f:.35f),-5.8f,5.8f);
            Spring(ref tilt,ref tiltRate,pitch,IsJesse?119:98,14,h);
            Spring(ref lean,ref leanRate,roll,IsJesse?108:85,12,h);
            Spring(ref bounce,ref bounceRate,0,IsJesse?172:138,14,h);
            if(bounce<-.095f){bounce=-.095f;bounceRate=Mathf.Max(0,bounceRate);}
            if(bounce>.11f){bounce=.11f;bounceRate=Mathf.Min(0,bounceRate);}
            model.Root.SetPositionAndRotation(centre,rot);
            // Later substeps read the root, but only the final sprung body pose is rendered.
            if(finalStep)PublishSuspension();
        }
    }
}



