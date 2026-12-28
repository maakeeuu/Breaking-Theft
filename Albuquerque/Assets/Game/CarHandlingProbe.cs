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

            // Sweep a real quarter corner, initially straight at the requested
            // approach speed. No brakes in the turn. Use a held or released W
            // like a player; release A/D just before the target, let yaw settle.
            IEnumerator Quarter(string label,float targetSpeed,int side,bool powered)
            {
                car.TestBrake=false;
                for(float t=0;t<45 && car.Speed<targetSpeed;t+=Step)
                { InputVector=Vector2.up;yield return null; }
                float initial=car.Speed;
                Check(initial>=targetSpeed-.08f && initial<targetSpeed+.55f &&
                    car.Seated && car.Condition==1,$"{label} normal approach at {initial*3.6f:F1} km/h");
                if(failed)yield break;

                float start=car.Heading,duration=0,travel=0,peakYaw=0,angle=0;
                Vector3 origin=car.Position;
                float pedal=powered?1:0;
                while(duration<7.5f && angle<83f)
                {
                    float prior=car.Heading;Vector3 at=car.Position;
                    InputVector=new Vector2(side,pedal);yield return null;
                    float step=Step;
                    angle=side*Mathf.DeltaAngle(start,car.Heading);
                    peakYaw=Mathf.Max(peakYaw,Mathf.Abs(Mathf.DeltaAngle(prior,car.Heading))/Mathf.Max(.001f,step));
                    travel+=Vector3.Distance(at,car.Position);duration+=step;
                }
                InputVector=new Vector2(0,pedal);
                float beforeUnwind=car.Heading, exitSpeed=car.Speed;
                float radius=travel/Mathf.Max(.01f,angle*Mathf.Deg2Rad);
                // Leave plenty of room for frame cadence, geometry and the
                // authored suspension: the timing is an envelope, not a cutscene.
                float minTime=targetSpeed<20?2.55f:4.20f,maxTime=targetSpeed<20?3.55f:6.7f;
                float minRadius=targetSpeed<20?23f:70f,maxRadius=targetSpeed<20?43f:130f;
                Debug.Log($"ABQ HANDLING {label} approach={initial*3.6f:F2} exit={exitSpeed*3.6f:F2} yaw={angle:F2} t={duration:F2} radius={radius:F2} peak={peakYaw:F2} origin={origin} end={car.Position}");
                Check(angle>=83f && duration>=minTime && duration<=maxTime &&
                    radius>minRadius && radius<maxRadius && peakYaw<(targetSpeed<20?36f:24f) &&
                    exitSpeed>initial*.81f && car.Condition==1 && car.Seated,
                    $"{label} makes a broad right angle without heavy braking, snap or spin");
                yield return Shot("MesaHandling"+label);
                yield return Hold(new Vector2(0,pedal),.8f);
                float total=side*Mathf.DeltaAngle(start,car.Heading);
                float unwind=side*Mathf.DeltaAngle(beforeUnwind,car.Heading);
                float settled=car.Heading;
                yield return Hold(Vector2.zero,.8f);
                float neutral=Mathf.Abs(Mathf.DeltaAngle(settled,car.Heading));
                Debug.Log($"ABQ HANDLING {label} final={total:F2} release={unwind:F2} neutral={neutral:F3}");
                Check(total>84 && total<105 && unwind>.65f && unwind<18 && neutral<.20f,
                    $"{label} smooth release and settles to a new straight heading");

                float beforeBrake=car.Speed;
                yield return Hold(Vector2.down,.65f);
                Check(car.Speed>0 && car.Speed<beforeBrake-3,"service brake still reduces speed without immediate reverse");
                car.TestBrake=true;yield return Hold(Vector2.zero,5f);
                Check(car.Speed==0 && car.Handbrake && car.Seated && car.Condition==1,
                    $"{label}: usual stop, no impact");
            }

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

                // Low-speed parking geometry must not be affected.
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
                if(failed)yield break;
                // The first bend heads away from the neighborhood; the opposite
                // second bend continues into open desert, not toward the house.
                yield return Quarter("60CoastRight",60/3.6f,1,false);
                if(failed)yield break;
                yield return Quarter("90ThrottleLeft",90/3.6f,-1,true);
            }
            finally{InputVector=Vector2.zero;car.TestBrake=false;}
        }
    }
}
