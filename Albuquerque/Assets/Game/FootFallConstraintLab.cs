// Diagnostic ONLY. Preserve the native first fixed states and test controlled alternatives
// in isolated local PhysicsScene instances after the real recording has ended.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace ABQ{
internal sealed class FootFallConstraintLab
{
    internal static readonly bool Requested=Array.IndexOf(Environment.GetCommandLineArgs(),"-abqBodyDynamics")>=0
        && Array.IndexOf(Environment.GetCommandLineArgs(),"-abqAnatomyEvidence")>=0;
    static readonly bool ReplayControls=Array.IndexOf(Environment.GetCommandLineArgs(),"-phaseIIIConstraintReplay")>=0;
    sealed class Node{
        internal string Name;internal int Parent;internal Rigidbody R;internal CapsuleCollider Cap;
        internal Vector3 P,V,W,COM,I,C,Anchor,CA,Ax,Ay;internal Quaternion Q,IR,ParentJointFrame,LocalJointFrame;
        internal float Radius,Height,Mass,LD,AD,Max,CO,ProjD,ProjA;internal int SI,VI,Incl,Excl,Layer,Priority;
        internal SoftJointLimit Lo,Hi,SY,SZ;internal PhysicsMaterial Mat;internal CollisionDetectionMode CD;
        internal JointProjectionMode Proj;internal bool Prep;internal bool Leg=>Name.Contains("Knee")||Name.Contains("Foot")||Name.Contains("Thigh");
    }
    sealed class Seen{internal Quaternion Q,BaseRel;internal Vector3 W;internal Seen(Quaternion q,Quaternion b,Vector3 w){Q=q;BaseRel=b;W=w;}}
    struct Force{internal Vector3 F,T;internal float Clip,Damp;}
    readonly List<Node> set=new List<Node>(17);
    readonly List<Force[]> inputs=new List<Force[]>(320);
    readonly StringBuilder output=new StringBuilder(160000);
    readonly Dictionary<string,float[]> peaks=new Dictionary<string,float[]>();
    Seen[] live;int active=-1;float lastT=-1,dt;
    Vector3 floorP,floorS,floorMid,floorBox;Quaternion floorQ;PhysicsMaterial floorMat;Collider originalFloor;bool floorOK;
    readonly List<string> initLines=new List<string>(6);
    readonly List<Hit> hits=new List<Hit>(80);
    struct Hit{internal int I;internal float Time,Sep;internal Vector3 P,N,Impulse,V;internal int Count;}
    internal void OnContact(float age,Rigidbody limb,Collision hit){
        if(age>.171f||hit.collider!=originalFloor||hits.Count>=160)return;
        int n=set.FindIndex(s=>s.R==limb);if(n<0)return;
        MeasureHit("actual",n,age,hit);
        for(int i=0;i<hit.contactCount&&hits.Count<160;i++){var c=hit.GetContact(i);hits.Add(new Hit{I=n,Time=age,Sep=c.separation,P=c.point,N=c.normal,Impulse=hit.impulse,V=hit.relativeVelocity,Count=hit.contactCount});}
    }
    sealed class First{internal float At=-1,Loaded=-1,Sep,LoadSep,Impulse,LoadImpulse;}
    readonly Dictionary<string,First> first=new Dictionary<string,First>();internal float CounterfactualTime;
    internal void MeasureHit(string tag,int i,float age,Collision hit){
        if(!first.TryGetValue(tag,out var q)){q=new First();first.Add(tag,q);}
        for(int k=0;k<hit.contactCount;k++){var c=hit.GetContact(k);if(c.normal.y<.46f)continue;
            float impulse=Mathf.Abs(Vector3.Dot(hit.impulse,c.normal));
            if(q.At<0){q.At=age;q.Sep=c.separation;q.Impulse=impulse;}
            if(q.Loaded<0&&c.separation<=Physics.defaultContactOffset*1.25f&&impulse>=set[i].Mass*.015f){q.Loaded=age;q.LoadSep=c.separation;q.LoadImpulse=impulse;}
        }
    }
    sealed class Energy{internal float Initial,Peak,PeakOrtho,PeakKneeOrtho,PeakFootOrtho;}
    readonly Dictionary<string,Energy> energies=new Dictionary<string,Energy>();
    static float InverseMassAxis(Rigidbody b,Vector3 unit){
        var v=Quaternion.Inverse(b.rotation*b.inertiaTensorRotation)*unit;var k=b.inertiaTensor;
        return v.x*v.x/Mathf.Max(.000001f,k.x)+v.y*v.y/Mathf.Max(.000001f,k.y)+v.z*v.z/Mathf.Max(.000001f,k.z);
    }
    static SoftJointLimitSpring LimitStop(Rigidbody a,Rigidbody b,Vector3 axis){
        float reduced=1f/Mathf.Max(.000001f,InverseMassAxis(a,axis)+InverseMassAxis(b,axis));
        float w=2f*Mathf.PI*9f;
        return new SoftJointLimitSpring{spring=reduced*w*w,damper=2f*.92f*reduced*w};
    }
    static double Mechanical(Rigidbody b,Node n){
        var av=Quaternion.Inverse(b.rotation*b.inertiaTensorRotation)*b.angularVelocity;
        return .5f*(b.mass*b.linearVelocity.sqrMagnitude+Vector3.Dot(av,Vector3.Scale(b.inertiaTensor,av)))
          -b.mass*Vector3.Dot(Physics.gravity,b.worldCenterOfMass-(n.P+n.Q*n.COM));
    }
    internal void Add(string name,Rigidbody rb,CapsuleCollider cap,int parent){
        var m=new Node{Name=name,Parent=parent,R=rb,Cap=cap,P=rb.position,Q=rb.rotation,V=rb.linearVelocity,W=rb.angularVelocity,
            COM=rb.centerOfMass,I=rb.inertiaTensor,IR=rb.inertiaTensorRotation,Mass=rb.mass,
            LD=rb.linearDamping,AD=rb.angularDamping,Max=rb.maxAngularVelocity,SI=rb.solverIterations,VI=rb.solverVelocityIterations,
            Radius=cap.radius,Height=cap.height,C=cap.center,CO=cap.contactOffset,Incl=cap.includeLayers,Excl=cap.excludeLayers,
            Mat=cap.sharedMaterial,CD=rb.collisionDetectionMode,Layer=rb.gameObject.layer,Priority=cap.layerOverridePriority};
        if(parent>=0){
            var j=rb.GetComponent<ConfigurableJoint>();m.Anchor=j.anchor;m.CA=j.connectedAnchor;m.Ax=j.axis;m.Ay=j.secondaryAxis;
            m.Lo=j.lowAngularXLimit;m.Hi=j.highAngularXLimit;m.SY=j.angularYLimit;m.SZ=j.angularZLimit;m.Prep=j.enablePreprocessing;
            m.Proj=j.projectionMode;m.ProjD=j.projectionDistance;m.ProjA=j.projectionAngle;
            m.LocalJointFrame=Quaternion.LookRotation(Vector3.Cross(m.Ax,m.Ay),m.Ay);
        }
        set.Add(m);
    }
    static string N(float x)=>x.ToString("R",CultureInfo.InvariantCulture);
    static string V(Vector3 v)=>N(v.x)+" "+N(v.y)+" "+N(v.z);
    static string Q(Quaternion v)=>N(v.x)+" "+N(v.y)+" "+N(v.z)+" "+N(v.w);
    internal void Seal(){
        dt=Time.fixedDeltaTime;
        var states=new Rigidbody[set.Count];for(int i=0;i<set.Count;i++){states[i]=set[i].R;var m=set[i];
            if(m.Parent>=0)m.ParentJointFrame=Quaternion.Inverse(set[m.Parent].Q)*m.Q*m.LocalJointFrame;
        }
        live=StartStates(states);
        if(Physics.Raycast(states[15].position+Vector3.up*.65f,Vector3.down,out var h,2f,1,QueryTriggerInteraction.Ignore) && h.collider is BoxCollider b){
            floorOK=true;originalFloor=b;floorP=b.transform.position;floorQ=b.transform.rotation;floorS=b.transform.lossyScale;floorBox=b.size;floorMid=b.center;floorMat=b.sharedMaterial;
        }
        if(floorOK && originalFloor is BoxCollider box){
            var n=box.transform.up;var top=box.transform.TransformPoint(box.center+Vector3.up*(box.size.y*.5f));
            foreach(var m in set){if(!m.Leg)continue;var s=m.Cap;float half=Mathf.Max(0,s.height*.5f-s.radius);
                float bottom=Vector3.Dot(s.transform.TransformPoint(s.center)-top,n)-half*Mathf.Abs(Vector3.Dot(s.transform.up,n))-s.radius;
                bool overlap=Physics.ComputePenetration(s,s.transform.position,s.transform.rotation,box,box.transform.position,box.transform.rotation,out _,out float depth);
                var neighbor=set[m.Parent];bool layerExcluded=((m.Excl &(1<<neighbor.Layer))!=0)&&((neighbor.Excl &(1<<m.Layer))!=0);
                initLines.Add(FormattableString.Invariant($"PHASEIII_D6_START bone={m.Name} signedFloorGapM={bottom:F6} initialPenetrationM={(overlap?depth:0):F6} linkedShapeLayersExclude={layerExcluded} parent={neighbor.Name}"));
            }
        }
        output.AppendLine("case,step,age_s,bone,angle_deg,relative_deg,omega_pre_rad_s,omega_post_rad_s,parent_omega_rad_s,travel_pred_using_post_deg,residual_vs_post_deg,anchor_error_m,hinge_twist_deg,ortho_swing_deg,pos,rot,omega,local_axis,local_secondary,source_parent_joint,force,torque");
    }
    Seen[] StartStates(Rigidbody[] bodies){
        var s=new Seen[set.Count];for(int i=0;i<s.Length;i++){
            int p=set[i].Parent;var b=bodies[i];s[i]=new Seen(b.rotation,p>=0?Quaternion.Inverse(bodies[p].rotation)*b.rotation:Quaternion.identity,b.angularVelocity);}
        return s;
    }
    void Sample(string label,int step,float t,Rigidbody[] bodies,Seen[] prev){
        if(!peaks.TryGetValue(label,out var peaksHere)){peaksHere=new float[6];peaks.Add(label,peaksHere);}
        double mechanical=0;for(int e=0;e<bodies.Length;e++)mechanical+=Mechanical(bodies[e],set[e]);
        if(!energies.TryGetValue(label,out var energy)){energy=new Energy{Initial=(float)mechanical,Peak=(float)mechanical};energies.Add(label,energy);}
        energy.Peak=Mathf.Max(energy.Peak,(float)mechanical);
        for(int i=0;i<set.Count;i++){var n=set[i];if(n.Parent<0)continue;var r=bodies[i];var pp=bodies[n.Parent];var s=prev[i];
            Quaternion rel=Quaternion.Inverse(pp.rotation)*r.rotation,qj=Quaternion.Inverse(pp.rotation*n.ParentJointFrame)*(r.rotation*n.LocalJointFrame);
            float mag=r.angularVelocity.magnitude;var pred=mag>.00001f?Quaternion.AngleAxis(mag*Mathf.Rad2Deg*dt,r.angularVelocity/mag)*s.Q:s.Q;
            float w=Quaternion.Angle(s.Q,r.rotation),ang=Quaternion.Angle(s.BaseRel,rel),err=Quaternion.Angle(pred,r.rotation);
            float gap=Vector3.Distance(r.position+r.rotation*n.Anchor,pp.position+pp.rotation*n.CA);
            var tw=new Quaternion(qj.x,0,0,qj.w);float len=Mathf.Sqrt(tw.x*tw.x+tw.w*tw.w);
            tw=len>.000001f?new Quaternion(tw.x/len,0,0,tw.w/len):Quaternion.identity;
            float twist=Mathf.DeltaAngle(0,2*Mathf.Atan2(tw.x,tw.w)*Mathf.Rad2Deg),swing=Quaternion.Angle(qj,tw);
            if(step>=0 && n.Leg){int part=n.Name.Contains("Knee")?0:n.Name.Contains("Foot")?1:2;
                energy.PeakOrtho=Mathf.Max(energy.PeakOrtho,swing);
                if(part==0)energy.PeakKneeOrtho=Mathf.Max(energy.PeakKneeOrtho,swing);
                if(part==1)energy.PeakFootOrtho=Mathf.Max(energy.PeakFootOrtho,swing);
                peaksHere[part]=Mathf.Max(peaksHere[part],ang);peaksHere[3]=Mathf.Max(peaksHere[3],err);peaksHere[4]=Mathf.Max(peaksHere[4],gap);peaksHere[5]=Mathf.Max(peaksHere[5],mag);}
            // String formatting is intentionally postponed during gameplay; collect records first.
            rows.Add(new Row{Label=label,Step=step,Age=t,I=i,Ang=w,Rel=ang,Pre=s.W.magnitude,Post=mag,Parent=pp.angularVelocity.magnitude,
                Travel=dt*mag*Mathf.Rad2Deg,Residual=err,Gap=gap,Twist=twist,Swing=swing,P=r.position,Q=r.rotation,W=r.angularVelocity});
            s.Q=r.rotation;s.BaseRel=rel;s.W=r.angularVelocity;
        }
    }
    struct Row{internal string Label;internal int Step,I;internal float Age,Ang,Rel,Pre,Post,Parent,Travel,Residual,Gap,Twist,Swing;internal Vector3 P,W;internal Quaternion Q;}
    readonly List<Row> rows=new List<Row>(5500);Rigidbody[] actual;
    internal void BeforeCommands(float t){
        if(live==null||t<=lastT+.0001f||inputs.Count>=(ReplayControls?9:325))return;
        dt=Time.fixedDeltaTime;
        if(actual==null){actual=new Rigidbody[set.Count];for(int i=0;i<set.Count;i++)actual[i]=set[i].R;}
        Sample("actual",inputs.Count-1,t,actual,live);
        lastT=t;inputs.Add(new Force[set.Count]);active=inputs.Count-1;
    }
    internal void AfterCommands(){
        if(active<0)return;var data=inputs[active];for(int i=0;i<set.Count;i++){var r=set[i].R;
            data[i]=new Force{F=r.GetAccumulatedForce(dt),T=r.GetAccumulatedTorque(dt),Clip=r.maxAngularVelocity,Damp=r.angularDamping};
        }active=-1;
    }
    void Joint(Rigidbody rb,Rigidbody parent,Node m,string variant){
        if((variant=="true_hinge"||variant=="hinge_ankle_stop") && m.Name.Contains("Knee")){
            var h=rb.gameObject.AddComponent<HingeJoint>();h.autoConfigureConnectedAnchor=false;h.axis=m.Ax;
            h.anchor=m.Anchor;h.connectedBody=parent;h.connectedAnchor=m.CA;
            h.limits=new JointLimits{min=m.Lo.limit,max=m.Hi.limit,contactDistance=2f};h.useLimits=true;h.enablePreprocessing=m.Prep;h.enableCollision=false;
            return;
        }
        var j=rb.gameObject.AddComponent<ConfigurableJoint>();bool late=(variant=="axes_before_parent"&&m.Leg);
        if(!late)j.connectedBody=parent;
        j.anchor=m.Anchor;j.autoConfigureConnectedAnchor=false;if(!late)j.connectedAnchor=m.CA;
        j.xMotion=j.yMotion=j.zMotion=ConfigurableJointMotion.Locked;
        j.angularXMotion=j.angularYMotion=j.angularZMotion=variant=="free_ang_leg"&&m.Leg?ConfigurableJointMotion.Free:ConfigurableJointMotion.Limited;
        j.axis=m.Ax;j.secondaryAxis=m.Ay;j.lowAngularXLimit=m.Lo;j.highAngularXLimit=m.Hi;j.angularYLimit=m.SY;j.angularZLimit=m.SZ;
        j.projectionMode=variant=="no_projection_leg"&&m.Leg?JointProjectionMode.None:m.Proj;j.projectionDistance=m.ProjD;j.projectionAngle=m.ProjA;
        j.enableCollision=false;j.enablePreprocessing=m.Prep;
        if(late){j.connectedBody=parent;j.connectedAnchor=m.CA;}
        if(m.Leg && (variant=="compliant_stops"||variant=="hinge_ankle_stop"&&m.Name.Contains("Foot"))){
            var x=rb.rotation*m.Ax;var y=rb.rotation*m.Ay;var z=Vector3.Cross(x,y).normalized;
            j.angularXLimitSpring=LimitStop(rb,parent,x);
            var sy=LimitStop(rb,parent,y);var sz=LimitStop(rb,parent,z);
            j.angularYZLimitSpring=sy.spring<sz.spring?sy:sz;
        }
        if(m.Leg && variant=="forecast_hard_stops"){
            var l=m.Lo;var h=m.Hi;var y=m.SY;var z=m.SZ;
            l.contactDistance=h.contactDistance=Mathf.Min(5f,(h.limit-l.limit)*.1f);
            y.contactDistance=Mathf.Min(4f,.42f*y.limit);z.contactDistance=Mathf.Min(4f,.42f*z.limit);
            j.lowAngularXLimit=l;j.highAngularXLimit=h;j.angularYLimit=y;j.angularZLimit=z;
        }
    }
    void Replay(string v){
        var sc=SceneManager.CreateScene("PhaseIII_D6_"+v,new CreateSceneParameters(LocalPhysicsMode.Physics3D));var sim=sc.GetPhysicsScene();
        try{
            if(floorOK&&v!="no_ground"){var floor=new GameObject("Local floor witness");SceneManager.MoveGameObjectToScene(floor,sc);
                floor.transform.SetPositionAndRotation(floorP,floorQ);floor.transform.localScale=floorS;var f=floor.AddComponent<BoxCollider>();f.center=floorMid;f.size=floorBox;f.sharedMaterial=floorMat;}
            var rb=new Rigidbody[set.Count];var joined=new bool[set.Count];
            for(int i=0;i<set.Count;i++){var m=set[i];var g=new GameObject("Lab "+m.Name);SceneManager.MoveGameObjectToScene(g,sc);g.layer=m.Layer;g.transform.SetPositionAndRotation(m.P,m.Q);
                var b=g.AddComponent<Rigidbody>();rb[i]=b;b.mass=m.Mass;b.linearDamping=m.LD;b.angularDamping=m.AD;b.maxAngularVelocity=m.Max;b.solverIterations=m.SI;b.solverVelocityIterations=m.VI;
                if(v=="per_body_solver"){b.solverIterations=32;b.solverVelocityIterations=14;}
                b.collisionDetectionMode=(v=="sweep_leg_ccd"||v=="sweep_tapered_calf")&&m.Leg?CollisionDetectionMode.ContinuousDynamic:v=="discrete_control"&&m.Leg?CollisionDetectionMode.Discrete:m.CD;b.interpolation=RigidbodyInterpolation.Interpolate;var c=g.AddComponent<CapsuleCollider>();c.direction=1;c.radius=m.Radius;c.center=m.C;c.height=m.Height;
                c.contactOffset=m.CO;c.includeLayers=m.Incl;c.excludeLayers=m.Excl;c.layerOverridePriority=m.Priority;c.sharedMaterial=m.Mat;
                if(m.Name.Contains("Knee")&&(v=="tapered_calf"||v=="sweep_tapered_calf")){
                    // The original uniform radius protrudes 0.325r past the ankle. Keep the
                    // same upper-calf reach but taper the distal sleeve. End just above the
                    // articulated ankle; never remove the colliding shin or the real foot.
                    float len=2f*m.C.y,near=-.325f*m.Radius,shoulder=.70f*len;
                    c.center=Vector3.up*((near+shoulder)*.5f);c.height=shoulder-near;
                    var cuff=g.AddComponent<CapsuleCollider>();cuff.direction=1;cuff.radius=.58f*m.Radius;
                    float a=.50f*len,bottom=.97f*len;cuff.center=Vector3.up*((a+bottom)*.5f);cuff.height=bottom-a;
                    cuff.contactOffset=m.CO;cuff.includeLayers=m.Incl;cuff.excludeLayers=m.Excl;cuff.layerOverridePriority=m.Priority;cuff.sharedMaterial=m.Mat;
                    // Legacy native mass, COM and full inertia are assigned independently below.
                }
                if(m.Leg){var cb=g.AddComponent<FootFallLabContact>();cb.Owner=this;cb.Tag=v;cb.Index=i;}
                if(v!="no_joints"){for(int k=0;k<=i;k++){var x=set[k];if(!joined[k]&&x.Parent>=0&&x.Parent<=i){Joint(rb[k],rb[x.Parent],x,v);joined[k]=true;}}}
            }
            for(int i=0;i<set.Count;i++){var m=set[i];var b=rb[i];b.centerOfMass=m.COM;b.inertiaTensor=m.I;b.inertiaTensorRotation=m.IR;b.linearVelocity=m.V;b.angularVelocity=m.W;}
            var state=StartStates(rb);Sample(v,-1,0,rb,state);
            int sub=v=="substeps4"?4:v=="substeps2"?2:1;
            for(int k=0;k<inputs.Count;k++){var f=inputs[k];
                for(int s=0;s<sub;s++){
                    for(int i=0;i<rb.Length;i++){var b=rb[i];b.maxAngularVelocity=f[i].Clip;b.angularDamping=f[i].Damp;
                        if(v!="no_commands"){b.AddForce(f[i].F,ForceMode.Force);b.AddTorque(f[i].T,ForceMode.Force);}}
                    CounterfactualTime=(k+(s+1f)/sub)*dt;sim.Simulate(dt/sub);
                }
                Sample(v,k,(k+1)*dt,rb,state);
            }
        }finally{SceneManager.UnloadSceneAsync(sc);}
    }
    internal void ReplayAfterFilm(){
        if(!floorOK||inputs.Count<4){Debug.Log("PHASEIII_D6_LAB incomplete snapshot: floor="+floorOK+" inputs="+inputs.Count);return;}
        if(ReplayControls)foreach(string variant in new[]{"legacy","no_ground","free_ang_leg","true_hinge","compliant_stops","hinge_ankle_stop","per_body_solver","sweep_leg_ccd","tapered_calf","sweep_tapered_calf","discrete_control","forecast_hard_stops","substeps2","substeps4"})Replay(variant);
        foreach(var row in rows){var n=set[row.I];Force f=row.Step>=0&&row.Step<inputs.Count?inputs[row.Step][row.I]:default;
            output.AppendLine(string.Join(",",row.Label,row.Step.ToString(CultureInfo.InvariantCulture),N(row.Age),n.Name,N(row.Ang),N(row.Rel),N(row.Pre),N(row.Post),N(row.Parent),N(row.Travel),N(row.Residual),N(row.Gap),N(row.Twist),N(row.Swing),V(row.P),Q(row.Q),V(row.W),V(n.Ax),V(n.Ay),Q(n.ParentJointFrame),V(f.F),V(f.T)));
        }
        var a=Environment.GetCommandLineArgs();int at=Array.IndexOf(a,"-abqAnatomyEvidence");if(at>=0&&at+1<a.Length)File.WriteAllText(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(a[at+1])),"native-fall-constraint.csv"),output.ToString());
        if(at>=0&&at+1<a.Length){
            var s=new StringBuilder("age,bone,point,normal,separation,total_pair_impulse,relative_velocity,contact_count\n");
            foreach(var h in hits)s.AppendLine(string.Join(",",N(h.Time),set[h.I].Name,V(h.P),V(h.N),N(h.Sep),V(h.Impulse),V(h.V),h.Count.ToString(CultureInfo.InvariantCulture)));
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(a[at+1])),"native-fall-contacts.csv"),s.ToString());
        }
        foreach(string ln in initLines)Debug.Log(ln);
        foreach(var kv in first){var s=kv.Value;Debug.Log(FormattableString.Invariant($"PHASEIII_D6_CONTACT case={kv.Key} firstTime={s.At:F4} firstSep={s.Sep:F6} firstPairNormalImpulse={s.Impulse:F4} loadedTime={s.Loaded:F4} loadedSep={s.LoadSep:F6} loadedPairImpulse={s.LoadImpulse:F4}"));}
        foreach(var kv in energies){var e=kv.Value;Debug.Log(FormattableString.Invariant($"PHASEIII_D6_ENERGY case={kv.Key} initialMechanicalJ={e.Initial:F2} maxMechanicalJ={e.Peak:F2} maxKneeOffaxisDeg={e.PeakKneeOrtho:F2} maxFootOffaxisDeg={e.PeakFootOrtho:F2}"));}
        foreach(var kv in peaks){var p=kv.Value;Debug.Log(FormattableString.Invariant($"PHASEIII_D6_LAB case={kv.Key} fixedDt={dt:F4} lastSampleDtOnly=true steps={inputs.Count} peakKneeRelDeg={p[0]:F2} peakFootRelDeg={p[1]:F2} peakThighRelDeg={p[2]:F2} maxWorldResidualDeg={p[3]:F2} maxAnchorGapM={p[4]:F6} maxOmegaRadS={p[5]:F2}"));}
    }
[AddComponentMenu("")]
internal sealed class FootFallLabContact:MonoBehaviour{
    internal FootFallConstraintLab Owner;internal string Tag;internal int Index;
    void OnCollisionEnter(Collision hit)=>Read(hit);
    void OnCollisionStay(Collision hit)=>Read(hit);
    void Read(Collision hit){if(Owner!=null && hit.collider.name=="Local floor witness")Owner.MeasureHit(Tag,Index,Owner.CounterfactualTime,hit);}
}
}
}
