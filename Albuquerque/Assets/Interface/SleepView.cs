using System;
using UnityEngine;

namespace ABQ
{
    public sealed partial class PauseMenu
    {
        const float LieAt=.58f, RiseAt=3.45f, ReturnAt=4.12f;
        int hours=8;
        float elapsedSleep, wakeTime;
        DateTime bedtime, wakeAt;
        bool asleep, alarmWake;
        string wakeSummary;
        internal bool OnSofa { get; private set; }
        internal bool SleepPicking { get; private set; }
        internal bool SleepBusy => SleepPicking || asleep;
        internal bool LyingDown => asleep && elapsedSleep>=LieAt && elapsedSleep<RiseAt;
        internal float SleepProgress => Mathf.SmoothStep(0,1,Mathf.InverseLerp(LieAt+.25f,RiseAt-.3f,elapsedSleep));
        // Preview the same time that the sleep clock is crossing. The actual
        // event ledger still advances only once, behind the second fade.
        internal double SkyMinutes
        {
            get
            {
                double now=Clock.MinutesOfDay;
                if(!LyingDown)return now;
                double fraction=now-Math.Floor(now);
                return (now+((wakeAt-bedtime).TotalMinutes-fraction)*SleepProgress)%1440;
            }
        }
        internal DateTime WakeAt => wakeAt;
        internal (int sms,int missed) Overnight { get; private set; }

        static bool BesideBed(Vector3 p)
        {
            if(Mathf.Abs(p.y-.13f)>.105f)return false;
            float x=Mathf.Abs(p.x-13.65f);
            return x<=.93f && p.z>=3.82f && p.z<=4.54f ||
                   x>=1.09f && x<=1.78f && p.z>=4.82f && p.z<=6.03f;
        }

        // Accessible edge only. The sofa backs onto a wall with a path outside.
        internal bool RestNearby(Vector3 p,bool use)
        {
            if(Phone.Comms.State!=Mobile.Line.Idle || Phone.Open || Phone.Visible ||
                Paused || Choosing || Health.Dead || UsingHatch || HandsBusy)return false;
            bool sofa=cast.IsJesse;
            if(sofa ? Mathf.Abs(p.y)>.1f || Mathf.Abs(p.x)>1.08f || p.z< -3.64f || p.z> -2.91f
                    : !BesideBed(p))return false;
            MovementHint=sofa?"E   Лечь на диван":"E   Лечь спать";
            if(!use)return false;
            OnSofa=sofa;
            SleepPicking=true;
            bedtime=Clock.Now;
            wakeTime=0;
            PlanWake();
            cues.Open();
            return true;
        }

        void PlanWake()
        {
            wakeAt=bedtime.AddHours(hours);
            var due=Phone.Alarm.Due;
            alarmWake=due.HasValue && due.Value>bedtime && due.Value<=wakeAt;
            if(alarmWake)wakeAt=due.Value;
        }

        internal void ChangeHours(int delta)
        {
            if(!SleepPicking)return;
            int next=Mathf.Clamp(hours+delta,1,12);
            if(next==hours)return;
            hours=next;
            PlanWake();
            cues.Tick();
        }

        internal void FinishChoice(bool accept)
        {
            if(!SleepPicking)return;
            SleepPicking=false;
            if(!accept){ cues.Back(); return; }
            Keys.Pocket();
            Cash.Pocket();
            Wheel.FreeHand();
            gun.Show(false);
            asleep=true;
            elapsedSleep=0;
            cues.Accept();
        }

        void AdvanceSleep(float dt)
        {
            if(SleepPicking)
            {
                if(Probe.Active)return;
                if(Hit(KeyCode.Escape) || Hit(KeyCode.Backspace)){ FinishChoice(false); return; }
                if(Hit(KeyCode.Return) || Hit(KeyCode.KeypadEnter)){ FinishChoice(true); return; }
                int delta=Hit(KeyCode.LeftArrow)||Hit(KeyCode.A)?-1:Hit(KeyCode.RightArrow)||Hit(KeyCode.D)?1:
                    Math.Sign(Input.mouseScrollDelta.y);
                if(delta!=0)ChangeHours(delta);
                return;
            }
            bool before=elapsedSleep<RiseAt;
            elapsedSleep+=dt;
            // Commit the skip once under black. The accelerating clock between
            // fades is presentation only, so no intermediate phone can ring.
            if(before && elapsedSleep>=RiseAt)
            {
                double old=Clock.ActiveSeconds;
                Clock.SkipTo(wakeAt);
                Ledger.Advance();
                Overnight=Phone.Comms.SleepThrough();
                int prior=Health.Hp;
                Health.Recover((wakeAt-bedtime).TotalHours,(float)(Clock.ActiveSeconds-old));
                Phone.CheckAlarm();
                wakeSummary=(alarmWake?"Будильник   ":"Подъём   ")+wakeAt.ToString("HH:mm");
                if(Health.Hp>prior)wakeSummary+="     +"+(Health.Hp-prior)+" здоровья";
                if(Overnight.sms>0)wakeSummary+="     SMS  "+Overnight.sms;
                if(Overnight.missed>0)wakeSummary+="     Пропущено  "+Overnight.missed;
                wakeTime=5;
                MovementHint=null;
            }
            if(elapsedSleep>=ReturnAt)asleep=false;
        }

