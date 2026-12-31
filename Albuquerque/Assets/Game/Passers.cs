using System;
using System.Collections.Generic;
using UnityEngine;
using Object=UnityEngine.Object;
using Run=ABQ.Pavement.Run;

namespace ABQ
{
    public sealed partial class Walk
    {
        internal Passers Crowd {get;private set;}
    }

    internal sealed partial class Passers : IDisposable
    {
        readonly Walk walk;
        readonly Transform root;
        readonly GameObject male,female;
        readonly StreetSet stock;
        readonly AudioClip[] soles=new AudioClip[3];
        readonly System.Random random;
        readonly Plane[] frustum=new Plane[6];
        readonly List<(Run path,float start,float span)> streets=new(48);
        internal readonly Pavement Network;
        internal readonly Person[] People=new Person[16];
        internal int Count,Talks,SafeArrivals,Frights,Detours;
        internal bool Manual;
        int filled,cursor;
        Vector3 centre;
        float age,spawnIn,gunIn,round;
        bool seeded;
        internal static int Budget(float hour)=>hour<5?2:hour<6?4:hour<7?8:hour<9?14:hour<11?11:
            hour<14?15:hour<16?12:hour<19?16:hour<21?10:hour<23?6:3;
        float Between(float lo,float hi)=>Mathf.Lerp(lo,hi,(float)random.NextDouble());

        internal Passers(Walk player)
        {
            walk=player;
            root=new GameObject("Foot traffic").transform;
            random=new System.Random(Probe.Active?71855:Environment.TickCount^93404);
            Network=new Pavement(walk.Streets);
            male=Resources.Load<GameObject>("NM/NPCMale");
            female=Resources.Load<GameObject>("NM/NPCFemale");
            stock=StreetSet.Load("Streetwear");
            for(int i=0;i<soles.Length;i++)soles[i]=Resources.Load<AudioClip>("Steps/concrete_"+(i+1));
        }

        internal Person Prepare()
        {
            if(filled==People.Length)return null;
            int id=filled;
            var look=new NeighbourLook(id,id%2==1?female:male,stock,root);
            People[id]=new Person(this,id,look);
            filled++;
            return People[id];
        }
        internal void Reset()
        {
            foreach(var p in People)p?.Rest();
            seeded=false;Count=0;age=spawnIn=gunIn=0;
        }
        public void Dispose()
        {
            if(root)Object.Destroy(root.gameObject);
        }
        static Vector3 Flat(Vector3 v){v.y=0;return v;}
        bool Visible(Vector3 at)=>GeometryUtility.TestPlanesAABB(frustum,
            new Bounds(at+Vector3.up,new Vector3(1.7f,2.4f,1.7f)));

        void Neighbourhood(Vector3 p)
        {
            streets.Clear();centre=p;
            foreach(var r in Network.Runs)
            {
                float d=r.Path.Nearest(p,out var near);
                if(d>160)continue;
                float reach=Mathf.Sqrt(Mathf.Max(0,160*160-d*d));
                float a=Mathf.Max(1,near-reach),b=Mathf.Min(r.Path.Length-1,near+reach);
                if(b>a+3)streets.Add((r,a,b-a));
            }
        }

        bool Vacant(Vector3 at,float margin)
        {
            foreach(var p in People)if(p!=null && p.Live && (p.At-at).sqrMagnitude<margin*margin)return false;
            return !walk.Flow.HasVehicle(at,.6f) && Pavement.Free(at);
        }

        bool Spawn(Person p,bool first,Vector3 centrePoint)
        {
            if(streets.Count==0)return false;
            for(int i=0;i<30;i++)
            {
                var (path,start,span)=streets[random.Next(streets.Count)];
                float along=start+Between(0,span);
                var at=path.Path.At(along);
                float d=(at-centrePoint).magnitude;
                if(d<(first?9:25) || d>143 || i<18 && d>68 || !first && d<132 && Visible(at))continue;
                if(!Vacant(at,5.7f))continue;
                bool forward=random.Next(2)==0;
                if(along<3)forward=true;
                if(along>path.Path.Length-3)forward=false;
                float sign=forward?1:-1;
                if(!Pavement.Passable(at,path.Path.At(along+sign*2.7f)))continue;
                p.Start(path,along,forward);
                return true;
            }
            return false;
        }
        void FindCompany(Person a)
        {
            if(!a.Chatty)return;
            foreach(var b in People)
            {
                if(b==null || b==a || !b.Chatty || b.Route!=a.Route || a.Forward==b.Forward)continue;
                var d=b.At-a.At;
                if(d.sqrMagnitude>3.32f || d.sqrMagnitude<.96f || Vector3.Dot(d,a.Root.forward)<.5f)continue;
                if(!Pavement.Passable(a.At,b.At,.15f))continue;
                float duration=Between(5.5f,13.4f);
                a.Greet(b,duration);b.Greet(a,duration);
                Talks++;return;
            }
        }

        // Audible disturbances travel farther than the sight of a drawn weapon.
        internal void Alarm(Vector3 source,float radius,bool audible)
        {
            foreach(var p in People)
            {
                if(p==null || !p.Live)continue;
                var delta=source-p.At;
                if(delta.sqrMagnitude>radius*radius || Mathf.Abs(delta.y)>6)continue;
                if(!audible && delta.sqrMagnitude>6 && Vector3.Dot(p.Root.forward,delta.normalized)<-.31f)continue;
                if(Physics.Linecast(p.At+Vector3.up*1.48f,source+Vector3.up*1.18f,1,QueryTriggerInteraction.Ignore)
                    && (!audible || delta.sqrMagnitude>radius*radius*.14f))continue;
                p.Scare(source,audible?2:1);
            }
        }

        internal void Advance(float dt)
        {
            if(dt<=0)return;
            dt=Mathf.Min(.18f,dt);
            Vector3 at=walk.transform.position;
            if(!Manual && seeded && (at-centre).sqrMagnitude>234*234)Reset();
            age+=dt;
            var clock=walk.menu.Clock.Now;
            int wanted=Budget(clock.Hour+clock.Minute/60f);
            if(!seeded || (at-centre).sqrMagnitude>17*17)Neighbourhood(at);
            var view=walk.view;
            GeometryUtility.CalculateFrustumPlanes(view,frustum);
            gunIn-=dt;
            if(walk.Weapon.Drawn && gunIn<=0)
            {
                gunIn=.43f;
                Alarm(at,walk.Weapon.Aiming?24:9,false);
            }
            int count=0;
            round+=dt;
            bool conversations=round>.175f;
            if(conversations)round=0;
            foreach(var p in People)
            {
                if(p==null || !p.Live)continue;
                float distance=(p.At-at).magnitude;
                if(!Manual && (distance>197 || (distance>149 || count>=wanted && distance>33) && !Visible(p.At)))
                {
                    p.Rest();continue;
                }
                count++;
                p.Tick(dt,distance);
                if(conversations)FindCompany(p);
            }
            spawnIn-=dt;
            if(!Manual && count<wanted && spawnIn<=0 && streets.Count>0)
            {
                Person next=null;
                for(int i=0;i<filled;i++)
                {
                    var q=People[cursor++%filled];
                    if(!q.Live){next=q;break;}
                }
                next??=Prepare();
                if(next!=null && Spawn(next,!seeded,at))count++;
                spawnIn=age<2?.085f:.34f;
            }
            seeded=true;Count=count;
        }
    }
}
