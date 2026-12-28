using System;

namespace ABQ
{
    // One-shot alarm. An unfinished edit never changes the scheduled wake-up.
    internal sealed partial class PhoneAlarm
    {
        internal DateTime? Due { get; private set; }
        internal bool Editing { get; private set; }
        internal int Hour { get; private set; }
        internal int Minute { get; private set; }
        internal bool MinutesSelected { get; private set; }
        internal int Version { get; private set; }
        int savedHour=7, savedMinute;

        internal DateTime Next(DateTime now)
        {
            var next=now.Date.AddHours(Hour).AddMinutes(Minute);
            return next<=now?next.AddDays(1):next;
        }

        internal void Open()
        {
            Hour=savedHour;
            Minute=savedMinute;
            MinutesSelected=false;
            Editing=true;
            Version++;
        }

        internal void Change(int x,int y)
        {
            if(x!=0)MinutesSelected=!MinutesSelected;
            if(MinutesSelected)Minute=(Minute-5*y+60)%60;
            else Hour=(Hour-y+24)%24;
            Version++;
        }

        internal void Save(DateTime now)
        {
            savedHour=Hour;
            savedMinute=Minute;
            Due=Next(now);
            Close();
        }

        internal void Close() => Editing=false;

        internal void Disable()
        {
            Due=null;
            Close();
        }

        internal bool Trigger(DateTime now)
        {
            if(!Due.HasValue || Due.Value>now)return false;
            Due=null;
            Version++;
            return true;
        }
    }
}
