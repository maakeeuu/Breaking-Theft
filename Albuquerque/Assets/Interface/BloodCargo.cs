using System;
using UnityEngine;
using Site=ABQ.BloodCargoProps;

namespace ABQ
{
    // Keep the original values 0..8 stable for saves from the first edition.
    internal enum BloodPhase : byte
    {
        Locked, RingPending, FirstCall, NeedBat, NeedModify, Yard, ReturnHome, FinalCall, Done,
        Checkout, Observe, InTrunk, Dropped
    }

    [Serializable]
    internal sealed class BloodCargoState
    {
        public BloodPhase phase;
        public int version,pride;
        public bool batOwned,batModified,guardKilled,productTaken,firstCallSeen,finalCallSeen;
        public bool inMesa,armedExit,noticed;
        public float guardHp,droppedYaw;
        public Vector3 guard,dropped;

        public bool Valid()
        {
            if(version is <0 or >1 || pride is <-1 or >1)return false;
            if(version==0)return phase<=BloodPhase.Done;
            if(phase>BloodPhase.Dropped || !float.IsFinite(guardHp) || guardHp is <0 or >100 ||
               !float.IsFinite(guard.sqrMagnitude) || !float.IsFinite(droppedYaw) ||
               !float.IsFinite(dropped.sqrMagnitude))return false;
            if(phase==BloodPhase.Dropped && (Mathf.Abs(dropped.x)>Street.Limit+1 ||
               Mathf.Abs(dropped.z)>Street.Limit+1 || Mathf.Abs(dropped.y)>300))return false;
            bool recovered=phase is BloodPhase.InTrunk or BloodPhase.Dropped or BloodPhase.ReturnHome
                or BloodPhase.FinalCall or BloodPhase.Done;
            bool upgraded=recovered || phase is BloodPhase.Yard or BloodPhase.Observe;
            return productTaken==recovered && batModified==upgraded &&
                batOwned==(upgraded || phase==BloodPhase.NeedModify) && (!guardKilled || upgraded);
        }
    }

    public sealed partial class PauseMenu
    {
        const int BloodWorld=1|(1<<9);
        const int BatPrice=25;
        BloodCargoProps bloodProps;
        BloodCombat bloodCombat;
        BloodPhase bloodPhase;
        int bloodPride;
        bool bloodBatOwned,bloodBatModified,bloodGuardKilled,bloodProductTaken,bloodMesa,bloodArmedExit;
        Vector3 bloodDropped;
        float bloodDropYaw,bloodExitTime,bloodAbandon;
        bool bloodAlertSeen;
        float caseHelpUntil;

        internal bool BloodActive => bloodPhase is not (BloodPhase.Locked or BloodPhase.RingPending or BloodPhase.Done);
        internal bool JesseUnlocked => schoolPhase==SchoolPhase.Completed && job==Job.Done;
        internal int BloodPride => bloodPride;
        bool CarryingRecovery => bloodPhase==BloodPhase.ReturnHome;
        Car RecoveryCar => bloodMesa?Mesa:Camino;
        bool ShopBatInHand => bloodPhase==BloodPhase.Checkout && !BloodFilm && Standing &&
            cast.IsJesse && !Phone.Visible && !Phone.Open && !Health.Dead;
        bool AtGarageBench => Within(player.position,Site.GarageBench,1.35f) &&
            walker.Interior.At(player.position)==InteriorKind.Jesse &&
            ReachBlood(Site.Bench+Vector3.up*.21f,1.87f);

        void StartBloodCargo()
        {
            DisposeBloodCargo();
            bloodProps=new BloodCargoProps();
            bloodCombat=new BloodCombat(walker,Site.Yard,GuardFell,bloodProps.Sound);
        }
        void DisposeBloodCargo()
        {
            bloodCombat?.Dispose();
            bloodCombat=null;
            bloodProps?.Dispose();
            bloodProps=null;
        }

        internal BloodCargoState CaptureBlood()=>new()
        {
            version=1, phase=bloodPhase, pride=bloodPride,
            batOwned=bloodBatOwned, batModified=bloodBatModified, guardKilled=bloodGuardKilled,
            productTaken=bloodProductTaken, firstCallSeen=bloodPhase>=BloodPhase.NeedBat,
            finalCallSeen=bloodPhase==BloodPhase.Done, armedExit=bloodArmedExit, noticed=bloodNoticed,
            inMesa=bloodMesa, dropped=bloodDropped, droppedYaw=bloodDropYaw,
            guardHp=bloodCombat?.Hp??100, guard=bloodCombat?.Position??Vector3.zero
        };

