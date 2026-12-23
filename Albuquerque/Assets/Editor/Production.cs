using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using System.IO;

public static class Production
{
    public const string MainScene="Assets/WhiteResidence.unity";
    public static void Setup()
    {
        PlayerSettings.companyName="ABQ";
        PlayerSettings.productName="Breaking Theft";
        PlayerSettings.colorSpace=ColorSpace.Linear;
        PlayerSettings.runInBackground=true;
        PlayerSettings.fullScreenMode=FullScreenMode.FullScreenWindow;
        PlayerSettings.resizableWindow=true;
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64,false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64,
            new[]{GraphicsDeviceType.Direct3D12,GraphicsDeviceType.Direct3D11});
        const string path="Assets/HDRPDefaultResources/Sandia.asset";
        var hd=AssetDatabase.LoadAssetAtPath<HDRenderPipelineAsset>(path);
        if (!hd) { hd=ScriptableObject.CreateInstance<HDRenderPipelineAsset>(); AssetDatabase.CreateAsset(hd,path); }
        var s=hd.currentPlatformRenderPipelineSettings;
        s.supportRayTracing=true;
        s.supportedRayTracingMode=RenderPipelineSettings.SupportedRayTracingMode.Performance;
        s.supportSSR=true;
        s.supportSSGI=true;
        s.supportDecals=false;
        s.supportSubsurfaceScattering=false;
        s.supportDistortion=false;
        s.supportShadowMask=false;
        s.lightProbeSystem=RenderPipelineSettings.LightProbeSystem.LegacyLightProbes;
        // Twelve 1024 px faces from two stationary point lights.
        s.hdShadowInitParams.cachedPunctualLightShadowAtlas=4096;
        hd.currentPlatformRenderPipelineSettings=s;
        GraphicsSettings.defaultRenderPipeline=hd;
        QualitySettings.renderPipeline=hd;
        EditorUtility.SetDirty(hd);
        AssetDatabase.SaveAssets();
    }
    public static void Warm()
    {
        Setup();
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        new GameObject("Camera",typeof(Camera),typeof(HDAdditionalCameraData));
        var mat=new Material(Shader.Find("HDRP/Lit"));
        mat.SetColor("_BaseColor",Color.white);
        HDMaterial.ValidateMaterial(mat);
        AssetDatabase.CreateAsset(mat,"Assets/Art/Warm.mat");
        GameObject.CreatePrimitive(PrimitiveType.Sphere).GetComponent<Renderer>().sharedMaterial=mat;
        EditorSceneManager.SaveScene(scene, "Assets/Warm.unity");
        Run("Assets/Warm.unity","../../work/warm/ABQ.exe");
    }
    [MenuItem("ABQ/Build for Windows")]
    public static void Build()
    {
        EnsureDefaultSky();
        Run(MainScene,"../Windows/Breaking Theft.exe");
    }

    internal static void EnsureDefaultSky()
    {
        // Unlike the editor, a player discovers volume types from the global
        // default profile. Keep the sky registered even after HDRP regenerates it.
        var defaults=GraphicsSettings.GetRenderPipelineSettings<HDRPDefaultVolumeProfileSettings>().volumeProfile;
        if(!defaults.Has<ABQ.SandiaSky>())
        {
            var sky=defaults.Add<ABQ.SandiaSky>(true);
            sky.name=nameof(ABQ.SandiaSky);
            AssetDatabase.AddObjectToAsset(sky,defaults);
            EditorUtility.SetDirty(defaults);
            AssetDatabase.SaveAssetIfDirty(defaults);
        }
    }
    static void Run(string path,string target)
    {
        var result=BuildPipeline.BuildPlayer(new[]{path},Path.GetFullPath(target),BuildTarget.StandaloneWindows64,BuildOptions.None);
        Debug.Log("PLAYER BUILD: "+result.summary.result+" errors: "+result.summary.totalErrors);
        if (result.summary.result!=BuildResult.Succeeded) throw new System.Exception("Player build failed");
    }
}
