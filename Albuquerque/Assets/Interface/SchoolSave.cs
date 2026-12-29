using System;

namespace ABQ
{
    // Numeric values 0..3 are already in shipped saves. Append new phases only.
    internal enum SchoolPhase { Locked=0, GoToSchool=1, AtDesk=2, Completed=3, TeachLesson=4 }

    [Serializable]
    internal sealed class SchoolState
    {
        public SchoolPhase phase;
        public bool payReceived;
        public bool guideConsidered; // Old saves may still own the automatic route to school.
        public bool waitForExit;
        public long lastShiftClockTicks;

        internal bool Valid()
        {
            if ((uint)phase > (uint)SchoolPhase.TeachLesson) return false;
            return lastShiftClockTicks >= 0 && lastShiftClockTicks <= DateTime.MaxValue.Ticks;
        }
    }

    public sealed partial class PauseMenu
    {
        internal SchoolState CaptureSchool() => new SchoolState
        {
            phase = schoolPhase,
            payReceived = schoolPayReceived,
            waitForExit = schoolWaitForExit,
            lastShiftClockTicks = schoolLastShiftTicks
        };

        internal void RestoreSchool(SchoolState data)
        {
            // Saves written before the school update have no field. They remain
            // valid and start with the mission locked until the first chapter ends.
            data ??= new SchoolState();
            schoolPhase = data.phase;
            schoolPayReceived = data.payReceived;
            schoolLastShiftTicks = data.lastShiftClockTicks;
            schoolWaitForExit = data.phase == SchoolPhase.GoToSchool && data.waitForExit;
            schoolWorking = showSchoolHours = false;
            schoolWorkTime = 0;
            if (schoolPhase == SchoolPhase.Locked && job == Job.Done)
                UnlockSchool(false);
            // Migrate only the automatic school GPS from older saves. Keep a
            // waypoint chosen by the player, even if it is close to the school.
            if (SchoolAvailable && data.guideConsidered && jobRoute.HasValue && !manualRoute &&
                schoolProps != null && schoolProps.Ready)
            {
                var pin = schoolProps.Exterior.position;
                if ((jobRoute.Value - new UnityEngine.Vector2(pin.x, pin.z)).sqrMagnitude < .01f)
                    RouteTo(null);
            }
        }

        internal string SchoolObjectiveOrNull() => schoolPhase switch
        {
            SchoolPhase.GoToSchool => "Свободная игра",
            SchoolPhase.Completed => "Глава 02 пройдена",
            SchoolPhase.AtDesk => "Школа · кабинет химии",
            SchoolPhase.TeachLesson => "Школа · провести урок",
            _ => null
        };
    }
}
