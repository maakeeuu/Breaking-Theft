using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Object=UnityEngine.Object;

namespace ABQ
{
    // Geometry from Tools/rv_export.py. Individual Blender objects are merged by finish
    // and distance tier, preserving the original pivot of every articulated part.
    internal sealed class RvArt : IDisposable
    {
        [Serializable] sealed class Catalogue { public Finish[] finishes; }
        [Serializable] sealed class Finish
        {
            public string name, color, normal, mask;
            public float r,g,b,a,metal,smooth,strength;
            public int lamp;
        }

        static readonly string[] Names={"Coach","Entry door","Steering wheel","Front left","Front right","Rear left","Rear right"};
        static readonly int Emission=Shader.PropertyToID("_EmissiveColor");
        static readonly Vector3 Column=new(0,-.592f,.806f);
        readonly Transform rig;
        readonly Transform[] parts=new Transform[7];
        readonly Vector3[] hubs=new Vector3[4];
        readonly List<Mesh> meshes=new();
        readonly List<Skin> skins=new();
        readonly List<(Material material,int circuit)> lamps=new();
        readonly Material[] finishes;
        bool headlights,brakes,reverse;
        internal Transform Body=>parts[0];

        static Transform Node(string name,Transform parent,Vector3 position=default)
        {
            var n=new GameObject(name).transform;
            n.SetParent(parent,false);
            n.localPosition=position;
            return n;
        }

        internal RvArt(Transform parent)
        {
            rig=Node("Bounder Rev2",parent);
            parts[0]=Node(Names[0],rig); // The door may precede the shell in the stream.
            var solid=GameObject.Find("Woven").GetComponent<Renderer>().sharedMaterial;
            var glass=GameObject.Find("Outside__WindowFilm").GetComponent<Renderer>().sharedMaterial;
            var source=JsonUtility.FromJson<Catalogue>(Resources.Load<TextAsset>("Rv/Finishes").text).finishes;
            finishes=new Material[source.Length];
            for(int i=0;i<source.Length;i++)
            {
                var f=source[i];
                var mat=finishes[i]=new Material(f.a<1?glass:solid){name="RV "+f.name};
                mat.SetTexture("_BaseColorMap",Map(f.color));
                mat.SetTextureScale("_BaseColorMap",Vector2.one);
                mat.SetTextureOffset("_BaseColorMap",Vector2.zero);
                mat.SetTexture("_MaskMap",Map(f.mask));
                mat.SetTexture("_NormalMap",Map(f.normal));
                mat.SetTexture("_EmissiveColorMap",null);
                mat.SetTexture("_DetailMap",null);
                mat.SetColor("_BaseColor",new Color(f.r,f.g,f.b,f.a));
                mat.SetFloat("_Metallic",f.metal);
                mat.SetFloat("_Smoothness",f.smooth);
                mat.SetFloat("_NormalScale",f.strength);
                mat.SetFloat("_MetallicRemapMin",0);
                mat.SetFloat("_MetallicRemapMax",1);
                mat.SetFloat("_SmoothnessRemapMin",0);
                mat.SetFloat("_SmoothnessRemapMax",1);
                mat.SetFloat("_AORemapMin",0);
                mat.SetFloat("_AORemapMax",1);
                mat.SetFloat("_ReceivesSSR",0);
                mat.SetColor(Emission,Color.black);
                if(f.a<1)mat.SetFloat("_EnableBlendModePreserveSpecularLighting",0);
                if(f.lamp!=0)lamps.Add((mat,f.lamp));
                HDMaterial.ValidateMaterial(mat);
            }
            ReadCoach(Resources.Load<TextAsset>("Rv/Bounder"));
            for(int i=0;i<4;i++)hubs[i]=parts[i+3].localPosition;
        }

        static Texture2D Map(string name)=>string.IsNullOrEmpty(name)?null:Resources.Load<Texture2D>("Rv/"+name);

        void ReadCoach(TextAsset data)
        {
            var tiers=new[]{new List<Renderer>(),new List<Renderer>(),new List<Renderer>()};
            void Attach(int id,int tier,Vector3 pivot,Mesh mesh,Material[] mats)
            {
                if(!parts[id])parts[id]=Node(Names[id],id==0 || id>=3?rig:Body,pivot);
                var part=Node(Names[id]+" "+tier,parts[id]);
                mesh.name="RV "+part.name;
                meshes.Add(mesh);
                part.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=part.gameObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterials=mats;
                tiers[tier].Add(renderer);
            }
            ReadGeometry(data,index=>finishes[index],Attach,(tier,mesh,mat)=>
            {
                Attach(0,tier,Vector3.zero,mesh,new[]{mat});
                skins.Add(new Skin(mesh));
            });
            SetVisibility(tiers);
        }

