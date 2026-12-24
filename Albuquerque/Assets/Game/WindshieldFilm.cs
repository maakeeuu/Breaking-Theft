using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace ABQ
{
    // One instance per authored pane. The original curved face topology defines the
    // support for every visible fragment, perforation and fracture (including rear glass).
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
            internal readonly List<Vertex> vertices=new();
            readonly List<Color> colors=new();
            internal float area;
            internal void Add(Vertex a,Vertex b,Vertex c,Color tint)
            {
                float ar=.5f*Vector3.Cross(b.P-a.P,c.P-a.P).magnitude;
                if(ar<1e-10f)return;
                area+=ar;vertices.Add(a);vertices.Add(b);vertices.Add(c);
                colors.Add(tint);colors.Add(tint);colors.Add(tint);
            }
            internal void Fan(Vertex[] p,int count,Color tint)
            {for(int k=2;k<count;k++)Add(p[0],p[k-1],p[k],tint);}
            internal void Write(Mesh m,float lift=0)
            {
                var pos=new List<Vector3>(vertices.Count);var norm=new List<Vector3>(vertices.Count);
                var uv=new List<Vector2>(vertices.Count);var idx=new int[vertices.Count];
                foreach(var v in vertices){var n=v.N.normalized;idx[pos.Count]=pos.Count;pos.Add(v.P+n*lift);norm.Add(n);uv.Add(v.UV);}
                m.Clear();m.indexFormat=vertices.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16;
                m.SetVertices(pos);m.SetNormals(norm);m.SetUVs(0,uv);m.SetColors(colors);m.SetTriangles(idx,0,true);
            }
        }
        const int HoleEdges=12,Spokes=15;
        sealed class Wound
        {
            internal Vector2 Center;
            internal Vector2[] Rim=new Vector2[HoleEdges];
            internal Vector2 Lo,Hi;
            internal float Seed,Size;
        }
        readonly Vertex[] vertices;
        readonly List<int> faces=new();
        readonly List<Wound> wounds=new(2);
        readonly Dictionary<(int,int),int> edgeCount=new();
        readonly MeshRenderer source;
        readonly Vector3 chartU,chartV;
        readonly float area,spread;
        // A triangle clipped by N convex half spaces can have at most 3+N corners.
        readonly Vertex[] poly=new Vertex[24],inside=new Vertex[24],outside=new Vertex[24];
        Mesh sheet,lines;
        MeshRenderer glazing,cracks;
        Material fracture;
        internal int Impacts {get; private set;}
        internal float Fraction {get; private set;}=1;
        internal int CrackVertices=>cracks && cracks.enabled && lines?lines.vertexCount:0;
        internal int Holes=>wounds.Count;
        internal Vector3 Center {get;}
        internal Vector3 Normal {get;}
        internal WindshieldFilm(MeshRenderer view,List<Vector3> pos,int[] tri,int[] ids,int pane,Vector3[] norm,Vector2[] uv)
        {
            source=view;vertices=new Vertex[pos.Count];
            for(int i=0;i<pos.Count;i++)vertices[i]=new Vertex{P=pos[i], N=norm.Length==pos.Count?norm[i]:Vector3.up,
                UV=uv.Length==pos.Count?uv[i]:Vector2.zero};
            var average=Vector3.zero;var center=Vector3.zero;
            for(int f=0;f<ids.Length;f++)
            {
                if(ids[f]!=pane)continue;
                int a=tri[3*f],b=tri[3*f+1],c=tri[3*f+2];
                faces.Add(a);faces.Add(b);faces.Add(c);
                var cross=Vector3.Cross(pos[b]-pos[a],pos[c]-pos[a]);float ar=.5f*cross.magnitude;
                area+=ar;average+=cross;center+=(pos[a]+pos[b]+pos[c])*(ar/3);
                Count(a,b);Count(b,c);Count(c,a);
            }
            Center=center/area;Normal=average.normalized;
            // Each authored pane is a single valued surface in this chart, including the
            // near-horizontal upper rear glass and the sloped/curved windscreen.
            chartU=Vector3.ProjectOnPlane(Mathf.Abs(Normal.x)>.7f?Vector3.forward:Vector3.right,Normal).normalized;
            chartV=Vector3.Cross(Normal,chartU).normalized;
            var lo=Chart(vertices[faces[0]].P);var hi=lo;
            foreach(int i in faces){var q=Chart(vertices[i].P);lo=Vector2.Min(lo,q);hi=Vector2.Max(hi,q);}
            spread=Mathf.Clamp(Mathf.Max(hi.x-lo.x,hi.y-lo.y)*.33f,.18f,.46f);
        }
        // Aiming points for opt-in player probes: choose distinct places on the actual
        // pane, then interpolate the surface triangle under the chosen chart coordinate.
        internal Vector3 SightPoint(int shot)
        {
            var target=Chart(Center)+new Vector2(shot==0?-spread*.23f:shot==1?spread*.23f:0,0);
            float best=float.PositiveInfinity;var fallback=Center;
            for(int i=0;i<faces.Count;i+=3)
            {
                var a=vertices[faces[i]].P;var b=vertices[faces[i+1]].P;var c=vertices[faces[i+2]].P;
                var x=Chart(a);var ab=Chart(b)-x;var ac=Chart(c)-x;var rel=target-x;
                float det=Cross(ab,ac);
                if(Mathf.Abs(det)>1e-8f)
                {
                    float u=Cross(rel,ac)/det,v=Cross(ab,rel)/det;
                    if(u>=0 && v>=0 && u+v<=1)return a+(b-a)*u+(c-a)*v;
                }
                var mid=(a+b+c)/3;float dist=(Chart(mid)-target).sqrMagnitude;
                if(dist<best){best=dist;fallback=mid;}
            }
            return fallback;
        }
        static (int,int) Key(int a,int b)=>a<b?(a,b):(b,a);
        void Count(int a,int b){var key=Key(a,b);edgeCount.TryGetValue(key,out var n);edgeCount[key]=n+1;}
        Vector2 Chart(Vector3 p)=>new Vector2(Vector3.Dot(p,chartU),Vector3.Dot(p,chartV));
        static float Cross(Vector2 a,Vector2 b)=>a.x*b.y-a.y*b.x;

        void Split(Vertex[] p,int n,Vector2 a,Vector2 b,Vertex[] yes,out int ny,Vertex[] no,out int nn)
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
        bool Overlaps(Vertex a,Vertex b,Vertex c,Vector2 lo,Vector2 hi)
        {
            var x=Chart(a.P);var y=Chart(b.P);var z=Chart(c.P);
            return !(Mathf.Max(x.x,Mathf.Max(y.x,z.x))<lo.x || Mathf.Min(x.x,Mathf.Min(y.x,z.x))>hi.x ||
                Mathf.Max(x.y,Mathf.Max(y.y,z.y))<lo.y || Mathf.Min(x.y,Mathf.Min(y.y,z.y))>hi.y);
        }
        int Clip(int n,Vector2 a,Vector2 b,Batch rejected=null,Color tint=default)
        {
            Split(poly,n,a,b,inside,out var ni,outside,out var no);
            rejected?.Fan(outside,no,tint);
            System.Array.Copy(inside,poly,ni);return ni;
        }
        static Vector2 Dir(float angle)=>new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
        Batch Subtract(Batch original,Wound w)
        {
            var kept=new Batch();var src=original.vertices;
            for(int i=0;i<src.Count;i+=3)
            {
                var a=src[i];var b=src[i+1];var c=src[i+2];
                if(!Overlaps(a,b,c,w.Lo,w.Hi)){kept.Add(a,b,c,Color.white);continue;}
                poly[0]=a;poly[1]=b;poly[2]=c;int count=3;
                for(int s=0;s<HoleEdges && count>0;s++)count=Clip(count,w.Rim[s],w.Rim[(s+1)%HoleEdges],kept,Color.white);
                // Only the polygon inside every edge is missing.
            }
            return kept;
        }
        // Every fracture is clipped on the real surface. Intersect the actual remaining
        // skin, not the original pane, so the second web never draws over the first hole.
        void Stroke(Batch ink,Batch skin,Vector2 a,Vector2 b,float width,Color tint)
        {
            var d=b-a;if(d.sqrMagnitude<1e-8f)return;
            var n=new Vector2(-d.y,d.x).normalized*width;
            var l=a-n;var r=b-n;var t=b+n*.78f;var h=a+n;
            var lo=Vector2.Min(a,b)-Vector2.one*width;var hi=Vector2.Max(a,b)+Vector2.one*width;
            var vs=skin.vertices;
            for(int i=0;i<vs.Count;i+=3)
            {
                if(!Overlaps(vs[i],vs[i+1],vs[i+2],lo,hi))continue;
                poly[0]=vs[i];poly[1]=vs[i+1];poly[2]=vs[i+2];int count=3;
                count=Clip(count,l,r);count=Clip(count,r,t);count=Clip(count,t,h);count=Clip(count,h,l);
                ink.Fan(poly,count,tint);
            }
        }
        void Crack(Batch ink,Batch skin,Vector2 a,Vector2 b,float w,bool root=false)
        {
            // Pale frosted rim, a dark inner split and a thinner bright glass edge: stays
            // readable with a dark cabin, white paint or bright sky behind the glass.
            // Tapered bands are still legible after temporal AA at ordinary third-person distances.
            // Narrow hairline split and muted pale lip, not a solid white ribbon.
            // Keep the subtle frosting local, with thinner and fainter outer branches.
            w*=.66f;
            Stroke(ink,skin,a,b,w*1.85f,new Color(.63f,.69f,.72f,root?.27f:.15f));
            Stroke(ink,skin,a,b,w,new Color(.080f,.102f,.112f,.80f));
            var d=(b-a).normalized;var offset=new Vector2(-d.y,d.x)*w*.65f;
            Stroke(ink,skin,a+offset,b+offset,w*.64f,new Color(.77f,.83f,.85f,root?.88f:.79f));
        }
        void Web(Batch ink,Batch skin,Wound w)
        {
            const int Rings=4;var rings=new Vector2[Rings+1,Spokes];
            for(int i=0;i<Spokes;i++)
            {
                float angle=w.Seed+(2*Mathf.PI/Spokes)*i+.065f*Mathf.Sin(3.71f*i+w.Seed);
                float reach=w.Size*(.62f+.38f*Mathf.Repeat(i*.618034f+w.Seed,1f));
                for(int k=0;k<=Rings;k++)
                {
                    float d=Mathf.Lerp(.022f,reach,(k+1f)/(Rings+1f));
                    float wobble=k==0?.006f:.029f*Mathf.Sin(i*2.7f+k*3.13f+w.Seed);
                    rings[k,i]=w.Center+Dir(angle+.16f*Mathf.Sin(i*2.2f+k*2.15f))*Mathf.Max(.035f,d+wobble);
                }
                Crack(ink,skin,w.Center+Dir(angle)*.023f,rings[0,i],.0042f,true);
                for(int k=1;k<=Rings;k++)Crack(ink,skin,rings[k-1,i],rings[k,i],Mathf.Lerp(.0036f,.0018f,k/(float)Rings));
                if(i%3==0)
                {
                    var fork=rings[3,i]+Dir(angle+.47f)*reach*.21f;
                    Crack(ink,skin,rings[2,i],fork,.0019f);
                }
            }
            for(int i=0;i<HoleEdges;i++)Crack(ink,skin,w.Rim[i],w.Rim[(i+1)%HoleEdges],.0058f,true);
            for(int k=0;k<Rings;k++)
                for(int i=0;i<Spokes;i++)
                {
                    if((i+k*2)%7==0 && k>1)continue;
                    Crack(ink,skin,rings[k,i],rings[k,(i+1)%Spokes],Mathf.Lerp(.0029f,.0018f,k/(float)Rings));
                }
        }
        internal void Puncture(Vector3 localImpact)
        {
            Impacts++;
            var center=Chart(localImpact);var seed=Mathf.Repeat(center.x*27.3f+center.y*9.1f+Impacts*.29f,1f)*6.28f;
            var w=new Wound{Center=center,Seed=seed,Size=spread*(Impacts==1?1f:1.10f)};
            if(wounds.Count>0 && (wounds[0].Center-center).sqrMagnitude<.0009f)
            {
                // A repeat into the same perforation widens the original mark rather than
                // manufacturing a second, nonexistent impact point.
                w.Center=wounds[0].Center;w.Size=spread*1.28f;wounds.Clear();
            }
            w.Lo=w.Hi=w.Center;
            for(int i=0;i<HoleEdges;i++)
            {
                float rad=(wounds.Count==0 && Impacts==2?.031f:.022f)+.0018f*Mathf.Sin(i*2.433f+seed);
                w.Rim[i]=w.Center+Dir(seed+i*(2*Mathf.PI/HoleEdges))*rad;
                w.Lo=Vector2.Min(w.Lo,w.Rim[i]);w.Hi=Vector2.Max(w.Hi,w.Rim[i]);
            }
            wounds.Add(w);
            var skin=new Batch();var ink=new Batch();
            for(int i=0;i<faces.Count;i+=3)skin.Add(vertices[faces[i]],vertices[faces[i+1]],vertices[faces[i+2]],Color.white);
            foreach(var mark in wounds)skin=Subtract(skin,mark);
            foreach(var mark in wounds)Web(ink,skin,mark);
            EnsureSheet();
            if(!fracture)
            {
                var shader=Resources.Load<Shader>("ABQ/MesaPaneCracks");
                fracture=new Material(shader?shader:source.sharedMaterial.shader){name="Mesa safety glass fractures"};
                // HDRP only submits regular transparent renderers inside its 3000 +/- 50 group.
                // 3250 is not a later transparency layer; it falls between HDRP's queues.
                // Standard Mesa glazing is 3000, so 3030 is after glazing but still drawn.
                fracture.renderQueue=3030;
                cracks=Child("Mesa surface cracks",fracture,out lines);
                cracks.sortingOrder=glazing.sortingOrder+1;
            }
            skin.Write(sheet);ink.Write(lines,.0014f);Fraction=skin.area/area;
        }
        internal void TearOut()
        {
            var scraps=new Batch();
            // Tiny irregular pieces anchored to original perimeter edges; cap the
            // area across coarser side fan meshes as well as finely tessellated glass.
            float boundary=0;
            for(int i=0;i<faces.Count;i+=3)
                for(int e=0;e<3;e++)
                {
                    int a=faces[i+e],b=faces[i+(e+1)%3],c=faces[i+(e+2)%3];
                    if(edgeCount[Key(a,b)]==1)boundary+=.5f*Vector3.Cross(vertices[b].P-vertices[a].P,vertices[c].P-vertices[a].P).magnitude;
                }
            float depth=Mathf.Min(.22f,.035f*area/Mathf.Max(.001f,boundary*.76f));
            for(int i=0;i<faces.Count;i+=3)
            for(int e=0;e<3;e++)
            {
                int a=faces[i+e],b=faces[i+(e+1)%3],c=faces[i+(e+2)%3];
                if(edgeCount[Key(a,b)]!=1)continue;
                var va=vertices[a];var vb=vertices[b];var mid=Vertex.Mix(va,vb,.5f);
                float s=Mathf.Repeat(Chart(mid.P).x*9.7f+Chart(mid.P).y*12.23f+.31f,1f);
                if(s<.22f)continue;
                scraps.Add(Vertex.Mix(va,vb,.12f),Vertex.Mix(va,vb,.88f),
                    Vertex.Mix(mid,vertices[c],depth*(.4f+.6f*s)),Color.white);
            }
            EnsureSheet();scraps.Write(sheet);if(cracks)cracks.enabled=false;Fraction=scraps.area/area;Impacts=3;
        }
        void EnsureSheet(){if(!glazing)glazing=Child("Mesa staged glass",source.sharedMaterial,out sheet);}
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
