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
            var args=Environment.GetCommandLineArgs();
            bool captureUi=Array.IndexOf(args,"-abqAuditCapture")>=0;
            bool skipFilms=Array.IndexOf(args,"-abqBloodSkip")>=0;
            pending.Push(walker.menu.InspectChapter(Check,CaptureActualCamera,captureUi?SaveFrame:null,skipFilms));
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
        internal IEnumerator InspectChapter(Action<bool,string> check,Func<string,IEnumerator> snap,
            Action<string> screen,bool skipFilms)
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
            IEnumerator ReturnToPlay(string label)
            {
                if(skipFilms)
                {
                    yield return Until(()=>cutAge>.65f);
                    yield return Key(KeyCode.Space);
                    Expect(fadeAge>0 && cutAge<2,label+" skip accepted");
                }
                yield return Until(()=>!BloodFilm,8);
                Expect(!FilmPlaying && sceneReturn>0,label+" return started");
                yield return Until(()=>sceneReturn<=0,1.5f);
                Expect(sceneReturn==0 && !FilmPlaying && !FilmReleased && !Paused &&
                    walker.view.isActiveAndEnabled && walker.view.cullingMask==oldMask,label+" screen clear");
                yield return new WaitForEndOfFrame();
                screen?.Invoke(label+"_HUD");
                var start=player.position;
                Probe.InputVector=Vector2.down;
                yield return Until(()=>(player.position-start).sqrMagnitude>.04f,1.5f);
                Probe.InputVector=Vector2.zero;
                Expect((player.position-start).sqrMagnitude>.04f,label+" walking input restored");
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
            void ExpectCase(Vector3 target,string label)
            {
                var crate=GameObject.Find("TransitCase");
                Expect(crate && crate.TryGetComponent<Renderer>(out var mesh) && mesh.enabled &&
                    (props.Box-target).sqrMagnitude<.0001f && (crate.transform.position-target).sqrMagnitude<.0001f,label);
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
                var returned=Site.Bench+Vector3.up*.146f;
                ExpectCase(returned,"case rests on workbench");
                var save=CaptureGame();
                Expect(save.Valid() && save.blood.guardKilled==violent && save.blood.finalCallSeen,"completed save");
                RestoreGame(JsonUtility.FromJson<GameState>(JsonUtility.ToJson(save)));
                yield return At(Site.GarageBench+Vector3.right*.85f,180);
                walker.SetOrbit(180,17,1.28f);
                yield return null;
                Expect(bloodPhase==BloodPhase.Done && bloodGuardKilled==violent && bloodPride==(violent?1:-1)
                    && !BloodActive && !HasCase && !TryMissionPin(out _,false),"restored outcome "+violent);
                ExpectCase(returned,"case on mat after restore "+violent);
                if(!violent)yield return snap("14_ReturnedCase");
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
            if(!skipFilms)
            {
                yield return Until(()=>cutAge>1.12f);
                yield return snap("05_Tools");
                yield return Until(()=>cutAge>2.91f);
                yield return snap("06_Bench");
                yield return Until(()=>cutAge>4.59f);
                foreach(float sample in new[]{4.64f,5.15f,5.72f})
                {
                    yield return Until(()=>cutAge>=sample);
                    yield return new WaitForEndOfFrame();
                    var lens=walker.view.transform.position;
                    Expect(lastShot==3 && BloodFilm && lens.z<Site.Bench.z+.26f &&
                        Vector3.Distance(lens,chapterMotion.ProbeHeadCentre)>.24f,
                        "final lens clear of actor "+sample);
                    if(screen!=null)screen("06_Detail_"+Mathf.RoundToInt(sample*100));
                    else if(sample==5.15f)yield return snap("06_Finish");
                }
            }
            yield return ReturnToPlay("06_Free");
            Expect(bloodPhase==BloodPhase.Yard && bloodBatModified && !Wheel.BatEquipped,"modified bat stowed");
            check(navigationHasTarget && !navigationNoPath,"GPS to yard");
            yield return At(Site.YardGate-Vector3.forward*18,0);
            yield return snap("07_Gate");
            yield return At(Site.Yard+new Vector3(7,0,-20),50);
            yield return snap("08_Scrap");
            yield return At(Site.YardCover,0);
            Expect(BloodFilm,"watch from cover");
            if(!skipFilms)
            {
                yield return snap("09_Watch");
                yield return Until(()=>cutAge>2.57f);
                yield return snap("10_Guard");
                yield return Until(()=>cutAge>4.67f);
                yield return snap("11_Package");
            }
            yield return ReturnToPlay("11_Free");
            yield return Until(()=>CanCaptureGame && !checkpointRequested);
            Expect(bloodPhase==BloodPhase.Observe && !bloodCombat.Alert && !bloodCombat.Dead,"safe at lookout");
            GameState checkpoint=CaptureGame();
            Expect(checkpoint.Valid() && ReadMissionPoint(checkpoint.missionOrigin,false,true,true)!=null &&
                ReadMissionPoint(checkpoint.missionStep,false,false,true)!=null,"two restorable chapter snapshots");
            yield return At(Site.Yard+new Vector3(-6.34f,0,-4),0);
            yield return new WaitForSeconds(.58f);
            check(!bloodCombat.Alert,"quiet approach from the west");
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
            yield return At(Camino.TrunkStand-Camino.Root.right*.91f,0);
            walker.SetOrbit(14,21,1.38f);
            yield return null;
            ExpectCase(Camino.CaseAnchor.position,"case seated in open bed");
            yield return snap("12_Tailgate");
            yield return At(Camino.TrunkStand,0);
            Expect(Camino.ToggleTrunk(),"secure cargo");
            yield return Until(()=>Camino.TrunkClosed);
            yield return Until(()=>CanCaptureGame);
            GameState cargo=CaptureGame();
            Expect(cargo.Valid(),"trunk save");
            RestoreGame(JsonUtility.FromJson<GameState>(JsonUtility.ToJson(cargo)));
            yield return At(Camino.TrunkStand,0);
            Expect(RecoveryCar==Camino && bloodPhase==BloodPhase.InTrunk && Camino.ToggleTrunk(),"loaded cargo after restore");
            yield return Until(()=>Camino.TrunkOpen);
            ExpectCase(Camino.CaseAnchor.position,"case retained at cargo anchor after restore");
            yield return Key(KeyCode.F);
            Expect(CarryingRecovery && Camino.ToggleTrunk(),"unload into both hands");
            yield return Until(()=>Camino.TrunkClosed);
            yield return BringHome(false);
            RestoreGame(JsonUtility.FromJson<GameState>(JsonUtility.ToJson(checkpoint)));
            yield return At(Site.YardCover,0);
            Expect(bloodPhase==BloodPhase.Observe && bloodPride==0 && !bloodGuardKilled,"independent second attempt");
            Equip(Gear.SpikedBat);
            float guardBefore=bloodCombat.Hp;
            yield return Key(KeyCode.Mouse0);
            Expect(bloodCombat.Swinging,"bat swing out of reach");
            yield return Until(()=>!bloodCombat.Swinging,2);
            Expect(!bloodCombat.Swinging && bloodCombat.Hp==guardBefore,"miss deals zero damage");
            yield return At(Site.Yard+new Vector3(3.54f,0,-15.55f),0);
            var eye=bloodCombat.Position+Vector3.up*1.7f;
            var chest=player.position+Vector3.up*1.18f;
            Expect(Physics.Linecast(eye,chest,BloodWorld,QueryTriggerInteraction.Ignore) &&
                Physics.Linecast(eye,chest+Vector3.up*.39f,BloodWorld,QueryTriggerInteraction.Ignore),
                "stack blocks both sightlines");
            yield return new WaitForSeconds(.65f);
            Expect(!bloodCombat.Alert && bloodCombat.Suspicion==0,"no detection through wrecks");
            walker.SetOrbit(100,49,1.26f);
            yield return null;
            yield return snap("08_Debris");
            float beforeAttack=Health.Hp;
            yield return At(bloodCombat.Position-Vector3.forward*4.3f,0);
            yield return Until(()=>bloodCombat.Alert,2.7f);
            Expect(bloodCombat.Alert,"line of sight starts pursuit");
            yield return Until(()=>Health.Hp<beforeAttack,5);
            Expect(Health.Hp<beforeAttack && !Health.Dead,"guard closes and lands a punch");
            yield return Until(()=>!bloodCombat.Stunned,2);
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

    public sealed partial class WalterMotion
    {
        internal Vector3 ProbeHeadCentre=>transform.TransformPoint(head.Position);
    }
}
