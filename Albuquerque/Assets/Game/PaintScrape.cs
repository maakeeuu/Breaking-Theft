using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;
using ShadowCastingMode=UnityEngine.Rendering.ShadowCastingMode;
using UnityEngine.Rendering.HighDefinition;
using Object=UnityEngine.Object;

namespace ABQ
{
    // Attach every scratch vertex to one live body triangle. No changes to
    // the paint's road-film UVs, shot geometry, window materials or colliders.
    internal sealed class PaintScrape : System.IDisposable
    {
        const int MaxMarks=6,MaxFaces=320;
        readonly MeshFilter source;
        readonly Queue<List<Facet>> marks=new(MaxMarks);
        readonly Vector3[] temp=new Vector3[12],poly=new Vector3[12];
        readonly Finishes finishes;
        readonly bool ownsMaterials;
        Mesh topology;
        int[] indices;
        Mesh overlay;
        MeshRenderer display;
        internal int TriangleCount {get;private set;}

        struct Facet
        {
            internal Vector3Int triangle;
            internal Vector3 u,v,w;
            internal bool metal;
        }

        internal PaintScrape(MeshFilter filter,Finishes shared=null)
        {
            source=filter;
            ownsMaterials=shared==null;
            finishes=shared??new Finishes();
        }

        // A dent moves vertices. Only a detached assembly changes the index
        // buffer. Revalidate the existing ribbons once when that happens.
        void Topology(Mesh live,bool changed)
        {
            if(!changed && topology==live && indices!=null && indices.Length==live.GetIndexCount(0))return;
            topology=live;
            indices=live.triangles;
            if(marks.Count==0)return;
            using var pf=HashSetPool<Vector3Int>.Get(out var faces);
            for(int i=0;i<indices.Length;i+=3)faces.Add(new Vector3Int(indices[i],indices[i+1],indices[i+2]));
            foreach(var group in marks)
            {
                int count=0;
                for(int i=0;i<group.Count;i++)
                    if(faces.Contains(group[i].triangle))group[count++]=group[i];
                if(count<group.Count)group.RemoveRange(count,group.Count-count);
            }
        }

        static float Cross(Vector2 a,Vector2 b)=>a.x*b.y-a.y*b.x;

        static bool Edge(Vector2 a,Vector2 b,float margin,ref float lo,ref float hi)
        {
            var edge=b-a;
            float limit=Cross(a,b)+margin*Mathf.Abs(edge.x);
            if(Mathf.Abs(edge.y)<1e-8f)return limit>=0;
            if(edge.y>0)hi=Mathf.Min(hi,limit/edge.y);
            else lo=Mathf.Max(lo,limit/edge.y);
            return hi>lo;
        }

        // Clip the stroke centre line to the outward face in decal space.
        // The optional margin accounts for its width during the broad phase.
        internal static bool ClipSegment(Vector2 a,Vector2 b,Vector2 c,ref float from,ref float to,float margin=0)
            =>Cross(b-a,c-a)>1e-9f && Edge(a,b,margin,ref from,ref to) &&
                Edge(b,c,margin,ref from,ref to) && Edge(c,a,margin,ref from,ref to);

        // Vertices in the two scratch buffers are barycentric coordinates.
        // A half-plane only needs its signed distances at the three corners.
        static int Cut(Vector3[] input,Vector3[] output,int n,Vector3 distance)
        {
            if(n<3)return 0;
            var a=input[n-1];
            float previous=Vector3.Dot(a,distance);
            int size=0;
            for(int i=0;i<n;i++)
            {
                var b=input[i];
                float current=Vector3.Dot(b,distance);
                if((previous<0)!=(current<0))output[size++]=Vector3.LerpUnclamped(a,b,previous/(previous-current));
                if(current>=0)output[size++]=b;
                a=b;previous=current;
            }
            return size;
        }

        internal void Stamp(Vector3 centre,Vector3 inward,Vector3 tangent,float strength,bool moved=true)
        {
            if(!source || !source.sharedMesh || !source.sharedMesh.isReadable || inward.sqrMagnitude<.01f)return;
            var live=source.sharedMesh;
            if(live.subMeshCount!=1 || live.GetTopology(0)!=MeshTopology.Triangles)return;
            float power=Mathf.Clamp01(strength);
            if(power<=0 || live.bounds.SqrDistance(centre)>.55f){if(moved)Refresh(false);return;}
            var normal=-inward.normalized;
            var along=Vector3.ProjectOnPlane(tangent,normal);
            bool sliding=along.sqrMagnitude>.04f;
            if(!sliding)along=Vector3.Cross(normal,Mathf.Abs(normal.y)>.9f?Vector3.right:Vector3.up);
            along.Normalize();
            var across=Vector3.Cross(normal,along);
            Topology(live,false);
            using var pv=ListPool<Vector3>.Get(out var positions);
            live.GetVertices(positions);
            var vertices=System.Buffers.ArrayPool<Vector3>.Shared.Rent(positions.Count);
            try
            {
                for(int i=0;i<positions.Count;i++)
                {
                    var d=positions[i]-centre;
                    vertices[i]=new Vector3(Vector3.Dot(d,along),Vector3.Dot(d,across),Vector3.Dot(d,normal));
                }
                if(CutRibbons(vertices,centre,power,sliding) || moved)Refresh(live,positions);
            }
            finally{System.Buffers.ArrayPool<Vector3>.Shared.Return(vertices);}
        }