        internal static void ReadGeometry(TextAsset data,Func<int,Material> finish,
            Action<int,int,Vector3,Mesh,Material[]> attach,Action<int,Mesh,Material> panel=null)
        {
            using var stream=new GZipStream(new MemoryStream(data.bytes,false),CompressionMode.Decompress);
            using var read=new BinaryReader(stream);
            if(read.ReadUInt32()!=0x32305652)throw new InvalidDataException("RV geometry version");
            int count=read.ReadInt32();
            byte[] staging=Array.Empty<byte>();
            void Read(int length)
            {
                if(staging.Length<length)staging=new byte[length];
                int offset=0;
                while(offset<length)
                {
                    int n=stream.Read(staging,offset,length-offset);
                    if(n==0)throw new EndOfStreamException("Incomplete RV mesh");
                    offset+=n;
                }
            }
            for(int group=0;group<count;group++)
            {
                int id=read.ReadInt32(),tier=read.ReadInt32();
                var pivot=new Vector3(read.ReadSingle(),read.ReadSingle(),read.ReadSingle());
                int verts=read.ReadInt32(),indices=read.ReadInt32(),submeshes=read.ReadInt32();
                var mesh=new Mesh{name=data.name};
                mesh.SetVertexBufferParams(verts,new VertexAttributeDescriptor(VertexAttribute.Position),
                    new VertexAttributeDescriptor(VertexAttribute.Normal),
                    new VertexAttributeDescriptor(VertexAttribute.TexCoord0,VertexAttributeFormat.Float32,2));
                mesh.SetIndexBufferParams(indices,IndexFormat.UInt32);
                Read(verts*32);
                mesh.SetVertexBufferData(staging,0,0,verts*32);
                Read(indices*4);
                mesh.SetIndexBufferData(staging,0,0,indices*4);
                var mats=new Material[submeshes];
                mesh.subMeshCount=submeshes;
                int cursor=0;
                for(int s=0;s<submeshes;s++)
                {
                    mats[s]=finish(read.ReadInt32());
                    int n=read.ReadInt32();
                    mesh.SetSubMesh(s,new SubMeshDescriptor(cursor,n));
                    cursor+=n;
                }
                if(id==0 && panel!=null)SeparateSkin(mesh,tier,ref mats,panel);
                mesh.RecalculateBounds();
                mesh.RecalculateTangents();
                mesh.UploadMeshData(true);
                attach(id,tier,pivot,mesh,mats);
            }
        }

        // rv_export packs disjoint vertex ranges per material. Leave the cabin,
        // wheels, glass, door and frame in their immutable batches. Shell panels
        // keep one draw per finish and the visibility tier they came from.
        static void SeparateSkin(Mesh mesh,int tier,ref Material[] materials,Action<int,Mesh,Material> panel)
        {
            var keep=new List<SubMeshDescriptor>();
            var finishes=new List<Material>();
            var layout=mesh.GetVertexAttributes();
            int stride=mesh.GetVertexBufferStride(0);
            using(var snapshot=Mesh.AcquireReadOnlyMeshData(mesh))
            {
                var data=snapshot[0];
                var vertices=data.GetVertexData<byte>();
                var indices=data.GetIndexData<uint>();
                for(int i=0;i<materials.Length;i++)
                {
                    var mat=materials[i];
                    string name=mat.name;
                    var section=data.GetSubMesh(i);
                    if(!(name.StartsWith("RV RV Heritage /",StringComparison.Ordinal) ||
                         name.StartsWith("RV Bumper /",StringComparison.Ordinal) ||
                         name=="RV Coach / ivory alloy extrusion" ||
                         name=="RV Structure / silvery zinc hardware" ||
                         name=="RV Fittings / satin anodized aluminium"))
                    {
                        keep.Add(section);finishes.Add(mat);
                        continue;
                    }
                    int first=section.firstVertex,count=section.vertexCount;
                    var sheet=new Mesh();
                    sheet.SetVertexBufferParams(count,layout);
                    sheet.SetVertexBufferData(vertices,first*stride,0,count*stride);
                    sheet.SetIndexBufferParams(section.indexCount,IndexFormat.UInt32);
                    var local=new NativeArray<uint>(section.indexCount,Allocator.Temp,NativeArrayOptions.UninitializedMemory);
                    try
                    {
                        for(int j=0;j<local.Length;j++)local[j]=indices[section.indexStart+j]-(uint)first;
                        sheet.SetIndexBufferData(local,0,0,local.Length);
                    }
                    finally{local.Dispose();}
                    sheet.subMeshCount=1;
                    sheet.SetSubMesh(0,new SubMeshDescriptor(0,section.indexCount));
                    sheet.RecalculateBounds();
                    sheet.RecalculateTangents();
                    panel(tier,sheet,mat);
                }
            }
            if(keep.Count==materials.Length)return;
            mesh.SetSubMeshes(keep.ToArray(),0,keep.Count);
            materials=finishes.ToArray();
        }

        internal sealed class Skin
        {
            readonly Mesh mesh;
            readonly Bounds bounds;
            Vector3[] rest,vertices,normals,baseNormals;
            Vector4[] tangents,baseTangents;
            internal Skin(Mesh sheet){mesh=sheet;bounds=sheet.bounds;}

