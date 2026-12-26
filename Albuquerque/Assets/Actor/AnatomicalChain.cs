using UnityEngine;

namespace ABQ {
    internal struct AnatomySolveSample {
        internal Vector3 Axis, Pole, Target; // all in controller space
        internal float Weight, Flex, Singularity, ReachError;
        internal int Frame;
        internal bool Valid;
    }

    // One bank per limb and per actor. Multi-pass IK in one frame must not integrate elapsed
    // time twice; an overlay blends from the last rendered frame, not from an earlier overlay.
    internal struct ChainHistory {
        internal AnatomySolveSample Last, Prior;
        internal AnatomySolveSample Begin(int frame) {
            if(Last.Frame!=frame)Prior=Last;
            return Prior.Valid && frame-Prior.Frame<=4 ? Prior : default;
        }
    }

    // Bind-space two-link hinge. Both rotations map the SAME measured rest-plane normal
    // to the SAME bent-plane normal. The calf / forearm cannot acquire an independent
    // axial turn from a pair of unconstrained shortest-arc calls. Endpoints remain exact
    // inside the physical reach envelope, including when a pole crosses the target ray.
    internal static class AnatomicalChain {
        const float Eps=1e-10f;
        internal static bool Finite(float x)=>!float.IsNaN(x)&&!float.IsInfinity(x);
        internal static bool Finite(Vector3 x)=>Finite(x.x)&&Finite(x.y)&&Finite(x.z);
        internal static bool Finite(Quaternion x)=>Finite(x.x)&&Finite(x.y)&&Finite(x.z)&&Finite(x.w);
        internal static Vector3 Unit(Vector3 v,Vector3 fallback) {
            float m=v.sqrMagnitude;return m>Eps&&Finite(m)?v/Mathf.Sqrt(m):fallback;
        }
        internal static Quaternion Unit(Quaternion q) {
            float n=Quaternion.Dot(q,q);if(n<Eps||!Finite(n))return Quaternion.identity;
            float s=1f/Mathf.Sqrt(n);return new Quaternion(q.x*s,q.y*s,q.z*s,q.w*s);
        }
        internal static Quaternion Inv(Quaternion q)=>new Quaternion(-q.x,-q.y,-q.z,q.w);
        internal static Quaternion Hemi(Quaternion q,Quaternion near)=>Quaternion.Dot(q,near)<0?new Quaternion(-q.x,-q.y,-q.z,-q.w):q;
        internal static Vector3 Flat(Vector3 v,Vector3 axis)=>v-axis*Vector3.Dot(v,axis);
        static Vector3 Perp(Vector3 a)=>Unit(Vector3.Cross(a,Mathf.Abs(a.y)<.8f?Vector3.up:Vector3.forward),Vector3.right);
        internal static Quaternion Around(float degrees,Vector3 axis) {
            float h=degrees*(Mathf.Deg2Rad*.5f), s=Mathf.Sin(h);
            return new Quaternion(axis.x*s,axis.y*s,axis.z*s,Mathf.Cos(h));
        }
        internal static float Signed(Vector3 a,Vector3 b,Vector3 n)=>Mathf.Atan2(Vector3.Dot(n,Vector3.Cross(a,b)),Mathf.Clamp(Vector3.Dot(a,b),-1f,1f))*Mathf.Rad2Deg;
        internal static Quaternion Arc(Vector3 a,Vector3 b,Vector3 fallbackAxis){
            // Except at the true antipode this is the unique shortest arc. At the antipode
            // use the previous anatomical normal, not an arbitrary engine-selected X or Z.
            float d=Vector3.Dot(a,b);
            if(d<-.99999f) {
                var n=Unit(Flat(fallbackAxis,a),Perp(a));
                var half=new Quaternion(n.x,n.y,n.z,0);var little=Vector3.Cross(-a,b);
                return Unit(new Quaternion(little.x,little.y,little.z,1f-d)*half);
            }
            var c=Vector3.Cross(a,b);return Unit(new Quaternion(c.x,c.y,c.z,1f+d));
        }
        internal static float SoftLimit(float a,float edge,float limit) {
            float m=Mathf.Abs(a);if(m<=edge)return a;
            float w=limit-edge, x=(m-edge)/w;
            return Mathf.Sign(a)*(edge+w*x/(1f+x)); // C1; asymptotically reaches the guard
        }
        internal static bool Twist(Quaternion q,Vector3 axis,out float angle){
            q=Unit(q);float v=q.x*axis.x+q.y*axis.y+q.z*axis.z;
            if(v*v+q.w*q.w<1e-7f){angle=0;return false;} // undefined axial decomposition at a half swing
            if(q.w<0){q.w=-q.w;v=-v;}
            angle=2f*Mathf.Atan2(v,q.w)*Mathf.Rad2Deg;return true;
        }
        static Quaternion AimHinge(Vector3 from,Vector3 to,Vector3 nRest,Vector3 nGoal){
            var s=Arc(from,to,nRest);var n=Unit(Flat(s*nRest,to),nGoal);
            return Unit(Around(Signed(n,nGoal,to),to)*s);
        }

