using UnityEditor;
using UnityEngine;
using System.Linq;

public static class SchoolInspect
{
    [MenuItem("ABQ/School/Inspect")]
    public static void Run()
    {
        AssetDatabase.ImportAsset("Assets/Art/School/Walter_White_School.fbx", ImportAssetOptions.ForceUpdate);
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/School/Walter_White_School.fbx");
        if (!asset) { Debug.LogError("school asset missing"); return; }
        var go = Object.Instantiate(asset);
        go.name = "SchoolInspect";
        var renderers = go.GetComponentsInChildren<Renderer>(true);
        var bounds = renderers[0].bounds;
        foreach (var renderer in renderers.Skip(1)) bounds.Encapsulate(renderer.bounds);
        Debug.Log($"SCHOOL BOUNDS center={bounds.center} size={bounds.size} renderers={renderers.Length} colliders={go.GetComponentsInChildren<Collider>(true).Length}");
        foreach (var transform in go.GetComponentsInChildren<Transform>(true).Where(t =>
            t.name.ToLowerInvariant().Contains("entry") ||
            t.name.ToLowerInvariant().Contains("briefcase") ||
            t.name.ToLowerInvariant().Contains("journal") ||
            t.name.ToLowerInvariant().Contains("teaching") ||
            t.name.ToLowerInvariant().Contains("desk") ||
            t.name.ToLowerInvariant().Contains("school origin")))
            Debug.Log($"SCHOOL NODE {transform.name} world={transform.position} local={transform.localPosition}");
        Object.DestroyImmediate(go);
    }
}
