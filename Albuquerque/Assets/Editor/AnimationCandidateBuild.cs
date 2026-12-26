using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEditor;
using UnityEngine;

// The two previously shipped FBX assets stay byte-identical. Verify the actual
// importer products rather than assuming cache invalidation from a version bump.
public static class AnimationCandidateBuild
{
    static Dictionary<string,List<(string skin,string shape)>> Expected()
    {
        using var stream=File.OpenRead("Assets/Editor/CharacterActing.bytes");
        using var gz=new GZipStream(stream,CompressionMode.Decompress);
        using var r=new BinaryReader(gz);
        string Token()=>Encoding.UTF8.GetString(r.ReadBytes(r.ReadByte()));
        if(Encoding.ASCII.GetString(r.ReadBytes(4))!="BTAC"||r.ReadInt32()!=1)throw new InvalidDataException("Animation binary version");
        int n=r.ReadInt32();if(n<1||n>75)throw new InvalidDataException("Invalid acting entry count");
        var result=new Dictionary<string,List<(string,string)>>{{"Walter",new List<(string,string)>()},{"Jesse",new List<(string,string)>()}};
        for(int i=0;i<n;i++)
        {
            string owner=Token(),skin=Token(),shape=Token();int size=r.ReadInt32();
            if(!result.ContainsKey(owner)||size<1||size>250000)throw new InvalidDataException("Invalid acting definition");
            result[owner].Add((skin,shape));
            if(r.ReadBytes(18*size).Length!=18*size)throw new EndOfStreamException();
        }
        return result;
    }
    static string Missing(string path,List<(string skin,string shape)> defs)
    {
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if(!prefab)return path+" unavailable";
        var maps=new Dictionary<string,Mesh>(StringComparer.Ordinal);
        foreach(var skin in prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            if(skin.sharedMesh)maps[skin.name]=skin.sharedMesh;
        foreach(var c in defs)
            if(!maps.TryGetValue(c.skin,out var m)||m.GetBlendShapeIndex(c.shape)<0)return c.skin+"/"+c.shape;
        var helpers=new HashSet<string>();
        foreach(var t in prefab.GetComponentsInChildren<Transform>(true))helpers.Add(t.name);
        foreach(var name in new[]{"DEF_ClavicleL","DEF_ToeR","DEF_Index2L"})
            if(!helpers.Contains(name))return "missing actual Phase II rig helper "+name;
        string weighted=path.EndsWith("Walter.fbx",StringComparison.Ordinal)?"Tailoring":"JP_Hands";
        if(!maps.TryGetValue(weighted,out var weightedMesh)||weightedMesh.bindposeCount<=17)
            return "missing expanded skin palette on "+weighted;
        return defs.Count==0?"No definitions":null;
    }
    public static void Build()
    {
        // A rig can change weights without changing its bone count. A cache miss or new
        // payload reimports only the two actual source FBX, never scenes or unrelated assets.
        // Store the successful digest under Library, not in source or the shipping package.
        const string stamp="Library/ABQ-Animation-Rig-Import.sha256";
        string current;
        using(var sha=System.Security.Cryptography.SHA256.Create())
        using(var data=File.OpenRead("Assets/Editor/RigAnatomyWeights.bytes"))
            current=BitConverter.ToString(sha.ComputeHash(data)).Replace("-","");
        bool newRig=!File.Exists(stamp)||File.ReadAllText(stamp).Trim()!=current;
        foreach(var pair in Expected())
        {
            var path="Assets/Actor/"+pair.Key+".fbx";
            var missing=Missing(path,pair.Value);
            if(missing!=null||newRig)
            {
                Debug.Log("ANIMATION BUILD refreshing isolated actor import "+path+" missing "+missing);
                AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
                missing=Missing(path,pair.Value);
                if(missing!=null)throw new InvalidDataException("Animation build refused: "+path+" missing "+missing);
            }
            Debug.Log("ANIMATION BUILD checked "+pair.Key+" imported shape definitions="+pair.Value.Count);
        }
        File.WriteAllText(stamp,current);Debug.Log("ANIMATION BUILD verified rig payload SHA256="+current);
        Production.Build();
    }
}