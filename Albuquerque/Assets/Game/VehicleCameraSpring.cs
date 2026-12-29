using UnityEngine;

namespace ABQ
{
    // A render-only spring arm. All inputs are sampled from real vehicle
    // motion; it cannot change steering, wheel forces or the rider pose.
    internal struct VehicleCameraSpring
    {
        bool ready;
        Vector3 lastPosition;
        float lastSpeed,lastSuspension,filteredAccel,arm,armVelocity,roadRate,roadEnergy,roadPhase,enginePhase;
        internal float Pace { get; private set; }
        internal float Lag => arm;
        internal float Vertical { get; private set; }
        internal float Pitch { get; private set; }

        internal void Reset()=>this=default;

        internal void Step(float dt,Vector3 position,float speed,float suspension,float rpm,
            bool grounded,bool running,float fullSpeed)
        {
            if(dt<=0)return;
            speed=Mathf.Abs(speed);
            float target=Mathf.SmoothStep(0,1,Mathf.InverseLerp(2,Mathf.Max(3,fullSpeed),speed));
            // No impulse from entering, switching camera, teleporting or long stalls.
            if(!ready||dt>.18f||(position-lastPosition).sqrMagnitude>Mathf.Pow(3f+speed*dt,2))
            {
                Reset();ready=true;lastPosition=position;lastSpeed=speed;
                lastSuspension=suspension;Pace=target;return;
            }
            Pace=Mathf.Lerp(Pace,target,1-Mathf.Exp(-4.4f*dt));
            float acceleration=Mathf.Clamp((speed-lastSpeed)/dt,-12f,9f);
            filteredAccel=Mathf.Lerp(filteredAccel,acceleration,1-Mathf.Exp(-6.5f*dt));
            // Positive acceleration makes the arm longer; braking compresses
            // it. SmoothDamp is a critically damped spring, not frame-dependent lerp.
            float desired=Mathf.Clamp(filteredAccel*.092f,-.48f,.64f);
            arm=Mathf.SmoothDamp(arm,desired,ref armVelocity,.24f,4f,dt);
            float motion=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.6f,12,speed));
            float surfaceVelocity=grounded?Mathf.Clamp((suspension-lastSuspension)/dt,-1.7f,1.7f):0;
            roadRate=Mathf.Lerp(roadRate,surfaceVelocity,1-Mathf.Exp(-21f*dt));
            roadEnergy=Mathf.Lerp(roadEnergy,Mathf.Abs(surfaceVelocity),1-Mathf.Exp(-(Mathf.Abs(surfaceVelocity)>roadEnergy?18f:8f)*dt));
            // Texture follows measured suspension impulse and distance travelled.
            // There is no constant camera noise on smooth asphalt or at a halt.
            roadPhase=Mathf.Repeat(roadPhase+dt*Mathf.Min(4+speed*.16f,.32f/dt)*2*Mathf.PI,2*Mathf.PI);
            enginePhase=Mathf.Repeat(enginePhase+dt*Mathf.Min(4+8*Mathf.Clamp01(rpm/10000f),.32f/dt)*2*Mathf.PI,2*Mathf.PI);
            float road=grounded?motion*(roadRate*.012f+Mathf.Sin(roadPhase)*Mathf.Min(.009f,roadEnergy*.012f)):0;
            float engine=running?motion*Mathf.Sin(enginePhase)*(.001f+.002f*Mathf.Clamp01(rpm/10000f)):0;
            float verticalTarget=Mathf.Clamp(road+engine,-.025f,.025f);
            Vertical=Mathf.Lerp(Vertical,verticalTarget,1-Mathf.Exp(-28*dt));
            Pitch=Mathf.Lerp(Pitch,Mathf.Clamp(-road*7-engine*3,-.24f,.24f),1-Mathf.Exp(-24*dt));
            lastPosition=position;lastSpeed=speed;lastSuspension=suspension;
        }
    }

#if UNITY_EDITOR
    // Invoke with -executeMethod ABQ.VehicleSpeedCameraCheck.Run, or call
    // from a batch validation suite. Pure render maths, no scene mutation.
    public static class VehicleSpeedCameraCheck
    {
        static void Require(bool good,string message)
        {if(!good)throw new System.Exception("Vehicle camera: "+message);}
        static VehicleCameraSpring Scenario(int fps)
        {
            VehicleCameraSpring spring=default;float dt=1f/fps;
            Vector3 position=Vector3.zero;float speed=0;
            for(int frame=0;frame<fps*3;frame++)
            {
                speed+=dt*6;position.z+=speed*dt;
                spring.Step(dt,position,speed,0,3500,true,true,45);
            }
            Require(spring.Lag>.35f && spring.Lag<.65f,"acceleration extends spring arm");
            Require(spring.Pace>0 && spring.Pace<.5f,"bounded rising FOV pace");
            for(int frame=0;frame<fps*2;frame++)
            {
                speed-=dt*7;position.z+=speed*dt;
                spring.Step(dt,position,speed,0,3000,true,true,45);
            }
            Require(spring.Lag<-.35f && spring.Lag>-.49f,"braking compresses spring arm");
            return spring;
        }
        public static void Run()
        {
            var a=Scenario(30);var b=Scenario(60);var c=Scenario(144);
            Require(Mathf.Abs(a.Lag-b.Lag)<.04f && Mathf.Abs(b.Lag-c.Lag)<.04f,"lag frame rate stability");
            Require(Mathf.Abs(a.Pace-c.Pace)<.035f,"pace frame rate stability");
            VehicleCameraSpring spring=default;Vector3 p=Vector3.zero;
            spring.Step(.016f,p,0,0,2000,true,true,45);
            for(int i=0;i<120;i++)spring.Step(.016f,p,0,.03f*Mathf.Sin(i),8000,true,true,45);
            Require(spring.Vertical==0 && spring.Pitch==0,"stationary no camera shake");
            spring.Reset();spring.Step(.016f,p,24,0,0,true,false,45);
            float maximum=0;
            for(int i=0;i<120;i++)
            {
                p.z+=.384f;
                spring.Step(.016f,p,24,.04f*Mathf.Sin(i*.5f),0,true,false,45);
                maximum=Mathf.Max(maximum,Mathf.Abs(spring.Vertical));
                Require(Mathf.Abs(spring.Vertical)<=.025f && Mathf.Abs(spring.Pitch)<=.24f,"bounded road response");
            }
            Require(maximum>.001f,"real suspension signal affects camera");
            spring.Step(.016f,new Vector3(10000,0,-2000),24,.15f,0,true,false,45);
            Require(Mathf.Abs(spring.Lag)<.00001f && spring.Vertical==0,"teleport clears spring history");
            Debug.Log("VehicleSpeedCameraCheck PASS (30/60/144 FPS, start, brake, stationary, suspension, teleport)");
        }
    }
#endif
}
