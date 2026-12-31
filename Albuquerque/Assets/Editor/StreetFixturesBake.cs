using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;
using Fixture=ABQ.StreetFixtures.Fixture;

namespace ABQ
{
    // One-time partition of the imported Blender batches. No procedural
    // replacements, mesh readbacks or triangle classification in the player.
    public static class StreetFixturesBake
    {
        const string Path="Assets/Game/Resources/ABQ/StreetFixtures.asset";
        static Bounds Box(float x,float y,float z,float w,float h,float d)=>new(new(x,y,z),new(w,h,d));

        sealed class Part
        {
            public Fixture fixture;
            public Bounds selection;
            public readonly List<Vector3> position=new(),normal=new();
            public readonly List<Vector4> tangents=new();
            public readonly List<Vector2> uv=new();
            public readonly List<Color32> colors=new();
            public readonly Dictionary<Material,List<int>> faces=new();
            public Fixture Complete()
            {
                if(position.Count<6)throw new InvalidOperationException("Missing Blender detail "+fixture.id);
                var mesh=fixture.model=new Mesh{name=fixture.id};
                if(position.Count>65535)mesh.indexFormat=IndexFormat.UInt32;
                mesh.SetVertices(position);mesh.SetNormals(normal);mesh.SetUVs(0,uv);
                mesh.SetColors(colors);mesh.SetTangents(tangents);
                mesh.subMeshCount=faces.Count;
                fixture.materials=faces.Keys.ToArray();
                for(int i=0;i<fixture.materials.Length;i++)mesh.SetTriangles(faces[fixture.materials[i]],i,false);
                mesh.RecalculateBounds();
                var b=mesh.bounds;
                Debug.Log($"FIXTURE {fixture.id}: {mesh.vertexCount} vertices, local {b.min:F3} to {b.max:F3}");
                if(b.size.y<fixture.shapes[0].size.y*.73f || b.min.y>.16f)
                    throw new InvalidOperationException("Incomplete selection "+fixture.id);
                return fixture;
            }
        }

        sealed class Site
        {
            readonly List<Part> parts=new();
            readonly List<StreetFixtures.Change> changes=new();
            internal void Add(string id,string kind,Vector3 p,Bounds region,float mass,float speed,float transfer,float spin,params Bounds[] boxes)
            {
                region.center+=p;
                parts.Add(new Part{selection=region,fixture=new Fixture{id=id,kind=kind,origin=p,
                    mass=mass,threshold=speed,transfer=transfer,spin=spin,shapes=boxes}});
            }
            internal StreetFixtures.Address Extract(string address,string path,Func<string,bool> allow)
            {
                var root=Resources.Load<GameObject>(path).transform;
                foreach(var filter in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    if(!allow(filter.name))continue;
                    var m=filter.sharedMesh;
                    var toSite=root.worldToLocalMatrix*filter.transform.localToWorldMatrix;
                    var b=m.bounds;
                    var bounds=new Bounds(toSite.MultiplyPoint3x4(b.center),Vector3.zero);
                    for(int i=0;i<8;i++)bounds.Encapsulate(toSite.MultiplyPoint3x4(b.center+
                        Vector3.Scale(b.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1))));
                    var nearby=parts.Where(p=>p.selection.Intersects(bounds)).ToArray();
                    if(nearby.Length==0)continue;
                    if(!m.isReadable)throw new InvalidOperationException("Expected accessible baked landmark mesh: "+m.name);
                    var vertices=m.vertices;
                    for(int i=0;i<vertices.Length;i++)vertices[i]=toSite.MultiplyPoint3x4(vertices[i]);
                    var normals=m.normals;var uv=m.uv;var tan=m.tangents;var colors=m.colors32;
                    var materials=filter.GetComponent<Renderer>().sharedMaterials;
                    var basis=toSite.inverse.transpose;
                    var retained=new List<int>[m.subMeshCount];
                    int moved=0,original=0;
                    var remap=new Dictionary<(Part,int),int>();
                    int Vertex(Part part,int key)
                    {
                        if(remap.TryGetValue((part,key),out int value))return value;
                        int index=part.position.Count;
                        remap.Add((part,key),index);
                        part.position.Add(vertices[key]-part.fixture.origin);
                        part.uv.Add(uv.Length>key?uv[key]:Vector2.zero);
                        part.colors.Add(colors.Length>key?colors[key]:new Color32(255,255,255,255));
                        part.normal.Add(basis.MultiplyVector(normals[key]).normalized);
                        var t=tan.Length>key?tan[key]:new Vector4(1,0,0,-1);
                        var dir=toSite.MultiplyVector(t).normalized;
                        part.tangents.Add(new Vector4(dir.x,dir.y,dir.z,t.w));
                        return index;
                    }
                    for(int i=0;i<m.subMeshCount;i++)
                    {
                        var indices=m.GetTriangles(i);original+=indices.Length;
                        var keep=retained[i]=new List<int>(indices.Length);
                        for(int j=0;j<indices.Length;j+=3)
                        {
                            int a=indices[j],b1=indices[j+1],c=indices[j+2];
                            Part match=null;
                            foreach(var part in nearby)
                                if(part.selection.Contains(vertices[a]) && part.selection.Contains(vertices[b1]) &&
                                   part.selection.Contains(vertices[c])){match=part;break;}
                            if(match==null){keep.Add(a);keep.Add(b1);keep.Add(c);continue;}
                            var mat=materials[i];
                            if(!match.faces.TryGetValue(mat,out var tris))match.faces.Add(mat,tris=new List<int>());
                            tris.Add(Vertex(match,a));tris.Add(Vertex(match,b1));tris.Add(Vertex(match,c));
                            moved+=3;
                        }
                    }
                    if(moved==0)continue;
                    Mesh remainder=null;
                    if(moved<original)
                    {
                        remainder=Object.Instantiate(m);
                        remainder.name=m.name+" fixed";
                        for(int i=0;i<retained.Length;i++)remainder.SetTriangles(retained[i],i,false);
                    }
                    changes.Add(new StreetFixtures.Change{renderer=filter.name,source=m,remainder=remainder});
                }
                return new StreetFixtures.Address{name=address,changes=changes.ToArray(),fixtures=parts.Select(p=>p.Complete()).ToArray()};
            }
        }

