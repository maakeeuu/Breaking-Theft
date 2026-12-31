using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ABQ
{
    // Baked Unity subassets. Instances share their meshes and surface tables.
    public sealed class StreetSet : ScriptableObject
    {
        [Serializable] public sealed class Part
        {
            public Mesh mesh;
            public Material[] materials;
        }
        [Serializable] public sealed class Datum
        {
            public string key;
            public float[] c,s;
            public float yaw;
            public Vector3 Centre => new(c[0],c[1],c[2]);
            public Vector3 Size => new(s[0],s[1],s[2]);
            public Quaternion Rotation => Quaternion.Euler(0,yaw,0);
        }

        public Part[] models;
        public Material[] finishes;
        public Datum[] proxies,points;
        Dictionary<string,Part> index;
        Dictionary<string,Material> palette;
        Dictionary<string,Datum> sockets;

        internal static StreetSet Load(string key)
        {
            var set=Resources.Load<StreetSet>("StreetLife/"+key);
            if(!set)throw new InvalidOperationException("Missing Blender set: "+key);
            if(set.index!=null)return set;
            set.index=new(StringComparer.Ordinal);
            set.palette=new(StringComparer.Ordinal);
            set.sockets=new(StringComparer.Ordinal);
            foreach(var p in set.models)set.index.Add(p.mesh.name,p);
            foreach(var m in set.finishes)set.palette.Add(m.name,m);
            foreach(var p in set.points)set.sockets.Add(p.key,p);
            return set;
        }

        internal Part this[string key]=>index[key];
        internal Datum Point(string key)=>sockets[key];
        internal Material Finish(string key)=>palette[key];
        internal bool Has(string key)=>index.ContainsKey(key);

        internal MeshRenderer Place(string key,Transform parent,Vector3 position=default,float yaw=0,
            bool shadows=true,int layer=0)
        {
            var p=index[key];
            var go=new GameObject(key){layer=layer};
            go.transform.SetParent(parent,false);
            go.transform.SetLocalPositionAndRotation(position,Quaternion.Euler(0,yaw,0));
            go.AddComponent<MeshFilter>().sharedMesh=p.mesh;
            var renderer=go.AddComponent<MeshRenderer>();
            renderer.sharedMaterials=p.materials;
            if(!shadows)renderer.shadowCastingMode=ShadowCastingMode.Off;
            return renderer;
        }

        internal static BoxCollider Solid(Datum d,Transform parent,int layer=0)
        {
            var go=new GameObject(d.key){layer=layer};
            go.transform.SetParent(parent,false);
            go.transform.SetLocalPositionAndRotation(d.Centre,d.Rotation);
            var col=go.AddComponent<BoxCollider>();
            col.size=d.Size;
            return col;
        }
    }
}
