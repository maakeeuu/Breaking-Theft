using UnityEngine;
using static UnityEngine.Mathf;

namespace ABQ
{
    internal readonly struct MixingSample
    {
        internal readonly int Number, Quality;
        internal string Purity => $"{Quality/10},{Quality%10}%";
        internal Color Tint => Color.Lerp(new Color32(231,181,86,255),new Color32(249,250,247,255),
                                          InverseLerp(MixingSession.Floor,MixingSession.Ceiling,Quality));

        internal MixingSample(int number,int quality) { Number=number; Quality=quality; }

        // A folded paper envelope with a small glassine window. Draw the batch colour behind it.
        internal static Texture2D CreateIcon()
        {
            const int w=384,h=256;
            var pixels=new Color32[w*h];
            for(int j=0;j<h;j++)
                for(int i=0;i<w;i++)
                {
                    float x=i-191.5f,y=j-127.5f;
                    float u=Abs(x),v=Abs(y);
                    if(u>154 || v>106 || u+v>252)continue;
                    float k=.91f+.025f*Sin(y*4+x*3)+.04f*Cos(x*.026f);
                    if(v>99 || u>149 || Abs(y-67)<4 || Abs(u-v-51)<3)k*=.62f;
                    if(y>74 && x>53)k*=.55f;
                    Color paper=new Color(k,k*.90f,k*.7f);
                    if(u<103 && v<45)paper=u>94 || v>37 ? new Color(.26f,.23f,.16f) :
                        Abs(x-y*.54f+31)<9 ? new Color(1,1,1,.62f) : Color.clear;
                    pixels[j*w+i]=paper;
                }
            var icon=new Texture2D(w,h,TextureFormat.RGBA32,true) {
                name="Sealed sample",filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Clamp
            };
            icon.SetPixels32(pixels);
            icon.Apply(true,true);
            return icon;
        }
    }
}