        void DrawWakeNote()
        {
            bool summary=wakeTime>0 && cast.IsJesse==OnSofa && !Phone.Open;
            string note=summary?wakeSummary:Phone.AlarmBanner;
            if(string.IsNullOrEmpty(note))return;
            float w=summary?694:345,x=(sw-w)*.5f;
            Box(x,64,w,53,Black);
            Box(x,64,4,53,Gold);
            Text(x,64,w,53,note,22,Ivory,true,Centre);
        }

        static string NightLabel(DateTime at) =>
            at.ToString("dddd, d MMMM",System.Globalization.CultureInfo.GetCultureInfo("ru-RU")).ToUpperInvariant();

        void DrawSleep()
        {
            if(SleepPicking){ DrawDuration(); return; }
            float t=elapsedSleep;
            float fade=t<LieAt?t/LieAt:t<RiseAt?
                Mathf.Max(1-(t-LieAt)/.49f,1-(RiseAt-t)/.52f):1-(t-RiseAt)/(ReturnAt-RiseAt);
            float dark=Mathf.SmoothStep(0,1,fade);
            Box(0,0,sw,sh,Opacity(Color.black,Mathf.Lerp(LyingDown?.23f:0,1,dark)));
            if(!LyingDown)return;
            float alpha=1-dark;
            var shown=bedtime.AddMinutes(Mathf.RoundToInt((float)(wakeAt-bedtime).TotalMinutes*SleepProgress));
            float y=sh-219;
            Box(62,y,325,151,Opacity(Black,.71f*alpha));
            Text(86,y+6,280,39,NightLabel(shown),19,Opacity(Gold,alpha),true);
            Text(84,y+32,281,108,shown.ToString("HH:mm"),86,Opacity(Ivory,alpha),true);
            Box(62,y+148,325*SleepProgress,3,Opacity(Lime,alpha));
        }

        void DrawDuration()
        {
            float x=66,y=(sh-420)*.5f;
            Box(0,0,sw,sh,new Color(0,0,0,.24f));
            Box(x,y,510,418,new Color(.022f,.04f,.035f,.92f));
            Box(x,y,510,5,Lime);
            Text(x+26,y+16,304,39,OnSofa?"ДЖЕССИ   /   ГОСТИНАЯ":"УОЛТЕР   /   СПАЛЬНЯ",22,Lime,true);
            Text(x+324,y+16,160,39,bedtime.ToString("HH:mm"),25,Ivory,true,Right);
            Text(x+25,y+57,460,62,"СОН",51,Ivory,true);
            Box(x+26,y+126,458,58,Ivory);
            Text(x+41,y+126,240,58,"Продолжительность",23,Ink,true);
            Text(x+294,y+126,174,58,"<     "+hours+" ч     >",28,Ink,true,Centre);
            for(int i=0;i<12;i++)Box(x+26+i*38.5f,y+193,34,4,i<hours?Lime:Rule);
            bool tomorrow=bedtime.Date!=wakeAt.Date;
            Text(x+26,y+213,355,41,(alarmWake?"Будильник":"Подъём")+(tomorrow?" завтра":" сегодня"),23,alarmWake?Gold:Ivory);
            Text(x+345,y+210,139,47,wakeAt.ToString("HH:mm"),33,alarmWake?Gold:Ivory,true,Right);
            Text(x+26,y+259,291,39,"Здоровье после сна",22,Ivory);
            Text(x+311,y+259,173,39,Health.AfterSleep((wakeAt-bedtime).TotalHours)+" / "+Health.Max,26,Lime,true,Right);
            if(alarmWake && wakeAt<bedtime.AddHours(hours))
                Text(x+26,y+303,458,30,"Будильник разбудит раньше",19,Gold);
            else if(Phone.Alarm.Due.HasValue)
                Text(x+26,y+303,458,30,"Будильник на "+Phone.Alarm.Due.Value.ToString("HH:mm"),19,Gold);
            Box(x+26,y+342,458,1,Rule);
            KeyCap(x+26,y+364,70,"A / D");
            Text(x+106,y+360,77,39,"Часы",19,Ivory);
            KeyCap(x+185,y+364,75,"ENTER");
            Text(x+271,y+360,76,39,"Спать",19,Ivory);
            KeyCap(x+348,y+364,52,"ESC");
            Text(x+411,y+360,83,39,"Назад",19,Ivory);
        }
    }
}
