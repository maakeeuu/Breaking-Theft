using System;
using UnityEditor;
using UnityEngine;

public static class SchoolAssetCheck
{
    const string PrefabPath = "Assets/Resources/Landmarks/WalterSchool.prefab";

    public static void Check()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (!prefab) throw new InvalidOperationException("Missing " + PrefabPath);
        string[] anchors = { "SchoolEntrance", "ChemistryClassroom", "TeacherDesk", "DeskPortfolio", "DeskJournal" };
        foreach (var anchor in anchors)
            if (!prefab.transform.Find(anchor)) throw new InvalidOperationException("Missing anchor " + anchor);
        var renderers = prefab.GetComponentsInChildren<Renderer>(true);
        var filters = prefab.GetComponentsInChildren<MeshFilter>(true);
        int materials = 0, briefcases = 0, journals = 0;
        foreach (var renderer in renderers)
        {
            materials += renderer.sharedMaterials.Length;
            string n = renderer.name.ToLowerInvariant();
            if (n.Contains("briefcase") || n.Contains("portfolio")) briefcases++;
            if (n.Contains("journal") || n.Contains("notebook") || n.Contains("field journal")) journals++;
        }
        if (renderers.Length < 100 || filters.Length < 100 || materials < 100)
            throw new InvalidOperationException($"School asset is unexpectedly sparse renderers={renderers.Length} meshes={filters.Length} materials={materials}");
        if (briefcases == 0 || journals == 0)
            throw new InvalidOperationException($"Authored desk props missing briefcases={briefcases} journals={journals}");
        Debug.Log($"ABQ SCHOOL ASSET PASS renderers={renderers.Length} meshes={filters.Length} materials={materials} briefcases={briefcases} journals={journals}");
    }
}
