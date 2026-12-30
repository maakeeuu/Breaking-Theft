using System;

namespace ABQ
{
    // One instance per vehicle. Keep fractions in double precision even at high frame rates.
    internal sealed class FuelTank
    {
        internal const double Capacity=50;
        internal const double Price=.65;
        const double EmergencyLitres=5, DeliveryFee=5;
        internal double Litres { get; private set; }=Capacity;
        internal void RestoreLitres(double litres)=>Litres=System.Math.Clamp(litres,0,Capacity);
        internal bool Empty=>Litres<=0;

        internal void Burn(double seconds,double speed,double maximum)
        {
            if(seconds<=0 || Empty)return;
            double fraction=Math.Min(1,Math.Abs(speed)/maximum);
            Litres=Math.Max(0,Litres-seconds*(6+14*fraction)/1800);
            if(Litres<1e-8)Litres=0;
        }

        // The ledger uses whole dollars. Each driver keeps the change as prepaid
        // fuel credit, including when a later visit only needs a few millilitres.
        internal readonly struct Offer
        {
            internal readonly bool Delivery;
            internal readonly double Volume,Change;
            internal readonly int Cash,Bank,Debt;
            internal int Total=>Cash+Bank+Debt;

            internal Offer(double volume,bool delivery,Finances.Account account)
            {
                Volume=volume;
                Delivery=delivery;
                double gross=volume*Price+(delivery?DeliveryFee:0);
                double due=gross-account.FuelCredit;
                int dollars=Math.Max(0,(int)Math.Ceiling(due-1e-9));
                // Preserve any unused prepaid amount when a later fill is
                // cheaper than the carried credit.
                Change=Math.Max(0,account.FuelCredit+dollars-gross);
                Cash=Math.Min(account.Cash,dollars);
                Bank=Math.Min(account.Bank,dollars-Cash);
                Debt=dollars-Cash-Bank;
            }
        }

        internal Offer Quote(Finances.Account account,bool pump)
        {
            if(!pump)return Empty?new Offer(EmergencyLitres,true,account):default;
            double budget=(double)account.Cash+account.Bank+account.FuelCredit;
            double volume=Math.Min(Capacity-Litres,budget/Price);
            // Only a completely stranded driver may borrow, and only for five litres.
            if(Empty && account.Cash==0 && account.Bank==0)volume=EmergencyLitres;
            return volume>=.01?new Offer(volume,false,account):default;
        }

        internal bool Purchase(Finances ledger,bool jesse,Offer offer)
        {
            var current=Quote(ledger.For(jesse),!offer.Delivery);
            if(offer.Volume<=0 || current.Volume!=offer.Volume || current.Cash!=offer.Cash ||
               current.Bank!=offer.Bank || current.Debt!=offer.Debt || current.Change!=offer.Change)return false;
            Litres=Math.Min(Capacity,Litres+offer.Volume);
            ledger.PayForFuel(jesse,offer);
            return true;
        }
    }
}
