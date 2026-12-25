using System;
namespace ABQ
{
    internal enum GroundGait { Walk, Slow, Brisk, Jog, Run, Sprint }

    // Distances are in metres, phase in revolutions of a full left-right cycle.
    // These are authored continuous contact curves, not retimed walk clips.
    internal struct GaitSample
    {
        internal float StepLength, GroundedFraction, Clearance, Run, Sprint;
        internal bool OnStair;
        static float Smooth(float x) { x = Math.Max(0, Math.Min(1, x)); return x*x*(3-2*x); }
        internal static GaitSample At(float speed, bool jesse)
        {
            float brisk=Smooth((speed-1.42f)/.71f), jog=Smooth((speed-1.95f)/1.28f);
            float run=Smooth((speed-3.1f)/1.42f), sprint=Smooth((speed-4.55f)/1.45f);
            // Neutral leg length is 0.81m. Preserve stance extension without reaching 0.40m ahead at every heel strike.
            float stride=(.42f+.215f*Smooth((speed-.40f)/.99f)+.10f*brisk+
                .21f*jog+.21f*run+.21f*sprint)*(jesse?.972f:1f);
            return new GaitSample {StepLength=stride, GroundedFraction=.59f-.045f*brisk-.113f*jog-.032f*run-.054f*sprint,
                Clearance=.066f+.016f*brisk+.074f*jog+.060f*run+.043f*sprint,Run=jog,Sprint=sprint};
        }
        internal static GaitSample Stair(float depth,float rise,float longitudinal,bool fast)
        {
            return new GaitSample {
                OnStair=true,StepLength=depth/Math.Max(.7f,Math.Abs(longitudinal)),
                GroundedFraction=fast?.58f:.64f,Clearance=Math.Max(.105f,rise*.82f+.045f),
                Run=0,Sprint=0
            };
        }
        internal float Travel(float phase) {
            float duty=GroundedFraction,t=Math.Max(0,Math.Min(1,(phase-duty)/(1-duty))),s=Smooth(t);
            float old=duty-2*phase+2*s;
            // Keep the exact stance tangent at lift and heel-strike. Faster
            // gaits roll that tangent into recovery earlier instead of
            // overstriding while the opposite foot is airborne.
            if(t<=0 || Run<=0)return StepLength*old;
            float brake=(float)(t*Math.Pow(1-t,7)-(1-t)*Math.Pow(t,7));
            float shaped=-duty+2*duty*s-2*(1-duty)*brake;
            return StepLength*(old+(shaped-old)*Run);
        }
        internal float SwingReachLift(float phase,float hipY,float ankleY,float side,float fore,float reach)
        {
            if(Run<=0 || phase<=GroundedFraction || phase>=1)return 0;
            float swing=(phase-GroundedFraction)/(1-GroundedFraction);
            float envelope=Smooth(swing/.11f)*Smooth((1-swing)/.125f);
            float available=(float)Math.Sqrt(Math.Max(0,reach*reach-side*side-fore*fore));
            // Bend a free leg enough for the reached ankle to remain in its
            // own arc. Loaded feet are never lifted to force a desired pelvis.
            float required=Math.Max(0,hipY-ankleY-available);
            return Math.Min(.15f,required)*envelope*Run;
        }
        internal float Lift(float phase) {
            if(phase<=GroundedFraction || phase>=1)return 0;
            float t=(phase-GroundedFraction)/(1-GroundedFraction);
            float q=(float)Math.Sin(t*Math.PI);
            // Smooth the contact tangents, without flattening the middle of the swing.
            float walk=q*q*(1.34f-.34f*q), run=(float)Math.Pow(q,1.35);
            return walk+(run-walk)*Run;
        }
    }