        bool CutRibbons(Vector3[] vertices,Vector3 centre,float power,bool sliding)
        {
            // Reject remote triangles once per stamp before clipping the
            // individual ribbons. A full panel can contain thousands of faces.
            using var pc=UnityEngine.Pool.ListPool<Vector3Int>.Get(out var candidates);
            for(int i=0;i<indices.Length;i+=3)
            {
                var tri=new Vector3Int(indices[i],indices[i+1],indices[i+2]);
                var a=vertices[tri.x];var b=vertices[tri.y];var c=vertices[tri.z];
                if(a.z<-.38f && b.z<-.38f && c.z<-.38f || a.z>.12f && b.z>.12f && c.z>.12f ||
                   a.x<-.71f && b.x<-.71f && c.x<-.71f || a.x>.30f && b.x>.30f && c.x>.30f ||
                   a.y<-.16f && b.y<-.16f && c.y<-.16f || a.y>.16f && b.y>.16f && c.y>.16f)continue;
                var face=Vector3.Cross(b-a,c-a);
                if(face.z>.24f*face.magnitude)candidates.Add(tri);
            }
            if(candidates.Count==0)return false;
            var output=ListPool<Facet>.Get();
            var random=new System.Random(Mathf.RoundToInt((centre.x+2*centre.y+4*centre.z)*1301));
            float Roll(float a,float b)=>Mathf.Lerp(a,b,(float)random.NextDouble());
            float length=(sliding?.22f+.71f*power:.085f+.21f*power);
            int lines=2+Mathf.RoundToInt(power*4);
            // Each line is a series of unequal tapered spans. Dark shoulders
            // and bare metal share edges rather than overlapping in depth.
            for(int line=0;line<lines && output.Count<MaxFaces;line++)
            {
                float y0=line==0?0:Roll(-.075f,.075f);
                float span=length*(line==0?1:Roll(.34f,.93f));
                float x0=span*(sliding?-.72f:-.5f)+Roll(-.025f,.025f);
                float width=(.0035f+.009f*power)*(line==0?1:Roll(.35f,.83f));
                float slope=Roll(-.032f,.032f);
                float w0=0;
                for(int s=1;s<=5 && output.Count<MaxFaces;s++)
                {
                    float x1=x0+span*.2f;
                    float y1=y0+slope*(x1-x0)+Roll(-.0022f,.0022f);
                    float w1=s==5?0:width*Roll(.52f,1);
                    float core=Roll(.24f,.63f);
                    float mid=(y0+y1)*.5f,margin=Mathf.Max(w0,w1)+.5f*Mathf.Abs(y1-y0);
                    foreach(var tri in candidates)
                    {
                        if(output.Count>=MaxFaces)break;
                        var a=vertices[tri.x];var b=vertices[tri.y];var c=vertices[tri.z];
                        if(a.x<x0 && b.x<x0 && c.x<x0 || a.x>x1 && b.x>x1 && c.x>x1)continue;
                        if(a.y<mid-margin && b.y<mid-margin && c.y<mid-margin ||
                           a.y>mid+margin && b.y>mid+margin && c.y>mid+margin)continue;
                        float from=x0,to=x1;
                        var offset=Vector2.up*mid;
                        if(!ClipSegment((Vector2)a-offset,(Vector2)b-offset,(Vector2)c-offset,ref from,ref to,margin))continue;
                        var x=new Vector3(a.x,b.x,c.x);
                        var z=new Vector3(a.z,b.z,c.z);
                        var f=(x-Vector3.one*x0)/(x1-x0);
                        var y=new Vector3(a.y,b.y,c.y)-Vector3.one*y0-f*(y1-y0);
                        var w=Vector3.one*w0+f*(w1-w0);
                        for(int band=0;band<3;band++)
                        {
                            float lo=band==0?-1:band==1?-core:core;
                            float hi=band==0?-core:band==1?core:1;
                            poly[0]=Vector3.right;poly[1]=Vector3.up;poly[2]=Vector3.forward;
                            int n=Cut(poly,temp,3,z+Vector3.one*.38f);
                            n=Cut(temp,poly,n,Vector3.one*.12f-z);
                            n=Cut(poly,temp,n,f);
                            n=Cut(temp,poly,n,Vector3.one-f);
                            n=Cut(poly,temp,n,y-lo*w);
                            n=Cut(temp,poly,n,hi*w-y);
                            for(int k=2;k<n && output.Count<MaxFaces;k++)
                                output.Add(new Facet {triangle=tri,u=poly[0],v=poly[k-1],w=poly[k],metal=band==1});
                        }
                    }
                    x0=x1;y0=y1;w0=w1;
                }
            }
            if(output.Count>0)
            {
                if(marks.Count>=MaxMarks)ListPool<Facet>.Release(marks.Dequeue());
                marks.Enqueue(output);
                return true;
            }
            ListPool<Facet>.Release(output);
            return false;
        }