            internal void Stamp(Vector3 centre,Vector3 inward,float severity)
            {
                if(bounds.SqrDistance(centre)>2.25f)return;
                rest??=mesh.vertices;
                bool changed=false;
                for(int i=0;i<rest.Length;i++)
                {
                    var delta=rest[i]-centre;
                    if(delta.sqrMagnitude>2.25f)continue;
                    float depth=CrashProfile.Displace(delta,inward,severity,Vector3.zero,out var gradient);
                    // The coach has a thin passenger wall and a separate floor.
                    // Give its low bumper more travel than the inhabited bay.
                    float height=Mathf.InverseLerp(.76f,1.04f,rest[i].y);
                    float room=Mathf.Lerp(.115f,.028f,height);
                    float fraction=room/(room+Mathf.Max(0,depth));
                    depth*=fraction;
                    if(depth<.0002f || vertices!=null && (vertices[i]-rest[i]).sqrMagnitude>=depth*depth)continue;
                    if(vertices==null)
                    {
                        vertices=(Vector3[])rest.Clone();
                        baseNormals=mesh.normals;normals=(Vector3[])baseNormals.Clone();
                        baseTangents=mesh.tangents;tangents=(Vector4[])baseTangents.Clone();
                    }
                    vertices[i]=rest[i]+inward*depth;
                    gradient*=fraction*fraction;
                    if(height>0 && height<1)gradient.y-=(.115f-.028f)/.28f*(1-fraction)*(1-fraction);
                    Vector3 n=baseNormals[i],t=baseTangents[i];
                    float determinant=Mathf.Max(.15f,1+Vector3.Dot(inward,gradient));
                    normals[i]=(n-gradient*(Vector3.Dot(inward,n)/determinant)).normalized;
                    t=(t+inward*Vector3.Dot(t,gradient)).normalized;
                    tangents[i]=new Vector4(t.x,t.y,t.z,baseTangents[i].w);
                    changed=true;
                }
                if(!changed)return;
                mesh.vertices=vertices;
                mesh.normals=normals;
                mesh.tangents=tangents;
                mesh.RecalculateBounds();
            }
        }

        internal void Crush(Vector3 worldPoint,Vector3 inward,float severity)
        {
            if(severity<=0 || inward.sqrMagnitude<.01f)return;
            var centre=Body.InverseTransformPoint(worldPoint);
            var axis=Body.InverseTransformDirection(inward).normalized;
            foreach(var skin in skins)skin.Stamp(centre,axis,Mathf.Clamp01(severity));
        }

        void SetVisibility(List<Renderer>[] tiers)
        {
            // Independent single-level groups keep wheel and door pivots intact.
            float[] heights={.015f,.132f,.23f};
            for(int t=0;t<tiers.Length;t++)
            {
                var lod=Node("Visibility "+t,rig).gameObject.AddComponent<LODGroup>();
                lod.SetLODs(new[]{new LOD(heights[t],tiers[t].ToArray())});
                lod.localReferencePoint=new Vector3(0,1.56f,0);
                lod.size=9.7f;
                lod.fadeMode=LODFadeMode.None;
            }
        }

        internal void Door(float open01)
            =>parts[1].localRotation=Quaternion.Euler(0,-105*Mathf.Clamp01(open01),0);

        internal void Wheels(float degrees,float steerDegrees,Vector4 travel=default,float rearOffset=0)
        {
            var steer=Quaternion.AngleAxis(steerDegrees,Vector3.up);
            var front=steer*Quaternion.AngleAxis(degrees,Vector3.right);
            var rear=Quaternion.AngleAxis(degrees+rearOffset,Vector3.right);
            for(int i=0;i<4;i++)
                parts[i+3].SetLocalPositionAndRotation(hubs[i]+Vector3.up*travel[i],i<2?front:rear);
            parts[2].localRotation=Quaternion.AngleAxis(-steerDegrees*7.5f,Column);
        }

        internal void Suspension(float pitch,float roll,float bounce)
        {
            Body.localPosition=Vector3.up*bounce;
            Body.localRotation=Quaternion.Euler(pitch,0,roll);
        }

        internal void Lights(bool headlights,bool brakes,bool reverse)
        {
            if(this.headlights==headlights && this.brakes==brakes && this.reverse==reverse)return;
            this.headlights=headlights;this.brakes=brakes;this.reverse=reverse;
            foreach(var (mat,circuit) in lamps)
            {
                Color glow=circuit switch
                {
                    1 when headlights=>new Color(72,59,38),
                    2 when headlights=>new Color(12,3,.18f),
                    3 when headlights=>new Color(10,.18f,.04f),
                    4 when brakes=>new Color(61,.83f,.21f),
                    4 when headlights=>new Color(10,.13f,.04f),
                    5 when reverse=>new Color(28,26,21),
                    6 when headlights=>new Color(12,8,4),
                    _=>Color.black
                };
                mat.SetColor(Emission,glow);
            }
        }

        public void Dispose()
        {
            if(rig)Object.Destroy(rig.gameObject);
            foreach(var mesh in meshes)Object.Destroy(mesh);
            foreach(var mat in finishes)Object.Destroy(mat);
        }
    }
}
