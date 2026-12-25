// Standalone contract for the production PoseBank2 source, compiled outside Assets.
// Small stand-ins below cover only value math and Resources.Load, not Unity, GameObject, IK or physics.
using System;using System.IO;using System.Diagnostics;
namespace UnityEngine {
 public struct Vector3 {
  public float x,y,z;public Vector3(float X,float Y,float Z){x=X;y=Y;z=Z;}
  public float sqrMagnitude {get{return x*x+y*y+z*z;}} public float magnitude{get{return (float)Math.Sqrt(sqrMagnitude);}}
  public static Vector3 zero{get{return new Vector3();}}public static Vector3 forward{get{return new Vector3(0,0,1);}}
  public static Vector3 operator+(Vector3 a,Vector3 b){return new Vector3(a.x+b.x,a.y+b.y,a.z+b.z);}
  public static Vector3 operator-(Vector3 a,Vector3 b){return new Vector3(a.x-b.x,a.y-b.y,a.z-b.z);}
  public static Vector3 operator*(Vector3 a,float t){return new Vector3(a.x*t,a.y*t,a.z*t);}public static Vector3 operator*(float t,Vector3 a){return a*t;}
  public static Vector3 operator/(Vector3 a,float t){return a*(1/t);}
  public static Vector3 ClampMagnitude(Vector3 a,float max){float n=a.magnitude;return n>max?a*(max/n):a;}
  public static Vector3 LerpUnclamped(Vector3 a,Vector3 b,float t){return a+(b-a)*t;}
 }
 public static class Mathf{
  public static float Clamp(float x,float a,float b){return Math.Max(a,Math.Min(x,b));}public static float Clamp01(float x){return Clamp(x,0,1);}
  public static float Exp(float x){return (float)Math.Exp(x);}public static float Cos(float x){return (float)Math.Cos(x);}public static float Sin(float x){return (float)Math.Sin(x);}
  public static float Abs(float x){return Math.Abs(x);}public static float Repeat(float x,float m){return x-m*(float)Math.Floor(x/m);}
  public static float Lerp(float a,float b,float t){return a+(b-a)*Clamp01(t);}public static float InverseLerp(float a,float b,float x){return Clamp01((x-a)/(b-a));}
  public static int Min(int a,int b){return Math.Min(a,b);}public static float Min(float a,float b){return Math.Min(a,b);}public static float Max(float a,float b){return Math.Max(a,b);}
 }
 public class TextAsset{public byte[] bytes;public static bool operator!(TextAsset a){return a==null;}}
 public static class Resources{public static string Directory;public static T Load<T>(string s) where T:class{return new TextAsset{bytes=File.ReadAllBytes(Path.Combine(Directory,s+".bytes"))} as T;}}
 public static class Debug{public static void LogError(string s){throw new Exception(s);}}
}
namespace ABQ{using UnityEngine;
 public static class BankClockContract {
  static void Require(bool good,string s){if(!good)throw new Exception(s);}
  static void Run(bool j,int hz){
   var p=new PoseBank2();float dt=1f/hz,phase=.25f,v=0,t=0,maxDelta=0,maxHip=0;var prior=new Vector3[14];int c=0,steps=0;float resid=0;
   for(int f=0;f<hz*23;f++){
    t=f*dt;
    float want=t<2?0:t<4?1.39f:t<5?2.01f:t<7?3.16f:t<8.75?4.22f:t<10.5?5.8f:t<12?0:t<14?1.39f:t<16?1.1f:t<18?0:t<21?2.9f:0;
    float max=(want<v?9f:6f)*dt;v+=Mathf.Clamp(want-v,-max,max);
    phase=Mathf.Repeat(phase+v*dt/(2*GaitSample.At(v,j).StepLength),1);
    float stair=t>13&&t<15.5f?-1:0,turn=t>16.5f&&t<17.3f?.88f:0;
    float air=t>=19&&t<19.63?(t-19)/.63f:-1,land=t>=19.63&&t<19.93?.73f:0;Vector3 dir=t>14.45f&&t<15.1f?new Vector3(.9f,0,.2f):Vector3.forward;
    GroundGait gait=want>4.7?GroundGait.Sprint:want>2.5?GroundGait.Run:GroundGait.Walk;
    Require(p.Tick(j,phase,v,want,gait,dir,stair,0,turn,air,land,dt),"missing source");
    for(int k=0;k<14;k++){var x=p.Body[k];Require(!float.IsNaN(x.x+x.y+x.z)&&!float.IsInfinity(x.x+x.y+x.z),"nonfinite");
     if(f>0){float d=(x-prior[k]).magnitude;if(k>0&&k<12){maxDelta=Math.Max(maxDelta,d);Require(d<65f,"unbounded segment switch");}if(k==0){maxHip=Math.Max(maxHip,d);Require(d<.085f,"source hip discontinuity");}}
     prior[k]=x;
    }
    resid=Math.Max(resid,p.ResidualDegrees);if(p.ShotWeight>0.01f)c++;steps++;
   }
   Require(p.TransitionCount>=9&&c>0,"handoffs missing");
   Console.WriteLine("{0} rate={1} production bank ticks={2} handoffs={3} shotFrames={4} worst_deg_per_tick={5:F3} max_source_hip_tick_m={6:F4} maxResidual={7:F3}",j?"Jesse":"Walter",hz,steps,p.TransitionCount,c,maxDelta,maxHip,resid);
   p.Reset();Require(!p.Active,"reset");
  }
  public static void Main(string[] args){Resources.Directory=args[0];foreach(bool j in new[]{false,true})foreach(int hz in new[]{30,60,120})Run(j,hz);}
 }
}
