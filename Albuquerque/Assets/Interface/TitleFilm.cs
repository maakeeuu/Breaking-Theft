using UnityEngine;

namespace ABQ
{
    // The title is rendered at the actual display size. The only sampled field
    // is a pair of independent random channels, interpolated by the shader.
    public sealed partial class PauseMenu
    {
        Material smoke;
        Texture2D noiseField,wordmark,table;
        RenderTexture backdrop;
        Vector2 drift;
        float smokeTime,introTime;

        void PrepareTitle()
        {
            if(wordmark)return;
            wordmark=Resources.Load<Texture2D>("NM/BrTh");
            table=Resources.Load<Texture2D>("NM/Elements");
            var shader=Resources.Load<Shader>("NM/TitleSmoke");
            if(!shader || !shader.isSupported)return;
            smoke=new Material(shader);
            noiseField=new Texture2D(256,256,TextureFormat.RGBA32,false,true)
                {wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Bilinear};
            var random=new System.Random(35090);
            var noise=new byte[256*256*4];
            random.NextBytes(noise);
            noiseField.LoadRawTextureData(noise);
            noiseField.Apply(false,true);
        }

        void DropBackdrop()
        {
            if(!backdrop)return;
            backdrop.Release();
            Destroy(backdrop);
            backdrop=null;
        }

        void DisposeTitle()
        {
            DropBackdrop();
            Destroy(smoke);
            Destroy(noiseField);
            smoke=null; noiseField=null;
            if(wordmark)Resources.UnloadAsset(wordmark);
            if(table)Resources.UnloadAsset(table);
            wordmark=table=null;
        }

        static float Reveal(float t,float start,float duration)
            =>Mathf.SmoothStep(0,1,Mathf.Clamp01((t-start)/duration));

        void DrawFilm()
        {
            PrepareTitle();
            if(smoke)
            {
                if(!backdrop || backdrop.width!=Screen.width || backdrop.height!=Screen.height)
                {
                    DropBackdrop();
                    backdrop=new RenderTexture(Screen.width,Screen.height,0,RenderTextureFormat.ARGB32)
                        {name="Title smoke",wrapMode=TextureWrapMode.Clamp};
                }
                smoke.SetVector("_Flow",new Vector4(drift.x,drift.y,smokeTime,sw/sh));
                var last=RenderTexture.active;
                Graphics.Blit(noiseField,backdrop,smoke);
                RenderTexture.active=last;
                GUI.color=Color.white;
                GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),backdrop);
            }
            else Box(0,0,sw,sh,new Color32(9,43,29,255));

            float t=introTime;
            float zoom=1-Reveal(t,.1f,1.66f);
            float size=Mathf.Max(sw/1920f,sh/1080f)*(1.08f+1.4f*zoom);
            float x=sw*.5f-960*size-420*zoom+drift.x*25+Mathf.Sin(smokeTime*.16f)*29;
            float y=sh*.5f-540*size+drift.y*18+Mathf.Cos(smokeTime*.12f)*19;
            if(table)Box(new Rect(x,y,1920*size,1080*size),
                Opacity(Ivory,.086f+.52f*Reveal(t,0,.57f)*(1-Reveal(t,1.12f,1.27f))),table);
            if(front!=Front.Main)
            {
                Box(0,0,sw,sh,Opacity(Color.black,.48f));
                return;
            }
            if(!wordmark)return;
            float settle=Reveal(t,.76f,1.63f);
            float w=Mathf.Min(sw*.527f,1010);
            float ratio=w/1450;
            var org=new Vector2(sw*.675f-w*.5f+drift.x*8,sh*.49f-ratio*470+drift.y*7);
            // Move the two selected elements from the table into their resting positions.
            void Tile(float u,float v,float col,float row,float start)
            {
                float a=Reveal(t,start,.94f);
                float edge=Mathf.Lerp(192*size,424*ratio,a);
                var target=org+new Vector2(u,v)*ratio;
                var pos=Vector2.Lerp(new Vector2(x+col*size,y+row*size),target,a);
                var rect=new Rect(pos.x,pos.y,edge,edge);
                GUI.color=Opacity(Color.white,Reveal(t,start-.14f,.34f));
                GUI.DrawTextureWithTexCoords(Pixels(rect),wordmark,new Rect(u/1450,1-(v+424)/940,424f/1450,424f/940));
            }
            if(settle<1)
            {
                Tile(22,32,1464,386,.74f);
                Tile(460,470,1272,770,1.03f);
            }
            float appear=Reveal(t,1.99f,.4f);
            var logo=new Rect(org.x,org.y,w,940*ratio);
            if(settle>=1)Box(new Rect(logo.x+5,logo.y+8,w,logo.height),Opacity(Color.black,.22f),wordmark);
            Box(logo,Opacity(Color.white,appear),wordmark);
        }
    }
}
