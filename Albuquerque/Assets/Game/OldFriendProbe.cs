using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;
using Shot = ABQ.OldFriendFilm.Shot;
using Stage = ABQ.MixingSession.Stage;

namespace ABQ
{
    public sealed partial class PauseMenu
    {
        // Only -abqTest -abqOldFriend. Skip intercity drives, but use the real
        // controller, door, seats, camera, wheel input and cargo in the RV.
        internal IEnumerator CheckOldFriend(Action<bool,string> check,Func<string,IEnumerator> save)
        {
            if(!StoryTest)yield break;
            bool failed=false;
            void Require(bool ok,string reason)
            {
                check(ok,reason);
                if(!ok)failed=true;
            }
            IEnumerator Until(Func<bool> ready,float limit,string reason)
            {
                float deadline=Time.realtimeSinceStartup+limit;
                while(!ready() && Time.realtimeSinceStartup<deadline)yield return null;
                Require(ready(),reason);
            }
            IEnumerator At(Vector3 mark,float yaw=0)
            {
                walker.StageActor(mark,yaw);
                for(int i=0;i<4;i++)yield return null;
                Require(Near(mark,.58f),"actor can stand at "+mark);
            }
            void MoveCar(Vector3 target)
            {
                target.y=Street.Height(target);
                Mesa.Root.SetPositionAndRotation(target,Quaternion.identity);
                Physics.SyncTransforms();
            }
            bool PressF()
            {
                bool consumed=AdvanceStory(0,true,false);
                if(consumed)storyActionFrame=Time.frameCount;
                return consumed;
            }
            IEnumerator Gate(Car vehicle,bool open)
            {
                string label=vehicle.DisplayName+(open?" open":" closed");
                Require(vehicle.AtTrunk && vehicle.ToggleTrunk(),"toggle "+label);
                if(failed)yield break;
                Require(!vehicle.TrunkOpen && !vehicle.TrunkClosed,"gate moves before "+label);
                yield return Until(()=>open?vehicle.TrunkOpen:vehicle.TrunkClosed,3,label);
                yield return null;
            }
            void ReloadStory(Job expected)
            {
                var data=JsonUtility.FromJson<StoryState>(JsonUtility.ToJson(CaptureStory()));
                Require(data.Valid() && data.phase==expected,"valid story save "+expected);
                if(failed)return;
                props.HideBox();
                film.HidePartner();
                job=Job.Bill;
                RestoreStory(data);
                Require(job==expected,"restore "+expected);
            }
            IEnumerator Cut(Shot expected)
            {
                yield return Until(()=>scene==expected,3,"entered "+expected);
                if(scene!=expected)yield break;
                yield return Until(()=>filmTime>.45f,3,"skip available in "+expected);
                if(expected==Shot.Inspect)yield return save("00_Case_Inspect");
                if (expected==Shot.Bill && scene.HasValue)
                {
                    float held=filmTime;
                    TestPhoneKey=KeyCode.JoystickButton7;
                    yield return null;
                    Require(Paused && Time.timeScale==0 && filmTime==held && scene==expected,
                        "Start pauses the actual chapter without advancing a line");
                    if(failed)yield break;
                    yield return null;
                    TestPhoneKey=KeyCode.JoystickButton7;
                    yield return null;
                    Require(!Paused && Time.timeScale>0 && scene==expected,"Start resumes the same chapter shot");
                    if(failed)yield break;
                    TestPhoneKey=KeyCode.JoystickButton0;
                    yield return null;
                    Require(sceneOut>0 && scene==expected,"controller select starts the skip fade");
                }
                else if(scene.HasValue)AdvanceScene(.01f,true);
                yield return Until(()=>!scene.HasValue,4,"exited "+expected);
                yield return null;
            }
            IEnumerator Approach(Vector3 start,Shot expected)
            {
                yield return At(start);
                Require(!scene.HasValue,"outside "+expected+" conversation radius");
                Probe.InputVector=Vector2.up;
                yield return Until(()=>scene.HasValue,3,"walk up without F for "+expected);
                Probe.InputVector=Vector2.zero;
                if(!failed)yield return Cut(expected);
            }
            IEnumerator Use()
            {
                Rv.TestUse=true;
                yield return null;
                yield return Until(()=>!Rv.TestUse && !Rv.MovingThroughDoor,5,"RV consumes one E press");
            }

            int balance=Ledger.For(false).Cash;
            Vector2 previous=new(75,-1800);
            SetNavigationDestination(Vector2.zero,previous);
            yield return At(props.BillStand);
            Require(PressF(),"F reads bill");
            yield return Cut(Shot.Bill);
            if(failed || job!=Job.Dial)yield break;
            Require(PressF(),"F dials Jesse");
            yield return Until(()=>scene.HasValue,6,"Jesse picks up");
            yield return Cut(Shot.Call);
            if(failed || job!=Job.Parking)yield break;
            Require(navigationHasTarget && navigationRawTarget==jobRoute,"GPS to A1A");
            yield return Until(()=>!Phone.Visible,3,"phone lowered");
            yield return At(new Vector3(-.41f,.13f,-1.23f));
            Require(!PressF(),"story leaves F available at the key ring");
            Probe.TakeKeys=true;
            yield return null;
            Probe.TakeKeys=false;
            yield return Until(()=>Keys.Owned && !Keys.Busy,4,"Walter takes physical keys");
            MoveCar(ParkingSpace);
            yield return Approach(JesseAtLot+Vector3.back*2.95f,Shot.Meet);
            if(failed)yield break;
            yield return At(Tailgate);
            Require(!PressF() && job==Job.Inspect,"closed tailgate blocks inspection");
            yield return Gate(Camino,true);
            if(failed)yield break;
            Require(PressF(),"F inspects container");
            yield return Cut(Shot.Inspect);
            Require(job==Job.CloseTruck,"inspection waits for the tailgate");
            yield return Gate(Camino,false);
            Require(job==Job.Trailer && navigationHasTarget && navigationRawTarget==jobRoute,"GPS to RV");
            if(failed)yield break;

            MoveCar(Rv.OutsideParking);
            var side=(Rv.OutsideParking-Rv.Entrance).normalized;
            var forward=Vector3.Cross(side,Vector3.up);
            yield return At(Rv.Entrance,Quaternion.LookRotation(-side).eulerAngles.y);
            Require(Rv.ByDoor && !Rv.Inside && !CanStartBatch && !PressF() && batch==null,"no outside table shortcut");
            if(failed)yield break;

            // Use the live camera for a single unobstructed three-quarter exterior.
            // Every other frame is the normal cabin or chase camera.
            var cam=walker.view;
            var oldPose=new Pose(cam.transform.position,cam.transform.rotation);
            float oldLens=cam.fieldOfView;
            int oldMask=cam.cullingMask;
            SetPaused(true);
            try
            {
                var centre=Rv.Entrance-side*2.06f-forward*1.40f;
                var eye=centre+side*8.6f+forward*8.1f+Vector3.up*2.25f;
                cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(centre+Vector3.up*1.54f-eye));
                cam.cullingMask=~(1<<8);
                cam.fieldOfView=36;
                HDCamera.GetOrCreate(cam).Reset();
                yield return save("01_RV_Exterior");
            }
            finally
            {
                cam.cullingMask=oldMask;
                cam.fieldOfView=oldLens;
                cam.transform.SetPositionAndRotation(oldPose.position,oldPose.rotation);
                HDCamera.GetOrCreate(cam).Reset();
                SetPaused(false);
            }
            yield return null;
            yield return Use();
            Require(Rv.Inside && !Rv.Driving && Rv.ByDoor && cam.nearClipPlane<.06f,"first E enters aisle only");
            if(failed)yield break;

