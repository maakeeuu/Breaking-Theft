using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Build-copy only. Splitting disjoint geometry lets Unity frustum-cull each group for
// each camera and shadow pass. There is deliberately no runtime visibility state.
[BuildCallbackVersion(7)]
public sealed class StreetFoliageBuild : IProcessSceneWithReport
{
    const string ScenePath = "Assets/WhiteResidence.unity";
    const string Archive = "Assets/Art/WhiteHouse.abq";
    const string Batch = "Street__FtLeaf2";
    const string Seats = "LnChestnut";
    // Unity's static batching postprocessor runs at order 0. Keep native batching
    // and its per-renderer culling; the replacement meshes are readable at build time.
    public int callbackOrder => -200;

    public void OnProcessScene(Scene scene, BuildReport report)
    {
        if (report == null || !BuildPipeline.isBuildingPlayer || scene.path != ScenePath ||
            report.summary.platform != BuildTarget.StandaloneWindows64) return;
        // A/B builds: change the symbol and use a clean player build for both sides.
#if ABQ_ORIGINAL_LEAF_BATCH
        Debug.Log("ABQ foliage: original batch (A/B control).");
#else
        Partition(scene, false, Batch);
#if ABQ_ORIGINAL_EXTRA_LEAF_BATCH
        Debug.Log("ABQ foliage: original additional batches (A/B control).");
#else
        if (HasArg("-abqOriginalExtraLeafBatch"))
            Debug.Log("ABQ foliage: original additional batches (A/B control).");
        else
        {
            Partition(scene, false, "Street__FtLeaf0");
            Partition(scene, false, "Street__FtLeaf1");
            Partition(scene, false, "Street__FtLeaf3");
            Partition(scene, false, "Street__FtLeaf4");
            Partition(scene, false, "Street__FtShade");
        }
#endif
        if (HasArg("-abqOriginalBackyardBatch"))
            Debug.Log("ABQ foliage: original backyard batches (A/B control).");
        else
        {
            Partition(scene, false, "Backyard__YBrush");
            Partition(scene, false, "Backyard__YGreen");
            Partition(scene, false, "Backyard__YLime");
            Partition(scene, false, "Backyard__YOlive");
        }
#endif
#if ABQ_ORIGINAL_INTERIOR_BATCH
        Debug.Log("ABQ upholstery: original batch (A/B control).");
#else
        Partition(scene, true, Seats);
        if (HasArg("-abqOriginalExtraInteriorBatch"))
            Debug.Log("ABQ upholstery: original piping batch (A/B control).");
        else
        {
            Partition(scene, true, "LnPiping");
            Partition(scene, false, "Milk");
            Partition(scene, false, "Brass");
            Partition(scene, false, "Leaf");
            Partition(scene, false, "Oak");
            Partition(scene, false, "Pecan");
            Partition(scene, false, "Jade");
            Partition(scene, false, "Charcoal");
            Partition(scene, false, "Tip");
            Partition(scene, false, "Sage");
            Partition(scene, false, "Cotton");
            Partition(scene, false, "Woven");
            Partition(scene, false, "LnWalnut");
            Partition(scene, false, "LnChili");
        }
#endif
    }

    // Editor build command-line switches are separate from player preferences.
    static bool HasArg(string flag) => Array.IndexOf(Environment.GetCommandLineArgs(), flag) >= 0;

    static void Partition(Scene scene, bool seats, string batch)
    {
        string skipped = TryPartition(scene, seats, batch);
        if (skipped != null) Debug.Log((seats ? "ABQ upholstery" : "ABQ foliage") + ": original batch retained: " + skipped);
    }

