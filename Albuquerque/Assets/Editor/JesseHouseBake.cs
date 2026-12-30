using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Object = UnityEngine.Object;

// Jesse-only editor bake: local authored FBX packets become a single Resources prefab.
public static class JesseHouseBake
{
    const string Src = "Assets/Art/JesseHouse/";
    const string Gen = Src + "Baked/";
    const string Pre = "Assets/Resources/Landmarks/JesseHouse.prefab";
    static readonly string[] Names = { "Architecture", "Environment", "Interior" };
    [Serializable] sealed class Catalog { public int version; public Entry[] materials; }
    [Serializable] sealed class Entry
    {
        public string name, baseColor, baseMap, normalMap, maskMap, surface, emissionColor;
        public float metallic, smoothness, normalScale, tileX, tileY, alpha, alphaCutoff, emissionIntensity;
    }
    static void Require(bool ok, string error) { if (!ok) throw new InvalidDataException("Jesse house: " + error); }
    static void Folder(string path)
    {
        path = path.TrimEnd('/');
        if (AssetDatabase.IsValidFolder(path)) return;
        var parent = path.Substring(0,path.LastIndexOf('/')); Folder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
    static Color ColorOf(string hex)
    {
        Require(ColorUtility.TryParseHtmlString(hex, out var col),"invalid sRGB colour " + hex);
        return col;
    }
    static Dictionary<string,Material> Materials()
    {
        var data = JsonUtility.FromJson<Catalog>(File.ReadAllText(Src+"JesseMaterialCatalog.json"));
        Require(data!=null && data.version==1 && data.materials!=null,"missing/incompatible material manifest.");
        var shader=Shader.Find("HDRP/Lit"); Require(shader,"HDRP/Lit missing");
        var lib=new Dictionary<string,Material>(StringComparer.Ordinal);
        foreach (var e in data.materials)
        {
            Require(e.name!=null && e.name.All(c=>char.IsLetterOrDigit(c)||c=='_'),"invalid material name: "+e.name);
            string file=Gen+"Materials/"+e.name+".mat";
            var mat=AssetDatabase.LoadAssetAtPath<Material>(file);
            bool fresh=!mat;
            if(fresh) mat=new Material(shader);
            mat.name=e.name; mat.shader=shader; mat.enableInstancing=true;
            bool glass=e.surface=="glass", cut=e.surface=="cutout";
            var tint=ColorOf(e.baseColor); tint.a=e.alpha;
            mat.SetColor("_BaseColor",tint);
            mat.SetFloat("_Metallic",e.metallic); mat.SetFloat("_Smoothness",e.smoothness);
            mat.SetFloat("_NormalScale",e.normalScale); mat.SetFloat("_SurfaceType",glass?1:0);
            mat.SetFloat("_BlendMode",0); mat.SetFloat("_DoubleSidedEnable",glass || cut ? 1:0);
            mat.SetFloat("_AlphaCutoffEnable",cut?1:0); mat.SetFloat("_AlphaCutoff",e.alphaCutoff);
            if(e.name=="JHL_LeafCluster")
            {
                // Match the source atlas coverage in colour/depth/shadow
                // passes, so the transparent card background casts no shade.
                mat.SetFloat("_AlphaCutoffShadow",e.alphaCutoff);
                mat.SetFloat("_AlphaCutoffPrepass",e.alphaCutoff);
                mat.SetFloat("_AlphaCutoffPostpass",e.alphaCutoff);
            }
            mat.SetFloat("_TransparentFogEnable",1); mat.SetFloat("_RefractionModel",0);
            mat.SetFloat("_ZWrite",glass?0:1); mat.SetFloat("_TransparentZWrite",0);
            mat.renderQueue=glass?(int)RenderQueue.Transparent:cut?(int)RenderQueue.AlphaTest:(int)RenderQueue.Geometry;
            foreach(var pair in new[]{("_BaseColorMap",e.baseMap),("_NormalMap",e.normalMap),("_MaskMap",e.maskMap)})
            {
                var tex=string.IsNullOrEmpty(pair.Item2)?null:AssetDatabase.LoadAssetAtPath<Texture2D>(Src+pair.Item2);
                Require(string.IsNullOrEmpty(pair.Item2)||tex, $"missing {e.name} texture {pair.Item2}");
                mat.SetTexture(pair.Item1,tex);
            }
            mat.SetTextureScale("_BaseColorMap", new Vector2(e.tileX,e.tileY));
            var emission=ColorOf(e.emissionColor)*e.emissionIntensity;
            mat.SetColor("_EmissiveColor", emission); mat.SetColor("_EmissiveColorLDR",ColorOf(e.emissionColor));
            mat.SetFloat("_EmissiveIntensity",e.emissionIntensity); mat.SetFloat("_UseEmissiveIntensity",0);
            // If a printed luminous sign has a coloured texture, preserve
            // that colour rather than giving the entire decal white emission.
            if(e.emissionIntensity>0 && !string.IsNullOrEmpty(e.baseMap) && mat.HasProperty("_EmissiveColorMap"))
                mat.SetTexture("_EmissiveColorMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Src+e.baseMap));
            // Bathroom mirrors use local satin reflection without temporal SSR streaks.
            // HDRP validation enables its existing _DISABLE_SSR keyword.
            if(e.name=="JHP_Mirror" && mat.HasProperty("_ReceivesSSR")) mat.SetFloat("_ReceivesSSR",0);
            HDMaterial.ValidateMaterial(mat);
            if(fresh) AssetDatabase.CreateAsset(mat,file); else EditorUtility.SetDirty(mat);
            lib.Add(e.name,mat);
        }
        return lib;
    }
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
    static Vector3[] Corners(IEnumerable<Vector3> vertices)
    {
        var unique=new List<Vector3>();
        foreach(var v in vertices)
            if(!unique.Any(w=>(v-w).sqrMagnitude<.00000001f))unique.Add(v);
        return unique.ToArray();
    }
    static BoxCollider TryBox(GameObject parent,string name,Vector3[] points)
    {
        var p=Corners(points);
        if(p.Length!=8)return null;
        var o=p[0];var d=p.Skip(1).Select(c=>c-o).ToArray();
        for(int i=0;i<d.Length;i++)for(int j=i+1;j<d.Length;j++)for(int k=j+1;k<d.Length;k++)
        {
            var vx=d[i];var vy=d[j];var vz=d[k];
            var x=vx.normalized;var y=vy.normalized;var z=vz.normalized;
            if(Mathf.Abs(Vector3.Dot(x,y))>.002f||Mathf.Abs(Vector3.Dot(x,z))>.002f||Mathf.Abs(Vector3.Dot(y,z))>.002f)continue;
            // Do not mistake an eight-corner trapezoidal pane for a box.
            bool exact=true;
            for(int bit=0;bit<8;bit++)
            {
                var goal=o+((bit&1)!=0?vx:Vector3.zero)+((bit&2)!=0?vy:Vector3.zero)+((bit&4)!=0?vz:Vector3.zero);
                if(!p.Any(w=>(w-goal).sqrMagnitude<.000001f)){exact=false;break;}
            }
            if(!exact)continue;
            var box=new GameObject(name);box.transform.SetParent(parent.transform,false);
            box.transform.SetLocalPositionAndRotation(o+(vx+vy+vz)*.5f,Quaternion.LookRotation(z,y));
            var collider=box.AddComponent<BoxCollider>();collider.size=new Vector3(vx.magnitude,vy.magnitude,vz.magnitude);
            return collider;
        }
        return null;
    }
    static Collider SolidProxy(GameObject parent,string name,Mesh mesh,Matrix4x4 to,bool moving)
    {
        bool pane=name.StartsWith("COL_PANE_JESSE_",StringComparison.Ordinal)
            || name.StartsWith("MCOL_PANE_JESSE_",StringComparison.Ordinal);
        bool convex=name.StartsWith("MCOL_",StringComparison.Ordinal);
        bool shell=name.StartsWith("SCOL_",StringComparison.Ordinal);
        // Rectangular panels and normal solid furniture use inexpensive exact
        // boxes, including rotated stair ramps. Radial/irregular pane proxies
        // are individual authored convex prisms, NOT enclosing rectangles.
        if(!convex&&!shell)
        {
            var box=TryBox(parent,name,mesh.vertices.Select(v=>to.MultiplyPoint3x4(v)).ToArray());
            if(box)return box;
            Require(pane,"nonrectangular solid must explicitly be authored as MCOL_/SCOL_: "+name);
        }
        var geo=new Geometry();
        for(int i=0;i<mesh.subMeshCount;i++)geo.Add(mesh,i,to);
        // Fixed authored lawn/path/roof/arch surfaces use their exact
        // low-poly triangle collision. Some planters and walkways
        // are deliberately open surfaces: a convex hull here would
        // bridge curves or even fill the basement/yard holes.
        bool closedConvex=pane||moving;
        Require(geo.tris.Count>=(closedConvex?12:3),"missing solid mesh "+name);
        Require(!closedConvex||geo.tris.Count/3<=240,"moving/convex proxy must be a small closed shape "+name);
        var go=new GameObject(name);go.transform.SetParent(parent.transform,false);
        var physical=go.AddComponent<MeshCollider>();
        physical.sharedMesh=geo.Save(name+"_Collision");
        physical.convex=closedConvex;
        return physical;
    }
    static Collider ShotProxy(Collider physical,string name)
    {
        var go=new GameObject(name);go.layer=ABQ.Revolver.TargetLayer;
        go.transform.SetParent(physical.transform,false);
        Collider query;
        if(physical is BoxCollider b)
        {
            var q=go.AddComponent<BoxCollider>();q.center=b.center;q.size=b.size;query=q;
        }
        else if(physical is MeshCollider m)
        {
            var q=go.AddComponent<MeshCollider>();q.sharedMesh=m.sharedMesh;q.convex=m.convex;query=q;
        }
        else throw new InvalidDataException("Unsupported Jesse collider "+physical.name);
        // Same first-hit layer as other landmarks, isolated from character
        // and car movement. A duplicate query is never another solid wall.
        query.excludeLayers=~0;
        return query;
    }
    static string CollisionId(string name)
    {
        int i=name.IndexOf("COL_",StringComparison.Ordinal);
        Require(i>=0,"missing proxy prefix "+name);
        return name.Substring(i+4);
    }
    static void PanePose(Collider query,out Vector3 centre,out Vector3 normal)
    {
        float thin;
        if(query is BoxCollider b)
        {
            centre=b.center;
            var size=b.size;int dim=size.x<=size.y&&size.x<=size.z?0:size.y<=size.z?1:2;
            normal=Vector3.zero;normal[dim]=1;thin=size[dim];
        }
        else
        {
            var m=(MeshCollider)query;Require(m.convex,"a shaped pane must be convex "+query.name);
            var vertices=m.sharedMesh.vertices;var unique=Corners(vertices);
            Require(unique.Length>=6,"radial pane lacks a closed prism "+query.name);
            centre=unique.Aggregate(Vector3.zero,(a,v)=>a+v)/unique.Length;
            var tris=m.sharedMesh.triangles;normal=Vector3.zero;
            // The broad face's largest triangle gives the actual extrusion axis.
            // Find the narrowest span of its coplanar faces, not a local AABB axis.
            float bestSpan=float.PositiveInfinity,bestArea=0;
            for(int i=0;i<tris.Length;i+=3)
            {
                Vector3 n=Vector3.Cross(vertices[tris[i+1]]-vertices[tris[i]],vertices[tris[i+2]]-vertices[tris[i]]);
                float area=n.magnitude;if(area<.0000001f)continue;n/=area;
                float lo=float.PositiveInfinity,hi=float.NegativeInfinity;
                foreach(var v in unique){float p=Vector3.Dot(n,v-centre);lo=Mathf.Min(lo,p);hi=Mathf.Max(hi,p);}
                float span=hi-lo;
                if(span<bestSpan-.0001f || Mathf.Abs(span-bestSpan)<=.0001f&&area>bestArea)
                {bestSpan=span;bestArea=area;normal=n;}
            }
            thin=bestSpan;
        }
        Require(normal.sqrMagnitude>.99f && thin>.00005f && thin<.12f,"invalid pane extrusion "+query.name+" thickness="+thin);
    }
    static Vector3 Horizontal(Vector3 v)=>Vector3.ProjectOnPlane(v,Vector3.up);
    static MeshRenderer RenderPacket(Geometry geo,string name,Transform parent,Material mat,ref int tris)
    {
        var part=new GameObject(name);part.transform.SetParent(parent,false);
        var mesh=geo.Save(name);part.AddComponent<MeshFilter>().sharedMesh=mesh;
        var rr=part.AddComponent<MeshRenderer>();rr.sharedMaterial=mat;tris+=geo.tris.Count/3;
        rr.shadowCastingMode=mat.GetFloat("_SurfaceType")>.5f?ShadowCastingMode.Off:ShadowCastingMode.On;
        rr.lightProbeUsage=LightProbeUsage.Off;
        return rr;
    }
    static void AddFixture(GameObject parent,string name,Vector3 p)
    {
        var go=new GameObject(name);go.transform.SetParent(parent.transform,false);go.transform.localPosition=p;
        bool outdoor=name.Contains("PORCH")||name.Contains("EXT")||name.Contains("YARD")||name.Contains("DRIVE");
        bool garage=name.Contains("GARAGE")&&!outdoor, basement=name.Contains("BASEMENT"),bath=name.Contains("BATH"),kitchen=name.Contains("KITCHEN");
        var light=go.AddComponent<Light>();light.type=LightType.Point;
        // Real authored lamps, with local modest unshadowed pools only.
        // No changes to HDRP exposure, world sun, reflection or quality.
        light.color=garage||bath||kitchen?new Color(.97f,.96f,.86f):new Color(1f,.88f,.72f);
        light.lightUnit=LightUnit.Candela;
        light.intensity=garage?180f:basement?160f:outdoor?70f:kitchen?185f:bath?115f:125f;
        light.range=garage?5.8f:basement?5.3f:outdoor?3.5f:kitchen?5.2f:4.7f;
        light.shadows=LightShadows.None;
        if(!go.TryGetComponent<HDAdditionalLightData>(out _))go.AddComponent<HDAdditionalLightData>();
    }
    sealed class DoorRig
    {
        internal string id;
        internal Transform input;
        internal GameObject root;
        internal Vector3 pivot;
        internal float swing;
        internal bool garage;
        internal readonly List<Vector3> corners=new();
        internal readonly Dictionary<string,Geometry> frame=new();
    }
    static Dictionary<Transform,DoorRig> Doors(IEnumerable<GameObject> inputs,GameObject parent,Matrix4x4 correction)
    {
        var result=new Dictionary<Transform,DoorRig>();
        foreach(var assembly in inputs)
        {
            var nodes=assembly.GetComponentsInChildren<Transform>(true);
            foreach(var h in nodes.Where(t=>t.name.StartsWith("HINGE_JESSE_",StringComparison.Ordinal)||
                t.name.StartsWith("GARAGE_HINGE_JESSE_",StringComparison.Ordinal)))
            {
                bool garage=h.name.StartsWith("GARAGE_HINGE_",StringComparison.Ordinal);
                string id=h.name.Substring(garage?13:6);
                string leafName=(garage?"GARAGE_":"DOOR_")+id;
                var input=nodes.SingleOrDefault(t=>t.name==leafName);
                var swing=nodes.SingleOrDefault(t=>t.name==(garage?"GARAGE_OPEN_":"SWING_")+id);
                Require(input&&swing&&h.IsChildOf(input)&&swing.IsChildOf(input),"invalid door hierarchy "+id);
                var pivot=correction.MultiplyPoint3x4(h.position);
                Require(Vector3.Distance(pivot,correction.MultiplyPoint3x4(input.position))<.035f
                    &&Vector3.Distance(pivot,correction.MultiplyPoint3x4(swing.position))<.035f,"hinge/leaf/swing pivot mismatch "+id);
                // Measure the authored orientations in corrected Unity space.
                Vector3 axis=garage?Vector3.right:Vector3.up;
                Vector3 refAxis=garage?Vector3.up:Vector3.right;
                Vector3 a=Vector3.ProjectOnPlane(correction.MultiplyVector(h.TransformDirection(refAxis)),axis);
                if(a.sqrMagnitude<.25f)refAxis=Vector3.forward;
                a=Vector3.ProjectOnPlane(correction.MultiplyVector(h.TransformDirection(refAxis)),axis);
                var b=Vector3.ProjectOnPlane(correction.MultiplyVector(swing.TransformDirection(refAxis)),axis);
                float turn=Vector3.SignedAngle(a,b,axis);
                Require(Mathf.Abs(turn)>75&&Mathf.Abs(turn)<108,"invalid authored swing "+id+": "+turn);
                if(garage)Require(Vector3.Dot(Quaternion.AngleAxis(turn,axis)*Vector3.down,Vector3.forward)>.94f,
                    "garage must lift inward below the roof "+id);
                var root=new GameObject(leafName);root.transform.SetParent(parent.transform,false);root.transform.localPosition=pivot;
                result.Add(input,new DoorRig{id=id,input=input,root=root,pivot=pivot,swing=turn,garage=garage});
            }
            foreach(var t in nodes.Where(t=>t.name.StartsWith("DOOR_JESSE_",StringComparison.Ordinal)||
                t.name.StartsWith("GARAGE_JESSE_",StringComparison.Ordinal)))
                Require(result.ContainsKey(t),"missing hinge/swing markers for actual door "+t.name);
        }
        Require(result.Values.Select(d=>d.id).Distinct().Count()==result.Count,"duplicate door ID");
        foreach(string id in new[]{"JESSE_MAIN","JESSE_SECOND"})
            Require(result.Values.Count(d=>d.id==id&&d.garage)==1,"missing garage bay "+id);
        Require(result.Count==24,"expected 22 pedestrian hinges and two garage leaves");
        return result;
    }
    static DoorRig InDoor(Transform node,Dictionary<Transform,DoorRig> doors)
    {
        for(var p=node;p;p=p.parent)if(doors.TryGetValue(p,out var rig))return rig;
        return null;
    }
    static void CompleteDoor(DoorRig rig)
    {
        Require(rig.corners.Count>=8,"missing moving physical leaf "+rig.id);
        Bounds envelope=new Bounds(rig.corners[0],Vector3.zero);
        foreach(var point in rig.corners)envelope.Encapsulate(point);
        if(rig.garage)
        {
            float height=-envelope.min.y,width=envelope.size.x;
            Require(width>2.35f&&width<2.8f&&height>2.1f&&height<2.55f&&envelope.size.z<.25f,
                "invalid garage closed panel geometry "+rig.id);
            rig.root.AddComponent<ABQ.JesseGarageDoor>().Configure(rig.id,width,height,rig.swing);
            Debug.Log($"JESSE GARAGE {rig.id}: hinge {rig.pivot}, width {width:F3}, height {height:F3}, open pitch {rig.swing:F1}, closed initially");
            return;
        }
        bool x=envelope.size.x>envelope.size.z;
        var along=x?Vector3.right*Mathf.Sign(envelope.center.x):Vector3.forward*Mathf.Sign(envelope.center.z);
        var normal=Vector3.Cross(Vector3.up,along);
        float w=rig.corners.Max(p=>Vector3.Dot(p,along));
        float thickness=rig.corners.Max(p=>Mathf.Abs(Vector3.Dot(p,normal)));
        Require(w>.58f&&w<1.6f&&thickness<.19f,"invalid hinged leaf dimensions "+rig.id+": "+w+", "+thickness);
        rig.root.AddComponent<ABQ.SaulOfficeDoor>().Configure(rig.id,along,w,Mathf.Max(.015f,thickness),rig.swing);
        Debug.Log($"JESSE DOOR {rig.id}: hinge {rig.pivot}, width {w:F3}, open yaw {rig.swing:F1}, closed initially");
    }
    sealed class PanePacket
    {
        internal readonly Geometry geo=new();
        internal string layer,material;
        internal DoorRig door;
    }
    sealed class LodPackets
    {
        internal readonly List<Renderer> core=new(), detail=new(), farOnly=new();
    }
    [MenuItem("ABQ/Landmarks/Bake Jesse house")]
    public static void Bake()
    {
        Folder(Gen+"Meshes");Folder(Gen+"Materials");Folder("Assets/Resources/Landmarks");
        const string leafAtlas=Src+"Textures/JHS_LeafAtlas.png";
        var ti=AssetImporter.GetAtPath(leafAtlas) as TextureImporter;
        Require(ti,"missing original foliage atlas");
        if(ti.alphaSource!=TextureImporterAlphaSource.FromInput ||
           ti.GetPlatformTextureSettings("Standalone").format!=TextureImporterFormat.RGBA32)
        {
            AssetDatabase.ImportAsset(leafAtlas,ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
            ti=AssetImporter.GetAtPath(leafAtlas) as TextureImporter;
        }
        Require(ti&&ti.alphaSource==TextureImporterAlphaSource.FromInput&&
            ti.GetPlatformTextureSettings("Standalone").format==TextureImporterFormat.RGBA32&&ti.mipMapsPreserveCoverage,
            "foliage atlas must preserve source RGBA alpha coverage");
        var mats=Materials();
        var src=new GameObject("Jesse baking inputs");var dst=new GameObject("JesseHouse");
        try
        {
            var sourceNodes=new List<GameObject>();
            foreach(var name in Names)
            {
                var asset=AssetDatabase.LoadAssetAtPath<GameObject>(Src+name+".fbx");
                Require(asset,"Missing Blender export: "+name+".fbx");
                var instance=Object.Instantiate(asset,src.transform,false);instance.name=name;sourceNodes.Add(instance);
            }
            var marker=sourceNodes[0].GetComponentsInChildren<Transform>(true);
            Vector3 Loc(string name)
            {
                var t=marker.SingleOrDefault(a=>a.name==name);Require(t,"Missing "+name);return t.position;
            }
            var front=Loc("Jesse_FrontMarker");var right=Loc("Jesse_RightMarker");
            var depth=Loc("Jesse_DepthMarker");var up=Loc("Jesse_UpMarker");
            var yaw=Quaternion.Euler(0,Vector3.SignedAngle(Horizontal(right),Vector3.right,Vector3.up),0);
            var correct=Matrix4x4.Scale(new Vector3(1,1,(yaw*depth).z<0?-1:1))*Matrix4x4.Rotate(yaw);
            var f=correct.MultiplyPoint3x4(front);var r=correct.MultiplyPoint3x4(right);
            var d=correct.MultiplyPoint3x4(depth);var u=correct.MultiplyPoint3x4(up);
            Require(Vector3.Distance(r,new Vector3(4,.1f,0))<.08f&&Vector3.Distance(d,new Vector3(0,.1f,4))<.08f
                &&Vector3.Distance(u,Vector3.up*3)<.03f&&Vector3.Distance(f,new Vector3(0,.1f,-3))<.08f,
                $"FBX basis/metres wrong: corrected frontage={f} right={r} depth={d} up={u}");
            var coll=new GameObject("Collision");coll.transform.SetParent(dst.transform,false);
            var moving=new GameObject("Doors");moving.transform.SetParent(dst.transform,false);
            var doors=Doors(sourceNodes,moving,correct);
            var batches=new Dictionary<(string layer,string key,string mat),Geometry>();
            var panes=new Dictionary<string,PanePacket>(StringComparer.Ordinal);
            var physicalPanes=new Dictionary<string,Collider>(StringComparer.Ordinal);
            var shotPanes=new Dictionary<string,Collider>(StringComparer.Ordinal);
            int physicalCount=0,queryCount=0,meshProxies=0;
            var collisionNames=new HashSet<string>();
            foreach(var layer in sourceNodes)
            {
                foreach(var mf in layer.GetComponentsInChildren<MeshFilter>(true))
                {
                    if(!mf.sharedMesh)continue;
                    var mesh=mf.sharedMesh;var to=correct*mf.transform.localToWorldMatrix;string obj=mf.name;
                    // The separate Blender wall kit replaces the four steel blanks and
                    // two cartons. Keep the matching GarageBox collision nodes below.
                    if(layer.name=="Interior" && obj=="Detail_GarageTools")continue;
                    var door=InDoor(mf.transform,doors);
                    if(door!=null)to=Matrix4x4.Translate(-door.pivot)*to;
                    bool proxy=obj.StartsWith("COL_",StringComparison.Ordinal)||obj.StartsWith("MCOL_",StringComparison.Ordinal)
                        ||obj.StartsWith("SCOL_",StringComparison.Ordinal);
                    if(proxy)
                    {
                        bool pane=CollisionId(obj).StartsWith("PANE_JESSE_",StringComparison.Ordinal);
                        string name=pane?"COL_"+CollisionId(obj):obj;
                        Require(collisionNames.Add(name),"duplicate collision name "+name);
                        Require(door==null||!obj.StartsWith("SCOL_",StringComparison.Ordinal),"moving leaf cannot use concave static collider "+obj);
                        var physical=SolidProxy(door!=null?door.root:coll,obj,mesh,to,door!=null);physical.name=name;physicalCount++;
                        if(physical is MeshCollider)meshProxies++;
                        if(door!=null)door.corners.AddRange(mesh.vertices.Select(v=>to.MultiplyPoint3x4(v)));
                        var query=ShotProxy(physical,"SHOT_"+CollisionId(obj));queryCount++;
                        if(pane)
                        {
                            string paneId=CollisionId(obj).Substring(5);
                            physicalPanes.Add(paneId,physical);
                            shotPanes.Add(paneId,query);
                        }
                        continue;
                    }
                    var renderer=mf.GetComponent<MeshRenderer>();if(!renderer)continue;
                    var slots=renderer.sharedMaterials;
                    Require(slots.Length==mesh.subMeshCount,$"{obj} has mismatched material slots.");
                    bool isPane=obj.StartsWith("PANE_JESSE_",StringComparison.Ordinal);
                    if(isPane)Require(slots.Length==1,"one independent pane must have one glass renderer: "+obj);
                    for(int i=0;i<slots.Length;i++)
                    {
                        var mat=slots[i];Require(mat,$"{obj}: missing source material in slot {i}");
                        string id=mat.name;Require(mats.ContainsKey(id),$"{layer.name}/{obj}: unmapped Blender slot '{id}'");
                        if(isPane)
                        {
                            Require(mats[id].GetFloat("_SurfaceType")>.5f,"nontransparent pane "+obj);
                            var packet=new PanePacket{layer=layer.name,material=id,door=door};
                            packet.geo.Add(mesh,i,to);
                            Require(packet.geo.tris.Count>0,"empty pane "+obj);
                            panes.Add(obj.Substring(5),packet);continue;
                        }
                        if(door!=null)
                        {
                            Require(mats[id].GetFloat("_SurfaceType")<.5f,"unowned transparent door section "+obj);
                            if(!door.frame.TryGetValue(id,out var packet)){packet=new();door.frame.Add(id,packet);}
                            packet.Add(mesh,i,to);continue;
                        }
                        // Every actual architectural glass aperture has its own
                        // marker. Interior glassware and small transparent
                        // decorative items are not window panes.
                        Require(layer.name!="Architecture"||mats[id].GetFloat("_SurfaceType")<.5f,
                            "unowned architectural glazing "+obj+" (split and name as PANE_JESSE_...)");
                        bool roofBase=layer.name=="Architecture"&&obj=="A35_Roof_Structure";
                        bool roofTile=layer.name=="Architecture"&&obj.StartsWith("RoofTile_",StringComparison.Ordinal);
                        bool close=roofBase||roofTile||obj.StartsWith("Detail_",StringComparison.OrdinalIgnoreCase);
                        string key=close?"Trim":"Core";
                        if(roofBase)
                        {
                            // At distance use the real authored sloping plates
                            // with terracotta material, not thousands of tile
                            // lips. Near view still includes every tile and
                            // the original mortar visible between them.
                            Require(mats.ContainsKey("JH_RoofTile"),"missing terracotta roof material");
                            var distant=(layer.name,"FarRoof","JH_RoofTile");
                            if(!batches.TryGetValue(distant,out var low)){low=new Geometry();batches.Add(distant,low);}
                            low.Add(mesh,i,to);
                        }
                        if(mats[id].GetFloat("_SurfaceType")>.5f)
                        {
                            var at=to.MultiplyPoint3x4(mesh.bounds.center);
                            key+="_Glass_"+Mathf.RoundToInt(at.x/5)+"_"+Mathf.RoundToInt(at.z/5);
                        }
                        var token=(layer.name,key,id);
                        if(!batches.TryGetValue(token,out var geo)){geo=new Geometry();batches.Add(token,geo);}
                        geo.Add(mesh,i,to);
                    }
                }
            }
            var lods=new Dictionary<string,LodPackets>();
            int triCount=0;Bounds total=new Bounds();bool first=true;
            foreach(var pair in batches.OrderBy(p=>p.Key.layer).ThenBy(p=>p.Key.key).ThenBy(p=>p.Key.mat))
            {
                var (layer,key,mat)=pair.Key;var geo=pair.Value;if(geo.tris.Count==0)continue;
                var parent=dst.transform.Find(layer);if(!parent){parent=new GameObject(layer).transform;parent.SetParent(dst.transform,false);}
                var name=layer+"_"+key+"_"+mat;
                var view=RenderPacket(geo,name,parent,mats[mat],ref triCount);
                if(first){first=false;total=geo.bounds;}else total.Encapsulate(geo.bounds);
                if(!lods.TryGetValue(layer,out var rs)){rs=new LodPackets();lods[layer]=rs;}
                (key=="FarRoof"?rs.farOnly:key.StartsWith("Trim")?rs.detail:rs.core).Add(view);
            }
            foreach(var door in doors.Values)
            {
                Require(door.frame.Count>0,"missing independent visual leaf "+door.id);
                foreach(var pair in door.frame)
                {
                    RenderPacket(pair.Value,(door.garage?"GARAGE_":"DOOR_")+door.id+"_"+pair.Key,door.root.transform,mats[pair.Key],ref triCount);
                    var bound=pair.Value.bounds;bound.center+=door.pivot;total.Encapsulate(bound);
                }
                CompleteDoor(door);
            }
            Require(panes.Count==169&&panes.Count==physicalPanes.Count&&panes.Keys.All(physicalPanes.ContainsKey),
                "Jesse independent mesh/physical/shot pane correspondence");
            Physics.SyncTransforms();
            int shaped=0,movingGlazing=0;
            foreach(var pair in panes.OrderBy(p=>p.Key))
            {
                string id=pair.Key;var packet=pair.Value;var geo=packet.geo;
                var parent=packet.door!=null?packet.door.root.transform:dst.transform.Find(packet.layer);
                Require(parent,"missing pane assembly "+packet.layer);
                var physical=physicalPanes[id];var query=shotPanes[id];
                Transform expectedParent=packet.door!=null?packet.door.root.transform:coll.transform;
                Require(physical.transform.parent==expectedParent&&query.transform.parent==physical.transform,
                    "pane physical/shot proxy must share its visual hinge "+id);
                var view=RenderPacket(geo,"PANE_"+id,parent,mats[packet.material],ref triCount);
                PanePose(query,out var centre,out var normal);
                var visual=geo.bounds;visual.Expand(.03f);
                var probe=parent.InverseTransformPoint(query.transform.TransformPoint(centre));
                Require(visual.Contains(probe),"pane proxy not centred on its own glass "+id);
                query.gameObject.AddComponent<ABQ.JesseHousePane>()
                    .Configure(query,view,physical,Array.Empty<MeshRenderer>(),centre,normal);
                if(query is MeshCollider)shaped++;
                var bound=geo.bounds;
                if(packet.door!=null){bound.center+=packet.door.pivot;movingGlazing++;}
                else lods[packet.layer].core.Add(view);
                if(first){first=false;total=bound;}else total.Encapsulate(bound);
            }
            Require(shaped==12,"expected the 12 exact radial arched prism sections");
            foreach(var pair in lods)
            {
                var go=dst.transform.Find(pair.Key).gameObject;var lod=go.AddComponent<LODGroup>();
                var core=pair.Value.core.ToArray();var detail=pair.Value.detail.ToArray();
                float far=pair.Key=="Interior"?.045f:.007f;
                Require(core.Length>0,"empty core assembly "+pair.Key);
                var low=pair.Value.farOnly.ToArray();
                if(detail.Length==0&&low.Length==0)lod.SetLODs(new[]{new LOD(far,core)});
                else lod.SetLODs(new[]{new LOD(pair.Key=="Interior"?.12f:.11f,core.Concat(detail).ToArray()),
                    new LOD(far,core.Concat(low).ToArray())});
                lod.RecalculateBounds();
            }
            int fixtures=0;var fixtureNames=new HashSet<string>();
            foreach(var layer in sourceNodes)
                foreach(var t in layer.GetComponentsInChildren<Transform>(true))
                {
                    if(!t.name.StartsWith("LIGHT_JESSE_",StringComparison.Ordinal))continue;
                    // Architecture's exterior lantern and Interior's overhead
                    // garage lamp coincidentally share the author marker ID.
                    // Both are distinct real fixtures ~5m apart. Preserve
                    // both, with an explicit output namespace and local range.
                    string name=t.name=="LIGHT_JESSE_GARAGE"
                        ?t.name+(layer.name=="Architecture"?"_EXTERIOR":"_INTERIOR"):t.name;
                    Require(fixtureNames.Add(name),"duplicate light fixture marker "+name);
                    AddFixture(dst,name,correct.MultiplyPoint3x4(t.position));fixtures++;
                }
            Require(!first&&total.size.x>27&&total.size.z>22&&total.max.y>5&&total.max.y<15&&
                total.min.y< -1.5f&&total.min.x>=-13.65f&&total.max.x<=23.65f&&total.min.z>=-12.15f&&total.max.z<=15.15f,
                "unexpected landmark bounds "+total);
            Require(physicalCount>=12&&lods.Count==Names.Length&&triCount>5000&&fixtures>=4,
                "missing authored drawing, physical layers or lamps");
            var saved=PrefabUtility.SaveAsPrefabAsset(dst,Pre);
            Require(saved,"could not save Jesse prefab");AssetDatabase.SaveAssets();
            Debug.Log($"JESSE BAKE OK: {triCount} triangles, {batches.Count} static render batches, {panes.Count} individual breakable panes ({shaped} precise convex shaped; {movingGlazing} on hinged leaves), {doors.Count-2} initially closed hinged doors, 2 up-and-over garage leaves, {physicalCount} physical colliders ({meshProxies} mesh), {queryCount} independent shot proxies, {lods.Count} LOD groups, {fixtures} local fixtures; bounds {total}.");
        }
        finally{Object.DestroyImmediate(dst);Object.DestroyImmediate(src);}
    }
    public static void BuildWindows()
    {
        Bake(); Production.Build();
    }
}
