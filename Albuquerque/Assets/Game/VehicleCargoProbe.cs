using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace ABQ
{
    public sealed partial class Probe
    {
        // -abqTest -abqCargo. Use normal E/X/C edges and elapsed animation time.
        // Only stage the actor between locations. No player save file is touched.
        IEnumerator CargoOnly()
        {
            var menu=walker.menu;
            var mesa=walker.MesaCar;
            var pickup=walker.JesseCar;
            var actor=GetComponent<WalterMotion>();
            var cast=GetComponent<Cast>();
            var gun=walker.Weapon;
            var original=actor.Revolver;
            var walter=menu.Ledger.For(false);
            var jesse=menu.Ledger.For(true);
            int total=walter.Cash+jesse.Cash,loaded=gun.Loaded,reserve=gun.Reserve;

            GameState ReadAfterWrite(int slot)
            {
                if(!menu.CanCaptureGame){Check(false,"cargo snapshot blocked: "+menu.SaveBlockedReason);return null;}
                try
                {
                    string path=Path.Combine(folder,"cargo");
                    new SaveBook(path).Write(slot,menu.CaptureGame());
                    var state=new SaveBook(path).entries[slot].data;
                    Check(state!=null,"cargo read back from disk "+SaveBook.Name(slot));
                    return state;
                }
                catch(System.Exception e){Check(false,"cargo save round trip: "+e);return null;}
            }

            IEnumerator AtRear(Car car)
            {
                walker.StageActor(car.TrunkStand-car.Root.right*.65f,car.Heading);
                walker.SetOrbit(car.Heading+9,21,1.52f);
                yield return Hold(Vector2.zero,.35f);
                Check(menu.CargoVehicle==car && menu.CargoReady,"reachable rear of "+car.DisplayName);
            }
            IEnumerator Press(Car car,KeyCode key)
            {
                UseHatch=key==KeyCode.E;
                car.TestKey=key;
                yield return null;
                car.TestKey=KeyCode.None;
                UseHatch=false;
            }
            IEnumerator Gate(Car car,bool open)
            {
                var panel=car.CabinFrame.Find(car.IsJesse?"Bed hinge/SM_EC_Tailgate":"Tailgate/Tailgate__Pearl");
                var glass=car.CabinFrame.Find("Liftglass/Liftglass__RearGlass");
                string label=car.DisplayName+(open?" open":" closed");
                yield return Press(car,KeyCode.E);
                Check(car.TrunkMoving && !car.CargoControls && !car.StableForSave,"moving hatch blocks transfers and saving "+label);
                float deadline=Time.realtimeSinceStartup+4;
                while(car.TrunkMoving && Time.realtimeSinceStartup<deadline)yield return null;
                Check((open?car.TrunkOpen:car.TrunkClosed) && car.StableForSave &&
                    panel && panel.GetComponentInChildren<MeshRenderer>() &&
                    Mathf.Abs(Quaternion.Angle(panel.parent.localRotation,Quaternion.identity)-(open?89:0))<.2f &&
                    (car.IsJesse || glass && Mathf.Abs(Quaternion.Angle(glass.parent.localRotation,Quaternion.identity)-(open?71:0))<.2f),
                    "rendered hinges reached "+label);
            }
            bool Stowed(Car car,int amount)
            {
                var cash=car.CabinFrame.Find("Banknotes");
                return car.TrunkCash==amount && cash && cash.GetComponentInChildren<MeshRenderer>() &&
                    car.HoldsGun && !gun.OwnedBy(false) && !gun.OwnedBy(true) && !gun.Drawn &&
                    !actor.Revolver && original && original.gameObject.activeInHierarchy &&
                    original.parent==car.CabinFrame.Find("Sidearm") && gun.Loaded==loaded && gun.Reserve==reserve;
            }
            IEnumerator Detail(Car car,string label)
            {
                var cam=walker.view;
                var pose=new Pose(cam.transform.position,cam.transform.rotation);
                float fov=cam.fieldOfView;
                bool enabledBefore=walker.enabled;
                try
                {
                    walker.enabled=false;
                    var eye=car.Root.TransformPoint(car.IsJesse?new Vector3(.49f,1.67f,-4.23f):new Vector3(.48f,1.39f,-3.93f));
                    var aim=car.CaseAnchor.position-Vector3.up*.07f;
                    cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(aim-eye));
                    cam.fieldOfView=35;
                    HDCamera.GetOrCreate(cam).Reset();
                    yield return Snap(label);
                }
                finally
                {
                    cam.transform.SetPositionAndRotation(pose.position,pose.rotation);
                    cam.fieldOfView=fov;
                    HDCamera.GetOrCreate(cam).Reset();
                    walker.enabled=enabledBefore;
                }
            }

            yield return AtRear(mesa);
            yield return Press(mesa,KeyCode.E);
            Check(mesa.Locked && mesa.TrunkClosed && !mesa.TransferCargo(true),"locked Mesa requires the key ring");
            if(failed)yield break;
            yield return Place(-.41f,-1.23f,0);
            TakeKeys=true;
            yield return null;
            TakeKeys=false;
            yield return Hold(Vector2.zero,1);
            Check(walker.Keys.Owned,"Walter collects the keys");
            if(failed)yield break;
            walker.Keys.Pocket();
            yield return AtRear(mesa);
            yield return Gate(mesa,true);
            if(failed)yield break;
            Check(walker.Cash.TakeOut(20),"select only part of wallet cash");
            yield return Press(mesa,KeyCode.X);
            yield return Press(mesa,KeyCode.C);
            Check(Stowed(mesa,20) && !walker.Cash.InHand && walter.Cash+jesse.Cash==total-20,
                "Mesa contains the selected cash and original revolver");
            if(failed)yield break;
            yield return Snap("CargoMesaOpen");
            yield return Detail(mesa,"CargoMesaItems");
            yield return Gate(mesa,false);
            yield return Press(mesa,KeyCode.C);
            yield return Press(mesa,KeyCode.X);
            Check(Stowed(mesa,20),"closed cargo rejects both transfer keys");
            if(failed)yield break;
            yield return Snap("CargoMesaClosed");
            yield return Gate(mesa,true);
            if(failed)yield break;

            var state=ReadAfterWrite(SaveBook.Automatic);
            if(state==null)yield break;
            Check(state.Valid() && state.mesa.trunk.open && state.mesa.trunk.gun && !state.camino.trunk.gun,
                "valid snapshot with gun in exactly one vehicle");
            if(failed)yield break;
            state.camino.trunk.gun=true;
            Check(!state.Valid(),"reject duplicate gun in saved cargo");
            state.camino.trunk.gun=false;
            yield return Press(mesa,KeyCode.C);
            yield return Press(mesa,KeyCode.X);
            Check(gun.OwnedBy(false) && actor.Revolver==original && walter.Cash+jesse.Cash==total,"unload before restoring");
            yield return Gate(mesa,false);
            if(failed)yield break;
            menu.RestoreGame(state);
            yield return Hold(Vector2.zero,.25f);
            Check(mesa.TrunkOpen && Stowed(mesa,20) && walter.Cash+jesse.Cash==total-20,"restore open Mesa, wallet, props and ammo");
            if(failed)yield break;

            Check(cast.SwitchTo(true),"switch to Jesse");
            yield return AtRear(mesa);
            yield return Press(mesa,KeyCode.C);
            Check(gun.OwnedBy(true) && actor.Revolver==original && mesa.TrunkCash==20,
                "Jesse takes the same gun and leaves the cash");
            yield return Gate(mesa,false);
            if(failed)yield break;
            yield return AtRear(pickup);
            yield return Gate(pickup,true);
            if(failed)yield break;
            int deposit=jesse.Cash;
            yield return Press(pickup,KeyCode.X);
            yield return Press(pickup,KeyCode.C);
            Check(Stowed(pickup,deposit) && !mesa.HoldsGun && mesa.TrunkCash==20 && jesse.Cash==0,
                "independent pickup storage uses Jesse's wallet");
            if(failed)yield break;
            yield return Snap("CargoElCaminoOpen");
            yield return Detail(pickup,"CargoElCaminoItems");
            yield return Gate(pickup,false);
            yield return Snap("CargoElCaminoClosed");
            var closed=ReadAfterWrite(SaveBook.Automatic+1);
            if(closed==null)yield break;
            Check(!closed.camino.trunk.open && closed.camino.trunk.gun && !closed.mesa.trunk.gun &&
                closed.camino.trunk.cash==deposit && closed.mesa.trunk.cash==20,"closed pickup and independent Mesa contents on disk");
            yield return Gate(pickup,true);
            yield return Press(pickup,KeyCode.X);
            yield return Press(pickup,KeyCode.C);
            Check(!pickup.HoldsGun && !mesa.HoldsGun && gun.OwnedBy(true) && original==actor.Revolver &&
                gun.Loaded==loaded && gun.Reserve==reserve && jesse.Cash==deposit &&
                walter.Cash+jesse.Cash+mesa.TrunkCash+pickup.TrunkCash==total,"no duplicated cash, weapon or ammunition");
            yield return Gate(pickup,false);
            if(failed)yield break;
            menu.RestoreGame(closed);
            yield return Hold(Vector2.zero,.25f);
            Check(cast.IsJesse && pickup.TrunkClosed && Stowed(pickup,deposit) && !mesa.HoldsGun &&
                mesa.TrunkCash==20 && jesse.Cash==0,"restore Jesse's closed pickup and separate Mesa contents");
        }
    }
}
