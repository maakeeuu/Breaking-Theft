// Topographic atlas. Run ABQ.StreetAtlasBake.Run from the Editor after changing the city.
// The atlas uses the original metre space. No camera, GPU readback or scene edits.
using System;
using System.IO;
using System.IO.Compression;
using UnityEditor;
using UnityEditor.SceneManagement;
using Unity.Collections;
using UnityEngine;
using Object=UnityEngine.Object;

namespace ABQ
{
    public static class StreetAtlasBake
    {
        const string Output="Assets/Interface/Resources/StreetAtlas/";
        enum Surface:byte { None, Sand, Soil, Grass, Stone, Concrete, Yard, Pavement, Road, Stripe, Roof, Canopy, Tree, Wall, Water, Salvage }
        static readonly Color32[] Palette={
            new(20,33,31,0), new(40,52,48,255), new(46,57,51,255), new(41,67,53,255),
            new(61,74,67,255), new(75,88,81,255), new(54,63,59,255), new(59,73,71,255),
            new(142,158,150,255), new(181,187,167,255), new(94,117,112,255), new(107,121,111,255),
            new(38,79,61,255), new(105,119,108,255), new(59,121,125,255), new(95,102,91,255)
        };

        // Each raster samples projected triangles at texel centres. A depth buffer
        // selects the exterior over floors and furnishings, even on stepped sites.
        sealed class Sheet
        {
            readonly int n;
            readonly float ppm,half;
            readonly Surface[] face;
            readonly byte[] shade;
            readonly float[] depth;
            float[] terrain;
            public Sheet(int n,int width)
            {
                this.n=n;ppm=(float)n/width;half=n*.5f;
                face=new Surface[n*n];shade=new byte[n*n];depth=new float[n*n];
                Array.Fill(depth,-1000);
            }
            float Grade(Vector3 a)
            {
                if(terrain==null)return 0;
                int x=Mathf.Clamp(Mathf.RoundToInt((a.x+300)*2),0,1200);
                int y=Mathf.Clamp(Mathf.RoundToInt((a.z+300)*2),0,1200);
                return terrain[y*1201+x];
            }
            public void Piermont()
            {
                using var input=File.OpenRead("Assets/World/Piermont/Resources/Piermont.bytes");
                using var reader=new BinaryReader(input);
                if(reader.ReadUInt32()!=0x31514241 || reader.ReadInt32()!=300)throw new InvalidDataException("District version");
                int count=reader.ReadInt32();
                terrain=new float[1201*1201];
                Buffer.BlockCopy(reader.ReadBytes(terrain.Length*4),0,terrain,0,terrain.Length*4);
                input.Position+=terrain.Length;
                for(int cell=0;cell<count;cell++)
                {
                    input.Position+=8;
                    for(int band=0;band<6;band++)
                    {
                        int bytes=reader.ReadInt32();
                        if(band!=0 && band!=2 && band!=3){input.Position+=bytes;continue;}
                        using var packet=new MemoryStream(reader.ReadBytes(bytes));
                        using var zip=new GZipStream(packet,CompressionMode.Decompress);
                        using var data=new BinaryReader(zip);
                        int sections=data.ReadInt32();
                        for(int s=0;s<sections;s++)
                        {
                            string material=data.ReadString();
                            int corners=data.ReadInt32();
                            var type=band==0?material switch{
                                "tar"=>Surface.Road,"pave"=>Surface.Pavement,"concrete" or "cream"=>Surface.Concrete,
                                "yardSage" or "yardFringe"=>Surface.Grass,"mulch" or "yardOchre" or "yardRose"=>Surface.Soil,
                                "saltillo" or "fieldstone"=>Surface.Stone,_=>Surface.Sand
                            }:material.StartsWith("bough")?Surface.Tree:Surface.None;
                            Vector3 Vertex()=>new(data.ReadSingle(),data.ReadSingle(),data.ReadSingle());
                            for(int i=0;i<corners;i+=3)
                            {
                                var a=Vertex();var b=Vertex();var c=Vertex();
                                if(band==3 && type!=Surface.Tree)continue;
                                var t=type;
                                if(t==Surface.None)
                                {
                                    var centre=(a+b+c)/3;
                                    float h=centre.y-Grade(centre);
                                    t=h>1.92f?Surface.Roof:h>.42f?Surface.Wall:Surface.Concrete;
                                }
                                Triangle(a,b,c,t);
                            }
                        }
                    }
                }
            }

