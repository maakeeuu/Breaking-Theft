using System;
using UnityEngine;

namespace ABQ
{
    // Detached data only. Loading always reconstructs the world in a fresh scene.
    [Serializable]
    internal sealed class GameState
    {
        public bool jesse;
        public int mapRevision;
        public SavedDucati ducati;
        public double activeSeconds;
        public long clockTicks;
        public int cash,bank;
        public string objective;
        public SavedHero active,other;
        public bool hasOther;
        public SavedVitals walterHealth,jesseHealth;
        public SavedAccount walterMoney,jesseMoney;
        public SavedCloset walterCloset,jesseCloset;
        public SavedItems items;
        public SavedCar mesa,camino;
        public SavedCoach coach;
        public SavedPhone[] phones;
        public SavedTelevision[] televisions;
        public StoryState story;
        public SchoolState school;
        public BloodCargoState blood;
        // Optional in version-one saves. Neither snapshot contains further history.
        public string missionOrigin,missionStep;

        internal bool Valid()
        {
            if(!double.IsFinite(activeSeconds) || activeSeconds<0 || activeSeconds>1e10 ||
                new GameClock().AtSeconds(activeSeconds).Ticks!=clockTicks ||
                !active.Valid() || hasOther && !other.Valid() ||
                !walterHealth.Valid(100) || !jesseHealth.Valid(115) ||
                walterMoney==null || !walterMoney.Valid() || jesseMoney==null || !jesseMoney.Valid() ||
                walterCloset!=null && !walterCloset.Valid(false) || jesseCloset!=null && !jesseCloset.Valid(true) ||
                !ducati.Valid() || mesa==null || !mesa.Valid() || camino==null || !camino.Valid() || !coach.Valid() ||
                items==null || !items.Valid(mesa.trunk,camino.trunk) ||
                phones==null || phones.Length!=2 || phones[0]==null || !phones[0].Valid(PhoneBook.Walter.Length) ||
                phones[1]==null || !phones[1].Valid(PhoneBook.Jesse.Length) ||
                story==null || !story.Valid() || school!=null && !school.Valid() || blood!=null && !blood.Valid() || jesse && story.RequiresWalter)return false;
            // Invitations belong to the world. Once accepted only Jesse can
            // occupy this chapter, and neither of the other jobs may be live.
            if(blood!=null && blood.phase is not (BloodPhase.Locked or BloodPhase.RingPending or BloodPhase.Done))
            {
                if(!jesse || story.phase!=PauseMenu.Job.Done || story.suspended ||
                    school?.phase!=SchoolPhase.Completed)return false;
                if(blood.version>=1 && blood.phase is (BloodPhase.FirstCall or BloodPhase.FinalCall))return false;
            }
            var account=jesse?jesseMoney:walterMoney;
            return cash==account.cash && bank==account.bank && (!camino.seated || jesse) &&
                (!mesa.running || HouseKeys.IgnitionSaved(items)) && (!camino.running || camino.jesseIgnition) &&
                !(mesa.seated && camino.seated || coach.inside && (mesa.seated || camino.seated));
        }

        // A checkpoint is a separate GameState and passes through this same
        // migration on restore. Do not shift the surrounding city or the roads.
        internal const int CurrentLayout=2;
        internal static Vector3 FromOldLayout(Vector3 p)
        {
            var school=p+CityBuildings.SchoolCentre-new Vector3(240f,.652f,279.9f);
            if(SchoolGround.OnLot(school))return school;
            var lot=p-new Vector3(110,-.039f,-.7f);
            if(Mathf.Abs(lot.x)<=FuelStations.LotHalfWidth && Mathf.Abs(lot.z)<=FuelStations.LotHalfDepth)
                return FuelStations.CentreAt(0)+lot;
            if(p.x>=165 && p.x<=185 && Mathf.Abs(p.z+27.1f)<=Street.LaunchHalfWidth)
                return p+new Vector3(Street.LaunchStart-165,0,Street.LaunchZ+27.1f);
            return p;
        }

