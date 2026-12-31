using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace ABQ
{
    internal sealed partial class Traffic
    {
        internal sealed partial class Agent
        {
            internal bool ValidTrim=>skin.sharedMesh && paint.sharedMaterials.All(m=>m && m.shader.isSupported)
                && town.beam && motor.clip && horn.clip;
            internal bool Crumpled=>dent && dent!=shapes[0].mesh;
            internal void StraightExit()=>bend=lane.Choices.OrderBy(b=>Mathf.Abs(b.Angle)).First();
            internal void TurningExit()=>bend=lane.Choices.OrderByDescending(b=>Mathf.Abs(b.Angle)).First();
            internal void HoldStill(int level=0)
            {
                Speed=0;
                UpdatePose(.016f,level==0?10:level==1?70:166);
            }
        }
        internal void ProbeLights()
        {
            dark=walk.Sky.Sun.y<.13f;
            foreach(var a in actors)if(a.Live)a.HoldStill();
            PassingBeams(walk.view.transform.position);
        }
    }

    public sealed partial class Probe
    {
        IEnumerator TrafficRoute()
        {
            walker.Crowd.Manual=true;
            walker.Crowd.Reset();
            var flow=walker.Flow;
            var cars=flow.actors;
            var lanes=flow.Plan.Lanes;
            var cam=walker.view;
            var car=walker.Vehicles[0];var el=walker.Vehicles[1];
            var stop=lanes.Where(l=>l.Stop).ToArray();
            Debug.Log($"ABQ TRAFFIC network lanes={lanes.Count} nodes={flow.Plan.Nodes.Count} stops={stop.Length}");
            Check(stop.Length==2,"two surveyed stop approaches");
            Check(lanes.All(l=>l.Choices.Count!=0 && l.Length>.01f),"all lanes linked");
            foreach(var l in stop)Debug.Log($"ABQ TRAFFIC STOP at={l.End.Centre:F2} start={l.Start.Centre:F2} length={l.Length:F1} choices={l.Choices.Count} width={l.Width}");
            var candidates=lanes.Where(l=>l.Length>71&&l.Width>=9&&Vector3.Dot(l.In,l.Out)>.91f)
                .OrderBy(l=>l.Road.Nearest(new Vector3(-12,0,-23),out _)).ToArray();
            if(candidates.Length==0){Check(false,"test road");Application.Quit(1);yield break;}
            var road=candidates.First();
            float sample=Mathf.Min(road.Length*.52f,85);
            Vector3 at=road.Road.At(sample),fwd=road.Road.Tangent(sample),side=Vector3.Cross(Vector3.up,fwd);
            Debug.Log($"ABQ TRAFFIC test straight {road.Start.Centre:F2} to {road.End.Centre:F2} at {at:F2} direction={fwd:F2} width={road.Width}");
            walker.enabled=false;
            var controller=GetComponent<CharacterController>();controller.enabled=false;
            void MoveObserver(Vector3 position)
            {
                position.y=Street.Height(position)+.05f;
                transform.position=position;
                Physics.SyncTransforms();
            }
            void Park(Car vehicle,Vector3 p,float speed=0)
            {
                vehicle.ImpactFixture(p,speed);
                vehicle.Root.rotation=Quaternion.LookRotation(fwd);
                Physics.SyncTransforms();
            }
            var empty=new Vector3(-3630,0,-4180);
            Park(car,empty);Park(el,empty+Vector3.right*10);
            IEnumerator ShotAt(string name,Vector3 eye,Vector3 aim,float lens=41,bool night=false)
            {
                walker.Sky.Advance(night?1320:845,eye,1f);
                cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(aim-eye));
                cam.fieldOfView=lens;
                HDCamera.GetOrCreate(cam).Reset();
                car.World.UpdateDistricts(cam,eye,false,false);
                yield return CaptureActualCamera(name);
            }
            flow.Manual=true;flow.Reset();
            MoveObserver(at-side*11);
            walker.Sky.Advance(845,at,1f);
            flow.Advance(.02f);
            for(int i=0;i<5;i++)
            {
                var a=cars[i];
                a.Start(road,sample,0,9);
                a.StraightExit();a.HoldStill();
                Check(a.ValidTrim && a.Detail==0,"lamps, paint, engine and horn "+a.Root.name);
                var p=a.Position;
                yield return ShotAt("Nose"+i,p+side*4.83f+fwd*5.2f+Vector3.up*1.72f,p+Vector3.up*.83f,31);
                yield return ShotAt("Tail"+i,p-side*4.35f-fwd*5.66f+Vector3.up*1.96f,p+Vector3.up*.83f,31);
                a.HoldStill(1);Check(a.Detail==1 && a.ValidTrim,"middle mesh "+i);
                if(i==0)yield return ShotAt("Middle",p+side*6.67f+fwd*9.37f+Vector3.up*2,p+Vector3.up*.86f,32);
                a.HoldStill(2);Check(a.Detail==2 && a.ValidTrim,"far mesh "+i);
                a.Sleep();
            }
            var lead=cars[0];
            lead.Start(road,sample,0,12);
            Park(el,at-side*3.4f);
            yield return ShotAt("ElCaminoScale",lead.Position+side*3.82f+fwd*7.68f+Vector3.up*2.35f,
                lead.Position-side*1.59f+Vector3.up*.76f,39);
            Park(el,empty+Vector3.right*10);
            walker.Sky.Advance(1320,at,1f);
            cam.transform.position=lead.Position+fwd*8;
            flow.ProbeLights();
            Check(flow.Illuminated==2 && (lead.LampBits&3)==3,"two beams and brake lamps at night "+flow.Illuminated);
            yield return ShotAt("Night",lead.Position+side*4.74f+fwd*9.31f+Vector3.up*1.92f,lead.Position+Vector3.up*.43f,36,true);
            walker.Sky.Advance(840,at,1f);flow.ProbeLights();
            Check(flow.Illuminated==0 && (lead.LampBits&1)==0,"daylight releases pool");
            flow.Reset();
            const float dt=.0333333f;
            void Tick(int count){for(int i=0;i<count;i++)flow.Advance(dt);}
            foreach(var l in stop)
            {
                flow.Reset();MoveObserver(l.End.Centre+Vector3.right*17);
                int passes=flow.Stops,turns=flow.Turns;
                lead.Start(l,Mathf.Max(0,l.Length-30),8,25);
                lead.TurningExit();
                int stationary=0,blinks=0;
                for(int i=0;i<610 && lead.Current==l;i++)
                {
                    flow.Advance(dt);
                    if(lead.Speed<.15f && lead.Remaining>0)stationary++;
                    if((lead.LampBits&12)!=0)blinks++;
                }
                Check(flow.Stops>passes && stationary>=24 && flow.Turns>turns && blinks>0,
                    $"STOP {l.End.Centre} stopped={stationary} signal={blinks} exited={lead.Current!=l} speed={lead.Speed} rem={lead.Remaining} held={lead.Wait}");
            }
            flow.Reset();MoveObserver(at);
            lead.Start(road,sample-26,9,26);lead.StraightExit();
            var tail=cars[1];
            tail.Start(road,sample-38,8,39);tail.StraightExit();
            float clearance=99;
            for(int i=0;i<290;i++)
            {
                flow.Advance(dt);
                clearance=Mathf.Min(clearance,Vector3.Dot(lead.Position-tail.Position,fwd)-lead.Half-tail.Half);
            }
            float gap=Vector3.Dot(at-lead.Position,fwd)-lead.Half;
            Check(clearance>.65f && gap>.55f && gap<5 && lead.Speed<.4f && tail.Speed<.6f,
                $"yield pedestrian and queue gap={gap:F2} clearance={clearance:F2} speed={lead.Speed:F2}/{tail.Speed:F2}");
            Check(flow.Honks>0,"honk under obstruction");
            MoveObserver(at+side*12);
            Tick(185);
            Check(Vector3.Dot(lead.Position-at,fwd)>3 && lead.Spin!=0,"resume with rotating tyres");
            flow.Reset();
            Park(car,at);
            lead.Start(road,sample-24,8,18);lead.StraightExit();
            float closest=99;
            for(int i=0;i<440;i++)
            {
                flow.Advance(dt);
                var d=lead.Position-at;
                if(Mathf.Abs(Vector3.Dot(d,fwd))<lead.Half+2.35f)closest=Mathf.Min(closest,Mathf.Abs(Vector3.Dot(d,side)));
            }
            Check(flow.Passes>0 && Vector3.Dot(lead.Position-at,fwd)>6 && closest>1.92f && closest<5,
                $"pass parked vehicle encounters={flow.Passes} clear={closest:F2} passed={Vector3.Dot(lead.Position-at,fwd):F2}");
            flow.Reset();
            lead.Start(road,sample,0,9);
            Park(car,lead.Position-fwd*(lead.Half+6),16);
            for(int k=0;k<67&&!lead.Crashed;k++)car.Coast(1/120f);
            Check(lead.Crashed && lead.Crumpled && flow.Hits>0,$"moving Mesa contact wreck={lead.Crashed} dent={lead.Crumpled} hits={flow.Hits}");
            yield return new WaitForSeconds(.42f);
            yield return ShotAt("Impact",at+side*7.5f-fwd*4+Vector3.up*2.91f,at+Vector3.up*.76f,46);
            Park(car,empty);flow.Reset();
            lead.Start(road,sample,0,11);
            Check(!lead.Crashed && !lead.Crumpled,"recycle without old collision");
            flow.Reset();
            MoveObserver(new Vector3(12,0,-23)+Vector3.up);
            walker.Sky.Advance(844,transform.position,1);
            flow.Manual=false;
            Tick(12);
            Check(flow.Count>1,"live traffic visible in Piermont count="+flow.Count);
            var active=cars.Where(c=>c.Live).ToArray();
            var positions=active.Select(a=>a.Position).ToArray();
            int blocked=0;float best=99;
            for(int i=0;i<540;i++)
            {
                flow.Advance(dt);
                if(i%4!=0)continue;
                for(int j=0;j<cars.Length;j++)if(cars[j].Live)
                    for(int k=j+1;k<cars.Length;k++)if(cars[k].Live)
                        best=Mathf.Min(best,Vector3.Distance(cars[j].Position,cars[k].Position));
            }
            float travel=0;
            for(int i=0;i<positions.Length;i++)if(active[i].Live)
            {
                float moved=Vector3.Distance(positions[i],active[i].Position);
                if(moved<2)blocked++;
                travel+=moved;
            }
            Check(travel>42 && best>1.99f,$"natural traffic travel={travel:F1} closest centres={best:F2} blocked={blocked} turns={flow.Turns}");
            Check(Traffic.Budget(3,8)>Traffic.Budget(2,8) && Traffic.Budget(2,8)>Traffic.Budget(2,3) && Traffic.Budget(0,8)==0,"density and clock schedule");
            yield return ShotAt("Flow",new Vector3(20,5,-36),new Vector3(12,1,-17),50);
            Debug.Log($"ABQ TRAFFIC complete. Passed = {!failed}; evidence={folder}");
            Application.Quit(failed?1:0);
        }
    }
}
