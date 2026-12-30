using System;

namespace ABQ
{
    // One session timeline shared by the two actors, independent of the selected phone.
    internal sealed partial class GameClock
    {
        static readonly DateTime FirstDawn = new DateTime(2009, 6, 9, 6, 0, 0);
        const double Day = 96 * 60, Night = 24 * 60, Cycle = Day + Night;
        const double DayRate = 1.0 / 6, NightRate = 1.0 / 3; // Game minutes per real second.
        const int StartMinute = 11 * 60 + 4; // 17:04, measured from dawn.
        double timelineMinutes = StartMinute;
        internal double ActiveSeconds { get; private set; }
        public DateTime Now { get; private set; } = FirstDawn.AddMinutes(StartMinute);

        public void Advance(double activeSeconds)
        {
            if (activeSeconds <= 0) return;
            ActiveSeconds += activeSeconds;
            double next = Timeline(ActiveSeconds);
            double whole = Math.Floor(next);
            if (whole != Math.Floor(timelineMinutes))
                Now = FirstDawn.AddMinutes(whole);
            timelineMinutes = next;
        }

        // Invert the same smoothed day/night curve, including both rate transitions.
        // Return the first instant of the requested minute so the next tick is stable.
        internal void SkipTo(DateTime when)
        {
            if (when <= Now) return;
            double lo = ActiveSeconds;
            double hi = lo + ((when - Now).TotalDays + 1) * Cycle;
            for (int i = 0; i < 42; ++i)
            {
                double mid = (lo + hi) * .5;
                if (AtSeconds(mid) < when) lo = mid;
                else hi = mid;
            }
            Advance(hi - ActiveSeconds);
        }

        // Keep sub-minute precision for the sky, but dispatch phone events at
        // whole minutes. Both follow the same dawn/dusk easing and the same skips.
        internal double MinutesOfDay => (timelineMinutes+360) % 1440;
        internal DateTime AtSeconds(double activeSeconds) =>
            FirstDawn.AddMinutes(Math.Floor(Timeline(activeSeconds)));

        static double Timeline(double activeSeconds)
        {
            double seconds = StartMinute / DayRate + activeSeconds;
            double offset = seconds % Cycle;
            double minute = offset < Day
                ? Minutes(offset, Day, DayRate)
                : 16 * 60 + Minutes(offset - Day, Night, NightRate);
            return Math.Floor(seconds / Cycle) * 1440 + minute;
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
