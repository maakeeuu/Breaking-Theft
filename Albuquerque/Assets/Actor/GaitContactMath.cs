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
        // Maximum lateral/fore-aft displacement of a NEW shoe measured
        // from the live thigh. A small, speed-dependent yielding budget
        // anticipates compression; a long reach cannot dictate a deep squat.
        internal static float PlacementRadius(float leg,float height,float speed){
            float yield=.030f+.042f*Blend(1.3f,4.8f,speed);
            float h=Math.Max(0,height-yield),r=Math.Max(.05f,leg-.004f);
            return (float)Math.Sqrt(Math.Max(.0225f,r*r-h*h));
        }
        // Prospective receiving support starts in mid swing, where a
        // verified level plane exists farther ahead. By the time the visible
        // free shoe reaches its terminal horizontal extension, the body has
        // already prepared its geometric reach, not suddenly folded down.
        internal static float LandingWeight(float progress,float speed)
          => Blend(.25f,.82f,progress)*Blend(2.15f,3.8f,speed);
        // Fallback when no verified forward support exists: only the actual
        // local sole patch may anticipate contact. No floor beyond an edge.
        internal static float LateLandingWeight(float progress,float speed)
          => Blend(.56f,.92f,progress)*Blend(2.15f,3.8f,speed);
        internal static float ReceivingLiveBlend(float progress)
          => Blend(.68f,.95f,progress);
        internal static float StairLandingWeight(float progress)
          => Blend(.12f,.78f,progress);
        internal static float UnevenLandingWeight(float progress,float speed)
          => Blend(.20f,.83f,progress)*Blend(.22f,.65f,speed);
        // Nonstandard dual-free reposition (not a normal flight phase).
        internal static float InterruptedFlatLandingWeight(float progress)
          => Blend(.28f,.83f,progress);
        // Only a genuinely nearly grounded resting shoe may be recaptured
        // beneath itself, after its current complete sole patch is checked.
        internal static bool CloseIdleSole(float high,float distance)
          => high>=-.005f && high<=.028f && distance<=.043f;
        internal static bool QuietPlantPending(float high,float across,float extra)
          => high>.0055f || across>.013f || extra>.014f && high>.002f;
        // The inverse of the actual native two-segment hinge distances.
        // Zero flex is the sum of the measured thigh and shank lengths.
        internal static float FlexAtReach(float upper,float lower,float span){
            if(upper<=0||lower<=0)return 0;
            double cosine=((double)span*span-(double)upper*upper-(double)lower*lower)/(2.0*upper*lower);
            return (float)(Math.Acos(Math.Max(-1,Math.Min(1,cosine)))*(180.0/Math.PI));
        }
        internal static float ReachAtFlex(float upper,float lower,float flex)
          => (float)Math.Sqrt(Math.Max(0,(double)upper*upper+(double)lower*lower+
             2.0*upper*lower*Math.Cos(flex*Math.PI/180.0)));
        // A quiet free receiving shoe close to extension may still travel
        // the next small reachable arc. The contact remains pending only
        // while the actual sole is clear; this is never an angle clamp on
        // a genuinely seated or already locked leg.
        internal static float ReceivingExtensionFloor(float prior,float target,float high,float dt,float speed){
            if(prior<=3f||prior>35f||target>=prior||speed>=.75f||high<=.0015f||dt<=0)return 0;
            float next=Math.Max(0,prior-160f*Math.Min(.10f,dt));
            return target+.60f<next?next:0;
        }
        // Physically plausible new-contact approach. The previous actual
        // rendered foot velocity informs how far it could travel THIS
        // measured frame; cap high observed spikes so they cannot authorize
        // yet another instantaneous relocation. Existing locked shoes are
        // outside this contract, as is a genuinely already seated sole.
        internal static float FreeApproachSpeed(float speed)
          => 2.6f+2.7f*Blend(1.6f,4.6f,speed);
        internal static float FreeDescentSpeed(float speed)
          => 1.35f+2.0f*Blend(1.6f,4.6f,speed);
        internal static bool PhysicalPlantPending(float high,float across,float extra,float dt,float speed,
            float downVelocity,float planarVelocity)
        {
            float fast=Blend(1.6f,4.6f,speed),t=Math.Max(0,Math.Min(.10f,dt));
            float vertical=.0055f+t*Math.Max(.70f,Math.Min(1.45f+2.05f*fast,downVelocity+1.0f));
            float horizontal=.008f+t*Math.Max(1f,Math.Min(FreeApproachSpeed(speed),planarVelocity+1.3f));
            float reach=.012f+t*(.85f+.85f*fast);
            return high>vertical || across>horizontal || extra>reach&&(high>.004f||across>.010f);
        }
        internal static float PhysicalReceivingWeight(float progress)
          => Blend(.30f,.87f,progress);
        internal static float ReleaseArc(float progress)=>1f-Blend(0,1,progress);
        // Real descent readiness: a newly commanded plant is not a stance
        // while its visible sole remains well above the measured receiving
        // surface or its horizontal location. Small final rollover settles
        // normally, without adding a delay to an established true contact.
        internal static bool AwaitingPhysicalPlant(float high,float across,float extra,bool waiting)
          => high>(waiting?.014f:.025f) || across>(waiting?.026f:.043f) ||
             extra>(waiting?.015f:.025f) && high>.008f;
        internal static float BoundedPreview(float previous,float aim,ref float rate,float dt,bool stair)
        {
            if(dt<=0)return previous;
            if(aim<=previous){rate=0;return aim;}
            float speed=stair?1.25f:1.75f,accel=stair?12f:16f;
            rate=Math.Min(Math.Min(speed,rate+accel*dt),(aim-previous)/dt);
            return Math.Min(aim,previous+rate*dt);
        }
        // Temporary visual continuity only, while a genuine former contact
        // is independently verified on the same solid. Not a motor grounding.
        internal static bool UnevenContactBridge(float age,float drop,float travel,float speed)
          => age>0 && age<=.075f && drop>=-.012f && drop<=.11f &&
             travel<=Math.Max(.12f,Math.Min(.23f,speed*.075f+.025f));
        internal static float SwingSurfaceWeight(float progress,float speed,bool stair,float confidence)
        {
            float free=Blend(.10f,.40f,progress)*(1-Blend(.62f,.91f,progress));
            float mobility=Blend(.15f,3.8f,speed);
            float floor=(stair?.83f:.57f)-.15f*mobility;
            floor*=.76f+.24f*Math.Max(0,Math.Min(1,confidence));
            return 1f-free*(1f-floor);
        }
        internal static bool MatchingRiser(float actual,float reference)
          => reference>=.075f && reference<=.245f && actual>=.075f && actual<=.245f &&
             Math.Abs(actual-reference)<=Math.Max(.021f,.20f*reference);
        // Geometric constraint is hard on acquisition: never float a loaded shoe.
        // On RELEASE the COM accelerates and extends, instead of teleporting to
        // bind height on the frame that the trailing anchor becomes free.
        internal static float ReleaseReach(float previous,float required,ref float rate,float dt)
        {
            if(required>=previous){rate=0;return required;}
            if(dt<=0)return previous;
            const float omega=25f;
            float y=previous-required,v=Math.Min(0,rate),c=v+omega*y;
            float exp=(float)Math.Exp(-omega*dt);
            float next=required+(y+c*dt)*exp;
            rate=(v-omega*c*dt)*exp;
            if(next<=required){rate=0;return required;}
            return Math.Min(previous,next);
        }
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
        // The small quiet reposition is a real separate step: clearance
        // grows for ~0.1s, then the shoe translates while explicitly free,
        // and settles onto the same measured surface. R05's first 19% lift
        // accumulated nearly 50mm across a single 11ms rendered frame.
        internal static float QuietRecoveryLift(float progress)
          => .052f*Blend(0,.37f,progress)*(1f-Blend(.70f,1f,progress));
        internal static float QuietRecoveryTravel(float progress)
          => Blend(.23f,.84f,progress);
        internal static float QuietRecoveryOrigin(float progress)
          => 1f-Blend(.10f,.55f,progress);
        // Only the initial genuine takeoff from a rendered supported pose
        // carries a short local anatomical residual. No airborne anchors.
        internal static float TakeoffCarry(float seconds)
          => 1f-Blend(0,.135f,seconds);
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