        static Material Finish(string name,Color colour,float metallic,float smoothness)
        {
            var material=new Material(Shader.Find("HDRP/Lit")) {name=name};
            material.SetColor("_BaseColor",colour);
            material.SetFloat("_Metallic",metallic);
            material.SetFloat("_Smoothness",smoothness);
            HDMaterial.ValidateMaterial(material);
            return material;
        }

        internal sealed class Finishes : System.IDisposable
        {
            Material[] materials;
            internal Material[] Shared=>materials??=new[]{
                Finish("Exposed primer",new Color(.14f,.135f,.128f),.08f,.23f),
                Finish("Scraped metal",new Color(.7f,.68f,.63f),.76f,.47f)};
            public void Dispose()
            {
                if(materials==null)return;
                foreach(var mat in materials)Release(mat);
                materials=null;
            }
        }

        void Create()
        {
            var go=new GameObject("Local abrasion",typeof(MeshFilter),typeof(MeshRenderer));
            go.layer=source.gameObject.layer;
            go.transform.SetParent(source.transform,false);
            overlay=new Mesh{name="Clipped paint loss",subMeshCount=2};
            go.GetComponent<MeshFilter>().sharedMesh=overlay;
            display=go.GetComponent<MeshRenderer>();
            overlay.MarkDynamic();
            display.sharedMaterials=finishes.Shared;
            display.shadowCastingMode=ShadowCastingMode.Off;
            display.rayTracingMode=UnityEngine.Experimental.Rendering.RayTracingMode.Off;
            if(source.TryGetComponent<MeshRenderer>(out var renderer))display.renderingLayerMask=renderer.renderingLayerMask;
        }

        internal void Refresh(bool topologyChanged=true)
        {
            TriangleCount=0;
            if(display)display.enabled=false;
            if(marks.Count==0 || !source || !source.sharedMesh || !source.sharedMesh.isReadable)return;
            var live=source.sharedMesh;
            if(live.subMeshCount!=1 || live.GetTopology(0)!=MeshTopology.Triangles)return;
            Topology(live,topologyChanged);
            using var pv=ListPool<Vector3>.Get(out var vertices);
            live.GetVertices(vertices);
            Refresh(live,vertices);
        }

        void Refresh(Mesh live,List<Vector3> vertices)
        {
            if(marks.Count==0)return;
            using var pn=UnityEngine.Pool.ListPool<Vector3>.Get(out var normals);
            live.GetNormals(normals);
            using var po=UnityEngine.Pool.ListPool<Vector3>.Get(out var points);
            using var ps=UnityEngine.Pool.ListPool<Vector3>.Get(out var shading);
            using var pd=UnityEngine.Pool.ListPool<int>.Get(out var dark);
            using var pm=UnityEngine.Pool.ListPool<int>.Get(out var bright);
            foreach(var group in marks)
            foreach(var item in group)
            {
                var id=item.triangle;
                var a=vertices[id.x];var b=vertices[id.y];var c=vertices[id.z];
                var face=Vector3.Cross(b-a,c-a).normalized;
                if(face==Vector3.zero)continue;
                var list=item.metal?bright:dark;
                void Add(Vector3 bary)
                {
                    var n=normals.Count==vertices.Count?
                        (normals[id.x]*bary.x+normals[id.y]*bary.y+normals[id.z]*bary.z).normalized:face;
                    if(Vector3.Dot(n,face)<.4f)n=face;
                    list.Add(points.Count);
                    points.Add(a*bary.x+b*bary.y+c*bary.z+n*.0011f);
                    shading.Add(n);
                }
                Add(item.u);Add(item.v);Add(item.w);
            }
            TriangleCount=points.Count/3;
            if(TriangleCount==0){if(display)display.enabled=false;return;}
            if(!overlay)Create();
            overlay.Clear();overlay.subMeshCount=2;
            overlay.SetVertices(points);overlay.SetNormals(shading);
            overlay.SetTriangles(dark,0,false);overlay.SetTriangles(bright,1,false);
            overlay.RecalculateBounds();
            display.enabled=true;
        }

        static void Release(Object item)
        {
            if(!item)return;
            if(Application.isPlaying)Object.Destroy(item);
            else Object.DestroyImmediate(item);
        }

        public void Dispose()
        {
            while(marks.Count>0)ListPool<Facet>.Release(marks.Dequeue());
            TriangleCount=0;
            if(display){display.enabled=false;Release(display.gameObject);}
            Release(overlay);
            if(ownsMaterials)finishes.Dispose();
        }
    }
}

