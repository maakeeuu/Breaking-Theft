using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;
using Object=UnityEngine.Object;

namespace ABQ
{
    // Detached physics bodies, not Rigidbody components on the animated/scaled FBX.
    // Each body's origin is the proximal joint; the mesh still uses the original bones.
    internal sealed class DriverFall
    {
        readonly Walk walk;
        GameObject root;
        float age,settled,nextImpact,contactPeak,pendingCrash,riseTime,crashRead;
        float stepPeak,stepSlide,slideWork,lastFixed=-1,preTravel,stepTravel,pendingGlassDose,glassSpeed,lastContactAge,lastHoodFixed,traumaReserve;
        float savedFixed,cameraAge,startFov,startNear,savedBlur,launchFixed,lastRoadFixed,nextHoodShift;
        bool blurOverride;
        MotionBlur blur;
        PhysicsMaterial roadContact;
        Vector3 startEye,cameraInitial,lastCameraFocus;
        bool roadCandidateLogged,supportLogged;
        Quaternion startRotation;
        bool grounded,faceUp,crashSlow;
        int damageEvents;float peakContactSpeed;
        int mask=(1<<0)|(1<<9);
        Vector3 cameraBack,lastSafe,oldHead,standFeet;
        readonly List<BoneSnapshot> fallenPose=new(),initialPose=new();
        readonly List<Part> parts=new();
        readonly Collider[] recoveryContacts=new Collider[8];
        float wedgedStill,shiftStrength=.70f;
        Vector3 previousShift;
        bool shifted;
        internal bool RecoveryRoadSupport{get;private set;}
        internal float RecoverySupportSeconds=>settled;
        readonly Dictionary<(Rigidbody,Collider),float> lastLoadedContact=new();
        const float UsefulContactEnergy=6.25f;
        internal bool Active=>root!=null;
        internal int PartCount=>parts.Count;
        internal bool TryGetDebugPart(int index,out Vector3 origin,out Vector3 axisEnd,out float radius)
        {
            origin=axisEnd=default;radius=0;
            if(!Active || GettingUp || (uint)index>=(uint)parts.Count)return false;
            var cap=parts[index].Shape;
            float half=Mathf.Max(0,cap.height*.5f-cap.radius);
            origin=cap.transform.TransformPoint(cap.center-Vector3.up*half);
            axisEnd=cap.transform.TransformPoint(cap.center+Vector3.up*half);
            radius=cap.radius;return true;
        }
        internal bool GettingUp{get;private set;}
        internal bool StartedInSeat{get;private set;}
        internal int DamageEvents=>damageEvents;
        internal float HoodPenetration{get;private set;}
        internal int HoodContacts{get;private set;}
        internal float InitialForwardVelocity{get;private set;}
        internal float GroundedCarLead{get;private set;}
        internal float GroundedSpeedGap{get;private set;}
        internal float FirstGroundAge{get;private set;}
        internal float FirstGroundTravel{get;private set;}
        internal float FirstCoreGroundAge{get;private set;}
        internal float FirstCoreGroundTravel{get;private set;}
        internal bool FirstGroundWasCore{get;private set;}
        internal float FirstGroundImpulse{get;private set;}
        internal float LaunchGroundClearance{get;private set;}
        internal float MaxRoadRebound{get;private set;}
        internal float MaxGroundedSpin{get;private set;}
        internal float BodyMass{get;private set;}
        internal float StartCarLead{get;private set;}
        internal float FallAge=>age;
        internal int StartHealth{get;private set;}
        internal int FirstDamageHealth{get;private set;}
        internal float FirstDamageAge{get;private set;}
        internal float FatalAge{get;private set;}
        internal Vector3 VisualHead=>Active?parts[3].Body.transform.position:walk.transform.position;
        internal bool CrossedWindshield{get;private set;}
        internal Vector3 StartFocus{get;private set;}
        internal Vector3 Focus=>Active?(GettingUp?parts[0].Bone.position:parts[0].Body.transform.position):walk.transform.position;
        internal float TorsoTilt=>Active?Vector3.Angle(parts[0].Bone.position-parts[2].Bone.position,Vector3.down):0;
        internal Vector3 LastLaunch{get;private set;}
        sealed class Part
        {
            internal Transform Bone;
            internal Rigidbody Body;
            internal CapsuleCollider Shape;
            internal Vector3 LocalPos;
            internal Quaternion LocalRot,Offset,Target;
            internal int Parent=-1;
            internal float Muscle;
        }

        struct BoneSnapshot
        {
            internal Transform Bone;
            internal Vector3 Position;
            internal Quaternion Rotation;
        }

        bool footFall;
        int recoverySide;
        internal bool OnFootFall=>footFall && Active;
        internal int DrivenTicks{get;private set;}
        internal int GroundRecoverySide=>recoverySide;
        internal DriverFall(Walk actor){walk=actor;}

        // Same root hand-off and recovery lifecycle, with no dependency on the Mesa's
        // orientation, speed, glass, hood, road camera FOV or a previous car trip.
        internal void StartGround(Vector3 launch,Vector3 angular,BodyDynamics samples)
            =>Begin(launch,0,walk.transform.position,true,angular,samples);

        internal void Start(Vector3 launch,float closing,Vector3 safe)
            =>Begin(launch,closing,safe,false,Vector3.zero,null);

