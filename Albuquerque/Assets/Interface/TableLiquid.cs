using UnityEngine;
using static UnityEngine.Mathf;

namespace ABQ
{
    // One dynamic surface wraps down into the vessel. Keeping the ripples and the
    // cloudy streaks on the same vertices makes them follow the stirring direction.
    internal sealed class TableLiquid : System.IDisposable
    {
        const int Segments=88, Rings=27, Sides=6, Count=1+(Rings+Sides)*Segments;
        const float Bottom=.102f;
        readonly Mesh surface=new(){ name="Mixture" };
        readonly Vector3[] points=new Vector3[Count];
        readonly Color32[] colors=new Color32[Count];
        readonly Vector2[] directions=new Vector2[Segments];
        readonly float[] grain=new float[Count];
        static readonly Color Dry=new Color32(235,220,190,255), Clear=new Color32(101,148,142,255),
            Cream=new Color32(237,226,194,255), Mixed=new Color32(192,203,177,255);

        internal TableLiquid()
        {
            var random=new System.Random(812);
            for(int i=0;i<Count;i++)grain[i]=(float)random.NextDouble()-.5f;
            int[] indices=new int[3*Segments*(2*(Rings+Sides)-1)];
            int p=0;
            for(int j=0;j<Segments;j++)
            {
                float a=j*(2*PI/Segments);
                directions[j]=new Vector2(Cos(a),Sin(a));
                int u=1+j,v=1+(j+1)%Segments;
                indices[p++]=0;indices[p++]=v;indices[p++]=u;
                for(int r=1;r<Rings+Sides;r++,u+=Segments,v+=Segments)
                {
                    indices[p++]=u;indices[p++]=v;indices[p++]=u+Segments;
                    indices[p++]=u+Segments;indices[p++]=v;indices[p++]=v+Segments;
                }
            }
            surface.MarkDynamic();
            surface.SetVertices(points);
            surface.SetTriangles(indices,0,false);
            surface.bounds=new Bounds(new Vector3(0,.18f,0),new Vector3(.28f,.18f,.28f));
        }

        internal void Draw(BenchDraw b,MixingSession s)
        {
            if(s.Powder<=0 || s.Phase>=MixingSession.Stage.Freeze)return;
            float size=Pow(s.Powder/.8f,.42f),wet=SmoothStep(0,1,s.Liquid/.12f);
            float level=Bottom+.018f*size+.098f*s.Liquid;
            // Keep the liquid visibly inside the beaker wall.  The old radius
            // reached the rim and, from the warm-stage camera, could read as a
            // white disc leaking past the black hotplate ring.
            float radius=Clamp(.124f+.010f*(level-Bottom)/.172f,.108f,.116f);
            float width=Min(Lerp(Min(.079f,.074f*size),radius,wet),.116f);
            float clock=s.Elapsed, sw=s.Swirl;
            bool stirring=s.Phase==MixingSession.Stage.Stir;
            float spin=Clamp01(Abs(s.Spin)/6)*(stirring?1:s.Phase==MixingSession.Stage.SwitchOn?Exp(-2.2f*s.Age):0);
            float heat=(s.Bubbling?1:.24f*InverseLerp(.55f,1,s.Heat))*(1-s.Rested);
            float stream=s.Bottle?s.Stream:0;
            Vector2 source=new(.042f,.010f), mound=new(-.042f,.010f);
            Vector2 wand=new(s.Tip.x/1830f,-s.Tip.y/1830f);
            Vector2 offset=mound*(1-wet);
            float motion=(stirring?spin:0)+stream+heat;
            float dissolve=SmoothStep(0,1,s.Liquid/.48f);
            float twist=sw*.84f;
            for(int i=0;i<Count;i++)
            {
                int ring=i==0?0:1+(i-1)/Segments;
                int j=i==0?0:(i-1)%Segments;
                float r=Min(ring,Rings)/(float)Rings, depth=Max(0,ring-Rings)/(float)Sides;
                Vector2 pos=offset+directions[j]*(r*(width-depth*(radius-.124f)*wet));
                float a=j*(2*PI/Segments)+twist+6.6f*r;
                float fold=Sin(a*3+1.5f*Sin(2*a-10*r+depth*4)+depth*6);
                float cloud=.5f+.5f*Sin(2*a+r*4+fold*1.35f-depth*2);
                cloud=Lerp(.5f,cloud,Min(1,r*3));
                float peak=Clamp01(1-Vector2.Distance(pos,mound)/(.074f*size));
                float powder=Bottom+size*(.001f+.051f*peak+grain[i]*.002f);
                float height=level+wet*(.003f*Pow(r,16)-spin*(.017f*(1-r*r)-.005f));
                if(stream>0)
                {
                    float d=Vector2.Distance(pos,source);
                    height+=stream*(.005f*Sin(d*176-clock*20)-.011f*Exp(-d*90))*Exp(-d*12);
                }
                if(stirring)height+=spin*.009f*Exp(-Vector2.Distance(pos,wand)*54);
                height+=.0016f*motion*Sin(107*pos.x+clock*7)*Cos(146*pos.y-clock*12);
                height=Lerp(powder,Max(height,Lerp(powder,Bottom,dissolve)),wet);
                points[i]=new Vector3(pos.x,Lerp(height,Bottom,depth),pos.y);
                Color tint=Color.Lerp(Clear,Cream,Clamp01(.05f+cloud*.8f+depth*.37f));
                tint=Color.Lerp(tint,Mixed,s.Blend);
                tint=Color.Lerp(Dry,tint,wet*(1-peak*(1-dissolve)));
                tint*=1-depth*.31f+grain[i]*Lerp(.13f,.012f,wet)+heat*.035f;
                tint.a=1;colors[i]=tint;
            }
            surface.SetVertices(points);
            surface.SetColors(colors);
            surface.RecalculateNormals();
            // Give the fictional mixture a visible body under the moving surface.
            // It is a stylized volume with no real-world material parameters.
            var body=Color.Lerp(new Color32(92,133,126,255),new Color32(197,218,204,255),wet);
            b.Tube(new Vector3(0,Bottom+.004f,0),new Vector3(0,Max(Bottom+.006f,level-.006f),0),
                radius*.965f,radius,body,.34f,0,true,2);
            b.Mesh(surface,Matrix4x4.identity,Color.white,Lerp(.09f,.89f,wet),0);
            if(heat>0)Bubbles(b,clock,level,heat);
        }

        static void Bubbles(BenchDraw b,float t,float level,float activity)
        {
            for(int i=0;i<22;i++)
            {
                float cycle=Repeat(t*(1.4f+.13f*(i%9))+i*.618f,1);
                float size=(.008f+.002f*(i%5))*Sin(PI*cycle)*Clamp01(activity*22-i);
                if(size<.001f)continue;
                float a=i*2.4f+t*.3f,r=.101f*Sqrt((i+.5f)/22);
                Vector3 p=new(r*Cos(a),level+size*(cycle-.48f),r*Sin(a));
                b.Oval(p,new Vector3(size,size*.81f,size),Quaternion.identity,new Color(.82f,.9f,.83f),.97f);
            }
        }

        public void Dispose()
        {
            if(Application.isPlaying)Object.Destroy(surface);
            else Object.DestroyImmediate(surface);
        }
    }
}
