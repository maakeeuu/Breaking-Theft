using System.Collections;
using UnityEngine;

namespace ABQ
{
    public sealed partial class Probe
    {
        IEnumerator WalletOnly()
        {
            var menu=walker.menu;
            var wheel=menu.Wheel;
            var cast=GetComponent<Cast>();
            var cash=walker.Cash;
            var ledger=menu.Ledger;
            var w=ledger.For(false);
            var j=ledger.For(true);
            void SelectWallet()
            {
                wheel.Begin();
                wheel.SwitchTab();
                wheel.Point(Vector2.right*4);
            }
            Check(w.Cash==47 && w.Bank==1842 && j.Cash==386 && j.Bank==93,"wallet opening balances");
            Check(!ledger.Transfer(false,48) && !ledger.Transfer(true,-1) && w.Cash+j.Cash==433,"reject invalid transfer");
            yield return Place(.08f,.2f,-90);
            walker.SetOrbit(-90,28,1.53f);
            yield return Hold(Vector2.zero,.35f);
            SelectWallet();
            yield return new WaitForSecondsRealtime(.42f);
            Check(wheel.Selected==Gear.Wallet && wheel.Icon(Gear.Wallet),"wallet in ITEMS");
            yield return Shot("WalletItems");
            wheel.End(true);
            menu.Amount(12);
            menu.ChangeAction();
            yield return Shot("WalletTransfer");
            menu.ConfirmWallet();
            yield return null;
            Check(w.Cash==35 && j.Cash==398 && !menu.Choosing && Time.timeScale==1,"transfer exactly once");
            SelectWallet();
            wheel.End(true);
            menu.Amount(20);
            menu.ConfirmWallet();
            yield return Hold(Vector2.zero,.4f);
            Check(cash.InHand && w.Cash==35 && !walker.Weapon.Drawn,"cash remains owned in hand");
            yield return Shot("CashHand");
            Check(cash.CanPlace && cash.Interact(),"table spot reachable");
            yield return Hold(Vector2.zero,1);
            Check(w.Cash==15 && cash.LooseCount==1 && !cash.InHand,"table release");
            // The heroes no longer occupy the same live coordinate after a
            // switch. Stage the second actor beside the unchanged physical
            // bundle for this cross-owner pickup fixture.
            Vector3 cashSpot=transform.position;float cashFacing=transform.eulerAngles.y;
            Check(cast.SwitchTo(true),"wallet hero switch uses session location");
            yield return Place(cashSpot.x,cashSpot.z,cashFacing,cashSpot.y-.015f);
            walker.SetOrbit(-154,42,1.67f);
            yield return Hold(Vector2.zero,.32f);
            yield return Shot("CashTable");
            Check(cash.ShowMarker && cash.CanTake && cash.Interact(),"second hero reaches cash");
            yield return Hold(Vector2.zero,1);
            Check(j.Cash==418 && cash.LooseCount==0 && !cash.Interact(),"single pickup by Jesse");

            yield return Place(1.09f,-2.36f,-28);
            SelectWallet();
            wheel.End(true);
            menu.Amount(100);
            menu.ConfirmWallet();
            yield return Hold(Vector2.zero,.32f);
            Check(cash.InHand && cash.Drop(),"drop at feet");
            yield return Hold(Vector2.zero,.75f);
            Check(j.Cash==318 && cash.LooseCount==1 && cash.CanTake,"dropped bundle reachable");
            if(cash.CanTake)cash.Interact();
            yield return Hold(Vector2.zero,1);
            Check(w.Cash+j.Cash==433 && cash.LooseCount==0,"no creation or loss of cash");
            SelectWallet();
            wheel.End(true);
            wheel.Cancel();
            yield return null;
            Check(!menu.WalletOpen && Time.timeScale==1 && j.Cash==418,"cancel preserves money");
            cast.SwitchTo(false);
            menu.Clock.Advance(3*7200);
            yield return null;
            Check(w.Bank==2310 && j.Bank==93,"family, treatment and payroll");
            menu.Clock.Advance(19*7200);
            yield return null;
            int count=w.History.Count;
            ledger.Advance();
            Check(w.Bank==1814 && j.Bank==93 && count==w.History.Count,$"mortgage posted once bank={w.Bank}");
            SelectWallet();
            yield return new WaitForSecondsRealtime(.4f);
            wheel.End(true);
            yield return Shot("WalletHistory");
            wheel.Cancel();
            Debug.Log($"ABQ WALLET complete. Passed = {!failed}");
            Application.Quit(failed?1:0);
        }
    }
}
