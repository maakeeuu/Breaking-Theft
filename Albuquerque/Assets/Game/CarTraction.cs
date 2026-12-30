using UnityEngine;

namespace ABQ
{
    // Grip per axle is relative to level asphalt. Split is the signed
    // left/right difference, used only while applying longitudinal force.
    internal readonly struct TyrePatch
    {
        internal readonly float Front,Rear,Drag,Split,DriveGrip;
        internal TyrePatch(float front,float rear,float drag,float split,float driveGrip)
        { Front=front;Rear=rear;Drag=drag;Split=split;DriveGrip=driveGrip; }
        internal static readonly TyrePatch Paved=new(1,1,0,0,1);
    }

    // One instance per car. All integration is in seconds, metres and radians.
    internal struct CarTraction
    {
        internal float Steer, WheelAngle, Yaw, Slip;
        internal float FrontSkid, RearSkid, LateralLoad;
        internal Vector3 Velocity;
        float breakaway, angle, frontTransfer, longitudinalUse, steerVelocity;
        float splitYaw,spinSpeed,driveUse,throttle,release;
        TyrePatch patch;
        internal float WheelSpin=>spinSpeed; // excess tread speed, m/s
        internal float FrontShift=>frontTransfer;
        internal float SlideAngle=>angle*Mathf.Rad2Deg;
        internal void SetContact(TyrePatch value)=>patch=value;
        TyrePatch Contact=>patch.Front>0?patch:TyrePatch.Paved;

        // Exact critically damped steering rack. A quick tap can trim the line
        // without applying full lock. The rack retains its velocity on release.
        internal static float SteerTowards(float input,float speed,bool correcting,float baseFrequency,
            float responseScale,float h,ref float steer,ref float velocity)
        {
            float highway=Mathf.SmoothStep(0,1,Mathf.InverseLerp(15,46,Mathf.Abs(speed)));
            float frequency=Mathf.Lerp(baseFrequency,21,highway);
            if(input==0)frequency+=9;
            else if(correcting || input*steer<0)frequency+=14;
            frequency*=responseScale;
            float offset=steer-input;
            float response=velocity+frequency*offset;
            float decay=Mathf.Exp(-frequency*h);
            steer=Mathf.Clamp(input+(offset+response*h)*decay,-1,1);
            velocity=(velocity-frequency*response*h)*decay;
            if(Mathf.Abs(steer-input)<.0001f && Mathf.Abs(velocity)<.002f)
            {
                steer=input;
                velocity=0;
            }
            float centre=Mathf.Lerp(.74f,.40f,highway);
            return steer*Mathf.Lerp(centre,1,steer*steer);
        }

        // Smoothly spend the remaining friction budget at high steering demand.
        internal static float LimitYaw(float requested,float limit)
        {
            if(limit<=0)return 0;
            float ratio=Mathf.Abs(requested)/limit;
            float shoulder=Mathf.Max(0,ratio-.78f);
            float saturation=ratio<=.78f?ratio:1-.22f*Mathf.Exp(-shoulder/.22f);
            return Mathf.Sign(requested)*saturation*limit;
        }

        // Positive drive points towards the nose. Brakes always oppose travel.
        // Leave the steering axle some capacity under braking into a bend.
        internal float ApplyForces(VehicleMass mass,float speed,float drive,float brakeDemand,
            float brakePower,float drag,float wheelbase,float flat,float h)
        {
            var road=Contact;
            float footprint=1-.045f*flat;
            float front=Mathf.Clamp(mass.StaticFront+frontTransfer,.20f,.83f);
            float grip=Mathf.Lerp(road.Rear,road.Front,front);
            float peak=Mathf.Max(mass.Grip,mass.ServiceBrake*brakePower)*footprint*grip;
            float turn=Mathf.Clamp01(speed*speed*Mathf.Abs(Mathf.Tan(WheelAngle))/(mass.CornerGrip*grip*wheelbase));
            float reserve=.54f*turn;
            float available=peak*Mathf.Sqrt(1-reserve*reserve);
            float braking=Mathf.Min(available,mass.ServiceBrake*brakePower*brakeDemand*Mathf.Min(1,grip));

            // Only the driven axle can put engine torque on the ground.
            // At the grip limit, extra torque spins the tyres, not the car.
            float drivenShare=mass.FrontDrive?front:1-front;
            float lateral=Mathf.Clamp01(Mathf.Abs(LateralLoad)/(mass.CornerGrip*grip));
            float driveLimit=mass.Grip*footprint*(drivenShare+.035f)*road.DriveGrip*
                Mathf.Sqrt(1-.52f*lateral*lateral);
            float traction=Mathf.Min(available,driveLimit);
            float thrust=Mathf.Clamp(drive,-traction,traction);
            float surplus=drive-thrust;
            float spinTarget=Mathf.Clamp(4.5f*surplus,-12,12);
            spinSpeed+=(spinTarget-spinSpeed)*(1-Mathf.Exp(-(surplus==0?8:14)*h));
            if(spinTarget==0 && Mathf.Abs(spinSpeed)<.01f)spinSpeed=0;
            driveUse=Mathf.Abs(thrust)/Mathf.Max(.01f,traction);
            float v=Mathf.MoveTowards(speed+thrust*h,0,braking*h);
            float applied=(v-speed)/h;
            longitudinalUse=Mathf.Clamp01(Mathf.Abs(applied)/peak);
            float mix=1-Mathf.Exp(-mass.RideHz*7*h);
            float transfer=-applied*mass.CentreHeight/(9.81f*wheelbase);
            frontTransfer+=(transfer-frontTransfer)*mix;
            // Under braking a split surface pulls towards the grippier tyre.
            splitYaw+=(-road.Split*applied*.045f-splitYaw)*mix;
            return Mathf.MoveTowards(v,0,(drag+road.Drag)*h);
        }

