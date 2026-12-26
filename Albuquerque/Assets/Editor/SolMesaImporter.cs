using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

// Sol Mesa is an authored Blender packet. This importer keeps the FBX
// hierarchy intact, then replaces Blender materials with HDRP Lit assets that
// use the supplied base, normal and mask textures. It intentionally does not
// alter the scene, roads or any existing landmark prefab.
public static class SolMesaImporter
{
    const string Source = "Assets/Art/SolMesa/Station.fbx";
    const string TextureRoot = "Assets/Art/SolMesa/Textures/";
    const string MaterialRoot = "Assets/Art/SolMesa/Materials/";
    const string Prefab = "Assets/Resources/Landmarks/SolMesa.prefab";

    static void Require(bool ok, string message)
    {
        if (!ok) throw new InvalidDataException("Sol Mesa: " + message);
    }

    static void EnsureFolder(string path)
    {
        path = path.TrimEnd('/');
        if (AssetDatabase.IsValidFolder(path)) return;
        var slash = path.LastIndexOf('/');
        Require(slash > 0, "invalid folder path " + path);
        EnsureFolder(path.Substring(0, slash));
        AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
    }

    static Texture2D Texture(string name, string suffix = "")
    {
        var path = TextureRoot + "SM_" + name + suffix + ".png";
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // Blender appends the authored mesh group to each FBX material slot
    // (for example SM_Market_Brick.001). The Unity packet is intentionally
    // keyed by the shared surface name, so collapse the group prefix and
    // duplicate suffix before resolving the material and its textures.
    static string Canonical(string source)
    {
        if (string.IsNullOrEmpty(source)) return "Asphalt";
        var name = source;
        if (name.StartsWith("SM_", StringComparison.Ordinal)) name = name.Substring(3);
        var dot = name.IndexOf('.');
        if (dot >= 0) name = name.Substring(0, dot);
        var underscore = name.LastIndexOf('_');
        if (underscore >= 0) name = name.Substring(underscore + 1);
        return string.IsNullOrEmpty(name) ? "Asphalt" : name;
    }

    static void PrepareMaps()
    {
        foreach (var id in AssetDatabase.FindAssets("t:Texture2D", new[]{TextureRoot.TrimEnd('/')}))
        {
            string path=AssetDatabase.GUIDToAssetPath(id);
            if(AssetImporter.GetAtPath(path) is not TextureImporter importer)continue;
            bool normal=path.EndsWith("_N.png"), colour=!normal && !path.EndsWith("_Mask.png");
            var type=normal?TextureImporterType.NormalMap:TextureImporterType.Default;
            if(importer.textureType==type && importer.sRGBTexture==colour)continue;
            importer.textureType=type;
            importer.sRGBTexture=colour;
            importer.SaveAndReimport();
        }
    }

    static Material Material(string sourceName)
    {
        var materialName = Canonical(sourceName);
        var path = MaterialRoot + "SM_" + materialName + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        bool fresh = !mat;
        if (fresh) mat = new Material(Shader.Find("HDRP/Lit"));
        Require(mat.shader != null, "HDRP/Lit shader is unavailable");
        mat.name = "SM_" + materialName;
        mat.enableInstancing = true;

        // The modeled print plates and fixtures glow gently at night, while
        // structural surfaces stay physically lit by the HDRP scene lights.
        bool emission = materialName is "Logo" or "Price" or "Pump" or "Poster" or "Shop" or "Light";
        bool glass = materialName.Equals("Glass", StringComparison.OrdinalIgnoreCase);
        mat.SetFloat("_SurfaceType", glass ? 1f : 0f);
        mat.SetFloat("_BlendMode", 0f);
        mat.SetFloat("_DoubleSidedEnable", glass ? 1f : 0f);
        mat.SetFloat("_ZWrite", glass ? 0f : 1f);
        mat.SetFloat("_TransparentZWrite", 0f);
        mat.renderQueue = glass ? (int)RenderQueue.Transparent : (int)RenderQueue.Geometry;
        mat.SetFloat("_Metallic", materialName is "Steel" or "Dark" ? .55f : 0f);
        mat.SetFloat("_Smoothness", materialName is "Steel" or "Glass" ? .72f : .45f);
        mat.SetColor("_BaseColor", glass ? new Color(.22f, .52f, .56f, .32f) : Color.white);
        var baseTexture = Texture(materialName);
        Require(baseTexture || glass || materialName=="Light", "missing base colour for "+sourceName);
        mat.SetTexture("_BaseColorMap", baseTexture);
        if (materialName=="Light") mat.SetColor("_BaseColor", new Color(1f,.91f,.72f));
        var normal = Texture(materialName, "_N");
        if (normal) mat.SetTexture("_NormalMap", normal);
        var mask = Texture(materialName, "_Mask");
        if (mask)
        {
            mat.SetTexture("_MaskMap",mask);
            mat.SetFloat("_MetallicRemapMin",0);
            mat.SetFloat("_MetallicRemapMax",1);
            mat.SetFloat("_SmoothnessRemapMin",0);
            mat.SetFloat("_SmoothnessRemapMax",1);
        }
        if (mat.HasProperty("_NormalScale")) mat.SetFloat("_NormalScale", normal ? .65f : 1f);
        if (emission)
        {
            mat.SetColor("_EmissiveColor", new Color(1f, .78f, .35f) * (materialName == "Light" ? 98f : 3.2f));
            mat.SetColor("_EmissiveColorLDR", new Color(1f, .78f, .35f));
            mat.SetFloat("_EmissiveIntensity", materialName == "Light" ? 98f : 3.2f);
            mat.SetFloat("_UseEmissiveIntensity", 0f);
            if (mat.HasProperty("_EmissiveColorMap") && baseTexture) mat.SetTexture("_EmissiveColorMap", baseTexture);
        }
        HDMaterial.ValidateMaterial(mat);
        if (fresh) AssetDatabase.CreateAsset(mat, path); else EditorUtility.SetDirty(mat);
        return mat;
    }

    static void AddCollider(GameObject root, string name, Vector3 center, Vector3 size)
    {
        var go = new GameObject(name);
        go.transform.SetParent(root.transform, false);
        go.transform.localPosition = center;
        var box = go.AddComponent<BoxCollider>();
        box.size = size;
    }

    [MenuItem("ABQ/Landmarks/Bake Sol Mesa station")]
    public static void Bake()
    {
        PrepareMaps();
        EnsureFolder(MaterialRoot.TrimEnd('/'));
        EnsureFolder("Assets/Resources/Landmarks");
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Source);
        Require(asset, "missing imported Station.fbx");
        var root = (GameObject)PrefabUtility.InstantiatePrefab(asset);
        Require(root, "could not instantiate Station.fbx");
        root.name = "Sol Mesa station";
        try
        {
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            Require(renderers.Length > 0, "FBX has no renderers");
            var materials = new Dictionary<string, Material>(StringComparer.Ordinal);
            long triangles = 0;
            foreach (var renderer in renderers)
            {
                var slots = renderer.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                {
                    var sourceMaterial = slots[i];
                    var sourceName = renderer.name.StartsWith("SM_",StringComparison.Ordinal) ? renderer.name : sourceMaterial.name;
                    var canonicalName = Canonical(sourceName);
                    if (!materials.TryGetValue(canonicalName, out var mat))
                    {
                        mat = Material(sourceName);
                        materials.Add(canonicalName, mat);
                    }
                    var updated = renderer.sharedMaterials;
                    updated[i] = mat;
                    renderer.sharedMaterials = updated;
                }
                var filter = renderer.GetComponent<MeshFilter>();
                if (filter && filter.sharedMesh) triangles += (long)filter.sharedMesh.GetIndexCount(0) / 3;
                if (renderer is MeshRenderer meshRenderer) meshRenderer.shadowCastingMode = ShadowCastingMode.On;
            }
            // Coordinates in metres, relative to the forecourt. Keep the two
            // sliding leaves separate so their glass and contacts travel together.
            void Solid(string id,float x,float z,float width,float depth,float height,float bottom=.1f)
                => AddCollider(root,id,new Vector3(x,bottom+height*.5f,z),new Vector3(width,height,depth));
            Solid("COL_Sidewalk_Market",0,10.72f,25.5f,9.92f,.15f,-.045f);
            Solid("Condenser",12.46f,10.82f,1,2.4f,1.66f,0);
            Solid("Market roof",0,11.2f,24,8,.83f,3.83f);
            Solid("Rear wall",0,14.965f,24,.42f,3.8f);
            foreach(int side in new[]{-1,1})
            {
                Solid("Side wall",11.794f*side,11.2f,.42f,8,3.8f);
                Solid("Storefront",6.60f*side,7.264f,10.82f,.42f,3.8f);
                Solid("Slide"+(side<0?"L":"R"),.626f*side,7.608f,1.25f,.083f,2.51f);
                Solid("Vending machine",10.854f*side,6.745f,1.114f,.8f,1.7f);
                Solid("Fuel island",4*side,-4,1.44f,9.37f,1.15f,0);
                foreach(float z in new[]{-6.8f,-1.2f})Solid("Dispenser",4*side,z,1.14f,1.39f,1.37f,1.15f);
                foreach(float z in new[]{-5.51f,-2.49f})Solid("Canopy post",4*side,z,.53f,.58f,3.38f,1.15f);
            }
            Solid("Price pylon",-16,-12,3.8f,.85f,8,0);
            foreach(float x in new[]{-7.76f,2.4f,5.25f,8.1f})Solid("Gondola",x,10.82f,1,2.54f,1.58f);
            Solid("Checkout",-3.6f,9.9f,4.22f,1,1.05f);
            Solid("Coffee",-11,10.8f,.86f,4.32f,1.1f);
            Solid("Coolers",0,14.12f,22.8f,1.27f,2.65f);
            Solid("ATM",11.02f,9.12f,.86f,.94f,1.82f);
            Solid("Ice freezer",11.02f,11.62f,.98f,2.2f,1.85f);
            var saved = PrefabUtility.SaveAsPrefabAsset(root, Prefab, out bool success);
            Require(success && saved, "failed to save Resources prefab");
            AssetDatabase.SaveAssets();
            Inspect();
            Debug.Log($"ABQ SOL MESA BAKE complete: {renderers.Length} renderers, {triangles} triangles, {materials.Count} materials, prefab={Prefab}");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    public static void Inspect()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefab);
        Require(prefab, "prefab missing, run Bake first");
        var renderers = prefab.GetComponentsInChildren<Renderer>(true);
        var colliders = prefab.GetComponentsInChildren<Collider>(true);
        Require(renderers.Length >= 20, "unexpectedly low renderer count");
        Require(colliders.Count(c=>c.name=="Gondola")==4 && colliders.Count(c=>c.name=="Dispenser")==4 && colliders.Any(c=>c.name=="Checkout"), "station collision proxies missing");
        foreach(var renderer in renderers)
        {
            var mat=renderer.sharedMaterial;
            var expected="SM_"+Canonical(renderer.name);
            Require(mat && mat.name==expected && mat.shader.name=="HDRP/Lit","material mismatch on "+renderer.name);
            Require(mat.GetTexture("_BaseColorMap") || expected is "SM_Light" or "SM_Glass","white surface "+renderer.name);
        }
        var instance=UnityEngine.Object.Instantiate(prefab);
        try
        {
            var parts=instance.GetComponentsInChildren<Renderer>();
            foreach(var piece in parts.Where(t=>t.name is "SM_Market_Brick" or "SM_Grip0_Amber" or "SM_SlideL_Glass" or "SM_Mercado_Goods"))
                Debug.Log($"ABQ MESH {piece.name} {piece.bounds}");
            var glass=parts.Single(t=>t.name=="SM_SlideL_Glass").bounds;
            Require((glass.center-new Vector3(-.626f,1.373f,7.608f)).magnitude<.035f,"door position or FBX axes");
            Require(parts.Count(t=>t.name.StartsWith("SM_Grip") && t.name.EndsWith("_Amber"))==8,"dispenser grips");
        }
        finally { UnityEngine.Object.DestroyImmediate(instance); }
        Debug.Log($"ABQ SOL MESA CHECK passed: {renderers.Length} renderers, {colliders.Length} colliders");
    }
}
