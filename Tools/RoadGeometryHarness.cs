// An offline boundary model for RoadNetwork and CityBuildings. This records the
// arguments passed to Unity objects; it is not Unity, PhysX or the HDRP renderer.
// RoadNetwork.cs and CityBuildings.cs are compiled directly, never translated.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace UnityEngine
{
    class Object
    {
        public string name;
        public bool destroyed;
        public static implicit operator bool(Object x) => x != null && !x.destroyed;
        public static void Destroy(Object x) { if (x != null) x.destroyed = true; }
        public static GameObject Instantiate(GameObject x, Transform p, bool _) {
            var o = new GameObject(x.name); o.transform.SetParent(p, false); return o;
        }
    }
    readonly struct Vector2
    {
        public readonly float x,y;
        public Vector2(float x,float y) { this.x=x;this.y=y; }
    }
    readonly struct Vector3
    {
        public readonly float x,y,z;
        public Vector3(float x,float y,float z) { this.x=x;this.y=y;this.z=z; }
        public static Vector3 operator -(Vector3 a,Vector3 b) => new(a.x-b.x,a.y-b.y,a.z-b.z);
        public static Vector3 zero => new(0,0,0);
        public static Vector3 operator +(Vector3 a,Vector3 b) => new(a.x+b.x,a.y+b.y,a.z+b.z);
    }
    struct Quaternion { public static Quaternion identity => default; public static Quaternion Euler(float x,float y,float z)=>default; }
    readonly struct Rect
    {
        public readonly float xMin,yMin,xMax,yMax;
        Rect(float a,float b,float c,float d){xMin=a;yMin=b;xMax=c;yMax=d;}
        public static Rect MinMaxRect(float a,float b,float c,float d)=>new(a,b,c,d);
    }
    struct Color { public Color(float r,float g,float b){} public static Color white=>default; }
    static class Mathf
    {
        public static float Min(float a,float b)=>Math.Min(a,b);
        public static float Max(float a,float b)=>Math.Max(a,b);
        public static int RoundToInt(float x)=>(int)Math.Round(x);
        public static float Lerp(float a,float b,float t)=>a+(b-a)*t;
        public static float Abs(float x)=>Math.Abs(x);
    }
    class Transform
    {
        public Transform parent;
        public Vector3 localPosition,localScale;
        public Vector3 position => parent==null ? localPosition : parent.position+localPosition;
        public void SetParent(Transform p,bool _) => parent=p;
        public void SetPositionAndRotation(Vector3 p,Quaternion _) => localPosition=p;
        public void SetLocalPositionAndRotation(Vector3 p,Quaternion _) => localPosition=p;
    }
    class Component : Object { }
    class GameObject : Object
    {
        public static readonly List<GameObject> All=new();
        public readonly Transform transform=new();
        readonly Dictionary<Type,Component> components=new();
        public GameObject(string n){name=n;All.Add(this);}
        public T AddComponent<T>() where T:Component,new(){ var c=new T();components[typeof(T)]=c;return c; }
        public T GetComponent<T>() where T:Component => components.Values.OfType<T>().FirstOrDefault();
        public static GameObject Find(string n) => All.FirstOrDefault(x=>x.name==n&&!x.destroyed);
        public static GameObject CreatePrimitive(PrimitiveType _) {
            var x=new GameObject("Cube");x.AddComponent<MeshRenderer>();x.AddComponent<BoxCollider>();return x;
        }
    }
    enum PrimitiveType { Cube }
    class Mesh : Object
    {
        public Rendering.IndexFormat indexFormat;
        public List<Vector3> vertices;
        public List<int> triangles;
        public List<Vector2> uv;
        public bool normals,tangents;
        public void SetVertices(List<Vector3> x)=>vertices=new(x);
        public void SetTriangles(List<int> x,int _,bool __)=>triangles=new(x);
        public void SetUVs(int channel,List<Vector2> x){ if(channel==0)uv=new(x); }
        public void RecalculateNormals()=>normals=true;
        public void RecalculateTangents()=>tangents=normals&&uv!=null&&uv.Count==vertices.Count;
        public void RecalculateBounds(){}
    }
    namespace Rendering { enum IndexFormat { UInt16,UInt32 } }
    class MeshFilter:Component { public Mesh sharedMesh; }
    class Collider:Component { }
    class MeshCollider:Collider { public Mesh sharedMesh; }
    class BoxCollider:Collider { public Vector3 center,size; }
    class Renderer:Component { public Material sharedMaterial; }
    class MeshRenderer:Renderer { }
    class Material:Object
    {
        public Material(Material _){}
        public Material(Shader _){}
        public bool HasProperty(string _) => true;
        public void SetColor(string _,Color __){}
    }
    class Shader:Object { public static Shader Find(string name)=>new Shader{name=name}; }
    class TextMesh:Component { public string text; public TextAnchor anchor; public TextAlignment alignment; public float characterSize; public int fontSize; public Color color; }
    enum TextAnchor{MiddleCenter}
    enum TextAlignment{Center}
    static class Resources { public static T Load<T>(string n) where T:GameObject => GameObject.Find(n) as T; }
    static class Debug { public static void LogError(string message)=>throw new Exception(message); }
}
namespace ABQ
{
    // Prefab interiors are outside the road model, as are their stair colliders.
    static class JesseTreadSupport
    {
        public static void Install(Transform site)
        {
            if(site==null)throw new ArgumentNullException(nameof(site));
        }
    }
    // The test compiles the production Sample method against the exported
    // height and surface grids. No scene objects or detail meshes are needed.
    partial class PiermontDistrict : UnityEngine.Object
    {
        static readonly PiermontDistrict current=new();
        static int Extent, Size;
        readonly float[] grade;
        readonly byte[] surfaces;
        PiermontDistrict()
        {
            using var r=new System.IO.BinaryReader(System.IO.File.OpenRead("Piermont.bytes"));
            if(r.ReadUInt32()!=0x31514241)throw new System.IO.InvalidDataException();
            Extent=r.ReadInt32();
            Size=Extent*4+1;
            r.ReadInt32(); // cell count
            grade=new float[Size*Size];
            Buffer.BlockCopy(r.ReadBytes(grade.Length*4),0,grade,0,grade.Length*4);
            surfaces=r.ReadBytes(grade.Length);
            if(surfaces.Length!=grade.Length)throw new System.IO.EndOfStreamException();
        }
    }
    static class RoadRegression
    {
        static void Require(bool good,string message){if(!good)throw new Exception(message);}
        static void Near(float actual,float expected,float epsilon,string label)
            =>Require(Math.Abs(actual-expected)<=epsilon,label+": "+actual+" != "+expected);
        static void Test(string name, Action test, ref int failures)
        {
            try{test();Console.WriteLine("PASS "+name);}
            catch(Exception e){Console.WriteLine("FAIL "+name+": "+e.Message);failures++;}
        }
        static void Main()
        {
            int failures=0;
            var materials=new List<Material>();
            foreach(string name in new[]{"WhiteHouse","Street__FtTar","Street__FtCement","Street__FtPave"})
            {
                var obj=new GameObject(name);var material=new Material(Shader.Find("HDRP/Lit"));material.name=name;
                obj.AddComponent<MeshRenderer>().sharedMaterial=material;materials.Add(material);
            }
            foreach(string p in new[]{"A1ACarWash","SaulOffice","JesseHouse","SolMesa","WalterExterior"})new GameObject("Landmarks/"+p);
            var roads=new RoadNetwork();
            var buildings=new CityBuildings();
            var surfaces=GameObject.All.Where(x=>x.name.StartsWith("Road ")&&x.GetComponent<MeshFilter>()!=null).ToArray();
            Test("road UV0 extends authored FtTar phase across every vertex and tile; requests tangents",()=>{
                Require(surfaces.Length>0,"no meshes");
                foreach(var obj in surfaces)
                {
                    var mesh=obj.GetComponent<MeshFilter>().sharedMesh;
                    Require(mesh.uv!=null&&mesh.uv.Count==mesh.vertices.Count,"UV0 absent on "+obj.name);
                    Require(mesh.tangents,"tangent generation not requested on "+obj.name);
                    for(int i=0;i<mesh.vertices.Count;i++)
                    {
                        var v=mesh.vertices[i];var uv=mesh.uv[i];
                        // Compare independently with double-precision phase; at far world
                        // coordinates the float UV precision is limited to about 0.001 UV.
                        Near(uv.x,(float)((double)v.x/0.89-3.12172656),.003f,"U");
                        Near(uv.y,(float)((double)v.z/0.89+26.29775416),.003f,"V");
                    }
                    Require(mesh.triangles.Count%3==0&&mesh.triangles.All(i=>i>=0&&i<mesh.vertices.Count),"index validity");
                    for(int i=0;i<mesh.triangles.Count;i+=3)
                    {
                        var a=mesh.vertices[mesh.triangles[i]];var b=mesh.vertices[mesh.triangles[i+1]];var c=mesh.vertices[mesh.triangles[i+2]];
                        Require((b.z-a.z)*(c.x-a.x)-(b.x-a.x)*(c.z-a.z)>0,"non-upward road triangle");
                    }
                }
            },ref failures);
            Test("Los Pollos clear frontage; parking contiguous and above ground",()=>{
                var lot=GameObject.Find("Los Pollos Hermanos parking");
                var building=GameObject.Find("Los Pollos restaurant");
                Require(lot!=null&&building!=null,"missing landmarks");
                // Frontage corridor spans -11154..-11146 and shoulder to -11144.9.
                float lotFront=lot.transform.position.z-lot.transform.localScale.z/2;
                float buildingFront=building.transform.position.z-building.transform.localScale.z/2;
                Near(lotFront,-11144.9f,.002f,"lot abuts but does not occupy pavement");
                Require(buildingFront>=-11144.9f+10,"building still in frontage");
                float top=lot.transform.position.y+lot.transform.localScale.y/2;
                Require(top>-.05f&&top<=-.04f,"parking hidden or raised above drive surface: "+top);
                Near(lot.transform.position.x,-12260f,.001f,"x");
            },ref failures);
            Test("Los Pollos frontage retains both lanes and shoulders across the lot",()=>{
                var lot=GameObject.Find("Los Pollos Hermanos parking");
                float west=lot.transform.position.x-lot.transform.localScale.x/2,
                      east=lot.transform.position.x+lot.transform.localScale.x/2;
                var building=GameObject.Find("Los Pollos restaurant");
                var asphalt=surfaces.Where(o=>o.name.StartsWith("Road asphalt")).Select(o=>o.GetComponent<MeshFilter>().sharedMesh).ToArray();
                var shoulders=surfaces.Where(o=>o.name.StartsWith("Road shoulders")).Select(o=>o.GetComponent<MeshFilter>().sharedMesh).ToArray();
                bool RenderedAt(Mesh[] set,float x,float z) {
                    // AddQuad adds four corners before its two indices, so
                    // these rectangles describe the exact deposited surface.
                    foreach(var mesh in set)for(int i=0;i<mesh.vertices.Count;i+=4)
                    {
                        var a=mesh.vertices[i];var c=mesh.vertices[i+2];
                        if(x>=Math.Min(a.x,c.x)&&x<=Math.Max(a.x,c.x)&&z>=Math.Min(a.z,c.z)&&z<=Math.Max(a.z,c.z))return true;
                    }
                    return false;
                }
                bool PhysAt(float x,float z)=>GameObject.All.Any(o=>{
                    var box=o.GetComponent<BoxCollider>();
                    return o.name=="Road collision"&&box!=null&&
                        Math.Abs(x-box.center.x)<=box.size.x/2&&Math.Abs(z-box.center.z)<=box.size.z/2;
                });
                for(float x=west;x<=east;x+=.5f)
                {
                    foreach(float z in new[]{-11154f,-11153f,-11152f,-11150f,-11148f,-11147f,-11146f})
                    {
                        Require(RenderedAt(asphalt,x,z)&&PhysAt(x,z),"gap in existing carriageway at "+x+","+z);
                        Require(RoadNetwork.TryHeight(new Vector3(x,0,z),out _),"height gap in carriageway at "+x+","+z);
                        Require(z<lot.transform.position.z-lot.transform.localScale.z/2 &&
                                z<building.transform.position.z-building.transform.localScale.z/2,"lot/building encroaches");
                    }
                    Require(RenderedAt(shoulders,x,-11155.09f)&&RenderedAt(shoulders,x,-11144.91f),"missing shoulder at "+x);
                    Require(!RoadNetwork.TryHeight(new Vector3(x,0,-11155.09f),out _)&&
                            !RoadNetwork.TryHeight(new Vector3(x,0,-11144.91f),out _),"shoulder changed road height");
                }
            },ref failures);
            Test("road topology and physical support unaffected at representative points",()=>{
                foreach(var p in new[]{new Vector3(330,0,0),new Vector3(-12260,0,-11150),new Vector3(-10200,0,-3855),new Vector3(75,0,-1770)})
                {
                    Require(RoadNetwork.TryHeight(p,out float h),"missing road height at "+p.x+","+p.z); Near(h,-.045f,.0001f,"road height");
                }
                Require(!RoadNetwork.TryHeight(new Vector3(0,0,-1000),out _),"false desert road");
                Require(!RoadNetwork.TryHeight(new Vector3(0,0,-22.7f),out _),"authored street ownership");
                Require(GameObject.All.Count(x=>x.name=="Road collision"&&x.GetComponent<BoxCollider>()!=null)>0,"no physical boxes");
                Require(surfaces.Any(x=>x.GetComponent<MeshCollider>()!=null),"no physical road mesh");
            },ref failures);
            Test("paved surface classification matches visual shoulders and not distant desert",()=>{
                var method=typeof(RoadNetwork).GetMethod("IsPaved",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static);
                Require(method!=null,"missing IsPaved surface query");
                bool P(float x,float z)=>(bool)method.Invoke(null,new object[]{new Vector3(x,0,z)});
                Require(P(330,0)&&P(322.2f,0),"road or shoulder classified as dust");
                Require(!P(321f,0)&&!P(0,-1000)&&!P(0,-22.7f),"false paved outside generated road");
                Require(!RoadNetwork.TryHeight(new Vector3(322.2f,0,0),out _),"shoulder changed road physics height");
                var parking=typeof(CityBuildings).GetMethod("LosPollosParking",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static);
                Require(parking!=null,"missing Los Pollos parking classification");
                bool Lot(float x,float z)=>(bool)parking.Invoke(null,new object[]{new Vector3(x,0,z)});
                Require(Lot(-12260,-11128)&&Lot(-12260,-11144f),"parking classified as dust");
                Require(!Lot(-12260,-11150)&&!Lot(-12290,-11128),"false landmark footprint");
                var landmark=typeof(CityBuildings).GetMethod("IsPavedLandmark",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static);
                Require(landmark!=null,"missing shared landmark surface query");
                bool L(float x,float z)=>(bool)landmark.Invoke(null,new object[]{new Vector3(x,0,z)});
                Require(L(118.1f,-1772.9f)&&L(155f,-1772.9f)&&L(420,325.2f)&&L(-12260,-11128),"false landmark dust");
                Require(!L(156.2f,-1772.9f)&&!L(420,356f)&&!L(420,325f),"landmark geometry bounds exceeded");
            },ref failures);
            Test("Street dust classifier uses generated roads and actual landmark surfaces",()=>{
                Require(!Street.IsDustSurface(new Vector3(267,0,338),true),"dust at Sol Mesa pump");
                Require(!Street.IsDustSurface(new Vector3(Street.LaunchStart+2,0,Street.LaunchZ-2),true),"dust on launch ramp");
                foreach(var p in new[]{new Vector3(330,0,0),new Vector3(322.2f,0,0),
                    new Vector3(0,0,-22.7f),new Vector3(118.1f,0,-1772.9f),new Vector3(420,0,344),
                    new Vector3(-10620,0,-3875.1f),new Vector3(-12260,0,-11128),
                    new Vector3(-18,0,-14f),new Vector3(7,0,12.475f),new Vector3(12501,0,0)})
                    Require(!Street.IsDustSurface(p),"false dust at "+p.x+","+p.z);
                foreach(var p in new[]{new Vector3(0,0,-1000),new Vector3(320,0,0),
                    new Vector3(-12290,0,-11128),new Vector3(420,0,356f),new Vector3(0,0,26)})
                    Require(Street.IsDustSurface(p),"missing desert/gravel dust at "+p.x+","+p.z);
            },ref failures);
            Test("map export preserves immutable authored line table, including overlapping local roads",()=>{
                var method=typeof(RoadNetwork).GetMethod("Segments",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static);
                Require(method!=null,"missing shared road geometry API");
                var lines=((IEnumerable<(bool vertical,float coordinate,float start,float end,float width,bool major)>)method.Invoke(null,null)).ToArray();
                Require(lines.Count(x=>!x.vertical)==6 && lines.Count(x=>x.vertical)==7,"road network changed");
                Require(lines.Any(x=>x.vertical&&x.coordinate==75&&x.start==-2080&&x.end==-1650&&x.width==8&&x.major),"A1A access changed");
                Require(lines.Any(x=>!x.vertical&&x.coordinate==-11150&&x.start==-12450&&x.end==-11900&&x.width==8&&!x.major),"Los Pollos frontage changed");
            },ref failures);
            Test("disposing road releases every generated native mesh, never shared scene materials",()=>{
                var owned=surfaces.Select(x=>x.GetComponent<MeshFilter>().sharedMesh).ToArray();
                var borrowed=materials.ToArray();
                roads.Dispose();buildings.Dispose();
                Require(owned.All(x=>x.destroyed),"a generated mesh survived Dispose");
                Require(borrowed.All(x=>!x.destroyed),"borrowed material destroyed");
                roads.Dispose();buildings.Dispose(); // idempotent on a second cleanup
            },ref failures);
            Environment.ExitCode=failures==0?0:1;
        }
    }
}
