using UnityEngine;

namespace ABQ
{
    // Bounded quaternion PD in parent space. Equal/opposite internal torques do not
    // accelerate the actor's centre of mass or spin a freely falling body as a whole.
    internal static class BodyJointMuscle
    {
        internal static Vector3 AngularDelta(Quaternion from,Quaternion to)
        {
            Quaternion error=to*Quaternion.Inverse(from);
            if(error.w<0)error=new Quaternion(-error.x,-error.y,-error.z,-error.w);
            var axis=new Vector3(error.x,error.y,error.z);
            float len=axis.magnitude;
            return len<1e-5f?axis*2f:axis*(2f*Mathf.Atan2(len,Mathf.Max(0,error.w))/len);
        }

        internal static void Pull(Rigidbody body,Rigidbody parent,Quaternion localGoal,
            Vector3 localGoalRate,float frequency,float maxTorque,float weight,bool predictGoal=false)
        {
            if(weight<.001f || !body || !parent || body.isKinematic)return;
            Quaternion worldGoal=parent.rotation*localGoal;
            Vector3 error=AngularDelta(body.rotation,worldGoal);
            float omega=2f*Mathf.PI*frequency;
            // Implicit damping correction keeps identical goals playable at a longer fixed
            // timestep without increasing peak torque or inventing a world anchor.
            Vector3 acceleration=(error*(omega*omega)+
                (parent.rotation*localGoalRate-(body.angularVelocity-parent.angularVelocity))*
                (1.85f*omega+(predictGoal?omega*omega*Time.fixedDeltaTime:0f)))*
                BodyImpactMath.DriveScale(omega,Time.fixedDeltaTime);
            float mag=acceleration.magnitude;
            if(mag<1e-5f)return;
            Vector3 direction=acceleration/mag;
            float effective=BodyImpactMath.AxisMass(InvAxisInertia(body,direction),
                parent.isKinematic?0f:InvAxisInertia(parent,direction));
            float torque=BodyImpactMath.Torque(mag,effective,maxTorque)*Mathf.Clamp01(weight);
            body.AddTorque(direction*torque,ForceMode.Force);
            if(!parent.isKinematic)parent.AddTorque(-direction*torque,ForceMode.Force);
        }

        static float InvAxisInertia(Rigidbody r,Vector3 direction)
        {
            var a=Quaternion.Inverse(r.rotation*r.inertiaTensorRotation)*direction;var d=r.inertiaTensor;
            return a.x*a.x/Mathf.Max(.00001f,d.x)+a.y*a.y/Mathf.Max(.00001f,d.y)+
                a.z*a.z/Mathf.Max(.00001f,d.z);
        }

        internal static void Join(Rigidbody body,Rigidbody parent,Vector3 hinge,Vector3 cross,
            float low,float high,float side,float twist)
        {
            var j=body.gameObject.AddComponent<ConfigurableJoint>();
            j.connectedBody=parent;
            j.anchor=Vector3.zero;
            j.autoConfigureConnectedAnchor=false;
            j.connectedAnchor=parent.transform.InverseTransformPoint(body.position);
            j.xMotion=j.yMotion=j.zMotion=ConfigurableJointMotion.Locked;
            j.angularXMotion=j.angularYMotion=j.angularZMotion=ConfigurableJointMotion.Limited;
            var ax=hinge.normalized;
            var sy=Vector3.ProjectOnPlane(cross,ax).normalized;
            if(sy.sqrMagnitude<.01f)sy=Vector3.ProjectOnPlane(Mathf.Abs(ax.y)<.8f?Vector3.up:Vector3.forward,ax).normalized;
            j.axis=body.transform.InverseTransformDirection(ax);
            j.secondaryAxis=body.transform.InverseTransformDirection(sy);
            j.lowAngularXLimit=new SoftJointLimit{limit=low};
            j.highAngularXLimit=new SoftJointLimit{limit=high};
            j.angularYLimit=new SoftJointLimit{limit=side};
            j.angularZLimit=new SoftJointLimit{limit=twist};
            j.projectionMode=JointProjectionMode.PositionAndRotation;
            j.projectionDistance=.035f;j.projectionAngle=9f;
            j.enableCollision=false;j.enablePreprocessing=true;
        }
    }
}
