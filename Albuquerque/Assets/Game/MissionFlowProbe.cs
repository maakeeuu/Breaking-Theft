using System;
using System.Collections;
using UnityEngine;
using Shot = ABQ.OldFriendFilm.Shot;

namespace ABQ
{
    public sealed partial class PauseMenu
    {
        // Opt-in with -abqTest -abqTitle -abqMissionFlow. The title test has
        // its own save directory. Every retry below loads a fresh player scene.
        static int checkpointCash;
        // Short HUD-only route. The marker must be absent in free roam even
        // at the entrance, then appear at the first accepted world objective.
        internal IEnumerator CheckMissionPins(Action<bool,string> check,Func<string,IEnumerator> snap)
        {
            if(!Probe.Active || book==null)yield break;
            TitlePick(1);
            yield return new WaitForSecondsRealtime(1.05f);
            bool OnlyAtlas(string letter)=>TryMissionPin(out var a) && a.Letter==letter &&
                !TryMissionPin(out _,false);
            bool Both(string letter)=>TryMissionPin(out var a) && a.Letter==letter &&
                TryMissionPin(out var b,false) && b.Letter==letter && !b.Call;
            check(OnlyAtlas("J"),"J invitation only on atlas");
            yield return snap("BeforeJ");
            SetPaused(true);
            yield return snap("AtlasJ");
            SetPaused(false);
            walker.StageActor(new Vector3(1,0,-13),0);
            Physics.SyncTransforms();
            SetJob(Job.Parking);
            check(Both("J"),"active meeting on atlas and HUD");
            yield return snap("ActiveJ");
            SuspendStory(null);
            check(OnlyAtlas("J"),"suspended meeting removed from HUD");
            ResumeStory();
            check(Both("J"),"resumed meeting on HUD");
            ReturnCamino();
            sealedOrder=rewardPaid=true;
            SetJob(Job.Done);
            bannerTime=0;
            Clock.SkipTo(Clock.Now.Date.AddDays(1).AddHours(7));
            Ledger.Advance();Phone.Comms.SleepThrough();
            walker.StageActor(props.BillStand,0);
            Physics.SyncTransforms();
            yield return null;
            check(OnlyAtlas("S") && SchoolAvailable,"school during admission only on atlas from home");
            yield return snap("BeforeS");
            SetPaused(true);
            Measure();
            check(SelectMissionPin(MapViewportRect(),Vector2.zero,true),"S is selectable on atlas");
            yield return snap("AtlasS");
            SetPaused(false);
            ClearMapNavigation();
            walker.StageActor(schoolProps.Exterior.position,180);
            Physics.SyncTransforms();
            for(int i=0;i<5;i++)yield return null;
            check(SchoolActive && Both("S"),"walking into the shift enables S on HUD");
            yield return snap("ActiveS");
            schoolPhase=SchoolPhase.Completed;
            check(!TryMissionPin(out _) && !TryMissionPin(out _,false),"completed shift clears both maps");
        }

