using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEditor;
using UnityEngine;
using ABQ;

// Retain all original vertex positions/normals, material indices, renderer pivots,
// baked grip expressions and acting morphs. Only change weights and the matching
// bone palette at import; old source FBX and .meta remain intact.
internal sealed class RigAnatomyImport : AssetPostprocessor {
    const string Data="Assets/Editor/RigAnatomyWeights.bytes";
    const string Def="Assets/Interface/Resources/NM/AnatomyPhaseII.json";
    public override uint GetVersion()=>2;
    public override int GetPostprocessOrder()=>910;
    static (int,int,int) Cell(Vector3 p)=>(Mathf.RoundToInt(p.x*100000f),Mathf.RoundToInt(p.y*100000f),Mathf.RoundToInt(p.z*100000f));
    void OnPostprocessModel(GameObject model) {
        string actor=assetPath=="Assets/Actor/Walter.fbx"?"Walter":assetPath=="Assets/Actor/Jesse.fbx"?"Jesse":null;
        if(actor==null)return;
        context.DependsOnSourceAsset(Data);context.DependsOnSourceAsset(Def);
        if(!File.Exists(Data)||!File.Exists(Def))throw new InvalidDataException("Phase II anatomical source data incomplete");
        var d=AnatomyDefinition.Parse(File.ReadAllText(Def));
        if(d.bones==null || d.bones.Length<20)throw new InvalidDataException("Phase II empty rig");
        var skins=new Dictionary<string,SkinnedMeshRenderer>(StringComparer.Ordinal);
        var joints=new Dictionary<string,Transform>(StringComparer.Ordinal);
        foreach(var t in model.GetComponentsInChildren<Transform>(true))if(t.name.StartsWith("WW_",StringComparison.Ordinal))joints.Add(t.name,t);
        foreach(var m in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))skins[m.name]=m;
        if(joints.Count!=17)throw new InvalidDataException("Unexpected legacy WW joint count:"+joints.Count);
        var frame=model.GetComponentInChildren<SkinnedMeshRenderer>(true).transform;
        var palette=new AnatomyPalette(d,model.transform,frame,joints);palette.Select(actor=="Jesse");
        using var disk=File.OpenRead(Data);using var zip=new GZipStream(disk,CompressionMode.Decompress);
        using var rd=new BinaryReader(zip);string Token()=>Encoding.UTF8.GetString(rd.ReadBytes(rd.ReadByte()));
        if(Encoding.ASCII.GetString(rd.ReadBytes(4))!="BTAR"||rd.ReadInt32()!=1)throw new InvalidDataException("Phase II weight format");
        int names=rd.ReadByte();var ids=new string[names];for(int i=0;i<names;i++)ids[i]=Token();
        int n=rd.ReadInt32(), mapped=0, matchedTotal=0;
        for(int i=0;i<n;i++){
            string owner=Token(),part=Token();int count=rd.ReadInt32();
            if(count<=0||count>999999)throw new InvalidDataException("Phase II vertex count");
            if(actor!=owner){if(rd.ReadBytes(24*count).Length!=24*count)throw new EndOfStreamException();continue;}
            if(!skins.TryGetValue(part,out var skin))throw new InvalidDataException("Missing actor skin "+part);
            var mesh=skin.sharedMesh; var source=mesh.vertices;var weights=mesh.boneWeights;var oldBones=skin.bones;
            var oldBind=mesh.bindposes;var ext=d.Extra(owner,part);int m=oldBones.Length;
            if(oldBind.Length!=m || weights.Length!=source.Length)throw new InvalidDataException("Phase II unexpected source bind layout "+part);
            var bones=new Transform[m+ext.Length];var bind=new Matrix4x4[bones.Length];Array.Copy(oldBones,bones,m);Array.Copy(oldBind,bind,m);
            for(int j=0;j<ext.Length;j++){var b=palette.Get(ext[j]);bones[m+j]=b;bind[m+j]=b.worldToLocalMatrix*skin.transform.localToWorldMatrix;}
            var local=new Dictionary<string,int>();for(int j=0;j<bones.Length;j++)local[bones[j].name]=j;
            var head=new Dictionary<(int,int,int),int>(source.Length);var next=new int[source.Length];
            for(int j=0;j<source.Length;j++){var k=Cell(source[j]);next[j]=head.TryGetValue(k,out int h)?h:-1;head[k]=j;}
            int matched=0;
            bool Set((int,int,int) k,Vector3 p,BoneWeight w){
                if(!head.TryGetValue(k,out int j))return false;
                bool ok=false;for(;j>=0;j=next[j])if((source[j]-p).sqrMagnitude<9e-12f){weights[j]=w;ok=true;}
                return ok;
            }
            var idx=new int[4];var wt=new float[4];var token=new int[4];
            for(int j=0;j<count;j++){
                var p=new Vector3(rd.ReadSingle(),rd.ReadSingle(),rd.ReadSingle());
                for(int l=0;l<4;l++)token[l]=rd.ReadByte();
                for(int l=0;l<4;l++){int v=rd.ReadUInt16();wt[l]=v/65535f;
                    if(v==0)idx[l]=0;
                    else if(token[l]>=ids.Length||!local.TryGetValue(ids[token[l]],out idx[l]))throw new InvalidDataException($"Missing binding {owner}/{part}/{ids[token[l]]}");
                }
                var w=new BoneWeight {boneIndex0=idx[0],boneIndex1=idx[1],boneIndex2=idx[2],boneIndex3=idx[3],weight0=wt[0],weight1=wt[1],weight2=wt[2],weight3=wt[3]};
                var k=Cell(p);bool ok=Set(k,p,w);
                if(!ok)for(int u=-1;u<2&&!ok;u++)for(int v=-1;v<2&&!ok;v++)for(int z=-1;z<2&&!ok;z++)
                    ok=Set((k.Item1+u,k.Item2+v,k.Item3+z),p,w);
                if(ok)matched++;
            }
            if(matched<count*.975f)throw new InvalidDataException($"Phase II {owner}/{part}: matched {matched}/{count}");
            mesh.bindposes=bind;mesh.boneWeights=weights;skin.bones=bones;mapped++;matchedTotal+=matched;
        }
        Debug.Log($"PHASE II imported {actor}: {joints.Count} source joints + {d.bones.Length} visual deformers, {mapped} weighted skins, {matchedTotal} unique matched points.");
    }
}