    // Verified against the checked-in source archive. The first cut for Leaf1
    // is moved just 5mm because -16 crossed two real triangles there.
    // Attribute streams and exact per-group counts below are still checked on
    // the imported Unity mesh before any renderer is replaced.
    static (int vertices, int triangles, int[] groups, float firstCut, string material) Definition(bool seats, string batch, bool revised = false)
    {
        if (seats && batch == Seats) return (76280, 140184, new[] { 48524, 91660 }, .07f, "LnChestnut");
        if (!seats && revised)
            return batch switch
            {
                "Street__FtLeaf0" => (37356, 18678, new[] { 1786, 10680, 2196, 2706, 1026, 284 }, -16f, "FtLeaf0"),
                "Street__FtLeaf1" => (74564, 37282, new[] { 4124, 13086, 5898, 8158, 3950, 2066 }, -15.995f, "FtLeaf1"),
                Batch => (65684, 32842, new[] { 3936, 7478, 5996, 8570, 4256, 2606 }, -16f, "FtLeaf2"),
                "Street__FtLeaf3" => (25704, 12852, new[] { 1678, 230, 2886, 4256, 2280, 1522 }, -16f, "FtLeaf3"),
                "Street__FtLeaf4" => (10308, 5154, new[] { 268, 2518, 1088, 542, 280, 458 }, -16f, "FtLeaf4"),
                _ => throw new System.ArgumentException("Unknown revised street foliage batch", nameof(batch))
            };

        return batch switch
        {
            "Street__FtLeaf0" => (41004, 20502, new[] { 1786, 13630, 2380, 2706 }, -16f, "FtLeaf0"),
            "Street__FtLeaf1" => (121956, 60978, new[] { 4124, 41564, 7132, 8158 }, -15.995f, "FtLeaf1"),
            Batch => (125184, 62592, new[] { 3936, 42464, 7622, 8570 }, -16f, "FtLeaf2"),
            "Street__FtLeaf3" => (63164, 31582, new[] { 1678, 21834, 3814, 4256 }, -16f, "FtLeaf3"),
            "Street__FtLeaf4" => (17012, 8506, new[] { 268, 6242, 1454, 542 }, -16f, "FtLeaf4"),
            "Street__FtShade" => (13891, 11654, new[] { 504, 336, 1680, 1512, 714, 6908 }, -16f, "FtShade"),
            "Milk" => (15216, 29596, new[] { 720, 14244, 14632 }, 1.25f, "Milk"),
            "Brass" => (7082, 12300, new[] { 4536, 2244, 5520 }, 1.25f, "Brass"),
            "Leaf" => (6291, 7456, new[] { 3968, 3488 }, 1.25f, "Leaf"),
            "Oak" => (16352, 8316, new[] { 3172, 5144 }, 1.25f, "Oak"),
            "Pecan" => (14938, 7548, new[] { 3504, 4044 }, 1.25f, "Pecan"),
            "Jade" => (2640, 5240, new[] { 524, 4716 }, -2.5f, "Jade"),
            "Charcoal" => (5064, 8600, new[] { 380, 8220 }, -2.5f, "Charcoal"),
            "Tip" => (3726, 4416, new[] { 2816, 1600 }, 1.25f, "Tip"),
            "Sage" => (32676, 16416, new[] { 8208, 8208 }, 1.25f, "Sage"),
            "Cotton" => (12392, 6672, new[] { 3336, 3336 }, 1.25f, "Cotton"),
            "Woven" => (3864, 3904, new[] { 2140, 1764 }, 1.25f, "Woven"),
            "LnWalnut" => (10812, 17568, new[] { 16864, 704 }, -.125f, "LnWalnut"),
            "LnChili" => (8914, 14816, new[] { 7408, 7408 }, 0f, "LnChili"),
            "Backyard__YBrush" => (176996, 88498, new[] { 5228, 6698, 23168, 14932, 10876, 27596 }, 0f, "YBrush"),
            "Backyard__YGreen" => (156662, 81238, new[] { 5330, 6366, 20772, 13212, 9980, 25578 }, 0f, "YGreen"),
            "Backyard__YLime" => (123200, 61600, new[] { 3608, 4876, 15984, 10468, 7498, 19166 }, 0f, "YLime"),
            "Backyard__YOlive" => (35957, 27308, new[] { 3272, 3680, 6590, 4092, 3080, 6594 }, 0f, "YOlive"),
            "LnPiping" => (30352, 35712, new[] { 12672, 23040 }, .07f, "LnPiping"),
            _ => throw new System.ArgumentException("Unknown audited street foliage batch", nameof(batch))
        };
    }