        void Begin(Vector3 launch,float closing,Vector3 safe,bool pedestrian,Vector3 angular,BodyDynamics samples)
        {
            if(Active)return;
            footFall=pedestrian;DrivenTicks=0;recoverySide=0;
            var bones=new Dictionary<string,Transform>();
            initialPose.Clear();lastLoadedContact.Clear();
            foreach(var b in walk.transform.Find("Walter").GetComponentsInChildren<Transform>(true))
                if(b.name.StartsWith("WW_"))
                {
                    bones[b.name.Substring(3)]=b;
                    initialPose.Add(new BoneSnapshot{Bone=b,Position=b.localPosition,Rotation=b.localRotation});
                }
            root=new GameObject(footFall?"Pedestrian fall":"Driver tumble");
            if(footFall)root.AddComponent<GroundMuscleClock>().Fall=this;
            LastLaunch=launch; lastSafe=safe; age=settled=nextImpact=contactPeak=riseTime=0; grounded=false;
            GettingUp=CrossedWindshield=false;
            StartedInSeat=closing>0;pendingCrash=closing;
            StartHealth=walk.Health.Hp;damageEvents=0;peakContactSpeed=0;HoodPenetration=0;
            stepPeak=stepSlide=slideWork=pendingGlassDose=glassSpeed=traumaReserve=0;lastFixed=lastHoodFixed=lastContactAge=-1;HoodContacts=0;
            preTravel=stepTravel=launch.magnitude;GroundedCarLead=GroundedSpeedGap=0;
            FirstGroundAge=FirstCoreGroundAge=-1;FirstGroundTravel=FirstCoreGroundTravel=FirstGroundImpulse=MaxRoadRebound=MaxGroundedSpin=0;FirstGroundWasCore=false;
            LaunchGroundClearance=float.PositiveInfinity;roadCandidateLogged=supportLogged=false;nextHoodShift=0;
            wedgedStill=0;shiftStrength=.70f;shifted=false;RecoveryRoadSupport=false;
            launchFixed=Time.fixedTime;lastRoadFixed=-10;
            cameraAge=0;startEye=walk.view.transform.position;startRotation=walk.view.transform.rotation;
            startFov=walk.view.fieldOfView;startNear=walk.view.nearClipPlane;
            FirstDamageHealth=StartHealth;FirstDamageAge=FatalAge=-1;
            crashSlow=StartedInSeat && !walk.Health.Dead;
            crashRead=crashSlow?.85f:0;
            // Short accent with finer collision steps, restored on exit/death.
            // Lower initial scale makes the actual seat-to-glass travel legible.
            if(crashSlow)
            {
                savedFixed=Time.fixedDeltaTime;Time.fixedDeltaTime=savedFixed*.25f;
                Time.timeScale=.075f;
            }
            // Preserve the user's normal graphics settings. Suppress blur only
            // during this fall/short glass accent, then restore it exactly.
            if(!footFall && walk.lighting.profile.TryGet(out blur))
            {
                savedBlur=blur.intensity.value;blurOverride=blur.intensity.overrideState;
                blur.intensity.Override(0);
            }
            var eye=walk.view.transform.position;
            cameraBack=Vector3.ProjectOnPlane(eye-walk.transform.position,Vector3.up).normalized;
            cameraInitial=cameraBack;
            if(cameraBack.sqrMagnitude<.1f || StartedInSeat)
                cameraBack=(Vector3.ProjectOnPlane(launch,Vector3.up).normalized*.26f-walk.transform.right*.96f).normalized;
            if(cameraBack.sqrMagnitude<.1f)cameraBack=-walk.transform.forward;
            if(cameraInitial.sqrMagnitude<.1f)cameraInitial=cameraBack;
            if(!StartedInSeat)
                roadContact=new PhysicsMaterial("Driver clothing on road"){
                                        dynamicFriction=.55f,staticFriction=.68f,bounciness=0f,
                    frictionCombine=PhysicsMaterialCombine.Maximum,bounceCombine=PhysicsMaterialCombine.Minimum};
            float massScale=walk.GetComponent<Cast>().IsJesse?.90f:.98f;
            int Link(string name,string tip,int parent,float radius,float mass,float swing,float extension=0)
            {
                var bone=bones[name];
                Vector3 segment=tip==null?Vector3.up*extension:bones[tip].position-bone.position;
                if(footFall && tip==null && name.StartsWith("Hand"))
                    segment=(bone.position-bones["Elbow"+name.Substring(4)].position).normalized*.115f;
                if(footFall && tip==null && name.StartsWith("Foot"))
                    segment=walk.transform.forward*.165f;
                // Keep the previously tuned 76 kg unscaled total as mass is divided
                // between the additional hands, feet and neck in the on-foot rig.
                if(footFall)
                    mass-=name=="Chest"?1.4f:name.StartsWith("Elbow")?.48f:name.StartsWith("Knee")?.95f:0f;
                var obj=new GameObject("Fall "+name);obj.layer=2;
                obj.transform.SetParent(root.transform,false);
                obj.transform.SetPositionAndRotation(bone.position,Quaternion.FromToRotation(Vector3.up,segment.normalized));
                var body=obj.AddComponent<Rigidbody>();body.mass=mass*massScale;
                body.interpolation=RigidbodyInterpolation.Interpolate;
                body.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;
                body.linearDamping=.08f;body.angularDamping=StartedInSeat?.48f:.65f;body.maxAngularVelocity=StartedInSeat?10f:8f;
                body.solverIterations=12;body.solverVelocityIterations=4;
                var capsule=obj.AddComponent<CapsuleCollider>();
                capsule.direction=1;capsule.radius=radius;
                capsule.center=Vector3.up*(segment.magnitude*.5f);
                capsule.height=Mathf.Max(radius*2,segment.magnitude+radius*.65f);
                capsule.excludeLayers=StartedInSeat?~(1|(1<<MesaHood.Layer)):~1;capsule.layerOverridePriority=100;
                if(footFall)capsule.excludeLayers=~mask;
                if(roadContact)capsule.material=roadContact;
                if(parent>=0 && footFall && name!="Head")
                    GroundJoint(name,obj.GetComponent<Rigidbody>(),parts[parent].Body,bone,tip==null?null:bones[tip],parts[parent].Bone);
                if(parent>=0 && !footFall)
                {
                    var joint=obj.AddComponent<CharacterJoint>();
                    joint.connectedBody=parts[parent].Body;
                    joint.axis=Vector3.up;joint.swingAxis=Vector3.right;
                    joint.enableCollision=false;joint.enableProjection=true;
                    float jointSwing=name.StartsWith("Arm")?45f:name.StartsWith("Elbow")?25f:name.StartsWith("Thigh")?30f:name.StartsWith("Knee")?18f:swing;
                    joint.lowTwistLimit=new SoftJointLimit{limit=-18};
                    joint.highTwistLimit=new SoftJointLimit{limit=18};
                    joint.swing1Limit=new SoftJointLimit{limit=jointSwing};
                    joint.swing2Limit=new SoftJointLimit{limit=Mathf.Min(jointSwing*.55f,18f)};
                }
                obj.AddComponent<DriverFallContact>().Owner=this;
                parts.Add(new Part{Bone=bone,Body=body,Shape=capsule,LocalPos=bone.localPosition,LocalRot=bone.localRotation,
                    Parent=parent, Target=parent>=0?Quaternion.Inverse(parts[parent].Body.rotation)*body.rotation:Quaternion.identity,
                    Muscle=name.StartsWith("Thigh")?24f:name=="Chest" || name=="Spine"?26f:name.StartsWith("Arm")?10f:6f,
                    Offset=Quaternion.Inverse(obj.transform.rotation)*bone.rotation});
                return parts.Count-1;
            }
            int hips=Link("Hips","Spine",-1,.127f,12,0);
            int spine=Link("Spine","Chest",hips,.12f,10,22);
            int chest=Link("Chest","Neck",spine,.14f,15,25);
            Link("Head",null,chest,.105f,5,24,.15f);
            foreach(string s in new[]{"L","R"})
            {
                int arm=Link("Arm"+s,"Elbow"+s,chest,.065f,3,78);
                Link("Elbow"+s,"Hand"+s,arm,.052f,2,62);
                int thigh=Link("Thigh"+s,"Knee"+s,hips,.09f,8,55);
                Link("Knee"+s,"Foot"+s,thigh,.068f,4,58);
            }
            if(footFall)
            {
                int neck=Link("Neck","Head",chest,.064f,1.4f,23);
                GroundJoint("Head",parts[3].Body,parts[neck].Body,parts[3].Bone,null,parts[neck].Bone);
                parts[3].Parent=neck;parts[3].Target=Quaternion.Inverse(parts[neck].Body.rotation)*parts[3].Body.rotation;
                Link("HandL",null,5,.042f,.48f,32);Link("HandR",null,9,.042f,.48f,32);
                Link("FootL",null,7,.055f,.95f,30);Link("FootR",null,11,.055f,.95f,30);
            }
            // A rigid rotation field gives every joint anchor the same instantaneous
            // velocity on both bodies. Identical translations fought the joint solver.
            Physics.SyncTransforms();
            Vector3 centre=Vector3.zero;float total=0;
            foreach(var part in parts){centre+=part.Body.worldCenterOfMass*part.Body.mass;total+=part.Body.mass;}
            centre/=total;BodyMass=total;
            string lowest=null;
            foreach(var part in parts)
            {
                var bounds=part.Body.GetComponent<CapsuleCollider>().bounds;
                float surface=Street.Height(bounds.center);
                if(Physics.Raycast(bounds.center+Vector3.up*.4f,Vector3.down,out var ground,2.7f,1,QueryTriggerInteraction.Ignore))
                    surface=ground.point.y;
                float gap=bounds.min.y-surface;
                if(gap<LaunchGroundClearance){LaunchGroundClearance=gap;lowest=part.Bone.name;}
            }
            if(Probe.Active)Debug.Log($"ABQ EJECTION LAUNCH CLEARANCE lowest={lowest} gap={LaunchGroundClearance:F3} seat={StartedInSeat}");
            Vector3 travel=Vector3.ProjectOnPlane(launch,Vector3.up).normalized;
            if(travel.sqrMagnitude<.1f)travel=walk.transform.forward;
            // Crash still pitches through the glass. Voluntary bailout has a
            // smaller human-like roll from the side shove, not a stunt kick.
            Vector3 spin=footFall?angular:StartedInSeat?Vector3.Cross(Vector3.up,travel)*4.8f+travel*1.45f:
                walk.Car.ReleaseForward*1.80f+Vector3.Cross(Vector3.up,walk.Car.ReleaseForward)*
                (1.0f+Mathf.Min(.65f,launch.magnitude*.025f));
            foreach(var part in parts)
            {
                var inertia=part.Body.inertiaTensor;
                if(!StartedInSeat && inertia.x>0 && inertia.y>0 && inertia.z>0)
                    part.Body.inertiaTensor=inertia*1.22f;
                part.Body.linearVelocity=launch+Vector3.Cross(spin,part.Body.worldCenterOfMass-centre);
                part.Body.angularVelocity=spin;
                if(footFall && samples!=null)
                {
                    samples.SegmentMotion(part.Bone,out var velocity,out var rate);
                    part.Body.linearVelocity+=velocity;
                    part.Body.angularVelocity=Vector3.ClampMagnitude(spin+rate,9f);
                }
            }
            if(!StartedInSeat && !footFall)
            {
                float excess=Vector3.Dot(parts[0].Body.linearVelocity,walk.Car.ReleaseForward)-walk.Car.ReleaseSpeed;
                if(excess>0)
                {
                    var loss=walk.Car.ReleaseForward*excess;
                    foreach(var part in parts)part.Body.linearVelocity-=loss;
                    LastLaunch-=loss;
                }
            }
            InitialForwardVelocity=Vector3.Dot(parts[0].Body.linearVelocity,footFall?travel:walk.Car.ReleaseForward);
            StartFocus=parts[0].Body.position;lastCameraFocus=StartFocus;
            StartCarLead=footFall?0:Vector3.Dot(walk.Car.Position-StartFocus,walk.Car.ReleaseForward);
            if(Probe.Active && !StartedInSeat && !footFall)
                Debug.Log($"ABQ EJECTION RELEASE car={walk.Car.Position} pelvis={StartFocus} carSpeed={walk.Car.ReleaseSpeed:F2} pelvisSpeed={InitialForwardVelocity:F2} initialLead={StartCarLead:F2}");
            oldHead=parts[3].Body.transform.position;
        }

