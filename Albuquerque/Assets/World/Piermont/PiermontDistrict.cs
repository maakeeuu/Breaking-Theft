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
        StreetDamage furniture;
        readonly List<Mesh> owned=new();
        int sourceSections,renderSections,triangleCorners,uploadedVertices;
        readonly Dictionary<string,Material> palette=new();
        // Built before the first decode. Workers only read this immutable lookup.
        readonly Dictionary<string,(string name,bool cutout)> casterKeys=new();
        int shadowSource,shadowGroups,shadowCorners,shadowVertices;
        Texture2D paintColors,paintFinish;
        readonly PiermontWindows homes=new();
        internal static PiermontWindows Homes=>current?current.homes:null;
        // Only opaque FtTrim variants with constant color/smoothness and no maps.
        // Keep this table on the CPU so the worker can project UVs without Unity objects.
        static readonly string[] PaintSlots={"trim","joint","slateTrim","oxblood","shadow","glass","metal","bronze"};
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
        static byte SurfaceCode(Vector3 p)
        {
            if(!current||Mathf.Abs(p.x)>=Extent||Mathf.Abs(p.z)>=Extent)return 0;
            return current.surfaces[Mathf.RoundToInt((p.z+Extent)*2)*Size+Mathf.RoundToInt((p.x+Extent)*2)];
        }
        internal static bool Footpath(Vector3 p)=>SurfaceCode(p)==2;
        internal static bool Roadway(Vector3 p)=>SurfaceCode(p)==1;

        internal static bool Sample(Vector3 p,out float h,out bool paved)
        {
            h=0;paved=false;
            if(!current || Mathf.Abs(p.x)>=Extent || Mathf.Abs(p.z)>=Extent ||
                (p.x>=-5.85f && p.x<=21.4f && p.z>=-15.65f && p.z<=20.5f))return false;
            float x=2*(p.x+Extent),z=2*(p.z+Extent);
            // The last representable position inside the district can round
            // to the final sample after adding Extent. Keep both neighbours valid.
            int ix=Mathf.Min((int)x,Size-2),iz=Mathf.Min((int)z,Size-2);
            int i=iz*Size+ix;
            float u=x-ix,v=z-iz;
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
            furniture=gameObject.AddComponent<StreetDamage>();
            furniture.Read(palette);
            if(!Probe.Active || Array.IndexOf(Environment.GetCommandLineArgs(),"-piermontOriginalCasters")<0)
                CollectCasterKeys();
            TrimBackdrop();
            for(int i=0;i<count;i++)
            {
                int x=reader.ReadInt32(),z=reader.ReadInt32();
                var cell=new Cell{name=$"Piermont {x},{z}",centre=new Vector3(x*60+30,0,z*60+30)};
                for(int j=0;j<6;j++)
                {
                    int length=reader.ReadInt32();
                    cell.packet[j]=(int)reader.BaseStream.Position;
                    furniture.Bind(source,x,z,j,cell.packet[j],length);
                    reader.BaseStream.Position+=length;
                }
                cells.Add(cell);
            }
            // Validate every layer before removing a single static face.
            furniture.Install();
            foreach(var cell in cells)
            {
                CreateMesh(cell,0);
                CreateMesh(cell,1);
                CreateMesh(cell,2);
                cell.far=CreateMesh(cell,Far);
            }
            focus=FindAnyObjectByType<Walk>()?.transform;
            Stream(focus?focus.position:Vector3.zero,true);
            if(Probe.Active)Debug.Log($"PIERMONT GEOMETRY startup sections={sourceSections} grouped={renderSections} corners={triangleCorners} vertices={uploadedVertices}");
            if(Probe.Active)Debug.Log($"PIERMONT SHADOWS startup sections={shadowSource} grouped={shadowGroups} corners={shadowCorners} vertices={shadowVertices}");
            Debug.Log($"Piermont {count} cells, {ActiveCells} detailed, {legacy.Count} trimmed street batches");
        }

        readonly Material[] foliageGroups=new Material[4];
        float previousScatter=-1;

        // Approximate diffuse transmission by a sunlit leaf. HDRP multiplies
        // this radiance by the actual leaf albedo, so holes remain empty and
        // even shaded clusters retain the individual leaf veins. No night glow.
        internal static void SetCanopySun(float illuminance,Color tint)
        {
            if(!current)return;
            float scatter=.092f*illuminance/Mathf.PI;
            if(scatter>0 && Mathf.Abs(current.previousScatter-scatter)<.14f)return;
            if(scatter==current.previousScatter)return;
            current.previousScatter=scatter;
            Color gain=tint.linear*new Color(.74f,1,.56f)*scatter;
            foreach(var m in current.foliageGroups)m.SetColor("_EmissiveColor",gain);
        }

        void Materials()
        {
            Material Find(string key)=>GameObject.Find("Street__"+key).GetComponent<Renderer>().sharedMaterial;
            var plaster=Find("FtCement");
            var finishes=Resources.Load<PiermontFinishes>("PiermontFinishes");
            var plain=Find("FtTrim");
            void Tint(string name,Material template,string hex,float smooth=.17f)
            {
                var m=new Material(template){name="Piermont "+name};
                ColorUtility.TryParseHtmlString("#"+hex,out var c);
                m.SetColor("_BaseColor",c);m.SetFloat("_Smoothness",smooth);
                palette[name]=m;
            }
            // The maps share the Lit shader's base UV transform. The ARM
            // importer swizzles (AO, roughness, metal) to (0, AO, 1, 1-R).
            void Surface(string key,Texture2D color,Texture2D normal,Texture2D mask,
                         float width,float height,float strength,float maxSmoothness)
            {
                var m=palette[key];
                m.SetTexture("_BaseColorMap",color);
                m.SetTexture("_NormalMap",normal);
                m.SetTexture("_MaskMap",mask);
                m.SetTextureScale("_BaseColorMap",new Vector2(1/width,1/height));
                m.SetFloat("_NormalScale",strength);
                m.SetFloat("_AORemapMin",.14f);
                m.SetFloat("_AORemapMax",1);
                m.SetFloat("_SmoothnessRemapMin",.025f);
                m.SetFloat("_SmoothnessRemapMax",maxSmoothness);
                m.EnableKeyword("_NORMALMAP");
                m.EnableKeyword("_NORMALMAP_TANGENT_SPACE");
                m.EnableKeyword("_MASKMAP");
                if(Probe.Active)Debug.Log($"PIERMONT SURFACE {key} {color.name} {normal.format} {mask.format} mip={color.mipmapCount}");
            }
            Tint("tar",finishes.plaster,"BBC5CE");
            Surface("tar",finishes.roadColor,finishes.roadNormal,finishes.roadMask,3.8f,3.8f,.58f,.52f);
            Tint("concrete",finishes.plaster,"D3D7DB");
            Tint("pave",finishes.plaster,"DBDCDF");
            Surface("concrete",finishes.slabColor,finishes.slabNormal,finishes.slabMask,3.65f,3.65f,.59f,.61f);
            Surface("pave",finishes.slabColor,finishes.slabNormal,finishes.slabMask,5.2f,5.2f,.56f,.58f);
            Tint("blockGray",finishes.plaster,"C5C6C7");
            Tint("blockSand",finishes.plaster,"E0CDB5");
            Tint("blockIvory",finishes.plaster,"F6F1E2");
            foreach(string k in new[]{"blockGray","blockSand","blockIvory"})
                Surface(k,finishes.blockColor,finishes.blockNormal,finishes.blockMask,2.14f,2.14f,.54f,.46f);
            void Ground(string key,string hex,Texture2D albedo,Texture2D normal,float scale)
            {
                Tint(key,plaster,hex,.12f);
                var m=palette[key];
                m.SetTexture("_BaseColorMap",albedo);
                m.SetTexture("_NormalMap",normal);
                m.SetTextureScale("_BaseColorMap",Vector2.one*scale);
                m.SetFloat("_NormalScale",.90f);
            }
            Ground("gravel","BCC7DB",finishes.gravel,finishes.gravelNormal,.29f);
            Ground("yardLight","DBE5F6",finishes.gravel,finishes.gravelNormal,.27f);
            Ground("yardRose","C7ABA2",finishes.gravel,finishes.gravelNormal,.31f);
            Ground("yardOchre","DED1C2",finishes.sand,finishes.sandNormal,.32f);
            Ground("yardEarth","BCB2AF",finishes.sand,finishes.sandNormal,.32f);
            Ground("yardSage","D7FBBC",finishes.grass,finishes.grassNormal,.23f);
            Ground("yardFringe","DFD5A5",finishes.grass,finishes.grassNormal,.23f);
            Ground("mulch","926F58",finishes.sand,finishes.sandNormal,.46f);
            Tint("saltillo",finishes.brick,"C48867");
            Tint("limebrick",finishes.brick,"E3D9C6");Tint("slateTrim",plain,"4A5D69");
            Tint("stucco",finishes.stucco,"D9B590");Tint("buff",finishes.stucco,"BB8D65");
            Tint("cream",plaster,"E7DCCA");Tint("sand",finishes.stucco,"CCAE8E");
            Tint("putty",finishes.plaster,"BBAF9E");Tint("adobe",finishes.stucco,"AB7657");
            Tint("stone",finishes.plaster,"ACA79C");Tint("masonry",finishes.brick,"B77053");
            Tint("siding",finishes.boards,"A47B56");
            Tint("fieldstone",finishes.stone,"977F6A");
            Tint("trim",plain,"DDD2BD");Tint("wood",finishes.boards,"604638");
            Tint("clay",finishes.tile,"A28976");Tint("brown",finishes.shingle,"8B6D58");
            Tint("cedar",finishes.shingle,"AD8F71");Tint("shale",finishes.shingle,"595756");
            Tint("membrane",plaster,"CCC9BD");Tint("ash",finishes.shingle,"827F7B");
            Tint("pewter",finishes.shingle,"A6A39D");
            Tint("joint",plain,"968A7F");
            Tint("russet",finishes.tile,"914C35");Tint("brick",finishes.brick,"8B5941");
            Tint("oxblood",plain,"8D3326");Tint("glass",plain,"33424A",.82f);
            Tint("metal",plain,"90918B",.53f);Tint("bronze",plain,"584638",.4f);
            Tint("shadow",plain,"29231F");
            foreach(string k in new[]{"clay","russet"})
                Surface(k,finishes.terracottaColor,finishes.terracottaNormal,finishes.terracottaMask,2,2,.81f,.55f);
            foreach(string k in new[]{"stucco","buff","sand","adobe"})
            {
                Surface(k,finishes.renderColor,finishes.renderNormal,finishes.renderMask,3,.75f,.84f,.42f);
                // Compensate for beige pigment in the scan before applying
                // the lot's paint tint. Avoid staining every wall orange.
                var m=palette[k];
                m.SetColor("_BaseColor",m.GetColor("_BaseColor")*new Color(1.38f,1.56f,1.90f));
            }
            var foliage=Find("FtShade");
            Tint("yucca",foliage,"7B9985");
            // These are individual solid blades. Only leafy branches need holes.
            palette["yucca"].SetTexture("_BaseColorMap",Texture2D.whiteTexture);
            Tint("rush",palette["yucca"],"A89F5F");
            int leafIndex=0;
            void Bough(string key,string hex)
            {
                Tint(key,finishes.branch,hex,.14f);
                var m=palette[key];
                foliageGroups[leafIndex++]=m;
                m.SetTexture("_BaseColorMap",finishes.boughs);
                m.SetFloat("_AlbedoAffectEmissive",1f);
                m.SetFloat("_AlphaCutoff",.48f);
                m.SetFloat("_AlphaCutoffPrepass",.48f);
                m.SetFloat("_AlphaCutoffPostpass",.48f);
                // A filtered edge transmits light. Avoid opaque shadows
                // where several partly covered mip texels overlap.
                m.SetFloat("_UseShadowThreshold",1);
                m.SetFloat("_AlphaCutoffShadow",.55f);
                m.SetFloat("_EmissiveExposureWeight",1);
                // Keep the bent canopy normals on both sides of each twig.
                m.SetFloat("_DoubleSidedNormalMode",2);
                m.SetVector("_DoubleSidedConstants",Vector4.one);
            }
            Bough("bough","98AC83");Bough("boughSage","BFBC93");
            Bough("boughNeedle","789B91");Bough("boughRed","EE704F");
            Tint("copper",foliage,"924637");
            Tint("leaf",foliage,"5E7744");Tint("sage",foliage,"94A15C");Tint("pine",foliage,"384D30");
            Tint("twig",Find("FtBark"),"614D3E");Tint("olive",foliage,"778B43");Tint("needles",foliage,"4D6238");

            // One HDRP Lit pass per group of solid finishes. No mip mixing at
            // oblique angles: all three corners sample the exact same texel.
            int width=PaintSlots.Length;
            paintColors=new Texture2D(width,1,TextureFormat.RGBA32,false,false)
                {name="Piermont colors",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            paintFinish=new Texture2D(width,1,TextureFormat.RGBAFloat,false,true)
                {name="Piermont finishes",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            for(int i=0;i<width;i++)
            {
                var src=palette[PaintSlots[i]];
                paintColors.SetPixel(i,0,src.GetColor("_BaseColor"));
                paintFinish.SetPixel(i,0,new Color(0,1,1,src.GetFloat("_Smoothness")));
            }
            paintColors.Apply(false,true);paintFinish.Apply(false,true);
            // The Resources template retains the Lit mask + emission variant in
            // stripped players. The atlas and lighting are per-world instances.
            var paint=new Material(Resources.Load<Material>("PiermontPaint")){name="Piermont paint"};
            paint.SetColor("_BaseColor",Color.white);
            paint.SetTexture("_BaseColorMap",paintColors);
            paint.SetTexture("_MaskMap",paintFinish);
            paint.EnableKeyword("_MASKMAP");
            homes.Initialize(transform,paint,Array.IndexOf(PaintSlots,"glass"),width);
            palette["paint"]=paint;
        }

        void CollectCasterKeys()
        {
            // Only solid, non-displaced HDRP/Lit depth passes with the same
            // culling state are interchangeable. Keep cutouts in their own
            // groups with original UVs. Fall back for custom materials.
            var solids=new Dictionary<float,string>();
            foreach(var (key,m) in palette)
            {
                if(m.shader.name!="HDRP/Lit" || m.GetFloat("_SurfaceType")!=0 ||
                    m.GetFloat("_DisplacementMode")!=0 || !m.GetShaderPassEnabled("ShadowCaster"))continue;
                if(m.IsKeywordEnabled("_ALPHATEST_ON"))
                {
                    casterKeys[key]=(key,true);
                    continue;
                }
                float state=m.GetFloat("_CullMode");
                if(!solids.TryGetValue(state,out var first))solids[state]=first=key;
                casterKeys[key]=(first,false);
            }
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
            public int originalSections;
            public string[] materials;
            public int[] ends,indices;
            public readonly List<Vector3> vertices=new();
            public Vector2[] uv;
            public Vector3[] normals;
            public Vector4[] tangents;
            public Packet strip;
            public List<PiermontWindows.Opening> openings;
            public ShadowGeometry shadows;

            public static Packet Read(byte[] bytes,int offset,int band,Vector3 centre,StreetDamage.Cut[] cuts,
                                      Dictionary<string,(string name,bool cutout)> casters)
            {
                // Each section is one length-prefixed gzip member. ISIZE gives
                // the uncompressed byte count including names and offsets.
                // Reserve its vertex storage once, even on a long cell crossing.
                int compressed=BitConverter.ToInt32(bytes,offset-4);
                if(compressed<18 || compressed>bytes.Length-offset)throw new InvalidDataException("Piermont section");
                int length=BitConverter.ToInt32(bytes,offset+compressed-4);
                if(length<4 || length>128*1024*1024)throw new InvalidDataException("Piermont section size");
                using var input=new MemoryStream(bytes,offset,compressed,false);
                using var zip=new GZipStream(input,CompressionMode.Decompress);
                using var data=new BinaryReader(zip);
                int count=data.ReadInt32();
                var result=new Packet{materials=new string[count],ends=new int[count+1]};
                result.vertices.Capacity=length/12;
                int corner=0,cut=0;
                for(int i=0;i<count;i++)
                {
                    result.materials[i]=data.ReadString();
                    int n=data.ReadInt32();
                    if(n<0 || n%3!=0 || n>length/12-result.vertices.Count)throw new InvalidDataException("Piermont vertices");
                    var block=data.ReadBytes(n*12);
                    if(block.Length!=n*12)throw new InvalidDataException("Piermont triangle packet");
                    var positions=System.Runtime.InteropServices.MemoryMarshal.Cast<byte,Vector3>(block.AsSpan());
                    if(cuts==null)
                        for(int j=0;j<positions.Length;j++)result.vertices.Add(positions[j]);
                    else
                        for(int j=0;j<positions.Length;j++,corner++)
                        {
                            while(cut<cuts.Length && corner>=cuts[cut].End)cut++;
                            if(cut==cuts.Length || corner<cuts[cut].Start)result.vertices.Add(positions[j]);
                        }
                    result.ends[i+1]=result.vertices.Count;
                }
                result.indices=new int[result.vertices.Count];
                for(int i=0;i<result.indices.Length;i++)result.indices[i]=i;
                if(count>0 && band!=1)
                {
                    result.Project();
                    result.GroupPaint(band,centre);
                    // The four L-shaped batches around the original lot used
                    // to cover all three interior point lights with their AABBs.
                    // Split after normal generation so leaf smoothing crosses
                    // the partition. All vertices and all shadow passes remain.
                    if(Math.Abs(centre.x)==30 && Math.Abs(centre.z)==30 && band!=0 && band!=Far)
                        result.SplitLot(centre);
                    int corners=result.vertices.Count+(result.strip?.vertices.Count??0);
                    // Let Unity reject dense groups outside a frustum or shadow
                    // cascade. Do not multiply the draws of distant blocks.
                    if(band==Near)
                    {
                        var side=result.strip;
                        result.Subdivide();
                        side?.Subdivide();
                    }
                    for(var part=result;part!=null;part=part.strip)
                    {
                        corners-=part.ends[^1];
                        part.IndexCorners();
                        if(band is 2 or Mid or Near)
                            part.shadows=ShadowGeometry.Pack(part,casters);
                    }
                    if(corners!=0)throw new InvalidDataException("Piermont partition lost triangles");
                }
                return result;
            }

            void GroupPaint(int band,Vector3 centre)
            {
                originalSections=materials.Length;
                int groups=0;
                for(int i=0;i<materials.Length;i++)
                {
                    var name=materials[i];
                    int slot=Array.IndexOf(PaintSlots,name);
                    if(slot>=0)
                    {
                        if(name!="glass" || !PiermontWindows.Project(vertices,uv,ends[i],ends[i+1],centre,
                            band==Far,slot,PaintSlots.Length,ref openings))
                            Array.Fill(uv,new Vector2((slot+.5f)/PaintSlots.Length,0),ends[i],ends[i+1]-ends[i]);
                        name="paint";
                        if(groups>0 && materials[groups-1]==name)continue;
                    }
                    materials[groups]=name;
                    ends[groups++]=ends[i];
                }
                ends[groups]=vertices.Count;
                if(groups!=materials.Length)
                {
                    Array.Resize(ref materials,groups);
                    Array.Resize(ref ends,groups+1);
                }
            }

            void SplitLot(Vector3 centre)
            {
                bool InStrip(Vector3 p)=>centre.z<0?p.z>=-7.25f:p.z<=8.36f;
                bool Move(int i)=>InStrip(vertices[i]) || InStrip(vertices[i+1]) || InStrip(vertices[i+2]);
                Split(Move,3);
            }

            // Partition on triangle centres, after producing normals and UVs.
            // Keep the entire linked set at the same LOD with one probe anchor.
            void Subdivide()
            {
                if(vertices.Count<16000*3)return;
                var before=strip;
                var lo=vertices[0];
                var hi=lo;
                foreach(var p in vertices){lo=Vector3.Min(lo,p);hi=Vector3.Max(hi,p);}
                var cut=(lo+hi)*1.5f;
                bool AlongX(int i)=>vertices[i].x+vertices[i+1].x+vertices[i+2].x>cut.x;
                Split(AlongX,3000*3);
                for(var part=this;part!=before; )
                {
                    var next=part.strip;
                    if(part.vertices.Count>=9500*3)
                    {
                        var points=part.vertices;
                        part.Split(i=>points[i].z+points[i+1].z+points[i+2].z>cut.z,2600*3);
                    }
                    part=next;
                }
            }

            void Split(Func<int,bool> move,int minimum)
            {
                int size=0;
                for(int i=0;i<vertices.Count;i+=3)if(move(i))size+=3;
                if(size<minimum || vertices.Count-size<minimum)return;
                strip=new Packet{strip=strip,uv=new Vector2[size],normals=new Vector3[size],tangents=new Vector4[size],
                    indices=new int[size]};
                strip.vertices.Capacity=size;
                var names=new List<string>();
                var offsets=new List<int>{0};
                int write=0,kept=0;
                for(int m=0;m<materials.Length;m++)
                {
                    int from=ends[m],to=ends[m+1],start=write;
                    string material=materials[m];
                    for(int i=from;i<to;i+=3)
                    {
                        if(move(i))
                        {
                            int dst=strip.vertices.Count;
                            for(int k=i;k<i+3;k++)strip.vertices.Add(vertices[k]);
                            Array.Copy(uv,i,strip.uv,dst,3);
                            Array.Copy(normals,i,strip.normals,dst,3);
                            Array.Copy(tangents,i,strip.tangents,dst,3);
                        }
                        else
                        {
                            if(write!=i)
                            {
                                for(int k=0;k<3;k++)vertices[write+k]=vertices[i+k];
                                Array.Copy(uv,i,uv,write,3);
                                Array.Copy(normals,i,normals,write,3);
                                Array.Copy(tangents,i,tangents,write,3);
                            }
                            write+=3;
                        }
                    }
                    if(start!=write)
                    {
                        materials[kept]=material;
                        ends[kept++]=start;
                    }
                    if(strip.vertices.Count==offsets[^1])continue;
                    names.Add(material);offsets.Add(strip.vertices.Count);
                }
                Array.Resize(ref materials,kept);
                Array.Resize(ref ends,kept+1);
                ends[kept]=write;
                vertices.RemoveRange(write,size);
                strip.materials=names.ToArray();strip.ends=offsets.ToArray();
            }

            // A small fixed cache also catches shared edges between neighbouring
            // quads, roof cuts and tree fans. A hash collision can only forfeit
            // reuse, never merge vertices with different surface attributes.
            void IndexCorners()
            {
                bool Same(int a,int b)=>vertices[a].Equals(vertices[b]) &&
                    normals[a].Equals(normals[b]) && uv[a].Equals(uv[b]) && tangents[a].Equals(tangents[b]);
                Span<int> cache=stackalloc int[512];
                cache.Clear();
                int used=0;
                for(int m=0;m<materials.Length;m++)
                {
                    int start=used;
                    for(int i=ends[m];i<ends[m+1];i++)
                    {
                        uint h=unchecked((uint)vertices[i].GetHashCode()*2654435761u);
                        int slot=(int)(h>>23);
                        int previous=cache[slot]-1;
                        if(previous>=start && Same(i,previous))
                        {
                            indices[i]=previous;
                            continue;
                        }
                        indices[i]=used;
                        if(i!=used)
                        {
                            vertices[used]=vertices[i];uv[used]=uv[i];
                            normals[used]=normals[i];tangents[used]=tangents[i];
                        }
                        cache[slot]=++used;
                    }
                }
                vertices.RemoveRange(used,vertices.Count-used);
            }

            // The three broadleaf quadrants and the fine-leaf quadrant are
            // rendered by SourceArt/Albuquerque/Modules/canopy.py. In ABQ1
            // a complete branch is always a,b,c / a,c,d before spatial splits.
            void ProjectBoughs(int start,int end,bool needle)
            {
                if((end-start)%6!=0)throw new InvalidDataException("Incomplete Piermont bough");
                for(int i=start;i<end;i+=6)
                {
                    var across=(vertices[i+1]-vertices[i]).normalized;
                    var axis=(vertices[i+5]-vertices[i]).normalized;
                    int slot=needle?3:(i-start)/6%3;
                    float x=.5f*(slot&1)+.006f,y=.5f*(slot>>1)+.006f;
                    uv[i]=uv[i+3]=new Vector2(x,y);
                    uv[i+1]=new Vector2(x+.488f,y);
                    uv[i+2]=uv[i+4]=new Vector2(x+.488f,y+.488f);
                    uv[i+5]=new Vector2(x,y+.488f);
                    for(int j=0;j<6;j++)
                    {
                        bool right=j==1 || j==2 || j==4;
                        bool tip=j==2 || j==4 || j==5;
                        var n=(Vector3.up*.49f+axis*(tip ? 1f : .54f)+across*(right ? .52f : -.52f)).normalized;
                        var tangent=Vector3.ProjectOnPlane(across,n).normalized;
                        normals[i+j]=n;
                        tangents[i+j]=new Vector4(tangent.x,tangent.y,tangent.z,1);
                    }
                }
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
                    if(key is "bough" or "boughSage" or "boughRed" or "boughNeedle")
                    {
                        ProjectBoughs(ends[m],ends[m+1],key=="boughNeedle");
                        continue;
                    }
                    bool roof=key is "clay" or "russet" or "ash" or "shale" or "pewter" or "brown" or "cedar";
                    bool courses=key is "blockGray" or "blockSand" or "blockIvory" or "brick" or "masonry" or "limebrick" or "siding";
                    bool leaves=key=="twig" || key=="leaf" || key=="pine" || key=="olive" || key=="sage" || key=="needles" || key=="copper" || key=="yucca";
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
                        // Follow the eave rather than projecting the shingles
                        // down the world axes on rotated, pitched roofs.
                        if((roof && top && n.y<.99995f && n.y>0) ||
                           (courses && !top && Mathf.Abs(n.y)<.001f))
                        {
                            u=Vector3.Cross(n,Vector3.up).normalized;
                            if(roof)v=Vector3.Cross(u,n);
                        }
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

        // ShadowCaster on plain HDRP Lit reads position alone. Use the same
        // triangles and winding with a compact buffer instead of re-submitting
        // every paint, masonry and roof material separately in each cascade.
        sealed class ShadowGeometry
        {
            readonly List<Vector3> points=new();
            readonly List<Vector2> uv=new();
            readonly Dictionary<string,List<int>> faces=new();
            public static ShadowGeometry Pack(Packet part,Dictionary<string,(string name,bool cutout)> keys)
            {
                if(part.materials.Length<5)return null;
                var data=new ShadowGeometry();
                var sizes=new Dictionary<string,int>();
                for(int m=0;m<part.materials.Length;m++)
                {
                    if(!keys.TryGetValue(part.materials[m],out var key))return null;
                    sizes.TryGetValue(key.name,out int n);
                    sizes[key.name]=n+part.ends[m+1]-part.ends[m];
                }
                if(sizes.Count+3>part.materials.Length)return null;
                foreach(var (name,size) in sizes)data.faces.Add(name,new List<int>(size));
                // Reuse positions across face and material boundaries.
                // UVs still participate in the key on alpha-tested leaves.
                int capacity=part.vertices.Count;
                data.points.Capacity=capacity;
                data.uv.Capacity=capacity;
                var map=new Dictionary<(Vector3,Vector2),int>(capacity);
                for(int m=0;m<part.materials.Length;m++)
                {
                    var key=keys[part.materials[m]];
                    var indices=data.faces[key.name];
                    for(int i=part.ends[m];i<part.ends[m+1];i++)
                    {
                        int k=part.indices[i];
                        var pos=part.vertices[k];
                        var tex=key.cutout?part.uv[k]:Vector2.zero;
                        if(!map.TryGetValue((pos,tex),out int id))
                        {
                            id=data.points.Count;
                            data.points.Add(pos);
                            data.uv.Add(tex);
                            map.Add((pos,tex),id);
                        }
                        indices.Add(id);
                    }
                }
                return data;
            }

            public void Install(PiermontDistrict owner,GameObject parent,Packet part,Bounds bounds,bool resident)
            {
                var obj=new GameObject("Piermont shadows");
                obj.transform.SetParent(parent.transform,false);
                var mesh=new Mesh{name=parent.name+" depth",indexFormat=points.Count>65534?IndexFormat.UInt32:IndexFormat.UInt16};
                if(resident)owner.owned.Add(mesh);
                mesh.SetVertices(points);
                mesh.SetUVs(0,uv);
                mesh.subMeshCount=faces.Count;
                var materials=new Material[faces.Count];
                int group=0,count=0;
                foreach(var (key,indices) in faces)
                {
                    materials[group]=owner.palette[key];
                    mesh.SetTriangles(indices,group++,false);
                    count+=indices.Count;
                }
                if(count!=part.ends[^1])throw new InvalidDataException("Piermont shadow coverage");
                mesh.bounds=bounds;
                mesh.UploadMeshData(true);
                obj.AddComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=obj.AddComponent<MeshRenderer>();
                renderer.sharedMaterials=materials;
                renderer.shadowCastingMode=ShadowCastingMode.ShadowsOnly;
                renderer.lightProbeUsage=LightProbeUsage.Off;
                renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
                renderer.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
                if(Probe.Active)
                {
                    owner.shadowSource+=part.materials.Length;
                    owner.shadowGroups+=group;
                    owner.shadowCorners+=count;
                    owner.shadowVertices+=points.Count;
                }
            }
        }

        GameObject CreateMesh(Cell cell,int band,Packet packet=null)
        {
            packet??=Packet.Read(source,cell.packet[band],band,cell.centre,furniture.Cuts(cell.packet[band]),casterKeys);
            if(packet.openings!=null)homes.Register(packet.openings);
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
                int used=packet.vertices.Count;
                if(Probe.Active)
                {
                    sourceSections+=packet.originalSections;
                    renderSections+=count;
                    triangleCorners+=ends[^1];
                    uploadedVertices+=used;
                }
                mesh.SetUVs(0,packet.uv,0,used);
                mesh.SetNormals(packet.normals,0,used);
                mesh.SetTangents(packet.tangents,0,used);
                var mats=new Material[count];
                for(int i=0;i<count;i++)mats[i]=palette[packet.materials[i]];
                go.AddComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=go.AddComponent<MeshRenderer>();
                renderer.sharedMaterials=mats;
                if(band==0 || band==Far || packet.shadows!=null)renderer.shadowCastingMode=ShadowCastingMode.Off;
                packet.shadows?.Install(this,go,packet,mesh.bounds,band<=Far);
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
            if(packet.strip!=null)
            {
                var bounds=mesh.bounds;
                var anchor=new GameObject("Probe centre").transform;
                anchor.SetParent(go.transform,false);
                go.GetComponent<MeshRenderer>().probeAnchor=anchor;
                var part=packet.strip;
                while(part!=null)
                {
                    var next=part.strip;
                    part.strip=null;
                    var other=CreateMesh(cell,band,part);
                    other.name=label+" strip";
                    other.transform.SetParent(go.transform,false);
                    other.GetComponent<MeshRenderer>().probeAnchor=anchor;
                    bounds.Encapsulate(other.GetComponent<MeshFilter>().sharedMesh.bounds);
                    part=next;
                }
                anchor.localPosition=bounds.center;
            }
            return go;
        }

        static void ReleaseDetail(GameObject go)
        {
            foreach(var filter in go.GetComponentsInChildren<MeshFilter>(true))Destroy(filter.sharedMesh);
            Destroy(go);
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
                        ReleaseDetail(previous);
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
                var centre=best.centre;
                var cuts=furniture.Cuts(offset);
                best.loading=Task.Run(()=>Packet.Read(bytes,offset,desired,centre,cuts,casterKeys));
                loading++;
            }
        }

        void OnDestroy()
        {
            if(current==this){current=null;ActiveCells=0;}
            foreach(var (f,m) in legacy)if(f)f.sharedMesh=m;
            foreach(var (hit,m) in queries)if(hit)hit.sharedMesh=m;
            foreach(var m in palette.Values)if(m && m.name.StartsWith("Piermont "))Destroy(m);
            if(paintColors)Destroy(paintColors);
            if(paintFinish)Destroy(paintFinish);
            homes.Dispose();
            foreach(var mesh in owned)if(mesh)Destroy(mesh);
            foreach(var c in cells)if(c.detail)ReleaseDetail(c.detail);
        }
    }

    internal sealed class PiermontGround : MonoBehaviour {}
}
