using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Only the keyword-free ForwardOnly passes used by the street effects.
// Keep HDRP Lit and its many permutations out of startup warmup.
public static class StreetEffects
{
    const string Folder="Assets/Game/Resources/ABQ/";

    [MenuItem("ABQ/Landmarks/Refresh shared street effects")]
    public static void Bake()
    {
        const string path=Folder+"StreetVariants.shadervariants";
        var list=AssetDatabase.LoadAssetAtPath<ShaderVariantCollection>(path);
        if(!list)
        {
            list=new ShaderVariantCollection();
            AssetDatabase.CreateAsset(list,path);
        }
        list.Clear();
        foreach(var name in new[]{"NM/ShotFx","ABQ/DesertDust","ABQ/TireTracks"})
        {
            var shader=Resources.Load<Shader>(name);
            var variant=new ShaderVariantCollection.ShaderVariant(shader,PassType.ScriptableRenderPipeline);
            if(!list.Add(variant))throw new System.InvalidOperationException(name);
            var file=Folder+System.IO.Path.GetFileName(name)+"Shared.mat";
            var mat=AssetDatabase.LoadAssetAtPath<Material>(file);
            if(!mat)
            {
                mat=new Material(shader);
                AssetDatabase.CreateAsset(mat,file);
            }
            mat.shader=shader;
            EditorUtility.SetDirty(mat);
        }
        EditorUtility.SetDirty(list);
        AssetDatabase.SaveAssets();
    }
}
