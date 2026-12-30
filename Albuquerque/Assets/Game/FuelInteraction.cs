using UnityEngine;

namespace ABQ
{
    internal sealed class FuelInteraction
    {
        enum Phase { Idle, Lift, Carry, Insert, Filling, Withdraw, Return, Dock }
        readonly Walk walk;
        readonly WalterMotion motion;
        readonly CharacterController body;
        FuelStations.Outlet outlet;
        PumpRig rig;
        IFuelReceiver car;
        Phase phase;
        float age,notice;
        string message;
        bool paid;
        internal FuelTank.Offer Offer {get; private set;}
        internal float Fraction {get; private set;}
        internal bool Active=>phase!=Phase.Idle;
        internal bool Carrying=>phase is Phase.Carry or Phase.Return;
        internal bool ShowQuote=>phase is Phase.Carry or Phase.Insert or Phase.Filling;
        internal bool OwnsInput=>Active || outlet!=null;
        Transform Actor=>walk.transform;

        internal FuelInteraction(Walk owner,WalterMotion actor)
        {
            walk=owner;
            motion=actor;
            body=owner.GetComponent<CharacterController>();
        }

        internal void Cancel()
        {
            if(Active)
            {
                rig?.Dispose();
                motion.Crouch=motion.Reach=motion.ReachSide=0;
                walk.menu.HandsBusy=false;
            }
            rig=null;car=null;outlet=null;
            Offer=default;paid=false;
            phase=Phase.Idle;
            Fraction=age=notice=0;
        }

