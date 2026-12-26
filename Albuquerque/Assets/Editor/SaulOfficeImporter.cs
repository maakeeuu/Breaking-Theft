using System;
using UnityEditor;
using UnityEngine;

// Keeps normal/data maps linear and never changes imports outside of this authored set.
internal sealed class SaulOfficeImporter : AssetPostprocessor
{
    const string Root = "Assets/Art/SaulOffice/";
    // ArtDefaults removes alpha from ordinary art textures. Run this local
    // policy afterwards so the authored cutout lettering keeps its real alpha.
    public override int GetPostprocessOrder() => 10;
    void OnPreprocessModel()
    {
        if (!assetPath.StartsWith(Root, StringComparison.Ordinal) || !assetPath.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)) return;
        var model = (ModelImporter)assetImporter;
        model.importAnimation = false; model.importCameras = false; model.importLights = false;
        model.importBlendShapes = false; model.addCollider = false; model.preserveHierarchy = true;
        model.importNormals = ModelImporterNormals.Import;
        model.importTangents = ModelImporterTangents.CalculateMikk;
        // The editor bakes render packets once. The import source meshes are NOT in the player prefab.
        model.isReadable = true;
        model.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        model.materialLocation = ModelImporterMaterialLocation.InPrefab;
    }
    void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith(Root + "Textures/", StringComparison.Ordinal)) return;
        var tex = (TextureImporter)assetImporter;
        bool nrm = assetPath.EndsWith("_Normal.png", StringComparison.OrdinalIgnoreCase);
        bool mask = assetPath.EndsWith("_Mask.png", StringComparison.OrdinalIgnoreCase);
        string filename = System.IO.Path.GetFileName(assetPath);
        bool sign = filename.StartsWith("SG_", StringComparison.Ordinal);
        bool windowPrint = filename is "SG_WindowLettering.png" or "SG_WindowOpen.png" or "SG_WindowDoorLettering.png";
        tex.textureType = nrm ? TextureImporterType.NormalMap : TextureImporterType.Default;
        tex.sRGBTexture = !(nrm || mask);
        if (windowPrint) tex.alphaSource = TextureImporterAlphaSource.FromInput;
        tex.alphaIsTransparency = sign && assetPath.Contains("Window");
        tex.wrapMode = sign ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
        tex.mipmapEnabled = true; tex.isReadable = false; tex.anisoLevel = sign ? 8 : 4;
        tex.maxTextureSize = sign ? 2048 : 1024;
        tex.textureCompression = TextureImporterCompression.CompressedHQ;
    }
}
