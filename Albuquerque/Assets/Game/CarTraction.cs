using UnityEngine;

namespace ABQ
{
    // One instance per car. All integration is in seconds, metres and radians.
    internal struct CarTraction
    {
        internal float Steer, WheelAngle, Yaw, Slip;
        internal float FrontSkid, RearSkid, LateralLoad;
        internal Vector3 Velocity;
        float breakaway, angle;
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
            float limit=pickup?Car.ElCaminoLimit:Car.ForwardLimit;
            grip*=1-.20f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(28,limit,v));
            grip*=(1-.18f*brake*road)*(1-.045f*flat);
            float yawLimit=grip/Mathf.Max(1,v);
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
            float bodyYawLimit=yawLimit*(hand && !coach?1+.97f*rolling:1);
            float yaw=Mathf.Clamp(demand*(1+.58f*kick),-bodyYawLimit,bodyYawLimit)*(1+.39f*kick);
            float response=(correcting?14:Mathf.Lerp(8.7f,5.8f,breakaway))*(coach?.62f:1);
            float change=mass.MaxYawAcceleration*(correcting?1.65f:1);
            Yaw+=Mathf.Clamp((yaw-Yaw)*(1-Mathf.Exp(-response*h)),-h*change,h*change);

            // The body rotates under a momentum vector. Lateral traction
            // pulls that vector back towards the nose, with a longer time
            // constant on a sliding rear axle. Implicit relaxation avoids a
            // sign flip on a fast steering reversal or an abrupt grip change.
            float baseTime=Mathf.Lerp(.023f,pickup?.074f:.061f,road);
            float recovery=baseTime+(pickup?.89f:.78f)*breakaway*breakaway;
            float previous=angle;
            angle-=Yaw*h;
            // Do not snap the velocity onto the new heading when the rear
            // hooks up. A recovering tyre still has a finite lateral force.
            float catchRate=Mathf.Min(Mathf.Abs(angle)/(recovery+h),yawLimit*(correcting?1.27f:1.10f));
            angle=Mathf.MoveTowards(angle,0,catchRate*h);
            float maxAngle=Mathf.Lerp(.13f,pickup?.78f:.70f,rolling);
            angle=Mathf.Clamp(angle,-maxAngle,maxAngle);
            Slip=Mathf.Sin(angle)*speed;
            LateralLoad=Mathf.Clamp((Yaw+(angle-previous)/h)*speed,-grip,grip);

            // Low-speed steering pivots around the rear axle. At road
            // speed use the centre of mass. Resolve signed road speed into
            // components instead of adding extra speed sideways in a drift.
            float side=Slip+Yaw*(wheelbase*.5f)*(1-rolling);
            side=Mathf.Clamp(side,-.8f*v,.8f*v);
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
            Yaw=Slip=FrontSkid=RearSkid=LateralLoad=angle=breakaway=0;
            Velocity=Vector3.zero;
        }

        internal void Lift()
        {
            FrontSkid=RearSkid=0;
            breakaway=0;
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
