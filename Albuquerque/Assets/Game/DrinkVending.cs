using UnityEngine;
using Object=UnityEngine.Object;

namespace ABQ
{
    internal sealed class DrinkVending : System.IDisposable
    {
        readonly Walk walk;
        readonly WalterMotion motion;
        readonly CharacterController body;
        readonly Cast cast;
        readonly VendingCycle cycle=new();
        internal VendingMachine Machine {get;}
        internal VendingPhase Phase=>cycle.Phase;
        internal bool HandBusy=>Phase==VendingPhase.Pay || Phase==VendingPhase.PickUp ||
            Phase==VendingPhase.Full || Phase==VendingPhase.Drink || Phase==VendingPhase.Empty || Phase==VendingPhase.Throw;
        internal bool OwnsInput=>HandBusy || inReach;
        bool inReach,owner,attached,emptyThrow;
        Transform bill;
        float notice;
        string message;
        readonly Vector3 heldLocal=new(.27f,1.055f,.30f);
        Transform Actor=>walk.transform;

        internal DrinkVending(Walk w,WalterMotion m,VendingMachine machine)
        {walk=w;motion=m;Machine=machine;body=w.GetComponent<CharacterController>();cast=w.GetComponent<Cast>();}
        static float E(float a,float b,float t)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
        void Hint(string text){walk.menu.MovementHint=text;}
        void Notify(string text){message=text;notice=1.6f;Hint(text);}
        void Prep()
        {
            walk.Keys.Pocket();walk.Cash.Pocket();walk.menu.Wheel.FreeHand();walk.Weapon.Show(false);
            walk.menu.HandsBusy=true;motion.ClearVendingPose();
        }
        void ClearHand()
        {
            if(bill)Object.Destroy(bill.gameObject);bill=null;
            motion.ClearVendingPose();motion.Crouch=0;walk.menu.HandsBusy=false;attached=false;
        }
        internal void Interrupt()
        {
            if(Machine==null)return;
            var old=Phase;
            if(old==VendingPhase.Idle||old==VendingPhase.Ready||old==VendingPhase.Deliver)return;
            var result=cycle.Interrupt();
            if(result==VendingPhase.Ready){Machine.Roll(1);}
            else if(Machine.Product){Machine.Drop(Actor.forward*.45f+Vector3.up*.15f,old==VendingPhase.Empty||emptyThrow);}
            ClearHand();notice=0;
        }
        internal void AdvanceWorld(float dt)
        {
            if(Machine==null||dt<=0)return;
            if(notice>0)notice=Mathf.Max(0,notice-dt);
            if(Phase==VendingPhase.Deliver)
            {
                cycle.Advance(dt);Machine.Roll(cycle.Age/.88f);
                if(cycle.Age>=.88f){Machine.Roll(1);cycle.FinishDelivery();Machine.Play(.86f);}
            }
        }
        bool Align(float dt,float max=.50f)
        {
            var stance=Machine.Stance;stance.y=Actor.position.y;
            var d=Vector3.ProjectOnPlane(stance-Actor.position,Vector3.up);
            var step=Vector3.ClampMagnitude(d,dt*1.35f);
            body.Move(step-Vector3.up*(dt*.6f)); // actual capsule, no teleport
            Actor.rotation=Quaternion.RotateTowards(Actor.rotation,Machine.Root.rotation,dt*520);
            return Vector3.ProjectOnPlane(stance-Actor.position,Vector3.up).magnitude<.11f &&
                Quaternion.Angle(Actor.rotation,Machine.Root.rotation)<12f && body.isGrounded;
        }
        void Pose(Transform prop,Vector3 goal,Quaternion rot,float weight,bool follow,bool paper=false,float sip=0)
        {
            motion.SetVendingPose(prop,Actor.InverseTransformPoint(goal),Quaternion.Inverse(Actor.rotation)*rot,
                Mathf.Clamp01(weight),follow,paper,sip);
        }
        void CarryTarget(float amount=1,float sip=0)
        {
            if(!Machine.Product)return;
            var angle=Actor.rotation*Quaternion.Euler(-60f*sip,0,-2f*(1-sip));
            Pose(Machine.Product,Actor.TransformPoint(heldLocal),angle,amount,true,false,sip);
        }
        internal void CarryPose()
        {
            if(Phase==VendingPhase.Full||Phase==VendingPhase.Empty)CarryTarget();
        }
        // Returns true only for the short stationary interactions. Carrying uses
        // normal walking with exactly one busy hand, not a second movement motor.
        internal bool Tick(float dt,bool edges,bool use,bool available,bool drop)
        {
            if(Machine==null)return false;
            inReach=false;
            if(Phase==VendingPhase.Idle||Phase==VendingPhase.Deliver||Phase==VendingPhase.Ready)
            {
                inReach=available&&Machine.CanReach(Actor.position);
                if(!inReach)return false;
                if(Phase==VendingPhase.Deliver){Hint("\u0412\u044b\u0434\u0430\u0447\u0430...");return false;}
                if(notice>0){Hint(message);if(!use)return false;}
                if(Phase==VendingPhase.Idle){
                    var cash=walk.menu.Ledger.For(cast.IsJesse).Cash;
                    Hint(cash>=VendingCycle.Price?"E   \u041a\u0443\u043f\u0438\u0442\u044c Mesa Cola  $1":"\u041d\u0435\u0442 \u043d\u0430\u043b\u0438\u0447\u043d\u044b\u0445");
                    if(!use||!cycle.BeginPurchase(cash))return false;
                    owner=cast.IsJesse;Prep();bill=walk.Cash.MakeBillVisual();bill.gameObject.SetActive(false);
                    motion.Crouch=0;notice=0;
                }else{
                    Hint("E   \u0417\u0430\u0431\u0440\u0430\u0442\u044c \u0431\u0430\u043d\u043a\u0443");
                    if(!use||!cycle.BeginPickup())return false;
                    Prep();attached=false;notice=0;
                }
            }
            if(Phase==VendingPhase.Full||Phase==VendingPhase.Empty)
            {
                walk.menu.HandsBusy=true;CarryTarget();
                Hint(Phase==VendingPhase.Full?"E   \u0412\u044b\u043f\u0438\u0442\u044c   /   G   \u0412\u044b\u0431\u0440\u043e\u0441\u0438\u0442\u044c":"G   \u0412\u044b\u0431\u0440\u043e\u0441\u0438\u0442\u044c \u043f\u0443\u0441\u0442\u0443\u044e \u0431\u0430\u043d\u043a\u0443");
                if(drop){emptyThrow=Phase==VendingPhase.Empty;cycle.BeginThrow();}
                else if(use&&Phase==VendingPhase.Full){cycle.BeginDrink();}
                else return false;
            }
            cycle.Advance(dt);float age=cycle.Age;
            walk.menu.HandsBusy=true;motion.Sneak=0;walk.Doors.Tick(Vector3.zero,dt);
            bool aligned=true;
            switch(Phase)
            {
                case VendingPhase.Pay:
                    aligned=Align(dt);
                    var cashGoal=Vector3.Lerp(Actor.TransformPoint(.27f,1.04f,.25f),Machine.Payment-Machine.Root.forward*.033f,E(.20f,.68f,age));
                    if(bill&&age>=.17f)bill.gameObject.SetActive(true);
                    Pose(bill,cashGoal,Machine.Root.rotation,E(.07f,.34f,age),true,true);
                    Hint("\u041e\u043f\u043b\u0430\u0442\u0430...");
                    motion.Drive(0,dt);
                    if(age>=.74f)
                    {
                        if(!aligned||motion.VendingPalmError>.105f){cycle.Interrupt();ClearHand();Notify("\u041f\u043e\u0434\u043e\u0439\u0434\u0438 \u0431\u043b\u0438\u0436\u0435");return true;}
                        if(cycle.CommitPurchase(()=>walk.menu.Ledger.SpendCash(owner,VendingCycle.Price,"Sol Mesa Cola")))
                        {Machine.CreateDelivery();Machine.Play(1.05f);}
                        else Notify("\u041d\u0435\u0442 \u043d\u0430\u043b\u0438\u0447\u043d\u044b\u0445");
                        ClearHand();
                    }
                    return true;
                case VendingPhase.PickUp:
                    aligned=Align(dt);
                    motion.Crouch=.57f*(E(.03f,.42f,age)-E(.64f,1.16f,age));
                    var reach=E(.1f,.48f,age);
                    var goal=Vector3.Lerp(Actor.TransformPoint(.30f,.91f,.23f),Machine.Tray,reach);
                    var angle=Quaternion.Slerp(Actor.rotation,Machine.TrayRotation,reach);
                    if(age>=.58f)
                    {
                        if(!attached&&(!aligned||motion.VendingPalmError>.105f)){cycle.Interrupt();Machine.Roll(1);ClearHand();Notify("\u041f\u043e\u0434\u043e\u0439\u0434\u0438 \u0431\u043b\u0438\u0436\u0435");return true;}
                        attached=true;float lift=E(.58f,1.16f,age);
                        goal=Vector3.Lerp(Machine.Tray,Actor.TransformPoint(heldLocal),lift);
                        angle=Quaternion.Slerp(Machine.TrayRotation,Actor.rotation,lift);
                    }
                    Pose(Machine.Product,goal,angle,reach,attached);
                    Hint("\u0417\u0430\u0431\u0438\u0440\u0430\u044e \u0431\u0430\u043d\u043a\u0443");
                    motion.Drive(0,dt);
                    if(age>=1.19f){cycle.FinishPickup();motion.Crouch=0;CarryTarget();}
                    return true;
                case VendingPhase.Drink:
                    if(age>=.17f)Machine.OpenProduct();
                    float sip=E(.2f,.78f,age)-E(1.66f,2.18f,age);
                    CarryTarget(1,sip);Hint("\u041f\u044c\u044e Mesa Cola...");
                    motion.Drive(0,dt);
                    if(age>=2.22f)cycle.FinishDrink();
                    return true;
                case VendingPhase.Throw:
                    var release=E(0,.27f,age);
                    if(Machine.Product)
                    {
                        var toss=Vector3.Lerp(heldLocal,new Vector3(.38f,1.04f,.61f),release);
                        Pose(Machine.Product,Actor.TransformPoint(toss),Actor.rotation*Quaternion.Euler(12,0,-18*release),1,true);
                    }
                    else motion.ClearVendingPose();
                    motion.Drive(0,dt);
                    if(age>=.27f&&Machine.Product)
                    {Machine.Drop(Actor.forward*1.65f+Actor.right*.75f+Vector3.up*.25f,emptyThrow);motion.ClearVendingPose();}
                    if(age>=.54f){cycle.FinishThrow();ClearHand();}
                    return true;
            }
            return false;
        }
        public void Dispose(){ClearHand();Machine?.Dispose();}
    }
}