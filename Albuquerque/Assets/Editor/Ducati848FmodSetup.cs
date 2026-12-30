using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;

public static class Ducati848FmodSetup
{
    static AddRequest request;
    static double deadline;
    public static void RelinkPackage()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Run the setup in batch mode only.");
        const string relative = "file:../LocalPackages/fmodstudio20400.tgz";
        string tgz = Path.GetFullPath(Path.Combine(Application.dataPath, "../LocalPackages/fmodstudio20400.tgz"));
        if (!File.Exists(tgz)) throw new FileNotFoundException(tgz);
        Debug.Log("DUCATI FMOD UPM relink " + relative);
        request = Client.Add(relative);
        deadline = EditorApplication.timeSinceStartup + 180;
        EditorApplication.update += Poll;
    }
    static void Poll()
    {
        if (request == null) return;
        if (!request.IsCompleted)
        {
            if (EditorApplication.timeSinceStartup <= deadline) return;
            EditorApplication.update -= Poll;
            Debug.LogError("DUCATI FMOD UPM relink timed out"); EditorApplication.Exit(2); return;
        }
        EditorApplication.update -= Poll;
        if (request.Status == StatusCode.Success)
        {
            Debug.Log($"DUCATI FMOD UPM OK {request.Result.name}@{request.Result.version} path={request.Result.resolvedPath}");
            EditorApplication.Exit(request.Result.name == "com.fmod.fmod-for-unity.v204" && request.Result.version == "2.4.0" ? 0 : 3);
        }
        else { Debug.LogError("DUCATI FMOD UPM failed: " + request.Error?.message); EditorApplication.Exit(1); }
    }

#if ABQ_FMOD
    public static void ConfigureBanks()
    {
        if (FMOD.VERSION.number != 0x00020400) throw new InvalidOperationException("Expected native 2.04.00 binding.");
        string bankPath = Path.GetFullPath(Path.Combine(Application.dataPath, "../FMODBanks/Desktop"));
        foreach (var name in new[] {"Master.bank","Master.strings.bank","Ducati848.bank"})
            if (!File.Exists(Path.Combine(bankPath,name))) throw new FileNotFoundException(name);
        var s = FMODUnity.Settings.Instance;
        s.HasSourceProject = false;
        s.HasPlatforms = false;
        s.SourceProjectPath = string.Empty;
        s.SourceBankPath = "FMODBanks/Desktop";
        s.ImportType = FMODUnity.ImportType.StreamingAssets;
        s.TargetBankFolder = "DucatiFMOD";
        s.BankLoadType = FMODUnity.BankLoadType.All;
        s.AutomaticSampleLoading = true;
        s.HideSetupWizard = true; // Unity audio intentionally coexists.
        s.EnableErrorCallback = true; 
        s.StopEventsOutsideMaxDistance = false; // Runtime handles distance and lifetime.
        EditorUtility.SetDirty(s);
        AssetDatabase.SaveAssets();
        FMODUnity.EventManager.RefreshBanks();
        FMODUnity.EventManager.CopyToStreamingAssets(BuildTarget.StandaloneWindows64);
        EditorUtility.SetDirty(s);
        AssetDatabase.SaveAssets(); 
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        Debug.Log($"DUCATI FMOD SETTINGS source={s.SourceBankPath} master={string.Join(",",s.MasterBanks)} banks={string.Join(",",s.Banks)} target={s.TargetBankFolder} load={s.BankLoadType} sample={s.AutomaticSampleLoading}");
        if (!s.MasterBanks.Any(x =>x.Contains("Master",StringComparison.OrdinalIgnoreCase)) || !s.Banks.Any(x=>x.Contains("Ducati848",StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("FMOD event cache did not discover expected banks.");
    }
#endif
}
