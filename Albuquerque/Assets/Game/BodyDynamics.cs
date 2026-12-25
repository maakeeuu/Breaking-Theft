using System.Collections.Generic;
using UnityEngine;

namespace ABQ
{
    internal enum BodyMode { Animated,PhysicalReaction,PartialRagdoll,ActiveBalance,FullRagdoll,Recovery }

    // Only the ordinary, unoccupied Walk.Move opens this contact window.
    // Zero root writes: the normal motor consumes CatchVelocity or yields to DriverFall.
    internal sealed class BodyDynamics
    {
        readonly Walk walk;readonly CharacterController capsule;readonly Cast cast;readonly WalterMotion motion;
        readonly Transform root,hips,chest,head,spine,lf,rf;
        readonly Transform[] upper=new Transform[2],lower=new Transform[2],hand=new Transform[2];
        readonly Dictionary<Transform,int> samples=new();
        readonly Collider[] movingContacts=new Collider[10];
        readonly BodySupportPatch balancePatch=new();
        // Same anatomical segment topology and base masses as pedestrian DriverFall.Link.
        // These are gameplay mass fractions, not diagnostic anthropometry. Scale cancels in COM.
        static readonly float[] segmentMass={12f,10f,13.6f,5f,3f,1.52f,8f,3.05f,3f,1.52f,8f,3.05f,.48f,.48f,.95f,.95f,1.4f};
        static readonly int[] segmentDistal={1,2,16,-1,5,12,7,14,9,13,11,15,-1,-1,-1,-1,3};
        // Double-buffer finished poses once per render. Only a genuine physics handoff needs
        // angular/linear derivatives. No 17 inverse quaternions + atan2 calls per walking frame.
        Vector3[] segmentPivot=new Vector3[17],priorPivot=new Vector3[17];
        Quaternion[] segmentRotation=new Quaternion[17],priorRotation=new Quaternion[17];
        float derivativeInverse;
        Vector3 comRelative,previousCom,comVelocity,impactAxis,posturalAxis;
        float hitHeight,catchSpan,catchStrength;int reactionSide;
        bool massReady,lastCastJesse,followAvailable;
        internal int FollowStepCount{get;private set;}
        internal float CentreSupportMargin{get;private set;} // + inside support, - outside, -infinity in flight
        internal int MeasuredSupports{get;private set;}
        internal Vector3 CentreVelocity=>walk.Fall.Active?walk.Fall.MassVelocity:comVelocity;
        internal Vector3 PredictedCentre{get;private set;}
        readonly Transform[] tracked;
        Vector3 input,normal,point,catchDirection,localReaction,queryRoot;
        float mid,closing,lastSupport,cooldown,catchTime,energy,age,period,lastSeen;
        Collider candidate,previous;
        int previousMove=-2,previousSample=-2,footSampleFrame=-2;
        MotionSupportReadout footSupport;
        bool window,movingQuery;
        BodyMode mode;
        PartialArmReaction arm;
        internal BodyMode Mode=>walk.Fall.Active?(walk.Fall.GettingUp?BodyMode.Recovery:BodyMode.FullRagdoll):mode;
        internal float LastImpulse{get;private set;}
        internal bool LastFromMovingQuery{get;private set;}
        internal int LastSupportCount{get;private set;}
        internal float LastCaptureOutside{get;private set;}
        internal bool LastStepClear{get;private set;}
        internal Vector3 LastContact{get;private set;}
        internal Vector3 CapturePoint{get;private set;}
        internal Vector3 CatchVelocity
        {
            get {
                if(catchTime<=0 || catchSpan<=0)return Vector3.zero;
                float u=1f-Mathf.Clamp01(catchTime/catchSpan);
                // Smooth load to push and unload. Root motion still passes through Walk's collision sweep.
                float shape=4f*u*(1f-u);
                return catchDirection*(catchStrength*shape);
            }
        }
        internal Vector3 CaptureStep=>catchDirection;
        internal int PhysicalParts=>walk.Fall.Active?walk.Fall.PartCount:(arm?2:0);
        internal int ReactionCount{get;private set;}
        internal int LocalSolverTicks{get;private set;}
        internal float PeakAppliedDeflection{get;private set;}
        internal int CatchCount{get;private set;}
        internal int FullCount{get;private set;}
        internal Vector3 Centre=>walk.Fall.Active?walk.Fall.MassCentre:root.position+comRelative;
        float Mass=>cast.IsJesse?68.4f:74.48f;
        const int World=(1<<0)|(1<<9);
        internal BodyDynamics(Walk owner,CharacterController body)
        {
            walk=owner;capsule=body;root=owner.transform;cast=owner.GetComponent<Cast>();motion=owner.GetComponent<WalterMotion>();
            var byName=new Dictionary<string,Transform>();
            foreach(var t in root.Find("Walter").GetComponentsInChildren<Transform>(true))
                if(t.name.StartsWith("WW_",System.StringComparison.Ordinal))byName[t.name.Substring(3)]=t;
            hips=byName["Hips"];spine=byName["Spine"];chest=byName["Chest"];head=byName["Head"];
            lf=byName["FootL"];rf=byName["FootR"];
            for(int i=0;i<2;i++){var s=i==0?"L":"R";upper[i]=byName["Arm"+s];lower[i]=byName["Elbow"+s];hand[i]=byName["Hand"+s];}
            var names=new[]{"Hips","Spine","Chest","Head","ArmL","ElbowL","ThighL","KneeL","ArmR","ElbowR","ThighR","KneeR","HandL","HandR","FootL","FootR","Neck"};
            tracked=new Transform[names.Length];
            for(int i=0;i<names.Length;i++){tracked[i]=byName[names[i]];samples[tracked[i]]=i;}
            SampleCentre(false,0);
        }

