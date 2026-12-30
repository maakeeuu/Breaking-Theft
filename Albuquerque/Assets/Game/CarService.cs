using UnityEngine;

namespace ABQ
{
    internal enum ServicePart { Engine, Body, Tires, Glass, All, Handling }

    internal sealed partial class Car
    {
        // SavedVehicles stores levels, so existing cars pick up the current calibration.
        internal int EngineLevel { get; private set; }
        internal int BrakeLevel { get; private set; }
        internal int SuspensionLevel { get; private set; }
        internal int HandlingLevel { get; private set; }
        internal float HandlingFactor=>1f+.01f*HandlingPercent(HandlingLevel);

        internal static int TunePercent(int level)=>level switch {1=>8,2=>16,3=>25,_=>0};
        internal static int HandlingPercent(int level)=>level switch {1=>10,2=>20,3=>30,_=>0};
        static float TuneFactor(int level)=>1f+.01f*TunePercent(level);
        internal static int SpeedPercent(int level)=>level switch {1=>10,2=>20,3=>30,_=>0};
        internal static int AccelerationPercent(int level)=>level switch {1=>15,2=>30,3=>50,_=>0};
        internal static float AccelerationFactor(int level)=>1f+.01f*AccelerationPercent(level);
        internal static float SpeedLimit(bool pickup,int level)=>
            (pickup?ElCaminoLimit:ForwardLimit)*(1f+.01f*SpeedPercent(level));

        // At full pedal the upgrade increases net acceleration on level ground.
        // Air drag still acts on the actual speed while coasting, braking or turning.
        internal static void MotorForces(bool pickup,float v,int direction,int level,float health,
            out float drive,out float resistance)
        {
            var chassis=VehicleMass.ForCar(pickup);
            resistance=chassis.Drag(v);
            float condition=Mathf.Lerp(.48f,1f,health);
            if(direction<0){drive=chassis.WheelForce*.62f/chassis.Kg*condition;return;}
            float stock=pickup?ElCaminoLimit:ForwardLimit;
            float sample=Mathf.Min(v,stock);
            drive=chassis.Push(sample);
            if(level>0)
            {
                // Scale the stock net pull. Only taper it in the extra speed range.
                float reserve=(drive-chassis.Drag(sample))*AccelerationFactor(level);
                if(v>stock)
                    reserve*=Mathf.SmoothStep(1f,.60f,Mathf.InverseLerp(stock,SpeedLimit(pickup,level),v));
                drive=resistance+reserve;
            }
            drive*=condition;
        }

        internal bool CanService => !Slide.Active && !Airborne && Mathf.Abs(speed) <= .08f &&
            (Seated || (!Occupied && (!unattended || OnSide)));

        internal float GlassHealth => model.Windows.Health;

        internal bool NeedsRepair(ServicePart part)
        {
            switch(part)
            {
                case ServicePart.Engine: return Condition < .999f || HoodLeaking;
                case ServicePart.Body: return OnSide || model.HasPaintDamage || DentedParts > 0 || DetachedParts > 0 || Mathf.Abs(AlignmentPull) > .0005f;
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
                    return OnSide?0:Mathf.Clamp01(1f-.14f*DentedParts-(model.HasPaintDamage?.025f:0)-.18f*DetachedParts-Mathf.Abs(AlignmentPull)*20f);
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
            bool liftTires=(part==ServicePart.Tires || part==ServicePart.All) && model.Tires.Mask!=0;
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
            if(liftTires)
            {
                // Refresh the existing suspension pose even while parked. No
                // drive step is guaranteed after a service or a saved repair.
                model.SetSprungPose(bounce,airPitch+tilt,airRoll+lean);
                model.Axles(steer,wheelAngle,0,0,Rpm,0);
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
                case ServicePart.Handling: HandlingLevel=level; return true;
                default:return false;
            }
        }
    }
}
