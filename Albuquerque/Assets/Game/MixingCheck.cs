#if UNITY_EDITOR
using System;
using UnityEngine;
using Stage = ABQ.MixingSession.Stage;
using Frame = ABQ.MixingSession.InputFrame;
using Cue = ABQ.MixingSession.Cue;

namespace ABQ
{
    public static class MixingCheck
    {
        static Action<MixingSession,string> Preview;
        const float Dt = 1f/60;
        enum Route { Mouse, Keys, Botched }

        static void Require(bool ok,string detail)
        {
            if(!ok)throw new Exception("ABQ mixing: "+detail);
        }

        static Frame Click(Vector2 point)=>new(){Pointer=point,Held=true,Press=true};

        static void Interrupt(MixingSession s)
        {
            var drag=Click(MixingSession.Centre);
            s.Step(Dt,drag);
            Require(!s.Gripped,"missed pickup");
            s.Step(Dt,default);
            s.Step(Dt,Click(MixingSession.Home(s.Bottle)));
            drag.Press=false;
            for(int i=0;i<165;i++)s.Step(Dt,drag);
            float partial=s.Amount,elapsed=s.Elapsed;
            Require(s.Gripped && s.Stream>0 && partial>0 && !s.Enough,"partial pour");
            s.Release();
            Require(!s.Gripped && s.Stream==0,"release");
            for(int i=0;i<60;i++)s.Step(0,drag);
            Require(s.Elapsed==elapsed && s.Amount==partial,"paused");
            for(int i=0;i<60;i++)s.Step(Dt,drag);
            Require(s.Amount==partial && s.Lift==0 && !s.Gripped,"held through resume");
            s.Step(Dt,default);
        }

        static void Coverage()
        {
            var weak=new FrozenSheet();
            var strong=new FrozenSheet();
            var p=strong.NextSpot;
            Require(!strong.Hit(Vector2.zero,1),"off tray");
            Require(weak.Hit(p,1,0) && strong.Hit(p,1,.78f) && strong.Coverage>weak.Coverage,"strength");
            Require(!strong.Hit(strong.NextSpot,1.1f) && !strong.Hit(p,2) && strong.Count==1,"repeat");
        }

