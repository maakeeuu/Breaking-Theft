# Execute the actual engine-independent math used by the runtime, not a port.
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$math=Get-Content (Join-Path $root 'Albuquerque/Assets/Actor/GaitContactMath.cs') -Raw
$tests=@"
public static class GaitMathChecks {
    static void Check(bool success,string id){if(!success)throw new System.Exception(id);}
    public static void Run(){
       foreach(int n in new int[]{3,17,18}){
         float run=n==3?.76f:3.48f, from=n==17?-2f:.32f,to=n==18?3.8f:.77f, dh=(to-from)/n;
         for(int j=0;j<n;++j){
            float along=run*(j+.45f)/n;
            float y=ABQ.GaitContactMath.TreadTop(from,to,run,along,n);
            Check(System.Math.Abs(y-(from+(j+1)*dh))<.00002f,"visual tread mid "+j);
            float nose=run*(j+1)/n;
            if(j+1<n){
              Check(System.Math.Abs(ABQ.GaitContactMath.TreadTop(from,to,run,nose-.006f,n)-y)<.00002f,"below next nose");
              Check(System.Math.Abs(ABQ.GaitContactMath.TreadTop(from,to,run,nose-.002f,n)-y-dh)<.00002f,"actual 4mm nose");
            }
         }
         Check(System.Math.Abs(ABQ.GaitContactMath.TreadTop(from,to,run,run+.01f,n)-to)<.00002f,"top clamp");
       }
       Check(ABQ.GaitContactMath.PendingDescent(.35f,.145f,.145f),"near genuine lowest tread pending");
       Check(!ABQ.GaitContactMath.PendingDescent(.52f,.145f,.145f),"end bounded by survey reach");
       Check(!ABQ.GaitContactMath.PendingDescent(.35f,.29f,.145f),"cannot substitute second tread");
       Check(!ABQ.GaitContactMath.CompletedRunout(true,1,0,.2f),"higher neighbouring tread not completion");
       Check(!ABQ.GaitContactMath.CompletedRunout(false,0,0,.2f),"unlocked foot not completion");
       Check(!ABQ.GaitContactMath.CompletedRunout(true,0,0,.05f),"transient contact not completion");
       Check(ABQ.GaitContactMath.CompletedRunout(true,0,0,.15f),"real held final plant permits level stride");
       Check(ABQ.GaitContactMath.StairCorrectionLimit(true,.37f)>.34f,"runout target available under last tread");
       Check(ABQ.GaitContactMath.StairCorrectionLimit(false,.37f)==.24f,"other routes unchanged");
       Check(ABQ.GaitContactMath.StepDownBridge(.0185f,.03f,.012f,-1),"observed one-frame descent gap");
       Check(!ABQ.GaitContactMath.StepDownBridge(.12f,.03f,.012f,-1),"time-out exits visual support");
       Check(!ABQ.GaitContactMath.StepDownBridge(.04f,.25f,.012f,-1),"real fall cannot retain stale stance");
       Check(!ABQ.GaitContactMath.StepDownBridge(.04f,-.08f,.012f,-1),"upward departure cannot retain stance");
       Check(!ABQ.GaitContactMath.StepDownBridge(.04f,.03f,.24f,-1),"out-of-reach root cannot retain stance");
       Check(!ABQ.GaitContactMath.StepDownBridge(.04f,.03f,.012f,1),"not an uphill transition");
       Check(!ABQ.GaitContactMath.StepDownBridge(.0752f,.149f,.208f,-1,1.3f),"ordinary staircase limit unchanged");
       Check(ABQ.GaitContactMath.StepDownBridge(.0752f,.149f,.208f,-1,3.26f),"observed running initial contact remains eligible");
       Check(!ABQ.GaitContactMath.StepDownBridge(.0752f,.149f,.27f,-1,3.26f),"running bound still finite");
       Check(!ABQ.GaitContactMath.StepDownBridge(.108f,.149f,.208f,-1,3.26f),"running cannot hold through actual long flight");
       Check(!ABQ.GaitContactMath.StepDownBridge(.0752f,.21f,.208f,-1,3.26f),"running cannot hold through actual deep fall");
       Check(!ABQ.GaitContactMath.StepDownBridge(.0752f,-.04f,.208f,-1,3.26f),"running cannot hold upward launch");
       Check(ABQ.GaitContactMath.RecentRunout(.10f,.10f),"observed last-shoe exit timing");
       Check(!ABQ.GaitContactMath.RecentRunout(.31f,.10f),"old staircase token expires promptly");
       Check(!ABQ.GaitContactMath.RecentRunout(.10f,.48f),"later level movement cannot retain old staircase");
       Check(ABQ.GaitContactMath.StepDownBridge(.0221f,.037f,.025f,-1,1.3f),"observed controller hesitation after completed real last tread");
       Check(ABQ.GaitContactMath.Loaded(.2f,.62f,false),"walking stance");
       Check(!ABQ.GaitContactMath.Loaded(.42f,.32f,false),"running flight");
       Check(ABQ.GaitContactMath.Loaded(.84f,.62f,true),"stationary double support");
       Check(ABQ.GaitContactMath.ContactLoad(.26f,.62f,true,false)>.97f,"midstance carries body");
       Check(ABQ.GaitContactMath.ContactLoad(.04f,.62f,true,false)<.6f,"new shoe does not instantly carry full body");
       Check(ABQ.GaitContactMath.ContactLoad(.61f,.62f,true,false)<.35f,"toe-off unloads before lift");
       Check(ABQ.GaitContactMath.ContactLoad(.73f,.62f,false,false)==0f,"free shoe cannot lower all hips");
       Check(ABQ.GaitContactMath.ContactLoad(.73f,.62f,true,true)==1f,"stationary support remains real");
       Check(ABQ.GaitContactMath.StanceReserve(.14f,.62f,1.39f,false)>.012f,"loaded leg yields on weight transfer");
       Check(ABQ.GaitContactMath.StanceReserve(.29f,.62f,1.39f,false)<.004f,"extends through midstance");
       Check(ABQ.GaitContactMath.StanceReserve(.59f,.62f,1.39f,false)>.007f,"pre-swing unlocks rather than a straight peg");
       Check(ABQ.GaitContactMath.StanceReserve(.29f,.62f,0,false)<.005f,"standing not a permanent squat");
       Check(ABQ.GaitContactMath.StanceReserve(.14f,.62f,.35f,true)==.0035f,"physical stair constraints unchanged");
       Check(ABQ.GaitContactMath.NativeAnchorUpper(0,17,.2047f,1,0,false)<-.025f,"entire forward shoe remains before next real nose");
       Check(ABQ.GaitContactMath.NativeAnchorUpper(0,17,.2047f,-1,0,false)>.07f,"downhill toe overhang is permitted");
       Check(float.IsPositiveInfinity(ABQ.GaitContactMath.NativeAnchorUpper(16,17,.2047f,1,0,false)),"top landing does not invent an extra riser");
       Check(ABQ.GaitContactMath.TreadInward(.002f,.24f)>.012f,"sole edge arrives inside actual tread nose");
       Check(ABQ.GaitContactMath.TreadInward(.238f,.24f)<-.012f,"sole edge clears uphill riser");
       Check(ABQ.GaitContactMath.TreadInward(.12f,.24f)==0,"existing interior anchor not dragged");
       Check(ABQ.GaitContactMath.SwingLift(.84f,.47f,.88f)>.08f,"free toe lifts rather than pulling torso into squat");
       Check(ABQ.GaitContactMath.SwingLift(.65f,.4f,.88f)==0f,"reachable swing is unchanged");
       Check(ABQ.GaitContactMath.ReachDrop(.95f,.6f,.2f,.9f)>.30f,"deep support reach correction");
       Check(ABQ.GaitContactMath.ReachDrop(.7f,.1f,.1f,.9f)==0f,"flexed knee no correction");
    }
}
"@
Add-Type -TypeDefinition ($math+[Environment]::NewLine+$tests)
[GaitMathChecks]::Run()
Write-Host 'PASS actual GaitContactMath: 38 visual treads, 70 nosing boundaries, stance/swing, reach limits.'
