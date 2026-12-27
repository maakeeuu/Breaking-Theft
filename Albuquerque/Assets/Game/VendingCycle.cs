using System;
namespace ABQ
{
    internal enum VendingPhase {Idle, Pay, Deliver, Ready, PickUp, Full, Drink, Empty, Throw}
    // One paid order owns one product. Payment happens exactly once, at the
    // real insertion contact; cancelling before it does not debit the buyer.
    internal sealed class VendingCycle
    {
        internal const int Price=1;
        internal VendingPhase Phase {get;private set;}
        internal float Age {get;private set;}
        internal void Advance(float dt){if(dt>0)Age+=dt;}
        bool Move(VendingPhase from,VendingPhase to){if(Phase!=from)return false; Set(to);return true;}
        void Set(VendingPhase phase){Phase=phase;Age=0;}
        internal bool BeginPurchase(int cash)=>cash>=Price&&Move(VendingPhase.Idle,VendingPhase.Pay);
        internal bool CommitPurchase(Func<bool> debit)
        {
            if(Phase!=VendingPhase.Pay)return false;
            if(!debit()){Set(VendingPhase.Idle);return false;}
            Set(VendingPhase.Deliver);return true;
        }
        internal bool FinishDelivery()=>Move(VendingPhase.Deliver,VendingPhase.Ready);
        internal bool BeginPickup()=>Move(VendingPhase.Ready,VendingPhase.PickUp);
        internal bool FinishPickup()=>Move(VendingPhase.PickUp,VendingPhase.Full);
        internal bool BeginDrink()=>Move(VendingPhase.Full,VendingPhase.Drink);
        internal bool FinishDrink()=>Move(VendingPhase.Drink,VendingPhase.Empty);
        internal bool BeginThrow()=>Move(VendingPhase.Full,VendingPhase.Throw)||Move(VendingPhase.Empty,VendingPhase.Throw);
        internal bool FinishThrow()=>Move(VendingPhase.Throw,VendingPhase.Idle);
        internal VendingPhase Interrupt(){Set(Phase==VendingPhase.Deliver||Phase==VendingPhase.Ready||Phase==VendingPhase.PickUp?VendingPhase.Ready:VendingPhase.Idle);return Phase;}
    }
}