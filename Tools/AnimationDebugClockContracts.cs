using System;
using ABQ;
internal static class AnimationDebugClockContracts
{
    static int checks;
    static void Check(bool test,string name){if(!test)throw new Exception(name);checks++;}
    static void Near(float actual,float expected,string name){Check(Math.Abs(actual-expected)<.00001f,name);}
    public static void Main()
    {
        var c=new AnimationDebugClock();
        Near(c.Tick(1,1f,false,false,false,false,false,false),1,"closed unchanged");
        Check(!c.Visible,"closed starts invisible");
        Near(c.Tick(2,1f,false,false,true,false,false,false),1,"F7 opens without clock mutation");
        Check(c.Visible,"F7 opens");
        Near(c.Tick(3,1f,false,false,false,true,false,false),.25f,"slow");
        Near(c.Tick(4,.25f,false,false,false,false,true,false),0,"freeze");
        Near(c.Tick(5,0f,false,false,false,false,false,true),1,"frame step restores one frame");
        Near(c.Tick(6,1f,false,false,false,false,false,false),0,"frame step re-freezes next frame");
        Near(c.Tick(7,0f,false,false,true,false,false,false),1,"close restores original scale");
        Check(!c.Visible,"closed after F7");
        Near(c.Tick(8,0f,true,true,true,false,false,false),0,"paused cannot open");
        Check(!c.Visible,"F6/pause guard");
        c.Tick(9,1f,false,false,true,false,false,false);
        c.Tick(10,1f,false,false,false,false,true,false);
        Near(c.Tick(11,0f,true,true,false,false,false,false),0,"pause never unpaused by debug");
        Check(!c.Visible,"closed on pause");
        c.Tick(12,1f,false,false,true,false,false,false);
        c.Tick(13,1f,false,false,false,true,false,false);
        Near(c.Tick(14,.15f,true,false,false,false,false,false),.15f,"external selector scale preserved");
        Check(!c.Visible,"external owner closes panel");
        c.Tick(15,1f,false,false,true,false,false,false);
        c.Tick(16,1f,false,false,false,false,true,false);
        Near(c.Tick(17,0f,true,false,false,false,false,false),1,"selector without own timescale restores");
        Check(!c.Visible,"selector closed");
        Console.WriteLine("AnimationDebugClock PASS "+checks);
    }
}
