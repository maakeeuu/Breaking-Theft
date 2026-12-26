using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Object = UnityEngine.Object;

// Walter exterior-only bake. Existing scene, house and all plot mechanisms stay intact.
public static class WalterExteriorBake
{
    const string Src = "Assets/Art/WalterExterior/";
    const string Gen = Src + "Baked/";
    const string Pre = "Assets/Resources/Landmarks/WalterExterior.prefab";
    [Serializable] sealed class Catalog { public int version; public Entry[] materials; }
    [Serializable] sealed class Entry
    {
        public string name, baseColor, baseMap, normalMap, maskMap, surface, emissionColor;
        public float metallic, smoothness, normalScale, tileX, tileY, alpha, alphaCutoff, emissionIntensity;
    }
    static void Require(bool ok, string error) { if (!ok) throw new InvalidDataException("Walter exterior: " + error); }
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
        var data = JsonUtility.FromJson<Catalog>(File.ReadAllText(Src+"WalterMaterialCatalog.json"));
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
            Require(!glass,"new glazing requires independent pane authoring, not a static exterior batch: "+e.name);
            var tint=ColorOf(e.baseColor); tint.a=e.alpha;
            mat.SetColor("_BaseColor",tint);
            mat.SetFloat("_Metallic",e.metallic); mat.SetFloat("_Smoothness",e.smoothness);
            mat.SetFloat("_NormalScale",e.normalScale); mat.SetFloat("_SurfaceType",glass?1:0);
            mat.SetFloat("_BlendMode",0);
            // Authored opaque individual leaf triangles, not transparent cards.
            bool foliage=e.name.StartsWith("WHX_Hedge",StringComparison.Ordinal)||e.name.StartsWith("WHX_TreeLeaf",StringComparison.Ordinal);
            mat.SetFloat("_DoubleSidedEnable",glass||cut||foliage?1:0);
            mat.SetFloat("_AlphaCutoffEnable",cut?1:0); mat.SetFloat("_AlphaCutoff",e.alphaCutoff);
            if(cut)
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
            Require(v.Length>0&&n.Length==v.Length&&u.Length==v.Length,"mesh missing authored normals/UV: "+src.name);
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
        bool convex=name.StartsWith("MCOL_",StringComparison.Ordinal);
        bool concave=name.StartsWith("SCOL_",StringComparison.Ordinal);
        if(!convex&&!concave)
        {
            var box=TryBox(parent,name,mesh.vertices.Select(v=>to.MultiplyPoint3x4(v)).ToArray());
            Require(box,"COL_ must be an exact eight-corner box: "+name);
            return box;
        }
        Require(!moving||convex,"moving leaf cannot use concave static collider "+name);
        var geo=new Geometry();for(int i=0;i<mesh.subMeshCount;i++)geo.Add(mesh,i,to);
        Require(geo.tris.Count>=3&&(!convex||geo.tris.Count/3<=240),"invalid low-poly solid proxy "+name);
        var go=new GameObject(name);go.transform.SetParent(parent.transform,false);
        var collider=go.AddComponent<MeshCollider>();collider.sharedMesh=geo.Save(name+"_Collision");collider.convex=convex;
        return collider;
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
        else throw new InvalidDataException("Unsupported Walter exterior collider "+physical.name);
        // Same first-hit layer as other landmarks, isolated from character
        // and car movement. A duplicate query is never another solid wall.
        query.excludeLayers=~0;
        return query;
    }
    static MeshRenderer RenderPacket(Geometry geo,string name,Transform parent,Material mat,ref int tris)
    {
        var part=new GameObject(name);part.transform.SetParent(parent,false);
        var mesh=geo.Save(name);part.AddComponent<MeshFilter>().sharedMesh=mesh;
        var rr=part.AddComponent<MeshRenderer>();rr.sharedMaterial=mat;tris+=geo.tris.Count/3;
        rr.shadowCastingMode=mat.GetFloat("_SurfaceType")>.5f?ShadowCastingMode.Off:ShadowCastingMode.On;
        rr.lightProbeUsage=LightProbeUsage.Off;
        return rr;
    }
    sealed class DoorRig
    {
        internal string id;internal Transform input;internal GameObject root;internal Vector3 pivot;internal float swing;
        internal readonly List<Vector3> corners=new();
        internal readonly Dictionary<string,Geometry> frame=new();
    }
    static Vector3 Horizontal(Vector3 v)=>Vector3.ProjectOnPlane(v,Vector3.up);
    static Dictionary<Transform,DoorRig> Doors(Transform[] nodes,GameObject parent,Matrix4x4 correction)
    {
        var result=new Dictionary<Transform,DoorRig>();
        foreach(var h in nodes.Where(t=>t.name.StartsWith("HINGE_WALTER_",StringComparison.Ordinal)))
        {
            string id=h.name.Substring(6);var input=nodes.SingleOrDefault(t=>t.name=="DOOR_"+id);
            var swing=nodes.SingleOrDefault(t=>t.name=="SWING_"+id);
            Require(input&&swing&&h.IsChildOf(input)&&swing.IsChildOf(input),"invalid gate hierarchy "+id);
            var pivot=correction.MultiplyPoint3x4(h.position);
            Require(Vector3.Distance(pivot,correction.MultiplyPoint3x4(input.position))<.035f&&
                Vector3.Distance(pivot,correction.MultiplyPoint3x4(swing.position))<.035f,"gate marker pivot mismatch "+id);
            Vector3 side=Vector3.right;
            if(Horizontal(correction.MultiplyVector(h.TransformDirection(side))).sqrMagnitude<.25f)side=Vector3.forward;
            var a=Horizontal(correction.MultiplyVector(h.TransformDirection(side)));
            var b=Horizontal(correction.MultiplyVector(swing.TransformDirection(side)));
            float turn=Vector3.SignedAngle(a,b,Vector3.up);
            Require(Mathf.Abs(turn)>75&&Mathf.Abs(turn)<108,"invalid gate swing "+id);
            var leaf=new GameObject("DOOR_"+id);leaf.transform.SetParent(parent.transform,false);leaf.transform.localPosition=pivot;
            result.Add(input,new DoorRig{id=id,input=input,root=leaf,pivot=pivot,swing=turn});
        }
        foreach(var t in nodes.Where(t=>t.name.StartsWith("DOOR_WALTER_",StringComparison.Ordinal)))
            Require(result.ContainsKey(t),"actual gate requires independent markers "+t.name);
        Require(result.Values.Select(d=>d.id).Distinct().Count()==result.Count,"duplicate gate IDs");
        return result;
    }
    static DoorRig InDoor(Transform t,Dictionary<Transform,DoorRig> gates)
    {for(var p=t;p;p=p.parent)if(gates.TryGetValue(p,out var rig))return rig;return null;}
    static void CompleteDoor(DoorRig rig)
    {
        Require(rig.corners.Count>=8,"missing moving gate solid "+rig.id);
        var bounds=new Bounds(rig.corners[0],Vector3.zero);foreach(var p in rig.corners)bounds.Encapsulate(p);
        bool x=bounds.size.x>bounds.size.z;
        var along=x?Vector3.right*Mathf.Sign(bounds.center.x):Vector3.forward*Mathf.Sign(bounds.center.z);
        var normal=Vector3.Cross(Vector3.up,along);
        float width=rig.corners.Max(p=>Vector3.Dot(p,along)),thickness=rig.corners.Max(p=>Mathf.Abs(Vector3.Dot(p,normal)));
        Require(width>.58f&&width<1.6f&&thickness<.19f,"pedestrian gate requires a separate valid hinge, wider vehicle gates need their own controller: "+rig.id);
        rig.root.AddComponent<ABQ.SaulOfficeDoor>().Configure(rig.id,along,width,Mathf.Max(.015f,thickness),rig.swing);
    }
    [MenuItem("ABQ/Landmarks/Bake Walter exterior")]
    public static void Bake()
    {
        Folder(Gen+"Meshes");Folder(Gen+"Materials");Folder("Assets/Resources/Landmarks");
        var mats=Materials();var asset=AssetDatabase.LoadAssetAtPath<GameObject>(Src+"Environment.fbx");
        Require(asset,"missing Walter exterior Environment.fbx");
        var legacy=JsonUtility.FromJson<ABQ.WalterExteriorSite.LegacyManifest>(File.ReadAllText(Src+"WalterLegacyReplacement.json"));
        Require(legacy!=null&&legacy.version==1,"missing legacy replacement manifest");
        var src=Object.Instantiate(asset);var dst=new GameObject("WalterExterior");
        try
        {
            var nodes=src.GetComponentsInChildren<Transform>(true);
            Vector3 Loc(string name){var t=nodes.SingleOrDefault(a=>a.name==name);Require(t,"missing "+name);return t.position;}
            var front=Loc("ANCHOR_FRONT");var right=Loc("ANCHOR_RIGHT");var depth=Loc("ANCHOR_DEPTH");var up=Loc("ANCHOR_UP");
            var yaw=Quaternion.Euler(0,Vector3.SignedAngle(Horizontal(right),Vector3.right,Vector3.up),0);
            var correct=Matrix4x4.Scale(new Vector3(1,1,(yaw*depth).z<0?-1:1))*Matrix4x4.Rotate(yaw);
            var r=correct.MultiplyPoint3x4(right);var d=correct.MultiplyPoint3x4(depth);var u=correct.MultiplyPoint3x4(up);var f=correct.MultiplyPoint3x4(front);
            Require(Vector3.Distance(r,new Vector3(4,.1f,0))<.08f&&Vector3.Distance(d,new Vector3(0,.1f,4))<.08f&&
                Vector3.Distance(u,Vector3.up*2)<.03f&&Vector3.Distance(f,new Vector3(0,0,-5))<.08f,"FBX basis/metres wrong: "+r+" "+d+" "+u+" "+f);
            var collision=new GameObject("Collision");collision.transform.SetParent(dst.transform,false);
            var moving=new GameObject("Gates");moving.transform.SetParent(dst.transform,false);
            var doors=Doors(nodes,moving,correct);
            var batches=new Dictionary<(string cell,bool detail,string mat),Geometry>();
            var names=new HashSet<string>();int physical=0,triangles=0,fixtures=0;
            foreach(var mf in src.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh=mf.sharedMesh;if(!mesh)continue;
                string obj=mf.name;var to=correct*mf.transform.localToWorldMatrix;var door=InDoor(mf.transform,doors);
                if(door!=null)to=Matrix4x4.Translate(-door.pivot)*to;
                bool solid=obj.StartsWith("COL_",StringComparison.Ordinal)||obj.StartsWith("MCOL_",StringComparison.Ordinal)||obj.StartsWith("SCOL_",StringComparison.Ordinal);
                if(solid)
                {
                    Require(names.Add(obj),"duplicate physical proxy "+obj);
                    var shape=SolidProxy(door==null?collision:door.root,obj,mesh,to,door!=null);
                    ShotProxy(shape,"SHOT_"+obj);physical++;
                    if(door!=null)door.corners.AddRange(mesh.vertices.Select(v=>to.MultiplyPoint3x4(v)));
                    continue;
                }
                var rr=mf.GetComponent<MeshRenderer>();Require(rr,"missing renderer "+obj);
                var slots=rr.sharedMaterials;Require(slots.Length==mesh.subMeshCount,"material slot mismatch "+obj);
                var center=to.MultiplyPoint3x4(mesh.bounds.center);
                bool detail=obj.StartsWith("DETAIL_",StringComparison.OrdinalIgnoreCase);
                string cell="Cell_"+Mathf.FloorToInt(center.x/10)+"_"+Mathf.FloorToInt(center.z/10);
                for(int i=0;i<slots.Length;i++)
                {
                    var mat=slots[i];Require(mat&&mats.ContainsKey(mat.name),"unknown material "+obj+" / "+(mat?mat.name:"none"));
                    if(door!=null)
                    {
                        if(!door.frame.TryGetValue(mat.name,out var geo)){geo=new Geometry();door.frame.Add(mat.name,geo);}geo.Add(mesh,i,to);
                    }
                    else
                    {
                        var key=(cell,detail,mat.name);
                        if(!batches.TryGetValue(key,out var geo)){geo=new Geometry();batches.Add(key,geo);}geo.Add(mesh,i,to);
                    }
                }
            }
            foreach(var group in batches.GroupBy(p=>p.Key.cell).OrderBy(g=>g.Key))
            {
                var parent=new GameObject(group.Key);parent.transform.SetParent(dst.transform,false);
                var core=new List<Renderer>();var detail=new List<Renderer>();
                foreach(var pair in group.OrderBy(p=>p.Key.detail).ThenBy(p=>p.Key.mat))
                {
                    if(pair.Value.tris.Count==0)continue;
                    string name=group.Key+(pair.Key.detail?"_Detail_":"_Core_")+pair.Key.mat;
                    var rr=RenderPacket(pair.Value,name,parent.transform,mats[pair.Key.mat],ref triangles);
                    rr.gameObject.isStatic=true;rr.staticShadowCaster=true;
                    (pair.Key.detail?detail:core).Add(rr);
                }
                var lod=parent.AddComponent<LODGroup>();
                if(detail.Count>0&&core.Count>0)lod.SetLODs(new[]{new LOD(.09f,core.Concat(detail).ToArray()),new LOD(.008f,core.ToArray())});
                else lod.SetLODs(new[]{new LOD(detail.Count>0?.09f:.008f,core.Concat(detail).ToArray())});
                lod.RecalculateBounds();
            }
            foreach(var door in doors.Values)
            {
                Require(door.frame.Count>0,"missing independent moving gate visual "+door.id);
                foreach(var pair in door.frame)RenderPacket(pair.Value,"DOOR_"+door.id+"_"+pair.Key,door.root.transform,mats[pair.Key],ref triangles);
                CompleteDoor(door);
            }
            foreach(var t in nodes.Where(t=>t.name.StartsWith("LIGHT_WALTER_",StringComparison.Ordinal)))
            {
                Require(names.Add(t.name),"duplicate local light marker "+t.name);
                var go=new GameObject(t.name);go.transform.SetParent(dst.transform,false);go.transform.localPosition=correct.MultiplyPoint3x4(t.position);
                var light=go.AddComponent<Light>();light.type=LightType.Point;light.color=new Color(1f,.88f,.72f);
                light.lightUnit=LightUnit.Candela;light.intensity=70;light.range=3.5f;light.shadows=LightShadows.None;
                if(!go.TryGetComponent<HDAdditionalLightData>(out _))go.AddComponent<HDAdditionalLightData>();fixtures++;
            }
            Require(physical>0&&triangles>100&&batches.Count>0,"missing exterior render/solid geometry");
            dst.AddComponent<ABQ.WalterExteriorSite>().Configure(legacy);
            Require(PrefabUtility.SaveAsPrefabAsset(dst,Pre),"could not save Walter exterior prefab");AssetDatabase.SaveAssets();
            Debug.Log($"WALTER EXTERIOR BAKE OK: {triangles} tris, {batches.Count} spatial/material batches, {physical} physical/shot pairs, {doors.Count} new operational pedestrian gates, {fixtures} local verified light markers.");
        }
        finally {Object.DestroyImmediate(src);Object.DestroyImmediate(dst);}
    }
}
