using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace ABQ
{
    // Extract the existing Blender faces after foliage partitioning but before
    // Unity static batching. No procedural replacements and no runtime slicing.
    [BuildCallbackVersion(1)]
    public sealed class StreetHomeBake : IProcessSceneWithReport
    {
        const string Output="Assets/Game/Resources/ABQ/HomeProps.asset";
        const string Fixed="Home fixtures";
        const int Grille=9,Cartons=10;
        static readonly Vector2[] Centres={
            new(-1.7247f,7.2287f),new(.8257f,14.908f),new(2.1355f,14.9473f),
            new(-.8339f,8.2963f),new(-2.737f,8.182f),new(-1.7247f,9.1353f),new(1.5146f,16.0227f),
            new(-1.782f,8.182f),new(1.47f,15.28f),new(17.342f,14.296f),
            new(5.236f,-6.281f),new(5.971f,-6.433f),new(8.995f,-2.875f),new(9.238f,-2.217f)
        };
        static readonly int[] AuditedTriangles={624,864,864,624,624,624,864,1448,3716,1022,108,156,108,156};
        static readonly HashSet<string> Surfaces=new(){
            "Backyard__YMetal","Backyard__YEnamel","Backyard__YMesh","Backyard__YCanvas",
            "Backyard__YRose","Backyard__YGreen","Backyard__YSteel",
            "Garage__GCorrugated","Garage__GKraft","Garage__Milk","Garage__Shadow"
        };

        public int callbackOrder=>-190;
        public void OnProcessScene(Scene scene,BuildReport report)
        {
            if(report==null || !BuildPipeline.isBuildingPlayer || scene.path!="Assets/WhiteResidence.unity")return;
            Prepare(scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Transform>(true))
                .Single(t=>t.name=="WhiteHouse"));
        }
        [InitializeOnLoadMethod]
        static void RegisterEditorPlay()=>HomeProps.PrepareInEditor=Prepare;

        static float Distance(Vector3 p,int i)
        {
            var c=Centres[i];
            float dx=p.x-c.x,dz=p.z-c.y;
            return dx*dx+dz*dz;
        }
        static int Owner(bool garage,Vector3 a,Vector3 b,Vector3 c)
        {
            Vector3 p=(a+b+c)/3f;
            if(garage)
            {
                if(p.y>1 || p.z>=-1.8f)return -1;
                // The two front cartons overlap in projection. Their upper
                // flaps and folded side tabs belong to different stacks.
                float high=Mathf.Max(a.z,Mathf.Max(b.z,c.z));
                float low=Mathf.Min(a.z,Mathf.Min(b.z,c.z));
                bool first=Mathf.Min(a.x,Mathf.Min(b.x,c.x))<5.58f || high>-6.15f;
                for(int i=Cartons;i<Centres.Length;i++)
                {
                    if(i<Cartons+2 && first!=(i==Cartons))continue;
                    var centre=Centres[i];
                    if(Mathf.Abs(p.x-centre.x)<.49f && high-centre.y<.272f && centre.y-low<.272f)return i;
                }
                return -1;
            }
            if(p.y>1.05f || p.z>16.6f || p.z<6.7f)return -1;
            if(Distance(p,Grille)<.37f*.37f)return Grille;
            // Keep every triangle of a tabletop together, even beside a seat.
            if(p.y<.79f)for(int i=7;i<=8;i++)
            {
                float radius=i==7?.705f:.495f;
                if(Distance(a,i)<radius*radius && Distance(b,i)<radius*radius && Distance(c,i)<radius*radius)return i;
            }
            for(int i=0;i<7;i++)if(Distance(p,i)<.25f)return i;
            return -1;
        }

        // Copy the original split normals, UVs and tangent handedness, so a
        // detached piece has the same finish as the surface left behind.
        static Mesh Extract(Mesh src,List<int>[] groups,Vector3 origin,string name)
        {
            var pos=src.vertices;var normal=src.normals;var uv=src.uv;var tan=src.tangents;
            var mapped=new Dictionary<int,int>();
            var p=new List<Vector3>();var n=new List<Vector3>();var t=new List<Vector4>();var tx=new List<Vector2>();
            foreach(var group in groups)
            for(int i=0;i<group.Count;i++)
            {
                int old=group[i];
                if(!mapped.TryGetValue(old,out int k))
                {
                    mapped.Add(old,k=p.Count);p.Add(pos[old]-origin);n.Add(normal[old]);tx.Add(uv[old]);
                    if(tan.Length>0)t.Add(tan[old]);
                }
                group[i]=k;
            }
            var m=new Mesh{name=name,indexFormat=p.Count>65534?IndexFormat.UInt32:IndexFormat.UInt16};
            m.SetVertices(p);m.SetNormals(n);m.SetUVs(0,tx);
            if(t.Count>0)m.SetTangents(t);
            m.subMeshCount=groups.Length;
            for(int j=0;j<groups.Length;j++)m.SetTriangles(groups[j],j,false);
            m.RecalculateBounds();
            return m;
        }
        static Transform Child(Transform parent,string name)
        {
            var t=new GameObject(name).transform;
            t.SetParent(parent,false);return t;
        }
        static void Query(Transform parent,Mesh mesh,string key)
        {
            var node=Child(parent,key).gameObject;
            node.layer=Revolver.TargetLayer;
            var shot=node.AddComponent<MeshCollider>();
            shot.excludeLayers=~0;shot.sharedMesh=mesh;
        }

        static void Prepare(Transform house)
        {
            if(house.Find(Fixed))return;
            var group=Child(house,Fixed);
            var remainder=Child(group,"Fixed queries");
            var anchors=new Transform[Centres.Length];
            var counts=new int[Centres.Length];
            var slots=new HashSet<string>();
            for(int i=0;i<anchors.Length;i++)
            {
                var t=anchors[i]=Child(group,i<Cartons?"Garden "+i:"Cartons "+(i-Cartons+1));
                t.localPosition=new Vector3(Centres[i].x,0,Centres[i].y);
            }
            foreach(var filter in house.GetComponentsInChildren<MeshFilter>(true))
            {
                string key=filter.name;
                if(key.StartsWith("Backyard__YGreen_cell",StringComparison.Ordinal))
                {
                    Query(remainder,filter.sharedMesh,key);
                    continue;
                }
                if(!Surfaces.Contains(key))continue;
                slots.Add(key);
                var mesh=filter.sharedMesh;
                var src=filter.GetComponent<MeshRenderer>();
                var v=mesh.vertices;var index=mesh.triangles;
                var byItem=new List<int>[Centres.Length+1];
                for(int j=0;j<byItem.Length;j++)byItem[j]=new List<int>();
                bool garage=key.StartsWith("Garage__",StringComparison.Ordinal);
                for(int k=0;k<index.Length;k+=3)
                {
                    int i=index[k],j=index[k+1],l=index[k+2];
                    var list=byItem[Owner(garage,v[i],v[j],v[l])+1];
                    list.Add(i);list.Add(j);list.Add(l);
                }
                for(int i=0;i<anchors.Length;i++)
                {
                    var indices=byItem[i+1];
                    if(indices.Count==0)continue;
                    counts[i]+=indices.Count/3;
                    var node=Child(anchors[i],key);
                    var part=Extract(mesh,new[]{indices},anchors[i].localPosition,key);
                    node.gameObject.AddComponent<MeshFilter>().sharedMesh=part;
                    var r=node.gameObject.AddComponent<MeshRenderer>();
                    r.sharedMaterial=src.sharedMaterial;
                    r.shadowCastingMode=src.shadowCastingMode;r.receiveShadows=src.receiveShadows;
                    // Retain a precise query mesh (between bars and below the table).
                    Query(anchors[i],part,key);
                }
                if(byItem[0].Count==0){src.enabled=false;continue;}
                filter.sharedMesh=Extract(mesh,new[]{byItem[0]},Vector3.zero,key+" fixed");
                Query(remainder,filter.sharedMesh,key);
                src.ResetBounds();src.ResetLocalBounds();
            }
            if(!Surfaces.SetEquals(slots) || !counts.SequenceEqual(AuditedTriangles))
                throw new BuildFailedException("House Blender cut changed. Recheck yard.py and garage.py. "+string.Join(",",counts));
            Debug.Log("ABQ HOUSE PROPS "+counts.Length+" items "+counts.Sum()+" triangles");
        }

        [MenuItem("ABQ/Refresh house impact meshes")]
        public static void Run()
        {
            // Validate against the imported house in addition to the player's
            // split scene. This temporary copy never enters a saved scene.
            var house=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/WhiteHouse.abq"));
            try{Prepare(house.transform);}
            finally{Object.DestroyImmediate(house);}
            var kit=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/BloodCargo/WallKit.prefab");
            var filter=kit.GetComponentInChildren<MeshFilter>();
            var src=filter.sharedMesh;
            var materials=filter.GetComponent<MeshRenderer>().sharedMaterials;
            var pos=src.vertices;
            var groups=new List<int>[3][];
            for(int i=0;i<3;i++)groups[i]=Enumerable.Range(0,src.subMeshCount).Select(_=>new List<int>()).ToArray();
            for(int i=0;i<src.subMeshCount;i++)
            {
                var indices=src.GetTriangles(i);
                for(int j=0;j<indices.Length;j+=3)
                {
                    int a=indices[j],b=indices[j+1],c=indices[j+2];
                    var p=filter.transform.TransformPoint((pos[a]+pos[b]+pos[c])/3f);
                    int id=p.y<-.50f && p.x>1.19f?(p.x>1.51f?1:2):0;
                    var dst=groups[id][i];dst.Add(a);dst.Add(b);dst.Add(c);
                }
            }
            var cabinet=Extract(src,groups[0],Vector3.zero,"Bench and tools");
            var crates=new HomeProps.Carton[2];
            for(int i=0;i<2;i++)
            {
                var selected=groups[i+1];
                var part=Extract(src,selected.Where(g=>g.Count>0).ToArray(),Vector3.zero,"Garage parcel "+i);
                var box=part.bounds;
                var centre=filter.transform.TransformPoint(box.center);
                float width=i==0?.40f:.275f;
                if(Mathf.Abs(centre.x-(i==0?1.73f:1.332f))>.008f || Mathf.Abs(centre.y+.73f)>.012f ||
                    Mathf.Abs(centre.z+.18f)>.012f || Mathf.Abs(box.size.x-width)>.01f)
                    throw new BuildFailedException("Garage parcel "+i+" no longer aligns "+centre.ToString("F4")+" "+box.size.ToString("F4"));
                crates[i]=new HomeProps.Carton{mesh=part,surfaces=materials.Where((m,k)=>selected[k].Count>0).ToArray()};
            }
            var data=AssetDatabase.LoadAssetAtPath<HomeProps>(Output);
            if(!data)
            {
                data=ScriptableObject.CreateInstance<HomeProps>();
                AssetDatabase.CreateAsset(data,Output);
            }
            Mesh Store(Mesh next,Mesh old)
            {
                if(!old){AssetDatabase.AddObjectToAsset(next,data);return next;}
                EditorUtility.CopySerialized(next,old);EditorUtility.SetDirty(old);
                Object.DestroyImmediate(next);return old;
            }
            data.workbench=Store(cabinet,data.workbench);
            for(int i=0;i<2;i++)
                crates[i].mesh=Store(crates[i].mesh,data.cartons is {Length:2}?data.cartons[i].mesh:null);
            data.cartons=crates;
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
            Debug.Log("ABQ HOME BAKE complete. Bench and both cartons ready.");
        }
    }
}