    static string TryPartition(Scene scene, bool seats, string batch)
    {
        var roots = scene.GetRootGameObjects();
        var candidates = roots.SelectMany(g => g.GetComponentsInChildren<MeshRenderer>(true))
            .Where(r => r.name == batch).ToArray();
        if (candidates.Length != 1) return "expected one audited renderer";
        var r = candidates[0];
        var go = r.gameObject;
        var mf = go.GetComponent<MeshFilter>();
        if (!mf || !r.enabled || !go.activeInHierarchy || !go.isStatic || r.isPartOfStaticBatch ||
            !r.transform.parent || r.transform.childCount != 0 || go.GetComponents<Component>().Length != 3 ||
            r.GetComponentInParent<LODGroup>() || r.GetComponentInParent<SortingGroup>() ||
            r.additionalVertexStreams || r.enlightenVertexStream || r.HasPropertyBlock() || r.lightProbeProxyVolumeOverride)
            return "renderer has additional behaviour, geometry, overrides or is already batched";
        var m = mf.sharedMesh;
        // The exterior revision removed two on-plot trees, opening gaps
        // between the remaining street and garden foliage.
        bool exteriorRevision=!seats && m && (batch switch
        {
            "Street__FtLeaf0" => m.vertexCount==37356,
            "Street__FtLeaf1" => m.vertexCount==74564,
            Batch => m.vertexCount==65684,
            "Street__FtLeaf3" => m.vertexCount==25704,
            "Street__FtLeaf4" => m.vertexCount==10308,
            _ => false
        });
        var audited = Definition(seats, batch, exteriorRevision);
        if (!m || m.name != batch || AssetDatabase.GetAssetPath(m) != Archive || !m.isReadable ||
            m.vertexCount != audited.vertices || m.subMeshCount != 1 ||
            m.GetIndexCount(0) != audited.triangles * 3 ||
            m.GetTopology(0) != MeshTopology.Triangles || m.lodCount > 1 || m.blendShapeCount != 0 ||
            r.localBounds != m.bounds || !ExpectedLayout(m)) return "mesh differs from audited layout";
        var mats = r.sharedMaterials;
        if (mats.Length != 1 || !mats[0] || AssetDatabase.GetAssetPath(mats[0]) != "Assets/Materials/" + audited.material + ".mat" ||
            mats[0].shader.name != "HDRP/Lit" || mats[0].renderQueue > 2500 ||
            mats[0].GetFloat("_SurfaceType") != 0 || mats[0].GetFloat("_DisplacementMode") != 0 ||
            !ExpectedTextures(mats[0], batch))
            return "non-opaque, displaced or different material";

        // Bounds-driven reflection/lightmap/occlusion selection is not equivalent after a split.
        // This scene has none baked and its shipped HDRP profile uses legacy probes/no GPU drawer.
        if (!Unset(r.lightmapIndex) || !Unset(r.realtimeLightmapIndex) ||
            (LightmapSettings.lightmaps?.Length ?? 0) != 0 || (LightmapSettings.lightProbes && LightmapSettings.lightProbes.count != 0) ||
            roots.Any(g => g.GetComponentsInChildren<ReflectionProbe>(true).Length != 0 ||
                           g.GetComponentsInChildren<LightProbeGroup>(true).Length != 0 ||
                           g.GetComponentsInChildren<LightProbeProxyVolume>(true).Length != 0 ||
                           g.GetComponentsInChildren<MonoBehaviour>(true).Any(b => b &&
                               (b.GetType().Name == "PlanarReflectionProbe" || b.GetType().Name == "ProbeVolume"))) ||
            !File.ReadLines(scene.path).Take(64).Any(l => l.Trim() == "m_OcclusionCullingData: {fileID: 0}") ||
            !SupportedPipeline())
            return "baked visibility, light/probe or GPU culling configuration is not the audited one";

        var chunks = Split(m,seats,batch,exteriorRevision);
        if (chunks == null) return "geometry or copied attributes do not match the audited groups";
        var oldCentre = r.bounds.center;
        // Clone before changing the first part (and before adding its probe-anchor child).
        // Each clone inherits layer, shared material, shadow, ray-tracing, GI and static flags.
        var parts = new MeshRenderer[chunks.Length];
        parts[0] = r;
        for (int i = 1; i < parts.Length; ++i)
        {
            var next = Object.Instantiate(go, go.transform.parent, false);
            next.name = batch + "_cell" + i;
            next.transform.SetLocalPositionAndRotation(go.transform.localPosition, go.transform.localRotation);
            next.transform.localScale = go.transform.localScale;
            parts[i] = next.GetComponent<MeshRenderer>();
        }
        var anchor = r.probeAnchor;
        if (!anchor)
        {
            anchor = new GameObject(batch + " probe anchor").transform;
            anchor.SetParent(r.transform, false);
            anchor.position = oldCentre;
        }
        for (int i = 0; i < parts.Length; ++i)
        {
            parts[i].probeAnchor = anchor;
            parts[i].GetComponent<MeshFilter>().sharedMesh = chunks[i];
            parts[i].ResetBounds();
            parts[i].ResetLocalBounds();
        }
        Debug.Log((seats ? "ABQ upholstery: " : "ABQ foliage: ") + batch + " -> " + parts.Length + " native culling groups; triangles " +
                  string.Join("/", chunks.Select(c => (c.GetIndexCount(0) / 3).ToString())) +
                  "; original materials/colliders retained.");
        return null;
    }

