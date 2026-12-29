using System;
using UnityEngine;

namespace ABQ
{
    // Detached data only. Loading always reconstructs the world in a fresh scene.
    [Serializable]
    internal sealed class GameState
    {
        public bool jesse;
        public double activeSeconds;
        public long clockTicks;
        public int cash,bank;
        public string objective;
        public SavedHero active,other;
        public bool hasOther;
        public SavedVitals walterHealth,jesseHealth;
        public SavedAccount walterMoney,jesseMoney;
        public SavedItems items;
        public SavedCar mesa,camino;
        public SavedCoach coach;
        public SavedPhone[] phones;
        public StoryState story;
        public SchoolState school;
        // Optional in version-one saves. Neither snapshot contains further history.
        public string missionOrigin,missionStep;

        internal bool Valid()
        {
            if(!double.IsFinite(activeSeconds) || activeSeconds<0 || activeSeconds>1e10 ||
                new GameClock().AtSeconds(activeSeconds).Ticks!=clockTicks ||
                !active.Valid() || hasOther && !other.Valid() ||
                !walterHealth.Valid(100) || !jesseHealth.Valid(115) ||
                walterMoney==null || !walterMoney.Valid() || jesseMoney==null || !jesseMoney.Valid() ||
                mesa==null || !mesa.Valid() || camino==null || !camino.Valid() || !coach.Valid() ||
                items==null || !items.Valid(mesa.trunk,camino.trunk) ||
                phones==null || phones.Length!=2 || phones[0]==null || !phones[0].Valid(PhoneBook.Walter.Length) ||
                phones[1]==null || !phones[1].Valid(PhoneBook.Jesse.Length) ||
                story==null || !story.Valid() || school!=null && !school.Valid() || jesse && story.RequiresWalter)return false;
            var account=jesse?jesseMoney:walterMoney;
            return cash==account.cash && bank==account.bank && (!camino.seated || jesse) &&
                (!mesa.running || HouseKeys.IgnitionSaved(items)) && (!camino.running || camino.jesseIgnition) &&
                !(mesa.seated && camino.seated || coach.inside && (mesa.seated || camino.seated));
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
                if(Phone.Comms.State!=Mobile.Line.Idle)return "Завершите звонок";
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
                jesse=cast.IsJesse,activeSeconds=Clock.ActiveSeconds,clockTicks=Clock.Now.Ticks,
                cash=wallet.Cash,bank=wallet.Bank,objective=SaveObjective,
                walterMoney=Ledger.For(false).Capture(),jesseMoney=Ledger.For(true).Capture(),
                walterHealth=Health.Capture(false),jesseHealth=Health.Capture(true),
                items=Wheel.CaptureItems(),phones=Phone.CapturePhones(),
                mesa=walker.MesaCar.CaptureCar(),camino=walker.JesseCar.CaptureCar(),
                coach=walker.Rv.CaptureCoach(),story=CaptureStory(),school=CaptureSchool()
            };
            walker.RememberHeroes(data);
            if(includeMission && (OnJob || SchoolActive || suspended))
            {
                data.missionOrigin=missionOrigin;
                data.missionStep=missionStep;
            }
            return data;
        }

        internal void RestoreGame(GameState data)
        {
            if(data!=null && data.school==null)data.school=new SchoolState();
            if(data==null || !data.Valid())throw new ArgumentException("Повреждены данные сохранения");
            if(walker.Rv==null)throw new InvalidOperationException("Сцена ещё загружается");
            Clock.Restore(data.activeSeconds);
            Ledger.Restore(data.walterMoney,data.jesseMoney);
            Health.Restore(data.walterHealth,data.jesseHealth);
            walker.MesaCar.RestoreCar(data.mesa);
            walker.JesseCar.RestoreCar(data.camino);
            walker.Rv.RestoreCoach(data.coach);
            Physics.SyncTransforms();
            walker.RestoreHeroes(data);
            // ApplyPrepared resets the new actor's passive healing delay on a normal switch.
            Health.RestoreRest((data.jesse?data.jesseHealth:data.walterHealth).rest);
            Phone.RestorePhones(data.phones);
            Wheel.RestoreItems(data.items,walker.MesaCar.CabinFrame);
            walker.MesaCar.RestoreTrunk(data.mesa.trunk);
            walker.JesseCar.RestoreTrunk(data.camino.trunk);
            RestoreStory(data.story);
            RestoreSchool(data.school);
            RestoreMissionHistory(data);
            Physics.SyncTransforms();
        }
    }
}
