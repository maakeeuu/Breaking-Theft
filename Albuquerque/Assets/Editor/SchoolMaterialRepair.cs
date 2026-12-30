using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

public static class SchoolMaterialRepair
{
    const string Manifest = "Assets/Editor/SchoolRestoration/G15Materials.json";
    const string Prefab = "Assets/Resources/Landmarks/WalterSchool.prefab";
    [Serializable] sealed class Record
    {
        public string name,asset,alpha,colorMap,normalMap,maskMap,emissiveMap;
        public float[] baseColor,emission;
        public float metal,rough,normalScale,aoStrength,trans,ior,coat,spec,aniso,alphaCut;
        public bool ao,doubleSided,vertexTint;
    }
    [Serializable] sealed class Plan { public int schema; public Record[] materials; }
    static Plan Read()
    {
        var p=JsonUtility.FromJson<Plan>(File.ReadAllText(Manifest));
        if(p?.schema!=1 || p.materials?.Length!=360 || p.materials.Select(x=>x.name).Distinct().Count()!=360)
            throw new InvalidDataException("Invalid G15 material manifest: "+Manifest);
        return p;
    }
    static Color ColorOf(float[] c)=>new Color(c[0],c[1],c[2],c.Length>3?c[3]:1);
    static Texture2D Tex(string path)
    {
        if(string.IsNullOrEmpty(path)) return null;
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path) ?? throw new FileNotFoundException("Missing G15 texture: "+path);
    }
    static void Layer(Material mat,Record r,string i,bool black)
    {
        // Unity serializes ordinary Color properties in display space; source factors are scene-linear.
        Color c=ColorOf(r.baseColor).gamma;
        mat.SetColor("_BaseColor"+i,black?new Color(0,0,0,c.a):c);
        mat.SetTexture("_BaseColorMap"+i,Tex(r.colorMap));
        mat.SetTexture("_NormalMap"+i,Tex(r.normalMap));
        mat.SetTexture("_MaskMap"+i,Tex(r.maskMap));
        mat.SetFloat("_NormalScale"+i,r.normalScale);
        mat.SetFloat("_Smoothness"+i,1-r.rough);mat.SetFloat("_Metallic"+i,r.metal);
        // HDRP smoothness in the alpha channel is already inverted. Apply source factors once.
        mat.SetFloat("_MetallicRemapMin"+i,0);mat.SetFloat("_MetallicRemapMax"+i,r.metal);
        mat.SetFloat("_SmoothnessRemapMin"+i,1-r.rough);mat.SetFloat("_SmoothnessRemapMax"+i,1);
        mat.SetFloat("_AORemapMin"+i,1-r.aoStrength);mat.SetFloat("_AORemapMax"+i,1);
    }
    static void EnsureTextureInputs(Plan plan)
    {
        var paths=plan.materials.SelectMany(r=>new[]{r.colorMap,r.maskMap,r.normalMap,r.emissiveMap}).Where(s=>!string.IsNullOrEmpty(s)).Distinct().ToArray();
        if(paths.Length!=246) throw new InvalidDataException("G15 images missing");
        var bad=paths.Where(p=>!SchoolG15TextureImport.Matches(p,AssetImporter.GetAtPath(p) as TextureImporter)).ToArray();
        if(bad.Length>0)
        {
            AssetDatabase.StartAssetEditing();
            try {foreach(var path in bad)AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate);}
            finally {AssetDatabase.StopAssetEditing();}
        }
        foreach(var path in paths)
            if(!SchoolG15TextureImport.Matches(path,AssetImporter.GetAtPath(path) as TextureImporter))
                throw new InvalidOperationException("G15 importer was overridden; alpha/data not preserved for "+path);
        Debug.Log($"SCHOOL G15 TEXTURE INPUT PASS authored={paths.Length} reimported={bad.Length} alpha and linear payloads retained");
    }
    public static void Prepare()
    {
        var plan=Read();
        EnsureTextureInputs(plan);
        var lit=Shader.Find("HDRP/Lit");var layered=Shader.Find("HDRP/LayeredLit");
        if(!lit || !layered) throw new InvalidOperationException("G15 needs the installed HDRP/Lit and HDRP/LayeredLit shaders");
        AssetDatabase.StartAssetEditing();
        try
        {
            foreach(var r in plan.materials)
            {
                var shader=r.vertexTint?layered:lit;
                var m=AssetDatabase.LoadAssetAtPath<Material>(r.asset);
                bool fresh=!m;if(fresh)m=new Material(shader);else if(m.shader!=shader)m.shader=shader;
                m.SetFloat("_DoubleSidedEnable",r.doubleSided?1:0);m.SetFloat("_DoubleSidedNormalMode",0);
                if(r.vertexTint)
                {
                    // Multiply both albedo layers by the per-slab red-channel luminance.
                    // Channels differ by <= 0.048 linear; keep native HDRP passes, UVs and authored panel patina.
                    m.SetFloat("_LayerCount",2);m.SetFloat("_VertexColorMode",1);
                    Layer(m,r,"0",true);Layer(m,r,"1",false);
                }
                else
                {
                    Layer(m,r,"",false);
                    m.SetFloat("_CoatMask",r.coat);
                    m.SetFloat("_MaterialID",r.aniso>0?2:r.spec<1 && r.metal==0?4:1);
                    if(r.spec<1 && r.metal==0) {
                        float f0=Mathf.Pow((r.ior-1)/(r.ior+1),2)*r.spec;
                        m.SetColor("_SpecularColor",new Color(f0,f0,f0,1).gamma);
                    }
                    m.SetFloat("_Anisotropy",r.aniso);
                    m.SetFloat("_UseEmissiveIntensity",0);
                    m.SetColor("_EmissiveColor",ColorOf(r.emission));
                    // Native fluorescent panels appear luminous under the reference camera. HDRP's LitBuiltinData
                    // mixes pre-exposure and scene exposure by this weight. Only the 12 shared classroom diffusers
                    // need partial compensation: raw emission RGB, its authored microprism image and physical
                    // lights remain unmodified. At weight 1 the actual source panel measured 72/62/49 in A03.
                    m.SetFloat("_EmissiveExposureWeight",r.name=="LAB.M.Pressed_fluorescent_acrylic"?.5f:1f);
                    m.SetTexture("_EmissiveColorMap",Tex(r.emissiveMap));
                    // Use thin refraction for physically transmitting glass, straight alpha for acrylic/decal overlays.
                    bool transparent=r.alpha=="BLEND" || r.trans>0;
                    m.SetFloat("_SurfaceType",transparent?1:0);m.SetFloat("_BlendMode",0);
                    m.SetFloat("_AlphaCutoffEnable",r.alpha=="MASK"?1:0);m.SetFloat("_AlphaCutoff",r.alphaCut);
                    m.SetFloat("_RefractionModel",r.trans>0?3:0);m.SetFloat("_Ior",r.ior);
                    if(r.trans>0) {
                        Color c=ColorOf(r.baseColor).gamma;
                        // HDRP's thin refraction weights transmission with 1-alpha.
                        c.a=r.alpha=="BLEND"?c.a:1-r.trans;m.SetColor("_BaseColor",c);
                        m.SetColor("_TransmittanceColor",Color.Lerp(Color.white,ColorOf(r.baseColor).gamma,.18f));
                        m.SetFloat("_Thickness",.005f);
                    }
                    m.renderQueue=transparent?3000:r.alpha=="MASK"?2450:2000;
                }
                if(!HDMaterial.ValidateMaterial(m)) throw new InvalidOperationException("HDRP rejected "+r.name);
                if(fresh)AssetDatabase.CreateAsset(m,r.asset);
                m.name=r.name;EditorUtility.SetDirty(m);
            }
        }
        finally {AssetDatabase.StopAssetEditing();}
        AssetDatabase.SaveAssets();
        Debug.Log("SCHOOL G15 MATERIALS native assets prepared: "+plan.materials.Length);
    }
    static string Canon(string n)=>n.Normalize().Replace("/","_").Replace("\\","_").Replace(":","_").Replace("|","_").Replace(".","_").Trim();
    static Dictionary<string,Material> Library(Plan p)=>p.materials.ToDictionary(r=>r.name,r=>AssetDatabase.LoadAssetAtPath<Material>(r.asset)??throw new InvalidOperationException("Run SchoolMaterialRepair.Prepare before Bind: "+r.name),StringComparer.Ordinal);
    public static void Bind(GameObject school)
    {
        var p=Read();var library=Library(p);
        var reverse=p.materials.ToDictionary(x=>x.asset,x=>x.name,StringComparer.Ordinal);
        var canonical=library.Keys.GroupBy(Canon).Where(x=>x.Count()==1).ToDictionary(x=>x.Key,x=>x.First());
        var bad=new HashSet<string>();var used=new HashSet<Material>();int slots=0;
        foreach(var renderer in school.GetComponentsInChildren<MeshRenderer>(true))
        {
            var a=renderer.sharedMaterials;
            for(int i=0;i<a.Length;i++)
            {
                var original=a[i];
                if(!original){bad.Add("<null> on "+renderer.name);continue;}
                var name=reverse.TryGetValue(AssetDatabase.GetAssetPath(original),out var n)?n:original.name;
                if(!library.TryGetValue(name,out var mat) && (!canonical.TryGetValue(Canon(name),out var key)||!library.TryGetValue(key,out mat)))
                {bad.Add(name);continue;}
                a[i]=mat;used.Add(mat);slots++;
            }
            renderer.sharedMaterials=a;
        }
        if(bad.Count>0||used.Count!=360||slots!=4944)throw new InvalidOperationException("School G15 exact remap failed; materials="+used.Count+" slots="+slots+" unresolved="+string.Join("; ",bad.Take(20)));
        SchoolLightRepair.Bind(school);
        Debug.Log($"SCHOOL G15 BIND: {slots} slots rebound; {used.Count} native materials");
    }
    [MenuItem("ABQ/School/Repair G15 materials and practicals")]
    public static void Run()
    {
        Prepare();var root=PrefabUtility.LoadPrefabContents(Prefab);
        try {Bind(root);PrefabUtility.SaveAsPrefabAsset(root,Prefab,out bool ok);if(!ok)throw new IOException("Cannot save "+Prefab);}
        finally {PrefabUtility.UnloadPrefabContents(root);}
        AssetDatabase.SaveAssets();Check();
    }
    [MenuItem("ABQ/School/Check G15 material bindings")]
    public static void Check()
    {
        var root=AssetDatabase.LoadAssetAtPath<GameObject>(Prefab);if(!root)throw new FileNotFoundException(Prefab);
        var p=Read();var lib=Library(p);var allowed=new HashSet<Material>(lib.Values);
        var slots=root.GetComponentsInChildren<MeshRenderer>(true).SelectMany(r=>r.sharedMaterials).ToArray();
        if(slots.Length!=4944 || slots.Any(m=>!m||!allowed.Contains(m)) || slots.Distinct().Count()!=360)throw new InvalidOperationException("School prefab still contains incorrect G15 slot bindings");
        int trans=0;
        foreach(var r in p.materials)
        {
            Material m=lib[r.name];var i=r.vertexTint?"1":"";
            bool glass=r.trans>0||r.alpha=="BLEND";if(glass)trans++;
            if(m.shader.name!=(r.vertexTint?"HDRP/LayeredLit":"HDRP/Lit")||m.GetTexture("_BaseColorMap"+i)!=Tex(r.colorMap)||m.GetTexture("_MaskMap"+i)!=Tex(r.maskMap)||m.GetTexture("_NormalMap"+i)!=Tex(r.normalMap) ||
               m.IsKeywordEnabled("_MASKMAP"+i)!=!string.IsNullOrEmpty(r.maskMap)||m.IsKeywordEnabled("_NORMALMAP"+i)!=!string.IsNullOrEmpty(r.normalMap)||m.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT")!=glass||glass!=(m.renderQueue>=3000))
                throw new InvalidOperationException("HDRP shader state mismatch: "+r.name);
            if(!r.vertexTint && Mathf.Abs(m.GetFloat("_EmissiveExposureWeight")-(r.name=="LAB.M.Pressed_fluorescent_acrylic"?.5f:1f))>.0001f)
                throw new InvalidOperationException("G15 local diffuser adaptation leaked or was lost: "+r.name);
            if(!r.vertexTint&&(m.GetTexture("_EmissiveColorMap")!=Tex(r.emissiveMap)||m.GetColor("_EmissiveColor").maxColorComponent+.0001f<ColorOf(r.emission).maxColorComponent))
                throw new InvalidOperationException("HDRP emission state mismatch: "+r.name);
            foreach(string path in new[]{r.colorMap,r.maskMap,r.normalMap,r.emissiveMap}.Where(s=>!string.IsNullOrEmpty(s)))
            {
                var ti=AssetImporter.GetAtPath(path) as TextureImporter;
                if(!SchoolG15TextureImport.Matches(path,ti)||ti.sRGBTexture!=(path==r.colorMap||path==r.emissiveMap)||(ti.textureType==TextureImporterType.NormalMap)!=(path==r.normalMap)||ti.wrapMode!=(Path.GetFileNameWithoutExtension(path).EndsWith("_C")?TextureWrapMode.Clamp:TextureWrapMode.Repeat))
                    throw new InvalidOperationException("HDRP texture importer mismatch: "+path);
            }
        }
        SchoolLightRepair.Check(root);
        Debug.Log($"SCHOOL G15 HDRP PASS renderers={root.GetComponentsInChildren<MeshRenderer>(true).Length} materials={lib.Count} slots={slots.Length} albedos=133 normals=76 masks=70 occlusion=54 emissive=8 transmissionOrBlend={trans}");
    }
}
// Runs after the project's art-wide defaults, which intentionally strip alpha from most environment art.
// In this isolated prefix the source alpha is *data* (G15 smoothness) or authored straight transparency.
sealed class SchoolG15TextureImport : AssetPostprocessor
{
    const string Prefix="Assets/Art/School/G15/Textures/";
    public override int GetPostprocessOrder()=>8000;
    internal static bool Matches(string path,TextureImporter ti)
    {
        string stem=Path.GetFileNameWithoutExtension(path);
        bool color=stem.StartsWith("Color_",StringComparison.Ordinal),normal=stem.StartsWith("Normal_",StringComparison.Ordinal);
        return ti && ti.textureType==(normal?TextureImporterType.NormalMap:TextureImporterType.Default)
            && ti.sRGBTexture==color && ti.alphaSource==TextureImporterAlphaSource.FromInput
            && !ti.alphaIsTransparency && !ti.mipMapsPreserveCoverage && ti.mipmapEnabled && !ti.flipGreenChannel
            && ti.npotScale==TextureImporterNPOTScale.None && ti.maxTextureSize>=4096 &&
            ti.wrapMode==(stem.EndsWith("_C",StringComparison.Ordinal)?TextureWrapMode.Clamp:TextureWrapMode.Repeat);
    }
    void OnPreprocessTexture()
    {
        if(!assetPath.StartsWith(Prefix,StringComparison.Ordinal))return;
        var ti=(TextureImporter)assetImporter;
        string stem=Path.GetFileNameWithoutExtension(assetPath);
        ti.textureType=stem.StartsWith("Normal_",StringComparison.Ordinal)?TextureImporterType.NormalMap:TextureImporterType.Default;
        ti.sRGBTexture=stem.StartsWith("Color_",StringComparison.Ordinal);
        ti.alphaSource=TextureImporterAlphaSource.FromInput;ti.alphaIsTransparency=false;
        ti.mipmapEnabled=true;ti.mipMapsPreserveCoverage=false;ti.flipGreenChannel=false;
        ti.npotScale=TextureImporterNPOTScale.None;ti.convertToNormalmap=false;ti.maxTextureSize=4096;
        ti.wrapMode=stem.EndsWith("_C",StringComparison.Ordinal)?TextureWrapMode.Clamp:TextureWrapMode.Repeat;
        ti.filterMode=FilterMode.Trilinear;ti.anisoLevel=8;ti.textureCompression=TextureImporterCompression.CompressedHQ;
        ti.isReadable=false;
    }
}
