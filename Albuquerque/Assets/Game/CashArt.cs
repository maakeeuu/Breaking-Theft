using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ABQ
{
    // One draw per stack. The paper edges and the band share the note atlas.
    internal sealed class CashArt : System.IDisposable
    {
        readonly Material paper;
        readonly Texture2D print;
        readonly Mesh loose, bound;
        internal Texture2D WalletIcon { get; }

        internal CashArt(Transform template)
        {
            print = NewTexture("Sandia notes", 256, 192);
            WalletIcon = NewTexture("Stitched billfold", 384, 256);
            // Fill the textures' own mip-zero storage before uploading either one.
            var atlas = print.GetPixelData<Color32>(0);
            Print(atlas);
            Wallet(atlas, WalletIcon.GetPixelData<Color32>(0));
            print.Apply(true, true);
            WalletIcon.Apply(true, true);
            paper = new Material(template.GetComponentInChildren<Renderer>(true).sharedMaterial)
                { name = "Linen paper" };
            paper.SetColor("_BaseColor", Color.white);
            paper.SetTexture("_BaseColorMap", print);
            paper.SetFloat("_Metallic", 0);
            paper.SetFloat("_Smoothness", .23f);
            loose = Stack(false);
            bound = Stack(true);
        }

        internal Transform Create(int dollars)
        {
            var bundle = new GameObject("Cash $" + dollars);
            bundle.AddComponent<MeshFilter>().sharedMesh = dollars >= 100 ? bound : loose;
            bundle.AddComponent<MeshRenderer>().sharedMaterial = paper;
            return bundle.transform;
        }

        static Mesh Stack(bool band)
        {
            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var triangles = new List<int>();
            void Quad(Vector3 o, Vector3 u, Vector3 v, int lo, int hi)
            {
                int k = vertices.Count;
                vertices.Add(o); vertices.Add(o+u); vertices.Add(o+u+v); vertices.Add(o+v);
                float y = (lo+.5f)/192, top = (hi+.5f)/192;
                uv.Add(new Vector2(.002f,y)); uv.Add(new Vector2(.998f,y));
                uv.Add(new Vector2(.998f,top)); uv.Add(new Vector2(.002f,top));
                triangles.AddRange(new[]{k,k+2,k+1, k,k+3,k+2});
            }

            var x = Vector3.right*.156f;
            var z = Vector3.forward*(band ? .0656f : .066f);
            var y = Vector3.up*(band ? .012f : .003f);
            var o = -(x+z)*.5f + Vector3.up*(band ? .0002f : 0);
            Quad(o+y,x,z,0,107);
            Quad(o+z,x,-z,0,107);
            Quad(o,x,y,116,143);
            Quad(o+x+z,-x,y,116,143);
            Quad(o+z,-z,y,116,143);
            Quad(o+x,z,y,116,143);
            if (band)
            {
                var u = Vector3.right*.022f;
                z = Vector3.forward*.066f;
                y += Vector3.up*.0004f;
                o = -(u+z)*.5f;
                Quad(o+y,u,z,154,187);
                Quad(o+z,u,-z,154,187);
                Quad(o,u,y,154,187);
                Quad(o+u+z,-u,y,154,187);
            }
            var mesh = new Mesh { name = band ? "Cash bundle" : "Folded notes" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0,uv);
            mesh.SetTriangles(triangles,0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.UploadMeshData(true);
            return mesh;
        }

        static Texture2D NewTexture(string name, int width, int height) =>
            new Texture2D(width,height,TextureFormat.RGBA32,true)
                { name=name, wrapMode=TextureWrapMode.Clamp, filterMode=FilterMode.Trilinear };

        static Color Tone(Color c, float light) => new(c.r*light,c.g*light,c.b*light,c.a);

        // A fictional mountain seal, sun rays, and stepped ornamental borders.
        static void Print(NativeArray<Color32> pixels)
        {
            var rng = new System.Random(1704);
            Color ivory = new Color32(224,226,194,255), ink = new Color32(29,77,64,255);
            for (int j=0;j<192;j++)
            for (int i=0;i<256;i++)
            {
                float x=Mathf.Abs(i-127.5f), y=j-53.5f;
                Color c=ivory;
                if (j<112)
                {
                    float d=Mathf.Min(127.5f-x,53.5f-Mathf.Abs(y));
                    float r=Mathf.Sqrt(x*x*1.5f+y*y);
                    float wave=Mathf.Sin(.23f*x)+Mathf.Cos(.56f*y);
                    if (d>=5 && d<11) c=Color.Lerp(ink,ivory,wave*.32f);
                    if (d>=13) c=Color.Lerp(ivory,ink,.18f+wave*.13f);
                    if (r<39)
                    {
                        float ray=Mathf.Sin(22*Mathf.Atan2(x,y));
                        c=r>34 ? ink : Color.Lerp(ivory,ink,.32f+ray*.22f);
                        if (r<32 && y<12-x*.92f+5*Mathf.Sin(x*.42f))
                            c=Color.Lerp(ink,ivory,.18f+.13f*Mathf.Cos(y*2));
                        if (r>36 && r<37) c=ivory;
                    }
                    float dx=x-101, dy=Mathf.Abs(y)-25;
                    if (dx*dx+dy*dy<152) c=dx*dx+dy*dy>92 || Mathf.Abs(dx)<2 ? ink : ivory;
                    if (x>47 && x<86 && Mathf.Abs(y)<15 && j%4==0) c=ink;
                }
                else if (j<149) c=Tone(ivory,.76f+.17f*Mathf.Cos(j*2.7f+i*.006f));
                else if (x>88 && x<112) c=new Color32(190,123,40,255);
                pixels[j*256+i]=Tone(c,.96f+.08f*(float)rng.NextDouble());
            }
        }

        static void Wallet(NativeArray<Color32> atlas, NativeArray<Color32> pixels)
        {
            var rng=new System.Random(1705);
            for (int j=0;j<256;j++)
            for (int i=0;i<384;i++)
            {
                float x=(i-192)*.4f, y=(j-128)*.4f+x*.036f;
                float grain=.92f+.16f*(float)rng.NextDouble()+.045f*Mathf.Sin(x*3+y*5);
                Color c=Color.clear;
                void Leather(float u, float v, float w, float h, float radius, float gain, bool sew)
                {
                    float a=Mathf.Abs(u)-w+radius, b=Mathf.Abs(v)-h+radius;
                    float p=Mathf.Max(0,a), q=Mathf.Max(0,b);
                    float d=radius-Mathf.Sqrt(p*p+q*q)-Mathf.Min(0,Mathf.Max(a,b));
                    if (d<0)
                    {
                        if (d> -3 && v<0 && c.a>0) c=Tone(c,.56f-d*.14f);
                        return;
                    }
                    float light=gain*grain*(1+.29f*v/h-.12f*u/w+.09f*Mathf.Cos(u*.13f));
                    if (d<1.6f) light*=d<.65f?.32f:v>0?1.63f:.57f;
                    c=Tone(new Color32(125,69,39,255),light);
                    if (sew && Mathf.Abs(d-4)<.73f)
                    {
                        c=Tone(c,.52f);
                        if (Mathf.Repeat(a>b?v:u,4.4f)<2.7f && d>3.55f)
                            c=new Color32(223,173,104,255);
                    }
                }
                Leather(x+1,y+9,60,30,7,.54f,false);
                void Bill(float u,float v,float slope,float gain)
                {
                    float a=u+v*slope,b=v-u*slope;
                    if (Mathf.Abs(a)>50 || Mathf.Abs(b)>21) return;
                    int col=(int)((a+50)*2.55f), row=(int)((b+21)*2.54f);
                    c=Tone(atlas[row*256+col],gain);
                    if (Mathf.Abs(a)>49.3f || b< -20) c=Tone(c,.55f);
                }
                Bill(x+4,y-15,-.17f,.82f);
                Bill(x-2,y-14,.23f,.94f);
                Bill(x+2,y-11,.086f,1.08f);
                Leather(x+1,y+16,60,27,6,1,true);
                Leather(x-44,y+15,20,12,7,1.04f,true);
                float dx=x-37,dy=y+15;
                float r=Mathf.Sqrt(dx*dx+dy*dy);
                if (r<6.4f)
                {
                    float light=r>5.6f?.33f:r>4.5f?1.2f-dy*.09f:1+dy*.11f-dx*.06f;
                    c=Tone(new Color32(207,151,68,255),light);
                }
                pixels[j*384+i]=c;
            }
        }

        public void Dispose()
        {
            Object.Destroy(print);
            Object.Destroy(WalletIcon);
            Object.Destroy(paper);
            Object.Destroy(loose);
            Object.Destroy(bound);
        }
    }
}
