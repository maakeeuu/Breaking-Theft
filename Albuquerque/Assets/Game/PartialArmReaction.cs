using UnityEngine;
using Object=UnityEngine.Object;

namespace ABQ
{
    // Proximal pivot at shoulder/elbow. Bone, body and goal are distinct objects.
    // The animation is sampled before the dynamic output is blended onto the visible bones.
    [AddComponentMenu("")]
    internal sealed class PartialArmReaction : MonoBehaviour
    {
        Transform upper,lower,tip;
        Rigidbody socket,arm,forearm;
        Quaternion goalA,goalB,prevA,prevB;
        Vector3 rateA,rateB,shoulder,socketVelocity;
        bool primed;
        internal System.Action<int> OnStop;
        float age,blend,duration,lastTarget;
        internal int SolverTicks{get;private set;}
        internal float Deflection{get;private set;}
        internal float AppliedDeflection{get;private set;}

        internal void Bind(Transform a,Transform b,Transform c,Transform actor,float humanMass,
            Vector3 normal,Vector3 point,float transferred)
        {
            upper=a;lower=b;tip=c;
            shoulder=a.position;
            socket=NewBody("Shoulder socket",a.position,Quaternion.identity,1);
            socket.isKinematic=true;socket.useGravity=false;
            arm=Segment(a,b,"Upper arm",.062f,humanMass*.032f);
            forearm=Segment(b,c,"Forearm",.048f,humanMass*.020f);
            BodyJointMuscle.Join(arm,socket,actor.right,actor.forward,-80f,85f,78f,55f);
            Vector3 one=b.position-a.position,two=c.position-b.position;
            Vector3 hinge=Vector3.Cross(one,two);
            if(hinge.sqrMagnitude<.00001f)hinge=actor.right;
            float bend=Vector3.Angle(one,two);
            BodyJointMuscle.Join(forearm,arm,hinge,one,-Mathf.Clamp(bend+4,5,120),Mathf.Clamp(135-bend,5,135),7f,17f);
            Target(.02f);
            var hit=(point-b.position).sqrMagnitude<(point-a.position).sqrMagnitude?forearm:arm;
            var col=hit.GetComponentInChildren<Collider>();
            Vector3 spot=col.ClosestPoint(point);
            hit.AddForceAtPosition(normal*(Mathf.Min(transferred,5f)*hit.mass*.46f),spot,ForceMode.Impulse);
            duration=.52f+Mathf.Min(.26f,transferred*.035f);
        }

        Rigidbody NewBody(string label,Vector3 p,Quaternion q,float m)
        {
            var obj=new GameObject(label);obj.layer=2;
            obj.transform.SetParent(transform,false);obj.transform.SetPositionAndRotation(p,q);
            var rb=obj.AddComponent<Rigidbody>();rb.mass=m;rb.maxAngularVelocity=8f;
            rb.solverIterations=10;rb.solverVelocityIterations=3;rb.angularDamping=.38f;
            rb.interpolation=RigidbodyInterpolation.Interpolate;
            return rb;
        }
        Rigidbody Segment(Transform a,Transform b,string label,float radius,float mass)
        {
            var r=NewBody(label,a.position,a.rotation,mass);
            Vector3 d=b.position-a.position;
            var shape=new GameObject("Contact shape");shape.layer=2;
            shape.transform.SetParent(r.transform,false);
            shape.transform.SetPositionAndRotation(a.position+d*.5f,Quaternion.FromToRotation(Vector3.up,d.normalized));
            var cap=shape.AddComponent<CapsuleCollider>();cap.radius=Mathf.Min(radius,d.magnitude*.28f);
            cap.height=Mathf.Max(cap.radius*2,d.magnitude*.96f);
            cap.excludeLayers=~((1<<0)|(1<<9));cap.layerOverridePriority=100;
            r.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;
            return r;
        }

        void Target(float dt)
        {
            lastTarget=Time.time; goalA=upper.rotation;goalB=Quaternion.Inverse(upper.rotation)*lower.rotation;
            float h=Mathf.Max(.008f,dt);
            rateA=primed?Vector3.ClampMagnitude(BodyJointMuscle.AngularDelta(prevA,goalA)/h,9f):Vector3.zero;
            rateB=primed?Vector3.ClampMagnitude(BodyJointMuscle.AngularDelta(prevB,goalB)/h,9f):Vector3.zero;
            socketVelocity=primed?Vector3.ClampMagnitude((upper.position-shoulder)/h,7f):Vector3.zero;
            shoulder=upper.position;prevA=goalA;prevB=goalB;primed=true;
        }

        internal bool Apply(float dt)
        {
            if(!arm || age>=duration)return false;
            Target(dt);
            // Bound render time to the last completed fixed step plus the render remainder.
            // PhysX still owns age, targeting, impulses and torque. Only visual envelopes use it.
            float renderAge=age+Mathf.Clamp((float)(Time.timeAsDouble-Time.fixedTimeAsDouble),0f,Time.fixedDeltaTime);
            float attack=Mathf.SmoothStep(0,1,Mathf.Clamp01(renderAge/.09f));
            float release=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(duration-.26f,duration,renderAge));
            blend=attack*release*.77f;
            Quaternion aTarget=upper.rotation,bTarget=lower.rotation;
            // Rigidbody.rotation is the latest solver tick, not its interpolated presentation.
            // Never feed these interpolated values back into the PD targets.
            var shownArm=arm.transform.rotation;var shownFore=forearm.transform.rotation;
            Deflection=Mathf.Max(Quaternion.Angle(aTarget,shownArm),Quaternion.Angle(bTarget,shownFore));
            upper.rotation=Quaternion.Slerp(aTarget,Quaternion.RotateTowards(aTarget,shownArm,43),blend);
            lower.rotation=Quaternion.Slerp(bTarget,Quaternion.RotateTowards(bTarget,shownFore,54),blend);
            AppliedDeflection=Mathf.Max(Quaternion.Angle(aTarget,upper.rotation),Quaternion.Angle(bTarget,lower.rotation));
            return true;
        }
        void FixedUpdate()
        {
            if(!arm || !primed)return;
            age+=Time.fixedDeltaTime;SolverTicks++;
            // Kill a stale constraint instead of chasing a teleported/vehicle-bound shoulder.
            if(Time.time-lastTarget>.27f || age>duration+.1f || (socket.position-shoulder).sqrMagnitude>1.0f)
            {Sleep();return;}
            socket.MovePosition(shoulder+socketVelocity*Mathf.Clamp(Time.time-lastTarget,0,.03f));
            BodyJointMuscle.Pull(arm,socket,goalA,rateA,3.8f,13.5f,.85f);
            BodyJointMuscle.Pull(forearm,arm,goalB,rateB,4.0f,7.8f,.9f);
        }
        internal void Sleep()
        {
            if(!gameObject.activeSelf)return;
            var done=OnStop;OnStop=null;done?.Invoke(SolverTicks);
            gameObject.SetActive(false);Object.Destroy(gameObject);
        }
    }
}
