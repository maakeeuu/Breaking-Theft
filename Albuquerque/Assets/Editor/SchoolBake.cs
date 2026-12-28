using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class SchoolBake
{
    const string Source = "Assets/Art/School/Walter_White_School.fbx";
    const string Prefab = "Assets/Resources/Landmarks/WalterSchool.prefab";

    [MenuItem("ABQ/Landmarks/Bake Walter White school")]
    public static void Bake()
    {
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(Source);
        if (!source) throw new InvalidOperationException("Missing " + Source);
        EnsureFolder("Assets/Resources");
        EnsureFolder("Assets/Resources/Landmarks");
        var school = (GameObject)PrefabUtility.InstantiatePrefab(source);
        school.name = "Walter White school";
        school.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        PrefabUtility.UnpackPrefabInstance(school, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        foreach (var t in school.GetComponentsInChildren<Transform>(true))
        {
            t.gameObject.layer = 0;
            t.gameObject.isStatic = true;
        }
        int colliders = 0;
        foreach (var filter in school.GetComponentsInChildren<MeshFilter>(true))
        {
            var renderer = filter.GetComponent<MeshRenderer>();
            if (!filter.sharedMesh || !renderer || !Structural(filter.name)) continue;
            if (!filter.TryGetComponent<MeshCollider>(out var collider))
                collider = filter.gameObject.AddComponent<MeshCollider>();
            collider.sharedMesh = filter.sharedMesh;
            collider.cookingOptions = MeshColliderCookingOptions.CookForFasterSimulation |
                MeshColliderCookingOptions.EnableMeshCleaning |
                MeshColliderCookingOptions.WeldColocatedVertices;
            colliders++;
        }
        Anchor(school.transform, "SchoolExterior", new Vector3(2.4f, 0f, -0.05f));
        Anchor(school.transform, "SchoolEntrance", new Vector3(2.4f, 0f, -0.05f));
        Anchor(school.transform, "ChemistryClassroom", new Vector3(-11.5f, 0f, -10.0f));
        Anchor(school.transform, "TeacherDesk", new Vector3(-11.33f, 0.24f, -7.97f));
        Anchor(school.transform, "DeskPortfolio", new Vector3(-9.21f, 1.02f, -7.90f));
        Anchor(school.transform, "DeskJournal", new Vector3(11.80f, 1.05f, -8.49f));
        var result = PrefabUtility.SaveAsPrefabAsset(school, Prefab, out bool ok);
        Object.DestroyImmediate(school);
        if (!ok || !result) throw new InvalidOperationException("Could not save " + Prefab);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"ABQ SCHOOL baked {Prefab} structural colliders={colliders}");
    }

    static bool Structural(string name)
    {
        string n = name.ToLowerInvariant();
        return n.Contains("wall") || n.Contains("partition") || n.Contains("structure") ||
            n.Contains("floor") || n.Contains("slab") || n.Contains("roof") ||
            n.Contains("parapet") || n.Contains("door") || n.Contains("portal") ||
            n.Contains("steps") || n.Contains("paving") || n.Contains("path") ||
            n.Contains("terrace") || n.Contains("ceiling") || n.Contains("entry hall");
    }

    static void Anchor(Transform root, string name, Vector3 local)
    {
        var go = new GameObject(name);
        go.transform.SetParent(root, false);
        go.transform.localPosition = local;
    }

    static void EnsureFolder(string path)
    {
        if (!AssetDatabase.IsValidFolder(path))
            AssetDatabase.CreateFolder(path[..path.LastIndexOf('/')], path[(path.LastIndexOf('/') + 1)..]);
    }
}