            public void Model(string path,bool reverse=false)
            {
                var root=Resources.Load<GameObject>(path);
                if(!root)throw new InvalidOperationException(path);
                var rotation=reverse?Matrix4x4.Rotate(Quaternion.Euler(0,180,0)):Matrix4x4.identity;
                foreach(var f in root.GetComponentsInChildren<MeshFilter>(true))
                    Draw(f,rotation*f.transform.localToWorldMatrix,path=="BloodCargo/Salvage");
            }
            public void SiteSet(string name)
            {
                var kit=AssetDatabase.LoadAssetAtPath<StreetSet>("Assets/Game/Resources/StreetLife/"+name+".abqset");
                if(!kit)throw new FileNotFoundException(name);
                foreach(var part in kit.models)
                {
                    if(part.mesh.name.StartsWith("Interior_",StringComparison.Ordinal))continue;
                    using var data=UnityEditor.MeshUtility.AcquireReadOnlyMeshData(part.mesh);
                    var m=data[0];
                    using var vertices=new NativeArray<Vector3>(m.vertexCount,Allocator.TempJob);
                    m.GetVertices(vertices);
                    for(int j=0;j<m.subMeshCount;j++)
                    {
                        using var indices=new NativeArray<int>(m.GetSubMesh(j).indexCount,Allocator.TempJob);
                        m.GetIndices(indices,j);
                        string material=part.materials[j].name;
                        for(int k=0;k<indices.Length;k+=3)
                        {
                            var a=vertices[indices[k]];var b=vertices[indices[k+1]];var c=vertices[indices[k+2]];
                            float h=(a.y+b.y+c.y)/3;
                            Surface t=material switch{
                                "CanyonAsphalt"=>Surface.Pavement,"Roof"=>Surface.Roof,
                                "Agave" or "Reed"=>Surface.Tree,"Dust"=>Surface.Soil,
                                "Chalk" or "Stripe" when h<.08f=>Surface.Stripe,
                                _=>h>=3.9f?Surface.Roof:h>2.8f?Surface.Canopy:h>.47f?Surface.Wall:Surface.Concrete};
                            Triangle(a,b,c,t);
                        }
                    }
                }
            }
            public void Home()
            {
                // The driveway is a cutout in the base terrain, bounded by the
                // same garage opening and sidewalk coordinates as HousePlan.
                void Lot(float x0,float z0,float x1,float z1,Surface t,float y)
                {
                    Vector3 a=new(x0,y,z0),b=new(x1,y,z0),c=new(x1,y,z1),d=new(x0,y,z1);
                    Triangle(a,b,c,t);Triangle(a,c,d,t);
                }
                Lot(-5.85f,-15.65f,21.4f,20.5f,Surface.Sand,-.39f);
                Lot(4.66f,-15.65f,10f,-7.5f,Surface.Concrete,-.38f);
                var scene=EditorSceneManager.OpenPreviewScene("Assets/WhiteResidence.unity");
                try{
                    foreach(var root in scene.GetRootGameObjects())
                    foreach(var f in root.GetComponentsInChildren<MeshFilter>(true))
                    {
                        if(f.name.StartsWith("Street") || !f.sharedMesh)continue;
                        var r=f.GetComponent<MeshRenderer>();
                        if(!r || r.bounds.size.x>40 || r.bounds.size.z>44)continue;
                        Draw(f,f.transform.localToWorldMatrix,false);
                    }
                }finally{EditorSceneManager.ClosePreviewScene(scene);}
                Model("Landmarks/WalterExterior");
            }
            void Draw(MeshFilter f,Matrix4x4 matrix,bool yard)
            {
                var mesh=f.sharedMesh;
                var render=f.GetComponent<MeshRenderer>();
                if(!mesh || !render || render.shadowCastingMode==UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly)return;
                string name=f.name.ToLowerInvariant();
                if(name=="lod1" || name=="lod2" || name.Contains("collision") || name.StartsWith("col_") ||
                   name.Contains("shadow proxy") || name.Contains("light beam"))return;
                var mats=render.sharedMaterials;
                var v=mesh.vertices;
                for(int i=0;i<v.Length;i++)v[i]=matrix.MultiplyPoint3x4(v[i]);
                for(int j=0;j<mesh.subMeshCount;j++)
                {
                    if(mesh.GetTopology(j)!=MeshTopology.Triangles)continue;
                    string tag=name+" "+mesh.name.ToLowerInvariant()+" "+(j<mats.Length && mats[j]?mats[j].name.ToLowerInvariant():"");
                    bool Any(params string[] words)=>Array.Exists(words,tag.Contains);
                    var t=Any("treeleaf","foliage","leaves","bush","shrub","hedge","cottonwood","crown","juniper","frond","conifer","spruce","mesquite","leafcluster","greenleaf","oliveleaf","dryleaf","_ivy","foliar","bark","_leaf")?Surface.Tree:
                        Any("turf","grass","lawn")?Surface.Grass:Any("pool water","poolwater","water surface","pool__water","ywater")?Surface.Water:
                        Any("parking","stripe","marking","thermoplastic","roadpaint","paintline","stall line") && !Any("asphalt","lot asphalt")?Surface.Stripe:
                        Any("asphalt","tarmac","pavement","bitumen","driveway")?Surface.Pavement:
                        Any("stripe","roadpaint","parkingline","marking","thermoplastic")?Surface.Stripe:
                        Any("gravel","dirt","sandstone","soil","xeriscape","mulch","desert")?Surface.Soil:
                        Any("roof","ceiling","shingle","parapet","membrane")?Surface.Roof:
                        Any("canopy","awning")?Surface.Canopy:Surface.None;
                    bool scrap=yard && Any("wreck","scrap","stack","hulk","wreckage","sedan","wagon","row","van_","pickup","overflow","shell");
                    if(yard && Any("runout","sand","loose"))t=Surface.Soil;
                    if(yard && Any("sage","bush","tree"))t=Surface.Tree;
                    if(yard && Any("fence","panel","wall"))t=Surface.Wall;
                    int[] indices=mesh.GetTriangles(j);
                    for(int i=0;i<indices.Length;i+=3)
                    {
                        var a=v[indices[i]];var b=v[indices[i+1]];var c=v[indices[i+2]];
                        var centre=(a+b+c)/3;
                        float h=centre.y-Grade(centre);
                        if(h<-.6f && t!=Surface.Water)continue;
                        var type=t;
                        if(yard && scrap && h>.12f)type=Surface.Salvage;
                        if(type==Surface.None)type=h>2.25f?Surface.Roof:
                            h>.58f?Surface.Wall:h>.055f?Surface.Concrete:Surface.Yard;
                        Triangle(a,b,c,type);
                    }
                }
            }

