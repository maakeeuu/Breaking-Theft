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

    static Material Material(string materialName)
    {
        if (string.IsNullOrEmpty(materialName)) materialName = "Asphalt";
        if (materialName.StartsWith("SM_", StringComparison.Ordinal)) materialName = materialName.Substring(3);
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
        if (baseTexture) mat.SetTexture("_BaseColorMap", baseTexture);
        var normal = Texture(materialName, "_N");
        if (normal) mat.SetTexture("_NormalMap", normal);
        var mask = Texture(materialName, "_Mask");
        if (mask) mat.SetTexture("_MaskMap", mask);
        if (mat.HasProperty("_NormalScale")) mat.SetFloat("_NormalScale", normal ? .65f : 1f);
        if (emission)
        {
            mat.SetColor("_EmissiveColor", new Color(1f, .78f, .35f) * (materialName == "Light" ? 8f : 1.15f));
            mat.SetColor("_EmissiveColorLDR", new Color(1f, .78f, .35f));
            mat.SetFloat("_EmissiveIntensity", materialName == "Light" ? 8f : 1.15f);
            mat.SetFloat("_UseEmissiveIntensity", 0f);
            if (mat.HasProperty("_EmissiveColorMap") && baseTexture) mat.SetTexture("_EmissiveColorMap", baseTexture);
        }
        HDMaterial.ValidateMaterial(mat);
        if (fresh) AssetDatabase.CreateAsset(mat, path); else EditorUtility.SetDirty(mat);
        return mat;
    }

    static void AddCollider(GameObject root, string name, Vector3 center, Vector3 size)
    {
        var go = new GameObject(name + " collider");
        go.transform.SetParent(root.transform, false);
        go.transform.localPosition = center;
        var box = go.AddComponent<BoxCollider>();
        box.size = size;
    }

    [MenuItem("ABQ/Landmarks/Bake Sol Mesa station")]
    public static void Bake()
    {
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
                    var sourceName = sourceMaterial ? sourceMaterial.name : "Asphalt";
                    if (!materials.TryGetValue(sourceName, out var mat))
                    {
                        mat = Material(sourceName);
                        materials.Add(sourceName, mat);
                    }
                    var updated = renderer.sharedMaterials;
                    updated[i] = mat;
                    renderer.sharedMaterials = updated;
                }
                var filter = renderer.GetComponent<MeshFilter>();
                if (filter && filter.sharedMesh) triangles += (long)filter.sharedMesh.GetIndexCount(0) / 3;
                if (renderer is MeshRenderer meshRenderer) meshRenderer.shadowCastingMode = ShadowCastingMode.On;
            }
            // These compact proxies keep the detailed authored mesh readable
            // while providing usable collision for the shop, pylon, islands
            // and pump bodies. The forecourt itself stays walkable.
            AddCollider(root, "Store", new Vector3(0, 3.2f, 11.2f), new Vector3(23f, 6.4f, 10.5f));
            AddCollider(root, "Price pylon", new Vector3(-16f, 4.0f, -12f), new Vector3(3.35f, 8.0f, .85f));
            AddCollider(root, "West fuel island", new Vector3(-4f, .46f, -4f), new Vector3(1.35f, .9f, 9.0f));
            AddCollider(root, "East fuel island", new Vector3(4f, .46f, -4f), new Vector3(1.35f, .9f, 9.0f));
            var saved = PrefabUtility.SaveAsPrefabAsset(root, Prefab, out bool success);
            Require(success && saved, "failed to save Resources prefab");
            AssetDatabase.SaveAssets();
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
        Require(colliders.Length >= 4, "station collision proxies missing");
        Debug.Log($"ABQ SOL MESA CHECK passed: {renderers.Length} renderers, {colliders.Length} colliders");
    }
}
