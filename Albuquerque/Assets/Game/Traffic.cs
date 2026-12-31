using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Object=UnityEngine.Object;

namespace ABQ
{
    internal sealed partial class Traffic : IDisposable
    {
        internal readonly StreetPlan Plan;
        internal readonly Agent[] actors;
        readonly Walk walk;
        readonly StreetSet kit;
        readonly Transform root;
        readonly System.Random random;
        readonly PhysicsMaterial rubber;
        readonly Material stop,running,turn,beam;
        readonly Material[] colours=new Material[12],plates=new Material[8];
        readonly AudioClip four,v8,lowHorn,highHorn;
        readonly Plane[] frustum=new Plane[6];
        readonly Light[] beams=new Light[8];
        readonly Agent[] closest=new Agent[4];
        readonly float[] distances=new float[4];
        internal int Illuminated {get;private set;}
        readonly List<(StreetPlan.Lane lane,float start,float length)> candidates=new(80);
        readonly Obstacle[] obstacles=new Obstacle[5];
        bool dark;
        float elapsed,muffle,spawnIn,nextHorn,crashAge=60;
        Vector3 crashAt,centre;
        int cursor;
        bool seeded;
        internal int Stops,Turns,Passes,Yields,Honks,Hits;
        internal bool Manual;
        internal int Count{get;private set;}
        internal float CrashAge=>crashAge;
        internal Vector3 CrashAt=>crashAt;

        struct Obstacle
        {
            internal bool valid,parked,isPlayer;
            internal Vector3 at,dir,speed;
            internal float length,width;
            internal Obstacle(Transform t,Vector3 velocity,float half,float span,bool stationary,bool user)
            {
                valid=true;dir=t.forward;at=t.position;speed=velocity;length=half;width=span;
                parked=stationary;isPlayer=user;
            }
        }

        internal Traffic(Walk player,StreetPlan plan)
        {
            walk=player;Plan=plan;
            root=new GameObject("Road traffic").transform;
            random=new System.Random(Probe.Active?57439:Environment.TickCount);
            kit=StreetSet.Load("Fleet");
            stop=kit.Finish("Stop");running=kit.Finish("Running");
            turn=kit.Finish("Turn");beam=kit.Finish("ReflectLit");
            for(int i=0;i<colours.Length;i++)colours[i]=kit.Finish("Enamel"+i);
            for(int i=0;i<plates.Length;i++)plates[i]=kit.Finish("Seal"+i);
            four=Resources.Load<AudioClip>("Vehicle/engine_cruise");v8=Resources.Load<AudioClip>("Vehicle/el_cruise");
            highHorn=Resources.Load<AudioClip>("Vehicle/horn");lowHorn=Resources.Load<AudioClip>("Vehicle/el_horn");
            rubber=new PhysicsMaterial("Traffic contact"){staticFriction=.79f,dynamicFriction=.64f,bounciness=0,
                bounceCombine=PhysicsMaterialCombine.Minimum};
            actors=new Agent[22];
            for(int i=0;i<actors.Length;i++)actors[i]=new Agent(this,i,(i*3+2)%5);
            for(int i=0;i<beams.Length;i++)
            {
                var mount=new GameObject("Passing beam "+i);
                mount.transform.SetParent(root,false);
                var light=beams[i]=mount.AddComponent<Light>();
                light.type=LightType.Spot;
                var hd=mount.AddComponent<HDAdditionalLightData>();
                hd.EnableShadows(false);
                light.lightUnit=LightUnit.Candela;
                light.color=new Color(1,.897f,.695f);
                light.range=33;light.shapeRadius=.12f;
                light.spotAngle=55;light.innerSpotAngle=18;
                light.enabled=false;
            }
        }

