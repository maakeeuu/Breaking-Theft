using System.Collections.Generic;
using UnityEngine;
using Object=UnityEngine.Object;

namespace ABQ
{
    // One installed front kit, attached to the existing cabinet. No extra
    // storefront or duplicate ground collider. Can geometry is reusable.
    internal sealed class VendingMachine : System.IDisposable
    {
        internal readonly Transform Root;
        internal readonly VendingCycle Cycle=new();
        readonly List<Material> mats=new();
        readonly List<Mesh> ownedMesh=new();
        readonly List<Texture2D> textures=new();
        readonly List<Transform> litter=new();
        readonly Material metal, dark, rubber, lacquer, label;
        readonly Mesh cube, bodyMesh, capMesh, ringMesh, tabMesh, holeMesh;
        readonly AudioSource sound;
        internal Transform Product {get; private set;}
        Transform productTab, productHole;
        internal Vector3 Button=>Root.TransformPoint(.37f,1.22f,-.059f);
        internal Vector3 Payment=>Root.TransformPoint(.37f,1.31f,-.055f);
        internal Vector3 Tray=>Root.TransformPoint(-.04f,.59f,-.125f);
        internal Quaternion TrayRotation=>Root.rotation*Quaternion.Euler(0,0,90);
        internal Vector3 Stance=>Root.TransformPoint(.05f,0,-.55f);
        internal int LitterCount=>litter.Count;
        internal Transform LastLitter=>litter.Count>0?litter[litter.Count-1]:null;
        internal bool CanReach(Vector3 feet)
        {
            var p=Root.InverseTransformPoint(feet);
            return Mathf.Abs(p.x)<.72f && p.z<-.30f && p.z>-1.12f && Mathf.Abs(p.y)<.31f;
        }
        internal VendingMachine(Transform station,float x):this(station,new Vector3(x,0,6.337f),0,1){}
        internal VendingMachine(Transform station,Vector3 position,float yaw,float width)
        {
            Root=Child(station,"Working drink vending machine",position);
            Root.localRotation=Quaternion.Euler(0,yaw,0);
            Root.localScale=new Vector3(width,1,1);
            var temp=GameObject.CreatePrimitive(PrimitiveType.Cube);
            temp.SetActive(false);cube=temp.GetComponent<MeshFilter>().sharedMesh; Object.Destroy(temp);
            metal=Mat("Vending satin aluminum",new Color(.72f,.75f,.76f),.73f,.48f);
            dark=Mat("Vending chocolate charcoal",new Color(.048f,.058f,.061f),.1f,.33f);
            rubber=Mat("Vending recess black",new Color(.013f,.017f,.018f),0,.22f);
            lacquer=Mat("Vending ivory paint",new Color(.79f,.76f,.64f),.12f,.35f);
            label=Mat("Mesa Cola original printed sleeve",Color.white,.18f,.39f,ColaPrint());
            // Front kit follows the original machine footprint and its existing
            // solid. Its recessed black back and actual lips conceal the chute.
            Box(Root,"lower fascia",new Vector3(0,.37f,-.014f),new Vector3(.99f,.37f,.018f),dark);
            Box(Root,"chute cavity back",new Vector3(-.04f,.61f,-.030f),new Vector3(.60f,.30f,.014f),rubber);
            Box(Root,"chute upper hood",new Vector3(-.04f,.78f,-.095f),new Vector3(.70f,.055f,.16f),dark);
            Box(Root,"chute shelf",new Vector3(-.04f,.546f,-.095f),new Vector3(.64f,.024f,.15f),metal);
            Box(Root,"chute left jamb",new Vector3(-.366f,.665f,-.089f),new Vector3(.055f,.26f,.148f),dark);
            Box(Root,"chute right jamb",new Vector3(.286f,.665f,-.089f),new Vector3(.055f,.26f,.148f),dark);
            Box(Root,"retaining lip",new Vector3(-.04f,.558f,-.171f),new Vector3(.64f,.04f,.019f),metal);
            Box(Root,"payment panel",new Vector3(.37f,1.23f,-.024f),new Vector3(.225f,.39f,.033f),dark);
            Box(Root,"cash slot bevel",new Vector3(.37f,1.31f,-.046f),new Vector3(.180f,.030f,.012f),metal);
            Box(Root,"cash slot",new Vector3(.37f,1.31f,-.054f),new Vector3(.159f,.008f,.007f),rubber);
            Box(Root,"product select",new Vector3(.37f,1.22f,-.051f),new Vector3(.119f,.062f,.024f),lacquer);
            var info=Mat("Vending payment decal",Color.white,0,.24f,PricePrint());
            var price=View(Root,"price strip",cube,info,new Vector3(.37f,1.118f,-.046f));
            price.localScale=new Vector3(.185f,.095f,.006f);price.localRotation=Quaternion.Euler(0,0,180);
            // The cabinet's original solid is untouched. Its new projecting
            // tray has real frame and lip colliders, never a slab across the hole.
            FrameSolid("Vending tray upper support",new Vector3(-.04f,.78f,-.095f),new Vector3(.70f,.055f,.16f));
            FrameSolid("Vending tray bottom support",new Vector3(-.04f,.546f,-.095f),new Vector3(.64f,.024f,.15f));
            FrameSolid("Vending tray left frame",new Vector3(-.366f,.665f,-.089f),new Vector3(.055f,.26f,.148f));
            FrameSolid("Vending tray right frame",new Vector3(.286f,.665f,-.089f),new Vector3(.055f,.26f,.148f));
            FrameSolid("Vending tray lip",new Vector3(-.04f,.558f,-.171f),new Vector3(.64f,.04f,.019f));
            bodyMesh=Lathe("Can printed side",new[]{new Vector2(.0325f,-.048f),new Vector2(.0325f,.048f)},40);
            capMesh=Lathe("Can shoulders and ends",new[]{
                new Vector2(.001f,-.059f),new Vector2(.026f,-.059f),new Vector2(.029f,-.057f),
                new Vector2(.031f,-.053f),new Vector2(.0325f,-.048f),
                new Vector2(.03245f,.048f),new Vector2(.0297f,.053f),new Vector2(.027f,.058f),
                new Vector2(.0265f,.0605f),new Vector2(.001f,.0605f)},40);
            ringMesh=Lathe("Can rolled upper seam",new[]{new Vector2(.0257f,.059f),new Vector2(.0298f,.059f),
                new Vector2(.0302f,.0612f),new Vector2(.0295f,.063f),new Vector2(.0264f,.063f),new Vector2(.0257f,.0612f),new Vector2(.0257f,.059f)},40);
            tabMesh=EllipseRing("Pull tab ring",.0105f,.0175f,.0060f,.0110f);
            holeMesh=Disc("Drink orifice",.0083f,.0115f);
            sound=Root.gameObject.AddComponent<AudioSource>();sound.playOnAwake=false;sound.spatialBlend=1;
            sound.minDistance=.5f;sound.maxDistance=8f;sound.rolloffMode=AudioRolloffMode.Logarithmic;
            sound.clip=Resources.Load<AudioClip>("SolMesa/Latch");
        }
        static Transform Child(Transform p,string name,Vector3 at)
        {
            var t=new GameObject(name).transform;t.SetParent(p,false);t.localPosition=at;return t;
        }
        Material Mat(string n,Color c,float m,float s,Texture2D tex=null)
        {
            var a=new Material(Shader.Find("HDRP/Lit")){name=n,enableInstancing=true};
            a.SetColor("_BaseColor",c);a.SetFloat("_Metallic",m);a.SetFloat("_Smoothness",s);
            if(tex)a.SetTexture("_BaseColorMap",tex);
            UnityEngine.Rendering.HighDefinition.HDMaterial.ValidateMaterial(a);mats.Add(a);return a;
        }
        Transform View(Transform parent,string n,Mesh m,Material mat,Vector3 at)
        {
            var t=Child(parent,n,at);t.gameObject.AddComponent<MeshFilter>().sharedMesh=m;
            t.gameObject.AddComponent<MeshRenderer>().sharedMaterial=mat;return t;
        }
        void Box(Transform p,string n,Vector3 at,Vector3 size,Material m)=>View(p,n,cube,m,at).localScale=size;
        void FrameSolid(string n,Vector3 at,Vector3 size)
        {
            var c=Child(Root,n,at).gameObject.AddComponent<BoxCollider>();c.size=size;
        }
        Mesh Lathe(string n,Vector2[] profile,int segments)
        {
            var vs=new List<Vector3>();var uv=new List<Vector2>();var ix=new List<int>();
            for(int j=0;j<profile.Length;j++)for(int i=0;i<=segments;i++){
                float a=i*Mathf.PI*2/segments;vs.Add(new Vector3(profile[j].x*Mathf.Sin(a),profile[j].y,profile[j].x*Mathf.Cos(a)));
                uv.Add(new Vector2(i/(float)segments,Mathf.InverseLerp(-.048f,.048f,profile[j].y)));
            }
            int stride=segments+1;
            for(int j=0;j<profile.Length-1;j++)for(int i=0;i<segments;i++){
                int k=j*stride+i;ix.Add(k);ix.Add(k+1);ix.Add(k+stride);
                ix.Add(k+1);ix.Add(k+stride+1);ix.Add(k+stride);
            }
            // Signed orientation above is outward at azimuth 0.
            return MeshOf(n,vs,uv,ix);
        }
        Mesh EllipseRing(string n,float x,float z,float ix,float iz)
        {
            var vs=new List<Vector3>();var uv=new List<Vector2>();var ts=new List<int>();
            for(int i=0;i<=24;i++){float a=i*Mathf.PI*2/24;float s=Mathf.Sin(a),c=Mathf.Cos(a);
                vs.Add(new Vector3(x*s,0,z*c));vs.Add(new Vector3(ix*s,0,iz*c));
                uv.Add(Vector2.zero);uv.Add(Vector2.one);}
            for(int i=0;i<24;i++){int k=2*i;ts.AddRange(new[]{k,k+2,k+1,k+1,k+2,k+3});}
            return MeshOf(n,vs,uv,ts);
        }
        Mesh Disc(string n,float x,float z)
        {
            var vs=new List<Vector3>{Vector3.zero};var uv=new List<Vector2>{new(.5f,.5f)};var ts=new List<int>();
            for(int i=0;i<=28;i++){float a=i*Mathf.PI*2/28;vs.Add(new Vector3(x*Mathf.Sin(a),0,z*Mathf.Cos(a)));uv.Add(Vector2.one);}
            for(int i=1;i<=28;i++)ts.AddRange(new[]{0,i,i+1});return MeshOf(n,vs,uv,ts);
        }
        Mesh MeshOf(string n,List<Vector3> v,List<Vector2> u,List<int> t)
        {
            var m=new Mesh{name=n};m.SetVertices(v);m.SetUVs(0,u);m.SetTriangles(t,0);m.RecalculateNormals();
            m.RecalculateTangents();m.RecalculateBounds();ownedMesh.Add(m);return m;
        }
        Texture2D Texture(string name,int w,int h,Color32[] pix)
        {
            var t=new Texture2D(w,h,TextureFormat.RGBA32,true){name=name,wrapMode=TextureWrapMode.Clamp};
            t.SetPixels32(pix);t.Apply(true,true);textures.Add(t);return t;
        }
        static void Rect(Color32[] a,int w,int h,int x,int y,int sx,int sy,Color32 c)
        {
            for(int j=Mathf.Max(0,y);j<Mathf.Min(h,y+sy);j++)
                for(int i=Mathf.Max(0,x);i<Mathf.Min(w,x+sx);i++)a[j*w+i]=c;
        }
        static readonly Dictionary<char,string[]> font=new(){
            {'M',new[]{"10001","11011","10101","10101","10001","10001","10001"}},
            {'E',new[]{"11111","10000","10000","11110","10000","10000","11111"}},
            {'S',new[]{"01111","10000","10000","01110","00001","00001","11110"}},
            {'A',new[]{"01110","10001","10001","11111","10001","10001","10001"}},
            {'C',new[]{"01111","10000","10000","10000","10000","10000","01111"}},
            {'O',new[]{"01110","10001","10001","10001","10001","10001","01110"}},
            {'L',new[]{"10000","10000","10000","10000","10000","10000","11111"}},
            {'D',new[]{"11110","10001","10001","10001","10001","10001","11110"}},
            {'R',new[]{"11110","10001","10001","11110","10100","10010","10001"}},
            {'I',new[]{"11111","00100","00100","00100","00100","00100","11111"}},
            {'N',new[]{"10001","11001","10101","10011","10001","10001","10001"}},
            {'K',new[]{"10001","10010","10100","11000","10100","10010","10001"}},
            {'1',new[]{"00100","01100","00100","00100","00100","00100","01110"}},
            {'$',new[]{"00100","01111","10100","01110","00101","11110","00100"}}
        };
        static void Text(Color32[] a,int w,int h,string t,int x,int y,int s,Color32 c)
        {
            foreach(char ch in t){
                if(font.TryGetValue(ch,out var rows))for(int r=0;r<7;r++)for(int b=0;b<5;b++)
                    if(rows[r][b]=='1')Rect(a,w,h,x+b*s,y+(6-r)*s,s,s,c);
                x+=s*6;
            }
        }
        Texture2D ColaPrint()
        {
            const int w=256,h=128;var a=new Color32[w*h];var red=new Color32(143,25,32,255);var cream=new Color32(247,223,171,255);var blue=new Color32(22,89,108,255);
            Rect(a,w,h,0,0,w,h,red);Rect(a,w,h,0,3,w,8,blue);Rect(a,w,h,0,13,w,3,cream);
            Rect(a,w,h,0,114,w,3,cream);Rect(a,w,h,0,118,w,7,blue);
            for(int x=0;x<w;x++){int y=18+(int)(8*Mathf.Sin(x*Mathf.PI/32));Rect(a,w,h,x,y,1,2,cream);}
            Text(a,w,h,"MESA",32,72,5,cream);Text(a,w,h,"COLA",36,36,5,cream);
            Text(a,w,h,"MESA",160,80,3,cream);Text(a,w,h,"COLA",160,56,3,cream);
            return Texture("Original Mesa Cola print",w,h,a);
        }
        Texture2D PricePrint()
        {
            const int w=128,h=64;var a=new Color32[w*h];var cream=new Color32(245,227,180,255);
            Rect(a,w,h,0,0,w,h,new Color32(37,53,49,255));Text(a,w,h,"COLD",14,35,3,cream);Text(a,w,h,"$1",44,5,3,cream);
            return Texture("One dollar price",w,h,a);
        }
        internal void CreateDelivery()
        {
            if(Product)return;
            var t=new GameObject("Mesa Cola sealed 355ml").transform;Product=t;
            View(t,"formed aluminum shell",capMesh,metal,Vector3.zero);
            // Outer shell radius differs by a fraction of a millimetre so the
            // printed sleeve never z-fights with the aluminum underneath.
            var side=View(t,"printed can",bodyMesh,label,Vector3.zero);side.localScale=new Vector3(1.004f,1,1.004f);
            View(t,"rolled seam",ringMesh,metal,Vector3.zero);
            productTab=View(t,"pull tab",tabMesh,metal,new Vector3(0,.0634f,.001f));
            productHole=View(t,"opened drink aperture",holeMesh,rubber,new Vector3(0,.0617f,.013f));
            productHole.gameObject.SetActive(false);
            t.SetPositionAndRotation(Root.TransformPoint(-.04f,.742f,-.062f),Root.rotation);
        }
        internal void Roll(float t)
        {
            if(!Product)return;t=Mathf.Clamp01(t);
            float down=Mathf.Clamp01(t/.56f),roll=Mathf.SmoothStep(0,1,Mathf.Clamp01((t-.35f)/.65f));
            var p=new Vector3(-.04f,.59f+(.742f-.59f)*(1-down*down),Mathf.Lerp(-.061f,-.125f,roll));
            p.y+=Mathf.Sin(Mathf.PI*Mathf.Clamp01((t-.56f)/.44f))*.022f;
            Product.SetPositionAndRotation(Root.TransformPoint(p),Quaternion.Slerp(Root.rotation,TrayRotation,Mathf.SmoothStep(0,1,down)));
        }
        internal void OpenProduct(float amount)
        {
            amount=Mathf.Clamp01(amount);
            if(productHole)productHole.gameObject.SetActive(amount>.72f);
            if(productTab)productTab.localRotation=Quaternion.Euler(-32*Mathf.Sin(amount*Mathf.PI*.65f),0,0);
        }
        internal void Play(float pitch=1)
        {if(sound&&sound.clip){sound.pitch=pitch;sound.PlayOneShot(sound.clip,.18f);}}
        internal void Drop(Vector3 velocity,bool empty)
        {
            if(!Product)return;var t=Product;Product=null;productTab=productHole=null;
            t.name=empty?"Discarded empty Mesa Cola":"Discarded Mesa Cola";t.gameObject.layer=2;
            var c=t.gameObject.AddComponent<CapsuleCollider>();c.radius=.033f;c.height=.125f;c.direction=1;c.excludeLayers=(1<<8)|(1<<30);
            var r=t.gameObject.AddComponent<Rigidbody>();r.mass=empty?.014f:.36f;r.linearDamping=.16f;r.angularDamping=.34f;
            r.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;r.linearVelocity=velocity;r.angularVelocity=new Vector3(4.5f,-2.8f,3.8f);
            litter.Add(t);if(litter.Count>8){if(litter[0])Object.Destroy(litter[0].gameObject);litter.RemoveAt(0);}
        }
        public void Dispose()
        {
            if(Product)Object.Destroy(Product.gameObject);foreach(var t in litter)if(t)Object.Destroy(t.gameObject);
            if(Root)Object.Destroy(Root.gameObject);foreach(var m in mats)if(m)Object.Destroy(m);
            foreach(var m in ownedMesh)if(m)Object.Destroy(m);foreach(var t in textures)if(t)Object.Destroy(t);
        }
    }
}