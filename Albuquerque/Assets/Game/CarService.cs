using UnityEngine;

namespace ABQ
{
    internal enum ServicePart { Engine, Body, Tires, Glass, All }

    internal sealed partial class Car
    {
        // Session-only workshop state. Persistence belongs to the later save system.
        internal int EngineLevel { get; private set; }
        internal int BrakeLevel { get; private set; }
        internal int SuspensionLevel { get; private set; }

        internal static int TunePercent(int level)=>level switch {1=>8,2=>16,3=>25,_=>0};
        static float TuneFactor(int level)=>1f+.01f*TunePercent(level);
        internal static float SpeedLimit(bool pickup,int level)=>
            (pickup?ElCaminoLimit:ForwardLimit)*TuneFactor(level);

        // At full pedal the upgrade increases net acceleration on level ground.
        // Air drag still acts on the actual speed while coasting, braking or turning.
        internal static void MotorForces(bool pickup,float v,int direction,int level,float health,
            out float drive,out float resistance)
        {
            float city=Mathf.Min(v,UrbanRange);
            float drag=pickup?ElCaminoDrag:HighwayDrag;
            float rolling=.34f+.043f*city+.00143f*city*city;
            resistance=rolling+drag*(v-city)*(v+city);
            float condition=Mathf.Lerp(.48f,1f,health);
            if(direction<0){drive=2.88f*condition;return;}

            float stock=pickup?ElCaminoLimit:ForwardLimit;
            float sample=Mathf.Min(v,stock);
            float highway=sample-city;
            drive=pickup?Mathf.Min(ElCaminoDrive,ElCaminoForce/(city+6+ElCaminoTaper*highway)):
                Mathf.Min(4.32f,64/(city+6+HighGearTaper*highway));
            if(level>0)
            {
                // In the extended top gear keep a positive, tapering reserve of torque.
                // Simply raising the limiter would leave the Mesa drag-limited below it.
                float reserve=drive-(rolling+drag*highway*(sample+city));
                float taper=1f-.4f*Mathf.Clamp01((v-sample)/(.25f*stock));
                drive=resistance+reserve*TuneFactor(level)*taper;
            }
            drive*=condition;
        }

        internal bool CanService => !Airborne && Mathf.Abs(speed) <= .08f &&
            (Seated || (!Occupied && (!unattended || OnSide)));

        internal float GlassHealth => model.Windows.Health;

        internal bool NeedsRepair(ServicePart part)
        {
            switch(part)
            {
                case ServicePart.Engine: return Condition < .999f || HoodLeaking;
                case ServicePart.Body: return OnSide || DentedParts > 0 || DetachedParts > 0 || Mathf.Abs(AlignmentPull) > .0005f;
                case ServicePart.Tires: return model.Tires.Mask != 0 || model.Tires.Total > .001f;
                case ServicePart.Glass: return model.Windows.Damaged;
                default: return NeedsRepair(ServicePart.Engine) || NeedsRepair(ServicePart.Body) ||
                    NeedsRepair(ServicePart.Tires) || NeedsRepair(ServicePart.Glass);
            }
        }

        internal float ServiceHealth(ServicePart part)
        {
            switch(part)
            {
                case ServicePart.Engine: return Mathf.Clamp01(Condition);
                case ServicePart.Body:
                    return OnSide?0:Mathf.Clamp01(1f-.14f*DentedParts-.18f*DetachedParts-Mathf.Abs(AlignmentPull)*20f);
                case ServicePart.Tires: return Mathf.Clamp01(1f-model.Tires.Total*.25f);
                case ServicePart.Glass: return Mathf.Clamp01(GlassHealth);
                default:
                    return (ServiceHealth(ServicePart.Engine)+ServiceHealth(ServicePart.Body)+
                        ServiceHealth(ServicePart.Tires)+ServiceHealth(ServicePart.Glass))*.25f;
            }
        }

        internal bool Repair(ServicePart part)
        {
            if(!CanService)return false;
            if(OnSide && (part==ServicePart.Body || part==ServicePart.All) && !RightAfterService())return false;
            if(Running || Cranking)Power(false);
            switch(part)
            {
                case ServicePart.Engine:
                    Condition=1;hoodSteam?.RepairHood();
                    break;
                case ServicePart.Body:
                    Condition=1;AlignmentPull=0;model.RestoreBodyDamage();hoodSteam?.RepairHood();
                    break;
                case ServicePart.Tires: model.RestoreTires(); break;
                case ServicePart.Glass: model.RestoreGlass(); break;
                case ServicePart.All:
                    Condition=1;AlignmentPull=0;model.RestoreCosmeticDamage();hoodSteam?.RepairHood();
                    break;
                default:return false;
            }
            return true;
        }

        internal bool Tune(ServicePart part,int level)
        {
            if(!CanService || NeedsRepair(ServicePart.All) || level<0 || level>3)return false;
            switch(part)
            {
                case ServicePart.Engine: EngineLevel=level; return true;
                case ServicePart.Tires: BrakeLevel=level; return true;
                case ServicePart.Body: SuspensionLevel=level; return true;
                default:return false;
            }
        }
    }
}
