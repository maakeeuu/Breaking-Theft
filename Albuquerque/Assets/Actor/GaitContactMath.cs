using System;

namespace ABQ
{
    // Geometry common to the motor-facing contact solver and its offline checks.
    internal static class GaitContactMath
    {
        internal static float TreadTop(float low, float high, float run, float along, int steps)
        {
            if (steps < 1 || run < .001f) return low;
            // Each nosing in author_jesse_interior.py extends 4 mm downhill.
            int index = Math.Min(steps - 1, Math.Max(0, (int)Math.Floor((along + .004f) / run * steps)));
            return low + (high - low) * ((index + 1f) / steps);
        }
        // Last descent step: retain the previous stair cadence only while a
        // surveyed lower tread is immediately behind the controller. No
        // terrain/profile is fabricated by this bound.
        internal static bool PendingDescent(float distance, float actualRise,float rise)
          => distance>0 && distance<=.47f && rise>=.075f &&
             actualRise>=rise*.66f && actualRise<=rise*1.35f;
        internal static float StairCorrectionLimit(bool genericRunout,float depth)
          => genericRunout?Math.Max(.24f,Math.Min(.37f,depth*.94f)):.24f;
        internal static bool CompletedRunout(bool held,int current,int expected,float dwell)
          => held && current==expected && dwell>=.14f;
        // A brief controller-floor transition may leave the capsule unsupported
        // while a previous world-space shoe is still physically on a real tread.
        // This is a visual bridge only; the motor's collision/air state is untouched.
        internal static bool StepDownBridge(float elapsed,float drop,float lateral,float direction,float entrySpeed=0)
          => elapsed>=0 && elapsed<=.105f && drop>=-.035f && drop<=.20f &&
             lateral<=(entrySpeed>2f?.26f:.19f) && direction<-.70f;
        internal static bool RecentRunout(float age,float distance)
          => age>=0 && age<=.30f && distance<=.47f;
        internal static bool Loaded(float cycle, float duty, bool idle) => idle || cycle < duty;
        // A locked shoe is not necessarily fully loaded: weight acceptance and
        // unloading span a real finite interval of the foot's contact phase.
        internal static float ContactLoad(float phase,float duty,bool locked,bool still)
        {
            if(!locked)return 0;
            if(still)return 1;
            float t=phase/Math.Max(.05f,duty);
            float a=Math.Max(0,Math.Min(1,t/.22f)),b=Math.Max(0,Math.Min(1,(1-t)/.24f));
            return .09f+.91f*(a*a*(3-2*a))*(b*b*(3-2*b));
        }
        static float Blend(float a,float b,float x)
        {
            float t=Math.Max(0,Math.Min(1,(x-a)/(b-a)));return t*t*(3-2*t);
        }
        // Compliance along the fixed two-link reach, in metres. Loading permits a
        // little shortening before extension in single support; late ankle roll
        // opens a yielding knee again. Never directly impose a knee angle.
        internal static float StanceReserve(float cycle,float duty,float speed,bool stair)
        {
            if(stair)return .0035f;
            float t=cycle/Math.Max(.05f,duty), moving=Blend(.12f,.9f,speed);
            float accept=Blend(0,.20f,t)*(1-Blend(.25f,.53f,t));
            float release=Blend(.68f,.96f,t);
            float running=Blend(2.1f,4.7f,speed);
            return .0015f+moving*((.014f+.022f*running)*accept+(.0095f+.009f*running)*release);
        }
        // Move only a NOT-YET-PLANTED shoe toward the interior of its real tread.
        // A measured edge is too fragile to rely on with the rolling forefoot.
        internal static float TreadInward(float inside,float depth)
        {
            float margin=Math.Min(.023f,depth*.11f);
            return (float)Math.Max(-.032,Math.Min(.032,Math.Min(depth-margin,Math.Max(margin,inside))-inside));
        }
        // Position of the most uphill permissible *ankle anchor* on a surveyed
        // stair. The complete shoe has to stay behind the NEXT nosing, through
        // heel/ball rocker and toe flex. Downhill overhang is harmless.
        internal static float NativeAnchorUpper(int index,int count,float depth,float face,float lateral,bool jesse)
        {
            if(index<0||index>=count-1)return float.PositiveInfinity;
            // Native full shoe silhouette relative to ankle, plus rocker sweep.
            float fore=jesse?.224f:.225f,heel=jesse?.105f:.103f;
            float extent=(face>=0?fore*face:-heel*face)+.086f*Math.Abs(lateral);
            return (index+1)*depth-.004f-.009f-extent;
        }
        // Inverse geometry, not an amplitude dial. Compensate a free ankle
        // vertically only to enter the *same* two-link reach sphere.
        internal static float SwingLift(float height,float horizontal,float reach)
          => ReachDrop(height,horizontal,0,reach);

        internal static float ReachDrop(float height, float x, float z, float reach)
        {
            float vertical = (float)Math.Sqrt(Math.Max(0, reach * reach - x * x - z * z));
            return Math.Max(0, height - vertical);
        }
    }
}
