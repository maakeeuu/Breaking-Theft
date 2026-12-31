using UnityEngine;
using Lane=ABQ.StreetPlan.Lane;
using Bend=ABQ.StreetPlan.Bend;
using Junction=ABQ.StreetPlan.Junction;

namespace ABQ
{
    internal sealed partial class Traffic
    {
        internal sealed partial class Agent
        {
            Lane lane;
            Bend bend;
            Junction held;
            float s,preferred,following,reaction,acceleration,stopTime,waiting,hornAfter,scanIn,roadLimit;
            float bypass,bypassRate,bypassGoal,passTimer,visualTime;
            bool cleared,stoppedOnce,impeded;
            internal float Speed {get;private set;}
            internal float Wait=>waiting;
            internal Lane Current=>lane;
            internal float Remaining=>lane.Length-s;
            internal bool InTurn=>s>lane.Length && Mathf.Abs(bend.Angle)>12;
            internal int TurnSignal=>Remaining<Mathf.Max(18,Speed*3.1f)?bend.Signal:
                Mathf.Abs(bypassRate)>.45f?(bypassRate<0?-1:1):0;

            internal void Start(Lane route,float along,float speed,float range)
            {
                if(Live)Sleep();
                preferred=.835f+.038f*((Id*5+3)%9);
                following=1.02f+.115f*((Id*5)%7);
                reaction=1.66f+.18f*((Id*3)%8);
                lane=route;s=along;
                ChooseExit();
                Speed=Mathf.Min(speed,route.Limit*preferred);
                waiting=stopTime=acceleration=scanIn=visualTime=passTimer=0;
                bypass=bypassRate=bypassGoal=0;
                hornAfter=town.elapsed+1.6f;
                roadLimit=40;impeded=false;cleared=stoppedOnce=false;
                Root.gameObject.SetActive(true);
                UpdatePose(0,range);
                rigid.position=Root.position;rigid.rotation=Root.rotation;
            }

            internal void ChooseExit()
            {
                var options=lane.Choices;
                int first=town.random.Next(options.Count);
                bend=options[first];
                if(options.Count==1 || town.random.Next(100)<38)return;
                foreach(var option in options)
                    if(Mathf.Abs(option.Angle)<Mathf.Abs(bend.Angle))bend=option;
            }
            void Release()
            {
                if(held!=null && held.Owner==this)held.Owner=null;
                held=null;
            }

            Vector3 Sample(float offset)
            {
                float along=s+offset;
                if(along<0)return lane.Road.Points[0]+lane.In*along;
                if(along<=lane.Length)return lane.Road.At(along);
                along-=lane.Length;
                if(along<=bend.Curve.Length)return bend.Curve.At(along);
                return bend.Next.Road.At(along-bend.Curve.Length);
            }

            bool MustYield()
            {
                var j=lane.End;
                if(held==j)return false;
                if(!j.Crossing && j.Exits.Count>1)return false;
                if(j.Owner!=null && j.Owner.Live && !j.Owner.wreck)return true;
                var entry=bend.Next.Road.At(1);
                var nose=lane.Out;
                foreach(var obstacle in town.obstacles)
                {
                    if(!obstacle.valid)continue;
                    var d=obstacle.at-j.Centre;d.y=0;
                    var v=obstacle.speed;v.y=0;
                    if((obstacle.at-entry).sqrMagnitude<18 || d.sqrMagnitude<16 ||
                       v.sqrMagnitude>4 && Vector3.Dot(d,v)<0 &&
                       (d+v*Mathf.Clamp(-Vector3.Dot(d,v)/v.sqrMagnitude,0,1.63f)).sqrMagnitude<18)return true;
                }
                foreach(var other in town.actors)
                {
                    if(other==this || !other.Live)continue;
                    Vector3 delta=other.Position-entry;delta.y=0;
                    if(delta.sqrMagnitude<23 && Vector3.Dot(delta,bend.Next.In)>-2.8f &&
                        Vector3.Dot(other.Root.forward,bend.Next.In)>.45f)return true;
                    if(other.wreck || other.lane.End!=j || other.lane==lane || other.Remaining>27)continue;
                    if(other.Remaining<0)return true;
                    float theirs=other.Remaining/Mathf.Max(2,other.Speed);
                    if(theirs>2.65f && other.Remaining>4)continue;
                    if(other.lane.Stop && !other.cleared)continue;
                    if(waiting>3.5f && waiting>other.waiting+.2f)continue;
                    if(lane.Stop && !other.lane.Stop && other.Speed>1.3f)return true;
                    if(!lane.Stop && other.lane.Stop)continue;
                    float dots=Vector3.Dot(nose,other.lane.Out);
                    if(bend.Signal<0 && dots<-.65f && other.bend.Signal>=0 && other.Speed>1f)return true;
                    if(lane.Width+.4f<other.lane.Width && other.Speed>1.5f)return true;
                    if(lane.Width>other.lane.Width+.4f)continue;
                    float ours=Remaining/Mathf.Max(2,Speed);
                    if(theirs+.45f<ours)return true;
                    if(Mathf.Abs(theirs-ours)<.45f && (Vector3.Dot(other.lane.Out,Vector3.Cross(nose,Vector3.up))>.56f ||
                        Mathf.Abs(dots)>.65f && Id>other.Id))return true;
                }
                return false;
            }

