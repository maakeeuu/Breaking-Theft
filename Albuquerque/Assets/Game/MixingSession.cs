using UnityEngine;
using static UnityEngine.Mathf;

namespace ABQ
{
    // All values are dimensionless measures of input accuracy in the fictional game.
    internal sealed class MixingSession
    {
        internal enum Stage { Inspect, Zero, Powder, Pour, Stir, SwitchOn, Warm, Rest, Freeze, Crack, Collect, Assay, Wrap, Done }
        internal enum Cue { None, Glass, Switch, Strike, Pickup, Seal, Fault }

        internal struct InputFrame
        {
            public Vector2 Pointer;
            public bool Press,Held,Assist,AssistPressed;
            public int Turn,Edge;
            public float Nudge;
        }
        internal static readonly Vector2 Centre=new(960,487);
        internal static readonly Vector2 Switch=new(1260,798);
        internal static Vector2 Home(bool bottle)=>new(bottle?1558:362,487);
        internal static Vector2 Vessel(int i)=>new(960+(i-1)*455,487);
        internal readonly int Number,Clean;
        internal readonly FrozenSheet Sheet=new();
        internal Stage Phase {get;private set;}
        internal bool Scored=>Phase==Stage.Done;
        internal float Elapsed,Age,Powder,Liquid,Blend,Heat,Closure,Stream,Lift,Spin,Swirl,Warning;
        internal bool Gripped,Returning;
        internal Vector2 Tip=new(115,82);
        internal const int Floor=400,Ceiling=991;
        internal int Quality { get;private set; }
        internal int PreviewQuality=>Clamp(Ceiling-RoundToInt(loss*10),Floor,Ceiling);
        internal bool Bottle=>Phase==Stage.Pour;
        internal float Amount=>Bottle?Liquid:Powder;
        internal float Target=>Bottle?rightMark:leftMark;
        internal float Fill=>Amount/Target;
        internal bool Enough=>Fill>=.958f;
        internal bool Bubbling=>Heat>=1;
        internal float Tilt=>SmoothStep(0,1,InverseLerp(.36f,1,Lift));
        internal float Frozen=>Phase==Stage.Freeze?Clamp01(Age/12):Phase>Stage.Freeze?1:0;
        internal float Rested=>Phase==Stage.Rest?Clamp01(Age/3):Phase>Stage.Rest?1:0;
        internal int Pick=1,Pass;
        internal float Dial,Lock,Force;
        internal bool Repair,Charging;
        internal const int RequiredPickups=3;
        internal int Picked {get;private set;}
        internal float AutoCollect {get;private set;}
        internal bool Collecting {get;private set;}
        internal Vector2 CollectionPointer {get;private set;}
        internal Vector2 LastPickupPointer {get;private set;}
        internal static Vector2 PickTarget(int index)
        {
            return index switch {
                0=>new Vector2(692,371),
                1=>new Vector2(963,548),
                _=>new Vector2(1241,394)
            };
        }
        internal Vector2 CollectionTarget=>PickTarget(Picked);
        internal int Direction=>Pass==1?-1:1;
        internal float Speed=>Pass==0?3.5f:Pass==1?4.6f:3.9f;
        internal bool Reverse;
        internal int Faults {get;private set;}
        internal string Worst {get;private set;}
        readonly float response,leftMark,rightMark,trip;
        readonly float[] penalties=new float[7];
        static readonly string[] skills={"Осмотр","Весы","Подача","Ритм","Контакт","Реакция","Удары"};
        readonly System.Random random;
        bool resetKey,assistStrike,assistedCollect;
        float loss,rhythm,late,keySpeed,rotation,radius,stirTime,angle,turns,fixTime,turnDelay;
        int stops;
        const float Tau=2*PI;
        internal MixingSession(int number,int seed)
        {
            Number=number;
            random=new System.Random(seed);
            Clean=random.Next(3);
            leftMark=Range(.70f,.89f);rightMark=Range(.71f,.91f);
            response=Range(21,27);trip=Range(.32f,.63f);
        }
        float Range(float min,float max)=>Lerp(min,max,(float)random.NextDouble());
        void Penalize(int part,float points)
        {
            if(points<=0)return;
            Faults++;
            penalties[part]+=points;loss+=points;
            int worst=0;
            for(int i=1;i<skills.Length;i++)if(penalties[i]>penalties[worst])worst=i;
            Worst=skills[worst];
        }
        void Next()
        {
            Phase++;
            Age=Warning=Stream=Lock=0;
            Gripped=Returning=Reverse=false;
            resetKey=true;
            if(Phase==Stage.Zero) Dial=Range(.55f,.95f)*(Number%2==0?1:-1);
            if(Phase==Stage.Stir)Pass=0;
            if(Phase==Stage.Collect)
            {
                Picked=0;AutoCollect=0;Collecting=false;assistedCollect=false;
                CollectionPointer=PickTarget(0);
            }
        }
        internal void Release()
        {
            Gripped=Charging=false;
            keySpeed=Stream=Force=0;
            resetKey=true;
        }

