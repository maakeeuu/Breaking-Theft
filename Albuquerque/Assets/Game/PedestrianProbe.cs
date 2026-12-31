using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace ABQ
{
    internal sealed partial class Passers
    {
        internal sealed partial class Person
        {
            internal void CheckCrossing(Pavement.Transfer transfer)=>WaitAtKerb(transfer);
            internal void HoldPose(float time)
            {
                State=Attention.Pause;timer=time;speed=0;Velocity=Vector3.zero;
            }
        }
        internal void PlaceOnRoad(Person person,StreetPlan.Lane l,float distance)
        {
            var a=l.Road.At(distance);
            var side=Vector3.Cross(Vector3.up,l.Road.Tangent(distance));
            var r=new Pavement.Run(new System.Collections.Generic.List<Vector3>{a-side*3,a,a+side*3},true);
            person.Start(r,3,true);person.HoldPose(15);
        }
    }

    public sealed partial class Probe
    {
        IEnumerator PedestrianRoute()
        {
            var crowd=walker.Crowd;
            var flow=walker.Flow;
            var map=crowd.Network;
            var cam=walker.view;
            var car=walker.Vehicles[0];
            walker.enabled=false;
            GetComponent<CharacterController>().enabled=false;
            flow.Manual=crowd.Manual=true;
            flow.Reset();crowd.Reset();
            var pt=new Vector3(12,0,-59);
            car.ImpactFixture(new Vector3(-3630,0,-4180),0);
            walker.Vehicles[1].ImpactFixture(new Vector3(-3650,0,-4180),0);
            transform.position=pt;
            Physics.SyncTransforms();
            walker.Sky.Advance(845,pt,1);
            flow.Advance(.02f);
            Debug.Log($"ABQ WALKERS graph runs={map.Runs.Count} sidewalks={map.Walks} crossings={map.Crossings} turns={map.Corners}");
            Check(map.Crossings>0 && map.Walks>0 && map.Runs.Count>4,"curbs, runs and links");
            var paths=map.Runs.Where(r=>r.Urban && r.Path.Length>21).OrderBy(r=>r.Path.Nearest(pt,out _)).ToArray();
            if(paths.Length==0){Check(false,"street near player");Application.Quit(1);yield break;}
            foreach(var r in paths.Take(5))Debug.Log($"ABQ WALKERS path {r.Path.At(0):F2} to {r.Path.At(r.Path.Length):F2} L={r.Path.Length:F2} links={r.Front.Count+r.Back.Count}");
            var path=paths.First();
            float s=path.Path.Length*.56f;
            for(float q=s;q<path.Path.Length-5;q+=1)
                if(Pavement.Free(path.Path.At(q)) && Pavement.Passable(path.Path.At(q-2),path.Path.At(q+4))){s=q;break;}
            var anchor=path.Path.At(s);
            var fwd=path.Path.Tangent(s);
            var street=-Vector3.Cross(Vector3.up,fwd);
            transform.position=anchor+street*7;
            Physics.SyncTransforms();
            void Tick(int frames)
            {
                for(int i=0;i<frames;i++){flow.Advance(1/30f);crowd.Advance(1/30f);}
            }
            IEnumerator Photo(string title,Vector3 eye,Vector3 target,float fov)
            {
                cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(target-eye));
                cam.fieldOfView=fov;
                HDCamera.GetOrCreate(cam).Reset();
                car.World.UpdateDistricts(cam,eye,false,false);
                yield return CaptureActualCamera(title);
            }
            for(int i=0;i<16;i++)
            {
                if(crowd.People[i]==null)crowd.Prepare();
                if(i>7 && i!=9 && i!=11 && i!=13 && i!=14)continue;
                var h=crowd.People[i];
                h.Start(path,s,true);
                Tick(14+i%3);
                var p=h.At;
                Debug.Log($"ABQ WALKERS person={i} style={h.Look.Job} height={h.Look.Height:F3} velocity={h.Velocity.magnitude:F2} live={h.Look.Motion.SandboxBound}");
                Check(h.Look.Motion.SandboxBound && h.Walked>.27f,"moving resident "+i);
                yield return Photo("Street"+i,p+fwd*3.85f+street*1.52f+Vector3.up*1.27f,p+Vector3.up*.927f,30);
                yield return Photo("Face"+i,p+fwd*1.71f+street*(i==2?-1.13f:.67f)+Vector3.up*1.623f,p+Vector3.up*(h.Look.Height-.36f),24);
                if(i==2 || i==5 || i==6 || i==9)yield return Photo("Back"+i,p-fwd*2.39f+street*1.74f+Vector3.up*1.31f,p+Vector3.up*1.235f,29);
                if(i==2 || i==6 || i==9 || i==0 || i==13)yield return Photo("Profile"+i,p-fwd*.26f+street*2.32f+Vector3.up*1.58f,p+Vector3.up*(h.Look.Height-.36f),24);
                if(i==6 || i==13 || i==3)yield return Photo("Grip"+i,p+fwd*.72f-street*2.1f+Vector3.up*1.51f,p+Vector3.up*(h.Look.Height-(i==3?.76f:.36f)),27);
                if(i==6 || i==1 || i==2)
                {
                    var head=h.Root.GetComponentsInChildren<Transform>().First(node=>node.name=="NPC_WW_Head");
                    var point=head.position+Vector3.up*.116f+h.Root.forward*.089f;
                    yield return Photo("Seam"+i,point+h.Root.forward*.405f+street*.605f-Vector3.up*.057f,point,13);
                    yield return Photo("Reverse"+i,point+h.Root.forward*.425f-street*.599f+Vector3.up*.036f,point,15);
                }
                h.Rest();
            }
            var a=crowd.People[0];var b=crowd.People[1];
            a.Start(path,s-2,true);b.Start(path,s+2,false);
            Tick(47);
            Check(crowd.Talks>0 && a.State==Attention.Meeting && a.Speaking!=b.Speaking,"neighbours turn to speak");
            yield return Photo("Coffee",anchor+street*3.47f+fwd*1.53f+Vector3.up*1.5f,anchor+Vector3.up*1.25f,29);
            var was=a.Speaking;
            Tick(70);
            Check(was!=a.Speaking,"listeners take their turn");
            crowd.Alarm(anchor+street*1.5f,10,true);Tick(4);
            Check(a.State==Attention.Startled && b.State==Attention.Startled,"people break off conversation at a shot");
            yield return Photo("Startle",anchor+street*3.75f+Vector3.up*1.19f,anchor+Vector3.up*.975f,35);
            Tick(46);
            Check(a.State==Attention.Escaping && a.Velocity.magnitude>1.91f && b.Velocity.magnitude>1.91f,"both clear danger");
            crowd.Reset();
            var road=flow.Plan.Lanes.Where(l=>l.Length>71&&l.Width>=9&&Vector3.Dot(l.In,l.Out)>.91f).OrderBy(l=>l.Road.Nearest(pt,out _)).First();
            float along=Mathf.Min(road.Length*.52f,85);
            var car1=flow.actors[0];
            car1.Start(road,along-21,8,16);
            crowd.PlaceOnRoad(a,road,along);
            for(int i=0;i<166;i++)flow.Advance(1/30f);
            float gap=(a.At-car1.Position).magnitude-car1.Half;
            Debug.Log($"ABQ WALKERS yield speed={car1.Speed} gap={gap:F2} state={a.State}");
            Check(gap>1 && gap<4.2f && car1.Speed<.15f,"driver stopped for pedestrian");
            car1.Start(road,along-10,9,16);
            int before=crowd.Frights;
            Tick(27);
            Check(crowd.Frights>before && a.State==Attention.Escaping && a.Walked>.86f,
                "person evades imminent contact while driver brakes");
            car1.Sleep();crowd.Reset();
            int attempts=0;
            foreach(var r in paths)
            {
                foreach(var t in r.Front.Where(l=>l.Cross))
                {
                    if(!Pavement.Free(r.Path.At(r.Path.Length)))continue;
                    a.Start(r,r.Path.Length,true);
                    a.CheckCrossing(t);
                    attempts++;
                    Tick(382);
                    Debug.Log($"ABQ WALKERS crossing {r.Path.At(r.Path.Length):F2} to {t.Entry:F2} finished={a.Completed} end={a.At:F2} state={a.State}");
                    a.Rest();break;
                }
                if(attempts==3)break;
            }
            Check(attempts>0 && crowd.SafeArrivals>=attempts,"cross to a connected sidewalk");
            crowd.Reset();flow.Reset();flow.Manual=crowd.Manual=false;
            transform.position=Pavement.Floor(new Vector3(12,0,-25));
            Physics.SyncTransforms();
            Tick(242);
            var present=crowd.People.Where(p=>p.Live).ToArray();
            Check(present.Length>=2,"ambient residents");
            float distance=0;int stuck=0,inside=0;
            var initial=present.Select(p=>p.Walked).ToArray();
            for(int i=0;i<18;i++)
            {
                Tick(30);
                foreach(var q in present)if(q.Live && !Pavement.Free(q.At,.205f))inside++;
            }
            for(int i=0;i<present.Length;i++)
            {
                if(!present[i].Live)continue;
                float moved=present[i].Walked-initial[i];
                distance+=moved;if(moved<2)stuck++;
            }
            Debug.Log($"ABQ WALKERS district count={present.Length} movement={distance:F2} slow={stuck} inside={inside} conversations={crowd.Talks} curbs={crowd.SafeArrivals} evasions={crowd.Detours} alarms={crowd.Frights}");
            Check(distance>9*present.Length && stuck==0 && inside==0,"residents walking outside solid objects");
            Check(Passers.Budget(12)>Passers.Budget(2),"night population");
            yield return Photo("Block",new Vector3(20,4,-35),new Vector3(12,1,-17),50);
            Debug.Log($"ABQ WALKERS complete. Passed = {!failed}; evidence={folder}");
            Application.Quit(failed?1:0);
        }
    }
}