        void SampleCentre(bool continuous,float elapsed)
        {
            var position=root.position;var forward=root.forward;
            var oldP=priorPivot;priorPivot=segmentPivot;segmentPivot=oldP;
            var oldQ=priorRotation;priorRotation=segmentRotation;segmentRotation=oldQ;
            for(int i=0;i<tracked.Length;i++){
                tracked[i].GetPositionAndRotation(out var world,out segmentRotation[i]);segmentPivot[i]=world-position;
            }
            Vector3 sum=Vector3.zero;float total=0;
            for(int i=0;i<tracked.Length;i++)
            {
                var a=segmentPivot[i];int tip=segmentDistal[i];
                Vector3 centre;
                if(tip>=0)centre=(a+segmentPivot[tip])*.5f;
                else if(i==3)centre=a+(a-segmentPivot[16]).normalized*.075f;
                else if(i==12 || i==13)centre=a+(a-segmentPivot[i==12?5:9]).normalized*.0575f;
                else centre=a+forward*.0825f;
                sum+=segmentMass[i]*centre;total+=segmentMass[i];
            }
            comRelative=sum/total;var next=position+comRelative;
            bool valid=continuous && massReady && lastCastJesse==cast.IsJesse && (next-previousCom).sqrMagnitude<.85f*.85f;
            derivativeInverse=valid?BodyImpactMath.SampleRate(elapsed):0;
            valid=derivativeInverse>0;
            comVelocity=valid?Vector3.Lerp(comVelocity,Vector3.ClampMagnitude((next-previousCom)/elapsed,11f),1f-Mathf.Exp(-elapsed*18f)):
                Vector3.zero;
            previousCom=next;massReady=true;lastCastJesse=cast.IsJesse;
        }

