using UnityEngine;

namespace ABQ
{
    internal sealed partial class Car
    {
        readonly FuelTank tank=new();
        internal double FuelLitres=>tank.Litres;
        internal bool OutOfFuel=>tank.Empty;
        internal bool AtPump {get; private set;}
        internal FuelTank.Offer FuelOffer {get; private set;}
        internal float FuelProgress {get; private set;}
        int lastOfferFrame=-1;

        void ConsumeFuel(float elapsed)
        {
            if(!Running || elapsed<=0)return;
            double before=tank.Litres;
            tank.Burn(elapsed,speed,MaximumSpeed);
            if(tank.Empty)
            {
                Power(false);
                Tell("Бак пуст. Остановитесь");
            }
            else if(before>5 && tank.Litres<=5)Tell("Осталось 5 л бензина");
        }

        // A single, explicitly quoted sale. A pause, release, loss of eligibility
        // or revised payment split invalidates the hold before any money moves.
        void FuelService(float dt, bool controlsBusy)
        {
            // The handset owns its own input edges. Keep this check here so
            // the seat-control path remains independent from phone navigation.
            controlsBusy |= walk.menu.Phone.Open || walk.menu.Phone.Visible;
            AtPump=false;
            bool consecutive=Time.frameCount==lastOfferFrame+1;
            var shown=FuelOffer;
            FuelOffer=default;
            if(controlsBusy || Airborne || Mathf.Abs(speed)>.08f || Cranking || Probe.Active)
            {
                FuelProgress=0;
                return;
            }
            AtPump=FuelStations.NearPump(Position);
            if(!AtPump && !tank.Empty)
            {
                FuelProgress=0;
                return;
            }
            var ledger=walk.menu.Ledger;
            bool driver=actorCast.IsJesse;
            var offer=tank.Quote(ledger.For(driver),AtPump);
            FuelOffer=offer;
            lastOfferFrame=Time.frameCount;
            if(!consecutive || offer.Volume<=0 || shown.Volume<=0 || offer.Delivery!=shown.Delivery ||
                offer.Cash!=shown.Cash || offer.Bank!=shown.Bank || offer.Debt!=shown.Debt ||
                !Input.GetKey(KeyCode.T) || (FuelProgress==0 && !Input.GetKeyDown(KeyCode.T)))
            {
                FuelProgress=0;
                return;
            }
            if(FuelProgress==0)
            {
                speed=slip=turnRate=0;
                Power(false);
            }
            FuelProgress=Mathf.Min(1,FuelProgress+dt/(offer.Delivery?3f:1.6f+(float)offer.Volume*.05f));
            if(FuelProgress<1)return;
            FuelProgress=0;
            FuelOffer=default;
            if(!tank.Purchase(ledger,driver,offer))return;
            Tell(offer.Change>=.005 ? $"+{offer.Volume:0.00} л   Аванс ${offer.Change:0.00}" :
                $"+{offer.Volume:0.00} л     ${offer.Total}");
        }
    }
}
