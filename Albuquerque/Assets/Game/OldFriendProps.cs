using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ABQ
{
    // The case is reparented between the truck, bench and Walter's hand targets.
    // The cash bundle borrows its mesh and material from CashCarry.
    internal sealed class OldFriendProps : System.IDisposable
    {
        readonly Transform mail, cash, crate, payment, drop;
        readonly RvFixture caseModel;
        readonly List<Object> owned = new();
        internal Vector3 Bill => mail.position;
        internal Vector3 BillStand => new(8.738f, .13f, 3.93f);
        internal Vector3 Box => crate.position;

        internal OldFriendProps(Walk walk)
        {
            var template = walk.Keys.Model.GetComponentInChildren<Renderer>(true).sharedMaterial;
            var atlas = Resources.Load<Texture2D>("OldFriendPrint");
            Transform Prop(string name, Geometry geometry, float gloss)
            {
                var material = new Material(template) { name = name };
                material.SetColor("_BaseColor", Color.white);
                material.SetTexture("_BaseColorMap", atlas);
                material.SetFloat("_Metallic", 0);
                material.SetFloat("_Smoothness", gloss);
                var mesh = geometry.Finish(name);
                owned.Add(mesh);
                owned.Add(material);
                var prop = new GameObject(name);
                prop.AddComponent<MeshFilter>().sharedMesh = mesh;
                prop.AddComponent<MeshRenderer>().sharedMaterial = material;
                return prop.transform;
            }

            // White kitchen island, walnut inset top at 1.041 m (Recipes/kitchen.py).
            mail = Prop("Rio Grande patient statement", Papers(), .13f);
            mail.position = new Vector3(8.738f, 1.044f, 4.752f);
            cash = walk.Cash.CreateDisplayBundle(600);
            cash.SetParent(mail, false);
            cash.SetLocalPositionAndRotation(new Vector3(.022f, 0, -.076f), Quaternion.Euler(0, -8, 0));
            ShowCash(false);
            caseModel = new RvFixture("TransitCase", null);
            crate = caseModel.Root;
            payment = walk.Cash.CreateDisplayBundle(600);
            payment.SetParent(crate, false);
            payment.SetLocalPositionAndRotation(new Vector3(0, .1355f, -.052f), Quaternion.Euler(0, 5, 0));
            HideBox();
            drop = Prop("Receiving pallet", Pallet(), .2f);
            HideDrop();
        }

        internal void ShowCash(bool visible)
        {
            if(cash.gameObject.activeSelf!=visible)cash.gameObject.SetActive(visible);
        }

        void Attach(Transform parent, Vector3 centre, Quaternion orientation)
        {
            if (crate.parent != parent) crate.SetParent(parent, false);
            crate.SetLocalPositionAndRotation(centre, orientation);
            payment.gameObject.SetActive(false);
            crate.gameObject.SetActive(true);
        }

        // Both models have a moving suspension frame. The El Camino deck ribs
        // reach .674 m; the case should pitch and roll with the deck, not the tires.
        internal void OnTruck(Car elCamino) => Attach(elCamino.Root.Find("Suspension"),
            new Vector3(-.23f, .814f, -2.208f), Quaternion.Euler(0, 5, 0));

        internal void OnMesa(Car mesa) => Attach(mesa.Root.Find("Suspension"),
            new Vector3(0, .86f, -1.73f), Quaternion.identity);

        internal void OnBench(Transform coach) => Attach(coach,
            new Vector3(-.824f, 2.058f, -.552f), Quaternion.Euler(0, -90, 0));

        internal void Carry(Transform actor) => Attach(actor, new Vector3(0, 1.04f, .385f), Quaternion.identity);

        internal void PutDown(Vector3 point, Quaternion heading)
        {
            Attach(null, point + heading * (Vector3.up * .14f), heading);
            payment.gameObject.SetActive(true);
        }

        internal void HideBox()
        {
            payment.gameObject.SetActive(false);
            crate.gameObject.SetActive(false);
            crate.SetParent(null, false);
        }

        internal void ShowDrop(Vector3 feet)
        {
            drop.position = feet;
            drop.gameObject.SetActive(true);
        }
        internal void HideDrop() => drop.gameObject.SetActive(false);

        public void Dispose()
        {
            caseModel.Dispose();
            if (mail) Object.Destroy(mail.gameObject);
            if (drop) Object.Destroy(drop.gameObject);
            foreach (var item in owned) Object.Destroy(item);
            owned.Clear();
        }

        // Rectangles are pixel coordinates measured from the top left of OldFriendPrint.
        static Geometry Papers()
        {
            var g = new Geometry();
            g.Sheet(new Rect(612,12,400,518), new Vector3(-.058f,-.002f,.025f), .216f,.279f,-12);
            g.Sheet(new Rect(612,548,400,178), new Vector3(.071f,-.001f,-.042f), .241f,.106f,14);
            g.Sheet(new Rect(12,12,576,746), Vector3.zero, .216f,.279f,0);
            return g;
        }

        static readonly Rect Trim = new(420,800,60,60);

        static Geometry Pallet()
        {
            var g = new Geometry();
            int i = 0;
            Rect Wood() => new(10,782 + 34 * (i++ % 6),378,31);
            for (int s = -1; s <= 1; s++)
            {
                g.Block(Wood(),s*.35f,.012f,0, .126f,.024f,.66f);
                g.Block(Wood(),s*.35f,.065f,0, .074f,.082f,.66f);
            }
            for (int j = -2; j <= 2; j++)
                g.Block(Wood(),0,.118f,j*.134f,.86f,.024f,.124f);
            for (int j = 0; j < 5; j++)
                g.Block(Wood(),0,.191f + j*.123f,0,.739f,.122f,.536f);
            for (int s = -1; s <= 1; s += 2)
            {
                g.Block(Wood(),0,.763f,s*.14f,.788f,.034f,.277f);
                for (int t = -1; t <= 1; t += 2)
                {
                    g.Block(Wood(),s*.328f,.438f,t*.279f,.079f,.616f,.026f);
                    g.Block(Wood(),s*.381f,.438f,t*.229f,.024f,.616f,.078f);
                    foreach (float y in new[] {.17f,.71f})
                        g.Block(Trim,s*.328f,y,t*.292f,.009f,.009f,.003f);
                }
            }
            return g;
        }

        sealed class Geometry
        {
            readonly List<Vector3> vertices = new();
            readonly List<Vector2> uv = new();
            readonly List<int> triangles = new();

            void Vertex(Vector3 p, Rect print, float u, float v)
            {
                vertices.Add(p);
                uv.Add(new Vector2((print.x + print.width * u) / 1024,
                    1 - (print.y + print.height * (1 - v)) / 1024));
            }

            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Rect print)
            {
                int k = vertices.Count;
                Vertex(a,print,0,0); Vertex(b,print,0,1);
                Vertex(c,print,1,1); Vertex(d,print,1,0);
                triangles.AddRange(new[] {k,k+1,k+2,k,k+2,k+3});
            }

            internal void Sheet(Rect print, Vector3 centre, float width, float depth, float yaw)
            {
                // A gentle lift at the upper corners separates the loose leaves.
                var angle = Quaternion.Euler(0,yaw,0);
                Vector3 At(float x,float z,float lift = 0) =>
                    centre + angle * new Vector3(x*width, lift, z*depth);
                const float end = .41f;
                Quad(At(-.5f,-.5f),At(-.5f,end),At(.5f,end),At(.5f,-.5f),
                    new Rect(print.x,print.y+print.height*.09f,print.width,print.height*.91f));
                Quad(At(-.5f,end),At(-.5f,.5f,.0007f),At(.5f,.5f,.0003f),At(.5f,end),
                    new Rect(print.x,print.y,print.width,print.height*.09f));
            }

            // Extrude either a board or a clipped-corner profile. Shared atlas
            // and hard edges let all of the hardware live in the body's mesh.
            internal void Block(Rect finish, float x, float y, float z, float w, float h,
                float d, float bevel = 0, Rect? top = null)
            {
                float a = w*.5f, b = d*.5f, r = bevel;
                Vector3 P(float dx,float dz) => new(x+dx,y-h*.5f,z+dz);
                var ring = r > 0
                    ? new[] {P(-a+r,-b),P(-a,-b+r),P(-a,b-r),P(-a+r,b),
                             P(a-r,b),P(a,b-r),P(a,-b+r),P(a-r,-b)}
                    : new[] {P(-a,-b),P(-a,b),P(a,b),P(a,-b)};
                Vector3 rise = Vector3.up*h;
                int n = ring.Length, k = vertices.Count;
                foreach (var p in ring)
                {
                    float u = .5f+(p.x-x)/w, v = .5f+(p.z-z)/d;
                    Vertex(p, finish, u,v);
                    Vertex(p+rise, top ?? finish, u,v);
                }
                for (int i = 1; i < n-1; i++)
                {
                    int j = k+i*2;
                    triangles.AddRange(new[] {k,j+2,j, k+1,j+1,j+3});
                }
                for (int i = 0; i < n; i++)
                {
                    Vector3 p = ring[i], q = ring[(i+1)%n];
                    Quad(q,q+rise,p+rise,p,finish);
                }
            }

            internal Mesh Finish(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(vertices);
                mesh.SetUVs(0,uv);
                mesh.SetTriangles(triangles,0);
                mesh.RecalculateNormals();
                mesh.RecalculateTangents();
                mesh.UploadMeshData(true);
                return mesh;
            }
        }
    }
}
