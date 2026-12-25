using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEditor;
using UnityEngine;

// Localized facial and drawcord keys. Match neutral position rather than FBX index;
// UV/tangent splits are legitimate copies and receive the same authored change.
internal sealed class CharacterActingImport : AssetPostprocessor
{
    const string Data="Assets/Editor/CharacterActing.bytes";
    public override uint GetVersion()=>1;
    public override int GetPostprocessOrder()=>800; // after JesseFaceImport tangent reconstruction
    static (int,int,int) Cell(Vector3 p)=>(Mathf.RoundToInt(p.x*100000f),Mathf.RoundToInt(p.y*100000f),Mathf.RoundToInt(p.z*100000f));
    sealed class Surface
    {
        internal readonly Mesh mesh;
        readonly Vector3[] source;
        readonly int[] next;
        readonly Dictionary<(int,int,int),int> heads;
        internal Surface(Mesh m){
            mesh=m;source=m.vertices;next=new int[source.Length];
            heads=new Dictionary<(int,int,int),int>(source.Length);
            for(int i=0;i<source.Length;i++){
                var k=Cell(source[i]);next[i]=heads.TryGetValue(k,out int n)?n:-1;heads[k]=i;
            }
        }
        bool Match((int,int,int) cell,Vector3 p,Vector3 d,Vector3[] delta)
        {
            if(!heads.TryGetValue(cell,out int i))return false;
            bool matched=false;
            for(;i>=0;i=next[i])if((source[i]-p).sqrMagnitude<9e-12f){delta[i]=d;matched=true;}
            return matched;
        }
        internal bool Apply(Vector3 p,Vector3 d,Vector3[] delta)
        {
            var c=Cell(p);
            if(Match(c,p,d,delta))return true;
            for(int x=-1;x<=1;x++)for(int y=-1;y<=1;y++)for(int z=-1;z<=1;z++)
                if(Match((c.Item1+x,c.Item2+y,c.Item3+z),p,d,delta))return true;
            return false;
        }
    }

    void OnPostprocessModel(GameObject model)
    {
        string actor=assetPath=="Assets/Actor/Walter.fbx"?"Walter":assetPath=="Assets/Actor/Jesse.fbx"?"Jesse":null;
        if(actor==null)return;
        context.DependsOnSourceAsset(Data);
        using var disk=File.OpenRead(Data);
        using var zip=new GZipStream(disk,CompressionMode.Decompress);
        using var rd=new BinaryReader(zip);
        string Token()=>Encoding.UTF8.GetString(rd.ReadBytes(rd.ReadByte()));
        if(Encoding.ASCII.GetString(rd.ReadBytes(4))!="BTAC" || rd.ReadInt32()!=1)
            throw new InvalidDataException("CharacterActing: unsupported native pose data.");
        var skins=new Dictionary<string,Mesh>(StringComparer.Ordinal);
        foreach(var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            if(skin.sharedMesh)skins[skin.name]=skin.sharedMesh;
        var surfaces=new Dictionary<string,Surface>(StringComparer.Ordinal);
        int entries=rd.ReadInt32();if(entries<1 || entries>75)throw new InvalidDataException("CharacterActing entry count");
        for(int k=0;k<entries;k++){
            string owner=Token(),part=Token(),shape=Token();int count=rd.ReadInt32();
            if(count<1 || count>250000)throw new InvalidDataException("CharacterActing vertex count");
            if(owner!=actor){if(rd.ReadBytes(18*count).Length!=18*count)throw new EndOfStreamException();continue;}
            if(!surfaces.TryGetValue(part,out var surface)){
                if(!skins.TryGetValue(part,out var mesh))throw new InvalidDataException($"CharacterActing: missing {owner}/{part}");
                surfaces.Add(part,surface=new Surface(mesh));
            }
            var delta=new Vector3[surface.mesh.vertexCount];
            int matched=0;
            for(int j=0;j<count;j++){
                var point=new Vector3(rd.ReadSingle(),rd.ReadSingle(),rd.ReadSingle());
                var change=new Vector3(rd.ReadInt16(),rd.ReadInt16(),rd.ReadInt16())*.000001f;
                if(surface.Apply(point,change,delta))matched++;
            }
            // Some Blender-imported loose or unused vertices can be stripped by Unity.
            // A wrong coordinate system/changed topology must never silently deform the actor.
            if(matched<count*.975f)throw new InvalidDataException($"CharacterActing {owner}/{part}/{shape}: matched {matched}/{count}");
            surface.mesh.AddBlendShapeFrame(shape,100f,delta,null,null);
        }
    }
}
