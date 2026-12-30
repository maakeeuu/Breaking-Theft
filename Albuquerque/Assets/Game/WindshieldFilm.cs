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
        const int HoleEdges=12;
        sealed class Wound
        {
            internal Vector2 Center;
            internal Vector2[] Rim=new Vector2[HoleEdges];
            internal Vector2 Lo,Hi;
            internal int Seed;

        }
        readonly Vertex[] vertices;
        readonly List<int> faces=new();
        // Use local entropy rather than the game's shared random stream. Identical aim
        // in a new game will not stamp the same spokes. One immutable event seed
        // controls all artwork until the pane is removed; nothing rerolls per frame.
        readonly System.Random entropy=new(System.Guid.NewGuid().GetHashCode());
        Wound wound;
        readonly Dictionary<(int,int),int> edgeCount=new();
        readonly MeshRenderer source;
        readonly Vector3 chartU,chartV;
        readonly float area,spread;
        readonly Vector2 chartLo,chartHi;
        // A triangle clipped by N convex half spaces can have at most 3+N corners.
        readonly Vertex[] poly=new Vertex[24],inside=new Vertex[24],outside=new Vertex[24];
        Mesh sheet,lines;
        MeshRenderer glazing,cracks;
        Material fracture;
        internal int Impacts {get; private set;}
        internal float Fraction {get; private set;}=1;
        internal int CrackVertices=>cracks && cracks.enabled && lines?lines.vertexCount:0;
        internal bool Stress {get; private set;}
        internal int Holes=>Impacts==1 && !Stress && wound!=null?1:0;
        internal int PatternSeed=>wound?.Seed??0;
        internal int Branches {get; private set;}
        internal int Rings {get; private set;}
        internal float CrackCoverage {get; private set;}
        internal Vector3 ImpactPoint {get; private set;}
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
            chartLo=lo;chartHi=hi;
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
        // Every fracture is clipped on the actual remaining glass skin, not the hole.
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
            w*=.60f;
            Stroke(ink,skin,a,b,w*1.85f,new Color(.63f,.69f,.72f,root?.27f:.15f));
            Stroke(ink,skin,a,b,w,new Color(.080f,.102f,.112f,.80f));
            var d=(b-a).normalized;var offset=new Vector2(-d.y,d.x)*w*.65f;
            Stroke(ink,skin,a+offset,b+offset,w*.64f,new Color(.77f,.83f,.85f,root?.88f:.79f));
        }
        static float Range(System.Random random,float a,float b)=>Mathf.Lerp(a,b,(float)random.NextDouble());

        // A body blow loads the perimeter seal. A renderer may contain several
        // windows, so project onto this pane's own boundary in its moving frame.
        internal Vector3 NearestRim(Vector3 local)
        {
            float best=float.PositiveInfinity;
            var nearest=Center;
            foreach(var pair in edgeCount)
            {
                if(pair.Value!=1)continue;
                var a=vertices[pair.Key.Item1].P;
                var edge=vertices[pair.Key.Item2].P-a;
                float t=Vector3.Dot(local-a,edge)/Mathf.Max(1e-10f,edge.sqrMagnitude);
                var p=a+edge*Mathf.Clamp01(t);
                float d=(local-p).sqrMagnitude;
                if(d<best){best=d;nearest=p;}
            }
            return nearest;
        }

        float RayExtent(Vector2 origin,Vector2 direction)
        {
            // Trace to an authored pane edge in its own chart, never a renderer's
            // bounding rectangle. Works for bent windshield and trapezoidal quarters.
            float far=0;
            foreach(var pair in edgeCount)
            {
                if(pair.Value!=1)continue;
                var a=Chart(vertices[pair.Key.Item1].P);var edge=Chart(vertices[pair.Key.Item2].P)-a;
                float det=Cross(direction,edge);if(Mathf.Abs(det)<1e-8f)continue;
                var p=a-origin;float along=Cross(p,edge)/det,u=Cross(p,direction)/det;
                if(along>=0 && u>=-.0001f && u<=1.0001f)far=Mathf.Max(far,along);
            }
            return far;
        }
        void FrameSplits(Batch ink,Batch skin,Wound w,System.Random random)
        {
            // Unequal, tapering fans following the curved skin. There is no
            // bullet hole or concentric ring at the point of frame compression.
            var toCentre=Chart(Center)-w.Center;
            float axis=Mathf.Atan2(toCentre.y,toCentre.x);
            int count=Branches=random.Next(5,8);
            for(int i=0;i<count;i++)
            {
                float angle=axis+Mathf.Lerp(-1.16f,1.16f,(float)i/(count-1))+Range(random,-.12f,.12f);
                var dir=Dir(angle);
                var across=new Vector2(-dir.y,dir.x);
                float reach=RayExtent(w.Center,dir)*(i==count/2?1.02f:Range(random,.32f,.89f));
                if(reach<.01f)continue;
                var a=w.Center;
                for(int k=1;k<=7;k++)
                {
                    float t=k/7f;
                    var b=w.Center+reach*(dir*t+across*Range(random,-.035f,.035f));
                    float width=Mathf.Lerp(.0042f,.0016f,t);
                    Crack(ink,skin,a,b,width,k<=2);
                    if(k==2 || k==4 || k==5)
                    {
                        var fork=Dir(angle+(random.Next(2)==0?1:-1)*Range(random,.4f,1.05f));
                        var tip=b+fork*reach*Range(random,.07f,.19f);
                        Crack(ink,skin,b,tip,width*.62f);
                        Crack(ink,skin,tip,tip+(fork+dir)*reach*.044f,width*.43f);
                    }
                    a=b;
                }
            }
        }
        void EdgeBranches(Batch ink,Batch skin,Wound w,System.Random random)
        {
            // A pane may have sharp corners missed by random angular samples. Seed
            // four fine irregular branches towards the true chart extremities as well.
            // Their bends depend on the event seed and their location on the exact hit.
            for(int axis=0;axis<4;axis++)
            {
                bool horizontal=axis<2,min=axis%2==0;
                float extreme=horizontal?(min?chartLo.x:chartHi.x):(min?chartLo.y:chartHi.y);
                float span=horizontal?chartHi.x-chartLo.x:chartHi.y-chartLo.y;
                var candidates=new List<Vector2>();
                foreach(var e in edgeCount)
                {
                    if(e.Value!=1)continue;
                    var a=Chart(vertices[e.Key.Item1].P);var b=Chart(vertices[e.Key.Item2].P);
                    if(Mathf.Abs((horizontal?a.x:a.y)-extreme)<span*.025f)candidates.Add(a);
                    if(Mathf.Abs((horizontal?b.x:b.y)-extreme)<span*.025f)candidates.Add(b);
                }
                if(candidates.Count==0)continue;
                var tip=candidates[random.Next(candidates.Count)];
                var delta=tip-w.Center;if(delta.sqrMagnitude<.0004f)continue;
                var dir=delta.normalized;var side=new Vector2(-dir.y,dir.x);
                var a1=Vector2.Lerp(w.Center,tip,Range(random,.20f,.38f))+side*Range(random,-.04f,.04f)*delta.magnitude;
                var a2=Vector2.Lerp(w.Center,tip,Range(random,.54f,.73f))+side*Range(random,-.05f,.05f)*delta.magnitude;
                var a3=Vector2.Lerp(w.Center,tip,.87f)+side*Range(random,-.018f,.018f)*delta.magnitude;
                Crack(ink,skin,w.Center,a1,.0024f);Crack(ink,skin,a1,a2,.002f);
                Crack(ink,skin,a2,a3,.0017f);Crack(ink,skin,a3,tip+dir*.002f,.0015f);
            }
        }
        void Web(Batch ink,Batch skin,Wound w)
        {
            // Vary count, angles, length, topology and ring connectivity each hit.
            // Every radial branch reaches the frame; no fixed radius patch on the glass.
            var random=new System.Random(w.Seed);
            int spokes=Branches=random.Next(area>.55f?20:16,area>.55f?27:23);
            int ringsCount=Rings=random.Next(area>.55f?6:5,area>.55f?9:8);
            var rings=new Vector2[ringsCount+1,spokes];var gaps=new float[spokes];
            float total=0;
            for(int i=0;i<spokes;i++){gaps[i]=Range(random,.60f,1.43f);total+=gaps[i];}
            float angle=Range(random,0,2*Mathf.PI);
            for(int i=0;i<spokes;i++)
            {
                float curvature=Range(random,1.45f,2.1f);
                for(int k=0;k<=ringsCount;k++)
                {
                    float t=k==ringsCount?1.06f:Mathf.Pow((k+1f+Range(random,-.22f,.22f))/(ringsCount+1f),curvature);
                    var dir=Dir(angle+Range(random,-.09f,.09f));
                    float reach=RayExtent(w.Center,dir);
                    // The clipped final segment really touches the edge; inner nodes
                    // bunch near the hole and steadily open into irregular cells.
                    rings[k,i]=w.Center+dir*reach*t;
                }
                Crack(ink,skin,w.Center,rings[0,i],Range(random,.0034f,.0041f),true);
                for(int k=1;k<=ringsCount;k++)
                    Crack(ink,skin,rings[k-1,i],rings[k,i],Mathf.Lerp(.0031f,.00165f,k/(float)ringsCount)*Range(random,.85f,1.14f));
                angle+=gaps[i]/total*(2*Mathf.PI);
            }
            for(int i=0;i<HoleEdges;i++)Crack(ink,skin,w.Rim[i],w.Rim[(i+1)%HoleEdges],.0054f,true);
            for(int k=0;k<ringsCount;k++)
                for(int i=0;i<spokes;i++)
                {
                    int next=(i+1)%spokes;
                    if(random.NextDouble()<(k<2?.07:.21))continue;
                    Crack(ink,skin,rings[k,i],rings[k,next],Mathf.Lerp(.00245f,.0015f,k/(float)ringsCount)*Range(random,.82f,1.18f));
                    // Uneven Y forks and oblique splits break up regular ring cells.
                    if(k>0 && random.NextDouble()<.27)
                        Crack(ink,skin,rings[k-1,i],Vector2.Lerp(rings[k,i],rings[k,next],Range(random,.3f,.74f)),.00145f);
                }
            EdgeBranches(ink,skin,w,random);
        }
        float Coverage(Batch ink)
        {
            if(ink.vertices.Count==0)return 0;
            var lo=Chart(ink.vertices[0].P);var hi=lo;
            foreach(var v in ink.vertices){var q=Chart(v.P);lo=Vector2.Min(lo,q);hi=Vector2.Max(hi,q);}
            var size=chartHi-chartLo;var actual=hi-lo;
            return Mathf.Min(actual.x/Mathf.Max(.001f,size.x),actual.y/Mathf.Max(.001f,size.y));
        }
        internal void Puncture(Vector3 localImpact,int savedSeed=0,bool stress=false)
        {
            if(Impacts!=0)return;
            Impacts=1;ImpactPoint=localImpact;Stress=stress;
            var center=Chart(localImpact);
            int seed=savedSeed>0?savedSeed:entropy.Next(1,int.MaxValue);
            var random=new System.Random(seed);
            var w=new Wound{Center=center,Seed=seed};
            wound=w;
            var skin=new Batch();var ink=new Batch();
            for(int i=0;i<faces.Count;i+=3)skin.Add(vertices[faces[i]],vertices[faces[i+1]],vertices[faces[i+2]],Color.white);
            if(stress)FrameSplits(ink,skin,w,random);
            else
            {
                float spin=Range(random,0,2*Mathf.PI);
                w.Lo=w.Hi=w.Center;
                for(int i=0;i<HoleEdges;i++)
                {
                    float rad=Range(random,.0205f,.0235f);
                    w.Rim[i]=w.Center+Dir(spin+i*(2*Mathf.PI/HoleEdges))*rad;
                    w.Lo=Vector2.Min(w.Lo,w.Rim[i]);w.Hi=Vector2.Max(w.Hi,w.Rim[i]);
                }
                skin=Subtract(skin,w);
                Web(ink,skin,w);
            }
            // Frame cracks leave the factory pane intact; only a perforation
            // needs a private replacement mesh for the remaining glass.
            if(!stress)
            {
                EnsureSheet();
                skin.Write(sheet);
                Fraction=skin.area/area;
            }
            if(!fracture)
            {
                var shader=Resources.Load<Shader>("ABQ/MesaPaneCracks");
                fracture=new Material(shader?shader:source.sharedMaterial.shader){name="Mesa safety glass fractures"};
                // HDRP draws ordinary transparent objects only in its 3000 +/- 50 group.
                fracture.renderQueue=3030;
                cracks=Child("Mesa surface cracks",fracture,out lines);
                cracks.sortingOrder=source.sortingOrder+1;
            }
            ink.Write(lines,.0014f);CrackCoverage=Coverage(ink);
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
            EnsureSheet();scraps.Write(sheet);if(cracks)cracks.enabled=false;Fraction=scraps.area/area;Impacts=2;CrackCoverage=0;Stress=false;
        }

        internal void Restore()
        {
            if(glazing)Object.Destroy(glazing.gameObject);
            if(cracks)Object.Destroy(cracks.gameObject);
            if(sheet)Object.Destroy(sheet);
            if(lines)Object.Destroy(lines);
            if(fracture)Object.Destroy(fracture);
            glazing=null;cracks=null;sheet=null;lines=null;fracture=null;
            wound=null;Impacts=0;Fraction=1;Branches=Rings=0;CrackCoverage=0;ImpactPoint=default;Stress=false;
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
