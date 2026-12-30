using System.Collections.Generic;
using UnityEngine;
using Object=UnityEngine.Object;

namespace ABQ
{
    // One active actor action, independent paid state at each physical cabinet.
    internal sealed class DrinkVending : System.IDisposable
    {
        readonly Walk walk;
        readonly WalterMotion motion;
        readonly CharacterController body;
        readonly Cast cast;
        internal IReadOnlyList<VendingMachine> Machines {get;}
        internal VendingMachine Machine {get;private set;}
        VendingCycle cycle=>Machine.Cycle;
        internal VendingPhase Phase=>Machine==null?VendingPhase.Idle:cycle.Phase;
        internal bool HandBusy=>Phase!=VendingPhase.Idle&&Phase!=VendingPhase.Ready;
        internal bool OwnsInput=>HandBusy||inReach;
        bool inReach,owner,attached;
        Transform bill;
        float notice,grabAge,grabDepth;
        string message;
        readonly Vector3 heldLocal=new(.19f,1.10f,.32f);
        readonly Vector3 pocket=new(.25f,.82f,.17f);
        Transform Actor=>walk.transform;

        internal DrinkVending(Walk w,WalterMotion m,IReadOnlyList<VendingMachine> machines)
        {walk=w;motion=m;Machines=machines;body=w.GetComponent<CharacterController>();cast=w.GetComponent<Cast>();}
        static float E(float a,float b,float t)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
        void Hint(string text){walk.menu.MovementHint=text;}
        void Notify(string text){message=text;notice=1.6f;Hint(text);}
        void Prep()
        {
            walk.Keys.Pocket();walk.Cash.Pocket();walk.menu.Wheel.FreeHand();walk.Weapon.Show(false);
            walk.menu.HandsBusy=true;motion.ClearVendingPose();
        }
        void ClearBill(){if(bill)Object.Destroy(bill.gameObject);bill=null;}
        void ClearHand()
        {
            ClearBill();motion.ClearVendingPose();motion.Crouch=0;walk.menu.HandsBusy=false;attached=false;
        }
        internal void Interrupt()
        {
            if(!HandBusy)return;
            var old=Phase;
            var result=cycle.Interrupt();
            if(result==VendingPhase.Ready){Machine.Roll(1);}
            else if(Machine.Product){Machine.Drop(Actor.forward*.45f+Vector3.up*.15f,old==VendingPhase.Throw);}
            ClearHand();notice=0;
        }
        internal void AdvanceWorld(float dt)
        {if(notice>0&&dt>0)notice=Mathf.Max(0,notice-dt);}
        VendingMachine Nearest()
        {
            VendingMachine best=null;float d=float.PositiveInfinity;
            foreach(var m in Machines)if(m.Root&&m.CanReach(Actor.position))
            {
                float s=(m.Stance-Actor.position).sqrMagnitude;
                if(s<d){d=s;best=m;}
            }
            return best;
        }
        bool Align(float dt)
        {
            var stance=Machine.Stance;stance.y=Actor.position.y;
            var d=Vector3.ProjectOnPlane(stance-Actor.position,Vector3.up);
            var step=Vector3.ClampMagnitude(d,dt*1.35f);
            body.Move(step-Vector3.up*(dt*.6f)); // actual capsule, never teleport
            Actor.rotation=Quaternion.RotateTowards(Actor.rotation,Machine.Root.rotation,dt*520);
            return Vector3.ProjectOnPlane(stance-Actor.position,Vector3.up).magnitude<.11f &&
                Quaternion.Angle(Actor.rotation,Machine.Root.rotation)<12f && body.isGrounded;
        }
        void Pose(Transform prop,Vector3 goal,Quaternion rot,float weight,bool follow,bool paper=false,float sip=0,float open=0,float look=0)
        {
            motion.SetVendingPose(prop,Actor.InverseTransformPoint(goal),Quaternion.Inverse(Actor.rotation)*rot,
                Mathf.Clamp01(weight),follow,paper,sip,open,look);
        }
        void CarryTarget(float amount=1,float sip=0,float open=0,float tilt=0)
        {
            if(!Machine.Product)return;
            var angle=Actor.rotation*Quaternion.Euler(-tilt,0,-2f*(1-sip));
            Pose(Machine.Product,Actor.TransformPoint(heldLocal),angle,amount,true,false,sip,open,open*.45f);
        }

