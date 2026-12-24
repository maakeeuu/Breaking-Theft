using System;
using UnityEditor;
using UnityEngine;

// Jesse-specific import settings. No existing game asset is touched.
internal sealed class JesseHouseImporter : AssetPostprocessor
{
    const string Root = "Assets/Art/JesseHouse/";
    void OnPreprocessModel()
    {
        if(!assetPath.StartsWith(Root,StringComparison.Ordinal) || !assetPath.EndsWith(".fbx",StringComparison.OrdinalIgnoreCase))return;
        var model=(ModelImporter)assetImporter;
        model.importAnimation=false;model.importCameras=false;model.importLights=false;
        model.importBlendShapes=false;model.addCollider=false;model.preserveHierarchy=true;
        model.importNormals=ModelImporterNormals.Import;
        model.importTangents=ModelImporterTangents.CalculateMikk;
        // The player references baked mesh packets rather than source FBX roots.
        model.isReadable=true;
        model.materialImportMode=ModelImporterMaterialImportMode.ImportStandard;
        model.materialLocation=ModelImporterMaterialLocation.InPrefab;
    }
    void OnPreprocessTexture()
    {
        if(!assetPath.StartsWith(Root+"Textures/",StringComparison.Ordinal))return;
        var tex=(TextureImporter)assetImporter;
        string stem=System.IO.Path.GetFileNameWithoutExtension(assetPath);
        bool nrm=stem.EndsWith("_Normal",StringComparison.OrdinalIgnoreCase);
        bool mask=stem.EndsWith("_Mask",StringComparison.OrdinalIgnoreCase);
        bool tile=nrm||mask||stem.EndsWith("_Base",StringComparison.OrdinalIgnoreCase);
        tex.textureType=nrm?TextureImporterType.NormalMap:TextureImporterType.Default;
        tex.sRGBTexture=!(nrm||mask);
        // Keep tiled PBR maps repeating; preserve transparent graphic borders.
        tex.alphaIsTransparency=!tile && assetPath.EndsWith(".png",StringComparison.OrdinalIgnoreCase);
        tex.wrapMode=tile?TextureWrapMode.Repeat:TextureWrapMode.Clamp;
        tex.mipmapEnabled=true;tex.isReadable=false;tex.anisoLevel=tile?4:8;
        tex.maxTextureSize=tile?1024:2048;
        tex.textureCompression=TextureImporterCompression.CompressedHQ;
        if(stem=="JHS_LeafAtlas")
        {
            // This original atlas has a meaningful PNG alpha channel.
            // Unity's default persisted alphaUsage was None, turning the
            // leaf cards into black rectangles despite correct Lit clip.
            tex.alphaSource=TextureImporterAlphaSource.FromInput;
            tex.alphaIsTransparency=true;
            tex.mipmapEnabled=true;tex.mipMapsPreserveCoverage=true;
            tex.alphaTestReferenceValue=.32f;
            // One 1024 atlas: explicit RGBA keeps the cutout channel on
            // the owner's Windows RX580 without touching other textures.
            var platform=tex.GetPlatformTextureSettings("Standalone");
            platform.name="Standalone";platform.overridden=true;
            platform.maxTextureSize=1024;platform.format=TextureImporterFormat.RGBA32;
            platform.textureCompression=TextureImporterCompression.Uncompressed;
            tex.SetPlatformTextureSettings(platform);
        }
    }
}
