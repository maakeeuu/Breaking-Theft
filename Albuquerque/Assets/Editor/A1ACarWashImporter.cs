using System;
using UnityEditor;
using UnityEngine;

// A1A-specific import settings. No existing game asset is touched.
internal sealed class A1ACarWashImporter : AssetPostprocessor
{
    const string Root = "Assets/Art/A1ACarWash/";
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
    }
}
