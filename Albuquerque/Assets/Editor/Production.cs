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

    // Explicit, isolated command-line test only. Batch mode does not dispatch
    // WaitForEndOfFrame, so only accept non-visual vehicle routes here.
    const string AuditDeadline="ABQ.IsolatedVehicleDeadline";
    public static void CheckPlayerVehicles()
    {
        var args=System.Environment.GetCommandLineArgs();
        bool Has(string name)=>System.Array.IndexOf(args,name)>=0;
        if(!Application.isBatchMode || !Has("-abqTest") || !Has("-abqVehicleMass") || !Has("-abqOutput") ||
           Has("-quit") || Has("-abqDriveControls") || Has("-abqAuditCapture"))
            throw new System.InvalidOperationException("Requires an isolated, non-visual vehicle test.");
        // Let startup callbacks (including the editor search index) finish
        // before opening a large scene. This project disables domain reload.
        EditorApplication.delayCall+=()=>
        {
            EditorSceneManager.OpenScene(MainScene,OpenSceneMode.Single);
            SessionState.SetFloat(AuditDeadline,(float)EditorApplication.timeSinceStartup+180);
            CheckVehicleResult();
            EditorApplication.isPlaying=true;
        };
    }

    [InitializeOnLoadMethod]
    static void CheckVehicleResult()
    {
        if(!Application.isBatchMode || SessionState.GetFloat(AuditDeadline,0)<=0)return;
        int code=-1;
        Application.logMessageReceived+=Result;
        EditorApplication.update+=Await;
        void Result(string msg,string stack,LogType kind)
        {
            if(msg.StartsWith("ABQ VEHICLE MASS complete.",System.StringComparison.Ordinal))
                code=msg.EndsWith("True",System.StringComparison.Ordinal)?0:1;
            if(kind==LogType.Exception && stack.Contains("ABQ."))code=1;
        }
        void Await()
        {
            if(code<0 && EditorApplication.timeSinceStartup<SessionState.GetFloat(AuditDeadline,0))return;
            SessionState.EraseFloat(AuditDeadline);
            Application.logMessageReceived-=Result;
            EditorApplication.update-=Await;
            EditorApplication.Exit(code<0?2:code);
        }
    }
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
        EnsureSkyDefault();
        var args=System.Environment.GetCommandLineArgs();
        int i=System.Array.IndexOf(args,"-abqReleaseDirectory");
        string target="../Windows/Breaking Theft.exe";
        if(i>=0)
        {
            if(i+1>=args.Length || !Path.IsPathFullyQualified(args[i+1]))
                throw new System.ArgumentException("Provide a new absolute release directory.");
            var folder=Path.GetFullPath(args[i+1]);
            if(Directory.Exists(folder))throw new IOException("Release directory already exists: "+folder);
            Directory.CreateDirectory(folder);
            target=Path.Combine(folder,"Breaking Theft.exe");
        }
        Run(MainScene,target,System.Array.IndexOf(args,"-abqCleanProduction")>=0?
            BuildOptions.CleanBuildCache:BuildOptions.None);
    }

    // New release target, never mutate an accepted player. Keep normal product
    // identity to preserve the user's saves without opening them in this task.
    public static void BuildFullAudit()
    {
        if(PlayerSettings.companyName!="ABQ" || PlayerSettings.productName!="Breaking Theft")
            throw new System.InvalidOperationException("QA identity cannot be used for production");
        string folder=Path.GetFullPath("../Windows-FullAudit-20261228");
        if(Directory.Exists(folder))throw new IOException("Full audit release target already exists: "+folder);
        EnsureSkyDefault();
        Run(MainScene,Path.Combine(folder,"Breaking Theft.exe"));
    }
    // Separate QA identity and output directory, so even Unity's own Windows
    // resolution/PlayerPrefs writes cannot target the user's actual game.
    public static void BuildQA()
    {
        var args=System.Environment.GetCommandLineArgs();
        int i=System.Array.IndexOf(args,"-abqQaRunId");
        if(i<0 || i+1>=args.Length ||
            !System.Text.RegularExpressions.Regex.IsMatch(args[i+1],@"\A[A-Za-z0-9][A-Za-z0-9_-]{0,62}\z"))
            throw new System.ArgumentException("BuildQA requires a unique safe -abqQaRunId");
        string id=args[i+1];
        string folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../BuildQA",id));
        if(Directory.Exists(folder)) throw new IOException("QA build folder already exists: "+folder);
        Directory.CreateDirectory(folder);
        string company=PlayerSettings.companyName, product=PlayerSettings.productName;
        bool timing=PlayerSettings.enableFrameTimingStats;
        try
        {
            PlayerSettings.companyName="ABQ QA";
            PlayerSettings.productName="Breaking Theft QA "+id;
            PlayerSettings.enableFrameTimingStats=timing ||
                System.Array.IndexOf(args,"-abqFrameMetrics")>=0;
            EnsureSkyDefault();
            Debug.Log("ABQ QA BUILD identity="+PlayerSettings.companyName+"/"+PlayerSettings.productName+
                " output="+folder+" frameTiming="+PlayerSettings.enableFrameTimingStats);
            // The scene processor's optional control flags must not reuse a
            // previously processed scene or static batches.
            // Traversal test geometry is runtime-only; reuse scene artifacts for iterative pose fixes.
            bool traversalIteration=System.Array.IndexOf(args,"-abqTraversalIncremental")>=0;
            Run(MainScene,Path.Combine(folder,"Breaking Theft QA.exe"),traversalIteration?BuildOptions.None:BuildOptions.CleanBuildCache);
        }
        finally
        {
            PlayerSettings.companyName=company;
            PlayerSettings.productName=product;
            PlayerSettings.enableFrameTimingStats=timing;
            AssetDatabase.SaveAssets();
        }
    }

    static void EnsureSkyDefault()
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
    static void Run(string path,string target,BuildOptions options=BuildOptions.None)
    {
        var result=BuildPipeline.BuildPlayer(new[]{path},Path.GetFullPath(target),BuildTarget.StandaloneWindows64,options);
        Debug.Log("PLAYER BUILD: "+result.summary.result+" errors: "+result.summary.totalErrors);
        if (result.summary.result!=BuildResult.Succeeded) throw new System.Exception("Player build failed");
    }
}
