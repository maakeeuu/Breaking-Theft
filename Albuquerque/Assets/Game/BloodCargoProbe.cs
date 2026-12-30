using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Site=ABQ.BloodCargoProps;

namespace ABQ
{
    public sealed partial class Probe
    {
        IEnumerator BloodCargoHarness()
        {
            var pending=new Stack<IEnumerator>();
            pending.Push(walker.menu.InspectChapter(Check,CaptureActualCamera));
            while(pending.Count>0)
            {
                IEnumerator step=pending.Peek();
                object value=null;
                bool more=false;
                try { more=step.MoveNext(); if(more)value=step.Current; }
                catch(Exception e){Check(false,"third chapter exception "+e);yield break;}
                if(!more){pending.Pop();continue;}
                if(value is IEnumerator sub){pending.Push(sub);continue;}
                yield return value;
            }
        }
    }

    public sealed partial class PauseMenu
    {
        // Explicit test switch only. Staging skips long commutes. Prompts, ownership,
        // checkout, cameras, contact detection and inventory use the player code.
        internal IEnumerator InspectChapter(Action<bool,string> check,Func<string,IEnumerator> snap)
        {
            if(!Probe.Active)yield break;
            IEnumerator At(Vector3 mark,float heading,int frames=5)
            {
                walker.StageActor(mark,heading);Physics.SyncTransforms();
                for(int i=0;i<frames;i++)yield return null;
            }
            IEnumerator Key(KeyCode key)
            {
                TestPhoneKey=key;yield return null;yield return null;
            }
            IEnumerator Until(Func<bool> ready,float timeout=5)
            {
                float end=Time.realtimeSinceStartup+timeout;
                while(!ready() && Time.realtimeSinceStartup<end)yield return null;
            }
            void Expect(bool ok,string label)
            {
                if(!ok)throw new InvalidOperationException($"{label} phase={bloodPhase} standing={Standing} state={SaveBlockedReason} phone={Phone.Comms.State} interior={walker.Interior.At(player.position)} armed={bloodArmedExit} hero={cast.IsJesse} pos={player.position}");
                check(true,label);
            }
            void Equip(Gear kind)
            {
                Wheel.Begin();
                for(int slot=0;slot<8 && Wheel.Selected!=kind;slot++)Wheel.Cycle(1);
                Expect(Wheel.Active && Wheel.Selected==kind && Wheel.Icon(kind),kind+" wheel / icon");
                Wheel.End(true);
            }
            IEnumerator PhoneEnd()
            {
                yield return Key(KeyCode.Return);
                yield return Until(()=>bloodConnected && bloodCallTime>.54f);
                Expect(Phone.Comms.PeteCall && Phone.Open && Phone.Comms.State==Mobile.Line.Talking,"Pete connected");
                yield return Key(KeyCode.Space);
                yield return Until(()=>!Phone.Visible && !BloodPhone);
                Expect(!Phone.Comms.PeteCall && Phone.Comms.State==Mobile.Line.Idle,"Pete hung up");
            }
            IEnumerator BringHome(bool violent)
            {
                yield return At(Site.GarageBench,180);
                Expect(CarryingRecovery && AtGarageBench,"recovered crate at bench");
                yield return Key(KeyCode.F);
                Expect(bloodPhase==BloodPhase.FinalCall && Phone.Comms.PeteCall,"outgoing report");
                yield return PhoneEnd();
                Expect(bloodPhase==BloodPhase.Done && bloodPride==(violent?1:-1) &&
                    !TryMissionPin(out _,false) && !HasCase && !BloodActive,"completed outcome "+violent);
                var save=CaptureGame();
                Expect(save.Valid() && save.blood.guardKilled==violent && save.blood.finalCallSeen,"completed save");
            }

            Expect(bloodProps!=null && !JesseUnlocked && !BloodActive && !cast.SwitchTo(true),"pre-school lock");
            Clock.SkipTo(Clock.Now.Date.AddDays(1).AddHours(13));
            Ledger.Advance();Phone.Comms.SleepThrough();
            sealedOrder=rewardPaid=true;
            SetJob(Job.Done);bannerTime=0;
            Expect(!JesseUnlocked,"chapter 1 does not unlock Jesse");
            schoolPhase=SchoolPhase.Completed;schoolPayReceived=true;
            RestoreBlood(null);
            Expect(!BloodActive && !TryMissionPin(out _,false),"no invitation over Walter");
            yield return Until(()=>cast.CanSwitch);
            Expect(cast.SwitchTo(true),"switch inside Jesse house");
            yield return Until(()=>bloodArmedExit);
            Expect(bloodArmedExit && TryMissionPin(out var invitation) && invitation.Letter=="J" &&
                   !TryMissionPin(out _,false),"interior and map-only invitation");
            yield return At(JesseHouseSite.Centre+new Vector3(1,0,10.1f),0);
            yield return Until(()=>BloodPhone,7);
            Expect(bloodPhase==BloodPhase.FirstCall && Phone.Comms.PeteCall,"exit triggers incoming");
            yield return PhoneEnd();
            Expect(bloodPhase==BloodPhase.NeedBat && TryMissionPin(out _,false),"active mission on HUD");
            check(navigationHasTarget && !navigationNoPath,"GPS from house to shop");
            yield return At(Site.Shop+Vector3.back*19,0);
            yield return snap("01_Store");
            yield return At(Site.Shop+Vector3.back*3,0);
            Probe.InputVector=Vector2.up;
            yield return Until(()=>player.position.z>Site.Shop.z+1.23f,4);
            Probe.InputVector=Vector2.zero;
            check(SportsDoors.Inside(player.position),"walking through automatic entrance");
            yield return At(Site.ShopStand,0);
            yield return snap("02_Rack");
            int funds=Ledger.For(true).Cash;
            yield return Key(KeyCode.F);
            Expect(ShopBatInHand && !bloodBatOwned && funds==Ledger.For(true).Cash,"rack reserves one bat");
            yield return At(Site.Till,180);
            yield return snap("03_Checkout");
            yield return Key(KeyCode.F);yield return Key(KeyCode.F);
            Expect(bloodPhase==BloodPhase.NeedModify && !Wheel.BatEquipped && Ledger.For(true).Cash==funds-25,"one payment, bat stowed");
            Equip(Gear.Bat);
            yield return At(Site.GarageBench,180);
            yield return snap("04_Garage");
            Expect(Wheel.BatEquipped && AtGarageBench,"equipped bat at real workbench");
            yield return Key(KeyCode.F);
            Expect(BloodFilm,"workbench film started");
            yield return Until(()=>cutAge>1.12f);
            yield return snap("05_Tools");
            yield return Until(()=>cutAge>2.91f);
            yield return snap("06_Bench");
            yield return Until(()=>!BloodFilm,9);
            Expect(bloodPhase==BloodPhase.Yard && bloodBatModified && !Wheel.BatEquipped,"modified bat stowed");
            check(navigationHasTarget && !navigationNoPath,"GPS to yard");
            yield return At(Site.YardGate-Vector3.forward*18,0);
            yield return snap("07_Gate");
            yield return At(Site.Yard+new Vector3(7,0,-20),50);
            yield return snap("08_Scrap");
            yield return At(Site.YardCover,0);
            Expect(BloodFilm,"watch from cover");
            yield return snap("09_Watch");
            yield return Until(()=>cutAge>2.57f);
            yield return snap("10_Guard");
            yield return Until(()=>cutAge>4.67f);
            yield return snap("11_Package");
            yield return Until(()=>!BloodFilm,8);
            yield return Until(()=>CanCaptureGame && !checkpointRequested);
            Expect(bloodPhase==BloodPhase.Observe && !bloodCombat.Alert && !bloodCombat.Dead,"safe at lookout");
            GameState checkpoint=CaptureGame();
            Expect(checkpoint.Valid() && ReadMissionPoint(checkpoint.missionOrigin,false,true,true)!=null &&
                ReadMissionPoint(checkpoint.missionStep,false,false,true)!=null,"two restorable chapter snapshots");
            yield return At(Site.Yard+new Vector3(-6.34f,0,-4),0);
            yield return new WaitForSeconds(.58f);
            check(!bloodCombat.Alert,"container occludes patrol");
            yield return At(Site.Collection,0,2);
            yield return Key(KeyCode.F);
            Expect(CarryingRecovery && !bloodCombat.Alert && !bloodGuardKilled,"silent recovery");
            yield return At(Site.Yard+new Vector3(-6.26f,0,-6),180);
            yield return Key(KeyCode.F);
            Expect(bloodPhase==BloodPhase.Dropped,"safe set-down");
            yield return Key(KeyCode.F);
            Expect(CarryingRecovery,"pick back up");
            Camino.Root.SetPositionAndRotation(Site.Yard+new Vector3(8,0,-71),Quaternion.identity);
            yield return At(Camino.TrunkStand,0);
            Expect(Camino.AtTrunk && Camino.ToggleTrunk(),"unlock tailgate");
            yield return Until(()=>Camino.TrunkOpen);
            yield return Key(KeyCode.F);
            Expect(bloodPhase==BloodPhase.InTrunk && !HasCase && RecoveryCar==Camino,"El Camino accepts case");
            yield return snap("12_Tailgate");
            Expect(Camino.ToggleTrunk(),"secure cargo");
            yield return Until(()=>Camino.TrunkClosed);
            yield return Until(()=>CanCaptureGame);
            GameState cargo=CaptureGame();
            Expect(cargo.Valid(),"trunk save");
            RestoreGame(JsonUtility.FromJson<GameState>(JsonUtility.ToJson(cargo)));
            yield return At(Camino.TrunkStand,0);
            Expect(RecoveryCar==Camino && bloodPhase==BloodPhase.InTrunk && Camino.ToggleTrunk(),"loaded cargo after restore");
            yield return Until(()=>Camino.TrunkOpen);
            yield return Key(KeyCode.F);
            Expect(CarryingRecovery && Camino.ToggleTrunk(),"unload into both hands");
            yield return Until(()=>Camino.TrunkClosed);
            yield return BringHome(false);
            RestoreGame(JsonUtility.FromJson<GameState>(JsonUtility.ToJson(checkpoint)));
            yield return At(Site.YardCover,0);
            Expect(bloodPhase==BloodPhase.Observe && bloodPride==0 && !bloodGuardKilled,"independent second attempt");
            Equip(Gear.SpikedBat);
            yield return At(bloodCombat.Position-Vector3.forward*4.3f,0);
            yield return Until(()=>bloodCombat.Alert,2.7f);
            check(bloodCombat.Alert,"line of sight starts pursuit");
            yield return Until(()=>(bloodCombat.Position-player.position).magnitude<1.46f,3);
            int hits=0;
            for(int i=0;i<9 && !bloodCombat.Dead && !Health.Dead;i++)
            {
                Vector3 p=bloodCombat.Position;
                yield return At(p-Vector3.forward*1.35f,0,2);
                float hp=bloodCombat.Hp;
                yield return Key(KeyCode.Mouse0);
                if(i==0)check(!bloodCombat.Dead && bloodCombat.Hp==hp,"input edge does not kill");
                yield return Until(()=>!bloodCombat.Swinging && !bloodCombat.Stunned,2);
                if(bloodCombat.Hp<hp)hits++;
                Debug.Log($"ABQ CONTACT {i} hp={bloodCombat.Hp} player={Health.Hp} hits={hits} swing={bloodCombat.Swinging}");
            }
            Expect(hits>=3 && bloodGuardKilled && bloodCombat.Dead,"physical melee takedown");
            var ragdoll=GameObject.Find("Custodian • physical pose");
            check(ragdoll && ragdoll.GetComponentsInChildren<Rigidbody>().Length>=12,"articulated ragdoll");
            yield return new WaitForSeconds(.75f);
            yield return At(Site.Collection,0);
            yield return snap("13_After");
            yield return Key(KeyCode.F);
            Expect(CarryingRecovery,"recovery after combat");
            yield return BringHome(true);
        }
    }
}