        internal Cue Step(float delta,InputFrame input)
        {
            if(Scored || delta<=0)return Cue.None;
            float dt=Min(.1f,delta);
            Elapsed+=dt;Age+=dt;
            Warning=Max(0,Warning-dt);
            if(!input.Held && !input.Assist)resetKey=false;
            if(resetKey)input=new InputFrame{Pointer=input.Pointer};
            if(Repair || Phase==Stage.Zero)return Adjust(dt,input);
            switch(Phase)
            {
                case Stage.Inspect:
                    if(input.Edge!=0)Pick=(Pick+3+input.Edge)%3;
                    if(input.Press)
                    {
                        int n=Clamp(RoundToInt((input.Pointer.x-960)/455)+1,0,2);
                        if((input.Pointer-Vessel(n)).magnitude>183)return Cue.None;
                        Pick=n;
                    }
                    if(!input.Press && !input.AssistPressed)return Cue.None;
                    if(Pick==Clean){Next();return Cue.Glass;}
                    if(Warning<=0)Penalize(0,4);
                    Warning=1.6f;
                    return Cue.Fault;
                case Stage.Powder:
                case Stage.Pour:return Pour(dt,input);
                case Stage.Stir:return Stir(dt,input);
                case Stage.SwitchOn:
                case Stage.Warm:
                    bool toggle=input.AssistPressed || input.Press && (input.Pointer-Switch).magnitude<118;
                    if(Phase==Stage.SwitchOn)
                    {
                        if(!toggle)return Cue.None;
                        Next();
                        return Cue.Switch;
                    }
                    bool wasHot=Bubbling;
                    Heat=Min(1.4f,Heat+dt/response);
                    if(stops==0 && Heat>=trip || stops==1 && Heat>=.78f && Number%2==0)
                    {
                        stops++;
                        Repair=true;Dial=Range(.47f,.92f)*(random.Next(2)==0?1:-1);
                        fixTime=Lock=0;
                        return Cue.Fault;
                    }
                    if(wasHot)late+=dt;
                    if(toggle && !Bubbling)
                    {
                        if(Warning<=0)Penalize(5,2);
                        Warning=1.1f;
                        return Cue.Fault;
                    }
                    if(toggle || late>=6)
                    {
                        Penalize(5,Min(21,Max(0,late-.236f)*8));
                        Next();
                        return Cue.Switch;
                    }
                    if(!wasHot && Bubbling)return Cue.Glass;
                    break;
                case Stage.Rest:
                    if(Age>=3-.0001f){Next();return Cue.Glass;}
                    break;
                case Stage.Freeze:
                    if(Frozen>=1){Next();return Cue.Glass;}
                    break;
                case Stage.Crack:return Strike(dt,input);
                case Stage.Collect:return Collect(dt,input);
                case Stage.Assay:
                    if(Age>=3-.0001f){Quality=PreviewQuality;Next();return Cue.Glass;}
                    break;
                case Stage.Wrap:
                    if(input.Press && FrozenSheet.Contains(input.Pointer))Gripped=true;
                    Gripped &= input.Held;
                    Closure=MoveTowards(Closure,Gripped || input.Assist?1:0,dt/3.5f);
                    if(Closure>=1){Next();return Cue.Seal;}
                    break;
            }
            return Cue.None;
        }

        Cue Collect(float dt,InputFrame input)
        {
            if(AutoCollect>0)
            {
                AutoCollect=MoveTowards(AutoCollect,1,dt/.78f);
                CollectionPointer=PickTarget(RequiredPickups-1);
                if(AutoCollect>=1){Next();return Cue.Glass;}
                return Cue.None;
            }
            Vector2 target=CollectionTarget;
            if(!Collecting)
            {
                if(input.AssistPressed)
                {
                    CollectionPointer=target;
                    Collecting=true;assistedCollect=true;
                    return Cue.None;
                }
                if(input.Press && (input.Pointer-target).magnitude<150)
                {
                    CollectionPointer=input.Pointer;assistedCollect=false;
                    Collecting=true;
                }
                return Cue.None;
            }
            CollectionPointer=input.Assist?target:input.Pointer;
            if(input.Held || input.Assist)return Cue.None;
            bool assisted=assistedCollect || (input.Pointer-target).magnitude<155;
            Collecting=false;
            assistedCollect=false;
            if(!assisted){Warning=.6f;return Cue.Fault;}
            LastPickupPointer=target;
            Picked++;
            if(Picked>=RequiredPickups)
            {
                AutoCollect=.001f;
                CollectionPointer=target;
            }
            else CollectionPointer=CollectionTarget;
            return Cue.Pickup;
        }

        Cue Adjust(float dt,InputFrame input)
        {
            fixTime+=dt;
            Dial=Clamp(Dial+input.Nudge+input.Turn*dt*(Abs(Dial)<.18f?.215f:.7f),-1,1);
            if(Abs(Dial)<.048f)Lock+=dt;
            else Lock=0;
            if(Lock<(Repair?.85f:1.55f))return Cue.None;
            if(Repair)
            {
                Penalize(4,Min(10,Max(0,fixTime-3.1f)*1.32f));
                Repair=false;Lock=Dial=0;
                return Cue.Switch;
            }
            Penalize(1,Max(0,Abs(Dial)-.009f)*56);
            if(++Pass==3){Pass=0;Next();}
            else { Dial=Range(.48f,.94f)*(Pass%2==0?1:-1);Lock=0; }
            return Cue.Glass;
        }

