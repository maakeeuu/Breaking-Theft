using UnityEngine;
using Run=ABQ.Pavement.Run;

namespace ABQ
{
    internal sealed partial class Passers
    {
        internal sealed partial class Person
        {
            readonly Passers town;
            readonly float pace;
            readonly AudioSource shoes;
            internal readonly int Id;
            internal readonly NeighbourLook Look;
            internal Transform Root=>Look.Root;
            internal Run Route {get;private set;}
            internal Vector3 At {get;private set;}
            internal Vector3 Velocity {get;private set;}
            internal bool Live=>Route!=null;
            internal Attention State {get;private set;}
            internal bool Forward {get;private set;}
            internal bool Chatty=>State==Attention.Walking && cooldown<=0 && Look.Job!=Errand.Call && Look.Job!=Errand.Jog;
            internal float Walked {get;private set;}
            internal bool Speaking {get;private set;}
            internal float Along {get;private set;}
            internal int Completed {get;private set;}
            float Sign=>Forward?1:-1;
            float Left=>Forward?Route.Path.Length-Along:Along;
            float speed,timer,cooldown,caution,thinkIn,poseTime,aimTime,blocked,escapeTime,stride,nextPause;
            float deviation,avoidance,passSpeed;
            int step;
            Person partner;
            Vector3 threat,heading,flinch;
            Pavement.Transfer link;
            bool midStreet;
            Traffic Flow=>town.walk.Flow;

            internal Person(Passers owner,int id,NeighbourLook look)
            {
                town=owner;Id=id;Look=look;
                pace=Look.Job switch{
                    Errand.Jog=>2.79f,Errand.Commuter=>1.64f,Errand.Leisure=>1.1f,Errand.Shopping=>1.21f,
                    Errand.Call=>1.27f,_=>1.39f}*look.Scale+((id*5)%9-4)*.03f;
                shoes=Root.gameObject.AddComponent<AudioSource>();
                shoes.playOnAwake=false;shoes.spatialBlend=1;shoes.dopplerLevel=0;
                shoes.minDistance=1.86f;shoes.maxDistance=16;shoes.priority=188;
                shoes.rolloffMode=AudioRolloffMode.Linear;
                look.Motion.OnStep+=Step;
            }
            void Step()
            {
                float distance=(At-town.walk.transform.position).sqrMagnitude;
                if(distance>15*15 || speed<.53f || shoes.isPlaying && speed<2)return;
                var clip=town.soles[step++%town.soles.Length];
                if(!clip)return;
                shoes.pitch=.92f+.035f*((step+Id)%5);
                shoes.PlayOneShot(clip,(speed>2?.28f:.19f)*
                    (town.walk.Interior.At(town.walk.transform.position)==InteriorKind.Outside?1:.13f));
            }

            internal void Start(Run route,float along,bool forward)
            {
                if(Live)Rest();
                Route=route;Forward=forward;Along=along;
                At=Pavement.Floor(route.Path.At(along));
                State=Attention.Walking;
                heading=Flat(route.Path.Tangent(along)).normalized*Sign;
                Look.Begin(At,heading);
                speed=pace;Velocity=heading*pace;
                Walked=0;Completed=0;
                timer=cooldown=caution=thinkIn=poseTime=blocked=aimTime=0;
                stride=deviation=avoidance=0;
                passSpeed=1;
                midStreet=false;link=default;flinch=threat=Vector3.zero;
                ScheduleBreak();
                Look.Pose(.056f,speed,town.age,State,default,(town.walk.transform.position-At).magnitude,false);
            }
            void ScheduleBreak()
            {
                nextPause=Walked+(Look.Job switch{
                    Errand.Jog=>town.Between(111,207),Errand.Commuter=>town.Between(53,92),
                    Errand.Coffee or Errand.Call or Errand.Leisure=>town.Between(11,26),_=>town.Between(27,62)});
            }
            internal void Rest()
            {
                if(!Live)return;
                Leave();
                Route=null;
                Root.gameObject.SetActive(false);
            }
            void Leave()
            {
                if(partner!=null)
                {
                    if(partner.partner==this)partner.partner=null;
                    partner=null;
                }
                cooldown=18;
                Speaking=false;
            }
            internal void Greet(Person other,float duration)
            {
                partner=other;State=Attention.Meeting;
                timer=duration;
                aimTime=0;
            }
            void WaitAtKerb(Pavement.Transfer transfer)
            {
                link=transfer;
                State=Attention.Waiting;
                timer=link.Cross?town.Between(.69f,1.53f):0;
                aimTime=0;
            }
            void TurnBack()
            {
                State=Attention.Pause;Forward=!Forward;
                timer=town.Between(1.63f,4.35f);
                blocked=0;link=default;avoidance=0;
                ScheduleBreak();
            }
            void ChooseStreet()
            {
                var links=Forward?Route.Front:Route.Back;
                if(links.Count!=0)
                {
                    int best=-1;
                    float rank=float.MinValue;
                    for(int i=0;i<links.Count;i++)
                    {
                        var transfer=links[i];
                        if(!Pavement.Free(transfer.Entry) || !Pavement.Passable(At,transfer.Entry))continue;
                        var path=transfer.Next.Path;
                        var onward=path.Tangent(transfer.Forward?0:path.Length)*(transfer.Forward?1:-1);
                        var job=Look.Job;
                        float score=town.Between(.01f,.88f);
                        if(job is Errand.Jog or Errand.Commuter or Errand.Hike)
                            score+=Mathf.Min(1,path.Length/100f)+Vector3.Dot(onward,heading)*(job==Errand.Commuter?1f:.47f);
                        if(job is Errand.Leisure or Errand.Call or Errand.Coffee && !transfer.Cross)score+=.67f;
                        if(job==Errand.Shopping && transfer.Cross)score+=.5f;
                        if(rank>=score)continue;
                        rank=score;best=i;
                    }
                    if(best>=0){WaitAtKerb(links[best]);return;}
                }
                TurnBack();
            }

