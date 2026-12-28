using UnityEngine;

namespace ABQ
{
    // One instance per car. All integration is in seconds, metres and radians.
    internal struct CarTraction
    {
        internal float Steer, WheelAngle, Yaw, Slip;
        internal float FrontSkid, RearSkid, LateralLoad;
        internal Vector3 Velocity;
        float breakaway, angle, frontTransfer, longitudinalUse;

        // Positive drive points towards the nose. Brakes always oppose travel.
        // Leave the steering axle some capacity under braking into a bend.
        internal float ApplyForces(VehicleMass mass,float speed,float drive,float brakeDemand,
            float brakePower,float drag,float wheelbase,float flat,float h)
        {
            float footprint=1-.045f*flat;
            float peak=Mathf.Max(mass.Grip,mass.ServiceBrake*brakePower)*footprint;
            float turn=Mathf.Clamp01(speed*speed*Mathf.Abs(Mathf.Tan(WheelAngle))/(mass.Grip*wheelbase));
            float reserve=.54f*turn;
            float available=peak*Mathf.Sqrt(1-reserve*reserve);
            float braking=Mathf.Min(available,mass.ServiceBrake*brakePower*brakeDemand);
            float driven=speed+Mathf.Clamp(drive,-available,available)*h;
            float v=Mathf.MoveTowards(driven,0,braking*h);
            float applied=(v-speed)/h;
            longitudinalUse=Mathf.Clamp01(Mathf.Abs(applied)/peak);

            // Fraction of total normal load transferred to the front axle.
            float transfer=-applied*mass.CentreHeight/(9.81f*wheelbase);
            frontTransfer+=(transfer-frontTransfer)*(1-Mathf.Exp(-mass.RideHz*7*h));
            return Mathf.MoveTowards(v,0,drag*h);
        }
        internal float ChaseOffset=>Mathf.Clamp(angle*Mathf.Rad2Deg*.40f,-14,14);

        internal void Step(float input, float speed, float gas, float brake, bool hand,
            bool unattended, bool pickup, float wheelbase, float steeringTravel, float pull, float flat, float h, bool coach=false)
        {
            var mass=coach?VehicleMass.Coach:VehicleMass.ForCar(pickup);
            float v=Mathf.Abs(speed);
            float road=unattended || speed<0 ? 0 : Mathf.SmoothStep(0,1,Mathf.InverseLerp(8,15.2f,v));
            bool correcting=angle*input>0 && Mathf.Abs(angle)>.065f;
            float steerRate=input==0 ? 4.7f+(pickup?1.56f:.84f)*road :
                Steer*input<0 ? 6.3f+(pickup?1.65f:1.12f)*road : 3+(pickup?1.7f:1.05f)*road;
            Steer=Mathf.MoveTowards(Steer,input,h*(steerRate+(correcting?2.3f:0))*(coach?.56f:.92f));
            float range=34*steeringTravel*Mathf.Deg2Rad/(1+(pickup?.0045f:.0056f)*v*v);
            WheelAngle=range*(Steer*(.72f+.28f*Mathf.Abs(Steer))*(1-.09f*road)+Mathf.Clamp(pull,-.042f,.042f));
            if(speed==0)
            {
                ClearMotion();
                return;
            }

            // Steering asks for a turn around the rear axle. The tyres can
            // only follow a fraction of that demand under combined load.
            float demand=speed*Mathf.Tan(WheelAngle)/wheelbase;
            float grip=mass.Grip;
            float limit=coach?132f/3.6f:pickup?Car.ElCaminoLimit:Car.ForwardLimit;
            grip*=1-.20f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(28,limit,v));
            grip*=1-.045f*flat;
            float freeYaw=grip/Mathf.Max(1,v);
            grip*=Mathf.Sqrt(Mathf.Max(0,1-longitudinalUse*longitudinalUse));
            float yawLimit=Mathf.Max(.0001f,grip/Mathf.Max(1,v));
            float corner=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.72f,1.08f,Mathf.Abs(demand)/yawLimit));

            // Load the outside tyres progressively. A brief handbrake tap
            // breaks the rear loose. Throttle can then sustain a power slide,
            // especially in the pickup. Straight braking cannot create yaw.
            float rolling=speed>0 ? Mathf.SmoothStep(0,1,Mathf.InverseLerp(4,11,v)) : 0;
            float loaded=(coach?.38f:1)*corner*road*((pickup?.39f:.26f)+(pickup?.36f:.25f)*gas+.47f*brake);
            float hold=Mathf.Min(breakaway,pickup?.82f:.625f)*gas*corner;
            float target=hand ? rolling : Mathf.Max(loaded,hold);
            if(correcting || unattended)target=0;
            float rate=target>breakaway ? (hand?10:1.75f) : (correcting?3.7f:1.45f);
            breakaway=Mathf.MoveTowards(breakaway,target,h*rate);

            float kick=hand ? rolling : breakaway*brake;
            // Locked rear wheels let the shell rotate relative to the momentum vector.
            // Only body yaw gets this freedom; lateral tyre acceleration stays capped below.
            float bodyYawLimit=hand && !coach?freeYaw*(1+.97f*rolling):yawLimit;
            float yaw=Mathf.Clamp(demand*(1+.58f*kick),-bodyYawLimit,bodyYawLimit)*(1+.39f*kick);
            float response=(correcting?14:Mathf.Lerp(8.7f,5.8f,breakaway))*(coach?.62f:1);
            // Rearward load under power softens turn-in. Braking loads the steering axle.
            response*=1+frontTransfer*.78f;
            float change=mass.MaxYawAcceleration*(1+frontTransfer)*(correcting?1.65f:1);
            Yaw+=Mathf.Clamp((yaw-Yaw)*(1-Mathf.Exp(-response*h)),-h*change,h*change);

            // The body rotates under a momentum vector. Lateral traction
            // pulls that vector back towards the nose, with a longer time
            // constant on a sliding rear axle. Implicit relaxation avoids a
            // sign flip on a fast steering reversal or an abrupt grip change.
            float baseTime=Mathf.Lerp(.023f,pickup?.074f:.061f,road);
            float recovery=baseTime+(pickup?.89f:.78f)*breakaway*breakaway;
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
            float side=Slip+Yaw*(wheelbase*.5f)*(1-rolling);
            side=Mathf.Clamp(side,-v,v);
            Velocity=new Vector3(side,0,Mathf.Sign(speed)*Mathf.Sqrt(Mathf.Max(0,speed*speed-side*side)));

            // Black rubber and tyre scrub share the actual rear slip and
            // front saturation. Rear wheel lock does not mark the fronts.
            float moving=Mathf.InverseLerp(2,6,v);
            float braking=Mathf.InverseLerp(.67f,1,brake)*Mathf.InverseLerp(4,13,v);
            float slide=Mathf.InverseLerp(.085f,.37f,Mathf.Abs(angle))*rolling;
            float push=Mathf.InverseLerp(1.02f,1.75f,Mathf.Abs(demand)/yawLimit)*road;
            FrontSkid=moving*Mathf.Max(.88f*braking,Mathf.Max(.48f*push,.4f*slide));
            RearSkid=moving*(hand?1:Mathf.Max(.63f*braking,slide));
        }

        internal void ClearMotion()
        {
            Yaw=Slip=FrontSkid=RearSkid=LateralLoad=angle=breakaway=frontTransfer=longitudinalUse=0;
            Velocity=Vector3.zero;
        }

        internal void Lift()
        {
            FrontSkid=RearSkid=0;
            breakaway=frontTransfer=longitudinalUse=0;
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
