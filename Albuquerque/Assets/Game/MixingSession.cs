using UnityEngine;

namespace ABQ
{
    // Positions use the overhead shot's 1920 x 1080 reference frame, Y down.
    // Quantities, colours and timings are purely game progress.
    internal sealed class MixingSession
    {
        internal enum Stage { Powder, Pour, Stir, SwitchOn, Warm, Rest, Freeze, Crack, Wrap, Done }
        internal enum Cue { None, Glass, Switch, Strike, Seal }

        internal struct InputFrame
        {
            public Vector2 Pointer;
            public bool Press, Held, Assist, AssistPressed;
            public int Turn;
        }

        internal static readonly Vector2 Centre = new(960,487);
        internal static readonly Vector2 Switch = new(1260,798);
        internal static Vector2 Home(bool bottle) => new(bottle ? 1558 : 362,487);
        internal readonly int Number;
        internal Stage Phase { get; private set; }
        internal bool Scored => Phase==Stage.Done;
        internal float Elapsed { get; private set; }
        internal float Age { get; private set; }
        internal float Powder { get; private set; }
        internal float Liquid { get; private set; }
        internal float Blend { get; private set; }
        internal float Heat { get; private set; }
        internal float Closure { get; private set; }
        internal float Stream { get; private set; }
        internal float Lift { get; private set; }
        internal float Angle { get; private set; }
        internal float Spin { get; private set; }
        internal float Swirl { get; private set; }
        internal float Warning { get; private set; }
        internal bool Gripped { get; private set; }
        internal Vector2 Tip { get; private set; } = new(98,80);
        // Keep the result in tenths through the inventory and the final handwritten label.
        internal const int Floor=400, Ceiling=991;
        internal int Quality { get; private set; }
        internal int PreviewQuality => Mathf.Clamp(Ceiling-Mathf.RoundToInt(loss*10),Floor,Ceiling);
        internal bool Bottle => Phase==Stage.Pour;
        internal float Amount => Bottle ? Liquid : Powder;
        internal bool Enough => Amount>=.94f;
        internal bool Bubbling => Heat>=1;
        internal bool Returning { get; private set; }
        internal float Tilt => Mathf.SmoothStep(0,1,Mathf.InverseLerp(.36f,1,Lift));
        internal Vector2 Prop(bool bottle) => Phase<=Stage.Pour && Bottle==bottle
            ? Vector2.Lerp(Home(bottle),new Vector2(bottle?1205:751,434),Lift) : Home(bottle);
        internal float Rested => Phase==Stage.Rest ? Mathf.Clamp01(Age/3) : Phase>Stage.Rest?1:0;
        internal readonly FrozenSheet Sheet=new();
        internal float Frozen => Phase==Stage.Freeze ? Mathf.Clamp01(Age/4.5f) : Phase>Stage.Freeze?1:0;

        bool resetKey;
        float loss, direction, rhythm, late, keySpeed, rotation, radius, stirTime;
        readonly float response;
        const float Tau = 2*Mathf.PI;
        internal MixingSession(int number,int seed)
        {
            Number=number;
            response=6.5f+(float)new System.Random(seed).NextDouble()*2;
        }

        void Next()
        {
            Phase++;
            Age=Warning=Stream=0;
            Gripped=Returning=false;
            resetKey=true;
        }

        internal void Release()
        {
            Gripped=false;
            resetKey=true;
            Stream=0;
        }

        internal Cue Step(float delta, InputFrame input)
        {
            if (Scored || delta<=0) return Cue.None;
            float dt=Mathf.Min(.1f,delta);
            Elapsed+=dt;
            Age+=dt;
            Warning=Mathf.Max(0,Warning-dt);
            if(!input.Held && !input.Assist) resetKey=false;
            if(resetKey)input=default;
            switch(Phase)
            {
                case Stage.Powder:
                case Stage.Pour: return Pour(dt,input);
                case Stage.Stir: return Stir(dt,input);
                case Stage.SwitchOn:
                case Stage.Warm:
                    bool toggle=input.AssistPressed || input.Press && (input.Pointer-Switch).sqrMagnitude<95*95;
                    if(Phase==Stage.SwitchOn)
                    {
                        if(!toggle)return Cue.None;
                        Next();
                        return Cue.Switch;
                    }
                    bool wasHot=Bubbling;
                    Heat=Mathf.Min(1.4f,Heat+dt/response);
                    if(Bubbling)late+=dt;
                    if(toggle && !Bubbling)
                    {
                        if(Warning<=0)loss+=2;
                        Warning=1.1f;
                        return Cue.None;
                    }
                    if(toggle || late>=6)
                    {
                        loss+=Mathf.Min(21,Mathf.Max(0,late-.235f)*8);
                        Next();
                        return Cue.Switch;
                    }
                    if(!wasHot && Bubbling)return Cue.Glass;
                    break;
                case Stage.Rest:
                    if(Age>=3-.0001f)
                    {
                        Next();
                        return Cue.Glass;
                    }
                    break;
                case Stage.Freeze:
                    if(Frozen>=1){Next();return Cue.Glass;}
                    break;
                case Stage.Crack:
                    if(Sheet.Complete)
                    {
                        if(Elapsed-Sheet.LastStrike>.42f){Quality=PreviewQuality;Next();}
                        break;
                    }
                    Sheet.Aim(input.Pointer,Elapsed);
                    if(input.AssistPressed || input.Press)
                    {
                        if(Sheet.Hit(input.AssistPressed ? Sheet.NextSpot : input.Pointer,Elapsed))
                            return Cue.Strike;
                        Warning=.58f;
                    }
                    break;
                case Stage.Wrap:
                    if(input.Press && FrozenSheet.Contains(input.Pointer))Gripped=true;
                    Gripped &= input.Held;
                    Closure=Mathf.MoveTowards(Closure,Gripped || input.Assist?1:0,dt/1.1f);
                    if(Closure>=1){Next();return Cue.Seal;}
                    break;
            }
            return Cue.None;
        }

