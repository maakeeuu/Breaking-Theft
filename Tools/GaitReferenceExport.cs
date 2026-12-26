// Export the same GaitSample used in the Windows player; Blender reads this table.
using System;
using System.Globalization;
using System.IO;
using ABQ;
class GaitReferenceExport
{
    static void Main(string[] args)
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        using(var file=new StreamWriter(args[0])){
            file.WriteLine("clip,frame,speed,phase,length,duty,leftTravel,rightTravel,leftLift,rightLift,run,sprint,weight,dirX,dirZ,pivot,rootZ");
            foreach(string clip in new[]{"Walk","Quiet","Brisk","Jog","Run","Sprint","Back","Strafe","PivotLeft90","PivotRight180","StartRun","Brake"})
            {
                bool start=clip=="StartRun",stop=clip=="Brake",pivot=clip.StartsWith("Pivot");
                float z=stop?4.22f:0,x=0,phase=.25f,w=1,root=0;
                float speed=clip=="Jog"?2.86f:clip=="Run"||start||stop?4.22f:clip=="Sprint"?5.76f:clip=="Quiet"?.76f:clip=="Brisk"?1.98f:clip=="Back"||clip=="Strafe"?.88f:pivot?0:1.39f;
                float dx=clip=="Strafe"?1:0,dz=clip=="Back"?-1:dx==1?0:1;
                float pivotSide=pivot?(clip=="PivotLeft90"?-1:1):0;
                var m=new GroundLocomotion();
                var init=GaitSample.At(speed,false);
                float rate=60, sec=Math.Max(1f, 4*init.StepLength/Math.Max(.9f,speed));
                int end=start||stop?78:pivot?(clip=="PivotLeft90"?40:74):(int)Math.Ceiling(sec*rate);
                if(!start&&!stop)phase=0;
                for(int f=0;f<=end;f++)
                {
                    if(start||stop){m.Advance(ref x,ref z,0,stop?0:speed,1,1/rate);}
                    float v=start||stop?Math.Abs(z):speed;
                    var g=GaitSample.At(v,false);
                    g.StepLength*=1-.32f*Math.Abs(dx)-.16f*Math.Max(0,-dz);
                    if(clip=="Quiet")g.StepLength*=.77f;
                    float ps=v+.92f*Math.Abs(pivotSide);
                    if(f>0){phase+=(start||stop||pivot)?ps/rate/(2*g.StepLength):2f/end;phase-=(float)Math.Floor(phase);}
                    float q=phase+.5f;q-=(float)Math.Floor(q);
                    float goal=Math.Min(1,ps/(clip=="Quiet"?.78f:1.18f));
                    w+=(goal-w)*(1-(float)Math.Exp(-(goal>w?19:13)/rate));
                    file.WriteLine(string.Join(",",new object[]{clip,f,v,phase,g.StepLength,g.GroundedFraction,g.Travel(phase),g.Travel(q),g.Clearance*g.Lift(phase),g.Clearance*g.Lift(q),g.Run,g.Sprint,w,dx,dz,pivotSide,root}));
                    root+=v/rate;
                }
            }
        }
    }
}