            Vector2 Offset(Vector3 spot)
            {
                var delta=spot-player.position;
                return new Vector2(Vector3.Dot(delta,side),Vector3.Dot(delta,forward));
            }
            IEnumerator WalkAisle(Vector3 spot,string label)
            {
                Rv.Face(0);
                float until=Time.realtimeSinceStartup+9;
                while(Offset(spot).sqrMagnitude>.12f*.12f && Time.realtimeSinceStartup<until)
                {
                    Rv.TestMove=Vector2.ClampMagnitude(Offset(spot)*2.1f,1);
                    yield return null;
                }
                Rv.TestMove=Vector2.zero;
                yield return new WaitForSecondsRealtime(.22f);
                Require(Offset(spot).magnitude<.27f && Rv.Inside && !Rv.Driving,label);
            }
            Rv.Face(-168,13);
            yield return save("02_RV_Aisle");
            Rv.Face(-134,25);
            yield return save("02b_RV_Tools");
            yield return WalkAisle(Rv.SeatSpot,"walk to driver's seat");
            Require(Rv.BySeat && !Rv.ByDoor && !PressF(),"chair reachable, no work prompt");
            if(failed)yield break;
            Rv.Face(-25,29);
            yield return save("03_RV_Cockpit");
            yield return Use();
            Require(Rv.Driving,"second E sits down");
            yield return Until(()=>Rv.Drive.Running,5,"starter catches");
            if(failed)yield break;
            Vector3 start=Rv.Entrance;
            double litres=Rv.Drive.FuelLitres;
            Rv.TestMove=Vector2.up;
            yield return Until(()=>Rv.Drive.Speed>=2.6f,4,"RV accelerates");
            Rv.TestMove=Vector2.zero;
            if(failed)yield break;
            yield return Use();
            Require(Rv.Driving,"cannot stand up at speed");
            yield return save("04_RV_Driving");
            Rv.TestMove=Vector2.down;
            yield return Until(()=>Rv.Drive.CanExit,4,"RV brakes to a stop");
            Rv.TestMove=Vector2.zero;
            Require(Vector3.Distance(start,Rv.Entrance)>1 && Within(Rv.Entrance,Mesa.Position,18) &&
                Rv.Drive.FuelLitres<litres,"RV advances on fuel near parked Mesa");
            if(failed)yield break;
            yield return Use();
            Require(Rv.Inside && !Rv.Driving && !Rv.Drive.Running,"E restores first person in aisle");
            if(failed)yield break;
            yield return WalkAisle(Rv.WorkSpot+forward*.74f+side*.20f,"walk to workbench");
            if(failed)yield break;
            Rv.Face(-131,29);
            yield return save("05_RV_Workbench");
            Require(Rv.ByTable && PressF() && storyTable,"F opens mission table inside the RV");
            if(batch==null)yield break;
            SetPaused(false);
            Require(!sealedOrder && job==Job.Trailer && Rv.Inside,"cancel is not a seal");
            yield return null;
            Require(PressF() && storyTable,"return to work");
            if(batch==null)yield break;
            try { PlayOrder(); }
            catch(InvalidOperationException ex) { Require(false,ex.Message); }
            Require(sealedOrder && batch.Scored,"fresh seal recorded");
            SetPaused(false);
            yield return null;
            Vector3 onBench=props.Box;
            bool OnBench()=>job==Job.Trailer && sealedOrder && !HasCase && !CanStartBatch &&
                ByCaseSlot && (props.Box-onBench).sqrMagnitude<.0001f;
            Require(OnBench() && (onBench-Rv.Table).sqrMagnitude<2f,"sealed case waits on bench, hands free");
            if(failed)yield break;
            Rv.Face(-56,29);
            yield return save("06_RV_Case");
            Require(PressF() && job==Job.Load && HasCase && (props.Box-onBench).sqrMagnitude>.04f,
                "F takes the case from the bench");
            yield return null;
            Require(PressF() && OnBench(),"F returns case to bench to free the driver's hands");
            yield return null;
            Require(PressF() && HasCase,"recover case before suspension");
            SuspendStory(null);
            ResumeStory();
            Require(OnBench(),"resume restores sealed case without a second batch");
            yield return null;
            Require(PressF() && job==Job.Load && Rv.Inside && HasCase,"carry sealed case inside");
            if(failed)yield break;
            yield return WalkAisle(Rv.DoorSpot,"carry case back to side door");
            Require(Rv.ByDoor,"door reachable with case");
            if(failed)yield break;
            yield return Use();
            Require(!Rv.Inside && HasCase && Near(Rv.Entrance,1.3f),"E exits with case at new RV position");
            if(failed)yield break;
            yield return At(Trunk);
            Require(!PressF() && HasCase,"closed hatch blocks loading");
            yield return Gate(Mesa,true);
            if(failed)yield break;
            Require(PressF() && job==Job.Secure && !HasCase,"F loads Mesa");
            ReloadStory(Job.Secure);
            Require((props.Box-Mesa.CaseAnchor.position).sqrMagnitude<.0001f,"one restored case at cargo anchor");
            if(failed)yield break;
            yield return save("07_Mesa_Loaded");
            Require(PressF() && HasCase,"take case back before departure");
            Require(PressF() && job==Job.Secure,"repack case before departure");
            yield return Gate(Mesa,false);
            Require(job==Job.Deliver,"close hatch to start delivery");
            ReloadStory(Job.Deliver);
            Require(navigationHasTarget && navigationRawTarget==jobRoute,"GPS to handoff");
            MoveCar(DeliverySpace);
            yield return At(Trunk);
            Require(!PressF() && !HasCase,"closed hatch blocks collection");
            yield return Gate(Mesa,true);
            if(failed)yield break;
            Require(PressF() && job==Job.Carry,"F unloads Mesa");
            ReloadStory(Job.Carry);
            Require(HasCase && (props.Box-player.position).sqrMagnitude<2,"case restored in hands");
            yield return Gate(Mesa,false);
            if(failed)yield break;
            yield return Approach(JesseAtDrop+Vector3.back*2.30f,Shot.Deal);
            ReloadStory(Job.Home);
            Require(job==Job.Home && Ledger.For(false).Cash==balance+600,"one cash payment");
            if(failed)yield break;
            SuspendStory(null);
            Require(navigationRawTarget==previous,"waypoint restored on suspension");
            yield return At(props.BillStand);
            Require(PressF() && job==Job.Home,"resume after payment");
            yield return null;
            Require(PressF(),"F puts down money");
            yield return Cut(Shot.Home);
            ReloadStory(Job.Done);
            Require(navigationRawTarget==previous,"waypoint restored after final scene");
            Require(job==Job.Done && !OnJob && !PressF() && Ledger.For(false).Cash==balance+600 &&
                !parkedTruck && !HasCase && !Phone.AwaitJesseCall,"free roam, no duplicate reward");
            if(failed || Array.IndexOf(Environment.GetCommandLineArgs(),"-abqQuickLesson")<0)yield break;
            Require(!SchoolActive && SchoolAvailable && schoolProps.Ready && !jobRoute.HasValue &&
                navigationRawTarget==previous && !showSchoolHours,
                "first chapter leaves the player in free roam with the original waypoint");
            if(failed)yield break;
            var morning=Clock.Now.Date.AddDays(1).AddHours(6);
            Clock.SkipTo(morning.AddMinutes(-1));
            Ledger.Advance();Phone.Comms.SleepThrough();
            yield return At(schoolProps.Exterior.position);
            Require(SchoolAvailable && !SchoolActive && showSchoolHours && !AdvanceSchool(0,true),
                "05:59 shows opening hours at the school and leaves F free");
            Clock.SkipTo(morning);
            yield return Until(()=>SchoolActive,3,"06:00 walk-up begins the shift at the entrance");
            if(failed)yield break;
            Clock.SkipTo(morning.AddMinutes(151));
            Ledger.Advance();Phone.Comms.SleepThrough();
            yield return At(schoolProps.PrepStand.position);
            Require(schoolPhase==SchoolPhase.AtDesk && !showSchoolHours,"08:31 keeps the accepted shift active");
            if(failed)yield break;
            TestPhoneKey=KeyCode.F;yield return null;yield return null;
            Require(schoolPhase==SchoolPhase.TeachLesson,"F prepares notes");
            yield return At(schoolProps.BoardStand.position);
            if(failed)yield break;
            var bell=morning.Date.AddHours(15);
            Ledger.Advance();Phone.Comms.SleepThrough();
            int before=Ledger.For(false).Cash,bank=Ledger.For(false).Bank;
            TestPhoneKey=KeyCode.F;yield return null;yield return null;
            Require(schoolWorking && lessonEnd==bell,"morning lesson targets today's 15:00 bell");
            if(failed)yield break;
            yield return Until(()=>schoolPhase==SchoolPhase.Completed,12,"school shift completes");
            var after=CaptureSchool();
            int scheduled=(morning.DayOfWeek==DayOfWeek.Wednesday?180:0)+(morning.Day==1?940:0);
            Require(after.Valid() && after.payReceived && after.lastShiftClockTicks==bell.Ticks &&
                Ledger.For(false).Cash==before+SchoolPay && Ledger.For(false).Bank==Math.Max(0,bank-scheduled),
                "morning shift pays once and ends on the same day");
            RestoreSchool(JsonUtility.FromJson<SchoolState>(JsonUtility.ToJson(after)));
            TestPhoneKey=KeyCode.F;yield return null;yield return null;
            Require(!SchoolActive && !SchoolWorking && Ledger.For(false).Cash==before+SchoolPay,
                "restored lesson cannot be paid twice");
        }

