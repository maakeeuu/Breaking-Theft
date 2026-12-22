using UnityEngine;
using static UnityEngine.Mathf;

namespace ABQ
{
    internal static class HealthIcons
    {
        internal static Texture2D Create(bool pills)
        {
            const int w=384, h=256;
            var pixels=new Color32[w*h];
            var rng=new System.Random(58);
            for(int j=0;j<h;j++)
                for(int i=0;i<w;i++)
                {
                    float x=i-191.5f,y=j-127.5f;
                    pixels[j*w+i]=pills?Bottle(x,y):Pouch(x,y,(float)rng.NextDouble());
                }
            var icon=new Texture2D(w,h,TextureFormat.RGBA32,true)
            {
                name=pills?"Analgesic vial":"Field dressing kit",
                filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Clamp
            };
            icon.SetPixels32(pixels);
            icon.Apply(true,true);
            return icon;
        }

        static Color Ink(int rgb,float k=1) =>
            new Color(((rgb>>16)&255)*k/255,((rgb>>8)&255)*k/255,(rgb&255)*k/255,1);

        // Positive inside the rounded rectangle, in source pixels.
        static float Rim(float x,float y,float w,float h,float r)
        {
            float u=Abs(x)-w+r,v=Abs(y)-h+r;
            float a=Max(0,u),b=Max(0,v);
            return r-Min(0,Max(u,v))-Sqrt(a*a+b*b);
        }

        static Color Pouch(float px,float py,float grain)
        {
            float x=px+.055f*py,y=py+13-.055f*px;
            float weave=.85f+.2f*grain+.05f*Cos(x*2.7f)*Sin(y*1.6f);
            float light=weave*(1+.0026f*y-.0015f*x);
            Color c=Color.clear;
            float loop=Rim(x+3,y-91,74,28,21);
            if(loop>0 && loop<16)c=Ink(0x273c34,light*(loop<3?1.8f:1));
            float side=Rim(x-6,y+7,157,86,24);
            if(side>0)c=Ink(side<4?0x101c19:0x263e34,light);
            float d=Rim(x+5,y,156,87,24);
            if(d<=0)return c;
            float bevel=d<3?.32f:d<6?1.51f:d<10?.74f:1+.16f*Sin(d*.094f);
            c=Ink(0x385b48,light*bevel);
            if(d<6)return c;
            float strap=Abs(Abs(x+5)-106);
            if(strap<24)c=Ink(strap>19?0x1b2b26:0x516753,light*(.94f+.12f*Sin(y*2.4f)));
            if(Abs(strap-15)<1 && Repeat(y,7)<4)c=Ink(0xb4aa80,light);
            if(d<23 && y>24)
            {
                c=Ink(0x131f1b,light);
                if(Abs(d-15)<4 && Repeat(x+(d<15?3:0),6)<3.8f)
                    c=Ink(0xb2a787,light*(d<15?.61f:1.04f));
            }
            float u=x-86-.31f*(y-68),v=y-51;
            float pull=Rim(u,v,10,22,6);
            if(pull>0 && (v>3 || Rim(u,v+8,5,8,3)<0))
                c=Ink(pull<2?0x403324:0xd9bf82,.87f-.036f*u+.15f*Sin(v*.4f));
            float seam=Rim(x+5,y+6,64,55,10);
            if(seam>0)
            {
                c=Ink(seam<3?0x142824:0x264539,light);
                if(Abs(seam-6)<1 && Repeat(x+y,7)<4)c=Ink(0x929781,light);
                float a=Abs(x+5),b=Abs(y+6);
                if(Max(a,b)<40 && Min(a,b)<14)c=Ink(0xfff9df,weave*(1+y*.0014f));
            }
            return c;
        }

        static Color Bottle(float px,float py)
        {
            float x=px+33-.145f*py,y=py+.145f*(px+33);
            float u=x/75,curve=Sqrt(Max(0,1-u*u));
            float v=y+12*curve,light=.59f+.46f*curve-.13f*u;
            Color c=Color.clear;
            if(Abs(x)<75 && v>=-99 && v<68-9*u*u)
            {
                float glint=Clamp01(1-Abs(x+47)/10)+.47f*Clamp01(1-Abs(x-66)/4);
                c=Ink(0xca570b,light+.1f*Sin(v*.13f));
                c.a=.88f;
                if(v< -89 || v>54)c=Ink(0x763309,light);
                if(Abs(v+92)<2 || Abs(v-51)<3)c=Ink(0xffae34,light);
                if(Abs(v+14)<47)
                {
                    c=Ink(0xfff8de,light);
                    if(v>17 || v< -49)c=Ink(0x175e6b,light);
                    if(Max(Abs(x+31),Abs(v+15))<22 && Min(Abs(x+31),Abs(v+15))<8)
                        c=Ink(0x17616a,light);
                    if(x>1 && x<54 && v> -34 && v<4 && Repeat(v+34,10)<5)
                        c=Ink(0x505b5f,light);
                    glint*=.17f;
                }
                c=Color.Lerp(c,Ink(0xffedb5),glint*.56f);
            }
            float lid=Sqrt(Max(0,1-x*x/(80*80)));
            if(Abs(x)<80 && y>61-14*lid && y<=100+14*lid)
            {
                float t=y+14*lid;
                float rib=t>67 && t<96?.88f+.13f*Sin(x*.92f):1;
                c=Ink(0xfaf8ed,(.59f+.44f*lid-.13f*u)*rib);
                if(t<64)c=Ink(0x777065);
                if(t>100)c=Ink(t<103?0xc2bdb2:0xfffef2,1-.08f*u);
            }
            Tablet(ref c,px-113,py+59,-.34f);
            Tablet(ref c,px-64,py+92,.23f);
            return c;
        }

        static void Tablet(ref Color c,float x,float y,float tilt)
        {
            float a=x-tilt*y,b=y+tilt*x;
            float e=Sqrt(Max(0,1-a*a/(41*41)));
            if(Abs(a)>=41 || b< -10-20*e || b>9+20*e)return;
            c=Ink(0xd0cec5,.65f+.24f*e-.006f*a);
            if(b<9-20*e)return;
            float score=a+.98f*b-9;
            c=Ink(Abs(score)<2.5f?0xaaa79c:0xfffdf1,.94f+.002f*b-.0019f*a);
        }
    }
}
