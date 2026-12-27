using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace ABQ
{
    // Fracture cells share an unbroken top surface until the impact wave arrives.
    // Once released, each fragment is a rigid, bevelled solid with its own flight.
    internal sealed class TableShards : IDisposable
    {
        const float Floor=.026f, Surface=.036f, X=.350f, Z=.191f, Pixels=1450f;
        readonly List<Piece> pieces=new(1150);
        readonly SurfaceMesh film=new("Liquid sheet"), frost=new("Frost"), loose=new("Cleaved glass");
        System.Random random;
        FrozenSheet source;
        int previousCount;
        float previousFreeze=-1, previousClosure=-1;
        bool moving;

        sealed class SurfaceMesh
        {
            readonly List<Vector3> pos=new(), normals=new();
            readonly List<int> indices=new();
            internal readonly Mesh Mesh;
            internal bool Visible=>indices.Count>0;
            internal SurfaceMesh(string name)
            {
                Mesh=new Mesh {name=name, indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
                Mesh.MarkDynamic();
            }
            internal void Reset(){pos.Clear();normals.Clear();indices.Clear();}
            internal void Face(Vector3 a,Vector3 b,Vector3 c)
            {
                Vector3 n=Vector3.Cross(b-a,c-a);
                float size=n.sqrMagnitude;
                if(size<1e-17f)return;
                n/=Sqrt(size);
                int start=pos.Count;
                pos.Add(a);pos.Add(b);pos.Add(c);
                normals.Add(n);normals.Add(n);normals.Add(n);
                indices.Add(start);indices.Add(start+1);indices.Add(start+2);
            }
            internal void Upload()
            {
                if(!Visible)return;
                Mesh.Clear();
                Mesh.SetVertices(pos);
                Mesh.SetNormals(normals);
                Mesh.SetTriangles(indices,0,false);
                Mesh.bounds=new Bounds(new Vector3(0,.12f,0),new Vector3(.74f,.46f,.43f));
            }
            internal void Dispose()
            {
                if(Application.isPlaying)UnityEngine.Object.Destroy(Mesh);
                else UnityEngine.Object.DestroyImmediate(Mesh);
            }
        }

        sealed class Piece
        {
            internal Vector2[] outline;
            internal Vector3[] local,world;
            internal Vector3 home,position,velocity,axis;
            internal Quaternion rotation=Quaternion.identity;
            internal float radius,spin,height,freeze,seed,birth=float.PositiveInfinity,last;
            internal int layer;
            internal bool settled,collected;
            internal float pickupAt;
            internal Vector3 pickupOrigin,pickupTarget;

            // Estimate the minimum required height using the actual tilted hull.
            internal void Step(float now)
            {
                while(last<now && !settled)
                {
                    float dt=Min(1f/90,now-last);
                    if(dt<=0)break;
                    last+=dt;
                    velocity.y-=9.81f*dt;
                    position+=velocity*dt;
                    rotation=Quaternion.AngleAxis(spin*dt,axis)*rotation;
                    float low=0;
                    foreach(var vertex in local)low=Min(low,(rotation*vertex).y);
                    float ground=height-low;
                    if(position.y<ground)
                    {
                        position.y=ground;
                        if(velocity.y<0)
                        {
                            velocity=new Vector3(velocity.x*.58f,-velocity.y*.29f,velocity.z*.58f);
                            spin*=-.42f;
                            if(velocity.y<.06f || last-birth>.7f)
                            {
                                settled=true;
                                // Land on the nearest broad face, leaving a small
                                // cant where pieces are stacked over other shards.
                                Vector3 face=rotation*Vector3.up;
                                if(face.y<0)face=-face;
                                var flat=Quaternion.FromToRotation(face,Vector3.up)*rotation;
                                rotation=Quaternion.Slerp(flat,rotation,.16f+seed*.29f);
                                float support=0;
                                foreach(var vertex in local)support=Min(support,(rotation*vertex).y);
                                position.y=height-support;
                            }
                        }
                    }
                    float dx=X-radius, dz=Z-radius;
                    if(Abs(position.x)>dx){velocity.x=-Sign(position.x)*Abs(velocity.x)*.46f;position.x=Clamp(position.x,-dx,dx);}
                    if(Abs(position.z)>dz){velocity.z=-Sign(position.z)*Abs(velocity.z)*.46f;position.z=Clamp(position.z,-dz,dz);}
                }
            }

            internal void EmitAt(SurfaceMesh target,Vector3 centre,Quaternion poseRotation,float scale)
            {
                if(scale<=.001f)return;
                var pose=Matrix4x4.TRS(centre,poseRotation,Vector3.one*scale);
                for(int i=0;i<local.Length;i++)world[i]=pose.MultiplyPoint3x4(local[i]);
                int n=world.Length/3;
                for(int i=0;i<n;i++)
                {
                    int j=(i+1)%n;
                    Vector3 a=world[i],b=world[j],c=world[n+i],d=world[n+j];
                    target.Face(a,c,d);target.Face(a,d,b);
                    if(layer<2)
                    {
                        target.Face(c,world[2*n+i],world[2*n+j]);
                        target.Face(c,world[2*n+j],d);
                    }
                }
                int top=layer<2?2*n:n;
                for(int i=2;i<n;i++)
                {
                    target.Face(world[0],world[i-1],world[i]);
                    target.Face(world[top],world[top+i],world[top+i-1]);
                }
            }

            internal void Emit(SurfaceMesh target,float closure)
            {
                float move=SmoothStep(0,1,InverseLerp(.08f+seed*.29f,.65f+seed*.31f,closure));
                if(move>=1)return;
                Vector3 centre=Vector3.Lerp(position,new Vector3(home.x*.12f,.079f,home.z*.12f),move);
                centre.y+=.074f*Sin(PI*move);
                EmitAt(target,centre,rotation,1-move);
            }
        }

        float Range(float a,float b)=>Lerp(a,b,(float)random.NextDouble());

        // Repeated oblique cuts leave long splinters and irregular polygonal slabs
        // without the uniform spacing or radial topology of a regular cell grid.
        void Split(List<Vector2> points,int depth)
        {
            Vector2 lo=points[0],hi=lo;
            float area=0;
            Vector2 prev=points[points.Count-1];
            foreach(Vector2 v in points)
            {
                lo=Vector2.Min(lo,v);hi=Vector2.Max(hi,v);
                area+=prev.x*v.y-prev.y*v.x;
                prev=v;
            }
            Vector2 span=hi-lo;
            if(depth>15 || (area<Range(.00043f,.00215f) && Max(span.x,span.y)<.076f) || Min(span.x,span.y)<.005f)
            {
                Add(points.ToArray(),0);
                return;
            }
            float a=(span.x>span.y?0:PI*.5f)+Range(-.96f,.96f);
            var axis=new Vector2(Cos(a),Sin(a));
            float low=float.MaxValue,high=float.MinValue;
            foreach(var v in points){float d=Vector2.Dot(v,axis);low=Min(low,d);high=Max(high,d);}
            float cut=Range(Lerp(low,high,.28f),Lerp(low,high,.72f));
            var first=new List<Vector2>(7);
            var second=new List<Vector2>(7);
            foreach(var v in points)
            {
                float d0=Vector2.Dot(prev,axis)-cut,d1=Vector2.Dot(v,axis)-cut;
                if((d0<0)!=(d1<0))
                {
                    var joint=Vector2.Lerp(prev,v,d0/(d0-d1));
                    first.Add(joint);second.Add(joint);
                }
                (d1<0?first:second).Add(v);
                prev=v;
            }
            Split(first,depth+1);
            Split(second,depth+1);
        }

        void Add(Vector2[] vertices,int layer)
        {
            int n=vertices.Length;
            Vector2 centre=Vector2.zero;
            foreach(var v in vertices)centre+=v;
            centre/=n;
            float seed=Range(0,1);
            float h=layer==0?Range(.0055f,.011f):layer==1?Range(.002f,.006f):Range(.001f,.0026f);
            var piece=new Piece {
                outline=vertices,layer=layer,seed=seed,
                local=new Vector3[n*3],world=new Vector3[n*3],
                home=new Vector3(centre.x,Surface-h*.5f,centre.y),
                height=Floor+(layer==0?Range(0,.0036f):Range(.006f,.013f)),
                freeze=Clamp01(.11f+Min(X-Abs(centre.x),Z-Abs(centre.y))*3.95f+
                         .09f*Sin(centre.x*47+centre.y*11)+Range(-.055f,.09f))
            };
            float width=Range(.71f,.98f),tip=Range(.6f,.96f);
            for(int i=0;i<n;i++)
            {
                Vector2 v=(vertices[i]-centre)*width;
                var radial=new Vector3(v.x,0,v.y);
                piece.local[i]=radial*Range(.68f,.95f)-Vector3.up*h*.5f;
                piece.local[n+i]=radial+Vector3.up*(layer==2?h*.5f:Range(.01f,.32f)*h);
                piece.local[2*n+i]=radial*tip+Vector3.up*(Range(.4f,.77f)*h);
                piece.radius=Max(piece.radius,radial.magnitude+.0006f);
            }
            pieces.Add(piece);
        }

        void Reset(FrozenSheet sheet,int number)
        {
            source=sheet;random=new System.Random(unchecked(number*3517+73813));
            pieces.Clear();
            Split(new List<Vector2>{new(-X,-Z),new(X,-Z),new(X,Z),new(-X,Z)},0);
            for(int i=0;i<760;i++)
            {
                int layer=i<310?1:2;
                float r=layer==1?Range(.004f,.02f):Range(.0013f,.005f);
                float ratio=Range(.18f,.64f),angle=Range(0,2*PI);
                var mid=new Vector2(Range(-X+r,X-r),Range(-Z+r,Z-r));
                var axis=new Vector2(Cos(angle),Sin(angle));
                var vertices=new Vector2[layer==1?random.Next(3,6):3];
                for(int j=0;j<vertices.Length;j++)
                {
                    float a=2*PI*(j+Range(-.24f,.24f))/vertices.Length;
                    vertices[j]=mid+r*(Cos(a)*axis+ratio*Sin(a)*Vector2.Perpendicular(axis));
                }
                Add(vertices,layer);
            }
            previousCount=0;previousClosure=previousFreeze=-1;moving=true;
        }

        static void Intact(SurfaceMesh surface,Piece piece)
        {
            var poly=piece.outline;
            for(int i=0;i<poly.Length;i++)
            {
                var a=new Vector3(poly[i].x,Surface,poly[i].y);
                Vector2 next=poly[(i+1)%poly.Length];
                var b=new Vector3(next.x,Surface,next.y);
                surface.Face(new Vector3(piece.home.x,Surface,piece.home.z),b,a);
                if(Abs(a.x-b.x)<.00001f && Abs(a.x)>.34999f || Abs(a.z-b.z)<.00001f && Abs(a.z)>.19099f)
                {
                    Vector3 offset=Vector3.down*(Surface-Floor);
                    surface.Face(a,b,b+offset);surface.Face(a,b+offset,a+offset);
                }
            }
        }

        void Release(Vector4 mark,bool final)
        {
            var impact=new Vector3((mark.x-MixingSession.Centre.x)/Pixels,Surface,
                                   (MixingSession.Centre.y-mark.y)/Pixels);
            float radius=FrozenSheet.Radius(mark.w)/Pixels;
            foreach(var piece in pieces)
            {
                if(!float.IsPositiveInfinity(piece.birth))continue;
                Vector3 offset=piece.home-impact;
                offset.y=0;
                float distance=offset.magnitude;
                if(!final && distance>radius*(.92f+piece.seed*.16f))continue;
                float energy=(.45f+.66f*mark.w)*(1-.69f*Clamp01(distance/radius));
                float a=Range(0,PI*2);
                var jitter=new Vector3(Cos(a),0,Sin(a));
                piece.position=piece.home;
                piece.birth=piece.last=mark.z+Min(.165f,distance*.68f);
                piece.velocity=energy*((offset.normalized+jitter*.46f)*Range(.09f,.47f)+
                    Vector3.up*Range(.34f,.92f+piece.layer*.24f));
                piece.axis=(jitter+Vector3.up*Range(-.9f,.9f)).normalized;
                piece.spin=energy*Range(186,937+piece.layer*320);
            }
        }

        internal bool PickCrystal(Vector2 canvas,float now)
        {
            Vector2 wanted=new((canvas.x-MixingSession.Centre.x)/Pixels,
                (MixingSession.Centre.y-canvas.y)/Pixels);
            int best=-1;float distance=.16f;
            for(int i=0;i<pieces.Count;i++)
            {
                var piece=pieces[i];
                if(piece.collected || piece.layer==0 || float.IsPositiveInfinity(piece.birth) || piece.birth>now)continue;
                float d=Vector2.Distance(new Vector2(piece.position.x,piece.position.z),wanted);
                if(d<distance){distance=d;best=i;}
            }
            if(best<0)return false;
            var picked=pieces[best];
            picked.collected=true;
            picked.pickupAt=now;
            picked.pickupOrigin=picked.position;
            picked.pickupTarget=new Vector3(0,.155f,0);
            picked.settled=true;
            moving=true;
            return true;
        }

        internal void Draw(BenchDraw b,MixingSession s,Color tint)
        {
            if(source!=s.Sheet)Reset(s.Sheet,s.Number);
            if(s.Closure>=.999f)return;
            if(moving || previousCount!=source.Count || previousFreeze!=s.Frozen || previousClosure!=s.Closure)
            {
                while(previousCount<source.Count)
                {
                    var mark=source.Marks[previousCount++];
                    Release(mark,source.Complete && previousCount==source.Count);
                }
                film.Reset();frost.Reset();loose.Reset();moving=false;
                float gather=s.Phase==MixingSession.Stage.Collect ?
                    (s.AutoCollect>0?.55f+.45f*s.AutoCollect:0) :
                    s.Phase>=MixingSession.Stage.Assay && s.Phase<MixingSession.Stage.Wrap ? 1 : s.Closure;
                foreach(var piece in pieces)
                {
                    if(piece.collected)
                    {
                        float t=Clamp01((s.Elapsed-piece.pickupAt)/.34f);
                        if(t>=1)continue;
                        moving=true;
                        Vector3 centre=Vector3.Lerp(piece.pickupOrigin,piece.pickupTarget,SmoothStep(0,1,t));
                        centre.y+=.04f*Sin(PI*t);
                        piece.EmitAt(loose,centre,Quaternion.Slerp(piece.rotation,Quaternion.identity,t),1-t);
                        continue;
                    }
                    if(piece.birth>s.Elapsed)
                    {
                        if(piece.layer==0)Intact(piece.freeze<=s.Frozen?frost:film,piece);
                        if(!float.IsPositiveInfinity(piece.birth))moving=true;
                    }
                    else
                    {
                        piece.Step(s.Elapsed);
                        moving|=!piece.settled;
                        piece.Emit(loose,gather);
                    }
                }
                film.Upload();frost.Upload();loose.Upload();
                previousFreeze=s.Frozen;previousClosure=s.Closure;
            }
            if(s.Phase==MixingSession.Stage.Freeze && s.Frozen>.12f)
            {
                // A smooth frozen body sits under the fractured edge, so the freeze stage reads as a solid volume.
                // Leave a clear enamel margin around the frozen body so the
                // volume cannot visually spill over the tray lip.
                b.Oval(new Vector3(0,Surface-.001f,0),new Vector3(.31f,.006f,.16f),Quaternion.identity,
                    new Color32(190,211,217,255),.48f,.04f);
            }
            if(film.Visible)b.Crystal(film.Mesh,
                Color.Lerp(tint,new Color32(150,180,185,255),.30f),.68f);
            if(frost.Visible)b.Crystal(frost.Mesh,Color.Lerp(tint,new Color32(218,231,233,255),.28f),.08f);
            if(loose.Visible)b.Crystal(loose.Mesh,tint,.93f);
            if(s.Phase==MixingSession.Stage.Freeze && s.Frozen>.18f)
            {
                int count=Min(26,3+RoundToInt(23*s.Frozen));
                for(int i=0;i<count;i++)
                {
                    float a=i*2.399f+.37f*Sin(i*4.1f),r=.045f+Repeat(i*.071f,.17f);
                    Vector3 p=new(Cos(a)*r,.042f+.004f*Sin(i*3.7f),Sin(a)*r*.53f);
                    var shade=Color.Lerp(new Color32(170,193,201,255),tint,.38f+.12f*Sin(i));
                    b.Oval(p,new Vector3(.012f+.003f*(i%4),.004f+.003f*(i%3),.007f+.002f*(i%5)),
                        Quaternion.Euler(i*17,i*31,i*23),shade,.68f,.08f);
                }
            }
        }

        public void Dispose()
        {
            film.Dispose();frost.Dispose();loose.Dispose();
        }
    }
}
