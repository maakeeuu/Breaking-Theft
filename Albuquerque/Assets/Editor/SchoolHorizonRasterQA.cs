using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Unity.Collections;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// CPU silhouette measurements of the actual imported triangles. Not GPU screenshots.
// A false-colour overlay records which reference/LOD pixels were kept or lost.
public static class SchoolHorizonRasterQA
{
    const int W=136,H=110;
    static readonly Vector3[] Eyes={new Vector3(.32f,.11f,1),new Vector3(-1,.22f,-.5f),new Vector3(.62f,.72f,-1)};
    static readonly Vector3 Focus=new(1,3,-13);
    sealed class View
    {
        readonly Vector3 right,up;readonly float size;
        internal readonly bool[] ink=new bool[W*H];
        internal View(Vector3 eye,float density){right=Vector3.Cross(Vector3.up,eye).normalized;up=Vector3.Cross(eye,right).normalized;size=density;}
        public Vector2 P(Vector3 p){p-=Focus;return new Vector2(W*.5f+size*Vector3.Dot(p,right),H*.5f+size*Vector3.Dot(p,up));}
        public void Draw(Vector2 a,Vector2 b,Vector2 c)
        {
            static float Cross(Vector2 u,Vector2 v)=>u.x*v.y-u.y*v.x;
            var ab=b-a;var bc=c-b;var ca=a-c;float winding=Cross(ab,c-a);if(Mathf.Abs(winding)<.00001f)return;
            int x0=Mathf.Max(0,Mathf.CeilToInt(Mathf.Min(a.x,Mathf.Min(b.x,c.x))-.5f)),x1=Mathf.Min(W-1,Mathf.FloorToInt(Mathf.Max(a.x,Mathf.Max(b.x,c.x))-.5f));
            int y0=Mathf.Max(0,Mathf.CeilToInt(Mathf.Min(a.y,Mathf.Min(b.y,c.y))-.5f)),y1=Mathf.Min(H-1,Mathf.FloorToInt(Mathf.Max(a.y,Mathf.Max(b.y,c.y))-.5f));
            for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++){int i=y*W+x;if(ink[i])continue;var p=new Vector2(x+.5f,y+.5f);if(winding>0?Cross(ab,p-a)>=0&&Cross(bc,p-b)>=0&&Cross(ca,p-c)>=0:Cross(ab,p-a)<=0&&Cross(bc,p-b)<=0&&Cross(ca,p-c)<=0)ink[i]=true;}
        }
    }
    static void Add(Mesh mesh,Matrix4x4 toSite,View[] views)
    {
        if(!mesh)return;
        using var data=UnityEditor.MeshUtility.AcquireReadOnlyMeshData(mesh);var m=data[0];using var native=new NativeArray<Vector3>(m.vertexCount,Allocator.TempJob);m.GetVertices(native);
        var pixels=new Vector2[views.Length][];for(int e=0;e<views.Length;e++)pixels[e]=new Vector2[m.vertexCount];
        for(int i=0;i<native.Length;i++){var p=toSite.MultiplyPoint3x4(native[i]);for(int e=0;e<views.Length;e++)pixels[e][i]=views[e].P(p);}
        for(int s=0;s<m.subMeshCount;s++){var sm=m.GetSubMesh(s);if(sm.topology!=MeshTopology.Triangles)continue;
            using var ids=new NativeArray<int>(sm.indexCount,Allocator.TempJob);m.GetIndices(ids,s);
            for(int i=0;i<ids.Length;i+=3){int a=ids[i],b=ids[i+1],c=ids[i+2];for(int e=0;e<views.Length;e++){var v=pixels[e];views[e].Draw(v[a],v[b],v[c]);}}}
    }
    static View[] Views(){var a=new View[Eyes.Length];for(int i=0;i<a.Length;i++)a[i]=new View(Eyes[i],1.0f);return a;}
    public static void Run()
    {
        var school=Resources.Load<GameObject>("Landmarks/WalterSchool");var before=Views();
        foreach(var r in school.GetComponentsInChildren<MeshRenderer>())if(r.enabled && HorizonBake.SchoolExterior(r.name) && r.TryGetComponent<MeshFilter>(out var f))Add(f.sharedMesh,school.transform.worldToLocalMatrix*r.localToWorldMatrix,before);
        var root=Path.GetFullPath(Path.Combine(Application.dataPath,"../../QA/Next/World"));Directory.CreateDirectory(root);
        foreach(string variant in new[]{"WalterSchool","WalterSchoolSkyline"})
        {
            var asset=Resources.Load<Mesh>("Horizon/"+variant);if(!asset)throw new InvalidOperationException("Missing "+variant);
            var after=Views();Add(asset,Matrix4x4.identity,after);var results=new List<string>();var bytes=new byte[W*Eyes.Length*H*3];
            for(int e=0;e<Eyes.Length;e++){int both=0,touched=0;
                for(int y=0;y<H;y++)for(int x=0;x<W;x++){var i=y*W+x;bool a=before[e].ink[i],b=after[e].ink[i];if(a&&b)both++;if(a||b)touched++;
                    int o=((H-1-y)*W*Eyes.Length+e*W+x)*3;bytes[o]=(byte)(a?234:21);bytes[o+1]=(byte)(b?224:a?90:26);bytes[o+2]=(byte)(b?223:a?36:31);}
                float iou=(float)both/Mathf.Max(touched,1);results.Add(iou.ToString("F3",CultureInfo.InvariantCulture));
                // Reject a hollow/broken proxy or a far model missing its main silhouette.
                if(touched<350 || iou<(variant=="WalterSchool"?.84f:.75f))throw new InvalidOperationException($"{variant} silhouette angle {e}, intersection/union={iou:F3}, union={touched}");
            }
            var path=Path.Combine(root,variant+"-silhouette.ppm");using(var file=File.Create(path)){var head=System.Text.Encoding.ASCII.GetBytes($"P6\n{W*Eyes.Length} {H}\n255\n");file.Write(head,0,head.Length);file.Write(bytes,0,bytes.Length);}
            Debug.Log("ABQ SCHOOL SILHOUETTE PASS "+variant+" intersection/union="+string.Join(",",results)+" CPU projected art vs native mesh (not a camera render)");
        }
    }
}
