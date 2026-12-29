using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace ABQ
{
    public sealed partial class PauseMenu
    {
        // Explicit QA-only path. The actor is staged ONCE at the outdoor start;
        // every approach/doorway after that uses the normal walking controller.
        // No release save or PlayerPrefs are read, copied or changed.
        internal IEnumerator CheckSchoolRepair(Action<bool,string> check, Func<string,IEnumerator> snapshot)
        {
            if (!Probe.Active || Array.IndexOf(Environment.GetCommandLineArgs(), "-abqSchoolRepair") < 0 ||
                Application.companyName != "ABQ QA" || !Application.productName.StartsWith("Breaking Theft QA ", StringComparison.Ordinal))
            { check(false, "school probe requires isolated player profile"); yield break; }

            bool failed = false;
            void Assert(bool ok, string detail) { check(ok, "SCHOOL MISSION " + detail); failed |= !ok; }
            var p = schoolProps = new SchoolProps();
            Assert(p.Ready && cast && !cast.IsJesse && !Paused, "Walter, gameplay input and baked zones ready");
            if (failed) yield break;
            var inward = p.FoyerZone.position - p.Entrance.position; inward.y = 0; inward.Normalize();
            var along = Vector3.Cross(Vector3.up, inward).normalized;
            var corridor = p.Site.Find("SchoolClassDoor"); var roomSide = p.Site.Find("SchoolClassDoorInside");
            Assert(corridor && roomSide, "bound classroom doorway present");
            if (failed) yield break;
            var dir = roomSide.position - corridor.position; dir.y = 0; dir.Normalize();
            var world = GetComponent<CharacterController>() ?? player.GetComponent<CharacterController>();
            Assert(world && world.enabled, "normal player capsule enabled");
            if (failed) yield break;
            Probe.InputVector = Vector2.zero;
            walker.TestGait = GroundGait.Walk;
            walker.StageActor(p.Exterior.position + along * .74f, 0);
            walker.SetOrbit(0, 10, 2.15f);
            Physics.SyncTransforms();
            for (int i=0; i<10; i++) yield return null;
            Assert(!p.Inside(player.position) && !p.Inside(p.Entrance.position) && !p.Inside(p.FoyerZone.position + Vector3.up*4.1f),
                "apron, doorway threshold and upper storey cannot trigger ground-floor arrival");
            if (failed) yield break;

            IEnumerator Tap(KeyCode key)
            {
                TestPhoneKey = key;
                yield return null; yield return null;
            }
            IEnumerator WalkTo(Vector3 goal, string name, float radius=.33f)
            {
                // In QA orbit yaw zero makes walking input world-aligned. Use a
                // real-time deadline and report any collision instead of teleporting.
                walker.SetOrbit(0, 10, 2.15f);
                Vector2 target = new Vector2(goal.x,goal.z);
                Vector2 pos() => new Vector2(player.position.x,player.position.z);
                float limit = Time.realtimeSinceStartup + 10f + Vector2.Distance(pos(),target)*4.5f;
                while (Time.realtimeSinceStartup < limit && Vector2.Distance(pos(),target)>radius)
                {
                    Vector2 delta = target-pos();
                    Probe.InputVector = delta.normalized * Mathf.Clamp(delta.magnitude*2.7f,.36f,1f);
                    yield return null;
                }
                Probe.InputVector = Vector2.zero;
                for (int i=0;i<3;i++) yield return null;
                Assert(Vector2.Distance(pos(),target)<radius+.25f && Mathf.Abs(player.position.y-goal.y)<.65f,
                    $"walked {name} via controller; distance={Vector2.Distance(pos(),target):F2} feet={player.position:F2} goal={goal:F2}");
            }
            var args = Environment.GetCommandLineArgs();
            int output = Array.IndexOf(args, "-abqOutput");
            string evidence = output>=0 && output+1<args.Length ? Path.GetFullPath(args[output+1]) : Application.temporaryCachePath;
            string isolated = Path.Combine(evidence,"school-save-"+Guid.NewGuid().ToString("N"));
            var scratch = new SaveBook(isolated);
            // Old chapter still in progress: a missing school field must stay locked.
            RestoreSchool(null);
            Assert(job != Job.Done && schoolPhase == SchoolPhase.Locked && !AdvanceSchool(1,true), "chapter gate preserved");
            if (failed) yield break;
            var chapter = CaptureGame();
            chapter.school=null;
            chapter.story.phase = chapter.story.resume = Job.Done;
            chapter.story.rewardPaid = chapter.story.sealedOrder = true;
            chapter.story.suspended = false;
            Assert(chapter.Valid(), "synthetic previous-version completed chapter is a valid save");
            if (failed) yield break;
            RestoreGame(chapter);
            Assert(schoolPhase==SchoolPhase.GoToSchool, "old chapter-complete save unlocks school without replay");
            if (failed) yield break;
            AdvanceSchool(0,false);
            int balance = Ledger.For(false).Cash;
            Assert(!AdvanceSchool(0,true) && schoolPhase == SchoolPhase.GoToSchool, "F outside school remains unconsumed");
            yield return Tap(KeyCode.E);
            Assert(schoolPhase == SchoolPhase.GoToSchool, "E outside does not simulate entry");
            Assert(!SchoolActive && showSchoolHours && !jobRoute.HasValue, "outside hours shows help without taking a route");
            if (failed) yield break;

            // Both walks cross the actual exterior/interior leaves with no E/F.
            Clock.SkipTo(Clock.Now.Date.AddDays(1).AddHours(7));
            Ledger.Advance();
            Phone.Comms.SleepThrough();
            yield return WalkTo(p.FoyerZone.position + along * .74f - Vector3.up*.12f, "through front door");
            Assert(schoolPhase == SchoolPhase.AtDesk, "physical arrival advanced to preparation without key press");
            if (failed) yield break;
            Vector3 hallSide=corridor.position-dir*1.25f;
            Vector3 corner=player.position+inward*Vector3.Dot(hallSide-player.position,inward);
            corner.y=hallSide.y;
            yield return WalkTo(corner,"along foyer");
            if (failed) yield break;
            yield return WalkTo(hallSide,"to classroom");
            if (failed) yield break;
            yield return WalkTo(roomSide.position,"through classroom door");
            if (failed) yield break;
            yield return WalkTo(p.PrepStand.position,"to teacher's briefcase");
            if (failed) yield break;
            yield return Tap(KeyCode.E);
            Assert(schoolPhase == SchoolPhase.AtDesk,"E at work station does not claim inventory input");
            Vector3 look = p.Portfolio.position - player.position;
            walker.SetOrbit(Mathf.Atan2(look.x,look.z)*Mathf.Rad2Deg,12,1.9f);
            if (snapshot != null) yield return snapshot("04_School_Teacher_Desk");
            yield return Tap(KeyCode.F);
            Assert(schoolPhase == SchoolPhase.TeachLesson && !schoolWorking && Ledger.For(false).Cash == balance,
                "F prepares lesson, no salary yet");
            if (failed) yield break;
            scratch.Write(2,CaptureGame());
            var disk = new SaveBook(isolated).entries[2].data;
            Assert(disk != null && disk.Valid() && disk.school.phase == SchoolPhase.TeachLesson, "intermediate checkpoint survived actual save-file decode");
            if (failed) yield break;
            RestoreGame(disk);
            Assert(schoolPhase == SchoolPhase.TeachLesson && !AdvanceSchool(0,true), "desk does not finish lesson after restore");
            if (failed) yield break;
            // Keep the walk in the aisle until past the work surface. Geometry
            // determines which end of the teaching desk is closest to the board.
            Vector3 side = p.BoardStand.position - p.PrepStand.position;
            side = Vector3.Dot(side,p.Site.right)*p.Site.right;
            if (side.sqrMagnitude < .01f) side = p.Site.forward;
            side.Normalize();
            Vector3 aisle = p.PrepStand.position + side*(Vector3.Dot(p.BoardStand.position-p.PrepStand.position,side)+.85f);
            yield return WalkTo(aisle,"along teaching desk aisle");
            if (failed) yield break;
            Vector3 end = p.BoardStand.position + side*.85f;
            yield return WalkTo(end,"around end of desk");
            if (failed) yield break;
            yield return WalkTo(p.BoardStand.position,"to chalkboard");
            if (failed) yield break;
            look=p.BoardFocus.position-player.position;
            walker.SetOrbit(Mathf.Atan2(look.x,look.z)*Mathf.Rad2Deg,8,1.85f);
            // Stage a known in-game Friday without touching a player's profile.
            // The late lesson crosses the 19:00 family debit but no overnight events.
            var friday=Clock.Now.Date.AddDays(1);
            while(friday.DayOfWeek!=DayOfWeek.Friday) friday=friday.AddDays(1);
            Clock.SkipTo(friday.AddHours(18).AddMinutes(30));
            Ledger.Advance();
            Phone.Comms.SleepThrough();
            int bankBefore=Ledger.For(false).Bank;
            int messagesBefore=Phone.Comms.Book.Threads[2].Count+Phone.Comms.Book.Threads[7].Count;
            var expectedEnd=Clock.Now.AddMinutes(45);
            yield return Tap(KeyCode.F);
            Assert(schoolWorking,"F begins teaching at chalkboard");
            float timeout=Time.realtimeSinceStartup+30f;
            while(schoolPhase!=SchoolPhase.Completed && Time.realtimeSinceStartup<timeout)yield return null;
            Assert(schoolPhase==SchoolPhase.Completed && schoolPayReceived && Ledger.For(false).Cash==balance+SchoolPay &&
                Math.Abs((new DateTime(schoolLastShiftTicks)-expectedEnd).TotalMinutes)<=1,
                "late lesson lasts 45 minutes, one $180 payout");
            // Coroutine resumes immediately after Update, exactly where the
            // auto slot is eligible for LateUpdate on the completion frame.
            scratch.Write(4,CaptureGame());
            var firstSnapshot=new SaveBook(isolated).entries[4].data;
            Assert(firstSnapshot!=null && firstSnapshot.walterMoney.bank==bankBefore-24 &&
                Array.FindAll(firstSnapshot.phones[0].messages, m=>m.person==2 || m.person==7).Length==messagesBefore &&
                firstSnapshot.phones[0].inbox[0]==0, "first save includes the family debit and lesson SMS, no overnight texts");
            if (failed) yield break;
            if (snapshot != null) yield return snapshot("05_School_Shift_Complete");
            // Normal autosave would wait out an unrelated incoming call.
            timeout=Time.realtimeSinceStartup+35f;
            while (!CanCaptureGame && Time.realtimeSinceStartup<timeout) yield return null;
            Assert(CanCaptureGame,"completed shift can be saved: "+(SaveBlockedReason??"ready"));
            if (failed) yield break;
            scratch.Write(3,CaptureGame());
            disk=new SaveBook(isolated).entries[3].data;
            Assert(disk != null && disk.Valid() && (int)disk.school.phase == 3, "old Completed=3 value preserved on disk");
            if (failed) yield break;
            RestoreGame(disk);
            yield return Tap(KeyCode.F);
            Assert(!SchoolActive && !SchoolWorking && !schoolProps.CanReach(schoolProps.PrepStand, player.position) &&
                Ledger.For(false).Cash==balance+SchoolPay && !AdvanceSchool(15f,true),
                "completed shift cannot pay twice after loading");
        }
    }
}
