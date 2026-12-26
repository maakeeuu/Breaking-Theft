using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace ABQ
{
    public sealed partial class Probe
    {
        // Only reached with both flags; normal game never instantiates fixtures or recorders.
        IEnumerator AnimationLabOnly()
        {
            var args=Environment.GetCommandLineArgs();
            bool perf=Array.IndexOf(args,"-animationPerf")>=0;
            bool onlyStairs=Array.IndexOf(args,"-animationStairOnly")>=0;
            int k=Array.IndexOf(args,"-animationOutput");
            string run=k>=0&&k+1<args.Length?Path.GetFullPath(args[k+1]):Path.Combine(folder,"Animation-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmssfff"));
            var root=Path.GetFullPath(Path.Combine(Application.dataPath,"../../.."))+Path.DirectorySeparatorChar;
            if(!run.StartsWith(root,StringComparison.OrdinalIgnoreCase)||File.Exists(Path.Combine(run,"frames.csv"))){
                Check(false,"Animation evidence outside dedicated VEX tree or already exists");Application.Quit(1);yield break;
            }
            Directory.CreateDirectory(run);folder=run;var cast=GetComponent<Cast>();var body=GetComponent<CharacterController>();
            var eof=new WaitForEndOfFrame();string hero="Walter";
            var lab=new AnimationLabCourse();
            using var recorder=new AnimationLabTelemetry(walker);
            using var physClock=Array.IndexOf(args,"-phaseIIFilm")>=0&&perf?new PhaseIIPhysicsClock():null;
            Vector3 at=lab.Origin;
            IEnumerator OnPad(float x,float z,float y=0)
            {
                walker.TestGait=GroundGait.Walk;yield return Place(at.x+x,at.z+z,0,at.y+y);
                yield return Hold(Vector2.zero,.38f);
                Check(body.isGrounded&&Mathf.Abs(transform.position.y-(at.y+y))<.2f,"supported course staging "+hero);
            }
            IEnumerator Leg(string name,Vector2 world,GroundGait gait,float yaw,float seconds,bool jump=false,float stopLocalZ=float.NaN){
                walker.SetOrbit(yaw,11,2.4f);walker.TestGait=gait;
                InputVector=LocalInput(world,yaw);Jump=jump;double cmd=Time.realtimeSinceStartupAsDouble;
                Debug.Log($"ABQ ANIMATION BEGIN {hero} {name} gameClock={Time.timeAsDouble:F4} real={cmd:F4}");
                float elapsed=0;
                // Do not sample the just-rendered previous input. Exactly one gameplay
                // Update/FixedUpdate/LateUpdate precedes each end-of-frame bone sample.
                while(elapsed<seconds){yield return null;yield return eof;
                    recorder.Sample(hero,name,cmd,!perf);Jump=false;elapsed+=Mathf.Min(.05f,Time.deltaTime);
                    if(!float.IsNaN(stopLocalZ)&&((world.y>0&&transform.position.z>=at.z+stopLocalZ)||(world.y<0&&transform.position.z<=at.z+stopLocalZ)))break;
                    if(Time.realtimeSinceStartupAsDouble-cmd>Mathf.Max(16,seconds*12)){
                        Check(false,name+" gameplay clock stalled");break;}
                }
            }
            IEnumerator Flat(){
                yield return OnPad(0,-12);
                recorder.Calibrate();
                Check(recorder.Calibrated,hero+" visible shoe witness calibration");
                yield return Leg("idle",Vector2.zero,GroundGait.Walk,143,1.3f);
                yield return Leg("start_walk",Vector2.up,GroundGait.Walk,118,2.2f);
                yield return Leg("walk_stop",Vector2.zero,GroundGait.Walk,118,1.1f);
                yield return Leg("brisk",Vector2.up,GroundGait.Brisk,87,1.7f);
                yield return Leg("jog",Vector2.up,GroundGait.Jog,82,1.6f);
                yield return Leg("run_enter",Vector2.up,GroundGait.Run,78,1.9f);
                yield return Leg("sprint_enter",Vector2.up,GroundGait.Sprint,77,2.45f);
                yield return Leg("sprint_brake",Vector2.zero,GroundGait.Walk,77,1.45f);
                yield return Leg("restart",Vector2.up,GroundGait.Run,-30,1.4f);
                yield return Leg("reverse",Vector2.down,GroundGait.Run,-30,1.8f);
                yield return Leg("turn90",Vector2.right,GroundGait.Walk,0,1.8f);
                yield return Leg("recover",Vector2.zero,GroundGait.Walk,0,.8f);
                yield return OnPad(0,-8);
                yield return Leg("jump_approach",Vector2.up,GroundGait.Walk,65,.93f);
                yield return Leg("jump_land",Vector2.up,GroundGait.Walk,65,1.4f,true);
                yield return Leg("settle",Vector2.zero,GroundGait.Walk,65,.7f);
            }
            IEnumerator Terrain(float x,float height,bool ramp,bool runStairs=false){
                yield return OnPad(x,-.75f);float near=ramp?8.23f:3.26f;
                yield return Leg(ramp?"ramp_up":runStairs?"stair_run_up":"stair_up",Vector2.up,runStairs?GroundGait.Run:GroundGait.Walk,66,20f,false,near+.30f);
                InputVector=Vector2.zero;yield return Hold(Vector2.zero,.40f);
                Check(transform.position.y-at.y>height-.25f,hero+(ramp?" climbed ramp":" climbed physical risers"));
                yield return Leg(ramp?"ramp_down":runStairs?"stair_run_down":"stair_down",Vector2.down,runStairs?GroundGait.Run:GroundGait.Walk,65,20f,false,-.52f);
                InputVector=Vector2.zero;yield return Hold(Vector2.zero,.40f);
                Check(Mathf.Abs(transform.position.y-at.y)<.22f,hero+(ramp?" descended ramp":" descended physical risers"));
            }
            Debug.Log($"ABQ ANIMATION {SystemInfo.graphicsDeviceName} {SystemInfo.graphicsDeviceType} quality={walker.menu.GraphicsLevel} actual={Screen.width}x{Screen.height} fixed={Time.fixedDeltaTime:F3} vsync={QualitySettings.vSyncCount} FTM={FrameTimingManager.IsFeatureEnabled()} perfOnly={perf}");
            try{
                yield return Hold(Vector2.zero,.4f);
                if(cast.IsJesse){var s=walker.menu.Selector;s.Begin();s.Move(0);s.End(true);yield return Hold(Vector2.zero,.45f);}
                Check(!cast.IsJesse,"Walter starting actor");
                if(!perf&&!onlyStairs){
                    var overlay=GetComponent<AnimationDebugOverlay>();
                    Check(overlay!=null,"F7 component attached");if(overlay){
                        overlay.TestKey=KeyCode.F7;yield return null;yield return null;
                        Check(overlay.Visible,"F7 opens animation overlay");yield return Snap("Animation_Debug_F7");
                        overlay.TestKey=KeyCode.F8;yield return null;yield return null;
                        Check(overlay.ClockMode=="slow"&&Mathf.Abs(Time.timeScale-.25f)<.001f,"F8 slows without pausing input");
                        overlay.TestKey=KeyCode.F9;yield return null;yield return null;
                        Check(overlay.ClockMode=="frozen"&&Time.timeScale==0,"F9 freezes physics");
                        overlay.TestKey=KeyCode.F10;yield return null;yield return null;yield return null;
                        Check(overlay.ClockMode=="frozen","F10 advances once then locks again");
                        overlay.TestKey=KeyCode.F7;yield return null;yield return null;
                        Check(!overlay.Visible&&Mathf.Abs(Time.timeScale-1)<.001f,"F7 close restores clock");
                    }
                }
                if(onlyStairs){yield return OnPad(0,-12);recorder.Calibrate();Check(recorder.Calibrated,hero+" visible shoe witness calibration");}else yield return Flat();if(!perf){yield return Terrain(4,.145f*AnimationLabCourse.Steps,false);if(!onlyStairs)yield return Terrain(-4,.95f,true);yield return Terrain(4,.145f*AnimationLabCourse.Steps,false,true);}
                InputVector=Vector2.zero;walker.TestGait=GroundGait.Walk;
                var selector=walker.menu.Selector;selector.Begin();selector.Move(1);selector.End(true);yield return Hold(Vector2.zero,.6f);
                Check(cast.IsJesse,"selector changes to Jesse");hero=cast.IsJesse?"Jesse":"unconfirmed";
                if(onlyStairs){yield return OnPad(0,-12);recorder.Calibrate();Check(recorder.Calibrated,hero+" visible shoe witness calibration");}else yield return Flat();if(!perf){yield return Terrain(8,.19f*AnimationLabCourse.Steps,false);if(!onlyStairs)yield return Terrain(-8,1.8f,true);yield return Terrain(8,.19f*AnimationLabCourse.Steps,false,true);}
                InputVector=Vector2.zero;walker.TestGait=GroundGait.Walk;
                recorder.Save(Path.Combine(run,"frames.csv"));
                if(physClock!=null){physClock.Save(Path.Combine(run,"physics-step.csv"));Check(physClock.Ready,"found native PhysicsFixedUpdate PlayerLoop node");}
                Debug.Log("ABQ ANIMATION evidence="+run+" complete Passed = "+!failed);
            }finally{InputVector=Vector2.zero;Jump=false;walker.TestGait=GroundGait.Walk;lab.Dispose();}
            Application.Quit(failed?1:0);
        }
    }
}