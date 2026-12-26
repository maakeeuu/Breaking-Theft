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
        static Action<MixingSession> Preview;
        const float Dt = 1f / 60;
        enum Route { Mouse, Keys, Botched }

        static void Require(bool ok, string detail)
        {
            if (!ok) throw new Exception("ABQ mixing: " + detail);
        }

        static void Interrupt()
        {
            var s = new MixingSession(1, 7);
            for (int i = 0; i < 180; i++) s.Step(Dt, default);
            Require(s.Phase == Stage.Powder && s.Amount == 0 && !s.Gripped, "idle");
            var drag = new Frame { Pointer = MixingSession.Centre, Held = true, Press = true };
            s.Step(Dt, drag);
            Require(!s.Gripped, "missed pickup");
            s.Step(Dt, default);
            s.Step(Dt, new Frame { Pointer = MixingSession.Home(false), Press = true, Held = true });
            drag.Press = false;
            for (int i = 0; i < 80; i++) s.Step(Dt, drag);
            float partial = s.Amount, elapsed = s.Elapsed;
            Require(s.Gripped && s.Stream > 0 && partial > 0 && !s.Enough, "partial pour");
            s.Release();
            Require(!s.Gripped && s.Stream == 0, "release");
            for (int i = 0; i < 60; i++) s.Step(0, drag);
            Require(s.Elapsed == elapsed && s.Amount == partial, "paused");
            for (int i = 0; i < 35; i++) s.Step(Dt, drag);
            Require(s.Amount == partial && s.Lift == 0 && !s.Gripped, "held through resume");
            s.Step(Dt, default);
            s.Step(Dt, new Frame { Pointer = MixingSession.Home(false), Press = true, Held = true });
            for (int i = 0; i < 60; i++) s.Step(Dt, drag);
            Require(s.Amount > partial && s.Phase == Stage.Powder, "resume");
        }

        static int Play(Route route)
        {
            var s = new MixingSession(1, 17);
            bool mouse = route == Route.Mouse;
            int hot = 0, seals = 0;
            void Shot() { if (mouse) Preview?.Invoke(s); }
            void Tick(Frame frame = default)
            {
                if (s.Step(Dt, frame) == Cue.Seal) seals++;
                if (s.Elapsed >= 90) throw new Exception("ABQ mixing timeout in " + s.Phase);
            }
            foreach (Stage phase in new[] { Stage.Powder, Stage.Pour })
            {
                Require(s.Phase == phase, "missing " + phase);
                Tick();
                Tick(mouse ? new Frame { Pointer = s.Prop(s.Bottle), Press = true, Held = true }
                           : new Frame { AssistPressed = true, Assist = true });
                float stop = route == Route.Botched ? 1.32f : mouse ? 1f : 1.08f;
                while (s.Amount < stop && s.Phase == phase)
                {
                    float before = s.Amount;
                    Tick(new Frame { Pointer = MixingSession.Centre, Held = mouse, Assist = !mouse });
                    if (before < .5f && s.Amount >= .5f) Shot();
                }
                while (s.Phase == phase) Tick();
            }

            Require(s.Phase == Stage.Stir, "stir");
            Tick();
            float start = Mathf.Atan2(s.Tip.y, s.Tip.x);
            for (int i = 0; s.Phase == Stage.Stir; i++)
            {
                float a = start + i * Dt * 4.9f;
                float before = s.Blend;
                Tick(mouse ? new Frame { Press = i == 0, Held = true,
                    Pointer = MixingSession.Centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 150 }
                    : new Frame { Turn = 1 });
                if (before < .5f && s.Blend >= .5f) Shot();
            }

            Require(s.Phase == Stage.SwitchOn, "switch");
            Tick();
            Shot();
            var toggle = mouse ? new Frame { Press = true, Held = true, Pointer = MixingSession.Switch }
                               : new Frame { Assist = true, AssistPressed = true };
            Tick(toggle);
            Require(s.Phase == Stage.Warm, "switch on");
            if (route == Route.Botched)
            {
                Tick();
                Tick(toggle);
                Require(s.Phase == Stage.Warm && s.Warning > 0, "early switch");
            }
            while (!s.Bubbling) Tick();
            Shot();
            while (s.Phase == Stage.Warm)
                Tick(mouse || (route == Route.Keys && ++hot == 90) ? toggle : default);

            Require(s.Phase == Stage.Rest && !s.Scored, "switch off");
            for (int i = 1; i < 180; i++)
            {
                Tick();
                if (i == 90) Shot();
            }
            Require(s.Phase == Stage.Rest && s.Quality == 0, "early result");
            Tick();
            Require(s.Phase == Stage.Freeze && !s.Scored, "three-second rest");
            for(int i=0;i<120;i++)Tick(toggle);
            Require(s.Phase==Stage.Freeze && s.Sheet.Count==0, "strike before freeze");
            Shot();
            while(s.Phase==Stage.Freeze)Tick();
            Tick();
            Tick(new Frame{Press=true,Pointer=Vector2.zero});
            Require(s.Sheet.Count==0, "strike outside");
            while(!s.Sheet.Complete)
            {
                Vector2 spot=s.Sheet.NextSpot;
                Tick(mouse ? new Frame{Press=true,Pointer=spot} : new Frame{AssistPressed=true});
                for(int i=0;i<16;i++) Tick(new Frame{Pointer=spot});
                if(s.Sheet.Count==3)Shot();
                int count=s.Sheet.Count;
                Tick(new Frame{Press=true,Pointer=spot});
                Require(count==s.Sheet.Count,"duplicate hit");
            }
            Require(s.Sheet.Count==6,"sheet coverage");
            while(s.Phase==Stage.Crack)Tick();
            Require(s.Phase == Stage.Wrap && !s.Scored, "wrap locked behind breakage");
            Tick();
            for (int i = 0; i < 150; i++)
            {
                Tick(mouse ? new Frame { Press = i == 0, Held = true, Pointer = MixingSession.Centre }
                           : new Frame { Assist = true });
                if (i == 32) Shot();
            }
            Require(s.Scored && seals == 1 && s.Closure == 1, "single seal");
            Shot();
            return s.Quality;
        }

        public static void Render()
        {
            string path=Environment.GetEnvironmentVariable("ABQ_MIXING_SHOTS");
            var mat=MixingTable.Create();
            Require(mat,"table assets");
            foreach(var name in new[]{"Click","Glass","Grain","Pour","Seal","Simmer","Stir","Cooler","StrikeA","StrikeB"})
                Require(Resources.Load<AudioClip>("NM/MixingAudio/"+name),name);
            var rt=RenderTexture.GetTemporary(1920,1080);
            var image=new Texture2D(1920,1080,TextureFormat.RGB24,false);
            var previous=RenderTexture.active;
            try
            {
                Preview=s=>{
                    MixingTable.Draw(mat,rt,s);
                    RenderTexture.active=rt;
                    image.ReadPixels(new Rect(0,0,1920,1080),0,0);
                    RenderTexture.active=previous;
                    Color c=image.GetPixel(960,593);
                    Require(c.g>.018f && !(c.r>.98f && c.b>.98f && c.g<.12f),"bad pixels "+s.Phase);
                    if(!string.IsNullOrEmpty(path))
                        System.IO.File.WriteAllBytes(System.IO.Path.Combine(path,s.Phase+".jpg"),image.EncodeToJPG(94));
                };
                Run();
            }
            finally
            {
                Preview=null;
                RenderTexture.active=previous;
                RenderTexture.ReleaseTemporary(rt);
                UnityEngine.Object.DestroyImmediate(image);
                UnityEngine.Object.DestroyImmediate(mat);
            }
        }

        public static void Run()
        {
            Interrupt();
            int perfect = Play(Route.Mouse), rough = Play(Route.Keys), minimum = Play(Route.Botched);
            Require(perfect == 991, "smooth quality " + perfect);
            Require(rough >= 400 && rough < 991, "keyboard quality " + rough);
            Require(minimum == 400, "floor " + minimum);
            Debug.Log($"ABQ MIXING OK 60 Hz mouse={perfect} keyboard={rough} floor={minimum}");
        }
    }
}
#endif
