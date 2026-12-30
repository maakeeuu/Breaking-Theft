using UnityEngine;

namespace ABQ
{
    public sealed partial class PauseMenu
    {
        const int SchoolPay = 180;
        const float LessonSeconds = 3.25f;
        SchoolProps schoolProps;
        SchoolPhase schoolPhase = SchoolPhase.Locked;
        const string SchoolTitle = "Короткая смена";
        const string SchoolHours = "06:00–08:30";
        bool schoolPayReceived, schoolWorking, schoolWaitForExit;
        bool showSchoolHours;
        float schoolWorkTime, nextSchoolBind;
        long schoolLastShiftTicks;
        System.DateTime lessonEnd,displayEnd;
        string lessonHint;

        internal bool SchoolWorking => schoolWorking;
        // GoToSchool was saved as 1 in the first public builds. It now means an
        // invitation on the map. Only entering the school starts the chapter.
        bool SchoolAvailable => job == Job.Done && schoolPhase == SchoolPhase.GoToSchool;
        internal bool SchoolActive => schoolPhase is SchoolPhase.AtDesk or SchoolPhase.TeachLesson;
        static bool SchoolOpen(System.DateTime time)
        {
            int minute = time.Hour * 60 + time.Minute;
            return minute >= 6 * 60 && minute <= 8 * 60 + 30;
        }

        void StartSchool()
        {
            schoolProps = new SchoolProps();
            schoolPhase = SchoolPhase.Locked;
            schoolPayReceived = schoolWorking = schoolWaitForExit = showSchoolHours = false;
            schoolWorkTime = nextSchoolBind = 0;
            schoolLastShiftTicks = 0;
        }

        void DisposeSchool() => schoolProps = null;

        void UnlockSchool(bool announce = true)
        {
            if (schoolPhase != SchoolPhase.Locked) return;
            schoolPhase = SchoolPhase.GoToSchool;
            schoolPayReceived = schoolWaitForExit = false;
            if (!announce) return;
            Phone?.JesseMessage("Мистер Уайт, вам же с утра в школу. Ладно, потом наберу.");
            RequestAutosave();
        }

        // Proximity advances the arrival without claiming the frame or any input.
        // F belongs to this task only at the two teaching spots; E never does.
        bool CanTeachHere => cast && !cast.IsJesse && !Paused && !Choosing && !FilmPlaying &&
            !SleepBusy && !WalletOpen && !CabinActive && !Phone.Open && !Phone.Visible &&
            walker && !Health.Dead && Standing;

        void BeginSchoolShift()
        {
            schoolPhase = SchoolPhase.AtDesk;
            schoolWorking = showSchoolHours = false;
            schoolWorkTime = awayTime = 0;
            checkpointRequested = true;
            StoryNotice("Смена началась. Подготовьте конспект в кабинете химии.");
            RequestAutosave();
        }

        internal bool AdvanceSchool(float dt, bool use)
        {
            showSchoolHours = false;
            if (!SchoolAvailable && !SchoolActive) return false;
            if (schoolProps == null || !schoolProps.Ready)
            {
                if (Time.unscaledTime < nextSchoolBind) return false;
                nextSchoolBind = Time.unscaledTime + 2;
                schoolProps = new SchoolProps();
                if (!schoolProps.Ready) return false;
            }
            var feet = player.position;
            if (SchoolAvailable)
            {
                bool entrance = Near(schoolProps.Exterior.position, 2.15f) ||
                    SchoolProps.Contains(schoolProps.FoyerZone, feet) || Near(schoolProps.Entrance.position, 1.6f);
                if (schoolWaitForExit && !entrance && !Near(schoolProps.Exterior.position, 5)) schoolWaitForExit = false;
                if (!cast || CabinActive || Phone.Visible || SleepBusy) return false;
                if (cast.IsJesse || !SchoolOpen(Clock.Now))
                {
                    showSchoolHours = entrance || schoolProps.Inside(feet) ||
                        (feet - schoolProps.Exterior.position).sqrMagnitude < 14 * 14;
                    return false;
                }
                if (!schoolWaitForExit && entrance && CanTeachHere && BeginMissionHistory()) BeginSchoolShift();
                return false;
            }
            // Older versions allowed switching away mid-shift. Let the player
            // return to Walter before resuming the objective or its countdown.
            if (cast.IsJesse) return false;
            bool away = !SchoolGround.OnLot(feet) &&
                (feet - schoolProps.Exterior.position).sqrMagnitude > 70 * 70;
            awayTime = away ? awayTime + dt : 0;
            if (awayTime >= 20)
            {
                FailMission("Вы покинули школу до конца смены.");
                return true;
            }
            if (!CanTeachHere)
            {
                // Never leave hands/input owned by this mission. An interrupted
                // demonstration resumes at the saved "teach" checkpoint.
                schoolWorking = false;
                return false;
            }

            if (schoolPhase == SchoolPhase.AtDesk)
            {
                if (!use || !schoolProps.CanReach(schoolProps.PrepStand, feet)) return false;
                schoolPhase = SchoolPhase.TeachLesson;
                checkpointRequested = true;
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

        // Admission is checked once at the entrance. A player already teaching
        // after the bell (including older saves) never skips to the next day.
        static System.DateTime EndOfClass(System.DateTime start)
        {
            var bell = start.Date.AddHours(15);
            var lesson = start.AddMinutes(45);
            return start.Hour >= 6 && lesson <= bell ? bell : lesson;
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
            if (bloodPhase==BloodPhase.Locked) bloodPhase=BloodPhase.RingPending;
            ClearMissionHistory();
            Phone.JesseMessage("Ну как, мистер Уайт, отмучились?");
            StoryNotice("Смена завершена   +$" + SchoolPay);
            RequestAutosave();
        }

        internal bool DrawSchoolObjective()
        {
            if (!HudVisible || !cast || schoolProps == null || !schoolProps.Ready) return false;
            if (showSchoolHours && SchoolAvailable)
            {
                FieldHint(cast.IsJesse ? "Смена доступна Уолтеру\nс 06:00 до 08:30." :
                    "Приходите к главному входу школы\nс 06:00 до 08:30.");
                return true;
            }
            if (cast.IsJesse || !SchoolActive) return false;
            if (awayTime > 0)
            {
                Objective("Вернитесь в школу. Осталось " + Mathf.CeilToInt(20-awayTime) + " с", "школу", Coral);
                return true;
            }
            if (schoolWorking)
            {
                FieldHint("Уолтер объясняет тему и отвечает на вопросы класса.");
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
