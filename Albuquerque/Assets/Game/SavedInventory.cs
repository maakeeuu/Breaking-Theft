using System;
using UnityEngine;

namespace ABQ
{
    [Serializable]
    internal struct SavedVitals
    {
        public float hp,rest,relief;
        public int kits,pills;
        internal bool Valid(int max)=>hp>0 && hp<=max && float.IsFinite(rest) && rest>=0 &&
            float.IsFinite(relief) && relief>=0 && kits>=0 && pills>=0;
    }

    internal sealed partial class VitalSigns
    {
        internal SavedVitals Capture(bool isJesse)
        {
            var c=isJesse?jesse:walter;
            return new SavedVitals{hp=c.Hp,rest=c.Rest,relief=c.Relief,kits=c.Kits,pills=c.Pills};
        }
        internal void RestoreRest(float seconds)=>Current.Rest=seconds;
        internal void Restore(SavedVitals first,SavedVitals second)
        {
            static void Apply(Condition c,SavedVitals v)
            {
                c.Hp=v.hp;c.Rest=v.rest;c.Relief=v.relief;c.Kits=v.kits;c.Pills=v.pills;
            }
            Apply(walter,first);
            Apply(jesse,second);
        }
    }

    internal sealed partial class GameClock
    {
        internal void Restore(double seconds)
        {
            ActiveSeconds=seconds;
            timelineMinutes=Timeline(seconds);
            Now=AtSeconds(seconds);
        }
    }

    [Serializable]
    internal sealed class SavedAccount
    {
        [Serializable]
        internal struct Transaction
        {
            public long time;
            public string title;
            public int amount;
            public bool bank;
        }
        public int cash,bank,due;
        public double credit;
        public Transaction[] history;
        internal bool Valid()
        {
            if(cash<0 || bank<0 || due<0 || !(credit>=0 && credit<=1) || history==null || history.Length>64)return false;
            foreach(var item in history)
                if(!GameState.TimeValid(item.time) || string.IsNullOrEmpty(item.title))return false;
            return true;
        }
    }

    internal sealed partial class Finances
    {
        internal sealed partial class Account
        {
            internal SavedAccount Capture()
            {
                var entries=new SavedAccount.Transaction[history.Count];
                for(int i=0;i<entries.Length;i++)
                {
                    var item=history[i];
                    entries[i]=new SavedAccount.Transaction{time=item.Time.Ticks,title=item.Title,amount=item.Amount,bank=item.IsBank};
                }
                return new SavedAccount{cash=Cash,bank=Bank,due=Due,credit=FuelCredit,history=entries};
            }
            internal void Restore(SavedAccount account)
            {
                Cash=account.cash;Bank=account.bank;Due=account.due;FuelCredit=account.credit;
                history.Clear();
                foreach(var e in account.history)history.Add(new Entry(new DateTime(e.time),e.title,e.amount,e.bank));
            }
        }
        internal void Restore(SavedAccount first,SavedAccount second)
        {
            walter.Restore(first);
            jesse.Restore(second);
            // The stored balance already includes all scheduled charges up to this hour.
            processed=clock.Now;
        }
    }

    [Serializable]
    internal sealed class SavedItems
    {
        [Serializable]
        internal struct Bundle
        {
            public SavedPose pose;
            public int value;
        }
        public int keyState,gunLocation,loaded,reserve;
        public bool keyJesse,walterArmed,jesseArmed,jesseBat;
        public SavedPose keyPose,gunPose;
        public Bundle[] loose;
        public int[] samples;
        internal bool Valid(TrunkState mesa,TrunkState camino)
        {
            if(!HouseKeys.ValidKey(this) || !Revolver.ValidGun(this,mesa,camino) || loose==null || samples==null)return false;
            foreach(var bundle in loose)if(bundle.value<1 || !bundle.pose.Valid())return false;
            foreach(int quality in samples)if(quality<MixingSession.Floor || quality>MixingSession.Ceiling)return false;
            return true;
        }
    }

    internal sealed partial class InventoryWheel
    {
        internal SavedItems CaptureItems()
        {
            var data=new SavedItems
            {
                walterArmed=walter.Weapon==1,jesseArmed=jesse.Weapon==1,jesseBat=jesse.Weapon==0,
                loose=menu.Cash.CaptureLoose(),samples=new int[samples.Count]
            };
            for(int i=0;i<samples.Count;i++)data.samples[i]=samples[i].Quality;
            keys.CaptureKey(data);
            weapon.CaptureGun(data);
            return data;
        }

