using System;
using UnityEngine;

namespace ABQ
{
    internal enum BloodPhase : byte { Locked, RingPending, FirstCall, NeedBat, NeedModify, Yard, ReturnHome, FinalCall, Done }

    [Serializable]
    internal sealed class BloodCargoState
    {
        public BloodPhase phase;
        public int pride;
        public bool batOwned,batModified,guardKilled,productTaken,firstCallSeen,finalCallSeen;
        public bool Valid() => (uint)phase<=(uint)BloodPhase.Done && pride>=-1 && pride<=1;
    }

    public sealed partial class PauseMenu
    {
        BloodCargoProps bloodProps;
        BloodPhase bloodPhase=BloodPhase.Locked;
        int bloodPride;
        bool bloodBatOwned,bloodBatModified,bloodGuardKilled,bloodProductTaken;
        float bloodCallTime;
        float bloodExitTime;
        int bloodCallLine;
        bool bloodCallFinal;
        internal bool BloodActive => bloodPhase is >= BloodPhase.RingPending and < BloodPhase.Done;
        internal bool JesseUnlocked => schoolPhase==SchoolPhase.Completed || job==Job.Done;
        internal int BloodPride => bloodPride;
        static readonly string[] PeteFirst={
            "Джесси, слушай… у нас проблема.",
            "Партию забрали. Какой-то отморозок работает на типа по имени Туко.",
            "Он сказал, что везёт всё на свалку. Мне кажется, он хочет отдать товар этому Туко.",
            "Я не знаю, кто такой Туко, но он уже знает про качество. И велел нам завязывать."
        };
        static readonly string[] PeteFinal={
            "Ты забрал товар?",
            "Ладно. Я никому не скажу, как ты его вернул.",
            "Только давай без новых сюрпризов, Джесси."
        };

