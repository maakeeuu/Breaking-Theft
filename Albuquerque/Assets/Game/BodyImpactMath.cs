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
        // A critically damped unit impulse. Unlike Slerp/age ramps it starts from zero
        // angle with finite inherited angular velocity and tapers rather than stopping abruptly.
        internal static float RecoilEnvelope(float time,float peak)
        {
            float x=System.Math.Max(0,time)/System.Math.Max(.035f,peak);
            return x*(float)System.Math.Exp(1f-x);
        }
        // Use the time represented by this exact pair, not a fictional 125-Hz maximum.
        // Paused, invalid or discontinuously long spans carry no trustworthy limb derivative.
        internal static float SampleRate(float seconds)=>seconds>=.0001f && seconds<=.125f?1f/seconds:0f;
        // 0 prone, 1 supine, 2/3 lateral, 4 seated, 5 curled. Inputs are
        // anatomical orientation/flexion in the settled pose, not impact direction.
        internal static int RecoveryPose(float chestUp,float anteriorUp,float lateralUp,float folded,float knee,float thighVertical)
        {
            if(chestUp>.52f && knee>44f && System.Math.Abs(thighVertical)<.48f)return 4;
            if(System.Math.Abs(lateralUp)>.51f)return lateralUp>0?2:3;
            if(anteriorUp<.40f && folded>.30f && knee>78f)return 5;
            return anteriorUp>0?1:0;
        }
        // Positive-time ballistic approach to a measured supporting plane. This predicts
        // urgency only; it is not an authoritative contact or a ballistic reassignment.
        internal static float TimeToSupport(float clearance,float toward,float gravity)
        {
            if(clearance<=0)return 0;
            float g=System.Math.Max(.1f,gravity);
            return (float)((System.Math.Sqrt(toward*toward+2*g*clearance)-toward)/g);
        }
        // Compliant normal contact between otherwise non-colliding nonadjacent limb volumes.
        internal static float FleshContact(float depth,float closing,float mass,float omega,float dt){
            if(depth<=.016f || mass<=0f)return 0;
            float force=mass*((depth-.016f)*omega*omega+closing*1.65f*omega)*DriveScale(omega,dt);
            return System.Math.Min(170f,System.Math.Max(0f,force));
        }
        internal static bool EnoughRoadSupport(int loadBearingCoreParts,int loadBearingParts)=>loadBearingCoreParts>0 || loadBearingParts>=2;
        // Relative rotation at a joint is the sum of child and parent inverse inertia.
        internal static float AxisMass(float inverseBody,float inverseParent)=>
            1f/System.Math.Max(.000001f,inverseBody+inverseParent);
        internal static float DriveScale(float omega,float step)=>
            1f/(1f+1.85f*omega*step+omega*omega*step*step);
        internal static bool NeedsFollowStep(bool firstComplete,int supports,float remaining,float outwardSpeed,float consistency)=>
            firstComplete && supports>0 && remaining>.14f && outwardSpeed>.29f && consistency>.45f;
        internal static float Torque(float acceleration,float inertia,float limit) =>
            System.Math.Min(System.Math.Abs(limit),System.Math.Max(0f,inertia)*System.Math.Abs(acceleration));
    }

    // Reusable monotonic-chain hull for two oriented loaded shoe patches and an optional seat contact.
    // Measured heel, sole or forefoot only; never credit an airborne foot or replace
    // yawed diagonal double stance with a broad axis-aligned bounding box.
    internal sealed class BodySupportPatch
    {
        struct Point { internal float x,z;internal Point(float x,float z){this.x=x;this.z=z;} }
        readonly Point[] points=new Point[12],hull=new Point[25];int count,n;bool dirty;
        internal void Clear(){count=n=0;dirty=false;}
        internal void AddSole(float x,float z,float fx,float fz,float rear,float toe,float width)
        {
            if(count>8)return;
            float len=(float)System.Math.Sqrt(fx*fx+fz*fz);
            if(len<.001f){fx=0;fz=1;}else{fx/=len;fz/=len;}
            width=System.Math.Max(.001f,width);
            for(int i=0;i<4;i++){float d=(i&1)==0?rear:toe,w=(i&2)==0?-width:width;
                points[count++]=new Point(x+fx*d+fz*w,z+fz*d-fx*w);}
            dirty=true;
        }
        static float Cross(Point a,Point b,Point c)=>(b.x-a.x)*(c.z-a.z)-(b.z-a.z)*(c.x-a.x);
        void Build()
        {
            for(int i=1;i<count;i++){Point v=points[i];int j=i-1;
                while(j>=0 && (points[j].x>v.x || (points[j].x==v.x && points[j].z>v.z)))
                {points[j+1]=points[j];j--;}points[j+1]=v;}
            n=0;for(int i=0;i<count;i++){while(n>=2 && Cross(hull[n-2],hull[n-1],points[i])<=0)n--;
                hull[n++]=points[i];}
            int bottom=n+1;for(int i=count-2;i>=0;i--){while(n>=bottom && Cross(hull[n-2],hull[n-1],points[i])<=0)n--;
                hull[n++]=points[i];}
            if(n>1)n--;dirty=false;
        }
        internal float SignedDistance(float x,float z)
        {
            if(count==0)return float.PositiveInfinity;if(dirty)Build();
            Point v=new Point(x,z);float closest=float.PositiveInfinity;bool inside=true;
            for(int j=n-1,i=0;i<n;j=i++){
                Point a=hull[j],b=hull[i];float dx=b.x-a.x,dz=b.z-a.z;
                float px=x-a.x,pz=z-a.z;
                if(Cross(a,b,v)<-.000001f)inside=false;
                float u=System.Math.Max(0f,System.Math.Min(1f,(px*dx+pz*dz)/System.Math.Max(.000001f,dx*dx+dz*dz)));
                px-=u*dx;pz-=u*dz;closest=System.Math.Min(closest,px*px+pz*pz);
            }
            float distance=(float)System.Math.Sqrt(closest);
            return inside?-distance:distance;
        }
        internal float Outside(float x,float z)=>System.Math.Max(0,SignedDistance(x,z));
    }
}
