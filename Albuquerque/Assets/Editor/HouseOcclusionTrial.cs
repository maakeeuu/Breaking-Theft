using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
// The trial intentionally uses the legacy 6000.7 bake; never opt production into it.
#pragma warning disable CS0618
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// An opt-in batch build only. No preprocess callback, startup hook or writes to the production scene.
public static class HouseOcclusionTrial
{
    internal const string Scratch = "Assets/ABQOcclusionTrial";
    internal const string SceneCopy = Scratch + "/WhiteResidence.unity";
    const string Archive = "Assets/Art/WhiteHouse.abq";
    static readonly Dictionary<string,int> Walls = new Dictionary<string,int> {
        {"Eggshell",216}, {"Shell__Eggshell",608}, {"Kitchen__Eggshell",48}
    };
    static readonly string[] Rooms = { "Bedroom__", "Nursery__", "Junior__", "Kitchen__", "Garage__",
        "Ensuite__", "Wardrobe__", "Dining__" };

    static void Require(bool condition,string error)
    {
        if (!condition) throw new InvalidOperationException("ABQ PVS: "+error);
    }

    static string Hash(Stream stream)
    {
        using (stream) using (var hash=SHA256.Create())
            return BitConverter.ToString(hash.ComputeHash(stream)).Replace("-","").ToLowerInvariant();
    }

    static string TextHash(string file) => Hash(new MemoryStream(Encoding.UTF8.GetBytes(
        File.ReadAllText(file).Replace("\r\n","\n"))));

    static bool Opaque(MeshRenderer r)
    {
        var mats=r.sharedMaterials;
        return mats.Length==1 && mats[0] && mats[0].shader && mats[0].shader.name=="HDRP/Lit" &&
            mats[0].renderQueue<=2500 && mats[0].GetFloat("_SurfaceType")==0 &&
            mats[0].GetFloat("_AlphaCutoffEnable")==0 && mats[0].GetFloat("_DisplacementMode")==0;
    }

