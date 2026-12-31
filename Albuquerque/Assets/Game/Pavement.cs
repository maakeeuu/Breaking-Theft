using System.Collections.Generic;
using UnityEngine;

namespace ABQ
{
    // One trace lies to the right of each lane. Inside Piermont the actual
    // path is fitted to the pavement mask, not the width of the GPS line.
    internal sealed class Pavement
    {
        internal sealed class Run
        {
            internal readonly StreetPlan.Trace Path;
            internal readonly bool Urban;
            internal readonly Vector3 Outward;
            internal readonly List<Transfer> Front=new(),Back=new();
            internal Run(List<Vector3> samples,bool urban)
            {
                Path=new StreetPlan.Trace(samples);
                Urban=urban;
                Outward=Vector3.Cross(Vector3.up,Path.Tangent(Path.Length*.5f));
            }
        }

        internal readonly struct Transfer
        {
            internal readonly Run Next;
            internal readonly bool Forward,Cross;
            internal readonly Vector3 Entry;
            internal Transfer(Run next,bool forward,Vector3 start,bool crosses)
            {
                Next=next;Forward=forward;Entry=start;Cross=crosses;
            }
        }

        internal readonly List<Run> Runs=new(132);
        internal int Walks,Crossings,Corners;
        static readonly float[] offsets={0,.41f,-.41f,.84f,-.84f,1.27f,-1.27f,1.7f,-1.7f,2.13f,-2.13f,2.56f,-2.56f};
        internal static Vector3 Floor(Vector3 p)
        {
            p.y=Street.Height(p)+.012f;
            return p;
        }

        static bool District(Vector3 p)=>Mathf.Abs(p.x)<PiermontDistrict.Extent-1 && Mathf.Abs(p.z)<PiermontDistrict.Extent-1;
        static bool BusyBlock(Vector3 p)
        {
            if(District(p))return true;
            foreach(var store in Outfitters.Sites)if((p-store).sqrMagnitude<121*121)return true;
            if((p-BloodCargoProps.Shop).sqrMagnitude<128*128)return true;
            if((p-CityBuildings.SaulOfficeCentre).sqrMagnitude<260*260 ||
               (p-CityBuildings.SchoolCentre).sqrMagnitude<240*240 ||
               (p-CityBuildings.CarWashCentre).sqrMagnitude<174*174 ||
               (p-CityBuildings.LosPollosCentre).sqrMagnitude<155*155)return true;
            for(int i=0;i<FuelStations.SiteCount;i++)if((p-FuelStations.CentreAt(i)).sqrMagnitude<115*115)return true;
            return false;
        }
        static bool WalkPoint(StreetPlan.Lane l,float distance,out Vector3 p)
        {
            var tangent=l.Road.Tangent(distance);
            var toward=Vector3.Cross(Vector3.up,tangent);
            var centre=l.Road.At(distance)-toward*l.Offset;
            float side=l.Width*.5f+.96f;
            p=centre+toward*side;
            if(!BusyBlock(p)||Street.IsRamp(p))return false;
            if(District(p))
            {
                float best=float.MaxValue;
                foreach(float shift in offsets)
                {
                    float d=side+shift;
                    if(d<3.6f)continue;
                    Vector3 test=centre+toward*d;
                    if(!PiermontDistrict.Footpath(test))continue;
                    float score=Mathf.Abs(shift)*.62f;
                    if(!PiermontDistrict.Footpath(test-toward*.49f))score+=2.6f;
                    if(!PiermontDistrict.Footpath(test+toward*.49f))score+=1.2f;
                    if(score<best){p=test;best=score;}
                }
                if(best==float.MaxValue)return false;
            }
            p=Floor(p);
            return true;
        }

        internal static bool Free(Vector3 foot,float radius=.28f)
        {
            return !Physics.CheckCapsule(foot+Vector3.up*(radius+.145f),foot+Vector3.up*1.52f,radius,1,QueryTriggerInteraction.Ignore);
        }
        internal static bool Passable(Vector3 a,Vector3 b,float radius=.25f)
        {
            var d=b-a;
            if(d.sqrMagnitude<.0004f)return true;
            return !Physics.CapsuleCast(a+Vector3.up*(radius+.175f),a+Vector3.up*1.413f,radius,d.normalized,
                d.magnitude,1,QueryTriggerInteraction.Ignore);
        }
        internal Pavement(StreetPlan city)
        {
            var chunk=new List<Vector3>(128);
            void Append()
            {
                if(chunk.Count>=5)
                {
                    var path=new List<Vector3>{chunk[0]};
                    for(int i=1;i<chunk.Count-1;i++)
                    {
                        Vector3 smoothed=(chunk[i-1]+chunk[i]*2+chunk[i+1])*.25f;
                        path.Add(Floor(smoothed));
                    }
                    path.Add(chunk[^1]);
                    var r=new Run(path,District(path[path.Count/2]));
                    if(r.Path.Length>8.5f){Runs.Add(r);if(r.Urban)Walks++;}
                }
                chunk.Clear();
            }
            foreach(var road in city.Lanes)
            {
                for(float s=.2f;s<road.Length-.14f;)
                {
                    bool here=WalkPoint(road,s,out var p);
                    if(!here || chunk.Count>0 && ((p-chunk[^1]).sqrMagnitude>10.9f || Mathf.Abs(p.y-chunk[^1].y)>.57f))Append();
                    if(here)chunk.Add(p);
                    s+=here?1.87f:BusyBlock(road.Road.At(s))?1.03f:24;
                }
                Append();
            }
            // Build links in both directions. A person waits at a kerb, checks
            // both streams and aims at the opposite landing, never at the road centre.
            foreach(var a in Runs)
            {
                Connect(a,true);
                Connect(a,false);
            }
        }
        void Connect(Run a,bool forward)
        {
            var start=a.Path.At(forward?a.Path.Length:0);
            var here=forward?a.Front:a.Back;
            foreach(var b in Runs)
            {
                if(a==b)continue;
                for(int i=0;i<2;i++)
                {
                    var end=b.Path.At(i==0?0:b.Path.Length);
                    var gap=end-start;
                    float dist=gap.magnitude;
                    if(dist>15.9f || dist<.16f || Mathf.Abs(gap.y)>1.17f)continue;
                    if(dist>5 && Mathf.Abs(Vector3.Dot(a.Path.Tangent(forward?a.Path.Length:0),b.Path.Tangent(i==0?0:b.Path.Length)))<.81f)continue;
                    bool street=false;
                    bool legal=true;
                    for(float t=.5f;t<dist;t+=.78f)
                    {
                        var p=start+gap*(t/dist);
                        if(District(p))
                        {
                            if(PiermontDistrict.Roadway(p))street=true;
                            else if(!PiermontDistrict.Footpath(p) && dist>5)legal=false;
                        }
                        else if(dist>5)street=true;
                    }
                    if(!legal || !Passable(start,end))continue;
                    here.Add(new Transfer(b,i==0,end,street));
                    if(street)Crossings++;else Corners++;
                }
            }
        }
    }
}
