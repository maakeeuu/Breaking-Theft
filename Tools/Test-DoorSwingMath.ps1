$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$path=Join-Path $root 'Albuquerque/Assets/Game/DoorSwingMath.cs'
if(!(Test-Path -LiteralPath $path)){throw 'RED: shared body-contact swing solver is missing'}
$math=Get-Content -LiteralPath $path -Raw
$contract=@"
public static class DoorSwingContract {
 static void Check(bool yes,string id){if(!yes)throw new System.Exception(id);}
 static ABQ.DoorSwingMath Push(float rate,float seconds,float hz,float sign=1f){
  var d=new ABQ.DoorSwingMath();int n=(int)(seconds*hz);
  for(int i=0;i<n;i++) d.Step(sign*rate,1f,1f/hz,100f,100f);
  return d;
 }
 public static void Run(){
  var idle=new ABQ.DoorSwingMath();for(int i=0;i<60;i++)idle.Step(0,0,1f/60,100,100);
  Check(idle.Angle==0 && idle.Speed==0,"no spontaneous motion at rest");
  var slow=Push(55,.2f,60);var fast=Push(190,.2f,60);var back=Push(190,.2f,60,-1);
  Check(slow.Angle>2 && fast.Angle>slow.Angle*2 && fast.Angle<80,"impact-dependent motion, not fixed 90-degree open");
  Check(System.Math.Abs(fast.Angle+back.Angle)<.001f,"bidirectional symmetry");
  float peak=fast.Angle,prior=fast.Angle;bool returned=false;
  for(int i=0;i<240;i++){fast.Step(0,0,1f/120,100,100);peak=System.Math.Max(peak,fast.Angle);
   Check(fast.Angle>=0 && fast.Angle<=100,"damper does not bounce across latch");
   if(fast.Angle<prior-.001f)returned=true;
   if(returned)Check(fast.Angle<=prior+.001f,"monotone closing after momentum");
   prior=fast.Angle;
  }
  Check(peak>20 && peak<100 && fast.Angle==0 && fast.Speed==0,"inertia and quiet settled latch");
  var a=Push(150,.3f,30);var b=Push(150,.3f,120);
  Check(System.Math.Abs(a.Angle-b.Angle)<.02f,"frame-rate-independent opening");
  var limit=new ABQ.DoorSwingMath();for(int i=0;i<240;i++)limit.Step(300,1,1f/120,55,80);
  Check(limit.Angle==80 && limit.Speed==0,"physical end stop, no oscillation");
  limit.BlockAt(34f);Check(limit.Angle==34 && limit.Speed==0,"obstruction holds at last safe angle");
  for(int i=0;i<150;i++){float prev=limit.Angle;limit.Step(0,0,1f/60,55,80);Check(limit.Angle<=prev+.001f,"blocked return remains monotone");}
  Check(limit.Angle==0,"return resumes after obstacle clears");
  System.Console.WriteLine("DOOR SWING CONTRACT: PASS (idle, speed, direction, damping, dt, stop, obstruction)");
 }
}
"@
Add-Type -TypeDefinition ($math+[Environment]::NewLine+$contract)
[DoorSwingContract]::Run()
