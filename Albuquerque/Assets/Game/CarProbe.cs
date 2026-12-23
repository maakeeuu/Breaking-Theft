using System.Collections;
using UnityEngine;

namespace ABQ
{
    public sealed partial class Probe
    {
        internal static bool TakeKeys;
        IEnumerator CarOnly()
        {
            var car=walker.Car;
            var menu=walker.menu;
            var body=GetComponent<CharacterController>();
            IEnumerator Tap(KeyCode key)
            {
                UseHatch=key==KeyCode.E;
                car.TestKey=key;
                yield return null;
                UseHatch=false;
                car.TestKey=KeyCode.None;
            }
            void Finish()
            {
                Debug.Log($"ABQ CAR complete. Passed = {!failed}");
                Application.Quit(failed?1:0);
            }

            yield return Place(9.54f,-16.03f,-13);
            walker.SetOrbit(-13,7,2.4f);
            yield return Hold(Vector2.zero,.58f);
            yield return Shot("MesaParking");
            // Include an unobstructed view for comparing the body and lights to the reference.
            walker.SetOrbit(-56,6,2.38f);
            yield return Hold(Vector2.zero,.21f);
            yield return Shot("MesaFrontGame");
            yield return Place(8.92f,-12.67f,-90);
            yield return Tap(KeyCode.E);
            Check(!car.Occupied && car.Locked,"Mesa requires keys");
            yield return Place(-.41f,-1.23f,0);
            TakeKeys=true;
            yield return null;
            TakeKeys=false;
            yield return Hold(Vector2.zero,1);
            Check(walker.Keys.Owned,"keys collected from the table");
            if(!walker.Keys.Owned){Finish();yield break;}
            walker.Keys.Pocket();
            yield return Place(8.92f,-12.67f,-90);
            walker.SetOrbit(-90,10,2.38f);
            yield return Tap(KeyCode.U);
            Check(!car.Locked && car.LeftBlink && car.RightBlink,"remote unlock flashes both indicators");
            yield return Tap(KeyCode.U);
            Check(car.Locked,"remote lock");
            yield return Tap(KeyCode.E);
            yield return Hold(Vector2.zero,.62f);
            yield return Shot("MesaDoor");
            yield return Hold(Vector2.zero,1.12f);
            Check(car.Seated && !body.enabled && menu.HandsBusy && !car.Locked,"entry and seat");
            if(!car.Seated){Finish();yield break;}
            yield return Tap(KeyCode.I);
            yield return Hold(Vector2.zero,.7f);
            Check(car.Running && car.Rpm>650 && car.Speed==0,"ignition at rest");
            yield return Shot("MesaChase");
            yield return Tap(KeyCode.C);
            yield return Hold(Vector2.zero,.28f);
            Check(car.Inside,"cockpit camera");
            yield return Shot("MesaDriver");
            yield return Tap(KeyCode.C);
            yield return Tap(KeyCode.Q);
            Check(car.LeftBlink && !car.RightBlink,"left indicator");
            yield return Hold(Vector2.up,1.25f);
            Check(car.Speed>2 && car.Position.z< -13.7f,"progressive acceleration");
            yield return Tap(KeyCode.E);
            Check(car.Seated,"cannot leave a moving car");
            Vector3 stop=car.Position;
            menu.SetPaused(true);
            yield return new WaitForSecondsRealtime(.19f);
            Check(stop==car.Position,"pause holds car");
            menu.SetPaused(false);
            for(float t=0;t<3 && car.Position.z> -18.54f;t+=Step)
            {
                InputVector=car.Speed<4.2f?Vector2.up:Vector2.zero;
                yield return null;
            }
            Check(car.Position.z< -18.46f,"driveway to asphalt");
            for(float t=0;t<3.6f && car.Heading>102;t+=Step)
            {
                InputVector=new Vector2(-1,car.Speed<3.9f?1:0);
                yield return null;
            }
            InputVector=Vector2.zero;
            yield return Tap(KeyCode.C);
            yield return Shot("MesaTurn");
            yield return Tap(KeyCode.C);
            yield return Hold(Vector2.up,.84f);
            Debug.Log($"ABQ CAR corner {car.Position} yaw {car.Heading} speed {car.Speed}");
            Check(Mathf.Abs(car.Heading-90)<15 && car.Position.x>12 && car.Speed>4,"turn and unwind on street");
            Check(!car.LeftBlink,"indicator cancelled");
            InputVector=Vector2.zero;
            yield return Shot("MesaRoad");
            car.TestBrake=true;
            yield return Hold(Vector2.zero,1.6f);
            Check(car.Speed==0 && car.Handbrake,"parking brake");
            car.TestBrake=false;
            yield return Hold(Vector2.down,.19f);
            Check(car.Speed==0,"brake to reverse interlock");
            yield return Hold(Vector2.down,1.1f);
            Check(car.Gear=="R" && car.Speed< -1.2f,"reverse");
            yield return Hold(Vector2.up,.61f);
            yield return Hold(Vector2.zero,.38f);
            menu.Clock.SkipTo(menu.Clock.Now.Date.AddHours(23));
            yield return Hold(Vector2.zero,.55f);
            Check(car.Lights,"automatic night lights");
            yield return Tap(KeyCode.L);
            Check(!car.Lights,"manual light override");
            yield return Tap(KeyCode.L);
            yield return Tap(KeyCode.X);
            Check(car.LeftBlink && car.RightBlink,"hazards");
            yield return Shot("MesaNight");
            yield return Tap(KeyCode.C);
            yield return Hold(Vector2.zero,.22f);
            yield return Shot("MesaNightDrive");
            yield return Tap(KeyCode.E);
            yield return Hold(Vector2.zero,1.9f);
            Check(!car.Occupied && !car.Running && !car.Lights && !menu.HandsBusy &&
                body.enabled && body.isGrounded && walker.Keys.Owned,"exit onto road with keys");
            yield return Shot("MesaExit");
            yield return Tap(KeyCode.U);
            Check(car.Locked,"park and relock");
            Finish();
        }
    }
}
