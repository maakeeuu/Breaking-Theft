using System;

namespace ABQ
{
    // At 11 km a continuous pan would show eleven kilometres of desert in a
    // second. Two pieces of the same aerial tracking shot meet inside dust.
    internal readonly struct SwitchFlightTiming
    {
        internal readonly float Duration, Altitude;
        internal readonly bool LongCut;
        readonly float shoulder;
        internal SwitchFlightTiming(float metres)
        {
            float d=Math.Max(0,metres), scale=Smooth(0,650,d);
            Duration=1.65f+.80f*Smooth(0,65,d)+1.35f*scale;
            Altitude=19+31*Smooth(0,70,d)+94*scale;
            LongCut=d>600;
            shoulder=LongCut?Math.Min(.5f,148/d):.5f;
        }
        internal static float Smooth(float a,float b,float x)
        {
            float u=Math.Min(1,Math.Max(0,(x-a)/(b-a)));
            return u*u*(3-2*u);
        }
        static float Pulse(float a,float b,float c,float d,float t)=>Smooth(a,b,t)*(1-Smooth(c,d,t));
        internal static float RoofCover(float t,bool fromRoof,bool toRoof)
            =>Math.Max(fromRoof?Pulse(.042f,.105f,.141f,.202f,t):0,
                       toRoof?Pulse(.80f,.859f,.895f,.953f,t):0);
        internal (float Along,float Lift,float Veil) Sample(float t)
        {
            float lift=Smooth(0,.44f,t)*(1-Smooth(.56f,1,t));
            float along=t<.5f?shoulder*Smooth(.12f,.56f,t):
                1-shoulder*Smooth(.12f,.56f,1-t);
            if(!LongCut)along=Smooth(.14f,.86f,t);
            return (along,lift,LongCut?Pulse(.395f,.489f,.51f,.604f,t):0);
        }
    }
}
