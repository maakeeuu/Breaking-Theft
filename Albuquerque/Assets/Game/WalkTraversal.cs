using UnityEngine;
using Unity.Profiling;

namespace ABQ
{
    // One motor, one explicit jump intent. The actual CharacterController
    // remains enabled, with all contacts active, from approach to recovery.
    public sealed partial class Walk
    {
        internal static bool ParkourEnabled=>true;
        internal bool WorldTraversalActive {get; private set;}
        internal bool TraversalMantle {get; private set;}
        internal TraversalKind LastTraversalKind {get; private set;}
        internal string TraversalDenial {get; private set;}="No request";
        internal string TraversalPhase {get; private set;}="Locomotion";
        internal int TraversalCompletionCount {get; private set;}
        internal int TraversalAbortCount {get; private set;}
        internal float TraversalProgress => WorldTraversalActive?Mathf.Clamp01(traverseClock/traverseDuration):0;
        internal float TraversalMeasuredHeight=>traverse.Height;
        internal float TraversalMeasuredDepth=>traverse.Depth;
        internal Vector3 TraversalGoal=>traverse.End;
        internal Vector3 TraversalLip=>traverse.Lip;
        internal Vector3 TraversalLeftPalm=>traverse.LeftPalm;
        internal Vector3 TraversalRightPalm=>traverse.RightPalm;
        internal Vector3 TraversalWallFoot=>traverse.FootSupport;
        internal Vector3 TraversalDirection=>traverse.Forward;
        internal bool TraversalLeftContact=>traverse.HasLeftPalm;
        internal bool TraversalRightContact=>traverse.HasRightPalm;
        internal bool TraversalWallContact=>traverse.HasFootSupport;
        internal float TraversalSurveyMs {get;private set;}
        internal float TraversalMotorMs {get;private set;}
        internal int TraversalAudioPlayed=>traversalAudio?.PlayedCount??0;
        internal int TraversalAudioSuppressed=>traversalAudio?.SuppressedCount??0;
        static readonly ProfilerMarker surveyCost=new ProfilerMarker("ABQ.Traversal.Survey");
        static readonly ProfilerMarker pathCost=new ProfilerMarker("ABQ.Traversal.Motor");
        TraversalCandidate traverse;
        Vector3 nearFeet,prepFeet,crestFeet,farFeet,entryVelocity,anchorPosition,landingPosition;
        Quaternion anchorRotation,landingRotation,faceRotation,braceRotation;
        Vector3 facePosition,bracePosition;
        Bounds supportBounds,landingBounds,faceBounds,braceBounds;
        float traverseClock,traverseDuration,oldTraversalStep,entrySpeed,peakFallSpeed;
        float landingClearance;
        float traversalOrbitY,traversalOrbitVelocity,lastOrbitY;
        int lastOrbitFrame=-10000;
        Vector3 lastOrbitRoot;
        bool traversalOrbitFollowing,traversalCameraSettling;
        int traversalLookFrame=-1,traversalEvents;
        bool leadLeft, ownsTraversalStep;
        Collider launchGround;
        TraversalAudio traversalAudio;
        bool HighTraversal=>traverse.Kind>=TraversalKind.HighVault;
        // Existing window-vault and seat queries remain byte-for-byte in behavior.
        static float TRamp(float a,float b,float t)
            =>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
        bool ClearTraverseSegment(Vector3 a,Vector3 b)
        {
            float skin=Mathf.Clamp(body.skinWidth,.014f,.07f);
            float r=Mathf.Max(.08f,body.radius-skin*.5f);
            var delta=b-a;
            if(delta.sqrMagnitude<.000001f)return true;
            Vector3 low=a+Vector3.up*(body.radius+skin+.018f);
            Vector3 high=a+Vector3.up*(body.height-body.radius+skin);
            return !Physics.CapsuleCast(low,high,r,delta.normalized,delta.magnitude,World,
                QueryTriggerInteraction.Ignore);
        }
        static bool SurfaceAt(Vector3 rayOrigin,float depth,out RaycastHit hit)
            =>Physics.Raycast(rayOrigin,Vector3.down,out hit,depth,1,QueryTriggerInteraction.Ignore)
              && !hit.rigidbody && hit.normal.y>=.78f && !SaulOfficeDoor.Owns(hit.collider);
        static bool SameHeight(Vector3 sample,float height,out RaycastHit hit)
            =>SurfaceAt(sample,.32f,out hit) && Mathf.Abs(hit.point.y-height)<.09f;
        static readonly float[] landingSigns={-1f,1f};
        static float TrRamp(float a,float b,float t)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
        static float Smooth01(float x)=>Mathf.SmoothStep(0,1,Mathf.Clamp01(x));
        static float Segment(float a,float b,float t,float x,float y)=>Mathf.Lerp(x,y,TrRamp(a,b,t));

