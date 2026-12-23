using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace ABQ
{
    public sealed partial class Probe
    {
        IEnumerator SkyOnly()
        {
            var menu=walker.menu;
            var clock=menu.Clock;
            var start=clock.Now.Date;
            var tomorrow=start.AddDays(1);
            var timeline=new GameClock();
            timeline.SkipTo(tomorrow.AddHours(6));
            timeline.Advance(96*60);
            Check(timeline.Now==tomorrow.AddHours(22),"96 minutes of daylight");
            timeline.Advance(24*60);
            Check(timeline.Now==tomorrow.AddDays(1).AddHours(6),"24 minutes of night");
            var moment=timeline.Now;
            double first=timeline.MinutesOfDay;
            timeline.Advance(.05);
            Check(timeline.Now==moment && timeline.MinutesOfDay>first,"continuous sky within one displayed minute");
            var stack=HDCamera.GetOrCreate(walker.view).volumeStack;
            Check(stack.GetComponent<SandiaSky>()!=null &&
                stack.GetComponent<VisualEnvironment>().skyType.value==SandiaSky.Id,
                "sky registered in HDRP player");
            IEnumerator Capture(string label,float yaw,float pitch)
            {
                walker.SetOrbit(yaw,pitch,2.38f);
                yield return Hold(Vector2.zero,.48f);
                Debug.Log($"ABQ LIGHT {label} {clock.Now:HH:mm} key={walker.sun.intensity:F1} dir={-walker.sun.transform.forward}");
                yield return Shot(label);
            }

            yield return Place(5.65f,-15.10f,0);
            yield return Hold(Vector2.zero,.45f);
            yield return Capture("DayHouse",-7,-3);
            Check(walker.sun.intensity>750 && Vector3.Dot(-walker.sun.transform.forward,walker.Sky.Sun)>.999f,"day shadows match sun");
            menu.SetPaused(true);
            var frozen=walker.Sky.Sun;
            yield return new WaitForSecondsRealtime(.18f);
            Check(walker.Sky.Sun==frozen,"pause freezes sun");
            menu.SetPaused(false);
            clock.SkipTo(start.AddHours(21).AddMinutes(19));
            yield return Capture("WestSky",-109,-9);
            clock.SkipTo(start.AddHours(21).AddMinutes(59));
            yield return Capture("Twilight",-92,-7);
            Check(walker.sun.intensity<8,"sun fades at horizon");

            yield return Place(13.45f,4.14f,0,.13f);
            UseHatch=true;
            yield return null;
            UseHatch=false;
            yield return null;
            Check(menu.SleepPicking,"bed available at twilight");
            menu.ChangeHours(-5);
            menu.FinishChoice(true);
            yield return new WaitForSecondsRealtime(2.36f);
            Check(menu.LyingDown && walker.Sky.Moon.y>.12f && clock.Now.Day==start.Day,"sleep previews night before committing clock");
            yield return Shot("SkySleep");
            yield return new WaitForSecondsRealtime(2.02f);
            Check(!menu.SleepBusy && clock.Now.Date==tomorrow && walker.Sky.Moon.y>.4f,"wake after midnight");
            yield return Capture("NightRoom",0,15);
            yield return Place(5.65f,-15.10f,0);
            clock.SkipTo(tomorrow.AddHours(2));
            // Hide temporary wake notifications for a clean comparison of the
            // dark foreground with the lunar disc and the window lights.
            yield return Hold(Vector2.zero,3.8f);
            yield return Capture("MoonHouse",-6,-18);
            Check(walker.sun.intensity>0 && walker.sun.intensity<16 &&
                Vector3.Dot(walker.Sky.Moon,-walker.sun.transform.forward)>.999f,"moon drives night shadows");
            yield return Capture("NightWalk",-7,-3);
            yield return Place(15.96f,12.475f,-90);
            yield return Capture("NightPool",-98,6);
            yield return Place(5.65f,-15.10f,0);
            clock.SkipTo(tomorrow.AddHours(5).AddMinutes(44));
            yield return Capture("FirstLight",102,-8);
            clock.SkipTo(tomorrow.AddHours(6).AddMinutes(43));
            yield return Capture("Sunrise",104,-8);
            clock.SkipTo(tomorrow.AddHours(14));
            yield return Capture("HighSun",-7,-3);
            Check(walker.Sky.Sun.y>.85f && walker.sun.intensity>1300,"midday light recovered");
            Debug.Log($"ABQ SKY complete. Passed = {!failed}");
            Application.Quit(failed?1:0);
        }
    }
}
