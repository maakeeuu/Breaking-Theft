using UnityEngine;

namespace ABQ
{
    // One state per vehicle. Filter driver motion separately from the free orbit
    // and the collision-tested boom so a wall can still shorten it immediately.
    internal struct DriveCamera
    {
        float speed,side,drift,heave,angleRate;
        float impactHold;
        bool rear;
        Vector3 kick,velocity;
        internal float Pace {get;private set;}
        internal float Chase=>drift;
        internal float Pitch=>heave+kick.x;
        internal float Yaw=>kick.y;
        internal float Roll=>kick.z;
        internal float Side=>side;
        internal float Pullback=>Pace*.96f+Mathf.Abs(drift)*.021f;
        internal float Fov=>57+8.5f*Pace;

        internal bool ChangeRear(bool held)
        {
            if(rear==held)return false;
            rear=held;
            return true;
        }

        internal void Hit(Vector3 localNormal,float closing,float scrape)
        {
            float force=Mathf.SmoothStep(0,1,Mathf.InverseLerp(2.4f,15,closing));
            float rub=Mathf.InverseLerp(6,23,scrape);
            float strength=Mathf.Min(1,force+rub*.14f);
            // A hard contact turns the shell much faster than the line of
            // travel. Let the road remain readable while it swings around.
            if(closing>5)impactHold=Mathf.Max(impactHold,.55f*force);
            // An angular impulse peaks after contact and dies out in under half
            // a second. No random transform noise, including during wall rubs.
            velocity+=new Vector3(74*localNormal.z-28*localNormal.y,
                52*localNormal.x,39*localNormal.x)*strength;
            velocity=Vector3.ClampMagnitude(velocity,91);
        }

        internal void TrackSlide(in ChassisSlide slide,Transform root,ref float roadSpeed,out float slip,float tyreSlip)
        {
            slip=tyreSlip;
            if(!slide.Active)return;
            // After a hit tyre state has already been cleared. Track the actual
            // slide without swinging through 180 degrees if the car goes backwards.
            var local=root.InverseTransformDirection(slide.V);
            roadSpeed=slide.V.magnitude;
            slip=Mathf.Atan2(local.x,Mathf.Abs(local.z))*Mathf.Rad2Deg;
        }

        internal void Step(float roadSpeed,float slipDegrees,float lateral,bool flying,bool manual,float dt)
        {
            if(dt<=0)return;
            dt=Mathf.Min(dt,.12f);
            impactHold=manual || flying?0:Mathf.Max(0,impactHold-dt);
            float magnitude=Mathf.Abs(roadSpeed);
            speed=Mathf.Lerp(speed,magnitude,1-Mathf.Exp(-3.7f*dt));
            // Squeeze near parking speed, then continue changing into highway speeds.
            Pace=.64f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.5f,24,speed))+
                .36f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(18,61,speed));
            float active=flying || manual?0:Mathf.SmoothStep(0,1,Mathf.InverseLerp(3,12,roadSpeed));
            float target=Mathf.Clamp(slipDegrees*.54f,-21,21)*active;
            drift=Mathf.Lerp(drift,target,1-Mathf.Exp(-(flying?10:6.8f)*dt));
            side=Mathf.Lerp(side,-Mathf.Clamp(lateral*.018f,-.21f,.21f)*active,1-Mathf.Exp(-6*dt));
            float lift=flying || manual?0:Mathf.Clamp((speed-magnitude)*.32f,-.9f,1.35f);
            heave=Mathf.Lerp(heave,lift,1-Mathf.Exp(-8*dt));
            // Closed form critically damped spring, independent of frame rate.
            const float rate=17;
            var u=velocity+kick*rate;
            float decay=Mathf.Exp(-rate*dt);
            kick=(kick+u*dt)*decay;
            velocity=(velocity-u*(rate*dt))*decay;
        }

        internal float Follow(float current,float target,bool coach,float dt)
        {
            if(dt<=0)return current;
            float delay=(coach?.166f:.132f)+.036f*Pace;
            float hold=Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.35f,impactHold));
            float rate=Mathf.Lerp(coach?145:190,22,hold);
            return Mathf.SmoothDampAngle(current,target,ref angleRate,delay+.16f*hold,rate,Mathf.Min(.12f,dt));
        }
    }
}