        internal static bool TrySolve(Vector3 u,Vector3 v,float a,float b,Vector3 end,Vector3 preferred,
            bool leg,float side,float dt,int frame,AnatomySolveSample previous,out AnatomySolveSample sample,
            out Quaternion upper,out Quaternion lower) {
            upper=lower=Quaternion.identity;sample=default;
            if(!Finite(end)||!Finite(u)||!Finite(v)||!Finite(preferred)||a<.01f||b<.01f)return false;
            var restAxis=Unit(u+v,Vector3.down);
            var refPole=Unit(Flat(u,restAxis),Unit(Flat(leg?Vector3.forward:new Vector3(side,-.4f,-1f),restAxis),Perp(restAxis)));
            var norm=Unit(Vector3.Cross(refPole,restAxis),Perp(restAxis));
            var axis=Unit(end,previous.Valid?previous.Axis:restAxis);
            var refOnAxis=Unit(Flat(Arc(restAxis,axis,norm)*refPole,axis),Perp(axis));
            var transported=previous.Valid?Unit(Flat(Arc(previous.Axis,axis,previous.Pole)*previous.Pole,axis),refOnAxis):refOnAxis;
            var projection=Flat(Unit(preferred,refPole),axis);
            float strength=projection.magnitude;
            var candidate=Unit(projection,transported);
            // Suppress a true reversal when the desired pole crosses a region where
            // its azimuth is undefined. Restore the authored pole as conditioning returns.
            float confidence=Mathf.Clamp01((strength-.04f)/.22f);
            confidence=confidence*confidence*(3f-2f*confidence);
            float signed=Signed(refOnAxis,candidate,axis);
            float capped=SoftLimit(signed,leg?35f:70f,leg?77f:124f);
            var desired=Around(capped,axis)*refOnAxis;
            float turn=Signed(transported,desired,axis)*confidence;
            if(previous.Valid) {
                float step=Mathf.Clamp(dt,0f,.12f);
                float budget=(leg?520f:700f)*step;
                // When a limb is nearly straight the pole is weakly observed: sub-degree
                // alternate target bearings should not rotate the patella/wrist back and
                // forth. Filter ONLY axial bearing, not the planted point or flex angle.
                float bendConfidence=Mathf.Clamp01((previous.Flex-7f)/25f);
                float gain=Mathf.Lerp(1f-Mathf.Exp(-11f*step),1f,bendConfidence*bendConfidence);
                turn=Mathf.Clamp(turn*gain,-budget,budget);
            }
            var plane=Unit(Flat(Around(turn,axis)*transported,axis),refOnAxis);
            float request=end.magnitude;
            // Do not hyperextend or fold through the joint. The former 1mm terminal
            // extension allowance is retained so planted soles do not jump at takeover.
            float maxFlex=(leg?151f:151.5f)*Mathf.Deg2Rad;
            float min=Mathf.Sqrt(Mathf.Max(0,a*a+b*b+2f*a*b*Mathf.Cos(maxFlex)));
            float len=Mathf.Clamp(request,min,a+b-.001f);
            float along=(a*a-b*b+len*len)/(2f*len);
            float h=Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
            var mid=axis*along+plane*h;
            var u1=Unit(mid,axis);var v1=Unit(axis*len-mid,axis);
            var n1=Unit(Vector3.Cross(plane,axis),norm);
            upper=AimHinge(Unit(u,restAxis),u1,norm,n1);
            lower=AimHinge(Unit(v,restAxis),v1,norm,n1);
            sample=new AnatomySolveSample{Axis=axis,Pole=plane,Frame=frame,Valid=true,
                Flex=Mathf.Acos(Mathf.Clamp(Vector3.Dot(u1,v1),-1f,1f))*Mathf.Rad2Deg,
                Singularity=1f-confidence,ReachError=Mathf.Abs(request-len)};
            return Finite(upper)&&Finite(lower);
        }
    }
}