    static bool ExpectedTextures(Material material, string batch)
    {
        // Mip streaming can depend on renderer bounds. Only allow the audited
        // non-streaming maps, including the alpha-clipped canopy cards.
        Texture2D baseMap = null, normalMap = null;
        if (batch == Seats || batch == "Backyard__YBrush")
        {
            bool brush = batch == "Backyard__YBrush";
            baseMap = material.GetTexture("_BaseColorMap") as Texture2D;
            normalMap = material.GetTexture("_NormalMap") as Texture2D;
            if (!baseMap || !normalMap || baseMap.streamingMipmaps || normalMap.streamingMipmaps ||
                AssetDatabase.GetAssetPath(baseMap) != (brush ? "Assets/Art/Carpet.jpg" : "Assets/Art/LnChestnut.png") ||
                AssetDatabase.GetAssetPath(normalMap) != (brush ? "Assets/Art/Carpet_Normal.jpg" : "Assets/Art/LnChestnut_Normal.png") ||
                !material.IsKeywordEnabled("_NORMALMAP") || material.GetFloat("_AlphaCutoffEnable") != 0)
                return false;
        }
        else if (batch is "Oak" or "Pecan" or "Cotton" or "Woven" or "LnChili" or "LnWalnut")
        {
            string map = batch switch
            {
                "Oak" or "Pecan" => "Pecan",
                "Cotton" => "Linen",
                "Woven" => "Plaid",
                _ => batch
            };
            string ext = batch is "LnChili" or "LnWalnut" ? ".png" : ".jpg";
            baseMap = material.GetTexture("_BaseColorMap") as Texture2D;
            normalMap = material.GetTexture("_NormalMap") as Texture2D;
            if (!baseMap || !normalMap || baseMap.streamingMipmaps || normalMap.streamingMipmaps ||
                AssetDatabase.GetAssetPath(baseMap) != "Assets/Art/" + map + ext ||
                AssetDatabase.GetAssetPath(normalMap) != "Assets/Art/" + map + "_Normal" + ext ||
                !material.IsKeywordEnabled("_NORMALMAP") || material.GetFloat("_AlphaCutoffEnable") != 0)
                return false;
        }
        else if (batch is "Backyard__YGreen" or "Backyard__YOlive" or "Street__FtShade")
        {
            baseMap = material.GetTexture("_BaseColorMap") as Texture2D;
            if (!baseMap || baseMap.streamingMipmaps || AssetDatabase.GetAssetPath(baseMap) != "Assets/Art/Canopy.png" ||
                material.GetFloat("_AlphaCutoffEnable") != 1) return false;
        }
        foreach (var name in material.GetTexturePropertyNames())
        {
            var tex = material.GetTexture(name);
            if (tex && AssetDatabase.GetAssetPath(tex).StartsWith("Assets/", StringComparison.Ordinal) &&
                tex != baseMap && tex != normalMap) return false;
        }
        return true;
    }

