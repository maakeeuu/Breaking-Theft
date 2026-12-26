$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$law=[IO.File]::ReadAllText((Join-Path $root 'Albuquerque/Assets/Game/BodyImpactMath.cs'))
$checks=@"
public static class PhaseThreeBodyChecks {
 static int n;
 static void Check(bool v,string m){if(!v)throw new System.Exception(m);n++;}
 public static string Run(){
    foreach(float hz in new float[]{30,45,50,60,90,120,165,240}){
       float dt=1f/hz,dx=1.77f*dt;Check(System.Math.Abs(dx*ABQ.BodyImpactMath.SampleRate(dt)-1.77f)<.00001f,"render-rate biased handoff at "+hz);
    }
    foreach(float dt in new float[]{.007f,.018f,.012f,.043f,.10f,.005f}){
       float da=4.2f*dt;Check(System.Math.Abs(da*ABQ.BodyImpactMath.SampleRate(dt)-4.2f)<.00001f,"unstable-rate handoff");
    }
    foreach(float dt in new float[]{0f,-1f,.000001f,.126f,float.PositiveInfinity,float.NaN})
        Check(ABQ.BodyImpactMath.SampleRate(dt)==0,"rebase unusable elapsed time");
    Check(ABQ.BodyImpactMath.RecoveryPose(.02f,-1,0,0,25,-.2f)==0,"prone");
    Check(ABQ.BodyImpactMath.RecoveryPose(.10f,1,0,0,25,-.2f)==1,"supine");
    Check(ABQ.BodyImpactMath.RecoveryPose(.05f,.02f,.9f,.4f,85,.2f)==2,"left side");
    Check(ABQ.BodyImpactMath.RecoveryPose(-.06f,.01f,-.87f,0,15,.2f)==3,"right side");
    Check(ABQ.BodyImpactMath.RecoveryPose(.9f,.02f,0,.1f,81,.1f)==4,"seated");
    Check(ABQ.BodyImpactMath.RecoveryPose(.25f,-.80f,0,.7f,104,.2f)==5,"curled");
    Check(ABQ.BodyImpactMath.RecoveryPose(.9f,-.10f,0,.1f,81,-.8f)!=4,"upright kneeling is not seated");
    Check(ABQ.BodyImpactMath.RecoveryPose(.01f,.85f,.04f,.6f,102,.2f)==1,"curled legs are not prone by themselves");
    Check(ABQ.BodyImpactMath.TimeToSupport(0,1,9.81f)==0,"support at the surface");
    Check(ABQ.BodyImpactMath.TimeToSupport(.8f,2,9.81f)<ABQ.BodyImpactMath.TimeToSupport(.8f,-2,9.81f),"rising head is less urgent");
    float x=ABQ.BodyImpactMath.TimeToSupport(.61f,1.93f,9.81f);
    Check(System.Math.Abs(.61f-(1.93f*x+.5f*9.81f*x*x))<.00001f,"contact forecast preserves units");
    Check(ABQ.BodyImpactMath.FleshContact(.012f,2,4,18,.02f)==0,"skin allowance does not invent contact");
    Check(ABQ.BodyImpactMath.FleshContact(.026f,-2,4,18,.02f)==0,"no attractive contact during separation");
    Check(ABQ.BodyImpactMath.FleshContact(.20f,12,8,18,.02f)<=170,"normal response bounded");
    Check(ABQ.BodyImpactMath.FleshContact(.070f,.2f,4,18,.02f)>ABQ.BodyImpactMath.FleshContact(.030f,.2f,4,18,.02f),"penetration increases restoring force");
    Check(ABQ.BodyImpactMath.FleshContact(.07f,.5f,4,18,.02f)>ABQ.BodyImpactMath.FleshContact(.07f,0,4,18,.02f),"damping increases only while closing");
    // All possible load-bearing subsets on the 17-part pedestrian. Early exit cannot
    // manufacture or discard support compared to the full survey; hood is excluded by this mask.
    for(int bits=0;bits<131072;bits++){
        int core=0,all=0,partialCore=0,partialAll=0;bool shortResult=false;
        for(int i=0;i<17;i++)if((bits&(1<<i))!=0){all++;if(i<4)core++;if(!shortResult){partialAll++;if(i<4)partialCore++;
            shortResult=ABQ.BodyImpactMath.EnoughRoadSupport(partialCore,partialAll);}}
        if(shortResult!=(core>=1||all>=2))throw new System.Exception("support witness mask "+bits);
    }
    return n+" timebase/pose checks and 131072 exhaustive on-foot support patterns PASS";
 }
}
"@
Add-Type -TypeDefinition ($law+[Environment]::NewLine+$checks)
[PhaseThreeBodyChecks]::Run()
