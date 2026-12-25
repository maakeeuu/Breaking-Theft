using UnityEngine;

namespace ABQ
{
    internal enum FootContactPhase : byte { Unsupported, HeelStrike, Planted, ToeOff, Swing }
    internal struct FootContactReadout
    {
        internal FootContactPhase Phase;
        internal bool Locked, Supported, Tread;
        internal float FootPhase, Slip, Clearance, TargetError;
        internal int TreadIndex;
        internal bool RecoveryStep;
        internal Vector3 Target, Actual, SolePoint, SurfaceNormal, TerrainNormal;
        internal Collider Collider;
        internal FootSurfaceKind Surface;
    }
    internal struct MotionSupportReadout
    {
        internal bool Active, MotorGapBridge;
        internal float PelvisOffset;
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
            internal readonly GaitTerrain.Point[] patch=new GaitTerrain.Point[7];
            internal FootContactReadout info;
            internal Collider mount;
            internal Vector3 mountPoint,mountForward,normalVector=Vector3.up,residual,previousTarget,queryAt;
            internal Quaternion queryRotation,shoeRotation;
            internal float cacheTime,rootY,shift;
            internal bool plant,hadPose,loaded,idle,recovery;
            internal bool stairPlan;
            internal int stairIndex;
            internal float recoveryAge,recoveryDuration;
            internal Vector3 recoveryOrigin,recoveryHeading;
            internal float recoveryPitch,lastPitch,plantTime;
            internal Vector3 actual;
            internal void Reset()
            {
                info=default;mount=null;plant=hadPose=loaded=idle=false;normalVector=Vector3.up;
                residual=Vector3.zero;cacheTime=0;recovery=stairPlan=false;recoveryAge=0;
            }
        }
        // Measured sole/welt extents in rig coordinates. Pivot around the actual shoe,
        // not an assumed ankle at ground height; no change to authored joint axes.
        static readonly Vector3[] Shoe={
            new Vector3(0,-.0995f,.029f), new Vector3(0,-.0995f,-.081f),
            new Vector3(0,-.0824f,.204f), new Vector3(-.044f,-.096f,.045f),new Vector3(.044f,-.096f,.045f),
            new Vector3(-.025f,-.0845f,.194f),new Vector3(.025f,-.0845f,.194f)};
        readonly Foot left=new Foot(),right=new Foot();
        readonly GaitTerrain terrain=new GaitTerrain();
        int submitted=-1,lastFrame=-2;
        bool grounded,skin;
        float dt,pelvisY,pitch,roll,bridgeAge,bridgeEntrySpeed;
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
            if(!stair.Valid || speed<.14f || Mathf.Abs(Vector3.Dot(heading,stair.Uphill))<.7f)
            {if(!f.plant)f.stairPlan=false;return authored;}
            int dir=Vector3.Dot(heading,stair.Uphill)>0?1:-1;
            if(stairDir!=dir){stairDir=dir;treadSequence=false;left.stairPlan=right.stairPlan=false;}
            if(f.plant)return authored;
            // Going uphill put the ball/toe on the tread and let the heel overhang
            // downhill on narrow steps. Downhill the heel takes the upper tread;
            // the toe may overhang downhill without entering the next riser.
            float witness=dir>0?.16f:-.067f;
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
            float correction=Mathf.Clamp(aim-along,-limit,limit);
            // Smoothly introduce the new contact during swing. At touchdown the
            // exact per-tread placement is stable in world space.
            float w=loaded?1f:Mathf.SmoothStep(0,1,Mathf.InverseLerp(.16f,.80f,swing));
            return authored+stair.Uphill*(correction*w);
        }
        void BeginRecovery(Foot f,Vector3 destination,Vector3 oldDirection,float pitchNow)
        {
            f.recovery=true;f.recoveryAge=0;f.recoveryOrigin=f.actual;
            f.recoveryHeading=oldDirection;f.recoveryPitch=f.lastPitch;
            f.recoveryDuration=Mathf.Clamp(.18f+Flat(destination-f.actual).magnitude*.23f,.18f,.31f);
            f.plant=false;f.mount=null;f.residual=Vector3.zero;
        }
        internal MotionSupportReadout Snapshot=>lastFrame==Time.frameCount?info:default;
        internal void Submit(bool hasSupport,int frame){grounded=hasSupport;submitted=frame;}
        internal void Reset()
        {
            submitted=-1;lastFrame=-2;grounded=false;pelvisY=pitch=roll=bridgeAge=0;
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
                bool measuredFlight=CurrentStairs.Valid && !CurrentStairs.Mapped;
                bool measuredExit=!CurrentStairs.Valid && RecentExit(here);
                var uphill=measuredFlight?CurrentStairs.Uphill:exitUphill;
                bridge=!discontinuity && (measuredFlight||measuredExit) &&
                    GaitContactMath.StepDownBridge(bridgeAge,bridgeOrigin.y-here.y,
                    Flat(here-bridgeOrigin).magnitude,Vector3.Dot(sensedDirection,uphill),bridgeEntrySpeed) &&
                    (measuredFlight?(VerifiedStairPlant(left,here)||VerifiedStairPlant(right,here)):
                        VerifiedStairPlant(exitFoot,here));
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
            info=new MotionSupportReadout{Active=true,MotorGapBridge=bridge};return true;
        }
        static Vector3 Flat(Vector3 v){v.y=0;return v;}
        static float RollShift(float degrees)
        {
            float a=degrees*Mathf.Deg2Rad,s=Mathf.Sin(a);
            return (s>0?.204f:-.081f)*(1-Mathf.Cos(a))+.089f*s;
        }
        internal Vector3 Adapt(bool isLeft, Vector3 authoredLocal,float restY,float footPitch,float cycle,
            float duty,float speed,float weight,out Quaternion tilt)
        {
            var f=isLeft?left:right;var other=isLeft?right:left;
            var heading=root.forward;float shift=RollShift(footPitch);
            bool idle=speed<.035f && weight<.18f;
            bool loaded=GaitContactMath.Loaded(cycle,duty,idle);
            float swingCase=Mathf.Clamp01((cycle-duty)/Mathf.Max(.08f,1-duty));
            var authored=root.TransformPoint(authoredLocal);
            var held=authored-heading*shift;
            var facing=heading;
            if(f.plant && f.mount)
            {
                held=f.mount.transform.TransformPoint(f.mountPoint);
                facing=Flat(f.mount.transform.TransformDirection(f.mountForward)).normalized;
                bool reach=Flat(held-(authored-heading*shift)).sqrMagnitude>(idle?.18f*.18f:.46f*.46f);
                bool yaw=Vector3.Dot(facing,heading)<(idle?.93f:.55f);
                bool finish=(reach||yaw)&&loaded;
                // At a stop, never switch both soles to a new idle pose instantaneously.
                // Keep one true stance while the other lifts and finds its new support.
                if(finish && !other.recovery && f.hadPose)BeginRecovery(f,authored,facing,footPitch);
                else if(!loaded)
                {
                    if(other.recovery && speed<.7f)loaded=true; // existing stance protects the one recovery step
                    else {f.plant=false;f.stairPlan=false;}
                }
            }
            else f.plant=false;
            if(!f.plant && !f.recovery && idle && f.hadPose && !f.loaded &&
               Flat(f.actual-authored).sqrMagnitude>.035f*.035f && !other.recovery)
                BeginRecovery(f,authored,heading,footPitch);
            // The authored next placement follows the measured stair cadence.
            if(!f.plant)authored=StairWish(f,authored,heading,shift,speed,loaded,swingCase);
            if(!f.plant && f.loaded && !loaded && f.hadPose)
                f.residual=Flat(f.previousTarget-authored);
            f.residual*=Mathf.Exp(-dt*17f);
            float recoveryU=0, recoveryLift=0;
            var query=f.plant?held+facing*shift:authored+f.residual;
            float actualPitch=footPitch;
            if(f.recovery)
            {
                // Three continuous stages: vertical unloading, translate and orient
                // only while airborne, then a short settle. No ground-plane lerp.
                recoveryU=Mathf.Clamp01(f.recoveryAge/f.recoveryDuration);
                float horizontal=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.19f,.81f,recoveryU));
                facing=Vector3.Slerp(f.recoveryHeading,heading,horizontal).normalized;
                if(facing.sqrMagnitude<.1f)facing=heading;
                query=Vector3.Lerp(f.recoveryOrigin,authored,horizontal);
                recoveryLift=(.068f+(CurrentStairs.Valid?CurrentStairs.Rise*.22f:0))*Mathf.SmoothStep(0,1,
                    Mathf.Min(Mathf.InverseLerp(0,.19f,recoveryU),Mathf.InverseLerp(1,.81f,recoveryU)));
                actualPitch=Mathf.Lerp(f.recoveryPitch,footPitch,horizontal);
                // Only finish once the prior rendered sole is at the destination.
                // A nominal phase cannot re-lock a shoe before the recovery lands.
                loaded=recoveryU>=1;
                f.recoveryAge+=dt;
            }
            else if(!loaded)query+=correctionStep*Mathf.Sin(Mathf.PI*swingCase);
            var basis=Quaternion.LookRotation(facing.sqrMagnitude>.8f?facing:heading,Vector3.up);
            var gait=Quaternion.Euler(actualPitch,0,0);
            var probeRot=Quaternion.FromToRotation(Vector3.up,f.normalVector)*basis*gait;
            f.cacheTime-=dt;
            // Quiet static surfaces: at most 85 ms of reuse. Walking, turning, root
            // height change or a moving rigidbody invalidate the patch immediately.
            bool reuse=idle && f.idle && f.plant && f.mount && !f.mount.attachedRigidbody &&
                f.cacheTime>0 && Flat(f.queryAt-query).sqrMagnitude<.000006f &&
                Mathf.Abs(f.rootY-lastRoot.y)<.002f && Quaternion.Angle(f.queryRotation,probeRot)<.5f;
            if(!reuse)
            {
                for(int i=0;i<Shoe.Length;i++)f.patch[i]=terrain.Sample(query+probeRot*Shoe[i],lastRoot.y);
                f.cacheTime=.085f;f.queryAt=query;f.queryRotation=probeRot;f.rootY=lastRoot.y;
            }
            int first=-1;
            for(int i=0;i<Shoe.Length;i++)if(f.patch[i].Valid){first=i;break;}
            f.info=default;f.info.FootPhase=cycle;
            if(first<0)
            {
                if(f.plant && f.hadPose)f.residual=f.previousTarget-authored;
                f.plant=false;f.mount=null;
                f.residual=Vector3.ClampMagnitude(f.residual,.22f)*Mathf.Exp(-dt*18f);
                f.normalVector=Vector3.Slerp(f.normalVector,Vector3.up,1f-Mathf.Exp(-dt*17f));
                tilt=Quaternion.Inverse(root.rotation)*Quaternion.FromToRotation(Vector3.up,f.normalVector)*basis;
                f.info.Phase=FootContactPhase.Unsupported;f.info.Target=authored+f.residual;
                f.previousTarget=f.info.Target;f.idle=idle;f.loaded=loaded;f.hadPose=true;
                return root.InverseTransformPoint(f.info.Target);
            }
            var primary=f.patch[first];
            var boundedNormal=Vector3.RotateTowards(Vector3.up,primary.normal,28f*Mathf.Deg2Rad,0f);
            f.normalVector=Vector3.Slerp(f.normalVector,boundedNormal,1f-Mathf.Exp(-dt*(loaded?24f:12f))).normalized;
            var worldTilt=Quaternion.FromToRotation(Vector3.up,f.normalVector)*basis;
            tilt=Quaternion.Inverse(root.rotation)*worldTilt*Quaternion.Euler(actualPitch-footPitch,0,0);f.shoeRotation=worldTilt*gait;
            float floorY=float.NegativeInfinity,flatClear=float.NegativeInfinity;int index=first;
            for(int i=0;i<Shoe.Length;i++)
            {
                flatClear=Mathf.Max(flatClear,-(gait*Shoe[i]).y);
                var h=f.patch[i];if(!h.Valid || Mathf.Abs(h.position.y-primary.position.y)>.245f)continue;
                float y=h.position.y-(f.shoeRotation*Shoe[i]).y;
                if(y>floorY){floorY=y;index=i;}
            }
                        var patch=f.patch[index];
            // Distinct neighbouring tread colliders do not invalidate an XZ plant
            // while its heel/toe is rolling between them.
            if(f.recovery&&!loaded)f.plant=false;
            if(loaded && !f.plant)
            {
                f.mount=patch.collider;
                f.mountPoint=f.mount.transform.InverseTransformPoint(query-(basis*Vector3.forward)*RollShift(actualPitch));
                f.mountForward=f.mount.transform.InverseTransformDirection(basis*Vector3.forward);
                                f.plant=true;f.plantTime=Time.time;f.residual=Vector3.zero;f.recovery=false;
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
            bool step=patch.kind==FootSurfaceKind.Tread ||
               (f.patch[1].Valid && f.patch[2].Valid && Mathf.Abs(f.patch[1].position.y-f.patch[2].position.y)>.075f &&
                 (f.patch[1].normal+f.patch[2].normal).y>1.92f);
            if(!loaded && step)lift+=.065f*Mathf.Sin(Mathf.PI*swingCase);
            if(f.recovery && !loaded)lift=recoveryLift;
            query.y=floorY+lift;
            if(f.recovery && recoveryU<.19f)query.y=Mathf.Max(floorY+lift,f.recoveryOrigin.y+lift);
            if(!loaded && !f.loaded && f.hadPose)query.y=Mathf.Max(query.y,f.previousTarget.y-dt*3.1f);
            f.info.Target=query;f.info.SolePoint=patch.position;f.info.Collider=patch.collider;
            f.info.SurfaceNormal=patch.normal;f.info.TerrainNormal=patch.engineNormal;
            f.info.Surface=patch.kind;f.info.Tread=patch.kind==FootSurfaceKind.Tread;
            f.info.Supported=true;f.info.Locked=f.plant;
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
            float wa=a.Supported?(a.Locked?1f:.12f):0f, wb=b.Supported?(b.Locked?1f:.12f):0f,sum=wa+wb;
            var n=sum>.001f?(a.TerrainNormal*wa+b.TerrainNormal*wb).normalized:Vector3.up;
            var local=root.InverseTransformDirection(n);float gain=1f-Mathf.Exp(-dt*8f);
            supportPitch=pitch=Mathf.Lerp(pitch,Mathf.Clamp(-local.z*13,-9f,9f),gain);
            supportRoll=roll=Mathf.Lerp(roll,Mathf.Clamp(local.x*11,-7f,7f),gain);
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
            pelvisY=Mathf.Lerp(pelvisY,Mathf.Clamp(offset*.53f,-.105f,.105f),1f-Mathf.Exp(-dt*9f));
            info.PelvisOffset=pelvisY;info.CapturePoint=capture;info.Rays=terrain.Rays;
            return bias+Vector3.up*pelvisY;
        }
        internal void PelvisDrop(float amount){info.PelvisOffset-=amount;}

        internal void Measure(bool isLeft,Vector3 actualLocal)
        {
            var f=isLeft?left:right;var actual=root.TransformPoint(actualLocal);f.info.Actual=actual;f.actual=actual;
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
                for(int i=0;i<Shoe.Length;i++)if(f.patch[i].Valid && Mathf.Abs(f.patch[i].position.y-f.info.SolePoint.y)<.25f)
                    low=Mathf.Min(low,Vector3.Dot(actual+f.shoeRotation*Shoe[i]-f.patch[i].position,f.patch[i].normal));
                f.info.Clearance=float.IsPositiveInfinity(low)?0:low;
            }
            if(isLeft)info.Left=f.info;else info.Right=f.info;
        }
    }
}