        void GroundJoint(string id,Rigidbody body,Rigidbody parent,Transform bone,Transform tip,Transform prev)
        {
            Vector3 axis=walk.transform.right,orth=walk.transform.forward;
            float lo=-24,hi=24,side=16,twist=20;
            if(id.StartsWith("Elbow") || id.StartsWith("Knee"))
            {
                var proximal=bone.position-prev.position;var distal=tip.position-bone.position;
                var plane=Vector3.Cross(proximal,distal);
                if(plane.sqrMagnitude>.000002f)axis=plane.normalized;
                else if(id.StartsWith("Knee"))axis=-walk.transform.right;
                float bend=Vector3.Angle(proximal,distal);
                lo=-Mathf.Clamp(bend+4,4,125);hi=Mathf.Clamp((id.StartsWith("Knee")?130:137)-bend,4,138);
                side=id.StartsWith("Knee")?6:8;twist=id.StartsWith("Knee")?8:20;orth=proximal;
            }
            else if(id.StartsWith("Arm")){lo=-85;hi=87;side=73;twist=56;}
            else if(id.StartsWith("Thigh")){lo=-48;hi=75;side=39;twist=32;}
            else if(id.StartsWith("Foot")){lo=-26;hi=33;side=13;twist=11;}
            else if(id.StartsWith("Hand")){lo=-36;hi=39;side=18;twist=15;}
            else if(id=="Head" || id=="Neck"){lo=-20;hi=24;side=19;twist=29;}
            BodyJointMuscle.Join(body,parent,axis,orth,lo,hi,side,twist);
        }

