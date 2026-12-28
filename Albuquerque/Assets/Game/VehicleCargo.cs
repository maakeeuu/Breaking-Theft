using System.Collections.Generic;
using UnityEngine;
using Object=UnityEngine.Object;

namespace ABQ
{
    [System.Serializable]
    internal sealed class TrunkState
    {
        public bool open,gun;
        public int cash;
    }

    internal sealed partial class Mesa
    {
        Transform tailgate,liftglass;
        Transform[] support,piston;
        internal Transform CaseAnchor {get;private set;}
        internal Transform CashAnchor {get;private set;}
        internal Transform GunAnchor {get;private set;}

        void CargoFloor(float height,float z)
        {
            CaseAnchor=Part("Case cradle",Body,new(0,height+.14f,z));
            CashAnchor=Part("Banknotes",Body,new(-.396f,height+.002f,z-.016f));
            GunAnchor=Part("Sidearm",Body,new(.383f,height+.002f,z));
        }

        void BindCargo(Dictionary<string,Transform> parts)
        {
            tailgate=parts["Tailgate"];
            liftglass=parts["Liftglass"];
            Transform[] Pair(string name)=>new[]{parts[name],Object.Instantiate(parts[name],Body,false)};
            support=Pair("LiftSupport");
            piston=Pair("LiftRod");
            CargoFloor(.769f,-1.776f);
            CargoPose(0);
        }

        void BindPickupBed(Transform panel)
        {
            // The authored plate, stripe, lettering, ribs and trim follow the same hinge.
            tailgate=Part("Bed hinge",Body,new(0,.596f,-2.523f));
            panel.SetParent(tailgate,true);
            CargoFloor(.674f,-2.17f);
        }

