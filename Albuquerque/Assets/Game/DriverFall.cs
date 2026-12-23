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
        float age,settled,nextImpact,contactPeak,launchEnergy;
        bool grounded;
        int mask=(1<<0)|(1<<9);
        Vector3 cameraBack,lastSafe;
        readonly List<Part> parts=new();
        internal bool Active=>root!=null;
        internal int PartCount=>parts.Count;
        internal Vector3 Focus=>Active?parts[0].Body.position:walk.transform.position;
        internal Vector3 LastLaunch{get;private set;}
        sealed class Part
        {
            internal Transform Bone;
            internal Rigidbody Body;
            internal Vector3 LocalPos;
            internal Quaternion LocalRot,Offset;
        }

        internal DriverFall(Walk actor){walk=actor;}

        internal void Start(Vector3 launch,float closing,Vector3 safe)
        {
            if(Active)return;
            var bones=new Dictionary<string,Transform>();
            foreach(var b in walk.transform.Find("Walter").GetComponentsInChildren<Transform>(true))
                if(b.name.StartsWith("WW_"))bones[b.name.Substring(3)]=b;
            root=new GameObject("Driver tumble");
            LastLaunch=launch; lastSafe=safe; age=settled=nextImpact=contactPeak=0; grounded=false;
            // Horizontal momentum is dangerous on the first real contact, not merely on pressing E.
            launchEnergy=launch.magnitude;
            var eye=walk.view.transform.position;
            cameraBack=Vector3.ProjectOnPlane(eye-walk.transform.position,Vector3.up).normalized;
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
                body.linearDamping=.13f;body.angularDamping=.65f;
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
                    joint.enableCollision=false;joint.enableProjection=true;
                    joint.lowTwistLimit=new SoftJointLimit{limit=-28};
                    joint.highTwistLimit=new SoftJointLimit{limit=28};
                    joint.swing1Limit=new SoftJointLimit{limit=swing};
                    joint.swing2Limit=new SoftJointLimit{limit=swing*.7f};
                }
                obj.AddComponent<DriverFallContact>().Owner=this;
                parts.Add(new Part{Bone=bone,Body=body,LocalPos=bone.localPosition,LocalRot=bone.localRotation,
                    Offset=Quaternion.Inverse(obj.transform.rotation)*bone.rotation});
                body.linearVelocity=launch;
                body.angularVelocity=walk.transform.right*(closing>0?4.8f:2.8f)+walk.transform.forward*2;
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
            if(closing>0)walk.Health.VehicleTrauma(closing,.20f);
        }

        internal void Contact(Collision hit)
        {
            if(!Active || hit.contactCount==0)return;
            float peak=0;
            for(int i=0;i<hit.contactCount;i++)
            {
                var normal=hit.GetContact(i).normal;
                peak=Mathf.Max(peak,Mathf.Abs(Vector3.Dot(hit.relativeVelocity,normal)));
                if(normal.y>.4f)grounded=true;
            }
            contactPeak=Mathf.Max(contactPeak,peak,launchEnergy*.8f);
        }

        internal bool Step(float dt,out Vector3 feet)
        {
            feet=Focus;age+=dt;
            if(contactPeak>0)
            {
                if(age>=nextImpact && !walk.Health.Dead)
                {
                    walk.Health.VehicleTrauma(contactPeak,.48f);
                    nextImpact=age+.28f;
                }
                contactPeak=launchEnergy=0;
            }
            if(walk.Health.Dead)return false;
            var pelvis=parts[0].Body;
            bool down=grounded && pelvis.linearVelocity.sqrMagnitude<.85f && pelvis.angularVelocity.sqrMagnitude<2.3f;
            settled=down?settled+dt:0;
            if(age<.85f || settled<.42f && age<9f)return false;
            // Find a clear spot on actual world ground, not inside the car or a wall.
            for(int i=0;i<17;i++)
            {
                var offset=i==0?Vector3.zero:Quaternion.Euler(0,i*45,0)*Vector3.forward*(i<=8?.7f:1.45f);
                var p=Focus+offset;
                if(Physics.Raycast(p+Vector3.up*1.05f,Vector3.down,out var ground,3.4f,1,QueryTriggerInteraction.Ignore)
                   && ground.normal.y>.55f && ClearAt(ground.point))
                {feet=ground.point+Vector3.up*.025f;return true;}
            }
            if(age>10 && ClearAt(lastSafe)){feet=lastSafe;return true;}
            return false;
        }
        bool ClearAt(Vector3 p)=>!Physics.CheckCapsule(p+Vector3.up*.36f,p+Vector3.up*1.54f,.27f,mask,QueryTriggerInteraction.Ignore);

        internal void Display(float dt)
        {
            var focus=Focus;
            walk.transform.position=focus-Vector3.up*.8f;
            foreach(var p in parts)
                p.Bone.SetPositionAndRotation(p.Body.transform.position,p.Body.transform.rotation*p.Offset);
            var offset=cameraBack*3.8f+Vector3.up*1.65f;
            var pivot=focus+Vector3.up*.28f;
            var direction=offset.normalized;float reach=offset.magnitude;
            if(Physics.SphereCast(pivot,.13f,direction,out var hit,reach,mask,QueryTriggerInteraction.Ignore))
                reach=Mathf.Max(.22f,hit.distance-.07f);
            var target=pivot+direction*reach;
            var cam=walk.view.transform;
            cam.position=Vector3.Lerp(cam.position,target,1-Mathf.Exp(-14f*dt));
            if((pivot-cam.position).sqrMagnitude>.001f)cam.rotation=Quaternion.LookRotation(pivot-cam.position);
        }

        internal void Clear()
        {
            if(!Active)return;
            root.SetActive(false);
            foreach(var p in parts)p.Bone.SetLocalPositionAndRotation(p.LocalPos,p.LocalRot);
            Object.Destroy(root);root=null;parts.Clear();
        }
    }
}
