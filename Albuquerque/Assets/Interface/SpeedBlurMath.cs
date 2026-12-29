using System;

namespace ABQ
{
    // Pure speed response for testing independent of Unity or a camera.
    internal static class SpeedBlurMath
    {
        internal static float Target(float metresPerSecond,int intensityPercent)
        {
            if(float.IsNaN(metresPerSecond)||float.IsInfinity(metresPerSecond)||intensityPercent<=0)return 0;
            float t=Clamp01((Math.Abs(metresPerSecond)-10f)/42f);
            return .045f*Clamp01(intensityPercent*.01f)*t*t*(3f-2f*t);
        }
        internal static float Step(float current,float metresPerSecond,int intensityPercent,float dt)
        {
            if(intensityPercent<=0||Math.Abs(metresPerSecond)<.5f||float.IsNaN(metresPerSecond)||float.IsInfinity(metresPerSecond))return 0;
            if(float.IsNaN(current)||float.IsInfinity(current))current=0;
            float target=Target(metresPerSecond,intensityPercent);
            if(float.IsNaN(dt)||float.IsInfinity(dt)||dt<=0)return current;
            float next=current+(target-current)*(1f-(float)Math.Exp(-Math.Min(dt,.1f)*(target>current?4f:7f)));
            return next<.00015f?0:next;
        }
        static float Clamp01(float value)=>Math.Max(0f,Math.Min(1f,value));
    }
}

