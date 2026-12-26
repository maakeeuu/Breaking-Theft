using UnityEngine;

namespace ABQ
{
    internal enum FootContactPhase : byte { Unsupported, HeelStrike, Planted, ToeOff, Swing }
    internal struct FootContactReadout
    {
        internal FootContactPhase Phase;
        internal bool Locked, Supported, Tread;
        internal float FootPhase, Slip, Clearance, TargetError, IKWeight, SupportLoad;
        internal int TreadIndex;
        internal bool RecoveryStep;
        internal Vector3 Target, Actual, SolePoint, SurfaceNormal, TerrainNormal;
        internal Collider Collider;
        internal FootSurfaceKind Surface;
    }
    internal struct MotionSupportReadout
    {
        internal bool Active, MotorGapBridge;
        internal float PelvisOffset, RequiredReachDrop, AppliedReachDrop;
        internal int Rays;
        internal Vector3 CapturePoint;
        internal FootContactReadout Left, Right;
    }

    // Value-in/value-out terrain adapter. No bone, controller, transform, actor or scene
    // writes. The caller retains exclusive ownership of all pose and movement evaluation.
    internal sealed class GaitFootSolver
    {
        sealed class Foot
        {
            internal readonly GaitTerrain.Point[] patch=new GaitTerrain.Point[24];
            internal readonly Vector3[] sole=new Vector3[24];
            internal int sampleCount;
            internal FootContactReadout info;
            internal Collider mount;
            internal Vector3 mountPoint,mountForward,normalVector=Vector3.up,residual,previousTarget,queryAt;
            internal Quaternion queryRotation,shoeRotation;
            internal float cacheTime,rootY,shift;
            internal bool plant,hadPose,loaded,idle,recovery;
            internal bool stairPlan,earlyRelease,arcReady,hasFloor,waiting,contextPreview,quietRecovery,waitQuiet;
            internal int recoveryFrame;
            internal Vector3 waitBase,waitFacing,waitLanding;
            internal bool actualHistory,releaseArc,hingeHistory,hingeOnlyWait;
            internal float actualFlex,receivingFlex;
            internal Vector3 actualVelocity,releaseOrigin;
            internal float releaseAge,releaseDuration;
            internal int releaseFrame;
            internal float liftFromY,landingY,lastSurfaceY;
            internal int arcIndex;
            internal Collider arcFlight;
            internal float earlyLift,landingWeight;
            internal Vector3 landingPoint,stairTouch;
            internal int stairIndex;
            internal float recoveryAge,recoveryDuration;
            internal Vector3 recoveryOrigin,recoveryHeading;
            internal float recoveryPitch,lastPitch,plantTime,contactLoad;
            internal Vector3 actual;
            internal void Reset()
            {
                info=default;mount=null;plant=hadPose=loaded=idle=false;normalVector=Vector3.up;
                residual=Vector3.zero;cacheTime=contactLoad=earlyLift=landingWeight=0;recovery=stairPlan=earlyRelease=arcReady=hasFloor=waiting=contextPreview=quietRecovery=waitQuiet=actualHistory=releaseArc=hingeHistory=hingeOnlyWait=false;receivingFlex=0;
                actualVelocity=Vector3.zero;arcFlight=null;recoveryAge=0;
            }
        }
        // Measured sole/welt extents in rig coordinates. Pivot around the actual shoe,
        // not an assumed ankle at ground height; no change to authored joint axes.
        static readonly Vector3[] Shoe={
            new Vector3(0,-.0995f,.029f), new Vector3(0,-.0995f,-.081f),
            new Vector3(0,-.0824f,.204f), new Vector3(-.044f,-.096f,.045f),new Vector3(.044f,-.096f,.045f),
            new Vector3(-.025f,-.0845f,.194f),new Vector3(.025f,-.0845f,.194f)};
        // Native sole hull from the current VEX FBX lower surface, measured independently
        // for the two rigs. Right is represented here; mirror the X coordinates for left.
        // Preserve the actual raised forefoot rather than sampling a fictitious flat shoe.
        static readonly Vector3[] WalterStairShoe={
            new(-.0571f,-.0995f,-.0633f),new(.0502f,-.0995f,-.0633f),new(-.0093f,-.0995f,-.0809f),
            new(-.0500f,-.0995f,-.0038f),new(.0580f,-.0995f,-.0038f),new(-.0248f,-.0995f,.0276f),new(.0327f,-.0995f,.0276f),
            // End of the deep heel block, its actual bevel, then the
            // first raised outsole ring. On a 204.7 mm tread the old proxy
            // jumped from z=.0276 to .1013: intermediate vertices could
            // touch the next real top while ALL proxy heel rays missed.
            new(.00333f,-.09950f,.02896f),new(-.01746f,-.09579f,.03158f),
            new(.02532f,-.09579f,.03158f),new(.00367f,-.09579f,.03193f),
            new(-.04749f,-.08243f,.06089f),new(.07132f,-.08243f,.06089f),
            new(-.0418f,-.0824f,.1013f),new(.0747f,-.0824f,.1013f),new(-.0274f,-.0824f,.1602f),new(.0711f,-.0824f,.1602f),
            new(-.0158f,-.0824f,.1843f),new(.0622f,-.0824f,.1843f),new(.0234f,-.0824f,.2035f)};
        static readonly Vector3[] JesseStairShoe={
            new(-.0442f,-.0985f,-.0636f),new(.0323f,-.0985f,-.0667f),new(.0025f,-.0978f,-.0837f),
            new(-.0529f,-.0985f,-.0346f),new(.0507f,-.0995f,.020f),new(-.0464f,-.0984f,.0296f),new(.0564f,-.0971f,.0435f),
            new(-.0440f,-.0945f,.0699f),new(.0716f,-.0925f,.0909f),new(-.0456f,-.0892f,.1243f),new(.0772f,-.0890f,.1259f),
            new(-.0417f,-.0847f,.1495f),new(.0760f,-.0868f,.1494f),new(-.0264f,-.0835f,.1828f),new(.0670f,-.0813f,.1845f),new(.0024f,-.0810f,.2079f)};
        readonly Foot left=new Foot(),right=new Foot();
        float heldReach,reachRate,previewRate;
        bool interruptedFlat;
        readonly GaitTerrain terrain=new GaitTerrain();
        int submitted=-1,lastFrame=-2;
        bool grounded,skin;
        float dt,pelvisY,pitch,roll,bridgeAge,bridgeEntrySpeed,filteredFloor,floorRate,stairBlend,hipSide;
        bool floorInitial;
        Vector3 bridgeOrigin;
        Vector3 lastRoot,bias,velocity,correctionStep;
        Transform root;
        MotionSupportReadout info;
        internal GaitStairInfo CurrentStairs {get;private set;}
        // The lowest shoe may remain on its real tread for a short part of the
        // now-flat gait. A finished runout is not a request to discard that
        // world anchor if the capsule drops through the final centimetres.
        Foot exitFoot;
        Collider exitCollider;
        Vector3 exitOrigin,exitUphill;
        float exitAt=-1,exitPlantTime;
        void ClearExit(){exitFoot=null;exitCollider=null;exitAt=-1;}
        bool RecentExit(Vector3 here)
        {
            return exitFoot!=null && exitCollider && exitFoot.info.Locked &&
                exitFoot.info.Collider==exitCollider &&
                exitFoot.plantTime==exitPlantTime &&
                GaitContactMath.RecentRunout(Time.time-exitAt,Flat(here-exitOrigin).magnitude);
        }
        int sensedFrame=-2,latestTread,stairDir;
        bool treadSequence;
        float lastSense;
        Vector3 sensedPosition,sensedDirection;
        internal GaitStairInfo StairsAt(Transform controller,Vector3 desired)
        {
            var p=controller.position;var d=Flat(desired).normalized;
            if(Time.frameCount==sensedFrame)return CurrentStairs;
            // Flat ground doesn't need a full staircase scan every render frame.
            // Distance and heading invalidation retain immediate approach sensing.
            if(!CurrentStairs.Valid && Time.time-lastSense<.065f &&
                (p-sensedPosition).sqrMagnitude<.045f*.045f &&
                (d-sensedDirection).sqrMagnitude<.045f) return CurrentStairs;
            sensedFrame=Time.frameCount;lastSense=Time.time;sensedPosition=p;sensedDirection=d;
            var old=CurrentStairs;CurrentStairs=terrain.Sense(p,d,old);
            if(CurrentStairs.Runout)
            {
                var final=GaitContactMath.CompletedRunout(left.info.Locked,left.info.TreadIndex,CurrentStairs.ExitTread,Time.time-left.plantTime)?left:
                    GaitContactMath.CompletedRunout(right.info.Locked,right.info.TreadIndex,CurrentStairs.ExitTread,Time.time-right.plantTime)?right:null;
                if(final!=null)
                {
                    exitFoot=final;exitCollider=final.info.Collider;exitPlantTime=final.plantTime;
                    exitAt=Time.time;exitOrigin=p;exitUphill=CurrentStairs.Uphill;
                    // Truly return to flat stride and speed; only the specific
                    // already-loaded last physical shoe can use the exit token.
                    CurrentStairs=default;
                }
            }
            else if(CurrentStairs.Valid)ClearExit();
            if(exitFoot!=null && !RecentExit(p))ClearExit();
            if(!CurrentStairs.Valid||!old.Valid || CurrentStairs.Mapped!=old.Mapped ||
               Vector3.Dot(CurrentStairs.Uphill,old.Uphill)<.96f ||
               Mathf.Abs(CurrentStairs.Depth-old.Depth)>.03f ||
               Flat(CurrentStairs.Start-old.Start).sqrMagnitude>.04f)
            {treadSequence=false;left.stairPlan=right.stairPlan=false;}
            return CurrentStairs;
        }
        // Aim the leading support point at the next *individual* tread, rather than
        // applying a height correction after a regular long stride. Walking uses
        // one step per tread; the motor's measured depth cadence keeps reach bounded.
        Vector3 StairWish(Foot f,Vector3 authored,Vector3 heading,float shift,float speed,bool loaded,float swing)
        {
            var stair=CurrentStairs;
            // Travel and shoe facing are distinct for a backwards or aiming
            // actor: sequence by actual intended ascent/descent, but choose the
            // shoe's heel/toe witness according to the turned shoe itself.
            var travel=sensedDirection.sqrMagnitude>.12f?sensedDirection:Flat(velocity).normalized;
            float axial=Vector3.Dot(travel,stair.Uphill);
            if(!stair.Valid || speed<.14f || Mathf.Abs(axial)<.7f)
            {if(!f.plant)f.stairPlan=false;return authored;}
            int dir=axial>0?1:-1;
            if(stairDir!=dir){stairDir=dir;treadSequence=false;left.stairPlan=right.stairPlan=false;}
            if(f.plant)return authored;
            // Going uphill put the ball/toe on the tread and let the heel overhang
            // downhill on narrow steps. Downhill the heel takes the upper tread;
            // the toe may overhang downhill without entering the next riser.
            float face=Vector3.Dot(heading,stair.Uphill);
            float witness=face>.40f?.16f:face<-.40f?-.067f:.03f;
            var point=authored+heading*(witness-shift);
            float along=Vector3.Dot(point-stair.Start,stair.Uphill);
            if(stair.Mapped&&(along<-.06f||along>stair.Run+.06f)) {f.stairPlan=false;return authored;}
            int candidate=stair.IndexAt(point);
            if(stair.Mapped)candidate=Mathf.Clamp(candidate,0,stair.Count-1);
            if(!f.stairPlan)
            {
                if(treadSequence)
                {
                    int next=latestTread+dir;
                    // During entry/exit or a stationary turn retain the last real
                    // tread if the leading step is already beyond the flight.
                    if(!stair.Mapped || (next>=0 && next<stair.Count))
                        candidate=next;
                }
                f.stairIndex=candidate;f.stairPlan=true;
            }
            float aim=(f.stairIndex+(dir>0?.66f:.58f))*stair.Depth;
            float limit=GaitContactMath.StairCorrectionLimit(stair.Runout&&!stair.Mapped,stair.Depth);
            float correction=aim-along;
            if(stair.Discrete){
                // The old ball witness sat at 66% of a tread, but the complete
                // toe could extend beyond the next nosing in Basement. Limit the
                // invariant ankle anchor by the native whole-shoe roll envelope.
                float max=NativeAnchorUpper(stair,f.stairIndex,heading);
                float anchorAlong=Vector3.Dot(authored-heading*shift-stair.Start,stair.Uphill);
                // On an uphill-only forefoot plant the rear block is
                // hanging OFF the tread. Keep the end of that real heel
                // clear of the downhill nosing through rollover; do not
                // alternate support between two shoe levels millimetres
                // apart in plan and roughly 20 mm apart vertically.
                if(dir>0 && face>.85f && !skin && stair.Depth<.245f && f.stairIndex<stair.Count-1)
                {
                    float heelEnd=.033f*face+.060f*Mathf.Abs(Vector3.Dot(Vector3.Cross(Vector3.up,heading),stair.Uphill));
                    float lowerNose=stair.Depth*f.stairIndex-.004f;
                    max=Mathf.Min(max,lowerNose-heelEnd-.006f);
                }
                correction=Mathf.Min(correction,max-anchorAlong);
            }
            // The unblended aimed receiving ankle is for body anticipation
            // only. The shoe itself still obeys its original per-tread
            // correction envelope and ray-verified touchdown.
            f.stairTouch=authored+stair.Uphill*correction;
            correction=Mathf.Clamp(correction,-limit,limit);
            // Smoothly introduce the new contact during swing. At touchdown the
            // exact per-tread placement is stable in world space.
            float w=loaded?1f:Mathf.SmoothStep(0,1,Mathf.InverseLerp(.16f,.80f,swing));
            return authored+stair.Uphill*(correction*w);
        }
        void BeginRecovery(Foot f,Vector3 destination,Vector3 oldDirection,float pitchNow,bool quiet)
        {
            f.recovery=true;f.recoveryAge=0;f.recoveryOrigin=f.actual;
            f.recoveryHeading=oldDirection;f.recoveryPitch=f.lastPitch;
            f.quietRecovery=quiet && !CurrentStairs.Valid && f.info.Supported &&
                f.info.TerrainNormal.y>.997f && Mathf.Abs(f.info.SolePoint.y-lastRoot.y)<.024f;
            f.recoveryFrame=Time.frameCount;
            float distance=Flat(destination-f.actual).magnitude;
            f.recoveryDuration=f.quietRecovery?Mathf.Clamp(.25f+distance*.21f,.25f,.36f):
                Mathf.Clamp(.18f+distance*.23f,.18f,.31f);
            f.plant=false;f.mount=null;f.residual=Vector3.zero;f.releaseArc=false;
        }
        internal MotionSupportReadout Snapshot=>lastFrame==Time.frameCount?info:default;
        internal void Submit(bool hasSupport,int frame){grounded=hasSupport;submitted=frame;}
        internal void Reset()
        {
            submitted=-1;lastFrame=-2;grounded=false;pelvisY=pitch=roll=bridgeAge=stairBlend=hipSide=floorRate=0;floorInitial=false;heldReach=reachRate=previewRate=0;interruptedFlat=false;
            bias=velocity=correctionStep=Vector3.zero; info=default; left.Reset();right.Reset();ClearExit();CurrentStairs=default;treadSequence=false;sensedFrame=-2;lastSense=-1;
        }
        bool VerifiedStairPlant(Foot f,Vector3 here)
        {
            if(!f.plant || !f.mount || !f.info.Locked || !f.info.Collider)return false;
            var point=f.info.SolePoint;
            if(Flat(point-here).sqrMagnitude>.64f*.64f||Mathf.Abs(point.y-here.y)>.28f)return false;
            var h=terrain.Sample(point,here.y);
            // Verifying the original actual contact prevents a stale collider
            // reference or a nearby floor from authorizing a false lock.
            return h.Valid && h.collider==f.info.Collider &&
                Mathf.Abs(h.position.y-point.y)<.018f && h.normal.y>.93f;
        }
        internal bool Begin(Transform controller,bool nowSkin,bool eligible,float deltaTime)
        {
            int frame=Time.frameCount;
            if(submitted!=frame || !eligible || deltaTime<=0){Reset();return false;}
            submitted=-1;root=controller;dt=deltaTime;
            var here=root.position;
            bool discontinuity=lastFrame!=frame-1 || skin!=nowSkin || (here-lastRoot).sqrMagnitude>3.0625f;
            terrain.Rays=0;
            bool bridge=false;
            if(!grounded)
            {
                if(bridgeAge<=0)
                {
                    bridgeOrigin=lastRoot;
                    // Sample the prior collision-resolved movement, not held
                    // sprint input or desired speed on a blocked platform.
                    bridgeEntrySpeed=Flat(velocity).magnitude;
                }
                bridgeAge+=dt;
                // Only a known sequence of real generic steps in descent is
                // eligible. It must still have a real limb contact. No condition
                // changes the controller, velocity, gravity, jump or collision.
                bool measuredFlight=CurrentStairs.Valid && (!CurrentStairs.Mapped||CurrentStairs.Discrete);
                bool measuredExit=!CurrentStairs.Valid && RecentExit(here);
                var uphill=measuredFlight?CurrentStairs.Uphill:exitUphill;
                bridge=!discontinuity && (measuredFlight||measuredExit) &&
                    GaitContactMath.StepDownBridge(bridgeAge,bridgeOrigin.y-here.y,
                    Flat(here-bridgeOrigin).magnitude,Vector3.Dot(sensedDirection,uphill),bridgeEntrySpeed) &&
                    (measuredFlight?(VerifiedStairPlant(left,here)||VerifiedStairPlant(right,here)):
                        VerifiedStairPlant(exitFoot,here));
                if(!bridge && !discontinuity && !measuredFlight && !measuredExit &&
                   GaitContactMath.UnevenContactBridge(bridgeAge,bridgeOrigin.y-here.y,
                      Flat(here-bridgeOrigin).magnitude,bridgeEntrySpeed)){
                    bool RealClose(Foot f)=>f.info.Locked && f.info.Supported &&
                        (f.info.TerrainNormal.y<.997f || Mathf.Abs(f.info.SolePoint.y-lastRoot.y)>.024f) &&
                        VerifiedStairPlant(f,here);
                    // A non-jumping capsule can leave an uneven edge for
                    // one short physics frame while an actual trailing sole
                    // has not left its solid. Preserve that contact, never
                    // manufacture grounded/air state for the motor.
                    bridge=RealClose(left)||RealClose(right);
                }
                if(!bridge){Reset();return false;}
            }
            else bridgeAge=0;
            if(discontinuity)
            {
                var fresh=CurrentStairs;var freshFrame=sensedFrame;Reset();
                if(freshFrame==frame){CurrentStairs=fresh;sensedFrame=frame;}
            }
            else velocity=Vector3.Lerp(velocity,(here-lastRoot)/dt,1-Mathf.Exp(-dt*12f));
            skin=nowSkin;lastRoot=here;lastFrame=frame;
            // A reorientation/reposition can temporarily override one leg's
            // nominal phase while the other completes its own swing. Use
            // the previous true contact state for BOTH limb evaluations:
            // this is not the ordinary double-flight phase of running.
            interruptedFlat=!CurrentStairs.Valid && !left.plant && !right.plant &&
                (left.recovery||right.recovery||left.waiting||right.waiting);
            info=new MotionSupportReadout{Active=true,MotorGapBridge=bridge};return true;
        }
        static Vector3 Flat(Vector3 v){v.y=0;return v;}
        static float RollShift(float degrees)
        {
            float a=degrees*Mathf.Deg2Rad,s=Mathf.Sin(a);
            return (s>0?.204f:-.081f)*(1-Mathf.Cos(a))+.089f*s;
        }
        float NativeAnchorUpper(GaitStairInfo stair,int index,Vector3 facing)
        {
            return GaitContactMath.NativeAnchorUpper(index,stair.Count,stair.Depth,
                Vector3.Dot(facing,stair.Uphill),Vector3.Dot(Vector3.Cross(Vector3.up,facing),stair.Uphill),skin);
        }
        Vector3 NativeTouchdown(Vector3 ankle,Vector3 facing,float shoePitch,GaitStairInfo stair,int index)
        {
            float max=NativeAnchorUpper(stair,index,facing);
            float along=Vector3.Dot(ankle-facing*RollShift(shoePitch)-stair.Start,stair.Uphill);
            return ankle+stair.Uphill*Mathf.Clamp(max-along,-.085f,0f);
        }
        static float TreadMargin(GaitTerrain.Point h)
        {
            if(!h.stair.Discrete)return .03f;
            float inside=Vector3.Dot(h.position-h.stair.Start,h.stair.Uphill)-h.stair.Depth*h.stair.Index+.004f;
            return Mathf.Min(inside,h.stair.Depth+.004f-inside);
        }
        void PrepareSole(Foot f,bool isLeft,bool detailed,float pitch)
        {
            var shape=detailed?(skin?JesseStairShoe:WalterStairShoe):Shoe;
            f.sampleCount=shape.Length;
            // Same small metatarsal extension as the skin helper. This is measured
            // sole geometry; no invented collider height or symmetry in the ankle.
            float flex=Mathf.Clamp(pitch-4,0,18)*.48f;
            var rotation=Quaternion.Euler(-flex,0,0);
            for(int i=0;i<shape.Length;i++)
            {
                var v=shape[i];if(detailed && isLeft)v.x=-v.x;
                if(detailed && flex>.001f){
                    var pivot=new Vector3(v.x,-.0565f,.119f);
                    float w=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.074f,.170f,v.z));
                    v=Vector3.Lerp(v,pivot+rotation*(v-pivot),w);
                }
                f.sole[i]=v;
            }
        }
        internal static bool CanHold(Collider surface)=>surface && surface.enabled &&
            !surface.isTrigger && surface.gameObject.activeInHierarchy;

        void QuerySole(Foot f,Vector3 position,Quaternion rotation)
        {
            for(int i=0;i<f.sampleCount;i++)f.patch[i]=terrain.Sample(position+rotation*f.sole[i],lastRoot.y);
            f.cacheTime=.085f;f.queryAt=position;f.queryRotation=rotation;f.rootY=lastRoot.y;
        }
        int ResolveSole(Foot f,Quaternion shoeRotation,out float floorY)
        {
            floorY=float.NegativeInfinity;int index=-1;float margin=-10f;
            int first=-1; for(int i=0;i<f.sampleCount;i++)if(f.patch[i].Valid){first=i;break;}
            if(first<0)return -1;
            var primary=f.patch[first];
            for(int i=0;i<f.sampleCount;i++)
            {
                var point=f.patch[i];if(!point.Valid)continue;
                // The articulated outsole can straddle two treads; take every
                // actual same-flight solid, even when the heel is on the lower pad.
                if(Mathf.Abs(point.position.y-primary.position.y)>.245f && !point.stair.Discrete)continue;
                float height=point.position.y-(shoeRotation*f.sole[i]).y,m=TreadMargin(point);
                if(height>floorY+.0015f || Mathf.Abs(height-floorY)<=.0015f && m>margin){index=i;margin=m;}
                floorY=Mathf.Max(floorY,height);
            }
            return index;
        }
        internal Vector3 Adapt(bool isLeft, Vector3 authoredLocal,float restY,float footPitch,float cycle,
            float duty,float speed,float weight,out Quaternion tilt,Vector3 hipLocal=default,float span=0,
            float receiving=0,Vector3 localTravel=default,float upper=0,float lower=0)
        {
            var f=isLeft?left:right;var other=isLeft?right:left;
            f.landingWeight=0;f.contextPreview=false;f.receivingFlex=0;
            var heading=root.forward;float keyedPitch=footPitch;
            // A narrow ascending tread supports the forefoot; a road-style
            // negative heel strike would lower the heel onto the nosing.
            // Horizontal anchor and angular shoe share exactly the same rocker.
            var flightNow=CurrentStairs;
            float narrow=flightNow.Discrete?Mathf.InverseLerp(.265f,.205f,flightNow.Depth):0;
            float climbing=flightNow.Discrete?Mathf.InverseLerp(.55f,.90f,Vector3.Dot(sensedDirection,flightNow.Uphill)):0;
            float aligned=flightNow.Discrete?Mathf.InverseLerp(.75f,.97f,Vector3.Dot(heading,flightNow.Uphill)):0;
            if(footPitch<0)footPitch*=1f-narrow*climbing*aligned;
            float shift=RollShift(footPitch);
            bool idle=speed<.035f && weight<.18f;
            bool loaded=GaitContactMath.Loaded(cycle,duty,idle);
            bool descend=flightNow.Valid && Vector3.Dot(sensedDirection,flightNow.Uphill)<-.55f;
            // Do not retain a stale airborne receiving point indefinitely
            // if the motor has gone past it or the player turned away.
            if(f.waiting && (Flat(f.waitBase-lastRoot).sqrMagnitude>.58f*.58f ||
                Vector3.Dot(f.waitFacing,heading)<.25f)){
                f.waiting=f.waitQuiet=f.hingeOnlyWait=false;f.stairPlan=false;
            }
            if(f.waiting)loaded=true; // attempt actual receiving contact, not a fictional clock lock
            float swingCase=Mathf.Clamp01((cycle-duty)/Mathf.Max(.08f,1-duty));
            var authored=root.TransformPoint(authoredLocal);
            var nominalHip=root.TransformPoint(hipLocal);
            bool levelPlace=span>.25f && !CurrentStairs.Valid && !idle && !f.recovery &&
                speed>.11f && (!f.info.Supported ||
                    (f.info.SurfaceNormal.y>.975f && Mathf.Abs(f.info.SolePoint.y-lastRoot.y)<.06f));
            if(!loaded || !levelPlace)f.earlyRelease=false;
            if(f.earlyRelease)loaded=false;
            var held=authored-heading*shift;
            var facing=heading;
            // A disabled pane or platform must not hold an idle foot for the
            // remaining cache window. Resolve the actual support in this frame.
            if(f.plant && !CanHold(f.mount))
            {
                f.plant=false;f.mount=null;f.cacheTime=0;
                if(f.hadPose)f.residual=f.previousTarget-authored;
            }
            if(f.plant && f.mount)
            {
                held=f.mount.transform.TransformPoint(f.mountPoint);
                facing=Flat(f.mount.transform.TransformDirection(f.mountForward)).normalized;
                bool reach=Flat(held-(authored-heading*shift)).sqrMagnitude>(idle?.18f*.18f:.46f*.46f);
                bool yaw=Vector3.Dot(facing,heading)<(idle?.93f:.55f);
                bool partnerWillBear=other.plant && other.info.Locked && !other.recovery &&
                    GaitContactMath.Loaded(Mathf.Repeat(cycle+.5f,1),duty,idle);
                var track=nominalHip-(held+facing*shift);
                float bodyNeed=levelPlace?GaitContactMath.ReachDrop(nominalHip.y-f.actual.y,track.x,track.z,span-.0035f):0;
                // Stale double support at a start could drag Jesse's pelvis
                // down 178 mm. Hand off to the real opposite sole instead
                // of waiting for an unrelated clock to free the trailing one.
                if(levelPlace && partnerWillBear && loaded && Time.time-f.plantTime>.07f &&
                   bodyNeed>Mathf.Lerp(.041f,.076f,Mathf.InverseLerp(.9f,4.2f,speed)) &&
                   Vector3.Dot(Flat(velocity).normalized,Flat(nominalHip-held))>.11f){
                    f.earlyRelease=true;loaded=false;
                }
                bool finish=(reach||yaw)&&loaded;
                // At a stop, never switch both soles to a new idle pose instantaneously.
                // Keep one true stance while the other lifts and finds its new support.
                if(finish && !other.recovery && !other.waiting && f.hadPose)BeginRecovery(f,authored,facing,footPitch,idle);
                else if(!loaded)
                {
                    if((other.recovery || other.waiting) && speed<.9f)loaded=true; // existing stance protects the one recovery step
                    else {f.plant=false;f.stairPlan=false;}
                }
            }
            else f.plant=false;
            if(!f.plant && !f.recovery && idle && f.hadPose && !f.loaded &&
               Flat(f.actual-authored).sqrMagnitude>.035f*.035f && !other.recovery)
                BeginRecovery(f,authored,heading,footPitch,idle);
            // A release can occur INSIDE this update. Use the same free
            // placement candidate when seeding the residual at release as on
            // the following swing frame. R01 previously seeded against the
            // unclamped target then shifted the knee 104mm one frame later.
            // An unweighted leg can place the next foot closer, rather than
            // asking the torso to fall to an unreachable target after contact.
            // Limit only the excess horizontal reach; retain natural authored
            // steps within that envelope. Never slide an established plant.
            if(levelPlace && !f.plant){
                float halfStride=GaitContactMath.PlacementRadius(span,nominalHip.y-lastRoot.y-restY,speed);
                var dx=Flat(authored-nominalHip);
                authored+=Vector3.ClampMagnitude(dx,halfStride)-dx;
            }
            // The authored next placement follows the measured stair cadence.
            if(!f.plant && !f.waiting)authored=StairWish(f,authored,heading,shift,speed,loaded,swingCase);
            if(!f.plant && f.loaded && !loaded && f.hadPose){
                f.residual=Flat(f.previousTarget-authored);
                float from=f.residual.magnitude;
                if(!CurrentStairs.Valid && !f.recovery && speed<2.15f && from>.105f){
                    // Large actual trailing-anchor residuals represent a
                    // distinct release arc, not a 17/s exponential impulse.
                    // Start exactly at the rendered release point.
                    f.releaseOrigin=f.residual-correctionStep*Mathf.Sin(Mathf.PI*swingCase);
                    f.releaseDuration=Mathf.Clamp(.11f+from*.23f,.13f,.20f);
                    f.releaseAge=0;f.releaseFrame=Time.frameCount;f.releaseArc=true;
                }else f.releaseArc=false;
                f.liftFromY=f.lastSurfaceY;f.arcReady=false;
            }
            if(loaded || !CurrentStairs.Valid){f.arcReady=false;f.arcFlight=null;}
            if(!loaded && f.stairPlan && !f.recovery && CurrentStairs.Valid &&
               (f.arcFlight!=CurrentStairs.Collider || f.arcIndex!=f.stairIndex)){
                // One additional actual top sample per target change, not a
                // baked flight height. Prepare vertical motion BEFORE the toe's
                // ray crosses a riser. No root/plant/survey geometry changes.
                var st=CurrentStairs;f.arcReady=false;f.arcFlight=st.Collider;f.arcIndex=f.stairIndex;
                float loc=Vector3.Dot(authored-st.Start,st.Uphill);
                var at=authored+st.Uphill*((f.stairIndex+.5f)*st.Depth-loc);
                var landing=terrain.Sample(at,lastRoot.y);
                if(landing.Valid && landing.normal.y>.98f && st.IndexAt(landing.position)==f.stairIndex &&
                   (!st.Discrete || landing.stair.Discrete && landing.stair.Collider==st.Collider && landing.stair.Index==f.stairIndex) &&
                   f.hadPose && f.hasFloor && Mathf.Abs(landing.position.y-f.lastSurfaceY)<.51f){
                    f.landingY=landing.position.y;f.arcReady=true;
                }
            }
            if(f.releaseArc && !loaded && !f.recovery){
                if(f.releaseFrame!=Time.frameCount)f.releaseAge+=dt;
                f.residual=f.releaseOrigin*GaitContactMath.ReleaseArc(f.releaseAge/f.releaseDuration);
                if(f.releaseAge>=f.releaseDuration)f.releaseArc=false;
            }else{
                f.releaseArc=false;
                f.residual*=Mathf.Exp(-dt*17f);
            }
            float recoveryU=0, recoveryLift=0;
            var query=f.plant?held+facing*shift:authored+f.residual;
            float actualPitch=footPitch;
            if(f.recovery)
            {
                // Three continuous stages: vertical unloading, translate and orient
                // only while airborne, then a short settle. No ground-plane lerp.
                // Evaluate the newly started recovery exactly at its
                // rendered origin. Thereafter use this frame's time rather
                // than releasing a preceding long frame's accumulated lift.
                if(f.quietRecovery && f.recoveryFrame!=Time.frameCount)f.recoveryAge+=dt;
                recoveryU=Mathf.Clamp01(f.recoveryAge/f.recoveryDuration);
                float horizontal=f.quietRecovery?GaitContactMath.QuietRecoveryTravel(recoveryU):
                    Mathf.SmoothStep(0,1,Mathf.InverseLerp(.19f,.81f,recoveryU));
                facing=Vector3.Slerp(f.recoveryHeading,heading,horizontal).normalized;
                if(facing.sqrMagnitude<.1f)facing=heading;
                query=Vector3.Lerp(f.recoveryOrigin,authored,horizontal);
                recoveryLift=f.quietRecovery?GaitContactMath.QuietRecoveryLift(recoveryU):
                    (.068f+(CurrentStairs.Valid?CurrentStairs.Rise*.22f:0))*Mathf.SmoothStep(0,1,
                    Mathf.Min(Mathf.InverseLerp(0,.19f,recoveryU),Mathf.InverseLerp(1,.81f,recoveryU)));
                actualPitch=Mathf.Lerp(f.recoveryPitch,footPitch,horizontal);
                // Only finish once the prior rendered sole is at the destination.
                // A nominal phase cannot re-lock a shoe before the recovery lands.
                loaded=recoveryU>=1;
                if(!f.quietRecovery)f.recoveryAge+=dt;
            }
            else if(!loaded)query+=correctionStep*Mathf.Sin(Mathf.PI*swingCase);
            if(loaded && !f.plant && CurrentStairs.Discrete && f.stairPlan && !f.waiting)
                query=NativeTouchdown(query,facing,actualPitch,CurrentStairs,f.stairIndex);
            if(f.waiting){
                facing=f.waitFacing;
                query=f.waitBase+facing*RollShift(actualPitch);
            }
            else if(descend && !f.plant && f.hadPose){
                // Direction reversal may reselect a physical lower tread while
                // the shoe is airborne. Change only that free shoe's travel:
                // never drag a planted anchor or leap a tenth of a metre in
                // a 4 ms frame solely because the nominal stair plan changed.
                var d=Flat(query-f.actual);
                query+=Vector3.ClampMagnitude(d,dt*Mathf.Lerp(2.0f,3.8f,Mathf.InverseLerp(.6f,2f,speed)))-d;
            }
            var basis=Quaternion.LookRotation(facing.sqrMagnitude>.8f?facing:heading,Vector3.up);
            var gait=Quaternion.Euler(actualPitch,0,0);
            var probeRot=Quaternion.FromToRotation(Vector3.up,f.normalVector)*basis*gait;
            int previousCount=f.sampleCount;
            bool detailed=CurrentStairs.Discrete || f.info.Tread && f.info.Collider && f.info.Collider.TryGetComponent<JesseTreadSupport>(out _);
            PrepareSole(f,isLeft,detailed,actualPitch);
            f.cacheTime-=dt;
            // Quiet static surfaces: at most 85 ms of reuse. Walking, turning, root
            // height change or a moving rigidbody invalidate the patch immediately.
            bool reuse=idle && f.idle && f.plant && f.mount && !f.mount.attachedRigidbody &&
                previousCount==f.sampleCount && f.cacheTime>0 && Flat(f.queryAt-query).sqrMagnitude<.000006f &&
                Mathf.Abs(f.rootY-lastRoot.y)<.002f && Quaternion.Angle(f.queryRotation,probeRot)<.5f;
            if(!reuse)QuerySole(f,query,probeRot);
            int first=ResolveSole(f,probeRot,out _);
            f.info=default;f.info.FootPhase=cycle;f.contactLoad=0;
            int index=first;
            float floorY=float.NegativeInfinity;
            tilt=Quaternion.identity;
            if(first>=0)
            {
                var boundedNormal=Vector3.RotateTowards(Vector3.up,f.patch[first].normal,28f*Mathf.Deg2Rad,0f);
                f.normalVector=Vector3.Slerp(f.normalVector,boundedNormal,1f-Mathf.Exp(-dt*(loaded?24f:12f))).normalized;
                var worldTilt=Quaternion.FromToRotation(Vector3.up,f.normalVector)*basis;
                tilt=Quaternion.Inverse(root.rotation)*worldTilt*Quaternion.Euler(actualPitch-keyedPitch,0,0);
                f.shoeRotation=worldTilt*gait;
                if(Quaternion.Angle(probeRot,f.shoeRotation)>.60f)QuerySole(f,query,f.shoeRotation);
                // The resampled footprint can miss a narrow ledge completely.
                // Its old index no longer identifies a valid mount.
                index=ResolveSole(f,f.shoeRotation,out floorY);
            }
            if(index<0)
            {
                if(f.plant && f.hadPose)f.residual=f.previousTarget-authored;
                f.plant=false;f.mount=null;
                if(f.waiting){f.waiting=f.waitQuiet=f.hingeOnlyWait=false;f.stairPlan=false;}
                f.releaseArc=false;
                f.residual=Vector3.ClampMagnitude(f.residual,.22f)*Mathf.Exp(-dt*18f);
                f.normalVector=Vector3.Slerp(f.normalVector,Vector3.up,1f-Mathf.Exp(-dt*17f));
                tilt=Quaternion.Inverse(root.rotation)*Quaternion.FromToRotation(Vector3.up,f.normalVector)*basis;
                f.info.Phase=FootContactPhase.Unsupported;f.info.Target=authored+f.residual;
                f.previousTarget=f.info.Target;f.idle=idle;f.loaded=loaded;f.hadPose=true;
                return root.InverseTransformPoint(f.info.Target);
            }
            var patch=f.patch[index];
            if(loaded && !f.plant && detailed && patch.stair.Discrete && !f.waiting)
            {
                // Only a new touchdown can move. Keep its actual support witness
                // inside the surveyed top, away from a fragile millimetre of nosing.
                var flight=patch.stair;
                float inside=Vector3.Dot(patch.position-flight.Start,flight.Uphill)-flight.Depth*flight.Index;
                float correction=GaitContactMath.TreadInward(inside,flight.Depth);
                if(Mathf.Abs(correction)>.003f)
                {
                    var proposed=NativeTouchdown(query+flight.Uphill*correction,facing,actualPitch,flight,flight.Index);
                    QuerySole(f,proposed,f.shoeRotation);
                    int test=ResolveSole(f,f.shoeRotation,out float proposedY);
                    if(test>=0 && f.patch[test].stair.Discrete && f.patch[test].stair.Collider==flight.Collider && f.patch[test].stair.Index==flight.Index)
                    {query=proposed;index=test;floorY=proposedY;patch=f.patch[index];}
                    else {QuerySole(f,query,f.shoeRotation);index=ResolveSole(f,f.shoeRotation,out floorY);patch=f.patch[index];}
                }
            }
            bool levelReceiver=!CurrentStairs.Valid && patch.normal.y>.997f &&
                Mathf.Abs(patch.position.y-lastRoot.y)<.025f;
            bool quietReceive=false;
            // At a halt a nearly landed free shoe need not teleport its
            // final 25 mm to a symmetric bind stance. Resurvey the real
            // slab under its ACTUAL x/z, with the current shoe orientation.
            // Retain that legitimate asymmetric stance if its solid agrees.
            if(idle && levelReceiver && loaded && !f.plant && !f.recovery && !f.waiting && f.hadPose &&
               GaitContactMath.CloseIdleSole(f.actual.y-floorY,Flat(f.actual-query).magnitude)){
                var at=new Vector3(f.actual.x,query.y,f.actual.z);
                QuerySole(f,at,f.shoeRotation);
                int physical=ResolveSole(f,f.shoeRotation,out float physicalY);
                if(physical>=0 && f.patch[physical].collider==patch.collider &&
                   f.patch[physical].normal.y>.997f && Mathf.Abs(f.patch[physical].position.y-patch.position.y)<.012f){
                    query=at;index=physical;floorY=physicalY;patch=f.patch[index];quietReceive=true;
                }else{QuerySole(f,query,f.shoeRotation);index=ResolveSole(f,f.shoeRotation,out floorY);patch=f.patch[index];}
            }
            float flatClear=float.NegativeInfinity;
            for(int i=0;i<f.sampleCount;i++)flatClear=Mathf.Max(flatClear,-(gait*f.sole[i]).y);
            // The readiness condition belongs to the actual receiving
            // contact, independent of stair classifier, facing or route.
            // Never make a hard stance from a visibly high/unreached free
            // shoe just because the nominal phase changed. Existing real
            // locked anchors never pass through this gate.
            if(loaded && !f.plant && f.hadPose && f.actualHistory && span>.25f)
            {
                var physical=new Vector3(query.x,floorY,query.z);
                var hip=nominalHip+root.TransformVector(bias+Vector3.up*pelvisY+Vector3.right*hipSide);
                var d=hip-physical;
                float missing=GaitContactMath.ReachDrop(d.y,d.x,d.z,span-.0035f)-heldReach;
                float high=f.actual.y-floorY;
                float across=Flat(f.actual-physical).magnitude;
                bool quietClosing=quietReceive || f.waiting && f.waitQuiet;
                bool pending=quietClosing?GaitContactMath.QuietPlantPending(high,across,missing):
                    GaitContactMath.PhysicalPlantPending(high,across,missing,dt,speed,
                        -f.actualVelocity.y,Flat(f.actualVelocity).magnitude);
                // Near full extension the knee's angular motion is not
                // proportional to ankle displacement. At a quiet stop R11
                // lost fourteen degrees of knee flex in a 4 ms frame on
                // only 11 mm of vertical sole travel. Predict the actual
                // two-link distance before making this free shoe a plant.
                if(levelReceiver && f.hingeHistory && upper>.05f && lower>.05f &&
                   missing<.020f && high<.035f && across<.043f){
                    float distance=(hip-Vector3.up*heldReach-physical).magnitude;
                    float targetFlex=GaitContactMath.FlexAtReach(upper,lower,
                        Mathf.Min(distance,upper+lower-.001f));
                    f.receivingFlex=GaitContactMath.ReceivingExtensionFloor(f.actualFlex,targetFlex,high,dt,speed);
                    if(f.receivingFlex>0){
                        // This guide operates only on the free ankle's
                        // attainable span; no new hip displacement to cure
                        // a near-straight knee. Already seated feet bypass it.
                        f.hingeOnlyWait=missing<.014f && (f.hingeOnlyWait||!pending);
                        pending=true;
                    }
                }
                if(missing>=.014f)f.hingeOnlyWait=false;
                if(pending){
                    if(!f.waiting){
                        f.waitFacing=basis*Vector3.forward;
                        f.waitBase=query-f.waitFacing*RollShift(actualPitch);
                        f.residual=Vector3.zero;
                    }
                    f.waitQuiet=quietClosing;f.waiting=true;f.recovery=f.releaseArc=false;loaded=false;
                    // Keep the intended receiving point and a true current
                    // ray witness there, but do not teleport the visible
                    // foot horizontally in order to call it an approach.
                    // Resolve the intervening actual floor separately.
                    f.waitLanding=physical;
                    var horizontal=Flat(physical-f.actual);
                    float max=GaitContactMath.FreeApproachSpeed(speed)*dt;
                    if(!quietClosing && horizontal.sqrMagnitude>max*max){
                        var at=query+Vector3.ClampMagnitude(horizontal,max)-horizontal;
                        QuerySole(f,at,f.shoeRotation);
                        int nearer=ResolveSole(f,f.shoeRotation,out float nearerY);
                        if(nearer>=0){query=at;index=nearer;floorY=nearerY;patch=f.patch[index];}
                        else{
                            // A genuine free shoe may pass over a gap on its
                            // way to the already verified receiving surface.
                            // The intermediate location remains Unsupported;
                            // do not snap to that farther solid or pretend its
                            // ray currently passes beneath this airborne sole.
                            at.y=Mathf.Max(f.actual.y,floorY);
                            f.info=new FootContactReadout{Phase=FootContactPhase.Unsupported,
                                FootPhase=cycle,Target=at};
                            f.landingPoint=f.waitLanding;f.landingWeight=1;f.contextPreview=true;
                            f.previousTarget=at;f.loaded=false;f.hadPose=true;f.idle=idle;
                            return root.InverseTransformPoint(at);
                        }
                    }
                }else f.waiting=f.waitQuiet=f.hingeOnlyWait=false;
            }
            // Distinct neighbouring tread colliders do not invalidate an XZ plant
            // while its heel/toe is rolling between them.
            if(f.recovery&&!loaded)f.plant=false;
            if(loaded && !f.plant)
            {
                f.mount=patch.collider;
                f.mountPoint=f.mount.transform.InverseTransformPoint(query-(basis*Vector3.forward)*RollShift(actualPitch));
                f.mountForward=f.mount.transform.InverseTransformDirection(basis*Vector3.forward);
                                f.plant=true;f.plantTime=Time.time;f.residual=Vector3.zero;f.recovery=f.waiting=f.waitQuiet=f.releaseArc=f.hingeOnlyWait=false;
                if(CurrentStairs.Valid && f.stairPlan)
                {
                    // Record the real ray's contact index, not a fictional target.
                    // A missed geometric tread cannot advance the sequence.
                    int idx=CurrentStairs.IndexAt(patch.position);
                    if(!CurrentStairs.Mapped || (idx>=0&&idx<CurrentStairs.Count))
                    {latestTread=idx;treadSequence=true;}
                }
            }
            if(!loaded){f.plant=false;f.mount=null;}
            float lift=loaded?0f:Mathf.Max(0,authoredLocal.y-restY-(flatClear-.0995f));
            bool step=patch.kind==FootSurfaceKind.Tread;
            for(int i=0;!step&&i<f.sampleCount;i++)
            {
                var p=f.patch[i];step=p.Valid && Mathf.Abs(p.position.y-patch.position.y)>.075f && (p.normal+patch.normal).y>1.92f;
            }
            if(!loaded && step)lift+=.065f*Mathf.Sin(Mathf.PI*swingCase);
            if(f.recovery && !loaded)lift=recoveryLift;
            if(f.waiting && !loaded)lift=Mathf.Max(0,f.actual.y-floorY-dt*(f.waitQuiet?.55f:GaitContactMath.FreeDescentSpeed(speed)));
            f.earlyLift=Mathf.MoveTowards(f.earlyLift,f.earlyRelease?.025f:0,dt*.35f);
            if(!loaded)lift=Mathf.Max(lift,f.earlyLift);
            // The stance anchor is a hard constraint. While airborne the
            // measured surface has less authority near the apex than near
            // touchdown; do not impose terrain height on every frame of the
            // authored swing. The real sole support is always a hard lower
            // bound; a visible stair swing retains its physical clearance.
            float surfaceWeight=1;
            if(!loaded && !f.recovery){
                int hits=0;for(int i=0;i<f.sampleCount;i++)if(f.patch[i].Valid)hits++;
                surfaceWeight=GaitContactMath.SwingSurfaceWeight(swingCase,speed,step,(float)hits/f.sampleCount);
            }
            float adapted=floorY+lift;
            query.y=Mathf.Max(floorY+(step?lift:0f),Mathf.Lerp(authored.y,adapted,surfaceWeight));
            f.info.IKWeight=surfaceWeight;
            // A sprint shoe's reach to the floor directly beneath it can
            // grow 64 mm in 15 ms as it extends from underneath the torso.
            // That current-foot preview just moved a heel-strike pop earlier
            // into flight in R03. Predict the real receiving plane of the
            // *next stance*, at the gait's intended horizontal distance;
            // blend into the live incoming shoe as the strike approaches.
            // This changes only pre-contact torso anticipation, never a
            // planted sole, actual terrain, or stair order.
            if(!loaded && !f.recovery && !f.earlyRelease && !CurrentStairs.Valid &&
               !step && patch.normal.y>.70f &&
               Mathf.Abs(patch.position.y-lastRoot.y)<.245f)
            {
                bool uneven=patch.normal.y<.997f || patch.position.y<lastRoot.y-.025f;
                bool level=patch.normal.y>.975f && Mathf.Abs(patch.position.y-lastRoot.y)<.055f;
                f.landingWeight=level?GaitContactMath.LateLandingWeight(swingCase,speed):0;
                f.landingPoint=new Vector3(query.x,floorY,query.z);
                float planWeight=level?GaitContactMath.LandingWeight(swingCase,speed):0;
                if(uneven){
                    f.contextPreview=true;
                    // The receiving shoe may meet the real ramp farther
                    // downhill even during a normal walk or midair pivot.
                    planWeight=Mathf.Max(planWeight,GaitContactMath.UnevenLandingWeight(swingCase,speed));
                    f.landingWeight=Mathf.Max(f.landingWeight,GaitContactMath.UnevenLandingWeight(swingCase,speed));
                }
                float live=GaitContactMath.ReceivingLiveBlend(swingCase);
                if(planWeight>.001f && live<.999f && span>.25f && receiving>.15f &&
                   localTravel.sqrMagnitude>.25f){
                    float placement=GaitContactMath.PlacementRadius(span,nominalHip.y-lastRoot.y-restY,speed);
                    var travel=Flat(root.TransformDirection(localTravel)).normalized;
                    var aim=lastRoot+travel*receiving+root.right*(isLeft?-.093f:.093f);
                    var predicted=nominalHip+Vector3.ClampMagnitude(Flat(aim-nominalHip),placement);
                    // The early forecast is valid only on the SAME measured
                    // continuous level surface; a door sill, gap or upcoming
                    // step must never invent a far-side planted foot.
                    var next=terrain.Sample(predicted,lastRoot.y);
                    bool sameLevel=next.Valid && next.collider==patch.collider && next.normal.y>.975f &&
                        Mathf.Abs(next.position.y-patch.position.y)<.012f;
                    bool realSlope=uneven && next.Valid && next.normal.y>.70f &&
                        Mathf.Abs(next.position.y-patch.position.y)<.18f &&
                        next.position.y<lastRoot.y+.04f;
                    if(sameLevel||realSlope){
                        var landing=new Vector3(predicted.x,next.position.y+restY-.005f,predicted.z);
                        f.landingPoint=Vector3.Lerp(landing,f.landingPoint,live);
                        f.landingWeight=planWeight;
                    }
                }
            }
            if(!loaded && !f.recovery && !f.earlyRelease && CurrentStairs.Valid &&
               Vector3.Dot(sensedDirection,CurrentStairs.Uphill)<-.55f){
                f.contextPreview=true;
                // During a true descent, the body's trailing shoe has not
                // finished yielding while the lower receiving sole is still
                // free. Prepare the real lower reach throughout its swing.
                // Keep the existing sequence, physical ray and tangent lock.
                bool surveyed=f.arcReady && f.stairPlan &&
                    f.landingY<lastRoot.y-.018f;
                if(surveyed){
                    var incoming=new Vector3(f.stairTouch.x,f.landingY+restY-.005f,f.stairTouch.z);
                    f.landingPoint=Vector3.Lerp(incoming,new Vector3(query.x,floorY,query.z),
                        GaitContactMath.ReceivingLiveBlend(swingCase));
                    f.landingWeight=GaitContactMath.StairLandingWeight(swingCase);
                }
                else if(patch.position.y<lastRoot.y-.025f){
                    // If the earlier survey could not hit the planned top,
                    // make no fictitious stair. The actual lower ray below
                    // this advancing sole alone can anticipate its contact.
                    f.landingPoint=new Vector3(query.x,floorY,query.z);
                    f.landingWeight=GaitContactMath.UnevenLandingWeight(swingCase,speed);
                }
            }
            if(!loaded && !f.waiting && f.hadPose && f.landingWeight<=.001f && span>.25f &&
               f.actual.y-floorY>.008f){
                // If route sensing misses a stationary reversal or an
                // exit onto level floor, actual geometry still tells us
                // the later contact's unprepared reach demand. Prepare it
                // through the real near-surface arc, never from a made-up
                // target. Proven fast forecast already takes precedence.
                var localHip=nominalHip+root.TransformVector(bias+Vector3.up*pelvisY+Vector3.right*hipSide);
                var actualGround=new Vector3(query.x,floorY,query.z);
                var d=localHip-actualGround;
                float need=GaitContactMath.ReachDrop(d.y,d.x,d.z,span-.0035f)-heldReach;
                if(need>.016f){
                    float preparation=GaitContactMath.PhysicalReceivingWeight(f.recovery?recoveryU:swingCase);
                    if(preparation>.001f){
                        f.landingWeight=preparation;f.landingPoint=actualGround;
                        f.contextPreview=true;
                    }
                }
            }
            if(!loaded && interruptedFlat && levelReceiver && !f.waiting){
                // Prepare the true receiving slab throughout the finishing
                // interrupted arc, even at ordinary gait speed. Without this,
                // two nominal stance acquisitions imposed a 49mm hip drop in
                // one frame despite each actual shoe still being airborne.
                float progress=f.recovery?recoveryU:swingCase;
                f.landingWeight=Mathf.Max(f.landingWeight,GaitContactMath.InterruptedFlatLandingWeight(progress));
                f.landingPoint=new Vector3(query.x,floorY,query.z);
                f.contextPreview=true;
            }
            if(f.waiting && !loaded){
                f.landingPoint=f.waitLanding;
                f.landingWeight=f.hingeOnlyWait?0:1;f.contextPreview=!f.hingeOnlyWait;
                query.y=floorY+lift;
            }
            if(!loaded && f.arcReady && f.stairPlan && CurrentStairs.Valid && !f.recovery && !f.waiting){
                float phase= f.landingY>=f.liftFromY ?
                    Mathf.InverseLerp(.025f,.51f,swingCase):Mathf.InverseLerp(.32f,.92f,swingCase);
                float support=Mathf.Lerp(f.liftFromY,f.landingY,Mathf.SmoothStep(0,1,phase));
                // Anticipate lifting uphill; on descent keep the unloaded
                // foot above the old nose until it is clear. The REAL patch
                // always remains a conservative lower bound.
                query.y=Mathf.Max(floorY+Mathf.Min(.015f,lift),support+flatClear+lift);
            }
            if(loaded){f.hasFloor=true;f.lastSurfaceY=patch.position.y;f.liftFromY=f.lastSurfaceY;}
            if(f.recovery && f.quietRecovery)
                query.y=floorY+lift+Mathf.Max(0,f.recoveryOrigin.y-floorY)*GaitContactMath.QuietRecoveryOrigin(recoveryU);
            else if(f.recovery && recoveryU<.19f)query.y=Mathf.Max(floorY+lift,f.recoveryOrigin.y+lift);
            if(!loaded && !f.loaded && f.hadPose)query.y=Mathf.Max(query.y,f.previousTarget.y-dt*3.1f);
            f.info.Target=query;f.info.SolePoint=patch.position;f.info.Collider=patch.collider;
            f.info.SurfaceNormal=patch.normal;f.info.TerrainNormal=patch.engineNormal;
            f.info.Surface=patch.kind;f.info.Tread=patch.kind==FootSurfaceKind.Tread;
            f.info.Supported=true;f.info.Locked=f.plant;
            f.info.SupportLoad=f.contactLoad=GaitContactMath.ContactLoad(cycle,duty,f.plant,idle);
            f.info.RecoveryStep=f.recovery;
            f.info.TreadIndex=CurrentStairs.Valid?CurrentStairs.IndexAt(patch.position):int.MinValue;
            f.info.Phase=!loaded?FootContactPhase.Swing:idle?FootContactPhase.Planted:
              cycle<duty*.16f?FootContactPhase.HeelStrike:cycle>duty*.76f?FootContactPhase.ToeOff:FootContactPhase.Planted;
            f.shift=RollShift(actualPitch);f.lastPitch=actualPitch;f.previousTarget=query;f.loaded=loaded;f.hadPose=true;f.idle=idle;
            return root.InverseTransformPoint(query);
        }

        internal Vector3 Pelvis(Vector3 hipLocal,out float supportPitch,out float supportRoll)
        {
            var a=left.info;var b=right.info;
            float wa=left.contactLoad,wb=right.contactLoad,sum=wa+wb;
            var n=sum>.001f?(a.TerrainNormal*wa+b.TerrainNormal*wb).normalized:Vector3.up;
            var local=root.InverseTransformDirection(n);float gain=1f-Mathf.Exp(-dt*8f);
            // On native stairs the physical motor follows a ramp, but visible
            // soles sample individual tread tops. A measured direction and load
            // select propulsion uphill or yielding descent, not rigid normal tilt.
            float travel=CurrentStairs.Valid?Vector3.Dot(velocity,CurrentStairs.Uphill):0;
            float incline=CurrentStairs.Valid?Mathf.Clamp01(CurrentStairs.Rise/Mathf.Max(.12f,CurrentStairs.Depth)):0;
            stairBlend=Mathf.MoveTowards(stairBlend,CurrentStairs.Valid?1:0,dt*(CurrentStairs.Valid?5:3.5f));
            float transfer=Mathf.Clamp(wb-wa,-1,1);
            float realSpeed=Flat(velocity).magnitude;
            float stairLean=incline*(travel>0?8.5f:3.2f)*Mathf.Clamp01(Mathf.Abs(travel)/.34f);
            var bearing=CurrentStairs.Valid?root.InverseTransformDirection(CurrentStairs.Uphill)*Mathf.Sign(travel):Vector3.zero;
            supportPitch=pitch=Mathf.Lerp(pitch,Mathf.Lerp(Mathf.Clamp(-local.z*13,-9f,9f),stairLean*bearing.z,stairBlend),gain);
            supportRoll=roll=Mathf.Lerp(roll,Mathf.Clamp(local.x*11,-7f,7f)-
                (transfer*2.7f+stairLean*bearing.x*.65f)*stairBlend,gain);
            hipSide=Mathf.Lerp(hipSide,.024f*transfer*stairBlend*Mathf.Clamp01(realSpeed/.25f),gain);
            var hip=root.TransformPoint(hipLocal);
            var capture=hip+Vector3.ClampMagnitude(Flat(velocity)*Mathf.Sqrt(Mathf.Max(.15f,hip.y-lastRoot.y)/9.81f),.65f);
            var groundA=a.Locked?a.SolePoint:b.Locked?b.SolePoint:lastRoot;
            var groundB=b.Locked?b.SolePoint:groundA;
            var line=Flat(groundB-groundA);var c=Flat(capture-groundA);
            var cop=groundA+line*Mathf.Clamp01(Vector3.Dot(c,line)/Mathf.Max(.0001f,line.sqrMagnitude));
            var outside=Flat(capture-cop);
            var toward=root.InverseTransformVector(-outside);
            toward=Vector3.ClampMagnitude(toward,.22f)*((a.Locked||b.Locked)?.105f:0f);
            bias=Vector3.Lerp(bias,toward,gain);
            // Capture adjustment in addition to the base motor's start/stop/turn steps.
            // Measured COM leaving the support segment can widen the next free step;
            // do not manufacture a shove or feed this adjustment back into velocity.
            correctionStep=Vector3.Lerp(correctionStep,Vector3.ClampMagnitude(outside,.42f)*.13f,gain);
            float offset=sum>.001f?((a.Supported?(a.SolePoint.y-lastRoot.y)*wa:0f)+(b.Supported?(b.SolePoint.y-lastRoot.y)*wb:0f))/sum:0f;
            // Follow support in WORLD height. Filtering relative to a bobbing
            // capsule merely reproduces that bob. The old/new foot share
            // changes during double stance, so the trunk actually climbs after
            // weight acceptance and lowers during the yielding stance on descent.
            float solePlane=lastRoot.y+offset;
            if(!floorInitial){filteredFloor=solePlane;floorRate=0;floorInitial=true;}
            filteredFloor=Mathf.SmoothDamp(filteredFloor,solePlane,ref floorRate,.092f,3.8f,dt);
            float stairCorrection=Mathf.Clamp(filteredFloor-lastRoot.y,-.17f,.17f);
            float flat=Mathf.Lerp(pelvisY,Mathf.Clamp(offset*.53f,-.105f,.105f),1f-Mathf.Exp(-dt*9f));
            pelvisY=Mathf.Lerp(flat,stairCorrection,stairBlend);
            info.PelvisOffset=pelvisY;info.CapturePoint=capture;info.Rays=terrain.Rays;
            return bias+Vector3.up*pelvisY+Vector3.right*hipSide;
        }
        internal bool CanBear(bool isLeft) {
            var f=isLeft?left:right;return f.info.Supported&&f.info.Locked;
        }
        internal bool LandingPreview(bool isLeft,out Vector3 local,out float blend) {
            var f=isLeft?left:right;
            blend=f.landingWeight;local=blend>.001f?root.InverseTransformPoint(f.landingPoint):Vector3.zero;
            return !f.plant && blend>.001f;
        }
        internal float ReceivingFlex(bool isLeft){
            var f=isLeft?left:right;
            return !f.plant?f.receivingFlex:0;
        }
        // Change only a free shoe. The original plant remains in collider-local
        // coordinates; do not make a short toe look reachable by moving its anchor.
        internal void SetSwingTarget(bool isLeft,Vector3 local) {
            var f=isLeft?left:right;
            if(f.plant)return;
            f.info.Target=root.TransformPoint(local);
            f.previousTarget=f.info.Target;
        }
        internal float ApplyReachDrop(float minimum,float preview){
            info.RequiredReachDrop=minimum;
            // A hypothetical receiving guide must not accelerate the body
            // like a rigid constraint. Only the ACTUAL loaded minimum has
            // that authority. Preserve the proven flat-running envelope.
            if(left.contextPreview||right.contextPreview){
                preview=GaitContactMath.BoundedPreview(heldReach,preview,ref previewRate,dt,CurrentStairs.Valid);
            }else previewRate=0;
            heldReach=GaitContactMath.ReleaseReach(heldReach,Mathf.Max(minimum,preview),ref reachRate,dt);
            info.AppliedReachDrop=heldReach;info.PelvisOffset-=heldReach;return heldReach;
        }

        internal void Measure(bool isLeft,Vector3 actualLocal,float actualFlex=-1)
        {
            var f=isLeft?left:right;var actual=root.TransformPoint(actualLocal);
            f.actualVelocity=f.actualHistory&&dt>.0005f?(actual-f.actual)/dt:Vector3.zero;
            f.actualHistory=true;f.info.Actual=actual;f.actual=actual;
            f.hingeHistory=actualFlex>=0;f.actualFlex=actualFlex;
            f.info.TargetError=Vector3.Distance(actual,f.info.Target);
            if(f.info.Supported)
            {
                if(f.plant && f.mount)
                {
                    var anchor=f.mount.transform.TransformPoint(f.mountPoint);
                    var forward=Flat(f.mount.transform.TransformDirection(f.mountForward)).normalized;
                    // World drift from the *original* planted reference, not successive
                    // intended targets. Measured from the solved bone; exclude natural roll.
                    f.info.Slip=Flat(actual-forward*f.shift-anchor).magnitude;
                }
                float low=float.PositiveInfinity;
                for(int i=0;i<f.sampleCount;i++)if(f.patch[i].Valid && Mathf.Abs(f.patch[i].position.y-f.info.SolePoint.y)<.25f)
                    low=Mathf.Min(low,Vector3.Dot(actual+f.shoeRotation*f.sole[i]-f.patch[i].position,f.patch[i].normal));
                f.info.Clearance=float.IsPositiveInfinity(low)?0:low;
            }
            if(isLeft)info.Left=f.info;else info.Right=f.info;
        }
    }
}
