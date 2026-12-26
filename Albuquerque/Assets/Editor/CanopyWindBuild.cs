using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

// After StreetFoliageBuild splits the spatial cells, allow the resulting
// renderers to move. Only the temporary player scene is affected.
public sealed class CanopyWindBuild : IProcessSceneWithReport
{
    public int callbackOrder=>-100;
    public void OnProcessScene(Scene scene,BuildReport report)
    {
        if(report==null || !BuildPipeline.isBuildingPlayer || scene.path!="Assets/WhiteResidence.unity")return;
        int moving=0;
        foreach(var root in scene.GetRootGameObjects())
        foreach(var r in root.GetComponentsInChildren<MeshRenderer>())
        {
            if(!ABQ.DynamicEnvironment.Moves(r.name))continue;
            var flags=GameObjectUtility.GetStaticEditorFlags(r.gameObject);
            GameObjectUtility.SetStaticEditorFlags(r.gameObject,flags & ~StaticEditorFlags.BatchingStatic);
            moving++;
        }
        Debug.Log($"ABQ wind: {moving} moving crown sections");
    }
}
