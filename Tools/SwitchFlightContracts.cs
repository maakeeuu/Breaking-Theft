using System;
using ABQ;
internal static class SwitchFlightContracts
{
    static void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS "+name);}
    static void Main()
    {
        foreach(float d in new[]{0f,9f,48f,250f,600f,11304f,33000f})
        {
            var route=new SwitchFlightTiming(d);float prev=-1;
            for(int i=0;i<=1000;i++)
            {
                var f=route.Sample(i*.001f);if(f.Along<prev-.001f||f.Along<0||f.Along>1.00001f||f.Lift<0||f.Lift>1.00001f)throw new Exception("non-monotone/out of bounds");
                prev=f.Along;
            }
            var start=route.Sample(0);var end=route.Sample(1);var left=route.Sample(.49999f);var right=route.Sample(.50001f);
            Check(start.Along==0 && start.Lift==0 && end.Along==1 && end.Lift==0,"camera endpoints "+d);
            Check(route.Duration>=1.55 && route.Duration<=4.2 && left.Lift>.98f && right.Lift>.98f,"apex and time budget "+d);
            Check(d>600? (left.Along*d<205 && (1-right.Along)*d<205 && left.Veil>.85 && right.Veil>.85): Math.Abs(left.Along-right.Along)<.002,"matched travel or continuous short path "+d);
        }
        var distant=new SwitchFlightTiming(11304);
        Check(distant.Altitude>=60 && distant.Altitude<=85 && distant.Sample(.32f).Along*11304<30 &&
            (1-distant.Sample(.64f).Along)*11304<34,"distant real landmark shoulders remain readable");
        Check(distant.Sample(.5f).Veil==1 && distant.Sample(.41f).Veil>.15f && distant.Sample(.7f).Veil==0,
            "moving dust enters before and clears after the concealed long cut");
        Check(SwitchFlightTiming.AerialTone(.10f,true)==0 && SwitchFlightTiming.AerialTone(.20f,true)>.90f &&
            SwitchFlightTiming.AerialTone(.20f,false)>.90f && SwitchFlightTiming.AerialTone(0,false)==0,
            "exterior grade reaches visible roofs but never alters indoor endpoint");
        Check(SwitchFlightTiming.AerialExposure(1)<-.8f && SwitchFlightTiming.AerialExposure(0)>1.3f &&
            Math.Abs(SwitchFlightTiming.AerialExposure(.5f))<.7f,"day/night aerial exposure has correct sign and bounds");
        Check(new SwitchFlightTiming(1).Duration<new SwitchFlightTiming(11000).Duration,"local transfers shorter");
        Check(SwitchFlightTiming.RoofCover(.125f,true,true)>.999f && SwitchFlightTiming.RoofCover(.875f,true,true)>.999f && SwitchFlightTiming.RoofCover(.125f,false,false)==0,"roof cuts covered only indoors");
    }
}
