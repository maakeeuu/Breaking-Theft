using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace ABQ
{
    // One copy per authored mesh/LOD. All positions, headings, contact volumes
    // and triangles come from Blender via ExportYard.py, in Unity coordinates.
    public static class SalvageBake
    {
        const string Art = "Assets/Art/BloodCargo/Salvage/";
        const string Textures = "Assets/World/Piermont/";
        const string Output = "Assets/Resources/BloodCargo";
        const string Destination = Output + "/Salvage.prefab";

        readonly struct Contact
        {
            public readonly Vector3 Centre, Size;
            public readonly float Yaw;
            public Contact(BinaryReader r)
            {
                Centre = ReadPoint(r);
                Size = ReadPoint(r);
                Yaw = r.ReadSingle();
            }
        }

        sealed class Module
        {
            public string name;
            public Mesh[] levels;
            public Material material;
            public Contact[] contacts;
            public float size;
        }

        static Vector3 ReadPoint(BinaryReader r) => new(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());

        static Texture2D Texture(string file)
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(file);
            if (!texture) throw new FileNotFoundException("Missing salvage texture", file);
            return texture;
        }

        static Material Surface(string name, bool metal)
        {
            string path = Art + name + ".mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool fresh = !m;
            if (fresh) m = new Material(Shader.Find("HDRP/Lit")) { name = name };
            m.enableInstancing = true;
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_DoubleSidedEnable", metal ? 1 : 0);
            m.SetFloat("_DoubleSidedNormalMode", 0);
            m.SetFloat("_NormalScale", .65f);
            if (metal)
            {
                m.SetTexture("_BaseColorMap", Texture(Art + "SalvagePaint.jpg"));
                m.SetTexture("_NormalMap", Texture(Art + "SalvagePaint_Normal.png"));
                m.SetTexture("_MaskMap", Texture(Art + "SalvagePaint_Mask.png"));
                m.SetFloat("_MetallicRemapMin", 0);
                m.SetFloat("_MetallicRemapMax", 1);
                m.SetFloat("_SmoothnessRemapMin", 0);
                m.SetFloat("_SmoothnessRemapMax", 1);
                m.SetFloat("_AORemapMin", 0);
                m.SetFloat("_AORemapMax", 1);
            }
            else
            {
                bool sand = name == "Sand";
                string source = Textures + (sand ? "gravelly_sand_" : "gravel_floor_");
                m.SetTexture("_BaseColorMap", Texture(source + "diff_2k.jpg"));
                m.SetTexture("_NormalMap", Texture(source + "nor_gl_2k.jpg"));
                m.SetFloat("_Smoothness", .21f);
                m.SetFloat("_Metallic", 0);
                if (sand)
                {
                    // Material UVs tile across the lot. The detail map is a
                    // single UV0 pass in register with the vehicle tracks.
                    m.SetTextureScale("_BaseColorMap", new Vector2(31, 25));
                    m.SetTexture("_DetailMap", Texture(Art + "YardWear_Mask.png"));
                    m.SetTextureScale("_DetailMap", Vector2.one);
                    m.SetFloat("_LinkDetailsWithBase", 0);
                    m.SetFloat("_UVDetail", 0);
                    m.SetVector("_UVDetailsMappingMask", new Vector4(1, 0, 0, 0));
                    m.SetFloat("_DetailAlbedoScale", .52f);
                    m.SetFloat("_DetailNormalScale", 0);
                    m.SetFloat("_DetailSmoothnessScale", 0);
                }
            }
            HDMaterial.ValidateMaterial(m);
            if (name == "Sand") m.EnableKeyword("_DETAIL_MAP");
            if (fresh) AssetDatabase.CreateAsset(m, path);
            else EditorUtility.SetDirty(m);
            return m;
        }

        static Mesh ReadMesh(BinaryReader reader, string name)
        {
            int n = reader.ReadInt32(), indexCount = reader.ReadInt32();
            if (n < 3 || indexCount < 3 || indexCount % 3 != 0)
                throw new InvalidDataException("Invalid topology in " + name);
            var positions = new Vector3[n];
            var normals = new Vector3[n];
            var uv = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                positions[i] = ReadPoint(reader);
                normals[i] = ReadPoint(reader);
                uv[i] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
            }
            int[] indices = new int[indexCount];
            var bytes = reader.ReadBytes(checked(4 * indexCount));
            if (bytes.Length != 4 * indexCount) throw new EndOfStreamException(name);
            Buffer.BlockCopy(bytes, 0, indices, 0, bytes.Length);
            string path = Art + name + ".asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool fresh = !mesh;
            if (fresh) mesh = new Mesh { name = name };
            else mesh.Clear();
            mesh.indexFormat = n > ushort.MaxValue ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.vertices = positions;
            mesh.normals = normals;
            mesh.uv = uv;
            mesh.SetTriangles(indices, 0, false);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            if (fresh) AssetDatabase.CreateAsset(mesh, path);
            else EditorUtility.SetDirty(mesh);
            return mesh;
        }

        static Module ReadModule(BinaryReader reader, Material[] surfaces)
        {
            int length = reader.ReadInt32();
            if (length <= 0 || length > 128) throw new InvalidDataException("Bad salvage module name");
            var part = new Module
            {
                name = Encoding.ASCII.GetString(reader.ReadBytes(length)),
                material = surfaces[reader.ReadInt32()],
                levels = new Mesh[reader.ReadInt32()],
                size = reader.ReadSingle(),
                contacts = new Contact[reader.ReadInt32()]
            };
            if (part.levels.Length is < 1 or > 3 || part.size <= 0 ||
                part.name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                throw new InvalidDataException("Invalid salvage module " + part.name);
            for (int i = 0; i < part.contacts.Length; i++) part.contacts[i] = new Contact(reader);
            for (int i = 0; i < part.levels.Length; i++)
                part.levels[i] = ReadMesh(reader, part.name + "_LOD" + i);
            return part;
        }

        static GameObject Child(Transform parent, string name)
        {
            var child = new GameObject(name) { layer = 0 };
            child.transform.SetParent(parent, false);
            return child;
        }

        static void SetDetail(Transform group, Module part)
        {
            // At a 60-degree vertical FOV. A zoom automatically keeps the fine
            // meshes longer. Ground is continuous out to the camera far plane.
            bool ground = part.name == "Runout";
            bool loose = part.name.StartsWith("Loose", StringComparison.Ordinal);
            bool sage = part.name.StartsWith("Sage", StringComparison.Ordinal);
            bool heap = part.name.StartsWith("Scrap", StringComparison.Ordinal) ||
                        part.name.StartsWith("Overflow", StringComparison.Ordinal);
            float near = heap ? 29 : Mathf.Max(25, part.size * 3);
            float mid = Mathf.Max(77, near * 2.45f);
            float far = loose ? 65 : sage ? 95 : Mathf.Max(340, part.size * 145);
            var levels = new LOD[part.levels.Length];
            float previous = 1;
            for (int i = 0; i < levels.Length; i++)
            {
                var node = Child(group, "LOD" + i);
                node.AddComponent<MeshFilter>().sharedMesh = part.levels[i];
                var renderer = node.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = part.material;
                renderer.shadowCastingMode = ground || loose ? ShadowCastingMode.Off : ShadowCastingMode.On;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                if (ground) return;
                float distance = i == levels.Length - 1 ? far : i == 0 ? near : mid;
                float threshold = Mathf.Min(previous * .85f, part.size * .8660254f / distance);
                // Fraction of this LOD span, not the whole object's screen size.
                float fade = Mathf.Min(.24f, threshold * .135f / (previous - threshold));
                levels[i] = new LOD(threshold, new Renderer[] { renderer }) { fadeTransitionWidth = fade };
                previous = threshold;
            }
            var lod = group.gameObject.AddComponent<LODGroup>();
            lod.fadeMode = LODFadeMode.CrossFade;
            lod.animateCrossFading = false;
            lod.SetLODs(levels);
            lod.RecalculateBounds();
            lod.size = part.size;
        }

        static int Place(Transform root, int index, BinaryReader reader, Module[] parts)
        {
            Module part = parts[reader.ReadInt32()];
            var instance = Child(root, part.name + " " + index);
            var t = instance.transform;
            t.localPosition = ReadPoint(reader);
            t.localRotation = Quaternion.Euler(0, reader.ReadSingle(), 0);
            t.localScale = Vector3.one * reader.ReadSingle();
            SetDetail(t, part);
            int k = 0;
            foreach (var src in part.contacts)
            {
                if (Mathf.Abs(src.Yaw) < .001f)
                {
                    var collider = instance.AddComponent<BoxCollider>();
                    collider.center = src.Centre;
                    collider.size = src.Size;
                }
                else
                {
                    var rotated = Child(t, "Contact " + k);
                    rotated.transform.localPosition = src.Centre;
                    rotated.transform.localRotation = Quaternion.Euler(0, src.Yaw, 0);
                    rotated.AddComponent<BoxCollider>().size = src.Size;
                }
                k++;
            }
            return k;
        }

        [MenuItem("ABQ/Blood Cargo/Bake South Valley")]
        public static void Run()
        {
            string source = Path.GetFullPath(Path.Combine(Application.dataPath,
                "../../SourceArt/BloodCargo/Salvage/Yard.mesh.gz"));
            using var file = File.OpenRead(source);
            using var stream = new GZipStream(file, CompressionMode.Decompress);
            using var buffer = new BufferedStream(stream, 131072);
            using var reader = new BinaryReader(buffer);
            if (Encoding.ASCII.GetString(reader.ReadBytes(4)) != "SVY1")
                throw new InvalidDataException("Expected a Blender SVY1 packet");
            int count = reader.ReadInt32(), instances = reader.ReadInt32();
            if (count < 1 || instances < count) throw new InvalidDataException("Empty salvage lot");
            if (!AssetDatabase.IsValidFolder(Output)) AssetDatabase.CreateFolder("Assets/Resources", "BloodCargo");
            var materials = new[] { Surface("SalvagePaint", true), Surface("Sand", false), Surface("Gravel", false) };
            var modules = new Module[count];
            for (int i = 0; i < count; i++) modules[i] = ReadModule(reader, materials);
            var root = new GameObject("Salvage");
            int contacts = 0;
            try
            {
                for (int i = 0; i < instances; i++) contacts += Place(root.transform, i, reader, modules);
                if (buffer.ReadByte() != -1) throw new InvalidDataException("Unexpected salvage packet tail");
                PrefabUtility.SaveAsPrefabAsset(root, Destination, out bool ok);
                if (!ok) throw new IOException("Cannot bake " + Destination);
                AssetDatabase.SaveAssets();
                Debug.Log($"ABQ SALVAGE BAKE PASS modules={count} instances={instances} contacts={contacts}");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
