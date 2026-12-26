// Compile this harness alongside the production scalar model. No Unity stubs.
using System;
using ABQ;
class LocomotionContracts {
 static void Check(bool ok,string s) {if(!ok) throw new Exception(s);}
 static void Main(){
  var m=new GroundLocomotion(); float x=0,z=0;
  m.Advance(ref x,ref z,0,1.39f,1,1f/60);
  Check(z>0 && z<.06f,"first frame acceleration discontinuity");
  for(int i=1;i<120;i++)m.Advance(ref x,ref z,0,1.39f,1,1f/60);
  Check(Math.Abs(z-1.39f)<.002f,"normal route speed");
  for(int i=0;i<120;i++)m.Advance(ref x,ref z,0,5.75f,1,1f/60);
  Check(z>5.7f,"sprint must reach requested speed");
  float d=0; for(int i=0;i<100;i++){m.Advance(ref x,ref z,0,-1.39f,1,1f/60);d+=Math.Max(0,z)/60;}
  Check(d>.8f && d<3.8f && z< -1.35f,"reversal must brake before reversing");
  for(int i=0;i<120;i++)m.Advance(ref x,ref z,0,0,1,1f/60);
  Check(x==0 && z==0,"released input must settle completely");
  var walk=GaitSample.At(1.39f,false); var run=GaitSample.At(4.0f,false); var sprint=GaitSample.At(6.0f,true);
  Check(walk.GroundedFraction>.5f && run.GroundedFraction<.5f && sprint.GroundedFraction<run.GroundedFraction,"double support to aerial phase");
  foreach(var g in new[]{walk,run,sprint}){
   float p=.12f,delta=.003f;
   Check(Math.Abs((g.Travel(p+delta)-g.Travel(p))/delta+2*g.StepLength)<.001f,"support foot velocity must cancel root velocity");
   Check(Math.Abs(g.Travel(.99999f)-g.Travel(0))<.0002f,"cycle seam");
   Check(g.Lift(.1f)==0 && g.Lift(g.GroundedFraction*.5f+.5f)>.99f,"lift only on swing");
  }
  Check(sprint.Clearance>2*walk.Clearance && run.StepLength>walk.StepLength,"run cannot be time-scaled walk");
  float longest=0;
  for(int i=0;i<1000;i++)longest=Math.Max(longest,Math.Abs(sprint.Travel(i*.001f)));
  Check(longest/sprint.StepLength<sprint.GroundedFraction+.060f,"running swing cannot overextend the leg far beyond stance");
  Check(sprint.SwingReachLift(.1f,.88f,.1f,.1f,.57f,.81f)==0,"never raise a loaded foot to meet an artificial hip height");
  Check(sprint.SwingReachLift(.925f,.88f,.1f,.1f,.57f,.81f)>.075f,"swing knee must flex for longer sprint travel");
  var stair=GaitSample.Stair(.28f,.17f,1f,false);
  Check(Math.Abs(stair.StepLength-.28f)<.001f&&stair.GroundedFraction>.6f&&stair.Run==0,"normal stair steps match one actual tread");
  Check(GroundLocomotion.StairSpeed(.28f,.17f,1,false)<.6f,"normal stairs slow, not running on a ramp");
  Check(GroundLocomotion.StairSpeed(.28f,.19f,1,true)>GroundLocomotion.StairSpeed(.28f,.19f,1,false),"run stair cadence higher");
  Console.WriteLine("PASS: jerk, gait transitions, swing reach, stance cancellation, stair-depth stride and cadence.");
 }
}
