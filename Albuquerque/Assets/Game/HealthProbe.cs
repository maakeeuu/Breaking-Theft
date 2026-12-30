using System.Collections;
using UnityEngine;

namespace ABQ
{
    public sealed partial class Probe
    {
        IEnumerator HealthOnly()
        {
            var h=walker.Health;
            var menu=walker.menu;
            var wheel=menu.Wheel;
            var cast=GetComponent<Cast>();
            var w=menu.Ledger.For(false);
            var j=menu.Ledger.For(true);
            var home=transform.position;
            void SelectTreatment(bool pills)
            {
                wheel.Begin();
                wheel.SwitchTab();
                wheel.Point(new Vector2(pills?-3:3,-3));
            }
            Check(h.Hp==100 && !h.Treat(false) && !h.Treat(true) && h.Count(true)==3 && h.Count(false)==2,"full health preserves supplies");
            // Clear frontage, away from the newly parked Mesa's solid roof.
            // Preserve a real injurious ground landing rather than staging
            // on a vehicle collider that is not a valid walking checkpoint.
            yield return Place(4.09f,-16.3f,0,4.65f);
            walker.SetOrbit(0,12,1.65f);
            yield return Hold(Vector2.zero,.88f);
            Check(h.Hp>0 && h.Injury>0,$"ground impact and limp hp={h.Hp}");
            yield return Shot("HealthHit");
            // The physical landing can deliver more than one injury. Wait for
            // the actual stand-up and sample HP only after control is restored.
            for(float t=0;t<15 && walker.Fall.Active && !h.Dead;t+=Step)yield return null;
            int afterFall=h.Hp;
            Check(!walker.Fall.Active && !h.Dead && cast.SwitchTo(true),"recover from fall before switching");
            if(failed){Application.Quit(1);yield break;}
            yield return null;
            Check(h.Hp==115 && h.Injury==0,"separate health");
            h.Land(9.8f);
            yield return Hold(Vector2.zero,.48f);
            yield return Shot("HealthJesse");
            h.Advance(6,true);
            Check(h.Hp==67,"no immediate regeneration");
            h.Land(10.5f);
            h.Advance(8,true);
            Check(h.Hp==8,"rest restores only after seven seconds");
            h.Advance(20,true);
            Check(Mathf.Approximately(h.Fraction,.5f),"rest stops at half");
            cast.SwitchTo(false);
            yield return null;
            Check(h.Hp==afterFall,"injury stays with character");
            SelectTreatment(true);
            yield return new WaitForSecondsRealtime(.42f);
            Check(wheel.Selected==Gear.Pills && wheel.Icon(Gear.Pills) && wheel.Icon(Gear.Kit),"ITEMS treatment slots");
            yield return Shot("HealthItems");
            wheel.End(true);
            yield return null;
            Check(h.Hp==afterFall+15 && h.Injury==0 && h.Relief>29 && !h.Treat(true) && h.Count(true)==2,"pain relief once");
            SelectTreatment(false);
            wheel.End(true);
            yield return Hold(Vector2.zero,.3f);
            Check(h.Hp==Mathf.Min(100,afterFall+70) && h.Count(false)==1 && Time.timeScale==1,"kit and resume");
            yield return Place(6.41f,-15.58f,0);
            walker.SetOrbit(0,50,1.55f);
            yield return Hold(Vector2.zero,.25f);
            yield return Shot("HealthGround");
            yield return Place(11.9f,12.475f,0);
            yield return Hold(Vector2.zero,.5f);
            int beforeDive=h.Hp;
            Check(walker.Pool.Wet && !walker.Pool.Submerged && h.Air==1 && h.Hp==Mathf.Min(100,afterFall+70),"pool entry safe");
            walker.Pool.TestDive=true;
            yield return Hold(Vector2.zero,.85f);
            Check(walker.Pool.Submerged && h.Air<1 && h.Hp==beforeDive,"held dive consumes air");
            walker.Pool.TestDive=false;
            yield return Hold(Vector2.zero,.85f);
            Check(!walker.Pool.Submerged && h.Air==1 && h.Hp==beforeDive,"resurface and breathe");
            walker.Pool.TestDive=true;
            yield return Hold(Vector2.zero,.85f);
            for(int n=0;n<55 && !h.Dead;n++)h.Advance(.25f,false);
            Check(h.Air==0 && h.Hp<beforeDive && !h.Dead,"out of air");
            yield return Shot("AirLow");
            for(int n=0;n<40 && !h.Dead;n++)h.Advance(.25f,false);
            yield return new WaitForSecondsRealtime(1.35f);
            Check(h.Dead && h.Drowned && Time.timeScale<.2f && h.Fee==5 && w.Cash==42 && j.Cash==386,"drowning and one cash penalty");
            yield return Shot("Death");
            yield return new WaitForSecondsRealtime(3.2f);
            Check(!walker.Pool.Wet && h.Hp==100 && h.Air==1 && h.Relief==0 && Time.timeScale==1 &&
                w.Cash==42 && w.Bank==1842 && h.Count(false)==1 && Vector3.Distance(transform.position,home)<.16f,"respawn at home with inventory intact");
            yield return Shot("HealthRespawn");
            Debug.Log($"ABQ HEALTH complete. Passed = {!failed}");
            Application.Quit(failed?1:0);
        }
    }
}
