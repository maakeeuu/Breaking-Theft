using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace ABQ
{
    [ScriptedImporter(2,"abqset")]
    public sealed class StreetSetImporter : ScriptedImporter
    {
#pragma warning disable 0649
        [Serializable] sealed class Spec
        {
            public string name,color,tex,mask,normal;
            public float metal,smooth,alpha,glow,scale,bump,clip;
            public bool two;
        }
        [Serializable] sealed class Section { public string name; public int count; }
        [Serializable] sealed class Model { public string name; public int vertices; public Section[] slots; }
        [Serializable] sealed class Manifest
        {
            public Spec[] materials;
            public Model[] models;
            public StreetSet.Datum[] proxies,points;
        }
#pragma warning restore 0649

        static Material Surface(AssetImportContext ctx,Spec s)
        {
            Texture2D Read(string path)
            {
                if(string.IsNullOrEmpty(path))return null;
                string file="Assets/"+path;
                ctx.DependsOnArtifact(file);
                var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(file);
                if(!texture)throw new InvalidDataException("Missing texture "+file);
                return texture;
            }
            var m=new Material(Shader.Find("HDRP/Lit")){name=s.name,enableInstancing=true};
            bool glass=s.alpha<1;
            if(!ColorUtility.TryParseHtmlString("#"+s.color,out var color))throw new InvalidDataException(s.name);
            color.a=s.alpha;
            m.SetColor("_BaseColor",color);
            m.SetFloat("_Metallic",s.metal);
            m.SetFloat("_Smoothness",s.smooth);
            if(s.name.StartsWith("Enamel",StringComparison.Ordinal))m.SetFloat("_CoatMask",.58f);
            m.SetFloat("_DoubleSidedEnable",s.two?1:0);
            m.SetFloat("_SurfaceType",glass?1:0);
            m.SetFloat("_BlendMode",0);
            m.SetFloat("_ZWrite",glass?0:1);
            m.SetFloat("_TransparentZWrite",0);
            m.renderQueue=glass?(int)RenderQueue.Transparent:(int)RenderQueue.Geometry;
            var tex=Read(s.tex);
            if(tex)
            {
                m.SetTexture("_BaseColorMap",tex);
                m.SetTextureScale("_BaseColorMap",Vector2.one*s.scale);
            }
            if(s.clip>0)
            {
                m.SetFloat("_AlphaCutoffEnable",1);
                m.SetFloat("_AlphaCutoff",s.clip);
                m.SetFloat("_AlphaCutoffShadow",s.clip);
                m.renderQueue=(int)RenderQueue.AlphaTest;
            }
            if(!string.IsNullOrEmpty(s.normal))
            {
                m.SetTexture("_NormalMap",Read(s.normal));
                m.SetFloat("_NormalScale",s.bump);
            }
            if(!string.IsNullOrEmpty(s.mask))
            {
                m.SetTexture("_MaskMap",Read(s.mask));
                m.SetFloat("_MetallicRemapMin",0);
                m.SetFloat("_MetallicRemapMax",1);
                m.SetFloat("_SmoothnessRemapMin",0);
                m.SetFloat("_SmoothnessRemapMax",1);
            }
            if(s.glow>0)
            {
                m.SetFloat("_UseEmissiveIntensity",0);
                m.SetColor("_EmissiveColor",color.linear*s.glow);
                if(tex)m.SetTexture("_EmissiveColorMap",tex);
            }
            HDMaterial.ValidateMaterial(m);
            return m;
        }

        public override void OnImportAsset(AssetImportContext ctx)
        {
            using var input=new BinaryReader(new GZipStream(File.OpenRead(ctx.assetPath),CompressionMode.Decompress));
            if(Encoding.ASCII.GetString(input.ReadBytes(4))!="BTK1")throw new InvalidDataException(ctx.assetPath);
            var data=JsonUtility.FromJson<Manifest>(Encoding.UTF8.GetString(input.ReadBytes(input.ReadInt32())));
            var set=ScriptableObject.CreateInstance<StreetSet>();
            set.name=Path.GetFileNameWithoutExtension(ctx.assetPath);
            ctx.AddObjectToAsset("Set",set);
            ctx.SetMainObject(set);
            set.proxies=data.proxies;
            set.points=data.points;
            var palette=new Dictionary<string,Material>();
            set.finishes=new Material[data.materials.Length];
            for(int i=0;i<set.finishes.Length;i++)
            {
                var m=set.finishes[i]=Surface(ctx,data.materials[i]);
                palette.Add(m.name,m);
                ctx.AddObjectToAsset("Material/"+m.name,m);
            }
            set.models=new StreetSet.Part[data.models.Length];
            for(int i=0;i<set.models.Length;i++)
            {
                var row=data.models[i];
                int n=row.vertices;
                var mesh=new Mesh{name=row.name,indexFormat=n>65534?IndexFormat.UInt32:IndexFormat.UInt16};
                var vertices=new Vector3[n];
                var normals=new Vector3[n];
                var uv=new Vector2[n];
                for(int v=0;v<n;v++)
                {
                    vertices[v]=new(input.ReadSingle(),input.ReadSingle(),input.ReadSingle());
                    normals[v]=new(input.ReadSingle(),input.ReadSingle(),input.ReadSingle());
                    uv[v]=new(input.ReadSingle(),input.ReadSingle());
                }
                mesh.vertices=vertices;mesh.normals=normals;mesh.uv=uv;
                var materials=new Material[row.slots.Length];
                mesh.subMeshCount=materials.Length;
                for(int s=0;s<materials.Length;s++)
                {
                    var slot=row.slots[s];
                    var tri=new int[slot.count];
                    for(int t=0;t<tri.Length;t++)tri[t]=input.ReadInt32();
                    mesh.SetTriangles(tri,s,false);
                    materials[s]=palette[slot.name];
                }
                mesh.RecalculateBounds();
                mesh.RecalculateTangents();
                mesh.Optimize();
                bool crumple=set.name=="Fleet" && mesh.name.EndsWith("0",StringComparison.Ordinal)
                    && !mesh.name.Contains("Wheel");
                if(!crumple && !mesh.name.StartsWith("Collision_",StringComparison.Ordinal))mesh.UploadMeshData(true);
                ctx.AddObjectToAsset("Mesh/"+row.name,mesh);
                set.models[i]=new StreetSet.Part{mesh=mesh,materials=materials};
            }
            if(input.BaseStream.ReadByte()!=-1)throw new InvalidDataException(ctx.assetPath+" trailing bytes");
        }
    }

    sealed class StreetFinishImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if(!assetPath.StartsWith("Assets/Art/StreetLife/",StringComparison.Ordinal))return;
            var t=(TextureImporter)assetImporter;
            t.mipmapEnabled=true;
            t.anisoLevel=8;
            t.maxTextureSize=4096;
            t.textureCompression=TextureImporterCompression.CompressedHQ;
            t.sRGBTexture=!assetPath.EndsWith("_Mask.png",StringComparison.Ordinal);
            if(Path.GetFileNameWithoutExtension(assetPath).EndsWith("_Normal",StringComparison.Ordinal))
            {
                t.textureType=TextureImporterType.NormalMap;
                t.sRGBTexture=false;
            }
            if(assetPath.Contains("/CO_") || assetPath.Contains("/Selvedge") || assetPath.Contains("/Cut"))
                t.streamingMipmaps=true;
            if(assetPath.EndsWith("_Cutout.png",StringComparison.Ordinal))
            {
                t.alphaIsTransparency=true;
                t.mipMapsPreserveCoverage=true;
                t.alphaTestReferenceValue=.48f;
            }
        }
    }
}