        // Exercise the real session with keyboard inputs, without waiting between ticks.
        void PlayOrder()
        {
            var s=batch;
            int ticks=0;
            void Tick(MixingSession.InputFrame input=default)
            {
                if(++ticks>24000)throw new InvalidOperationException("Old Friend stalled at "+s.Phase);
                if(s.Step(1f/60,input)==MixingSession.Cue.Seal)RecordSealedBatch();
            }
            var press=new MixingSession.InputFrame{Assist=true,AssistPressed=true};
            while(s.Pick!=s.Clean)Tick(new(){Edge=1});
            Tick(press);
            float speed=0;
            while(!s.Scored)
            {
                Tick();
                if(s.Repair || s.Phase==Stage.Zero)
                    Tick(new(){Turn=Mathf.Abs(s.Dial)<.003f?0:s.Dial>0?-1:1});
                else switch(s.Phase)
                {
                    case Stage.Powder:
                    case Stage.Pour:
                        var phase=s.Phase;
                        Tick(); // release the key after changing stages
                        Tick(press);
                        while(s.Fill<1.04f)Tick(new(){Assist=true});
                        while(s.Phase==phase)Tick();
                        break;
                    case Stage.Stir:
                        while(s.Phase==Stage.Stir)
                        {
                            int turn=speed*s.Direction<s.Speed?s.Direction:0;
                            speed=Mathf.MoveTowards(speed,turn*9,(turn==0?6:8)/60f);
                            Tick(new(){Turn=turn});
                        }
                        break;
                    case Stage.SwitchOn:Tick(press);break;
                    case Stage.Warm:if(s.Bubbling)Tick(press);break;
                    case Stage.Crack:
                        if(s.Sheet.Complete)break;
                        Tick(press);
                        for(int i=1;i<35;i++)Tick(new(){Assist=true});
                        for(int i=0;i<19;i++)Tick();
                        break;
                    case Stage.Wrap:Tick();while(!s.Scored)Tick(new(){Assist=true});break;
                }
            }
        }
    }
}