        // Foot targets describe ankle coordinates. Roll determines which part of the measured
        // .28 m shoe is under load. A narrow stair tread only supports the real sampled patch.
        void AddShoe(bool loaded,FootContactReadout foot,Vector3 actual,bool readout,Vector3 facing)
        {
            if(!loaded)return;
            float heel=-.080f,toe=.178f,width=.044f;
            if(readout && foot.Phase==FootContactPhase.HeelStrike){toe=.03f;width=.036f;}
            if(readout && foot.Phase==FootContactPhase.ToeOff){heel=.073f;width=.038f;}
            if(readout && foot.Tread){actual=foot.SolePoint;heel=-.042f;toe=.042f;}
            balancePatch.AddSole(actual.x,actual.z,facing.x,facing.z,heel,toe,width);
        }
        void MakePatch(bool left,bool right,bool readout)
        {
            balancePatch.Clear();
            AddShoe(left,footSupport.Left,readout?footSupport.Left.Actual:lf.position,readout,root.forward);
            AddShoe(right,footSupport.Right,readout?footSupport.Right.Actual:rf.position,readout,root.forward);
        }
        void MeasureSupport()
        {
            bool left=footSupport.Active && Loaded(footSupport.Left);
            bool right=footSupport.Active && Loaded(footSupport.Right);
            MeasuredSupports=(left?1:0)+(right?1:0);
            MakePatch(left,right,true);var com=Centre;
            CentreSupportMargin=-balancePatch.SignedDistance(com.x,com.z);
            float floor=left?footSupport.Left.SolePoint.y:right?footSupport.Right.SolePoint.y:root.position.y;
            if(left && right)floor=(footSupport.Left.SolePoint.y+footSupport.Right.SolePoint.y)*.5f;
            PredictedCentre=com+Vector3.ProjectOnPlane(comVelocity,Vector3.up)*BodyImpactMath.CaptureOffset(1f,com.y-floor);
        }
        internal void BeginMove(Vector3 requested,float vertical,float dt)
        {
            if(previousMove!=Time.frameCount-1)Reset();
            previousMove=Time.frameCount;window=true;input=requested;mid=vertical;closing=0;candidate=null;movingQuery=false;
            bool ending=catchTime>0 && catchTime<=dt;
            catchTime=Mathf.Max(0,catchTime-dt);cooldown=Mathf.Max(0,cooldown-dt);
            if(ending && followAvailable)TryFollowStep();
            if(capsule.isGrounded)lastSupport=Time.time;
            queryRoot=root.position;ScanMovingContact();
        }
        internal void Observe(ControllerColliderHit hit)
        {
            if(!window || !hit.collider || hit.collider.isTrigger || Mathf.Abs(hit.normal.y)>.48f)return;
            SelectContact(hit.collider,hit.rigidbody,hit.point,hit.normal,false);
        }

        void SelectContact(Collider col,Rigidbody rb,Vector3 position,Vector3 outward,bool fromQuery)
        {
            if(rb && rb.transform.IsChildOf(root))return;
            var other=rb?rb.GetPointVelocity(position):Vector3.zero;
            if(fromQuery && other.sqrMagnitude<.20f*.20f)return;
            float relative=Vector3.Dot(other-input,outward);
            if(fromQuery && Vector3.Dot(other,outward)<.12f)return; // surface must move into actor
            float transfer=BodyImpactMath.Transfer(relative,rb && !rb.isKinematic?rb.mass:0,Mass);
            if(transfer<=closing)return;
            closing=transfer;normal=outward;point=position;candidate=col;movingQuery=fromQuery;
        }

        // CharacterController callbacks are generated by its own Sweep/Move, not by
        // every incoming Rigidbody. Check genuine margins of contact immediately
        // before and (if necessary) after Move, including when input is zero.
        // No queries on pool/vehicle/etc paths and no allocation in an ordinary frame.
        void ScanMovingContact()
        {
            Vector3 scale=root.lossyScale;
            float radius=capsule.radius*Mathf.Max(Mathf.Abs(scale.x),Mathf.Abs(scale.z));
            float spineHalf=Mathf.Max(0,capsule.height*.5f*Mathf.Abs(scale.y)-radius);
            Vector3 centre=root.TransformPoint(capsule.center), axis=root.up;
            Vector3 a=centre-axis*spineHalf,b=centre+axis*spineHalf;
            const float contactBand=.012f;
            int n=Physics.OverlapCapsuleNonAlloc(a,b,radius+contactBand,movingContacts,World,QueryTriggerInteraction.Ignore);
            for(int i=0;i<n;i++)
            {
                var col=movingContacts[i];movingContacts[i]=null;
                if(!col)continue;
                var rb=col.attachedRigidbody;
                if(!rb || rb.isKinematic || rb.transform.IsChildOf(root) || rb.IsSleeping())continue;
                // Closest position on capsule's axis to a side surface. The projected
                // bounds-centre sample covers a narrow moving object between the
                // evenly-spaced trunk samples. Reject merely nearby objects.
                float best=float.PositiveInfinity;Vector3 at=default, outward=default;
                for(int sample=0;sample<6;sample++)
                {
                    float y=sample==5?Mathf.Clamp(Vector3.Dot(col.bounds.center-centre,axis),-spineHalf,spineHalf):
                        Mathf.Lerp(-spineHalf,spineHalf,sample*.25f);
                    Vector3 p=centre+axis*y;
                    Vector3 nearest=col.ClosestPoint(p);
                    Vector3 difference=p-nearest;float separation=difference.magnitude;
                    if(separation>radius+contactBand || separation>=best)continue;
                    Vector3 away=separation>.0005f?difference/separation:
                        Vector3.ProjectOnPlane(p-col.bounds.center,axis).normalized;
                    if(away.sqrMagnitude<.7f || Mathf.Abs(away.y)>.48f)continue;
                    best=separation;at=nearest;outward=away;
                }
                if(best<float.PositiveInfinity)SelectContact(col,rb,at,outward,true);
            }
        }
        static bool Loaded(FootContactReadout foot)=>foot.Supported &&
            (foot.Phase==FootContactPhase.HeelStrike || foot.Phase==FootContactPhase.Planted || foot.Phase==FootContactPhase.ToeOff) &&
            foot.Clearance<=.055f && foot.Clearance>=-.08f;

