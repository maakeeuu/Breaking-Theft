using System.Collections;
using System.Linq;
using UnityEngine;

namespace ABQ
{
    public sealed partial class Probe
    {
        IEnumerator VendingKey(bool drop=false)
        {
            if(drop)walker.TestDropDrink=true;else UseHatch=true;
            yield return null;UseHatch=false;walker.TestDropDrink=false;
        }
        IEnumerator VendingWait(VendingPhase phase,float timeout,string message)
        {
            for(float t=0;t<timeout && walker.Vending.Phase!=phase;t+=Step)yield return null;
            Check(walker.Vending.Phase==phase,message+" actual="+walker.Vending.Phase);
        }
        IEnumerator VendingPlace(Vector3 at)
        {
            bool hit=Physics.Raycast(at+Vector3.up*1.25f,Vector3.down,out var floor,2.4f,1,QueryTriggerInteraction.Ignore);
            Check(hit,"Vending actual walkway support "+at);
            if(!hit)yield break;
            yield return Place(at.x,at.z,0,floor.point.y);
        }
        IEnumerator VendingPhoto(VendingMachine machine,string name)
        {
            var cam=walker.view;var live=cam.transform;var oldPos=live.position;var oldRot=live.rotation;float fov=cam.fieldOfView;int mask=cam.cullingMask;
            walker.enabled=false;CapturingHead=true;
            try
            {
                cam.fieldOfView=51;cam.cullingMask=mask&~(1<<8);
                var eye=machine.Root.TransformPoint(-.56f,.90f,-1.55f);
                var target=machine.Root.TransformPoint(-.04f,.68f,-.10f);
                live.SetPositionAndRotation(eye,Quaternion.LookRotation(target-eye));
                yield return CaptureActualCamera(name);
            }
            finally
            {
                CapturingHead=false;live.SetPositionAndRotation(oldPos,oldRot);cam.fieldOfView=fov;cam.cullingMask=mask;walker.enabled=true;
            }
        }
        IEnumerator VendingOnly()
        {
            var v=walker.Vending;var machine=v?.Machine;var cast=GetComponent<Cast>();var motor=GetComponent<CharacterController>();var motion=GetComponent<WalterMotion>();
            Check(machine!=null,"existing storefront selected for functional vending");
            if(machine==null){Application.Quit(1);yield break;}
            Check(FindObjectsByType<Transform>(FindObjectsInactive.Include).Count(t=>t.name=="Working drink vending machine")==1,
                "only one existing cabinet upgraded across all four stations");
            Check(Vector3.Distance(machine.Root.parent.position,new Vector3(110,-.039f,-.7f))<.025f,
                "near Walter first Sol Mesa, other cabinets untouched");
            Vector3 near=machine.Stance;
            yield return VendingPlace(machine.Root.parent.TransformPoint(-10.854f,0,5.79f));
            var current=walker.menu.Ledger.For(cast.IsJesse);
            int distantCash=current.Cash;yield return VendingKey();yield return Hold(Vector2.zero,.25f);
            Check(v.Phase==VendingPhase.Idle&&current.Cash==distantCash,"decorative opposite cabinet cannot debit");
            for(int hero=0;hero<2;hero++)
            {
                bool j=hero==1;string name=j?"Jesse":"Walter";
                if(cast.IsJesse!=j){Check(cast.SwitchTo(j),"hero switch "+name);yield return Hold(Vector2.zero,1.3f);}
                Check(cast.IsJesse==j,"correct vending actor "+name);
                var account=walker.menu.Ledger.For(j);int cash=account.Cash,bank=account.Bank;
                yield return VendingPlace(near-Vector3.forward*.85f);
                walker.SetOrbit(0,10,1.9f);
                float y=transform.position.y,maxY=0;
                for(float t=0;t<2 && !machine.CanReach(transform.position);t+=Step){
                    InputVector=Vector2.up;yield return null;maxY=Mathf.Max(maxY,Mathf.Abs(transform.position.y-y));y=transform.position.y;
                }
                yield return Hold(Vector2.zero,.18f);
                Check(machine.CanReach(transform.position)&&motor.isGrounded&&maxY<.06f,"real walk to cabinet "+name+" maxDY="+maxY.ToString("F4"));
                if(hero==0)
                {
                    bool emptied=walker.menu.Ledger.SpendCash(j,cash,"QA balance");
                    Check(emptied&&account.Cash==0,"QA wallet insufficient-cash arrangement");
                    yield return VendingKey();yield return Hold(Vector2.zero,.20f);
                    Check(v.Phase==VendingPhase.Idle&&machine.Product==null&&account.Cash==0&&account.Bank==bank,"insufficient cash does not dispense or use bank");
                    Check(walker.menu.Ledger.AddCash(j,cash,"QA restoration"),"restore QA wallet balance");
                }
                yield return VendingKey();
                Check(v.Phase==VendingPhase.Pay&&account.Cash==cash,"E begins cash insertion, debit not yet posted "+name);
                yield return Hold(Vector2.zero,.19f);yield return VendingKey(); // ignored during current transaction
                yield return VendingWait(VendingPhase.Ready,3.8f,"paid can ready "+name);
                Check(account.Cash==cash-1&&account.Bank==bank&&machine.Product&&v.Phase==VendingPhase.Ready,
                    "one cash dollar, no bank, one delivered can "+name);
                if(!machine.Product){Application.Quit(1);yield break;}
                Check(Vector3.Distance(machine.Product.position,machine.Tray)<.005f,"physical can in open tray "+name);
                if(hero==0){yield return VendingPhoto(machine,"Vending_Tray");}
                var unique=machine.Product;
                yield return VendingKey();yield return VendingWait(VendingPhase.Full,3f,"actual collection "+name);
                Check(machine.Product==unique&&v.HandBusy&&account.Cash==cash-1,
                    "picked same issued object, no second debit "+name);
                if(v.Phase!=VendingPhase.Full){Application.Quit(1);yield break;}
                yield return Hold(Vector2.zero,.15f);
                Check(motion.VendingPalmError<.085f,"carried can hand contact "+name+" err="+motion.VendingPalmError.ToString("F4"));
                if(hero==0){walker.SetOrbit(-48,8,1.50f);yield return CaptureActualCamera("Vending_Held");}
                // A fixed clear sidewalk route, away from the protruding cabinet.
                // Do not count video readback time as motion; witness the actual path.
                walker.SetOrbit(0,10,2.05f);yield return Hold(Vector2.zero,.30f);
                var start=transform.position;float carryMaxDY=0,carryY=start.y;
                for(float t=0;t<2.8f&&start.x-transform.position.x<.70f;t+=Step)
                {InputVector=Vector2.left;yield return null;carryMaxDY=Mathf.Max(carryMaxDY,Mathf.Abs(transform.position.y-carryY));carryY=transform.position.y;}
                yield return Hold(Vector2.zero,.25f);
                float carryTravel=Vector3.ProjectOnPlane(start-transform.position,Vector3.up).magnitude;
                Check(start.x-transform.position.x>.62f&&motor.isGrounded&&machine.Product==unique&&motion.VendingPalmError<.1f&&carryMaxDY<.06f,
                    "can carried during real walk "+name+" travel="+carryTravel.ToString("F3")+" grounded="+motor.isGrounded+" maxDY="+carryMaxDY.ToString("F4")+" palm="+motion.VendingPalmError.ToString("F4"));
                yield return VendingKey();yield return Hold(Vector2.zero,1.02f);
                Check(v.Phase==VendingPhase.Drink&&motion.VendingLipError<.095f&&motion.VendingWeight>.95f,
                    "real drinking contact "+name+" lip error="+motion.VendingLipError.ToString("F4"));
                if(hero==0){walker.SetOrbit(transform.eulerAngles.y-90f,5,1.18f);yield return CaptureActualCamera("Vending_Drink");}
                yield return VendingWait(VendingPhase.Empty,2.5f,"drink ends empty "+name);
                yield return VendingKey();yield return Hold(Vector2.zero,.15f);
                Check(v.Phase==VendingPhase.Empty&&account.Cash==cash-1,"empty cannot drink or debit twice "+name);
                yield return VendingKey(true);yield return VendingWait(VendingPhase.Idle,2,"discard returns idle "+name);
                Check(machine.Product==null&&machine.LastLitter==unique&&!v.HandBusy&&!walker.menu.HandsBusy,
                    "discard released same object, hands free "+name);
                yield return Hold(Vector2.zero,1.35f);
                var dropped=machine.LastLitter;var rb=dropped?dropped.GetComponent<Rigidbody>():null;
                bool grounded=Physics.Raycast(dropped?dropped.position+Vector3.up*.5f:near,Vector3.down,out var ground,1.2f,1,QueryTriggerInteraction.Ignore);
                Check(rb&&!rb.isKinematic&&grounded&&dropped.position.y-ground.point.y>=-.025f&&dropped.position.y-ground.point.y<.20f,
                    "physical discarded can rests near real ground "+name);
                if(hero==0){walker.SetOrbit(55,38,1.68f);yield return CaptureActualCamera("Vending_Dropped");}
                walker.SetOrbit(0,10,2);
            }
            Check(machine.LitterCount==2,"two cycles produced exactly two physical cans");
            InputVector=Vector2.zero;UseHatch=false;walker.TestDropDrink=false;
            Debug.Log("VENDING QA COMPLETE. Passed = "+(!failed));Application.Quit(failed?1:0);
        }
    }
}