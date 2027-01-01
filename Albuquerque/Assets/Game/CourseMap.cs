using UnityEngine;

namespace ABQ
{
    public sealed partial class PauseMenu
    {
        // Extents in metres, relative to the Blender entry seam. Crop before
        // drawing even when the map viewport is clipped again by a parent.
        void DrawJumpPlans(Rect viewport,Vector2 origin,float size)
        {
            if(size<.027f)return;
            var pavement=new Color32(87,105,98,255);
            var border=new Color32(131,144,131,255);
            var stock=new Color32(158,145,116,255);
            for(int i=0;i<LaunchRamp.Sites.Length;i++)
            {
                var s=LaunchRamp.Sites[i];
                var pt=PlanPoint(origin,new Vector2(s.Start,s.Z),size);
                if(pt.x+263*size<viewport.xMin || pt.x-278*size>viewport.xMax ||
                    pt.y+11*size<viewport.yMin || pt.y-27*size>viewport.yMax)continue;
                void Fill(float x,float z,float width,float depth,Color color)
                {
                    float x0=pt.x+x*size,y1=pt.y-z*size;
                    float left=Mathf.Max(viewport.xMin,x0),right=Mathf.Min(viewport.xMax,x0+width*size);
                    float top=Mathf.Max(viewport.yMin,y1-depth*size),bottom=Mathf.Min(viewport.yMax,y1);
                    if(right>left && bottom>top)Box(left,top,right-left,bottom-top,color);
                }
                Fill(-278,-6.8f,541,13.6f,pavement);
                Fill(-278,9.3f,541,8.4f,pavement);
                Fill(-278,6.8f,54,2.5f,pavement);
                Fill(188,6.8f,75,2.5f,pavement);
                Fill(-14,6.8f,71,2.5f,pavement);
                Fill(16,-10.7f,226,3.9f,pavement);
                if(i!=0)
                {
                    Fill(-268,17.7f,34,9.1f,pavement);
                    Fill(205,17.7f,34,9.1f,pavement);
                }
                if(size<.27f)continue;
                Fill(-229,-6.22f,211,.21f,border);
                Fill(-229,6.04f,211,.21f,border);
                Fill(0,-LaunchRamp.Half,LaunchRamp.Length,2*LaunchRamp.Half,Muted);
                for(int stripe=1;stripe<4;stripe++)Fill(5*stripe,-2,.42f,4,Ink);
                switch(i)
                {
                    case 0:Fill(28.14f,-4.76f,5.24f,9.52f,stock);Fill(33.765f,-2.61f,4.65f,5.22f,stock);break;
                    case 1:Fill(33.475f,-6.14f,2.55f,12.28f,stock);break;
                    case 2:
                        for(int k=0;k<5;k++)Fill((k switch {0=>30.87f,1=>33.58f,2=>36.21f,3=>39.15f,_=>43.55f})-1.23f,-6.116f,2.46f,12.23f,stock);
                        break;
                    case 3:
                        for(int k=0;k<3;k++)
                        {
                            float x=k==0?33.83f:k==1?41.08f:53.79f;
                            Fill(x-1.42f,-10.51f,2.84f,20.64f,Ink);
                            Fill(x-1.48f,-8.34f,2.96f,16.68f,stock);
                        }
                        break;
                }
            }
        }
    }
}
