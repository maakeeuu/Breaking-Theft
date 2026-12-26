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

        internal bool CanService => !Airborne && Mathf.Abs(speed) <= .08f &&
            (Seated || (!Occupied && !unattended));

        internal float GlassHealth => model.Windows.Health;

        internal bool NeedsRepair(ServicePart part)
        {
            switch(part)
            {
                case ServicePart.Engine: return Condition < .999f || HoodLeaking;
                case ServicePart.Body: return DentedParts > 0 || DetachedParts > 0 || Mathf.Abs(AlignmentPull) > .0005f;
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
                    return Mathf.Clamp01(1f-.14f*DentedParts-.18f*DetachedParts-Mathf.Abs(AlignmentPull)*20f);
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
