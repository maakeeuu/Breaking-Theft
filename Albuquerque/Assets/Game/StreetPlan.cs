using System.Collections.Generic;
using UnityEngine;

namespace ABQ
{
    public sealed partial class PauseMenu
    {
        internal StreetPlan StreetPlan()
        {
            EnsureNavigationGraph();
            float Width(Vector2 mid)
            {
                float best=0;
                foreach(var r in MapRoads)
                {
                    Vector2 d=r.b-r.a;
                    float t=Vector2.Dot(mid-r.a,d)/Mathf.Max(.001f,d.sqrMagnitude);
                    if(t<-.001f || t>1.001f || (r.a+t*d-mid).sqrMagnitude>.065f)continue;
                    best=Mathf.Max(best,r.width);
                }
                return best>0?best:10.1f;
            }
            // GPS can reach a trial start. Do not send through traffic or
            // sidewalk walkers down a runway or its return lane.
            bool Closed(Vector2 a,Vector2 b)
            {
                foreach(var road in MapRoads)
                {
                    if(!road.course)continue;
                    var axis=road.vertical?Vector2.up:Vector2.right;
                    var side=road.vertical?Vector2.right:Vector2.up;
                    if(Mathf.Abs(Vector2.Dot(a,side)-road.coordinate)>.21f ||
                       Mathf.Abs(Vector2.Dot(b,side)-road.coordinate)>.21f)continue;
                    float x=Vector2.Dot(a,axis),y=Vector2.Dot(b,axis);
                    if(Mathf.Min(x,y)>=road.start-.21f && Mathf.Max(x,y)<=road.end+.21f)return true;
                }
                return false;
            }
            var streets=new List<List<int>>(navigationEdges.Count);
            for(int i=0;i<navigationEdges.Count;i++)
            {
                var open=new List<int>(navigationEdges[i].Count);
                foreach(int j in navigationEdges[i])
                    if(!Closed(navigationNodes[i],navigationNodes[j]))open.Add(j);
                streets.Add(open);
            }
            return new StreetPlan(navigationNodes,streets,Width);
        }
    }

    // One directed lane per direction. Survey vertices carry width and curvature,
    // but only junctions, sharp corners and termini need driving decisions.
    internal sealed class StreetPlan
    {
        internal sealed class Junction
        {
            internal readonly Vector3 Centre;
            internal readonly List<Lane> Exits=new(4);
            internal Traffic.Agent Owner;
            internal bool Crossing=>Exits.Count>2;
            internal Junction(Vector3 p){Centre=p;}
        }

        internal sealed class Trace
        {
            internal readonly Vector3[] Points;
            internal readonly float[] Chain;
            internal readonly float Length;

            internal Trace(List<Vector3> samples)
            {
                Points=samples.ToArray();
                Chain=new float[Points.Length];
                for(int i=1;i<Points.Length;i++)
                    Chain[i]=Chain[i-1]+Vector3.Distance(Points[i-1],Points[i]);
                Length=Chain[Chain.Length-1];
            }

            internal Vector3 At(float s)
            {
                int a=0,b=Points.Length-1;
                while(b-a>1)
                {
                    int mid=(a+b)>>1;
                    if(s<Chain[mid])b=mid;else a=mid;
                }
                return Vector3.Lerp(Points[a],Points[b],(s-Chain[a])/Mathf.Max(.0001f,Chain[b]-Chain[a]));
            }
            internal Vector3 Tangent(float s)=> (At(s+.55f)-At(s-.55f)).normalized;

            internal float Nearest(Vector3 p,out float along)
            {
                float best=float.MaxValue;
                along=0;
                for(int i=1;i<Points.Length;i++)
                {
                    Vector3 a=Points[i-1],d=Points[i]-a;
                    float t=Mathf.Clamp01(Vector3.Dot(p-a,d)/Mathf.Max(.001f,d.sqrMagnitude));
                    float sq=(p-a-t*d).sqrMagnitude;
                    if(sq>=best)continue;
                    best=sq;along=Mathf.Lerp(Chain[i-1],Chain[i],t);
                }
                return Mathf.Sqrt(best);
            }
        }

        internal sealed class Lane
        {
            internal readonly Junction Start,End;
            internal readonly Trace Road;
            internal readonly float Width,Limit,Offset;
            internal readonly List<Bend> Choices=new(4);
            internal readonly Vector3 In,Out;
            internal readonly bool Stop;
            internal float Length=>Road.Length;
            internal Lane(Junction start,Junction end,List<Vector3> pts,float width)
            {
                Start=start;End=end;Width=width;Offset=Mathf.Clamp(width*.224f,1.8f,3.04f);
                Limit=width>=13?23.6f:width>=10.8f?15.6f:width>9?10.3f:12.3f;
                In=(pts[1]-pts[0]).normalized;
                Out=(pts[^1]-pts[^2]).normalized;
                Stop=(end.Centre-new Vector3(12.763f,0,-22.703f)).sqrMagnitude<.25f && Out.z>.7f ||
                    (end.Centre-new Vector3(228.491f,0,202.206f)).sqrMagnitude<.25f && Out.z<-.7f;
                var lane=new List<Vector3>(pts.Count*4);
                for(int i=0;i<pts.Count;i++)
                {
                    var r=i==0?In:i==pts.Count-1?Out:
                        ((pts[i]-pts[i-1]).normalized+(pts[i+1]-pts[i]).normalized).normalized;
                    lane.Add(pts[i]+Vector3.Cross(Vector3.up,r)*Offset);
                }
                float cutIn=Mathf.Min(6.6f,(pts[1]-pts[0]).magnitude*.42f);
                float cutOut=Mathf.Min(6.6f,(pts[^1]-pts[^2]).magnitude*.42f);
                lane[0]+=In*cutIn;
                lane[^1]-=Out*cutOut;
                var smooth=new List<Vector3>{lane[0]};
                for(int i=1;i<lane.Count-1;i++)
                {
                    var p=lane[i];
                    var a=Vector3.MoveTowards(p,lane[i-1],Mathf.Min(8,Vector3.Distance(lane[i-1],p)*.4f));
                    var b=Vector3.MoveTowards(p,lane[i+1],Mathf.Min(8,Vector3.Distance(lane[i+1],p)*.4f));
                    for(int j=0;j<=5;j++)
                    {
                        float t=j*.2f;
                        smooth.Add(Vector3.Lerp(Vector3.Lerp(a,p,t),Vector3.Lerp(p,b,t),t));
                    }
                }
                smooth.Add(lane[^1]);
                Road=new Trace(smooth);
            }