    static bool Unset(int index) => index == -1 || index == 0xffff;

    static bool SupportedPipeline()
    {
        var fallback = GraphicsSettings.defaultRenderPipeline;
        for (int i = 0; i < QualitySettings.names.Length; ++i)
        {
            var asset = QualitySettings.GetRenderPipelineAssetAt(i);
            if (!asset) asset = fallback;
            if (!asset || AssetDatabase.GetAssetPath(asset) != "Assets/HDRPDefaultResources/Sandia.asset") return false;
            using var data = new SerializedObject(asset);
            const string s = "m_RenderPipelineSettings.";
            if (data.FindProperty(s + "lightProbeSystem")?.intValue != 0 ||
                data.FindProperty(s + "gpuResidentDrawerSettings.mode")?.intValue != 0) return false;
        }
        return true;
    }

    static bool ExpectedLayout(Mesh m)
    {
        bool Float(VertexAttribute a, int size) =>
            m.HasVertexAttribute(a) && m.GetVertexAttributeDimension(a) == size &&
            m.GetVertexAttributeFormat(a) == VertexAttributeFormat.Float32;
        return m.vertexAttributeCount == 4 && Float(VertexAttribute.Position,3) &&
               Float(VertexAttribute.Normal,3) && Float(VertexAttribute.Tangent,4) && Float(VertexAttribute.TexCoord0,2);
    }

    static int StreetCell(Vector3 p, float firstCut, bool splitGarden)
    {
        if (p.x < firstCut) return 0;
        if (p.x >= 6.8f) return p.x < 20f ? 2 : 3;
        // The old middle bounds enclosed the dining lamp. Separate the back
        // garden and entrance shrubs so all three bounds miss its shadow sphere.
        if (!splitGarden) return 1;
        if (p.z >= 0f) return 4;
        return p.x < 0f ? 1 : 5;
    }

    static void BackyardCells(Vector3[] vertices, int[] indices, int[] cells)
    {
        // Two side beds and four runs along the rear fence. Individual leaf
        // cards may straddle a boundary. Keep each connected piece in the
        // lowest cell it touches, regardless of the importer's triangle order.
        for (int i = 0; i < vertices.Length; ++i)
        {
            var p = vertices[i];
            cells[i] = p.z < 17f ? (p.x < 7f ? 0 : 1)
                : p.x < 2f ? 2 : p.x < 8f ? 3 : p.x < 12f ? 4 : 5;
        }
        // Largest connected piece in these four packets has 24 faces.
        // Split rejects any mismatched corners before changing a renderer.
        for (int pass = 0; pass < 24; ++pass)
        {
            bool changed = false;
            for (int i = 0; i < indices.Length; i += 3)
            {
                int a = indices[i], b = indices[i+1], c = indices[i+2];
                if (cells[a] == cells[b] && cells[b] == cells[c]) continue;
                cells[a] = cells[b] = cells[c] = Math.Min(cells[a], Math.Min(cells[b], cells[c]));
                changed = true;
            }
            if (!changed) break;
        }
    }

