using System;
namespace UnityEngine {
internal static class Mathf{
 public static int RoundToInt(float x)=>(int)MathF.Round(x); public const float Deg2Rad=MathF.PI/180, Rad2Deg=180/MathF.PI;
 public static float Clamp(float x,float a,float b)=>Math.Clamp(x,a,b);
 public static float Clamp01(float x)=>Clamp(x,0,1);
 public static float Abs(float x)=>MathF.Abs(x);public static float Sign(float x)=>x>=0?1:-1;
 public static float Sin(float x)=>MathF.Sin(x);public static float Tan(float x)=>MathF.Tan(x);public static float Sqrt(float x)=>MathF.Sqrt(x);
 public static float Exp(float x)=>MathF.Exp(x);public static float Atan2(float a,float b)=>MathF.Atan2(a,b);
 public static float Min(float a,float b)=>MathF.Min(a,b);public static float Max(float a,float b)=>MathF.Max(a,b);
 public static float MoveTowards(float a,float b,float c)=>MathF.Abs(b-a)<=c?b:a+MathF.Sign(b-a)*c;
 public static float InverseLerp(float a,float b,float x)=>a==b?0:Clamp01((x-a)/(b-a));
 public static float Lerp(float a,float b,float t)=>a+(b-a)*Clamp01(t);
 public static float SmoothStep(float a,float b,float t){t=Clamp01(t);return a+(b-a)*t*t*(3-2*t);}
}
internal static class Debug {public static void Log(object value)=>Console.WriteLine(value);} internal struct Vector3 {public float x,y,z; public Vector3(float x,float y,float z){this.x=x;this.y=y;this.z=z;}public static Vector3 zero=>default; public float magnitude=>MathF.Sqrt(x*x+y*y+z*z);}
}
