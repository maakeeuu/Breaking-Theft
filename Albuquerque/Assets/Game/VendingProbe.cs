using System.Collections;
using System.Linq;
using UnityEngine;

namespace ABQ
{
    public sealed partial class Probe
    {
        IEnumerator VendingKey(){UseHatch=true;yield return null;UseHatch=false;}
        IEnumerator VendingPlace(Vector3 at,float yaw)
        {
            bool hit=Physics.Raycast(at+Vector3.up*1.25f,Vector3.down,out var floor,2.4f,1,QueryTriggerInteraction.Ignore);
            Check(hit,"Vending actual walkway support "+at);
            if(!hit)yield break;
            yield return Place(at.x,at.z,yaw,floor.point.y);
        }
        IEnumerator VendingOnly()
        {
            var v=walker.Vending;var cast=GetComponent<Cast>();var motor=GetComponent<CharacterController>();var motion=GetComponent<WalterMotion>();
            var machines=v.Machines.OrderBy(m=>m.Root.parent.name=="Sol Mesa"?0:1).ThenBy(m=>Vector3.Distance(m.Root.position,new Vector3(110,0,0))).ToArray();
            Check(machines.Length==9&&FindObjectsByType<Transform>(FindObjectsInactive.Include).Count(t=>t.name=="Working drink vending machine")==9,
                "all nine existing vending cabinets upgraded, no duplicate cabinets");
            Check(machines.Count(m=>m.Root.parent.name=="Sol Mesa")==8&&machines.Count(m=>m.Root.parent.name=="A1A Car Wash site")==1,
                "eight existing Sol Mesa and one existing A1A lobby cabinet");
            if(machines.Length!=9){Application.Quit(1);yield break;}
            // Both actors at the near station and A1A; all other existing
            // cabinets exercised through the real player's E input once.
            var route=machines.Concat(new[]{machines[0],machines[8]}).ToArray();
            for(int i=0;i<route.Length;i++)
            {
                var m=route[i];bool j=i%2==1;
                if(i==9)j=true;if(i==10)j=!((8%2)==1);
                string name=(j?"Jesse":"Walter")+" #"+i+" "+m.Root.parent.name+" "+m.Root.position;
                if(cast.IsJesse!=j){Check(cast.SwitchTo(j),"hero switch "+name);yield return Hold(Vector2.zero,1.3f);}
                Check(cast.IsJesse==j,"correct vending actor "+name);
                var account=walker.menu.Ledger.For(j);int cash=account.Cash,bank=account.Bank,oldLitter=m.LitterCount;
                float yaw=m.Root.eulerAngles.y;
                yield return VendingPlace(m.Stance-m.Root.forward*.70f,yaw);
                walker.SetOrbit(yaw,10,1.9f);
                float y=transform.position.y,maxY=0;
                for(float t=0;t<2.1f&&!m.CanReach(transform.position);t+=Step){
                    InputVector=Vector2.up;yield return null;maxY=Mathf.Max(maxY,Mathf.Abs(transform.position.y-y));y=transform.position.y;
                }
                yield return Hold(Vector2.zero,.20f);
                Check(m.CanReach(transform.position)&&motor.isGrounded&&maxY<.06f,"real walk to cabinet "+name+" maxDY="+maxY.ToString("F4"));
                if(!m.CanReach(transform.position)){Application.Quit(1);yield break;}
                if(i==0)
                {
                    bool emptied=walker.menu.Ledger.SpendCash(j,cash,"QA balance");
                    Check(emptied&&account.Cash==0,"QA wallet insufficient-cash arrangement");
                    yield return VendingKey();yield return Hold(Vector2.zero,.20f);
                    Check(m.Cycle.Phase==VendingPhase.Idle&&m.Product==null&&account.Cash==0&&account.Bank==bank,"insufficient cash does not dispense or use bank");
                    Check(walker.menu.Ledger.AddCash(j,cash,"QA restoration"),"restore QA wallet balance");
                }
                yield return VendingKey();
                Check(v.Machine==m&&m.Cycle.Phase==VendingPhase.Pay&&account.Cash==cash,"E begins cash insertion, debit not yet posted "+name);
                yield return Hold(Vector2.zero,.19f);yield return VendingKey(); // repeat E must be ignored
                Transform issued=null;bool delivered=false,pickup=false,opened=false,sipped=false,thrown=false;
                bool groundedAll=true,chargeOnce=true,owned=true,otherIdle=true;
                float lip=0,palm=0,dy=0;float oldY=transform.position.y;
                bool show=i==0||i==9||i==8||i==10,photoOpen=false,photoSip=false,photoPick=false;
                for(float t=0;t<13;t+=Step)
                {
                    var phase=m.Cycle.Phase;var can=m.Product;
                    if(can&&!issued)issued=can;
                    if(can&&issued&&can!=issued)owned=false;
                    chargeOnce&=account.Cash>=cash-1&&account.Bank==bank;
                    otherIdle&=machines.All(o=>o==m||o.Cycle.Phase==VendingPhase.Idle||o.Cycle.Phase==VendingPhase.Ready);
                    groundedAll&=motor.isGrounded;
                    dy=Mathf.Max(dy,Mathf.Abs(transform.position.y-oldY));oldY=transform.position.y;
                    delivered|=phase==VendingPhase.Deliver&&can!=null;
                    if(phase==VendingPhase.PickUp)
                    {
                        pickup=true;
                        if(show&&!photoPick&&m.Cycle.Age>.45f&&m.Cycle.Age<.65f)
                        {photoPick=true;walker.SetOrbit(yaw-50,22,1.70f);yield return CaptureActualCamera("Vending_Pickup_"+i);}
                    }
                    if(phase==VendingPhase.Drink)
                    {
                        if(motion.VendingOpen>.84f)
                        {
                            opened=true;
                            if(show&&!photoOpen){photoOpen=true;walker.SetOrbit(yaw-65,8,1.45f);yield return CaptureActualCamera("Vending_Open_"+i);}
                        }
                        if(motion.VendingSip>.995f)
                        {
                            sipped=true;lip=Mathf.Max(lip,motion.VendingLipError);palm=Mathf.Max(palm,motion.VendingPalmError);
                            if(show&&!photoSip){photoSip=true;walker.SetOrbit(yaw-90,5,1.18f);yield return CaptureActualCamera("Vending_Drink_"+i);}
                        }
                    }
                    thrown|=phase==VendingPhase.Throw;
                    if(phase==VendingPhase.Idle)break;
                    if(phase==VendingPhase.Ready)break; // an interruption is not automatic success
                    yield return null;
                }
                Check(delivered&&pickup&&opened&&sipped&&thrown,"all automatic purchase/pickup/open/drink/throw phases "+name);
                Check(chargeOnce&&owned&&otherIdle&&account.Cash==cash-1,"one cash dollar, same product, other cabinets idle "+name);
                Check(sipped&&lip<.095f&&palm<.095f,"drink lip/palm contact "+name+" lip="+lip.ToString("F4")+" palm="+palm.ToString("F4"));
                Check(groundedAll&&dy<.06f,"grounded action, no vertical jumps "+name+" maxDY="+dy.ToString("F4"));
                Check(m.Cycle.Phase==VendingPhase.Idle&&m.Product==null&&m.LastLitter==issued&&m.LitterCount==oldLitter+1&&!v.HandBusy&&!walker.menu.HandsBusy,
                    "automatic discard released same object, hands free "+name);
                if(m.Cycle.Phase!=VendingPhase.Idle){Debug.LogWarning("Vending cycle ended in "+m.Cycle.Phase+" at "+name);continue;}
                yield return Hold(Vector2.zero,1.35f);
                var dropped=m.LastLitter;var rb=dropped?dropped.GetComponent<Rigidbody>():null;
                bool support=Physics.Raycast(dropped?dropped.position+Vector3.up*.5f:m.Stance,Vector3.down,out var ground,1.2f,1,QueryTriggerInteraction.Ignore);
                Check(rb&&!rb.isKinematic&&support&&dropped.position.y-ground.point.y>=-.025f&&dropped.position.y-ground.point.y<.20f,
                    "physical discarded can rests near real ground "+name);
                walker.SetOrbit(yaw,10,2);
            }
            Check(machines.Sum(m=>m.LitterCount)==route.Length,"each cycle produced exactly one physical can");
            InputVector=Vector2.zero;UseHatch=false;
            Debug.Log("VENDING QA COMPLETE. Passed = "+(!failed));Application.Quit(failed?1:0);
        }
    }
}