    static Mesh[] Split(Mesh src, bool seats, string batch,bool exteriorRevision)
    {
        var p = src.vertices;
        var n = src.normals;
        var t = src.tangents;
        var uv = src.uv;
        var indices = src.GetTriangles(0);
        var cells = new int[p.Length];
        var local = new int[p.Length];
        var audited = Definition(seats, batch, exteriorRevision);
        int[] expected = audited.groups;
        var counts = new int[expected.Length];
        var faces = new List<int>[expected.Length];
        for (int j = 0; j < expected.Length; ++j) faces[j] = new List<int>();
        bool backyard = batch.StartsWith("Backyard__", StringComparison.Ordinal);
        bool street = batch.StartsWith("Street__", StringComparison.Ordinal);
        bool splitGarden = exteriorRevision || batch == "Street__FtShade";
        if (backyard) BackyardCells(p, indices, cells);
        for (int i = 0; i < p.Length; ++i)
        {
            // The lounge upholstery consists of two disjoint pieces separated by 0.409 m.
            if (seats) cells[i] = p[i].x < .07f ? 0 : 1;
            else if (street) cells[i] = StreetCell(p[i], audited.firstCut, splitGarden);
            // Separate the china cabinet and east-wall fittings from the
            // front reading lamp. All cuts lie between disconnected pieces.
            else if (batch is "Milk" or "Brass")
                cells[i] = p[i].z >= audited.firstCut ? 2 : p[i].x < (batch == "Milk" ? 0f : 2.25f) ? 0 : 1;
            else if (batch is "LnWalnut" or "LnChili") cells[i] = p[i].x < audited.firstCut ? 0 : 1;
            else if (!backyard) cells[i] = p[i].z < audited.firstCut ? 0 : 1;
            local[i] = counts[cells[i]]++;
        }
        for (int i = 0; i < indices.Length; i += 3)
        {
            int a = indices[i], b = indices[i+1], c = indices[i+2];
            if (cells[a] != cells[b] || cells[b] != cells[c]) return null; // never clip or discard a face
            var dst = faces[cells[a]];
            dst.Add(local[a]); dst.Add(local[b]); dst.Add(local[c]);
        }
        for (int i = 0; i < expected.Length; ++i)
            if (faces[i].Count != 3 * expected[i]) return null;

        var result = new Mesh[expected.Length];
        for (int c = 0; c < expected.Length; ++c)
        {
            int count = counts[c];
            var pc = new Vector3[count]; var nc = new Vector3[count];
            var tc = new Vector4[count]; var uc = new Vector2[count];
            for (int i = 0; i < p.Length; ++i)
            {
                if (cells[i] != c) continue;
                int j = local[i];
                pc[j] = p[i]; nc[j] = n[i]; tc[j] = t[i]; uc[j] = uv[i];
            }
            var part = new Mesh { name = batch + "_cell" + c,
                indexFormat = count > 65534 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            part.vertices = pc; part.normals = nc; part.tangents = tc; part.uv = uc;
            part.SetTriangles(faces[c],0,true);
            // Bound only this group's complete triangles. Tiny outward padding avoids
            // floating-point grazing errors; never shrink bounds or turn a renderer off.
            var bounds = part.bounds; bounds.Expand(.002f); part.bounds = bounds;
            result[c] = part;
            // Validate the actual generated Unity streams before replacing any renderer.
            if (!part.vertices.SequenceEqual(pc) || !part.normals.SequenceEqual(nc) ||
                !part.tangents.SequenceEqual(tc) || !part.uv.SequenceEqual(uc) ||
                !part.GetTriangles(0).SequenceEqual(faces[c]))
            {
                foreach (var made in result) if (made) Object.DestroyImmediate(made);
                return null;
            }
        }
        return result;
    }
}
