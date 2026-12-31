using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.SceneManagement;

// Three cubemaps take 18 slots at the authored 1024 px per face.
// The remaining slots hold cached lights at the other landmarks.
[BuildCallbackVersion(2)]
public sealed class PiermontLampCache : IProcessSceneWithReport
{
    public int callbackOrder => -190;

    public void OnProcessScene(Scene scene,BuildReport report)
    {
        if(report==null || !BuildPipeline.isBuildingPlayer || scene.path!="Assets/WhiteResidence.unity" ||
            report.summary.platform!=BuildTarget.StandaloneWindows64)return;
        var roots=scene.GetRootGameObjects();
        var lights=roots.SelectMany(g=>g.GetComponentsInChildren<HDAdditionalLightData>(true)).ToArray();
        HDAdditionalLightData At(string name,Vector3 position)
        {
            return lights.FirstOrDefault(l=>l.name==name && (l.transform.position-position).sqrMagnitude<.0001f &&
                l.TryGetComponent<Light>(out var source) && source.type==LightType.Point);
        }
        var front=At("Reading lamp",new Vector3(-1.945f,1.223f,-3.92f));
        var dining=At("Amber glass",new Vector3(0,1.607f,4.25f));
        if(!front || !dining || front.shadowUpdateMode!=ShadowUpdateMode.OnEnable ||
            dining.shadowUpdateMode!=ShadowUpdateMode.EveryFrame)return;

        // A pane can disappear after a shot. Never keep its shadow in a
        // static layer. Hinged doors, the slider and actors are already dynamic.
        foreach(var root in roots)
            foreach(var r in root.GetComponentsInChildren<MeshRenderer>(true))
                if(r.sharedMaterial && r.sharedMaterial.name=="WindowFilm")r.staticShadowCaster=false;

        dining.alwaysDrawDynamicShadows=true;
        foreach(var light in lights)
        {
            if(light!=dining && (light.name!="Reading lamp" ||
                light.shadowUpdateMode!=ShadowUpdateMode.OnEnable))continue;
            light.SetShadowUpdateMode(ShadowUpdateMode.OnDemand);
            light.gameObject.AddComponent<ABQ.PiermontRoomShadows>();
        }
        Debug.Log("Piermont: static room shadows cached, mixed updates near moving casters.");
    }
}
