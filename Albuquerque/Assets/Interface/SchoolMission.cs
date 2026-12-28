using System;
using UnityEngine;

namespace ABQ
{
    public sealed partial class PauseMenu
    {
        const int SchoolPay = 180;
        const float SchoolEntranceRadius = 4.8f;
        const float SchoolDeskRadius = 2.15f;
        SchoolProps schoolProps;
        SchoolPhase schoolPhase = SchoolPhase.Locked;
        bool schoolPayReceived;
        bool schoolWorking;
        float schoolWorkTime;
        long schoolLastShiftTicks;

        internal bool SchoolWorking => schoolWorking;
        internal bool SchoolActive => schoolPhase is SchoolPhase.GoToSchool or SchoolPhase.AtDesk;

        void StartSchool()
        {
            schoolProps = new SchoolProps();
            schoolPhase = SchoolPhase.Locked;
            schoolPayReceived = false;
            schoolWorking = false;
            schoolWorkTime = 0;
            schoolLastShiftTicks = 0;
        }

        void DisposeSchool()
        {
            schoolProps?.Dispose();
            schoolProps = null;
        }

        void UnlockSchool()
        {
            if (schoolPhase != SchoolPhase.Locked || schoolProps == null || !schoolProps.Ready) return;
            schoolPhase = SchoolPhase.GoToSchool;
            schoolPayReceived = false;
            Phone?.JesseMessage("Завтра школа. Первый урок в 7:45.");
            StoryNotice("ШКОЛА · короткая смена");
            RequestAutosave();
        }

        bool SchoolCanUse(bool action)
        {
            if (cast == null || cast.IsJesse || !SchoolActive || schoolProps == null || !schoolProps.Ready ||
                Paused || Choosing || FilmPlaying || SleepBusy || WalletOpen || car.Occupied || CabinActive ||
                Rv?.Driving == true || !Standing) return false;
            if (schoolWorking) return true;
            if (!action) return false;
            if (schoolPhase == SchoolPhase.GoToSchool && Near(schoolProps.Entrance.position, SchoolEntranceRadius))
            {
                schoolPhase = SchoolPhase.AtDesk;
                StoryNotice("Кабинет химии · подойдите к учительскому столу");
                RequestAutosave();
                return true;
            }
            if (schoolPhase == SchoolPhase.AtDesk && Near(schoolProps.Desk.position, SchoolDeskRadius))
            {
                schoolWorking = true;
                schoolWorkTime = 1.15f;
                HandsBusy = true;
                return true;
            }
            return true;
        }

        internal bool AdvanceSchool(float dt, bool action)
        {
            if (schoolPhase == SchoolPhase.Locked || schoolPhase == SchoolPhase.Completed) return false;
            if (schoolWorking)
            {
                schoolWorkTime -= Mathf.Max(0, dt);
                if (schoolWorkTime <= 0) FinishSchoolShift();
                return true;
            }
            if (!SchoolCanUse(action)) return false;
            return action;
        }

        void FinishSchoolShift()
        {
            schoolWorking = false;
            HandsBusy = false;
            var date = Clock.Now.Date.AddHours(15);
            if (Clock.Now >= date) date = date.AddDays(1);
            Clock.SkipTo(date);
            if (!schoolPayReceived)
            {
                if (!Ledger.AddCash(false, SchoolPay, "Школьная смена"))
                {
                    schoolWorking = true;
                    schoolWorkTime = .5f;
                    HandsBusy = true;
                    StoryNotice("В бумажнике нет места для выплаты");
                    return;
                }
                schoolPayReceived = true;
            }
            schoolLastShiftTicks = Clock.Now.Ticks;
            schoolPhase = SchoolPhase.Completed;
            Phone.JesseMessage("Уроки закончены. Можно ехать домой.");
            StoryNotice("УРОКИ ЗАКОНЧЕНЫ   +$" + SchoolPay);
            RequestAutosave();
        }

        internal bool DrawSchoolObjective()
        {
            if (!HudVisible || cast == null || cast.IsJesse || schoolProps == null || !schoolProps.Ready) return false;
            if (schoolPhase == SchoolPhase.Locked || schoolPhase == SchoolPhase.Completed) return false;
            if (schoolWorking)
            {
                FieldHint("Уолтер раскладывает портфель и журнал.");
                return true;
            }
            if (schoolPhase == SchoolPhase.GoToSchool)
            {
                if (!car.Occupied && Near(schoolProps.Entrance.position, SchoolEntranceRadius))
                    FieldHint("Чтобы войти в школу,", "E");
                else
                    Objective("Прибудьте в школу.", "школу", Sage);
                return true;
            }
            if (!car.Occupied && Near(schoolProps.Desk.position, SchoolDeskRadius))
                FieldHint("Чтобы начать рабочий день,", "E");
            else
                Objective("Подойдите к учительскому столу.", "столу", Sage);
            return true;
        }
    }
}
