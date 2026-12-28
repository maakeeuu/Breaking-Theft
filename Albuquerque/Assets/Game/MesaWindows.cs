using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ABQ
{
    // A query result from the live car pose, never an extra world collider or a wheel/door hull.
    internal struct MesaSurface
    {
        internal Vector3 Point, Normal;
        internal float Distance;
        internal string Name;
        internal Transform SurfacePose;
        internal int Pane;
    }

    internal sealed partial class Car
    {
        internal int BrokenWindows => model.Windows.Broken;
        internal bool WindshieldBroken=>model.Windows.FrontBroken;
        internal float WindshieldGlassFraction=>model.Windows.GlassFraction;
        internal int WindshieldCrackVertices=>model.Windows.CrackVertices;
        internal string GlassName(int pane)=>model.Windows.PaneName(pane);
        internal int GlassImpacts(int pane)=>model.Windows.Impacts(pane);
        internal int GlassHoles(int pane)=>model.Windows.Holes(pane);
        internal float GlassFraction(int pane)=>model.Windows.Fraction(pane);
        internal int GlassCracks(int pane)=>model.Windows.Cracks(pane);
        internal int GlassPattern(int pane)=>model.Windows.Pattern(pane);
        internal int GlassBranches(int pane)=>model.Windows.Branches(pane);
        internal int GlassRings(int pane)=>model.Windows.Rings(pane);
        internal float GlassCrackCoverage(int pane)=>model.Windows.Coverage(pane);
        internal Vector3 GlassImpactPoint(int pane)=>model.Windows.ImpactPoint(pane);
        internal Vector3 GlassAim(int pane,int shot,out Vector3 outward)=>model.Windows.AimPoint(pane,shot,out outward);
        internal bool CrossWindshield(Vector3 from,Vector3 to,Vector3 incoming)
            => model.Windows.CrossFront(from,to,incoming);
        internal bool TryRaySurface(Ray ray, float maxDistance, out MesaSurface hit)
            => model.Windows.Query(ray,maxDistance,out hit);
        internal void StrikeSurface(MesaSurface hit, Vector3 incoming)
        {
            if(model.Tires.Strike(hit.SurfacePose))return;
            model.Windows.Shatter(hit,incoming,model.Root.forward*speed);
        }
    }

    // Only the nine independently audited glass sections are breakable. Other rendered
    // triangles still occlude them, including the seats, posts, closed body and moving door.
    internal sealed partial class MesaWindows : System.IDisposable
    {
        static readonly string[] Names = { "MesaGlass/FrontWindshield","MesaGlass/FrontPassenger",
            "MesaGlass/FrontDriver","MesaGlass/RearSideLeft","MesaGlass/RearSideRight",
            "MesaGlass/QuarterLeft","MesaGlass/QuarterRight","MesaGlass/RearHatchUpper",
            "MesaGlass/RearHatchLower" };
        static readonly string[] ElCaminoNames={"JEC_Glass_Windshield","JEC_Glass_Passenger","JEC_Glass_Driver","JEC_Glass_Rear",
            "JEC_Glass_Quarter_L","JEC_Glass_Quarter_R"};
        readonly string[] names;
        const int ChunkSize = 48;
        readonly List<Part> parts = new();
        readonly Part[] byPane = new Part[9];
        readonly MesaGlassBurst.Template[] artwork = new MesaGlassBurst.Template[9];
        readonly MesaGlassBurst[] bursts = new MesaGlassBurst[2];
        readonly Transform root;
        readonly AudioClip chime;
        readonly WindshieldFilm[] films=new WindshieldFilm[9];
        internal float GlassFraction=>Fraction(0);
        internal int CrackVertices=>Cracks(0);
        internal string PaneName(int id)=>id>=0 && id<names.Length?names[id]:null;
        internal int PaneCount=>names.Length;
        internal int Impacts(int id)=>films[id]?.Impacts??0;
        internal int Holes(int id)=>films[id]?.Holes??0;
        internal float Fraction(int id)=>films[id]?.Fraction??1;
        internal int Cracks(int id)=>films[id]?.CrackVertices??0;
        internal int Pattern(int id)=>films[id]?.PatternSeed??0;
        internal int Branches(int id)=>films[id]?.Branches??0;
        internal int Rings(int id)=>films[id]?.Rings??0;
        internal float Coverage(int id)=>films[id]?.CrackCoverage??0;
        internal Vector3 ImpactPoint(int id)=>byPane[id].Pose.TransformPoint(films[id].ImpactPoint);
        internal Vector3 AimPoint(int id,int shot,out Vector3 outward)
        {
            var p=byPane[id];var f=films[id];
            outward=p.Pose.TransformDirection(f.Normal);
            return p.Pose.TransformPoint(f.SightPoint(shot));
        }
        int damageVersion, removed, nextBurst;
        internal int Broken { get; private set; }

        sealed class Part
        {
            internal Transform Pose;
            internal MeshRenderer View;
            internal MeshFilter Filter;
            internal Mesh Original, BrokenCopy, PrivateSolid;
            internal string Name;
            internal Data Geometry;
            internal int LastVersion;
            internal int[] PerFace;
        }

        // Importer optimizes triangles for locality. Small bounds skip most faces without
        // allocating query colliders, changing the movement matrix, or rebuilding a physics mesh.
        sealed class Data
        {
            internal readonly int[] Index;
            internal readonly List<Vector3> Vertex = new();
            internal readonly Bounds[] Chunks;
            internal Bounds Bounds;
            internal Data(Mesh mesh)
            {
                Index=mesh.triangles;
                Chunks=new Bounds[(Index.Length/3+ChunkSize-1)/ChunkSize];
                Refit(mesh);
            }
            internal void Refit(Mesh mesh)
            {
                mesh.GetVertices(Vertex);
                Bounds=mesh.bounds;
                for(int start=0,k=0;start<Index.Length;start+=ChunkSize*3,k++)
                {
                    Vector3 lo=Vertex[Index[start]],hi=lo;
                    int end=Mathf.Min(Index.Length,start+ChunkSize*3);
                    for(int i=start+1;i<end;i++)
                    {
                        Vector3 p=Vertex[Index[i]];
                        lo=Vector3.Min(lo,p); hi=Vector3.Max(hi,p);
                    }
                    var box=new Bounds();box.SetMinMax(lo,hi);Chunks[k]=box;
                }
            }
        }

        internal MesaWindows(Transform car,bool elCamino=false)
        {
            root=car;names=elCamino?ElCaminoNames:Names;
            var shared=new Dictionary<Mesh,Data>();
            foreach(var view in car.GetComponentsInChildren<MeshRenderer>())
            {
                var filter=view.GetComponent<MeshFilter>();
                var m=filter?filter.sharedMesh:null;
                if(!m || !m.isReadable || m.subMeshCount!=1 || m.GetTopology(0)!=MeshTopology.Triangles)continue;
                if(!shared.TryGetValue(m,out var data))shared.Add(m,data=new Data(m));
                var part=new Part{Pose=view.transform,View=view,Filter=filter,Original=m,Name=view.name,Geometry=data};
                parts.Add(part);
                int[] ids;
                if(elCamino?TryIdentifyAuthored(view.name,data,out ids):TryIdentify(view.name,data,out ids))
                {
                    part.PerFace=ids;
                    var normals=m.normals;
                    var uv=m.uv;
                    for(int id=0;id<byPane.Length;id++)
                    {
                        if(System.Array.IndexOf(ids,id)<0)continue;
                        byPane[id]=part;
                        artwork[id]=new MesaGlassBurst.Template(data.Vertex,data.Index,ids,id,normals,uv,tempered:id!=0);
                        films[id]=new WindshieldFilm(view,data.Vertex,data.Index,ids,id,normals,uv);
                    }
                }
            }
            chime=MesaGlassBurst.MakeChime();
            for(int i=0;i<bursts.Length;i++)bursts[i]=MesaGlassBurst.Make();
            if(elCamino)for(int id=0;id<4;id++)if(byPane[id]==null)
                throw new System.InvalidOperationException("Missing readable El Camino pane: "+names[id]);
        }
        internal void GeometryChanged() => ++damageVersion;

        internal bool Damaged
        {
            get
            {
                for(int i=0;i<names.Length;i++)if(films[i]!=null && films[i].Impacts>0)return true;
                return false;
            }
        }

        internal float Health
        {
            get
            {
                float sum=0;int count=0;
                for(int i=0;i<names.Length;i++)
                {
                    var pane=films[i];
                    if(pane==null)continue;
                    // A cracked pane can retain its entire physical area.
                    sum+=pane.Stress?.55f:pane.Fraction;
                    count++;
                }
                return count==0?1:sum/count;
            }
        }

        internal void Restore()
        {
            foreach(var film in films)film?.Restore();
            foreach(var p in parts)
            {
                if(p.PerFace==null)continue; // glass service never replaces dented bodywork
                if(p.Filter)p.Filter.sharedMesh=p.Original;
                if(p.BrokenCopy)Object.Destroy(p.BrokenCopy);
                p.BrokenCopy=null;p.PrivateSolid=null;p.LastVersion=0;
                if(p.View)p.View.enabled=true;
            }
            removed=0;Broken=0;damageVersion++;
        }

        // Each El Camino pane is a separately authored mesh, not a guessed
        // component of Mesa's combined material groups. All its real triangles
        // get the same pane identity, so cracking/shatter and occlusion share
        // the same proven runtime code and private mesh copies.
        static bool TryIdentifyAuthored(string key,Data data,out int[] ids)
        {
            ids=null;int id=System.Array.IndexOf(ElCaminoNames,key);
            if(id<0 || data.Index.Length<3)return false;
            ids=new int[data.Index.Length/3];System.Array.Fill(ids,id);return true;
        }

        // Components use shared indices, not index ranges, so importer vertex/triangle
        // optimization may reorder them freely. Fail closed if a future mesh revision disagrees.
        static bool TryIdentify(string key, Data data, out int[] faceIds)
        {
            faceIds=null;
            int faces=data.Index.Length/3, vertices=data.Vertex.Count;
            if(!(key=="Body__Windshield" && faces==207 && vertices==141
              || key=="Door__Windshield" && faces==15 && vertices==16
              || key=="Body__DarkGlass" && faces==24 && vertices==26
              || key=="Body__RearGlass" && faces==24 && vertices==26
              || key=="Liftglass__RearGlass" && faces==240 && vertices==175))return false;
            var parent=new int[vertices];for(int i=0;i<vertices;i++)parent[i]=i;
            int RootOf(int a) {while(parent[a]!=a){parent[a]=parent[parent[a]];a=parent[a];}return a;}
            for(int i=0;i<data.Index.Length;i+=3)
            {
                int a=RootOf(data.Index[i]);
                parent[RootOf(data.Index[i+1])]=a;parent[RootOf(data.Index[i+2])]=a;
            }
            var faceCount=new int[vertices];var points=new int[vertices];var sum=new float[vertices];
            for(int i=0;i<vertices;i++){int j=RootOf(i);points[j]++;sum[j]+=data.Vertex[i].x;}
            for(int i=0;i<faces;i++)faceCount[RootOf(data.Index[3*i])]++;
            var idOf=new int[vertices];int mask=0;
            for(int j=0;j<vertices;j++)
            {
                int f=faceCount[j],v=points[j],id=-1;if(v==0)continue;
                float x=sum[j]/v;
                if(key=="Body__Windshield")id=f==192 && v==125?0:f==15 && v==16 && x>.6f?1:-1;
                if(key=="Door__Windshield" && f==15 && v==16)id=2;
                if(key=="Body__DarkGlass" && f==12 && v==13 && Mathf.Abs(x)>.6f)id=x<0?3:4;
                if(key is "Body__RearGlass" or "Liftglass__RearGlass")
                    id=f==144 && v==100?7:f==96 && v==75?8:f==12 && v==13 && Mathf.Abs(x)>.6f?(x<0?5:6):-1;
                if(id<0 || (mask&(1<<id))!=0)return false;
                mask|=1<<id;idOf[j]=id;
            }
            int expected = key=="Body__Windshield"?3:key=="Door__Windshield"?4:key=="Body__DarkGlass"?24:
                key=="Body__RearGlass"?96:384;
            if(mask!=expected)return false;
            faceIds=new int[faces];
            for(int i=0;i<faces;i++)faceIds[i]=idOf[RootOf(data.Index[i*3])];
            return true;
        }

        // A finite 2-sided intersection. Distance is a world-ray parameter; normals face
        // the incident ray so an interior view works as well as an exterior view.
        static bool Triangle(Ray ray,Vector3 a,Vector3 b,Vector3 c,float limit,out float hit,out Vector3 normal)
        {
            hit=0;normal=default;var ab=b-a;var ac=c-a;
            var p=Vector3.Cross(ray.direction,ac);
            float det=Vector3.Dot(ab,p);if(Mathf.Abs(det)<.00000001f)return false;
            var t=ray.origin-a;float u=Vector3.Dot(t,p)/det;
            if(u<-.00001f || u>1.00001f)return false;
            var q=Vector3.Cross(t,ab);float v=Vector3.Dot(ray.direction,q)/det;
            if(v<-.00001f || u+v>1.00001f)return false;
            hit=Vector3.Dot(ac,q)/det;
            if(hit<.00005f || hit>limit)return false;
            normal=Vector3.Cross(ab,ac);
            if(Vector3.Dot(normal,ray.direction)>0)normal=-normal;
            return true;
        }
        static bool Crosses(Bounds b,Ray ray,float limit)
            => b.IntersectRay(ray,out float at) && at<=limit;

        internal bool Query(Ray ray,float maxDistance,out MesaSurface hit)
        {
            hit=default;
            if(!root || maxDistance<=0 || ray.direction.sqrMagnitude<.00001f)return false;
            ray.direction=ray.direction.normalized;
            // Phase 1: a conservative sphere swept around the entire car. Includes open door,
            // sprung body, reclined lights and wheel travel. Never query roadside Course meshes.
            Vector3 diff=root.position+root.up*.9f-ray.origin;
            float along=Mathf.Clamp(Vector3.Dot(diff,ray.direction),0,maxDistance);
            if((diff-ray.direction*along).sqrMagnitude>25f)return false;
            bool found=false;float best=maxDistance;
            foreach(var p in parts)
            {
                if(!p.View || !p.Pose)continue;
                // Staged glass may have no intact triangles in the original renderer.
                // Its authored surface remains a hit target until the second impact;
                // use the immutable local mesh bounds, not an empty renderer's box.
                if(p.PerFace==null && (!p.View.enabled || !Crosses(p.View.bounds,ray,best)))continue;
                if(p.PerFace==null)
                {
                    // Cosmetic dents keep the same triangle topology; ray tests must follow
                    // the latest vertices, not a stale invisible shell.
                    var live=p.Filter.sharedMesh;
                    if(live!=p.Original && live)
                    {
                        if(p.PrivateSolid!=live){p.PrivateSolid=live;p.Geometry=new Data(live);p.LastVersion=damageVersion;}
                        else if(p.LastVersion!=damageVersion){p.Geometry.Refit(live);p.LastVersion=damageVersion;}
                    }
                    else if(live && !ReferenceEquals(p.PrivateSolid,null))
                    {
                        // Body repair restored the authored triangles. The former
                        // dent mesh can already be a destroyed Unity object.
                        p.PrivateSolid=null;p.Geometry=new Data(live);
                    }
                }
                var inverse=p.Pose.worldToLocalMatrix;
                var dir=inverse.MultiplyVector(ray.direction);float scale=dir.magnitude;
                if(scale<.00001f)continue;
                var local=new Ray(inverse.MultiplyPoint3x4(ray.origin),dir/scale);
                var d=p.Geometry;float last=best*scale;
                if(!Crosses(d.Bounds,local,last))continue;
                for(int k=0;k<d.Chunks.Length;k++)
                {
                    if(!Crosses(d.Chunks[k],local,last))continue;
                    int start=k*ChunkSize*3,end=Mathf.Min(start+ChunkSize*3,d.Index.Length);
                    for(int i=start;i<end;i+=3)
                    {
                        int id=p.PerFace==null ? -1 : p.PerFace[i/3];
                        if(id>=0 && (removed&(1<<id))!=0)continue;
                        if(!Triangle(local,d.Vertex[d.Index[i]],d.Vertex[d.Index[i+1]],d.Vertex[d.Index[i+2]],
                                last,out float t,out var norm))continue;
                        last=t;best=t/scale;found=true;
                        hit=new MesaSurface { Point=ray.GetPoint(best),Normal=inverse.transpose.MultiplyVector(norm).normalized,
                            Distance=best,Pane=id,SurfacePose=p.Pose,Name=id<0?p.Name:names[id] };
                    }
                }
            }
            return found;
        }

        internal bool FrontBroken=>(removed&1)!=0;
        // Driver ejection is a physical crossing of the audited front pane alone.
        // The generic gun ray would also return the wheel/dashboard in the cabin.
        internal bool CrossFront(Vector3 from,Vector3 to,Vector3 incoming)
        {
            var p=byPane[0];
            if(p==null)return false;
            var inverse=p.Pose.worldToLocalMatrix;
            var a=inverse.MultiplyPoint3x4(from);var b=inverse.MultiplyPoint3x4(to);
            float length=Vector3.Distance(a,b);
            if(length<.0001f)return false;
            var ray=new Ray(a,(b-a)/length);
            var data=p.Geometry;
            float best=length;Vector3 normal=default;bool found=false;
            for(int f=0;f<p.PerFace.Length;f++)
            {
                if(p.PerFace[f]!=0)continue;
                int i=f*3;
                if(!Triangle(ray,data.Vertex[data.Index[i]],data.Vertex[data.Index[i+1]],
                    data.Vertex[data.Index[i+2]],best,out float at,out var n))continue;
                best=at;normal=n;found=true;
            }
            if(!found)return false;
            var point=p.Pose.TransformPoint(ray.GetPoint(best));
            Release(new MesaSurface{Pane=0,Point=point,Normal=inverse.transpose.MultiplyVector(normal).normalized,
                Name=names[0]},incoming,incoming*.32f);
            return true; // includes a previously shattered windshield
        }

        // Only the frame on the loaded side receives the blow. Use the actual rim
        // distance so a long hood or pickup bed absorbs more than a door strike.
        internal void Crash(Vector3 point,Vector3 inward,Vector3 carry,float dose)
        {
            if(dose<6.6f || !root)return;
            var load=root.InverseTransformDirection(inward).normalized;
            float threshold=float.PositiveInfinity;
            int id=-1;
            Vector3 rim=default;
            for(int i=0;i<names.Length;i++)
            {
                var pane=films[i];
                if(pane==null)continue;
                var pose=byPane[i].Pose;
                if(!pose || !pose.gameObject.activeInHierarchy)continue;
                bool rear=names==ElCaminoNames?i==3:i>=7;
                float side=Mathf.Sign(root.InverseTransformPoint(pose.TransformPoint(pane.Center)).x);
                float alignment=i==0?-load.z:rear?load.z:-side*load.x;
                if(alignment<.30f)continue;
                var local=pane.NearestRim(pose.InverseTransformPoint(point));
                float distance=Vector3.Distance(point,pose.TransformPoint(local));
                float limit=6.6f+2.5f*distance+3f*(1-alignment);
                if(limit>=threshold)continue;
                threshold=limit;id=i;rim=local;
            }
            // A missing window cannot pass subsequent hits through to its neighbour.
            if(id<0 || dose<threshold || (removed&(1<<id))!=0)return;
            var film=films[id];
            // The laminated windshield stays in its frame until a physical crossing
            // or projectile tears it. Tempered panes can shed on the first hard hit.
            if(id!=0 && (film.Impacts!=0 || dose>=threshold+4.5f))
            {
                var hit=new MesaSurface{Pane=id,Point=byPane[id].Pose.TransformPoint(rim)};
                Release(hit,inward,carry);
            }
            else if(film.Impacts==0)film.Puncture(rim,stress:true);
        }

        internal void Shatter(MesaSurface hit,Vector3 incoming,Vector3 carry)
        {
            int id=hit.Pane;
            if(id<0 || id>=byPane.Length || byPane[id]==null || (removed&(1<<id))!=0)return;
            var pane=films[id];
            if(pane.Impacts==0)
            {
                pane.Puncture(byPane[id].Pose.InverseTransformPoint(hit.Point));
                Refresh(byPane[id]);
                return;
            }
            Release(hit,incoming,carry);
        }

        // A second impact or a real crown/head crossing tears out the pane exactly once.
        void Release(MesaSurface hit,Vector3 incoming,Vector3 carry)
        {
            int id=hit.Pane;
            if((removed&(1<<id))!=0)return;
            var p=byPane[id];removed|=1<<id;Broken++;
            films[id].TearOut();
            Refresh(p);
            bursts[nextBurst].Launch(artwork[id],p.Pose,p.View,hit.Point,incoming,carry,chime);
            nextBurst=(nextBurst+1)%bursts.Length;
        }

        void Refresh(Part p)
        {
            int hidden=0;
            for(int id=0;id<films.Length;id++)
                if(byPane[id]==p && Impacts(id)>0 && !films[id].Stress)hidden|=1<<id;
            if(hidden==0)return;
            var original=p.Geometry.Index;var remaining=new List<int>(original.Length);
            for(int i=0;i<original.Length;i+=3)
                if((hidden&(1<<p.PerFace[i/3]))==0){remaining.Add(original[i]);remaining.Add(original[i+1]);remaining.Add(original[i+2]);}
            var old=p.BrokenCopy;
            if(remaining.Count==0)p.View.enabled=false;
            else
            {
                // Imported mesh and all source streams remain untouched. Single shared material,
                // renderer flags, generation order, sort centre and probe sample are unchanged.
                var copy=Object.Instantiate(p.Original);copy.name=p.Name+" (remaining glass)";
                copy.SetTriangles(remaining,0,false);copy.bounds=p.Original.bounds;
                p.Filter.sharedMesh=copy;p.BrokenCopy=copy;
            }
            if(remaining.Count==0){p.Filter.sharedMesh=p.Original;p.BrokenCopy=null;}
            if(old)Object.Destroy(old);
        }

        public void Dispose()
        {
            foreach(var film in films)film?.Dispose();
            foreach(var b in bursts)b?.Dispose();
            foreach(var p in parts)
                if(p.BrokenCopy){if(p.Filter)p.Filter.sharedMesh=p.Original;Object.Destroy(p.BrokenCopy);}
            parts.Clear();
            if(chime)Object.Destroy(chime);
        }
    }
}