            internal void Scare(Vector3 source,int level)
            {
                if(caution>0 && level<3)return;
                caution=level==3?1.18f:town.Between(5.5f,9f);
                threat=source;
                if(State==Attention.Escaping)return;
                town.Frights++;
                Leave();
                if(!midStreet)link=default;
                escapeTime=level==1?town.Between(1.8f,3.8f):town.Between(3.2f,5.7f);
                if(!midStreet)Forward=Vector3.Dot(At-source,Route.Path.Tangent(Along))>=0;
                State=Attention.Startled;
                timer=level==3?.068f:town.Between(.21f,.54f);
                blocked=0;avoidance=0;
            }
            void Watch(float distance)
            {
                if(Flow.CrashAge<1.38f && (Flow.CrashAt-At).sqrMagnitude<23*23 && caution<=0)
                    Scare(Flow.CrashAt,2);
                if(distance<63 && Flow.Incoming(At,out var from,out var dodge))
                {
                    if(midStreet && State==Attention.Crossing && Vector3.Dot(dodge,link.Entry-At)<0)
                    {
                        // Return to the near curb if there is less distance to undo.
                        var end=Route.Path.At(Forward?Route.Path.Length:0);
                        if((At-end).sqrMagnitude<(At-link.Entry).sqrMagnitude)
                            link=new Pavement.Transfer(Route,!Forward,end,true);
                    }
                    if(State!=Attention.Startled && State!=Attention.Escaping)Scare(from,3);
                    flinch=dodge;
                }
                if(distance<2.2f && !midStreet && town.walk.GroundActualVelocity.sqrMagnitude>4 &&
                    Vector3.Dot(town.walk.GroundActualVelocity,At-town.walk.transform.position)>0)
                {
                    flinch=Flat(At-town.walk.transform.position).normalized;
                    if(caution<=0)Scare(town.walk.transform.position,1);
                }
            }

            float Sidestep(Vector3 forward,Vector3 right,out bool yield)
            {
                yield=false;
                float steer=0;
                void Consider(Vector3 spot,float radius)
                {
                    var diff=spot-At;
                    float gap=Vector3.Dot(diff,forward);
                    if(diff.sqrMagnitude>8 || gap<-.26f || gap>2.56f)return;
                    float offset=Vector3.Dot(diff,right);
                    if(Mathf.Abs(offset)>radius+.18f)return;
                    steer=(offset>.14f?-1:1)*Mathf.Clamp(radius+.09f-Mathf.Abs(offset),.36f,.88f);
                }
                foreach(var n in town.People)
                    if(n!=null && n!=this && n.Live)Consider(n.At,.68f);
                var player=town.walk.transform.position;
                Consider(player,.83f);
                if(steer==0)return 0;
                var dest=Pavement.Floor(At+right*steer+forward*.47f);
                if(Pavement.Passable(At,dest) && !Flow.HasVehicle(dest,.38f) &&
                   (!Route.Urban || !PiermontDistrict.Roadway(dest)))return steer;
                yield=true;
                return 0;
            }

