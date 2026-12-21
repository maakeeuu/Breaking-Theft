using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;
using UnityEngine.Rendering;

[ScriptedImporter(2,"abq")]
public class HouseImporter:ScriptedImporter
{
    // Geometry is split by room and surface in Blender. Corner normals and UV seams stay intact.
    public override void OnImportAsset(AssetImportContext ctx)
    {
        using var f=File.OpenRead(ctx.assetPath);
        using var stream=new GZipStream(f,CompressionMode.Decompress);
        using var src=new BinaryReader(stream);
        int count=src.ReadInt32();
        var root=new GameObject("White Residence");
        ctx.AddObjectToAsset("House",root);
        ctx.SetMainObject(root);
        for(int i=0;i<count;i++)
        {
            string key=Encoding.UTF8.GetString(src.ReadBytes(src.ReadInt32()));
            int n=src.ReadInt32(),m=src.ReadInt32();
            var pos=new Vector3[n];var normals=new Vector3[n];var uv=new Vector2[n];
            var indices=new int[m];
            for(int j=0;j<n;j++)
            {
                pos[j]=new Vector3(src.ReadSingle(),src.ReadSingle(),src.ReadSingle());
                normals[j]=new Vector3(src.ReadSingle(),src.ReadSingle(),src.ReadSingle());
                uv[j]=new Vector2(src.ReadSingle(),src.ReadSingle());
            }
            System.Buffer.BlockCopy(src.ReadBytes(m*4),0,indices,0,m*4);
            var mesh=new Mesh{name=key,indexFormat=n>65534?IndexFormat.UInt32:IndexFormat.UInt16,
                vertices=pos,normals=normals,uv=uv,triangles=indices};
            mesh.RecalculateTangents(); mesh.RecalculateBounds();
            // The archive sorts vertices by position. Restore locality for the GPU vertex cache.
            mesh.Optimize();
            ctx.AddObjectToAsset("geo"+key,mesh);
            var child=new GameObject(key,typeof(MeshFilter),typeof(MeshRenderer));
            child.transform.SetParent(root.transform,false);
            child.GetComponent<MeshFilter>().sharedMesh=mesh;
        }
    }
}

public sealed class ArtDefaults:AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        const string nm = "Assets/Interface/Resources/NM/";
        if(assetPath.StartsWith(nm) && Path.GetFileName(assetPath) is
            "Vela.png" or "Lcd.png" or "ClockFaces.png" or "JessePortrait.png" or "Star.png" or "StarLcd.png" or "StarFront.png" or "StarBack.png")
        {
            var display = assetPath == nm+"Lcd.png" || assetPath == nm+"StarLcd.png" || assetPath == nm+"ClockFaces.png";
            var ui = (TextureImporter)assetImporter;
            if(assetPath.StartsWith(nm+"Star")) ui.maxTextureSize = 4096;
            ui.npotScale = TextureImporterNPOTScale.None;
            ui.filterMode = FilterMode.Bilinear;
            ui.wrapMode = TextureWrapMode.Clamp;
            ui.alphaIsTransparency = !display && assetPath != nm+"StarFront.png" && assetPath != nm+"StarBack.png";
            ui.mipmapEnabled = !display;
            if (display)
            {
                // D3D cannot sample 24-bit RGB. Match the runtime LCD for GPU region copies.
                var desktop = ui.GetPlatformTextureSettings("Standalone");
                desktop.overridden = true;
                desktop.maxTextureSize = ui.maxTextureSize;
                desktop.format = TextureImporterFormat.RGBA32;
                ui.SetPlatformTextureSettings(desktop);
            }
            ui.textureCompression = assetPath == nm+"StarFront.png" || assetPath == nm+"StarBack.png"
                ? TextureImporterCompression.CompressedHQ : TextureImporterCompression.Uncompressed;
            return;
        }
        if(!assetPath.StartsWith("Assets/Art/")&&!assetPath.StartsWith("Assets/Actor/"))return;
        var t=(TextureImporter)assetImporter;
        t.npotScale=TextureImporterNPOTScale.None;
        t.maxTextureSize=4096;
        t.alphaSource=TextureImporterAlphaSource.None;
        t.anisoLevel=8;
        t.textureCompression=TextureImporterCompression.CompressedHQ;
        bool canopy=assetPath=="Assets/Art/Canopy.png";
        if(canopy || assetPath.EndsWith("/JPGroom.png"))
        {
            t.alphaSource=TextureImporterAlphaSource.FromInput;
            t.alphaIsTransparency=true;
            t.mipMapsPreserveCoverage=true;
            t.alphaTestReferenceValue=canopy?.49f:.31f;
        }
        if(assetPath.EndsWith("_Mask.png"))
        {
            t.sRGBTexture=false;
            t.alphaSource=TextureImporterAlphaSource.FromInput;
            t.alphaIsTransparency=false;
        }
        if(assetPath.Contains("_Normal.")) t.textureType=TextureImporterType.NormalMap;
    }
    void OnPreprocessModel()
    {
        if(assetPath!="Assets/Actor/Walter.fbx" && assetPath!="Assets/Actor/Jesse.fbx")return;
        var model=(ModelImporter)assetImporter;
        model.optimizeGameObjects=false;model.animationType=ModelImporterAnimationType.Generic;
        model.importAnimation=false;model.importCameras=false;model.importLights=false;
        model.materialImportMode=ModelImporterMaterialImportMode.ImportStandard;
    }
}
