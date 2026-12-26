using System;
using UnityEditor;
using UnityEngine;

// Import this exterior layer only. Do not edit the existing residence importer.
internal sealed class WalterExteriorImporter:AssetPostprocessor
{
    const string Root="Assets/Art/WalterExterior/";
    public override int GetPostprocessOrder()=>20;
    void OnPreprocessModel()
    {
        if(!assetPath.StartsWith(Root,StringComparison.Ordinal)||!assetPath.EndsWith(".fbx",StringComparison.OrdinalIgnoreCase))return;
        var model=(ModelImporter)assetImporter;
        model.importAnimation=false;model.importCameras=false;model.importLights=false;
        model.importBlendShapes=false;model.addCollider=false;model.preserveHierarchy=true;
        model.importNormals=ModelImporterNormals.Import;model.importTangents=ModelImporterTangents.CalculateMikk;
        model.isReadable=true;model.materialImportMode=ModelImporterMaterialImportMode.ImportStandard;
        model.materialLocation=ModelImporterMaterialLocation.InPrefab;
    }
    void OnPreprocessTexture()
    {
        if(!assetPath.StartsWith(Root+"Textures/",StringComparison.Ordinal))return;
        var tex=(TextureImporter)assetImporter;string stem=System.IO.Path.GetFileNameWithoutExtension(assetPath);
        bool normal=stem.EndsWith("_Normal",StringComparison.OrdinalIgnoreCase),mask=stem.EndsWith("_Mask",StringComparison.OrdinalIgnoreCase);
        bool repeat=normal||mask||stem.EndsWith("_Base",StringComparison.OrdinalIgnoreCase);
        bool atlas=stem.IndexOf("Atlas",StringComparison.OrdinalIgnoreCase)>=0;
        tex.textureType=normal?TextureImporterType.NormalMap:TextureImporterType.Default;tex.sRGBTexture=!(normal||mask);
        tex.wrapMode=repeat?TextureWrapMode.Repeat:TextureWrapMode.Clamp;tex.mipmapEnabled=true;tex.isReadable=false;
        tex.anisoLevel=repeat?4:8;tex.maxTextureSize=repeat?1024:2048;tex.textureCompression=TextureImporterCompression.CompressedHQ;
        if(atlas){tex.alphaSource=TextureImporterAlphaSource.FromInput;tex.alphaIsTransparency=true;tex.mipMapsPreserveCoverage=true;tex.alphaTestReferenceValue=.32f;
            var p=tex.GetPlatformTextureSettings("Standalone");p.name="Standalone";p.overridden=true;p.maxTextureSize=1024;p.format=TextureImporterFormat.RGBA32;
            p.textureCompression=TextureImporterCompression.Uncompressed;tex.SetPlatformTextureSettings(p);}
    }
}