            // Keep the path station tied to actual travel. A detour does not
            // advance the target through a wall that the actor is still behind.
            bool CanStep(Vector3 next)
            {
                if(Mathf.Abs(next.y-At.y)>.255f || Flow.HasVehicle(next,.30f) ||
                    !Pavement.Passable(At,next) || !Pavement.Free(next,.24f))return false;
                foreach(var other in town.People)
                {
                    if(other==null || other==this || !other.Live)continue;
                    float d=(other.At-next).sqrMagnitude;
                    if(d<.322f && (other.At-At).sqrMagnitude>d)return false;
                }
                var delta=town.walk.transform.position-next;
                if(delta.sqrMagnitude<.418f && delta.sqrMagnitude<(town.walk.transform.position-At).sqrMagnitude)return false;
                return true;
            }

            void Move(float dt,float wanted)
            {
                var old=At;
                float alignment=Mathf.Clamp01((Vector3.Dot(Root.forward,heading)+.1f)*1.25f);
                speed=Mathf.MoveTowards(speed,wanted*alignment,dt*(wanted<speed?6.6f:State==Attention.Escaping?6.24f:3.64f));
                if(speed>.015f)
                {
                    float stepLength=dt*speed;
                    if(midStreet)stepLength=Mathf.Min(stepLength,Flat(link.Entry-At).magnitude);
                    var next=Pavement.Floor(At+heading*stepLength);
                    if(CanStep(next))
                    {
                        At=next;
                        blocked=0;
                        if(avoidance!=0)
                        {
                            stride+=stepLength;
                            if(stride>1.8f){stride=0;avoidance=0;}
                        }
                    }
                    else
                    {
                        blocked+=dt;
                        speed=0;
                        if(midStreet && blocked>.84f)
                        {
                            var curb=Route.Path.At(Forward?Route.Path.Length:0);
                            if(link.Next!=Route && Pavement.Passable(At,curb))
                            {
                                link=new Pavement.Transfer(Route,!Forward,curb,true);
                                blocked=0;
                            }
                            else
                            {
                                var right=Vector3.Cross(Vector3.up,heading);
                                foreach(float sign in lateral)
                                {
                                    var goal=Pavement.Floor(At+right*sign+heading*.22f);
                                    if(!CanStep(goal))continue;
                                    flinch=right*sign;
                                    blocked=0;
                                    break;
                                }
                            }
                        }
                        if(!midStreet && blocked>.1f)
                        {
                            avoidance=avoidance==0?.93f:-avoidance;
                            stride=0;
                            if(blocked>1.1f)TurnBack();
                        }
                    }
                }
                else if(wanted>0 && alignment>.65f)blocked+=dt;
                Velocity=Flat(At-old)/dt;
                Walked+=Velocity.magnitude*dt;
                if(!midStreet)
                {
                    var path=Route.Path;
                    var tangent=Flat(path.Tangent(Along)).normalized;
                    Along=Mathf.Clamp(Along+Vector3.Dot(At-old,tangent),0,path.Length);
                    float adjust=Vector3.Dot(At-path.At(Along),tangent);
                    Along=Mathf.Clamp(Along+adjust,0,path.Length);
                }
                Root.position=At;
            }

