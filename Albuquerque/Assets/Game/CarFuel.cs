using UnityEngine;

namespace ABQ
{
    // The outlet must still be able to reach this exact filler when the
    // payment commits. The parked vehicle's pivot can be several metres away.
    internal interface IFuelReceiver
    {
        Transform Root {get;}
        Vector3 FuelPort {get;}
        double FuelLitres {get;}
        bool PumpReady {get;}
        FuelTank.Offer PumpQuote();
        bool PumpPurchase(FuelTank.Offer offer,FuelStations.Outlet hose);
    }

    internal sealed partial class Car : IFuelReceiver
    {
        readonly FuelTank tank=new();
        public double FuelLitres=>tank.Litres;
        Transform IFuelReceiver.Root=>Root;
        internal bool OutOfFuel=>tank.Empty;
        internal bool AtPump {get; private set;}
        internal FuelTank.Offer FuelOffer {get; private set;}
        internal float FuelProgress {get; private set;}
        int lastOfferFrame=-1;

        public bool PumpReady=>!Occupied && OwnsActor && !unattended && !Slide.Active && !Airborne && !OnSide && !Cranking &&
            !Running && Mathf.Abs(speed)<.08f;
        public Vector3 FuelPort=>model.Body.TransformPoint(IsJesse?
            new Vector3(-.924f,.79f,-2.03f):new Vector3(-.919f,.89f,-1.85f));

        // The on-foot pump sequence uses the same atomic quote and purchase
        // validation as the vehicle HUD without exposing the tank itself.
        public FuelTank.Offer PumpQuote()=>tank.Quote(walk.menu.Ledger.For(actorCast.IsJesse),true);
        public bool PumpPurchase(FuelTank.Offer offer,FuelStations.Outlet hose)=>!offer.Delivery &&
            hose!=null && hose.Accepts(this) && tank.Purchase(walk.menu.Ledger,actorCast.IsJesse,offer);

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
            bool reachable=World.Stations.CanReach(this);
            AtPump=reachable || FuelStations.NearPump(Position);
            // The roadside truck is the only service available from the seat.
            if(!tank.Empty || reachable)
            {
                FuelProgress=0;
                return;
            }
            var ledger=walk.menu.Ledger;
            bool driver=actorCast.IsJesse;
            var offer=tank.Quote(ledger.For(driver),false);
            FuelOffer=offer;
            lastOfferFrame=Time.frameCount;
            if(!consecutive || offer.Volume<=0 || shown.Volume<=0 || offer.Delivery!=shown.Delivery ||
                offer.Cash!=shown.Cash || offer.Bank!=shown.Bank || offer.Debt!=shown.Debt ||
                !Input.GetKey(KeyCode.Y) || (FuelProgress==0 && !Input.GetKeyDown(KeyCode.Y)))
            {
                FuelProgress=0;
                return;
            }
            if(FuelProgress==0)
            {
                speed=0;
                tyres.ClearMotion();
                Power(false);
            }
            FuelProgress=Mathf.Min(1,FuelProgress+dt/3f);
            if(FuelProgress<1)return;
            FuelProgress=0;
            FuelOffer=default;
            if(!tank.Purchase(ledger,driver,offer))return;
            Tell(offer.Change>=.005 ? $"+{offer.Volume:0.00} л   Аванс ${offer.Change:0.00}" :
                $"+{offer.Volume:0.00} л     ${offer.Total}");
        }
    }
}