        internal void RestoreBlood(BloodCargoState data)
        {
            if(data==null || !data.Valid())data=new BloodCargoState();
            bloodPhase=!JesseUnlocked?BloodPhase.Locked:
                data.phase==BloodPhase.Locked?BloodPhase.RingPending:data.phase;
            if(data.version==0)
            {
                // Older saves had no physical case, guard or hands. Reconstruct
                // the step without billing again or applying the choice twice.
                if(bloodPhase==BloodPhase.FirstCall)bloodPhase=BloodPhase.RingPending;
                if(bloodPhase==BloodPhase.FinalCall)bloodPhase=BloodPhase.Done;
                if(bloodPhase==BloodPhase.Yard && data.guardKilled)bloodPhase=BloodPhase.Observe;
            }
            bloodProductTaken=bloodPhase is BloodPhase.ReturnHome or BloodPhase.InTrunk
                or BloodPhase.Dropped or BloodPhase.Done;
            bloodBatModified=bloodProductTaken || bloodPhase is BloodPhase.Yard or BloodPhase.Observe;
            bloodBatOwned=bloodBatModified || bloodPhase==BloodPhase.NeedModify;
            bloodGuardKilled=bloodBatModified && data.guardKilled;
            bloodPride=data.version==0 && bloodPhase!=BloodPhase.Done?0:data.pride;
            bloodMesa=data.inMesa;
            bloodDropped=data.dropped;
            bloodDropYaw=data.droppedYaw;
            bloodArmedExit=data.armedExit;
            bloodNoticed=data.noticed;
            bloodExitTime=bloodBannerTime=bloodAbandon=bloodCallTime=caseHelpUntil=0;
            bloodAlertSeen=bloodConnected=false;
            bloodCallLine=0;
            Wheel.SyncBat(bloodBatOwned,bloodBatModified);
            if(bloodProps==null)return;
            bloodProps.HideTools();
            bloodProps.ShowShopBat(!bloodBatOwned && bloodPhase!=BloodPhase.Checkout);
            bloodCombat.SetGuard(false,false);
            bloodCombat.Restore(bloodGuardKilled,data.guardHp,data.guard);
            if(bloodPhase is BloodPhase.Locked or BloodPhase.RingPending)return;
            if(CarryingRecovery || bloodPhase==BloodPhase.Checkout)FreeHands();
            PlaceRecovery();
            if(BloodActive && !manualRoute && !jobRoute.HasValue)GuideBlood();
        }

        void PlaceRecovery()
        {
            switch(bloodPhase)
            {
                case BloodPhase.Observe:
                case BloodPhase.Yard:
                    props.PlaceRecovered(Site.ProductPoint,Quaternion.identity);
                    break;
                case BloodPhase.ReturnHome:
                    props.Carry(player);
                    break;
                case BloodPhase.InTrunk:
                    props.InCargo(RecoveryCar);
                    break;
                case BloodPhase.Dropped:
                    props.PlaceRecovered(bloodDropped,Quaternion.Euler(0,bloodDropYaw,0));
                    break;
                case BloodPhase.Done:
                case BloodPhase.FinalCall:
                    // Mat top at 6 mm, case feet 140 mm below the pivot.
                    props.PlaceRecovered(Site.Bench+Vector3.up*.146f,Quaternion.Euler(0,180,0));
                    break;
                default:
                    props.HideBox();
                    break;
            }
            RefreshGuard();
        }

        void RefreshGuard()
        {
            // Keep the busy rig local to the yard. A corpse remains in place
            // until the player has left, even after the case is picked up.
            bool local=bloodBatModified && BloodActive && !BloodPhone &&
                (player.position-Site.Yard).sqrMagnitude<190*190;
            bloodCombat.SetGuard(local,local && bloodPhase!=BloodPhase.Yard);
        }

        void SetBloodStep(BloodPhase next,bool checkpoint=true)
        {
            bloodPhase=next;
            visibleObjective=null;
            bloodProps.ShowShopBat(!bloodBatOwned && next!=BloodPhase.Checkout);
            Wheel.SyncBat(bloodBatOwned,bloodBatModified);
            PlaceRecovery();
            GuideBlood();
            if(!checkpoint)return;
            checkpointRequested=true;
            RequestAutosave();
        }

        void GuardFell()
        {
            if(bloodGuardKilled)return;
            bloodGuardKilled=true;
            visibleObjective=null;
            checkpointRequested=true;
            RequestAutosave();
        }

        void FinishBloodFilm(bool bench)
        {
            bloodProps.HideTools();
            if(bench)
            {
                bloodBatModified=true;
                Wheel.FreeHand();
                SetBloodStep(BloodPhase.Yard);
                StoryNotice("Бита с гвоздями   ·   TAB   Оружие");
            }
            else
            {
                SetBloodStep(BloodPhase.Observe);
                caseHelpUntil=Time.time+5.5f;
            }
        }

