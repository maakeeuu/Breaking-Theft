using System.IO;
using UnityEditor.AssetImporters;
using UnityEngine;

// Bake the radial terrain once, outside the player. The panorama stores the
// visible slope and distance, so the existing sun can relight it at any hour.
[ScriptedImporter(1,"abqridge")]
public sealed class SandiaReliefImporter : ScriptedImporter
{
    [System.Serializable]
    class Profile { public float crest, width, offset, foothills; }
    const int Width=6144,Height=256,Depth=384;

    static float Fracture(float x,float y)
    {
        float sum=0,weight=.52f;
        for(int i=0;i<6;i++)
        {
            float n=Mathf.PerlinNoise(x,y);
            sum+=(1-Mathf.Abs(2*n-1))*weight;
            (x,y)=(1.68f*x+1.23f*y,1.68f*y-1.23f*x);
            weight*=.49f;
        }
        return sum;
    }

    public override void OnImportAsset(AssetImportContext context)
    {
        var p=JsonUtility.FromJson<Profile>(File.ReadAllText(context.assetPath));
        var terrain=new float[Width*Depth];
        var pixels=new Color32[Width*Height];
        // Eastern crest, broken foothills and low western mesas. All inputs
        // follow a unit circle so the wrap at the western bearing is seamless.
        for(int i=0;i<Width;i++)
        {
            float a=((i+.5f)/Width-.5f)*Mathf.PI*2;
            float x=Mathf.Cos(a),z=Mathf.Sin(a);
            float peak=Mathf.Exp((Mathf.Cos(a-p.offset)-1)/p.width);
            float crest=p.crest*peak*(.71f+.43f*Mathf.PerlinNoise(31+x*4,72+z*4));
            float centre=.70f+.062f*Mathf.PerlinNoise(x*7+7,z*7+7);
            for(int j=0;j<Depth;j++)
            {
                float t=j/(Depth-1f),radius=4+2.7f*t;
                float px=36+x*radius,pz=29+z*radius;
                float ridge=Fracture(px*1.63f,pz*1.63f);
                float rise=Mathf.Clamp01(1-Mathf.Abs(t-centre)*2.54f);
                float spur=.54f+.50f*ridge+.28f*Mathf.PerlinNoise(3*px,3*pz);
                float low=p.foothills*(.24f+.95f*Mathf.PerlinNoise(px,pz)+.33f*ridge);
                terrain[i*Depth+j]=t*(low+crest*rise*rise*spur);
            }
        }
        for(int i=0;i<Width;i++)
        {
            int row=0;
            for(int j=1;j<Depth && row<Height;j++)
            {
                float h=terrain[i*Depth+j];
                int limit=Mathf.Min(Height,Mathf.RoundToInt(h*Height*4));
                if(limit<=row)continue;
                float along=(terrain[((i+1)%Width)*Depth+j]-terrain[((i+Width-1)%Width)*Depth+j])*Width/(4*Mathf.PI);
                float slope=(h-terrain[i*Depth+j-1])*Depth;
                var normal=new Vector3(-along,1,-slope).normalized;
                Color32 data=new Color(normal.x*.5f+.5f,normal.y,j/(float)Depth,1);
                while(row<limit)pixels[i+Width*row++]=data;
            }
        }
        var texture=new Texture2D(Width,Height,TextureFormat.RGBA32,true,true)
        {
            name="Sandia relief",filterMode=FilterMode.Bilinear,
            wrapModeU=TextureWrapMode.Repeat,wrapModeV=TextureWrapMode.Clamp
        };
        texture.SetPixels32(pixels);
        texture.Apply(true,true);
        context.AddObjectToAsset("Sandia",texture);
        context.SetMainObject(texture);
    }
}
