using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace ABQ
{
    // Geometry, UV seams, display fixtures and contacts are authored together in
    // Blender. The baked prefab has no dependency on Blender or the source packet.
    public static class SportsBake
    {
        const string Art = "Assets/Art/BloodCargo/Sports";
        const string ResourcesFolder = "Assets/Resources/BloodCargo";
        const string Prefab = ResourcesFolder + "/Sports.prefab";

#pragma warning disable 0649 // Blender manifest populated by JsonUtility
        [Serializable] sealed class Surface
        {
            public string name, color, texture, normal;
            public float smooth, metal, glow;
            public bool reuse;
        }
        [Serializable] sealed class Part { public string name; public string[] materials; }
        [Serializable] sealed class Contact { public Vector3 pos, size; public string part; }
        [Serializable] sealed class Fixture { public Vector3 pos; public int kind; }
        [Serializable] sealed class Manifest
        {
            public Part[] items;
            public Surface[] materials;
            public Contact[] colliders;
            public Fixture[] lights;
        }
#pragma warning restore 0649

        static T Require<T>(string path) where T : UnityEngine.Object
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (!asset) throw new FileNotFoundException("Missing sports shop asset", path);
            return asset;
        }

        static Material BakeSurface(Surface source)
        {
            if (source.reuse)
                return Require<Material>("Assets/Art/SolMesa/Materials/SM_" + source.name + ".mat");

            string path = Art + "/GSD_" + source.name + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool fresh = !material;
            if (fresh) material = new Material(Shader.Find("HDRP/Lit"));
            material.name = "GSD_" + source.name;
            material.enableInstancing = true;
            if (!ColorUtility.TryParseHtmlString("#" + source.color, out Color tint))
                throw new InvalidDataException(source.name);

            Texture2D map = string.IsNullOrEmpty(source.texture) ? null : Require<Texture2D>("Assets/" + source.texture);
            Texture2D normal = string.IsNullOrEmpty(source.normal) ? null : Require<Texture2D>("Assets/" + source.normal);
            material.SetColor("_BaseColor", tint);
            material.SetTexture("_BaseColorMap", map);
            material.SetTexture("_NormalMap", normal);
            material.SetFloat("_NormalScale", .61f);
            material.SetFloat("_Metallic", source.metal);
            material.SetFloat("_Smoothness", source.smooth);
            if (source.glow > 0)
            {
                material.SetColor("_EmissiveColor", tint.linear * source.glow);
                material.SetColor("_EmissiveColorLDR", tint);
                material.SetFloat("_EmissiveIntensity", source.glow);
                material.SetFloat("_UseEmissiveIntensity", 0);
                if (map) material.SetTexture("_EmissiveColorMap", map);
            }
            HDMaterial.ValidateMaterial(material);
            if (fresh) AssetDatabase.CreateAsset(material, path);
            else EditorUtility.SetDirty(material);
            return material;
        }

        static Transform Child(Transform parent, string name, Vector3 position = default)
        {
            Transform child = new GameObject(name).transform;
            child.SetParent(parent, false);
            child.localPosition = position;
            return child;
        }

        // Each vertex represents a Blender corner, preserving the original hard
        // edges and planar UVs. Coordinates and winding are already Unity native.
        static Mesh BakeMesh(BinaryReader reader, Part part)
        {
            int count = reader.ReadInt32();
            var vertices = new Vector3[count];
            var uv = new Vector2[count];
            for (int i = 0; i < count; i++)
            {
                vertices[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                uv[i] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
            }
            string path = Art + "/" + part.name + ".asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool fresh = !mesh;
            if (fresh) mesh = new Mesh();
            else mesh.Clear();
            mesh.name = part.name;
            mesh.indexFormat = count > ushort.MaxValue ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.vertices = vertices;
            mesh.uv = uv;
            mesh.subMeshCount = part.materials.Length;
            for (int k = 0; k < mesh.subMeshCount; k++)
            {
                var indices = new int[reader.ReadInt32()];
                for (int j = 0; j < indices.Length; j++) indices[j] = reader.ReadInt32();
                mesh.SetTriangles(indices, k, false);
            }
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            if (fresh) AssetDatabase.CreateAsset(mesh, path);
            else EditorUtility.SetDirty(mesh);
            return mesh;
        }

        static void BakeLights(SportsDoors doors, Fixture[] fixtures)
        {
            Transform rails = Child(doors.transform, "Lighting");
            doors.lamps = new Light[fixtures.Length];
            doors.types = new byte[fixtures.Length];
            for (int i = 0; i < fixtures.Length; i++)
            {
                var source = fixtures[i];
                var node = Child(rails, "Luminaire " + i, source.pos);
                node.localRotation = Quaternion.Euler(90, 0, 0);
                var lamp = node.gameObject.AddComponent<Light>();
                lamp.enabled = false;
                lamp.type = LightType.Spot;
                if (!lamp.TryGetComponent<HDAdditionalLightData>(out var hd))
                    hd = node.gameObject.AddComponent<HDAdditionalLightData>();
                hd.EnableShadows(false);
                lamp.lightUnit = LightUnit.Candela;
                lamp.spotAngle = 128;
                lamp.innerSpotAngle = 92;
                lamp.shapeRadius = .26f;
                lamp.color = source.kind == 0 ? new Color(1, .934f, .853f) : new Color(.92f, .959f, 1);
                lamp.range = source.kind == 0 ? 9.18f : source.kind == 1 ? 7.5f : 15;
                doors.lamps[i] = lamp;
                doors.types[i] = (byte)source.kind;
            }
        }

        [MenuItem("ABQ/Blood Cargo/Bake sports store")]
        public static void Run()
        {
            string source = Path.GetFullPath(Path.Combine(Application.dataPath, "../../SourceArt/BloodCargo/Sports"));
            var data = JsonUtility.FromJson<Manifest>(File.ReadAllText(Path.Combine(source, "Retail.json")));
            if (!AssetDatabase.IsValidFolder(ResourcesFolder))
                AssetDatabase.CreateFolder("Assets/Resources", "BloodCargo");

            var surfaces = new Dictionary<string, Material>();
            foreach (Surface material in data.materials) surfaces.Add(material.name, BakeSurface(material));
            var root = new GameObject("Sports");
            try
            {
                var doors = root.AddComponent<SportsDoors>();
                doors.left = Child(root.transform, "LeftLeaf");
                doors.right = Child(root.transform, "RightLeaf");
                var selectedBat = Child(root.transform, "SelectedBat", new Vector3(9.58f, 1.14f, 14.18f));
                selectedBat.localRotation = Quaternion.Euler(0, 0, -90);
                Transform ParentFor(string name) =>
                    name.StartsWith("Left", StringComparison.Ordinal) ? doors.left :
                    name.StartsWith("Right", StringComparison.Ordinal) ? doors.right : root.transform;

                var close = new List<Renderer>();
                var medium = new List<Renderer>();
                var far = new List<Renderer>();
                using (var file = File.OpenRead(Path.Combine(source, "Retail.mesh.gz")))
                using (var stream = new GZipStream(file, CompressionMode.Decompress))
                using (var reader = new BinaryReader(stream))
                {
                    foreach (Part part in data.items)
                    {
                        var obj = Child(ParentFor(part.name), part.name).gameObject;
                        obj.AddComponent<MeshFilter>().sharedMesh = BakeMesh(reader, part);
                        var renderer = obj.AddComponent<MeshRenderer>();
                        renderer.sharedMaterials = Array.ConvertAll(part.materials, name => surfaces[name]);
                        if (part.name.EndsWith("Glass", StringComparison.Ordinal))
                            renderer.shadowCastingMode = ShadowCastingMode.Off;
                        close.Add(renderer);
                        if (part.name is "Gear" or "Diamond" or "Till" or "Inside" or "Inside Glass") continue;
                        medium.Add(renderer);
                        if (part.name is "Shell" or "Shell Glass" or "Lot") far.Add(renderer);
                    }
                }
                // Omit shelves at a distance, then window dressings and small yard details.
                var lod = root.AddComponent<LODGroup>();
                lod.SetLODs(new[]
                {
                    new LOD(.39f, close.ToArray()),
                    new LOD(.16f, medium.ToArray()),
                    new LOD(.001f, far.ToArray())
                });
                lod.RecalculateBounds();
                var contacts = Child(root.transform, "Contacts");
                foreach (Contact c in data.colliders)
                {
                    var parent = string.IsNullOrEmpty(c.part) ? contacts : ParentFor(c.part);
                    var box = parent.gameObject.AddComponent<BoxCollider>();
                    box.center = c.pos;
                    box.size = c.size;
                }
                BakeLights(doors, data.lights);
                PrefabUtility.SaveAsPrefabAsset(root, Prefab, out bool ok);
                if (!ok) throw new IOException("Could not save " + Prefab);
                AssetDatabase.SaveAssets();
                Debug.Log($"GSD baked {data.items.Length} renderers, {data.colliders.Length} contacts, {data.lights.Length} lights.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
