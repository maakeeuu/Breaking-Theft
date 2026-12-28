using System;
using System.IO;
using UnityEngine;

namespace ABQ
{
    public sealed partial class Probe
    {
        // -abqTest -abqOldFriend -abqState. Use the probe's empty output directory only.
        internal void TestStateRoundTrip()
        {
            try { CheckStateRoundTrip(); }
            catch(Exception e){Check(false,"save round trip: "+e);}
            finally { TakeKeys=false; }
        }

        void CheckStateRoundTrip()
        {
            var menu=walker.menu;
            var cast=GetComponent<Cast>();
            var clock=menu.Clock;
            var phone=menu.Phone;
            var comms=phone.Comms;
            var ledger=menu.Ledger;
            var keys=walker.Keys;
            var mesa=walker.MesaCar;
            var camino=walker.JesseCar;
            var rv=walker.Rv;
            var start=menu.CaptureGame();
            Check(start.Valid() && !start.jesse && !start.hasOther,"fresh Walter state is serializable");
            string directory=Path.Combine(folder,"state");
            var book=new SaveBook(directory);
            book.Write(book.NextAuto,start);

            walker.StageActor(new Vector3(-.41f,.13f,-1.23f),0);
            Physics.SyncTransforms();
            TakeKeys=true;
            keys.Advance(.4f,true);
            TakeKeys=false;
            Check(keys.Busy && !menu.CanCaptureGame,"cannot save during key pickup");
            keys.AfterPose();
            keys.Advance(.5f,true);
            keys.AfterPose();
            Check(keys.InHand && menu.CanCaptureGame,"key pickup finishes");
            book.Write(book.NextAuto,menu.CaptureGame());
            Check(book.Latest==1 && book.NextAuto==0,"alternating automatic slots");
            Check(keys.InsertIntoIgnition(mesa.CabinFrame),"Walter inserts the original ring");

            // Cross one scheduled expense, an incoming SMS and a missed call.
            clock.SkipTo(clock.Now.Date.AddHours(19).AddMinutes(5));
            clock.Advance(.4375);
            ledger.Advance();
            comms.SleepThrough();
            Check(ledger.Transfer(false,9) && ledger.SpendCash(false,8,"В машину"),"transfer and cash debit");
            phone.Alarm.Open();
            phone.Alarm.Save(clock.Now);
            walker.StageActor(start.active.pose.position,31);
            Check(cast.SwitchTo(true) && comms.Star,"switch to Jesse before saving");
            walker.SetOrbit(137,14,2.1f);
            menu.Health.VehicleTraumaDose(69);
            menu.Health.Treat(true);
            menu.Health.Advance(3.75f,true);
            phone.Alarm.Open();
            phone.Alarm.Change(0,-2);
            phone.Alarm.Save(clock.Now);
            comms.Navigate(1,0); // Contacts
            comms.Navigate(1,1); // The first NPC
            for(int i=0;i<4;i++)comms.Navigate(1,0); // Card, thread, compose, send
            comms.Reset();

            mesa.Root.position+=Vector3.back*4;
            camino.Root.position+=Vector3.right*.25f;
            rv.Root.position+=Vector3.back*1.25f;
            Check(camino.Tune(ServicePart.Body,2),"upgrade El Camino");
            var saved=menu.CaptureGame();
            // Inject damage and cargo into the detached save, leaving the live models clean.
            saved.mesa.trunk.cash=8;
            saved.mesa.trunk.open=true;
            saved.mesa.fuel=17.625;
            saved.mesa.condition=.62f;
            saved.mesa.tyres=1;
            saved.mesa.flat[0]=.75f;
            saved.mesa.panes[0].broken=true;
            saved.camino.fuel=21.5;
            saved.coach.fuel=32.25;
            saved.items.loaded=3;
            saved.items.samples=new[]{MixingSession.Floor,MixingSession.Ceiling};
            Check(saved.Valid() && saved.hasOther && saved.phones[1].replies.Length==1,
                "second hero, both phones and a pending reply captured");

            const int slot=SaveBook.Count-1;
            book.Write(slot,start);
            book.Write(slot,saved);
            bool rejected=false;
            saved.clockTicks++;
            try { book.Write(slot,saved); }
            catch(InvalidDataException){rejected=true;}
            saved.clockTicks--;
            book=new SaveBook(directory);
            var stored=book.entries[slot].data;
            Check(rejected && book.Latest==slot && stored!=null && stored.jesse &&
                book.entries[0].Available && book.entries[1].Available && !File.Exists(book.FileName(slot)+".writing"),
                "invalid replacement leaves the last good manual save and both autos intact");
            if(stored==null)return;

            // Remove the live changes before loading to catch omitted restore operations.
            menu.RestoreGame(book.entries[1].data);
            Check(keys.Owned && !keys.InHand && !keys.InIgnition && !keys.Model.parent,
                "held keys load in Walter's pocket");
            menu.RestoreGame(start);
            Check(!cast.IsJesse && !keys.InIgnition && !comms.Star && clock.Now.Ticks==start.clockTicks &&
                camino.SuspensionLevel==0 && mesa.Position==start.mesa.pose.position,"initial state reinstated");
            menu.RestoreGame(stored);
            var after=menu.CaptureGame();
            static bool SameHero(SavedHero a,SavedHero b)=>Vector3.Distance(a.pose.position,b.pose.position)<.01f &&
                Quaternion.Angle(a.pose.rotation,b.pose.rotation)<.1f && a.yaw==b.yaw && a.pitch==b.pitch &&
                a.range==b.range && a.below==b.below;
            Check(after.Valid() && after.jesse && cast.IsJesse && after.hasOther &&
                SameHero(after.active,saved.active) && SameHero(after.other,saved.other),"both hero positions and orbits");
            Check(after.clockTicks==saved.clockTicks && Math.Abs(after.activeSeconds-saved.activeSeconds)<.00001,
                "game time including the fractional minute");
            Check(after.jesseHealth.hp==61 && after.jesseHealth.pills==2 && after.jesseHealth.rest==3.75f &&
                after.jesseHealth.relief==26.25f && after.walterHealth.hp==100,"health, relief, rest and treatments");
            Check(after.walterMoney.cash==start.walterMoney.cash-17 && after.jesseMoney.cash==start.jesseMoney.cash+9 &&
                after.walterMoney.bank==start.walterMoney.bank-24 && after.walterMoney.history[0].amount== -8 &&
                after.jesseMoney.history[0].amount==9,"two ledgers, transfer history and scheduled debit");
            Check(mesa.Position==saved.mesa.pose.position && camino.Position==saved.camino.pose.position &&
                rv.Root.position==saved.coach.pose.position && mesa.FuelLitres==17.625 && camino.FuelLitres==21.5 &&
                rv.Drive.FuelLitres==32.25 && camino.SuspensionLevel==2,"three vehicle positions, fuel and tuning");
            Check(mesa.WindshieldBroken && mesa.Condition==.62f && mesa.PunctureMask==1 && mesa.TireDeflation(0)==.75f &&
                mesa.TrunkCash==8 && mesa.TrunkOpen,"damage, tyre pressure and trunk cash");
            Check(keys.InIgnition && keys.Model.parent==mesa.CabinFrame && !keys.Owned &&
                walker.Weapon.Loaded==3 && menu.Wheel.SampleCount==2,"ignition key and inventory");
            Check(comms.Star && after.phones[0].missed==1 && after.phones[0].calls.Length==1 &&
                after.phones[0].unread[1] && after.phones[1].messages.Length==saved.phones[1].messages.Length &&
                after.phones[0].alarm==saved.phones[0].alarm && after.phones[1].alarm==saved.phones[1].alarm &&
                after.phones[0].alarm!=after.phones[1].alarm,"per-hero calls, messages and alarms");
            int before=comms.Book.Threads[1].Count;
            clock.Advance(3.5);
            comms.Advance();comms.Advance();
            ledger.Advance();
            Check(comms.Book.Threads[1].Count==before+1 && comms.Book.Unread[1] &&
                ledger.For(false).Bank==saved.walterMoney.bank,"pending reply delivered once, no duplicate debit");
            Check(cast.SwitchTo(false) && SameHero(new SavedHero(walker.CurrentCheckpoint),saved.other) &&
                !comms.Star && keys.InIgnition,"switch back to Walter at his saved checkpoint");
        }
    }
}
