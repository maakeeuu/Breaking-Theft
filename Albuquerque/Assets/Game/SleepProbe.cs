using System.Collections;
using UnityEngine;

namespace ABQ
{
    public sealed partial class Probe
    {
        IEnumerator SleepOnly()
        {
            var menu=walker.menu;
            var cast=GetComponent<Cast>();
            var phone=menu.Phone;
            var clock=menu.Clock;
            var health=walker.Health;
            var bank=menu.Ledger.For(false);
            var mattress=new Vector3(13.45f,.14f,4.14f);
            var sofa=new Vector3(0,.01f,-3.24f);
            IEnumerator Use()
            {
                UseHatch=true;
                yield return null;
                UseHatch=false;
                yield return null;
            }
            void Enter()=>phone.Navigate(0,0);
            void OpenAlarm()
            {
                Enter();
                phone.Navigate(0,-1);
                if(cast.IsJesse)phone.Navigate(1,0);
                Enter();
            }
            IEnumerator Nap(string view)
            {
                var place=transform.position;
                var before=clock.Now;
                var target=menu.WakeAt;
                menu.FinishChoice(true);
                yield return new WaitForSecondsRealtime(1.63f);
                Check(menu.LyingDown && clock.Now==before,"no early events "+view);
                yield return Shot(view);
                yield return new WaitForSecondsRealtime(2.64f);
                Check(!menu.SleepBusy && clock.Now==target && Vector3.Distance(place,transform.position)<.06f,
                    $"wake {view} at {clock.Now:HH:mm}, expected {target:HH:mm}");
            }

            var curve=new GameClock();
            var dusk=curve.Now.Date.AddHours(22);
            curve.SkipTo(dusk);
            curve.Advance(1440);
            Check(curve.Now==dusk.AddHours(8),"clock across both rate transitions");
            Check(!menu.RestNearby(sofa,false) && !menu.RestNearby(transform.position,false),"no Walter sofa or distant prompt");
            yield return Place(mattress.x,mattress.z,0,.13f);
            walker.SetOrbit(0,20,1.48f);
            phone.Toggle();
            yield return Hold(Vector2.zero,.8f);
            OpenAlarm();
            for(int i=0;i<6;i++)phone.Navigate(0,1);
            phone.Navigate(1,0);
            for(int i=0;i<3;i++)phone.Navigate(0,-1);
            yield return Hold(Vector2.zero,.35f);
            Check(phone.Alarm.Editing && phone.Page==7 && DisplayMatches("VelaLCD") && !menu.RestNearby(transform.position,false),"Vela alarm and phone priority");
            yield return Shot("VelaAlarm");
            Enter();
            var due=clock.Now.Date.AddDays(1).AddMinutes(75);
            Check(phone.Alarm.Due==due,"one-shot 01:15 tomorrow");
            Enter();phone.Navigate(0,-1);phone.Back();
            Check(phone.Alarm.Due==due && !phone.Alarm.Editing,"discard unsaved edit");
            phone.Toggle();
            yield return Hold(Vector2.zero,.66f);
            health.Land(9.8f);
            yield return Use();
            var before=clock.Now;
            Check(menu.SleepPicking && !menu.OnSofa,"bed reached by E");
            menu.ChangeHours(-20);
            Check(menu.WakeAt==before.AddHours(1),"one hour minimum");
            menu.FinishChoice(false);
            Check(!menu.SleepBusy && clock.Now==before && health.Hp==52,"cancel without effects");
            yield return Use();
            menu.ChangeHours(20);
            Check(menu.WakeAt==due,"earlier alarm limits duration");
            yield return Shot("SleepChoice");
            yield return Nap("SleepBed");
            Check(!phone.Alarm.Due.HasValue && health.Hp==100 && bank.Bank==1818,"alarm consumed, health restored and bill charged once");
            var log=phone.Comms.Book;
            Check(menu.Overnight==(2,2) && log.Missed==2 && log.Unread[1] && log.Unread[2] &&
                log.Calls[0].Time==due && log.Threads[1][^1].Time==before.Date.AddHours(17).AddMinutes(7)
                && phone.Comms.State==Mobile.Line.Idle,"SMS and calls including wake minute delivered silently");
            yield return Shot("SleepWake");
            cast.SwitchTo(true);
            yield return Place(sofa.x,sofa.z,180);
            walker.SetOrbit(180,18,1.8f);
            Check(!menu.RestNearby(mattress,false) && !phone.Alarm.Due.HasValue,"separate beds and alarms");
            phone.Toggle();
            yield return Hold(Vector2.zero,.7f);
            OpenAlarm();
            yield return Hold(Vector2.zero,.35f);
            Check(phone.Alarm.Editing && phone.Page==11 && DisplayMatches("StarLCD"),"Star alarm");
            yield return Shot("StarAlarm");
            Enter();Enter();
            phone.DisableAlarm();
            Check(!phone.Alarm.Due.HasValue && !phone.Alarm.Editing,"disable alarm");
            phone.Toggle();
            yield return Hold(Vector2.zero,.6f);
            health.Land(9.8f);
            yield return Use();
            Check(menu.SleepPicking && menu.OnSofa && menu.WakeAt==clock.Now.AddHours(12),"sofa and twelve hour maximum");
            menu.ChangeHours(-10);
            yield return Nap("SleepSofa");
            Check(health.Hp==95 && menu.Overnight==(0,0) && bank.Bank==1818,"two hours recover 28 HP without repeating events");
            Debug.Log($"ABQ SLEEP complete. Passed = {!failed}");
            Application.Quit(failed?1:0);
        }
    }
}
