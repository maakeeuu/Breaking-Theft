using System.Collections.Generic;
using UnityEngine;
using Object=UnityEngine.Object;

namespace ABQ
{
    // Transient crash-only collider on the sprung body, never on a movement hull.
    // Seven hood rows follow SourceArt/Recipes/aztek.py cross/profile exactly.
    // The leading two rows sit inside the real lower/upper dash (aztek_cabin.py):
    // they provide a rounded cowl lip to guide the legs onto the hood's surface,
    // without an obstacle under the seated actor or across the windshield.
    internal sealed class MesaHood : System.IDisposable
    {
        internal const int Layer=29;
        static readonly Vector4[] Profile={
            new(.67f,.36f,.70f,.01f),new(.83f,.79f,.80f,.02f),
            new(1.038f,1.128f,.858f,.043f),new(1.30f,1.093f,.878f,.060f),
            new(1.59f,1.044f,.883f,.072f),new(1.88f,.979f,.859f,.067f),
            new(2.049f,.937f,.836f,.068f),new(2.144f,.896f,.81f,.083f),
            new(2.163f,.873f,.799f,.087f)};
        readonly Transform body;
        readonly GameObject proxy;
        readonly Mesh mesh;
        readonly MeshCollider authoredCollider;

        static Vector3 Row(Vector4 row,float u)
        {
            float crown=.32f*u*u+.68f*Mathf.Pow(u,6);
            return new Vector3(u*row.z,row.y-row.w*crown,
                row.x+.112f*Mathf.Max(0,row.x-1.038f)*(1-u*u));
        }

        internal MesaHood(Transform sprung)
        {
            body=sprung;
            proxy=new GameObject("Mesa ragdoll cowl and hood");proxy.layer=Layer;
            proxy.transform.SetParent(sprung,false);
            // A modest tessellation of the archived curved profile is enough for
            // the convex solver. Close the underside inside the engine bay.
            var verts=new List<Vector3>();var tris=new List<int>();
            const int columns=7;
            int rows=Profile.Length,top=rows*columns;
            for(int i=0;i<rows;i++)
                for(int j=0;j<columns;j++)verts.Add(Row(Profile[i],-1+2f*j/(columns-1)));
            for(int i=0;i<top;i++){var v=verts[i];v.y=.28f;verts.Add(v);}
            void Quad(int a,int b,int c,int d){tris.AddRange(new[]{a,b,c,a,c,d});}
            for(int i=0;i<rows-1;i++)for(int j=0;j<columns-1;j++)
            {
                int a=i*columns+j,b=a+columns;
                Quad(a,b,b+1,a+1);Quad(a+top,a+top+1,b+top+1,b+top);
            }
            for(int i=0;i<rows-1;i++)
            {
                int a=i*columns,b=a+columns;
                Quad(a,a+top,b+top,b);
                a+=columns-1;b+=columns-1;Quad(a,b,b+top,a+top);
            }
            for(int j=0;j<columns-1;j++)
            {
                Quad(j,j+1,j+1+top,j+top);
                int a=(rows-1)*columns+j;Quad(a,a+top,a+1+top,a+1);
            }
            mesh=new Mesh{name="Mesa crash-only cowl / hood hull"};
            mesh.SetVertices(verts);mesh.SetTriangles(tris,0);mesh.RecalculateBounds();
            var collider=proxy.AddComponent<MeshCollider>();
            collider.convex=true;collider.sharedMesh=mesh;
            collider.excludeLayers=~(1<<2);collider.layerOverridePriority=101;
            proxy.SetActive(false);
        }

        internal MesaHood(Transform sprung,Transform authoredHull)
        {
            body=sprung;
            var filter=authoredHull.GetComponentInChildren<MeshFilter>(true);
            if(!filter || !filter.sharedMesh || !filter.sharedMesh.isReadable)
                throw new System.InvalidOperationException("El Camino crash hood needs the authored closed readable hull.");
            proxy=new GameObject("El Camino ragdoll cowl and hood");proxy.layer=Layer;
            proxy.transform.SetParent(sprung,false);
            proxy.transform.SetPositionAndRotation(filter.transform.position,filter.transform.rotation);
            mesh=Object.Instantiate(filter.sharedMesh);mesh.name="El Camino crash-only authored hood hull";
            authoredCollider=proxy.AddComponent<MeshCollider>();
            authoredCollider.convex=true;authoredCollider.sharedMesh=mesh;
            authoredCollider.excludeLayers=~(1<<2);authoredCollider.layerOverridePriority=101;
            proxy.SetActive(false);
        }

        internal void Enable(bool on){if(proxy)proxy.SetActive(on);}

        // Visual QA samples the interior of the actual hood (not the cowl ramp).
        // Conservative side/front margin accommodates the real curved edges.
        internal float Depth(Vector3 point)
        {
            if(authoredCollider)
            {
                var p0=body.InverseTransformPoint(point);
                if(p0.z<.5f)return 0; // the rear cabin is not the hood
                var start=point+body.up*2f;
                return authoredCollider.Raycast(new Ray(start,-body.up),out var contact,3f)?
                    Mathf.Max(0,Vector3.Dot(contact.point-point,body.up)):0f;
            }
            var p=body.InverseTransformPoint(point);
            if(p.z<1.10f || p.z>2.14f)return 0;
            for(int i=2;i<Profile.Length-1;i++)
            {
                var a=Profile[i];var b=Profile[i+1];
                if(p.z>b.x)continue;
                float u=Mathf.InverseLerp(a.x,b.x,p.z);
                float width=Mathf.Lerp(a.z,b.z,u);
                if(Mathf.Abs(p.x)>width-.10f)return 0;
                float t=p.x/width,c=.32f*t*t+.68f*Mathf.Pow(t,6);
                float surface=Mathf.Lerp(a.y-a.w*c,b.y-b.w*c,u);
                return Mathf.Max(0,surface-p.y);
            }
            return 0;
        }
        public void Dispose(){if(proxy)Object.Destroy(proxy);if(mesh)Object.Destroy(mesh);}
    }
}
