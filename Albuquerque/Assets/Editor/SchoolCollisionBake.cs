using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;

public static class SchoolCollisionBake
{
    const string MeshAsset="Assets/Art/School/SchoolContactMeshes.asset";
    public static void Install(GameObject school)
    {
        // This packet is a metric, Y-up derivative of exactly the supplied G15 art.
        // The build contains only native pre-cooked meshes and oriented primitives.
        string packet=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Tools/SchoolRepairGround/SchoolContact.final"));
        if(!File.Exists(packet))throw new FileNotFoundException("Missing validated school contact derivative",packet);
        var map=school.GetComponentsInChildren<MeshFilter>(true).GroupBy(x=>x.name).ToDictionary(x=>x.Key,x=>x.First());
        var root=new GameObject("School physical surfaces").transform;root.SetParent(school.transform,false);
        var main=AssetDatabase.LoadAssetAtPath<Mesh>(MeshAsset);
        if(!main){main=new Mesh{name="School contact collection"};AssetDatabase.CreateAsset(main,MeshAsset);}
        var old=AssetDatabase.LoadAllAssetsAtPath(MeshAsset).OfType<Mesh>().ToDictionary(x=>x.name,x=>x);
        int pieces=0,boxes=0,meshCount=0,triangles=0,excluded=0;
        using var r=new BinaryReader(File.OpenRead(packet));
        if(r.ReadInt32()!=0x53474331)throw new InvalidDataException("School contact data header mismatch.");
        int n=r.ReadInt32();
        for(int i=0;i<n;++i)
        {
            string key=Encoding.UTF8.GetString(r.ReadBytes(r.ReadInt32()));int kind=r.ReadInt32(),nv=r.ReadInt32(),nt=r.ReadInt32();
            var v=new Vector3[nv];var ix=new int[nt*3];
            for(int j=0;j<v.Length;j++)v[j]=new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
            for(int j=0;j<ix.Length;j++)ix[j]=r.ReadInt32();
            if(!map.TryGetValue(key,out var source))throw new InvalidOperationException("Art/contact mismatch: "+key);
            if(SchoolDoorBake.IsMovingPart(source.transform)){excluded++;continue;}
            if(kind==3)
            {
                // Compact individual furnishings keep their authored yaw; not the world-aligned renderer bound.
                var b=source.gameObject.AddComponent<BoxCollider>();var bounds=source.sharedMesh.bounds;
                b.center=bounds.center;b.size=bounds.size;boxes++;pieces++;continue;
            }
            bool grade=kind==1 || kind==6;
            var t=new GameObject((grade?"COL_SG_Grade ":"COL_SG_Fixed ")+key).transform;
            t.SetParent(root,false);t.gameObject.layer=0;
            if(kind==4 || kind==6)
            {
                var b=t.gameObject.AddComponent<BoxCollider>(); b.center=(v[0]+v[1])*.5f;b.size=v[1]-v[0];boxes++;
            }
            else
            {
                string id="SchoolGeom"+i.ToString("D4");
                if(!old.TryGetValue(id,out var m)){m=new Mesh{name=id};AssetDatabase.AddObjectToAsset(m,MeshAsset);}
                m.Clear();m.indexFormat=nv>65534?IndexFormat.UInt32:IndexFormat.UInt16;
                m.vertices=v;m.triangles=ix;m.RecalculateBounds();EditorUtility.SetDirty(m);
                var mc=t.gameObject.AddComponent<MeshCollider>();mc.sharedMesh=m;meshCount++;triangles+=nt;
            }
            pieces++;
        }
        // The arts flights consist of individual 66 mm shells with bevelled open
        // joints. A capsule can bridge the joint while an exactly vertical sole
        // ray hits neither tread. Add the genuine flat underside of each tread
        // with a 3 mm overlap, recessed 2 mm. No ramp over visible step tops.
        for(int flight=0;flight<2;flight++) for(int step=0;step<12;step++)
        {
            float dir=flight==0?-1f:1f,run=.29f,rise=4.203f/24f,baseY=flight==0?.285f:2.3865f;
            float x=flight==0?-26.87f:-28.4f,z=flight==0?-9.95f:-13.43f;
            var t=new GameObject($"COL_SG_Seam ART.{flight}_{step+1:00}").transform;t.SetParent(root,false);
            var col=t.gameObject.AddComponent<BoxCollider>();col.size=new Vector3(1.356f,.024f,run+.006f);
            col.center=new Vector3(x,baseY+rise*(step+1)-.014f,z+dir*(step+.5f)*run);
            boxes++;pieces++;
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"ABQ SCHOOL CONTACT BAKE pieces={pieces} primitives={boxes} staticMeshes={meshCount} tris={triangles} excludedMoving={excluded}");
        if(pieces<440 || boxes<160 || meshCount<110)throw new InvalidOperationException("Incomplete semantic collision bake.");
    }
}
