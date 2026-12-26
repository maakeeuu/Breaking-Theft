using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace ABQ
{
    internal static class PhaseIIFilm
    {
        internal static readonly bool Active=Array.IndexOf(Environment.GetCommandLineArgs(),"-phaseIIFilm")>=0 && Array.IndexOf(Environment.GetCommandLineArgs(),"-abqTest")>=0;
        internal static void Mark(int id,bool begin,string chapter=""){
            if(Active) Debug.Log(FormattableString.Invariant($"PHASEII_FILM id={id:D2} {(begin?"BEGIN":"END")} utc={DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()} frame={Time.frameCount} game={Time.timeAsDouble:F4} real={Time.realtimeSinceStartupAsDouble:F4} {chapter}"));
        }
    }

    // Optical witness only. This component never writes a joint transform or player root.
    [DefaultExecutionOrder(32001)]
    internal sealed class PhaseIIReviewCamera:MonoBehaviour
    {
        internal Transform subject,bone; internal Camera cam; internal float yaw, distance=3.75f, elevation=7; internal bool follow=true, clearSight=false, fixedTarget=false; internal float lens=35, raise=0; internal Vector3 worldTarget;
        // Only opt-in recording. Anchor to actual mass/pelvis rather than the capsule that can
        // rise before a bent climber. Real occluders are never hidden: for cramped doorways
        // choose an optical position in the same room, closer only when the room forces it.
        static float Available(Vector3 aim, Vector3 dir, float wish){
            return Physics.SphereCast(aim,.045f,dir,out RaycastHit hit,wish,1,QueryTriggerInteraction.Ignore)?Mathf.Clamp(hit.distance-.09f,.12f,wish):wish;
        }
        internal void LateUpdate(){
            if(!subject || !cam || !follow)return;
            var target=(fixedTarget?worldTarget:bone?bone.position:subject.position+Vector3.up*.92f)+Vector3.up*raise;
            Vector3 from=Quaternion.Euler(-elevation,yaw,0)*Vector3.forward*distance;
            if(clearSight){
                var ideal=from.normalized;float best=-1;
                for(int i=0;i<9;i++){
                    int k=(i+1)/2;float az=i==0?0:(i%2==1?-k:k)*32f;
                    Vector3 ray=Quaternion.Euler(0,az,0)*ideal;
                    float room=Available(target,ray,distance);
                    float score=room-((float)i*.055f);
                    if(score>best){best=score;from=ray*room;}
                    if(i==0 && room>=distance-.1f)break;
                }
            }
            cam.fieldOfView=lens;
            transform.SetPositionAndRotation(target+from,Quaternion.LookRotation(-from.normalized,Vector3.up));
        }
    }

    public sealed partial class Probe
    {
        IEnumerator PhaseIIVisualOnly()
        {
            var args=Environment.GetCommandLineArgs();
            if(Array.IndexOf(args,"-phaseIIIReview")>=0){yield return PhaseIIIReviewOnly();yield break;}
            bool walkAudit=Array.IndexOf(args,"-phaseWalkAudit")>=0;
            int idx=Array.IndexOf(args,"-phaseOutput");
            string evidence=idx>=0 && idx+1<args.Length?Path.GetFullPath(args[idx+1]):Path.Combine(folder,"Visual-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmssfff"));
            var root=Path.GetFullPath(Path.Combine(Application.dataPath,"../../.."))+Path.DirectorySeparatorChar;
            if(!evidence.StartsWith(root,StringComparison.OrdinalIgnoreCase)||Directory.Exists(evidence)){Check(false,"fresh local evidence path");Application.Quit(1);yield break;}
            Directory.CreateDirectory(evidence);
            var lab=new AnimationLabCourse();
            var view=walker.view;float fov=view.fieldOfView;
            var cam=view.gameObject.AddComponent<PhaseIIReviewCamera>();cam.cam=view;cam.subject=transform;
            var cast=GetComponent<Cast>();var body=GetComponent<CharacterController>();var motion=GetComponent<WalterMotion>();var dynamics=walker.Dynamics;
            var poses=new AnimationPoseMetrics(transform,motion);
            var eof=new WaitForEndOfFrame();float commandYaw=0;string actor="Walter";int film=0;
            // Keep game-clock sampling and camera coordinates as evidence. Flush after a take,
            // not per rendered frame. Profiling uses an independent matched uninstrumented route.
            var rows=new StringBuilder(1024*1024);
            rows.AppendLine("actor,film,segment,frame,real_s,game_s,rootX,rootY,rootZ,ground,Llock,Rlock,hipHeight,hipLateral,kneeL,kneeR,ankleL,ankleR,pelvisYaw,chestYaw,counterYaw,trunkPitch,trunkRoll,hipSpeed,poseRate,stanceL,stanceR,swingL,swingR,comX,comY,comZ,impulse,camYaw,visibleHead,visibleFeet,supportMargin,nSupport,comVx,comVy,comVz,predX,predY,predZ");
            var ci=CultureInfo.InvariantCulture;Vector3 at=lab.Origin;
            void Flush(){File.AppendAllText(Path.Combine(evidence,"visual-poses.csv"),rows.ToString());rows.Clear();}
            void Mark(int id,bool start){film=start?id:0;PhaseIIFilm.Mark(id,start);}
            IEnumerator Stage(float x,float z,float y=0)
            {
                walker.TestGait=GroundGait.Walk;commandYaw=0;
                yield return Place(at.x+x,at.z+z,0,at.y+y);walker.SetOrbit(commandYaw,10,2.4f);
                yield return Hold(Vector2.zero,.25f);poses.Reset();
            }
            IEnumerator Cue(string section,Vector2 d,GroundGait gait,float sec,float az,float azEnd=float.NaN,bool jump=false,float endZ=float.NaN)
            {
                cam.yaw=az;walker.TestGait=gait;InputVector=LocalInput(d,commandYaw);Jump=jump;
                float elapsed=0;double wall=Time.realtimeSinceStartupAsDouble;Vector3 start=transform.position;
                int visible=0,samples=0;float highest=0;
                while(elapsed<sec && Time.realtimeSinceStartupAsDouble-wall<Math.Max(12,sec*6)){
                    yield return null;yield return eof;Jump=false;elapsed+=Step;
                    highest=Mathf.Max(highest,transform.position.y-start.y);
                    if(!float.IsNaN(azEnd))cam.yaw=Mathf.LerpAngle(az,azEnd,Mathf.SmoothStep(0,1,elapsed/sec));
                    var s=poses.Sample(dynamics);var fs=motion.FootSupport;var p=transform.position;var head=view.WorldToViewportPoint(p+Vector3.up*1.93f);var feet=view.WorldToViewportPoint(p+Vector3.down*.04f);
                    bool In(Vector3 v)=>v.z>0 && v.x>=.025f && v.x<=.975f && v.y>=.01f && v.y<=.99f;
                    if(In(head)&&In(feet))visible++;samples++;
                    rows.AppendFormat(ci,"{0},{1},{2},{3},{4:F5},{5:F5},{6:F4},{7:F4},{8:F4},{9},{10},{11},{12:F5},{13:F5},{14:F3},{15:F3},{16:F3},{17:F3},{18:F3},{19:F3},{20:F3},{21:F3},{22:F3},{23:F4},{24:F3},{25:F3},{26:F3},{27:F3},{28:F3},{29:F4},{30:F4},{31:F4},{32:F2},{33:F2},{34},{35},{36:F4},{37},{38:F4},{39:F4},{40:F4},{41:F4},{42:F4},{43:F4}\n",
                    actor,film,section,Time.frameCount,Time.realtimeSinceStartupAsDouble,Time.timeAsDouble,p.x,p.y,p.z,body.isGrounded?1:0,fs.Left.Locked?1:0,fs.Right.Locked?1:0,s.HipHeight,s.HipLateral,s.KneeL,s.KneeR,s.AnkleL,s.AnkleR,s.PelvisYaw,s.ChestYaw,s.CounterYaw,s.TrunkPitch,s.TrunkRoll,s.HipSpeed,s.PoseAngularRate,s.SupportL,s.SupportR,s.SwingL,s.SwingR,s.CentreOfMass.x,s.CentreOfMass.y,s.CentreOfMass.z,s.Impulse,cam.yaw,In(head)?1:0,In(feet)?1:0,s.SupportMargin,s.MeasuredSupports,s.CentreVelocity.x,s.CentreVelocity.y,s.CentreVelocity.z,s.PredictedCentre.x,s.PredictedCentre.y,s.PredictedCentre.z);
                    if(!float.IsNaN(endZ)&&((d.y>0&&p.z>=at.z+endZ)||(d.y<0&&p.z<=at.z+endZ)))break;
                }
                Check(samples>4 && (!cam.follow || visible>=samples*.95f),$"QA framing {actor} {section} full height {visible}/{samples}");
                if(jump)Check(highest>.13f,$"QA actual jump rose {highest:F2} m");
                if(d.sqrMagnitude>.25f&&!jump&&sec>.8f)Check((transform.position-start).sqrMagnitude>.04f,$"QA {actor} moved in {section}");
            }
            try{
                yield return Hold(Vector2.zero,.3f);
                foreach(bool jesse in new[]{false,true}){
                    actor=jesse?"Jesse":"Walter";
                    if(cast.IsJesse!=jesse){var selector=walker.menu.Selector;selector.Begin();selector.Move(jesse?1:0);selector.End(true);yield return Hold(Vector2.zero,.58f);}
                    Check(cast.IsJesse==jesse,"Current skin "+actor);
                    yield return Stage(0,-14);cam.distance=3.65f;
                    int id=jesse?2:1;if(!walkAudit){Mark(id,true);
                    yield return Cue("idle_front",Vector2.zero,GroundGait.Walk,2.5f,0);
                    yield return Cue("idle_45",Vector2.zero,GroundGait.Walk,2.5f,0,48);
                    yield return Cue("idle_profile",Vector2.zero,GroundGait.Walk,2.6f,48,90);
                    yield return Cue("idle_rear",Vector2.zero,GroundGait.Walk,2.6f,90,178);Mark(id,false);}
                    id=jesse?4:3;Mark(id,true);
                    yield return Cue("slow_front",Vector2.up,GroundGait.Slow,2.7f,0);
                    yield return Cue("slow_profile",Vector2.up,GroundGait.Slow,3.8f,90);
                    yield return Cue("normal_straight",Vector2.up,GroundGait.Walk,4.0f,90);
                    yield return Cue("normal_threequarter",Vector2.up,GroundGait.Walk,2.8f,40);
                    yield return Cue("normal_rear",Vector2.up,GroundGait.Walk,3.2f,180);
                    yield return Cue("halt",Vector2.zero,GroundGait.Walk,1.1f,145);Mark(id,false);Flush();if(walkAudit)continue;
                    yield return Stage(0,-16);id=jesse?6:5;Mark(id,true);
                    yield return Cue("jog",Vector2.up,GroundGait.Jog,2.8f,45);
                    yield return Cue("run",Vector2.up,GroundGait.Run,3.9f,90);
                    yield return Cue("sprint",Vector2.up,GroundGait.Sprint,4.5f,90,138);
                    yield return Cue("brake",Vector2.zero,GroundGait.Walk,1.6f,138);Mark(id,false);
                    yield return Stage(0,-12);
                    {
                        Mark(7,true);
                        yield return Cue("start",Vector2.up,GroundGait.Walk,1.6f,65);
                        yield return Cue("stop",Vector2.zero,GroundGait.Walk,1.1f,65);
                        yield return Cue("run_start",Vector2.up,GroundGait.Run,1.8f,65);
                        yield return Cue("turn90",Vector2.right,GroundGait.Run,1.45f,65);
                        yield return Cue("turn180",Vector2.left,GroundGait.Run,1.9f,65);
                        yield return Cue("stop_again",Vector2.zero,GroundGait.Walk,1.6f,65);
                        Mark(7,false);
                        yield return Stage(0,-12);Mark(11,true);
                        yield return Cue("standing_jump",Vector2.zero,GroundGait.Walk,1.6f,90,float.NaN,true);
                        yield return Cue("run_up",Vector2.up,GroundGait.Run,1.8f,90);
                        yield return Cue("running_jump",Vector2.up,GroundGait.Run,1.9f,90,float.NaN,true);
                        yield return Cue("landing_brake",Vector2.zero,GroundGait.Walk,1.5f,130);Mark(11,false);
                    }
                    float x=jesse?8:4;yield return Stage(x,-.70f);id=jesse?9:8;Mark(id,true);
                    yield return Cue("ascending",Vector2.up,GroundGait.Walk,14,80,float.NaN,false,3.36f);
                    yield return Cue("landing_top",Vector2.zero,GroundGait.Walk,.65f,80);
                    yield return Cue("descending",Vector2.down,GroundGait.Walk,14,80,float.NaN,false,-.52f);
                    yield return Cue("landing_bottom",Vector2.zero,GroundGait.Walk,.80f,80);Mark(id,false);Flush();
                }
                if(!walkAudit){cam.follow=false;view.fieldOfView=fov;inputReset();
                // Real house and driveway, no intermediate Place()/teleport or cut once the take starts.
                yield return Place(1.81f,-3.45f,0,.0f);walker.SetOrbit(0,8,2.31f);blocked=false;
                Mark(20,true);
                yield return Visit(1.81f,1.84f);yield return Visit(1.81f,3.54f);yield return Visit(1.56f,5.63f);
                yield return Visit(.87f,5.73f);yield return Visit(.87f,7.92f);yield return Visit(.87f,9.85f);
                yield return Visit(2.94f,10.48f);yield return Hold(Vector2.zero,.85f);
                Mark(20,false);Check(!blocked,"Uninterrupted actual house entry-to-pool route");
                // An independent opt-in F7 capture after, never inside, the uninterrupted film.
                var overlay=GetComponent<AnimationDebugOverlay>();Check(overlay!=null,"F7 component attached");if(overlay){
                    yield return Stage(0,-12);cam.follow=true;cam.yaw=49;cam.distance=3.75f;folder=evidence;
                    overlay.TestKey=KeyCode.F7;yield return null;yield return null;
                    yield return Hold(Vector2.up,.8f);Check(overlay.Visible,"F7 opens and displays measured anatomy during movement");yield return Snap("Animation_Debug_F7_PhaseII");
                    overlay.TestKey=KeyCode.F12;yield return null;yield return null;yield return Hold(Vector2.up,1.05f);
                    yield return Snap("Animation_Debug_F7_F12_PhaseIII");
                    overlay.TestKey=KeyCode.F12;yield return null;yield return null;
                    overlay.TestKey=KeyCode.F11;yield return null;yield return null;
                    yield return Snap("Animation_Debug_F7_NoSkeleton");overlay.TestKey=KeyCode.F11;yield return null;yield return null;
                    overlay.TestKey=KeyCode.F8;yield return null;yield return null;Check(overlay.ClockMode=="slow","F8 slows animation clock");
                    overlay.TestKey=KeyCode.F9;yield return null;yield return null;Check(overlay.ClockMode=="frozen"&&Time.timeScale==0,"F9 freezes physics");
                    overlay.TestKey=KeyCode.F10;yield return null;yield return null;yield return null;Check(overlay.ClockMode=="frozen","F10 advances once then locks again");
                    overlay.TestKey=KeyCode.F7;yield return null;yield return null;Check(!overlay.Visible&&Mathf.Abs(Time.timeScale-1)<.001f,"F7 close restores clock");
                }}
            }
            finally{inputReset();Flush();cam.enabled=false;Destroy(cam);view.fieldOfView=fov;lab.Dispose();}
            void inputReset(){InputVector=Vector2.zero;Jump=false;walker.TestGait=GroundGait.Walk;}
            Debug.Log("PHASEII_VISUAL complete. Passed = "+!failed);Application.Quit(failed?1:0);
        }
    }
}