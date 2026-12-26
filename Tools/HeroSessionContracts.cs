using System;
using ABQ;
using UnityEngine;

internal static class HeroSessionContracts
{
    static int checks;
    static void Check(bool state,string text){if(!state)throw new Exception(text);checks++;Console.WriteLine("PASS "+text);}
    static HeroCheckpoint Point(float x,float y,float z,float yaw,float pitch,bool below=false)=>
        new(new Vector3(x,y,z),new Quaternion(0,(float)Math.Sin(yaw*Math.PI/360),0,(float)Math.Cos(yaw*Math.PI/360)),yaw,pitch,1.52f,below);
    static bool Same(HeroCheckpoint a,HeroCheckpoint b)=>a.Position.x==b.Position.x&&a.Position.y==b.Position.y&&a.Position.z==b.Position.z&&
        a.Rotation.x==b.Rotation.x&&a.Rotation.y==b.Rotation.y&&a.Rotation.z==b.Rotation.z&&a.Rotation.w==b.Rotation.w&&
        a.Yaw==b.Yaw&&a.Pitch==b.Pitch&&a.Distance==b.Distance&&a.Below==b.Below;
    static int Main()
    {
        HeroCheckpoint wHome=Point(1,.016f,-2,-28,9), jHome=Point(-10619.6f,.32f,-3876.02f,180,9);
        HeroCheckpoint wWalk=Point(12,-1.364f,8,355,-6,true), jWalk=Point(-10625,-2,-3880,121,26);
        var wLater=Point(24,-.05f,-27,-62,48);
        HeroCheckpoint? Home(bool jesse)=>jesse?jHome:wHome;
        HeroCheckpoint? NoHome(bool jesse)=>null;
        bool Safe(HeroCheckpoint p)=>p.Position.y>-3;
        bool JesseBlocked(HeroCheckpoint p)=>!Same(p,jWalk);
        var session=new HeroSession();
        Check(session.TrySwitch(false,wWalk,Safe,Home,out var incoming)&&Same(incoming,jHome),"first Jesse entry uses Jesse home; outgoing Walter location saved");
        Check(session.TrySwitch(true,jWalk,Safe,Home,out incoming)&&Same(incoming,wWalk),"return Walter exact position, rotation, orbit, crawl state");
        Check(session.TrySwitch(false,wLater,Safe,Home,out incoming)&&Same(incoming,jWalk),"return Jesse independent basement position and view");
        Check(session.TrySwitch(true,jWalk,Safe,Home,out incoming)&&Same(incoming,wLater),"latest Walter checkpoint replaces only Walter");
        Check(session.TrySwitch(false,wLater,JesseBlocked,Home,out incoming)&&Same(incoming,jHome),"blocked Jesse saved position uses Jesse home");
        Check(!session.TrySwitch(true,Point(0,-100,0,0,0),Safe,Home,out incoming),"unsupported outgoing pose refuses switch");
        Check(!session.TrySwitch(false,wLater,JesseBlocked,NoHome,out incoming),"blocked destination and unavailable home refuse switch atomically");
        var before=Point(40,0,20,12,-5);
        Check(session.TrySwitch(false,before,Safe,Home,out incoming)&&Same(incoming,jWalk),"failed switch did not remove prior Jesse checkpoint");
        session.Remember(true,jHome);
        Check(session.TrySwitch(false,before,Safe,Home,out incoming)&&Same(incoming,jHome),"respawn supersedes pre-death checkpoint");
        var fresh=new HeroSession();
        Check(fresh.TrySwitch(true,jWalk,Safe,Home,out incoming)&&Same(incoming,wHome),"first Walter entry uses Walter home when never visited");
        Check(new HeroSession().TrySwitch(false,wLater,Safe,Home,out incoming)&&Same(incoming,jHome),"new session ignores all prior instance positions");
        Console.WriteLine($"{checks} hero session checks passed");return 0;
    }
}