        internal void RestoreLayout()
        {
            if(mapRevision>=CurrentLayout)return;
            Vector3 Relocate(Vector3 p)
            {
                if(mapRevision==0)return FromOldLayout(p);
                // Revision 1 had the launcher beside the school. Move the
                // deck occupants only, preserving heights and lateral offset.
                if(p.x>=385 && p.x<=405 && Mathf.Abs(p.z-316.1f)<=Street.LaunchHalfWidth)
                    return p+new Vector3(Street.LaunchStart-385,0,Street.LaunchZ-316.1f);
                return p;
            }
            void Move(ref SavedPose pose)=>pose.position=Relocate(pose.position);
            void MovePin(ref Vector2 pin)
            {
                var legacy=mapRevision==0?new Vector2(158,-27.1f):new Vector2(378,316.1f);
                if((pin-legacy).sqrMagnitude<.01f){pin=LaunchRamp.Entry(0);return;}
                var point=Relocate(new Vector3(pin.x,0,pin.y));
                pin=new Vector2(point.x,point.z);
            }
            Move(ref active.pose);
            if(hasOther)Move(ref other.pose);
            Move(ref mesa.pose);Move(ref camino.pose);Move(ref coach.pose);
            if(ducati.present)Move(ref ducati.pose);
            Move(ref items.keyPose);Move(ref items.gunPose);
            for(int i=0;i<items.loose.Length;i++)Move(ref items.loose[i].pose);
            Move(ref story.truckOrigin);
            if(story.hasTarget)MovePin(ref story.target);
            if(story.hasPrior)MovePin(ref story.prior);
            if(story.hasJobRoute)MovePin(ref story.jobRoute);
            if(story.otherHasTarget)MovePin(ref story.otherTarget);
            mapRevision=CurrentLayout;
        }

        internal static bool TimeValid(long ticks)=>ticks>0 && ticks<=DateTime.MaxValue.Ticks;
    }

    [Serializable]
    internal struct SavedPose
    {
        public Vector3 position;
        public Quaternion rotation;
        internal SavedPose(Transform t)
        {
            position=t.position;
            rotation=t.rotation;
        }
        internal void Apply(Transform t)=>t.SetPositionAndRotation(position,rotation);
        internal bool Valid()=>Mathf.Abs(position.x)<=Street.Limit+10 && Mathf.Abs(position.z)<=Street.Limit+10 &&
            Mathf.Abs(position.y)<500 && Mathf.Abs(Quaternion.Dot(rotation,rotation)-1)<.01f;
    }

    [Serializable]
    internal struct SavedHero
    {
        public SavedPose pose;
        public float yaw,pitch,range;
        public bool below;
        internal SavedHero(HeroCheckpoint c)
        {
            pose=new SavedPose{position=c.Position,rotation=c.Rotation};
            yaw=c.Yaw;pitch=c.Pitch;range=c.Distance;below=c.Below;
        }
        internal HeroCheckpoint Checkpoint=>new(pose.position,pose.rotation,yaw,pitch,range,below);
        internal bool Valid()=>pose.Valid() && float.IsFinite(yaw) && float.IsFinite(pitch) && range>0 && range<50;
    }

    internal sealed partial class HeroSession
    {
        internal HeroCheckpoint? Previous(bool jesse)=>last[jesse?1:0];
        internal void Restore(GameState data)
        {
            last[0]=last[1]=null;
            if(data.hasOther)Remember(!data.jesse,data.other.Checkpoint);
        }
    }

    public sealed partial class Walk
    {
        internal SavedHero BloodHomeCheckpoint()
        {
            // The house can be streamed out while the player is at the yard.
            // Keep the surveyed upstairs landing as a fallback in that case.
            var home=FindHome(true) ?? new HeroCheckpoint(
                JesseHouseSite.Centre+new Vector3(.4f,.336f,-.92f),JesseHouseSite.Facing,180,9,1.86f,false);
            return new SavedHero(home);
        }

        internal bool UnsafeSavePosition=>Fall.Active || WorldSeatActive || WorldTraversalActive || Jumping ||
            Pool.Wet || access.Moving || windowActive || SwitchInputLocked ||
            (!body.enabled && !Car.Seated && Rv?.Driving!=true);

        internal void RememberHeroes(GameState data)
        {
            data.active=new SavedHero(CurrentCheckpoint);
            var prior=heroSession.Previous(!data.jesse);
            data.hasOther=prior.HasValue;
            if(data.hasOther)data.other=new SavedHero(prior.Value);
        }

        internal void RestoreHeroes(GameState data)
        {
            heroSession.Restore(data);
            ClearGroundMotion();
            actorCast.ApplyPrepared(this,data.jesse,data.active.Checkpoint);
            Environment.Reset(transform.position,menu.SkyMinutes);
            driver=data.mesa.seated?MesaCar:data.camino.seated?JesseCar:null;
            driver?.RestoreDriver(data.mesa.seated?data.mesa:data.camino);
            if(data.coach.inside)Rv.RestoreCabin(data.coach);
        }
    }

