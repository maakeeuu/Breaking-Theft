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
        Transform[] tracked;Vector3[] prePos,limbVelocity,limbSpin;Quaternion[] preRot;
        Vector3 input,normal,point,catchDirection,localReaction;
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
        internal Vector3 CatchVelocity=>catchDirection*(Mathf.Clamp01(catchTime/.22f)*1.45f);
        internal Vector3 CaptureStep=>catchDirection;
        internal int PhysicalParts=>walk.Fall.Active?walk.Fall.PartCount:(arm?2:0);
        internal int ReactionCount{get;private set;}
        internal int LocalSolverTicks{get;private set;}
        internal float PeakAppliedDeflection{get;private set;}
        internal int CatchCount{get;private set;}
        internal int FullCount{get;private set;}
        internal Vector3 Centre=>walk.Fall.Active?walk.Fall.Focus:(hips.position*.52f+chest.position*.27f+(lf.position+rf.position)*.105f);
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
            tracked=new Transform[names.Length];prePos=new Vector3[names.Length];preRot=new Quaternion[names.Length];
            limbVelocity=new Vector3[names.Length];limbSpin=new Vector3[names.Length];
            for(int i=0;i<names.Length;i++){tracked[i]=byName[names[i]];samples[tracked[i]]=i;}
        }
        internal void BeginMove(Vector3 requested,float vertical,float dt)
        {
            if(previousMove!=Time.frameCount-1)Reset();
            previousMove=Time.frameCount;window=true;input=requested;mid=vertical;closing=0;candidate=null;movingQuery=false;
            catchTime=Mathf.Max(0,catchTime-dt);cooldown=Mathf.Max(0,cooldown-dt);
            if(capsule.isGrounded)lastSupport=Time.time;
            ScanMovingContact();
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
            if(footSampleFrame==Time.frameCount-1 && footSupport.Active)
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
            var wish=Vector3.ProjectOnPlane(input,Vector3.up)*.20f+flat*(closing*.40f);
            var capture=com+wish*BodyImpactMath.CaptureOffset(1f,height);
            outside=BodyImpactMath.SupportOutside(capture.x,capture.z,a.x,a.z,b.x,b.z,left,right,.105f);
            CapturePoint=capture;
            if(count==0)return false; // no measured support from which to step
            var step=Vector3.ClampMagnitude(Vector3.ProjectOnPlane(capture-root.position,Vector3.up),.56f);
            if(step.sqrMagnitude<.015f)return outside<=.09f;
            if(Physics.SphereCast(root.position+Vector3.up*.39f,.17f,step.normalized,out _,step.magnitude,World,QueryTriggerInteraction.Ignore))return false;
            if(!Physics.Raycast(root.position+step+Vector3.up*.44f,Vector3.down,out var h,.78f,World,QueryTriggerInteraction.Ignore)
                 || h.normal.y<.68f || Mathf.Abs(h.point.y-root.position.y)>.29f)return false;
            stepHeading=step.normalized;return true;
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
            if(!candidate || closing<2.15f)ScanMovingContact();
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
            if(kind==3 && canStep && stepHeading.sqrMagnitude>.80f){catchDirection=stepHeading;catchTime=.26f;CatchCount++;}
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
            ReleaseArm();FullCount++;catchTime=0;mode=BodyMode.Animated;
            walk.Keys.Pocket();walk.Cash.Pocket();walk.Weapon.Show(false);
            capsule.enabled=false;walk.Fall.StartGround(speed,spin,this);
            return true;
        }
        internal void SegmentMotion(Transform bone,out Vector3 v,out Vector3 spin)
        {
            if(Time.frameCount-previousSample<=1 && samples.TryGetValue(bone,out int i))
            {v=limbVelocity[i];spin=limbSpin[i];return;}
            v=spin=Vector3.zero;
        }
        internal void Pose(float dt)
        {
            if(previousMove!=Time.frameCount || window || walk.Fall.Active || walk.Health.Dead || walk.Pool.Wet)return;
            footSupport=motion.FootSupport;footSampleFrame=Time.frameCount;
            if(mode!=BodyMode.Animated)
            {
                age+=dt;
                float r=Mathf.SmoothStep(0,1,Mathf.Clamp01(age/.09f))*(1-Mathf.SmoothStep(0,1,Mathf.Clamp01(age/period)))*energy;
                var lean=root.right*(localReaction.z*8.0f*r)-root.forward*(localReaction.x*10.0f*r);
                float angle=lean.magnitude;var q=angle>.001f?Quaternion.AngleAxis(angle,lean/angle):Quaternion.identity;
                if(!motion.RightHandBusy && !walk.Weapon.Aiming && !walk.Weapon.Reloading)
                {
                    spine.rotation=q*spine.rotation;chest.rotation=Quaternion.Slerp(Quaternion.identity,q,.42f)*chest.rotation;
                    head.rotation=Quaternion.Slerp(Quaternion.identity,Quaternion.Inverse(q),.48f)*head.rotation;
                }
                if(arm)
                {
                    if(!arm.Apply(dt))ReleaseArm();
                    else PeakAppliedDeflection=Mathf.Max(PeakAppliedDeflection,arm.AppliedDeflection);
                }
                if(age>=period){ReleaseArm();mode=BodyMode.Animated;}
            }
            float inv=1/Mathf.Max(.008f,dt);bool valid=previousSample==Time.frameCount-1;
            for(int i=0;i<tracked.Length;i++)
            {
                var t=tracked[i];Vector3 p=t.position-root.position;
                limbVelocity[i]=valid?Vector3.ClampMagnitude((p-prePos[i])*inv,3f):Vector3.zero;
                limbSpin[i]=valid?Vector3.ClampMagnitude(BodyJointMuscle.AngularDelta(preRot[i],t.rotation)*inv,7f):Vector3.zero;
                prePos[i]=p;preRot[i]=t.rotation;
            }
            previousSample=Time.frameCount;
        }
        void CountSolver(int ticks){LocalSolverTicks+=ticks;}
        void ReleaseArm(){if(!arm)return;arm.Sleep();arm=null;}
        internal void Reset(){ReleaseArm();mode=BodyMode.Animated;energy=age=period=catchTime=cooldown=0;window=false;previous=null;previousMove=previousSample=footSampleFrame=-2;footSupport=default;catchDirection=Vector3.zero;lastSupport=-10f;}
        internal void Dispose()=>Reset();
    }
}
