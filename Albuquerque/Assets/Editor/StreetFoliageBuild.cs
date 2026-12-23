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

// Build-copy only. Splitting at empty gaps lets Unity frustum-cull each group for
// each camera and shadow pass. There is deliberately no runtime visibility state.
[BuildCallbackVersion(2)]
public sealed class StreetFoliageBuild : IProcessSceneWithReport
{
    const string ScenePath = "Assets/WhiteResidence.unity";
    const string Archive = "Assets/Art/WhiteHouse.abq";
    const string Batch = "Street__FtLeaf2";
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
        string skipped = TryPartition(scene);
        if (skipped != null) Debug.Log("ABQ foliage: original batch retained: " + skipped);
#endif
    }

    static string TryPartition(Scene scene)
    {
        var roots = scene.GetRootGameObjects();
        var candidates = roots.SelectMany(g => g.GetComponentsInChildren<MeshRenderer>(true))
            .Where(r => r.name == Batch).ToArray();
        if (candidates.Length != 1) return "expected one street leaf renderer";
        var r = candidates[0];
        var go = r.gameObject;
        var mf = go.GetComponent<MeshFilter>();
        if (!mf || !r.enabled || !go.activeInHierarchy || !go.isStatic || r.isPartOfStaticBatch ||
            !r.transform.parent || r.transform.childCount != 0 || go.GetComponents<Component>().Length != 3 ||
            r.GetComponentInParent<LODGroup>() || r.GetComponentInParent<SortingGroup>() ||
            r.additionalVertexStreams || r.enlightenVertexStream || r.HasPropertyBlock() || r.lightProbeProxyVolumeOverride)
            return "renderer has additional behaviour, geometry, overrides or is already batched";
        var m = mf.sharedMesh;
        if (!m || m.name != Batch || AssetDatabase.GetAssetPath(m) != Archive || !m.isReadable ||
            m.vertexCount != 125184 || m.subMeshCount != 1 || m.GetIndexCount(0) != 62592 * 3 ||
            m.GetTopology(0) != MeshTopology.Triangles || m.lodCount > 1 || m.blendShapeCount != 0 ||
            r.localBounds != m.bounds || !ExpectedLayout(m)) return "mesh differs from audited layout";
        var mats = r.sharedMaterials;
        if (mats.Length != 1 || !mats[0] || AssetDatabase.GetAssetPath(mats[0]) != "Assets/Materials/FtLeaf2.mat" ||
            mats[0].shader.name != "HDRP/Lit" || mats[0].renderQueue > 2500 ||
            mats[0].GetFloat("_SurfaceType") != 0 || mats[0].GetFloat("_DisplacementMode") != 0 ||
            mats[0].GetTexturePropertyNames().Any(name => {
                var tex = mats[0].GetTexture(name);
                return tex && AssetDatabase.GetAssetPath(tex).StartsWith("Assets/", StringComparison.Ordinal);
            }))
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

        var chunks = Split(m);
        if (chunks == null) return "geometry or copied attributes do not match the four audited groups";
        var oldCentre = r.bounds.center;
        // Clone before changing the first part (and before adding its probe-anchor child).
        // Each clone inherits layer, shared material, shadow, ray-tracing, GI and static flags.
        var parts = new MeshRenderer[4] { r, null, null, null };
        for (int i = 1; i < parts.Length; ++i)
        {
            var next = Object.Instantiate(go, go.transform.parent, false);
            next.name = Batch + "_cell" + i;
            next.transform.SetLocalPositionAndRotation(go.transform.localPosition, go.transform.localRotation);
            next.transform.localScale = go.transform.localScale;
            parts[i] = next.GetComponent<MeshRenderer>();
        }
        var anchor = r.probeAnchor;
        if (!anchor)
        {
            anchor = new GameObject("Street foliage probe anchor").transform;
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
        Debug.Log("ABQ foliage: " + Batch + " -> 4 native culling groups; triangles " +
                  string.Join("/", chunks.Select(c => (c.GetIndexCount(0) / 3).ToString())) +
                  "; original materials/colliders retained.");
        return null;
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

    static int Cell(float x) => x < -16f ? 0 : x < 6.8f ? 1 : x < 20f ? 2 : 3;

    static Mesh[] Split(Mesh src)
    {
        var p = src.vertices;
        var n = src.normals;
        var t = src.tangents;
        var uv = src.uv;
        var indices = src.GetTriangles(0);
        var cells = new int[p.Length];
        var local = new int[p.Length];
        var counts = new int[4];
        var faces = new List<int>[4];
        for (int j = 0; j < 4; ++j) faces[j] = new List<int>();
        for (int i = 0; i < p.Length; ++i)
        {
            int c = Cell(p[i].x);
            cells[i] = c;
            local[i] = counts[c]++;
        }
        for (int i = 0; i < indices.Length; i += 3)
        {
            int a = indices[i], b = indices[i+1], c = indices[i+2];
            if (cells[a] != cells[b] || cells[b] != cells[c]) return null; // never clip or discard a face
            var dst = faces[cells[a]];
            dst.Add(local[a]); dst.Add(local[b]); dst.Add(local[c]);
        }
        int[] expected = { 3936, 42464, 7622, 8570 };
        for (int i = 0; i < 4; ++i)
            if (faces[i].Count != 3 * expected[i]) return null;

        var result = new Mesh[4];
        for (int c = 0; c < 4; ++c)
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
            var part = new Mesh { name = Batch + "_cell" + c,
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