        // Shape-preserving Hermite lift. Interior knots carry the same positive
        // derivative on both sides, rather than stopping at each invisible waypoint.
        static float TraversalHarmonic(float a,float b)=>a<=0||b<=0?0:2*a*b/(a+b);
        static float TraversalHermite(float a,float b,float ma,float mb,float duration,float u)
        {
            u=Mathf.Clamp01(u);float u2=u*u,u3=u2*u;
            return (2*u3-3*u2+1)*a+(u3-2*u2+u)*duration*ma+(-2*u3+3*u2)*b+(u3-u2)*duration*mb;
        }
        static float TraversalMonotoneLift(float t,float launch,float latch,float mid,float crest)
        {
            float slope0=(latch-launch)/.13f,slope1=(mid-latch)/.19f,slope2=(crest-mid)/.23f;
            float m1=TraversalHarmonic(slope0,slope1),m2=TraversalHarmonic(slope1,slope2);
            return t<=.13f?launch:t<.26f?TraversalHermite(launch,latch,0,m1,.13f,(t-.13f)/.13f):
                t<.45f?TraversalHermite(latch,mid,m1,m2,.19f,(t-.26f)/.19f):
                TraversalHermite(mid,crest,m2,0,.23f,(t-.45f)/.23f);
        }

        // Camera follows the real motor but keeps independent vertical inertia.
        // It remains live through recovery; yaw, pitch and ordinary walking are unchanged.
        void ResetTraversalOrbit()
        {
            traversalOrbitFollowing=false;traversalCameraSettling=false;traversalOrbitVelocity=0;lastOrbitFrame=-10000;
        }
        Vector3 TraversalOrbitPivot(Vector3 normal,float dt)
        {
            bool continuous=Time.frameCount-lastOrbitFrame<=2 &&
                (transform.position-lastOrbitRoot).sqrMagnitude<2.25f;
            if(!continuous){traversalOrbitFollowing=false;traversalCameraSettling=false;traversalOrbitVelocity=0;}
            if(WorldTraversalActive&&!traversalOrbitFollowing)
            {
                traversalOrbitFollowing=true;traversalOrbitY=continuous?lastOrbitY:normal.y;
                traversalOrbitVelocity=0;
            }
            Vector3 result=normal;
            if(traversalOrbitFollowing)
            {
                // Crouch framing eases in/out across the actual phase, not a velocity step.
                float p=TraversalProgress;
                float framing=WorldTraversalActive&&HighTraversal?.18f*TrRamp(0,.27f,p)*(1-TrRamp(.71f,1,p)):0;
                float target=normal.y-framing;
                traversalOrbitY=Mathf.SmoothDamp(traversalOrbitY,target,ref traversalOrbitVelocity,
                    .26f,2.60f,Mathf.Max(.001f,Mathf.Min(.08f,dt)));
                result.y=Mathf.Clamp(traversalOrbitY,normal.y-.78f,normal.y+1.35f);
                if(result.y!=traversalOrbitY)traversalOrbitY=result.y;
                // Keep the spherecast origin outside solid geometry, including the ledge.
                if(Mathf.Abs(result.y-normal.y)>.025f&&Physics.CheckSphere(result,.135f,World,QueryTriggerInteraction.Ignore))
                {
                    for(int i=1;i<=5;i++)
                    {
                        Vector3 candidate=Vector3.Lerp(result,normal,i/5f);
                        if(!Physics.CheckSphere(candidate,.135f,World,QueryTriggerInteraction.Ignore)||i==5)
                        {result=candidate;traversalOrbitY=result.y;traversalOrbitVelocity=0;break;}
                    }
                }
                if(!WorldTraversalActive&&Mathf.Abs(result.y-normal.y)<.007f&&Mathf.Abs(traversalOrbitVelocity)<.035f)
                {traversalOrbitFollowing=false;result=normal;traversalOrbitVelocity=0;}
            }
            lastOrbitFrame=Time.frameCount;lastOrbitRoot=transform.position;lastOrbitY=result.y;
            return result;
        }

