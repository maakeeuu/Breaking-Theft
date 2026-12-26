using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;

namespace ABQ
{
    // Native, opt-in independent observer. Commands only the ordinary Walk input path.
    // No target, IK, Rigidbody or joint Transform is written by the witness.
    public sealed partial class Probe
    {
        IEnumerator PhaseIIIReviewOnly()
        {
            var args=Environment.GetCommandLineArgs(); bool kneeGate=Array.IndexOf(args,"-phaseIIIKneeGate")>=0, stressGate=Array.IndexOf(args,"-phaseIIIStopPivotGate")>=0, stairGate=Array.IndexOf(args,"-phaseIIIStairContactGate")>=0, haltGate=Array.IndexOf(args,"-phaseIIINearStopGate")>=0; int ix=Array.IndexOf(args,"-phaseOutput");
            string evidence=ix>=0&&ix+1<args.Length?Path.GetFullPath(args[ix+1]):null;
            string allowed=Path.GetFullPath(Path.Combine(Application.dataPath,"../../.."))+Path.DirectorySeparatorChar;
            if(evidence==null||!evidence.StartsWith(allowed,StringComparison.OrdinalIgnoreCase)||Directory.Exists(evidence)){Check(false,"fresh private Phase III QA location");Application.Quit(1);yield break;}
            Directory.CreateDirectory(evidence);var lab=new AnimationLabCourse();var o=lab.Origin;
            var cast=GetComponent<Cast>();var motor=GetComponent<WalterMotion>();var cc=GetComponent<CharacterController>();var view=walker.view;
            float oldFov=view.fieldOfView;int oldTarget=Application.targetFrameRate;
            var cam=view.gameObject.AddComponent<PhaseIIReviewCamera>();cam.cam=view;cam.subject=transform;cam.elevation=7;cam.follow=true;
            var rig=transform.Find("Walter").GetComponentsInChildren<Transform>(true);
            string[] names={"WW_Hips","WW_Chest","WW_Head","WW_ThighL","WW_KneeL","WW_FootL","WW_ArmL","WW_ElbowL","WW_HandL","WW_ThighR","WW_KneeR","WW_FootR","WW_ArmR","WW_ElbowR","WW_HandR","DEF_ToeL","DEF_ToeR"};
            var bones=Array.ConvertAll(names,n=>Array.Find(rig,t=>t.name==n));
            if(bones.Any(b=>!b)){Check(false,"all independent witness bones exist");Application.Quit(1);yield break;}
            var eof=new WaitForEndOfFrame(); int chapter=0,sequence=0,actor=0;long frameSamples=0;
            var ci=CultureInfo.InvariantCulture;
            // Sequence metadata + little-endian binary fixed-size snapshots for offline quaternion,
            // angular-rate/acceleration/jerk, signed bend-plane, foot switch and pelvis analysis.
            File.WriteAllText(Path.Combine(evidence,"bones.txt"),string.Join("\n",names));
            using(var meta=new StreamWriter(Path.Combine(evidence,"sequences.csv")))
            using(var w=new BinaryWriter(new BufferedStream(File.Create(Path.Combine(evidence,"pose-stream.bin")),262144))){
            meta.WriteLine("actor,film,sequence,label,target_Hz,utc_start_ms");
            void Vec(Vector3 v){w.Write(v.x);w.Write(v.y);w.Write(v.z);}
            void Quat(Quaternion q){w.Write(q.x);w.Write(q.y);w.Write(q.z);w.Write(q.w);}
            void S(){
                // Exactly one record per displayed frame after production LateUpdate.
                var feet=motor.FootSupport;w.Write(Time.frameCount);w.Write(actor);w.Write(chapter);w.Write(sequence);
                w.Write(Time.realtimeSinceStartupAsDouble);w.Write(Time.timeAsDouble);w.Write(Time.unscaledDeltaTime);
                Vec(transform.position);Quat(transform.rotation);w.Write((int)feet.Left.Phase);w.Write((int)feet.Right.Phase);
                w.Write(feet.Left.Locked?1:0);w.Write(feet.Right.Locked?1:0);w.Write(feet.PelvisOffset);w.Write(cc.isGrounded?1:0);
                Vec(feet.Left.Target);Vec(feet.Right.Target);Vec(feet.Left.Actual);Vec(feet.Right.Actual);
                w.Write(feet.RequiredReachDrop);w.Write(feet.AppliedReachDrop);
                w.Write(feet.Left.IKWeight);w.Write(feet.Right.IKWeight);w.Write(feet.Left.SupportLoad);w.Write(feet.Right.SupportLoad);
                for(int i=0;i<bones.Length;i++){Vec(transform.InverseTransformPoint(bones[i].position));Quat(bones[i].localRotation);}
                frameSamples++;
            }
            void Camera(float az,float dist,float height=0,float lens=41){cam.yaw=az;cam.distance=dist;cam.bone=bones[0];cam.raise=height;cam.lens=lens;cam.clearSight=false;}
            void Seq(string tag){sequence++;meta.WriteLine(string.Format(ci,"{0},{1},{2},{3},{4},{5}",actor,chapter,sequence,tag,Application.targetFrameRate,DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()));}
            void Film(int n,bool on){chapter=on?n:0;PhaseIIFilm.Mark(n,on,actor==1?"Jesse":"Walter");}
            IEnumerator Stage(float x,float z,float y=0){InputVector=Vector2.zero;Jump=false;walker.TestGait=GroundGait.Walk;yield return Place(o.x+x,o.z+z,0,o.y+y);walker.SetOrbit(0,8,2.4f);yield return Hold(Vector2.zero,.35f);}
            IEnumerator Input(string tag,float seconds,Vector2 d,GroundGait g,bool jump=false,int geometry=0){
                Seq(tag);walker.TestGait=g;float age=0;bool begin=true;double end=Time.realtimeSinceStartupAsDouble+seconds*4+4;
                while(age<seconds&&Time.realtimeSinceStartupAsDouble<end){
                    Vector2 dir=d;
                    if(geometry==1){float a=age*2.7f;dir=new Vector2(Mathf.Sin(a),Mathf.Cos(a));}
                    if(geometry==2){float a=age*3.1f;dir=new Vector2(Mathf.Sin(a)>.0f?.77f:-.77f,.64f);}
                    InputVector=LocalInput(dir,0);Jump=jump&&begin;begin=false;
                    yield return eof;S();age+=Mathf.Min(.05f,Time.deltaTime);yield return null;
                }
                Jump=false;
            }
            try{
                yield return Hold(Vector2.zero,.35f);
                IEnumerator ReverseTreadAndLanding(bool onlyTreads=false){
                    yield return Stage(4,-.54f);Camera(85,2.3f,-.45f);Film(28,true);
                    yield return Input("first_treads",1.9f,Vector2.up,GroundGait.Walk);yield return Input("stop_midflight",.85f,Vector2.zero,GroundGait.Walk);
                    yield return Input("reverse_down",1.6f,Vector2.down,GroundGait.Walk);yield return Input("floor_handoff",1.0f,Vector2.down,GroundGait.Walk);Film(28,false);
                    if(onlyTreads)yield break;
                    yield return Stage(-4,-.44f);Camera(-53,3.6f);Film(29,true);
                    yield return Input("ramp_extension",2.1f,Vector2.up,GroundGait.Walk);yield return Input("ramp_halt",.65f,Vector2.zero,GroundGait.Walk);yield return Input("ramp_reversal",1.3f,Vector2.down,GroundGait.Walk);yield return Input("jump_pivot",1.4f,Vector2.left,GroundGait.Jog,true);yield return Input("recover",.7f,Vector2.zero,GroundGait.Walk);Film(29,false);
                }
                IEnumerator SeededRandomizedRoute(){
                    yield return Stage(0,24);Camera(46,4.4f);Film(30,true);
                    var rng=new System.Random(625102);GroundGait[] gaits={GroundGait.Walk,GroundGait.Walk,GroundGait.Jog,GroundGait.Run,GroundGait.Sprint};var initial=transform.position;
                    for(int tick=0;tick<76;tick++){
                        float radians=(float)rng.NextDouble()*Mathf.PI*2;Vector2 dir=tick%5==1?Vector2.zero:new Vector2(Mathf.Cos(radians),Mathf.Sin(radians));
                        var offset=transform.position-initial;if(Mathf.Abs(offset.x)>7||Mathf.Abs(offset.z)>7)dir=new Vector2(-offset.x,-offset.z).normalized;
                        yield return Input("rng625102_"+tick,(float)rng.NextDouble()*.36f+.09f,dir,gaits[rng.Next(gaits.Length)],tick%23==9);
                    }Film(30,false);
                }
                for(actor=0;actor<2;actor++){
                    if(cast.IsJesse!=(actor==1)){var selector=walker.menu.Selector;selector.Begin();selector.Move(actor);selector.End(true);yield return Hold(Vector2.zero,.65f);}
                    Check(cast.IsJesse==(actor==1),"Phase III actual hero selected "+actor);
                    if(haltGate){
                        foreach(int hz in new[]{30,60,-1}){
                            Application.targetFrameRate=hz;
                            int variant=0;
                            foreach(float walkSeconds in new[]{2.65f,2.49f,2.78f,2.91f}){
                                yield return Stage(0,-16);Camera(88,1.90f,-.48f,37);Film(22,true);
                                string suffix="_"+hz+"_"+variant;
                                yield return Input("steady_standing_closeup"+suffix,variant==0?4.4f:.45f,Vector2.zero,GroundGait.Walk);
                                yield return Input("knee_ankle_stance_slow"+suffix,variant==0?2.3f:.65f,Vector2.up,GroundGait.Slow);
                                yield return Input("knee_ankle_transfer"+suffix,walkSeconds,Vector2.up,GroundGait.Walk);
                                yield return Input("midstride_stop"+suffix,1.3f,Vector2.zero,GroundGait.Walk);Film(22,false);variant++;
                            }
                        }
                        Application.targetFrameRate=oldTarget;continue;
                    }
                    yield return Stage(0,-16);if(!kneeGate&&!stressGate&&!stairGate&&!haltGate){Film(21,true);
                    for(int i=0;i<5;i++){Camera(new float[]{0,180,-90,90,45}[i],2.65f,.04f,43);yield return Input("joint_angle_view_"+i,1.30f,Vector2.up,GroundGait.Walk);}
                    Film(21,false);}Camera(88,1.9f,-.48f,37);Film(22,true);
                    cam.fixedTarget=true;cam.worldTarget=bones[0].position;
                    yield return Input("steady_standing_closeup",4.4f,Vector2.zero,GroundGait.Walk);
                    cam.fixedTarget=false;
                    yield return Input("knee_ankle_stance_slow",2.3f,Vector2.up,GroundGait.Slow);yield return Input("knee_ankle_transfer",2.65f,Vector2.up,GroundGait.Walk);yield return Input("midstride_stop",1.3f,Vector2.zero,GroundGait.Walk);Film(22,false);
                    if(stairGate){
                        // Same physical stair, same controls and ordinary heel contacts. True target intervals; no fixed pose or forced foot landing.
                        foreach(int hz in new[]{30,60,-1}){Application.targetFrameRate=hz;yield return ReverseTreadAndLanding(true);}
                        Application.targetFrameRate=oldTarget;continue;
                    }
                    if(stressGate){yield return SeededRandomizedRoute();continue;}
                    if(kneeGate){
                        // Fast early reject: first support following the unsupported part of a run.
                        // Full-speed capture and raw reach-demand state, no forced root/joint writes.
                        yield return Stage(0,0);Camera(83,3.8f);Film(26,true);
                        yield return Input("first_run_loading",3.1f,Vector2.up,GroundGait.Run);
                        yield return Input("running_reversal",2.3f,Vector2.down,GroundGait.Run);
                        yield return Input("running_sprint",1.9f,Vector2.up,GroundGait.Sprint);
                        yield return Input("final_brake",1.15f,Vector2.zero,GroundGait.Walk);
                        Film(26,false);yield return ReverseTreadAndLanding();continue;
                    }
                    Camera(-64,1.85f,.40f,40);Film(23,true);yield return Input("shoulder_elbow_counter",2.1f,Vector2.up,GroundGait.Walk);yield return Input("shoulder_elbow_accel",2.1f,Vector2.up,GroundGait.Jog);yield return Input("upper_body_brake",.85f,Vector2.zero,GroundGait.Walk);Film(23,false);
                    yield return Stage(0,-16);Camera(90,3.8f);Film(24,true);yield return Input("walk_cycle_original_time",4.4f,Vector2.up,GroundGait.Walk);Film(24,false);
                    Camera(-90,3.8f);Film(25,true);yield return Input("run_cycle_original_time",4.0f,Vector2.up,GroundGait.Run);Film(25,false);
                    yield return Stage(0,18);Camera(52,4.1f);Film(26,true);
                    yield return Input("start",1.0f,Vector2.up,GroundGait.Jog);yield return Input("quarter_turn",1.2f,Vector2.right,GroundGait.Jog);yield return Input("reversal",1.5f,Vector2.left,GroundGait.Run);yield return Input("circle",2.5f,Vector2.up,GroundGait.Jog,false,1);yield return Input("jog_brake",.72f,Vector2.zero,GroundGait.Jog);Film(26,false);
                    yield return Stage(0,-16);Camera(-70,4.1f);Film(27,true);
                    foreach(var g in new[]{GroundGait.Slow,GroundGait.Walk,GroundGait.Jog,GroundGait.Run,GroundGait.Sprint,GroundGait.Run,GroundGait.Jog,GroundGait.Walk})yield return Input("continuous_"+g,1.25f,Vector2.up,g);
                    yield return Input("continuous_halt",.8f,Vector2.zero,GroundGait.Walk);Film(27,false);
                    yield return ReverseTreadAndLanding();
                    yield return SeededRandomizedRoute();
                }
                // Independent target frame-rate sweeps, not a claim that hardware met the cap.
                // VSync unchanged. We record real intervals/speed and leave the ordinary fixed step untouched.
                if(!kneeGate&&!stressGate&&!stairGate&&!haltGate){
                for(actor=0;actor<2;actor++){
                    if(cast.IsJesse!=(actor==1)){var selector=walker.menu.Selector;selector.Begin();selector.Move(actor);selector.End(true);yield return Hold(Vector2.zero,.65f);}
                    Camera(56,3.9f);
                    foreach(int rate in new[]{30,45,60,90,120,-1}){
                        yield return Stage(0,-14);Application.targetFrameRate=rate;yield return Hold(Vector2.zero,.18f);
                        Film(34,true);yield return Input("fps_"+rate,2.9f,Vector2.up,GroundGait.Walk);Film(34,false);
                    }
                }
                actor=cast.IsJesse?1:0;Application.targetFrameRate=oldTarget;cam.follow=false;view.fieldOfView=oldFov;
                InputVector=Vector2.zero;walker.TestGait=GroundGait.Walk;
                yield return Place(1.81f,-3.45f,0);walker.SetOrbit(0,8,2.31f);blocked=false;
                Film(36,true);yield return Visit(1.81f,1.84f);yield return Visit(1.81f,3.54f);yield return Visit(1.56f,5.63f);
                yield return Visit(.87f,5.73f);yield return Visit(.87f,7.92f);yield return Visit(.87f,9.85f);yield return Visit(2.94f,10.48f);yield return Hold(Vector2.zero,.65f);
                yield return Visit(.87f,9.85f);yield return Visit(.87f,7.92f);yield return Visit(.87f,5.73f);yield return Hold(Vector2.zero,.45f);Film(36,false);
                Check(!blocked,"continuous real patio trip incl return, no warp");}Check(frameSamples>(kneeGate?75:800),"render-frame joint samples "+frameSamples);
            }
            finally{Application.targetFrameRate=oldTarget;InputVector=Vector2.zero;Jump=false;walker.TestGait=GroundGait.Walk;cam.enabled=false;Destroy(cam);view.fieldOfView=oldFov;lab.Dispose();}
            }Debug.Log("PHASEIII_REVIEW complete. Passed = "+!failed);Application.Quit(failed?1:0);
        }
    }
}
