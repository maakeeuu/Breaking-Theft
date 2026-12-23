using System.Collections.Generic;
using System.Runtime.InteropServices;
using Unity.Collections;
using UnityEngine.Rendering;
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
        internal int Pane;
    }

    internal sealed partial class Car
    {
        internal int BrokenWindows => model.Windows.Broken;
        internal bool TryRaySurface(Ray ray, float maxDistance, out MesaSurface hit)
            => model.Windows.Query(ray,maxDistance,out hit);
        internal void StrikeSurface(MesaSurface hit, Vector3 incoming)
            => model.Windows.Shatter(hit,incoming,model.Root.forward*speed);
    }

    // Only the four independently audited glass sections are breakable. Other rendered
    // triangles still occlude them, including the seats, posts, closed body and moving door.
    internal sealed class MesaWindows : System.IDisposable
    {
        static readonly string[] Names = { "MesaGlass/FrontWindshield","MesaGlass/FrontPassenger",
            "MesaGlass/FrontDriver","MesaGlass/RearSideLeft","MesaGlass/RearSideRight",
            "MesaGlass/QuarterLeft","MesaGlass/QuarterRight","MesaGlass/RearHatchUpper",
            "MesaGlass/RearHatchLower" };
        const int ChunkSize = 48;
        readonly List<Part> parts = new();
        readonly Part[] byPane = new Part[9];
        readonly MesaGlassBurst.Template[] artwork = new MesaGlassBurst.Template[9];
        readonly MesaGlassBurst[] bursts = new MesaGlassBurst[2];
        readonly Transform root;
        Mesh.MeshDataArray snapshots;
        bool haveSnapshots;
        readonly AudioClip chime;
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
            // Archive originals are immutable: dents and broken panes use private mesh copies.
            // A native read-only view avoids copying every solid's vertices/triangles into the
            // managed heap. Kept until Dispose. Never keep a snapshot of a mutable dent mesh.
            [StructLayout(LayoutKind.Sequential,Size=48)]
            struct Vertex48 { internal Vector3 Position; } // remaining attributes are not read
            readonly NativeArray<Vector3> tight;
            readonly NativeArray<Vertex48> interleaved;
            readonly NativeArray<float> packed;
            readonly int strideFloats,offsetFloats;
            readonly NativeArray<ushort> shortIndex;
            readonly NativeArray<uint> longIndex;
            readonly int indexStart,baseVertex;
            internal readonly int[] Index;             // panes, mutable or unsupported layouts only
            internal readonly List<Vector3> Vertex;
            internal readonly Bounds[] Chunks;
            internal readonly int IndexCount;

            internal static bool Supported(Mesh m)
            {
                if(!m.HasVertexAttribute(VertexAttribute.Position) ||
                   m.GetVertexAttributeFormat(VertexAttribute.Position)!=VertexAttributeFormat.Float32 ||
                   m.GetVertexAttributeDimension(VertexAttribute.Position)!=3)return false;
                int stride=m.GetVertexBufferStride(m.GetVertexAttributeStream(VertexAttribute.Position));
                int offset=m.GetVertexAttributeOffset(VertexAttribute.Position);
                return (stride&3)==0 && (offset&3)==0 && offset>=0 && offset+12<=stride;
            }
            internal Data(Mesh mesh,Mesh.MeshData view)
            {
                int stream=mesh.GetVertexAttributeStream(VertexAttribute.Position);
                int stride=mesh.GetVertexBufferStride(stream),offset=mesh.GetVertexAttributeOffset(VertexAttribute.Position);
                if(offset==0 && stride==12)tight=view.GetVertexData<Vector3>(stream);
                else if(offset==0 && stride==48)interleaved=view.GetVertexData<Vertex48>(stream);
                else {packed=view.GetVertexData<float>(stream);strideFloats=stride/4;offsetFloats=offset/4;}
                var sub=view.GetSubMesh(0);
                indexStart=sub.indexStart;baseVertex=sub.baseVertex;IndexCount=sub.indexCount;
                if(view.indexFormat==IndexFormat.UInt16)shortIndex=view.GetIndexData<ushort>();
                else longIndex=view.GetIndexData<uint>();
                Chunks=new Bounds[(IndexCount/3+ChunkSize-1)/ChunkSize];BuildBounds();
            }
            internal Data(Mesh mesh)
            {
                Index=mesh.triangles;IndexCount=Index.Length;
                Vertex=new List<Vector3>(mesh.vertexCount);
                Chunks=new Bounds[(IndexCount/3+ChunkSize-1)/ChunkSize];Refit(mesh);
            }
            internal Vector3 Corner(int corner)
            {
                if(Index!=null)return Vertex[Index[corner]];
                int offset=indexStart+corner;
                int i=baseVertex+(shortIndex.IsCreated?shortIndex[offset]:(int)longIndex[offset]);
                if(interleaved.IsCreated)return interleaved[i].Position;
                if(tight.IsCreated)return tight[i];
                int p=i*strideFloats+offsetFloats;return new Vector3(packed[p],packed[p+1],packed[p+2]);
            }
            internal void Refit(Mesh mesh){mesh.GetVertices(Vertex);BuildBounds();}
            void BuildBounds()
            {
                for(int start=0,k=0;start<IndexCount;start+=ChunkSize*3,k++)
                {
                    Vector3 lo=Corner(start),hi=lo;
                    int end=Mathf.Min(IndexCount,start+ChunkSize*3);
                    for(int i=start+1;i<end;i++)
                    {
                        Vector3 p=Corner(i);
                        lo=Vector3.Min(lo,p); hi=Vector3.Max(hi,p);
                    }
                    var box=new Bounds();box.SetMinMax(lo,hi);Chunks[k]=box;
                }
            }
        }

        static bool PaneKey(string n)=>n is "Body__Windshield" or "Door__Windshield" or "Body__DarkGlass" or "Body__RearGlass";

        internal MesaWindows(Transform car)
        {
            root=car;
            var originals=new List<Mesh>();
            var slot=new Dictionary<Mesh,int>();
            foreach(var view in car.GetComponentsInChildren<MeshRenderer>())
            {
                var filter=view.GetComponent<MeshFilter>();
                var m=filter?filter.sharedMesh:null;
                if(!m || !m.isReadable || m.subMeshCount!=1 || m.GetTopology(0)!=MeshTopology.Triangles)continue;
                parts.Add(new Part{Pose=view.transform,View=view,Filter=filter,Original=m,Name=view.name});
                if(!PaneKey(view.name) && !slot.ContainsKey(m) && Data.Supported(m))
                {slot.Add(m,originals.Count);originals.Add(m);}
            }
            if(originals.Count>0)
            {
                snapshots=Mesh.AcquireReadOnlyMeshData(originals);
                haveSnapshots=true;
            }
            try
            {
                var shared=new Dictionary<Mesh,Data>();
                bool audit=Probe.Active && System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-abqVerifyMeshQueries")>=0;
                int audited=0;
                int maxBurstVertices=0;
                foreach(var part in parts)
                {
                    var m=part.Original;
                    bool pane=PaneKey(part.Name);
                    if(!shared.TryGetValue(m,out var data))
                    {
                        shared.Add(m,data=!pane && slot.TryGetValue(m,out int i)?new Data(m,snapshots[i]):new Data(m));
                        if(audit && data.Index==null)
                        {
                            var reference=m.vertices;var indices=m.triangles;
                            if(indices.Length!=data.IndexCount)throw new System.Exception("Mesa query index count: "+m.name);
                            for(int c=0;c<indices.Length;c++)
                                if(!data.Corner(c).Equals(reference[indices[c]]))
                                    throw new System.Exception("Mesa query corner mismatch: "+m.name+"/"+c);
                            ++audited;
                        }
                    }
                    // A future prefab can share one asset between a normal renderer and a named pane.
                    // Need ordinary arrays for pane identification; don't replace the other part's data.
                    if(pane && data.Index==null)data=new Data(m);
                    part.Geometry=data;
                    if(!pane || !TryIdentify(part.Name,data,out var ids))continue;
                    part.PerFace=ids;
                    var normals=m.normals;var uv=m.uv;
                    for(int id=0;id<byPane.Length;id++)
                    {
                        if(System.Array.IndexOf(ids,id)<0)continue;
                        byPane[id]=part;
                        artwork[id]=new MesaGlassBurst.Template(data.Vertex,data.Index,ids,id,normals,uv);
                        maxBurstVertices=Mathf.Max(maxBurstVertices,artwork[id].Original.Length);
                    }
                }
                if(audit)Debug.Log("ABQ PERF Mesa exact native mesh views="+audited+" total unique solids/panes="+shared.Count);
                chime=MesaGlassBurst.MakeChime();
                for(int i=0;i<bursts.Length;i++)bursts[i]=MesaGlassBurst.Make(maxBurstVertices);
            }
            catch {Dispose();throw;}
        }
        internal void GeometryChanged() => ++damageVersion;

        // Components use shared indices, not index ranges, so importer vertex/triangle
        // optimization may reorder them freely. Fail closed if a future mesh revision disagrees.
        static bool TryIdentify(string key, Data data, out int[] faceIds)
        {
            faceIds=null;
            int faces=data.Index.Length/3, vertices=data.Vertex.Count;
            if(!(key=="Body__Windshield" && faces==207 && vertices==141
              || key=="Door__Windshield" && faces==15 && vertices==16
              || key=="Body__DarkGlass" && faces==24 && vertices==26
              || key=="Body__RearGlass" && faces==264 && vertices==201))return false;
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
                if(key=="Body__RearGlass")
                    id=f==144 && v==100?7:f==96 && v==75?8:f==12 && v==13 && Mathf.Abs(x)>.6f?(x<0?5:6):-1;
                if(id<0 || (mask&(1<<id))!=0)return false;
                mask|=1<<id;idOf[j]=id;
            }
            int expected = key=="Body__Windshield"?3:key=="Door__Windshield"?4:key=="Body__DarkGlass"?24:480;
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
                if(!p.View.enabled || !Crosses(p.View.bounds,ray,best))continue;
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
                }
                var inverse=p.Pose.worldToLocalMatrix;
                var dir=inverse.MultiplyVector(ray.direction);float scale=dir.magnitude;
                if(scale<.00001f)continue;
                var local=new Ray(inverse.MultiplyPoint3x4(ray.origin),dir/scale);
                var d=p.Geometry;float last=best*scale;
                for(int k=0;k<d.Chunks.Length;k++)
                {
                    if(!Crosses(d.Chunks[k],local,last))continue;
                    int start=k*ChunkSize*3,end=Mathf.Min(start+ChunkSize*3,d.IndexCount);
                    for(int i=start;i<end;i+=3)
                    {
                        int id=p.PerFace==null ? -1 : p.PerFace[i/3];
                        if(id>=0 && (removed&(1<<id))!=0)continue;
                        if(!Triangle(local,d.Corner(i),d.Corner(i+1),d.Corner(i+2),
                                last,out float t,out var norm))continue;
                        last=t;best=t/scale;found=true;
                        hit=new MesaSurface { Point=ray.GetPoint(best),Normal=inverse.transpose.MultiplyVector(norm).normalized,
                            Distance=best,Pane=id,Name=id<0?p.Name:Names[id] };
                    }
                }
            }
            return found;
        }

        internal void Shatter(MesaSurface hit,Vector3 incoming,Vector3 carry)
        {
            int id=hit.Pane;
            if(id<0 || id>=byPane.Length || byPane[id]==null || (removed&(1<<id))!=0)return;
            var p=byPane[id];removed|=1<<id;Broken++;
            var original=p.Geometry.Index;var remaining=new List<int>(original.Length);
            for(int i=0;i<original.Length;i+=3)
                if((removed&(1<<p.PerFace[i/3]))==0){remaining.Add(original[i]);remaining.Add(original[i+1]);remaining.Add(original[i+2]);}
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
            bursts[nextBurst].Launch(artwork[id],p.Pose,p.View,hit.Point,incoming,carry,chime);
            nextBurst=(nextBurst+1)%bursts.Length;
        }

        public void Dispose()
        {
            foreach(var b in bursts)b?.Dispose();
            foreach(var p in parts)
                if(p.BrokenCopy){if(p.Filter)p.Filter.sharedMesh=p.Original;Object.Destroy(p.BrokenCopy);}
            parts.Clear();
            // NativeArrays in Data are borrowed views and must not be disposed individually.
            if(haveSnapshots){snapshots.Dispose();haveSnapshots=false;}
            if(chime)Object.Destroy(chime);
        }
    }
}
