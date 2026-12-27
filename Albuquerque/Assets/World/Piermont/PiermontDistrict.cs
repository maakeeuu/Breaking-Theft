using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;

namespace ABQ
{
    // One resident ground and collision set. Stream only the facade and crown meshes.
    // GIS coordinates are converted offline. Mesh vertices are already in game metres.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class PiermontDistrict : MonoBehaviour
    {
        internal const int Extent=300;
        internal static int ActiveCells {get; private set;}
        static PiermontDistrict current;
        readonly List<Cell> cells=new();
        readonly List<Mesh> owned=new();
        readonly Dictionary<string,Material> palette=new();
        readonly List<(MeshFilter filter,Mesh original)> legacy=new();
        readonly List<(MeshCollider hit,Mesh original)> queries=new();
        byte[] source, surfaces;
        float[] grade;
        Transform focus;
        const int Size=Extent*4+1;
        const int Far=3,Mid=4,Near=5;
        sealed class Cell
        {
            public Vector3 centre;
            public string name;
            public int[] packet=new int[6];
            public int band=Far;
            public GameObject far,detail;
            public Task<Packet> loading;
            public int requested,dispatched;
        }

        internal static PiermontDistrict Create()
        {
            var owner=new GameObject("Piermont").AddComponent<PiermontDistrict>();
            owner.Initialize();
            current=owner;
            return owner;
        }
        internal static bool Sample(Vector3 p,out float h,out bool paved)
        {
            h=0;paved=false;
            if(!current || Mathf.Abs(p.x)>=Extent || Mathf.Abs(p.z)>=Extent ||
                (p.x>=-5.85f && p.x<=21.4f && p.z>=-15.65f && p.z<=20.5f))return false;
            float x=2*(p.x+Extent),z=2*(p.z+Extent);
            int i=(int)z*Size+(int)x;
            float u=x-(int)x,v=z-(int)z;
            var a=current.grade;
            h=Mathf.Lerp(Mathf.Lerp(a[i],a[i+1],u),Mathf.Lerp(a[i+Size],a[i+Size+1],u),v);
            paved=current.surfaces[Mathf.RoundToInt(z)*Size+Mathf.RoundToInt(x)]!=0;
            return true;
        }

        void Initialize()
        {
            var asset=Resources.Load<TextAsset>("Piermont");
            source=asset.bytes;
            if(Probe.Active)
            {
                using var sha=System.Security.Cryptography.SHA256.Create();
                Debug.Log("PIERMONT DATA "+BitConverter.ToString(sha.ComputeHash(source)).Replace("-","").ToLowerInvariant());
            }
            Resources.UnloadAsset(asset);
            using var reader=new BinaryReader(new MemoryStream(source,false));
            if(reader.ReadUInt32()!=0x31514241 || reader.ReadInt32()!=Extent)throw new InvalidDataException("Piermont version");
            int count=reader.ReadInt32();
            grade=new float[Size*Size];
            Buffer.BlockCopy(source,(int)reader.BaseStream.Position,grade,0,grade.Length*4);
            reader.BaseStream.Position+=grade.Length*4;
            surfaces=reader.ReadBytes(grade.Length);
            Materials();
            TrimBackdrop();
            for(int i=0;i<count;i++)
            {
                int x=reader.ReadInt32(),z=reader.ReadInt32();
                var cell=new Cell{name=$"Piermont {x},{z}",centre=new Vector3(x*60+30,0,z*60+30)};
                for(int j=0;j<6;j++)
                {
                    int length=reader.ReadInt32();
                    cell.packet[j]=(int)reader.BaseStream.Position;
                    reader.BaseStream.Position+=length;
                }
                CreateMesh(cell,0);
                CreateMesh(cell,1);
                CreateMesh(cell,2);
                cell.far=CreateMesh(cell,Far);
                cells.Add(cell);
            }
            focus=FindAnyObjectByType<Walk>()?.transform;
            Stream(focus?focus.position:Vector3.zero,true);
            Debug.Log($"Piermont {count} cells, {ActiveCells} detailed, {legacy.Count} trimmed street batches");
        }

        void Materials()
        {
            Material Find(string key)=>GameObject.Find("Street__"+key).GetComponent<Renderer>().sharedMaterial;
            var plaster=Find("FtCement");
            var rough=Find("FtRoof");
            var plain=Find("FtTrim");
            Material Pavement(string key,Material fallback)
            {
                var obj=GameObject.Find("Environment_Core_A1P_"+key);
                return obj && obj.TryGetComponent<Renderer>(out var r)?r.sharedMaterial:fallback;
            }
            palette["concrete"]=Pavement("Concrete",plaster);
            palette["pave"]=Find("FtPave");
            void Tint(string name,Material template,string hex,float smooth=.17f)
            {
                var m=new Material(template){name="Piermont "+name};
                ColorUtility.TryParseHtmlString("#"+hex,out var c);
                m.SetColor("_BaseColor",c);m.SetFloat("_Smoothness",smooth);
                palette[name]=m;
            }
            Tint("tar",Pavement("Asphalt",Find("FtTar")),"4B5361",.13f);
            Tint("gravel",Pavement("VergeGravel",Find("FtGravel")),"B49F88",.12f);
            Tint("stucco",plaster,"DBBE9C");Tint("buff",plaster,"C89B72");
            Tint("cream",plaster,"E7DCCA");Tint("sand",plaster,"D3B99A");
            Tint("trim",plain,"DDD2BD");Tint("wood",rough,"604638");
            Tint("clay",rough,"A28976");Tint("brown",rough,"785442");
            Tint("cedar",rough,"97705B");Tint("shale",rough,"524F4C");
            Tint("joint",plain,"968A7F");
            Tint("russet",rough,"914C35");Tint("brick",rough,"8B5941");
            Tint("oxblood",plain,"8D3326");Tint("glass",plain,"33424A",.82f);
            Tint("metal",plain,"90918B",.53f);Tint("bronze",plain,"584638",.4f);
            Tint("shadow",plain,"29231F");
            var foliage=Find("FtShade");
            Tint("leaf",foliage,"5E7744");Tint("sage",foliage,"94A15C");Tint("pine",foliage,"384D30");
            Tint("twig",Find("FtBark"),"614D3E");Tint("olive",foliage,"778B43");Tint("needles",foliage,"4D6238");
        }

        // Preserve the actual front yard and the existing house, pool and crawlspace.
        // Old test shells, poles, street and baked desert occupied the new streets.
        Mesh Clip(Mesh original,Transform t)
        {
            var positions=original.vertices;
            for(int i=0;i<positions.Length;i++)positions[i]=t.TransformPoint(positions[i]);
            var indices=original.triangles;
            int n=0;
            for(int i=0;i<indices.Length;i+=3)
            {
                Vector3 a=positions[indices[i]],b=positions[indices[i+1]],c=positions[indices[i+2]];
                var p=(a+b+c)/3;
                if(p.y>2.0f && p.z>1.5f && (p.x>15 || p.x<0))continue;
                if(p.x< -5.86f || p.x>21.41f || p.z< -15.66f || p.z>7.12f)continue;
                if(Mathf.Min(a.z,Mathf.Min(b.z,c.z))<-15.7f || Mathf.Min(a.x,Mathf.Min(b.x,c.x))<-6.1f || Mathf.Max(a.x,Mathf.Max(b.x,c.x))>21.65f)continue;
                indices[n++]=indices[i];indices[n++]=indices[i+1];indices[n++]=indices[i+2];
            }
            if(n==indices.Length)return original;
            if(n==0)return null;
            var mesh=Instantiate(original);
            mesh.SetTriangles(indices,0,n,0,true);
            owned.Add(mesh);
            return mesh;
        }
        void TrimBackdrop()
        {
            foreach(var mf in FindObjectsByType<MeshFilter>())
            {
                if(!mf.name.StartsWith("Street__",StringComparison.Ordinal) || !mf.sharedMesh)continue;
                var mesh=mf.sharedMesh;
                legacy.Add((mf,mesh));
                mf.sharedMesh=Clip(mesh,mf.transform);
            }
            foreach(var mc in FindObjectsByType<MeshCollider>())
            {
                if(mc.gameObject.layer!=Revolver.TargetLayer || !mc.name.StartsWith("Street__",StringComparison.Ordinal) || !mc.sharedMesh)continue;
                var mesh=mc.sharedMesh;
                queries.Add((mc,mesh));
                mc.sharedMesh=Clip(mesh,mc.transform);
            }
        }

        // Pure data only. Keep decompression, UV projection, foliage normals and
        // tangent frames off the render thread while travelling between streets.
        sealed class Packet
        {
            public string[] materials;
            public int[] ends,indices;
            public readonly List<Vector3> vertices=new();
            public Vector2[] uv;
            public Vector3[] normals;
            public Vector4[] tangents;

            public static Packet Read(byte[] bytes,int offset,int band)
            {
                using var input=new MemoryStream(bytes,false){Position=offset};
                using var zip=new GZipStream(input,CompressionMode.Decompress);
                using var data=new BinaryReader(zip);
                int count=data.ReadInt32();
                var result=new Packet{materials=new string[count],ends=new int[count+1]};
                for(int i=0;i<count;i++)
                {
                    result.materials[i]=data.ReadString();
                    int n=data.ReadInt32();
                    var block=data.ReadBytes(n*12);
                    if(block.Length!=n*12 || n%3!=0)throw new InvalidDataException("Piermont triangle packet");
                    result.vertices.AddRange(System.Runtime.InteropServices.MemoryMarshal.Cast<byte,Vector3>(block.AsSpan()).ToArray());
                    result.ends[i+1]=result.vertices.Count;
                }
                result.indices=new int[result.vertices.Count];
                for(int i=0;i<result.indices.Length;i++)result.indices[i]=i;
                if(count>0 && band!=1)result.Project();
                return result;
            }

            void Project()
            {
                uv=new Vector2[vertices.Count];
                normals=new Vector3[vertices.Count];
                tangents=new Vector4[vertices.Count];
                Dictionary<Vector3,Vector3> sums=null;
                for(int m=0;m<materials.Length;m++)
                {
                    string key=materials[m];
                    bool leaves=key=="leaf" || key=="pine" || key=="olive" || key=="sage" || key=="needles";
                    if(leaves)
                    {
                        sums??=new Dictionary<Vector3,Vector3>();
                        sums.Clear();
                    }
                    for(int i=ends[m];i<ends[m+1];i+=3)
                    {
                        var n=Vector3.Cross(vertices[i+1]-vertices[i],vertices[i+2]-vertices[i]).normalized;
                        // Project onto the dominant plane. Each triangle has private
                        // vertices so corners and texture seams remain sharp.
                        bool top=Math.Abs(n.y)>=Math.Max(Math.Abs(n.x),Math.Abs(n.z));
                        bool side=!top && Math.Abs(n.x)>Math.Abs(n.z);
                        Vector3 u=side?Vector3.forward:Vector3.right;
                        Vector3 v=top?Vector3.forward:Vector3.up;
                        Vector3 axis=Vector3.Cross(u,v);
                        float facing=Vector3.Dot(n,axis);
                        Vector3 t=(u-axis*(Vector3.Dot(n,u)/(facing==0?1:facing))).normalized;
                        var tangent=new Vector4(t.x,t.y,t.z,facing<0?-1:1);
                        for(int j=i;j<i+3;j++)
                        {
                            var p=vertices[j];
                            uv[j]=new Vector2(Vector3.Dot(p,u),Vector3.Dot(p,v));
                            normals[j]=n;
                            tangents[j]=tangent;
                            if(!leaves)continue;
                            sums.TryGetValue(p,out var sum);
                            sums[p]=sum+n;
                        }
                    }
                    if(!leaves)continue;
                    for(int i=ends[m];i<ends[m+1];i++)
                    {
                        var normal=sums[vertices[i]].normalized;
                        var t=tangents[i];
                        Vector3 tangent=Vector3.ProjectOnPlane(new Vector3(t.x,t.y,t.z),normal).normalized;
                        if(normal.sqrMagnitude<.5f || tangent.sqrMagnitude<.5f)continue;
                        normals[i]=normal;
                        tangents[i]=new Vector4(tangent.x,tangent.y,tangent.z,t.w);
                    }
                }
            }
        }

        GameObject CreateMesh(Cell cell,int band,Packet packet=null)
        {
            packet??=Packet.Read(source,cell.packet[band],band);
            int count=packet.materials.Length;
            if(count==0)return null;
            string label=cell.name+" / "+band;
            var go=new GameObject(label);
            go.transform.SetParent(transform,false);
            var mesh=new Mesh{name=label,indexFormat=packet.vertices.Count>65534?IndexFormat.UInt32:IndexFormat.UInt16};
            if(band<=Far)owned.Add(mesh);
            mesh.SetVertices(packet.vertices);
            mesh.subMeshCount=count;
            var ends=packet.ends;
            for(int i=0;i<count;i++)mesh.SetTriangles(packet.indices,ends[i],ends[i+1]-ends[i],i,false);
            mesh.RecalculateBounds();
            if(band!=1)
            {
                mesh.uv=packet.uv;
                mesh.normals=packet.normals;
                mesh.tangents=packet.tangents;
                var mats=new Material[count];
                for(int i=0;i<count;i++)mats[i]=palette[packet.materials[i]];
                go.AddComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=go.AddComponent<MeshRenderer>();
                renderer.sharedMaterials=mats;
                if(band==0 || band==Far)renderer.shadowCastingMode=ShadowCastingMode.Off;
            }
            if(band<=1)
            {
                go.AddComponent<MeshCollider>().sharedMesh=mesh;
                if(band==0)go.AddComponent<PiermontGround>();
                var target=new GameObject(label+" hit"){layer=Revolver.TargetLayer};
                target.transform.SetParent(go.transform,false);
                var mc=target.AddComponent<MeshCollider>();
                mc.excludeLayers=~0;mc.sharedMesh=mesh;
            }
            mesh.UploadMeshData(true);
            return go;
        }

        Vector3 last;
        bool pending;
        void LateUpdate()
        {
            if(!focus)focus=FindAnyObjectByType<Walk>()?.transform;
            if(!focus)return;
            var p=focus.position;
            if(!pending && (p-last).sqrMagnitude<9)return;
            // Colliders and weatherproof shells are resident. Spread detail work
            // over subsequent frames even after F6 or a long character switch.
            Stream(p,false);
        }

        void Stream(Vector3 p,bool startup)
        {
            last=p;pending=false;
            int active=0,loading=0,uploads=0;
            foreach(var cell in cells)
            {
                float d=(cell.centre-p).sqrMagnitude;
                int band=d<(cell.band==Near?82*82:73*73)?Near:d<(cell.band==Far?170*170:184*184)?Mid:Far;
                Packet ready=null;
                if(cell.loading!=null)
                {
                    // A second teleport may make the packet obsolete. Never upload
                    // obsolete data, or remove visible geometry before its replacement.
                    if(cell.loading.IsCompleted && (cell.dispatched!=band || uploads==0))
                    {
                        var packet=cell.loading.GetAwaiter().GetResult();
                        cell.loading=null;
                        if(cell.dispatched==band)ready=packet;
                    }
                    else loading++;
                }
                if(cell.band!=band && (band==Far || startup || ready!=null))
                {
                    var previous=cell.detail;
                    cell.detail=band==Far?null:CreateMesh(cell,band,ready);
                    if(band!=Far)uploads++;
                    if(previous)
                    {
                        previous.SetActive(false);
                        Destroy(previous.GetComponent<MeshFilter>().sharedMesh);
                        Destroy(previous);
                    }
                    if(cell.far)cell.far.SetActive(band==Far);
                    cell.band=band;
                }
                cell.requested=band;
                if(cell.band!=band || cell.loading!=null)pending=true;
                if(cell.band!=Far)active++;
            }
            ActiveCells=active;
            // Keep at most two packets in flight. A nearer facade always takes
            // priority over a distant band after a jump via the teleport menu.
            while(pending && loading<2)
            {
                Cell best=null;
                float distance=float.MaxValue;
                foreach(var c in cells)
                {
                    if(c.requested==c.band || c.loading!=null)continue;
                    float d=(c.centre-p).sqrMagnitude;
                    if(d>=distance)continue;
                    distance=d;best=c;
                }
                if(best==null)break;
                int desired=best.requested;
                best.dispatched=desired;
                int offset=best.packet[desired];
                var bytes=source;
                best.loading=Task.Run(()=>Packet.Read(bytes,offset,desired));
                loading++;
            }
        }

        void OnDestroy()
        {
            if(current==this){current=null;ActiveCells=0;}
            foreach(var (f,m) in legacy)if(f)f.sharedMesh=m;
            foreach(var (hit,m) in queries)if(hit)hit.sharedMesh=m;
            foreach(var m in palette.Values)if(m && m.name.StartsWith("Piermont "))Destroy(m);
            foreach(var mesh in owned)if(mesh)Destroy(mesh);
            foreach(var c in cells)if(c.detail)Destroy(c.detail.GetComponent<MeshFilter>().sharedMesh);
        }
    }

    internal sealed class PiermontGround : MonoBehaviour {}
}