        bool FallbackSupport(Transform foot,bool planned,out Vector3 p)
        {
            // First frame after a reset: use measured ground beneath a planned
            // stance foot, never silently treat an airborne Swing as a load.
            p=foot.position;
            if(!planned || Time.time-lastSupport>.055f)return false;
            if(!Physics.Raycast(foot.position+Vector3.up*.035f,Vector3.down,out var h,.27f,World,QueryTriggerInteraction.Ignore) ||
                h.normal.y<.58f)return false;
            p=h.point;return true;
        }

        bool SupportStep(Vector3 direction,out float outside,out int count,out Vector3 stepHeading)
        {
            bool left,right;Vector3 a,b;
            bool fresh=footSampleFrame==Time.frameCount-1 && footSupport.Active;
            if(fresh)
            {
                // Latest completed terrain pass, not the current frame's not-yet-run IK.
                // A sole patch under a swinging shoe is terrain information only; it is
                // not part of the support polygon until the stance actually bears load.
                left=Loaded(footSupport.Left);right=Loaded(footSupport.Right);
                a=footSupport.Left.SolePoint;b=footSupport.Right.SolePoint;
            }
            else
            {
                left=FallbackSupport(lf,motion.PlannedLeftStance,out a);
                right=FallbackSupport(rf,motion.PlannedRightStance,out b);
            }
            count=(left?1:0)+(right?1:0);stepHeading=Vector3.zero;
            var com=Centre;Vector3 flat=Vector3.ProjectOnPlane(direction,Vector3.up).normalized;
            float ground=left?(right?Mathf.Min(a.y,b.y):a.y):right?b.y:root.position.y;
            float height=Mathf.Max(.20f,com.y-ground);
            // Effective residual speed after bracing; capture point x+v/sqrt(g/h).
            // Grounded bracing removes part of the velocity, not the incoming normal direction.
            var preImpact=massReady?comVelocity:input;
            var wish=Vector3.ProjectOnPlane(preImpact,Vector3.up)*.20f+flat*(closing*.40f);
            var capture=com+wish*BodyImpactMath.CaptureOffset(1f,height);
            MakePatch(left,right,fresh);
            outside=balancePatch.Outside(capture.x,capture.z);
            CapturePoint=capture;
            if(count==0)return false; // no measured support from which to step
            var step=Vector3.ClampMagnitude(Vector3.ProjectOnPlane(capture-root.position,Vector3.up),.56f);
            if(step.sqrMagnitude<.015f)return outside<=.09f;
            if(Physics.SphereCast(root.position+Vector3.up*.39f,.17f,step.normalized,out _,step.magnitude,World,QueryTriggerInteraction.Ignore))return false;
            if(!Physics.Raycast(root.position+step+Vector3.up*.44f,Vector3.down,out var h,.78f,World,QueryTriggerInteraction.Ignore)
                 || h.normal.y<.68f || Mathf.Abs(h.point.y-root.position.y)>.29f)return false;
            stepHeading=step.normalized;return true;
        }
        void TryFollowStep()
        {
            // The first push must actually have run through the motor; no second scripted shuffle.
            bool eligible=followAvailable && mode==BodyMode.ActiveBalance && footSampleFrame==Time.frameCount-1;
            followAvailable=false;
            var residual=Vector3.ProjectOnPlane(PredictedCentre-root.position,Vector3.up);
            var toward=residual.normalized;float outside=balancePatch.Outside(PredictedCentre.x,PredictedCentre.z);
            if(!BodyImpactMath.NeedsFollowStep(eligible,MeasuredSupports,outside,
                   Vector3.Dot(comVelocity,toward),Vector3.Dot(toward,catchDirection)))return;
            float distance=Mathf.Clamp(outside,.14f,.34f);
            var where=root.position+toward*distance;
            if(Physics.SphereCast(root.position+Vector3.up*.39f,.17f,toward,out _,distance,World,QueryTriggerInteraction.Ignore) ||
               !Physics.Raycast(where+Vector3.up*.43f,Vector3.down,out var h,.73f,World,QueryTriggerInteraction.Ignore) ||
               h.normal.y<.68f || Mathf.Abs(h.point.y-root.position.y)>.23f)return;
            catchDirection=toward;catchSpan=catchTime=.245f;catchStrength=Mathf.Clamp(distance*3.1f,.5f,1f);
            FollowStepCount++;
        }
        internal bool EndMove(CollisionFlags flags,float dt)
        {
            bool accepted=window;window=false;
            if(!accepted || !capsule.enabled || walk.Health.Dead || walk.Pool.Wet || walk.Fall.Active)return false;
            bool heavyLand=(flags&CollisionFlags.Below)!=0 && mid< -8.1f;
            if(heavyLand)
            {
                walk.Health.Land(-mid);
                if(walk.Health.Dead)return true;
                return Release(input+Vector3.up*mid,Vector3.zero);
            }
            // No physics tick occurs inside this Move. A stationary capsule has already
            // scanned these exact bounds, including an incoming collider.
            if((!candidate || closing<2.15f) && (root.position-queryRoot).sqrMagnitude>.000004f)ScanMovingContact();
            if(!candidate || closing<=0)return false;
            bool repeated=previous==candidate && Time.time-lastSeen<.28f;
            if(repeated){lastSeen=Time.time;return false;}
            if(cooldown>0 || (Time.time-lastSupport>.18f && !walk.Jumping))return false;
            bool canStep=SupportStep(normal,out float outside,out int supports,out var stepHeading);
            int kind=BodyImpactMath.Grade(closing,outside,canStep);
            if(kind==0)return false;
            // Do not latch a harmless skin touch: only a real accepted hit enters
            // the debounce window. Continuous pressure still cannot pile up energy.
            previous=candidate;lastSeen=Time.time;
            LastImpulse=closing*Mass;LastContact=point;LastFromMovingQuery=movingQuery;
            LastSupportCount=supports;LastCaptureOutside=outside;LastStepClear=canStep;
            if(Probe.Active)Debug.Log($"ABQ BODY IMPACT grade={kind} transfer={closing:F2} Ns={LastImpulse:F1} source={(movingQuery?"moving-contact":"controller")} object={candidate.name} at={point} supports={supports} outside={outside:F3} stepClear={canStep} leftPhase={footSupport.Left.Phase} rightPhase={footSupport.Right.Phase} step={stepHeading}");
            if(kind==4)
            {
                // Impulse opposes incoming normal momentum, preserves tangential travel;
                // contact torque around COM derives from lever arm, not a random spin.
                var n=normal*closing;
                var angular=Vector3.ClampMagnitude(Vector3.Cross(point-Centre,n)/.34f,6f);
                return Release(input+n+Vector3.up*Mathf.Min(0,mid),angular);
            }
            cooldown=.32f;ReactionCount++;mode=(BodyMode)kind;
            age=0;period=kind==1?.40f:kind==2?.70f:.87f;
            localReaction=root.InverseTransformDirection(normal);energy=Mathf.Clamp(closing/4,.14f,1.3f);
            var lever=root.InverseTransformDirection(point-Centre);
            hitHeight=Mathf.Clamp01(Mathf.InverseLerp(-.38f,.46f,lever.y));
            // Measured point and normal generate angular recoil, including torsion for a shoulder brush.
            // A low leg hit and the same impulse at chest height no longer play the same upper-body pose.
            impactAxis=Vector3.ClampMagnitude(Vector3.Cross(lever,localReaction)*33f*energy,22f);
            posturalAxis=new Vector3(localReaction.z,0,-localReaction.x)*((kind==3?15f:kind==2?9f:4f)*energy);
            reactionSide=Vector3.Dot(point-root.position,root.right)<0?0:1;
            if(kind==3 && canStep && stepHeading.sqrMagnitude>.80f){
                catchDirection=stepHeading;catchSpan=Mathf.Lerp(.26f,.37f,Mathf.Clamp01(outside/.54f));catchTime=catchSpan;
                catchStrength=Mathf.Clamp(outside*4.8f,.86f,2.1f);followAvailable=true;CatchCount++;}
            if(kind>=2)
            {
                int side=Vector3.Dot(point-root.position,root.right)<0?0:1;
                if(side==1 && motion.RightHandBusy)side=0;
                ReleaseArm();PeakAppliedDeflection=0;
                var go=new GameObject("Local contact muscles");
                arm=go.AddComponent<PartialArmReaction>();arm.OnStop=CountSolver;
                arm.Bind(upper[side],lower[side],hand[side],root,Mass,normal,point,closing);
            }
            return false;
        }
        bool Release(Vector3 speed,Vector3 spin)
        {
            if(walk.Fall.Active || walk.Health.Dead)return false;
            ReleaseArm();FullCount++;catchTime=0;mode=BodyMode.Animated;MeasuredSupports=0;CentreSupportMargin=float.NegativeInfinity;
            walk.Keys.Pocket();walk.Cash.Pocket();walk.Weapon.Show(false);
            capsule.enabled=false;walk.Fall.StartGround(speed,spin,this);
            return true;
        }
        internal void SegmentMotion(Transform bone,out Vector3 v,out Vector3 spin)
        {
            if(Time.frameCount-previousSample<=1 && derivativeInverse>0 && samples.TryGetValue(bone,out int i)){
                v=Vector3.ClampMagnitude((segmentPivot[i]-priorPivot[i])*derivativeInverse,3f);
                spin=Vector3.ClampMagnitude(BodyJointMuscle.AngularDelta(priorRotation[i],segmentRotation[i])*derivativeInverse,7f);
                return;
            }
            v=spin=Vector3.zero;
        }
        internal void Pose(float dt)
        {
            if(previousMove!=Time.frameCount || window || walk.Fall.Active || walk.Health.Dead || walk.Pool.Wet)return;
            footSupport=motion.FootSupport;footSampleFrame=Time.frameCount;
            if(mode!=BodyMode.Animated)
            {
                age+=dt;
                // Impact first rotates the trunk around the measured contact lever. Corrective extension/
                // counterbalance follows with a different delay. Keep hand targets authoritative.
                float gate=1f-Mathf.SmoothStep(0,1,Mathf.InverseLerp(period*.72f,period,age));
                float early=BodyImpactMath.RecoilEnvelope(age,.078f)*gate;
                float late=BodyImpactMath.RecoilEnvelope(Mathf.Max(0,age-.025f),.15f)*gate;
                Vector3 recoil=impactAxis*early,brace=posturalAxis*late;
                // Trunk responds first at the contact lever; gaze stabilization and the far
                // arm follow. Clock in seconds, not one-frame impulses dependent on render FPS.
                float headLag=BodyImpactMath.RecoilEnvelope(Mathf.Max(0,age-.025f),.105f)*gate;
                float armLag=BodyImpactMath.RecoilEnvelope(Mathf.Max(0,age-.042f),.165f)*gate;
                bool handsFree=!motion.RightHandBusy && !walk.Weapon.Aiming && !walk.Weapon.Reloading;
                float blend=handsFree?1f:.32f;
                ApplyAxisDegrees(spine,root.TransformDirection(recoil*.33f+brace*.34f)*blend);
                ApplyAxisDegrees(chest,root.TransformDirection(recoil*(.26f+.18f*hitHeight)+brace*.32f)*blend);
                ApplyAxisDegrees(head,root.TransformDirection(-impactAxis*(.35f*headLag)-brace*.40f)*blend);
                if(handsFree){
                    int free=1-reactionSide;
                    Vector3 counter=-localReaction*.56f+Vector3.right*(free==0?-.44f:.44f)+Vector3.up*.23f;
                    Vector3 limb=lower[free].position-upper[free].position;
                    Vector3 raiseAxis=Vector3.Cross(limb.normalized,root.TransformDirection(counter.normalized));
                    ApplyAxisDegrees(upper[free],raiseAxis*((mode==BodyMode.ActiveBalance?24f:11f)*armLag*energy));
                }
                if(arm)
                {
                    if(!arm.Apply(dt))ReleaseArm();
                    else PeakAppliedDeflection=Mathf.Max(PeakAppliedDeflection,arm.AppliedDeflection);
                }
                if(age>=period){ReleaseArm();mode=BodyMode.Animated;}
            }
        }