            float Regulation(float dt)
            {
                float gap=Remaining-Half;
                var j=lane.End;
                bool stopping=lane.Stop && !cleared;
                if(stopping && gap<=.34f && Speed<.24f)
                {
                    stopTime+=dt;
                    if(!stoppedOnce){town.Stops++;stoppedOnce=true;}
                    if(stopTime>.88f+(Id%4)*.13f){cleared=true;stopping=false;}
                }
                if(s>=lane.Length)return bend.Limit;
                float cruise=lane.Limit*preferred;
                float corner=Approach(bend.Limit,Mathf.Max(0,gap),3.24f);
                if(gap>Mathf.Max(30,Speed*3.9f))return Mathf.Min(cruise,corner);
                if(stopping || MustYield())
                {
                    if(gap<3 && Speed<1.6f)waiting+=dt;
                    if(!stopping)town.Yields++;
                    return gap<.12f?0:Mathf.Min(cruise,Approach(0,gap-.075f,3.8f));
                }
                if(gap<4.2f && held!=j && (j.Crossing || j.Exits.Count==1))
                {
                    Release();held=j;j.Owner=this;
                }
                return Mathf.Min(cruise,corner);
            }

            static float Approach(float target,float distance,float decel)=>
                Mathf.Sqrt(Mathf.Max(0,target*target+2*decel*Mathf.Max(0,distance)));
            float Pace(float target,float gap,float lead,float reserve)
            {
                gap-=reserve;
                if(gap<=0)return 0;
                float margin=Mathf.Max(0,gap-lead*.46f);
                return Mathf.Min(target,Mathf.Min(lead+margin/following,Approach(lead,gap,4.35f)));
            }

            bool CanPass(Vector3 at,Vector3 dir,float distance)
            {
                if(Remaining<distance+17 || s<9 || lane.Width<9 || lane.Stop && Remaining<36)return false;
                Vector3 side=Vector3.Cross(Vector3.up,dir);
                foreach(var agent in town.actors)
                {
                    if(!agent.Live || agent==this)continue;
                    Vector3 d=agent.Position-at;
                    float z=Vector3.Dot(d,dir),x=Vector3.Dot(d,side);
                    if(z< -6 || z>distance+19+agent.Speed*2.6f)continue;
                    if(x< -1.15f && x> -6.4f)return false;
                }
                foreach(var o in town.obstacles)
                {
                    if(!o.valid)continue;
                    Vector3 d=o.at-at;
                    float x=Vector3.Dot(d,side);
                    if(x< -1.12f && x> -6.7f && Vector3.Dot(d,dir)>-6 && Vector3.Dot(d,dir)<distance+22)return false;
                }
                return !Physics.BoxCast(at-side*3.36f+Vector3.up*.83f,new Vector3(1,.49f,.65f),
                    dir,out _,Quaternion.LookRotation(dir),distance+13,1,QueryTriggerInteraction.Ignore);
            }