        Cue Strike(float dt,InputFrame input)
        {
            if(Sheet.Complete)
            {
                if(Elapsed-Sheet.LastStrike>.58f)Next();
                return Cue.None;
            }
            if(input.Press || input.AssistPressed)
            {
                Charging=true;Force=0;assistStrike=input.AssistPressed;
            }
            Vector2 point=Charging && assistStrike ? Sheet.NextSpot : input.Pointer;
            Sheet.Aim(point,Elapsed);
            if(!Charging)return Cue.None;
            if(input.Held || input.Assist)
            {
                Force=Min(1,Force+dt/.92f);
                return Cue.None;
            }
            Charging=false;
            float power=Force;
            Force=0;
            if(!Sheet.Hit(point,Elapsed,power)){Warning=.6f;return Cue.None;}
            Penalize(6,Max(0,Abs(power-.775f)-.091f)*3.2f);
            return Cue.Strike;
        }

        Cue Pour(float dt,InputFrame input)
        {
            Cue cue=Cue.None;
            if(!Returning && !Gripped && (input.AssistPressed ||
                input.Press && (input.Pointer-Home(Bottle)).magnitude<170))
            {
                Gripped=true;
                cue=Cue.Glass;
            }
            if(!input.Held && !input.Assist)Gripped=false;
            float reach=input.Assist?1:InverseLerp(595,190,(input.Pointer-Centre).magnitude);
            float goal=Gripped?Lerp(.12f,1,reach):0;
            Lift=MoveTowards(Lift,goal,dt*(Gripped?.91f:1.25f));
            Stream=Gripped?InverseLerp(.55f,1,Tilt):0;
            bool before=Fill>=.9935f;
            float feed=dt*Stream*(1+.18f*Sin(2.2f*Age));
            if(Bottle)Liquid+=feed/14.5f;
            else Powder+=feed/13f;
            if(!before && Fill>=.9935f)cue=Cue.Glass;
            if(Fill>=1.22f){Gripped=false;Stream=0;}
            if(!Gripped && Enough)Returning=true;
            if(Returning && Lift<=0)
            {
                Penalize(2,Min(14,Max(0,Abs(Fill-1)-.0065f)*125));
                Next();
                cue=Cue.Glass;
            }
            return cue;
        }

        Cue Stir(float dt,InputFrame input)
        {
            if(input.Press && (input.Pointer-Centre).sqrMagnitude<290*290)Gripped=true;
            Gripped &= input.Held;
            Vector2 previous=Tip;
            keySpeed=Gripped?0:MoveTowards(keySpeed,input.Turn*9,dt*(input.Turn==0?6:8));
            bool key=keySpeed!=0;
            if(key)angle+=keySpeed*dt;
            Vector2 goal=key?new Vector2(Cos(angle),Sin(angle))*155:
                Gripped?Vector2.ClampMagnitude(input.Pointer-Centre,211):Tip;
            Tip=Vector2.MoveTowards(Tip,goal,dt*1480);
            if(!key)angle=Atan2(Tip.y,Tip.x);
            float arc=Vector2.SignedAngle(previous,Tip)*Deg2Rad;
            float leverage=InverseLerp(45,105,Min(previous.magnitude,Tip.magnitude));
            float speed=Clamp(arc/dt,-11,11)*leverage;
            Spin=Lerp(Spin,speed,1-Exp(-dt*3));
            Swirl+=Spin*dt;
            turnDelay=Max(0,turnDelay-dt);
            Reverse=speed*Direction<-.35f;
            if(Reverse)
            {
                if(turnDelay<=0 && rhythm>.75f)Penalize(3,.65f);
                rhythm=0;
            }
            else if(Abs(speed)>.25f)
            {
                rhythm=Min(1,rhythm+Abs(arc)*leverage/PI);
                turns+=Min(Speed+1,Abs(speed))*rhythm*dt/Tau;
                Blend=Clamp01((Pass+turns/6)/3);
            }
            if(!Gripped && !key)
            {
                rhythm=rotation=radius=stirTime=0;
                Reverse=false;
            }
            if(rhythm>.8f)
            {
                rotation+=Abs(arc);
                radius+=Tip.magnitude*dt;
                stirTime+=dt;
                if(stirTime>=.4f)
                {
                    float uneven=Max(0,Abs(rotation/stirTime-Speed)-.98f);
                    float drift=Max(0,Abs(radius/stirTime-150)-34);
                    if(uneven>.2f || drift>3)Warning=.55f;
                    Penalize(3,Min(.75f,uneven*.142f+drift*.008f));
                    stirTime=rotation=radius=0;
                }
            }
            if(turns>=6)
            {
                if(++Pass==3){Next();return Cue.Glass;}
                rhythm=rotation=radius=turns=stirTime=0;
                turnDelay=1;
                return Cue.Glass;
            }
            return Cue.None;
        }
    }
}