        bool ReachBlood(Vector3 spot,float reach)
        {
            Vector3 from=player.position+Vector3.up*(Quiet?1.00f:1.28f);
            Vector3 delta=spot-from;
            float length=delta.magnitude;
            return length<=reach && (length<.2f ||
                !Physics.Raycast(from,delta/length,length-.15f,BloodWorld,QueryTriggerInteraction.Ignore));
        }

        bool AtRack => SportsDoors.Inside(player.position) && Near(Site.ShopStand,1.51f) &&
            ReachBlood(Site.Shop+new Vector3(10,1.21f,14.06f),1.92f);
        bool AtCounter => SportsDoors.Inside(player.position) && Near(Site.Till,1.53f) &&
            ReachBlood(Site.Shop+new Vector3(5.5f,1.31f,4.55f),1.94f);
        bool BesideCase => ReachBlood(Site.ProductPoint+Vector3.up*.045f,1.93f);
        bool BesideDrop => ReachBlood(bloodDropped+Vector3.up*.09f,2.1f);

        bool TryDropRecovery()
        {
            // Validate room for the actual parcel before removing it from the
            // actor's hands. This also keeps it out of closed vehicles and walls.
            Vector3 forward=player.forward*.78f;
            Vector3 from=player.position+Vector3.up*.83f;
            if(Physics.SphereCast(from,.23f,player.forward,out _,forward.magnitude,
                    BloodWorld,QueryTriggerInteraction.Ignore) ||
                !Physics.Raycast(from+forward,Vector3.down,out var floor,1.33f,
                    BloodWorld,QueryTriggerInteraction.Ignore) || floor.normal.y<.92f)return false;
            Vector3 centre=floor.point+Vector3.up*.145f;
            Quaternion angle=Quaternion.Euler(0,player.eulerAngles.y,0);
            if(Physics.CheckBox(centre,new Vector3(.307f,.126f,.213f),angle,
                BloodWorld,QueryTriggerInteraction.Ignore))return false;
            bloodDropYaw=player.eulerAngles.y;
            bloodDropped=centre;
            SetBloodStep(BloodPhase.Dropped,false);
            return true;
        }

        bool ExitHouse(float dt)
        {
            // The garage is another Jesse interior. It must not arm a new call.
            Vector3 relative=player.position-JesseHouseSite.Centre;
            bool indoors=walker.Interior.At(player.position)==InteriorKind.Jesse;
            if(indoors)
            {
                if(relative.x> -11)bloodArmedExit=true;
                bloodExitTime=0;
                return false;
            }
            if(!bloodArmedExit)return false;
            if(relative.sqrMagnitude>38*38)
            {
                bloodArmedExit=false;
                bloodExitTime=0;
                return false;
            }
            bloodExitTime+=dt;
            if(bloodExitTime<1.9f || !Ready || SaveBlockedReason!=null)return false;
            bloodArmedExit=false;
            if(!BeginMissionHistory()){bloodArmedExit=true;return false;}
            manualRoute=false;
            BeginBloodCall(false);
            return true;
        }

        static bool BloodKey(KeyCode key,KeyCode probeKey)=>Probe.Active?probeKey==key:Hit(key);

