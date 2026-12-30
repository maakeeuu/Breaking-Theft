using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using ABQ;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

// Opt-in, additive diagnostic. No scene, prefab or save writes. The real gameplay
// probe remains separate; this runs the same contact sweeps before building.
public static class SchoolDoorEditorPhysics
{
    static void Call(MonoBehaviour m,string method) =>
        m.GetType().GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic)?.Invoke(m,null);
    public static bool CheckPrefab()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Run the editor door preflight outside play mode.");
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Landmarks/WalterSchool.prefab");
        if(!prefab)throw new InvalidOperationException("School prefab not baked.");
        var school=Object.Instantiate(prefab,new Vector3(700,20,700),Quaternion.identity);
        var probe=new GameObject("QA school pedestrian");
        var cc=probe.AddComponent<CharacterController>();cc.height=1.79f;cc.radius=.241f;cc.center=Vector3.up*.90f;
        cc.stepOffset=.18f;cc.skinWidth=.019f;cc.minMoveDistance=0;
        probe.transform.position=school.transform.position+Vector3.up*40;
        var doors=school.GetComponentsInChildren<SaulOfficeDoor>();
        var report=new List<string>();bool ok=true;
        try
        {
            foreach(var d in school.GetComponentsInChildren<SchoolDoorHinge>())Call(d,"Awake");
            foreach(var d in doors){Call(d,"Awake");Call(d,"OnEnable");}
            Physics.SyncTransforms();
            var it=SchoolDoorPlayCheck.Run(school,cc,(pass,s)=>{
                ok&=pass;report.Add((pass?"PASS ":"FAIL ")+s);
                if(!pass)Debug.LogWarning("ABQ SCHOOL DOOR PREFLIGHT "+s);
            },false);
            while(it.MoveNext()){}
        }
        finally
        {
            foreach(var d in doors)Call(d,"OnDisable");
            Object.DestroyImmediate(probe);Object.DestroyImmediate(school);
            var path=Path.GetFullPath(Path.Combine(Application.dataPath,"../..","QA","SchoolDoorEditorPhysics.txt"));
            File.WriteAllLines(path,report);
        }
        Debug.Log("ABQ SCHOOL DOOR PREFLIGHT "+(ok?"PASS":"FAIL")+" checks="+report.Count);
        return ok;
    }
    public static void Run(){if(!CheckPrefab())throw new InvalidOperationException("See school editor physics report.");}
}