        internal void DriveGroundMuscles()
        {
            if(!footFall || !Active || GettingUp || walk.Health.Dead || walk.menu.Paused || walk.menu.Choosing)return;
            float t=Time.fixedTime-launchFixed;
            float tone=(1-Mathf.SmoothStep(0,1,Mathf.Clamp01(t/.76f)))*.68f;
            if(tone<.001f)return;
            DrivenTicks++;
            foreach(var p in parts)
                if(p.Parent>=0)BodyJointMuscle.Pull(p.Body,parts[p.Parent].Body,p.Target,Vector3.zero,2.1f,p.Muscle,tone);
        }

        void CheckWindshield()
        {
            if(!StartedInSeat || CrossedWindshield || GettingUp)return;
            var next=parts[3].Body.transform.position;
            // Head is a capsule rather than a mathematical point. Trace its swept
            // centre and crown/chin across the real curved glass surface.
            if(walk.Car.CrossWindshield(oldHead,next,LastLaunch) ||
                walk.Car.CrossWindshield(oldHead+Vector3.up*.085f,next+Vector3.up*.085f,LastLaunch) ||
                walk.Car.CrossWindshield(oldHead-Vector3.up*.065f,next-Vector3.up*.065f,LastLaunch))
            {
                CrossedWindshield=true;
                ApplyCrashTrauma();
            }
            oldHead=next;
        }

        void Dose(float amount,string cause,float speed)
        {
            if(amount<=0 || walk.Health.Dead)return;
            int before=walk.Health.Hp;
            walk.Health.VehicleTraumaDose(amount);
            damageEvents++;
            if(damageEvents==1){FirstDamageHealth=walk.Health.Hp;FirstDamageAge=age;}
            if(walk.Health.Dead)FatalAge=age;
            if(Probe.Active)Debug.Log($"ABQ EJECTION TRAUMA {cause} t={age:F3} contactSpeed={speed:F2} hp={before}->{walk.Health.Hp} event={damageEvents}");
        }

        void ApplyCrashTrauma()
        {
            if(pendingCrash<=0)return;
            // Queue alongside road/dash contacts from this same physics interval.
            // Do not debit two severe impacts for one collision instant.
            // Preserve finite trauma from the actual confirmed impact rather than
            // deleting all energy beyond a single dose. Later real contacts can
            // expose that injury; without them the reserve never changes HP.
            pendingGlassDose=Mathf.Min(walk.Health.Max*1.20f,Mathf.Max(0,pendingCrash*pendingCrash-16f)*.15f);
            glassSpeed=pendingCrash;pendingCrash=0;
        }

        Vector3 BodyVelocity()
        {
            float mass=0;Vector3 v=Vector3.zero;
            foreach(var p in parts){v+=p.Body.linearVelocity*p.Body.mass;mass+=p.Body.mass;}
            return mass>0?v/mass:Vector3.zero;
        }
        float BodyTravel()=>BodyVelocity().magnitude;

        void TrackCoast()
        {
            if(footFall || StartedInSeat || !grounded || GettingUp)return;
            float lead=Vector3.Dot(walk.Car.Position-parts[0].Body.position,walk.Car.ReleaseForward);
            GroundedCarLead=Mathf.Max(GroundedCarLead,lead);
            float driver=Vector3.Dot(BodyVelocity(),walk.Car.ReleaseForward);
            GroundedSpeedGap=Mathf.Max(GroundedSpeedGap,Mathf.Abs(walk.Car.Speed)-Mathf.Max(0,driver));
        }

        void FlushContactStep()
        {
            contactPeak=Mathf.Max(contactPeak,stepPeak);
            slideWork+=stepSlide;
            stepPeak=stepSlide=0;
        }