        internal bool Tick(float dt,bool edges,bool use,bool available,bool drop)
        {
            inReach=false;
            if(!HandBusy)
            {
                var near=available?Nearest():null;
                if(near!=Machine){notice=0;Machine=near;}
                if(Machine==null)return false;
                inReach=true;
                if(notice>0){Hint(message);if(!use)return false;}
                if(Phase==VendingPhase.Idle)
                {
                    int cash=walk.menu.Ledger.For(cast.IsJesse).Cash;
                    Hint(cash>=VendingCycle.Price?"E   \u041a\u0443\u043f\u0438\u0442\u044c Mesa Cola  $1":"\u041d\u0435\u0442 \u043d\u0430\u043b\u0438\u0447\u043d\u044b\u0445");
                    if(!use||!cycle.BeginPurchase(cash))return false;
                    owner=cast.IsJesse;Prep();bill=walk.Cash.MakeBillVisual();bill.gameObject.SetActive(false);
                    motion.Crouch=0;notice=0;
                }
                else if(Phase==VendingPhase.Ready)
                {
                    Hint("E   \u0417\u0430\u0431\u0440\u0430\u0442\u044c \u0431\u0430\u043d\u043a\u0443");
                    if(!use||!cycle.BeginPickup())return false;
                    Prep();attached=false;notice=0;
                }
            }
            cycle.Advance(dt);float age=cycle.Age;
            walk.menu.HandsBusy=true;motion.Sneak=0;walk.Doors.Tick(Vector3.zero,dt);
            bool aligned=true;
            switch(Phase)
            {
                case VendingPhase.Pay:
                    aligned=Align(dt);
                    var cashGoal=Vector3.Lerp(Actor.TransformPoint(pocket),Machine.Payment-Machine.Root.forward*.033f,E(.20f,.83f,age));
                    if(bill&&age>=.18f)bill.gameObject.SetActive(true);
                    Pose(bill,cashGoal,Machine.Root.rotation,E(.04f,.32f,age),true,true,0,0,.24f);
                    Hint("\u041e\u043f\u043b\u0430\u0442\u0430...");
                    motion.Drive(0,dt);
                    if(age>=.91f)
                    {
                        if(!aligned||motion.VendingPalmError>.105f){cycle.Interrupt();ClearHand();Notify("\u041f\u043e\u0434\u043e\u0439\u0434\u0438 \u0431\u043b\u0438\u0436\u0435");return true;}
                        if(cycle.CommitPurchase(()=>walk.menu.Ledger.SpendCash(owner,VendingCycle.Price,"Sol Mesa Cola")))
                        {Machine.CreateDelivery();ClearBill();Machine.Play(1.05f);}
                        else{ClearHand();Notify("\u041d\u0435\u0442 \u043d\u0430\u043b\u0438\u0447\u043d\u044b\u0445");}
                    }
                    return true;
                case VendingPhase.Deliver:
                    Align(dt);
                    // Follow through from cash slot to selection button, then
                    // retract while the can rolls into the real tray.
                    var press=Vector3.Lerp(Machine.Payment-Machine.Root.forward*.033f,Machine.Button-Machine.Root.forward*.022f,E(0,.24f,age));
                    var retract=E(.31f,.85f,age);
                    Pose(null,Vector3.Lerp(press,Actor.TransformPoint(pocket),retract),Machine.Root.rotation,1-retract,false,true,0,0,.20f);
                    Machine.Roll((age-.22f)/.88f);
                    Hint("\u0412\u044b\u0434\u0430\u0447\u0430...");
                    motion.Drive(0,dt);
                    if(age>=1.12f)
                    {Machine.Roll(1);cycle.FinishDelivery();cycle.BeginPickup();attached=false;Machine.Play(.86f);}
                    return true;
                case VendingPhase.PickUp:
                    aligned=Align(dt);
                    float pickupAge=attached?age-grabAge:0;
                    float depth=attached?grabDepth:.57f+.15f*E(.66f,1.24f,age);
                    motion.Crouch=depth*E(.02f,.44f,age)*(1-E(.12f,.79f,pickupAge));
                    var reach=E(.06f,.54f,age);
                    var goal=Vector3.Lerp(Actor.TransformPoint(new Vector3(.26f,.87f,.21f)),Machine.Tray,reach);
                    var angle=Quaternion.Slerp(Actor.rotation,Machine.TrayRotation,reach);
                    if(!attached&&age>=.66f&&aligned&&motion.VendingPalmError<.045f){attached=true;grabDepth=depth;grabAge=age;pickupAge=0;}
                    if(!attached&&age>=1.50f)
                    {
                        Debug.LogWarning("Vending pickup contact unavailable: grounded="+body.isGrounded+" aligned="+aligned+" palm="+motion.VendingPalmError+" station="+Machine.Root.position);
                        cycle.Interrupt();Machine.Roll(1);ClearHand();Notify("\u041f\u043e\u0434\u043e\u0439\u0434\u0438 \u0431\u043b\u0438\u0436\u0435");return true;
                    }
                    if(attached)
                    {
                        float lift=E(0,.79f,pickupAge);
                        // Pull out of the lip before lifting to avoid clipping the tray.
                        var extract=Machine.Tray-Machine.Root.forward*.21f;
                        goal=Vector3.Lerp(Vector3.Lerp(Machine.Tray,extract,E(0,.22f,pickupAge)),Actor.TransformPoint(heldLocal),lift);
                        angle=Quaternion.Slerp(Machine.TrayRotation,Actor.rotation,lift);
                    }
                    Pose(Machine.Product,goal,angle,reach,attached,false,0,0,.52f*(1-E(.14f,.79f,pickupAge)));
                    Hint("\u0417\u0430\u0431\u0438\u0440\u0430\u044e \u0431\u0430\u043d\u043a\u0443");
                    motion.Drive(0,dt);
                    if(attached&&pickupAge>=.79f){cycle.FinishPickup();motion.Crouch=0;CarryTarget();}
                    return true;
                case VendingPhase.Drink:
                    // Left fingers lift the tab; right hand carries one continuous
                    // shoulder/elbow arc, then tips the can during two swallows.
                    float opening=E(.02f,.38f,age)-E(.52f,.83f,age);
                    Machine.OpenProduct(E(.31f,.58f,age));
                    float sip=E(.56f,1.15f,age)-E(2.40f,2.95f,age);
                    float tilting=sip*(57+7*Mathf.Sin(Mathf.Clamp01((age-1.15f)/1.25f)*Mathf.PI*2));
                    CarryTarget(1,sip,opening,tilting);Hint("\u041f\u044c\u044e Mesa Cola...");
                    motion.Drive(0,dt);
                    if(age>=3.0f)cycle.FinishDrink();
                    return true;
                case VendingPhase.Throw:
                    float wind=E(0,.17f,age),release=E(.17f,.43f,age),recover=E(.43f,.93f,age);
                    var windup=Vector3.Lerp(heldLocal,new Vector3(.33f,.98f,.15f),wind);
                    var toss=Vector3.Lerp(windup,new Vector3(.41f,1.02f,.56f),release);
                    Pose(Machine.Product,Actor.TransformPoint(toss),Actor.rotation*Quaternion.Euler(12*release,0,-2-16*release),
                        1-recover,Machine.Product!=null);
                    motion.Drive(0,dt);
                    if(age>=.43f&&Machine.Product)
                    {Machine.Drop(-Actor.forward*.15f+Actor.right*1.25f+Vector3.up*.20f,true);}
                    if(age>=.93f){cycle.FinishThrow();ClearHand();}
                    return true;
            }
            return false;
        }
        public void Dispose(){ClearHand();foreach(var m in Machines)m.Dispose();}
    }
}
