using UnityEngine;

namespace ABQ
{
    // One small LCD patch on the active face. Its UVs follow the 1024 x 1280
    // print plate from prints.py. Like the roadside sign, the meter uses US gallons.
    internal sealed class PumpMeter
    {
        const int W=256,H=152;
        static readonly byte[] Seven={63,6,91,79,102,109,125,7,127,111};
        static readonly Color32 Ink=new(25,36,33,255),Glass=new(188,194,149,255);
        readonly Color32[] pixels=new Color32[W*H];
        readonly Texture2D display;
        readonly Material material;
        readonly Mesh face;
        readonly GameObject panel;
        int previous=-1;

        internal PumpMeter(FuelStations.Outlet pump)
        {
            display=new Texture2D(W,H,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
            material=new Material(pump.grip.parent.Find("SM_Pumps_Pump").GetComponent<Renderer>().sharedMaterial);
            material.SetTexture("_BaseColorMap",display);
            material.SetTexture("_EmissiveColorMap",display);
            panel=new GameObject("Live gallons",typeof(MeshFilter),typeof(MeshRenderer));
            var normal=pump.normal;
            var right=Vector3.forward*normal.x;
            float pixel=.774f/1024;
            panel.transform.position=pump.dock-.191f*normal+right*(.589f+pixel*155)+Vector3.up*(.088f+pixel*252);
            var u=right*(255*pixel);
            var v=Vector3.up*(163*pixel);
            face=new Mesh{name="LCD inset"};
            face.vertices=new[]{-u-v,u-v,u+v,-u+v};
            face.uv=new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up};
            face.triangles=new[]{0,3,2,0,2,1};
            face.RecalculateNormals();
            face.RecalculateTangents();
            panel.GetComponent<MeshFilter>().sharedMesh=face;
            var surface=panel.GetComponent<MeshRenderer>();
            surface.sharedMaterial=material;
            surface.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            Show(0);
        }

        void Bar(int x,int y,int w,int h)
        {
            for(int j=y;j<y+h;j++)System.Array.Fill(pixels,Ink,j*W+x,w);
        }

        void Line(int y,int value,int decimals)
        {
            int x=W-46;
            for(int i=0;i<5;i++)
            {
                if(i==decimals){Bar(x+31,y,6,6);x-=12;}
                int bits=Seven[value%10];
                if((bits&1)!=0)Bar(x+4,y+43,20,5);
                if((bits&2)!=0)Bar(x+23,y+25,5,19);
                if((bits&4)!=0)Bar(x+23,y+4,5,19);
                if((bits&8)!=0)Bar(x+4,y,20,5);
                if((bits&16)!=0)Bar(x,y+4,5,19);
                if((bits&32)!=0)Bar(x,y+25,5,19);
                if((bits&64)!=0)Bar(x+4,y+22,20,5);
                value/=10;x-=38;
                if(i>=decimals && value==0)break;
            }
        }

        internal void Show(double litres)
        {
            int gallons=(int)System.Math.Round(litres*1000/3.785411784);
            if(gallons==previous)return;
            previous=gallons;
            System.Array.Fill(pixels,Glass);
            Line(90,(int)System.Math.Round(litres*FuelTank.Price*100),2);
            Line(14,gallons,3);
            display.SetPixels32(pixels);
            display.Apply(false,false);
        }

        internal void Dispose()
        {
            PumpRig.Release(panel);
            PumpRig.Release(face);
            PumpRig.Release(material);
            PumpRig.Release(display);
        }
    }
}