            void Triangle(Vector3 a,Vector3 b,Vector3 c,Surface type)
            {
                var normal=Vector3.Cross(b-a,c-a);
                if(Mathf.Abs(normal.y)*ppm*ppm<.015f)return;
                normal=normal.normalized*(normal.y<0?-1:1);
                int tone=type==Surface.Roof||type==Surface.Canopy||type==Surface.Salvage?
                    Mathf.RoundToInt(Mathf.Clamp((-normal.x+normal.z)*14,-14,14)):0;
                float px=half-.5f+a.x*ppm,py=half-.5f+a.z*ppm;
                float bx=(b.x-a.x)*ppm,by=(b.z-a.z)*ppm,cx=(c.x-a.x)*ppm,cy=(c.z-a.z)*ppm;
                int left=Mathf.Max(0,Mathf.CeilToInt(px+Mathf.Min(0,Mathf.Min(bx,cx))-.001f));
                int right=Mathf.Min(n-1,Mathf.FloorToInt(px+Mathf.Max(0,Mathf.Max(bx,cx))+.001f));
                int bottom=Mathf.Max(0,Mathf.CeilToInt(py+Mathf.Min(0,Mathf.Min(by,cy))-.001f));
                int top=Mathf.Min(n-1,Mathf.FloorToInt(py+Mathf.Max(0,Mathf.Max(by,cy))+.001f));
                float area=bx*cy-by*cx;
                if(Mathf.Abs(area)<.00001f)return;
                float inv=1/area;
                for(int y=bottom;y<=top;y++)
                for(int x=left;x<=right;x++)
                {
                    float u=((x-px)*cy-(y-py)*cx)*inv;
                    float v=((y-py)*bx-(x-px)*by)*inv;
                    if(u<-.00001f||v<-.00001f||u+v>1.00001f)continue;
                    float h=a.y+(b.y-a.y)*u+(c.y-a.y)*v;
                    int index=x+y*n;
                    if(type==Surface.Water)h=.01f;
                    if(h<depth[index])continue;
                    depth[index]=h;face[index]=type;shade[index]=(byte)(tone+16);
                }
            }