            internal void Link()
            {
                foreach(var next in End.Exits)
                {
                    if(next.End==Start && Vector3.Dot(Out,next.In)<-.94f && End.Exits.Count>1)continue;
                    Choices.Add(new Bend(this,next));
                }
                if(Choices.Count==0)Choices.Add(new Bend(this,End.Exits[0]));
            }
        }

        internal sealed class Bend
        {
            internal readonly Lane Next;
            internal readonly Trace Curve;
            internal readonly float Angle,Limit;
            internal int Signal=>Angle< -26?-1:Angle>26?1:0;
            internal Bend(Lane prior,Lane next)
            {
                Next=next;
                Angle=Vector3.SignedAngle(prior.Out,next.In,Vector3.up);
                float turn=Mathf.Abs(Angle);
                Limit=turn>145?3.15f:Mathf.Min(Mathf.Min(prior.Limit,next.Limit),
                    Mathf.Lerp(24,Angle>0?4.7f:6.1f,Mathf.SmoothStep(0,1,Mathf.InverseLerp(6,89,turn))));
                var a=prior.Road.At(prior.Length);
                var b=next.Road.At(0);
                float handle=turn>145?Mathf.Min(5.1f,prior.Width*.47f):
                    Mathf.Clamp(Vector3.Distance(a,b)*(.34f+.073f*Mathf.Clamp01(turn/90)),.1f,7);
                var p=a+prior.Out*handle;
                var q=b-next.In*handle;
                var pts=new List<Vector3>(21);
                for(int i=0;i<=20;i++)
                {
                    float t=i*.05f,u=1-t;
                    pts.Add(a*(u*u*u)+p*(3*u*u*t)+q*(3*t*t*u)+b*(t*t*t));
                }
                Curve=new Trace(pts);
            }
        }

        internal readonly List<Lane> Lanes=new();
        internal readonly List<Junction> Nodes=new();
        internal StreetPlan(List<Vector2> nodes,List<List<int>> edges,System.Func<Vector2,float> width)
        {
            var junctions=new Junction[nodes.Count];
            Vector3 Point(int i)=>new(nodes[i].x,0,nodes[i].y);
            for(int i=0;i<nodes.Count;i++)
            {
                var nb=edges[i];
                if(nb.Count==0)continue;
                if(nb.Count==2)
                {
                    Vector2 d=(nodes[nb[0]]-nodes[i]).normalized,e=(nodes[nb[1]]-nodes[i]).normalized;
                    if(Vector2.Dot(d,e)<-.61f)continue;
                }
                Nodes.Add(junctions[i]=new Junction(Point(i)));
            }
            for(int i=0;i<nodes.Count;i++)if(junctions[i]!=null)
            foreach(int neighbor in edges[i])
            {
                var pts=new List<Vector3>{Point(i)};
                int last=i,at=neighbor;
                float longest=0,w=0;
                for(int j=0;j<nodes.Count;j++)
                {
                    float length=Vector2.Distance(nodes[last],nodes[at]);
                    if(length>longest){w=width(.5f*(nodes[last]+nodes[at]));longest=length;}
                    if(junctions[at]!=null || (Point(at)-pts[^1]).sqrMagnitude>4f)pts.Add(Point(at));
                    if(junctions[at]!=null)break;
                    var nb=edges[at];int k=nb[0]==last?nb[1]:nb[0];
                    last=at;at=k;
                }
                if(junctions[at]==null || pts.Count<2)continue;
                // Don't let a short survey segment at a stop sign shrink the
                // intersection to less than the turning radius of a normal car.
                while(pts.Count>2 && (pts[1]-pts[0]).sqrMagnitude<156 && Straight(pts[0],pts[1],pts[2]))pts.RemoveAt(1);
                while(pts.Count>2 && (pts[^2]-pts[^1]).sqrMagnitude<156 && Straight(pts[^1],pts[^2],pts[^3]))pts.RemoveAt(pts.Count-2);
                var path=new Lane(junctions[i],junctions[at],pts,w);
                if(path.Length<.01f)continue;
                junctions[i].Exits.Add(path);
                Lanes.Add(path);
            }
            foreach(var lane in Lanes)lane.Link();
        }
        static bool Straight(Vector3 a,Vector3 b,Vector3 c)=>Vector3.Dot((b-a).normalized,(c-b).normalized)>.982f;

        internal bool OnRoad(Vector3 p,float margin=0)
        {
            p.y=0;
            foreach(var lane in Lanes)
            {
                if(lane.Road.Nearest(p,out var along)>lane.Width*.5f+margin+lane.Offset)continue;
                var mid=lane.Road.At(along)-Vector3.Cross(Vector3.up,lane.Road.Tangent(along))*lane.Offset;
                if(Vector3.Distance(p,mid)<lane.Width*.5f+margin)return true;
            }
            foreach(var j in Nodes)if((j.Centre-p).sqrMagnitude<(7+margin)*(7+margin))return true;
            return false;
        }
    }
}
