# Phase III: exercise the same scalar geometry/continuity code used by the runtime.
# Native-player footage and measured skinned vertices are still required for visual acceptance.
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$math=Get-Content (Join-Path $root 'Albuquerque/Assets/Actor/GaitContactMath.cs') -Raw
$source=@"
public static class PhaseIIIContactContract {
    static void Check(bool yes,string id){if(!yes)throw new System.Exception(id);}
    static float Release(float rate){
        float at=.17750f,velocity=0;
        for(int i=0;i<(int)rate;i++){
            float old=at;at=ABQ.GaitContactMath.ReleaseReach(at,0,ref velocity,1f/rate);
            Check(at>=0 && at<=old,"monotone hard geometric bound");
            if(i==0)Check(old-at < (rate>=60?.013f:.040f),"no first-frame pop");
            if(i==(int)(rate*.5f)-1)Check(at<.0001f,"no persistent crouch");
        }
        return at;
    }
    public static void Run(){
        float prior=Release(30);foreach(float r in new float[]{60,120,240})Check(System.Math.Abs(Release(r)-prior)<.00001f,"render-rate independence");
        float v=-.7f;Check(ABQ.GaitContactMath.ReleaseReach(.01f,.041f,ref v,.01f)==.041f&&v==0,"real weight-bearing foot is never delayed");
        Check(ABQ.GaitContactMath.MatchingRiser(.163f,.168f),"real second successive rise");
        Check(!ABQ.GaitContactMath.MatchingRiser(0,.13f)&&!ABQ.GaitContactMath.MatchingRiser(-.13f,.13f),"level landing or other side of a doorstep is not a second riser");
        Check(!ABQ.GaitContactMath.MatchingRiser(.235f,.13f),"width alone cannot establish equal rises");
        Check(ABQ.GaitContactMath.LandingWeight(.22f,4.2f)==0,"early free clearance does not masquerade as support");
        Check(ABQ.GaitContactMath.LandingWeight(.5f,4.2f)>.35f && ABQ.GaitContactMath.LandingWeight(.5f,4.2f)<.60f,"verified receiving preview progressively begins during free swing");
        Check(ABQ.GaitContactMath.LateLandingWeight(.5f,4.2f)==0,"without verified receiving plane no early preview is authorized");
        Check(ABQ.GaitContactMath.ReceivingLiveBlend(.64f)==0 && ABQ.GaitContactMath.ReceivingLiveBlend(.96f)==1,"actual receiving sole converges before heel strike");
        Check(ABQ.GaitContactMath.QuietRecoveryLift(0)==0&&ABQ.GaitContactMath.QuietRecoveryLift(1)==0,"recovery starts and lands exactly");
        float u0=.023f/.28f,u1=(.023f+.011f)/.28f;
        Check(ABQ.GaitContactMath.QuietRecoveryLift(u1)-ABQ.GaitContactMath.QuietRecoveryLift(u0)<.009f,"observed 11ms quiet recovery cannot lift 49mm");
        Check(ABQ.GaitContactMath.QuietRecoveryTravel(.20f)==0&&ABQ.GaitContactMath.QuietRecoveryTravel(.85f)==1,"unload before free translation");
        Check(ABQ.GaitContactMath.QuietRecoveryOrigin(0)==1&&ABQ.GaitContactMath.QuietRecoveryOrigin(.60f)==0,"continuous previous ankle origin height release");
        Check(ABQ.GaitContactMath.TakeoffCarry(0)==1&&ABQ.GaitContactMath.TakeoffCarry(.14f)==0,"only initial takeoff visual residual");
        Check(.0593f*(1-ABQ.GaitContactMath.TakeoffCarry(.0047f))<.001f,"real 4.7ms launch cannot drop previous 59mm pose correction instantly");
        Check(ABQ.GaitContactMath.InterruptedFlatLandingWeight(.20f)==0&&ABQ.GaitContactMath.InterruptedFlatLandingWeight(.95f)==1,"interrupted free receiving guide grows before actual dual contact");
        Check(ABQ.GaitContactMath.CloseIdleSole(.009f,.026f),"R09 actual resting sole qualifies for local recapture");
        Check(!ABQ.GaitContactMath.CloseIdleSole(.09f,.026f)&&!ABQ.GaitContactMath.CloseIdleSole(.009f,.09f),"a far or raised shoe must perform a genuine step");
        Check(ABQ.GaitContactMath.QuietPlantPending(.009f,0,0)&&!ABQ.GaitContactMath.QuietPlantPending(.003f,0,0),"finish the tiny real descent before locking the near resting sole");
        float a=.401992f,b=.4078077f;
        float oldFlex=ABQ.GaitContactMath.FlexAtReach(a,b,.79626626f);
        float newFlex=ABQ.GaitContactMath.FlexAtReach(a,b,.8083013f);
        Check(System.Math.Abs(oldFlex-20.98f)<.12f&&System.Math.Abs(newFlex-6.98f)<.12f,"R11 actual f21222/21223 hinge geometry");
        foreach(float interval in new float[]{.00403f,.011f,.0167f,.0333f}){
            float next=ABQ.GaitContactMath.ReceivingExtensionFloor(oldFlex,newFlex,.0112f,interval,.05f);
            Check(next>newFlex&&next<oldFlex,"free near-extension receiving arc cannot lose 14 degrees at once");
            float feasible=ABQ.GaitContactMath.ReachAtFlex(a,b,next);
            Check(feasible>.79626626f&&feasible<.8083013f,"short real geometric advance inside exact native limb lengths");
            Check(System.Math.Abs(ABQ.GaitContactMath.FlexAtReach(a,b,feasible)-next)<.025f,"geometric inverse, not a joint rotation override");
        }
        Check(ABQ.GaitContactMath.ReceivingExtensionFloor(oldFlex,newFlex,.0008f,.004f,.05f)==0,"already physically seated sole must lock immediately");
        Check(ABQ.GaitContactMath.ReceivingExtensionFloor(oldFlex,newFlex,.0112f,.004f,1.39f)==0,"ordinary walking swing unchanged");
        Check(ABQ.GaitContactMath.PhysicalPlantPending(.155f,.008f,.155f,.0055f,.0f,0,0),"R10 stationary reversal cannot lock a shoe still 155mm high");
        Check(ABQ.GaitContactMath.PhysicalPlantPending(.049f,.002f,.044f,.0071f,1.39f,1,1),"R10 lower floor exit cannot harden premature contact");
        Check(!ABQ.GaitContactMath.PhysicalPlantPending(.003f,.006f,.002f,.0055f,1.39f,.50f,1.5f),"actual nearly seated sole stays hard without artificial dwell");
        foreach(float dt in new float[]{.004f,.011f,.025f,.040f,.066f}){
            Check(ABQ.GaitContactMath.PhysicalPlantPending(.155f,.008f,.155f,dt,.7f,30,30),"155mm reversal cannot exploit frame interval or stale velocity");
            Check(!ABQ.GaitContactMath.PhysicalPlantPending(.002f,.004f,.002f,dt,1.39f,0,0),"genuine seated foot is always ready");
        }
        Check(ABQ.GaitContactMath.PhysicalPlantPending(.049f,.002f,.044f,.011f,1.39f,1,1)&&
            !ABQ.GaitContactMath.PhysicalPlantPending(.049f,.002f,.044f,.066f,1.39f,1,1),"time-domain approach permits real long-frame movement rather than fixed geometric threshold");
        Check(ABQ.GaitContactMath.FreeDescentSpeed(5.8f)>3f&&ABQ.GaitContactMath.FreeDescentSpeed(.7f)==1.35f,"running swing lowers faster, ordinary stair approach unchanged");
        Check(ABQ.GaitContactMath.PhysicalReceivingWeight(.20f)==0&&ABQ.GaitContactMath.PhysicalReceivingWeight(.90f)==1,"anticipation only during approaching real receiving swing");
        Check(ABQ.GaitContactMath.ReleaseArc(0)==1&&ABQ.GaitContactMath.ReleaseArc(1)==0,"large interrupted trailing residual begins at real release point");
        Check(.3f*(1-ABQ.GaitContactMath.ReleaseArc(.01f/.18f))<.004f,"large trailing release does not launch a new swing by 46mm on first 10ms");
        Check(ABQ.GaitContactMath.AwaitingPhysicalPlant(.065f,.012f,.064f,false),"observed high receiving sole cannot instantaneously become a rigid plant");
        Check(!ABQ.GaitContactMath.AwaitingPhysicalPlant(.008f,.009f,0,true),"real touching shoe can accept support without an artificial dwell");
        float previewRate=0,preview=ABQ.GaitContactMath.BoundedPreview(.060f,.267f,ref previewRate,.0306f,true);
        Check(preview>.060f&&preview<.074f,"phantom next support does not instantly impose R04 .267m");
        Check(ABQ.GaitContactMath.StairLandingWeight(.12f)==0 && ABQ.GaitContactMath.StairLandingWeight(.82f)==1,"verified lower tread accepted through entire real swing");
        Check(ABQ.GaitContactMath.UnevenLandingWeight(.95f,0)==0 && ABQ.GaitContactMath.UnevenLandingWeight(.95f,1.39f)==1,"ordinary slope lowering needs actual moving gait");
        Check(ABQ.GaitContactMath.UnevenContactBridge(.0071f,.0109f,.021f,2.9f),"observed transient ramp edge accepts independent contact witness");
        Check(!ABQ.GaitContactMath.UnevenContactBridge(.081f,.01f,.021f,2.9f)&& !ABQ.GaitContactMath.UnevenContactBridge(.01f,-.05f,.021f,2.9f),"no visual bridge across jump or unsupported fall");
        Check(ABQ.GaitContactMath.LandingWeight(.90f,4.2f)>.96f,"full forthcoming reach acquired before heel strike");
        Check(ABQ.GaitContactMath.LandingWeight(.99f,1.39f)==0,"ordinary walking retains its verified contact law");
        Check(ABQ.GaitContactMath.SwingSurfaceWeight(0,2,false,1)==1&&ABQ.GaitContactMath.SwingSurfaceWeight(1,2,false,1)==1,"touchdown and release endpoints");
        Check(ABQ.GaitContactMath.SwingSurfaceWeight(.50f,2,false,1)<.70f,"free shoe follows authored recovery");
        Check(ABQ.GaitContactMath.SwingSurfaceWeight(.50f,2,true,1)>ABQ.GaitContactMath.SwingSurfaceWeight(.50f,2,false,1),"tread swing clearance protected");
        Check(ABQ.GaitContactMath.PlacementRadius(.81f,.795f,1)>.24f && ABQ.GaitContactMath.PlacementRadius(.81f,.795f,1)<.32f,"reachable ordinary step is not a forward stretch");
        Check(ABQ.GaitContactMath.PlacementRadius(.81f,.795f,4.7f)>ABQ.GaitContactMath.PlacementRadius(.81f,.795f,1),"running has a distinct yielding envelope");
    }
}
"@
Add-Type -TypeDefinition ($math+[Environment]::NewLine+$source)
[PhaseIIIContactContract]::Run()
$h=(Get-Content (Join-Path $root 'Albuquerque/Assets/Art/House.json') -Raw | ConvertFrom-Json).blocks
$sill=$h | Where-Object name -eq 'Overhead Patio step'
if([Math]::Abs($sill.d-.208)-gt .001 -or [Math]::Abs($sill.h-.13)-gt .001){throw 'patio sill original geometry changed'}
Write-Host 'PASS Phase III geometric support, reach release, swing IK and physical patio-sill contract.'