        internal void CargoPose(float amount)
        {
            float gate=elCamino?amount:Mathf.InverseLerp(.30f,1,amount);
            tailgate.localRotation=Quaternion.AngleAxis(-89*Mathf.SmoothStep(0,1,gate),Vector3.right);
            if(!liftglass)return;
            float top=Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.81f,amount));
            liftglass.localRotation=Quaternion.AngleAxis(71*top,Vector3.right);
            for(int i=0;i<2;i++)
            {
                float side=i==0?-1:1;
                var a=new Vector3(side*.649f,1.15f,-1.908f);
                var b=liftglass.localPosition+liftglass.localRotation*new Vector3(side*.684f,-.167f,-.44f);
                support[i].SetLocalPositionAndRotation(a,Quaternion.LookRotation(b-a));
                piston[i].SetLocalPositionAndRotation(b,Quaternion.LookRotation(a-b));
                piston[i].localScale=new Vector3(1,1,((b-a).magnitude-.24f)/.27f);
            }
        }
    }

    public sealed partial class Revolver
    {
        internal bool InBoot(bool pickup)=>location==(pickup?Location.Camino:Location.Mesa);

        internal bool PutInBoot(bool pickup,Transform floor,bool restore=false)
        {
            if(InBoot(pickup))return true;
            if(InWorld || (!restore && (!OwnedBy(ownerCast.IsJesse) || Aiming || Reloading)))return false;
            interactionFrame=Time.frameCount;
            stowedPosition=model.transform.localPosition;
            stowedRotation=model.transform.localRotation;
            Show(false);
            pose.Revolver=null;
            location=pickup?Location.Camino:Location.Mesa;
            var t=model.transform;
            t.SetParent(floor,false);
            t.SetLocalPositionAndRotation(Vector3.zero,Quaternion.Euler(0,12,90));
            // Seat the actual gun on the load floor regardless of the hand pivot.
            Bounds bounds=default;
            bool first=true;
            foreach(var mesh in pieces)
            {
                if(!mesh.sharedMesh)continue;
                var b=mesh.sharedMesh.bounds;
                var local=floor.worldToLocalMatrix*mesh.transform.localToWorldMatrix;
                for(int i=0;i<8;i++)
                {
                    var p=local.MultiplyPoint3x4(new Vector3((i&1)==0?b.min.x:b.max.x,
                        (i&2)==0?b.min.y:b.max.y,(i&4)==0?b.min.z:b.max.z));
                    if(first){first=false;bounds=new Bounds(p,Vector3.zero);}
                    else bounds.Encapsulate(p);
                }
            }
            t.localPosition=-new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);
            SetGroundLayers(true);
            model.SetActive(true);
            CanTake=false;
            walk.menu.Wheel.SyncWeapon(false);
            return true;
        }

        internal bool TakeFromBoot(bool pickup)
        {
            if(!InBoot(pickup))return false;
            interactionFrame=Time.frameCount;
            location=ownerCast.IsJesse?Location.Jesse:Location.Walter;
            model.SetActive(false);
            model.transform.SetParent(pose.transform,false);
            model.transform.SetLocalPositionAndRotation(stowedPosition,stowedRotation);
            SetGroundLayers(false);
            pose.Revolver=model.transform;
            walk.menu.Wheel.SyncWeapon(false);
            return true;
        }
    }

    internal sealed partial class Car
    {
        bool trunkTarget;
        float trunkPhase;
        int trunkCash;
        Transform cashProp;
        internal Transform CaseAnchor=>model.CaseAnchor;
        internal Vector3 TrunkStand=>Root.TransformPoint(new Vector3(0,0,IsJesse?-3.41f:-3.06f));
        internal bool TrunkOpen=>trunkTarget && trunkPhase==1;
        internal bool TrunkClosed=>trunkPhase==0 && !trunkTarget;
        internal bool TrunkMoving=>trunkPhase!=(trunkTarget?1:0);
        internal bool AtTrunk
        {
            get
            {
                if(Occupied || unattended || Slide.Active || Airborne || OnSide || Mathf.Abs(speed)>.08f)return false;
                var local=Root.InverseTransformPoint(walk.transform.position);
                return Mathf.Abs(local.x)<1.17f && Mathf.Abs(local.y)<.8f &&
                    local.z< -HalfLength+.09f && local.z> -HalfLength-1.6f;
            }
        }

        internal TrunkState CaptureTrunk()=>new TrunkState
        {
            open=trunkTarget,gun=walk.Weapon.InBoot(IsJesse),cash=trunkCash
        };

        internal void RestoreTrunk(TrunkState data)
        {
            trunkTarget=data!=null && data.open && !OnSide;
            trunkPhase=trunkTarget?1:0;
            model.CargoPose(trunkPhase);
            SetTrunkCash(Mathf.Max(0,data?.cash??0));
            if(data!=null && data.gun)walk.Weapon.PutInBoot(IsJesse,model.GunAnchor,true);
            else if(walk.Weapon.InBoot(IsJesse))walk.Weapon.TakeFromBoot(IsJesse);
        }

        void SetTrunkCash(int amount)
        {
            if(cashProp){cashProp.gameObject.SetActive(false);Object.Destroy(cashProp.gameObject);}
            trunkCash=amount;
            if(amount==0)return;
            cashProp=walk.Cash.CreateDisplayBundle(amount);
            cashProp.SetParent(model.CashAnchor,false);
            cashProp.SetLocalPositionAndRotation(Vector3.zero,Quaternion.Euler(0,-14,0));
        }

        bool CanOpenCargo=>!locked || CanUseKey || HasIgnitionKey || walk.menu.StoryTrunkAccess(this);
        internal bool ToggleTrunk()
        {
            if(!AtTrunk || TrunkMoving || TrunkClosed && !CanOpenCargo)return false;
            trunkTarget=!trunkTarget;
            if(trunkTarget)audio.Door(true);
            else audio.Click();
            return true;
        }

        internal int TrunkCash=>trunkCash;
        internal int DepositAmount=>walk.Cash.InHand?walk.Cash.Amount:walk.menu.Ledger.For(actorCast.IsJesse).Cash;
        internal bool HoldsGun=>walk.Weapon.InBoot(IsJesse);

        bool MoveCash()
        {
            var ledger=walk.menu.Ledger;
            bool jesse=actorCast.IsJesse;
            if(trunkCash>0)
            {
                if(!ledger.AddCash(jesse,trunkCash,"Из машины · "+DisplayName))return false;
                SetTrunkCash(0);
            }
            else
            {
                int amount=DepositAmount;
                if(!ledger.SpendCash(jesse,amount,"В машину · "+DisplayName))return false;
                walk.Cash.Pocket();
                SetTrunkCash(amount);
            }
            return true;
        }

        internal bool CargoControls=>TrunkOpen && AtTrunk && walk.menu.CargoReady &&
            !walk.menu.HasCase && !walk.menu.StoryTrunkAccess(this);

        internal bool TransferCargo(bool gun)
        {
            if(!CargoControls)return false;
            bool moved=!gun?MoveCash():HoldsGun?walk.Weapon.TakeFromBoot(IsJesse):
                walk.Weapon.PutInBoot(IsJesse,model.GunAnchor);
            if(moved)audio.Click();
            return moved;
        }

        void TickTrunk(float dt)
        {
            if(TrunkMoving)
            {
                float duration=IsJesse?.61f:1.04f;
                trunkPhase=Mathf.MoveTowards(trunkPhase,trunkTarget?1:0,dt/duration);
                model.CargoPose(trunkPhase);
                if(TrunkClosed)audio.Door(false);
                return;
            }
            if(!AtTrunk || !walk.menu.CargoReady || walk.menu.StoryInputUsed || walk.menu.CargoVehicle!=this)return;
            bool story=walk.menu.StoryTrunkAccess(this);
            if(!story && walk.menu.HasCase)return;
            if(!story && TrunkClosed)
                walk.menu.MovementHint=!CanOpenCargo?IsJesse?"Нужен ключ Джесси":"Нужны ключи от Mesa":
                    IsJesse?"E   Откинуть борт":"E   Открыть багажник";
            if(Use){ToggleTrunk();return;}
            if(!CargoControls)return;
            if(Down(KeyCode.X))TransferCargo(false);
            else if(Down(KeyCode.C))TransferCargo(true);
        }
    }

    public sealed partial class PauseMenu
    {
        internal bool CargoReady=>Standing && !Paused && !Choosing && !FilmPlaying && !CabinActive &&
            !Phone.Open && !Phone.Visible && !Health.Dead && !walker.Fuel.OwnsInput;

        // A vehicle parked alongside may have a nearer centre than the hatch we are facing.
        internal Car CargoVehicle
        {
            get
            {
                if(!Mesa.AtTrunk)return Camino.AtTrunk?Camino:null;
                if(!Camino.AtTrunk)return Mesa;
                if(StoryTrunkAccess(Mesa))return Mesa;
                if(StoryTrunkAccess(Camino))return Camino;
                return (player.position-Mesa.TrunkStand).sqrMagnitude<=(player.position-Camino.TrunkStand).sqrMagnitude?Mesa:Camino;
            }
        }

        void DrawCargo()
        {
            var vehicle=CargoVehicle;
            if(vehicle==null || !vehicle.CargoControls)return;
            const float width=391,row=37;
            float x=63,y=StoryVisible?253:Phone.Comms.Alert?215:fpsVisible?64:44;
            bool stored=vehicle.TrunkCash>0;
            int amount=stored?vehicle.TrunkCash:vehicle.DepositAmount;
            bool weapon=vehicle.HoldsGun;
            bool available=weapon || gun.OwnedBy(cast.IsJesse);
            Box(x,y,width,154,Opacity(Black,.87f));
            Text(x+17,y+2,width-34,38,vehicle.IsJesse?"КУЗОВ  /  EL CAMINO":"БАГАЖНИК  /  MESA",20,Gold,true);
            Box(x+16,y+39,width-32,1,Rule);
            void Line(int index,string key,string text,bool enabled=true)
            {
                float top=y+41+index*row;
                Text(x+17,top,32,row,key,19,enabled?Lime:Muted,true);
                Text(x+55,top,width-65,row,text,19,enabled?Ivory:Muted);
            }
            Line(0,"X",amount==0?"Нет наличных":(stored?"Забрать ":"Положить ")+amount+" $",amount>0);
            Line(1,"C",weapon?"Забрать револьвер":available?"Оставить револьвер":"Нет револьвера",available);
            Line(2,"E",vehicle.IsJesse?"Поднять борт":"Закрыть багажник");
        }
    }
}
