using System.Collections;
using UnityEngine;

namespace ABQ
{
    public sealed partial class Probe
    {
        // Fresh -abqTest -abqCar -abqHandling, after the ordinary street turn.
        // Positions/speeds/headings are measured, never set. All motion goes
        // through the normal steering, pedal, suspension and collision path.
        IEnumerator DesertHandling(Car car)
        {
            car.TestBrake=false;
            try
            {
                for(float t=0;t<40 && car.Position.x<125;t+=Step)
                {
                    float wanted=90+Mathf.Clamp((car.Position.z+22.9f)*4,-14,14);
                    float steer=Mathf.Clamp(Mathf.DeltaAngle(car.Heading,wanted)*.075f,-1,1);
                    InputVector=new Vector2(steer,car.Speed<10?1:0);
                    yield return null;
                }
                car.TestBrake=true;yield return Hold(Vector2.zero,3);
                Check(car.Position.x>=125 && car.Speed==0 && car.Seated && car.Condition==1,
                    "handling staged at rest beyond the authored street without damage");
                if(failed)yield break;

                car.TestBrake=false;
                for(float t=0;t<3 && car.Speed<4;t+=Step){InputVector=Vector2.up;yield return null;}
                float low=car.Heading;
                yield return Hold(Vector2.right,.60f);
                float lowTurn=Mathf.DeltaAngle(low,car.Heading);
                yield return Hold(Vector2.zero,.8f);
                Check(car.Speed>1f && lowTurn>12 && lowTurn<36 && car.Condition==1,
                    $"parking-speed curve keeps ordinary turn radius, yaw={lowTurn:F2}");
                car.TestBrake=true;yield return Hold(Vector2.zero,1.8f);
                Check(car.Speed==0,"normal low-speed handbrake stop");
                car.TestBrake=false;
                for(float t=0;t<50 && car.Speed<25;t+=Step){InputVector=Vector2.up;yield return null;}
                Check(car.Speed>=24.95f && car.Speed<25.5f && car.Condition==1,"ordinary pedal reaches 90 km/h without collision");
                if(failed)yield break;

                // Corner from a neutral steering wheel: held right, unwind,
                // hold left, unwind. No extra throttle after the approach.
                float initial=car.Speed;
                float start=car.Heading;
                float fastTurn=0,peakYaw=0,travel=0,elapsed=0;
                for(float t=0;t<1.10f;t+=Step)
                {
                    float previous=car.Heading;Vector3 at=car.Position;
                    InputVector=Vector2.right;yield return null;
                    peakYaw=Mathf.Max(peakYaw,Mathf.Abs(Mathf.DeltaAngle(previous,car.Heading))/Mathf.Max(.001f,Step));
                    travel+=Vector3.Distance(at,car.Position);elapsed+=Step;
                }
                InputVector=Vector2.zero;
                fastTurn=Mathf.DeltaAngle(start,car.Heading);
                float afterTurn=car.Heading;
                Debug.Log($"ABQ HANDLING full right: v0={initial*3.6f:F2} yaw={fastTurn:F2} peak={peakYaw:F2} travel={travel:F2} t={elapsed:F2}");
                Check(fastTurn>23f && fastTurn<36f && peakYaw<35f && travel>22f && car.Speed<initial &&
                    car.Speed>21 && car.Condition==1 && car.Seated,
                    "90 km/h corner authority without snap, speed boost or sideways spin");
                yield return Shot("MesaHandlingCorner");
                yield return Hold(Vector2.zero,.85f);
                float unwind=Mathf.DeltaAngle(afterTurn,car.Heading);
                float settled=car.Heading;
                yield return Hold(Vector2.zero,.75f);
                float neutral=Mathf.Abs(Mathf.DeltaAngle(settled,car.Heading));
                Check(unwind>1f && unwind<12f && neutral<.20f,"progressive steering release settles to straight travel");
                float beforeLeft=car.Heading;
                yield return Hold(Vector2.left,.9f);
                float left=-Mathf.DeltaAngle(beforeLeft,car.Heading);
                Check(left>16f && left<34f && car.Condition==1,"opposite corner retains responsive, symmetric steering");
                yield return Hold(Vector2.zero,.75f);
                float beforeBrake=car.Speed;
                yield return Hold(Vector2.down,.65f);
                Check(car.Speed>0 && car.Speed<beforeBrake-3,"service brake still reduces speed without immediate reverse");
                car.TestBrake=true;
                yield return Hold(Vector2.zero,5f);
                Check(car.Speed==0 && car.Handbrake && car.Seated && car.Condition==1 &&
                    car.AlignmentPull==0 && car.PunctureMask==0 && !car.HoodLeaking,
                    "handbrake finishes normal stop with no spurious damage");
                Debug.Log($"ABQ HANDLING low={lowTurn:F2} right={fastTurn:F2} release={unwind:F2} neutral={neutral:F3} left={left:F2}");
            }
            finally{InputVector=Vector2.zero;car.TestBrake=false;}
        }
    }
}
