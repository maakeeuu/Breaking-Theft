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
        internal static float ReachDrop(float height, float x, float z, float reach)
        {
            float vertical = (float)Math.Sqrt(Math.Max(0, reach * reach - x * x - z * z));
            return Math.Max(0, height - vertical);
        }
    }
}
