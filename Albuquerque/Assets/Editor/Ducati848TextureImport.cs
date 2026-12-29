using System;
using UnityEditor;
using UnityEngine;

// Ducati detail alpha contains tangent-normal X data, never opacity.
// Scope strictly the new vehicle directory and detail map naming contract.
internal sealed class Ducati848TextureImport : AssetPostprocessor
{
    const string Root = "Assets/Art/Ducati848/Textures/";
    public override int GetPostprocessOrder()=>20;

    void OnPreprocessTexture()
    {
        if(!assetPath.StartsWith(Root,StringComparison.Ordinal) ||
           !assetPath.EndsWith("_Detail.png",StringComparison.OrdinalIgnoreCase)) return;

        var tex=(TextureImporter)assetImporter;
        tex.textureType=TextureImporterType.Default;
        tex.sRGBTexture=false;
        tex.alphaSource=TextureImporterAlphaSource.FromInput;
        tex.alphaIsTransparency=false;
        tex.mipmapEnabled=true;
        tex.mipMapsPreserveCoverage=false;
        tex.isReadable=false;
        tex.wrapMode=TextureWrapMode.Repeat;
        tex.filterMode=FilterMode.Trilinear;
        tex.anisoLevel=8;
        tex.npotScale=TextureImporterNPOTScale.None;
        tex.maxTextureSize=assetPath.EndsWith("TireRubber_Detail.png",StringComparison.OrdinalIgnoreCase)?2048:1024;
        tex.textureCompression=TextureImporterCompression.CompressedHQ;
        var platform=tex.GetPlatformTextureSettings("Standalone");
        platform.name="Standalone";
        platform.overridden=true;
        platform.maxTextureSize=tex.maxTextureSize;
        platform.format=TextureImporterFormat.BC7;
        platform.compressionQuality=100;
        tex.SetPlatformTextureSettings(platform);
    }
}
