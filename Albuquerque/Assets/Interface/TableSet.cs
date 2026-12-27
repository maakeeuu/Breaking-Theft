using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace ABQ
{
    // Dressing is built once. Cache one vertex-coloured mesh per finish so tiny details
    // such as stitches, frame rivets and the page lines don't each cost a draw.
    internal sealed class TableSet : System.IDisposable
    {
        sealed class Finish
        {
            readonly float gloss,metal,opacity;
            List<Vector3> pos = new(), norms = new();
            List<Color32> colors = new();
            List<int> indices = new();
            Mesh baked;
            public Finish(float gloss, float metal=0, float opacity=1)
            { this.gloss=gloss; this.metal=metal; this.opacity=opacity; }

            public void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color tint)
            {
                var n=Vector3.Cross((c-a)*1000,(d-b)*1000).normalized;
                int i=pos.Count;
                pos.Add(a);pos.Add(b);pos.Add(c);pos.Add(d);
                for(int j=0;j<4;j++){norms.Add(n);colors.Add(tint);}
                indices.Add(i);indices.Add(i+1);indices.Add(i+2);
                indices.Add(i);indices.Add(i+2);indices.Add(i+3);
            }

            public void Bake()
            {
                baked=new Mesh { name="Trailer worktop" };
                if(pos.Count>65534)baked.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
                baked.SetVertices(pos);baked.SetNormals(norms);baked.SetColors(colors);
                baked.SetTriangles(indices,0);
                baked.UploadMeshData(true);
                pos=norms=null;colors=null;indices=null;
            }
            public void Draw(BenchDraw b)=>b.Mesh(baked,Matrix4x4.identity,new Color(1,1,1,opacity),gloss,metal);
            public void Release()
            {
                if(Application.isPlaying)Object.Destroy(baked);
                else Object.DestroyImmediate(baked);
            }
        }

        readonly Finish dull=new(.17f), rag=new(.07f), lacquer=new(.44f), steel=new(.72f,.81f),
            brass=new(.61f,.72f), enamel=new(.63f,.18f), glass=new(.94f,0,.33f), smoked=new(.85f,0,.58f);
        readonly Finish[] parts;
        readonly System.Random random=new(116);
        static Color C(int rgb)=>new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
        static Color Shade(Color c,float factor)=>new Color(c.r*factor,c.g*factor,c.b*factor,1);
        static Vector3 P(float x,float y,float z)=>new(x,y,z);
        static Quaternion Y(float yaw)=>Quaternion.AngleAxis(yaw,Vector3.up);
        static readonly Color Iron=C(0x414445), Nickel=C(0xc8c9bc), Gold=C(0xc89b55), Coal=C(0x231f1a);
        float Pick(float min,float max)=>Lerp(min,max,(float)random.NextDouble());

        internal TableSet()
        {
            parts=new[]{dull,rag,lacquer,steel,brass,enamel,glass,smoked};
            Interior();
            ToolCase();
            Towel();
            Ledger();
            Spectacles();
            Tray();
            Bottles();
            Wear();
            foreach(var part in parts)part.Bake();
        }

        internal void Draw(BenchDraw b)
        {
            b.Surface(P(0,-.021f,0),P(2.45f,.042f,1.42f),C(0xa9825d));
            foreach(var part in parts)part.Draw(b);
        }

        public void Dispose()
        {
            foreach(var part in parts)part.Release();
        }

        // All dimensions in metres. Cross sections run around local Y, lower edge first.
        static void Profile(Finish mat,Color tint,Vector3 at,Quaternion rot,int sides,params (float y,float r)[] ring)
        {
            Vector3 V(int i,int j)
            {
                float a=i*2*PI/sides;
                return at+rot*P(Cos(a)*ring[j].r,ring[j].y,Sin(a)*ring[j].r);
            }
            for(int i=0;i<sides;i++)
                for(int j=1;j<ring.Length;j++)
                    mat.Quad(V(i,j-1),V(i,j),V(i+1,j),V(i+1,j-1),tint);
        }

        static void Rod(Finish mat, Color tint, Vector3 a, Vector3 b, float r, int sides=9)
        {
            Vector3 delta=b-a;
            float length=delta.magnitude;
            var rot=Quaternion.FromToRotation(Vector3.up,delta);
            Profile(mat,tint,a,rot,sides,(0,0),(0,r),(length,r),(length,0));
        }

        // Rounded rectangular extrusions, including rolled lips and chamfered hard cases.
        static void Edge(Finish mat,Color tint,Vector3 at,float yaw,float w,float d,float corner,
            params (float y,float inset)[] rings)
        {
            var rot=Y(yaw);
            Vector3 V(int i,int j)
            {
                int quadrant=(i/6)%4;
                float a=(quadrant+(i%6)*.2f)*PI*.5f;
                var (y,k)=rings[j];
                float r=Max(.0001f,corner-k);
                return at+rot*P((quadrant==1||quadrant==2?-1:1)*(w*.5f-corner)+Cos(a)*r,y,
                    (quadrant>=2?-1:1)*(d*.5f-corner)+Sin(a)*r);
            }
            for(int i=0;i<24;i++)
                for(int j=1;j<rings.Length;j++)
                    mat.Quad(V(i,j-1),V(i,j),V(i+1,j),V(i+1,j-1),tint);
        }

        static void Slab(Finish mat,Color tint,Vector3 at,Vector3 size,float yaw=0,float pitch=0)
        {
            var rot=Quaternion.Euler(pitch,yaw,0);
            var x=rot*Vector3.right*(.5f*size.x);
            var y=rot*Vector3.up*(.5f*size.y);
            var z=rot*Vector3.forward*(.5f*size.z);
            void Face(Vector3 c,Vector3 u,Vector3 v)
            { mat.Quad(at+c-u-v,at+c+u-v,at+c+u+v,at+c-u+v,tint); }
            Face(y,z,x);Face(-y,x,z);Face(x,y,z);Face(-x,z,y);Face(z,x,y);Face(-z,y,x);
        }

        void Interior()
        {
            // Coach wall, seam strip and sink edging.
            var wall=C(0xb5ab88);
            Slab(dull,wall,P(0,.01f,.787f),P(3,.19f,.032f));
            foreach(int sign in new[]{-1,1})
            {
                Slab(dull,wall,P(.967f*sign,.55f,.787f),P(1.02f,.9f,.032f));
                for(int j=0;j<6;j++)
                    Slab(dull,C(0x776853),P((.53f+.098f*j)*sign,.55f,.769f),P(.003f,.9f,.002f));
                Slab(lacquer,C(0x71442d),P(.47f*sign,.47f,.756f),P(.039f,.81f,.066f));
                Slab(steel,Iron,P(.443f*sign,.47f,.748f),P(.012f,.75f,.025f));
            }
            Slab(lacquer,C(0x305453),P(0,.043f,.766f),P(2.52f,.033f,.016f));
            Slab(steel,Nickel,P(0,.065f,.764f),P(2.52f,.003f,.02f));
            for(int k=0;k<16;k++)
                Rod(steel,Iron,P(-1.125f+k*.15f,.044f,.759f),P(-1.125f+k*.15f,.044f,.756f),.0038f);
            Slab(steel,Nickel,P(0,.002f,.7f),P(2.45f,.009f,.022f));
            Slab(steel,Iron,P(0,.006f,.709f),P(2.45f,.016f,.007f));
            Slab(lacquer,C(0x514433),P(0,.102f,.749f),P(.95f,.032f,.093f));
            Slab(steel,Nickel,P(0,.12f,.735f),P(.89f,.007f,.039f));
            // Sunlit dunes, viewed across the sill behind separate angled blind slats.
            Slab(dull,C(0xffedb5),P(0,.48f,1.14f),P(1.78f,1,.03f),0,17);
            for(int layer=0;layer<3;layer++)
            {
                float h=.24f-layer*.073f,z=1.016f-layer*.055f;
                float Height(float x)=>h+.028f*Sin(9*x+layer*2)+.016f*Sin(15*x+layer)+.006f*Sin(57*x+layer);
                for(int j=0;j<74;j++)
                {
                    float x=(j-37)*.02f;
                    dull.Quad(P(x,0,z),P(x,Height(x),z+.033f),P(x+.02f,Height(x+.02f),z+.033f),P(x+.02f,0,z),
                        C(layer==0?0xc0ad98:layer==1?0xcc9762:0xecba75));
                }
            }
            for(int j=0;j<10;j++)
                Slab(lacquer,C(0xe4d5ad),P(0,.156f+j*.059f,.728f),P(.86f,.0025f,.054f),0,-24);
            foreach(int sign in new[]{-1,1})
                Rod(dull,wall,P(sign*.365f,.14f,.701f),P(sign*.365f,.69f,.701f),.0014f);
        }

        void ToolCase()
        {
            var at=P(-.528f,.0005f,.517f);
            const float yaw=5;
            Vector3 A(float x,float y,float z)=>at+Y(yaw)*P(x,y,z);
            var paint=C(0x536960);
            Edge(enamel,paint,at,yaw,.332f,.17f,.015f,(0,.007f),(.006f,0),(.09f,0),(.093f,.004f));
            Edge(steel,Iron,at,yaw,.332f,.17f,.015f,(.091f,0),(.095f,0));
            Edge(enamel,Shade(paint,1.1f),at,yaw,.334f,.172f,.016f,(.094f,0),(.128f,0),(.135f,.006f),(.14f,.014f));
            Slab(enamel,Shade(paint,1.1f),A(0,.139f,0),P(.309f,.002f,.147f),yaw);
            foreach(int sign in new[]{-1,1})
            {
                float x=.104f*sign;
                Slab(steel,Iron,A(x,.085f,-.087f),P(.034f,.062f,.007f),yaw);
                Slab(brass,Gold,A(x,.084f,-.092f),P(.022f,.038f,.005f),yaw);
                Rod(steel,Nickel,A(x-.016f,.094f,-.097f),A(x+.016f,.094f,-.097f),.004f);
                foreach(float h in new[]{.06f,.109f})
                    Rod(steel,Nickel,A(x,h,-.09f),A(x,h,-.092f),.003f);
                Slab(steel,Nickel,A(sign*.063f,.145f,0),P(.025f,.01f,.036f),yaw);
                Rod(steel,Nickel,A(sign*.063f,.147f,0),A(sign*.051f,.174f,0),.005f);
                Rod(enamel,Shade(paint,.77f),A(sign*.137f,.012f,-.085f),A(sign*.137f,.079f,-.085f),.0025f);
            }
            Rod(lacquer,Coal,A(-.055f,.174f,0),A(.055f,.174f,0),.011f,16);
            Slab(dull,C(0xe9d9a9),A(0,.055f,-.0855f),P(.084f,.032f,.001f),yaw);
            for(int j=-2;j<3;j++)
                Slab(dull,C(0x4c4940),A(j*.012f,.055f,-.0862f),P(.004f,.017f,.0004f),yaw);
        }

        void Towel()
        {
            // Double folded woven cloth with a puckered hem, a pair of white stripes and a turned corner.
            var origin=P(-.78f,.006f,.039f);
            var rot=Y(-4);
            var cloth=C(0x356261);
            const int nx=35,nz=40;
            Vector3 V(float x,float z,int layer)
            {
                float fold=Sin(x*23+1.5f*z)*Cos(7*z+x);
                float y=.003f*fold+.0011f*Sin(74*x+6*z)+.001f*Cos(13*z-29*x);
                y+=.003f*Exp(-Pow((x-.82f)*28,2))+.021f*Pow(Max(0,x+z-1.42f)*1.71f,3);
                float skew=.004f*Sin(x*11+z*2);
                return origin+rot*P((x-.5f)*.284f+skew-.008f*layer,y+layer*.006f,(z-.5f)*.413f+skew+.004f*layer);
            }
            for(int layer=0;layer<2;layer++)
                for(int i=0;i<nx;i++)for(int j=0;j<nz;j++)
                {
                    float x=(float)i/nx,z=(float)j/nz,a=x+1f/nx,b=z+1f/nz;
                    var dye=Shade((i==nx-5 || i==nx-7 || j==5)?C(0xdacfb1):cloth,Pick(.936f,1.04f));
                    rag.Quad(V(x,z,layer),V(x,b,layer),V(a,b,layer),V(a,z,layer),dye);
                    void Hem(Vector3 p,Vector3 q)
                    {
                        var down=Vector3.down*.006f;
                        rag.Quad(p,q,q+down,p+down,Shade(dye,.7f));
                    }
                    if(i==nx-1)Hem(V(a,z,layer),V(a,b,layer));
                    if(i==0)Hem(V(x,b,layer),V(x,z,layer));
                    if(j==nz-1)Hem(V(a,b,layer),V(x,b,layer));
                    if(j==0)Hem(V(x,z,layer),V(a,z,layer));
                }
            for(int j=0;j<68;j++)
            {
                var off=Vector3.up*.00047f;
                var a=V(.974f,j/68f,1)+off;
                var b=V(.974f,(j+.62f)/68f,1)+off;
                rag.Quad(a,b,b+Vector3.right*.00088f,a+Vector3.right*.00088f,C(0x92ada1));
            }
        }

        static void Line(Finish mat,Color col,Vector3 a,Vector3 b,float width)
        {
            Vector3 r=Vector3.Cross(Vector3.up,b-a).normalized*width*.5f;
            mat.Quad(a-r,b-r,b+r,a+r,col);
        }

        void Ledger()
        {
            var at=P(.789f,.008f,.061f);
            const float yaw=-12;
            var ivory=C(0xeeddb1);
            var ink=C(0x394244);
            Vector3 A(float x,float z,float y=.001f)=>at+Y(yaw)*P(x,y,z);
            Slab(lacquer,C(0x714431),at-Vector3.up*.0052f,P(.259f,.005f,.301f),yaw);
            for(int j=0;j<6;j++)
                Slab(dull,Shade(ivory,.78f+.044f*j),at+Vector3.down*(5-j)*.00053f,P(.24f,.00051f,.29f),yaw+(5-j)*.83f);
            for(int i=0;i<21;i++)
            {
                float z=.102f-.0116f*i;
                Line(dull,C(0x769a9e),A(-.114f,z),A(.114f,z),.00056f);
                if(i==4 || i==9 || i>14)continue;
                // Uneven pencil strokes imply pages of notes, with no legible text.
                float x=-.089f;
                int words=i==0?2:random.Next(2,5);
                for(int w=0;w<words;w++)
                {
                    Vector3 last=A(x,z+.003f,.00125f);
                    int letters=random.Next(9,17);
                    for(int j=0;j<letters;j++)
                    {
                        x+=Pick(.001f,.0028f);
                        float dz=j%2==1?Pick(.001f,.003f):Pick(.0035f,.007f);
                        var next=A(x+dz*.37f,z+dz,.00125f);
                        Line(dull,ink,last,next,Pick(.00043f,.00084f));last=next;
                    }
                    x+=.006f;
                }
            }
            Line(dull,C(0xb76752),A(-.098f,-.143f,.00135f),A(-.098f,.14f,.00135f),.00086f);
            for(int j=0;j<22;j++)
            {
                float x=-.11f+j*.0104f;
                Rod(steel,Iron,A(x,.135f,.001f),A(x,.144f,.006f),.00076f,6);
                Rod(steel,Nickel,A(x,.144f,.006f),A(x,.15f,-.002f),.00076f,6);
            }
            var pencil=A(-.111f,-.103f,.0056f);
            var r=Quaternion.FromToRotation(Vector3.up,P(.29f,0,1).normalized);
            Profile(dull,Coal,pencil,r,10,(0,0),(.004f,.0012f));
            Profile(dull,C(0xe7be89),pencil,r,10,(.004f,.0012f),(.019f,.0042f));
            Profile(lacquer,C(0xe0a137),pencil,r,6,(.019f,.0042f),(.162f,.0042f));
            Profile(brass,Gold,pencil,r,12,(.162f,.0044f),(.163f,.0049f),(.164f,.0044f),(.17f,.0044f),(.171f,.0048f),(.172f,.0045f));
            Profile(rag,C(0xc87867),pencil,r,12,(.172f,.0043f),(.18f,.0043f),(.181f,.0036f),(.181f,0));
        }

        void Spectacles()
        {
            var at=P(-.187f,.031f,.391f);
            var rot=Quaternion.Euler(-14,12,0);
            Vector3 A(float x,float y,float z)=>at+rot*P(x,y,z);
            foreach(int s in new[]{-1,1})
            {
                Vector3 Lens(float angle,float size,float y)
                {
                    float u=Cos(angle),v=Sin(angle);
                    float U=Sign(u)*Pow(Abs(u),.69f),V=Sign(v)*Pow(Abs(v),.69f);
                    return A(s*(.037f+size*(.031f*U+.003f*V)),y-.012f*size*size-.002f*U,.022f*size*V);
                }
                for(int i=0;i<36;i++)
                {
                    float a=2*PI*i/36,b=2*PI*(i+1)/36;
                    Rod(lacquer,Coal,Lens(a,1,0),Lens(b,1,0),.0023f,7);
                    for(int j=0;j<5;j++)
                    {
                        float r=j*.2f;
                        smoked.Quad(Lens(a,r,0),Lens(b,r,0),Lens(b,r+.2f,0),Lens(a,r+.2f,0),C(0x879a87));
                    }
                }
                var hinge=A(s*.069f,-.014f,.014f);
                Rod(lacquer,Coal,Lens(.61f,1,0),hinge,.0034f);
                Rod(brass,Gold,hinge-Vector3.up*.002f,hinge+Vector3.up*.003f,.0016f);
                var elbow=P(at.x-s*.035f,.008f,at.z+.086f);
                Rod(lacquer,Coal,hinge,elbow,.002f);
                Rod(lacquer,Coal,elbow,P(at.x-s*.063f,.003f,at.z+.067f),.003f);
                Rod(lacquer,Coal,Lens(PI-.39f,1,0),A(0,-.006f,.013f),.003f);
            }
        }

        void Tray()
        {
            const float yaw=-7;
            var at=P(.504f,.0003f,.469f);
            var tin=C(0xa6a59c);
            Vector3 A(float x,float z,float y=.0047f)=>at+Y(yaw)*P(x,y,z);
            Edge(steel,tin,at,yaw,.325f,.212f,.026f,(0,.018f),(.004f,.012f),(.025f,.004f),
                (.027f,0),(.03f,0),(.031f,.004f),(.027f,.008f),(.008f,.014f),(.004f,.022f));
            // Close the tray's inset bottom with a fan to retain rounded corners.
            for(int i=0;i<24;i++)
            {
                Vector3 Lip(int k)
                {
                    var q=(k/6)%4;
                    float a=(q+(k%6)*.2f)*PI*.5f;
                    return A((q==1||q==2?-.1365f:.1365f)+Cos(a)*.004f,(q>=2?-.08f:.08f)+Sin(a)*.004f,.004f);
                }
                steel.Quad(A(0,0,.004f),Lip(i+1),Lip(i),A(0,0,.004f),tin);
            }
            for(int k=0;k<95;k++)
            {
                float x=Pick(-.123f,.114f),z=Pick(-.071f,.063f);
                Line(steel,Shade(tin,Pick(.57f,1.3f)),A(x,z),A(x+Pick(.002f,.021f),z+Pick(-.011f,.013f)),Pick(.0002f,.0006f));
            }
            for(int k=0;k<3;k++)
            {
                float z=-.052f+k*.055f;
                float size=1-.12f*k;
                var r=Y(yaw+Pick(-3,4));
                var anchor=A(-.099f+.013f*k,z,.013f);
                Vector3 B(float x,float y,float depth)=>anchor+r*P(x,y,depth)*size;
                Vector3 Bowl(float a,float t)=>B(.031f*Cos(a)*t,.008f*(t*t-1),.019f*Sin(a)*t);
                for(int i=0;i<24;i++)
                {
                    float a=2*PI*i/24,b=2*PI*(i+1)/24;
                    for(int j=0;j<5;j++)
                    {
                        float u=j*.2f;
                        steel.Quad(Bowl(a,u),Bowl(b,u),Bowl(b,u+.2f),Bowl(a,u+.2f),Nickel);
                    }
                    Rod(steel,Nickel,Bowl(a,1),Bowl(b,1),.00058f,5);
                }
                var neck=B(.054f,.006f,0);
                Rod(steel,Nickel,B(.029f,0,0),neck,.0024f);
                Rod(steel,Nickel,neck,B(.185f,-.004f,0),.0029f,12);
                Rod(steel,Nickel,B(.18f,-.004f,0),B(.214f,-.002f,0),.0043f,12);
            }
        }

        void Bottles()
        {
            void Apothecary(float x,float z,float h,float w,float yaw)
            {
                var origin=P(x,0,z);
                var rotation=Y(yaw);
                var brown=C(0x632807);
                Profile(lacquer,brown,origin,rotation,30,(0,w*.85f),(.003f,w*.96f),(.007f,w),
                    (.67f*h,w),(.72f*h,.94f*w),(.77f*h,.79f*w),(.82f*h,.41f*w),(.86f*h,.37f*w),
                    (.92f*h,.37f*w),(.922f*h,.43f*w),(.96f*h,.43f*w),(.98f*h,.38f*w),(.98f*h,0));
                Profile(dull,C(0x292522),origin,rotation,28,(.9f*h,.44f*w),(.91f*h,.47f*w),
                    (h,.47f*w),(h+.002f,.455f*w),(h+.002f,0));
                for(int i=0;i<18;i++)
                {
                    float a=PI*i/9;
                    var basePos=origin+.471f*w*P(Cos(a),0,Sin(a));
                    Rod(lacquer,Coal,basePos+Vector3.up*(.91f*h),basePos+Vector3.up*h,.00062f,4);
                }
                // A faded unprinted cream band and a stripe of masking tape.
                Profile(dull,C(0xe4d2a7),origin,rotation,30,(.18f*h,w+.0005f),(.59f*h,w+.0005f));
                Profile(dull,C(0xa25435),origin,rotation,30,(.23f*h,w+.0008f),(.255f*h,w+.0008f));
                for(int i=0;i<3;i++)
                {
                    float a=.09f*i;
                    var pos=origin+rotation*P(Sin(a)*w,0,-Cos(a)*w)*1.034f;
                    Rod(dull,Coal,pos+Vector3.up*(.33f*h),pos+Vector3.up*(.46f*h),.00087f,5);
                }
            }
            Apothecary(.135f,.528f,.171f,.043f,12);
            Apothecary(.224f,.47f,.124f,.033f,-28);
            Apothecary(-.691f,.251f,.133f,.036f,17);
            foreach(var pos in new[]{P(.047f,0,.393f),P(-.073f,0,.55f),P(.76f,0,.336f)})
            {
                var blue=C(0xa9d2c8);
                Profile(glass,blue,pos,Quaternion.identity,40,(0,0),(0,.036f),(.003f,.04f),(.104f,.04f),
                    (.106f,.0415f),(.108f,.0415f),(.11f,.039f),(.106f,.038f),(.006f,.038f),(.005f,0));
                // A weighted bottom and faint inner fill stop the spare glass from reading as a flat decal.
                Profile(glass,new Color(.66f,.84f,.79f,.24f),pos+P(0,.004f,0),Quaternion.identity,40,
                    (.004f,.034f),(.008f,.038f),(.011f,.038f),(.013f,0));
                Profile(glass,new Color(.55f,.76f,.70f,.16f),pos+P(0,.012f,0),Quaternion.identity,40,
                    (.012f,.032f),(.042f,.032f),(.044f,0));
                Profile(enamel,C(0x9caea6),pos,Quaternion.identity,40,(.107f,.042f),(.108f,.042f),(.109f,.039f));
                for(int i=0;i<8;i++)
                {
                    float h=i*.01f+.02f;
                    Rod(dull,C(0xd0d8cf),pos+P(-.004f,h,-.0382f),pos+P(i%2==0?.007f:.002f,h,-.0382f),.00042f,4);
                }
            }
            foreach(var p in new[]{P(-.309f,0,.348f),P(.142f,0,.376f),P(.186f,0,.357f)})
            {
                Profile(dull,C(0xaf7747),p,Quaternion.identity,19,(0,.012f),(.02f,.014f),(.023f,.013f),(.023f,0));
                for(int i=0;i<19;i++)
                {
                    var v=p+P(Pick(-.008f,.008f),.0232f,Pick(-.008f,.008f));
                    Line(dull,C(0x78492d),v,v+Vector3.right*.0015f,.00083f);
                }
            }
        }

        void Wear()
        {
            // Water rings and scuff marks sit beyond the active workspace.
            foreach(var v in new[]{P(.275f,.00052f,.37f),P(-.085f,.00052f,.343f),P(-.805f,.00052f,.355f)})
                for(int i=0;i<62;i++)
                {
                    if(Pick(0,1)<.25f)continue;
                    float a=.1f*i;
                    var u=v+.04f*P(Cos(a),0,Sin(a));
                    Line(dull,C(0x8b664a),u,v+.04f*P(Cos(a+.101f),0,Sin(a+.101f)),Pick(.0006f,.0016f));
                }
            for(int i=0;i<105;i++)
            {
                var c=P(Pick(-.8f,.8f),.00039f,Pick(.309f,.682f));
                Line(dull,C(i%2==0?0xc6a37a:0x805939),c,c+P(Pick(.008f,.03f),0,Pick(-.01f,.021f)),Pick(.00023f,.00069f));
            }
        }
    }
}