        static int Play(Route route)
        {
            bool mouse=route==Route.Mouse,botched=route==Route.Botched;
            var s=new MixingSession(route==Route.Keys?2:1,17);
            int seals=0,repairs=0,ticks=0;
            void Shot(string name=null) { if(mouse)Preview?.Invoke(s,name??s.Phase.ToString()); }
            void Tick(Frame frame=default)
            {
                if(s.Step(Dt,frame)==Cue.Seal)seals++;
                Require(++ticks<60*360,"timeout");
            }
            void Adjust()
            {
                if(mouse)Tick(new Frame{Nudge=Mathf.Clamp(-s.Dial,-.018f,.018f)});
                else Tick(new Frame{Turn=Mathf.Abs(s.Dial)<.003f?0:s.Dial>0?-1:1});
            }

            for(int i=0;i<60;i++)Tick();
            Require(s.Phase==Stage.Inspect && s.Faults==0,"inspect idle");
            Shot();
            if(botched)
            {
                Tick(Click(MixingSession.Vessel((s.Clean+1)%3)));
                Require(s.Phase==Stage.Inspect && s.Faults==1,"wrong vessel");
                Tick();
            }
            var keyPress=new Frame{AssistPressed=true,Assist=true};
            if(mouse)Tick(Click(MixingSession.Vessel(s.Clean)));
            else
            {
                while(s.Pick!=s.Clean)Tick(new Frame{Edge=1});
                Tick(keyPress);
            }
            Require(s.Phase==Stage.Zero,"selection");
            Tick();
            int locks=0;
            while(s.Phase==Stage.Zero)
            {
                int pass=s.Pass;
                Adjust();
                if(pass!=s.Pass)
                {
                    if(++locks==1)Shot();
                }
            }
            Require(locks==3,"zero passes");
            foreach(Stage phase in new[]{Stage.Powder,Stage.Pour})
            {
                Require(s.Phase==phase && s.Amount==0,"missing "+phase);
                Tick();
                if(mouse && phase==Stage.Powder)Interrupt(s);
                Tick(mouse?Click(MixingSession.Home(s.Bottle)):keyPress);
                float stop=botched?1.22f:mouse?1f:1.04f;
                while(s.Phase==phase && s.Fill<stop)
                {
                    float before=s.Fill;
                    Tick(new Frame{Pointer=MixingSession.Centre,Held=mouse,Assist=!mouse});
                    if(before<.5f && s.Fill>=.5f)Shot();
                }
                while(s.Phase==phase)Tick();
            }

            Require(s.Phase==Stage.Stir,"stir");
            Tick();
            float a=Mathf.Atan2(s.Tip.y,s.Tip.x),speed=0;
            for(int i=0;s.Phase==Stage.Stir;i++)
            {
                float before=s.Blend;
                if(mouse)
                {
                    a+=s.Speed*s.Direction*Dt;
                    Tick(new Frame{Press=i==0,Held=true,
                        Pointer=MixingSession.Centre+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*150});
                }
                else
                {
                    int turn=botched || speed*s.Direction<s.Speed?s.Direction:0;
                    speed=Mathf.MoveTowards(speed,turn*9,Dt*(turn==0?6:8));
                    Tick(new Frame{Turn=turn});
                }
                if(before<.5f && s.Blend>=.5f)Shot();
            }
            Require(s.Phase==Stage.SwitchOn && s.Pass==3,"stir passes");
            Tick();
            Shot();
            var toggle=mouse?Click(MixingSession.Switch):keyPress;
            Tick(toggle);
            Require(s.Phase==Stage.Warm,"switch on");
            Tick();
            if(botched)
            {
                Tick(toggle);
                Require(s.Phase==Stage.Warm && s.Warning>0,"early switch");
            }
            while(!s.Bubbling)
            {
                if(!s.Repair){Tick();continue;}
                repairs++;
                Shot("Repair");
                while(s.Repair)Adjust();
            }
            Require(repairs==(s.Number%2==0?2:1),"repair count");
            Shot();
            if(route==Route.Keys)for(int i=0;i<90;i++)Tick();
            if(!botched)Tick(toggle);
            while(s.Phase==Stage.Warm)Tick();
            Require(s.Phase==Stage.Rest && !s.Scored,"switch off");
            for(int i=1;i<180;i++)
            {
                Tick();
                if(i==90)Shot();
            }
            Require(s.Phase==Stage.Rest && s.Quality==0,"early result");
            Tick();
            Require(s.Phase==Stage.Freeze,"three-second rest");
            for(int i=0;i<360;i++)Tick(toggle);
            Require(s.Phase==Stage.Freeze && s.Sheet.Count==0,"strike before freeze");
            Shot();
            while(s.Phase==Stage.Freeze)Tick();
            Require(s.Phase==Stage.Crack && s.Frozen==1,"frozen");
            Tick();
            Tick(Click(s.Sheet.NextSpot));
            Require(s.Charging,"charge");
            s.Release();
            Tick(new Frame{Pointer=s.Sheet.NextSpot});
            Require(!s.Charging && s.Force==0 && s.Sheet.Count==0,"cancel charge");
            int hold=mouse?43:botched?4:35;
            while(!s.Sheet.Complete)
            {
                var point=s.Sheet.NextSpot;
                int count=s.Sheet.Count;
                for(int i=0;i<hold;i++)
                    Tick(new Frame{Pointer=point,Held=mouse,Press=mouse && i==0,Assist=!mouse,AssistPressed=!mouse && i==0});
                if(count==0 || count==3)Shot(count==0?"HammerLeft":"HammerRight");
                Tick(new Frame{Pointer=point});
                Require(s.Sheet.Count==count+1,"release to strike");
                for(int i=1;i<=18;i++)
                {
                    Tick(new Frame{Pointer=point});
                    if(count==3 && i==4)Shot("CrackImpact");
                }
                if(count==3)Shot();
            }
            Require(s.Sheet.Coverage==1 && (!mouse || s.Sheet.Count==12),"sheet coverage");
            while(s.Phase==Stage.Crack)Tick();
            Require(s.Phase==Stage.Collect,"collect");
            Tick();
            Shot("Collect");
            for(int i=0;i<MixingSession.RequiredPickups;i++)
            {
                var pickup=s.CollectionTarget;
                Tick(new Frame{Pointer=pickup,Press=true,Held=true});
                Tick(new Frame{Pointer=pickup,Held=true});
                Tick(new Frame{Pointer=pickup});
            }
            Require(s.Picked==MixingSession.RequiredPickups,"picked crystals");
            while(s.Phase==Stage.Collect)Tick();
            Require(s.Phase==Stage.Assay,"assay");
            for(int i=0;i<180;i++)
            {
                Require(s.Quality==0,"premature assay");
                Tick();
                if(i==89)Shot();
            }
            Require(s.Phase==Stage.Wrap && !s.Scored && s.Quality>0,"wrap locked behind assay");
            Tick();
            for(int i=0;i<230;i++)
            {
                Tick(new Frame{Press=mouse && i==0,Held=mouse,Pointer=MixingSession.Centre,Assist=!mouse});
                if(i==126)Shot();
            }
            Require(s.Scored && seals==1 && s.Closure==1 && s.Step(Dt,keyPress)==Cue.None,"single seal");
            Shot();
            Debug.Log($"ABQ mixing {route} {s.Elapsed:F1}s hits={s.Sheet.Count} faults={s.Faults} quality={s.Quality}");
            return s.Quality;
        }