        internal void Contact(Collision hit,bool entered,Rigidbody limb)
        {
            if(!Active || GettingUp || hit.contactCount==0 || !limb)return;
            // Exactly one peak for all limbs per solver step; rolling abrasion is
            // measured via actual tangential impulse x slip, not an HP timer.
            if(lastFixed!=Time.fixedTime)
            {
                FlushContactStep();
                lastFixed=Time.fixedTime;stepTravel=Mathf.Max(preTravel,BodyTravel());
            }
            if(hit.collider && hit.collider.gameObject.layer==MesaHood.Layer && lastHoodFixed!=Time.fixedTime)
            {HoodContacts++;lastHoodFixed=Time.fixedTime;}
            float normalSpeed=0,tangentSpeed=0,frictionImpulse=0,strongestNormalImpulse=0;bool onGround=false,realRoad=false;
            float roadSeparation=float.PositiveInfinity,roadGap=float.PositiveInfinity,normalImpulse=0;
            bool world=hit.collider && (hit.collider.gameObject.layer==0 || footFall && hit.collider.gameObject.layer==9);
            var capsule=limb.GetComponent<CapsuleCollider>();
            float speed=hit.relativeVelocity.magnitude;
            for(int i=0;i<hit.contactCount;i++)
            {
                var c=hit.GetContact(i);
                var surface=hit.rigidbody?hit.rigidbody.GetPointVelocity(c.point):Vector3.zero;
                var slip=Vector3.ProjectOnPlane(limb.GetPointVelocity(c.point)-surface,c.normal).magnitude;
                float normal=Mathf.Abs(Vector3.Dot(hit.relativeVelocity,c.normal));
                normalSpeed=Mathf.Max(normalSpeed,normal);
                tangentSpeed=Mathf.Max(tangentSpeed,slip,Mathf.Sqrt(Mathf.Max(0,speed*speed-normal*normal)));
                frictionImpulse=Mathf.Max(frictionImpulse,Vector3.ProjectOnPlane(hit.impulse,c.normal).magnitude);
                strongestNormalImpulse=Mathf.Max(strongestNormalImpulse,Mathf.Abs(Vector3.Dot(hit.impulse,c.normal)));
                if(c.normal.y>.4f)
                {
                    onGround=true;
                    if(world)
                    {
                        // ContinuousSpeculative can report advance-of-surface contacts.
                        // Actual road loading requires the capsule to reach the
                        // contact-offset neighborhood and have a real normal impulse.
                        float gap=Vector3.Distance(capsule.ClosestPoint(c.point),c.point);
                        float impulse=Mathf.Abs(Vector3.Dot(hit.impulse,c.normal));
                        roadSeparation=Mathf.Min(roadSeparation,c.separation);roadGap=Mathf.Min(roadGap,gap);
                        normalImpulse=Mathf.Max(normalImpulse,impulse);
                        float skin=Mathf.Max(.004f,Physics.defaultContactOffset);
                        if(c.separation<=skin*1.25f && impulse>=limb.mass*.015f)realRoad=true;
                    }
                }
            }
            if(world && onGround && !roadCandidateLogged)
            {
                roadCandidateLogged=true;
                if(Probe.Active)Debug.Log($"ABQ EJECTION ROAD CANDIDATE t={Time.fixedTime-launchFixed:F3} part={limb.name} object={hit.collider.name} separation={roadSeparation:F4} gap={roadGap:F4} impulse={normalImpulse:F3} loaded={realRoad}");
            }
            grounded|=realRoad;
            if(realRoad)
            {
                lastRoadFixed=Time.fixedTime;
                bool core=limb==parts[0].Body || limb==parts[1].Body || limb==parts[2].Body || limb==parts[3].Body;
                if(FirstGroundAge<0)
                {
                    FirstGroundWasCore=core;FirstGroundImpulse=normalImpulse/Mathf.Max(.5f,limb.mass);
                    FirstGroundAge=Mathf.Max(0,Time.fixedTime-launchFixed);
                    FirstGroundTravel=footFall?Vector3.Distance(parts[0].Body.position,StartFocus):Vector3.Dot(parts[0].Body.position-StartFocus,walk.Car.ReleaseForward);
                    if(Probe.Active)Debug.Log($"ABQ EJECTION LAND t={FirstGroundAge:F3} travel={FirstGroundTravel:F2} mass={BodyMass:F1} part={limb.name} object={hit.collider.name} separation={roadSeparation:F4} gap={roadGap:F4} impulse={normalImpulse:F3} car={walk.Car.Position} pelvis={parts[0].Body.position}");
                }
                if(core && FirstCoreGroundAge<0)
                {
                    FirstCoreGroundAge=Mathf.Max(0,Time.fixedTime-launchFixed);
                    FirstCoreGroundTravel=footFall?Vector3.Distance(parts[0].Body.position,StartFocus):Vector3.Dot(parts[0].Body.position-StartFocus,walk.Car.ReleaseForward);
                    if(Probe.Active)Debug.Log($"ABQ EJECTION CORE LAND t={FirstCoreGroundAge:F3} travel={FirstCoreGroundTravel:F2} part={limb.name}");
                }
            }
            // A rapidly spinning wrist is not equivalent to the entire driver
            // hitting at that speed. COM travel limits the local lever's severity;
            // lighter limbs contribute less than pelvis/chest or head contact.
            // The controller has already charged the existing Health.Land rule on
            // this dry landing. The same first loading interval must not charge it
            // again on a different collider; later distinct tumbling impacts remain real.
            if(footFall && LastLaunch.y< -8.1f && Time.fixedTime-launchFixed<.15f)return;
            float weight=Mathf.Clamp(limb.mass/9f,.50f,1f);
            float normalDelta=strongestNormalImpulse/Mathf.Max(.5f,limb.mass);
            normalSpeed=Mathf.Min(Mathf.Max(normalSpeed,normalDelta),stepTravel*.75f+2.0f);
            tangentSpeed=Mathf.Min(tangentSpeed,stepTravel+1.4f);
            // ContinuousSpeculative can call Enter before anything is touched.
            // The first genuinely loaded Stay is the real impact in that case.
            // Separate distant bounces, but not additional callbacks in one load.
            var key=(limb,hit.collider);
            bool loaded=hit.impulse.magnitude>=limb.mass*.015f && (!world || !onGround || realRoad);
            bool fresh=loaded && (entered || !lastLoadedContact.TryGetValue(key,out float last) ||
                Time.fixedTime-last>Time.fixedDeltaTime*1.6f);
            if(loaded)lastLoadedContact[key]=Time.fixedTime;
            else lastLoadedContact.Remove(key);
            if(fresh)
            {
                float energy=weight*(normalSpeed*normalSpeed+.40f*tangentSpeed*tangentSpeed);
                stepPeak=Mathf.Max(stepPeak,energy);
                if(Probe.Active && energy>UsefulContactEnergy)
                    Debug.Log($"ABQ EJECTION LOADED IMPACT part={limb.name} enter={entered} normal={normalSpeed:F2} slip={tangentSpeed:F2} delta={normalDelta:F2} energy={energy:F2}");
            }
            else if(realRoad && tangentSpeed>5f)
            {
                float friction=frictionImpulse/Mathf.Max(.5f,limb.mass);
                if(friction>.025f)
                    stepSlide=Mathf.Max(stepSlide,2.6f*weight*tangentSpeed*Mathf.Min(friction,1.1f));
            }
            if(stepPeak>0 || stepSlide>0)lastContactAge=age;
            peakContactSpeed=Mathf.Max(peakContactSpeed,speed,tangentSpeed);
        }

        // Contact enter/stay may be predictive, or PhysX may stop callbacks
        // when a body sleeps. Recovery needs physical SUPPORT, not necessarily
        // a new damage event. Probe from all actual capsule extents, never from
        // an arbitrary tall ray under the player's nominal controller root.
        bool RestingSupport(out bool hoodOnly)
        {
            bool hood=false,coreHood=false;
            int roadCount=0,coreCount=0;
            int layers=footFall?mask:StartedInSeat?1|(1<<MesaHood.Layer):1;
            for(int i=0;i<parts.Count;i++)
            {
                var capsule=parts[i].Body.GetComponent<CapsuleCollider>();
                // A rotated capsule may be supported only at its downhill
                // end. Its centre ray can miss actual load-bearing ground.
                float half=Mathf.Max(0,capsule.height*.5f-capsule.radius);
                bool partRoad=false,partHood=false;
                for(int sample=-1;sample<=1;sample++)
                {
                    var sphere=capsule.transform.TransformPoint(capsule.center+Vector3.up*(sample*half));
                    var from=sphere+Vector3.up*.07f;
                    if(!Physics.Raycast(from,Vector3.down,out var surface,capsule.radius+.17f,
                        layers,QueryTriggerInteraction.Ignore) || surface.normal.y<.43f ||
                        Vector3.Distance(capsule.ClosestPoint(surface.point),surface.point)>.06f)continue;
                    bool onHood=surface.collider.gameObject.layer==MesaHood.Layer;
                    partHood|=onHood;partRoad|=!onHood;
                }
                hood|=partHood;coreHood|=partHood && i<4;
                if(partRoad){roadCount++;if(i<4)coreCount++;}
            }
            // One supported torso capsule or two real limb supports are enough
            // when the body has actually settled. A braced injured person need
            // not have his chest pressed flat against the asphalt.
            bool supported=roadCount>=2 || coreCount>=1;
            grounded|=supported;
            hoodOnly=hood && (!supported || coreHood && roadCount<2);
            RecoveryRoadSupport=supported && !hoodOnly;
            if((supported || hood) && !supportLogged)
            {
                supportLogged=true;
                if(Probe.Active)Debug.Log($"ABQ EJECTION REST SUPPORT t={age:F2} roadParts={roadCount} coreRoad={coreCount} hood={hood} coreHood={coreHood} pelvis={parts[0].Body.position}");
            }
            return supported || hoodOnly;
        }

