using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ABQ
{
    // One authored rectangular or convex radial glass piece. This component
    // belongs to its exact shot proxy, never an entire window or frame.
    [DisallowMultipleComponent]
    public sealed class JesseHousePane : MonoBehaviour
    {
        [SerializeField] Collider query;
        [SerializeField] MeshRenderer glass;
        [SerializeField] Collider movement;
        [SerializeField] MeshRenderer[] lettering = Array.Empty<MeshRenderer>();
        [SerializeField] Vector3 centreLocal, normalLocal;
        [SerializeField] Vector3[] outline = Array.Empty<Vector3>();
        public Collider Query => query;
        public MeshRenderer Glass => glass;
        public Collider Movement => movement;
        public IReadOnlyList<MeshRenderer> Lettering => lettering;
        public bool IsBroken { get; private set; }
        public Vector3 AimPoint => query.transform.TransformPoint(centreLocal);
        public Vector3 Normal => query.transform.TransformDirection(normalLocal).normalized;

        // Invoked at bake time. Geometry is already an authored convex prism;
        // preserve its plane, footprint and exact aim point without reading its
        // asset at runtime. Both physical and hit proxy must be independent.
        public void Configure(Collider query, MeshRenderer glass, Collider movement, MeshRenderer[] lettering,
                              Vector3 centreLocal, Vector3 normalLocal)
        {
            if (!query || query.gameObject != gameObject || gameObject.layer != Revolver.TargetLayer ||
                query.isTrigger || !glass || !movement || movement == query || movement.isTrigger ||
                movement.gameObject.layer == Revolver.TargetLayer || query.transform.parent != movement.transform ||
                query.transform.localPosition.sqrMagnitude > 1e-8f ||
                Quaternion.Angle(query.transform.localRotation, Quaternion.identity) > .01f ||
                (query.transform.lossyScale-Vector3.one).sqrMagnitude > 1e-6f ||
                (query.transform.localScale-Vector3.one).sqrMagnitude > 1e-6f ||
                !(normalLocal.sqrMagnitude > .5f) || float.IsInfinity(normalLocal.sqrMagnitude))
                throw new ArgumentException("Expected one Jesse house pane with identical aligned physical and shot shapes.");
            Vector3[] vertices;
            if (query is BoxCollider b && movement is BoxCollider m)
            {
                if ((b.center-m.center).sqrMagnitude > 1e-8f || (b.size-m.size).sqrMagnitude > 1e-8f)
                    throw new ArgumentException("Mismatched pane boxes: " + name);
                vertices = new Vector3[8];
                for (int i = 0; i < vertices.Length; ++i)
                    vertices[i] = b.center + Vector3.Scale(b.size*.5f,
                        new Vector3((i&1)==0?-1:1, (i&2)==0?-1:1, (i&4)==0?-1:1));
            }
            else if (query is MeshCollider q && movement is MeshCollider p)
            {
                if (!q.convex || !p.convex || !q.sharedMesh || p.sharedMesh != q.sharedMesh || !q.sharedMesh.isReadable)
                    throw new ArgumentException("A radial pane needs the same readable convex prism on both colliders: " + name);
                vertices = q.sharedMesh.vertices;
            }
            else throw new ArgumentException("Unsupported pane collider pair: " + name);
            normalLocal = normalLocal.normalized;
            var polygon = Outline(vertices,centreLocal,normalLocal);
            if (lettering != null)
                foreach (var ink in lettering)
                    if (!ink || ink == glass) throw new ArgumentException("A pane's optional lettering must be its own renderer: " + name);
            this.query=query; this.glass=glass; this.movement=movement;
            this.lettering=lettering ?? Array.Empty<MeshRenderer>();
            this.centreLocal=centreLocal; this.normalLocal=normalLocal; outline=polygon;
        }

        static float Cross(Vector2 a,Vector2 b) => a.x*b.y-a.y*b.x;

        static void Frame(Vector3 n,out Vector3 u,out Vector3 v)
        {
            u=Vector3.Cross(Mathf.Abs(n.y)<.9f?Vector3.up:Vector3.forward,n).normalized;
            v=Vector3.Cross(n,u);
        }

        // Orthogonal projection of the two thin broad faces onto the pane
        // centre plane. A monotone convex hull removes seam duplicates and
        // collinear edge samples, retaining the actual arc-sector boundary.
        // No surrounding rectangle is generated for a radial/triangular pane.
        internal static Vector3[] Outline(Vector3[] vertices,Vector3 centre,Vector3 n)
        {
            Frame(n,out var u,out var v);
            var points=new List<Vector2>(vertices.Length);
            float lo=float.PositiveInfinity, hi=float.NegativeInfinity;
            foreach (var vertex in vertices)
            {
                Vector3 p=vertex-centre;
                float z=Vector3.Dot(p,n);
                lo=Mathf.Min(lo,z); hi=Mathf.Max(hi,z);
                points.Add(new Vector2(Vector3.Dot(p,u),Vector3.Dot(p,v)));
            }
            if (!(lo<-.00001f && hi>.00001f && hi-lo<=.20f))
                throw new ArgumentException("Invalid thin pane or centre plane.");
            // The authored prism has precisely two planar caps. This also
            // rejects a mismatched normal rather than creating outsize shards.
            foreach (var vertex in vertices)
            {
                float z=Vector3.Dot(vertex-centre,n);
                if (Mathf.Min(Mathf.Abs(z-lo),Mathf.Abs(z-hi))>.001f)
                    throw new ArgumentException("The convex pane does not match its broad-side plane.");
            }
            points.Sort((a,b)=>{int x=a.x.CompareTo(b.x); return x!=0?x:a.y.CompareTo(b.y);});
            var unique=new List<Vector2>();
            foreach (var point in points)
            {
                bool duplicate=false;
                foreach (var old in unique)
                    if ((point-old).sqrMagnitude<1e-10f){duplicate=true;break;}
                if (!duplicate) unique.Add(point);
            }
            if (unique.Count<3) throw new ArgumentException("Degenerate pane outline.");
            var hull=new List<Vector2>();
            void Push(Vector2 p,int min)
            {
                while(hull.Count>=min && Cross(hull[hull.Count-1]-hull[hull.Count-2],p-hull[hull.Count-1])<=1e-9f)
                    hull.RemoveAt(hull.Count-1);
                hull.Add(p);
            }
            foreach (var point in unique) Push(point,2);
            int lower=hull.Count+1;
            for (int i=unique.Count-2;i>=0;--i) Push(unique[i],lower);
            hull.RemoveAt(hull.Count-1);
            if (hull.Count<3) throw new ArgumentException("Degenerate pane caps.");
            var result=new Vector3[hull.Count];
            for (int i=0;i<hull.Count;++i)
            {
                var a=hull[i]; var b=hull[(i+1)%hull.Count];
                if (!(Cross(b-a,-a)>1e-8f)) throw new ArgumentException("Aim point outside the convex pane.");
                result[i]=centre+u*a.x+v*a.y;
            }
            return result;
        }

        internal bool Shatter(Collider struck)
        {
            if (IsBroken || struck != query || !query || !query.enabled || !glass || !movement ||
                outline == null || outline.Length<3) return false;
            IsBroken=true;
            query.enabled = false;
            movement.enabled = false;
            glass.enabled = false;
            foreach (var ink in lettering) if (ink) ink.enabled=false;
            return true;
        }

        internal MesaGlassBurst.Template ShardShape()
        {
            // Centre fan tessellates just the baked convex outline, with the
            // game's existing bounded debris/lifetime/lighting treatment.
            var positions=new List<Vector3>(outline.Length+1){centreLocal};
            positions.AddRange(outline);
            int[] tris=new int[outline.Length*3], owner=new int[outline.Length];
            Vector3[] normals=new Vector3[positions.Count];
            Vector2[] uv=new Vector2[positions.Count];
            Frame(normalLocal,out var u,out var v);
            for (int i=0;i<positions.Count;++i)
            {
                normals[i]=normalLocal;
                var p=positions[i]-centreLocal;
                uv[i]=new Vector2(Vector3.Dot(p,u),Vector3.Dot(p,v));
            }
            for (int i=0;i<outline.Length;++i)
            {
                tris[i*3]=0; tris[i*3+1]=i+1; tris[i*3+2]=(i+1)%outline.Length+1;
            }
            return new MesaGlassBurst.Template(positions,tris,owner,0,normals,uv);
        }
    }

    // Only Jesse-tagged query colliders enter this branch; other locations
    // keep their prior dispatch order and their own existing debris pools.
    internal sealed class JesseHouseGlass : IDisposable
    {
        readonly MesaGlassBurst[] bursts=new MesaGlassBurst[2];
        AudioClip chime;
        internal int Broken { get; private set; }

        internal bool TryBreak(RaycastHit hit,Vector3 incoming)
        {
            var c=hit.collider;
            if (!c || !c.TryGetComponent<JesseHousePane>(out var pane) || !pane.Shatter(c)) return false;
            int slot=Broken++%bursts.Length;
            if (!bursts[slot]){bursts[slot]=MesaGlassBurst.Make();bursts[slot].name="Jesse house glass fragments";}
            if (!chime) chime=MesaGlassBurst.MakeChime();
            bursts[slot].Launch(pane.ShardShape(),pane.Query.transform,pane.Glass,hit.point,incoming,Vector3.zero,chime);
            return true;
        }

        public void Dispose()
        {
            foreach (var b in bursts) if (b) b.Dispose();
            if (chime) Object.Destroy(chime);
        }
    }
}