            void Watch(float range)
            {
                var at=Root.position;
                var dir=Root.forward;
                var side=Root.right;
                float limit=38,reach=Mathf.Clamp(Speed*3.6f+9,16,74);
                impeded=false;
                void Observe(Vector3 p,Vector3 v,Vector3 forward,float longSide,float shortSide,bool canGoAround,bool player)
                {
                    Vector3 offset=p-at;
                    if(Mathf.Abs(offset.y)>2.6f || offset.sqrMagnitude>(reach+7)*(reach+7))return;
                    float ahead=Vector3.Dot(offset,dir);
                    float across=Vector3.Dot(offset,side);
                    float axial=Mathf.Abs(Vector3.Dot(dir,forward));
                    float lateral=Mathf.Abs(Vector3.Dot(side,forward));
                    float edge=Width+shortSide*axial+longSide*lateral+.31f;
                    float gap=ahead-Half-longSide*axial-shortSide*lateral;
                    float approach=Vector3.Dot(v,dir);
                    float crossing=Vector3.Dot(v,side);
                    if(ahead<-.15f || gap>reach)return;
                    float project=across+crossing*Mathf.Clamp(gap/Mathf.Max(2,Speed-approach),0,1.46f);
                    if(Mathf.Abs(across)>edge && Mathf.Abs(project)>edge && Mathf.Sign(across)==Mathf.Sign(project))return;
                    if(canGoAround && v.sqrMagnitude<.36f && gap<16 && gap>2.8f && Mathf.Abs(across)<1.17f &&
                        passTimer<=0 && CanPass(at,dir,ahead))
                    {
                        bypassGoal=-Mathf.Clamp(edge-across+.82f,2.95f,3.96f);
                        passTimer=ahead+Half+longSide+3.1f;
                        town.Passes++;
                    }
                    if(canGoAround && passTimer>0 && across-bypassGoal+bypass>edge && gap>2 &&
                       (bypass<-.45f || gap>8)){limit=Mathf.Min(limit,4.5f);return;}
                    if(Mathf.Abs(across)>edge && Mathf.Abs(crossing)<.23f)return;
                    if(player || canGoAround)impeded=true;
                    float lead=approach>0 && Mathf.Abs(crossing)<2.3f?approach:0;
                    limit=Pace(limit,gap,lead,player?2.45f:1.75f);
                }
                foreach(var a in town.actors)
                {
                    if(a==this || !a.Live)continue;
                    Observe(a.Position,a.Motion,a.Root.forward,a.Half,a.Width,a.wreck,false);
                }
                foreach(var o in town.obstacles)
                    if(o.valid)Observe(o.at,o.speed,o.dir,o.length,o.width,o.parked,o.isPlayer);
                var crowd=town.walk.Crowd;
                if(crowd!=null)
                foreach(var person in crowd.People)
                {
                    if(person==null || !person.Live)continue;
                    Observe(person.At,person.Velocity,person.Root.forward,.31f,.31f,false,true);
                }

                if(range<92)
                {
                    float scan=Mathf.Min(reach,Remaining>2?Remaining+1:7);
                    Vector3 pos=at+dir*(Half-.03f)+Vector3.up*.79f;
                    if(Physics.BoxCast(pos,new Vector3(Width*.9f,.38f,.085f),dir,out var obstacle,
                        Root.rotation,scan,1,QueryTriggerInteraction.Ignore) && obstacle.normal.y<.66f)
                    {
                        limit=Pace(limit,obstacle.distance,0,1.24f);
                        impeded=true;
                    }
                }
                roadLimit=limit;
                if(impeded && limit<1.5f && Speed<.8f && town.elapsed>hornAfter && range<49)
                {
                    hornAfter=town.elapsed+9+Id%8;
                    if(town.elapsed>=town.nextHorn && horn.clip)
                    {
                        horn.pitch=.91f+.031f*(Id%6);horn.volume=.34f*town.muffle;
                        horn.Play();
                        horn.SetScheduledEndTime(AudioSettings.dspTime+.26+.12*(Id%3));
                        town.nextHorn=town.elapsed+2.25f;town.Honks++;
                    }
                }
            }

            internal void Move(float frame,float range)
            {
                if(wreck)
                {
                    if(held!=null)Release();
                    UpdatePose(frame,range);return;
                }
                visualTime+=frame;
                if(range>128 && visualTime<.094f)return;
                float dt=visualTime;visualTime=0;
                scanIn-=dt;
                if(scanIn<=0)
                {
                    Watch(range);
                    scanIn=range<62?.064f:range<143?.131f:.235f;
                }
                float time=dt;
                while(time>.00001f)
                {
                    float step=Mathf.Min(.04f,time);
                    float desired=Mathf.Min(Regulation(step),roadLimit);
                    if(passTimer>0)desired=Mathf.Min(desired,5.25f);
                    if(town.crashAge<3 && (town.crashAt-Position).sqrMagnitude<576)
                        desired=Mathf.Min(desired,2.55f);
                    float delta=desired-Speed;
                    float braking=roadLimit<Speed*.51f?8.8f:5.5f;
                    float demand=Mathf.Clamp(delta*2.25f,-braking,reaction);
                    acceleration=Mathf.MoveTowards(acceleration,demand,step*(demand<-3.5f?28:6.4f));
                    float previous=Speed;
                    Speed=Mathf.Clamp(Speed+step*acceleration,0,30);
                    if(desired<.17f && Speed<.25f)Speed=0;
                    float advance=.5f*(Speed+previous)*step;
                    if((lane.Stop && !cleared || desired<.001f && held!=lane.End) && Remaining>=Half)
                        advance=Mathf.Min(advance,Remaining-Half);
                    s+=advance;
                    if(passTimer>0 && (passTimer-=advance)<=0)bypassGoal=0;
                    bypass=Mathf.SmoothDamp(bypass,bypassGoal,ref bypassRate,.82f,3.2f,step);
                    if(s>=lane.Length+bend.Curve.Length)
                    {
                        if(Mathf.Abs(bend.Angle)>26)town.Turns++;
                        s-=lane.Length+bend.Curve.Length;
                        lane=bend.Next;
                        ChooseExit();
                        waiting=stopTime=0;cleared=stoppedOnce=false;
                    }
                    if(held!=null && held!=lane.End && s>Half+.8f)Release();
                    time-=step;
                }
                if(Speed<.25f)resetAge+=dt;else resetAge=0;
                UpdatePose(dt,range);
            }
        }
    }
}
