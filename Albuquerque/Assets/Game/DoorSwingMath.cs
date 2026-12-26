using System;

namespace ABQ
{
    // One angular degree of freedom, independent of render rate.
    // The only opening drive is the measured body/leaf relative contact.
    internal sealed class DoorSwingMath
    {
        internal float Angle { get; private set; }
        internal float Speed { get; private set; }
        float hold;
        internal bool Settled => Angle==0 && Speed==0 && hold<=0;
        static float Exp(float x)=>(float)Math.Exp(x);
        static float Clamp(float x,float lo,float hi)=>Math.Max(lo,Math.Min(hi,x));

        void IntegrateRate(float target,float response,float dt)
        {
            float old=Speed,decay=Exp(-response*dt);
            Angle+=target*dt+(old-target)*(1-decay)/response;
            Speed=target+(old-target)*decay;
        }
        void Close(float dt)
        {
            // Analytic critically damped spring, no overshoot or frame-dependent wobble.
            const float k=6.7f;
            float prior=Angle,c=Speed+k*Angle,e=Exp(-k*dt);
            Angle=(Angle+c*dt)*e;Speed=(Speed-k*c*dt)*e;
            if(prior*Angle<=0 || Math.Abs(Angle)<.09f && Math.Abs(Speed)<1.2f)
                Angle=Speed=0;
        }
        internal void Step(float drive,float strength,float dt,float negativeLimit,float positiveLimit)
        {
            if(dt<=0)return;
            dt=Math.Min(dt,.12f);
            if(Math.Abs(drive)>.01f)
            {
                hold=.19f+.09f*Clamp(strength,0,1);
                IntegrateRate(Clamp(drive,-275,275),10+12*Clamp(strength,0,1),dt);
            }
            else
            {
                float coasting=Math.Min(hold,dt);
                if(coasting>0){IntegrateRate(0,7.5f,coasting);hold-=coasting;}
                if(dt>coasting)Close(dt-coasting);
            }
            if(Angle>=positiveLimit){Angle=positiveLimit;Speed=Math.Min(0,Speed);}
            if(Angle<=-negativeLimit){Angle=-negativeLimit;Speed=Math.Max(0,Speed);}
        }
        internal void BlockAt(float safeAngle)
        {
            Angle=safeAngle;Speed=0;
            hold=Math.Max(hold,.14f);
        }
    }
}
