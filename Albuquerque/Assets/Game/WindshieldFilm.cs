using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace ABQ
{
    // Geometry belongs to this single front pane. The clear laminate survives one shot:
    // the punched glass is missing, but the transparent film can still register the next hit.
    // The projected chart is monotone across the *audited* curved screen. Every new vertex
    // is interpolated on its original triangle, never laid on a flat billboard.
    internal sealed class WindshieldFilm : System.IDisposable
    {
        struct Vertex
        {
            internal Vector3 P,N; internal Vector2 UV;
            internal static Vertex Mix(Vertex a,Vertex b,float t)=>new Vertex {
                P=Vector3.LerpUnclamped(a.P,b.P,t),N=Vector3.LerpUnclamped(a.N,b.N,t),UV=Vector2.LerpUnclamped(a.UV,b.UV,t)};
        }
        sealed class Batch
        {
            internal readonly List<Vector3> pos=new(),norm=new();
            readonly List<Vector2> uv=new(); readonly List<int> indices=new();
            internal float area;
            internal void Add(Vertex a,Vertex b,Vertex c,float lift=0)
            {
                float ar=.5f*Vector3.Cross(b.P-a.P,c.P-a.P).magnitude;
                if(ar<1e-10f)return;
                area+=ar;
                void V(Vertex v){indices.Add(pos.Count);var n=v.N.normalized;pos.Add(v.P+n*lift);norm.Add(n);uv.Add(v.UV);}
                V(a);V(b);V(c);
            }
            internal void Fan(Vertex[] p,int count,float lift=0)
            {for(int k=2;k<count;k++)Add(p[0],p[k-1],p[k],lift);}
            internal void Write(Mesh m)
            {m.Clear();m.SetVertices(pos);m.SetNormals(norm);m.SetUVs(0,uv);m.SetTriangles(indices,0,true);}
        }
        const int Spokes=11;
        readonly Vertex[] vertices;
        readonly List<int> faces=new();
        readonly Dictionary<(int,int),int> edgeCount=new();
        readonly MeshRenderer source;
        readonly float area;
        // A triangle clipped by N convex half spaces can have at most 3+N corners.
        readonly Vertex[] poly=new Vertex[20],inside=new Vertex[20],outside=new Vertex[20];
        Mesh sheet,lines;
        MeshRenderer glazing,cracks;
        Material fracture;
        internal bool Punctured { get; private set; }
        internal float Fraction {get; private set;}=1;
        internal int CrackVertices=>cracks && cracks.enabled && lines?lines.vertexCount:0;
        internal WindshieldFilm(MeshRenderer view,List<Vector3> pos,int[] tri,int[] ids,Vector3[] norm,Vector2[] uv)
        {
            source=view;
            vertices=new Vertex[pos.Count];
            for(int i=0;i<pos.Count;i++)vertices[i]=new Vertex{P=pos[i], N=norm.Length==pos.Count?norm[i]:new Vector3(0,.8f,.6f),
                UV=uv.Length==pos.Count?uv[i]:Vector2.zero};
            for(int f=0;f<ids.Length;f++)
            {
                if(ids[f]!=0)continue;
                int a=tri[3*f],b=tri[3*f+1],c=tri[3*f+2];
                faces.Add(a);faces.Add(b);faces.Add(c);
                area+=.5f*Vector3.Cross(pos[b]-pos[a],pos[c]-pos[a]).magnitude;
                Count(a,b);Count(b,c);Count(c,a);
            }
        }
        static (int,int) Key(int a,int b)=>a<b?(a,b):(b,a);
        void Count(int a,int b){var key=Key(a,b);edgeCount.TryGetValue(key,out var n);edgeCount[key]=n+1;}
        static Vector2 Chart(Vector3 p)=>new Vector2(p.x,p.y*.6f-p.z*.8f);
        static float Cross(Vector2 a,Vector2 b)=>a.x*b.y-a.y*b.x;

        // Partition a surface polygon into two sets along a line in chart space. Intersection
        // samples preserve source UVs and shading as well as silhouette, even at window edges.
        static void Split(Vertex[] p,int n,Vector2 a,Vector2 b,Vertex[] yes,out int ny,Vertex[] no,out int nn)
        {
            ny=nn=0;if(n==0)return;
            var edge=b-a;var last=p[n-1];float d0=Cross(edge,Chart(last.P)-a);
            for(int i=0;i<n;i++)
            {
                var cur=p[i];float d1=Cross(edge,Chart(cur.P)-a);
                if(d0<0 && d1>0 || d0>0 && d1<0)
                {
                    var q=Vertex.Mix(last,cur,d0/(d0-d1));yes[ny++]=q;no[nn++]=q;
                }
                if(d1>=0)yes[ny++]=cur;
                if(d1<=0)no[nn++]=cur;
                last=cur;d0=d1;
            }
        }
        int Face(int i)
        {
            poly[0]=vertices[faces[i]];poly[1]=vertices[faces[i+1]];poly[2]=vertices[faces[i+2]];
            return 3;
        }
        bool Overlaps(int i,Vector2 lo,Vector2 hi)
        {
            var a=Chart(vertices[faces[i]].P);var b=Chart(vertices[faces[i+1]].P);var c=Chart(vertices[faces[i+2]].P);
            return !(Mathf.Max(a.x,Mathf.Max(b.x,c.x))<lo.x || Mathf.Min(a.x,Mathf.Min(b.x,c.x))>hi.x ||
                Mathf.Max(a.y,Mathf.Max(b.y,c.y))<lo.y || Mathf.Min(a.y,Mathf.Min(b.y,c.y))>hi.y);
        }
        int Clip(int n,Vector2 a,Vector2 b,Batch rejected=null)
        {
            Split(poly,n,a,b,inside,out var ni,outside,out var no);
            rejected?.Fan(outside,no);
            System.Array.Copy(inside,poly,ni);return ni;
        }
        static Vector2 Dir(float angle)=>new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
        void Stroke(Batch ink,Vector2 a,Vector2 b,float width)
        {
            var d=b-a;if(d.sqrMagnitude<1e-8f)return;
            var n=new Vector2(-d.y,d.x).normalized*width;
            var l=a-n;var r=b-n;var t=b+n*.55f;var h=a+n;
            var lo=Vector2.Min(a,b)-Vector2.one*width;var hi=Vector2.Max(a,b)+Vector2.one*width;
            for(int i=0;i<faces.Count;i+=3)
            {
                if(!Overlaps(i,lo,hi))continue;
                int count=Face(i);count=Clip(count,l,r);count=Clip(count,r,t);
                count=Clip(count,t,h);count=Clip(count,h,l);ink.Fan(poly,count,.0011f);
            }
        }
        internal void Puncture(Vector3 localImpact)
        {
            var skin=new Batch();var ink=new Batch();var center=Chart(localImpact);var rim=new Vector2[Spokes];
            var inner=new Vector2[Spokes];var outer=new Vector2[Spokes];var tips=new Vector2[Spokes];
            var seed=Mathf.Repeat(center.x*27.3f+center.y*9.1f,1f)*2;
            for(int i=0;i<Spokes;i++)
            {
                float angle=seed+i*(2*Mathf.PI/Spokes);
                float r=.019f+.004f*Mathf.Sin(3.82f*i+seed);
                rim[i]=center+Dir(angle)*r;
                inner[i]=center+Dir(angle+.13f*Mathf.Sin(i+seed))*(r+.032f+.009f*Mathf.Cos(i*1.41f));
                outer[i]=center+Dir(angle-.10f*Mathf.Cos(i+seed))*(.10f+.026f*Mathf.Sin(i*2.7f));
                tips[i]=center+Dir(angle+.14f*Mathf.Sin(i*1.2f))*(.17f+.047f*Mathf.Cos(i*2.32f+seed));
            }
            for(int i=0;i<faces.Count;i+=3)
            {
                int count=Face(i);
                if(!Overlaps(i,center-Vector2.one*.025f,center+Vector2.one*.025f)) {skin.Fan(poly,count);continue;}
                for(int s=0;s<Spokes && count>0;s++)count=Clip(count,rim[s],rim[(s+1)%Spokes],skin);
                // Only the polygon inside every edge is missing.
            }
            for(int i=0;i<Spokes;i++)
            {
                int k=(i+1)%Spokes;
                Stroke(ink,rim[i],rim[k],.0024f);Stroke(ink,rim[i],inner[i],.0019f);
                Stroke(ink,inner[i],outer[i],.0014f);Stroke(ink,outer[i],tips[i],.0010f);
                if(i%4!=1)Stroke(ink,inner[i],inner[k],.0011f);
                if(i%3==0)Stroke(ink,outer[i],Vector2.Lerp(inner[k],outer[k],.52f),.0010f);
            }
            EnsureSheet();
            if(!fracture)
            {
                fracture=new Material(source.sharedMaterial){name="Mesa laminated fissures"};
                fracture.SetColor("_BaseColor",new Color(.83f,.90f,.91f,.92f));
                fracture.SetFloat("_Smoothness",.4f);
                cracks=Child("Mesa front stress lines",fracture,out lines);
                cracks.sortingOrder=glazing.sortingOrder+1;
            }
            skin.Write(sheet);ink.Write(lines);Punctured=true;Fraction=skin.area/area;
        }
        internal void TearOut()
        {
            var scraps=new Batch();
            for(int i=0;i<faces.Count;i+=3)
            for(int e=0;e<3;e++)
            {
                int a=faces[i+e],b=faces[i+(e+1)%3],c=faces[i+(e+2)%3];
                if(edgeCount[Key(a,b)]!=1)continue;
                var va=vertices[a];var vb=vertices[b];var mid=Vertex.Mix(va,vb,.5f);
                float s=Mathf.Repeat(Chart(mid.P).x*9.7f+Chart(mid.P).y*12.23f+.31f,1f);
                if(s<.30f)continue;
                scraps.Add(Vertex.Mix(va,vb,.12f),Vertex.Mix(va,vb,.88f),
                    Vertex.Mix(mid,vertices[c],.09f+.17f*s));
            }
            EnsureSheet();scraps.Write(sheet);if(cracks)cracks.enabled=false;Fraction=scraps.area/area;
        }
        void EnsureSheet(){if(!glazing)glazing=Child("Mesa front safety film",source.sharedMaterial,out sheet);}
        MeshRenderer Child(string name,Material material,out Mesh m)
        {
            var go=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
            go.transform.SetParent(source.transform,false);go.layer=source.gameObject.layer;
            m=new Mesh{name=name};go.GetComponent<MeshFilter>().sharedMesh=m;
            var view=go.GetComponent<MeshRenderer>();view.sharedMaterial=material;
            view.shadowCastingMode=ShadowCastingMode.Off;view.receiveShadows=source.receiveShadows;
            view.lightProbeUsage=source.lightProbeUsage;view.reflectionProbeUsage=source.reflectionProbeUsage;
            view.sortingOrder=source.sortingOrder;view.rayTracingMode=UnityEngine.Experimental.Rendering.RayTracingMode.Off;
            return view;
        }
        public void Dispose()
        {
            if(glazing)Object.Destroy(glazing.gameObject);if(cracks)Object.Destroy(cracks.gameObject);
            if(sheet)Object.Destroy(sheet);if(lines)Object.Destroy(lines);if(fracture)Object.Destroy(fracture);
        }
    }
}
