$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot;$s=[IO.File]::ReadAllText((Join-Path $root 'Albuquerque/Assets/Game/GroundMuscleClock.cs'));$law=[IO.File]::ReadAllText((Join-Path $root 'Albuquerque/Assets/Game/BodyImpactMath.cs'))
$runtime=@"
namespace UnityEngine {
 public class MonoBehaviour{public static implicit operator bool(MonoBehaviour m)=>m!=null;}
 public class AddComponentMenu:System.Attribute { public AddComponentMenu(string t){} }
 public static class Mathf{public static float Abs(float x)=>System.Math.Abs(x);public static float Max(float x,float y)=>System.Math.Max(x,y);}
 public static class Time{public static float fixedDeltaTime=.02f,timeScale=1;public static double fixedTimeAsDouble,realtimeSinceStartupAsDouble;}
 public static class Physics{public static V gravity=new V{y=-9.81f};} public struct V{public float y;}
 public static class Debug{public static void Log(string s){}}
}
namespace ABQ{
 internal static class Probe{internal static bool Active=>false;}
 internal class FakeLab{internal void AfterCommands(){}}
 internal class FakeAudit{internal FakeLab Lab=>null;}
 internal sealed class DriverFall {internal bool MayRefineImpact=true;internal bool ImpactLoadSettled;internal UnityEngine.V LastLaunch=new UnityEngine.V{y=-8.82f};internal float LaunchGroundClearance=.0585f,FirstGroundAge=-1,FirstCoreGroundAge=-1;internal UnityEngine.V MassVelocity=new UnityEngine.V{y=-5};internal bool Fault=false;internal FakeAudit FootFrameAudit=>null;internal void DriveGroundMuscles(){if(Fault)throw new System.Exception("solver hook");}}
}
public static class LeaseChecks{
 static int n;
 static void C(bool ok,string s){if(!ok)throw new System.Exception(s);n++;}
 static void Call(object o,string m)=>o.GetType().GetMethod(m,System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).Invoke(o,null);
 static ABQ.GroundMuscleClock New(){var o=new ABQ.GroundMuscleClock();o.Fall=new ABQ.DriverFall();return o;}
 static bool Is(float x)=>System.Math.Abs(UnityEngine.Time.fixedDeltaTime-x)<.000001;
 public static string Run(){
    var t=New();var other=New();float old=.01999995f;UnityEngine.Time.fixedDeltaTime=old;
    t.TryEnter();C(Is(.005f),"high load");other.TryEnter();other.Release("not-owner");C(Is(.005f),"exclusive");t.Fall.FirstGroundAge=.02f;
    UnityEngine.Time.fixedTimeAsDouble=.10;Call(t,"FixedUpdate");C(Is(.005f),"hold .16 seconds of actual load");
    UnityEngine.Time.fixedTimeAsDouble=.26;Call(t,"FixedUpdate");C(Is(.005f),"still moving down rapidly");
    t.Fall.MassVelocity=new UnityEngine.V{y=-.7f};Call(t,"FixedUpdate");C(Is(.005f),"vertical arrest alone is not central/hand support");t.Fall.ImpactLoadSettled=true;Call(t,"FixedUpdate");C(Is(.005f),"single quiet tick insufficient");UnityEngine.Time.fixedTimeAsDouble=.36;Call(t,"FixedUpdate");C(Is(.010f),"supported quiet window");UnityEngine.Time.fixedTimeAsDouble=.48;Call(t,"FixedUpdate");C(UnityEngine.Time.fixedDeltaTime==old,"exact clock restored");
    t.TryEnter();UnityEngine.Time.timeScale=0;Call(t,"Update");C(UnityEngine.Time.fixedDeltaTime==old,"pause without FixedUpdate");UnityEngine.Time.timeScale=1;
    t.TryEnter();UnityEngine.Time.fixedDeltaTime=.017f;Call(t,"Update");C(Is(.017f),"new owner wins");t.TryEnter();C(Is(.017f),"custom base not overridden");
    UnityEngine.Time.fixedDeltaTime=old;t.TryEnter();UnityEngine.Time.realtimeSinceStartupAsDouble=2.7;Call(t,"Update");C(UnityEngine.Time.fixedDeltaTime==old,"wall watchdog");
    foreach(var cb in new[]{"OnDisable","OnDestroy","OnApplicationQuit"}){t.TryEnter();Call(t,cb);C(UnityEngine.Time.fixedDeltaTime==old,cb);}
    t.TryEnter();t.Fall.Fault=true;try{Call(t,"FixedUpdate");}catch(System.Reflection.TargetInvocationException){}C(UnityEngine.Time.fixedDeltaTime==old,"exception restore");t.Fall.Fault=false;
    t.Fall.MayRefineImpact=false;t.TryEnter();C(UnityEngine.Time.fixedDeltaTime==old,"vehicle or inactive");t.Fall.MayRefineImpact=true;
    t.Fall.LastLaunch=new UnityEngine.V{y=-3};t.TryEnter();C(UnityEngine.Time.fixedDeltaTime==old,"regular fall");
    t.Fall.LastLaunch=new UnityEngine.V{y=-8};t.Fall.LaunchGroundClearance=6;t.TryEnter();C(UnityEngine.Time.fixedDeltaTime==old,"no imminent ground");
    t.Fall.LaunchGroundClearance=.06f;t.Fall.FirstGroundAge=-1;t.Fall.ImpactLoadSettled=false;t.TryEnter();UnityEngine.Time.fixedTimeAsDouble=1.69;Call(t,"FixedUpdate");C(Is(.010f),"sim watchdog staged");UnityEngine.Time.fixedTimeAsDouble=1.78;Call(t,"FixedUpdate");C(UnityEngine.Time.fixedDeltaTime==old,"sim watchdog restored");
    return n+" actual GroundMuscleClock ownership/timing tests (isolated time source; NOT a PhysX or frame-rate test)";
 }
}
"@
Add-Type -TypeDefinition ($s+[Environment]::NewLine+$law+[Environment]::NewLine+$runtime) -WarningAction SilentlyContinue
[LeaseChecks]::Run()
