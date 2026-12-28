using System;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

public static class SchoolGroundEditorPhysics
{
    [MenuItem("ABQ/School/Test baked contact physics")]
    public static void Run()
    {
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Landmarks/WalterSchool.prefab");
        if(!prefab)throw new InvalidOperationException("Missing baked student campus");
        var site=(GameObject)PrefabUtility.InstantiatePrefab(prefab);
        try
        {
            if(!ABQ.SchoolGroundQA.RunEditorFixture(site))throw new InvalidOperationException("School ground PhysX checks failed.");
            Debug.Log("ABQ SCHOOL EDITOR REAL PHYSX PASS");
        }
        finally{Object.DestroyImmediate(site);}
    }
}