        internal void RestoreItems(SavedItems data,Transform cabin)
        {
            keys.RestoreKey(data,cabin);
            menu.Cash.RestoreLoose(data.loose);
            weapon.RestoreGun(data);
            walter.Weapon=data.walterArmed?1:2;
            jesse.Weapon=data.jesseArmed?1:data.jesseBat?0:2;
            SyncWeapon(false);
            if(samples.Count>0)
            {
                samples.Clear();
                UnityEngine.Object.Destroy(icons[(int)Gear.Samples]);
                icons[(int)Gear.Samples]=null;
                walter.Items[4]=Gear.None;
                sampleIndex=0;
            }
            for(int i=0;i<data.samples.Length;i++)RecordSample(i+1,data.samples[i]);
        }
    }

    internal sealed partial class HouseKeys
    {
        internal bool StableForSave=>!Busy && state!=State.Flying && state!=State.Lost;
        internal static bool IgnitionSaved(SavedItems data)=>(State)data.keyState==State.Ignition;
        internal static bool ValidKey(SavedItems data)=>(State)data.keyState switch
        {
            State.Resting or State.Ignition=>data.keyPose.Valid(),
            State.Pocket=>true,
            _=>false
        };
        internal void CaptureKey(SavedItems data)
        {
            // Held keys return to the same owner's pocket on loading.
            data.keyState=(int)(InHand?State.Pocket:state);
            data.keyJesse=ownerIsJesse;
            if(state==State.Ignition)
                data.keyPose=new SavedPose{position=model.localPosition,rotation=model.localRotation};
            else if(state==State.Resting)data.keyPose=new SavedPose(model);
        }
        internal void RestoreKey(SavedItems data,Transform cabin)
        {
            state=(State)data.keyState;
            ownerIsJesse=data.keyJesse;
            pose.HasKeys=CanTake=CanPlace=ShowMarker=returningHome=false;
            model.SetParent(state==State.Ignition?cabin:null,false);
            if(state==State.Ignition)
            {
                model.SetLocalPositionAndRotation(data.keyPose.position,data.keyPose.rotation);
            }
            else if(state==State.Resting)Rest(data.keyPose.position,data.keyPose.rotation);
            foreach(var r in renderers)r.enabled=state!=State.Pocket;
        }
    }

    internal sealed partial class CashCarry
    {
        internal bool StableForSave=>!Busy && falling==null;
        internal SavedItems.Bundle[] CaptureLoose()
        {
            var result=new SavedItems.Bundle[loose.Count];
            for(int i=0;i<result.Length;i++)
                result[i]=new SavedItems.Bundle{pose=new SavedPose(loose[i].Model),value=loose[i].Value};
            return result;
        }
        internal void RestoreLoose(SavedItems.Bundle[] bundles)
        {
            Pocket();
            nearby=marked=null;
            foreach(var old in loose)
                if(old.Model)UnityEngine.Object.Destroy(old.Model.gameObject);
            loose.Clear();
            foreach(var b in bundles)
            {
                var copy=art.Create(b.value);
                b.pose.Apply(copy);
                loose.Add(new Bundle{Value=b.value,Model=copy});
            }
        }
    }

    public sealed partial class Revolver
    {
        internal bool StableForSave=>!Reloading && !queued && location!=Location.Falling;
        internal static bool ValidGun(SavedItems data,TrunkState mesa,TrunkState camino)
        {
            var where=(Location)data.gunLocation;
            if(data.loaded<0 || data.loaded>Capacity || data.reserve<0 ||
                mesa.gun!=(where==Location.Mesa) || camino.gun!=(where==Location.Camino))return false;
            return where is Location.Walter or Location.Jesse or Location.Mesa or Location.Camino ||
                where==Location.Resting && data.gunPose.Valid();
        }
        internal void CaptureGun(SavedItems data)
        {
            data.loaded=Loaded;data.reserve=Reserve;
            data.gunLocation=(int)location;
            if(location==Location.Resting)data.gunPose=new SavedPose(model.transform);
        }
        internal void RestoreGun(SavedItems data)
        {
            Loaded=data.loaded;Reserve=data.reserve;
            Show(false);
            location=(Location)data.gunLocation;
            if(location is Location.Mesa or Location.Camino)location=Location.Walter;
            if(location!=Location.Resting)return;
            stowedPosition=model.transform.localPosition;
            stowedRotation=model.transform.localRotation;
            pose.Revolver=null;
            model.transform.SetParent(null,true);
            SetGroundLayers(true);
            data.gunPose.Apply(model.transform);
            model.SetActive(true);
        }
    }
}
