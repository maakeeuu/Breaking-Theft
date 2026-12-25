param([switch]$PreviewImplicitDamping)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$law=[IO.File]::ReadAllText((Join-Path $root 'Albuquerque/Assets/Game/BodyImpactMath.cs'))
$checks=@"
public static class PhaseThreePDSweep {
 static void Check(bool v,string m){if(!v)throw new System.Exception(m);}
 public static string Run(bool preview){
    int failures=0;double atConfigured=0;int n=0;string worstCase="";double worstOvershoot=0,worstLateError=0,worstTorque=0,worstMomentum=0;
    foreach(float dt in new[]{.0083333f,.011111f,.0166667f,.020f,.0222222f,.033333f,.04f})
      foreach(float inertia in new[]{.012f,.056f,.22f,.65f})
      foreach(float parentRatio in new[]{.55f,1.3f,3.8f})
      foreach(float hz in new[]{2.45f,2.9f,3.8f})
      foreach(float sign in new[]{-1f,1f}){
        float j=inertia,k=j*parentRatio,m=ABQ.BodyImpactMath.AxisMass(1f/j,1f/k),omega=(float)(2*System.Math.PI)*hz;
        float a=0,b=0,va=0,vb=0,peak=0;const float angle=.55f,limit=14f;
        for(int i=0;i*dt<2f;i++){
           float error=angle*sign-(a-b),accel=(error*omega*omega-(va-vb)*(1.85f*omega+(preview?omega*omega*dt:0f)))*ABQ.BodyImpactMath.DriveScale(omega,dt);
           float force=System.Math.Sign(accel)*ABQ.BodyImpactMath.Torque(System.Math.Abs(accel),m,limit);
           Check(!float.IsNaN(force)&&System.Math.Abs(force)<=limit,"force outside bound");
           va+=force/j*dt;vb-=force/k*dt;a+=va*dt;b+=vb*dt;
           peak=System.Math.Max(peak,sign*(a-b));worstTorque=System.Math.Max(worstTorque,System.Math.Abs(force));
           worstMomentum=System.Math.Max(worstMomentum,System.Math.Abs(va*j+vb*k));
        }
        if(peak-angle>=.055f)failures++; if(dt==.02f)atConfigured=System.Math.Max(atConfigured,peak-angle);
        if(peak-angle>worstOvershoot)worstCase=string.Format(System.Globalization.CultureInfo.InvariantCulture,"dt={0} inertia={1} parentRatio={2} hz={3} sign={4}",dt,inertia,parentRatio,hz,sign);worstOvershoot=System.Math.Max(worstOvershoot,peak-angle);worstLateError=System.Math.Max(worstLateError,System.Math.Abs(a-b-angle*sign));n++;
      }
    System.Console.WriteLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,"Measured cases={0} max overshoot={1:F6}rad; late error={2:F7}rad; drift={3:E3}; worst={4}",n,worstOvershoot,worstLateError,worstMomentum,worstCase));
    System.Console.WriteLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,"Configured PhysX dt=0.020 worst overshoot={0:F6}rad; stress cases outside 10% target={1}",atConfigured,failures));
    Check(worstMomentum<.00005,"opposite internal torques did not preserve net angular momentum");
    Check(worstOvershoot<.055,"isolated axis exceeded target by more than ten percent");
    Check(worstLateError<.007,"isolated relative angle did not settle at 2 s");
    return string.Format(System.Globalization.CultureInfo.InvariantCulture,
        "PD single-axis sweep PASS: {0} combinations; max overshoot {1:F5}rad; max residual at 2s {2:F7}rad; max torque {3:F2}Nm; max angular momentum drift {4:E2}. NOT a PhysX solver benchmark.",
        n,worstOvershoot,worstLateError,worstTorque,worstMomentum);
 }
}
"@
Add-Type -TypeDefinition ($law+[Environment]::NewLine+$checks)
[PhaseThreePDSweep]::Run([bool]$PreviewImplicitDamping)
