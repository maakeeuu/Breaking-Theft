$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$path=Join-Path $root 'Albuquerque/Assets/Game/VendingCycle.cs'
if(!(Test-Path -LiteralPath $path)){throw 'RED: vending lifecycle is missing'}
$code=Get-Content -LiteralPath $path -Raw
$test=@"
public static class VendingContract {
 static void Check(bool ok,string id){if(!ok)throw new System.Exception(id);}
 public static void Run(){
  var x=new ABQ.VendingCycle();int cash=3, debits=0;
  System.Func<bool> debit=()=>{if(cash<1)return false;cash--;debits++;return true;};
  Check(!x.BeginPurchase(0)&&x.Phase==ABQ.VendingPhase.Idle,"no cash");
  Check(x.BeginPurchase(cash)&&!x.BeginPurchase(cash),"purchase only from idle");
  Check(x.Interrupt()==ABQ.VendingPhase.Idle && cash==3,"cancel before payment");
  Check(x.BeginPurchase(cash)&&x.CommitPurchase(debit)&&!x.CommitPurchase(debit)&&cash==2&&debits==1,"one debit only");
  Check(x.Interrupt()==ABQ.VendingPhase.Ready,"paid product stays available on interrupt");
  Check(!x.BeginPurchase(cash)&&x.BeginPickup()&&x.Interrupt()==ABQ.VendingPhase.Ready,"no duplicate while tray occupied");
  Check(x.BeginPickup()&&x.FinishPickup()&&x.Phase==ABQ.VendingPhase.Drink,"pickup automatically starts drink");
  Check(x.FinishDrink()&&!x.FinishDrink()&&x.Phase==ABQ.VendingPhase.Throw,"drink automatically starts discard");
  Check(x.FinishThrow()&&x.Phase==ABQ.VendingPhase.Idle,"discard empty automatically");
  Check(x.BeginPurchase(cash)&&x.CommitPurchase(debit)&&x.FinishDelivery()&&x.BeginPickup()&&x.FinishPickup(),"second purchase");
  Check(x.Interrupt()==ABQ.VendingPhase.Idle && cash==1 && debits==2,"held item cleared on interruption, no double debit");
  Check(x.BeginPurchase(cash)&&!x.CommitPurchase(()=>false)&&x.Phase==ABQ.VendingPhase.Idle,"ledger refuses, no product");
  System.Console.WriteLine("VENDING CONTRACT: PASS");
 }
}
"@
Add-Type -TypeDefinition ($code+[Environment]::NewLine+$test)
[VendingContract]::Run()