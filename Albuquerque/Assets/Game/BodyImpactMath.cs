namespace ABQ
{
    // Dimensioned, deterministic choices; zero surface mass means fixed scenery.
    // These are gameplay recovery envelopes, not a medical injury model.
    internal static class BodyImpactMath
    {
        internal static float Closing(float normalSpeed) => System.Math.Max(0f,normalSpeed);
        internal static float Transfer(float closing,float surfaceMass,float humanMass) =>
            Closing(closing)*(surfaceMass<=0 ? 1f : surfaceMass/(surfaceMass+System.Math.Max(1f,humanMass)));
        internal static float CaptureOffset(float speed,float comHeight) =>
            speed*(float)System.Math.Sqrt(System.Math.Max(.15f,comHeight)/9.81f);
        internal static float SupportOutside(float px,float pz,float ax,float az,float bx,float bz,
            bool left,bool right,float shoeRadius)
        {
            if(!left && !right)return float.PositiveInfinity;
            if(!left){ax=bx;az=bz;}
            if(!right){bx=ax;bz=az;}
            float x=bx-ax,z=bz-az,len=x*x+z*z;
            float t=System.Math.Min(1f,System.Math.Max(0f,((px-ax)*x+(pz-az)*z)/System.Math.Max(.000001f,len)));
            float dx=px-(ax+t*x),dz=pz-(az+t*z);
            return System.Math.Max(0f,(float)System.Math.Sqrt(dx*dx+dz*dz)-shoeRadius);
        }
        internal static int Grade(float speed,float outside,bool canStep)
        {
            if(speed<.68f)return 0;
            if(speed>=6.8f || (speed>=4.8f && outside>.30f && !canStep))return 4;
            if(speed>=3.3f && outside>.09f)return 3;
            if(speed>=2.15f)return 2;
            return 1;
        }
        internal static float Torque(float acceleration,float inertia,float limit) =>
            System.Math.Min(System.Math.Abs(limit),System.Math.Max(0f,inertia)*System.Math.Abs(acceleration));
    }
}
