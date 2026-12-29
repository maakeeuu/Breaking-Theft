using UnityEngine;

namespace ABQ
{
    // Design operating weights (driver and normal load), not an exact prop VIN.
    // The arcade top-speed/upgrade contracts remain separate from road-load calibration.
    internal readonly struct VehicleMass
    {
        internal readonly float Kg, WheelForce, WheelWatts, BrakeForce, AirArea, Rolling, Grip, CornerGrip,
            YawMoment, TurnTorque, RollPerG, PitchPerG, RideHz, Damping, CentreHeight, StaticFront;
        internal readonly bool FrontDrive;
        VehicleMass(float kg,float force,float watts,float brakes,float air,float rolling,float grip,float cornerGrip,
            float yawRadius,float turnTorque,float roll,float pitch,float hz,float damping,float centreHeight,float staticFront,bool frontDrive=false)
        {
            Kg=kg;WheelForce=force;WheelWatts=watts;BrakeForce=brakes;AirArea=air;Rolling=rolling;Grip=grip;CornerGrip=cornerGrip;
            YawMoment=kg*yawRadius*yawRadius;TurnTorque=turnTorque;RollPerG=roll;PitchPerG=pitch;RideHz=hz;Damping=damping;StaticFront=staticFront;FrontDrive=frontDrive;
            CentreHeight=centreHeight;
        }
        // The traction ellipse has separate longitudinal and cornering budgets
        // (m/s²). Tighter turns must not shorten straight braking distances or
        // change wheelspin, chassis contact, engine thrust or impact inertia.
        internal static readonly VehicleMass Mesa=new(1775,7100,116000,14600,.94f,.017f,12.65f,14.65f,1.37f,26500,4.15f,3.2f,1.40f,.69f,.64f,.60f,true);
        internal static readonly VehicleMass Camino=new(1640,8200,238000,13100,.76f,.018f,13.15f,15.10f,1.48f,28600,3.4f,2.8f,1.52f,.70f,.55f,.52f);
        internal static readonly VehicleMass Coach=new(6100,14100,150000,35000,3.4f,.019f,7.60f,8.15f,2.65f,85200,6.6f,4.3f,1.05f,.75f,1.12f,.41f);
        internal static VehicleMass ForCar(bool pickup)=>pickup?Camino:Mesa;
        internal float Push(float v)=>Mathf.Min(WheelForce,WheelWatts/Mathf.Max(1,v))/Kg;
        internal float Drag(float v)=>9.81f*Rolling+.5f*1.225f*AirArea*v*v/Kg;
        internal float ServiceBrake=>BrakeForce/Kg;
        internal float MaxYawAcceleration=>TurnTorque/YawMoment;
        internal static float ContactImpulse(VehicleMass a,VehicleMass b,float armA,float armB,float closing)
            =>Mathf.Max(0,closing)/(1/a.Kg+1/b.Kg+armA*armA/a.YawMoment+armB*armB/b.YawMoment);
        internal void Spring(ref float angle,ref float rate,float target,float scale,float h)
        {
            float omega=6.2831853f*RideHz*Mathf.Sqrt(scale);
            rate+=(omega*omega*(target-angle)-2*Damping*omega*rate)*h;
            angle+=rate*h;
        }
    }
}
