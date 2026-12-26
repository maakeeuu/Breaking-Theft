#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ABQ
{
    // Screen-accurate material palette for the A1A Car Wash exterior/interior.
    // Run once from Unity: ABQ > Car Wash > Create Material Palette.
    internal static class CarWashReferencePalette
    {
        const string MaterialRoot = "Assets/Art/CarWash/Materials";
        const string TextureRoot = "Assets/Art/CarWash/Textures";
        const int Resolution = 128;

        [MenuItem("ABQ/Car Wash/Create Reference Material Palette")]
        static void CreatePalette()
        {
            EnsureFolder("Assets/Art", "CarWash");
            EnsureFolder("Assets/Art/CarWash", "Materials");
            EnsureFolder("Assets/Art/CarWash", "Textures");

            // Screen-era palette, not modern Mister Car Wash branding.
            var roof = Make("CarWash_RoofShingle", new Color(.14f, .085f, .055f), .02f, .30f, .68f, 3f, 3f);
            var stucco = Make("CarWash_Stucco", new Color(.76f, .72f, .64f), 0f, .27f, .38f, 2f, 2f);
            var canopy = Make("CarWash_CanopyBlueGray", new Color(.075f, .17f, .22f), .42f, .48f, .42f, 2f, 2f);
            var upperGlass = Make("CarWash_UpperGlassCurved", new Color(.055f, .125f, .16f), .02f, .86f, .14f, 1f, 1f);
            var lowerGlass = Make("CarWash_LowerGlazing", new Color(.028f, .072f, .085f), .02f, .72f, .10f, 1f, 1f);
            var serviceMetal = Make("CarWash_ServiceMetal", new Color(.24f, .26f, .24f), .62f, .38f, .34f, 2f, 2f);
            var tunnelConcrete = Make("CarWash_TunnelConcrete", new Color(.32f, .33f, .31f), 0f, .30f, .34f, 2f, 2f);
            var asphalt = Make("CarWash_Asphalt", new Color(.060f, .066f, .062f), 0f, .18f, .30f, 3f, 3f);
            var concrete = Make("CarWash_Concrete", new Color(.34f, .34f, .31f), 0f, .24f, .34f, 2f, 2f);
            var lettering = Make("CarWash_RooftopLettering", new Color(.025f, .18f, .30f), .12f, .50f, .22f, 1f, 1f);
            var sign = Make("CarWash_A1A_Signage", new Color(.025f, .18f, .30f), .08f, .48f, .22f, 1f, 1f);

            // Screen-led interior: vivid blue reception/counters, white-gray slatwall,
            // circular blue A1A emblem, red-white Weekend Special, and merchandise accents.
            var slatwall = Make("CarWash_InteriorSlatwall", new Color(.78f, .80f, .78f), 0f, .34f, .28f, 2f, 2f);
            var blueCounter = Make("CarWash_InteriorBlueCounter", new Color(.025f, .18f, .55f), .10f, .46f, .20f, 1f, 1f);
            var roundEmblem = Make("CarWash_A1A_RoundEmblem", new Color(.025f, .20f, .48f), .08f, .50f, .16f, 1f, 1f);
            var specialRed = Make("CarWash_WeekendSpecialRed", new Color(.68f, .035f, .025f), .08f, .42f, .16f, 1f, 1f);
            var specialWhite = Make("CarWash_WeekendSpecialWhite", new Color(.90f, .90f, .84f), .02f, .38f, .12f, 1f, 1f);
            var merchandise = Make("CarWash_MerchandiseAccent", new Color(.84f, .62f, .12f), .04f, .38f, .18f, 1f, 1f);
            var register = Make("CarWash_RegisterGray", new Color(.42f, .44f, .43f), .12f, .42f, .14f, 1f, 1f);
            var handles = Make("CarWash_HandleWhiteGray", new Color(.72f, .74f, .72f), .08f, .38f, .12f, 1f, 1f);
            var wainscot = Make("CarWash_WainscotBrown", new Color(.18f, .10f, .065f), .03f, .32f, .16f, 2f, 2f);
            var trim = Make("CarWash_TrimBeige", new Color(.64f, .55f, .43f), .02f, .30f, .12f, 1f, 1f);
            var packaging = Make("CarWash_MerchPackagingGloss", new Color(.10f, .24f, .38f), .05f, .62f, .10f, 1f, 1f);
            var lowerWhiteBand = Make("CarWash_LowerWhiteBand", new Color(.88f, .87f, .82f), 0f, .32f, .18f, 2f, 2f);
            var redCanopyPaint = Make("CarWash_RedCanopyPaint", new Color(.55f, .025f, .02f), .10f, .46f, .20f, 2f, 2f);
            var metalFrames = Make("CarWash_MetalFrames", new Color(.22f, .25f, .25f), .65f, .42f, .15f, 2f, 2f);
            var archedGlass = Make("CarWash_ArchedGlass", new Color(.04f, .12f, .15f), .02f, .82f, .12f, 1f, 1f);

            SetTransparent(upperGlass);
            SetTransparent(archedGlass);
            SetTransparent(lowerGlass);
            SetEmission(lettering, new Color(.008f, .045f, .08f), .18f);
            SetEmission(sign, new Color(.008f, .045f, .08f), .18f);
            SetEmission(roundEmblem, new Color(.004f, .035f, .12f), .16f);

            foreach (var material in new[]
            {
                roof, stucco, canopy, upperGlass, lowerGlass, serviceMetal,
                tunnelConcrete, asphalt, concrete, lettering, sign, slatwall,
                blueCounter, roundEmblem, specialRed, specialWhite, merchandise,
                register, handles, wainscot, trim, packaging,
                lowerWhiteBand, redCanopyPaint, metalFrames, archedGlass
            }) EditorUtility.SetDirty(material);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("ABQ screen-accurate car wash palette created: " + MaterialRoot);
        }

        static void SetTransparent(Material material)
        {
            if (material.HasProperty("_SurfaceType")) material.SetFloat("_SurfaceType", 1f);
            if (material.HasProperty("_BlendMode")) material.SetFloat("_BlendMode", 0f);
            if (material.HasProperty("_AlphaCutoffEnable")) material.SetFloat("_AlphaCutoffEnable", 0f);
            if (material.HasProperty("_TransparentSortPriority")) material.SetFloat("_TransparentSortPriority", 0f);
        }

        static void SetEmission(Material material, Color color, float intensity)
        {
            if (!material.HasProperty("_EmissiveColor")) return;
            material.SetColor("_EmissiveColor", color);
            if (material.HasProperty("_EmissiveIntensity")) material.SetFloat("_EmissiveIntensity", intensity);
        }

        static Material Make(string name, Color color, float metallic, float smoothness,
            float normalScale, float tileX, float tileY)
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
            if (material.HasProperty("_BaseColorMap_ST"))
                material.SetVector("_BaseColorMap_ST", new Vector4(tileX, tileY, 0f, 0f));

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
            int seed = StableHash(name);
            for (int y = 0; y < Resolution; y++)
            for (int x = 0; x < Resolution; x++)
            {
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

            image.SetPixels32(pixels);
            image.Apply(true, true);
            string absolute = Path.Combine(Directory.GetParent(Application.dataPath).FullName, path);
            File.WriteAllBytes(absolute, image.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(image);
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