        bool NearRecoveryObstacle()
        {
            int layers=footFall?mask:StartedInSeat?1|(1<<MesaHood.Layer):1;
            foreach(var p in parts)
            {
                var cap=p.Body.GetComponent<CapsuleCollider>();
                float half=Mathf.Max(0,cap.height*.5f-cap.radius);
                var a=cap.transform.TransformPoint(cap.center-Vector3.up*half);
                var b=cap.transform.TransformPoint(cap.center+Vector3.up*half);
                if(Physics.OverlapCapsuleNonAlloc(a,b,cap.radius+.035f,recoveryContacts,
                    layers,QueryTriggerInteraction.Ignore)>0)return true;
            }
            return false;
        }

        void ShiftFromHood()
        {
            if(age<nextHoodShift)return;
            nextHoodShift=age+1.2f;
            // Keep the existing gentle physical roll. If a body is wedged
            // against a pole or supported only by the hood, prefer the nearby
            // clear roadside instead of removing its collision or teleporting.
            var right=footFall?walk.transform.right:Vector3.Cross(Vector3.up,walk.Car.ReleaseForward).normalized;
            if(!footFall && Vector3.Dot(Focus-walk.Car.Position,right)<0)right=-right;
            if(FindRecoveryFeet(2.6f,out var nearby))
            {
                var clear=Vector3.ProjectOnPlane(nearby-Focus,Vector3.up).normalized;
                if(clear.sqrMagnitude>.1f)right=clear;
            }
            if(Physics.SphereCast(Focus,.20f,right,out _,1.0f,1,QueryTriggerInteraction.Ignore))right=-right;
            if(shifted && Vector3.Distance(previousShift,Focus)<.20f)
                shiftStrength=Mathf.Min(1.20f,shiftStrength+.17f);
            else shiftStrength=.70f;
            previousShift=Focus;shifted=true;
            foreach(var p in parts)p.Body.AddForce(right*shiftStrength+Vector3.up*.04f,ForceMode.VelocityChange);
            settled=wedgedStill=0;
            if(Probe.Active)Debug.Log($"ABQ EJECTION RECOVERY SHIFT t={age:F2} pelvis={Focus} direction={right} push={shiftStrength:F2}");
        }

        bool FindRecoveryFeet(float radius,out Vector3 feet)
        {
            feet=default;
            for(int i=0;i<17;i++)
            {
                var offset=i==0?Vector3.zero:Quaternion.Euler(0,i*45,0)*Vector3.forward*
                    (i<=8?radius*.48f:radius);
                var p=Focus+offset;
                if(footFall && offset.sqrMagnitude>.012f &&
                    Physics.SphereCast(Focus,.18f,offset.normalized,out _,offset.magnitude,mask,QueryTriggerInteraction.Ignore))continue;
                if(Physics.Raycast(p+Vector3.up*(footFall?.38f:1.05f),Vector3.down,out var ground,footFall?1.38f:3.4f,footFall?mask:1,QueryTriggerInteraction.Ignore)
                   && ground.normal.y>.55f && ClearAt(ground.point))
                {feet=ground.point+Vector3.up*.025f;return true;}
            }
            return false;
        }

        internal bool Step(float dt,out Vector3 feet)
        {
            feet=GettingUp?standFeet:Focus;
            if(GettingUp)
            {
                if(!footFall || ClearAt(standFeet))riseTime+=dt;
                else riseTime=Mathf.Min(riseTime,.93f);
                Rise(dt);
                return riseTime>=1.8f;
            }
            age+=dt;FlushContactStep();
            // If glass and dash/ground are struck in the same collision instant,
            // retain the maximum dose until it is due. No injury at launch.
            if(pendingCrash>0 && age>.27f && contactPeak+slideWork>0)ApplyCrashTrauma();
            if(pendingCrash<=0 && age>=nextImpact && !walk.Health.Dead &&
                (contactPeak>UsefulContactEnergy || slideWork>UsefulContactEnergy || pendingGlassDose>0))
            {
                float energy=Mathf.Max(contactPeak,slideWork);
                float observed=Mathf.Max(Mathf.Max(0,energy-UsefulContactEnergy)*.59f,pendingGlassDose);
                float available=observed+traumaReserve;
                float damage=Mathf.Min(walk.Health.Max*.23f,available);
                traumaReserve=Mathf.Min(walk.Health.Max*1.0f,Mathf.Max(0,available-damage));
                // Only a new independently measured contact group can consume
                // reserve; stillness, flight, and elapsed time alone do not.
                // Sub-point harmless contacts do not produce an invisible injury
                // or a misleading event count. Significant physical injury is kept
                // in actual health units and can accumulate through later contacts.
                if(damage>=1f)Dose(damage,pendingGlassDose>0?"windshield/contact group":"road/object",
                    Mathf.Max(peakContactSpeed,glassSpeed));
                if(Probe.Active && damage>=1f)Debug.Log($"ABQ EJECTION ENERGY observed={observed:F1} retained={traumaReserve:F1} dose={damage:F1}");
                nextImpact=age+.24f;
                contactPeak=slideWork=peakContactSpeed=pendingGlassDose=glassSpeed=0;
            }
            else if(age>=nextImpact && pendingCrash<=0 && age-lastContactAge>.36f)
                contactPeak=slideWork=peakContactSpeed=0;
            preTravel=BodyTravel();TrackCoast();
            if(walk.Health.Dead)return false;
            // Actual near-capsule support remains valid after PhysX stops sending
            // contact callbacks on sleeping bodies; no recovery while airborne.
            bool hoodOnly=false;
            RecoveryRoadSupport=false;
            bool support=age>.65f && RestingSupport(out hoodOnly);
            bool coreQuiet=true;
            float massLinear=0,massAngular=0;
            bool recentRoad=FirstGroundAge>=0 && Time.fixedTime-lastRoadFixed<.18f;
            float sum=0;Vector3 com=Vector3.zero;
            foreach(var p in parts)
            {
                // More rotational resistance starts only on real road contact.
                // A strong translation still carries the human mass down-road.
                if(recentRoad)
                {
                    p.Body.angularDamping=StartedInSeat?1.4f:2.3f;
                    p.Body.maxAngularVelocity=StartedInSeat?9f:6.8f;
                    if(!StartedInSeat && p.Body.angularVelocity.sqrMagnitude>7.2f*7.2f)
                        p.Body.angularVelocity=p.Body.angularVelocity.normalized*7.2f;
                }
                else p.Body.angularDamping=support?1.8f:StartedInSeat?.42f:.75f;
                if(support && age>1) p.Body.linearDamping=.58f;
                float linear=p.Body.linearVelocity.sqrMagnitude,angular=p.Body.angularVelocity.sqrMagnitude;
                massLinear+=linear*p.Body.mass;massAngular+=angular*p.Body.mass;
                if((p.Body==parts[0].Body || p.Body==parts[1].Body || p.Body==parts[2].Body) &&
                    (linear>1.35f || angular>4.5f))coreQuiet=false;
                com+=p.Body.worldCenterOfMass*p.Body.mass;sum+=p.Body.mass;
            }
            if(FirstGroundAge>=0 && sum>0)
            {
                com/=sum;MaxRoadRebound=Mathf.Max(MaxRoadRebound,com.y-Street.Height(com));
                MaxGroundedSpin=Mathf.Max(MaxGroundedSpin,parts[0].Body.angularVelocity.magnitude);
            }
            // A fingertip or shin can vibrate at an obstacle after the body
            // is at rest. Measure whole-body mass-weighted motion and the
            // independent pelvis/spine/chest, not the fastest single proxy.
            bool calm=coreQuiet && sum>0 && massLinear/sum<1.35f && massAngular/sum<4.5f;
            bool down=support && calm;
            settled=down?settled+dt:support && coreQuiet?Mathf.Max(0,settled-2*dt):0;
            if(!support && calm && age>1.5f && NearRecoveryObstacle())
            {
                wedgedStill+=dt;
                if(wedgedStill>.55f)ShiftFromHood();
            }
            else wedgedStill=0;
            if(age<.9f || settled<.45f)return false;
            if(hoodOnly){ShiftFromHood();return false;}
            // Recover only in local unobstructed actual ground space. If
            // temporarily wedged, shift by physics instead of an old distant
            // doorstep fallback that could visibly move a survivor elsewhere.
            if(FindRecoveryFeet(footFall?.55f:1.45f,out var stand)){BeginRecovery(stand);return false;}
            ShiftFromHood();
            return false;
        }

