using System.Collections;
using UnityEngine;

namespace ABQ
{
    public sealed partial class Probe
    {
        // Opt-in, full normal input path. No synthetic speed, collision, damage or ragdoll calls.
        IEnumerator VehicleEjection(Car car,bool crash)
        {
            var health=walker.Health;
            var body=GetComponent<CharacterController>();
            var menu=walker.menu;
            var tumble=walker.Fall;
            GameObject pole=null;
            Vector3 Forward()=>Quaternion.Euler(0,car.Heading,0)*Vector3.forward;
            IEnumerator TapDoor()
            {
                UseHatch=true;
                yield return null;
                UseHatch=false;
            }
            IEnumerator Accelerate(float target)
            {
                car.TestBrake=false;
                for(float t=0;t<80 && car.Seated && car.Speed<target;t+=Step)
                {InputVector=Vector2.up;yield return null;}
                InputVector=Vector2.zero;
                Check(car.Seated && car.Speed>=target && car.Condition==1,
                    $"unobstructed acceleration to {target:F1} m/s (actual {car.Speed:F1})");
            }
            // Avatar placement is just the existing QA staging helper; boarding is still E,
            // real keys, seat animation and ignition. Never teleport the Mesa itself.
            IEnumerator BoardStopped()
            {
                Vector3 side=Quaternion.Euler(0,car.Heading,0)*new Vector3(-1.47f,0,.15f);
                Vector3 door=car.Position+side;
                yield return Place(door.x,door.z,car.Heading+90,Street.Height(door));
                yield return TapDoor();
                yield return Hold(Vector2.zero,1.9f);
                Check(car.Seated && !body.enabled && menu.HandsBusy,"return to stopped Mesa with retained keys");
                if(!car.Seated)yield break;
                car.TestKey=KeyCode.I;
                yield return null;
                car.TestKey=KeyCode.None;
                yield return Hold(Vector2.zero,.7f);
                Check(car.Running && car.Speed==0,"restart Mesa after returning to seat");
            }
            IEnumerator ObserveFall(Vector3 forward,float approach,string label,bool pause)
            {
                Check(tumble.Active && !car.Occupied && !body.enabled && menu.HandsBusy,
                    label+" leaves the seat and suspends ordinary controls");
                if(!tumble.Active)yield break;
                var physical=GameObject.Find("Driver tumble");
                var limbs=physical?physical.GetComponentsInChildren<Rigidbody>():System.Array.Empty<Rigidbody>();
                Check(tumble.PartCount>=8 && limbs.Length==tumble.PartCount &&
                      physical.GetComponentsInChildren<CharacterJoint>().Length>=7 &&
                      System.Array.TrueForAll(limbs,b=>!b.isKinematic && b.useGravity),
                    label+" launches an articulated dynamic body, not a canned animation");
                Check(Vector3.Dot(tumble.LastLaunch,forward)>approach*.8f && tumble.LastLaunch.y>0,
                    label+" preserves forward momentum and lifts the body");
                yield return Shot(label+"Launch");
                if(pause && !health.Dead && tumble.Active)
                {
                    menu.SetPaused(true);
                    try
                    {
                        // Wait one frame for interpolation to catch up before recording.
                        yield return null;
                        Vector3 held=tumble.Focus, heldCar=car.Position;
                        int heldHealth=health.Hp;
                        yield return new WaitForSecondsRealtime(.3f);
                        Check(tumble.Active && Vector3.Distance(held,tumble.Focus)<.025f &&
                              Vector3.Distance(heldCar,car.Position)<.025f && health.Hp==heldHealth,
                            "pause freezes tumble, abandoned vehicle and injury");
                    }
                    finally {menu.SetPaused(false);}
                }
                if(!tumble.Active || limbs.Length==0)yield break;
                Vector3 origin=tumble.Focus;
                Quaternion initial=limbs[0].rotation;
                float travel=0,roll=0;
                for(float t=0;t<.55f && tumble.Active;t+=Step)
                {
                    yield return null;
                    if(!tumble.Active)break;
                    travel=Mathf.Max(travel,Vector3.Dot(tumble.Focus-origin,forward));
                    roll=Mathf.Max(roll,Quaternion.Angle(initial,limbs[0].rotation));
                }
                Check(travel>.18f && roll>8,label+" physical forward travel and tumble");
                if(tumble.Active)
                {
                    Vector3 sight=tumble.Focus-walker.view.transform.position;
                    Check(sight.sqrMagnitude>.01f && Vector3.Dot(sight.normalized,walker.view.transform.forward)>.75f,
                        label+" camera follows the fallen character");
                    yield return Shot(label+"Tumble");
                }
                Debug.Log($"ABQ EJECTION {label} approach={approach:F2} launch={tumble.LastLaunch} travel={travel:F2} roll={roll:F1} hp={health.Hp}");
            }
            IEnumerator FatalOutcome(string label,int cashBefore)
            {
                for(float t=0;t<6 && !health.Dead && tumble.Active;t+=Step)yield return null;
                Check(health.Dead && !health.Drowned && health.Hp==0 && tumble.Active && !car.Occupied,
                    label+" fatal trauma uses the normal death path with the ragdoll still present");
                if(!health.Dead)yield break;
                int expectedFee=Mathf.Min(200,Mathf.CeilToInt(cashBefore*.1f));
                var ledger=menu.Ledger.For(GetComponent<Cast>().IsJesse);
                Check(health.Fee==expectedFee && ledger.Cash==cashBefore-expectedFee,
                    label+" death fee charged once");
                yield return Shot(label+"Death");
                for(float t=0;t<15 && (health.Dead || tumble.Active);t+=Step)yield return null;
                yield return Hold(Vector2.zero,.36f);
                Check(!health.Dead && health.Hp==health.Max && !tumble.Active && tumble.PartCount==0 &&
                      !GameObject.Find("Driver tumble") && body.enabled && body.isGrounded &&
                      !menu.HandsBusy && !car.Occupied && Time.timeScale==1 &&
                      ledger.Cash==cashBefore-expectedFee,
                    label+" respawn clears all physics bodies, restores controls and does not repeat the fee");
                yield return Shot(label+"Respawn");
            }

            try
            {
                // Same eastbound route and steering feedback as the ordinary car and top-speed probes.
                yield return Hold(Vector2.up,1.25f);
                for(float t=0;t<4 && car.Position.z> -18.54f && car.Seated;t+=Step)
                {InputVector=new Vector2(0,car.Speed<4.2f?1:0);yield return null;}
                for(float t=0;t<4.5f && car.Heading>102 && car.Seated;t+=Step)
                {InputVector=new Vector2(-1,car.Speed<3.9f?1:0);yield return null;}
                yield return Hold(Vector2.up,.84f);
                Check(car.Seated && Mathf.Abs(car.Heading-90)<15 && car.Position.x>12 &&
                      car.Condition==1,"ejection route reaches the street without a collision");
                if(failed)yield break;
                for(float t=0;t<45 && car.Position.x<125 && car.Seated;t+=Step)
                {
                    float yaw=90+Mathf.Clamp((car.Position.z+22.9f)*4,-14,14);
                    float turn=Mathf.Clamp(Mathf.DeltaAngle(car.Heading,yaw)*.075f,-1,1);
                    InputVector=new Vector2(turn,car.Speed<10?1:0);
                    yield return null;
                }
                car.TestBrake=true;
                yield return Hold(Vector2.zero,3);
                Check(car.Seated && car.Running && car.Position.x>=125 && car.Speed==0 && car.Condition==1,
                    "ejection route staged safely on open desert");
                if(failed)yield break;

                if(!crash)
                {
                    yield return Accelerate(7.5f);
                    if(failed)yield break;
                    float approach=car.Speed;
                    int hp=health.Hp;
                    Vector3 forward=Forward(), exitPoint=car.Position;
                    yield return TapDoor();
                    yield return ObserveFall(forward,approach,"MesaMovingExit",true);
                    if(failed)yield break;
                    for(float t=0;t<25 && (tumble.Active || Mathf.Abs(car.Speed)>.03f);t+=Step)yield return null;
                    yield return Hold(Vector2.zero,.4f);
                    Check(!health.Dead && health.Hp<hp && health.Hp>0 &&
                          !tumble.Active && tumble.PartCount==0 && body.enabled && body.isGrounded &&
                          !menu.HandsBusy && car.Speed==0 && Vector3.Dot(car.Position-exitPoint,forward)>.5f,
                        "moderate moving exit injures but recovers; abandoned car coasts independently then stops");
                    if(failed)yield break;
                    yield return Shot("MesaMovingExitRecovered");
                    yield return BoardStopped();
                    if(failed)yield break;
                    int recoveredHp=health.Hp;
                    yield return TapDoor();
                    yield return Hold(Vector2.zero,1.95f);
                    Check(!car.Occupied && !tumble.Active && body.enabled && body.isGrounded &&
                          health.Hp==recoveredHp && !menu.HandsBusy,"parked exit remains normal and harmless");
                    if(failed)yield break;
                    yield return BoardStopped();
                    if(failed)yield break;
                }

                // Severe jump or impact starts from ordinary throttle on the open desert.
                yield return Accelerate(25f);
                if(failed)yield break;
                Vector3 facing=Forward();
                float severeSpeed=car.Speed;
                int cash=menu.Ledger.For(GetComponent<Cast>().IsJesse).Cash;
                string name=crash?"MesaCrashEjection":"MesaFastExit";
                if(crash)
                {
                    // A visible, opt-in narrow pole makes the actual collision deterministic.
                    // The normal layer-0 collider is detected by Street.BlocksCar.
                    pole=GameObject.CreatePrimitive(PrimitiveType.Cube);
                    pole.name="QA ejection pole";
                    pole.layer=0;
                    pole.transform.SetPositionAndRotation(car.Position+facing*12f+Vector3.up*2.6f,
                        Quaternion.Euler(0,car.Heading,0));
                    pole.transform.localScale=new Vector3(.34f,5.2f,.34f);
                    pole.GetComponent<Renderer>().sharedMaterial=
                        GameObject.Find("Backyard__YSand").GetComponent<Renderer>().sharedMaterial;
                    Physics.SyncTransforms();
                    InputVector=Vector2.up;
                    yield return Shot("MesaCrashPole");
                    for(float t=0;t<4 && car.Seated && car.Condition==1;t+=Step)
                    {severeSpeed=Mathf.Max(severeSpeed,car.Speed);yield return null;}
                    InputVector=Vector2.zero;
                    var nose=car.Position+facing*2.27f+Vector3.up*.8f;
                    bool realHit=Vector3.Distance(pole.GetComponent<Collider>().ClosestPoint(nose),nose)<.45f;
                    Check(severeSpeed>=Car.EjectClosing && car.Condition<1 && car.Speed==0 &&
                          car.DentedParts>0 && realHit && !car.Occupied && tumble.Active,
                        "strong physical pole impact stops/damages car and ejects driver without E");
                }
                else yield return TapDoor();
                yield return ObserveFall(facing,severeSpeed,name,false);
                if(failed)yield break;
                yield return FatalOutcome(name,cash);
            }
            finally
            {
                UseHatch=false;InputVector=Vector2.zero;car.TestKey=KeyCode.None;car.TestBrake=false;
                if(pole)Destroy(pole);
            }
        }
    }
}
