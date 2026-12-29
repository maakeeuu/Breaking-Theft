using System;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

public static class Ducati848Delivery
{
    // Ordinary production player, isolated output. No user build is overwritten
    // and no QA identity or development flag is carried into this player.
    public static void Build()
    {
        var args=Environment.GetCommandLineArgs();
        int i=Array.IndexOf(args,"-abqDucatiDeliveryId");
        if(i<0||i+1>=args.Length||!Regex.IsMatch(args[i+1],@"\A[A-Za-z0-9][A-Za-z0-9_-]{0,80}\z"))
            throw new ArgumentException("Unique -abqDucatiDeliveryId required");
        string basePath=Path.GetFullPath(Path.Combine(Application.dataPath,"../../../Builds"));
        string folder=Path.GetFullPath(Path.Combine(basePath,args[i+1]));
        if(!folder.StartsWith(basePath+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)||Directory.Exists(folder))
            throw new IOException("Delivery output already exists or is invalid: "+folder);
        if(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Vehicles/Ducati848.prefab")==null)
            throw new InvalidDataException("Approved Ducati prefab missing");
        var defaults=GraphicsSettings.GetRenderPipelineSettings<HDRPDefaultVolumeProfileSettings>().volumeProfile;
        if(!defaults||!defaults.Has<ABQ.SandiaSky>())
            throw new InvalidDataException("HDRP default sky profile must be prepared by QA first");
        if(PlayerSettings.companyName!="ABQ"||PlayerSettings.productName!="Breaking Theft")
            throw new InvalidDataException("Unexpected production identity: "+PlayerSettings.companyName+"/"+PlayerSettings.productName);
        Directory.CreateDirectory(folder);
        string target=Path.Combine(folder,"Breaking Theft.exe");
        var report=BuildPipeline.BuildPlayer(new[]{Production.MainScene},target,BuildTarget.StandaloneWindows64,BuildOptions.None);
        Debug.Log("DUCATI PRODUCTION BUILD: "+report.summary.result+" errors: "+report.summary.totalErrors+" target: "+target);
        if(report.summary.result!=BuildResult.Succeeded||report.summary.totalErrors!=0)throw new Exception("Ducati production build failed");
    }
}