            public void Save(string key)
            {
                var pixels=new Color32[n*n];
                int ink=Mathf.Max(1,Mathf.RoundToInt(ppm*.17f));
                int cast=Mathf.Max(1,Mathf.RoundToInt(ppm*.68f));
                bool Roof(int i)=>face[i]==Surface.Roof||face[i]==Surface.Canopy;
                int painted=0;
                for(int i=0;i<pixels.Length;i++)
                {
                    Surface t=face[i];if(t==Surface.None)continue;
                    painted++;
                    var c=Palette[(int)t];int value=shade[i]-16;
                    int x=i%n,y=i/n;
                    if(x>=cast && y>=cast && x<n-cast && y<n-cast)
                    {
                        bool block=Roof(i);
                        if(block && (!Roof(i-ink)||!Roof(i+ink)||!Roof(i+ink*n)||!Roof(i-ink*n)))c=new Color32(179,193,179,255);
                        else if(!block && Roof(i-cast+cast*n))value-=17;
                        else if(t==Surface.Road && (face[i-ink]!=t||face[i+ink]!=t||face[i-ink*n]!=t||face[i+ink*n]!=t))value+=22;
                        else if(t==Surface.Tree && (face[i-ink]!=t||face[i+ink*n]!=t))value+=9;
                    }
                    c.r=(byte)(c.r+value);c.g=(byte)(c.g+value);c.b=(byte)(c.b+value);
                    pixels[i]=c;
                }
                if(painted<n*n*.006)throw new InvalidDataException("Empty map "+key);
                string path=Output+key+".png";
                var tex=new Texture2D(n,n,TextureFormat.RGBA32,false);
                tex.SetPixels32(pixels);tex.Apply();
                File.WriteAllBytes(path,tex.EncodeToPNG());Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
                var settings=(TextureImporter)AssetImporter.GetAtPath(path);
                settings.maxTextureSize=n;settings.mipmapEnabled=true;settings.streamingMipmaps=false;
                settings.alphaIsTransparency=true;settings.wrapMode=TextureWrapMode.Clamp;
                settings.filterMode=FilterMode.Trilinear;settings.isReadable=false;
                settings.textureCompression=TextureImporterCompression.CompressedHQ;
                settings.SaveAndReimport();
                Debug.Log($"ATLAS BAKE {key} {painted} pixels, {ppm:F2} px/m");
            }
        }
        public static void Canyon()
        {
            Directory.CreateDirectory(Output);
            var sheet=new Sheet(1024,64);
            sheet.SiteSet("Canyon");
            sheet.Save("Canyon");
            HorizonBake.StreetSet(AssetDatabase.LoadAssetAtPath<StreetSet>(
                "Assets/Game/Resources/StreetLife/Canyon.abqset"),"Canyon");
        }
        public static void Run()
        {
            Directory.CreateDirectory(Output);
            void Site(string name,int size,int extent,bool reversed=false)
            {
                var s=new Sheet(size,extent);
                s.Model((name is "Salvage" or "Sports"?"BloodCargo/":"Landmarks/")+name,reversed);
                s.Save(name);
            }
            Site("JesseHouse",1024,64,true);
            Site("SolMesa",1024,64);
            Site("WalterSchool",2048,128);
            Site("SaulOffice",1024,64);
            Site("A1ACarWash",1024,96);
            Site("LosPollos",1024,64);
            Site("Sports",1024,96);
            Canyon();
            Site("Salvage",2048,256);
            var district=new Sheet(4096,600);
            district.Piermont();district.Home();district.Save("Piermont");
        }
    }
}