        internal void Step(float input, float speed, float gas, float brake, bool hand,
            bool unattended, bool pickup, float wheelbase, float steeringTravel, float pull, float flat, float h, bool coach=false, float handling=1)
        {
            var mass=coach?VehicleMass.Coach:VehicleMass.ForCar(pickup);
            float v=Mathf.Abs(speed);
            float road=unattended || speed<0 ? 0 : Mathf.SmoothStep(0,1,Mathf.InverseLerp(8,15.2f,v));
            bool correcting=angle*input>0 && Mathf.Abs(angle)>.065f;
            float highway=Mathf.SmoothStep(0,1,Mathf.InverseLerp(15,46,v));
            float rack=SteerTowards(input,v,correcting,pickup?33:32,coach?.70f:handling,h,ref Steer,ref steerVelocity);
            // The rack feeds the tyre forces AND the Ackermann wheel meshes.
            // Keep parking lock and useful travel at road speed. The softer
            // centre lets a short A/D tap trim the heading on the highway.
            float lockDegrees=coach?35:pickup?40:39;
            float reduction=coach?.00365f:pickup?.00272f:.00290f;
            float range=lockDegrees*steeringTravel*Mathf.Deg2Rad/(1+reduction*v*v);
            WheelAngle=range*(rack+Mathf.Clamp(pull,-.042f,.042f));
            if(speed==0)
            {
                ClearMotion();
                return;
            }

            // Steering asks for a turn around the rear axle. The tyres can
            // only follow a fraction of that demand under combined load.
            // Preserve mechanical lock at parking speeds. Across a road bend
            // both the steering request and available lateral force scale from
            // stock, so the existing slip curve still has a rounded shoulder.
            float cornering=Mathf.Lerp(1,handling,Mathf.SmoothStep(0,1,Mathf.InverseLerp(3,10,v)));
            float demand=speed*Mathf.Tan(WheelAngle)/wheelbase*cornering;
            var pavement=Contact;
            float front=Mathf.Clamp(mass.StaticFront+frontTransfer,.20f,.83f);
            float combined=Mathf.Lerp(pavement.Rear,pavement.Front,front);
            float loose=Mathf.Clamp01((1-combined)*1.9f);
            float spinning=Mathf.Clamp01(Mathf.Abs(spinSpeed)/7);
            float grip=mass.CornerGrip*cornering*combined;
            grip*=1-.14f*highway;
            grip*=1-.045f*flat;
            float freeYaw=grip/Mathf.Max(1,v);
            grip*=Mathf.Sqrt(Mathf.Max(0,1-longitudinalUse*longitudinalUse));
            float yawLimit=Mathf.Max(.0001f,grip/Mathf.Max(1,v));
            float corner=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.72f,1.08f,Mathf.Abs(demand)/yawLimit));

            // Load the outside tyres progressively. A brief handbrake tap
            // breaks the rear loose. Throttle can then sustain a power slide,
            // especially in the pickup. Straight braking cannot create yaw.
            float rolling=speed>0 ? Mathf.SmoothStep(0,1,Mathf.InverseLerp(4,11,v)) : 0;
            // Lifting off in a bend briefly unloads the rear. Power keeps a
            // rear-drive slide going, while front-drive wheelspin widens the line.
            release=Mathf.Clamp01(release+Mathf.Max(0,throttle-gas)-h*2.15f);
            throttle=gas;
            float rearLight=Mathf.Clamp01(frontTransfer*4+Mathf.Max(0,pavement.Front-pavement.Rear));
            float power=pickup?.34f*gas+.16f*driveUse*driveUse+.22f*spinning:.22f*gas;
            float loaded=(coach?.38f:1)*corner*road*((pickup?.26f:.19f)+power+.27f*brake+
                .24f*rearLight+.18f*release+.19f*loose);
            float hold=Mathf.Min(breakaway,pickup?.84f:.52f)*gas*corner;
            float target=hand?rolling:Mathf.Min(.89f,Mathf.Max(loaded,hold));
            if(correcting || unattended)target=0;
            float rate=target>breakaway ? (hand?10:1.75f) : (correcting?3.7f*handling:1.45f-.42f*loose);
            breakaway=Mathf.MoveTowards(breakaway,target,h*rate);

