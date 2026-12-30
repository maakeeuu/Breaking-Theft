using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// Art is Z-up beneath a unit Y-up site. Mission anchors, support and opening
// leaves all work in site metres, not in the mesh export basis.
public static class SchoolBake
{
    const string Source = "Assets/Art/School/Walter_White_School.fbx";
    const string Prefab = "Assets/Resources/Landmarks/WalterSchool.prefab";

    [MenuItem("ABQ/Landmarks/Bake Walter White school")]
    public static void Bake()
    {
        SchoolMaterialRepair.Prepare();
        var src = AssetDatabase.LoadAssetAtPath<GameObject>(Source);
        if (!src) throw new InvalidOperationException("Missing " + Source);
        var school = (GameObject)PrefabUtility.InstantiatePrefab(src);
        try
        {
            PrefabUtility.UnpackPrefabInstance(school, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            school.name = "WalterSchool";
            school.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            school.transform.localScale = Vector3.one;
            var authorRoot = school.transform.Cast<Transform>().Single(t => t.name.StartsWith("SCHOOL", StringComparison.OrdinalIgnoreCase) && t.name.Contains("origin", StringComparison.OrdinalIgnoreCase));
            authorRoot.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            foreach (Transform t in school.GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.layer = 0;
                t.gameObject.isStatic = true;
            }
            ValidateArt(school);
            SchoolMaterialRepair.Bind(school);
            SchoolCollisionBake.Install(school);
            ABQ.SchoolMissionAnchors.Install(school);
            SchoolDoorBake.Install(school);
            ValidateArt(school);
            var result = PrefabUtility.SaveAsPrefabAsset(school, Prefab, out bool ok);
            if (!ok || !result) throw new InvalidOperationException("Could not save " + Prefab);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            SchoolAssetCheck.Check();
            SchoolMaterialRepair.Check();
            Debug.Log("ABQ SCHOOL INTEGRATION PREFAB PASS");
        }
        finally { Object.DestroyImmediate(school); }
    }

    static void ValidateArt(GameObject school)
    {
        var filters = school.GetComponentsInChildren<MeshFilter>(true);
        var surfaces = filters.Where(t => t.sharedMesh).Select(m=>m.GetComponent<MeshRenderer>()).Where(r=>r).ToArray();
        if (surfaces.Length < 1374) throw new InvalidOperationException($"Dropped original school surfaces: {surfaces.Length}/1374");
        var bounds = surfaces[0].bounds;
        foreach (var r in surfaces.Skip(1)) bounds.Encapsulate(r.bounds);
        var size = bounds.size;
        if(size.y < 4 || size.y > 32 || size.x < 60 || size.z < 45 || size.y > .45f*Mathf.Min(size.x,size.z))
            throw new InvalidOperationException($"Invalid school up/scale: {bounds}");
        Debug.Log($"ABQ SCHOOL geometry surfaces={surfaces.Length} bounds={bounds.center:F3} extent={size:F3}");
    }
}
