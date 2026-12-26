using UnityEngine;

namespace ABQ
{
    // Phase III opt-in readback of independent posed joints. Never instantiated
    // by the ordinary game loop. Fixed-size history; no per-sample allocations.
    internal sealed class AnimationContinuityDiagnostics
    {
        internal struct Sample
        {
            internal bool Derivatives, Acceleration, JerkValid;
            internal float Time, FrameMs, KneeL, KneeR, HipY, PeakLinear, PeakAngular, PeakAngularAccel, PeakJerk, RootJerk;
            internal int LinearBone, AngularBone, AccelBone, JerkBone;
            internal Vector3 Centre;
        }
        const int Capacity=192;
        readonly Transform root;
        readonly Transform[] tracked;
        readonly Vector3[] oldPosition, oldVelocity, oldAcceleration;
        readonly Quaternion[] oldRotation;
        readonly float[] oldAngular;
        readonly Sample[] ring=new Sample[Capacity];
        readonly string[] labels;
        Vector3 lastRoot,lastRootVelocity,lastRootAccel;
        float simulationTime;
        int filled,next,depth;
        internal int Count=>filled;
        internal Sample Last=>filled==0?default:ring[(next+Capacity-1)%Capacity];
        internal Sample At(int index)=>ring[(next-filled+Capacity+index)%Capacity];
        internal string Bone(int i)=>i>=0 && i<labels.Length?labels[i]:"n/a";
        internal AnimationContinuityDiagnostics(Transform actor)
        {
            root=actor;
            var rig=actor.Find("Walter");
            var list=new System.Collections.Generic.List<Transform>(17);
            if(rig)foreach(var t in rig.GetComponentsInChildren<Transform>(true))
                if(t.name.StartsWith("WW_",System.StringComparison.Ordinal))list.Add(t);
            tracked=list.ToArray();int n=tracked.Length;
            labels=new string[n];oldPosition=new Vector3[n];oldVelocity=new Vector3[n];oldAcceleration=new Vector3[n];
            oldRotation=new Quaternion[n];oldAngular=new float[n];
            for(int i=0;i<n;i++)labels[i]=tracked[i].name.Substring(3);
        }
        internal void Reset(){filled=next=depth=0;simulationTime=0;}
        internal void Record(AnimationPoseMetrics.Snapshot current)
        {
            if(!current.Valid || !root)return;
            float dt=Time.deltaTime;
            // Do not turn a paused or single-step UI repaint into a huge derivative.
            if(dt<=.0001f)return;
            if(dt>.2f || depth>0&&(root.position-lastRoot).sqrMagnitude>4f){Reset();}
            var row=new Sample{FrameMs=Time.unscaledDeltaTime*1000f,KneeL=current.KneeL,KneeR=current.KneeR,HipY=current.HipHeight,
                Centre=current.CentreOfMass,Time=simulationTime,LinearBone=-1,AngularBone=-1,AccelBone=-1,JerkBone=-1,
                Derivatives=depth>=1,Acceleration=depth>=2,JerkValid=depth>=3};
            float inv=1f/dt;
            var rootVelocity=(root.position-lastRoot)*inv;
            var rootAccel=(rootVelocity-lastRootVelocity)*inv;
            if(row.JerkValid)row.RootJerk=(rootAccel-lastRootAccel).magnitude*inv;
            for(int i=0;i<tracked.Length;i++)
            {
                var t=tracked[i];if(!t)continue;
                // World linear velocity and root-relative angular velocity are
                // distinct measures. Root turning is excluded from joint spin.
                var p=t.position;
                var q=Quaternion.Inverse(root.rotation)*t.rotation;
                var velocity=(p-oldPosition[i])*inv;
                var acceleration=(velocity-oldVelocity[i])*inv;
                var rate=Quaternion.Angle(oldRotation[i],q)*inv;
                if(row.Derivatives)
                {
                    float speed=velocity.magnitude;
                    if(speed>row.PeakLinear){row.PeakLinear=speed;row.LinearBone=i;}
                    if(rate>row.PeakAngular){row.PeakAngular=rate;row.AngularBone=i;}
                }
                if(row.Acceleration)
                {
                    float a=Mathf.Abs(rate-oldAngular[i])*inv;
                    if(a>row.PeakAngularAccel){row.PeakAngularAccel=a;row.AccelBone=i;}
                }
                if(row.JerkValid)
                {
                    float j=(acceleration-oldAcceleration[i]).magnitude*inv;
                    if(j>row.PeakJerk){row.PeakJerk=j;row.JerkBone=i;}
                }
                oldPosition[i]=p;oldRotation[i]=q;oldVelocity[i]=velocity;oldAcceleration[i]=acceleration;oldAngular[i]=rate;
            }
            lastRoot=root.position;lastRootVelocity=rootVelocity;lastRootAccel=rootAccel;
            simulationTime+=dt;depth=Mathf.Min(depth+1,4);ring[next]=row;next=(next+1)%Capacity;filled=Mathf.Min(filled+1,Capacity);
        }
        // Actual geometric plane, not a reconstruction of a nominal IK target.
        internal bool TryKneePlane(bool left,out Vector3 joint,out Vector3 normal)
        {
            Transform a=null,b=null,c=null;
            for(int i=0;i<tracked.Length;i++)
            {
                switch(labels[i]){case "ThighL":if(left)a=tracked[i];break;case "KneeL":if(left)b=tracked[i];break;case "FootL":if(left)c=tracked[i];break;
                    case "ThighR":if(!left)a=tracked[i];break;case "KneeR":if(!left)b=tracked[i];break;case "FootR":if(!left)c=tracked[i];break;}
            }
            joint=b?b.position:Vector3.zero;normal=Vector3.zero;
            if(!a||!b||!c)return false;
            var cross=Vector3.Cross(a.position-b.position,c.position-b.position);
            if(cross.sqrMagnitude<1e-5f)return false;normal=cross.normalized;return true;
        }
    }
}