            float kick=hand?rolling:breakaway*(brake+.34f*loose+(pickup?.36f*driveUse:0));
            // Locked rear wheels let the shell rotate relative to the momentum vector.
            // Only body yaw gets this freedom; lateral tyre acceleration stays capped below.
            float balance=Mathf.Clamp((pavement.Front-pavement.Rear)*.4f,-.2f,.2f);
            float authority=1+balance-(mass.FrontDrive?.18f*spinning:0);
            float bodyYawLimit=hand && !coach?freeYaw*(1+.57f*rolling+.44f*loose):yawLimit;
            bodyYawLimit*=authority;
            float requested=demand*(1+.38f*kick)*authority+splitYaw*Mathf.InverseLerp(1,8,v);
            float yaw=LimitYaw(requested,bodyYawLimit)*(1+.29f*kick);
            float response=(correcting?20:Mathf.Lerp(16.2f,8.2f,breakaway))*(coach?.68f:1);
            // Rearward load under power softens turn-in. Braking loads the steering axle.
            response*=1+frontTransfer*.78f;
            float change=mass.MaxYawAcceleration*cornering*(1+frontTransfer)*(correcting?1.65f:1);
            Yaw+=Mathf.Clamp((yaw-Yaw)*(1-Mathf.Exp(-response*h)),-h*change,h*change);

            // The body rotates under a momentum vector. Lateral traction
            // pulls that vector back towards the nose, with a longer time
            // constant on a sliding rear axle. Implicit relaxation avoids a
            // sign flip on a fast steering reversal or an abrupt grip change.
            float baseTime=Mathf.Lerp(.024f,pickup?.059f:.052f,road);
            float recovery=baseTime*(1+loose)+(pickup?.89f:.78f)*breakaway*breakaway*(1+.37f*loose);
            if(correcting)recovery/=handling;
            float previous=angle;
            float maxAngle=Mathf.Lerp(.13f,pickup?.78f:.70f,rolling);
            // Bleed off extra rotation before the rear reaches full lock.
            // Clamping the velocity angle here would pivot the momentum for free.
            if(angle*Yaw<0)
            {
                float edge=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.80f*maxAngle,maxAngle,Mathf.Abs(angle)));
                Yaw=Mathf.MoveTowards(Yaw,0,edge*change*h*2);
            }
            angle-=Yaw*h;
            // Do not snap the velocity onto the new heading when the rear
            // hooks up. A recovering tyre still has a finite lateral force.
            float catchRate=Mathf.Min(Mathf.Abs(angle)/(recovery+h),yawLimit);
            angle=Mathf.MoveTowards(angle,0,catchRate*h);
            Slip=Mathf.Sin(angle)*speed;
            LateralLoad=Mathf.Clamp((Yaw+(angle-previous)/h)*speed,-grip,grip);

            // Low-speed steering pivots around the rear axle. At road
            // speed use the centre of mass. Resolve signed road speed into
            // components instead of adding extra speed sideways in a drift.
            float axlePivot=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(4,11,v));
            float side=Slip+Yaw*(wheelbase*.5f)*axlePivot;
            side=Mathf.Clamp(side,-v,v);
            Velocity=new Vector3(side,0,Mathf.Sign(speed)*Mathf.Sqrt(Mathf.Max(0,speed*speed-side*side)));

            // Black rubber and tyre scrub share the actual rear slip and
            // front saturation. Rear wheel lock does not mark the fronts.
            float moving=Mathf.InverseLerp(2,6,v);
            float braking=Mathf.InverseLerp(.67f,1,brake)*Mathf.InverseLerp(4,13,v);
            float slide=Mathf.InverseLerp(.085f,.37f,Mathf.Abs(angle))*rolling;
            float push=Mathf.InverseLerp(1.18f,2.1f,Mathf.Abs(demand)/yawLimit)*road;
            FrontSkid=moving*Mathf.Max(.88f*braking,Mathf.Max(.48f*push,.4f*slide));
            RearSkid=moving*(hand?1:Mathf.Max(.63f*braking,slide));
            if(mass.FrontDrive)FrontSkid=Mathf.Max(FrontSkid,spinning);
            else RearSkid=Mathf.Max(RearSkid,spinning);
        }

        internal void ClearMotion()
        {
            Yaw=Slip=FrontSkid=RearSkid=LateralLoad=angle=breakaway=frontTransfer=longitudinalUse=0;
            splitYaw=driveUse=release=throttle=spinSpeed=0;
            Velocity=Vector3.zero;
        }

        internal void Lift()
        {
            FrontSkid=RearSkid=0;
            breakaway=frontTransfer=longitudinalUse=0;
            splitYaw=driveUse=release=throttle=spinSpeed=0;
            patch=default;
        }

        internal void TouchDown(Vector3 velocity)
        {
            Velocity=new Vector3(velocity.x,0,velocity.z);
            Slip=velocity.x;
            angle=Mathf.Atan2(Slip*Mathf.Sign(velocity.z),Mathf.Abs(velocity.z));
            breakaway=Mathf.InverseLerp(.06f,.55f,Mathf.Abs(angle));
        }
    }
}