        internal IEnumerator CheckMissionFlow(int stage,Action<bool,string> check,
            Func<string,IEnumerator> snap,Func<bool> failed,Action<int> next)
        {
            if(!Probe.Active || book==null)yield break;
            IEnumerator At(Vector3 mark)
            {
                walker.StageActor(mark,0);
                Physics.SyncTransforms();
                for(int i=0;i<5;i++)yield return null;
            }
            IEnumerator WaitForPoint()
            {
                float until=Time.realtimeSinceStartup+4;
                while(checkpointRequested && Time.realtimeSinceStartup<until)yield return null;
                check(!checkpointRequested && !string.IsNullOrEmpty(missionStep),
                    "checkpoint recorded "+job+" / "+schoolPhase+" "+SaveBlockedReason);
            }
            IEnumerator Press(KeyCode key)
            {
                TestPhoneKey=key;
                yield return null;
                yield return null;
            }
            IEnumerator Choose(int index)
            {
                yield return new WaitForSecondsRealtime(1.05f);
                check(MissionFailed && Paused && Time.timeScale==0 && AudioListener.pause && failureChoice==0,
                    "failure stops gameplay and defaults to the checkpoint");
                if(index==1)yield return Press(KeyCode.RightArrow);
                if(index==2)yield return Press(KeyCode.Escape);
                check(failureChoice==index && failureFade==0,"select action "+index+" without submitting");
                if(failed())yield break;
                next(stage+1);
                TestPhoneKey=KeyCode.Return;
                yield return new WaitForSecondsRealtime(45);
                check(false,"mission reload timed out "+stage);
            }
            if(stage>0)
            {
                check(!Paused && !MissionFailed && Time.timeScale==1 && !AudioListener.pause &&
                    !Health.Dead && walker.view.enabled,"new scene restores camera, time and input "+stage);
                if(failed())yield break;
            }
            switch(stage)
            {
                case 0:
                {
                    check(TitleOnMain && book.Latest<0,"isolated mission save directory");
                    TitlePick(1);
                    yield return new WaitForSecondsRealtime(1);
                    check(TryMissionPin(out var start) && start.Letter=="J" &&
                        start.Point==new Vector2(props.Bill.x,props.Bill.z),"J marks the physical bill");
                    if(failed())yield break;
                    yield return snap("KitchenHud");
                    SetPaused(true);
                    yield return snap("KitchenMap");
                    SetPaused(false);
                    yield return At(props.BillStand);
                    checkpointCash=Ledger.For(false).Cash;
                    check(AdvanceStory(0,true,false) && scene==Shot.Bill && missionOrigin!=null,
                        "opening shot captures the original free world");
                    if(failed())yield break;
                    EndScene();
                    check(TryMissionPin(out var dial) && dial.Call,"call stage offers no false travel target");
                    Phone.AwaitJesseCall=false;
                    SetJob(Job.Parking);
                    var p=ParkingSpace;
                    p.y=Street.Height(p);
                    Mesa.Root.SetPositionAndRotation(p,Quaternion.identity);
                    yield return At(Greeting);
                    SetJob(Job.Inspect);
                    yield return WaitForPoint();
                    if(failed())yield break;
                    var safe=ReadMissionPoint(missionStep,false,false);
                    check(safe!=null && safe.story.phase==Job.Inspect && safe.story.parkedTruck,
                        "checkpoint restores the encounter and parked truck");
                    yield return At(props.BillStand);
                    AdvanceStory(9,false,false);
                    check(!MissionFailed && awayTime>=9,"leaving gives warning before failure");
                    yield return At(Greeting);
                    check(!MissionFailed && awayTime==0,"return cancels countdown");
                    yield return At(props.BillStand);
                    Ledger.AddCash(false,7,"Проверка");
                    check(WriteSlot(SaveBook.Automatic),"write different position and cash to a manual save");
                    book.Refresh();
                    var manual=book.entries[SaveBook.Automatic].data;
                    check(manual!=null && manual.cash==checkpointCash+7 && manual.missionStep==missionStep &&
                        manual.missionOrigin==missionOrigin,"manual save keeps independent checkpoint images");
                    if(failed())yield break;
                    next(1);
                    ReloadScene(manual);
                    yield return new WaitForSecondsRealtime(45);
                    check(false,"manual save scene reload timed out");
                    yield break;
                }
                case 1:
                    check(job==Job.Inspect && Near(props.BillStand,2) && Ledger.For(false).Cash==checkpointCash+7,
                        "loaded manual save away from meeting");
                    AdvanceStory(20.1f,false,false);
                    check(MissionFailed && !suspended,"expiry opens failure instead of suspension");
                    if(failed())yield break;
                    yield return new WaitForSecondsRealtime(1.2f);
                    yield return snap("MissionFailed");
                    yield return Choose(0);
                    yield break;
                case 2:
                    check(job==Job.Inspect && Near(Greeting,2) && parkedTruck &&
                        Ledger.For(false).Cash==checkpointCash && book.entries[SaveBook.Automatic].data.cash==checkpointCash+7,
                        "retry returns to marker without overwriting or using the manual slot");
                    if(failed())yield break;
                    Health.Land(20);
                    yield return new WaitForSecondsRealtime(.29f);
                    check(MissionFailed && Time.timeScale>0 && Time.timeScale<.16f && walker.view.fieldOfView<failureFov,
                        "death eases down before the menu freezes the world");
                    yield return new WaitForSecondsRealtime(4.15f);
                    check(Health.Dead && MissionFailed && failureDetail==JobTitle,
                        "death in a mission never auto-respawns or names the cause");
                    yield return snap("MissionDeath");
                    yield return Choose(1);
                    yield break;
                case 3:
                {
                    check(scene==Shot.Bill && !parkedTruck && !rewardPaid && !HasCase &&
                        Ledger.For(false).Cash==checkpointCash,"restart returns to the first cutscene with original wallet");
                    if(failed())yield break;
                    EndScene();
                    Phone.AwaitJesseCall=false;
                    sealedOrder=true;
                    SetJob(Job.Carry);
                    BeginScene(Shot.Deal,props.Box);
                    EndScene();
                    yield return WaitForPoint();
                    var paid=CaptureGame(false);
                    var legacy=ReadMissionPoint(LegacyMissionOrigin(paid,false),false,true);
                    check(paid.story.phase==Job.Home && paid.story.rewardPaid && paid.cash==checkpointCash+600 &&
                        legacy!=null && legacy.cash==paid.cash && legacy.story.paidBeforeStart,
                        "legacy saves past the handoff remember the first payment when restarting");
                    paidBeforeStart=legacy!=null && legacy.story.paidBeforeStart;
                    rewardPaid=false;
                    SetJob(Job.Carry);
                    BeginScene(Shot.Deal,props.Box);
                    EndScene();
                    check(rewardPaid && Ledger.For(false).Cash==paid.cash,"replaying an already paid legacy deal grants no second reward");
                    paidBeforeStart=false;
                    if(failed())yield break;
                    SetJob(Job.Done);
                    bannerTime=0;
                    var late=Clock.Now.Date.AddDays(1).AddHours(8).AddMinutes(31);
                    Clock.SkipTo(late);
                    Ledger.Advance();Phone.Comms.SleepThrough();
                    yield return null;
                    check(SchoolAvailable && !SchoolActive && missionOrigin==null && missionStep==null &&
                        TryMissionPin(out var pin) && pin.Letter=="S" && pin.Closed,
                        "school unlocked with closed pin but no active objective or old checkpoint");
                    if(failed())yield break;
                    SetPaused(true);
                    Measure();
                    var rect=MapViewportRect();
                    check(SelectMissionPin(rect,Vector2.zero,true) && StreetMapFor(true) &&
                        navigationHasTarget && navigationRawTarget==new Vector2(schoolProps.Exterior.position.x,schoolProps.Exterior.position.z),
                        "R focuses school entrance from the house and builds a real route");
                    check(viewingMissionRoute && zoom<.33f,"the entire road trip fits on the map");
                    yield return snap("SchoolMap");
                    check(SelectMissionPin(rect,Vector2.zero,true) && !viewingMissionRoute && Mathf.Approximately(zoom,.32f),
                        "second R frames the school and approach roads");
                    yield return snap("SchoolEntranceMap");
                    ClearMapNavigation();
                    check(TryMissionPin(out var mark) && SelectMissionPin(rect,
                        MissionAnchor(rect,true,MapViewSize(rect,true),mark,out _),false) && navigationHasTarget,
                        "clicking S works after GPS is cleared");
                    ClearMapNavigation();
                    SetPaused(false);
                    yield return snap("SchoolDirection");
                    yield return At(schoolProps.Exterior.position);
                    check(!SchoolActive && showSchoolHours && !AdvanceSchool(0,true),"08:31 is outside admission hours");
                    yield return new WaitForSecondsRealtime(2.4f);
                    yield return snap("SchoolClosed");
                    yield return At(props.BillStand);
                    check(!showSchoolHours,"school hint disappears away from entrance");
                    Clock.SkipTo(late.AddDays(1).AddMinutes(-1));
                    Ledger.Advance();Phone.Comms.SleepThrough();
                    yield return At(schoolProps.Exterior.position);
                    check(SchoolActive && !showSchoolHours && schoolPhase==SchoolPhase.AtDesk,
                        "08:30 accepted on foot without pressing a key");
                    if(failed())yield break;
                    yield return WaitForPoint();
                    Clock.SkipTo(Clock.Now.AddMinutes(2));
                    Ledger.Advance();Phone.Comms.SleepThrough();
                    yield return At(schoolProps.PrepStand.position);
                    yield return Press(KeyCode.F);
                    yield return WaitForPoint();
                    check(schoolPhase==SchoolPhase.TeachLesson && missionOrigin!=null,
                        "notes are a separate school checkpoint after admission closes");
                    if(failed())yield break;
                    yield return At(props.BillStand);
                    AdvanceSchool(21,false);
                    check(MissionFailed,"leaving the school triggers the same failure menu");
                    if(failed())yield break;
                    yield return Choose(0);
                    yield break;
                }
                case 4:
                    check(schoolPhase==SchoolPhase.TeachLesson && Near(schoolProps.PrepStand.position,2) &&
                        !SchoolOpen(Clock.Now) && !schoolPayReceived,"retry restores notes, time and unpaid shift");
                    if(failed())yield break;
                    yield return At(props.BillStand);
                    AdvanceSchool(21,false);
                    yield return Choose(1);
                    yield break;
                case 5:
                    check(schoolPhase==SchoolPhase.AtDesk && Near(schoolProps.Exterior.position,3) &&
                        !schoolPayReceived,"restart resets the shift to its real entrance");
                    if(failed())yield break;
                    yield return At(props.BillStand);
                    AdvanceSchool(21,false);
                    yield return Choose(2);
                    yield break;
                case 6:
                    check(SchoolAvailable && !SchoolActive && schoolWaitForExit && missionOrigin==null &&
                        missionStep==null && TryMissionPin(out var offered) && offered.Letter=="S",
                        "exit leaves free roam at S without immediate readmission");
                    yield return At(props.BillStand);
                    check(!schoolWaitForExit,"moving away rearms the school");
                    Clock.SkipTo(Clock.Now.Date.AddDays(1).AddHours(6));
                    Ledger.Advance();Phone.Comms.SleepThrough();
                    yield return At(schoolProps.Exterior.position);
                    check(SchoolActive && schoolPhase==SchoolPhase.AtDesk,"next fresh approach at 06:00 starts the shift");
                    yield break;
            }
        }
    }
}