        public static void Render()
        {
            string path=Environment.GetEnvironmentVariable("ABQ_MIXING_SHOTS");
            if(!string.IsNullOrEmpty(path))System.IO.Directory.CreateDirectory(path);
            foreach(var name in new[]{"Click","Glass","Grain","Pour","Seal","Simmer","Stir","Cooler","StrikeA","StrikeB"})
                Require(Resources.Load<AudioClip>("NM/MixingAudio/"+name),name);
            var mat=new MixingTable();
            var rt=RenderTexture.GetTemporary(1920,1080,24);
            var image=new Texture2D(1920,1080,TextureFormat.RGB24,false);
            var previous=RenderTexture.active;
            try
            {
                Preview=(s,name)=>{
                    mat.Draw(rt,s);
                    RenderTexture.active=rt;
                    image.ReadPixels(new Rect(0,0,1920,1080),0,0);
                    RenderTexture.active=previous;
                    Color c=image.GetPixel(960,593);
                    Require(c.g>.018f && !(c.r>.98f && c.b>.98f && c.g<.12f),"bad pixels "+name);
                    if(!string.IsNullOrEmpty(path))
                        System.IO.File.WriteAllBytes(System.IO.Path.Combine(path,name+".jpg"),image.EncodeToJPG(94));
                };
                Run();
            }
            finally
            {
                Preview=null;
                RenderTexture.active=previous;
                RenderTexture.ReleaseTemporary(rt);
                UnityEngine.Object.DestroyImmediate(image);
                mat.Dispose();
            }
        }

        public static void Run()
        {
            Coverage();
            int perfect=Play(Route.Mouse),rough=Play(Route.Keys),minimum=Play(Route.Botched);
            Require(perfect==991,"smooth quality "+perfect);
            Require(rough>400 && rough<991,"keyboard quality "+rough);
            Require(minimum==400,"floor "+minimum);
            Debug.Log($"ABQ MIXING OK 60 Hz mouse={perfect} keyboard={rough} floor={minimum}");
        }
    }
}
#endif
