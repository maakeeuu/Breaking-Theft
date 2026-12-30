using System;

namespace ABQ
{
    internal sealed class DucatiBurnoutModel
    {
        internal bool Active {get;private set;}
        internal float Heat {get;private set;}
        internal float RearSpeed {get;private set;}
        internal float Launch {get;private set;}
        static float Unit(float value)=>Math.Max(0,Math.Min(1,value));
        static float Smooth(float value){value=Unit(value);return value*value*(3-2*value);}
        internal float Smoke=>Active?Smooth((Heat-.19f)/.58f)*Smooth((RearSpeed-4f)/10f):0;
        internal void Reset(){Active=false;Heat=RearSpeed=Launch=0;}
        internal void Gate(bool running,bool gear,bool grounded,float speed,float throttle,float frontBrake,float rearBrake,bool clutch)
        {
            bool held=running&&gear&&grounded&&!clutch&&throttle>.72f&&frontBrake>.72f&&rearBrake<.18f;
            bool next=held&&(Active?speed<2.8f:speed<.70f);
            if(Active&&!next)Launch=running&&gear&&grounded&&!clutch&&throttle>.72f&&frontBrake<.18f&&rearBrake<.18f?1f:0f;
            if(next)Launch=0;
            Active=next;
        }
        internal void Step(float dt,float roadSpeed,float spinTarget)
        {
            if(dt<=0)return;dt=Math.Min(dt,.1f);
            float target=Active?Math.Max(roadSpeed,spinTarget):roadSpeed;
            float tau=Active?.22f:Launch>0?.23f:.08f;
            RearSpeed+=(target-RearSpeed)*(1f-(float)Math.Exp(-dt/tau));
            float friction=Active?Unit((RearSpeed-roadSpeed)/18f):0;
            float heatTarget=Active?friction:0;
            Heat+= (heatTarget-Heat)*(1f-(float)Math.Exp(-dt/(heatTarget>Heat?.82f:2.5f)));
            if(Heat<.002f)Heat=0;
            Launch=Math.Max(0,Launch-dt*3f);
        }
    }
}