        static StreetFixtures.Address Wash()
        {
            var s=new Site();
            s.Add("PeriodBin_Red","service bin",new(-29.1f,-.04f,13.3f),Box(0,.47f,0,.68f,.985f,.56f),
                17,.68f,.56f,5.6f,Box(0,.465f,0,.645f,.93f,.525f));
            s.Add("PeriodBin_Blue","service bin",new(-22.7f,-.04f,14.4f),Box(0,.47f,0,.57f,.985f,.47f),
                15,.64f,.58f,5.6f,Box(0,.465f,0,.545f,.93f,.444f));
            s.Add("OneWaySign","one way",new(-36.05f,-.04f,-17.95f),Box(0,1.39f,0,1,2.81f,.35f),14,2.35f,.48f,6,
                Box(0,1.33f,0,.071f,2.66f,.071f),Box(0,2.59f,-.04f,.93f,.284f,.046f));
            var lamps=new (float,float)[]{(-35.2f,12.7f),(-10.2f,-13.06f),(20.2f,-15.9f),(32.1f,15.4f)};
            for(int i=0;i<lamps.Length;i++)
            {
                var (x,z)=lamps[i];
                s.Add("LotLamp"+i.ToString("00"),"lot lamp",new(x,-.04f,z),Box(0,3.10f,0,1.51f,6.23f,.54f),195,9.1f,.122f,1.4f,
                    Box(0,.241f,0,.49f,.482f,.49f),Box(0,3.29f,0,.143f,5.63f,.143f),Box(0,6.04f,0,1.44f,.13f,.285f));
            }
            var carts=new (float,float)[]{(-16.925f,-7.13f),(-4.675f,-7.13f),(15.7417f,-7.13f),(21.3f,9),
                (-10.2f,9),(26,-8.5f),(-6.3f,-4.96f),(2.6f,-4.96f),(14.6f,-4.96f),(22.5f,-4.78f)};
            for(int i=0;i<carts.Length;i++)
            {
                var (x,z)=carts[i];bool across=i>=3 && i<6;
                s.Add("Cart_"+(i<6?i.ToString():"Interior"+(i-6)),"trolley",new(x,i<6?-.04f:.061f,z),
                    Box(0,.63f,0,across?.63f:1.04f,1.29f,across?1.04f:.63f),28,.96f,.53f,5.3f,
                    Box(0,.524f,0,across?.58f:.954f,1.05f,across?.954f:.58f));
            }
            var drums=new (float,float)[]{(-13.95f,7.52f),(8.2f,7.52f),(22.5f,-7.06f)};
            for(int i=0;i<drums.Length;i++)
                s.Add("UtilityDrum"+i,"drum",new(drums[i].Item1,-.04f,drums[i].Item2),
                    Box(0,.46f,0,.64f,.94f,.64f),39,1.4f,.42f,5.1f,Box(0,.46f,0,.599f,.92f,.599f));
            s.Add("FlagBase","flagpole",new(-34.95f,-.04f,-7.1f),Box(.59f,4,0,1.87f,8.03f,.67f),101,6.7f,.17f,1.4f,
                Box(0,.13f,0,.6f,.26f,.6f),Box(0,4.027f,0,.108f,7.54f,.108f));
            return s.Extract("A1A Car Wash site","Landmarks/A1ACarWash",
                n=>n.StartsWith("Environment_Trim_A1P_") || n.StartsWith("Interior_") && n.Contains("_A1P_"));
        }
        static StreetFixtures.Address Pollos()
        {
            var s=new Site();
            s.Add("EXT_lightBase","lot lamp",new(15.12f,-.04f,-14.24f),Box(-.09f,2.52f,0,.82f,5.07f,.61f),125,7.66f,.15f,1.46f,
                Box(0,.31f,0,.54f,.62f,.54f),Box(0,2.78f,0,.119f,4.38f,.119f),Box(-.21f,4.92f,0,.53f,.18f,.225f));
            foreach(int k in new[]{-1,1})
            {
                s.Add("EXT_accessSign"+k,"parking sign",new(1.28f*k,-.041f,-7.42f),Box(0,1.014f,0,.29f,2.055f,.065f),8,1.85f,.47f,6.2f,
                    Box(0,1,0,.052f,2,.052f),Box(0,1.78f,0,.27f,.35f,.03f));
                s.Add(k<0?"EXT_NewsBlue":"EXT_NewsCream","newspaper stand",new(k<0?-6.12f:6.43f,.114f,k<0?-5.30f:-5.31f),
                    Box(0,.47f,-.02f,.535f,.956f,.478f),27,1.29f,.44f,4.9f,Box(0,.456f,-.01f,.51f,.912f,.43f));
            }
            s.Add("EXT_bin","concrete bin",new(.01f,.122f,-5.32f),Box(0,.52f,0,.53f,1.066f,.52f),91,3.8f,.28f,2.42f,
                Box(0,.505f,0,.51f,1.01f,.46f));
            return s.Extract("Los Pollos Hermanos site","Landmarks/LosPollos",n=>n.StartsWith("Exterior_"));
        }
        static StreetFixtures.Address Saul()
        {
            var s=new Site();
            s.Add("ServiceBlueReceptacle","refuse cart",new(7.13f,-.039f,10.15f),Box(0,.55f,0,1.4f,1.16f,.94f),56,1.6f,.32f,3.7f,
                Box(0,.56f,0,1.32f,1.12f,.85f));
            s.Add("ServiceAlleyRefuse","refuse cart",new(17.36f,-.039f,13.76f),Box(0,.62f,0,1.01f,1.27f,.87f),37,1.04f,.43f,4.18f,
                Box(0,.61f,0,.971f,1.22f,.855f));
            s.Add("ServiceTimberFence","wood fence",new(20.545f,-.039f,15.235f),Box(0,.54f,0,.27f,1.115f,6.61f),75,4.5f,.19f,1.86f,
                Box(0,.524f,0,.18f,1.048f,6.5f));
            return s.Extract("Saul Goodman office site","Landmarks/SaulOffice",n=>n.StartsWith("Environment_"));
        }
        static StreetFixtures.Address Sports()
        {
            var s=new Site();
            int index=0;
            foreach(int k in new[]{-1,1})
            {
                foreach(float x in new[]{2.43f,4.11f,7.131f,9.801f,16.76f,22.823f})
                    s.Add("Bollard"+index++,"steel bollard",new(x*k,.12f,-3.882f),Box(0,.49f,0,.25f,1.015f,.25f),51,7.42f,.27f,4,
                        Box(0,.477f,0,.192f,.954f,.192f));
                foreach(var (x,z) in new[]{(32.812f,-13.6f),(23f,-28.9f)})
                    s.Add("Forecourt"+index++,"lot lamp",new(k*x,.038f,z),Box(0,3.87f,0,2.76f,7.76f,.8f),269,10.45f,.114f,1.26f,
                        Box(0,.477f,0,.681f,.954f,.681f),Box(0,4.146f,0,.218f,6.43f,.218f),Box(0,7.606f,0,2.695f,.232f,.49f));
            }
            return s.Extract("Sports","BloodCargo/Sports",n=>n=="Lot");
        }
        [MenuItem("ABQ/City/Rebuild breakable fixtures")]
        public static void All()
        {
            Run();
            SalvageFixtureBake.Run();
            StreetHomeBake.Run();
        }
        public static void Run()
        {
            var places=new[]{Wash(),Pollos(),Saul(),Sports()};
            var data=AssetDatabase.LoadAssetAtPath<StreetFixtures>(Path);
            if(!data)
            {
                data=ScriptableObject.CreateInstance<StreetFixtures>();
                AssetDatabase.CreateAsset(data,Path);
            }
            else foreach(var o in AssetDatabase.LoadAllAssetsAtPath(Path))
                if(o is Mesh)Object.DestroyImmediate(o,true);
            data.places=places;
            foreach(var site in places)
            {
                foreach(var change in site.changes)if(change.remainder)AssetDatabase.AddObjectToAsset(change.remainder,data);
                foreach(var part in site.fixtures)AssetDatabase.AddObjectToAsset(part.model,data);
            }
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
            Debug.Log("FIXTURES BAKED "+places.Sum(site=>site.fixtures.Length));
        }
    }
}
