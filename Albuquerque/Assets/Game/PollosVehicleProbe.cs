using System;
using System.Collections;
using System.Linq;
using UnityEngine;
namespace ABQ
{
    public sealed partial class Probe
    {
        IEnumerator PCar()
        {
            yield return PHero(false);var car=walker.Car;var body=pollosBody;
            var mesa=GameObject.Find("Cernado Mesa");
            Check(mesa&&!car.Occupied&&Mathf.Abs(car.Speed)<.03f,"Pollos parked factory Mesa");
            if(!mesa||car.Occupied||Mathf.Abs(car.Speed)>=.03f)yield break;
            if(!walker.Keys.Owned){
                yield return Place(-.41f,-1.23f,0);TakeKeys=true;yield return null;TakeKeys=false;yield return Hold(Vector2.zero,1f);
            }
            Check(walker.Keys.Owned,"Pollos ordinary pickup supplies car keys");if(!walker.Keys.Owned)yield break;
            walker.Keys.Pocket();
            var markers=PM("QA_DRIVE_");var path=markers.Length>=4?markers.Select(t=>t.position).ToArray():new []{
                PW(11.4f,0,-22.1f),PW(11.4f,0,-12),PW(11.4f,0,0),PW(11.4f,0,16),PW(10,0,21),PW(6,0,24),PW(0,0,25),PW(-6,0,24),PW(-10,0,21),PW(-11.4f,0,16),PW(-11.4f,0,5),PW(-11.4f,0,-13)};
            if(path.Length<3){Check(false,"Pollos car route has no usable stages");yield break;}
            var start=path[0];start.y=Street.Height(start);var v=path[1]-start;v.y=0;
            Check(RoadNetwork.TryHeight(start,out _),"Pollos car begins on real frontage road");
            mesa.transform.SetPositionAndRotation(start,Quaternion.LookRotation(v.normalized));Physics.SyncTransforms();
            var land=mesa.transform.TransformPoint(new Vector3(-1.59f,0,.24f));land.y=Street.Height(land);
            yield return Place(land.x,land.z,0,land.y);
            int hp=walker.Health.Hp,dents=car.DentedParts;float condition=car.Condition;
            IEnumerator Tap(){car.TestKey=KeyCode.E;UseHatch=true;yield return null;car.TestKey=KeyCode.None;UseHatch=false;}
            yield return Tap();yield return Hold(Vector2.zero,3.4f);
            Check(car.Seated&&car.Running&&!body.enabled,"Pollos actual driver boards and starts parked vehicle");
            if(!car.Seated||!car.Running)yield break;
            int visited=1;float length=0,peak=0;var prior=car.Position;
            try{
                car.TestBrake=false;
                for(int i=1;i<path.Length;i++){
                    var goal=PFlat(path[i]);float initial=Vector2.Distance(PFlat(car.Position),goal);float best=initial,lastProgress=0;
                    for(float t=0;t<5+initial*1.6f&&car.Seated&&car.Condition>=condition-.001f;t+=Step){
                        var diff=goal-PFlat(car.Position);float remain=diff.magnitude;if(remain<1.38f)break;
                        if(remain<best-.08f){best=remain;lastProgress=t;}
                        if(t>lastProgress+3.7f)break;
                        float wanted=Mathf.Atan2(diff.x,diff.y)*Mathf.Rad2Deg;
                        float turn=Mathf.DeltaAngle(car.Heading,wanted);
                        float speed=Mathf.Lerp(3.55f,1.52f,Mathf.Clamp01(Mathf.Abs(turn)/40f));
                        float throttle=Mathf.Clamp01(.20f+(speed-car.Speed)*.47f);
                        InputVector=new Vector2(Mathf.Clamp(turn*.055f,-1,1),throttle);yield return null;
                        length+=Vector3.Distance(prior,car.Position);prior=car.Position;peak=Mathf.Max(peak,car.Speed);
                    }
                    float residual=Vector2.Distance(PFlat(car.Position),goal);
                    Check(residual<1.46f,$"Pollos driven lane waypoint {i}/{path.Length-1} error={residual:F2} local={pollosSite.InverseTransformPoint(car.Position):F2}");
                    if(residual>=1.46f)break;visited++;
                }
                InputVector=Vector2.zero;car.TestBrake=true;yield return Hold(Vector2.zero,2.4f);
                Check(visited==path.Length&&length>25&&peak>1.3f&&Mathf.Abs(car.Speed)<.08f&&Mathf.Abs(car.Condition-condition)<.001f&&car.DentedParts==dents&&walker.Health.Hp==hp,$"Pollos physical vehicle drive travelled={length:F2}m peak={peak:F2}m/s reached={visited}/{path.Length} HP={walker.Health.Hp} dents={car.DentedParts-dents} damage={condition-car.Condition:F3}");
                if(Mathf.Abs(car.Speed)<.08f){yield return Tap();yield return Hold(Vector2.zero,2.25f);Check(!car.Occupied&&body.enabled&&body.isGrounded&&walker.Health.Hp==hp,"Pollos parked exit to walkable pavement");}
            }finally{InputVector=Vector2.zero;TakeKeys=UseHatch=car.TestBrake=false;car.TestKey=KeyCode.None;}
        }
    }
}