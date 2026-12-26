using System;
using System.IO;
using UnityEditor;
using UnityEngine;

internal sealed class ElCaminoImporter : AssetPostprocessor
{
    const string Root="Assets/Art/JesseElCamino/";
    public override int GetPostprocessOrder()=>20;

    void OnPreprocessModel()
    {
        if(!assetPath.StartsWith(Root,StringComparison.Ordinal)||!assetPath.EndsWith(".fbx",StringComparison.OrdinalIgnoreCase))return;
        var model=(ModelImporter)assetImporter;
        model.importAnimation=false;
        model.importCameras=false;
        model.importLights=false;
        model.importBlendShapes=false;
        model.addCollider=false;
        model.preserveHierarchy=true;
        model.bakeAxisConversion=true;
        model.globalScale=1;
        model.useFileScale=true;
        model.meshCompression=ModelImporterMeshCompression.Off;
        // Runtime pane/impact/dent queries read the authored mesh streams.
        model.isReadable=true;
        model.importNormals=ModelImporterNormals.Import;
        model.importTangents=ModelImporterTangents.CalculateMikk;
        model.materialImportMode=ModelImporterMaterialImportMode.ImportStandard;
        model.materialLocation=ModelImporterMaterialLocation.InPrefab;
    }

    void OnPreprocessTexture()
    {
        if(!assetPath.StartsWith(Root+"Textures/",StringComparison.Ordinal))return;
        var texture=(TextureImporter)assetImporter;
        string name=Path.GetFileNameWithoutExtension(assetPath);
        bool normal=name.IndexOf("normal",StringComparison.OrdinalIgnoreCase)>=0;
        bool mask=name.IndexOf("mask",StringComparison.OrdinalIgnoreCase)>=0;
        texture.textureType=normal?TextureImporterType.NormalMap:TextureImporterType.Default;
        texture.sRGBTexture=!normal&&!mask;
        texture.alphaSource=TextureImporterAlphaSource.FromInput;
        texture.alphaIsTransparency=!normal&&!mask;
        texture.mipmapEnabled=true;
        texture.isReadable=false;
        texture.anisoLevel=8;
        texture.maxTextureSize=4096;
        texture.textureCompression=TextureImporterCompression.CompressedHQ;
        texture.wrapMode=name.IndexOf("atlas",StringComparison.OrdinalIgnoreCase)>=0||name.IndexOf("decal",StringComparison.OrdinalIgnoreCase)>=0?TextureWrapMode.Clamp:TextureWrapMode.Repeat;
    }
}