        void PassingBeams(Vector3 eye)
        {
            if(!dark && Illuminated==0)return;
            for(int i=0;i<closest.Length;i++){distances[i]=64*64;closest[i]=null;}
            if(dark)
            foreach(var car in actors)
            {
                if(!car.Live || car.Crashed && car.Root.up.y<.34f)continue;
                float dist=(eye-car.Position).sqrMagnitude;
                int k=distances.Length-1;
                if(dist>=distances[k])continue;
                while(k>0 && distances[k-1]>dist)
                {
                    closest[k]=closest[k-1];distances[k]=distances[k-1];k--;
                }
                closest[k]=car;distances[k]=dist;
            }
            Illuminated=0;
            for(int i=0;i<beams.Length;i++)
            {
                Light light=beams[i];
                int k=i/2,side=(i&1)==0?-1:1;
                var car=closest[k];
                if(car==null){if(light.enabled)light.enabled=false;continue;}
                var T=car.Root;
                var pos=car.Headlight;
                pos.x*=side;
                light.transform.SetPositionAndRotation(T.TransformPoint(pos),T.rotation*Quaternion.Euler(5.2f,side*2.7f,0));
                light.intensity=9700f*Mathf.InverseLerp(64*64,34*34,distances[k]);
                if(!light.enabled)light.enabled=true;
                Illuminated++;
            }
        }

        internal void ReportCrash(Vector3 p,float speed)
        {
            if(speed<2.1f)return;
            Hits++;crashAt=p;crashAge=0;
        }

        internal static int Budget(int level,float hour)
        {
            float density=hour<5?.31f:hour<7?Mathf.Lerp(.31f,1,(hour-5)*.5f):
                hour<9?1:hour<16?.79f:hour<19?1:hour<22?Mathf.Lerp(1,.54f,(hour-19)/3):.43f;
            return Mathf.RoundToInt((level switch{1=>8,2=>15,3=>22,_=>0})*density);
        }

        void ReadObstacles()
        {
            for(int i=0;i<2;i++)
            {
                var car=walk.Vehicles[i];
                obstacles[i]=new(car.Root,car.RoadVelocity,car.HalfLength,car.HalfWidth,!car.Occupied,car.Occupied);
            }
            if(walk.Rv!=null)obstacles[2]=new(walk.Rv.Root,walk.Rv.Drive.RoadVelocity,4.46f,1.26f,!walk.Rv.Driving,walk.Rv.Driving);
            var bike=walk.Ducati;
            if(bike)obstacles[3]=new(bike.transform,bike.Body.linearVelocity,1.07f,.38f,!walk.DucatiOccupied,walk.DucatiOccupied);
            obstacles[4]=walk.Car.Occupied || walk.DucatiOccupied || walk.Rv?.Inside==true?default:
                new Obstacle(walk.transform,walk.GroundActualVelocity,.36f,.36f,false,true);
        }

        internal void Reset()
        {
            foreach(var a in actors)if(a.Live)a.Sleep();
            foreach(var l in beams)if(l)l.enabled=false;
            Illuminated=0;
            Count=0;seeded=false;spawnIn=0;
            crashAge=60;nextHorn=0;
        }

        bool Visible(Vector3 p)=>GeometryUtility.TestPlanesAABB(frustum,new Bounds(p+Vector3.up, new Vector3(7,3,7)));

        void Neighbourhood(Vector3 p)
        {
            centre=p;
            candidates.Clear();
            foreach(var lane in Plan.Lanes)
            {
                float distance=lane.Road.Nearest(p,out var near);
                if(distance>384 || lane.Length<20)continue;
                float span=Mathf.Sqrt(Mathf.Max(0,384*384-distance*distance));
                float a=Mathf.Max(4,near-span),b=Mathf.Min(lane.Length-8,near+span);
                if(b>a+2)candidates.Add((lane,a,b-a));
            }
        }

