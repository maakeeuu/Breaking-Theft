using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace ABQ
{
    // Geometry and separation masks are authored together in Blender. An intact
    // stretch of timber uses two instanced models, independent of the number of bays.
    internal sealed partial class StreetDamage : MonoBehaviour
    {
        internal readonly struct Cut
        {
            internal readonly int Start,End;
            internal Cut(BinaryReader reader){Start=reader.ReadInt32();End=reader.ReadInt32();}
        }
        readonly Dictionary<(int,int,int),(int crc,Cut[] runs)> masks=new();
        readonly Dictionary<int,Cut[]> bound=new();
        readonly List<(string name,Vector3 position,float yaw,Vector3 scale)> placements=new();
        readonly Dictionary<string,(Mesh mesh,Material[] surfaces)> kit=new();
        readonly List<Material> custom=new();
        static Vector3 Point(BinaryReader r)=>new(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());

        internal void Read(Dictionary<string,Material> palette)
        {
            var asset=Resources.Load<TextAsset>("PiermontDamage");
            if(!asset)throw new FileNotFoundException("Missing Blender street kit.");
            using var stream=new MemoryStream(asset.bytes,false);
            Resources.UnloadAsset(asset);
            using var gz=new GZipStream(stream,CompressionMode.Decompress);
            using var r=new BinaryReader(gz);
            if(r.ReadInt32()!=0x31445453)throw new InvalidDataException("Street kit version");
            for(int n=r.ReadInt32();n>0;n--)
            {
                var cell=(r.ReadInt32(),r.ReadInt32(),r.ReadInt32());
                int crc=r.ReadInt32();
                var ranges=new Cut[r.ReadInt32()];
                for(int j=0;j<ranges.Length;j++)ranges[j]=new Cut(r);
                masks.Add(cell,(crc,ranges));
            }
            for(int n=r.ReadInt32();n>0;n--)
                placements.Add((r.ReadString(),Point(r),r.ReadSingle(),Point(r)));
            var colors=new Dictionary<string,Material>();
            for(int i=r.ReadInt32();i>0;i--)
            {
                string key=r.ReadString();
                ColorUtility.TryParseHtmlString("#"+r.ReadString(),out var color);
                var mat=new Material(palette.TryGetValue(key,out var matching)?matching:palette["metal"])
                    {name="Street "+key,enableInstancing=true};
                if(!matching)
                {
                    mat.SetColor("_BaseColor",color);
                    mat.SetFloat("_Smoothness",key switch {"rubber"=>.12f,"aluminium"=>.64f,"label"=>.16f,_=>.35f});
                    mat.SetFloat("_Metallic",key=="aluminium"?.66f:0);
                }
                colors.Add(key,mat);
                if(key=="sodium")DayNight.StreetLens(mat);
                custom.Add(mat);
            }
            ReadModels(r,colors);
        }
        void ReadModels(BinaryReader r,Dictionary<string,Material> colors)
        {
            for(int n=r.ReadInt32();n>0;n--)
            {
                string key=r.ReadString();
                var materials=new Material[r.ReadInt32()];
                var mesh=new Mesh{name="Piermont "+key};
                var positions=new List<Vector3>();
                var normals=new List<Vector3>();
                var uv=new List<Vector2>();
                var faces=new int[materials.Length][];
                for(int i=0;i<faces.Length;i++)
                {
                    materials[i]=colors[r.ReadString()];
                    var triangles=faces[i]=new int[r.ReadInt32()];
                    for(int j=0;j<triangles.Length;j++)
                    {
                        triangles[j]=positions.Count;
                        positions.Add(Point(r));normals.Add(Point(r));
                        uv.Add(new Vector2(r.ReadSingle(),r.ReadSingle()));
                    }
                }
                if(positions.Count>65535)mesh.indexFormat=IndexFormat.UInt32;
                mesh.SetVertices(positions);mesh.SetNormals(normals);mesh.SetUVs(0,uv);
                mesh.subMeshCount=materials.Length;
                for(int i=0;i<faces.Length;i++)mesh.SetTriangles(faces[i],i,false);
                mesh.RecalculateBounds();mesh.RecalculateTangents();mesh.UploadMeshData(true);
                kit.Add(key,(mesh,materials));
            }
        }

        internal void Bind(byte[] bytes,int x,int z,int band,int offset,int size)
        {
            if(masks.TryGetValue((x,z,band),out var mask) && size>=18 &&
                BitConverter.ToInt32(bytes,offset+size-8)==mask.crc)bound.Add(offset,mask.runs);
        }
        internal Cut[] Cuts(int offset)=>bound.TryGetValue(offset,out var result)?result:null;

        sealed class Item
        {
            internal string kind;
            internal Transform site;
            internal readonly List<Collider> contacts=new();
            internal Renderer[] originals;
            internal float mass,threshold,transfer,spin;
            internal Light fixture;
            internal MeshRenderer pane;
            internal Vector3 size;
            internal bool broken;
            internal double bikePass=-1;
            internal float until,wear;
            internal readonly List<Rigidbody> pieces=new();
            internal Item(string label,Transform anchor){kind=label;site=anchor;}
            internal float Mass=>mass>0?mass:kind switch
            {
                "smBollard"=>48,"smCan"=>16,
                "lamp"=>169,"gate"=>61,"stop"=>16,"post"=>24,"boards"=>32,"bin"=>18,"pane"=>8,_=>11
            };
            internal float Threshold=>mass>0?threshold:kind switch
            {
                "smBollard"=>5.3f,"smCan"=>.9f,
                "lamp"=>7.6f,"gate"=>4.5f,"stop"=>2.8f,"post"=>4.2f,"boards"=>3.2f,"bin"=>.54f,"pane"=>1.2f,_=>2.15f
            };
        }
        static StreetDamage active;
        readonly Dictionary<Collider,Item> lookup=new();
        readonly List<Item> damaged=new();
        readonly List<Item> planks=new(),posts=new();
        Matrix4x4[] boardPoses,postPoses;
        int boardCount,postCount;
        bool fenceDirty;
        readonly System.Random noise=new(14527);
        Camera eye;
        Walk walker;
        float nextPoll;
        bool windows;
        AudioClip timber,metal,rattle,chime;
        readonly AudioSource[] channels=new AudioSource[6];
        int cursor;

        static Transform Node(string name,Transform parent)
        {
            var t=new GameObject(name).transform;
            t.SetParent(parent,false);
            return t;
        }
        MeshRenderer Visual(string name,Transform t)
        {
            var source=kit[name];
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=source.mesh;
            var renderer=t.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterials=source.surfaces;
            return renderer;
        }

        // Separate shot proxies use the same local centres and sizes. Only the
        // physical collider participates in movement or chassis overlap queries.
        void Hull(Item prop,Vector3 centre,Vector3 size)
        {
            for(int i=0;i<2;i++)
            {
                var node=i==0?prop.site:Node(prop.kind+" hit",prop.site);
                if(i==1)node.gameObject.layer=Revolver.TargetLayer;
                var box=node.gameObject.AddComponent<BoxCollider>();
                box.size=size;box.center=centre;
                if(i==1)box.excludeLayers=~0;
                Register(prop,box);
            }
        }
        void Register(Item prop,Collider c)
        {
            lookup.Add(c,prop);
            prop.contacts.Add(c);
        }
        internal void Install()
        {
            active=this;
            if(masks.Count!=bound.Count)
            {
                bound.Clear();
                Debug.LogError("Piermont mismatch. Kept all static faces. Re-export SourceArt/Albuquerque/street_damage.py.");
                return;
            }
            var root=Node("Piermont roadside",transform);
            foreach(var (name,position,yaw,size) in placements)
            {
                var t=Node(name,root);
                t.SetPositionAndRotation(position,Quaternion.Euler(0,yaw,0));t.localScale=size;
                var prop=new Item(name,t);
                if(name!="boards" && name!="post")Visual(name,t);
                switch(name)
                {
                    case "boards":
                        Hull(prop,new Vector3(0,-.98f,0),new Vector3(2.39f,1.96f,.105f));planks.Add(prop);break;
                    case "post":
                        Hull(prop,new Vector3(0,-.95f,0),new Vector3(.165f,2.01f,.165f));posts.Add(prop);break;
                    case "lamp":
                        Hull(prop,new Vector3(0,3.3f,0),new Vector3(.185f,6.65f,.185f));
                        Hull(prop,new Vector3(0,7.23f,-1.7f),new Vector3(.36f,.25f,2.09f));break;
                    case "stop":
                        Hull(prop,new Vector3(0,1.28f,0),new Vector3(.076f,2.63f,.056f));
                        Hull(prop,new Vector3(0,2.43f,-.05f),new Vector3(.737f,.741f,.042f));break;
                    case "mail":
                        Hull(prop,new Vector3(0,.52f,0),new Vector3(.116f,1.07f,.116f));
                        Hull(prop,new Vector3(0,1.17f,0),new Vector3(.27f,.32f,.526f));break;
                    case "gate":
                        Hull(prop,new Vector3(0,.74f,0),new Vector3(.096f,1.62f,1.92f));break;
                    case "bin":
                        Hull(prop,new Vector3(0,.515f,0),new Vector3(.665f,1.02f,.755f));
                        Visual("lid",Node("Lid",t));break;
                }
            }
            placements.Clear();masks.Clear();
            boardPoses=new Matrix4x4[planks.Count];
            postPoses=new Matrix4x4[posts.Count];
            fenceDirty=true;
            RefreshFence();
            var home=FindAnyObjectByType<WalterExteriorSite>();
            if(home)
            {
                var anchor=Node("White driveway mailbox",root);
                anchor.position=new Vector3(10.76f,0,-15.29f);
                var mailbox=new Item("mail",anchor);
                foreach(var c in home.GetComponentsInChildren<Collider>(true))
                    if(c.name.EndsWith("COL_MailboxPost",StringComparison.Ordinal) ||
                        c.name.EndsWith("COL_MailboxBody",StringComparison.Ordinal))Register(mailbox,c);
                var views=new List<Renderer>();
                foreach(var renderer in home.GetComponentsInChildren<MeshRenderer>(true))
                    if(renderer.name.StartsWith("Cell_1_-2_Core_WHX_Mailbox",StringComparison.Ordinal) ||
                       renderer.name=="Cell_1_-2_Core_WHX_Flag")views.Add(renderer);
                mailbox.originals=views.ToArray();
            }
            walker=FindAnyObjectByType<Walk>();
            timber=Resources.Load<AudioClip>("BloodCargo/Sfx/BatObject0");
            metal=Resources.Load<AudioClip>("BloodCargo/Sfx/BatObject1");
            rattle=Resources.Load<AudioClip>("BloodCargo/Sfx/FistObject1");
            if(Probe.Active)Debug.Log($"ABQ STREET KIT planks={planks.Count} posts={posts.Count} contacts={lookup.Count}");
        }
        // Intact timber is stationary. Only a break or repair changes these batches.
        void RefreshFence()
        {
            if(!fenceDirty)return;
            boardCount=Collect(planks,boardPoses);
            postCount=Collect(posts,postPoses);
            fenceDirty=false;
        }
        static int Collect(List<Item> items,Matrix4x4[] poses)
        {
            int n=0;
            foreach(var item in items)
            {
                if(item.broken)continue;
                poses[n++]=item.site.localToWorldMatrix;
            }
            return n;
        }
        void Submit(string key,Matrix4x4[] poses,int count)
        {
            if(count==0)return;
            var (mesh,surfaces)=kit[key];
            for(int i=0;i<surfaces.Length;i++)
            {
                var rp=new RenderParams(surfaces[i]){shadowCastingMode=ShadowCastingMode.On,receiveShadows=true,
                    lightProbeUsage=LightProbeUsage.Off};
                const int limit=500;
                for(int start=0;start<count;start+=limit)
                    Graphics.RenderMeshInstanced(rp,mesh,i,poses,Math.Min(limit,count-start),start);
            }
        }
        void LateUpdate()
        {
            RefreshFence();
            Submit("boards",boardPoses,boardCount);Submit("post",postPoses,postCount);
            if(Time.time<nextPoll)return;
            nextPoll=Time.time+.75f;
            if(!eye)eye=walker?walker.view:Camera.main;
            if(!eye)return;
            for(int i=damaged.Count-1;i>=0;i--)
            {
                Item prop=damaged[i];
                if(!prop.site){foreach(var piece in prop.pieces)if(piece)Destroy(piece.gameObject);damaged.RemoveAt(i);continue;}
                if(Time.time<prop.until || (eye.transform.position-prop.site.position).sqrMagnitude<175*175)continue;
                if(walker && walker.Vehicles!=null && Occupied(prop.site.position))continue;
                // Don't reset a visible row of fences, even at long draw distance.
                Vector3 p=eye.WorldToViewportPoint(prop.site.position);
                if(p.z>0 && p.x>-.10f && p.x<1.10f && p.y>-.10f && p.y<1.10f)continue;
                Restore(prop);
                damaged.RemoveAt(i);
            }
        }
        bool Occupied(Vector3 at)
        {
            if((walker.transform.position-at).sqrMagnitude<16)return true;
            if(walker.Ducati && (walker.Ducati.transform.position-at).sqrMagnitude<16)return true;
            foreach(var car in walker.Vehicles)if((car.Position-at).sqrMagnitude<36)return true;
            return walker.Rv!=null && (walker.Rv.Root.position-at).sqrMagnitude<81;
        }
        void Restore(Item item)
        {
            foreach(var rb in item.pieces)if(rb)Destroy(rb.gameObject);
            item.pieces.Clear();item.broken=false;item.wear=0;item.bikePass=-1;
            if(item.kind is "boards" or "post")fenceDirty=true;
            item.site.gameObject.SetActive(true);
            foreach(var c in item.contacts)if(c)c.enabled=true;
            if(item.originals!=null)foreach(var r in item.originals)if(r)r.enabled=true;
            if(item.fixture)item.fixture.gameObject.SetActive(true);
            if(item.kind=="lamp")DayNight.StreetFixtureDown(false);
        }
        void OnDestroy()
        {
            if(active==this)active=null;
            foreach(var m in custom)Destroy(m);
            foreach(var part in kit.Values)Destroy(part.mesh);
            foreach(var burst in bursts)if(burst)burst.Dispose();
            if(chime)Destroy(chime);
        }
    }
}
