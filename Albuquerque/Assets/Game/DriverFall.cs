using System.Collections.Generic;
using UnityEngine;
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
        bool grounded,faceUp,crashSlow;
        int damageEvents;float peakContactSpeed;
        int mask=(1<<0)|(1<<9);
        Vector3 cameraBack,lastSafe,oldHead,standFeet;
        readonly List<BoneSnapshot> fallenPose=new(),initialPose=new();
        readonly List<Part> parts=new();
        internal bool Active=>root!=null;
        internal int PartCount=>parts.Count;
        internal bool GettingUp{get;private set;}
        internal bool StartedInSeat{get;private set;}
        internal int DamageEvents=>damageEvents;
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
            internal Vector3 LocalPos;
            internal Quaternion LocalRot,Offset;
        }

        struct BoneSnapshot
        {
            internal Transform Bone;
            internal Vector3 Position;
            internal Quaternion Rotation;
        }

        internal DriverFall(Walk actor){walk=actor;}

        internal void Start(Vector3 launch,float closing,Vector3 safe)
        {
            if(Active)return;
            var bones=new Dictionary<string,Transform>();
            initialPose.Clear();
            foreach(var b in walk.transform.Find("Walter").GetComponentsInChildren<Transform>(true))
                if(b.name.StartsWith("WW_"))
                {
                    bones[b.name.Substring(3)]=b;
                    initialPose.Add(new BoneSnapshot{Bone=b,Position=b.localPosition,Rotation=b.localRotation});
                }
            root=new GameObject("Driver tumble");
            LastLaunch=launch; lastSafe=safe; age=settled=nextImpact=contactPeak=riseTime=0; grounded=false;
            GettingUp=CrossedWindshield=false;
            StartedInSeat=closing>0;pendingCrash=closing;
            StartHealth=walk.Health.Hp;damageEvents=0;peakContactSpeed=0;
            FirstDamageHealth=StartHealth;FirstDamageAge=FatalAge=-1;
            crashSlow=StartedInSeat && !walk.Health.Dead;
            crashRead=crashSlow?.48f:0;
            // Brief slow-motion accent gives low-FPS players several visible
            // frames of the actual cabin-to-glass crossing, without a camera cut.
            if(crashSlow)Time.timeScale=.24f;
            var eye=walk.view.transform.position;
            cameraBack=Vector3.ProjectOnPlane(eye-walk.transform.position,Vector3.up).normalized;
            if(cameraBack.sqrMagnitude<.1f || StartedInSeat)
                cameraBack=(-Vector3.ProjectOnPlane(launch,Vector3.up).normalized*.72f-walk.transform.right*.68f).normalized;
            if(cameraBack.sqrMagnitude<.1f)cameraBack=-walk.transform.forward;
            int Link(string name,string tip,int parent,float radius,float mass,float swing,float extension=0)
            {
                var bone=bones[name];
                Vector3 segment=tip==null?Vector3.up*extension:bones[tip].position-bone.position;
                var obj=new GameObject("Fall "+name);obj.layer=2;
                obj.transform.SetParent(root.transform,false);
                obj.transform.SetPositionAndRotation(bone.position,Quaternion.FromToRotation(Vector3.up,segment.normalized));
                var body=obj.AddComponent<Rigidbody>();body.mass=mass;
                body.interpolation=RigidbodyInterpolation.Interpolate;
                body.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;
                body.linearDamping=.13f;body.angularDamping=.32f;body.maxAngularVelocity=18f;
                body.solverIterations=12;body.solverVelocityIterations=4;
                var capsule=obj.AddComponent<CapsuleCollider>();
                capsule.direction=1;capsule.radius=radius;
                capsule.center=Vector3.up*(segment.magnitude*.5f);
                capsule.height=Mathf.Max(radius*2,segment.magnitude+radius*.65f);
                capsule.excludeLayers=~1;capsule.layerOverridePriority=100;
                if(parent>=0)
                {
                    var joint=obj.AddComponent<CharacterJoint>();
                    joint.connectedBody=parts[parent].Body;
                    joint.axis=Vector3.up;joint.swingAxis=Vector3.right;
                    joint.enableCollision=false;joint.enableProjection=true;
                    joint.lowTwistLimit=new SoftJointLimit{limit=-28};
                    joint.highTwistLimit=new SoftJointLimit{limit=28};
                    joint.swing1Limit=new SoftJointLimit{limit=swing};
                    joint.swing2Limit=new SoftJointLimit{limit=swing*.7f};
                }
                obj.AddComponent<DriverFallContact>().Owner=this;
                parts.Add(new Part{Bone=bone,Body=body,LocalPos=bone.localPosition,LocalRot=bone.localRotation,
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
            // A rigid rotation field gives every joint anchor the same instantaneous
            // velocity on both bodies. Identical translations fought the joint solver.
            Physics.SyncTransforms();
            Vector3 centre=Vector3.zero;float total=0;
            foreach(var part in parts){centre+=part.Body.worldCenterOfMass*part.Body.mass;total+=part.Body.mass;}
            centre/=total;
            Vector3 travel=Vector3.ProjectOnPlane(launch,Vector3.up).normalized;
            if(travel.sqrMagnitude<.1f)travel=walk.transform.forward;
            Vector3 spin=Vector3.Cross(Vector3.up,travel)*(StartedInSeat?6.8f:4.6f+Mathf.Min(3f,launch.magnitude*.13f))
                +travel*1.45f;
            foreach(var part in parts)
            {
                part.Body.linearVelocity=launch+Vector3.Cross(spin,part.Body.worldCenterOfMass-centre);
                part.Body.angularVelocity=spin;
            }
            StartFocus=parts[0].Body.position;
            oldHead=parts[3].Body.transform.position;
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
            // The glass/vehicle impact can hurt, but full-health drivers stay
            // alive for the real fall. Subsequent road/object contacts are separate.
            Dose(Mathf.Min(walk.Health.Max*.18f,Mathf.Max(0,pendingCrash*pendingCrash-16f)*.15f),
                "windshield/vehicle",pendingCrash);
            pendingCrash=0;
            nextImpact=Mathf.Max(nextImpact,age+.20f);
        }

        internal void Contact(Collision hit,bool entered,Rigidbody limb)
        {
            if(!Active || GettingUp || hit.contactCount==0 || !limb)return;
            float normalSpeed=0,tangentSpeed=0;bool onGround=false;
            float speed=hit.relativeVelocity.magnitude;
            for(int i=0;i<hit.contactCount;i++)
            {
                var c=hit.GetContact(i);
                var surface=hit.rigidbody?hit.rigidbody.GetPointVelocity(c.point):Vector3.zero;
                var slip=Vector3.ProjectOnPlane(limb.GetPointVelocity(c.point)-surface,c.normal).magnitude;
                float normal=Mathf.Abs(Vector3.Dot(hit.relativeVelocity,c.normal));
                normalSpeed=Mathf.Max(normalSpeed,normal);
                tangentSpeed=Mathf.Max(tangentSpeed,slip,Mathf.Sqrt(Mathf.Max(0,speed*speed-normal*normal)));
                if(c.normal.y>.4f)onGround=true;
            }
            grounded|=onGround;
            // New collisions contribute normal impact and abrasion. Sustained
            // contact only counts when actual support/impulse and fast sliding
            // remain; resting limbs, airborne frames and duplicate limbs do not.
            float impulse=hit.impulse.magnitude/Mathf.Max(.5f,limb.mass);
            float energy=entered?normalSpeed*normalSpeed+.38f*tangentSpeed*tangentSpeed:
                onGround && impulse>.075f && tangentSpeed>6f?.18f*tangentSpeed*tangentSpeed:0f;
            if(energy<=9f)return;
            contactPeak=Mathf.Max(contactPeak,energy);
            peakContactSpeed=Mathf.Max(peakContactSpeed,speed,tangentSpeed);
        }

        internal bool Step(float dt,out Vector3 feet)
        {
            feet=GettingUp?standFeet:Focus;
            if(GettingUp)
            {
                riseTime+=dt;
                Rise(dt);
                return riseTime>=1.8f;
            }
            age+=dt;
            if(contactPeak>0)
            {
                // Group the multi-limb solver contacts and consume only one dose
                // per .20 s of simulation. Keep the strongest event until consumed.
                if(pendingCrash>0 && !CrossedWindshield && age>.24f)ApplyCrashTrauma();
                if(age>=nextImpact && !walk.Health.Dead)
                {
                    float damage=Mathf.Min(walk.Health.Max*.27f,Mathf.Max(0,contactPeak-9f)*.62f);
                    Dose(damage,"road/object",peakContactSpeed);
                    nextImpact=age+.20f;
                    contactPeak=peakContactSpeed=0;
                }
            }
            if(walk.Health.Dead)return false;
            var pelvis=parts[0].Body;
            // Require actual settling and a nearby support surface, rather than
            // letting a timer stand up a body that is still in flight.
            bool support=grounded && Physics.Raycast(pelvis.position+Vector3.up*.18f,Vector3.down,
                out var under,.85f,1,QueryTriggerInteraction.Ignore) && under.normal.y>.5f;
            bool down=support;
            foreach(var p in parts)
            {
                if(support && age>1) { p.Body.linearDamping=.8f; p.Body.angularDamping=1.7f; }
                if(p.Body.linearVelocity.sqrMagnitude>1.35f || p.Body.angularVelocity.sqrMagnitude>3.2f)down=false;
            }
            settled=down?settled+dt:0;
            if(age<.9f || settled<.45f)return false;
            // Find a clear spot on actual world ground, not inside the car or a wall.
            for(int i=0;i<17;i++)
            {
                var offset=i==0?Vector3.zero:Quaternion.Euler(0,i*45,0)*Vector3.forward*(i<=8?.7f:1.45f);
                var p=Focus+offset;
                if(Physics.Raycast(p+Vector3.up*1.05f,Vector3.down,out var ground,3.4f,1,QueryTriggerInteraction.Ignore)
                   && ground.normal.y>.55f && ClearAt(ground.point))
                {BeginRecovery(ground.point+Vector3.up*.025f);return false;}
            }
            if(age>10 && Physics.Raycast(lastSafe+Vector3.up*.6f,Vector3.down,out var floor,2f,1,QueryTriggerInteraction.Ignore)
               && floor.normal.y>.55f && ClearAt(floor.point))BeginRecovery(floor.point+Vector3.up*.025f);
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
            Vector3 forward=Vector3.ProjectOnPlane(faceUp?-trunk:trunk,Vector3.up).normalized;
            if(forward.sqrMagnitude<.1f)forward=walk.transform.forward;
            fallenPose.Clear();
            foreach(var bone in walk.transform.Find("Walter").GetComponentsInChildren<Transform>(true))
                if(bone.name.StartsWith("WW_"))
                    fallenPose.Add(new BoneSnapshot{Bone=bone,Position=bone.position,Rotation=bone.rotation});
            root.SetActive(false);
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
            foreach(var p in parts)
                p.Bone.SetPositionAndRotation(p.Body.transform.position,p.Body.transform.rotation*p.Offset);
        }

        void AdvanceCrashView(float dt)
        {
            if(!crashSlow)return;
            if(walk.Health.Dead){crashSlow=false;return;}
            crashRead=Mathf.Max(0,crashRead-dt);
            if(crashRead>0)Time.timeScale=.24f;
            else {crashSlow=false;Time.timeScale=1;}
        }

        internal void Display(float dt)
        {
            AdvanceCrashView(dt);
            if(!GettingUp){CheckWindshield();SyncBones();}
            var focus=Focus;
            float accent=StartedInSeat?Mathf.SmoothStep(0,1,Mathf.Clamp01(crashRead/.48f)):0;
            var offset=cameraBack*Mathf.Lerp(3.8f,4.45f,accent)+Vector3.up*Mathf.Lerp(1.65f,1.85f,accent);
            var pivot=Vector3.Lerp(focus+Vector3.up*.28f,walk.Car.WindshieldFocus,accent*.58f);
            var direction=offset.normalized;float reach=offset.magnitude;
            if(Physics.SphereCast(pivot,.13f,direction,out var hit,reach,mask,QueryTriggerInteraction.Ignore))
                reach=Mathf.Max(.22f,hit.distance-.07f);
            var target=pivot+direction*reach;
            var cam=walk.view.transform;
            cam.position=Vector3.Lerp(cam.position,target,1-Mathf.Exp(-(crashSlow?24f:14f)*dt));
            if((pivot-cam.position).sqrMagnitude>.001f)
                cam.rotation=Quaternion.Slerp(cam.rotation,Quaternion.LookRotation(pivot-cam.position),1-Mathf.Exp(-24f*dt));
        }

        internal void Clear()
        {
            if(!Active)return;
            root.SetActive(false);
            if(crashSlow && !walk.menu.Paused && !walk.Health.Dead)Time.timeScale=1;
            crashSlow=false;crashRead=0;
            if(!GettingUp)foreach(var b in initialPose)b.Bone.SetLocalPositionAndRotation(b.Position,b.Rotation);
            Object.Destroy(root);root=null;parts.Clear();fallenPose.Clear();initialPose.Clear();GettingUp=false;pendingCrash=0;
        }
    }
}