    public sealed partial class PauseMenu
    {
        internal bool CanCaptureGame=>SaveBlockedReason==null;
        internal string SaveBlockedReason
        {
            get
            {
                if(!walker || Wheel==null || walker.Rv==null)return "Дождитесь загрузки игры";
                if(Health.Dead || walker.Fall.Active)return "Дождитесь восстановления";
                if(SleepBusy || UsingHatch || Choosing || walker.UnsafeSavePosition)return "Завершите действие";
                if(BloodPhone || Phone.Comms.State!=Mobile.Line.Idle)return "Завершите звонок";
                if(bloodCombat!=null && (bloodCombat.Alert || bloodCombat.Swinging || bloodCombat.Stunned))
                    return "Выйдите из боя";
                if(walker.Fuel.Active || walker.Car.FuelProgress>0)return "Завершите заправку";
                if(!Keys.StableForSave || !Cash.StableForSave || !gun.StableForSave)return "Дождитесь конца действия";
                if(!walker.MesaCar.StableForSave || !walker.JesseCar.StableForSave ||
                    !walker.Rv.Drive.CanExit || walker.Rv.Drive.Cranking || walker.Rv.MovingThroughDoor)
                    return "Остановите машину и дождитесь конца действия";
                if(!StoryCanSave || FilmReleased || batch!=null)return "Дождитесь конца сцены";
                return null;
            }
        }

        internal GameState CaptureGame(bool includeMission=true)
        {
            string reason=SaveBlockedReason;
            if(reason!=null)throw new InvalidOperationException(reason);
            var wallet=Ledger.For(cast.IsJesse);
            var data=new GameState
            {
                mapRevision=GameState.CurrentLayout,
                ducati=walker.Ducati?walker.Ducati.CaptureParked():default,
                jesse=cast.IsJesse,activeSeconds=Clock.ActiveSeconds,clockTicks=Clock.Now.Ticks,
                cash=wallet.Cash,bank=wallet.Bank,objective=SaveObjective,
                walterMoney=Ledger.For(false).Capture(),jesseMoney=Ledger.For(true).Capture(),
                walterCloset=cast.Closet(false).Copy(),jesseCloset=cast.Closet(true).Copy(),
                walterHealth=Health.Capture(false),jesseHealth=Health.Capture(true),
                items=Wheel.CaptureItems(),phones=Phone.CapturePhones(),
                televisions=walker.Televisions.Capture(),
                mesa=walker.MesaCar.CaptureCar(),camino=walker.JesseCar.CaptureCar(),
                coach=walker.Rv.CaptureCoach(),story=CaptureStory(),school=CaptureSchool(),blood=CaptureBlood()
            };
            walker.RememberHeroes(data);
            if(includeMission && (OnJob || SchoolActive || BloodActive || suspended))
            {
                data.missionOrigin=missionOrigin;
                data.missionStep=missionStep;
            }
            return data;
        }

        internal void RestoreGame(GameState data)
        {
            if(data!=null && data.school==null)data.school=new SchoolState();
            if(data!=null && data.blood==null)data.blood=new BloodCargoState();
            if(data==null || !data.Valid())throw new ArgumentException("Повреждены данные сохранения");
            if(walker.Rv==null)throw new InvalidOperationException("Сцена ещё загружается");
            data.RestoreLayout();
            Clock.Restore(data.activeSeconds);
            Ledger.Restore(data.walterMoney,data.jesseMoney);
            Health.Restore(data.walterHealth,data.jesseHealth);
            walker.MesaCar.RestoreCar(data.mesa);
            walker.JesseCar.RestoreCar(data.camino);
            walker.Rv.RestoreCoach(data.coach);
            if(walker.Ducati && data.ducati.present)walker.Ducati.RestoreParked(data.ducati);
            Physics.SyncTransforms();
            cast.RestoreClosets(data.walterCloset,data.jesseCloset);
            walker.RestoreHeroes(data);
            // ApplyPrepared resets the new actor's passive healing delay on a normal switch.
            Health.RestoreRest((data.jesse?data.jesseHealth:data.walterHealth).rest);
            Phone.RestorePhones(data.phones);
            walker.Televisions.Restore(data.televisions);
            Wheel.RestoreItems(data.items,walker.MesaCar.CabinFrame);
            walker.MesaCar.RestoreTrunk(data.mesa.trunk);
            walker.JesseCar.RestoreTrunk(data.camino.trunk);
            RestoreStory(data.story);
            RestoreSchool(data.school);
            RestoreBlood(data.blood);
            RestoreMissionHistory(data);
            Physics.SyncTransforms();
        }
    }
}
