using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace ABQ
{
    // At most two transient draw calls for the car. Each burst uses the struck pane's
    // real shape, tint and curve, then moves independently from the vehicle in world space.
    internal sealed class MesaGlassBurst : MonoBehaviour
    {
        internal sealed class Template
        {
            struct Sample
            {
                internal Vector3 P,N;internal Vector2 U;
                internal static Sample Mid(Sample a,Sample b) => new Sample{P=(a.P+b.P)*.5f,N=(a.N+b.N).normalized,U=(a.U+b.U)*.5f};
            }
            struct Face
            {
                internal Sample A,B,C;
                internal int Group;
                internal Vector3 Center => (A.P+B.P+C.P)/3;
            }
            internal readonly Vector3[] Original,Normal,Centers;
            internal readonly Vector2[] UV;
            internal readonly int[] Index;
            internal readonly byte[] Owner;
            static int Compare(Vector3 a,Vector3 b)
            {
                int x=a.x.CompareTo(b.x);if(x!=0)return x;
                int y=a.y.CompareTo(b.y);return y!=0?y:a.z.CompareTo(b.z);
            }
            internal Template(List<Vector3> pos,int[] idx,int[] ids,int pane,Vector3[] norm,Vector2[] uv)
            {
                var faces=new List<Face>();
                Sample V(int i)=>new Sample{P=pos[i],N=norm.Length==pos.Count?norm[i]:Vector3.zero,
                    U=uv.Length==pos.Count?uv[i]:Vector2.zero};
                int count=0;foreach(int id in ids)if(id==pane)++count;
                void Add(Sample a,Sample b,Sample c)=>faces.Add(new Face{A=a,B=b,C=c});
                for(int f=0;f<ids.Length;f++)
                {
                    if(ids[f]!=pane)continue;
                    Sample a=V(idx[3*f]),b=V(idx[3*f+1]),c=V(idx[3*f+2]);
                    // Refine the simple fans into natural facets; no change to the intact mesh.
                    if(count>=48){Add(a,b,c);continue;}
                    var ab=Sample.Mid(a,b);var bc=Sample.Mid(b,c);var ca=Sample.Mid(c,a);
                    Add(a,ab,ca);Add(ab,b,bc);Add(ca,bc,c);Add(ab,bc,ca);
                }
                int groups=Mathf.Min(16,faces.Count);
                Centers=new Vector3[groups];
                // Distribute seed points over the curved pane rather than assuming a flat XY quad.
                Centers[0]=faces[faces.Count/2].Center;
                for(int g=1;g<groups;g++)
                {
                    float best=-1;
                    foreach(var f in faces)
                    {
                        float near=float.PositiveInfinity;
                        for(int i=0;i<g;i++)near=Mathf.Min(near,(f.Center-Centers[i]).sqrMagnitude);
                        if(near>best){best=near;Centers[g]=f.Center;}
                    }
                }
                var totals=new Vector3[groups];var weights=new float[groups];
                for(int i=0;i<faces.Count;i++)
                {
                    var f=faces[i];float near=float.PositiveInfinity;
                    for(int g=0;g<groups;g++)
                    {
                        float d=(f.Center-Centers[g]).sqrMagnitude;
                        if(d<near){near=d;f.Group=g;}
                    }
                    faces[i]=f;
                    float area=Vector3.Cross(f.B.P-f.A.P,f.C.P-f.A.P).magnitude;
                    totals[f.Group]+=f.Center*area;weights[f.Group]+=area;
                }
                for(int i=0;i<groups;i++)if(weights[i]>0)Centers[i]=totals[i]/weights[i];
                var vertices=new List<Vector3>();var normals=new List<Vector3>();
                var uvs=new List<Vector2>();var owned=new List<byte>();var indices=new List<int>();
                // Share only exact attribute matches within a single moving shard. Distinct normals,
                // bevel faces, UV seams and independently rotating neighbours remain distinct.
                var unique=new Dictionary<(byte,Vector3,Vector3,Vector2),int>();
                var edges=new Dictionary<(int,Vector3,Vector3),(int,Sample,Sample,Vector3)>();
                void Put(Sample v,int g)
                {
                    var local=v.P-Centers[g];var key=((byte)g,local,v.N,v.U);
                    if(!unique.TryGetValue(key,out var index))
                    {
                        index=vertices.Count;unique.Add(key,index);vertices.Add(local);
                        normals.Add(v.N);uvs.Add(v.U);owned.Add((byte)g);
                    }
                    indices.Add(index);
                }
                void Edge(int g,Sample a,Sample b,Vector3 n)
                {
                    var key=Compare(a.P,b.P)<=0?(g,a.P,b.P):(g,b.P,a.P);
                    edges.TryGetValue(key,out var old);edges[key]=(old.Item1+1,a,b,n);
                }
                foreach(var f in faces)
                {
                    var a=f.A;var b=f.B;var c=f.C;int g=f.Group;
                    var n=Vector3.Cross(b.P-a.P,c.P-a.P).normalized;
                    if(a.N.sqrMagnitude<.1f)a.N=n;if(b.N.sqrMagnitude<.1f)b.N=n;if(c.N.sqrMagnitude<.1f)c.N=n;
                    Put(a,g);Put(b,g);Put(c,g);
                    if(pane>=5) // RearGlass is a one-sided opaque finish: detached pieces need a reverse face.
                    {
                        a.N=-a.N;b.N=-b.N;c.N=-c.N;Put(c,g);Put(b,g);Put(a,g);
                    }
                    Edge(g,a,b,n);Edge(g,b,c,n);Edge(g,c,a,n);
                }
                foreach(var edge in edges)
                {
                    if(edge.Value.Item1!=1)continue;
                    int g=edge.Key.Item1;var a=edge.Value.Item2;var b=edge.Value.Item3;var n=edge.Value.Item4;
                    var a2=a;var b2=b;
                    a2.P=Vector3.Lerp(a.P,Centers[g],.027f)-n*.0025f;
                    b2.P=Vector3.Lerp(b.P,Centers[g],.027f)-n*.0025f;
                    var edgeNormal=Vector3.Cross(a2.P-a.P,b2.P-a.P).normalized;
                    a.N=b.N=a2.N=b2.N=edgeNormal;
                    Put(a,g);Put(a2,g);Put(b2,g);Put(a,g);Put(b2,g);Put(b,g);
                }
                Original=vertices.ToArray();Normal=normals.ToArray();UV=uvs.ToArray();Owner=owned.ToArray();
                Index=indices.ToArray();
            }
        }

        struct Motion { internal Vector3 Position,Velocity,Axis; internal Quaternion Rotation; internal float Twirl,Life,Size; }
        readonly Motion[] pieces=new Motion[16];
        Template shape;Mesh mesh;MeshRenderer display;AudioSource audioSource;
        Vector3[] positions,shading; // only the two simultaneously visible bursts need writable buffers
        float age,floor;

        internal static MesaGlassBurst Make(int capacity)
        {
            var go=new GameObject("Mesa glass fragments",typeof(MeshFilter),typeof(MeshRenderer));
            go.SetActive(false);
            var b=go.AddComponent<MesaGlassBurst>();
            b.positions=new Vector3[capacity];b.shading=new Vector3[capacity];
            b.mesh=new Mesh{name="Mesa transient glass fragments"};b.mesh.MarkDynamic();
            go.GetComponent<MeshFilter>().sharedMesh=b.mesh;b.display=go.GetComponent<MeshRenderer>();
            b.display.shadowCastingMode=ShadowCastingMode.Off;
            b.display.rayTracingMode=UnityEngine.Experimental.Rendering.RayTracingMode.Off;
            b.audioSource=go.AddComponent<AudioSource>();b.audioSource.playOnAwake=false;
            b.audioSource.spatialBlend=1;b.audioSource.minDistance=2;b.audioSource.maxDistance=24;
            b.audioSource.dopplerLevel=0;
            return b;
        }
        internal static AudioClip MakeChime()
        {
            const int rate=24000;var s=new float[rate/3];
            var seed=new System.Random(34881);
            var notes=new[]{1753f,2947f,3719f,4357f,5039f};
            for(int i=0;i<s.Length;i++)
            {
                float t=(float)i/rate,v=0;
                for(int j=0;j<notes.Length;j++)
                {
                    float x=t-.012f*j;if(x<0)continue;
                    v+=.13f*Mathf.Min(1,x*960)*Mathf.Exp(-(14+j*3)*x)*Mathf.Sin(2*Mathf.PI*notes[j]*x);
                }
                s[i]=(v+(float)(seed.NextDouble()-.5)*.8f*Mathf.Exp(-72*t))*Mathf.Clamp01((s.Length-1-i)/120f);
            }
            var clip=AudioClip.Create("Mesa window chime",s.Length,1,rate,false);clip.SetData(s,0);return clip;
        }
        internal void Launch(Template template,Transform pane,MeshRenderer view,Vector3 point,Vector3 incoming,Vector3 carry,AudioClip sound)
        {
            shape=template;age=0;transform.SetPositionAndRotation(point,Quaternion.identity);
            gameObject.layer=view.gameObject.layer;display.sharedMaterial=view.sharedMaterial;
            display.receiveShadows=view.receiveShadows;display.lightProbeUsage=view.lightProbeUsage;
            display.reflectionProbeUsage=view.reflectionProbeUsage;
            floor=Street.Height(point)-point.y+.015f;
            incoming=incoming.sqrMagnitude>.0001f?incoming.normalized:Vector3.forward;
            for(int i=0;i<shape.Centers.Length;i++)
            {
                Vector3 p=pane.TransformPoint(shape.Centers[i])-point;
                float r=Mathf.Repeat(i*.618034f+.24f,1);
                var axis=new Vector3(Mathf.Sin(i*2.35f+.5f),Mathf.Cos(i*1.72f),Mathf.Sin(i*.73f+.6f)).normalized;
                pieces[i]=new Motion{Position=p,Velocity=carry+incoming*(.55f+1.25f*r)+p.normalized*(.31f+.71f*r)+Vector3.up*(.1f+.4f*r),
                    Rotation=pane.rotation,Axis=axis,Twirl=(r>.5f?1:-1)*(110+260*r),Life=.62f+.34f*r,Size=1};
            }
            mesh.Clear();UpdateGeometry(false);mesh.uv=shape.UV;mesh.SetTriangles(shape.Index,0,true);
            gameObject.SetActive(true);
            audioSource.Stop();if(sound)audioSource.PlayOneShot(sound,.55f);
        }
        void UpdateGeometry(bool bounds)
        {
            for(int i=0;i<shape.Original.Length;i++)
            {
                ref var p=ref pieces[shape.Owner[i]];
                positions[i]=p.Position+p.Rotation*(shape.Original[i]*p.Size);
                shading[i]=p.Rotation*shape.Normal[i];
            }
            int count=shape.Original.Length;
            mesh.SetVertices(positions,0,count,MeshUpdateFlags.DontRecalculateBounds);
            mesh.SetNormals(shading,0,count,MeshUpdateFlags.DontRecalculateBounds);
            if(bounds)mesh.RecalculateBounds();
        }
        void Update()
        {
            float dt=Time.deltaTime;if(dt<=0)return;age+=dt;
            if(age>=.97f){gameObject.SetActive(false);return;}
            for(int i=0;i<shape.Centers.Length;i++)
            {
                ref var p=ref pieces[i];
                p.Velocity.y-=8.5f*dt;p.Position+=p.Velocity*dt;
                if(p.Position.y<floor)
                {
                    p.Position.y=floor;
                    p.Velocity=new Vector3(p.Velocity.x*.5f,Mathf.Abs(p.Velocity.y)*.17f,p.Velocity.z*.5f);
                }
                p.Rotation=Quaternion.AngleAxis(p.Twirl*dt,p.Axis)*p.Rotation;
                p.Size=Mathf.Clamp01((p.Life-age)/.19f);
            }
            UpdateGeometry(true);
        }
        internal void Dispose(){if(mesh)Object.Destroy(mesh);if(gameObject)Object.Destroy(gameObject);}
    }
}
