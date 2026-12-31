using System;
using System.Collections.Generic;
using System.IO;
using Unity.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Object=UnityEngine.Object;

// Build tiny silhouettes from the same exterior meshes used by the near buildings.
// One opaque draw per address. No runtime mesh simplification or texture readback.
public static class HorizonBake
{
    const string Dir="Assets/Resources/Horizon/";

    static readonly Dictionary<Material,int> swatch=new();
    static readonly List<Color32> colours=new();
    // School uses the shipped city material; only its own meshes are written.
    static Color32[] fixedAtlas;

    [MenuItem("ABQ/Landmarks/Bake city horizon")]
    public static void Bake()
    {
        if(!AssetDatabase.IsValidFolder(Dir.TrimEnd('/')))
            AssetDatabase.CreateFolder("Assets/Resources","Horizon");
        StreetPaving.Refresh();
        swatch.Clear();colours.Clear();
        foreach(string name in new[]{"SolMesa","JesseHouse","SaulOffice","A1ACarWash","WalterExterior"})
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Landmarks/"+name+".prefab");
            Build(name,prefab.transform);
        }
        var scene=UnityEngine.SceneManagement.SceneManager.GetSceneByPath(Production.MainScene);
        bool opened=!scene.isLoaded;
        if(opened)scene=EditorSceneManager.OpenScene(Production.MainScene,OpenSceneMode.Additive);
        try { Build("WhiteHouse",Array.Find(scene.GetRootGameObjects(),go=>go.name=="WhiteHouse").transform); }
        finally { if(opened)EditorSceneManager.CloseScene(scene,true); }
        if(colours.Count>1024)throw new InvalidOperationException("Increase the city palette size.");
        var tex=new Texture2D(32,32,TextureFormat.RGBA32,false){name="Facade colours",filterMode=FilterMode.Point};
        for(int i=0;i<colours.Count;i++)tex.SetPixel(i%32,i/32,colours[i]);
        tex.Apply(false);
        tex=Save(tex,"Palette.asset");
        var mat=new Material(Shader.Find("HDRP/Lit")){name="Horizon",enableInstancing=true};
        mat.SetColor("_BaseColor",Color.white);
        mat.SetTexture("_BaseColorMap",tex);mat.SetFloat("_Smoothness",.17f);
        HDMaterial.ValidateMaterial(mat);
        Save(mat,"Horizon.mat");
        AssetDatabase.SaveAssets();
        Debug.Log("ABQ HORIZON BAKE OK colours="+colours.Count);
        BakeSchool();
    }

    [MenuItem("ABQ/School/Bake distant exterior only")]
    public static void BakeSchool()
    {
        var school=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Landmarks/WalterSchool.prefab");
        var atlas=AssetDatabase.LoadAssetAtPath<Texture2D>(Dir+"Palette.asset");
        if(!school || !atlas || atlas.width!=32 || atlas.height!=32)throw new InvalidOperationException("Missing school or city palette");
        swatch.Clear();fixedAtlas=atlas.GetPixels32();
        try
        {
            Cluster("WalterSchool",school.transform,.42f,"WalterSchool");
            Cluster("WalterSchool",school.transform,1.08f,"WalterSchoolSkyline");
            AssetDatabase.SaveAssets();
        }
        finally {fixedAtlas=null;swatch.Clear();}
    }

    // Reuse the shipped palette so one location can be rebaked independently.
    internal static void StreetSet(ABQ.StreetSet kit,string name)
    {
        var atlas=AssetDatabase.LoadAssetAtPath<Texture2D>(Dir+"Palette.asset");
        if(!kit || !atlas)throw new InvalidOperationException("Missing street set or city palette");
        var preview=EditorSceneManager.NewPreviewScene();
        try
        {
            swatch.Clear();fixedAtlas=atlas.GetPixels32();
            var root=new GameObject(name);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root,preview);
            foreach(var part in kit.models)
            {
                if(!Exterior(name,part.mesh.name))continue;
                var obj=new GameObject(part.mesh.name);
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(obj,preview);
                obj.transform.SetParent(root.transform,false);
                obj.AddComponent<MeshFilter>().sharedMesh=part.mesh;
                obj.AddComponent<MeshRenderer>().sharedMaterials=part.materials;
            }
            Build(name,root.transform);
            AssetDatabase.SaveAssets();
        }
        finally {fixedAtlas=null;swatch.Clear();EditorSceneManager.ClosePreviewScene(preview);}
    }

    static int NearestAtlas(Color32 c)
    {
        int best=-1;float score=float.PositiveInfinity;
        for(int i=0;i<fixedAtlas.Length;i++)
        {
            var p=fixedAtlas[i];if(p.a!=255)continue; // only authored swatches are opaque
            int r=p.r-c.r,g=p.g-c.g,b=p.b-c.b;float d=2*r*r+4*g*g+b*b;
            if(d<score){score=d;best=i;}
        }
        return best<0?throw new InvalidOperationException("City atlas has no authored swatches"):best;
    }

    static T Save<T>(T value,string file) where T:Object
    {
        var path=Dir+file;
        var old=AssetDatabase.LoadAssetAtPath<T>(path);
        if(!old){AssetDatabase.CreateAsset(value,path);return value;}
        EditorUtility.CopySerialized(value,old);
        EditorUtility.SetDirty(old);
        Object.DestroyImmediate(value);
        return old;
    }

    static Vector2 UV(Material mat)
    {
        if(!swatch.TryGetValue(mat,out var i))
        {
            i=colours.Count;

            var col=mat.HasProperty("_BaseColor")?mat.GetColor("_BaseColor"):Color.gray;
            if(mat.HasProperty("_BaseColorMap") && mat.GetTexture("_BaseColorMap") is Texture2D map)
            {
                string path=AssetDatabase.GetAssetPath(map);
                if(path.EndsWith(".abqroad",StringComparison.OrdinalIgnoreCase))col*=StreetPaving.Average(path);
                else if(path.EndsWith(".png",StringComparison.OrdinalIgnoreCase)||path.EndsWith(".jpg",StringComparison.OrdinalIgnoreCase))
                {
                    var copy=new Texture2D(2,2,TextureFormat.RGBA32,true);
                    try
                    {
                        if(copy.LoadImage(File.ReadAllBytes(path)))
                            col*=copy.GetPixel(0,0,copy.mipmapCount-1);
                    }
                    finally { Object.DestroyImmediate(copy); }
                }
            }
            if(mat.renderQueue>=3000)col=new Color(.21f,.31f,.35f);
            col.a=1;
            if(fixedAtlas!=null)i=NearestAtlas(col);
            else colours.Add(col);
            swatch.Add(mat,i);
        }
        return new Vector2((i%32+.5f)/32,(i/32+.5f)/32);
    }

    static bool Exterior(string site,string n)
    {
        if(n.StartsWith("Interior")||n.Contains("_Detail_")||n.Contains("_Far_"))return false;
        if(site=="WhiteHouse")return n.StartsWith("Outside__") || n.StartsWith("Street__") ||
            n.StartsWith("Backyard__") || n.StartsWith("Shell__") || n.StartsWith("Garage__");
        if(site=="SolMesa")return !n.StartsWith("SM_Mercado_") && !n.StartsWith("SM_Loop") &&
            !n.StartsWith("SM_Grip") && !n.StartsWith("SM_Fan");
        if(site=="WalterSchool")return SchoolExterior(n);
        return true;
    }

    // Only the partner artwork's existing exterior: no classroom furniture, lamps,
    // loose player objects or collision geometry is baked into the distant silhouette.
    internal static bool SchoolExterior(string n)=>n.StartsWith("EXT.",StringComparison.Ordinal) ||
        n.StartsWith("PLZ",StringComparison.Ordinal) || n.StartsWith("YARD.",StringComparison.Ordinal) ||
        n.StartsWith("BRG.",StringComparison.Ordinal) || n.StartsWith("SCI.",StringComparison.Ordinal) ||
        n.StartsWith("ATH.Athletics",StringComparison.Ordinal) || n.StartsWith("ATH.Endwall",StringComparison.Ordinal) ||
        n.StartsWith("ATH.Roof",StringComparison.Ordinal) || n.StartsWith("ART.Roof",StringComparison.Ordinal);

    static void Build(string name,Transform root)
    {
        Cluster(name,root,.30f,name);
        Cluster(name,root,1.05f,name+"Skyline");
    }

    static void Cluster(string name,Transform root,float cell,string file)
    {
        var positions=new List<Vector3>();
        var uvs=new List<Vector2>();
        var indices=new List<int>();
        var faces=new HashSet<(int,int,int)>();
        var points=new Dictionary<Vector3Int,int>();
        var centres=new List<Vector3>();
        var counts=new List<int>();
        var merged=new Dictionary<(int,int,Vector2),int>();
        int original=0;
        foreach(var r in root.GetComponentsInChildren<MeshRenderer>())
        {
            if(!r.enabled || !Exterior(name,r.name) || !r.TryGetComponent<MeshFilter>(out var filter))continue;
            var src=filter.sharedMesh;
            if(!src)continue;
            var toRoot=root.worldToLocalMatrix*r.localToWorldMatrix;
            using var data=UnityEditor.MeshUtility.AcquireReadOnlyMeshData(src);
            var read=data[0];
            using var verts=new NativeArray<Vector3>(read.vertexCount,Allocator.TempJob);
            read.GetVertices(verts);
            var remap=new int[verts.Length];
            points.Clear();centres.Clear();counts.Clear();faces.Clear();merged.Clear();
            for(int j=0;j<verts.Length;j++)
            {
                var v=toRoot.MultiplyPoint3x4(verts[j]);
                var key=Vector3Int.RoundToInt(v/cell);
                if(!points.TryGetValue(key,out int k))
                {
                    k=centres.Count;points.Add(key,k);centres.Add(default);counts.Add(0);
                }
                centres[k]+=v;counts[k]++;remap[j]=k;
            }
            for(int j=0;j<centres.Count;j++)centres[j]/=counts[j];
            var materials=r.sharedMaterials;
            for(int sub=0;sub<read.subMeshCount && sub<materials.Length;sub++)
            {
                if(!materials[sub])continue;
                var uv=UV(materials[sub]);
                var desc=read.GetSubMesh(sub);
                if(desc.topology!=MeshTopology.Triangles)continue;
                using var tris=new NativeArray<int>(desc.indexCount,Allocator.TempJob);
                read.GetIndices(tris,sub);
                original+=tris.Length/3;
                for(int j=0;j<tris.Length;j+=3)
                {
                    int a=remap[tris[j]],b=remap[tris[j+1]],c=remap[tris[j+2]];
                    if(a==b || b==c || c==a)continue;
                    if(toRoot.determinant<0)(b,c)=(c,b);
                    var normal=Vector3.Cross(centres[b]-centres[a],centres[c]-centres[a]);
                    if(normal.sqrMagnitude<.0004f)continue;
                    if(b<a && b<c)(a,b,c)=(b,c,a);
                    else if(c<a && c<b)(a,b,c)=(c,a,b);
                    if(!faces.Add((a,b,c)))continue;
                    // Keep the roof crease and corners sharp after clustering.
                    int side=Mathf.Abs(normal.y)>Mathf.Max(Mathf.Abs(normal.x),Mathf.Abs(normal.z))?
                        (normal.y>0?0:1):Mathf.Abs(normal.x)>Mathf.Abs(normal.z)?(normal.x>0?2:3):(normal.z>0?4:5);
                    Add(a);Add(b);Add(c);
                    void Add(int point)
                    {
                        var key=(point,side,uv);
                        if(!merged.TryGetValue(key,out int vertex))
                        {
                            vertex=positions.Count;merged[key]=vertex;
                            positions.Add(centres[point]);uvs.Add(uv);
                        }
                        indices.Add(vertex);
                    }
                }
            }
        }
        if(indices.Count==0)throw new InvalidOperationException("Empty horizon mesh "+name);
        var mesh=new Mesh{name=file,indexFormat=positions.Count>65534?IndexFormat.UInt32:IndexFormat.UInt16};
        mesh.SetVertices(positions);mesh.SetUVs(0,uvs);mesh.SetTriangles(indices,0);
        mesh.RecalculateNormals();
        MeshUtility.Optimize(mesh);
        MeshUtility.SetMeshCompression(mesh,ModelImporterMeshCompression.Low);
        Save(mesh,file+".asset");
        Debug.Log($"ABQ HORIZON {file} triangles {original} -> {indices.Count/3}, vertices {positions.Count}");
    }
}
