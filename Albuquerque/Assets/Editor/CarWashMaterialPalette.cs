#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ABQ
{
    // Deterministic, license-clean palette generator for the A1A Car Wash slice.
    // Run once from Unity: ABQ > Car Wash > Create Material Palette.
    internal static class CarWashMaterialPalette
    {
        const string MaterialRoot = "Assets/Art/CarWash/Materials";
        const string TextureRoot = "Assets/Art/CarWash/Textures";
        const int Resolution = 128;

        [MenuItem("ABQ/Car Wash/Create Material Palette")]
        static void CreatePalette()
        {
            EnsureFolder("Assets/Art", "CarWash");
            EnsureFolder("Assets/Art/CarWash", "Materials");
            EnsureFolder("Assets/Art/CarWash", "Textures");

            var roof = Make("CarWash_Roof", new Color(.16f, .105f, .075f), .05f, .32f, .65f, 3f, 3f);
            var stucco = Make("CarWash_Stucco", new Color(.78f, .74f, .66f), 0f, .28f, .38f, 2f, 2f);
            var metal = Make("CarWash_PaintedMetal", new Color(.055f, .14f, .21f), .55f, .55f, .48f, 2f, 2f);
            var glass = Make("CarWash_Glass", new Color(.025f, .095f, .14f), 0f, .86f, .22f, 1f, 1f);
            var asphalt = Make("CarWash_Asphalt", new Color(.075f, .085f, .085f), 0f, .20f, .28f, 3f, 3f);
            var concrete = Make("CarWash_Concrete", new Color(.38f, .37f, .34f), 0f, .25f, .35f, 2f, 2f);
            var sign = Make("CarWash_A1A_Signage", new Color(.72f, .035f, .02f), .10f, .50f, .30f, 1f, 1f);

            if (glass.HasProperty("_SurfaceType")) glass.SetFloat("_SurfaceType", 1f);
            if (glass.HasProperty("_BlendMode")) glass.SetFloat("_BlendMode", 0f);
            if (glass.HasProperty("_AlphaCutoffEnable")) glass.SetFloat("_AlphaCutoffEnable", 0f);
            if (sign.HasProperty("_EmissiveColor"))
            {
                sign.SetColor("_EmissiveColor", new Color(.025f, .002f, .001f));
                if (sign.HasProperty("_EmissiveIntensity")) sign.SetFloat("_EmissiveIntensity", .35f);
            }

            EditorUtility.SetDirty(roof);
            EditorUtility.SetDirty(stucco);
            EditorUtility.SetDirty(metal);
            EditorUtility.SetDirty(glass);
            EditorUtility.SetDirty(asphalt);
            EditorUtility.SetDirty(concrete);
            EditorUtility.SetDirty(sign);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("ABQ car wash material palette created: " + MaterialRoot);
        }

        static Material Make(string name, Color color, float metallic, float smoothness, float normalScale, float tileX, float tileY)
        {
            string path = MaterialRoot + "/" + name + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing) return existing;

            string stem = name.Replace("CarWash_", "").ToLowerInvariant();
            var albedo = Texture(stem + "_albedo", color, false);
            var normal = Texture(stem + "_normal", color, true);
            var shader = Shader.Find("HDRP/Lit") ?? Shader.Find("Lit") ?? Shader.Find("Standard");
            var material = new Material(shader) { name = name };
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
            if (material.HasProperty("_BaseColorMap")) material.SetTexture("_BaseColorMap", albedo);
            if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", albedo);
            if (material.HasProperty("_NormalMap")) material.SetTexture("_NormalMap", normal);
            if (material.HasProperty("_BumpMap")) material.SetTexture("_BumpMap", normal);
            if (material.HasProperty("_NormalScale")) material.SetFloat("_NormalScale", normalScale);
            if (material.HasProperty("_BumpScale")) material.SetFloat("_BumpScale", normalScale);
            material.mainTextureScale = new Vector2(tileX, tileY);
            if (material.HasProperty("_BaseColorMap_ST")) material.SetVector("_BaseColorMap_ST", new Vector4(tileX, tileY, 0f, 0f));
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static Texture2D Texture(string name, Color baseColor, bool normal)
        {
            string path = TextureRoot + "/" + name + ".png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing) return existing;

            var image = new Texture2D(Resolution, Resolution, TextureFormat.RGBA32, true, normal);
            image.name = name;
            var pixels = new Color32[Resolution * Resolution];
            for (int y = 0; y < Resolution; y++)
            for (int x = 0; x < Resolution; x++)
            {
                int seed = StableHash(name);
                float n = Noise(x, y, seed);
                if (normal)
                {
                    float dx = .5f + (n - .5f) * .12f;
                    float dy = .5f + (Noise(x + 13, y + 7, seed) - .5f) * .12f;
                    pixels[y * Resolution + x] = new Color(dx, dy, 1f, 1f);
                }
                else
                {
                    float shade = .86f + n * .20f;
                    pixels[y * Resolution + x] = new Color(
                        Mathf.Clamp01(baseColor.r * shade),
                        Mathf.Clamp01(baseColor.g * shade),
                        Mathf.Clamp01(baseColor.b * shade), 1f);
                }
            }
            try
            {
                image.SetPixels32(pixels);
                // EncodeToPNG reads CPU pixels; retain them until the PNG is written.
                image.Apply(true, false);
                var png = image.EncodeToPNG();
                if (png == null || png.Length == 0) throw new InvalidDataException("Car wash texture encoding failed: " + name);
                File.WriteAllBytes(path, png);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(image);
            }
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                importer.sRGBTexture = !normal;
                importer.mipmapEnabled = true;
                importer.filterMode = FilterMode.Trilinear;
                importer.anisoLevel = 4;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static int StableHash(string value)
        {
            unchecked
            {
                int hash = 17;
                for (int i = 0; i < value.Length; i++) hash = hash * 31 + value[i];
                return hash;
            }
        }

        static float Noise(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 69069);
                h = (h ^ (h >> 13)) * 1274126177u;
                return (h ^ (h >> 16)) / 4294967295f;
            }
        }

        static void EnsureFolder(string parent, string child)
        {
            string path = parent + "/" + child;
            if (!AssetDatabase.IsValidFolder(path)) AssetDatabase.CreateFolder(parent, child);
        }
    }
}
#endif