        // A contact can affect free arms before the handset/door target, but handoff
        // samples come from the COMPLETED visual pose after those constraints. Only
        // this observer caches a pose; it never drives the skeleton or root.
        internal void CaptureFinalPose(float dt)
        {
            if(dt<=0 || walk.Fall.Active || walk.Health.Dead || walk.Pool.Wet || walk.Car.Occupied)return;
            bool walking=previousMove==Time.frameCount && !window;
            if(!walking && !walk.WorldSeatActive)return;
            using var profile=AnimationLabCost.Open(2);
            SampleCentre(previousSample==Time.frameCount-1,dt);
            if(walking){
                footSupport=motion.FootSupport;footSampleFrame=Time.frameCount;MeasureSupport();
            }else if(walk.SeatSupportData(out var l,out var r,out var seat,out var facing,out float depth)){
                bool LoadedSeatFoot(Transform foot,Vector3 pad){
                    var e=foot.position-pad;
                    return e.y>=.042f && e.y<=.149f && e.x*e.x+e.z*e.z<=.087f*.087f;
                }
                bool left=LoadedSeatFoot(lf,l),right=LoadedSeatFoot(rf,r);
                balancePatch.Clear();
                AddShoe(left,default,lf.position,false,facing);AddShoe(right,default,rf.position,false,facing);
                var hip=hips.position-seat;
                bool cushion=hip.y>0 && hip.y<=.175f && Mathf.Abs(Vector3.Dot(hip,facing))<=depth*.48f &&
                    Mathf.Abs(Vector3.Dot(hip,Vector3.Cross(Vector3.up,facing)))<.22f;
                if(cushion)balancePatch.AddSole(seat.x,seat.z,facing.x,facing.z,-.115f,.135f,.14f);
                MeasuredSupports=(left?1:0)+(right?1:0)+(cushion?1:0);
                var com=Centre;CentreSupportMargin=-balancePatch.SignedDistance(com.x,com.z);
                PredictedCentre=com+Vector3.ProjectOnPlane(comVelocity,Vector3.up)*BodyImpactMath.CaptureOffset(1f,com.y-(l.y+r.y)*.5f);
            }
            previousSample=Time.frameCount;
        }
        static void ApplyAxisDegrees(Transform joint,Vector3 axisDegrees)
        {
            float angle=axisDegrees.magnitude;
            if(angle>.001f)joint.rotation=Quaternion.AngleAxis(angle,axisDegrees/angle)*joint.rotation;
        }
        void CountSolver(int ticks){LocalSolverTicks+=ticks;}
        void ReleaseArm(){if(!arm)return;arm.Sleep();arm=null;}
        internal void Reset(){ReleaseArm();mode=BodyMode.Animated;energy=age=period=catchTime=cooldown=0;window=false;previous=null;previousMove=previousSample=footSampleFrame=-2;footSupport=default;catchDirection=Vector3.zero;catchSpan=catchStrength=0;followAvailable=false;lastSupport=-10f;massReady=false;derivativeInverse=0;comVelocity=Vector3.zero;MeasuredSupports=0;CentreSupportMargin=float.NegativeInfinity;}
        internal void Dispose()=>Reset();
    }
}
