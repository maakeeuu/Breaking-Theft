using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;
public static partial class PollosBake {
    sealed class Geometry
    {
        internal readonly List<Vector3> pos=new(),norm=new();
        internal readonly List<Vector4> tang=new();
        internal readonly List<Vector2> uv=new();
        internal readonly List<int> tris=new();
        internal Bounds bounds;
        internal void Add(Mesh src,int sub,Matrix4x4 to)
        {
            var v=src.vertices; var n=src.normals; var u=src.uv; var t=src.tangents;
            var transNorm=to.inverse.transpose;
            var map=new Dictionary<int,int>();
            var indices=src.GetTriangles(sub);
            bool flip=to.determinant<0;
            int Write(int i)
            {
                if(map.TryGetValue(i,out int id))return id;
                id=pos.Count; map[i]=id;
                var p=to.MultiplyPoint3x4(v[i]); pos.Add(p);
                if(id==0)bounds=new Bounds(p,Vector3.zero);else bounds.Encapsulate(p);
                norm.Add(n.Length==v.Length?transNorm.MultiplyVector(n[i]).normalized:Vector3.up);
                uv.Add(u.Length==v.Length?u[i]:default);
                Vector4 tangent = t.Length==v.Length?t[i]:new Vector4(1,0,0,1);
                Vector3 dir=to.MultiplyVector((Vector3)tangent).normalized;
                tang.Add(new Vector4(dir.x,dir.y,dir.z,tangent.w*(flip?-1:1)));
                return id;
            }
            for(int i=0;i<indices.Length;i+=3)
            {
                tris.Add(Write(indices[i])); tris.Add(Write(indices[i+(flip?2:1)])); tris.Add(Write(indices[i+(flip?1:2)]));
            }
        }
        internal Mesh Save(string name)
        {
            var mesh=new Mesh{name=name,indexFormat=pos.Count>65534?IndexFormat.UInt32:IndexFormat.UInt16};
            mesh.SetVertices(pos);mesh.SetNormals(norm);mesh.SetTangents(tang);mesh.SetUVs(0,uv);
            mesh.SetTriangles(tris,0);mesh.bounds=bounds;
            string file=Gen+"Meshes/"+name+".asset";
            var old=AssetDatabase.LoadAssetAtPath<Mesh>(file);
            if(old){ EditorUtility.CopySerialized(mesh,old); EditorUtility.SetDirty(old); Object.DestroyImmediate(mesh); mesh=old;}
            else AssetDatabase.CreateAsset(mesh,file);
            return mesh;
        }
    }
    static BoxCollider Box(GameObject parent,string name,Vector3[] points)
    {
        var p=new List<Vector3>(8);
        foreach(var v in points)if(!p.Any(w=>(v-w).sqrMagnitude<0.00000001f))p.Add(v);
        Check(p.Count==8, $"{name}: expected one six-faced box, got {p.Count} distinct corners");
        var o=p[0]; var d=p.Skip(1).Select(c=>c-o).ToArray();
        for(int i=0;i<d.Length;i++)for(int j=i+1;j<d.Length;j++)for(int k=j+1;k<d.Length;k++)
        {
            var vx=d[i];var vy=d[j];var vz=d[k];
            var x=vx.normalized;var y=vy.normalized;var z=vz.normalized;
            if(Mathf.Abs(Vector3.Dot(x,y))>.002f||Mathf.Abs(Vector3.Dot(x,z))>.002f||Mathf.Abs(Vector3.Dot(y,z))>.002f)continue;
            var goal=o+vx+vy+vz;
            if(!p.Any(w=>(w-goal).sqrMagnitude<.000001f))continue;
            var box=new GameObject(name);box.transform.SetParent(parent.transform,false);
            box.transform.SetLocalPositionAndRotation(o+(vx+vy+vz)*.5f,Quaternion.LookRotation(z,y));
            var collider=box.AddComponent<BoxCollider>();collider.size=new Vector3(vx.magnitude,vy.magnitude,vz.magnitude);
            return collider;
        }
        throw new InvalidDataException("Can't derive an oriented box: "+name);
    }

}
