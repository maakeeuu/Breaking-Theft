using System;

namespace ABQ
{
    // One progressive airflow envelope for all driven vehicles. Speed in m/s.
    internal static class VehicleWind
    {
        internal readonly struct Mix
        {
            internal readonly float Gain, Pitch, Cutoff;
            internal Mix(float gain,float pitch,float cutoff)
            {Gain=gain;Pitch=pitch;Cutoff=cutoff;}
        }

        static float Clamp01(float x)=>Math.Max(0,Math.Min(1,x));
        static float Smooth01(float x)
        {
            x=Clamp01(x);
            return x*x*(3-2*x);
        }
        static float Lerp(float a,float b,float x)=>a+(b-a)*x;

        internal static Mix Evaluate(float speed,float cabin,bool motorcycle)
        {
            speed=float.IsNaN(speed)||float.IsInfinity(speed)?0:Math.Abs(speed);
            cabin=motorcycle?0:Clamp01(cabin);
            // The first ramp supplies convincing wind at normal road speeds;
            // the second keeps it evolving beyond highway speed instead of saturating early.
            float airflow=.60f*Smooth01((speed-4f)/31f)+.40f*Smooth01((speed-24f)/54f);
            float cap=motorcycle?.60f:.195f; // compensate for the quieter isolated Ducati wind asset
            float gain=cap*airflow*Lerp(1f,.44f,cabin);
            float pitch=Lerp(.80f,1.30f,airflow);
            float openCutoff=Lerp(2800f,14500f,airflow);
            float enclosedCutoff=Lerp(850f,2550f,airflow);
            return new Mix(gain,pitch,Lerp(openCutoff,enclosedCutoff,cabin));
        }

        internal static Mix Smooth(Mix previous,Mix desired,float dt)
        {
            if(dt<=0)return previous;
            float response=1f-(float)Math.Exp(-(desired.Gain>=previous.Gain?7f:12f)*dt);
            float colour=1f-(float)Math.Exp(-9f*dt);
            float gain=Lerp(previous.Gain,desired.Gain,response);
            if(desired.Gain==0&&gain<.0005f)gain=0;
            return new Mix(gain,Lerp(previous.Pitch,desired.Pitch,colour),Lerp(previous.Cutoff,desired.Cutoff,colour));
        }
    }
}
