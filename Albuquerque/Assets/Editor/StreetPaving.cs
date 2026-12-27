using System.IO;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

// Replace the house generator's carpet placeholder on the shared street material.
// Source dimensions are metres, matching the authored 89 cm UV repeat.
[ScriptedImporter(2,"abqroad")]
public sealed class StreetPaving : ScriptedImporter
{
    const string Source="Assets/Art/Blacktop.abqroad";
    const int Size=1024,Mask=Size-1;
    const string Sand="Assets/Art/Arroyo.abqroad";
    [System.Serializable]
    class Mix { public int seed; public float grit,albedo; }
    static int At(int x,int y)=>(y&Mask)*Size+(x&Mask);

    public static Color Average(string path)
    {
        float v=JsonUtility.FromJson<Mix>(File.ReadAllText(path)).albedo;
        return path==Sand?new Color(v,.837f*v,.646f*v):new Color(v*.96f,v*.985f,v*1.03f);
    }

    public override void OnImportAsset(AssetImportContext context)
    {
        var mix=JsonUtility.FromJson<Mix>(File.ReadAllText(context.assetPath));
        bool desert=context.assetPath==Sand;
        string label=desert?"Arroyo":"Blacktop";
        var rng=new System.Random(mix.seed);
        float RandomValue()=>(float)rng.NextDouble()-.5f;
        var height=new float[Size*Size];
        var value=new float[Size*Size];
        // Periodic value noise. Aggregate and weathering occupy different bands.
        for(int period=2;period<=256;period*=2)
        {
            int side=Size/period,mask=side-1;
            var n=new float[side*side];
            for(int i=0;i<n.Length;i++)n[i]=RandomValue();
            float Sample(int x,int y)=>n[(x&mask)+side*(y&mask)];
            for(int y=0;y<Size;y++)
            {
                int row=y/period;
                float ty=Mathf.SmoothStep(0,1,(y%period)/(float)period);
                for(int x=0;x<Size;x++)
                {
                    int col=x/period;
                    float tx=Mathf.SmoothStep(0,1,(x%period)/(float)period);
                    float v=Mathf.Lerp(Mathf.Lerp(Sample(col,row),Sample(col+1,row),tx),
                        Mathf.Lerp(Sample(col,row+1),Sample(col+1,row+1),tx),ty);
                    int i=y*Size+x;
                    value[i]+=v*(period<=4?.105f:period<32?.038f:.019f);
                    height[i]+=v/Mathf.Sqrt(period);
                }
            }
        }
        var rgb=new Color32[value.Length];
        var normal=new Color32[value.Length];
        for(int i=0;i<value.Length;i++)
        {
            float grain=RandomValue();
            float fleck=Mathf.Max(0,RandomValue()-.42f)*1.8f;
            float v=mix.albedo+value[i]+grain*.115f+fleck;
            if(desert)
            {
                float clay=grain*.13f+value[i]*.78f-fleck;
                rgb[i]=new Color(mix.albedo+clay,.837f*mix.albedo+clay,.646f*mix.albedo+clay,1);
            }
            else rgb[i]=new Color(v*.96f,v*.985f,v*1.03f,1);
            height[i]+=grain*.57f+fleck;
        }
        for(int y=0;y<Size;y++)for(int x=0;x<Size;x++)
        {
            float dx=height[At(x-1,y)]-height[At(x+1,y)];
            float dy=height[At(x,y-1)]-height[At(x,y+1)];
            var n=new Vector3(dx*mix.grit,dy*mix.grit,1).normalized;
            normal[At(x,y)]=new Color(1,.5f+n.y*.5f,1,.5f+n.x*.5f);
        }
        Texture2D Map(string key,Color32[] data,bool linear)
        {
            var tex=new Texture2D(Size,Size,linear?TextureFormat.RGBA32:TextureFormat.RGB24,true,linear)
                {name=key,filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Repeat,anisoLevel=4};
            tex.SetPixels32(data);
            tex.Apply(true);
            tex.Compress(true);
            tex.Apply(false,true);
            context.AddObjectToAsset(key,tex);
            return tex;
        }
        context.SetMainObject(Map(label,rgb,false));
        Map(label+" normal",normal,true);
    }

    public static void Bind(Material tar,bool desert=false)
    {
        var maps=AssetDatabase.LoadAllAssetsAtPath(desert?Sand:Source);
        foreach(var asset in maps)
            if(asset is Texture2D map)
                tar.SetTexture(map.name.EndsWith(" normal")?"_NormalMap":"_BaseColorMap",map);
        tar.SetTextureScale("_BaseColorMap",Vector2.one*(desert?.123f:.225f));
        tar.SetColor("_BaseColor",Color.white);
        tar.SetFloat("_NormalScale",.53f);
        tar.SetFloat("_Smoothness",desert?.065f:.17f);
        HDMaterial.ValidateMaterial(tar);
    }

    [MenuItem("ABQ/Landmarks/Refresh shared asphalt")]
    public static void Refresh()
    {
        var tar=AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/FtTar.mat");
        Bind(tar);
        if(tar.GetTexture("_NormalMap").name!="Blacktop normal" || tar.GetTexture("_BaseColorMap").name!="Blacktop")
            throw new InvalidDataException("Blacktop texture import failed.");
        EditorUtility.SetDirty(tar);
        AssetDatabase.SaveAssetIfDirty(tar);
        const string file="Assets/Resources/Horizon/Arroyo.mat";
        var sand=AssetDatabase.LoadAssetAtPath<Material>(file);
        if(!sand)
        {
            sand=new Material(Shader.Find("HDRP/Lit")){name="Arroyo"};
            AssetDatabase.CreateAsset(sand,file);
        }
        Bind(sand,true);
        EditorUtility.SetDirty(sand);
        AssetDatabase.SaveAssetIfDirty(sand);
    }
}
