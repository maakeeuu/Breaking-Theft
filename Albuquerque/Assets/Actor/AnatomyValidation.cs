using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace ABQ {
    [Flags] internal enum AnatomyIssue {
        None=0, InvalidPose=1, KneeFlip=2, ElbowFlip=4, AnkleTwist=8, ShoulderOverrotation=16,
        JointHyperextension=32, IKSingularity=64, UnreachableTarget=128, SuddenAngularVelocity=256,
        RangeExceeded=512, Overstretch=1024, KneeTremor=2048, SelfContactProxy=4096
    }
    internal struct AnatomyFrame {
        internal int Frame,Bone,Mode;
        internal AnatomyIssue Issues;
        internal float PeakAngularRate,MaxAxialTwist,PeakStretch,KneeReversal,Time,Angle,Rate,Weight;
        internal Quaternion Before,After;
        internal Vector3 Target;
    }

    // Final actor-relative measurement, AFTER the animation, physical presentation
    // and skin helper passes. Keeps 32 pose frames in RAM. The optional CLI path
    // writes bounded pre/post event traces at shutdown, never I/O in the hot loop.
    internal sealed class AnatomyValidation {
        internal static readonly string[] Names={"WW_Hips","WW_Spine","WW_Chest","WW_Neck","WW_Head",
            "WW_ThighL","WW_KneeL","WW_FootL","WW_ArmL","WW_ElbowL","WW_HandL",
            "WW_ThighR","WW_KneeR","WW_FootR","WW_ArmR","WW_ElbowR","WW_HandR"};
        const int N=17,Depth=32;
        // These are broad *safety* envelopes, not pose targets. Longitudinal
        // axes are extracted from each skin's bind chain; never assumed local X.
        static readonly float[] MaxTwist={180,50,62,70,72,86,42,55,125,98,101,86,42,55,125,98,101};
        readonly Transform root;readonly Transform[] t=new Transform[N];
        readonly Quaternion[] bind=new Quaternion[N];
        readonly Vector3[] axis=new Vector3[N],hingeLocal=new Vector3[4],lastPlane=new Vector3[4],lastAxis=new Vector3[4];
        readonly float[] length=new float[N],lastFlex=new float[4],lastDelta=new float[4];
        readonly bool[] hasPlane=new bool[4]; readonly int[] reversalHits=new int[4];
        readonly AnatomyIssue[] oldIssues=new AnatomyIssue[N];
        readonly AnatomyFrame[] ring=new AnatomyFrame[Depth];
        readonly Quaternion[] ringQ=new Quaternion[Depth*N],prevFinal=new Quaternion[N];
        readonly string file; readonly AnatomyFrame[] captured;
        readonly Quaternion[] captureQ;
        int capturedN,hold,lastSave=-100,index,count; bool seeded,flushed;
        Vector3 lastRoot; Walk walk; WalterMotion motion;
        internal AnatomyFrame Last{get;private set;}
        internal int EventCount{get;private set;}
        internal string LastBoneName=>Last.Bone<0?"—":Names[Last.Bone];
        internal AnatomyValidation(Transform anchor,Dictionary<string,Transform> nodes) {
            root=anchor;walk=root.GetComponent<Walk>();motion=root.GetComponent<WalterMotion>();
            for(int i=0;i<N;i++){t[i]=nodes[Names[i]];bind[i]=t[i].localRotation;length[i]=t[i].localPosition.magnitude;}
            for(int i=0;i<N;i++) {
                // For a terminal foot/wrist the long axis continues the incoming
                // calf/forearm, not a fictional child along a global Euler axis.
                bool end=i==4||i==7||i==10||i==13||i==16;
                Vector3 v=end?t[i].position-t[i-1].position:t[i+1].position-t[i].position;
                axis[i]=AnatomicalChain.Unit(t[i].InverseTransformDirection(v),Vector3.up);
            }
            int[] k={5,8,11,14};
            for(int j=0;j<4;j++){
                int i=k[j];var u=t[i+1].position-t[i].position;var v=t[i+2].position-t[i+1].position;
                hingeLocal[j]=t[i].InverseTransformDirection(AnatomicalChain.Unit(Vector3.Cross(u,v),Vector3.right));
            }
            var args=Environment.GetCommandLineArgs();int arg=Array.IndexOf(args,"-abqAnatomyEvidence");
            if(arg>=0 && arg+1<args.Length && !args[arg+1].StartsWith("-",StringComparison.Ordinal)){
                file=args[arg+1];captured=new AnatomyFrame[320];captureQ=new Quaternion[320*N];
            }
            Reset();
        }
        internal void Reset(){seeded=false;goodRepairBits=repairBits=0;Array.Clear(hasPlane,0,4);Array.Clear(oldIssues,0,N);Array.Clear(reversalHits,0,4);count=0;hold=0;Last=new AnatomyFrame{Bone=-1};}
        static bool LegMid(int i)=>i==6||i==12;
        static bool ArmMid(int i)=>i==9||i==15;
        static int Slot(int i)=>i==6?0:i==9?1:i==12?2:3;
        static bool EndFoot(int i)=>i==7||i==13;
        static bool Shoulder(int i)=>i==8||i==14;
        internal bool Previous(int framesBack,int bone,out AnatomyFrame f,out Quaternion q){
            f=default;q=Quaternion.identity;if(framesBack<0||framesBack>=count||bone<0||bone>=N)return false;
            int k=(index+Depth-1-framesBack)%Depth;f=ring[k];q=ringQ[k*N+bone];return true;
        }

        // Applied before derivative helpers. A last-resort local orientation fallback
        // only for a corrupt quaternion. Axial safety is restricted to *severe* twists
        // on neutral, non-prop limb shafts: rotating about their own length, preserving
        // distal world orientation and joint centres. No whole-skeleton reset, no
        // surgery on planted feet, wheel/grip alignment, authored salutes or ragdoll.
        internal void Repair(){
            if(!motion)motion=root.GetComponent<WalterMotion>();
            if(!walk)walk=root.GetComponent<Walk>();
            repairBits=0;
            bool physical=walk && walk.Fall!=null&&walk.Fall.Active;
            if(physical)return;
            for(int i=0;i<N;i++){
                var j=t[i];var q=j.localRotation;
                if(!AnatomicalChain.Finite(q)||Quaternion.Dot(q,q)<.05f){j.localRotation=(goodRepairBits&(1u<<i))!=0?lastGood[i]:bind[i];repairBits|=1u<<i;continue;}
                lastGood[i]=q;goodRepairBits|=1u<<i;
                // Analytic knee/forearm normally already shares a hinge and requires
                // NO correction. Intervening only here also catches later FK overlays.
                if(!LegMid(i) && !ArmMid(i))continue;
                var rel=AnatomicalChain.Inv(bind[i])*q;
                if(!AnatomicalChain.Twist(rel,axis[i],out float a))continue;
                float lim=LegMid(i)?48f:102f;
                if(Mathf.Abs(a)<=lim)continue;
                float cap=AnatomicalChain.SoftLimit(a,lim,lim+13f);
                var child=t[i+1];var keep=child.rotation;
                j.localRotation=AnatomicalChain.Unit(q*AnatomicalChain.Around(cap-a,axis[i]));
                child.rotation=keep;lastGood[i]=j.localRotation;repairBits|=1u<<i;
            }
        }
        uint repairBits,goodRepairBits;
        readonly Quaternion[] lastGood=new Quaternion[N];
        internal void Sample(float dt){
            int frame=UnityEngine.Time.frameCount;
            if(dt<=.00001f || (seeded&&Last.Frame==frame))return;
            bool same=seeded&&dt<=.16f&&Last.Frame==frame-1&&(root.position-lastRoot).sqrMagnitude<2f;
            if(!same){Array.Clear(hasPlane,0,4);Array.Clear(reversalHits,0,4);}
            int mode=walk&&walk.Fall!=null&&walk.Fall.Active?(walk.Fall.GettingUp?2:1):
                walk&&walk.Car!=null&&walk.Car.Occupied?3:motion&&motion.PhonePose>.05f?4:
                motion&&motion.Reach>.05f?5:motion&&motion.Air>=0?6:0;
            var f=new AnatomyFrame{Frame=frame,Bone=-1,Time=UnityEngine.Time.time,Mode=mode};
            // Measured centreline overlap is a REVIEW HINT for the two shins, not a
            // claim of triangle-level skin intersection. Terminal feet may legitimately
            // cross during recovery; inspect only the mid-shaft pair, not toes or cuffs.
            bool shinCross=false;
            if(captured!=null && mode==0) {
                var a=t[6].position;var b=t[7].position;var c=t[12].position;var d=t[13].position;
                shinCross=SegmentGap(Vector3.Lerp(a,b,.12f),Vector3.Lerp(a,b,.80f),
                                     Vector3.Lerp(c,d,.12f),Vector3.Lerp(c,d,.80f))<.055f;
            }
            bool onset=false;
            for(int i=0;i<N;i++){
                var j=t[i];var q=j.localRotation;var before=same?prevFinal[i]:q;
                q=AnatomicalChain.Hemi(q,before);
                var rel=AnatomicalChain.Inv(bind[i])*q;
                AnatomyIssue issue=AnatomyIssue.None;float angle=0,rate=0;
                if(!AnatomicalChain.Finite(q)||Quaternion.Dot(q,q)<.6f)issue|=AnatomyIssue.InvalidPose;
                float localLength=j.localPosition.magnitude;
                if(i!=0 && length[i]>.01f){float d=Mathf.Abs(localLength/length[i]-1);
                    f.PeakStretch=Mathf.Max(f.PeakStretch,d); if(d>.12f)issue|=AnatomyIssue.Overstretch;}
                if(AnatomicalChain.Twist(rel,axis[i],out float tw)){
                    angle=tw; f.MaxAxialTwist=Mathf.Max(f.MaxAxialTwist,Mathf.Abs(tw));
                    if(Mathf.Abs(tw)>MaxTwist[i])issue|=EndFoot(i)?AnatomyIssue.AnkleTwist:Shoulder(i)?AnatomyIssue.ShoulderOverrotation:AnatomyIssue.RangeExceeded;
                }
                if(Shoulder(i)){
                    var a=axis[i];var swing=Vector3.Angle(a,rel*a);
                    if(swing>169f)issue|=AnatomyIssue.ShoulderOverrotation;
                }
                if(same){
                    // atan2 of quaternion vector is accurate around zero, unlike
                    // acos(dot) which produces quantized spikes for small angles.
                    var dq=AnatomicalChain.Inv(before)*q;
                    float m=Mathf.Sqrt(dq.x*dq.x+dq.y*dq.y+dq.z*dq.z);
                    rate=2f*Mathf.Atan2(m,Mathf.Abs(dq.w))*Mathf.Rad2Deg/dt;
                    f.PeakAngularRate=Mathf.Max(f.PeakAngularRate,rate);
                    if(rate>1480f && rate*dt>13f)issue|=AnatomyIssue.SuddenAngularVelocity;
                }
                bool mid=LegMid(i)||ArmMid(i);AnatomySolveSample solve=default;
                if(mid){
                    var top=t[i-1];var u=j.position-top.position;var v=t[i+1].position-j.position;
                    int slot=Slot(i);var n=Vector3.Cross(u,v);float flex=Mathf.Atan2(n.magnitude,Vector3.Dot(u,v))*Mathf.Rad2Deg;
                    var expected=top.TransformDirection(hingeLocal[slot]);float sign=Vector3.Dot(n,expected);
                    if(sign<0 && flex>(LegMid(i)?9f:19f)&&n.sqrMagnitude>1e-6f)issue|=AnatomyIssue.JointHyperextension;
                    if(flex>160f)issue|=AnatomyIssue.RangeExceeded;
                    var ax=AnatomicalChain.Unit(root.InverseTransformDirection(u+v),Vector3.down);
                    var plane=AnatomicalChain.Unit(AnatomicalChain.Flat(root.InverseTransformDirection(u),ax),Vector3.zero);
                    bool usable=flex>17f&&flex<152f&&plane.sqrMagnitude>.8f;
                    if(same&&usable&&hasPlane[slot]&&Vector3.Dot(ax,lastAxis[slot])>.72f){
                        var old=AnatomicalChain.Arc(lastAxis[slot],ax,lastPlane[slot])*lastPlane[slot];
                        if(Vector3.Dot(old,plane)<.12f)issue|=LegMid(i)?AnatomyIssue.KneeFlip:AnatomyIssue.ElbowFlip;
                    }
                    if(LegMid(i)&&same){
                        float d=flex-lastFlex[slot], back=(d*lastDelta[slot]<0)?Mathf.Min(Mathf.Abs(d),Mathf.Abs(lastDelta[slot])):0;
                        f.KneeReversal=Mathf.Max(f.KneeReversal,back);
                        reversalHits[slot]=back>1.5f&&dt<=.07f?reversalHits[slot]+1:0;
                        if(reversalHits[slot]>=2)issue|=AnatomyIssue.KneeTremor;
                        lastDelta[slot]=d;
                    }else lastDelta[slot]=0;
                    lastFlex[slot]=flex;lastAxis[slot]=ax;lastPlane[slot]=plane;hasPlane[slot]=usable;
                    if(motion && motion.TryAnatomicalSolve(i<11,LegMid(i),out solve)){
                        if(solve.Singularity>.90f)issue|=AnatomyIssue.IKSingularity;
                        if(solve.ReachError>.035f && solve.Weight>.25f)issue|=AnatomyIssue.UnreachableTarget;
                    }
                    if(issue!=0)angle=flex;
                }
                if(shinCross&&LegMid(i))issue|=AnatomyIssue.SelfContactProxy;
                if((repairBits&(1u<<i))!=0)issue|=AnatomyIssue.RangeExceeded;
                var raised=issue & ~oldIssues[i];oldIssues[i]=issue;
                if(raised!=0){onset=true;EventCount++;}
                if(issue!=0 && (f.Bone<0||raised!=0)){f.Bone=i;f.Before=before;f.After=q;f.Angle=angle;f.Rate=rate;f.Weight=solve.Weight;f.Target=solve.Target;}
                f.Issues|=issue;
                prevFinal[i]=q;ringQ[index*N+i]=q;
            }
            repairBits=0;lastRoot=root.position;seeded=true;Last=f;ring[index]=f;index=(index+1)%Depth;count=Mathf.Min(count+1,Depth);
            if(captured!=null){
                if(onset && frame-lastSave>28 && capturedN<captured.Length-10){
                    for(int i=Mathf.Min(4,count-1);i>=1;i--)Save((index+Depth-1-i)%Depth);
                    hold=5;lastSave=frame;
                }
                if(hold>0){Save((index+Depth-1)%Depth);hold--;}
            }
        }
        internal static float SegmentGap(Vector3 a,Vector3 b,Vector3 c,Vector3 d) {
            var u=b-a;var v=d-c;var w=a-c;
            float uu=Vector3.Dot(u,u),uv=Vector3.Dot(u,v),vv=Vector3.Dot(v,v),uw=Vector3.Dot(u,w),vw=Vector3.Dot(v,w);
            float det=uu*vv-uv*uv;
            float x=det>1e-10f?Mathf.Clamp01((uv*vw-vv*uw)/det):0f;
            float y=vv>.000001f?Mathf.Clamp01((uv*x+vw)/vv):0;
            x=uu>.000001f?Mathf.Clamp01((uv*y-uw)/uu):0;
            return (w+u*x-v*y).magnitude;
        }
        void Save(int n){if(capturedN>=captured.Length)return;captured[capturedN]=ring[n];Array.Copy(ringQ,n*N,captureQ,capturedN*N,N);capturedN++;}
        static string Num(float v)=>v.ToString("R",CultureInfo.InvariantCulture);
        static string Quat(Quaternion q)=>Num(q.x)+" "+Num(q.y)+" "+Num(q.z)+" "+Num(q.w);
        internal void Flush(){
            if(file==null||flushed)return;flushed=true;
            try{
                var s=new StringBuilder("frame,time,mode,issues,bone,angle_deg,rate_deg_s,peak_deg_s,max_twist_deg,max_stretch_ratio,knee_reversal_deg,ik_weight,target_x,target_y,target_z,previous_q,current_q");
                foreach(var n in Names)s.Append(',').Append(n);s.AppendLine();
                for(int n=0;n<capturedN;n++){var f=captured[n];
                    s.Append(f.Frame).Append(',').Append(Num(f.Time)).Append(',').Append(f.Mode).Append(',').Append((int)f.Issues).Append(',').Append(f.Bone<0?"":Names[f.Bone]);
                    foreach(float v in new[]{f.Angle,f.Rate,f.PeakAngularRate,f.MaxAxialTwist,f.PeakStretch,f.KneeReversal,f.Weight,f.Target.x,f.Target.y,f.Target.z})s.Append(',').Append(Num(v));
                    s.Append(',').Append(Quat(f.Before)).Append(',').Append(Quat(f.After));
                    for(int i=0;i<N;i++)s.Append(',').Append(Quat(captureQ[n*N+i]));s.AppendLine();
                }
                File.WriteAllText(file,s.ToString());
            }catch(Exception e){Debug.LogWarning("Cannot write anatomical pose evidence: "+e.Message);}
        }
    }
}
