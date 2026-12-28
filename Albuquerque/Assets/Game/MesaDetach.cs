using System;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace ABQ
{
    // Arcade collision debris: no changes to the archive, vehicle hulls, door pivot, lamps or glass.
    // Bind only exact, complete geometry islands audited against the authored Mesa model.
    internal sealed partial class MesaDetach : MonoBehaviour, IDisposable
    {
        static readonly string[] Names={"FrontBumper","RearBumper","LeftMirror","RightMirror"};
        const float Lifetime=18f;
        const float BumperSpeedLimit=14f,MirrorSpeedLimit=18f,BumperSpinLimit=10f,MirrorSpinLimit=15f;
        readonly List<Part> parts=new();
        readonly List<Loose> loose=new();
        MesaDents dents;
        MesaWindows windows;
        PhysicsMaterial contact;
        int removed;
        internal int Count{get;private set;}
        internal string Last{get;private set;}
        internal Rigidbody Latest{get;private set;}

        internal void Restore()
        {
            foreach(var d in loose)d.Release();
            loose.Clear();
            foreach(var p in parts)
            {
                if(p.Filter)p.Filter.sharedMesh=p.Source;
                if(p.Owned)Object.Destroy(p.Owned);
                p.Owned=null;
                if(p.View)p.View.enabled=true;
            }
            removed=0;Count=0;Last=null;Latest=null;enabled=false;
        }

        sealed class Part
        {
            internal MeshRenderer View;
            internal MeshFilter Filter;
            internal Mesh Source,Owned;
            internal int[] All;
            internal sbyte[] FacePiece;
            internal readonly Slice[] Slices=new Slice[4];
        }
        sealed class Slice
        {
            internal Bounds RestBounds;
            internal int[] Faces,Used,Compact;
        }
        sealed class Loose
        {
            internal GameObject Root;
            internal readonly List<Mesh> Art=new();
            internal float Expires;
            internal void Release()
            {
                if(Root){Root.SetActive(false);Object.Destroy(Root);}
                foreach(var m in Art)if(m)Object.Destroy(m);
            }
        }
        struct Spec
        {
            internal int Part,Triangles,Islands;
            internal string Name;
            internal uint Signature;
            internal Spec(int part,string name,int tris,int islands,uint sum)
            {Part=part;Name=name;Triangles=tris;Islands=islands;Signature=sum;}
        }
        static readonly Spec[] Specs={
            new(0,"Body__Sill",776,3,0x1d9f68fa),new(0,"Body__Trim",1504,8,0xc81d9eae),
            new(0,"Body__Seal",560,4,0x43cf1d2a),new(0,"Body__GlassRib",512,2,0x7c073c98),
            new(1,"Body__Sill",564,3,0xbc0c8168),new(1,"Body__Trim",7520,40,0x3a135350),
            new(1,"Body__Gap",188,1,0x1dee8266),
            new(2,"Door__Black",620,2,0x5eabac04),new(2,"Door__Reflect",256,1,0xa2310476),
            new(3,"Body__Black",620,2,0x04f43486),new(3,"Body__Reflect",256,1,0x9c83cfa6)
        };
        bool[] ready=new bool[4];
        internal static MesaDetach Bind(Transform car,MesaDents dents,MesaWindows windows,bool authored=false)
        {
            var d=car.gameObject.AddComponent<MesaDetach>();
            d.dents=dents;d.windows=windows;d.enabled=false;
            if(authored){d.BindAuthored(car);return d;}
            var views=car.GetComponentsInChildren<MeshRenderer>();
            var counts=new int[4];
            foreach(var r in views)
            {
                int match=Array.FindIndex(Specs,s=>s.Name==r.name);
                if(match<0 || !r.enabled || !r.TryGetComponent<MeshFilter>(out var f) ||
                    !f.sharedMesh || !f.sharedMesh.isReadable || f.sharedMesh.subMeshCount!=1 ||
                    f.sharedMesh.GetTopology(0)!=MeshTopology.Triangles || r.sharedMaterials.Length!=1 ||
                    !r.sharedMaterial || r.sharedMaterial.name!="Mesa "+r.name.Substring(r.name.IndexOf("__",StringComparison.Ordinal)+2) ||
                    (r.transform.lossyScale-Vector3.one).sqrMagnitude>.000001f)continue;
                var p=Identify(r,f);
                d.parts.Add(p);
                for(int id=0;id<4;id++)if(p.Slices[id]!=null)counts[id]++;
            }
            for(int i=0;i<4;i++)d.ready[i]=counts[i]==(i==0?4:i==1?3:2);
            // Reject duplicate renderer names, even if a future asset duplicates exactly one audited subpart.
            foreach(var spec in Specs)
            {
                int n=0;foreach(var r in views)if(r.name==spec.Name)++n;
                if(n!=1)d.ready[spec.Part]=false;
            }
            return d;
        }

        // The El Camino asset has four intentionally separated assemblies. Use
        // every live child mesh of each exact named assembly, not a guessed
        // spatial cut or Mesa topology signature. The existing private mesh
        // swap, vertex-stream copy and debris cleanup are identical afterward.
        void BindAuthored(Transform car)
        {
            string[] groups={"SM_EC_Bumper_Front","SM_EC_Bumper_Rear","SM_EC_Mirror_L","SM_EC_Mirror_R"};
            var all=car.GetComponentsInChildren<Transform>();
            for(int id=0;id<groups.Length;id++)
            {
                Transform assembly=null;int found=0;
                foreach(var t in all)if(t.name==groups[id]){assembly=t;found++;}
                if(found!=1)throw new InvalidOperationException("Missing/duplicate El Camino detachable assembly: "+groups[id]);
                var views=assembly.GetComponentsInChildren<MeshRenderer>();
                foreach(var r in views)
                {
                    if(!r.enabled)continue;
                    if(!r.TryGetComponent<MeshFilter>(out var f) || !f.sharedMesh || !f.sharedMesh.isReadable ||
                        f.sharedMesh.subMeshCount!=1 || f.sharedMesh.GetTopology(0)!=MeshTopology.Triangles ||
                        r.sharedMaterials.Length!=1 || !r.sharedMaterial ||
                        (r.transform.lossyScale-Vector3.one).sqrMagnitude>.000001f)
                        throw new InvalidOperationException("Invalid readable single-material El Camino fitting: "+r.name);
                    var m=f.sharedMesh;var t=m.triangles;
                    if(t.Length==0)continue;
                    var used=new SortedSet<int>(t);var old=new int[used.Count];used.CopyTo(old);
                    var remap=new Dictionary<int,int>(old.Length);
                    for(int i=0;i<old.Length;i++)remap.Add(old[i],i);
                    var compact=new int[t.Length];for(int i=0;i<t.Length;i++)compact[i]=remap[t[i]];
                    int count=t.Length/3;var faces=new int[count];var map=new sbyte[count];
                    for(int i=0;i<count;i++){faces[i]=i;map[i]=(sbyte)id;}
                    var p=new Part{View=r,Filter=f,Source=m,All=t,FacePiece=map};
                    p.Slices[id]=new Slice{RestBounds=m.bounds,Faces=faces,Used=old,Compact=compact};
                    parts.Add(p);ready[id]=true;
                }
                if(!ready[id])throw new InvalidOperationException("Empty El Camino detachable assembly: "+groups[id]);
            }
        }

        static int Match(string k,Bounds b)
        {
            var lo=b.min;var hi=b.max;
            if(k=="Body__Sill")
            {
                if(lo.z>1.77f && hi.y<.43f)return 0;
                if(hi.z< -1.87f && lo.y>.21f && hi.y<.615f)return 1;
            }
            if(k=="Body__Trim")
            {
                if(lo.z>2 && hi.y<.36f)return 0;
                if(hi.z< -2.14f && lo.y>=.50f && hi.y<.62f)return 1;
            }
            if(k=="Body__Seal" && lo.z>2 && hi.y<.41f || k=="Body__GlassRib" && lo.z>2 && hi.y<.38f)return 0;
            if(k=="Body__Gap" && hi.z< -2.16f && lo.y>.46f && hi.y<.55f)return 1;
            if((k=="Door__Black" || k=="Door__Reflect") && lo.x>=-.292f && hi.x<=.05f &&
               lo.y>1.12f && hi.y<1.30f && lo.z>-.299f && hi.z<-.109f)return 2;
            if((k=="Body__Black" || k=="Body__Reflect") && lo.x>.815f && hi.x<1.157f &&
               lo.y>1.12f && hi.y<1.30f && lo.z>.628f && hi.z<.816f)return 3;
            return -1;
        }
        static uint Mix(uint a,uint b)=>unchecked((a^b)*16777619u);
        static uint Bits(float x)=>x==0?0:unchecked((uint)BitConverter.SingleToInt32Bits(x));
        static uint Key(Vector3 p)=>Mix(Mix(Mix(2166136261,Bits(p.x)),Bits(p.y)),Bits(p.z));
        static uint FaceKey(uint a,uint b,uint c)
        {
            if(a>b)(a,b)=(b,a);if(b>c)(b,c)=(c,b);if(a>b)(a,b)=(b,a);
            return Mix(Mix(Mix(2166136261,a),b),c);
        }
        static Part Identify(MeshRenderer view,MeshFilter f)
        {
            var mesh=f.sharedMesh;var v=mesh.vertices;var t=mesh.triangles;
            var p=new Part{View=view,Filter=f,Source=mesh,All=t,FacePiece=new sbyte[t.Length/3]};
            Array.Fill(p.FacePiece,(sbyte)-1);
            // Weld exact positions for classification only: never weld UVs/normals in the actual mesh.
            var parent=new int[v.Length];var same=new Dictionary<Vector3,int>();var keys=new uint[v.Length];
            for(int i=0;i<v.Length;i++)
            {if(!same.TryGetValue(v[i],out int head))same.Add(v[i],head=i);parent[i]=head;keys[i]=Key(v[i]);}
            int RootOf(int i){while(i!=parent[i]){parent[i]=parent[parent[i]];i=parent[i];}return i;}
            for(int i=0;i<t.Length;i+=3){int a=RootOf(t[i]);parent[RootOf(t[i+1])]=a;parent[RootOf(t[i+2])]=a;}
            var lo=new Vector3[v.Length];var hi=new Vector3[v.Length];var init=new bool[v.Length];
            for(int i=0;i<v.Length;i++)
            {
                int r=RootOf(i);
                if(!init[r]){lo[r]=hi[r]=v[i];init[r]=true;}
                else{lo[r]=Vector3.Min(lo[r],v[i]);hi[r]=Vector3.Max(hi[r],v[i]);}
            }
            var owner=new int[v.Length];var islandCount=new int[4];var sig=new uint[4];var sel=new List<int>[4];
            for(int j=0;j<v.Length;j++)if(init[j])
            {
                var bounds=new Bounds();bounds.SetMinMax(lo[j],hi[j]);
                int id=owner[j]=Match(view.name,bounds);if(id>=0){++islandCount[id];sel[id]??=new List<int>();}
            }
            for(int k=0;k<t.Length;k+=3)
            {
                int id=owner[RootOf(t[k])];if(id<0)continue;
                sel[id].Add(k/3);
                sig[id]=unchecked(sig[id]+FaceKey(keys[t[k]],keys[t[k+1]],keys[t[k+2]]));
            }
            foreach(var spec in Specs)
            {
                int id=spec.Part;
                if(spec.Name!=view.name || sel[id]==null || sel[id].Count!=spec.Triangles ||
                   islandCount[id]!=spec.Islands || sig[id]!=spec.Signature)continue;
                var faces=sel[id].ToArray();var used=new SortedSet<int>();
                foreach(int face in faces)for(int j=0;j<3;j++)used.Add(t[3*face+j]);
                var old=new int[used.Count];used.CopyTo(old);var remap=new Dictionary<int,int>(old.Length);
                var b=new Bounds(v[old[0]],Vector3.zero);
                for(int j=0;j<old.Length;j++){remap.Add(old[j],j);b.Encapsulate(v[old[j]]);}
                var compact=new int[faces.Length*3];int k=0;
                foreach(int face in faces)
                {
                    p.FacePiece[face]=(sbyte)id;
                    for(int j=0;j<3;j++)compact[k++]=remap[t[3*face+j]];
                }
                p.Slices[id]=new Slice{RestBounds=b,Faces=faces,Used=old,Compact=compact};
            }
            return p;
        }

        static float Segment(Vector3 q,Vector3 a,Vector3 b)
        {var v=b-a;return (a+v*Mathf.Clamp01(Vector3.Dot(q-a,v)/Mathf.Max(v.sqrMagnitude,1e-14f))-q).sqrMagnitude;}
        static float DistanceSquared(Vector3 q,Vector3 a,Vector3 b,Vector3 c)
        {
            var ab=b-a;var ac=c-a;var n=Vector3.Cross(ab,ac);
            if(n.sqrMagnitude>1e-14f)
            {
                float side=Vector3.Dot(q-a,n);
                var projected=q-n*(side/n.sqrMagnitude);
                if(Vector3.Dot(Vector3.Cross(ab,projected-a),n)>=0 &&
                   Vector3.Dot(Vector3.Cross(c-b,projected-b),n)>=0 &&
                   Vector3.Dot(Vector3.Cross(a-c,projected-c),n)>=0)return side*side/n.sqrMagnitude;
            }
            return Mathf.Min(Segment(q,a,b),Mathf.Min(Segment(q,b,c),Segment(q,c,a)));
        }

        // A fast glancing contact can catch an exposed mirror. Restrict it to
        // the actual mirror triangles and never relax the bumper threshold.
        internal bool TryDrop(Vector3 point,Vector3 normal,Vector3 velocity)
        {
            if(normal.sqrMagnitude<.5f)return false;
            normal.Normalize();
            float closing=-Vector3.Dot(velocity,normal);
            bool glance=closing<Car.BreakawayClosing;
            if(glance && (closing<1.2f || (velocity+normal*closing).sqrMagnitude<9f*9f))return false;
            float reach=glance?.18f:.36f;
            int winner=-1;float best=reach*reach;
            List<Vector3> verts=null;
            foreach(var p in parts)
            {
                bool loaded=false;
                if(!p.View || !p.View.enabled || !p.Filter || !p.Filter.sharedMesh)continue;
                Vector3 local=p.View.transform.InverseTransformPoint(point);
                for(int id=glance?2:0;id<4;id++)
                {
                    var s=p.Slices[id];
                    if(!ready[id] || (removed&(1<<id))!=0 || s==null ||
                       s.RestBounds.SqrDistance(local)>(reach+.25f)*(reach+.25f))continue;
                    if(!loaded){verts??=new List<Vector3>();p.Filter.sharedMesh.GetVertices(verts);loaded=true;}
                    if(verts.Count!=p.Source.vertexCount)continue;
                    foreach(int face in s.Faces)
                    {
                        int k=face*3;
                        float d=DistanceSquared(local,verts[p.All[k]],verts[p.All[k+1]],verts[p.All[k+2]]);
                        if(d<best){best=d;winner=id;}
                    }
                }
            }
            return winner>=0 && Drop(winner,normal,velocity,point);
        }

        // All vectors are in the detached box's axes. Only part of the
        // impulse twists the fitting while it is breaking free of its mounts.
        internal static void BreakawayMotion(bool mirror,Vector3 velocity,Vector3 normal,Vector3 arm,Vector3 size,
                                             out Vector3 launch,out Vector3 spin)
        {
            float closing=Mathf.Max(0,-Vector3.Dot(velocity,normal));
            var slip=velocity+normal*closing;
            float carry=Mathf.Max(0,slip.magnitude*(mirror?.70f:.58f)-closing*.23f);
            var rebound=normal*(closing*(mirror?.20f:.13f));
            launch=Vector3.ClampMagnitude(slip.normalized*carry+rebound,mirror?MirrorSpeedLimit:BumperSpeedLimit);

            var half=size*.5f;
            arm=Vector3.Max(-half,Vector3.Min(half,arm));
            var torque=Vector3.Cross(arm,launch-velocity)*(mirror?.105f:.14f);
            // Inverse box inertia per unit mass. The impulse above is a
            // change in velocity, so the mass cancels on each axis.
            var sq=Vector3.Scale(size,size);
            var angular=new Vector3(torque.x/Mathf.Max(.01f,sq.y+sq.z),
                                    torque.y/Mathf.Max(.01f,sq.x+sq.z),
                                    torque.z/Mathf.Max(.01f,sq.x+sq.y));
            spin=Vector3.ClampMagnitude(angular*12f,mirror?MirrorSpinLimit:BumperSpinLimit);
        }

        // Copy exactly the selected current vertex records in every stream, including padding,
        // normals, tangents, UVs and custom fields; don't regenerate shading on detached gameplay art.
        static Mesh Compact(Mesh from,Slice s)
        {
            using var input=Mesh.AcquireReadOnlyMeshData(from);
            var src=input[0];var output=Mesh.AllocateWritableMeshData(1);bool applied=false;
            var result=new Mesh{name=from.name+" (detached section)"};
            try
            {
                var dest=output[0];dest.SetVertexBufferParams(s.Used.Length,from.GetVertexAttributes());
                for(int stream=0;stream<src.vertexBufferCount;stream++)
                {
                    var source=src.GetVertexData<byte>(stream);var target=dest.GetVertexData<byte>(stream);
                    int stride=from.GetVertexBufferStride(stream);
                    for(int i=0;i<s.Used.Length;)
                    {
                        int start=i++;
                        while(i<s.Used.Length && s.Used[i]==s.Used[i-1]+1)++i;
                        NativeArray<byte>.Copy(source,s.Used[start]*stride,target,start*stride,(i-start)*stride);
                    }
                }
                // Mesa sections have fewer than 65535 distinct vertices; future larger shapes
                // fail the topology signatures or still remain supported here without truncation.
                bool small=s.Used.Length<65535;
                dest.SetIndexBufferParams(s.Compact.Length,small?IndexFormat.UInt16:IndexFormat.UInt32);
                if(small){var ind=dest.GetIndexData<ushort>();for(int i=0;i<ind.Length;i++)ind[i]=(ushort)s.Compact[i];}
                else{var ind=dest.GetIndexData<uint>();for(int i=0;i<ind.Length;i++)ind[i]=(uint)s.Compact[i];}
                dest.subMeshCount=1;
                dest.SetSubMesh(0,new SubMeshDescriptor(0,s.Compact.Length,MeshTopology.Triangles));
                Mesh.ApplyAndDisposeWritableMeshData(output,result);applied=true;
                result.RecalculateBounds();return result;
            }
            catch {if(!applied)output.Dispose();Object.Destroy(result);throw;}
        }

        sealed class Swap {internal Part P;internal Mesh Before,After;}
        bool Drop(int id,Vector3 normal,Vector3 velocity,Vector3? point=null)
        {
            if(!ready[id] || (removed&(1<<id))!=0)return false;
            foreach(var p in parts)if(p.Slices[id]!=null)
            {
                if(!p.View || !p.View.enabled || !p.Filter || !p.Filter.sharedMesh)return false;
                var live=p.Filter.sharedMesh;
                if(live.vertexCount!=p.Source.vertexCount || live!=p.Source && live!=p.Owned && !dents.Owns(p.Filter,live))return false;
            }
            var item=new Loose{Root=new GameObject("Mesa debris "+Names[id]),Expires=Time.time+Lifetime};
            var swaps=new List<Swap>();bool committed=false;
            try
            {
                var go=item.Root;go.SetActive(false);go.layer=2; // loose physics never becomes a vehicle obstacle or shot proxy
                var root=go.transform;bool started=false,hasBounds=false;Bounds bounds=default;
                int next=removed|(1<<id);
                foreach(var p in parts)
                {
                    var slice=p.Slices[id];if(slice==null)continue;
                    var live=p.Filter.sharedMesh;var pose=p.View.transform;
                    if(!started){root.SetPositionAndRotation(pose.TransformPoint(slice.RestBounds.center),pose.rotation);started=true;}
                    var compact=Compact(live,slice);item.Art.Add(compact);
                    var child=new GameObject(p.View.name,typeof(MeshFilter),typeof(MeshRenderer));
                    child.layer=p.View.gameObject.layer;child.transform.SetParent(root,false);child.transform.SetPositionAndRotation(pose.position,pose.rotation);
                    child.GetComponent<MeshFilter>().sharedMesh=compact;
                    var r=child.GetComponent<MeshRenderer>();r.sharedMaterials=p.View.sharedMaterials;
                    r.shadowCastingMode=p.View.shadowCastingMode;r.receiveShadows=p.View.receiveShadows;
                    r.lightProbeUsage=p.View.lightProbeUsage;r.reflectionProbeUsage=p.View.reflectionProbeUsage;
                    r.renderingLayerMask=p.View.renderingLayerMask;r.rayTracingMode=p.View.rayTracingMode;
                    r.probeAnchor=p.View.probeAnchor;r.sortingLayerID=p.View.sortingLayerID;r.sortingOrder=p.View.sortingOrder;
                    r.motionVectorGenerationMode=p.View.motionVectorGenerationMode;
                    if(p.View.HasPropertyBlock()){var mpb=new MaterialPropertyBlock();p.View.GetPropertyBlock(mpb);r.SetPropertyBlock(mpb);}
                    var bb=compact.bounds;
                    for(int i=0;i<8;i++)
                    {
                        var v=bb.center+Vector3.Scale(bb.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));
                        var q=root.InverseTransformPoint(pose.TransformPoint(v));
                        if(!hasBounds){bounds=new Bounds(q,Vector3.zero);hasBounds=true;}else bounds.Encapsulate(q);
                    }
                    var remain=new List<int>(p.All.Length-slice.Compact.Length);
                    for(int f=0;f<p.FacePiece.Length;f++)
                    {
                        int owner=p.FacePiece[f];
                        if(owner>=0 && (next&(1<<owner))!=0)continue;
                        remain.Add(p.All[3*f]);remain.Add(p.All[3*f+1]);remain.Add(p.All[3*f+2]);
                    }
                    // Changing mesh identity updates DXR acceleration data and the moving-car shot query.
                    var after=Object.Instantiate(live);swaps.Add(new Swap{P=p,Before=live,After=after});
                    after.name=p.Source.name+" (remaining bodywork)";after.SetTriangles(remain,0,false);after.bounds=live.bounds;
                }
                if(!hasBounds)return false;
                contact??=new PhysicsMaterial("Mesa detached fittings"){bounciness=.10f,dynamicFriction=.72f,staticFriction=.84f};
                var proxy=go.AddComponent<BoxCollider>();proxy.center=bounds.center;
                proxy.size=Vector3.Max(bounds.size,new Vector3(.025f,.025f,.025f));proxy.sharedMaterial=contact;
                proxy.excludeLayers=~1;proxy.layerOverridePriority=100; // interact only with world geometry, never car/shot layers
                var body=go.AddComponent<Rigidbody>();body.mass=id<2?5f:.65f;
                body.useGravity=true;body.interpolation=RigidbodyInterpolation.Interpolate;
                body.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;
                bool mirror=id>=2;
                body.maxLinearVelocity=mirror?MirrorSpeedLimit:BumperSpeedLimit;
                body.maxAngularVelocity=mirror?MirrorSpinLimit:BumperSpinLimit;
                body.maxDepenetrationVelocity=3f;
                body.linearDamping=mirror?.15f:.09f;body.angularDamping=mirror?.52f:.38f;
                foreach(var swap in swaps)
                {
                    var p=swap.P;
                    if(!dents.Adopt(p.Filter,swap.Before,swap.After))
                    {
                        var previous=p.Owned;p.Filter.sharedMesh=p.Owned=swap.After;
                        if(previous)Object.Destroy(previous);
                    }
                    p.View.enabled=swap.After.GetIndexCount(0)!=0;
                }
                removed=next;Count++;Last=Names[id];Latest=body;loose.Add(item);enabled=true;committed=true;
                windows.GeometryChanged();go.SetActive(true);
                if(point.HasValue)
                {
                    BreakawayMotion(mirror,root.InverseTransformDirection(velocity),root.InverseTransformDirection(normal),
                        root.InverseTransformPoint(point.Value)-bounds.center,proxy.size,out var launch,out var spin);
                    body.linearVelocity=root.TransformDirection(launch);
                    body.angularVelocity=root.TransformDirection(spin);
                }
                return true;
            }
            finally
            {
                if(!committed){item.Release();foreach(var swap in swaps)if(swap.After)Object.Destroy(swap.After);}
            }
        }

        void Update()
        {
            for(int i=loose.Count-1;i>=0;i--)
                if(!loose[i].Root || Time.time>=loose[i].Expires)
                {loose[i].Release();loose.RemoveAt(i);}
            if(loose.Count==0)enabled=false;
        }
        public void Dispose()
        {
            if(this)enabled=false;foreach(var d in loose)d.Release();loose.Clear();
            foreach(var p in parts)if(p.Owned){if(p.Filter)p.Filter.sharedMesh=p.Source;Object.Destroy(p.Owned);p.Owned=null;}
            if(contact){Object.Destroy(contact);contact=null;}
        }
        void OnDestroy()=>Dispose();
    }
}