        bool AdvanceBlood(float dt,bool use,KeyCode probeKey)
        {
            if(bloodProps==null || !JesseUnlocked || !cast || Paused || Choosing)return false;
            if(!cast.IsJesse)
            {
                if(bloodProps.Bat.gameObject.activeSelf || bloodProps.Iron.gameObject.activeSelf)bloodProps.HideTools();
                bloodArmedExit=false;
                bloodExitTime=bloodBannerTime=0;
                return false;
            }
            bloodBannerTime=Mathf.Max(0,bloodBannerTime-dt);
            if(BloodPhone)return AdvanceBloodCall(dt,probeKey);
            if(bloodPhase==BloodPhase.Locked)bloodPhase=BloodPhase.RingPending;
            if(bloodPhase==BloodPhase.RingPending)return ExitHouse(dt);

            bool ready=Standing && !CabinActive && !SleepBusy && !Phone.Visible && !Phone.Open &&
                !walker.SwitchInputLocked && !AppearanceControlLocked;
            bool combat=ready && !CarryingRecovery && !Wheel.Equipped && !Keys.InHand && !Cash.InHand &&
                bloodPhase!=BloodPhase.Checkout && !gun.Drawn;
            bool swing=Probe.Active?walker.TestFire || probeKey==KeyCode.Mouse0:Input.GetMouseButtonDown(0);
            bool shopping=ShopBatInHand;
            var bat=bloodProps.ShowHand(shopping || combat && Wheel.BatEquipped,bloodBatModified);
            RefreshGuard();
            bloodCombat.Advance(dt,combat,swing,shopping?null:bat,bloodBatModified);
            if(!BloodActive)return false;
            if(bloodPhase is BloodPhase.InTrunk or BloodPhase.ReturnHome && !manualRoute &&
                jobRoute.HasValue && !bloodCombat.Swinging)
            {
                var destination=BloodDestination;
                if((jobRoute.Value-new Vector2(destination.x,destination.z)).sqrMagnitude>16)RouteTo(destination);
            }
            if(bloodCombat.Alert && !bloodAlertSeen)
            {
                bloodNoticed=bloodAlertSeen=true;
                StoryNotice("Вас заметили");
            }
            if(!bloodCombat.Alert)bloodAlertSeen=false;
            bool cancel=Probe.Active?probeKey==KeyCode.Backspace:Input.GetKey(KeyCode.Backspace);
            bloodAbandon=cancel && !Phone.Visible && !Phone.Open && !CabinActive && !walker.Fuel.Active?bloodAbandon+dt:0;
            if(bloodAbandon>=1.5f){FailMission("Вы оставили задание");return true;}
            if(bloodPhase==BloodPhase.Checkout && !SportsDoors.Inside(player.position))
            {
                bloodProps.HideTools();
                SetBloodStep(BloodPhase.NeedBat,false);
                StoryNotice("Бита осталась в магазине");
                return true;
            }
            if(!ready || bloodCombat.Swinging || bloodCombat.Stunned)return false;
            if(bloodPhase==BloodPhase.Yard && Near(Site.YardCover,3.35f))
            {
                BeginBloodFilm(false);
                return true;
            }
            // A player arriving through a side lane can deliberately forgo
            // the lookout. Never move them across the yard for a cutscene.
            if(bloodPhase==BloodPhase.Yard && (player.position-Site.ProductPoint).sqrMagnitude<12*12)
                SetBloodStep(BloodPhase.Observe);
            if(!use)
            {
                // With a shop item in hand leave pause and map available, but
                // prevent the phone or inventory from taking over the same arm.
                return bloodPhase==BloodPhase.Checkout &&
                    (BloodKey(KeyCode.Tab,probeKey) || BloodKey(KeyCode.P,probeKey) ||
                     BloodKey(KeyCode.UpArrow,probeKey) || BloodKey(KeyCode.Return,probeKey));
            }

            switch(bloodPhase)
            {
                case BloodPhase.NeedBat when AtRack:
                    FreeHands();
                    SetBloodStep(BloodPhase.Checkout,false);
                    cues.Accept();
                    return true;
                case BloodPhase.Checkout when AtRack:
                    bloodProps.HideTools();
                    SetBloodStep(BloodPhase.NeedBat,false);
                    cues.Back();
                    return true;
                case BloodPhase.Checkout when AtCounter:
                    if(!Ledger.SpendCash(true,BatPrice,"Good Sport Dick · бита"))
                    {
                        StoryNotice("Для покупки нужно $25 наличными");
                        return true;
                    }
                    bloodProps.HideTools();
                    bloodBatOwned=true;
                    SetBloodStep(BloodPhase.NeedModify);
                    StoryNotice("Куплено   ·   Бейсбольная бита   ·   TAB   Оружие");
                    cues.Accept();
                    return true;
                case BloodPhase.NeedModify when AtGarageBench:
                    BeginBloodFilm(true);
                    return true;
                case BloodPhase.Observe when BesideCase:
                case BloodPhase.Dropped when BesideDrop:
                    FreeHands();
                    bloodProps.HideTools();
                    bloodProductTaken=true;
                    caseHelpUntil=Time.time+5.5f;
                    SetBloodStep(BloodPhase.ReturnHome,false);
                    cues.Accept();
                    return true;
                case BloodPhase.ReturnHome when AtGarageBench:
                    if(Phone.Comms.State!=Mobile.Line.Idle)Phone.Comms.HangUp(true);
                    BeginBloodCall(true);
                    return true;
                case BloodPhase.ReturnHome:
                    if(CargoVehicle is Car target)
                    {
                        if(target.TrunkOpen)
                        {
                            bloodMesa=target==Mesa;
                            SetBloodStep(BloodPhase.InTrunk);
                            cues.Accept();
                        }
                        else if(!target.TrunkMoving)StoryNotice(target==Mesa?"E   Открыть багажник":"E   Откинуть борт");
                        return true;
                    }
                    if(!TryDropRecovery())StoryNotice("Здесь нет места для коробки");
                    return true;
                case BloodPhase.InTrunk when RecoveryCar.AtTrunk && RecoveryCar.TrunkOpen:
                    FreeHands();
                    bloodProps.HideTools();
                    SetBloodStep(BloodPhase.ReturnHome,false);
                    cues.Accept();
                    return true;
            }
            return false;
        }
    }
}
