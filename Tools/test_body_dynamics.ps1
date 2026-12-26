$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$math=[IO.File]::ReadAllText((Join-Path $root 'Albuquerque/Assets/Game/BodyImpactMath.cs'))
$checks=@"
public static class VexBodyChecks {
    public static void Check(bool value,string label) { if(!value)throw new System.Exception(label); }
    public static void Run() {
        Check(ABQ.BodyImpactMath.Closing(-5f)==0f,"separating contact delivered an impact");
        Check(ABQ.BodyImpactMath.Transfer(5f, 0.1f, 74f)<0.02f,"loose light props must not flatten adults");
        Check(ABQ.BodyImpactMath.Transfer(5f, 0f, 74f)==5f,"immovable wall uses closing speed");
        Check(ABQ.BodyImpactMath.Grade(0.25f,0f,true)==0,"brush should leave gait alone");
        Check(ABQ.BodyImpactMath.Grade(1.3f,.03f,true)==1,"walking brush stays local");
        Check(ABQ.BodyImpactMath.Grade(2.7f,.06f,true)==2,"moderate impact selects local simulated arm");
        Check(ABQ.BodyImpactMath.Grade(3.9f,.19f,true)==3,"catchable medium hit needs a step");
        Check(ABQ.BodyImpactMath.Grade(5.3f,.63f,false)==4,"unrecoverable heavy hit must hand off root");
        Check(ABQ.BodyImpactMath.Grade(2f,.63f,false)<4,"brushing a corner cannot cause a full fall");
        Check(ABQ.BodyImpactMath.Grade(7.5f,.2f,true)==4,"violent hit exceeds catch-step reach");
        Check(ABQ.BodyImpactMath.CaptureOffset(1f,1f)>ABQ.BodyImpactMath.CaptureOffset(.25f,1f),"capture scales with momentum");
        Check(ABQ.BodyImpactMath.SupportOutside(0f,-.35f,0f,-.40f,0f,.20f,true,true,.105f)==0f,"double loaded stance bridges two real soles");
        Check(ABQ.BodyImpactMath.SupportOutside(0f,-.35f,0f,-.40f,0f,.20f,false,true,.105f)>.40f,"swinging rear foot cannot make the actor falsely balanced");
        Check(float.IsPositiveInfinity(ABQ.BodyImpactMath.SupportOutside(0f,0f,0f,0f,0f,0f,false,false,.105f)),"no grounded sole means no measured support");
        Check(ABQ.BodyImpactMath.Torque(2f,.01f,12f)==.02f,"torque scales by segment inertia");
        Check(ABQ.BodyImpactMath.Torque(400f,1f,12f)==12f,"torque cannot exceed the absolute limit");
    }
}
"@
Add-Type -TypeDefinition ($math+[Environment]::NewLine+$checks)
[VexBodyChecks]::Run()
Write-Output '16 body-impact law checks PASS'