        // Preview only the known traversal path. Ease the boom inward before a
        // wall would force an instantaneous 2 m retraction; the current cast
        // remains a hard physical limit and mouse control stays live.
        float TraversalOrbitReach(Vector3 pivot,Vector3 direction,float reach,float desiredReach,float dt)
        {
            if(!WorldTraversalActive&&!traversalOrbitFollowing&&!traversalCameraSettling)return reach;
            float target=reach;
            // Look at the future *settled* shoulder height, not the current lagging
            // pivot. The latter missed a wall behind the actor until after landing.
            float remaining=WorldTraversalActive?Mathf.Max(0,traverseDuration-traverseClock):0;
            int count=WorldTraversalActive?7:1;
            for(int i=1;i<=count;i++)
            {
                float look=WorldTraversalActive?Mathf.Min(remaining,i*.10f):0;
                float futureProgress=WorldTraversalActive?Mathf.Min(1,TraversalProgress+look/Mathf.Max(.001f,traverseDuration)):1;
                Vector3 futureRoot=WorldTraversalActive?TraversalPathAt(futureProgress):transform.position;
                Vector3 futurePivot=futureRoot+Vector3.up*1.48f;
                if(Physics.SphereCast(futurePivot,.133f,direction,out RaycastHit hit,desiredReach,World,QueryTriggerInteraction.Ignore))
                {
                    float futureReach=Mathf.Max(.048f,hit.distance-.034f);
                    target=Mathf.Min(target,futureReach+look*3.8f);
                }
                if(look>=remaining)break;
            }
            return Mathf.Max(.048f,target);
        }
        // A hard collision must still win, but if the shortened boom permits it,
        // preserve vertical inertia at the actual camera, not just at its pivot.
        Vector3 TraversalSafeCameraPosition(Vector3 pivot,Vector3 desired,float dt)
        {
            if(!WorldTraversalActive&&!traversalOrbitFollowing&&!traversalCameraSettling)return desired;
            float maxStep=3.35f*Mathf.Max(.001f,Mathf.Min(.080f,dt));
            Vector3 candidate=desired;
            candidate.y=Mathf.MoveTowards(view.transform.position.y,desired.y,maxStep);
            Vector3 ray=candidate-pivot;
            bool unobstructed=Mathf.Abs(candidate.y-desired.y)>.001f&&ray.sqrMagnitude>.0001f&&
                !Physics.CheckSphere(candidate,.133f,World,QueryTriggerInteraction.Ignore)&&
                !Physics.SphereCast(pivot,.133f,ray.normalized,out _,ray.magnitude,World,QueryTriggerInteraction.Ignore);
            Vector3 result=unobstructed?candidate:desired;
            traversalCameraSettling=Mathf.Abs(result.y-desired.y)>.006f;
            return result;
        }
        // Root clearance and timing are separate from animation pose. The
        // motion solver can move hips, shoulders and limbs while retaining
        // the true collision-resolved root and unscaled skeleton.
        internal Vector3 TraversalPathAt(float t)
        {
            t=Mathf.Clamp01(t);
            float approachEnd=HighTraversal?.13f:traverse.Kind==TraversalKind.StepOver?.20f:.16f;
            Vector3 p=Vector3.Lerp(traverse.Start,prepFeet,TrRamp(0,approachEnd,t));
            // Reserve body/forearm clearance during the preparatory crouch, then
            // close the remaining distance during the lift, not through the face.
            p+= (nearFeet-prepFeet)*TrRamp(approachEnd,HighTraversal?.30f:.34f,t);
            float top=crestFeet.y;
            float acrossStart,acrossEnd,descentStart,descentEnd;
            if(HighTraversal)
            {
                float latch=Mathf.Clamp(traverse.Lip.y-1.60f,traverse.Start.y,top);
                float mid=Mathf.Clamp(traverse.Lip.y-.88f,latch,top);
                // No diagonal crossing of the front face during hanging.
                p.y=TraversalMonotoneLift(t,traverse.Start.y,latch,mid,top);
                acrossStart=.68f;acrossEnd=traverse.Mount?.89f:.80f;
                descentStart=acrossEnd;descentEnd=traverse.Mount?.96f:.97f;
            }
            else
            {
                float liftEnd=traverse.Kind==TraversalKind.StepOver?.39f:.38f;
                p.y=Segment(approachEnd,liftEnd,t,traverse.Start.y,top);
                acrossStart=liftEnd;acrossEnd=.75f;descentStart=.75f;descentEnd=.94f;
            }
            if(t>=acrossStart)
            {
                Vector3 over=Vector3.Lerp(crestFeet,farFeet,TrRamp(acrossStart,acrossEnd,t));
                p.x=over.x;p.z=over.z;
                p.y=Segment(descentStart,descentEnd,t,top,traverse.End.y);
            }
            return p;
        }

