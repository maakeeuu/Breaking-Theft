$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$law=[IO.File]::ReadAllText((Join-Path $root 'Albuquerque/Assets/Game/BodyImpactMath.cs'))
$checks=@"
public static class PhaseTwoSupportChecks {
 static void Check(bool v,string m){if(!v)throw new System.Exception(m);}
 static bool Near(float a,float b){return System.Math.Abs(a-b)<.0002f;}
 public static void Run(){
   var p=new ABQ.BodySupportPatch();
   Check(float.IsPositiveInfinity(p.Outside(0,0)),"no invented support in flight");
   p.AddSole(0,0,0,1,-.08f,.18f,.045f);
   Check(Near(p.Outside(0,.15f),0),"toe is loadable");
   Check(Near(p.Outside(.15f,0),.105f),"sideways footprint is narrower than its length");
   Check(Near(p.Outside(0,-.12f),.04f),"space behind heel is not support");
   p.AddSole(.30f,.30f,-1,0,-.08f,.18f,.045f);
   Check(Near(p.Outside(.15f,.15f),0),"double stance supports line between shoes");
   Check(p.Outside(-.10f,.30f)>.04f,"convex hull does not turn into a bounding rectangle");
   p.Clear();p.AddSole(0,0,0,1,-.08f,-.015f,.03f);
   Check(p.Outside(0,.10f)>.11f,"initial heel strike cannot support toe");
   p.Clear();p.AddSole(2240,3880,0,1,.10f,.185f,.037f);
   Check(Near(p.Outside(2240,3880.125f),0),"distant lot coordinates stable");
   Check(ABQ.BodyImpactMath.RecoilEnvelope(0,.12f)==0,"impact poses start continuously");
   Check(Near(ABQ.BodyImpactMath.RecoilEnvelope(.12f,.12f),1),"impact peaks at configured delay");
   Check(ABQ.BodyImpactMath.RecoilEnvelope(.75f,.12f)<.04f,"light contact settles without new impulse");
   Check(Near(ABQ.BodyImpactMath.AxisMass(2f,0f),.5f),"kinematic socket leaves limb inertia unchanged");
   Check(Near(ABQ.BodyImpactMath.AxisMass(2f,2f),.25f),"dynamic parents share relative angular acceleration");
   Check(ABQ.BodyImpactMath.DriveScale(22f,.04f)<ABQ.BodyImpactMath.DriveScale(22f,.01f),"long physics steps cannot overdrive a stiff limb");
   Check(ABQ.BodyImpactMath.DriveScale(22f,0f)==1f,"continuous limit has no spurious softness");
   p.Clear();p.AddSole(-.16f,.34f,0,1,-.08f,.18f,.04f);p.AddSole(.16f,.34f,0,1,-.08f,.18f,.04f);
   float unsupported=p.SignedDistance(0,0);p.AddSole(0,0,0,1,-.12f,.135f,.14f);
   Check(unsupported>.15f && p.SignedDistance(0,0)<0,"loaded seat extends support behind two grounded feet");
   Check(ABQ.BodyImpactMath.NeedsFollowStep(true,1,.20f,.52f,.76f),"real remaining instability can request second step");
   Check(!ABQ.BodyImpactMath.NeedsFollowStep(true,1,.02f,.52f,.76f),"settled COM does not trigger a mandatory second lurch");
   Check(!ABQ.BodyImpactMath.NeedsFollowStep(false,1,.20f,.52f,.76f),"no repeated indefinitely chained catches");
   Check(!ABQ.BodyImpactMath.NeedsFollowStep(true,0,.20f,.52f,.76f),"no invisible catch from flight");
   Check(!ABQ.BodyImpactMath.NeedsFollowStep(true,1,.20f,-.2f,.76f),"returning toward support should not push farther");
   Check(!ABQ.BodyImpactMath.NeedsFollowStep(true,1,.20f,.52f,-.2f),"do not catch in stale direction");
 }
}
"@
Add-Type -TypeDefinition ($law+[Environment]::NewLine+$checks)
[PhaseTwoSupportChecks]::Run()
Write-Output '22 phase-II support/reaction law checks PASS'
