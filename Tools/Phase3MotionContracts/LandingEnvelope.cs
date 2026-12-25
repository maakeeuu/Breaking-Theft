// Tests the production pure LandingVisualEnvelope with no Unity, physics or mock bone solver.
// This intentionally exercises only ordinary landings, not traversal or other actions.
using System;
namespace ABQ{
 internal static class LandingEnvelopeContract {
    static void Check(bool ok,string text){if(!ok)throw new InvalidOperationException(text);}
    const float rawDecay=4.6f,poseDepth=.132f,legacyPoseDepth=.165f,cameraDepth=.067f;
    static float Max(float a,float b)=>Math.Max(a,b);
    static void Test(float rawPeak,int hz){
        var landed=new LandingVisualEnvelope();float dt=1f/hz,raw=0,last=0,peak=0,first=0,maxMove=0,maxCamera=0,timeOfPeak=0;int samples=0;
        for(int i=0;i<hz/5;i++)Check(landed.Advance(0,true,dt)==0,"spurious air pose");
        for(int i=0;i<hz;i++){
            raw=i==0?rawPeak:Math.Max(0,raw-dt*rawDecay);float p=landed.Advance(raw,false,dt);
            Check(p>=0&&p<=.7401f&&!float.IsNaN(p),"unbounded landing");
            float change=Math.Abs(last-p);
            if(i==0){first=change*poseDepth;Check(first<.016f,"first contact pops");}
            maxMove=Max(maxMove,change*poseDepth);maxCamera=Max(maxCamera,change*cameraDepth);
            Check(change*legacyPoseDepth/dt<1.255f,"excessive visual pressure-lobe speed");
            if(p>peak){peak=p;timeOfPeak=(i+.5f)*dt;}
            samples++;last=p;
        }
        Check(peak>rawPeak*.70f&&peak<=rawPeak*.741f,"lost actual landing severity");
        Check(timeOfPeak>.075f&&timeOfPeak<.18f,"wrong loading time");
        Check(landed.Value==0,"does not recover to rest");
        Console.WriteLine("impact={0:F2}, {1}Hz, first_mm={2:F3}, peak={3:F4} @ {4:F3}s, max pelvis tick_mm={5:F3}, max camera tick_mm={6:F3}, samples={7}",rawPeak,hz,first*1000,peak,timeOfPeak,maxMove*1000,maxCamera*1000,samples);
    }
    static void Retrigger(int hz){
        float dt=1f/hz,prev=0,raw=.92f;var landed=new LandingVisualEnvelope();
        for(int t=0;t<hz;t++){
            bool airborne=t>=hz/10&&t<hz/5;
            if(t==hz/5)raw=.75f;else if(t>0)raw=Math.Max(0,raw-dt*rawDecay);
            float next=landed.Advance(raw,airborne,dt);
            Check(Math.Abs(next-prev)*poseDepth/dt<1.24f,"rapid re-landing discontinuity");
            Check(next>=0&&next<=.741f&&!float.IsNaN(next),"rapid re-landing unbounded");prev=next;
        }
        Check(landed.Value==0,"retrigger never settles");landed.Advance(1,false,dt);landed.Reset();Check(landed.Value==0,"teleport must clear visual layer");
    }
    public static void Main(){
        foreach(int hz in new[]{30,40,60,120,240}){Test(.26f,hz);Test(.92f,hz);Test(1f,hz);Retrigger(hz);}
        Console.WriteLine("PASS production landing envelope: soft/ordinary-hard/max impacts, 5 render rates, bounded camera and pelvis, quick re-landing, explicit context reset.");
    }
 }
}
