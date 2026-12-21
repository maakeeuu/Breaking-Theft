using System;

namespace ABQ
{
    // One session timeline shared by the two actors, independent of the selected phone.
    internal sealed class GameClock
    {
        static readonly DateTime FirstDawn = new DateTime(2009, 6, 9, 6, 0, 0);
        const double Day = 96 * 60, Night = 24 * 60, Cycle = Day + Night;
        const double DayRate = 1.0 / 6, NightRate = 1.0 / 3; // Game minutes per real second.
        const int StartMinute = 11 * 60 + 4; // 17:04, measured from dawn.
        internal double ActiveSeconds { get; private set; }
        public DateTime Now { get; private set; } = FirstDawn.AddMinutes(StartMinute);

        public void Advance(double activeSeconds)
        {
            if (activeSeconds <= 0) return;
            ActiveSeconds += activeSeconds;
            double seconds = StartMinute / DayRate + ActiveSeconds;
            double offset = seconds % Cycle;
            double minute = offset < Day
                ? Minutes(offset, Day, DayRate)
                : 16 * 60 + Minutes(offset - Day, Night, NightRate);
            Now = FirstDawn.AddMinutes(Math.Floor(seconds / Cycle) * 1440 + Math.Floor(minute));
        }

        // Ease the rate on both sides of 06:00 and 22:00. The correction vanishes
        // at the boundary and one real minute away, preserving both exact durations.
        static double Minutes(double t, double span, double rate)
        {
            double edge = t <= span / 2 ? t : t - span;
            double weight = Math.Max(0, 1 - Math.Abs(edge) / 60);
            double transition = ((DayRate + NightRate) / 2 - rate) * edge;
            return t * rate + transition * weight * weight * weight;
        }
    }
}