        void BeginRecovery(Vector3 feet)
        {
            // Synchronize the final physical pose before choosing the orientation on
            // the ground. Keep all bones, including hands and heels, in world space.
            SyncBones();
            Vector3 trunk=parts[2].Bone.position-parts[0].Bone.position;
            Vector3 across=parts[8].Bone.position-parts[4].Bone.position;
            faceUp=Vector3.Dot(Vector3.Cross(across,trunk),Vector3.up)>0;
            float side=Vector3.Dot(across.normalized,Vector3.up);
            recoverySide=footFall && Mathf.Abs(side)>.51f?(side>0?-1:1):0;
            Vector3 forward=Vector3.ProjectOnPlane(faceUp?-trunk:trunk,Vector3.up).normalized;
            if(forward.sqrMagnitude<.1f)forward=walk.transform.forward;
            fallenPose.Clear();
            foreach(var bone in walk.transform.Find("Walter").GetComponentsInChildren<Transform>(true))
                if(bone.name.StartsWith("WW_"))
                    fallenPose.Add(new BoneSnapshot{Bone=bone,Position=bone.position,Rotation=bone.rotation});
            root.SetActive(false);
            if(!footFall)walk.Car.DisableHoodContact();
            if(Probe.Active)Debug.Log($"ABQ EJECTION GETUP BEGIN hp={walk.Health.Hp} t={age:F2} settled={settled:F2} feet={feet} pelvis={Focus}");
            standFeet=feet;riseTime=0;GettingUp=true;
            walk.transform.SetPositionAndRotation(feet,Quaternion.LookRotation(forward));
            for(int i=0;i<fallenPose.Count;i++)
            {
                var b=fallenPose[i];
                b.Bone.SetPositionAndRotation(b.Position,b.Rotation);
                b.Position=b.Bone.localPosition;b.Rotation=b.Bone.localRotation;fallenPose[i]=b;
            }
        }

        void Rise(float dt)
        {
            var pose=walk.GetComponent<WalterMotion>();
            foreach(var b in initialPose)b.Bone.SetLocalPositionAndRotation(b.Position,b.Rotation);
            pose.RiseFromFall(Mathf.Clamp01(riseTime/1.8f),faceUp,dt);
            if(recoverySide!=0)
            {
                // Starting on a flank needs a small roll onto the supporting forearm
                // before the regular hand/knee-supported rise can take over.
                float roll=Mathf.Sin(Mathf.PI*Mathf.Clamp01(riseTime/.88f))*recoverySide;
                parts[0].Bone.rotation=Quaternion.AngleAxis(roll*22f,walk.transform.forward)*parts[0].Bone.rotation;
                var brace=parts[recoverySide<0?4:8].Bone;
                brace.rotation=Quaternion.AngleAxis(-roll*15f,walk.transform.forward)*brace.rotation;
            }
            // The first part blends out of the exact settled pose, without stretching
            // the bone hierarchy through unrelated world-space target positions.
            float blend=Mathf.SmoothStep(0,1,Mathf.Clamp01(riseTime/.58f));
            foreach(var b in fallenPose)
            {
                b.Bone.localPosition=Vector3.Lerp(b.Position,b.Bone.localPosition,blend);
                b.Bone.localRotation=Quaternion.Slerp(b.Rotation,b.Bone.localRotation,blend);
            }
        }
        bool ClearAt(Vector3 p)=>!Physics.CheckCapsule(p+Vector3.up*.36f,p+Vector3.up*1.54f,.27f,mask,QueryTriggerInteraction.Ignore);

        void SyncBones()
        {
            walk.transform.position=parts[0].Body.transform.position-Vector3.up*.8f;
            if(footFall && parts.Count==17)
            {
                // Neck is appended to preserve the stable vehicle rig indices. Apply its
                // parent pose first, then the head. Nothing alters the detached bodies.
                for(int i=0;i<3;i++){var p=parts[i];p.Bone.SetPositionAndRotation(p.Body.position,p.Body.rotation*p.Offset);}
                var neck=parts[12];neck.Bone.SetPositionAndRotation(neck.Body.position,neck.Body.rotation*neck.Offset);
                for(int i=3;i<parts.Count;i++)if(i!=12){var p=parts[i];p.Bone.SetPositionAndRotation(p.Body.position,p.Body.rotation*p.Offset);}
                return;
            }
            foreach(var p in parts)
                p.Bone.SetPositionAndRotation(p.Body.transform.position,p.Body.transform.rotation*p.Offset);
        }

