using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Unity.Profiling;
using UnityEngine;

namespace ABQ
{
    // Independent post-pose samples. Shoe witnesses are vertices from the visible hero,
    // baked ONCE in quiet standing; no runtime IK target is passed off as a measured contact.
    sealed class AnimationLabTelemetry : IDisposable
    {
        internal struct Sole
        {
            internal Transform Foot; internal Vector3 Heel, Mid, Toe; internal bool Ready;
            internal static Sole Bake(Transform root,Transform foot)
            {
                var pts=new List<Vector3>(4096);
                foreach(var sk in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if(!sk.enabled||!sk.gameObject.activeInHierarchy||!sk.sharedMesh||!sk.bounds.Intersects(new Bounds(foot.position,Vector3.one*.70f)))continue;
                    var m=new Mesh();sk.BakeMesh(m);
                    foreach(var vertex in m.vertices){
                        var world=sk.transform.TransformPoint(vertex);
                        var local=root.InverseTransformVector(world-foot.position);
                        if(Mathf.Abs(local.x)<.11f&&local.y<-.01f&&local.y>-.23f&&Mathf.Abs(local.z)<.38f)pts.Add(world);
                    }
                    UnityEngine.Object.Destroy(m);
                }
                var s=new Sole{Foot=foot};if(pts.Count<10)return s;
                Vector3 Local(Vector3 p)=>root.InverseTransformVector(p-foot.position);
                float y=float.MaxValue,z0=float.MaxValue,z1=float.MinValue;
                foreach(var p in pts)y=Mathf.Min(y,Local(p).y);
                foreach(var p in pts){var v=Local(p);if(v.y>y+.035f)continue;z0=Mathf.Min(z0,v.z);z1=Mathf.Max(z1,v.z);}
                if(z1-z0<.12f)return s;
                Vector3 Witness(float u){
                    float best=float.MaxValue;Vector3 candidate=foot.position;float z=Mathf.Lerp(z0,z1,u);
                    foreach(var p in pts){var v=Local(p);float score=(v.y-y)+.38f*Mathf.Abs(v.z-z)+.04f*Mathf.Abs(v.x);
                        if(score<best){best=score;candidate=p;}}
                    return foot.InverseTransformPoint(candidate);
                }
                s.Heel=Witness(.07f);s.Mid=Witness(.46f);s.Toe=Witness(.94f);s.Ready=true;return s;
            }
        }
        struct ShoeFrame{internal Vector3 H,M,T;internal float GapH,GapM,GapT;}
        struct Row
        {
            internal string Hero,Stage; internal int Frame; internal double Time,WallCommand;
            internal float Dt,Step,Phase,Heading;internal bool Ground,Air,LPlant,RPlant;
            internal Vector3 Root,Hip,LAnkle,RAnkle,Target,Motor;internal ShoeFrame LS,RS;
            internal bool LPlanned,RPlanned,LLocked,RLocked,LSupported,RSupported; internal int LState,RState,LTread,RTread;internal bool LRecovery,RRecovery; internal float LSlip,RSlip,LError,RError,LClear,RClear;
            internal long GC,Physics,Animation,MotorNanos,MotorBytes,PoseNanos,PoseBytes;internal ulong TimingStamp;internal double Cpu,Gpu,CpuMain,CpuRender;
            internal long CaptureNs,CaptureBytes,PresentNs,PresentBytes,IKNs,IKBytes,AnatomyNs,AnatomyBytes,MainThread,RenderThread;
            internal int Available;
        }
        readonly Walk walk;readonly WalterMotion motion;readonly CharacterController body;
        Transform hips,left,right;Sole lSole,rSole;
        readonly List<Row> rows=new List<Row>(16384);
        readonly ProfilerRecorder gc,physics,animation,mainThread,renderThread;
        readonly FrameTiming[] timing=new FrameTiming[1];
        readonly bool ftm;
        internal bool Calibrated=>lSole.Ready&&rSole.Ready;
        static ProfilerRecorder Record(ProfilerCategory category,string stat)
        {
            try{return ProfilerRecorder.StartNew(category,stat,1);}
            catch(ArgumentException){return default;}
            catch(InvalidOperationException){return default;}
        }
        internal AnimationLabTelemetry(Walk w)
        {
            walk=w;motion=w.GetComponent<WalterMotion>();body=w.GetComponent<CharacterController>();
            // Subsystem CPU counters may not exist in a release player. -1 = unavailable, not zero.
            gc=Record(ProfilerCategory.Memory,"GC Allocated In Frame");
            physics=Record(ProfilerCategory.Physics,"Physics.Simulate");
            animation=Record(ProfilerCategory.Scripts,"VEX.CharacterPose");
            mainThread=Record(ProfilerCategory.Internal,"Main Thread");
            renderThread=Record(ProfilerCategory.Internal,"Render Thread");
            ftm=FrameTimingManager.IsFeatureEnabled();
            foreach(var t in w.transform.Find("Walter").GetComponentsInChildren<Transform>(true))
                switch(t.name){case "WW_Hips":hips=t;break;case "WW_FootL":left=t;break;case "WW_FootR":right=t;break;}
        }
        internal void Calibrate()
        {
            if(!left||!right||!hips)throw new InvalidOperationException("Missing live WW torso/feet");
            lSole=Sole.Bake(walk.transform,left);rSole=Sole.Bake(walk.transform,right);
        }
        static readonly float NA=float.NaN;
        static float Gap(Vector3 pt){
            // The test course has actual tread colliders. Misses stay missing; a held solver
            // target and a non-colliding decorative mesh are never accepted as ground truth.
            return Physics.Raycast(pt+Vector3.up*.48f,Vector3.down,out var h,1.45f,1|(1<<9),QueryTriggerInteraction.Ignore)?pt.y-h.point.y:NA;
        }
        static ShoeFrame Shoe(Sole s){
            if(!s.Ready)return new ShoeFrame{H=new Vector3(NA,NA,NA),M=new Vector3(NA,NA,NA),T=new Vector3(NA,NA,NA),GapH=NA,GapM=NA,GapT=NA};
            var h=s.Foot.TransformPoint(s.Heel);var m=s.Foot.TransformPoint(s.Mid);var t=s.Foot.TransformPoint(s.Toe);
            return new ShoeFrame{H=h,M=m,T=t,GapH=Gap(h),GapM=Gap(m),GapT=Gap(t)};
        }
        static long Read(ProfilerRecorder rec)=>rec.Valid&&rec.Count>0?rec.LastValue:-1;
        internal void Sample(string hero,string stage,double cmd,bool shoes)
        {
            var r=new Row{Hero=hero,Stage=stage,Frame=Time.frameCount,Time=Time.realtimeSinceStartupAsDouble,WallCommand=cmd,
                Dt=Time.unscaledDeltaTime,Step=Mathf.Min(Time.deltaTime,.05f),Phase=motion.GaitPhase,Heading=walk.transform.eulerAngles.y,
                Ground=body.isGrounded,Air=walk.Jumping,LPlant=motion.AnatomicalLeftStance,RPlant=motion.AnatomicalRightStance,
                Root=walk.transform.position,Hip=hips.position,LAnkle=left.position,RAnkle=right.position,Target=walk.GroundTargetVelocity,
                Motor=walk.GroundActualVelocity,GC=Read(gc),Physics=Read(physics),Animation=Read(animation),MainThread=Read(mainThread),RenderThread=Read(renderThread),Cpu=double.NaN,Gpu=double.NaN,CpuMain=double.NaN,CpuRender=double.NaN};
            AnimationLabCost.Read(0,out r.MotorNanos,out r.MotorBytes);AnimationLabCost.Read(1,out r.PoseNanos,out r.PoseBytes);
            AnimationLabCost.Read(2,out r.CaptureNs,out r.CaptureBytes);AnimationLabCost.Read(3,out r.PresentNs,out r.PresentBytes);
            AnimationLabCost.Read(4,out r.IKNs,out r.IKBytes); AnimationLabCost.Read(5,out r.AnatomyNs,out r.AnatomyBytes);
            var sup=motion.FootSupport;r.LLocked=sup.Left.Locked;r.RLocked=sup.Right.Locked;r.LSupported=sup.Left.Supported;r.RSupported=sup.Right.Supported;r.LState=(int)sup.Left.Phase;r.RState=(int)sup.Right.Phase;r.LTread=sup.Left.TreadIndex;r.RTread=sup.Right.TreadIndex;r.LRecovery=sup.Left.RecoveryStep;r.RRecovery=sup.Right.RecoveryStep;
            r.LPlanned=motion.PlannedLeftStance;r.RPlanned=motion.PlannedRightStance;r.LSlip=sup.Left.Slip;r.RSlip=sup.Right.Slip;r.LError=sup.Left.TargetError;r.RError=sup.Right.TargetError;r.LClear=sup.Left.Clearance;r.RClear=sup.Right.Clearance;
            if(shoes){r.LS=Shoe(lSole);r.RS=Shoe(rSole);}
            else {r.LS=Shoe(default);r.RS=r.LS;}
            if(ftm){
                FrameTimingManager.CaptureFrameTimings();
                if(FrameTimingManager.GetLatestTimings(1,timing)>0){var f=timing[0];r.TimingStamp=f.frameStartTimestamp;
                    if(f.cpuFrameTime>0)r.Cpu=f.cpuFrameTime;if(f.gpuFrameTime>0)r.Gpu=f.gpuFrameTime;
                    if(f.cpuMainThreadFrameTime>0)r.CpuMain=f.cpuMainThreadFrameTime;
                    if(f.cpuRenderThreadFrameTime>0)r.CpuRender=f.cpuRenderThreadFrameTime;}
            }
            r.Available=(r.GC>=0?1:0)|(r.Physics>=0?2:0)|(r.Animation>=0?4:0)|(r.MainThread>=0?8:0)|
                (r.RenderThread>=0?16:0)|(r.Cpu>0?32:0)|(r.Gpu>0?64:0)|(r.CpuMain>0?128:0)|(r.CpuRender>0?256:0);
            rows.Add(r);
        }
        internal void Save(string file){
            using var w=new StreamWriter(file,false,new System.Text.UTF8Encoding(false));
            w.Write("hero,stage,frame,time_s,command_s,wall_dt_s,capped_dt_s,gait_phase,heading,ground,air,left_stance,right_stance");
            foreach(var v in new[]{"root","hips","lankle","rankle","target_v","motor_v","lh","lm","lt","rh","rm","rt"})w.Write(","+v+"_x,"+v+"_y,"+v+"_z");
            w.WriteLine(",lh_gap,lm_gap,lt_gap,rh_gap,rm_gap,rt_gap,gc_bytes,physics_ns,pose_ns,timing_stamp,cpu_frame_ms,gpu_frame_ms,l_planned,r_planned,l_locked,r_locked,l_supported,r_supported,l_ikstate,r_ikstate,l_ikslip,r_ikslip,l_ikerr,r_ikerr,l_ikclear,r_ikclear,l_iktread,r_iktread,l_replant,r_replant,motor_thread_ns,motor_thread_alloc_bytes,ground_pose_thread_ns,ground_pose_thread_alloc_bytes,handoff_sample_ns,handoff_sample_alloc_bytes,ragdoll_present_ns,ragdoll_present_alloc_bytes,foot_solver_ns,foot_solver_alloc_bytes,late_anatomy_ns,late_anatomy_alloc_bytes,main_thread_ns,render_thread_ns,cpu_main_ms,cpu_render_ms,counter_available_mask");
            void D(double n)=>w.Write(n.ToString("R",CultureInfo.InvariantCulture));
            void V(Vector3 v){w.Write(',');D(v.x);w.Write(',');D(v.y);w.Write(',');D(v.z);}
            foreach(var r in rows){
                w.Write(r.Hero);w.Write(',');w.Write(r.Stage);w.Write(',');w.Write(r.Frame);w.Write(',');D(r.Time);w.Write(',');D(r.WallCommand);
                foreach(float n in new[]{r.Dt,r.Step,r.Phase,r.Heading}){w.Write(',');D(n);}
                foreach(bool b in new[]{r.Ground,r.Air,r.LPlant,r.RPlant})w.Write(b?",1":",0");
                V(r.Root);V(r.Hip);V(r.LAnkle);V(r.RAnkle);V(r.Target);V(r.Motor);
                V(r.LS.H);V(r.LS.M);V(r.LS.T);V(r.RS.H);V(r.RS.M);V(r.RS.T);
                foreach(float g in new[]{r.LS.GapH,r.LS.GapM,r.LS.GapT,r.RS.GapH,r.RS.GapM,r.RS.GapT}){w.Write(',');D(g);}
                w.Write(',');w.Write(r.GC);w.Write(',');w.Write(r.Physics);w.Write(',');w.Write(r.Animation);w.Write(',');w.Write(r.TimingStamp);w.Write(',');D(r.Cpu);w.Write(',');D(r.Gpu);
                foreach(bool b in new[]{r.LPlanned,r.RPlanned,r.LLocked,r.RLocked,r.LSupported,r.RSupported})w.Write(b?",1":",0");
                w.Write(',');w.Write(r.LState);w.Write(',');w.Write(r.RState);foreach(float v in new[]{r.LSlip,r.RSlip,r.LError,r.RError,r.LClear,r.RClear}){w.Write(',');D(v);}w.Write(',');w.Write(r.LTread);w.Write(',');w.Write(r.RTread);w.Write(r.LRecovery?",1":",0");w.Write(r.RRecovery?",1":",0");foreach(long n in new[]{r.MotorNanos,r.MotorBytes,r.PoseNanos,r.PoseBytes,r.CaptureNs,r.CaptureBytes,r.PresentNs,r.PresentBytes,r.IKNs,r.IKBytes,r.AnatomyNs,r.AnatomyBytes,r.MainThread,r.RenderThread}){w.Write(',');w.Write(n);}
                w.Write(',');D(r.CpuMain);w.Write(',');D(r.CpuRender);w.Write(',');w.Write(r.Available);w.WriteLine();
            }
        }
        public void Dispose(){gc.Dispose();physics.Dispose();animation.Dispose();mainThread.Dispose();renderThread.Dispose();}
    }
}