        bool TraversalCapsule(Vector3 a,Vector3 b)
        {
            // Derive endpoints from the live controller; do not assume centre
            // y==height/2 after the NPC or character selection has restored it.
            float skin=Mathf.Clamp(body.skinWidth,.01f,.07f);
            float r=Mathf.Max(.08f,body.radius-skin*.5f);
            float half=Mathf.Max(0,body.height*.5f-body.radius);
            Vector3 centre=transform.rotation*body.center;
            // Small positive ground gap prevents tangent floor queries from
            // treating a legitimate stance as penetration.
            centre.y+=.018f;
            Vector3 low=a+centre-Vector3.up*half,high=a+centre+Vector3.up*half;
            Vector3 delta=b-a;
            if(delta.sqrMagnitude>1e-8f && Physics.CapsuleCast(low,high,r,delta.normalized,
                 out _,delta.magnitude,World,QueryTriggerInteraction.Ignore))return false;
            return !Physics.CheckCapsule(low+delta,high+delta,r,World,QueryTriggerInteraction.Ignore);
        }
        bool Refuse(string reason)
        {
            TraversalDenial=reason;TraversalPhase="Denied";return false;
        }
        internal bool TryBeginWorldTraversal(Vector3 desired,float dt)
        {
            if(!ParkourEnabled)return false;
            if(WorldTraversalActive || WorldSeatActive || windowActive || Jumping || Pool.Wet || Pool.OnBoard ||
               access.Moving || access.Below || !body.enabled || !body.isGrounded || dt<=0 || menu.HandsBusy ||
               menu.Phone.Open || menu.Phone.Visible || Weapon.Aiming || Weapon.Reloading || Weapon.Drawn ||
               Keys.InHand || Cash.InHand || Keys.Busy || Cash.Busy || Health.Dead || Fall.Active ||
               menu.HasCase || menu.StoryInputUsed || menu.FilmPlaying || menu.Paused || menu.Choosing ||
               NpcSandbox || menu.AppearanceMenuOpen || Car.Occupied || Rv?.Inside==true || Vending.HandBusy || Fuel.Active)
                return Refuse("Incompatible state");
            Vector3 fwd=Vector3.ProjectOnPlane(desired,Vector3.up);
            if(fwd.sqrMagnitude<.04f)fwd=transform.forward;
            fwd.Normalize();
            // The standing reach plus the ordinary human takeoff envelope,
            // bounded by the spec's maximum, remains hero specific.
            bool jesse=groundCast && groundCast.IsJesse;
            var tuning=TraversalTuning.Current;
            float maxReach=Mathf.Min(jesse?tuning.jesseAbsoluteReach:tuning.walterAbsoluteReach,body.height+(jesse?tuning.jesseReachExtra:tuning.walterReachExtra));
            var sw=System.Diagnostics.Stopwatch.GetTimestamp();
            bool found;string reason;
            using(surveyCost.Auto())
                found=TraversalSurvey.TryFind(transform.position,fwd,transform.forward,velocity.magnitude,body,maxReach,World,out traverse,out reason);
            TraversalSurveyMs=(float)((System.Diagnostics.Stopwatch.GetTimestamp()-sw)*1000.0/System.Diagnostics.Stopwatch.Frequency);
            if(!found)return Refuse(reason);
            LastTraversalKind=traverse.Kind;
            TraversalMantle=traverse.Mount;
            Vector3 inward=Vector3.ProjectOnPlane(traverse.Forward,Vector3.up).normalized;
            if(inward.sqrMagnitude<.5f)return Refuse("Invalid face direction");
            traverse.Forward=inward;
            float keepout=body.radius+Mathf.Max(.035f,body.skinWidth)+tuning.clearanceMargin;
            nearFeet=traverse.Lip-inward*keepout;nearFeet.y=traverse.Start.y;
            float normalRoom=Vector3.Dot(nearFeet-traverse.Start,inward);
            if(normalRoom<-.28f)return Refuse("Not enough safe approach room");
            float prepClearance=traverse.Kind==TraversalKind.StepOver?0f:HighTraversal?.11f:traverse.Mount?.155f:.105f;
            prepFeet=nearFeet-inward*prepClearance;
            crestFeet=nearFeet;
            crestFeet.y=traverse.Lip.y+(traverse.Kind==TraversalKind.StepOver?tuning.stepClearance:tuning.crestClearance);
            farFeet=traverse.End;farFeet.y=crestFeet.y;
            if(traverse.End.y>crestFeet.y+.02f)return Refuse("End above validated crest");
            entryVelocity=velocity;entrySpeed=velocity.magnitude;
            leadLeft=motion.AnatomicalRightStance;
            float baseTime=tuning.duration[(int)traverse.Kind];
            float approach=Vector3.Distance(traverse.Start,prepFeet)+Vector3.Distance(prepFeet,nearFeet);
            float depthTravel=Vector3.Distance(crestFeet,farFeet);
            float runGain=HighTraversal?1f:Mathf.Lerp(1f,.77f,Mathf.InverseLerp(1.4f,5.7f,entrySpeed));
            traverseDuration=baseTime*(jesse?tuning.jesseTimeScale:tuning.walterTimeScale)*runGain+
                Mathf.Max(0,approach-.17f)/Mathf.Clamp(entrySpeed,1.3f,4.7f)+
                Mathf.Max(0,depthTravel-1f)*.18f;
            if(HighTraversal && !traverse.Mount)
            {
                traverseDuration+=tuning.highCrossingExtra;
                // A far-side drop gets at least approximately the physical fall
                // time before recovery. Compressing a 1.8m descent into 0.35s
                // caused high root acceleration and a late snap into the plants.
                float drop=Mathf.Max(0,crestFeet.y-traverse.End.y);
                float descentTime=Mathf.Sqrt(2f*drop/9.81f);
                traverseDuration=Mathf.Max(traverseDuration,descentTime/.17f);
            }
            if(!HighTraversal&&traverse.Kind!=TraversalKind.StepOver)
            {
                // The motor capsule is taller than the articulated crouched body.
                // Give medium lifts and far-side drops enough travel time without
                // turning a low vault into the extended high-climb animation.
                float rise=Mathf.Max(0,crestFeet.y-traverse.Start.y);
                traverseDuration=Mathf.Max(traverseDuration,Mathf.Sqrt(2f*rise/9.81f)*.60f/.22f);
                if(!traverse.Mount)
                {
                    float drop=Mathf.Max(0,crestFeet.y-traverse.End.y);
                    traverseDuration=Mathf.Max(traverseDuration,Mathf.Sqrt(2f*drop/9.81f)*.68f/.19f);
                }
            }
            traverseDuration=Mathf.Clamp(traverseDuration,.52f,tuning.maximumDuration);
            // Preflight the complete warped arc, at sub-capsule spacing, before
            // taking movement ownership. No physics state is modified on denial.
            Vector3 previous=traverse.Start;
            int samples=Mathf.Clamp(Mathf.CeilToInt((traverse.Height+approach+depthTravel+Mathf.Abs(crestFeet.y-traverse.End.y))/.055f),28,128);
            using(pathCost.Auto())
            for(int i=1;i<=samples;i++)
            {
                Vector3 point=TraversalPathAt(i/(float)samples);
                if(!TraversalCapsule(previous,point))return Refuse("Blocked swept capsule or overhead");
                previous=point;
            }
            if(!traverse.Support || !traverse.LandingSupport || !traverse.FaceCollider)return Refuse("Support lost before takeoff");
            anchorPosition=traverse.Support.transform.position;anchorRotation=traverse.Support.transform.rotation;supportBounds=traverse.Support.bounds;
            landingPosition=traverse.LandingSupport.transform.position;landingRotation=traverse.LandingSupport.transform.rotation;landingBounds=traverse.LandingSupport.bounds;
            facePosition=traverse.FaceCollider.transform.position;faceRotation=traverse.FaceCollider.transform.rotation;faceBounds=traverse.FaceCollider.bounds;
            if(traverse.HasFootSupport && traverse.FootSupportCollider){bracePosition=traverse.FootSupportCollider.transform.position;braceRotation=traverse.FootSupportCollider.transform.rotation;braceBounds=traverse.FootSupportCollider.bounds;}
            launchGround=null;
            if(Physics.Raycast(traverse.Start+Vector3.up*.14f,Vector3.down,out var groundHit,.34f,World,QueryTriggerInteraction.Ignore))
                launchGround=groundHit.collider;
            traversalAudio??=new TraversalAudio(transform);
            traversalEvents=0;peakFallSpeed=0;traverseClock=0;
            oldTraversalStep=body.stepOffset;ownsTraversalStep=true;body.stepOffset=0;
            landingClearance=0;
            WorldTraversalActive=true;TraversalDenial="";TraversalPhase="Alignment";traversalLookFrame=Time.frameCount;
            jumpGather=jumpPose=turnRate=0;menu.HandsBusy=true;velocity=Vector3.zero;vertical=0;
            Weapon.Show(false);motion.ResetFootContacts();ground.Rest();
            return AdvanceWorldTraversal(dt);
        }