        Cue Pour(float dt,InputFrame input)
        {
            Cue cue=Cue.None;
            if(!Returning && !Gripped && (input.AssistPressed ||
                input.Press && (input.Pointer-Prop(Bottle)).sqrMagnitude<138*138))
            {
                Gripped=true;
                cue=Cue.Glass;
            }
            if(!input.Held && !input.Assist)Gripped=false;
            float reach=input.Assist ? 1 : Mathf.InverseLerp(595,190,(input.Pointer-Centre).magnitude);
            float goal=Gripped ? Mathf.Lerp(.12f,1,reach) : 0;
            Lift=Mathf.MoveTowards(Lift,goal,dt*(Gripped?1.9f:2.4f));
            Stream=Gripped ? Mathf.InverseLerp(.55f,1,Tilt) : 0;
            bool near=Enough;
            if(Bottle)Liquid+=dt*Stream/4.2f;
            else Powder+=dt*Stream/3.3f;
            if(!near && Enough)cue=Cue.Glass;
            if(Amount>=1.32f){Gripped=false;Stream=0;}
            if(!Gripped && Enough)Returning=true;
            if(Returning && Lift<=0)
            {
                loss+=Mathf.Min(14,Mathf.Max(0,Mathf.Abs(Amount-1)-.012f)*62);
                Next();
                cue=Cue.Glass;
            }
            return cue;
        }

        Cue Stir(float dt,InputFrame input)
        {
            if(input.Press && (input.Pointer-Centre).sqrMagnitude<278*278)Gripped=true;
            Gripped &= input.Held;
            Vector2 previous=Tip;
            keySpeed=Gripped?0:Mathf.MoveTowards(keySpeed,input.Turn*10,dt*(input.Turn==0?6:8));
            bool key=keySpeed!=0;
            if(key) Angle+=keySpeed*dt;
            Vector2 goal=key ? new Vector2(Mathf.Cos(Angle),Mathf.Sin(Angle))*155 :
                Gripped ? Vector2.ClampMagnitude(input.Pointer-Centre,211) : Tip;
            Tip=Vector2.MoveTowards(Tip,goal,dt*1480);
            if(!key)Angle=Mathf.Atan2(Tip.y,Tip.x);
            float arc=Vector2.SignedAngle(previous,Tip)*Mathf.Deg2Rad;
            float leverage=Mathf.InverseLerp(45,105,Mathf.Min(previous.magnitude,Tip.magnitude));
            float speed=Mathf.Clamp(arc/dt,-11,11)*leverage;
            Spin=Mathf.Lerp(Spin,speed,1-Mathf.Exp(-dt*3));
            Swirl+=Spin*dt;
            if(Mathf.Abs(speed)>.25f)
            {
                if(direction*speed<0)
                {
                    if(rhythm>.8f)loss+=1.2f;
                    rhythm=0;
                }
                direction=Mathf.Sign(speed);
                rhythm=Mathf.Min(1,rhythm+Mathf.Abs(arc)*leverage/Mathf.PI);
                Blend=Mathf.Min(1,Blend+Mathf.Min(7,Mathf.Abs(speed))*rhythm*dt/(Tau*6));
            }
            // Judge short sections of the actual hand path. Mouse sampling jitter
            // between frames should not cost a perfect run.
            if(rhythm>.8f)
            {
                rotation+=Mathf.Abs(arc);
                radius+=Tip.magnitude*dt;
                stirTime+=dt;
                if(stirTime>=.3f)
                {
                    float uneven=Mathf.Max(0,Mathf.Abs(rotation/stirTime-4.9f)-1.65f);
                    float drift=Mathf.Max(0,Mathf.Abs(radius/stirTime-150)-43);
                    if(uneven>.2f || drift>3)Warning=.55f;
                    loss+=Mathf.Min(.95f,uneven*.21f+drift*.008f);
                    stirTime=rotation=radius=0;
                }
            }
            if(Blend>=1){Next();return Cue.Glass;}
            return Cue.None;
        }
    }
}
