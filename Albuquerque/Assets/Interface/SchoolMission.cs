using UnityEngine;

namespace ABQ
{
    public sealed partial class PauseMenu
    {
        const int SchoolPay = 180;
        const float LessonSeconds = 3.25f;
        SchoolProps schoolProps;
        SchoolPhase schoolPhase = SchoolPhase.Locked;
        bool schoolPayReceived, schoolWorking, schoolCheckedRoute;
        float schoolWorkTime, nextSchoolBind;
        long schoolLastShiftTicks;
        System.DateTime lessonEnd,displayEnd;
        string lessonHint;

        internal bool SchoolWorking => schoolWorking;
        internal bool SchoolActive => schoolPhase is SchoolPhase.GoToSchool or SchoolPhase.AtDesk or SchoolPhase.TeachLesson;

        void StartSchool()
        {
            schoolProps = new SchoolProps();
            schoolPhase = SchoolPhase.Locked;
            schoolPayReceived = schoolWorking = schoolCheckedRoute = false;
            schoolWorkTime = nextSchoolBind = 0;
            schoolLastShiftTicks = 0;
        }

        void DisposeSchool() => schoolProps = null;

        void UnlockSchool()
        {
            if (schoolPhase != SchoolPhase.Locked) return;
            schoolPhase = SchoolPhase.GoToSchool;
            schoolPayReceived = schoolCheckedRoute = false;
            Phone?.JesseMessage("Мистер Уайт, у вас же урок. Я потом напишу.");
            StoryNotice("ШКОЛА · короткая смена");
            RequestAutosave();
        }

        // Proximity advances the arrival without claiming the frame or any input.
        // F belongs to this task only at the two teaching spots; E never does.
        bool CanTeachHere => cast && !cast.IsJesse && !Paused && !Choosing && !FilmPlaying &&
            !SleepBusy && !WalletOpen && !CabinActive && !Phone.Open && !Phone.Visible &&
            walker && !Health.Dead && Standing;

        internal bool AdvanceSchool(float dt, bool use)
        {
            if (!SchoolActive) return false;
            if (schoolProps == null || !schoolProps.Ready)
            {
                if (Time.unscaledTime < nextSchoolBind) return false;
                nextSchoolBind = Time.unscaledTime + 2;
                schoolProps = new SchoolProps();
                if (!schoolProps.Ready) return false;
            }
            // Give Walter a route like the previous chapter, without replacing
            // a custom waypoint or re-adding a marker the player removed.
            if (schoolPhase == SchoolPhase.GoToSchool && !schoolCheckedRoute && cast && !cast.IsJesse)
            {
                schoolCheckedRoute = true;
                if (!manualRoute && !jobRoute.HasValue && !navigationHasTarget && !navigationNoPath)
                    RouteTo(schoolProps.Exterior.position);
            }
            if (!CanTeachHere)
            {
                // Never leave hands/input owned by this mission. An interrupted
                // demonstration resumes at the saved "teach" checkpoint.
                schoolWorking = false;
                return false;
            }

            var feet = player.position;
            if (schoolPhase == SchoolPhase.GoToSchool)
            {
                if (schoolProps.Inside(feet))
                {
                    schoolPhase = SchoolPhase.AtDesk;
                    Vector3 pin = schoolProps.Exterior.position;
                    if (jobRoute.HasValue && (jobRoute.Value - new Vector2(pin.x, pin.z)).sqrMagnitude < .01f)
                        RouteTo(null);
                    StoryNotice("Смена началась · подготовьте конспект в кабинете химии");
                    RequestAutosave();
                }
                return false;
            }

            if (schoolPhase == SchoolPhase.AtDesk)
            {
                if (!use || !schoolProps.CanReach(schoolProps.PrepStand, feet)) return false;
                schoolPhase = SchoolPhase.TeachLesson;
                StoryNotice("Конспект готов · проведите урок у доски");
                RequestAutosave();
                return true;
            }

            bool atBoard = schoolProps.CanReach(schoolProps.BoardStand, feet);
            if (!atBoard) { schoolWorking = false; return false; }
            if (schoolWorking)
            {
                schoolWorkTime -= Mathf.Max(0, dt);
                if (schoolWorkTime <= 0) FinishSchoolShift();
                return false;
            }
            if (!use) return false;
            schoolWorking = true;
            lessonEnd = EndOfClass(Clock.Now);
            schoolWorkTime = LessonSeconds;
            return true;
        }

        // A regular shift ends at three. Arriving after the bell or outside
        // school hours gives one lesson without skipping to the following shift.
        static System.DateTime EndOfClass(System.DateTime start)
        {
            var bell = start.Date.AddHours(15);
            var lesson = start.AddMinutes(45);
            return start.Hour >= 8 && lesson <= bell ? bell : lesson;
        }

        void FinishSchoolShift()
        {
            schoolWorking = false;
            if (schoolPhase != SchoolPhase.TeachLesson) return;
            if (!schoolPayReceived)
            {
                if (!Ledger.AddCash(false, SchoolPay, "Школьная смена"))
                {
                    // A rejected payout must not advance the clock.
                    StoryNotice("В бумажнике нет места для оплаты смены");
                    return;
                }
                schoolPayReceived = true;
            }
            Clock.SkipTo(lessonEnd);
            // LateUpdate can write the checkpoint this frame. Save the wallet
            // and handsets at the same time as the clock, not one update behind.
            Ledger.Advance();
            Phone.Comms.SleepThrough();
            Phone.CheckAlarm();
            schoolLastShiftTicks = Clock.Now.Ticks;
            schoolPhase = SchoolPhase.Completed;
            Phone.JesseMessage("Ну как, мистер Уайт, отмучились?");
            StoryNotice("Смена завершена   +$" + SchoolPay);
            RequestAutosave();
        }

        internal bool DrawSchoolObjective()
        {
            if (!HudVisible || !cast || cast.IsJesse || !SchoolActive || schoolProps == null || !schoolProps.Ready) return false;
            if (schoolWorking)
            {
                FieldHint("Уолтер объясняет тему и отвечает на вопросы класса.");
                return true;
            }
            if (schoolPhase == SchoolPhase.GoToSchool)
            {
                Objective("Придите в школу и пройдите в вестибюль.", "вестибюль", Sage);
                return true;
            }
            if (schoolPhase == SchoolPhase.AtDesk)
            {
                if (CanTeachHere && schoolProps.CanReach(schoolProps.PrepStand, player.position))
                    FieldHint("Чтобы подготовить конспект у портфеля,", "F");
                else Objective("В кабинете химии найдите портфель у учительского стола.", "портфель", Sage);
                return true;
            }
            if (CanTeachHere && schoolProps.CanReach(schoolProps.BoardStand, player.position))
            {
                var end = EndOfClass(Clock.Now);
                if (lessonHint == null || displayEnd != end)
                {
                    displayEnd = end;
                    lessonHint = $"Чтобы провести урок до {end:HH:mm},";
                }
                FieldHint(lessonHint, "F");
            }
            else Objective("Подойдите к классной доске и проведите урок.", "доске", Sage);
            return true;
        }
    }
}