        bool TraversalSupportsValid()
        {
            bool Fixed(Collider c,Vector3 position,Quaternion rotation,Bounds previous,float tolerance)
            {
                if(!c || !c.enabled || !c.gameObject.activeInHierarchy || Vector3.Distance(c.transform.position,position)>=tolerance || Quaternion.Angle(c.transform.rotation,rotation)>=2f)return false;
                Bounds now=c.bounds;
                return Vector3.Distance(now.center,previous.center)<tolerance && Vector3.Distance(now.size,previous.size)<tolerance*2;
            }
            return Fixed(traverse.Support,anchorPosition,anchorRotation,supportBounds,.035f) &&
                Fixed(traverse.LandingSupport,landingPosition,landingRotation,landingBounds,.045f) &&
                Fixed(traverse.FaceCollider,facePosition,faceRotation,faceBounds,.035f) &&
                (!traverse.HasFootSupport || Fixed(traverse.FootSupportCollider,bracePosition,braceRotation,braceBounds,.035f));
        }
        void TraversalCue(int id,TraversalSoundCue cue,Collider surface,Vector3 point,float intensity=1)
        {
            int bit=1<<id;if((traversalEvents&bit)!=0)return;traversalEvents|=bit;
            traversalAudio?.Contact(cue,surface,point,intensity);
        }
        void TraversalPoseEvents(float p,float dt)
        {
            TraversalPhase=p<.13f?"Alignment":p<.26f?"Takeoff":p<.36f?"Grab":
                HighTraversal&&p<.58f?"PullUp":p<.79f?"Transfer":p<.93f?"Landing":"Recovery";
            if(p>=.14f)TraversalCue(0,TraversalSoundCue.Takeoff,launchGround,traverse.Start,.75f);
            if(motion.TraversalPalmLoad>=.94f&&motion.TraversalPalmError<.045f&&traverse.HasLeftPalm)
                TraversalCue(1,TraversalSoundCue.LeftHand,traverse.Support,traverse.LeftPalm,.88f);
            if(motion.TraversalSecondPalmLoad>=.94f&&motion.TraversalSecondPalmError<.045f&&traverse.HasRightPalm)
                TraversalCue(2,TraversalSoundCue.RightHand,traverse.Support,traverse.RightPalm,.88f);
            if(traverse.HasFootSupport&&motion.TraversalWallFootLoad>=.94f&&motion.TraversalWallFootError<.045f)
                TraversalCue(3,TraversalSoundCue.FootBrace,traverse.FootSupportCollider,traverse.FootSupport,.75f);
            if(p>=.40f)TraversalCue(4,TraversalSoundCue.Cloth,traverse.Support,transform.position+Vector3.up*.9f,.55f);
            if(HighTraversal&&p>=.43f&&(traversalEvents&6)!=0)TraversalCue(5,TraversalSoundCue.Effort,traverse.Support,transform.position+Vector3.up*1.35f,.48f);
            // Ground sound is driven only by the actual supported final settle
            // below, never simply by elapsed animation time.
        }