        void StartBloodCargo()
        {
            bloodProps?.Dispose();
            bloodProps=new BloodCargoProps(walker);
        }
        void DisposeBloodCargo(){bloodProps?.Dispose();bloodProps=null;}
        internal BloodCargoState CaptureBlood() => new(){phase=bloodPhase,pride=bloodPride,batOwned=bloodBatOwned,batModified=bloodBatModified,guardKilled=bloodGuardKilled,productTaken=bloodProductTaken,firstCallSeen=bloodPhase>=BloodPhase.NeedBat,finalCallSeen=bloodPhase==BloodPhase.Done};
        internal void RestoreBlood(BloodCargoState data)
        {
            data??=new BloodCargoState();
            if(!data.Valid())data=new BloodCargoState();
            // Saves written before this mission have no state field. Once the
            // school chapter is complete, migrate them to the invitation.
            bloodPhase=JesseUnlocked?(data.phase==BloodPhase.Locked?BloodPhase.RingPending:data.phase):BloodPhase.Locked;
            bloodPride=data.pride;bloodBatOwned=data.batOwned;bloodBatModified=data.batModified;bloodGuardKilled=data.guardKilled;bloodProductTaken=data.productTaken;
            bloodCallTime=0;bloodExitTime=0;bloodCallLine=0;bloodCallFinal=false;
            bloodProps?.ShowShopBat(bloodPhase==BloodPhase.NeedBat);
            bloodProps?.ShowGuard(bloodPhase==BloodPhase.Yard);
            bloodProps?.ShowModifiedBat(bloodBatModified&&bloodPhase>=BloodPhase.Yard&&bloodPhase< BloodPhase.Done);
        }
        void BeginBloodCall(bool final)
        {
            bloodCallFinal=final;bloodCallLine=0;bloodCallTime=0;bloodPhase=final?BloodPhase.FinalCall:BloodPhase.FirstCall;
            HandsBusy=true;Phone.EndJesseCall();
        }
        bool AdvanceBloodCall(float dt)
        {
            bloodCallTime+=dt;
            var lines=bloodCallFinal?PeteFinal:PeteFirst;
            if(bloodCallTime>Mathf.Max(2.2f,lines[bloodCallLine].Length*.035f+1.4f))
            {bloodCallTime=0;if(++bloodCallLine>=lines.Length){HandsBusy=false;if(bloodCallFinal){bloodPhase=BloodPhase.Done;bloodProps.ShowGuard(false);RequestAutosave();}else{bloodPhase=BloodPhase.NeedBat;bloodProps.ShowShopBat(true);StoryNotice("Купите биту в Good Sport Dick");}return true;}}
            return true;
        }
        bool AdvanceBlood(float dt,bool use)
        {
            if(bloodProps==null||!JesseUnlocked||bloodPhase==BloodPhase.Locked||Paused||Choosing)return false;
            if(bloodPhase is BloodPhase.FirstCall or BloodPhase.FinalCall)return AdvanceBloodCall(dt);
            if(!cast.IsJesse)return false;
            if(bloodPhase==BloodPhase.RingPending)
            {
                var inside=walker.Interior.At(player.position)==InteriorKind.Jesse;
                if(!inside)
                {
                    bloodExitTime+=dt;
                    if(bloodExitTime>=1.8f){BeginBloodCall(false);return true;}
                }
                else bloodExitTime=0;
                return false;
            }
            if(bloodPhase==BloodPhase.NeedBat)
            {
                bloodProps.ShowShopBat(true);
                if(use&&Near(bloodProps.ShopStand,3.8f))
                {
                    if(!Ledger.SpendCash(true,80,"Good Sport Dick · бита")){StoryNotice("Нужно $80 на биту");return true;}
                    bloodBatOwned=true;bloodPhase=BloodPhase.NeedModify;bloodProps.ShowShopBat(false);StoryNotice("Вернитесь в гараж Джесси и подготовьте биту");RequestAutosave();return true;
                }
                return false;
            }
            if(bloodPhase==BloodPhase.NeedModify)
            {
                if(use&&Near(bloodProps.GarageBench,4.2f))
                {bloodBatModified=true;bloodPhase=BloodPhase.Yard;bloodProps.ShowModifiedBat(true);bloodProps.ShowGuard(true);StoryNotice("Найдите головореза на свалке");RequestAutosave();return true;}
                return false;
            }
            if(bloodPhase==BloodPhase.Yard)
            {
                bool attack=use||!Probe.Active&&Input.GetMouseButtonDown(0);
                if(attack&&bloodBatModified&&bloodProps.Enforcer&&!bloodProps.EnforcerDead &&
                    (player.position-bloodProps.GuardPoint).sqrMagnitude<3.2f*3.2f)
                {bloodGuardKilled=true;bloodPride=Mathf.Clamp(bloodPride+1,-1,1);bloodProps.KillGuard();bloodProps.ShowGuard(true);StoryNotice("Заберите товар");RequestAutosave();return true;}
                if(use&&bloodProps.Product&&(player.position-bloodProps.ProductPoint).sqrMagnitude<2.1f*2.1f &&
                    (bloodProps.GuardPoint-player.position).sqrMagnitude>4f*4f && Quiet)
                {bloodProductTaken=true;bloodPride=Mathf.Clamp(bloodPride-1,-1,1);bloodPhase=BloodPhase.ReturnHome;bloodProps.Product.gameObject.SetActive(false);StoryNotice("Уезжайте со свалки и оставьте товар в гараже");RequestAutosave();return true;}
                return false;
            }
            if(bloodPhase==BloodPhase.ReturnHome)
            {
                if(use&&Near(bloodProps.GarageBench,4.2f)){bloodProps.PlaceProductAtGarage();bloodPhase=BloodPhase.FinalCall;BeginBloodCall(true);return true;}
                return false;
            }
            return false;
        }
        internal bool DrawBloodObjective()
        {
            if(!HudVisible||!cast||!JesseUnlocked||bloodPhase==BloodPhase.Locked)return false;
            if(bloodPhase is BloodPhase.FirstCall or BloodPhase.FinalCall)
            {
                var lines=bloodCallFinal?PeteFinal:PeteFirst;
                float a=Mathf.Clamp01(Mathf.Min(bloodCallTime/.15f,1));
                Box(0,sh-168,sw,168,Opacity(Color.black,.72f));
                Strong(60,sh-154,sw-120,30,"ТОЩИЙ ПИТ",19,Gold,TextAnchor.MiddleLeft);
                OutlinedLine(lines[Mathf.Clamp(bloodCallLine,0,lines.Length-1)],null,null,sh-111,sw-120,a);
                return true;
            }
            string text=bloodPhase switch
            {
                BloodPhase.RingPending=>"Выйдите из дома Джесси",
                BloodPhase.NeedBat=>"Купите биту в Good Sport Dick",
                BloodPhase.NeedModify=>"Подготовьте биту в гараже Джесси",
                BloodPhase.Yard=>Quiet?"Подкрадитесь к товару и нажмите F":"Найдите товар на свалке",
                BloodPhase.ReturnHome=>"Вернитесь в гараж Джесси",
                _=>null
            };
            if(text!=null){Objective(text,null);return true;}
            return false;
        }
    }
}