    // One ordinary landing is a pressure impulse, not a held crouch pose. Keep its
    // motor severity untouched: the visual pelvis/upper-body layer has finite attack
    // and release while the collider, damage, braking and sound react immediately.
    internal struct LandingVisualEnvelope
    {
        float priorRaw, age, origin, originRate, peak, attack, release, rate;
        bool airborneBefore, active;
        internal float Value { get; private set; }
        internal void Reset(){this=default;}
        static float Unit(float x)=>Math.Max(0,Math.Min(1,x));
        static float Smooth(float x){x=Unit(x);return x*x*(3-2*x);}
        internal float Advance(float raw,bool airborne,float dt)
        {
            raw=Unit(raw);dt=Math.Max(0,Math.Min(.15f,dt));
            bool impact=!airborne && raw>.015f && (raw>priorRaw+.001f || airborneBefore);
            airborneBefore=airborne;priorRaw=raw;
            if(impact){
                origin=Value; originRate=rate;
                // The authored landing clip also contributes trunk and pelvic
                // compression. This layer supplies most of the pressure, not a
                // second full-strength squat on top of that authored action.
                attack=.105f+.045f*raw; release=.150f+.065f*raw;
                peak=Math.Min(.74f,Math.Max(raw*.74f,origin+Math.Max(0,rate)*attack*.25f));
                originRate=Math.Max(-3*origin/attack,Math.Min(3*(peak-origin)/attack,originRate));
                // Collision is observed at the end of the simulation interval.
                // Approximate the impulse onset midway inside that one interval.
                age=dt*.5f;active=true;
            }
            else if(active)age+=dt;
            if(!active)return Value=0;
            if(age<attack){
                float p=age/attack,p2=p*p,p3=p2*p;
                Value=origin+(peak-origin)*Smooth(p)+originRate*attack*(p3-2*p2+p);
                rate=(peak-origin)*6*p*(1-p)/attack+originRate*(3*p2-4*p+1);
            }
            else if(age<attack+release){
                float p=(age-attack)/release;
                Value=peak*(1-Smooth(p));rate=-peak*6*p*(1-p)/release;
            }
            else {Value=rate=0;active=false;}
            return Value=Unit(Value);
        }
    }

    internal sealed class GroundLocomotion
    {
        float ax,az;
        internal float Exertion { get; private set; }
        internal float PitchLoad { get; private set; }
        internal static float Speed(GroundGait mode,bool jesse)
        {
            switch(mode)
            {
                case GroundGait.Slow:return .9f;
                case GroundGait.Brisk:return jesse?2.08f:1.98f;
                case GroundGait.Jog:return jesse?3.05f:2.86f;
                case GroundGait.Run:return jesse?4.56f:4.22f;
                case GroundGait.Sprint:return jesse?6.24f:5.76f;
                default:return 1.39f; // regular routes retain their authored traversal times.
            }
        }
        internal static float StairSpeed(float depth,float rise,float longitudinal,bool fast)
        {
            float cadence=(fast?2.9f:1.9f)*(1-.18f*Math.Max(0,Math.Min(1,(rise-.15f)/.08f)));
            return depth*cadence/Math.Max(.7f,Math.Abs(longitudinal));
        }
        static float Length(float x,float z) { return (float)Math.Sqrt(x*x+z*z); }
        internal void Rest() { ax=az=PitchLoad=0; }
        internal void Reset(){ Rest(); Exertion=0; }
        internal float Pace(float speed,float dt) {
            bool taxing=speed>4.5f;
            Exertion=Math.Max(0,Math.Min(1,Exertion+dt*(taxing?.036f:-.049f)));
            return speed*(1-.18f*Exertion*Math.Min(1,Math.Max(0,(speed-3f)/1.6f)));
        }

        // Critically bounded acceleration in the horizontal plane. The short fixed
        // internal steps maintain the same response when presentation runs at 20 Hz.
        internal void Advance(ref float vx,ref float vz,float tx,float tz,float traction,float dt)
        {
            int steps=Math.Max(1,(int)Math.Ceiling(dt*100f)); float h=dt/steps;
            if(h<=0)return;
            for(int i=0;i<steps;i++){
                float ex=tx-vx, ez=tz-vz, err=Length(ex,ez);
                if(err<.0005f){vx=tx;vz=tz;ax=az=0;break;}
                bool brake=vx*ex+vz*ez<-.01f;
                float limit=(brake?10.3f:6.25f)*traction;
                float k=Math.Min(1/.074f,limit/err), dx=ex*k-ax,dz=ez*k-az;
                float change=Length(dx,dz), stepJerk=(brake?92:72)*h;
                float f=change>stepJerk?stepJerk/change:1;
                ax+=dx*f;az+=dz*f;
                float nx=vx+ax*h,nz=vz+az*h;
                // Only snap when moving toward the requested velocity, never through it.
                if((tx-nx)*ex+(tz-nz)*ez<=0){nx=tx;nz=tz;ax=az=0;}
                vx=nx;vz=nz;
            }
            float v=Length(vx,vz);
            float along=v>.12f?(vx*ax+vz*az)/v:0;
            PitchLoad+=(Math.Max(-1,Math.Min(1,along/7))-PitchLoad)*(1-(float)Math.Exp(-dt*12));
        }
    }
}
