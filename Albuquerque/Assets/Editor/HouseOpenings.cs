using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEditor.AssetImporters;

// Split only two broad faces of each measured board. The rest of the archive,
// subasset identifiers and physical collision proxies remain exactly as authored.
internal static class HouseOpenings
{
    internal const string Source = "Assets/Art/WhiteHouse.abq";
    const string Insets = "Assets/Art/HouseOpenings.json";
    [Serializable] internal sealed class Group { public string name; public float[] old, add; public int[] tris; }
    [Serializable] sealed class Data { public Group[] groups; }

    internal static Dictionary<string,Group> Read(AssetImportContext ctx)
    {
        if (ctx.assetPath != Source) return null;
        ctx.DependsOnSourceAsset(Insets);
        var result = new Dictionary<string,Group>(StringComparer.Ordinal);
        foreach (var group in JsonUtility.FromJson<Data>(File.ReadAllText(Insets)).groups)
            result.Add(group.name,group);
        return result;
    }

    internal static void Apply(Group g, ref Vector3[] positions, ref Vector3[] normals,
                               ref Vector2[] uvs, ref int[] triangles)
    {
        if (g.old.Length != 64 || g.add.Length % 8 != 0 || g.tris.Length % 3 != 0)
            throw new InvalidDataException("Malformed house inset: " + g.name);
        // Match original position, corner normal AND UV before removing anything.
        // Vertex and triangle order can change on re-export without changing this fit.
        var old = new Dictionary<int,int>();
        const float epsilon2 = 4e-10f; // 0.02 mm in model space
        for (int j=0;j<8;j++)
        {
            int k=j*8, found=-1;
            var p=new Vector3(g.old[k],g.old[k+1],g.old[k+2]);
            var n=new Vector3(g.old[k+3],g.old[k+4],g.old[k+5]);
            var uv=new Vector2(g.old[k+6],g.old[k+7]);
            for (int i=0;i<positions.Length;i++)
                if ((positions[i]-p).sqrMagnitude<epsilon2 && (normals[i]-n).sqrMagnitude<epsilon2
                    && (uvs[i]-uv).sqrMagnitude<epsilon2)
                {
                    if (found>=0) throw new InvalidDataException("Ambiguous house inset: " + g.name);
                    found=i;
                }
            if (found<0) throw new InvalidDataException("House opening changed; regenerate inset: " + g.name);
            old.Add(found,j/4);
        }
        var result = new List<int>(triangles.Length+g.tris.Length);
        int[] removed={0,0};
        for (int i=0;i<triangles.Length;i+=3)
        {
            int a=triangles[i], b=triangles[i+1], c=triangles[i+2];
            if (old.TryGetValue(a,out int face) && old.TryGetValue(b,out int fb) && old.TryGetValue(c,out int fc)
                && face==fb && face==fc) { removed[face]++; continue; }
            result.Add(a); result.Add(b); result.Add(c);
        }
        if (removed[0]!=2 || removed[1]!=2)
            throw new InvalidDataException("House opening topology changed: " + g.name);
        int offset=positions.Length, nAdd=g.add.Length/8;
        Array.Resize(ref positions,offset+nAdd); Array.Resize(ref normals,offset+nAdd); Array.Resize(ref uvs,offset+nAdd);
        for (int i=0;i<nAdd;i++)
        {
            int k=i*8;
            positions[offset+i]=new Vector3(g.add[k],g.add[k+1],g.add[k+2]);
            normals[offset+i]=new Vector3(g.add[k+3],g.add[k+4],g.add[k+5]);
            uvs[offset+i]=new Vector2(g.add[k+6],g.add[k+7]);
        }
        foreach (int i in g.tris)
        {
            if ((uint)i >= (uint)nAdd) throw new InvalidDataException("Bad house inset index: " + g.name);
            result.Add(offset+i);
        }
        triangles=result.ToArray();
    }
}