        bool Spawn(Agent car,Vector3 p,bool first)
        {
            if(candidates.Count==0)return false;
            for(int i=0;i<24;i++)
            {
                var (lane,start,length)=candidates[random.Next(candidates.Count)];
                float along=start+length*(float)random.NextDouble();
                var point=lane.Road.At(along);
                float distance=Vector3.Distance(point,p);
                if(first && i<12 && distance>132 || distance>364 || distance<(first?23:48))continue;
                if(!first && distance<302 && Visible(point))continue;
                point.y=Street.Height(point);
                bool valid=true;
                foreach(var a in actors)
                {
                    if(!a.Live)continue;
                    float gap=(a.Position-point).sqrMagnitude;
                    if(gap<100 || a.Current==lane && gap<Mathf.Pow(13+lane.Limit*1.35f,2)){valid=false;break;}
                }
                if(!valid)continue;
                foreach(var o in obstacles)if(o.valid && (o.at-point).sqrMagnitude<225){valid=false;break;}
                if(!valid || Street.IsRamp(point))continue;
                var bearing=Quaternion.LookRotation(lane.Road.Tangent(along));
                if(Physics.CheckBox(point+Vector3.up*.89f,new Vector3(1.09f,.47f,3.10f),bearing,513,QueryTriggerInteraction.Ignore))continue;
                float speed=Mathf.Min(lane.Limit*(.72f+(float)random.NextDouble()*.24f),Mathf.Sqrt((lane.Length-along-3)*6));
                car.Start(lane,along,speed,distance);
                return true;
            }
            return false;
        }

        internal void Advance(float dt)
        {
            if(dt<=0)return;
            Vector3 p=walk.transform.position;p.y=0;
            if(!Manual && seeded && (p-centre).sqrMagnitude>480*480)Reset();
            elapsed+=dt;crashAge+=dt;
            dark=walk.Sky.Sun.y<.13f;
            muffle=walk.Interior.At(walk.transform.position)==InteriorKind.Outside?1:.21f;
            ReadObstacles();
            var now=walk.menu.Clock.Now;
            int target=Budget(walk.menu.TrafficLevel,now.Hour+now.Minute/60f);
            if(!seeded || (p-centre).sqrMagnitude>28*28)Neighbourhood(p);
            GeometryUtility.CalculateFrustumPlanes(walk.view,frustum);
            int count=0;
            foreach(var car in actors)
            {
                if(!car.Live)continue;
                float d=Vector3.Distance(p,car.Position);
                if(!Manual && (d>498 || target==0 || (d>369 || count>=target && d>70 ||
                    car.CanRecycle && d>66) && !Visible(car.Position)))
                {
                    car.Sleep();
                    continue;
                }
                car.Move(Mathf.Min(dt,.25f),d);
                count++;
            }
            spawnIn-=dt;
            if(!Manual && count<target && spawnIn<=0)
            {
                int limit=seeded?1:target;
                for(int i=0;i<actors.Length && limit>0 && count<target;i++)
                {
                    var car=actors[cursor++%actors.Length];
                    if(car.Live)continue;
                    if(Spawn(car,p,!seeded)){count++;limit--;}
                    else if(seeded)break;
                }
                spawnIn=.19f;
            }
            seeded=true;Count=count;
            PassingBeams(walk.view.transform.position);
        }

        internal void ActorsNearby(Vector3 p,out float danger,out Vector3 escape)
        {
            danger=0;escape=Vector3.zero;
            foreach(var a in actors)
            {
                if(!a.Live)continue;
                Vector3 v=a.Motion;
                if(v.sqrMagnitude<4)continue;
                Vector3 delta=p-a.Position;
                float t=Mathf.Clamp(Vector3.Dot(delta,v)/v.sqrMagnitude,0,1.55f);
                float gap=(delta-t*v).magnitude;
                if(gap>3.74f)continue;
                float risk=Mathf.InverseLerp(3.74f,1.12f,gap)*Mathf.InverseLerp(1.63f,.44f,t);
                if(risk<=danger)continue;
                danger=risk;
                escape=a.Root.right*Mathf.Sign(Vector3.Dot(delta,a.Root.right));
            }
        }

        public void Dispose()
        {
            // Scene unload may destroy the traffic hierarchy before the owner.
            // Only detached meshes and the material need explicit disposal.
            foreach(var car in actors)car.Discard();
            if(root)Object.Destroy(root.gameObject);
            if(rubber)Object.Destroy(rubber);
        }
    }

    public sealed partial class Walk
    {
        internal Traffic Flow {get;private set;}
        internal StreetPlan Streets {get;private set;}
    }
}