        void RestoreBlur()
        {
            if(blur){blur.intensity.value=savedBlur;blur.intensity.overrideState=blurOverride;}
            blur=null;
        }

        void EndCrashView()
        {
            if(!crashSlow)return;
            crashSlow=false;crashRead=0;Time.fixedDeltaTime=savedFixed;
            RestoreBlur();
            if(!walk.menu.Paused && !walk.Health.Dead)Time.timeScale=1;
        }

        void AdvanceCrashView(float dt)
        {
            if(!crashSlow)return;
            if(walk.Health.Dead){EndCrashView();return;}
            crashRead=Mathf.Max(0,crashRead-Mathf.Min(dt,.075f));
            if(crashRead<=0){EndCrashView();return;}
            float ramp=CrossedWindshield?1-Mathf.Clamp01(crashRead/.30f):0;
            Time.timeScale=Mathf.Lerp(.075f,1,Mathf.SmoothStep(0,1,ramp));
        }

        internal void Display(float dt)
        {
            AdvanceCrashView(dt);
            if(!GettingUp)
            {
                CheckWindshield();SyncBones();TrackCoast();
                if(StartedInSeat)
                    foreach(var part in parts)HoodPenetration=Mathf.Max(HoodPenetration,walk.Car.HoodDepth(part.Bone.position));
            }
            var focus=Focus;
            // Never leap to a different azimuth/radius on the first rendered frame.
            // Unscaled transition is independent of the short physics accent.
            float frame=Mathf.Min(dt,.05f);
            float blend=Mathf.SmoothStep(0,1,Mathf.Clamp01(cameraAge/(StartedInSeat?.38f:.56f)));
            var back=Vector3.Slerp(cameraInitial,cameraBack,blend);
            float accent=StartedInSeat?Mathf.SmoothStep(0,1,Mathf.Clamp01(crashRead/.85f)):0;
            // Voluntary exit eases from the chase camera to a modestly closer
            // PLAYER-centred follow, independent of the coasting Mesa. Crash uses
            // its separate, short glass-view accent.
            var offset=back*(footFall?2.16f:StartedInSeat?Mathf.Lerp(3.8f,4.45f,accent):4.45f)+Vector3.up*(footFall?1.12f:Mathf.Lerp(1.65f,1.85f,accent));
            var pivot=footFall?focus+Vector3.up*.28f:Vector3.Lerp(focus+Vector3.up*.28f,walk.Car.WindshieldFocus,accent*.50f);
            var direction=offset.normalized;float reach=offset.magnitude;
            int viewMask=StartedInSeat && blend<.98f?1:mask; // do not snap the camera inside the owner cabin box
            if(Physics.SphereCast(pivot,.13f,direction,out var hit,reach,viewMask,QueryTriggerInteraction.Ignore))
                reach=Mathf.Max(.22f,hit.distance-.07f);
            var anchor=StartedInSeat?startEye:startEye+focus-StartFocus;
            var target=Vector3.Lerp(anchor,pivot+direction*reach,Mathf.SmoothStep(0,1,Mathf.Clamp01(cameraAge/.13f)));
            float returnView=GettingUp?Mathf.SmoothStep(0,1,Mathf.InverseLerp(.85f,1.73f,riseTime)):0;
            var standRotation=Quaternion.Euler(10,walk.transform.eulerAngles.y,0);
            if(returnView>0)
            {
                var standPivot=standFeet+Vector3.up*1.48f;
                var ray=standRotation*new Vector3(.38f,0,-2.1f);
                float range=ray.magnitude;
                if(Physics.SphereCast(standPivot,.133f,ray.normalized,out var wall,range,mask,QueryTriggerInteraction.Ignore))
                    range=Mathf.Max(.048f,wall.distance-.034f);
                target=Vector3.Lerp(target,standPivot+ray.normalized*range,returnView);
            }
            var cam=walk.view.transform;
            if(!StartedInSeat && !GettingUp)
                cam.position+=focus-lastCameraFocus; // continuous player translation; ease only the relative camera offset
            lastCameraFocus=focus;
            var smooth=Vector3.Lerp(cam.position,target,1-Mathf.Exp(-17f*frame));
            cam.position=Vector3.MoveTowards(cam.position,smooth,(crashSlow?22f:32f)*frame);
            if((pivot-cam.position).sqrMagnitude>.001f)
            {
                var rot=Quaternion.Slerp(startRotation,Quaternion.LookRotation(pivot-cam.position),blend);
                rot=Quaternion.Slerp(rot,standRotation,returnView);
                cam.rotation=Quaternion.Slerp(cam.rotation,rot,1-Mathf.Exp(-24f*frame));
            }
            walk.view.fieldOfView=footFall?startFov:Mathf.Lerp(startFov,walk.Car.OnFootFov,blend);
            walk.view.nearClipPlane=footFall?startNear:Mathf.Lerp(startNear,walk.Car.OnFootNear,blend);
            cameraAge+=Mathf.Min(dt,.075f);
        }

        internal void Clear()
        {
            if(!Active)return;
            root.SetActive(false);
            EndCrashView();RestoreBlur();if(!footFall)walk.Car.DisableHoodContact();
            walk.view.fieldOfView=footFall?startFov:walk.Car.OnFootFov;walk.view.nearClipPlane=footFall?startNear:walk.Car.OnFootNear;
            if(!GettingUp)foreach(var b in initialPose)b.Bone.SetLocalPositionAndRotation(b.Position,b.Rotation);
            if(Probe.Active && !StartedInSeat && !footFall)
                Debug.Log($"ABQ EJECTION COAST car={walk.Car.Position} pelvis={Focus} carSpeed={walk.Car.Speed:F2} initialLead={StartCarLead:F2} groundedMaxLead={GroundedCarLead:F2} speedGap={GroundedSpeedGap:F2} firstGround={FirstGroundAge:F3}s groundTravel={FirstGroundTravel:F2} maxCOMHeight={MaxRoadRebound:F2} peakPelvisSpin={MaxGroundedSpin:F2} mass={BodyMass:F1}");
            Object.Destroy(root);root=null;parts.Clear();fallenPose.Clear();initialPose.Clear();lastLoadedContact.Clear();GettingUp=false;pendingCrash=traumaReserve=0;
            if(roadContact)Object.Destroy(roadContact);roadContact=null;
        }
    }
}
