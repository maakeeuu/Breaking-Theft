using System;

namespace ABQ
{
    internal enum SchoolPhase { Locked, GoToSchool, AtDesk, Completed }

    [Serializable]
    internal sealed class SchoolState
    {
        public SchoolPhase phase;
        public bool payReceived;
        public long lastShiftClockTicks;

        internal bool Valid()
        {
            if ((uint)phase > (uint)SchoolPhase.Completed) return false;
            return lastShiftClockTicks >= 0 && lastShiftClockTicks <= DateTime.MaxValue.Ticks;
        }
    }

    public sealed partial class PauseMenu
    {
        internal SchoolState CaptureSchool() => new SchoolState
        {
            phase = schoolPhase,
            payReceived = schoolPayReceived,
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
            schoolWorking = false;
            HandsBusy = false;
            if (schoolPhase == SchoolPhase.Locked && job == Job.Done)
                UnlockSchool();
        }

        internal string SchoolObjectiveOrNull() => schoolPhase switch
        {
            SchoolPhase.GoToSchool => "Школа · войти",
            SchoolPhase.AtDesk => "Школа · кабинет химии",
            _ => null
        };
    }
}