            static readonly float[] lateral={.63f,-.63f};
            internal void Tick(float dt,float distance)
            {
                cooldown-=dt;caution-=dt;thinkIn-=dt;timer-=dt;aimTime+=dt;
                bool decide=thinkIn<=0;
                if(decide)
                {
                    Watch(distance);
                    thinkIn=distance<24 || midStreet?.088f:distance<50?.17f:.28f;
                }
                Vector3 lookAt=Vector3.zero;
                Vector3 tangent=Flat(Route.Path.Tangent(Along)).normalized*Sign;
                float wanted=0;
                bool scared=State is Attention.Startled or Attention.Escaping;
                if(State==Attention.Startled && timer<=0)
                {
                    State=Attention.Escaping;timer=escapeTime;
                }
                if(State==Attention.Escaping && timer<=0 && !midStreet)
                {
                    State=Attention.Recovering;timer=town.Between(.9f,2.1f);
                }
                if((State==Attention.Recovering || State==Attention.Pause) && timer<=0)
                {
                    State=Attention.Walking;
                    ScheduleBreak();
                }
                if(State==Attention.Meeting)
                {
                    if(timer<=0 || partner==null || !partner.Live)
                    {
                        Leave();State=Attention.Walking;ScheduleBreak();
                    }
                    else
                    {
                        lookAt=partner.At;
                        heading=Flat(lookAt-At).normalized;
                        Speaking=Mathf.Repeat(aimTime,4.76f) is >.1f and <2.17f;
                        if(Id>partner.Id)Speaking=Mathf.Repeat(aimTime,4.76f) is >2.34f and <4.52f;
                    }
                }
                if(State==Attention.Startled || State==Attention.Recovering)
                {
                    lookAt=threat;
                    heading=Vector3.Slerp(Root.forward,Flat(threat-At).normalized,.45f);
                }
                if(State==Attention.Pause)
                {
                    heading=Quaternion.AngleAxis(Forward?22:-22,Vector3.up)*tangent;
                    lookAt=At+heading+Route.Outward*Mathf.Sin(town.age*1.6f+Id)*.72f;
                }
                if(State==Attention.Walking && Left<.26f)ChooseStreet();
                if(State==Attention.Walking && Walked>=nextPause && Left>4.5f)
                {
                    State=Attention.Pause;timer=town.Between(2,5.25f);
                }
                if(State==Attention.Waiting)
                {
                    heading=Flat(link.Entry-At).normalized;
                    var across=Vector3.Cross(Vector3.up,heading);
                    lookAt=At+heading+across*Mathf.Sin(aimTime*4.9f)*3.3f;
                    if(timer<=0 && (!link.Cross || Flow.CanEnter(At,link.Entry,1.66f)))
                    {
                        midStreet=true;State=Attention.Crossing;
                    }
                    else if(aimTime>10.7f)TurnBack();
                }
                if(midStreet && State!=Attention.Startled)
                {
                    wanted=scared?4.65f:Mathf.Max(1.71f,pace);
                    heading=(Flat(link.Entry-At).normalized+flinch*1.72f).normalized;
                    flinch=Vector3.MoveTowards(flinch,Vector3.zero,dt*1.12f);
                    if(Flat(link.Entry-At).sqrMagnitude<.045f)
                    {
                        midStreet=false;Completed++;
                        if(link.Cross)town.SafeArrivals++;
                        Route=link.Next;Forward=link.Forward;Along=Forward?0:Route.Path.Length;
                        link=default;
                        if(State!=Attention.Escaping)State=Attention.Walking;
                        ScheduleBreak();avoidance=deviation=0;
                        tangent=Flat(Route.Path.Tangent(Along)).normalized*Sign;
                    }
                }
                if(!midStreet && (State==Attention.Walking || State==Attention.Escaping))
                {
                    if(Left<.1f && scared)
                    {
                        State=Attention.Recovering;timer=1.75f;Forward=!Forward;
                    }
                    wanted=scared?4.16f+.15f*(Id%5):pace;
                    float lead=scared?1.32f:.89f;
                    var side=Vector3.Cross(Vector3.up,tangent);
                    if(decide)
                    {
                        float steer=Sidestep(tangent,side,out bool yield);
                        passSpeed=yield?.52f:1;
                        var path=Route.Path;
                        var centre=path.At(Along+Sign*lead);
                        if(avoidance==0 && (!Pavement.Passable(At,centre) || Flow.HasVehicle(centre,.36f)))
                        {
                            for(int i=0;i<4;i++)
                            {
                                float offset=(i%2==0?1:-1)*(i<2?.81f:1.37f);
                                var detour=Pavement.Floor(centre+side*offset);
                                if(Route.Urban && PiermontDistrict.Roadway(detour) || Flow.HasVehicle(detour,.35f)
                                    || !Pavement.Free(detour) || !Pavement.Passable(At,detour))continue;
                                avoidance=offset;stride=0;town.Detours++;break;
                            }
                        }
                        float goal=steer!=0?steer:avoidance;
                        if(scared)goal+=Mathf.Clamp(Vector3.Dot(flinch,side),-1,1)*1.45f;
                        deviation=goal;
                    }
                    wanted*=passSpeed;
                    Vector3 seek=Route.Path.At(Along+Sign*lead)+side*deviation-At;
                    heading=Flat(seek).normalized;
                    if(scared)
                    {
                        lookAt=threat;
                        flinch=Vector3.MoveTowards(flinch,Vector3.zero,dt*1.42f);
                    }
                    else if(distance<4.2f && Vector3.Dot(tangent,town.walk.transform.position-At)>.25f)
                        lookAt=town.walk.transform.position;
                }
                if(heading.sqrMagnitude<.01f)heading=Root.forward;
                var face=Quaternion.LookRotation(heading,Vector3.up);
                Root.rotation=Quaternion.RotateTowards(Root.rotation,face,dt*(scared?468:216));
                Move(dt,wanted);
                poseTime+=dt;
                float interval=distance<24?0:distance<47?.046f:distance<86?.085f:.143f;
                if(poseTime>=interval)
                {
                    Look.Pose(poseTime,speed,town.age,State,lookAt,distance,Speaking);
                    poseTime=0;
                }
            }
        }
    }
}