        void Change(Phase next){age=0;phase=next;}
        static float Ease(float a,float b,float value)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,value));
        static float Flat(Vector3 a,Vector3 b)
        {
            a.y=b.y;return Vector3.Distance(a,b);
        }

        IFuelReceiver Parked(FuelStations.Outlet hose)
        {
            IFuelReceiver best=null;
            float distance=float.PositiveInfinity;
            bool needsFuel=false;
            void Consider(IFuelReceiver vehicle)
            {
                if(!hose.Accepts(vehicle))return;
                bool refill=vehicle.FuelLitres<=FuelTank.Capacity-.01;
                float d=(vehicle.FuelPort-hose.dock).sqrMagnitude;
                if(needsFuel && !refill || needsFuel==refill && d>=distance)return;
                distance=d;best=vehicle;needsFuel=refill;
            }
            foreach(var vehicle in walk.Vehicles)Consider(vehicle);
            Consider(walk.Rv?.Drive);
            return best;
        }

        string PortHint=>car is RvDrive?"К лючку слева за задним колесом":"К левому заднему крылу";

        void Notify(string text)
        {
            notice=2.3f;
            message=text;
            walk.menu.MovementHint=text;
        }

        // Return true only while feet are planted. Carrying uses normal
        // CharacterController movement, foot contacts and camera input.
        internal bool Tick(float dt,bool edges,bool use,bool available)
        {
            var menu=walk.menu;
            var feet=Actor.position;
            if(!Active)
            {
                outlet=available?walk.MesaCar.World.Stations.AtHand(feet):null;
                if(notice>0){notice-=dt;menu.MovementHint=message;}
                if(outlet==null)return false;
                var parked=Parked(outlet);
                if(parked==null)
                {
                    if(notice<=0)menu.MovementHint="Подъедьте левым боком";
                    outlet=null;
                    return false;
                }
                var quote=parked.PumpQuote();
                if(quote.Volume<=0)
                {
                    if(notice<=0)menu.MovementHint=parked.FuelLitres>49.99?"Бак полный":"Не хватает денег";
                    outlet=null;
                    return false;
                }
                if(notice<=0)menu.MovementHint="E   Взять пистолет";
                if(!use)return false;
                notice=0;car=parked;Offer=quote;
                walk.Keys.Pocket();walk.Cash.Pocket();
                menu.Wheel.FreeHand();walk.Weapon.Show(false);
                menu.HandsBusy=true;
                rig=new PumpRig(outlet,car.Root,car.FuelPort);
                Change(Phase.Lift);
                use=false;
            }
            if(!outlet.Accepts(car) || Flat(feet,outlet.dock)>5.85f || Mathf.Abs(feet.y-outlet.dock.y)>2.35f)
            {
                Cancel();Notify("Шланг убран");return false;
            }
            bool cancel=edges && !Probe.Active && Input.GetKeyDown(KeyCode.Backspace);
            if(cancel && phase is Phase.Insert or Phase.Filling)
            {
                rig.Pumping=false;
                if(phase==Phase.Insert){motion.Crouch=0;Change(Phase.Return);return false;}
                rig.Meter.Show(0);
                Change(Phase.Withdraw);
            }
            else if(cancel && Carrying)
            {
                bool completed=paid;
                Cancel();Notify(completed?"Заправка завершена":"Заправка отменена");return false;
            }
            menu.HandsBusy=true;
            age+=dt;
            bool byPort=Flat(feet,rig.Port)<.94f && Vector3.Dot(feet-rig.Port,-car.Root.right)>.08f;
            bool byStand=outlet.InReach(feet);
            if(Carrying)
            {
                bool insert=phase==Phase.Carry && byPort && (!byStand || Flat(feet,rig.Port)<Flat(feet,outlet.dock));
                if(insert)
                {
                    menu.MovementHint="E   Вставить пистолет";
                    if(use){rig.Latch(.94f);Change(Phase.Insert);}
                }
                else if(byStand)
                {
                    menu.MovementHint=phase==Phase.Carry?"К баку   /   E   Вернуть":"E   Вернуть пистолет";
                    if(use)Change(Phase.Dock);
                }
                else menu.MovementHint=phase==Phase.Return?"Вернитесь к колонке":
                    Flat(feet,outlet.dock)>4.95f?"Шланг натянут":PortHint;
                if(Carrying)return false;
            }

            bool atPump=phase is Phase.Lift or Phase.Dock;
            var focus=atPump?outlet.dock:rig.Port;
            // Small contact step to bring the working shoulder within IK reach.
            // Use the live capsule so neither the car nor the island can be penetrated.
            float step=0;
            if(age<.39f && phase is Phase.Lift or Phase.Insert or Phase.Dock)
            {
                var outwards=atPump?outlet.normal:-car.Root.right;
                var right=Vector3.Cross(Vector3.up,-outwards);
                var stance=focus+outwards*(atPump?.47f:.66f)-right*.17f;
                var stride=Vector3.ClampMagnitude(Vector3.ProjectOnPlane(stance-feet,Vector3.up),dt*1.35f);
                body.Move(stride-Vector3.up*(dt*.6f));
                step=Flat(feet,Actor.position)/Mathf.Max(.001f,dt);
                feet=Actor.position;
            }
            var facing=Vector3.ProjectOnPlane(focus-feet,Vector3.up);
            if(facing.sqrMagnitude>.0001f)
                Actor.rotation=Quaternion.RotateTowards(Actor.rotation,Quaternion.LookRotation(facing),dt*580);
            var held=HeldPoint();
            var angle=HeldAngle();
            float open=0;
            float weight=1;
            switch(phase)
            {
                case Phase.Lift:
                    menu.MovementHint=PortHint;
                    float lift=Ease(.26f,.64f,age);
                    held=Vector3.Lerp(outlet.dock,held,lift)+Vector3.up*(.08f*Mathf.Sin(Mathf.PI*lift));
                    angle=Quaternion.Slerp(outlet.rest,angle,lift);
                    weight=Ease(0,.27f,age);
                    if(age>=.64f){rig.Latch(1.13f);Change(Phase.Carry);}
                    break;
                case Phase.Insert:
                    menu.MovementHint="Подключение";
                    open=Ease(.05f,.39f,age);
                    float insert=Ease(.29f,.83f,age);
                    held=Vector3.Lerp(held,rig.Inserted,insert);
                    angle=Quaternion.Slerp(angle,rig.Angle,insert);
                    if(age>=.83f){rig.Latch(.88f);rig.Pumping=true;Change(Phase.Filling);}
                    break;
                case Phase.Filling:
                    open=1;held=rig.Inserted;angle=rig.Angle;
                    menu.MovementHint="Backspace   Остановить";
                    Fraction=Mathf.Clamp01(age/(1.65f+.19f*(float)Offer.Volume));
                    rig.Meter.Show(Offer.Volume*Fraction);
                    if(Fraction>=1)
                    {
                        paid=car.PumpPurchase(Offer,outlet);
                        if(!paid)rig.Meter.Show(0);
                        rig.Pumping=false;
                        rig.Latch(1.04f);
                        Change(Phase.Withdraw);
                    }
                    break;
                case Phase.Withdraw:
                    menu.MovementHint=paid?$"+{Offer.Volume:0.00} л     ${Offer.Total}":
                        Fraction>=1?"Оплата не прошла":"Заправка отменена";
                    float pull=Ease(.12f,.58f,age);
                    held=Vector3.Lerp(rig.Inserted,held,pull);
                    angle=Quaternion.Slerp(rig.Angle,angle,pull);
                    open=1-Ease(.5f,.83f,age);
                    if(age>=.91f)Change(Phase.Return);
                    break;
                case Phase.Dock:
                    menu.MovementHint="Возврат пистолета";
                    float dock=Ease(.03f,.46f,age);
                    held=Vector3.Lerp(held,outlet.dock,dock);
                    angle=Quaternion.Slerp(angle,outlet.rest,dock);
                    weight=1-Ease(.46f,.76f,age);
                    if(age>=.76f)
                    {
                        bool done=paid;
                        Cancel();Notify(done?"Заправка завершена":"Пистолет на месте");
                        motion.Drive(0,dt);
                        return true;
                    }
                    break;
            }
            motion.Crouch=.24f*open;
            Pose(held,angle,open,weight);
            motion.Drive(step,dt);
            return true;
        }

        Vector3 HeldPoint()=>Actor.TransformPoint(.33f,1.04f,.33f);
        Quaternion HeldAngle()=>Actor.rotation*Quaternion.Euler(22,-12,0);

        void Pose(Vector3 target,Quaternion angle,float open,float weight)
        {
            motion.ReachSide=1;
            motion.ReachTarget=target;
            motion.Reach=weight;
            rig.Pose(target,angle,open);
        }

        internal void CarryPose()
        {
            if(!Carrying)return;
            float swing=Mathf.Clamp01(walk.GroundActualVelocity.magnitude)*Mathf.Sin(age*9.2f);
            Pose(HeldPoint()+Vector3.up*(swing*.018f),HeldAngle()*Quaternion.Euler(3*swing,0,0),0,1);
        }
    }
}