    static void Prepare(Scene scene)
    {
        var roots=scene.GetRootGameObjects();
        Require(scene.path==SceneCopy && SceneManager.sceneCount==1,"only the isolated copied scene may be open");
        var all=roots.SelectMany(go=>go.GetComponentsInChildren<Transform>(true)).ToArray();
        Require(!all.Any(t=>t.GetComponent<OcclusionArea>() || t.GetComponent<OcclusionPortal>() ||
            t.GetComponent<Terrain>()),"unexpected existing area/portal/terrain");
        var wallNames=new HashSet<string>();
        int targets=0;
        var both=StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic;
        foreach (var t in all)
        {
            var go=t.gameObject;
            var flags=GameObjectUtility.GetStaticEditorFlags(go);
            var proposed=flags & ~both; // isStatic=true from the authoring script sets EVERY flag, even on glass.
            var renderer=go.GetComponent<Renderer>();
            var r=renderer as MeshRenderer;
            var mf=go.GetComponent<MeshFilter>();
            var mesh=mf?mf.sharedMesh:null;
            bool original=(flags&StaticEditorFlags.BatchingStatic)!=0 && r && r.enabled && go.activeInHierarchy &&
                t.parent && !t.parent.parent && t.parent.name=="WhiteHouse" && mesh && Opaque(r) &&
                !go.GetComponent<Animator>() && !go.GetComponent<Rigidbody>() && !go.GetComponent<LODGroup>();
            bool archive=original && AssetDatabase.GetAssetPath(mesh)==Archive && mesh.name==go.name;
            bool interior=archive && Rooms.Any(prefix=>go.name.StartsWith(prefix,StringComparison.Ordinal));
            bool seat=original && mesh.name.StartsWith("LnChestnut_cell",StringComparison.Ordinal) &&
                AssetDatabase.GetAssetPath(mesh)==Scratch+"/"+mesh.name+".asset";
            if (archive && Walls.TryGetValue(go.name,out int triangles))
            {
                Require(t.localToWorldMatrix==Matrix4x4.identity && mesh.subMeshCount==1 &&
                    mesh.GetIndexCount(0)==(uint)(triangles*3) &&
                    AssetDatabase.GetAssetPath(r.sharedMaterial)=="Assets/Materials/Eggshell.mat" &&
                    r.shadowCastingMode!=ShadowCastingMode.Off && wallNames.Add(go.name),
                    "ambiguous or changed wall "+go.name);
                proposed |= StaticEditorFlags.OccluderStatic; // only these three actual wall meshes can hide anything
            }
            if (interior || seat) { proposed |= StaticEditorFlags.OccludeeStatic; targets++; }
            if (proposed!=flags) GameObjectUtility.SetStaticEditorFlags(go,proposed);
            // Non-target scene objects must not accidentally become dynamic camera-occludees
            // when their blanket static flags are cleared. Does not unregister their renderers.
            if (renderer && !interior && !seat) renderer.allowOcclusionWhenDynamic=false;
        }
        Require(wallNames.Count==Walls.Count && targets>20,"insufficient verified occluders or interior targets");
        var cam=all.Select(t=>t.GetComponent<Camera>()).SingleOrDefault(c=>c && c.CompareTag("MainCamera"));
        Require(cam && cam.name=="Shoulder camera","expected the single gameplay camera");
        cam.useOcclusionCulling=false; // even this experimental player starts as control unless opted in
        cam.gameObject.AddComponent<ABQ.HousePvsTrialView>();
        var area=new GameObject("ABQ PVS room volume").AddComponent<OcclusionArea>();
        // 6000.7 exposes this switch only as the same serialized field used by
        // Unity's own Occlusion Culling window, not as a public Area property.
        using (var serialized=new SerializedObject(area))
        {
            var volume=serialized.FindProperty("m_IsViewVolume");
            Require(volume!=null && volume.propertyType==SerializedPropertyType.Boolean,"view volume setting missing");
            volume.boolValue=true;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
        area.center=ABQ.HousePvsTrialView.ViewCentre;
        area.size=ABQ.HousePvsTrialView.ViewSize+new Vector3(3,3,3); // guard band at the cutoff
        Debug.Log($"ABQ PVS walls={wallNames.Count} static targets={targets}; doors, panes and actors never occluders");
    }

    // Unity.exe -batchmode -quit -projectPath <isolated checkout>/Albuquerque -abqPvsTrial
    //           -executeMethod HouseOcclusionTrial.Build -logFile ...
    public static void Build()
    {
        Require(Application.isBatchMode && Environment.GetCommandLineArgs().Contains("-abqPvsTrial"),
            "requires a separate batch Editor with -abqPvsTrial");
        Require(Application.unityVersion=="6000.7.1f1","this bake is audited only for 6000.7.1f1");
        Require(EditorUserBuildSettings.activeBuildTarget==BuildTarget.StandaloneWindows64,
            "select -buildTarget Win64 before this build");
        Require(!Directory.Exists(Scratch) && !File.Exists(Scratch+".meta"),"scratch folder already exists");
        bool diagnostics=Environment.GetCommandLineArgs().Contains("-abqPvsProfile");
        string output=Path.GetFullPath(diagnostics?"Library/ABQ-PVS-Profile":"Library/ABQ-PVS-Player");
        Require(!Directory.Exists(output),"trial output already exists; preserve/move it before a new build");
        Require(Hash(File.OpenRead(Archive))=="eb41f57c3179977bbb676385d4ead24c209ab618cca47c7dd535cd84afc6e880" &&
            TextHash("Assets/Art/HouseOpenings.json")=="ab96ac52ce17aa3210cf682d8f997eab191d24c2b2d84954f14246527fbea164",
            "source walls or glass apertures have changed; re-audit before baking");
        Require(File.ReadLines(Production.MainScene).Take(24).Any(l=>l.Trim()=="m_OcclusionCullingData: {fileID: 0}"),
            "production scene already has baked data; refusing to overwrite it");
        Require(!string.IsNullOrEmpty(AssetDatabase.CreateFolder("Assets","ABQOcclusionTrial")),"could not create scratch folder");
        try
        {
            Require(AssetDatabase.CopyAsset(Production.MainScene,SceneCopy),"failed to copy the production scene");
            var scene=EditorSceneManager.OpenScene(SceneCopy,OpenSceneMode.Single);
            StreetFoliageBuild.PreparePvsPartitions(scene); // same six mesh streams/groups as shipping BEFORE PVS bakes IDs
            Prepare(scene);
            StaticOcclusionCulling.smallestOccluder=.8f;
            StaticOcclusionCulling.smallestHole=.09f;
            StaticOcclusionCulling.backfaceThreshold=100f;
            Require(EditorSceneManager.SaveScene(scene),"cannot save copied scene");
            Require(StaticOcclusionCulling.Compute(),"native PVS bake failed; no experimental player built");
            Require(EditorSceneManager.SaveScene(scene),"cannot save native bake");
            scene=EditorSceneManager.OpenScene(SceneCopy,OpenSceneMode.Single);
            long bytes=StaticOcclusionCulling.umbraDataSize;
            Require(bytes>0 && AssetDatabase.GetDependencies(SceneCopy).Any(path=>
                path.StartsWith(Scratch+"/",StringComparison.Ordinal) && path.EndsWith("OcclusionCullingData.asset",StringComparison.Ordinal)),
                "no persisted scene-local native PVS data after reload");
            Production.EnsureDefaultSky();
            var build=BuildPipeline.BuildPlayer(new[]{SceneCopy},Path.Combine(output,"Breaking Theft.exe"),
                BuildTarget.StandaloneWindows64,BuildOptions.CleanBuildCache |
                    (diagnostics?BuildOptions.Development:BuildOptions.None));
            Require(build.summary.result==BuildResult.Succeeded,"experimental player build failed");
            Debug.Log($"ABQ PVS complete: {bytes} bytes, player={output}. Default/control OFF; candidate needs -abqPvsOn.");
        }
        finally
        {
            // Do not save unrelated scenes; delete ONLY the folder created above.
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            if (!AssetDatabase.DeleteAsset(Scratch)) Debug.LogWarning("ABQ PVS: remove trial scratch folder in this checkout");
        }
    }
}

#pragma warning restore CS0618
