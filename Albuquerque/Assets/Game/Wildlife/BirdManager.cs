using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Profiling;
using Random=System.Random;
namespace ABQ.Wildlife
{
    // Self-contained world layer. No changes to locomotion, vehicles or authored scenes.
    [DefaultExecutionOrder(80)]
    public sealed class BirdManager:MonoBehaviour
    {
        public int activeLimit=10;
        public float activationRadius=95, retirementRadius=125;
        [Range(0,1)] public float stormIntensity; // future weather service can drive this field
        public BirdSpeciesProfile crow,pigeon;
        internal const int WorldMask=1;
        internal struct Site {internal Vector3 point;internal Quaternion rotation;internal bool ground,wire,allowCrow,allowPigeon,transient;internal BirdActor occupant;}
        readonly List<Site> sites=new();
        readonly List<BirdActor> birds=new();
        readonly Random rng=new Random(49821);
        Walk walker; Camera cam; Car[] cars; float timer, scanTimer, noiseUntil; Vector3 noise, scanCentre;
        int frameBudget, visibleBirths, visibleRetirements,transientCount; internal double UpdateSumMs,UpdateMaxMs;internal int UpdateSamples;
        internal int SiteCount=>sites.Count;
        internal IReadOnlyList<BirdActor> Birds=>birds;
        internal Vector3 Listener=>cam?cam.transform.position:transform.position;
        static BirdManager instance;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            SceneManager.sceneLoaded-=Loaded;SceneManager.sceneLoaded+=Loaded;Ensure();
        }
        static void Loaded(Scene s,LoadSceneMode mode)=>Ensure();
        static void Ensure()
        {
            if(instance || Array.IndexOf(Environment.GetCommandLineArgs(),"-abqNoBirds")>=0)return;
            var w=FindFirstObjectByType<Walk>();if(!w)return;
            var go=new GameObject("ABQ City wildlife");go.AddComponent<BirdManager>();
        }
        // An optional event for any loud world interaction; no polling weapon input.
        public static void ReportNoise(Vector3 position)
        {if(instance){instance.noise=position;instance.noiseUntil=Time.unscaledTime+1.5f;}}
        void Start()
        {
            if(instance && instance!=this){Destroy(gameObject);return;}instance=this;
            walker=FindFirstObjectByType<Walk>();if(!walker){enabled=false;return;}cam=walker.view;cars=new[]{walker.MesaCar,walker.JesseCar};
            crow=crow?crow:Resources.Load<BirdSpeciesProfile>("Wildlife/AmericanCrow");
            pigeon=pigeon?pigeon:Resources.Load<BirdSpeciesProfile>("Wildlife/RockPigeon");
            if(!crow || !pigeon || !crow.model || !pigeon.model){Debug.LogError("ABQ Wildlife profiles missing");enabled=false;return;}
            Physics.SyncTransforms();
            foreach(var p in FindObjectsByType<BirdPerch>(FindObjectsSortMode.None))
                AddSite(p.transform.position,p.transform.rotation,p.surface==BirdPerch.Support.Ground,p.surface==BirdPerch.Support.Wire||p.surface==BirdPerch.Support.Pole,p.allowCrow,p.allowPigeon);
            // Existing visible utility poles from Street geometry; use their authored solid tops.
            for(int x=-60;x<=66;x+=21)Surface(new Vector3(x,11,-30.83f),true,false);
            // Course wires: exact centres of the authored sag curves (aztek.py), 13 ring samples.
            if(GameObject.Find("Course"))for(int x=-60;x<66;x+=21)foreach(float t in new[]{.33333334f,.6666667f})
                AddSite(new Vector3(x+21*t,7.04f-1.6f*t*(1-t)+.013f,-31.22f),Quaternion.identity,false,true);
            // Open sky roof candidates near authored landmark geometry. Raycast verifies exact elevation.
            foreach(var anchor in new[]{Vector3.zero, CityBuildings.CarWashCentre,CityBuildings.SaulOfficeCentre,JesseHouseSite.Centre,CityBuildings.LosPollosCentre})
                Survey(anchor,8,5.5f);
            foreach(var zone in FindObjectsByType<BirdHabitat>())Survey(zone.transform.position,zone.groundSamples,zone.perchSpacing,zone.allowCrow,zone.allowPigeon);
            scanCentre=walker.transform.position;
            for(int i=0;i<12;i++)birds.Add(new BirdActor(this,i%3==0?crow:pigeon,i%3==0,1907+i*83,transform));
            Debug.Log($"ABQ BIRDS ready sites={sites.Count} pool={birds.Count}");
        }
        void Survey(Vector3 anchor,int count,float spacing,bool allowCrow=true,bool allowPigeon=true,bool transient=false)
        {
            for(int i=0;i<count;i++)
            {
                float angle=i*2.39996323f;float r=spacing*(1+i*.36f);Vector3 p=anchor+new Vector3(Mathf.Cos(angle)*r,24,Mathf.Sin(angle)*r);
                Surface(p,false,true,allowCrow,allowPigeon,transient);
            }
            // Near each building, sample actual roof and sidewalk rather than hardcoding rooftop heights.
            for(int x=-2;x<=2;x++)for(int z=-2;z<=2;z++)
                Surface(anchor+new Vector3(x*spacing,22,z*spacing),false,false,allowCrow,allowPigeon,transient);
        }
        void Surface(Vector3 from,bool pole,bool allowGround,bool allowCrow=true,bool allowPigeon=true,bool transient=false)
        {
            if(!Physics.Raycast(from,Vector3.down,out var hit,32,WorldMask,QueryTriggerInteraction.Ignore))return;
            if(hit.normal.y<(pole?.75f:.86f))return;
            if(hit.point.y<1.6f && (!allowGround || RoadNetwork.IsPaved(hit.point)))return;
            if(hit.point.y<.25f && !allowGround)return;
            if(hit.point.y<1.6f && walker.Interior.At(hit.point+Vector3.up*.2f)!=InteriorKind.Outside)return;
            if(pole && hit.point.y<4)return;
            AddSite(hit.point,Quaternion.Euler(0,rng.Next(360),0),hit.point.y<.5f,pole,allowCrow,allowPigeon,transient);
        }
        void AddSite(Vector3 point,Quaternion rot,bool ground,bool wire,bool allowCrow=true,bool allowPigeon=true,bool transient=false)
        {

            foreach(var s in sites)if((s.point-point).sqrMagnitude<2.8f)return;
            // Need clear air above the feet and space to launch. No phantom air perches.
            if(Physics.CheckSphere(point+Vector3.up*.33f,.175f,WorldMask,QueryTriggerInteraction.Ignore))return;
                        var site=new Site{point=point,rotation=rot,ground=ground,wire=wire,allowCrow=allowCrow,allowPigeon=allowPigeon,transient=transient};
            if(transient&&transientCount>=128)
            {
                int far=-1;float distance=180*180;
                for(int i=0;i<sites.Count;i++)
                {
                    if(!sites[i].transient||sites[i].occupant!=null)continue;float d=(sites[i].point-walker.transform.position).sqrMagnitude;
                    if(d>distance){distance=d;far=i;}
                }
                if(far>=0)sites[far]=site;
                return;
            }
            sites.Add(site);if(transient)transientCount++;
        }
        internal bool Blocked(Vector3 from,Vector3 to,float radius,bool endpoint)
        {
            Vector3 delta=to-from;float len=delta.magnitude;if(len<.0001f)return false;
            Vector3 centre=from+Vector3.up*(radius+.07f);
            return Physics.SphereCast(centre,radius,delta/len,out _,len,WorldMask,QueryTriggerInteraction.Ignore);
        }
        internal bool ClearPath(Vector3 a,Vector3 b,Vector3 c,Vector3 d,float radius)
        {
            Vector3 prev=a;
            for(int i=1;i<=16;i++){Vector3 next=BirdActor.Bezier(a,b,c,d,i/16f);if(Blocked(prev,next,radius,i==16))return false;prev=next;}
            return true;
        }
        bool Visible(Vector3 p)
        {
            if(!cam)return false;
            if((p-cam.transform.position).sqrMagnitude>(retirementRadius*2.2f)*(retirementRadius*2.2f))return false;
            Vector3 screen=cam.WorldToViewportPoint(p+Vector3.up*.2f);
            return screen.z>0 && screen.x>-.12f && screen.x<1.12f && screen.y>-.12f && screen.y<1.12f;
        }
        internal bool AudioAllowed(BirdActor bird)
        {
            if(frameBudget>=4)return false;int playing=0;foreach(var b in birds)if(b.Active)playing+=b.PlayingSources;if(playing>=8)return false;frameBudget++;return true;
        }
        bool Suitable(Site site,BirdActor actor)=>actor.Crow?site.allowCrow:site.allowPigeon;
        internal bool Narrow(int idx)=>idx>=0 && idx<sites.Count && sites[idx].wire;
        internal void Release(int idx,BirdActor actor)
        {
            if(idx<0||idx>=sites.Count)return;Site s=sites[idx];if(s.occupant!=actor)return;s.occupant=null;sites[idx]=s;
        }
        void Reserve(int idx,BirdActor actor){Site s=sites[idx];s.occupant=actor;sites[idx]=s;}
        internal bool RequestFlight(BirdActor actor)
        {
            int best=-1;float score=float.MaxValue;Vector3 at=actor.Position;
            for(int i=0;i<sites.Count;i++)
            {
                Site s=sites[i];if(s.occupant!=null||!Suitable(s,actor))continue;float range=(s.point-at).magnitude;
                if(range<9||range>66||(s.point-walker.transform.position).sqrMagnitude<100)continue;
                if(s.ground && actor.Crow && rng.NextDouble()<.65)continue;
                float cost=Mathf.Abs(range-27)+(float)rng.NextDouble()*18;
                if(cost>=score)continue;score=cost;best=i;
            }
            if(best<0)return false;
            // Retry several nearby valid destinations if one route is occluded.
            for(int offset=0;offset<sites.Count;offset++)
            {
                int i=(best+offset)%sites.Count;Site s=sites[i];float range=(s.point-at).magnitude;
                if(s.occupant!=null||!Suitable(s,actor)||range<9||range>66||(s.point-walker.transform.position).sqrMagnitude<100)continue;
                if(actor.LaunchTo(i,s.point)){Reserve(i,actor);return true;}
            }
            return false;
        }
        internal bool Reroute(BirdActor actor,Vector3 direction)
        {
            for(int i=0;i<sites.Count;i++)
            {
                Site s=sites[i];Vector3 delta=s.point-actor.Position;float r=delta.magnitude;
                if(s.occupant!=null||!Suitable(s,actor)||r<9||r>65||Vector3.Dot(delta.normalized,direction)<-.2f)continue;
                if(actor.ReplaceDestination(i,s.point)){Reserve(i,actor);return true;}
            }
            return false;
        }
        void LateUpdate()
        {
            if(walker==null||walker.menu.Paused||walker.menu.Choosing)return;float dt=Mathf.Min(Time.deltaTime,.06f);if(dt<=0)return;
            long tick=Probe.Active?System.Diagnostics.Stopwatch.GetTimestamp():0;Profiler.BeginSample("ABQ.Birds");try
            {
                frameBudget=0;Vector3 player=walker.transform.position;
                if(walker.Car!=null && walker.Car.Occupied)player=walker.Car.Root.position;
                double minute=walker.menu.SkyMinutes;
                bool night=minute>1260||minute<330;
                int count=0,target=night?2:Mathf.Clamp(Mathf.RoundToInt(activeLimit*(1-.65f*stormIntensity)),2,birds.Count);
                foreach(var bird in birds)
                {
                    if(!bird.Active)continue;
                    float dist=Vector3.Distance(player,bird.Position);
                    if(dist>retirementRadius && !Visible(bird.Position))
                    {Release(bird.Perch,bird);Release(bird.Destination,bird);bird.Hide();continue;}
                    count++;
                    bool threat=dist<bird.profile.fleeDistance || Time.unscaledTime<noiseUntil&&(bird.Position-noise).sqrMagnitude<850;
                    foreach(var car in cars)
                        if(car!=null && car.Occupied && (car.Root.position-bird.Position).sqrMagnitude<56)threat=true;
                    bird.Tick(dt,Vector3.Distance(Listener,bird.Position),threat);
                }
                scanTimer-=dt;
                if(scanTimer<=0){scanTimer=3;if((player-scanCentre).sqrMagnitude>900){scanCentre=player;Survey(new Vector3(player.x,0,player.z),5,6,true,true,true);}}
                timer-=dt;if(timer>0||count>=target)return;timer=.65f;
                foreach(var bird in birds)
                {
                    if(bird.Active)continue;
                    int start=rng.Next(Mathf.Max(1,sites.Count));
                    for(int i=0;i<sites.Count;i++)
                    {
                        int idx=(start+i)%sites.Count;Site s=sites[idx];float r=Vector3.Distance(s.point,player);
                        if(s.occupant!=null||!Suitable(s,bird)||r<15||r>activationRadius||Visible(s.point))continue;
                        if(s.ground&&bird.Crow&&rng.NextDouble()<.55)continue;
                        Reserve(idx,bird);bird.Spawn(idx,s.point,s.rotation);return;
                    }
                }
            }finally{Profiler.EndSample();if(tick!=0){double ms=(System.Diagnostics.Stopwatch.GetTimestamp()-tick)*1000.0/System.Diagnostics.Stopwatch.Frequency;UpdateSumMs+=ms;UpdateMaxMs=Math.Max(UpdateMaxMs,ms);UpdateSamples++;}}
        }
        // Isolated QA staging: choose the actual exterior contact from physics,
        // then let the ordinary Update / proximity / path planner drive the bird.
        internal bool StageGround(Vector3 location,out BirdActor actor)
        {
            actor=null;if(!Probe.Active)return false;
            if(!Physics.Raycast(location+Vector3.up*6,Vector3.down,out var hit,9,WorldMask,QueryTriggerInteraction.Ignore)||hit.normal.y<.8f||hit.point.y>.35f||walker.Interior.At(hit.point+Vector3.up*.2f)!=InteriorKind.Outside)return false;
            actor=birds.Find(x=>x.Crow&&!x.Active)??birds.Find(x=>x.Crow);
            if(actor==null)return false;
            if(actor.Active){Release(actor.Perch,actor);Release(actor.Destination,actor);actor.Hide();}
            int id=sites.Count;sites.Add(new Site{point=hit.point,rotation=Quaternion.identity,ground=true,allowCrow=true,allowPigeon=true});
            Reserve(id,actor);actor.Spawn(id,hit.point,Quaternion.identity);return true;
        }

        void OnDestroy(){if(instance==this)instance=null;}
        // QA can use read-only state and the actual normal scheduler, no fabricated model positions.
        internal int VisibleBirths=>visibleBirths;
        internal int VisibleRetirements=>visibleRetirements;
    }
}