        internal bool AdvanceWorldTraversal(float dt)
        {
            if(WorldSeatActive)return AdvanceSeat(dt);
            if(!WorldTraversalActive)return false;
            if(dt<=0)return true;
            if(Health.Dead || (Fall!=null&&Fall.Active) || !body.enabled || !TraversalSupportsValid())
            {AbortTraversal("Support or actor invalidated",true);return true;}
            var sw=System.Diagnostics.Stopwatch.GetTimestamp();
            if(traversalLookFrame!=Time.frameCount)
            {
                traversalLookFrame=Time.frameCount;
                Vector2 look=Probe.Active?TestLook:new Vector2(Input.GetAxisRaw("Mouse X"),Input.GetAxisRaw("Mouse Y"));
                TestLook=Vector2.zero;yaw+=look.x*2.35f*menu.Sensitivity;
                pitch=Mathf.Clamp(pitch-look.y*1.93f*menu.Sensitivity,-25,54);
                if(!Probe.Active)distance=Mathf.Clamp(distance-Input.mouseScrollDelta.y*.16f,.92f,2.48f);
                RequestedGait=ReadGait(dt);lastGroundTick=Time.frameCount;
            }
            using(pathCost.Auto())
            {
                int steps=Mathf.Clamp(Mathf.CeilToInt(dt/.015f),1,12);
                for(int i=0;i<steps;i++)
                {
                    float d=dt/steps;
                    float nextClock=Mathf.Min(traverseDuration,traverseClock+d);
                    Vector3 goal=TraversalPathAt(nextClock/traverseDuration);
                    if(!TraversalCapsule(transform.position,goal))
                    {AbortTraversal("Route obstructed during action",true);return true;}
                    Vector3 before=transform.position;
                    CollisionFlags flags=body.Move(goal-before);
                    Vector3 error=transform.position-goal;
                    if(error.sqrMagnitude>.055f*.055f || (flags&CollisionFlags.Above)!=0)
                    {AbortTraversal("Controller contact stopped motion",true);return true;}
                    peakFallSpeed=Mathf.Max(peakFallSpeed,Mathf.Max(0,(before.y-transform.position.y)/Mathf.Max(.001f,d)));
                    landingClearance=Mathf.Max(landingClearance,error.magnitude);
                    traverseClock=nextClock;
                }
            }
            // Alignment carries through preparation rather than snapping yaw.
            transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(traverse.Forward),dt*250f);
            motion.AdaptiveTraversalPose(traverse.Kind,TraversalProgress,traverse.Start,traverse.End,traverse.Lip,traverse.Forward,
                traverse.LeftPalm,traverse.RightPalm,traverse.HasLeftPalm,traverse.HasRightPalm,traverse.FootSupport,
                traverse.HasFootSupport,traverse.Mount,leadLeft,dt,traverse.Depth,entrySpeed);
            TraversalPoseEvents(TraversalProgress,dt);
            menu.HandsBusy=true;

