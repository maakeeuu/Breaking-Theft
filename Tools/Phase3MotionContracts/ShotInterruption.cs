// Runs the actual production PoseBank2 on reconstructed stress-state inputs, outside Unity.
// Fixed native frames have exact dt, root velocity/yaw, and derived input. Live motor phase
// is not present in the observer file; sweep initial phase instead of asserting an exact replay.
using System;using System.IO;using System.Globalization;using System.Collections.Generic;
namespace ABQ{using UnityEngine;
 internal static class ShotInterruptionContract{
  struct Frame{public int actor,id;public float dt,vx,vz,yaw,x,z;public GroundGait gait;}
  static float G(string s)=>float.Parse(s,CultureInfo.InvariantCulture);
  static float Ease(float x){x=Mathf.Clamp01(x);return x*x*(3-2*x);}
  static List<Frame> Read(string path){
   var rows=new List<Frame>();foreach(string row in File.ReadAllLines(path)){if(row.StartsWith("actor"))continue;var s=row.Split(',');
    rows.Add(new Frame{actor=int.Parse(s[0]),id=int.Parse(s[1]),dt=G(s[2]),vx=G(s[3]),vz=G(s[4]),yaw=G(s[5]),gait=(GroundGait)Enum.Parse(typeof(GroundGait),s[6]),x=G(s[7]),z=G(s[8])});}
   return rows;
  }
  static int Family(StudyAction a){int k=(int)a;return k<3?0:k<=8?1:k>=14&&k<=17?(k%2==0?14:15):k+20;}
  public static void Main(string[] args){
   Resources.Directory=args[0];var records=Read(args[1]);bool expectFixed=args[2]=="fixed";
   int hitCount=0;float max=0,maxAny=0;var per=new Dictionary<int,List<float>>();
   foreach(int actor in new[]{0,1})for(int seed=0;seed<32;seed++){
    var p=new PoseBank2();float phase=seed/32f,turn=0,yaw=0,lastY=0,lastDes=0,lastSpeed=0;bool first=true;
    foreach(var f in records){
     if(actor!=f.actor)continue;
     float dt=Mathf.Clamp(f.dt,.00001f,.15f),sin=Mathf.Sin(f.yaw),cos=Mathf.Cos(f.yaw);
     float speed=(float)Math.Sqrt(f.vx*f.vx+f.vz*f.vz),actualYaw=f.yaw*57.29578f;
     Vector3 dir=speed>.055f?new Vector3((cos*f.vx-sin*f.vz)/speed,0,(sin*f.vx+cos*f.vz)/speed):Vector3.forward;
     float diff=first?0:Mathf.Repeat(actualYaw-yaw+180,360)-180;
     float ang=Mathf.Clamp(diff/dt,-360,360);yaw=actualYaw;turn+=(ang/360f-turn)*(1-Mathf.Exp(-dt*9f));
     float projected=Mathf.Clamp01(f.x*sin+f.z*cos);float desired=GroundLocomotion.Speed(f.gait,actor==1)*projected;
     var g=GaitSample.At(speed,actor==1);float pivot=Mathf.Clamp(ang/215f,-1,1)*(1-Ease(speed/.52f));
     g.StepLength*=1-.32f*Mathf.Abs(dir.x)-.16f*Mathf.Max(0,-dir.z);
     phase=Mathf.Repeat(phase+(speed+.92f*Mathf.Abs(pivot))*dt/(2*g.StepLength),1);
     float oldShot=p.ShotWeight;int oldFamily=Family(p.Selected);
     p.Tick(actor==1,phase,speed,desired,f.gait,dir,0,0,turn,-1,0,dt);
     float y=p.Body[0].y,change=Mathf.Abs(y-lastY);
     if(!first){maxAny=Mathf.Max(maxAny,change);if(oldShot>.15f&&p.ShotWeight<.06f&&oldFamily==Family(p.Selected)){
       hitCount++;max=Mathf.Max(max,change);
       if(!per.ContainsKey(f.id))per.Add(f.id,new List<float>());
       per[f.id].Add(change*1000);
     }}
     first=false;lastY=y;lastDes=desired;lastSpeed=speed;
    }
   }
   foreach(int f in new[]{12280,26900,26934}){
      if(per.TryGetValue(f,out var v)){v.Sort();Console.WriteLine("native event frame {0}, phases={1}, min/median/max mm {2:F2}/{3:F2}/{4:F2}",f,v.Count,v[0],v[v.Count/2],v[v.Count-1]);}
      else Console.WriteLine("frame {0}: reconstructed input threshold/flight did not resolve to a replacement in this phase sweep",f);
   }
   Console.WriteLine("same-family high-weight replacements={0}, max suspected splice hip delta={1:F2}mm, combined trace max={2:F2}mm",hitCount,max*1000,maxAny*1000);
   if(hitCount<32||expectFixed&&max>.018f||!expectFixed&&max<.034f){Console.WriteLine("FAIL");Environment.ExitCode=1;return;}
   Console.WriteLine("PASS "+args[2]+" witnessed "+(expectFixed?"continuous replacement":"old discontinuity"));
  }
 }
}