            Doors.Tick(Vector3.zero,dt);
            TraversalMotorMs=(float)((System.Diagnostics.Stopwatch.GetTimestamp()-sw)*1000.0/System.Diagnostics.Stopwatch.Frequency);
            if(traverseClock>=traverseDuration)
            {
                // Real two-foot destination was validated, now settle into the
                // actual ground using the controller and verify support again.
                var flag=body.Move(Vector3.down*.038f);
                if((flag&CollisionFlags.Below)==0&&!body.isGrounded)
                {AbortTraversal("Landing support no longer present",true);return true;}
                float landingSpeed=Mathf.Min(peakFallSpeed,Mathf.Sqrt(2f*9.81f*Mathf.Max(0,crestFeet.y-traverse.End.y)));
                float severity=Mathf.Clamp01(landingSpeed/7f);
                motion.Land=Mathf.Max(traverse.Mount?.11f:.17f,severity*.60f);
                Health.Land(landingSpeed);
                TraversalCue(6,TraversalSoundCue.Landing,traverse.LandingSupport,transform.position,Mathf.Lerp(.45f,.85f,severity));
                TraversalCompletionCount++;
                EndTraversal(false,false);
            }
            return true;
        }

        void AbortTraversal(string reason,bool unsupported)
        {
            TraversalDenial=reason;TraversalAbortCount++;EndTraversal(true,unsupported);
        }
        void EndTraversal(bool aborted,bool unsupported)
        {
            WorldTraversalActive=false;traverseClock=0;
            TraversalPhase=aborted?"Abort":"Complete";
            if(ownsTraversalStep&&body&&body.enabled){body.stepOffset=oldTraversalStep;}
            ownsTraversalStep=false;
            menu.HandsBusy=false;turnRate=jumpGather=jumpPose=0;
            bool falling=unsupported&&body&&body.enabled&&!body.isGrounded&&!Health.Dead&&!(Fall!=null&&Fall.Active);
            Jumping=falling;boardJump=false;launchSpeed=3.98f;
            vertical=falling?-Mathf.Min(4f,peakFallSpeed):-1.5f;
            if(falling)motion.Air=.52f;
            else motion.Air=-1;
            Vector2 intent=Probe.Active?Probe.InputVector:new Vector2((Input.GetKey(KeyCode.D)?1:0)-(Input.GetKey(KeyCode.A)?1:0),
                (Input.GetKey(KeyCode.W)?1:0)-(Input.GetKey(KeyCode.S)?1:0));
            Vector3 resume=Quaternion.Euler(0,yaw,0)*Vector3.ClampMagnitude(new Vector3(intent.x,0,intent.y),1);
            // Momentum carries only when the player still requests movement.
            velocity=aborted||falling||resume.sqrMagnitude<.04f?Vector3.zero:
                resume*Mathf.Min(HighTraversal?1.15f:2.65f,Mathf.Max(.65f,entrySpeed*.62f));
            ground.Rest();lastGroundTick=Time.frameCount;
            motion.ClearAdaptiveTraversalPose();motion.ResetFootContacts();
            if(aborted)motion.Drive(0,Mathf.Max(.001f,Time.deltaTime));
            traverse.Support=null;traverse.LandingSupport=null;
        }
        internal void CancelWorldTraversal()
        {
            if(WorldSeatActive)FinishSeat();
            if(!WorldTraversalActive)return;
            AbortTraversal("Cancelled by existing owner transition",false);
        }
        internal void DisposeTraversalAudio(){traversalAudio?.Dispose();traversalAudio=null;}
    }
}
